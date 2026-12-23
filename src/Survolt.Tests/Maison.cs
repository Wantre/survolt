using System.Diagnostics;

namespace Survolt.Tests;

/// <summary>Les systèmes maison : ce qu'ils décident, puis ce qu'ils font pour de vrai sur ce PC.</summary>
public static class Maison
{
    const long Go = 1L << 30;
    static ProcInfo P(int pid, string nom, long ws = 0, double actif = 0, int parent = 0, long cree = 100, int session = 1) => new() { Pid = pid, Name = nom, WorkingSet = ws, ActifA = actif, Parent = parent, Created = cree, Session = session };

    [Test("Mémoire : mêmes comptes que Windows", Reel = true)]
    public static string Comptes()
    {
        var m = Memoire.Lire(); var ms = new Native.MEMORYSTATUSEX { dwLength = 64 }; Native.GlobalMemoryStatusEx(ref ms); T.Egal((long)ms.ullTotalPhys, m.Totale, "totale"); T.Proche(ms.ullTotalPageFile / 1e9, m.Limite / 1e9, .5, "limite"); T.Proche((ms.ullTotalPageFile - ms.ullAvailPageFile) / 1e9, m.Engagee / 1e9, 1.5, "engagée");
        T.Vrai(m.Poignees > 10_000 && m.NoyauFixe > 0, "noyau"); var l = Memoire.LireListes(); return $"{m.PartEngagee:0} % promis, {m.Poignees:N0} poignées, {Fmt.Bytes(l.EnReserve)} en réserve, {Fmt.Bytes(l.Libre)} libres";
    }

    [Test("Digue : vise la bonne taille sans remplir le disque")]
    public static void Viser()
    {
        EtatMemoire M(double eng, double lim) => new(64 * Go, 20 * Go, (long)(eng * Go), (long)(lim * Go), 0, 0, 0, 0, 0); T.Egal(0L, Digue.Viser(M(40, 68), 4 * Go, 150 * Go), "assez de marge");
        long v = Digue.Viser(M(65, 68), 4 * Go, 150 * Go); T.Vrai(v >= 24 * Go && v <= 27 * Go, $"attendu environ 26 Go, obtenu {v / Go}"); T.Vrai(Digue.Viser(M(65, 68), 4 * Go, 30 * Go) <= 11 * Go, "ne doit pas prendre plus du quart du disque"); T.Egal(0L, Digue.Viser(M(65, 68), 4 * Go, 12 * Go), "disque presque plein");
    }

    [Test("Digue : lit les fichiers d'échange en service", Reel = true)]
    public static string Echanges() { var l = Digue.Fichiers(); if (l.Count == 0) return "aucun fichier d'échange"; T.Vrai(l.All(f => f.Taille > 0 && f.Max >= f.Min && f.Chemin.Contains(':')), "bornes incohérentes"); return string.Join(", ", l.Select(f => $"{f.Chemin} {Fmt.Bytes(f.Taille)} (de {Fmt.Bytes(f.Min)} à {Fmt.Bytes(f.Max)})")); }

    [Test("Marée : seules les applis endormies et cachées rendent")]
    public static void Choisir()
    {
        var l = new[] { P(10, "dort", 200 << 20, 0), P(11, "active", 200 << 20, 990), P(12, "ecran", 200 << 20, 0), P(13, "Discord", 200 << 20, 0), P(14, "petite", 5 << 20, 0), P(15, "autre", 200 << 20, 0, session: 0) };
        T.Egal("dort", string.Join(",", Maree.Choisir(l, new HashSet<int> { 12 }, 1, 1000, 480).Select(p => p.Name))); var m = new Maree(); T.Vrai(!m.Utile(new(64 * Go, 30 * Go, 0, 0, 0, 0, 0, 0, 0), 0), "mémoire large : ne rien faire"); T.Vrai(m.Utile(new(64 * Go, 5 * Go, 0, 0, 0, 0, 0, 0, 0), 0), "mémoire rare");
    }

    [Test("Marée : un vrai programme rend sa mémoire et continue de marcher")]
    public static string Rendre()
    {
        using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--gros 120") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true })!;
        try { p.StandardOutput.ReadLine(); var t = new ProcessTable(); t.Refresh(); long r = Memoire.Rendre(t.Current[p.Id]); T.Vrai(r > 100L << 20, $"rendu {Fmt.Bytes(r)}"); p.StandardInput.WriteLine("relire"); T.Egal("intact", p.StandardOutput.ReadLine(), "contenu"); return Fmt.Bytes(r) + " rendus, contenu intact"; } finally { p.Kill(); }
    }

    [Test("Spectres : une fuite se distingue d'un programme qui travaille")]
    public static void Fuites()
    {
        var fuite = Enumerable.Range(0, 15).Select(i => (i * 60.0, 6000.0 + i * 20)).ToList(); var (p, m) = Spectres.Pente(fuite); T.Proche(1200, p, 1, "pente"); T.Vrai(Spectres.FuitePoignees(6280, p, m, 840), "la fuite doit être vue");
        var travail = Enumerable.Range(0, 15).Select(i => (i * 60.0, 6000.0 + (i % 2) * 900)).ToList(); (p, m) = Spectres.Pente(travail); T.Vrai(!Spectres.FuitePoignees(6900, p, m, 840), "un va-et-vient n'est pas une fuite"); T.Vrai(Spectres.FuitePoignees(146_000, 0, 0, 0), "146 000 poignées : pas besoin d'attendre"); T.Vrai(!Spectres.FuiteMemoire(1 * Go, 900 << 20, 1, 3600), "un petit programme peut grossir");
    }

    [Test("Spectres : oubliés, jamais une appli qui a une fenêtre ou un parent")]
    public static void Oublies()
    {
        const long H = 36_000_000_000L; ProcInfo O(int pid, string n, int parent, long cree) { var p = P(pid, n, parent: parent, cree: cree); p.Engage = 200 << 20; return p; } var d = new[] { O(10, "outil", 999, H), O(11, "cachee", 999, H), O(12, "explorer", 1, 1), O(13, "enfant", 12, H), O(14, "neuf", 999, 9 * H), O(15, "pere", 998, H), O(16, "fille", 15, 2 * H) }.ToDictionary(p => p.Pid);
        T.Egal("outil", string.Join(",", Spectres.Oublies(d, new HashSet<int> { 11, 16 }, 1, 9 * H + 5).Select(p => p.Name)));
    }

    [Test("Spectres : services et lignes de commande lisibles")]
    public static string Services() { var s = Spectres.Services(); T.Vrai(s.Count > 5, $"{s.Count} services"); T.Vrai(Spectres.Commande(Environment.ProcessId)?.Contains("Survolt.Tests", StringComparison.OrdinalIgnoreCase) == true, "ligne de commande"); return $"{s.Count} services relançables seuls"; }

    [Test("Sismographe : nomme la bonne cause")]
    public static void Causes()
    {
        var calme = new[] { new ProcInfo { Pid = 9, Name = "a", Cpu = 2 } }; var plein = new[] { new ProcInfo { Pid = 9, Name = "glouton", Cpu = 80 }, new ProcInfo { Pid = 8, Name = "b", Cpu = 15 } }; T.Egal("Pilote", Sismographe.Juger(80, .6, 0, calme).qui); T.Egal("glouton", Sismographe.Juger(80, 0, 0, plein).qui); T.Egal("Mémoire", Sismographe.Juger(80, 0, 9000, calme).qui); T.Egal("Inconnu", Sismographe.Juger(80, 0, 0, calme).qui);
    }

    [Test("Vigie : calcule quand le disque sera plein")]
    public static void Plein() { T.Proche(10, Vigie.AvantPlein(Enumerable.Range(0, 10).Select(i => (i * 10.0, 69e9 - i * 1e9)).ToList()), .1); T.Vrai(double.IsInfinity(Vigie.AvantPlein(Enumerable.Range(0, 10).Select(i => (i * 10.0, 60e9 + i)).ToList())), "stable"); T.Vrai(double.IsInfinity(Vigie.AvantPlein(Enumerable.Range(0, 10).Select(i => (i * 10.0, i < 7 ? 60e9 : 47e9)).ToList())), "un gros fichier posé d'un coup n'est pas une tendance"); }

    [Test("Antenne : la chaîne d'une diffusion est protégée, une conversion ne l'est pas")]
    public static void Diffusion()
    {
        ProcInfo P(int id, string n, int parent) => new() { Pid = id, Name = n, Parent = parent, Session = 1, Created = id, Cpu = 40, CpuAvg = 40 };
        var t = new[] { P(5, "explorer", 1), P(10, "python", 5), P(11, "ffmpeg", 10), P(12, "MonJeu", 10), P(20, "ffmpeg", 5), P(30, "blender", 5) }.ToDictionary(p => p.Pid); var d = new Antenne();
        T.Vrai(d.Regarder(t, id => id == 11 ? "ffmpeg -f rawvideo -i - -c:v h264_nvenc -f mpegts udp://127.0.0.1:4000" : id == 20 ? "ffmpeg -i film.mkv -c:v libx264 film.mp4" : null), "début annoncé"); T.Vrai(d.Pids.SetEquals([10, 11, 12]), "chaîne : " + string.Join(",", d.Pids)); T.Vrai(!d.Regarder(t, _ => null), "annoncé une fois");
        foreach (var c in new[] { "ffmpeg -re -i a.mp4 -f flv rtmp://a/b", "ffmpeg -f gdigrab -i desktop o.mkv", "ffmpeg -i srt://1.2.3.4:9000 o.ts" }) T.Vrai(Antenne.EstDirect(c), c); foreach (var c in new[] { "ffmpeg -i a.mp4 b.mp4", "ffmpeg -framerate 30 -i %d.png o.mp4", null }) T.Vrai(!Antenne.EstDirect(c), c ?? "rien");
        var a = new AutoPlanner(); AutoPlan p = new(); for (int i = 0; i < 6; i++) p = a.Decide(new(i, t, 0, false, 0, 95, new Dictionary<int, double>(), _ => null, _ => AppRule.Auto, 99, 1, 0, d.Pids)); T.Vrai(!p.Lanes.Keys.Intersect([10, 11, 12]).Any() && p.Lanes.GetValueOrDefault(20) == Lane.Freine && p.Lanes.GetValueOrDefault(30) == Lane.Freine, "voies : " + string.Join(" ", p.Lanes));
    }

    [Test("Écho : un téléchargement terminé est annoncé, pas le provisoire")]
    public static string Echos()
    {
        var d = Directory.CreateTempSubdirectory("survolt-echo").FullName; try { using var e = new Echo(d); string? vu = null; e.Arrive += f => vu = f; var c = Stopwatch.StartNew(); File.WriteAllText(Path.Combine(d, "film.crdownload"), "x"); Thread.Sleep(1000); T.Egal(0, e.Annonces, "provisoire"); c.Restart(); File.Move(Path.Combine(d, "film.crdownload"), Path.Combine(d, "film.mp4")); while (vu == null && c.ElapsedMilliseconds < 4000) Thread.Sleep(20); T.Egal("film.mp4", Path.GetFileName(vu)); return $"annoncé en {c.ElapsedMilliseconds} ms"; } finally { Directory.Delete(d, true); }
    }

    [Test("Prélude : retient la suite évidente, ignore le hasard")]
    public static void Habitudes() { var h = new Habitude { Fois = 6, Suivants = { ["a"] = 4, ["b"] = 1, ["c"] = 1 } }; h.Heures[21] = 5; T.Egal("a", string.Join(",", Prelude.Suite(h))); T.Vrai(Prelude.AHeure(h, 21) && !Prelude.AHeure(h, 9), "heure"); }

    [Test("Usure : zéro au départ, élevée sur une session à bout")]
    public static string Fatigue()
    {
        var neuf = Usure.Calculer(new(32 * Go, 24 * Go, 9 * Go, 38 * Go, 0, 300 << 20, 400 << 20, 120_000, 180), 0, 2500, TimeSpan.FromMinutes(4)); T.Egal(0, neuf.Note); var use = Usure.Calculer(new(64 * Go, 20 * Go, 66 * Go, 68 * Go, 0, 3 * Go, 4 * Go, 1_160_000, 620), 28, 12_000, TimeSpan.FromDays(4)); T.Vrai(use.Note > 80, $"note {use.Note}"); T.Egal("À bout", use.Mot); return $"{use.Note} sur 100";
    }

    static AutoPlan Decider(AutoPlanner a, double cpu, long horloge, params ProcInfo[] l) => a.Decide(new(1, l.ToDictionary(p => p.Pid), 20, false, 0, cpu, new Dictionary<int, double>(), _ => null, _ => AppRule.Auto, 1, 1, horloge));
    [Test("Métronome : au pas quand c'est caché, libre dès que c'est visible")]
    public static void AuPas()
    {
        var a = new AutoPlanner { Metronome = true }; var p = P(30, "outil"); p.Reveils = 400; var j = P(31, "java"); j.Reveils = 900; var f = P(20, "notepad"); T.Egal(Lane.Sourdine, Decider(a, 10, 0, p, j, f).Lanes[30]); T.Vrai(!Decider(a, 10, 0, p, j, f).Lanes.ContainsKey(31), "un serveur garde son horloge");
        p.Reveils = 3; T.Vrai(Decider(a, 10, 0, p, f).Lanes.ContainsKey(30), "reste au pas"); a.Visibles = [30]; T.Vrai(!Decider(a, 10, 0, p, f).Lanes.ContainsKey(30), "visible : rendu");
    }
    [Test("Tremplin : dix secondes, et seulement si le PC est chargé")]
    public static void Tremplins()
    {
        var a = new AutoPlanner { Tremplin = true }; const long S = 10_000_000; var ex = P(5, "explorer", cree: 1); var f = P(20, "appli", parent: 5, cree: 100 * S); T.Vrai(!Decider(a, 30, 103 * S, ex, f).Lanes.ContainsKey(20), "PC calme"); T.Egal(Lane.Rapide, Decider(a, 80, 103 * S, ex, f).Lanes[20]); T.Vrai(!Decider(a, 80, 115 * S, ex, f).Lanes.ContainsKey(20), "au-delà de dix secondes");
    }

    [Test("Aiguillage : graphique, disque et horloge changés puis rendus", Reel = true)]
    public static string Rangs()
    {
        using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--dors") { UseShellExecute = false, CreateNoWindow = true })!; try
        {
            Thread.Sleep(300); var t = new ProcessTable(); t.Refresh(); var g = new Governor(); var avant = Governor.Rangs(p.Id); g.Apply(new Dictionary<int, Lane> { [p.Id] = Lane.Calme }, t.Current); var pendant = Governor.Rangs(p.Id); g.Apply(new Dictionary<int, Lane> { [p.Id] = Lane.Sourdine }, t.Current); var sourd = Governor.Rangs(p.Id); g.RestoreAll(); T.Egal(1, pendant.disque, "disque"); if (avant.gpu >= 0) T.Egal(1, pendant.gpu, "graphique"); T.Egal(avant, sourd, "changement de voie"); T.Egal(avant, Governor.Rangs(p.Id), "rendu"); return $"graphique {avant.gpu} → {pendant.gpu}, disque {avant.disque} → {pendant.disque}";
        } finally { p.Kill(); }
    }

    [Test("Dictionnaire : le détour en bâtit un sain", Reel = true)]
    public static string Detour() { int ici = Dictionnaire.PerdusAvec(Dictionnaire.Ordinaire); var sain = Dictionnaire.Sain(); T.Vrai(sain != null, "aucune écriture saine"); var lui = Fenetres.Variable(Mue.PidBureau, "ProgramData"); T.Vrai(lui == null || lui.Equals(Dictionnaire.Ordinaire, StringComparison.OrdinalIgnoreCase), "variable de l'explorateur : " + lui); T.Egal(0, Dictionnaire.PerdusBureau(), "mots perdus pour l'explorateur"); return $"{ici} mots perdus dans Windows, 0 avec {sain}, explorateur en {lui ?? "lecture refusée"}"; }

    [Test("Dictionnaire : l'écriture saine ne dure que la session")]
    public static string Repandu()
    {
        var avant = Dictionnaire.Session; var pd = Environment.GetEnvironmentVariable("ProgramData"); var o = Dictionnaire.Ordinaire; var autre = Dictionnaire.Ecritures().Skip(1).First(); Dictionnaire.Session = @"HKCU\Software\Survolt-essai-session"; try
        {
            Reg.DeleteTree(Dictionnaire.Session); T.Vrai(!Dictionnaire.Repandre(autre) && Reg.Text(Dictionnaire.Session, "ProgramData") == null, "une clé qui survivrait au redémarrage a été créée");
            Reg.Write(Dictionnaire.Session, "USERNAME", RegData.Sz("x")); T.Vrai(Dictionnaire.Repandre(autre), "rien d'écrit"); T.Egal(autre, Reg.Text(Dictionnaire.Session, "ProgramData")); T.Vrai(!Dictionnaire.Repandre(autre), "écrit deux fois");
            // Lancé avec l'écriture saine, Survolt doit encore savoir laquelle est l'ordinaire, sinon il défait sa propre réparation
            Environment.SetEnvironmentVariable("ProgramData", autre); T.Egal(o, Dictionnaire.Ordinaire, "écriture ordinaire"); T.Vrai(Dictionnaire.Repandre(null), "pas retirée"); T.Vrai(Reg.Text(Dictionnaire.Session, "ProgramData") == null && Reg.Text(Dictionnaire.Session, "USERNAME") == "x", "le reste a bougé"); return $"{o} remplacé par {autre}, puis rendu";
        }
        finally { Reg.DeleteTree(Dictionnaire.Session); Dictionnaire.Session = avant; Environment.SetEnvironmentVariable("ProgramData", pd); }
    }

    [Test("Dictionnaire : ce que Windows lance reçoit l'écriture saine", Reel = true)]
    public static string Recue()
    {
        if (!Dictionnaire.Presente) return "variables de session absentes, laissé de côté"; var avant = Reg.Text(Dictionnaire.Session, "ProgramData"); var autre = Dictionnaire.Ecritures().Skip(2).First(); var f = Path.Combine(Path.GetTempPath(), $"survolt-pd-{Environment.ProcessId}.txt"); try
        {
            Dictionnaire.Repandre(autre); if (Mue.Lancer($"cmd.exe /d /c set ProgramData > \"{f}\"", true, []) == 0) return "bureau absent, laissé de côté"; for (int i = 0; i < 60 && (!File.Exists(f) || new FileInfo(f).Length == 0); i++) Thread.Sleep(50); Thread.Sleep(150); var s = File.ReadAllText(f); T.Vrai(s.Contains("=" + autre), "reçu : " + s.Trim()); return s.Trim();
        }
        finally { Dictionnaire.Repandre(avant); try { File.Delete(f); } catch { } }
    }

    [Test("Lancer comme Windows : variables de l'utilisateur, jamais les nôtres", Reel = true)]
    public static string Pur()
    {
        var f = Path.Combine(Path.GetTempPath(), $"survolt-env-{Environment.ProcessId}.txt"); Environment.SetEnvironmentVariable("SURVOLT_FUITE", "1"); try { int pid = Mue.Lancer($"cmd.exe /d /c set > \"{f}\"", true, [("SURVOLT_ESSAI", "oui")]); if (pid == 0) return "bureau absent, laissé de côté"; for (int i = 0; i < 60 && (!File.Exists(f) || new FileInfo(f).Length == 0); i++) Thread.Sleep(50); Thread.Sleep(150); var s = File.ReadAllText(f); T.Vrai(s.Contains("SURVOLT_ESSAI=oui"), "variable demandée absente"); T.Vrai(!s.Contains("SURVOLT_FUITE"), "nos variables ont fui"); T.Vrai(s.Contains("USERPROFILE=", StringComparison.OrdinalIgnoreCase), "profil absent"); return $"{s.Split('\n').Length} variables propres"; } finally { Environment.SetEnvironmentVariable("SURVOLT_FUITE", null); try { File.Delete(f); } catch { } }
    }

    [Test("Processus : poignées, mémoire promise et réveils exacts")]
    public static string Champs() { var t = new ProcessTable(); t.Refresh(); Thread.Sleep(600); t.Refresh(); var p = Process.GetCurrentProcess(); var i = t.Current[p.Id]; T.Proche(p.HandleCount, i.Poignees, 40, "poignées"); T.Proche(p.PrivateMemorySize64 / 1e6, i.Engage / 1e6, 20, "engagée"); T.Vrai(i.Reveils > 0, "réveils"); return $"{i.Poignees} poignées, {i.Reveils:0} réveils par seconde"; }
}
