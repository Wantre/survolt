using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Survolt.Core;

public sealed class AppGroup
{
    public string Nom = "", Exe = "", Path = "";
    public int Count; public long Ram; public double Cpu, Io, Gpu;
    public List<int> Pids = [];
    public Lane Lane; public AppRule Rule; public bool Vital;
}

public static class AppList
{
    static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Nom lisible d'un programme, tiré de son fichier.</summary>
    public static string NiceName(string exe, string path)
    {
        lock (Names)
        {
            if (Names.TryGetValue(exe, out var n)) return n;
            n = exe.ToLowerInvariant() switch
            {
                "dwm" => "Affichage de Windows", "winlogon" => "Ouverture de session", "csrss" => "Cœur de Windows", "fontdrvhost" => "Polices de Windows", "searchhost" => "Recherche Windows",
                "shellexperiencehost" or "startmenuexperiencehost" => "Menu Démarrer", "taskmgr" => "Gestionnaire des tâches", "runtimebroker" => "Autorisations des applis", "textinputhost" => "Clavier de Windows", "sihost" => "Bureau de Windows", _ => exe,
            };
            if (n != exe) return Names[exe] = n;
            try { if (path.Length > 0 && File.Exists(path)) { var d = FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim(); if (!string.IsNullOrEmpty(d) && d.Length is > 1 and < 48) n = d; } } catch { }
            return Names[exe] = n;
        }
    }

    public static List<AppGroup> Build(ProcessTable t, IReadOnlyDictionary<int, double> gpu, IReadOnlyCollection<Touched> touched, Func<string, AppRule> rule, int session)
    {
        if (Exemple.Actif) return Exemple.Programmes();
        var lanes = touched.ToDictionary(x => x.Pid, x => x.Lane);
        return t.Current.Values.Where(p => p.Pid > 4 && p.Session == session).GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).Select(g =>
        {
            var first = g.OrderBy(p => p.Created).First(); var path = t.PathOf(first) ?? "";
            return new AppGroup
            {
                Exe = g.Key, Path = path, Nom = NiceName(g.Key, path), Count = g.Count(), Pids = g.Select(p => p.Pid).ToList(),
                Ram = g.Sum(p => p.PrivateSet), Cpu = g.Sum(p => p.CpuAvg), Io = g.Sum(p => p.IoBytesPerSec), Gpu = g.Sum(p => gpu.GetValueOrDefault(p.Pid)),
                Lane = g.Select(p => lanes.GetValueOrDefault(p.Pid)).Max(), Rule = rule(g.Key), Vital = AutoPlanner.IsVital(g.Key),
            };
        }).ToList();
    }

    /// <summary>Ferme proprement (comme un clic sur la croix), puis force si l'appli ne répond pas.</summary>
    public static async Task<bool> Close(AppGroup g)
    {
        var ps = g.Pids.Select(id => { try { return Process.GetProcessById(id); } catch { return null; } }).Where(p => p != null && p.ProcessName.Equals(g.Exe, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var p in ps) try { p!.CloseMainWindow(); } catch { }
        for (int i = 0; i < 12 && ps.Any(p => !Done(p!)); i++) await Task.Delay(250);
        foreach (var p in ps.Where(p => !Done(p!))) try { p!.Kill(); } catch (Exception e) { Log.Write($"Fermeture de {g.Nom} : {e.Message}"); }
        await Task.Delay(200);
        return ps.All(p => Done(p!));
        static bool Done(Process p) { try { return p.HasExited; } catch { return false; } }
    }
}

public sealed class StartupItem
{
    public string Nom = "", Commande = "", Exe = "", Source = "";
    public bool Actif, Admin;
    public string Key = "", ValueName = "";       // StartupApproved
    public string? TaskPath;
    public long Ram; public double Cpu;            // poids actuel du programme, s'il tourne
    public string? Conseil;
}

/// <summary>Programmes lancés avec Windows. Même mécanisme que le Gestionnaire des tâches : rien n'est supprimé.</summary>
public static class Startup
{
    const string Cv = @"\Software\Microsoft\Windows\CurrentVersion\";
    const string Appr = Cv + @"Explorer\StartupApproved\";

    static readonly (Regex re, string txt)[] Hints =
    [
        (new("SecurityHealth", RegexOptions.IgnoreCase), "Icône de l'antivirus Windows. À garder."),
        (new("RtkAud|Realtek", RegexOptions.IgnoreCase), "Son de la carte mère. À garder."),
        (new("Steam|Epic|Ubisoft|EADM|GalaxyClient|Battle", RegexOptions.IgnoreCase), "Un lanceur de jeux s'ouvre très bien quand tu en as besoin."),
        (new("Roblox", RegexOptions.IgnoreCase), "Roblox se lance depuis le site. Inutile au démarrage."),
        (new("Docker", RegexOptions.IgnoreCase), "Très lourd. À lancer seulement quand tu développes."),
        (new("Java.*Update|SunJava", RegexOptions.IgnoreCase), "Simple vérificateur de mises à jour. Inutile en permanence."),
        (new("BlueStacks|Overwolf", RegexOptions.IgnoreCase), "Tourne en permanence pour rien si tu ne t'en sers pas tous les jours."),
        (new("OneDrive", RegexOptions.IgnoreCase), "À garder seulement si tu synchronises des fichiers."),
        (new("Discord|Spotify", RegexOptions.IgnoreCase), "Confort. Le démarrage sera plus rapide sans."),
        (new("VPN", RegexOptions.IgnoreCase), "À garder si tu veux être protégé dès l'allumage."),
    ];

    static readonly Regex Hotes = new("^(pythonw?|javaw?|powershell|pwsh|cmd|node|wscript|cscript|rundll32|explorer|conhost|mshta)$", RegexOptions.IgnoreCase);

    public static List<StartupItem> Scan(IEnumerable<ProcInfo> procs)
    {
        if (Exemple.Actif) return Exemple.Demarrage();
        var res = new List<StartupItem>();
        void Run(string hive, string run, string appr, string src, bool admin)
        {
            var path = hive + run;
            foreach (var n in Reg.ValueNames(path).Where(n => n.Length > 0 && n != "Survolt"))
            {
                var cmd = Reg.Text(path, n) ?? ""; if (cmd.Length == 0) continue;
                res.Add(new() { Nom = n, Commande = cmd, Exe = ExeOf(cmd), Source = src, Admin = admin, Key = hive + Appr + appr, ValueName = n, Actif = IsOn(hive + Appr + appr, n) });
            }
        }
        Run("HKCU", Cv + "Run", "Run", "Ton compte", false);
        Run("HKLM", Cv + "Run", "Run", "Tous les comptes", true);
        Run("HKLM", @"\Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32", "Tous les comptes", true);
        foreach (var (dir, hive, admin) in new[] { (Environment.GetFolderPath(Environment.SpecialFolder.Startup), "HKCU", false), (Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "HKLM", true) })
            if (Directory.Exists(dir))
                foreach (var f in Directory.EnumerateFiles(dir).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
                    res.Add(new() { Nom = Path.GetFileNameWithoutExtension(f), Commande = f, Exe = f, Source = "Dossier Démarrage", Admin = admin, Key = hive + Appr + "StartupFolder", ValueName = Path.GetFileName(f), Actif = IsOn(hive + Appr + "StartupFolder", Path.GetFileName(f)) });
        try { res.AddRange(Tasks()); } catch (Exception e) { Log.Write("Tâches planifiées : " + e.Message); }

        var byName = procs.ToLookup(p => p.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var i in res)
        {
            var exe = Path.GetFileNameWithoutExtension(i.Exe);
            // Discord, Teams et d'autres passent par Update.exe : on retrouve le vrai programme dans la commande
            if (exe.Equals("Update", StringComparison.OrdinalIgnoreCase) && Regex.Match(i.Commande, @"--processStart\s+""?([^""\s]+)\.exe", RegexOptions.IgnoreCase) is { Success: true } m) exe = m.Groups[1].Value;
            // python, java, powershell… servent à plusieurs programmes : leur total ne dirait rien de celui-ci
            if (!Hotes.IsMatch(exe)) { i.Ram = byName[exe].Sum(p => p.PrivateSet); i.Cpu = byName[exe].Sum(p => p.CpuAvg); }
            i.Conseil = Hints.FirstOrDefault(h => h.re.IsMatch(i.Nom + " " + i.Commande)).txt;
            i.Nom = Regex.Replace(i.Nom, @"^(electron\.app\.|com\.|app\.)|\.App\.\d+$|PlayerBeta$", "");
        }
        return res.OrderByDescending(i => i.Actif).ThenByDescending(i => i.Ram).ThenBy(i => i.Nom).ToList();
    }

    public static string ExeOf(string cmd)
    {
        cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
        if (cmd.StartsWith('"')) { int e = cmd.IndexOf('"', 1); return e > 0 ? cmd[1..e] : cmd.Trim('"'); }
        int x = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); return x > 0 ? cmd[..(x + 4)] : cmd.Split(' ')[0];
    }

    /// <summary>Octet pair = autorisé, impair = coupé (convention du Gestionnaire des tâches).</summary>
    public static bool IsOn(string key, string name) => Reg.Text(key, name) is not { Length: >= 2 } t || (Convert.ToByte(t[..2], 16) & 1) == 0;

    public static void Set(StartupItem i, bool on)
    {
        if (i.Admin && !Native.IsAdmin) throw new UnauthorizedAccessException("Ce programme est installé pour tous les comptes : il faut les droits administrateur.");
        if (i.TaskPath != null)
        {
            dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!; s.Connect();
            s.GetFolder("\\").GetTask(i.TaskPath).Enabled = on;
        }
        else
        {
            var b = new byte[12]; b[0] = (byte)(on ? 2 : 3);
            if (!on) BitConverter.GetBytes(DateTime.Now.ToFileTime()).CopyTo(b, 4);
            Reg.Write(i.Key, i.ValueName, new RegData(Microsoft.Win32.RegistryValueKind.Binary, Convert.ToHexString(b)));
        }
        i.Actif = on; Log.Write($"Démarrage de {i.Nom} : {(on ? "activé" : "coupé")}");
    }

    static IEnumerable<StartupItem> Tasks()
    {
        dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!; s.Connect();
        var res = new List<StartupItem>(); var q = new Queue<dynamic>(); q.Enqueue(s.GetFolder("\\"));
        while (q.Count > 0)
        {
            dynamic f = q.Dequeue(); string fp = f.Path;
            if (fp.StartsWith(@"\Microsoft", StringComparison.OrdinalIgnoreCase)) continue;
            foreach (dynamic sub in f.GetFolders(0)) q.Enqueue(sub);
            foreach (dynamic t in f.GetTasks(1))
            {
                try
                {
                    string name = t.Name;
                    dynamic def = t.Definition; bool logon = false;
                    foreach (dynamic tr in def.Triggers) if ((int)tr.Type is 8 or 9) logon = true;
                    if (!logon) continue;
                    string cmd = ""; foreach (dynamic a in def.Actions) if ((int)a.Type == 0) { cmd = (string)a.Path + " " + (string)(a.Arguments ?? ""); break; }
                    res.Add(new() { Nom = Regex.Replace(name, @"[_-]?\{?[0-9A-F-]{20,}\}?$|S-1-5-[\d-]+", ""), Commande = cmd.Trim(), Exe = ExeOf(cmd), Source = "Tâche planifiée", Actif = (bool)t.Enabled, Admin = (int)def.Principal.RunLevel == 1, TaskPath = (string)t.Path });
                }
                catch { }
            }
        }
        return res;
    }
}

/// <summary>
/// Lancement de Survolt avec Windows, sans droits administrateur : le pilote automatique n'en a pas besoin,
/// et un programme portable qui démarrerait seul en administrateur serait une porte ouverte aux virus.
/// </summary>
public static class SelfStart
{
    const string Run = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run";
    public static string Command => $"\"{Environment.ProcessPath}\" --reduit";
    public static bool Enabled => string.Equals(Reg.Text(Run, "Survolt"), Command, StringComparison.OrdinalIgnoreCase);
    public static void Set(bool on) => Reg.Write(Run, "Survolt", on ? RegData.Sz(Command) : null);
}
