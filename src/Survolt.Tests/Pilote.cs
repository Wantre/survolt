using System.Diagnostics;
using Activity = Survolt.Core.Activity;

namespace Survolt.Tests;

public static class Pilote
{
    static ProcInfo P(int pid, string n, double cpu = 0, int parent = 1, long created = 0) => new() { Pid = pid, Name = n, Cpu = cpu, CpuAvg = cpu, Parent = parent, Created = created == 0 ? pid : created, Session = 1 };
    static readonly GameEntry Jeu = new() { Id = "j", Nom = "Mon jeu" };
    static AutoPlan D(AutoPlanner a, ProcInfo[] ps, int fg, double cpu = 20, double t = 0, bool full = false, Dictionary<int, double>? gpu = null, Func<string, AppRule>? rule = null, double idle = 0, GameEntry? jeu = null)
        => a.Decide(new(t, ps.ToDictionary(p => p.Pid), fg, full, idle, cpu, gpu ?? [], p => p.Name == "jeu" ? jeu ?? Jeu : null, rule ?? (_ => AppRule.Auto), 999, 1));

    [Test("Auto : le jeu passe devant, le fond actif recule, le reste n'est pas touché")]
    public static void EnJeu()
    {
        var ps = new[] { P(10, "jeu", 30), P(11, "comet", 3), P(12, "dormeur", 0), P(13, "Discord", 5), P(14, "audiodg", 2) };
        var p = D(new(), ps, 10); T.Egal(Activity.Jeu, p.Activity); T.Egal(PowerMode.Performance, p.Power);
        T.Egal(Lane.Rapide, p.Lanes[10]); T.Egal(Lane.Calme, p.Lanes[11]); foreach (var x in new[] { 12, 13, 14 }) T.Vrai(!p.Lanes.ContainsKey(x), $"{x} touché");
    }

    [Test("Auto : une appli mise en retrait y reste jusqu'à la fin du jeu")]
    public static void SansVaEtVient()
    {
        var a = new AutoPlanner(); ProcInfo[] Ps(double c) => [P(10, "jeu", 30), P(11, "comet", c)]; T.Egal(Lane.Calme, D(a, Ps(3), 10, t: 0).Lanes[11]);
        for (int i = 1; i < 6; i++) T.Egal(Lane.Calme, D(a, Ps(i % 2 == 0 ? 3 : 0), 10, t: i).Lanes.GetValueOrDefault(11), $"seconde {i}");
        T.Vrai(!D(a, [P(11, "comet", 0)], 11, t: 7).Lanes.ContainsKey(11), "toujours en retrait après le jeu");
        T.Vrai(!D(a, Ps(0), 10, t: 8).Lanes.ContainsKey(11), "le retrait passe d'une partie à l'autre");
    }

    [Test("Auto : un autre optimiseur ne garde pas le plan, un choix à la main est respecté")]
    public static void Plan()
    {
        Guid autre = Guid.NewGuid(); bool R(Guid a, PowerMode m, double s, int n) => Engine.PlanAReprendre(a, m, s, n);
        T.Vrai(R(autre, PowerMode.Performance, 12, 0), "écrasé en jeu"); T.Vrai(R(Power.Survolt, PowerMode.Habituel, 3, 0), "notre plan remis après le jeu");
        T.Vrai(!R(Power.Survolt, PowerMode.Performance, 12, 0), "déjà le bon"); T.Vrai(!R(autre, PowerMode.Habituel, 12, 0), "plan de l'utilisateur"); T.Vrai(!R(Power.Survolt, PowerMode.Habituel, 300, 0), "choix à la main bien plus tard"); T.Vrai(!R(autre, PowerMode.Performance, 12, 2), "pas de bras de fer");
    }

    [Test("Auto : jeu avec anti-triche jamais touché directement")]
    public static void AntiTriche() { var p = D(new(), [P(10, "jeu", 30), P(11, "comet", 3)], 10, jeu: new() { Id = "x", Nom = "x", SansContact = true }); T.Vrai(!p.Lanes.ContainsKey(10), "jeu touché"); T.Egal(Lane.Calme, p.Lanes[11]); }

    [Test("Auto : boost coupé pour un jeu = rien ne bouge")]
    public static void Coupe() { var p = D(new(), [P(10, "jeu", 30), P(11, "comet", 3)], 10, jeu: new() { Id = "x", Nom = "x", Boost = false }); T.Egal(0, p.Lanes.Count); }

    [Test("Auto : le lanceur et les enfants du jeu sont protégés")]
    public static void Famille() { var p = D(new(), [P(5, "lanceur", 4), P(10, "jeu", 30, 5), P(11, "aide-jeu", 6, 10), P(12, "autre", 6)], 10); T.Vrai(!p.Lanes.ContainsKey(5) && !p.Lanes.ContainsKey(11), "famille touchée"); T.Egal(Lane.Calme, p.Lanes[12]); }

    [Test("Auto : Alt+Tab garde le jeu puis le lâche")]
    public static void AltTab()
    {
        var a = new AutoPlanner(); var ps = new[] { P(10, "jeu", 30), P(11, "comet", 3) }; D(a, ps, 10, t: 0);
        var p = D(a, ps, 11, t: 10); T.Egal(Activity.Jeu, p.Activity, "10 s"); T.Vrai(!p.Lanes.ContainsKey(11), "l'appli à l'écran doit rester libre");
        T.Egal(Activity.Navigation, D(a, ps, 11, t: 40).Activity, "40 s");
        D(a, ps, 10, t: 50); T.Egal(Activity.Jeu, D(a, ps, 11, t: 200, gpu: new() { [10] = 60 }).Activity, "le jeu dessine encore");
        T.Egal(Activity.Bureau, D(a, [P(12, "bloc-notes")], 12, t: 201).Activity, "jeu fermé");
    }

    [Test("Auto : jeu inconnu reconnu après 5 s de plein écran")]
    public static void Inconnu()
    {
        var a = new AutoPlanner(); var ps = new[] { P(10, "MonProto", 20) }; var g = new Dictionary<int, double> { [10] = 60 };
        for (int i = 0; i < 4; i++) T.Egal(Activity.Bureau, D(a, ps, 10, t: i, full: true, gpu: g).Activity, $"trop tôt ({i})"); T.Egal(Activity.Jeu, D(a, ps, 10, t: 5, full: true, gpu: g).Activity);
    }

    [Test("Auto : une vidéo plein écran n'est pas un jeu")]
    public static void Video() { var a = new AutoPlanner(); AutoPlan p = new(); for (int i = 0; i < 9; i++) p = D(a, [P(10, "comet", 5)], 10, t: i, full: true, gpu: new() { [10] = 70 }); T.Egal(Activity.Navigation, p.Activity); }

    [Test("Auto : freine seulement après 3 s de saturation, relâche au calme")]
    public static void Freine()
    {
        var a = new AutoPlanner(); var ps = new[] { P(10, "comet", 5), P(11, "gourmand", 60), P(12, "sage", 2) };
        for (int i = 0; i < 2; i++) T.Egal(0, D(a, ps, 10, 90, i).Lanes.Count, "trop tôt");
        var p = D(a, ps, 10, 90, 3); T.Egal(Lane.Freine, p.Lanes[11]); T.Vrai(!p.Lanes.ContainsKey(12) && !p.Lanes.ContainsKey(10), "mauvaise cible");
        ps[1].Cpu = 1; T.Egal(1, D(a, ps, 10, 60, 4).Lanes.Count, "entre deux, on garde"); for (int i = 0; i < 5; i++) p = D(a, ps, 10, 10, 5 + i); T.Egal(0, p.Lanes.Count, "relâche");
    }

    [Test("Auto : l'appli freinée est libérée dès qu'on l'utilise")]
    public static void Libere() { var a = new AutoPlanner(); var ps = new[] { P(10, "comet", 5), P(11, "gourmand", 60) }; for (int i = 0; i < 4; i++) D(a, ps, 10, 90, i); T.Vrai(!D(a, ps, 11, 90, 5).Lanes.ContainsKey(11), "toujours freinée"); }

    [Test("Auto : règles de l'utilisateur respectées")]
    public static void Regles()
    {
        AppRule R(string n) => n switch { "a" => AppRule.ToujoursCalmer, "b" => AppRule.NePasToucher, "c" => AppRule.ToujoursRapide, _ => AppRule.Auto };
        var p = D(new(), [P(9, "bloc-notes"), P(10, "a"), P(11, "b", 80), P(12, "c")], 9, rule: R); T.Egal(Lane.Calme, p.Lanes[10]); T.Egal(Lane.Rapide, p.Lanes[12]); T.Vrai(!p.Lanes.ContainsKey(11), "b");
    }

    [Test("Auto : repos après 5 minutes, jamais en plein jeu")]
    public static void Repos() { T.Egal(Activity.Repos, D(new(), [P(9, "bloc-notes")], 9, 5, idle: 400).Activity); T.Egal(Activity.Bureau, D(new(), [P(9, "bloc-notes")], 9, 60, idle: 400).Activity, "un calcul tourne"); T.Egal(Activity.Jeu, D(new(), [P(9, "jeu")], 9, 5, idle: 400).Activity, "manette"); }

    [Test("Auto : un pic du processeur ne réveille pas le plan d'énergie, un vrai calcul si")]
    public static void SansHoquet()
    {
        AutoPlan Q(AutoPlanner a, double cpu, double t, double idle, string n = "bloc-notes") => D(a, [P(9, n)], 9, cpu, t, idle: idle);
        var a = new AutoPlanner(); int bascules = 0; var avant = Q(a, 5, 0, 400).Power; T.Egal(PowerMode.Economie, avant); for (int i = 1; i < 600; i++) { var p = Q(a, i % 10 < 3 ? 60 : 8, i, 400 + i).Power; if (p != avant) bascules++; avant = p; } T.Egal(0, bascules, "bascules pour des pics");
        for (int i = 600; i < 610; i++) avant = Q(a, 70, i, 400 + i).Power; T.Egal(PowerMode.Habituel, avant, "un calcul qui dure"); T.Egal(PowerMode.Habituel, Q(a, 5, 611, 1011).Power, "le calcul vient de finir"); for (int i = 612; i < 645; i++) avant = Q(a, 5, i, 400 + i).Power; T.Egal(PowerMode.Economie, avant, "le calme est revenu");
        T.Egal(PowerMode.Habituel, Q(a, 5, 646, 0).Power, "tu es revenu : tout de suite");
        var c = new AutoPlanner(); Q(c, 10, 0, 0, "blender"); bascules = 0; avant = PowerMode.Habituel; for (int i = 1; i < 300; i++) { var p = Q(c, i % 6 < 4 ? 90 : 15, i, 0, "blender").Power; if (p != avant) bascules++; avant = p; } T.Egal(1, bascules, "un rendu par à-coups garde la pleine puissance"); T.Egal(PowerMode.Performance, avant);
    }

    [Test("Exécution : processus réellement déplacé puis rendu à l'identique", Reel = true)]
    public static string Reel()
    {
        using var c = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--dors") { UseShellExecute = false, CreateNoWindow = true })!; Thread.Sleep(300); c.PriorityClass = ProcessPriorityClass.Normal; // un Survolt installé sur ce PC a pu faire passer les tests après le reste
        try
        {
            var g = new Governor(); var t = new ProcessTable(); t.Refresh(); c.Refresh(); T.Egal(ProcessPriorityClass.Normal, c.PriorityClass, "départ");
            g.Apply(new Dictionary<int, Lane> { [c.Id] = Lane.Calme }, t.Refresh()); c.Refresh(); T.Egal(ProcessPriorityClass.BelowNormal, c.PriorityClass, "calme"); T.Egal(1, g.Active.Count);
            if (g.LaneSize > 0) T.Egal(g.LaneSize, Sets(c.Id), "cœurs");
            g.Apply(new Dictionary<int, Lane> { [c.Id] = Lane.Rapide }, t.Refresh()); c.Refresh(); T.Egal(ProcessPriorityClass.AboveNormal, c.PriorityClass, "rapide");
            g.Apply(new Dictionary<int, Lane>(), t.Refresh()); c.Refresh(); T.Egal(ProcessPriorityClass.Normal, c.PriorityClass, "rendu"); T.Egal(0, Sets(c.Id), "cœurs rendus");
            // Plantage simulé : un nouveau gouverneur retrouve et rend
            g.Apply(new Dictionary<int, Lane> { [c.Id] = Lane.Calme }, t.Refresh()); T.Egal(1, new Governor().Recover(), "récupération"); c.Refresh(); T.Egal(ProcessPriorityClass.Normal, c.PriorityClass, "rendu après plantage"); T.Egal(0, Sets(c.Id), "cœurs après plantage");
            return $"voie de {g.LaneSize} fils";
        }
        finally { c.Kill(); }
    }
    static unsafe int Sets(int pid) { var h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid); Native.GetProcessDefaultCpuSets(h, null, 0, out var n); Native.CloseHandle(h); return (int)n; }

    [Test("Gains : un écart dû au hasard ou à un PC plus occupé n'est jamais annoncé")]
    public static void Verdicts()
    {
        static Releve R(double occ, double puissance, double retard = 3, double ecart = .02, int demarrage = 27) => new() { Occupation = occ, Mesures = [new() { Id = "puissance", Valeur = puissance, PlusEstMieux = true, Ecart = ecart }, new() { Id = "retard", Valeur = retard, Ecart = ecart }, new() { Id = "demarrage", Valeur = demarrage }] };
        T.Egal(Verdict.Pareil, Comparaison.Juger(R(30, 100), R(33, 110), "puissance"), "petit écart"); T.Egal(Verdict.Mieux, Comparaison.Juger(R(30, 100), R(33, 200), "puissance"), "vrai gain"); T.Egal(Verdict.MoinsBien, Comparaison.Juger(R(30, 100), R(33, 60), "puissance"), "vraie perte");
        T.Egal(Verdict.Pareil, Comparaison.Juger(R(30, 100, ecart: .3), R(33, 140, ecart: .3), "puissance"), "mesure instable");
        T.Egal(Verdict.PasComparable, Comparaison.Juger(R(30, 100), R(60, 50), "puissance"), "PC plus occupé"); T.Egal(Verdict.Mieux, Comparaison.Juger(R(30, 100), R(60, 50, demarrage: 16), "demarrage"), "un compte exact reste valable");
        T.Egal(Verdict.Pareil, Comparaison.Juger(R(30, 100, .67), R(30, 100, .95), "retard"), "moins d'une milliseconde"); T.Egal(Verdict.Mieux, Comparaison.Juger(R(30, 100, 9), R(30, 100, 2), "retard"));
        T.Egal(Verdict.PasComparable, Comparaison.Juger(R(30, 100, .7), R(33, 100, 29, 8.8), "retard"), "mesure dérangée");
        var vieux = R(0, 100); vieux.Occupation = null; T.Egal(Verdict.Mieux, Comparaison.Juger(vieux, R(60, 200), "puissance"), "ancien relevé sans occupation");
    }

    [Test("Gains : deux relevés d'affilée sans rien changer", Reel = true)]
    public static async Task<string> SansRienChanger()
    {
        var ix = new FileIndex(); var a = await Bench.Run("a", 0, new ProcessTable(), ix); var b = await Bench.Run("b", 0, new ProcessTable(), ix); var v = a.Mesures.Select(m => (m, y: b[m.Id]!, r: Comparaison.Juger(a, b, m.Id))).ToList();
        var faux = v.Where(x => x.r is Verdict.Mieux or Verdict.MoinsBien).Select(x => x.m.Id).ToList(); var d = string.Join(", ", v.Select(x => $"{x.m.Id} {x.m.Valeur:0.##}/{x.y.Valeur:0.##} (±{100 * (x.m.Ecart + x.y.Ecart):0} %) {x.r}"));
        T.Vrai(faux.Count <= 1, $"annoncés à tort : {string.Join(", ", faux)} ; occupation {a.Occupation:0} % puis {b.Occupation:0} % ; {d}"); return $"occupation {a.Occupation:0} % puis {b.Occupation:0} % ; {d}";
    }

    [Test("Preuve A/B : bruit et vrai gain bien distingués")]
    public static void Juge()
    {
        static List<(bool, FpsStats)> W(double[] a, double[] b) => a.Select(x => (false, new FpsStats(x, x * .7, 900, 12))).Concat(b.Select(x => (true, new FpsStats(x, x * .8, 900, 12)))).ToList();
        T.Vrai(AbTest.Judge(W([60, 61, 59, 60], [66, 67, 65, 66])).Fiable, "gain net"); T.Vrai(!AbTest.Judge(W([60, 70, 52, 61], [63, 55, 71, 62])).Fiable, "bruit"); T.Vrai(!AbTest.Judge(W([60, 60, 60, 60], [60.2, 60.2, 60.2, 60.2])).Fiable, "0,3 % n'est pas un gain");
    }

    [Test("Goulot : la bonne pièce est désignée")]
    public static void Limites()
    {
        T.Egal(Goulot.Limite.CarteGraphique, Goulot.Trouver(55, 98, 60, 70, 180)); T.Egal(Goulot.Limite.Processeur, Goulot.Trouver(83, 55, 96, 60, 180)); T.Egal(Goulot.Limite.Plafond, Goulot.Trouver(60, 40, 50, 60, 180)); T.Egal(Goulot.Limite.Memoire, Goulot.Trouver(41, 70, 60, 99, 180)); T.Egal(Goulot.Limite.Inconnu, Goulot.Trouver(0, 0, 0, 0, 60));
    }

    [Test("Charge : Survolt rend la puissance à l'appli utilisée", Reel = true)]
    public static async Task<string> Charge() { var r = await Bench.UnderLoad(new Governor(), new ProcessTable()); T.Vrai(r.TravailAvec > r.TravailSans, $"aucun gain : travail {r.TravailSans:0} -> {r.TravailAvec:0}, retard {r.RetardSans:0.00} -> {r.RetardAvec:0.00}"); return $"travail {r.TravailSans:0} -> {r.TravailAvec:0} M/s ({r.GainTravail:+0} %), retard {r.RetardSans:0.00} -> {r.RetardAvec:0.00} ms"; }
}
