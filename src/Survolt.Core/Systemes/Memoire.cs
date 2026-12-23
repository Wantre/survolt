using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>
/// Les comptes de la mémoire. « Engagée » est ce que Windows a promis aux programmes : quand elle touche la limite,
/// il refuse d'en donner, même s'il reste de la mémoire vive, et des morceaux de Windows tombent en panne sans rien dire.
/// </summary>
public readonly record struct EtatMemoire(long Totale, long Disponible, long Engagee, long Limite, long Pic, long NoyauFixe, long NoyauPagine, int Poignees, int Processus)
{
    public double PartEngagee => Limite == 0 ? 0 : 100.0 * Engagee / Limite;
    public long Marge => Limite - Engagee;
}

/// <summary>Où dort la mémoire qui n'appartient à personne.</summary>
public readonly record struct ListesMemoire(long Libre, long AEcrire, long EnReserve, long ReserveBasse);

public static unsafe class Memoire
{
    [StructLayout(LayoutKind.Sequential)] struct PERF { public uint cb; public nuint CommitTotal, CommitLimit, CommitPeak, PhysTotal, PhysAvail, Cache, KernelTotal, KernelPaged, KernelNonpaged, Page; public uint Handles, Processes, Threads; }
    [DllImport("psapi.dll", SetLastError = true)] static extern bool GetPerformanceInfo(out PERF p, uint cb);

    public static EtatMemoire Lire()
    {
        if (!GetPerformanceInfo(out var p, (uint)sizeof(PERF))) return default; long o = (long)p.Page;
        return new((long)p.PhysTotal * o, (long)p.PhysAvail * o, (long)p.CommitTotal * o, (long)p.CommitLimit * o, (long)p.CommitPeak * o, (long)p.KernelNonpaged * o, (long)p.KernelPaged * o, (int)p.Handles, (int)p.Processes);
    }

    const int Listes = 80; // SystemMemoryListInformation
    public static ListesMemoire LireListes()
    {
        long* m = stackalloc long[22]; if (Native.NtQuerySystemInformation(Listes, m, 176, out _) != 0) return default;
        // zéro, libre, modifiée, modifiée sans écriture, abîmée, puis huit rangs de réserve du moins utile au plus utile
        long bas = m[5] + m[6] + m[7], tout = 0; for (int i = 0; i < 8; i++) tout += m[5 + i]; return new((m[0] + m[1]) * 4096, m[2] * 4096, tout * 4096, bas * 4096);
    }

    static int Ordre(int commande) => Native.EnablePrivilege("SeProfileSingleProcessPrivilege") ? Native.NtSetSystemInformation(Listes, &commande, 4) : unchecked((int)0xC0000061);
    /// <summary>Écrit ce qui attend de l'être : ces pages deviennent réutilisables tout de suite. Administrateur.</summary>
    public static bool EcrireEnAttente() => Ordre(3) == 0;
    /// <summary>Jette seulement la réserve la moins utile. Le reste accélère les prochains lancements : on le garde. Administrateur.</summary>
    public static bool JeterReserveBasse() => Ordre(5) == 0;

    /// <summary>Un programme rend la mémoire qu'il n'utilise pas. Il reprend sans attendre celle dont il se sert. Renvoie les octets rendus.</summary>
    public static long Rendre(ProcInfo p)
    {
        var h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION | Native.PROCESS_SET_QUOTA, false, p.Pid); if (h == IntPtr.Zero) return 0;
        try
        {
            if (!Native.GetProcessTimes(h, out var c, out _, out _, out _) || c != p.Created) return 0;
            long avant = Occupe(h); return Native.EmptyWorkingSet(h) ? Math.Max(0, avant - Occupe(h)) : 0;
        }
        finally { Native.CloseHandle(h); }
    }
    [StructLayout(LayoutKind.Sequential)] struct PMC { public uint cb, Faults; public nuint PeakWs, Ws, QPP, QP, QPN, QN, Pagefile, PeakPagefile; }
    [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr h, out PMC p, uint cb);
    static long Occupe(IntPtr h) => GetProcessMemoryInfo(h, out var p, (uint)sizeof(PMC)) ? (long)p.Ws : 0;
    /// <summary>Mémoire engagée par Survolt lui-même.</summary>
    public static long Engage() => GetProcessMemoryInfo(Native.GetCurrentProcess(), out var p, (uint)sizeof(PMC)) ? (long)p.Pagefile : 0;
}

/// <summary>
/// Digue : garde toujours de la marge entre ce qui est promis et ce que Windows peut promettre.
/// Quand la mémoire engagée approche la limite, elle agrandit le fichier d'échange à chaud, avant le premier refus.
/// Le réglage de Windows n'est pas touché : au prochain redémarrage, il reprend sa taille normale.
/// </summary>
public static unsafe class Digue
{
    [StructLayout(LayoutKind.Sequential)] struct USTR { public ushort Len, Max; public IntPtr Buf; }
    [DllImport("ntdll.dll")] static extern int NtCreatePagingFile(ref USTR nom, ref long min, ref long max, uint priorite);
    public sealed record Echange(string Chemin, long Taille, long Utilise, long Min, long Max);

    /// <summary>Fichiers d'échange en service, avec leurs bornes.</summary>
    public static List<Echange> Fichiers()
    {
        var l = new List<Echange>(); var b = new byte[16384];
        fixed (byte* p0 = b)
        {
            if (Native.NtQuerySystemInformation(144, p0, b.Length, out _) != 0) return l;
            for (byte* p = p0; ; p += *(uint*)p)
            {
                int n = *(ushort*)(p + 16) / 2; if (n > 0) l.Add(new(new string(*(char**)(p + 24), 0, n), *(uint*)(p + 4) * 4096L, *(uint*)(p + 8) * 4096L, *(uint*)(p + 32) * 4096L, *(uint*)(p + 36) * 4096L));
                if (*(uint*)p == 0) return l;
            }
        }
    }

    /// <summary>Taille à viser pour le fichier d'échange, ou zéro s'il n'y a rien à faire. Jamais plus du quart de la place libre du disque.</summary>
    public static long Viser(EtatMemoire m, long echange, long placeLibre, double seuil = 86, double cible = 72)
    {
        if (m.Limite == 0 || m.PartEngagee < seuil) return 0; const long Go = 1L << 30;
        long manque = (long)(m.Engagee / (cible / 100)) - m.Limite, permis = placeLibre / 4; if (placeLibre - permis < 12 * Go) permis = placeLibre - 12 * Go;
        manque = Math.Min(manque, permis) / Go * Go; return manque < Go ? 0 : echange + manque;
    }

    /// <summary>Agrandit le fichier d'échange sans redémarrer. Renvoie les octets gagnés. Administrateur.</summary>
    public static long Relever(double seuil = 86)
    {
        var m = Memoire.Lire(); if (Fichiers().OrderByDescending(f => f.Taille).FirstOrDefault() is not { } f) return 0;
        var chemin = f.Chemin.StartsWith(@"\??\") ? f.Chemin[4..] : f.Chemin; long libre = 0; try { libre = new DriveInfo(chemin[..1]).AvailableFreeSpace; } catch { }
        long voulu = Viser(m, f.Taille, libre, seuil); if (voulu == 0) return 0; if (!Native.EnablePrivilege("SeCreatePagefilePrivilege")) throw new UnauthorizedAccessException();
        long min = voulu, max = Math.Max(voulu, f.Max); var s = new USTR { Len = (ushort)(f.Chemin.Length * 2), Max = (ushort)(f.Chemin.Length * 2 + 2), Buf = Marshal.StringToHGlobalUni(f.Chemin) };
        try { int r = NtCreatePagingFile(ref s, ref min, ref max, 0); if (r != 0) { Log.Write($"Digue : Windows a refusé d'agrandir {f.Chemin} (0x{r:X})"); return 0; } } finally { Marshal.FreeHGlobal(s.Buf); }
        return Math.Max(0, Memoire.Lire().Limite - m.Limite);
    }
}

/// <summary>
/// Fusion : dix applis bâties sur le même moteur chargent dix fois les mêmes morceaux. Windows sait n'en garder qu'un seul exemplaire,
/// mais il attend rarement le bon moment pour le faire. Survolt le lui demande quand tu n'es pas en jeu.
/// </summary>
public static unsafe class Fusion
{
    /// <summary>Renvoie les octets économisés. Administrateur.</summary>
    public static long Lancer()
    {
        if (!Native.EnablePrivilege("SeProfileSingleProcessPrivilege")) throw new UnauthorizedAccessException();
        long* i = stackalloc long[3]; i[0] = i[1] = i[2] = 0; int r = Native.NtSetSystemInformation(130, i, 24); // événement d'arrêt, pages réunies, options
        if (r != 0) { Log.Write($"Fusion : refus de Windows (0x{r:X})"); return 0; } return i[1] * 4096;
    }
}

/// <summary>
/// Marée : quand la mémoire se fait rare, les applis endormies depuis longtemps rendent celle qu'elles n'utilisent plus.
/// Si elle est large, Survolt n'y touche pas : la vider sans besoin ralentit.
/// </summary>
public sealed class Maree
{
    public double Seuil = 14, Repos = 480, Pause = 300; // part disponible (%), secondes de sommeil, secondes entre deux marées
    double _derniere = double.MinValue; readonly Dictionary<(int, long), double> _fait = new();

    public bool Utile(EtatMemoire m, double maintenant) => m.Totale > 0 && 100.0 * m.Disponible / m.Totale < Seuil && maintenant - _derniere > Pause;

    /// <summary>Qui peut rendre : endormi depuis longtemps, assez gros, ni protégé ni à l'écran.</summary>
    public static List<ProcInfo> Choisir(IEnumerable<ProcInfo> procs, ISet<int> garder, int session, double maintenant, double repos, long min = 40L << 20) =>
        procs.Where(p => p.Pid > 4 && p.Session == session && !garder.Contains(p.Pid) && !AutoPlanner.IsVital(p.Name) && p.WorkingSet > min && maintenant - p.ActifA > repos).OrderByDescending(p => p.WorkingSet).ToList();

    public (long octets, int programmes) Descendre(IReadOnlyDictionary<int, ProcInfo> procs, ISet<int> garder, int session, double maintenant, double? repos = null)
    {
        _derniere = maintenant; long s = 0; int n = 0; foreach (var k in _fait.Keys.Where(k => !procs.ContainsKey(k.Item1)).ToList()) _fait.Remove(k);
        // Une appli qui n'a rien fait depuis la marée précédente n'a rien repris non plus
        foreach (var p in Choisir(procs.Values, garder, session, maintenant, repos ?? Repos)) { if (_fait.TryGetValue(p.Key, out var t) && p.ActifA < t) continue; long r = Memoire.Rendre(p); if (r > 0) { s += r; n++; } _fait[p.Key] = maintenant; }
        return (s, n);
    }
}
