using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace Survolt.Core;

public enum Genre { Commun, Perso }
/// <summary>Ce que l'utilisateur a choisi avant d'installer, et pour qui : l'installation peut tourner sous un autre compte administrateur.</summary>
public sealed record Choix(Genre Genre = Genre.Commun, bool Demarrage = true, bool Bureau = true, bool Majs = true, bool Ronde = true, bool Examen = true, bool AFond = false)
{
    public string Donnees { get; init; } = Installation.Donnees; public string Ecran { get; init; } = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); public string Compte { get; init; } = WindowsIdentity.GetCurrent().User!.Value; public int Parent { get; init; }
    public string[] Arguments() => ["--installer", "--silencieux", Genre == Genre.Commun ? "--commun" : "--perso", $"--options={(Demarrage ? "d" : "")}{(Bureau ? "b" : "")}{(Majs ? "m" : "")}{(Ronde ? "r" : "")}{(Examen ? "e" : "")}{(AFond ? "f" : "")}", "--donnees=" + Donnees, "--ecran=" + Ecran, "--compte=" + Compte, "--parent=" + Environment.ProcessId];
    public static Choix Lire(string[] a)
    {
        string? V(string n) => a.FirstOrDefault(x => x.StartsWith($"--{n}=", StringComparison.Ordinal))?[(n.Length + 3)..]; var d = new Choix(); var o = V("options") ?? "dbmre";
        return new Choix(a.Contains("--perso") ? Genre.Perso : Genre.Commun, o.Contains('d'), o.Contains('b'), o.Contains('m'), o.Contains('r'), o.Contains('e'), o.Contains('f')) { Donnees = V("donnees") is { Length: > 3 } x ? x : d.Donnees, Ecran = V("ecran") is { Length: > 3 } e ? e : d.Ecran, Compte = V("compte") is { } c && c.StartsWith("S-1-", StringComparison.Ordinal) ? c : d.Compte, Parent = int.TryParse(V("parent"), out var p) ? p : 0 };
    }
}

/// <summary>
/// Installer Survolt pour de bon : un dossier protégé, un raccourci, une place dans la liste des applications, un démarrage avec Windows.
/// L'exe est le même que la version portable. Une fiche posée à côté de lui dit qu'il est installé, et ses données vont alors dans le profil.
/// </summary>
public static class Installation
{
    public const string Exe = "Survolt.exe", Ancien = "Survolt.ancien.exe", Neuf = "Survolt.neuf.exe", FicheNom = "installation.json", Tache = "Survolt"; const string Arp = @"\Software\Microsoft\Windows\CurrentVersion\Uninstall\Survolt", Lancement = @"\Software\Microsoft\Windows\CurrentVersion\Run";
    public sealed class Fiche { public string Version { get; set; } = ""; public DateTime Quand { get; set; } public Genre Genre { get; set; } }

    /// <summary>Pour les tests : tout se pose sous ce dossier, et rien ne touche au vrai Windows.</summary>
    internal static string? Labo; static string Ruche => Labo == null ? "" : @"\Software\Survolt-essai";
    static string Run => "HKCU" + Ruche + Lancement;
    static string Dossier_(Environment.SpecialFolder f) => Labo == null ? Environment.GetFolderPath(f) : Path.Combine(Labo, f.ToString());
    public static string Donnees => Path.Combine(Dossier_(Environment.SpecialFolder.LocalApplicationData), "Survolt");
    public static string Dossier(Genre g) => g == Genre.Commun ? Path.Combine(Dossier_(Environment.SpecialFolder.ProgramFiles), "Survolt") : Path.Combine(Dossier_(Environment.SpecialFolder.LocalApplicationData), "Programs", "Survolt");
    public static string Ici => Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
    /// <summary>L'exe en marche est la version installée, pas une copie portable.</summary>
    public static bool Installe => File.Exists(Path.Combine(Ici, FicheNom));
    /// <summary>Dossier où seul un administrateur peut écrire : un programme malveillant ne peut pas y remplacer Survolt.</summary>
    public static bool Protege => Ici.StartsWith(Dossier_(Environment.SpecialFolder.ProgramFiles) + "\\", StringComparison.OrdinalIgnoreCase);
    public static Version VersionDe(string exe) { try { var v = FileVersionInfo.GetVersionInfo(exe); return new(v.FileMajorPart, v.FileMinorPart, v.FileBuildPart); } catch { return new(0, 0, 0); } }
    public static Version Actuelle => VersionDe(Environment.ProcessPath!);
    /// <summary>« 3.0 » plutôt que « 3.0.0 », « 3.0.1 » en entier.</summary>
    public static string Dire(Version v) => v.Build > 0 ? v.ToString(3) : v.ToString(2);
    public static (string exe, Version v, Genre g)? Trouver() { foreach (var g in new[] { Genre.Commun, Genre.Perso }) { var e = Path.Combine(Dossier(g), Exe); if (File.Exists(e) && File.Exists(Path.Combine(Dossier(g), FicheNom))) return (e, VersionDe(e), g); } return null; }

    // ---------------- poser ----------------
    /// <summary>Installe ou remplace. Renvoie l'exe installé. Demande les droits administrateur pour le dossier commun.</summary>
    public static string Poser(Choix c, string source, Action<string>? dire = null)
    {
        if (c.Genre == Genre.Commun && !Native.IsAdmin) throw new UnauthorizedAccessException("Il faut les droits administrateur pour installer Survolt dans les programmes."); var d = Dossier(c.Genre); var exe = Path.Combine(d, Exe); var neuf = Path.Combine(d, Neuf);
        dire?.Invoke("Copie du programme"); Directory.CreateDirectory(d); File.Copy(source, neuf, true); if (Empreinte(neuf) != Empreinte(source)) throw new IOException("La copie ne correspond pas à l'original.");
        dire?.Invoke("Fermeture des autres Survolt"); var laisses = Labo != null ? [] : Fermer(c.Parent); laisses.Insert(0, Path.Combine(Path.GetDirectoryName(source)!, "Survolt-donnees"));
        dire?.Invoke("Reprise de tes réglages"); int repris = Reprendre(laisses, c.Donnees); Preferer(c);
        Echanger(d); File.WriteAllText(Path.Combine(d, FicheNom), System.Text.Json.JsonSerializer.Serialize(new Fiche { Version = VersionDe(exe).ToString(3), Quand = DateTime.Now, Genre = c.Genre }));
        dire?.Invoke("Raccourcis et démarrage"); if (c.Genre == Genre.Commun && Directory.Exists(Dossier(Genre.Perso))) Retirer(Genre.Perso, false);
        Directory.CreateDirectory(Menu(c.Genre)); Raccourci(Path.Combine(Menu(c.Genre), "Survolt.lnk"), exe); var b = Path.Combine(c.Ecran, "Survolt.lnk"); if (c.Bureau) Raccourci(b, exe); else if (File.Exists(b)) File.Delete(b); Inscrire(c.Genre, exe); Demarrer(c.Demarrage, exe, c.Genre, c.Compte); return exe;
    }
    static string Menu(Genre g) => Dossier_(g == Genre.Commun ? Environment.SpecialFolder.CommonPrograms : Environment.SpecialFolder.Programs);
    public static string Empreinte(string f) { using var s = File.OpenRead(f); return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(s)); }
    /// <summary>L'exe en marche ne se remplace pas, mais il se renomme : l'ancien reste là jusqu'à ce que le nouveau ait fait ses preuves.</summary>
    public static void Echanger(string d)
    {
        string e = Path.Combine(d, Exe), n = Path.Combine(d, Neuf), a = Path.Combine(d, Ancien); if (!File.Exists(n)) throw new FileNotFoundException("La nouvelle version manque.", n); if (File.Exists(a)) try { File.Delete(a); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { File.Move(a, Path.Combine(d, $"Survolt.{DateTime.Now:HHmmss}.vieux.exe")); }
        if (File.Exists(e)) File.Move(e, a); try { File.Move(n, e); } catch { if (File.Exists(a) && !File.Exists(e)) File.Move(a, e); throw; }
    }
    public static void Revenir(string d) { string e = Path.Combine(d, Exe), a = Path.Combine(d, Ancien); if (!File.Exists(a)) return; if (File.Exists(e)) File.Delete(e); File.Move(a, e); }
    /// <summary>Les versions remplacées, une fois qu'elles ne tournent plus.</summary>
    public static bool Balayer(string d) { bool reste = false; foreach (var f in Directory.EnumerateFiles(d, "Survolt*.exe").Where(f => f.EndsWith(Ancien, StringComparison.OrdinalIgnoreCase) || f.EndsWith(".vieux.exe", StringComparison.OrdinalIgnoreCase))) try { File.Delete(f); } catch { reste = true; } return !reste; }

    /// <summary>Reprend les données des copies portables : la plus récente entière, et de toutes les autres ce qui permet de rendre le PC comme avant.</summary>
    public static int Reprendre(IEnumerable<string> dossiers, string vers)
    {
        static DateTime Age(string d) => new[] { "reglages.json", "systemes.json", "gains.json", "survolt.log" }.Select(f => Path.Combine(d, f)).Where(File.Exists).Select(File.GetLastWriteTime).DefaultIfEmpty(DateTime.MinValue).Max();
        var l = dossiers.Where(d => Directory.Exists(d) && !Path.GetFullPath(d).Equals(Path.GetFullPath(vers), StringComparison.OrdinalIgnoreCase)).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).Where(d => Age(d) > DateTime.MinValue).OrderByDescending(Age).ToList(); if (l.Count == 0) return 0; Directory.CreateDirectory(vers); int n = 0;
        if (!File.Exists(Path.Combine(vers, "reglages.json"))) { foreach (var f in Directory.EnumerateFiles(l[0])) { var nom = Path.GetFileName(f); if (nom.StartsWith("journal.json", StringComparison.OrdinalIgnoreCase) || nom is "montrer" or "ouvrir" || nom.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue; File.Copy(f, Path.Combine(vers, nom), true); n++; } foreach (var s in Directory.EnumerateDirectories(l[0])) Copier(s, Path.Combine(vers, Path.GetFileName(s))); }
        // Les journaux d'annulation sont réunis : pour une même valeur, l'origine la plus ancienne est la vraie
        static List<Change> Lire(string f) { try { return File.Exists(f) ? System.Text.Json.JsonSerializer.Deserialize<List<Change>>(File.ReadAllText(f)) ?? [] : []; } catch { return []; } }
        var tout = l.SelectMany(d => Lire(Path.Combine(d, "journal.json"))).Concat(Lire(Path.Combine(vers, "import-journal.json"))).GroupBy(c => (c.Kind, c.Target, c.Name)).Select(g => { var o = g.OrderBy(c => c.When).First(); o.New = g.OrderBy(c => c.When).Last().New; return o; }).OrderBy(c => c.When).ToList();
        if (tout.Count > 0) File.WriteAllText(Path.Combine(vers, "import-journal.json"), System.Text.Json.JsonSerializer.Serialize(tout)); return n;
    }
    static void Copier(string de, string vers) { Directory.CreateDirectory(vers); foreach (var f in Directory.EnumerateFiles(de)) File.Copy(f, Path.Combine(vers, Path.GetFileName(f)), true); foreach (var s in Directory.EnumerateDirectories(de)) Copier(s, Path.Combine(vers, Path.GetFileName(s))); }
    static void Preferer(Choix c)
    {
        var avant = Store.Dir; Store.Dir = c.Donnees; try { var r = Store.Load<Settings>("reglages.json"); r.MisesAJour = c.Majs; r.PremierDiagnostic = c.Examen; r.NiveauMax |= c.AFond; r.APoser = c.AFond ? ["energie.plan"] : []; Store.Save("reglages.json", r); var s = Store.Load<EtatSystemes>("systemes.json"); if (c.Ronde) s.Allumes.Add("ronde"); else s.Allumes.Remove("ronde"); Store.Save("systemes.json", s); } finally { Store.Dir = avant; }
    }

    // ---------------- fermer les autres ----------------
    [DllImport("user32.dll")] static extern bool EnumWindows(Func<IntPtr, IntPtr, bool> f, IntPtr p); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid); [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r);
    /// <summary>
    /// Ferme proprement chaque Survolt en marche, comme Windows le fait à l'extinction : chacun rend d'abord le PC à son état normal.
    /// Renvoie leurs dossiers de données. Celui qui ne répond pas est arrêté, et le prochain lancement répare derrière lui.
    /// </summary>
    public static List<string> Fermer(int sauf = 0)
    {
        var d = new List<string>(); var l = Process.GetProcessesByName("Survolt").Where(p => p.Id != Environment.ProcessId && p.Id != sauf).ToList(); foreach (var p in l) try { if (p.MainModule?.FileName is { } f) d.Add(Path.Combine(Path.GetDirectoryName(f)!, "Survolt-donnees")); } catch { }
        if (l.Count == 0) return d; var pids = l.Select(p => p.Id).ToHashSet(); EnumWindows((h, _) => { GetWindowThreadProcessId(h, out var pid); if (pids.Contains(pid)) SendMessageTimeoutW(h, 0x11, 0, 0, 2, 3000, out IntPtr _); return true; }, 0);
        var s = Stopwatch.StartNew(); foreach (var p in l) { try { if (!p.WaitForExit((int)Math.Max(200, 9000 - s.ElapsedMilliseconds))) { p.Kill(); p.WaitForExit(4000); } } catch { } if (!Fini(p)) throw new UnauthorizedAccessException("Un autre Survolt tourne avec les droits administrateur. Quitte-le depuis son icône près de l'horloge, ou accepte les droits administrateur."); } return d;
    }
    static bool Fini(Process p) { try { return p.HasExited; } catch { return false; } }

    // ---------------- raccourcis, liste des applications ----------------
    static void Raccourci(string lnk, string exe)
    {
        dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!; dynamic r = w.CreateShortcut(lnk); r.TargetPath = exe; r.WorkingDirectory = Path.GetDirectoryName(exe); r.Description = "Garde le PC rapide"; r.IconLocation = exe + ",0"; r.Save();
    }
    static void Inscrire(Genre g, string exe)
    {
        var k = (g == Genre.Commun ? "HKLM" : "HKCU") + Ruche + Arp; void S(string n, string v) => Reg.Write(k, n, RegData.Sz(v)); S("DisplayName", "Survolt"); S("DisplayVersion", VersionDe(exe).ToString(3)); S("Publisher", "Wantre"); S("DisplayIcon", exe); S("InstallLocation", Path.GetDirectoryName(exe)!); S("UninstallString", $"\"{exe}\" --desinstaller"); S("QuietUninstallString", $"\"{exe}\" --desinstaller --silencieux"); S("URLInfoAbout", MisesAJour.Site); S("InstallDate", $"{DateTime.Now:yyyyMMdd}");
        Reg.Write(k, "EstimatedSize", RegData.Dword((uint)(new FileInfo(exe).Length >> 10))); Reg.Write(k, "NoModify", RegData.Dword(1)); Reg.Write(k, "NoRepair", RegData.Dword(1));
    }
    /// <summary>Après une mise à jour, la liste des applications de Windows montre la bonne version.</summary>
    public static void Rafraichir() { if (!Installe) return; try { Inscrire(Protege ? Genre.Commun : Genre.Perso, Environment.ProcessPath!); } catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException) { } }

    // ---------------- démarrage avec Windows ----------------
    static dynamic Planificateur() { dynamic s = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")!)!; s.Connect(); return s; }
    static dynamic? Ma() { try { return Planificateur().GetFolder("\\").GetTask(Tache); } catch { return null; } }
    /// <summary>La tâche existe et lance bien cet exe : elle donne tous les droits sans question, parce que le dossier est protégé.</summary>
    public static bool Tachee(string exe) { try { return Ma() is { } t && (bool)t.Enabled && Execute(t).Equals(exe, StringComparison.OrdinalIgnoreCase); } catch { return false; } }
    static string Execute(dynamic t) { foreach (dynamic a in t.Definition.Actions) if ((int)a.Type == 0) return ((string)a.Path).Trim('"'); return ""; }
    /// <summary>Lancer par la tâche : pas de question à chaque ouverture. Faux si Windows refuse.</summary>
    public static bool Ouvrir(string exe) { try { if (!Tachee(exe)) return false; Ma()!.Run(null); return true; } catch (Exception e) { Log.Write("Ouverture par la tâche : " + e.Message); return false; } }

    public static string Xml(string exe, string sid, bool avecWindows) => $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.4" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo><Description>Lance Survolt, réduit près de l'horloge.</Description></RegistrationInfo>
          <Triggers><LogonTrigger><Enabled>{(avecWindows ? "true" : "false")}</Enabled><UserId>{sid}</UserId><Delay>PT4S</Delay></LogonTrigger></Triggers>
          <Principals><Principal id="A"><UserId>{sid}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
          <Settings><MultipleInstancesPolicy>Parallel</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><AllowHardTerminate>true</AllowHardTerminate><IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd></IdleSettings><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>
          <Actions Context="A"><Exec><Command>{System.Security.SecurityElement.Escape(exe)}</Command><Arguments>--reduit</Arguments></Exec></Actions>
        </Task>
        """;
    /// <summary>Dossier protégé : une tâche avec tous les droits, que ce compte peut lancer. Sinon, une ligne de démarrage ordinaire, sans droits de plus.</summary>
    public static void Demarrer(bool avec, string exe, Genre g, string sid)
    {
        if (g == Genre.Commun) { Planificateur().GetFolder("\\").RegisterTask(Tache, Xml(exe, sid, avec), 6, null, null, 3, $"D:P(A;;FA;;;SY)(A;;FA;;;BA)(A;;GRGX;;;{sid})"); if (Reg.Text(Run, "Survolt") != null) Reg.Write(Run, "Survolt", null); }
        else Reg.Write(Run, "Survolt", avec ? RegData.Sz($"\"{exe}\" --reduit") : null);
    }
    public static bool AvecWindows
    {
        get { if (!(Installe && Protege)) return Reg.Text(Run, "Survolt") is { } r && r.Equals($"\"{Environment.ProcessPath}\" --reduit", StringComparison.OrdinalIgnoreCase); try { if (Ma() is { } t) foreach (dynamic x in t.Definition.Triggers) if ((int)x.Type == 9) return (bool)x.Enabled && (bool)t.Enabled; } catch { } return false; }
        set { if (Installe && Protege) { if (!Native.IsAdmin) throw new UnauthorizedAccessException("Ce réglage demande les droits administrateur."); Demarrer(value, Environment.ProcessPath!, Genre.Commun, WindowsIdentity.GetCurrent().User!.Value); } else Demarrer(value, Environment.ProcessPath!, Genre.Perso, ""); }
    }

    // ---------------- retirer ----------------
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileExW(string a, string? b, uint f);
    /// <summary>Retire seulement les fichiers que Survolt a posés, un par un, puis le dossier s'il est vide.</summary>
    public static void Retirer(Genre g, bool dernier = true)
    {
        var d = Dossier(g); if (!File.Exists(Path.Combine(d, FicheNom))) return; var exe = Path.Combine(d, Exe); var lnk = Path.Combine(Menu(g), "Survolt.lnk"); if (File.Exists(lnk)) File.Delete(lnk); if (dernier) { var b = Path.Combine(Dossier_(Environment.SpecialFolder.DesktopDirectory), "Survolt.lnk"); if (File.Exists(b)) File.Delete(b); }
        if (g == Genre.Commun) try { Planificateur().GetFolder("\\").DeleteTask(Tache, 0); } catch (Exception e) { Log.Write("Tâche de démarrage : " + e.Message); } if (Reg.Text(Run, "Survolt")?.Contains(d, StringComparison.OrdinalIgnoreCase) == true) Reg.Write(Run, "Survolt", null); Reg.DeleteTree((g == Genre.Commun ? "HKLM" : "HKCU") + Ruche + Arp);
        foreach (var f in Directory.EnumerateFiles(d, "Survolt*.exe").Append(Path.Combine(d, FicheNom)).Where(f => !f.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))) File.Delete(f);
        if (!exe.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) { if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); return; }
        // Un programme ne peut pas effacer son propre fichier : une petite commande le fait deux secondes après sa fermeture
        Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), $"/d /c ping -n 4 127.0.0.1 >nul & del /q \"{exe}\" & rmdir \"{d}\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory });
    }
    /// <summary>Les données du profil, seulement si ce dossier est bien le nôtre.</summary>
    public static void EffacerDonnees() { var d = Donnees; if (Directory.Exists(d) && Path.GetFileName(d) == "Survolt" && (File.Exists(Path.Combine(d, "reglages.json")) || File.Exists(Path.Combine(d, "survolt.log")))) Directory.Delete(d, true); }
}
