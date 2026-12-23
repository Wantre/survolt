using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Survolt.Core;

/// <summary>
/// Mue : l'explorateur, la barre des tâches et le menu Démarrer s'alourdissent au fil des jours. Survolt les ferme proprement,
/// les relance neufs et rouvre les dossiers que tu avais laissés ouverts. Tes applis ne bougent pas.
/// </summary>
public static unsafe class Mue
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string cls, string? nom);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool InitializeProcThreadAttributeList(IntPtr l, int n, int f, ref nint taille);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool UpdateProcThreadAttribute(IntPtr l, uint f, nint a, void* v, nint n, IntPtr p, IntPtr r);
    [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr l);
    [StructLayout(LayoutKind.Sequential)] struct SIX { public int cb; public IntPtr r, desktop, title; public int x, y, xs, ys, xc, yc, fill, flags; public short show, cr2; public IntPtr r2, i, o, e, attr; }
    [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr hp, ht; public int pid, tid; }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcessW(string? app, StringBuilder cmd, IntPtr a, IntPtr b, bool inherit, uint flags, IntPtr env, string? dir, ref SIX si, out PI pi);
    [DllImport("userenv.dll", SetLastError = true)] static extern bool CreateEnvironmentBlock(out IntPtr env, IntPtr token, bool inherit);
    [DllImport("userenv.dll")] static extern bool DestroyEnvironmentBlock(IntPtr env);

    [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(IntPtr t, int c, void* b, int n, out int r);
    [DllImport("advapi32.dll")] static extern bool InitializeSecurityDescriptor(void* sd, int rev);
    [DllImport("advapi32.dll")] static extern bool SetSecurityDescriptorDacl(void* sd, bool la, IntPtr acl, bool defaut);
    [StructLayout(LayoutKind.Sequential)] struct SA { public int n; public void* sd; public int herite; }

    static int Lanceur() { int s = Process.GetCurrentProcess().SessionId; foreach (var n in new[] { "sihost", "explorer", "taskhostw" }) if (Process.GetProcessesByName(n).FirstOrDefault(p => p.SessionId == s) is { } p) return p.Id; return 0; }

    /// <summary>
    /// Lance un programme comme si Windows le lançait lui-même : droits normaux et variables de l'utilisateur, jamais les nôtres.
    /// Un explorateur né de Survolt en administrateur donnerait ces droits à tout ce que tu ouvres ensuite.
    /// </summary>
    public static int Lancer(string commande, params (string nom, string valeur)[] variables) => Lancer(commande, false, variables);
    public static int Lancer(string commande, bool cache, (string nom, string valeur)[] variables)
    {
        int pere = Lanceur(); if (pere == 0) return 0; var h = Native.OpenProcess(0x0080 | Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pere); if (h == IntPtr.Zero) return 0; IntPtr env = 0, tok = 0, liste = 0, bloc = 0, bureau = 0, droits = 0;
        try
        {
            if (!Native.OpenProcessToken(h, 0x000A, out tok) || !CreateEnvironmentBlock(out env, tok, false)) return 0;
            var d = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase); for (char* c = (char*)env; *c != 0;) { var l = new string(c); c += l.Length + 1; int k = l.IndexOf('=', 1); if (k > 0) d[l[..k]] = l[(k + 1)..]; }
            foreach (var (n, v) in variables) { d.Remove(n); d[n] = v; } bloc = Marshal.StringToHGlobalUni(string.Concat(d.Select(x => $"{x.Key}={x.Value}\0")) + "\0");
            nint t = 0; InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref t); liste = Marshal.AllocHGlobal(t); if (!InitializeProcThreadAttributeList(liste, 1, 0, ref t)) return 0; IntPtr hp = h; if (!UpdateProcThreadAttribute(liste, 0, 0x20000, &hp, sizeof(IntPtr), 0, 0)) return 0;
            bureau = Marshal.StringToHGlobalUni(@"winsta0\default"); var si = new SIX { cb = sizeof(SIX), desktop = bureau, attr = liste };
            // Sans cela, un explorateur lancé depuis Survolt en administrateur resterait fermé aux applis ordinaires qui dialoguent avec lui
            var sd = stackalloc byte[64]; var sa = new SA { n = sizeof(SA), sd = sd }; GetTokenInformation(tok, 6, null, 0, out int nd); bool ouvert = false; if (nd > 0) { droits = Marshal.AllocHGlobal(nd); ouvert = GetTokenInformation(tok, 6, (void*)droits, nd, out _) && *(IntPtr*)droits != 0 && InitializeSecurityDescriptor(sd, 1) && SetSecurityDescriptorDacl(sd, true, *(IntPtr*)droits, false); }
            if (!CreateProcessW(null, new StringBuilder(commande), ouvert ? (IntPtr)(&sa) : 0, ouvert ? (IntPtr)(&sa) : 0, false, 0x00080400u | (cache ? 0x08000000u : 0x10u), bloc, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ref si, out var pi)) { Log.Write($"Lancement de {commande} : erreur {Marshal.GetLastWin32Error()}"); return 0; }
            Native.CloseHandle(pi.hp); Native.CloseHandle(pi.ht); return pi.pid;
        }
        finally { if (liste != 0) { DeleteProcThreadAttributeList(liste); Marshal.FreeHGlobal(liste); } if (bloc != 0) Marshal.FreeHGlobal(bloc); if (bureau != 0) Marshal.FreeHGlobal(bureau); if (droits != 0) Marshal.FreeHGlobal(droits); if (env != 0) DestroyEnvironmentBlock(env); if (tok != 0) Native.CloseHandle(tok); Native.CloseHandle(h); }
    }

    /// <summary>Dossiers ouverts dans l'explorateur, pour les retrouver après.</summary>
    public static List<string> DossiersOuverts()
    {
        var l = new List<string>();
        try
        {
            dynamic? sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!; dynamic? w = sh?.Windows(); int n = w?.Count ?? 0;
            for (int i = 0; i < n; i++) try { dynamic? f = w!.Item(i); if (f == null || ((string?)f!.FullName)?.EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase) != true) continue; string? c = f!.Document.Folder.Self.Path; if (!string.IsNullOrEmpty(c)) l.Add(c); } catch { }
        }
        catch (Exception e) { Log.Write("Dossiers ouverts : " + e.Message); }
        return l;
    }

    static bool Barre => FindWindowW("Shell_TrayWnd", null) != IntPtr.Zero;
    static bool Attendre(Func<bool> f, int ms) { var c = Stopwatch.StartNew(); while (c.ElapsedMilliseconds < ms) { if (f()) return true; Thread.Sleep(60); } return f(); }
    /// <summary>Le processus qui porte la barre des tâches.</summary>
    public static int PidBureau { get { var h = FindWindowW("Shell_TrayWnd", null); if (h == IntPtr.Zero) return 0; Native.GetWindowThreadProcessId(h, out int p); return p; } }

    public sealed record Resultat(bool Ok, bool DictionnaireNeuf, int Dossiers, double Secondes, int PoigneesAvant, long MemoireAvant);

    /// <summary>Relance le bureau. Avec une écriture (voir Dictionnaire), il repart avec un dictionnaire de propriétés sain. La barre des tâches revient toujours, même si une étape échoue.</summary>
    public static Resultat Faire(string? ecriture, bool rouvrir = true)
    {
        // Relancer l'explorateur couperait une copie en route : on refuse plutôt que d'abîmer un fichier
        if (CopieEnCours) throw new InvalidOperationException("Une copie de fichiers est en cours. Attends qu'elle se termine, puis recommence.");
        // Les dossiers rouverts passent par un explorateur que Windows lance lui-même : il lui faut la même écriture
        Dictionnaire.Repandre(ecriture); var chrono = Stopwatch.StartNew(); var dossiers = rouvrir ? DossiersOuverts() : []; int pid = PidBureau, poignees = 0; long mem = 0;
        try { using var p = Process.GetProcessById(pid); poignees = p.HandleCount; mem = p.PrivateMemorySize64; } catch { }
        // Demande de départ officielle, celle du menu caché de la barre des tâches : Windows ne relance pas l'explorateur dans notre dos
        bool poli = false; if (pid != 0) { PostMessageW(FindWindowW("Shell_TrayWnd", null), 0x5B4, 0, 0); poli = Attendre(() => !Barre || !Vivant(pid), 5000); if (poli) Attendre(() => !Vivant(pid), 1500); }
        if (!poli && pid != 0) { Log.Write("Mue : l'explorateur n'a pas répondu, arrêt direct"); try { Arreter(pid); } catch { } }
        // Les autres fenêtres de l'explorateur portent le même dictionnaire abîmé
        int s = Process.GetCurrentProcess().SessionId; foreach (var p in Process.GetProcessesByName("explorer").Where(p => p.SessionId == s && p.Id != PidBureau)) using (p) try { Arreter(p.Id); } catch { }
        foreach (var n in new[] { "StartMenuExperienceHost", "SearchHost", "ShellExperienceHost" }) foreach (var p in Process.GetProcessesByName(n).Where(p => p.SessionId == s)) using (p) try { p.Kill(); } catch { }
        bool neuf = ecriture != null; var det = ("ProgramData", ecriture ?? ""); bool detour = false; var exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        if (!Barre) detour = (neuf ? Lancer(exe, det) : Lancer(exe)) != 0 && neuf;
        bool la = Attendre(() => Barre, 12000); if (!la) { Log.Write("Mue : retour par le chemin ordinaire"); detour = false; if (Lancer(exe) == 0) Shell.Open(exe); la = Attendre(() => Barre, 15000); }
        if (la && dossiers.Count > 0) { Thread.Sleep(900); foreach (var d in dossiers.Distinct().Take(12)) { if (Lancer($"\"{exe}\" \"{(d.StartsWith("::") ? "shell:" + d : d)}\"", neuf ? [det] : []) == 0) Shell.Open(d); Thread.Sleep(120); } }
        Log.Write($"Mue : barre {(la ? "revenue" : "absente")} en {chrono.Elapsed.TotalSeconds:0.0} s, {dossiers.Count} dossiers rouverts{(detour ? ", dictionnaire neuf" : "")}");
        return new(la, detour, dossiers.Count, chrono.Elapsed.TotalSeconds, poignees, mem);
    }
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint code);
    /// <summary>Le code 1 dit à Windows que l'arrêt est voulu : il ne relance pas l'explorateur de son côté pendant que nous le faisons.</summary>
    static void Arreter(int pid) { var h = Native.OpenProcess(0x100001, false, pid); if (h == IntPtr.Zero) return; try { TerminateProcess(h, 1); } finally { Native.CloseHandle(h); } Attendre(() => !Vivant(pid), 3000); }
    /// <summary>Fenêtre de progression de l'explorateur : copie, déplacement ou suppression.</summary>
    public static bool CopieEnCours { get { var h = FindWindowW("OperationStatusWindow", null); return h != 0 && Native.IsWindowVisible(h); } }
    static bool Vivant(int pid) { try { using var p = Process.GetProcessById(pid); return !p.HasExited; } catch (ArgumentException) { return false; } catch { return true; } }
}
