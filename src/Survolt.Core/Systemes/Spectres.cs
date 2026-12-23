using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Survolt.Core;

public sealed record Spectre(int Pid, long Cree, string Nom, bool Memoire, double Valeur, double ParHeure, string? Service, string? ServiceNom)
{
    public bool Bluetooth => Service != null && System.Text.RegularExpressions.Regex.IsMatch(Service + ServiceNom, "bt|blue", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    /// <summary>Beaucoup de services n'ont qu'un sigle pour nom : on dit au moins à quoi il sert.</summary>
    public string Affiche => ServiceNom == null ? AppList.NiceName(Nom, "") : Bluetooth && !ServiceNom.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase) ? $"Bluetooth ({ServiceNom})" : ServiceNom;
    public string Constat => Memoire ? $"garde {Fmt.Bytes(Valeur)} et en prend {Fmt.Bytes(ParHeure)} de plus chaque heure" : $"n'a pas refermé {Valeur:N0} poignées" + (ParHeure > 200 ? $", {ParHeure:N0} de plus chaque heure" : "");
}

/// <summary>
/// Spectres : certains programmes oublient de refermer ce qu'ils ouvrent. Ça ne se voit nulle part, mais Windows doit tout garder
/// en mémoire jusqu'à leur arrêt. Survolt suit la pente de chaque programme, nomme le coupable et propose de ne relancer que lui.
/// </summary>
public sealed unsafe class Spectres
{
    sealed class Suivi { public readonly List<(double t, double v)> P = [], M = []; }
    readonly Dictionary<(int, long), Suivi> _s = new(); double _prochain; public double Pas = 60;

    public void Noter(double t, IEnumerable<ProcInfo> procs)
    {
        if (t < _prochain) return; _prochain = t + Pas; var vus = new HashSet<(int, long)>();
        foreach (var p in procs) { if (p.Pid <= 4 || p.Poignees < 2000 && p.Engage < 700L << 20) continue; vus.Add(p.Key); if (!_s.TryGetValue(p.Key, out var s)) _s[p.Key] = s = new(); s.P.Add((t, p.Poignees)); s.M.Add((t, p.Engage)); if (s.P.Count > 240) { s.P.RemoveAt(0); s.M.RemoveAt(0); } }
        foreach (var k in _s.Keys.Where(k => !vus.Contains(k)).ToList()) _s.Remove(k);
    }

    /// <summary>Pente par heure, et part des relevés qui montent. Une vraie fuite monte presque toujours ; un programme qui travaille monte et descend.</summary>
    public static (double pente, double montees) Pente(IReadOnlyList<(double t, double v)> l)
    {
        if (l.Count < 5) return default; double mt = l.Average(x => x.t), mv = l.Average(x => x.v), a = 0, b = 0; int m = 0; for (int i = 0; i < l.Count; i++) { a += (l[i].t - mt) * (l[i].v - mv); b += (l[i].t - mt) * (l[i].t - mt); if (i > 0 && l[i].v >= l[i - 1].v) m++; }
        return (b == 0 ? 0 : a / b * 3600, m / (l.Count - 1.0));
    }
    public static bool FuitePoignees(double valeur, double pente, double montees, double duree) => valeur > 50_000 || valeur > 5000 && duree > 540 && pente > 500 && montees > .7;
    public static bool FuiteMemoire(double valeur, double pente, double montees, double duree) => valeur > 1.5 * (1L << 30) && duree > 1700 && pente > 300L << 20 && montees > .8;

    public List<Spectre> Trouver(IReadOnlyDictionary<int, ProcInfo> procs)
    {
        var l = new List<Spectre>(); Dictionary<int, (string, string)>? sv = null;
        foreach (var p in procs.Values)
        {
            if (p.Pid <= 4) continue; _s.TryGetValue(p.Key, out var s); double d = s is { P.Count: > 1 } ? s.P[^1].t - s.P[0].t : 0; var (pp, mp) = s == null ? default : Pente(s.P); var (pm, mm) = s == null ? default : Pente(s.M);
            bool h = FuitePoignees(p.Poignees, pp, mp, d), m = !h && FuiteMemoire(p.Engage, pm, mm, d); if (!h && !m) continue; sv ??= Services(); var v = sv.GetValueOrDefault(p.Pid);
            l.Add(new(p.Pid, p.Created, p.Name, m, m ? p.Engage : p.Poignees, Math.Max(0, m ? pm : pp), v.Item1, v.Item2));
        }
        return l.OrderByDescending(x => x.Memoire ? x.Valeur / 4096 : x.Valeur * 10).ToList();
    }

    // ---------------- services ----------------
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenSCManagerW(string? m, string? d, uint a);
    [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr h);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool EnumServicesStatusExW(IntPtr m, int lvl, uint type, uint etat, byte* b, int n, out int need, out int nb, ref int suite, string? g);
    /// <summary>Services seuls dans leur processus : ceux qu'on peut relancer sans en toucher d'autres.</summary>
    public static Dictionary<int, (string id, string nom)> Services()
    {
        var r = new Dictionary<int, (string, string)>(); var partage = new HashSet<int>(); var m = OpenSCManagerW(null, null, 4); if (m == IntPtr.Zero) return r;
        try
        {
            // Windows refuse une réponse de plus de 256 Ko : on lit en plusieurs fois
            var b = new byte[1 << 18]; int suite = 0; bool encore = true; fixed (byte* p = b) while (encore)
                {
                    bool fini = EnumServicesStatusExW(m, 0, 0x30, 1, p, b.Length, out _, out int nb, ref suite, null); if (!fini && Marshal.GetLastWin32Error() != 234) break; encore = !fini && nb > 0;
                    for (int i = 0; i < nb; i++) { byte* e = p + i * 56; int pid = *(int*)(e + 44); if (pid == 0) continue; if (!r.TryAdd(pid, (new string(*(char**)e), new string(*(char**)(e + 8))))) partage.Add(pid); }
                }
        }
        finally { CloseServiceHandle(m); }
        foreach (var x in partage) r.Remove(x); return r;
    }
    static readonly HashSet<string> Intouchables = new(StringComparer.OrdinalIgnoreCase) { "svchost", "lsass", "services", "wininit", "winlogon", "csrss", "smss", "MsMpEng", "NisSrv", "SecurityHealthService", "avp", "audiodg", "dwm", "spoolsv", "vgc", "BEService", "EasyAntiCheat" };
    public static bool Relancable(Spectre s) => !Intouchables.Contains(s.Nom) && (s.Service != null || !AutoPlanner.IsVital(s.Nom) || s.Nom.StartsWith("Discord", StringComparison.OrdinalIgnoreCase));

    // ---------------- remèdes ----------------
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr h, int c, void* b, int l, out int r);
    /// <summary>Ligne de commande d'un programme ouvert, pour le relancer à l'identique.</summary>
    public static string? Commande(int pid)
    {
        var h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid); if (h == IntPtr.Zero) return null;
        try { var b = new byte[70000]; fixed (byte* p = b) return NtQueryInformationProcess(h, 60, p, b.Length, out _) == 0 && *(ushort*)p > 0 ? new string(*(char**)(p + 8), 0, *(ushort*)p / 2) : null; } finally { Native.CloseHandle(h); }
    }

    /// <summary>Relance le coupable, et lui seul. Renvoie ce qui a été rendu, en poignées ou en octets.</summary>
    public static (bool ok, double rendu, string message) Relancer(Spectre s, ProcessTable table)
    {
        table.Refresh(); if (!table.Current.TryGetValue(s.Pid, out var p) || p.Created != s.Cree) return (true, 0, $"{s.Nom} s'est déjà arrêté."); int avant = Memoire.Lire().Poignees; long mem = Memoire.Lire().Engagee;
        if (s.Service != null)
        {
            if (!Native.IsAdmin) throw new UnauthorizedAccessException(); var id = s.Service.Replace("'", "''");
            var (c, o) = Shell.Run("powershell.exe", $"-NoProfile -NonInteractive -Command \"Restart-Service -Name '{id}' -Force -ErrorAction Stop; (Get-Service -Name '{id}').Status\"", 45000);
            if (c != 0) return (false, 0, $"Windows n'a pas voulu relancer {s.ServiceNom}. {o.Split('\n')[0].Trim()}");
        }
        else
        {
            var racine = p; while (table.Current.TryGetValue(racine.Parent, out var par) && par.Name.Equals(racine.Name, StringComparison.OrdinalIgnoreCase) && par.Created <= racine.Created) racine = par;
            var cmd = Commande(racine.Pid); if (string.IsNullOrEmpty(cmd)) return (false, 0, $"Impossible de savoir comment relancer {s.Nom}. Ferme-le puis rouvre-le."); var fam = ProcessTable.Family(table.Current, racine.Pid).Where(x => table.Current[x].Name.Equals(racine.Name, StringComparison.OrdinalIgnoreCase)).ToHashSet();
            Fenetres.Fermer(fam); var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 4000 && fam.Any(Vit)) Thread.Sleep(80);
            foreach (var x in fam) try { using var q = Process.GetProcessById(x); if (q.StartTime.ToFileTime() == table.Current[x].Created) { q.Kill(); q.WaitForExit(2000); } } catch { }
            if (Mue.Lancer(cmd) == 0) return (false, 0, $"{s.Nom} est fermé mais n'a pas pu être rouvert. Rouvre-le à la main.");
        }
        Thread.Sleep(1200); var m = Memoire.Lire(); return (true, s.Memoire ? Math.Max(0, mem - m.Engagee) : Math.Max(0, avant - m.Poignees), $"{AppList.NiceName(s.Nom, "")} est reparti à neuf.");
    }
    static bool Vit(int pid) { try { using var p = Process.GetProcessById(pid); return !p.HasExited; } catch { return false; } }

    // ---------------- oubliés ----------------
    /// <summary>Outils laissés derrière : leur programme d'origine est fermé, ils n'ont aucune fenêtre, même cachée, et ils consomment encore.</summary>
    public static List<ProcInfo> Oublies(IReadOnlyDictionary<int, ProcInfo> procs, ISet<int> fenetres, int session, long maintenant)
    {
        var enfants = procs.Values.ToLookup(p => p.Parent); bool Seul(ProcInfo p) => !fenetres.Contains(p.Pid) && enfants[p.Pid].Where(k => k.Created >= p.Created).All(Seul);
        return procs.Values.Where(p => p.Pid > 4 && p.Session == session && !AutoPlanner.IsVital(p.Name) && maintenant - p.Created > 36_000_000_000L && (!procs.TryGetValue(p.Parent, out var par) || par.Created > p.Created) && (p.Engage > 60L << 20 || p.CpuAvg > .2) && Seul(p)).OrderByDescending(p => p.CpuAvg * 1e8 + p.Engage).ToList();
    }
}
