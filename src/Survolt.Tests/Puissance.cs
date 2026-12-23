using System.Diagnostics;
using Activity = Survolt.Core.Activity;
using Trace = Survolt.Core.Trace;

namespace Survolt.Tests;

/// <summary>Systèmes de puissance, de diagnostic et d'entretien.</summary>
public static class Puissance
{
    static ProcInfo P(int pid, string n, double cpu = 0, int parent = 1) => new() { Pid = pid, Name = n, Cpu = cpu, CpuAvg = cpu, Parent = parent, Created = pid, Session = 1 };
    static AutoPlan D(AutoPlanner a, ProcInfo[] ps, int fg, Dictionary<int, double>? gpu = null, double t = 0, Func<string, AppRule>? regle = null, HashSet<int>? direct = null)
        => a.Decide(new(t, ps.ToDictionary(p => p.Pid), fg, false, 0, 30, gpu ?? [], p => p.Name == "jeu" ? new GameEntry { Id = "j", Nom = "Mon jeu" } : null, regle ?? (_ => AppRule.Auto), 999, 1, 0, direct));

    [Test("Aiguillage : un gros rendu de fond passe après le jeu, puis tout revient")]
    public static void Soute()
    {
        var a = new AutoPlanner(); ProcInfo[] ps = [P(10, "jeu", 30), P(11, "blender", 4), P(12, "comet", 2), P(13, "ffmpeg", 3)]; a.Visibles = [12];
        var p = D(a, ps, 10, new() { [10] = 60, [11] = 40, [12] = 8, [13] = 20 }, 0, null, [13]); T.Egal(Lane.Soute, p.Lanes[11]); T.Egal(Lane.Calme, p.Lanes[12], "petite vidéo encore à l'écran"); T.Vrai(!p.Lanes.ContainsKey(13), "direct touché");
        T.Egal(Lane.Soute, D(a, ps, 10, new() { [10] = 90 }, 1).Lanes[11], "ne fait pas d'aller-retour"); T.Vrai(!D(a, ps, 11, new() { [10] = 60, [11] = 40 }, 2).Lanes.ContainsKey(11), "devant, il reprend sa place");
        T.Vrai(!D(new(), ps, 10, new() { [11] = 40 }, 0, n => n == "blender" ? AppRule.NePasToucher : AppRule.Auto).Lanes.ContainsKey(11), "règle de l'utilisateur"); T.Egal(Lane.Calme, D(new() { Aiguillage = false }, ps, 10, new() { [11] = 40 }).Lanes[11], "système coupé");
        T.Vrai(!D(new(), [P(11, "blender", 4), P(9, "bloc")], 9, new() { [11] = 60 }).Lanes.ContainsKey(11), "hors jeu, le rendu garde toute la carte");
    }

    [Test("Aiguillage : la dernière file est posée puis rendue", Reel = true)]
    public static string DerniereFile()
    {
        using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--dors") { UseShellExecute = false, CreateNoWindow = true })!; try
        {
            Thread.Sleep(300); var t = new ProcessTable(); t.Refresh(); var g = new Governor(); var avant = Governor.Rangs(p.Id); g.Apply(new Dictionary<int, Lane> { [p.Id] = Lane.Soute }, t.Current); var pendant = Governor.Rangs(p.Id); g.RestoreAll(); if (avant.gpu >= 0) T.Egal(0, pendant.gpu, "file"); T.Egal(avant, Governor.Rangs(p.Id), "rendu"); return $"{avant.gpu} → {pendant.gpu} → {avant.gpu}";
        } finally { p.Kill(); }
    }
    [Test("Aiguillage : preuve sur la carte graphique", Reel = true)]
    public static async Task<string> PreuveFile() { using var e = new Engine(); var r = await Preuves.Prouver(e.Systemes, e, "aiguillage"); T.Vrai(r.Length > 0, "vide"); return r; }

    // ---------------- boussole ----------------
    [Test("Boussole : le fond va sur le bloc au petit cache, puis sur les cœurs les plus lents")]
    public static void Voies()
    {
        List<CpuSet> S(Func<int, (int rang, int ko)> f) => Enumerable.Range(0, 16).Select(i => new CpuSet((uint)(256 + i), i, i / 2, i / 8 * 8, 0, f(i / 8).rang, f(i / 8).ko)).ToList();
        T.Egal("256,257,258,259,260,261,262,263", string.Join(",", CpuTopology.BackgroundLane(S(b => (b == 0 ? 1 : 6, 16384)))), "premier bloc plus lent"); T.Egal(264u, CpuTopology.BackgroundLane(S(b => (b == 0 ? 6 : 1, 16384)))[0], "second bloc plus lent");
        T.Egal(264u, CpuTopology.BackgroundLane(S(b => (b == 0 ? 1 : 6, b == 0 ? 98304 : 32768)))[0], "gros cache gardé pour le jeu"); T.Egal(256u, CpuTopology.MainBlock(S(b => (b == 0 ? 6 : 1, 16384)))[0]); T.Egal(0, CpuTopology.MainBlock(Enumerable.Range(0, 8).Select(i => new CpuSet((uint)i, i, i, 0, 0)).ToList()).Length, "un seul bloc");
        T.Egal("1, 3 à 5, 8", Boussole.Noms([0, 2, 3, 4, 7]));
    }
    [Test("Boussole : la carte de ce processeur", Reel = true)]
    public static string Carte() { var s = Stopwatch.StartNew(); var c = Boussole.Mesurer(); T.Vrai(c.Voisins is > 5 and < 400, $"voisins {c.Voisins}"); T.Vrai(c.Vitesse.All(v => v is > .05 and < 50), "vitesses"); T.Vrai(Boussole.Connue != null, "pas gardée"); return $"{s.ElapsedMilliseconds} ms. {Boussole.Resumer(c)}"; }

    // ---------------- chercheur ----------------
    /// <summary>Une partie simulée : la cadence dérive et tremble, le levier testé vaut « effet ».</summary>
    static (Conclusion c, int n) Partie(int graine, double effet, double bruit, double minutes = 90)
    {
        var r = new Random(graine); var cahier = new Dictionary<string, CahierJeu>(); var ch = new Chercheur(cahier); Leviers l = Leviers.Defaut; var marques = new Dictionary<long, double>(); double t = 0; double scene = 80; var vus = new List<(double t, double v)>(); double G() { double a = 0; for (int i = 0; i < 12; i++) a += r.NextDouble(); return a - 6; }
        for (; t < minutes * 60; t++) { scene = Math.Clamp(scene * (1 + .012 * G()), 50, 110); vus.Add((t, scene * (1 + bruit * G()) * (l.Bloc ? 1 + effet : 1))); if (vus.Count > 40) vus.RemoveAt(0); l = ch.Battre(t, "j", "Jeu", true, x => x == Levier.Bloc, _ => vus.TakeLast(9).Average(x => x.v)); }
        var e = cahier.GetValueOrDefault("j")?.Essais.GetValueOrDefault(Levier.Bloc) ?? []; T.Egal(Chercheur.Conclure(e) == Conclusion.Mieux, ch.Pour("j").Bloc, "levier tenu"); return (Chercheur.Conclure(e), e.Count);
    }
    [Test("Chercheur : trouve un vrai gain, n'en invente pas, et coupe ce qui gêne")]
    public static string Recherche()
    {
        int N = 60; int vrai = Enumerable.Range(0, N).Count(i => Partie(i, .06, .02).c == Conclusion.Mieux), gene = Enumerable.Range(0, N).Count(i => Partie(100 + i, -.06, .02).c == Conclusion.MoinsBien), faux = Enumerable.Range(0, N).Count(i => Partie(200 + i, 0, .02, 60).c is Conclusion.Mieux or Conclusion.MoinsBien), inverse = Enumerable.Range(0, N).Count(i => Partie(i, .06, .02).c == Conclusion.MoinsBien);
        var s = $"sur {N} parties : gain de 6 % trouvé {vrai} fois, gêne de 6 % coupée {gene} fois, rien à trouver et pourtant annoncé {faux} fois"; T.Vrai(vrai > N * .8 && gene > N * .8, s); T.Vrai(faux <= N * .1 && inverse == 0, s); return s;
    }
    [Test("Chercheur : jamais pendant un menu, une autre fenêtre ou la première minute")]
    public static void Prudence()
    {
        var ch = new Chercheur(new()); for (double t = 0; t < 170; t++) T.Egal(Leviers.Defaut, ch.Battre(t, "j", "J", true, _ => true, _ => 60)); for (double t = 170; t < 400; t++) ch.Battre(t, "j", "J", true, _ => true, _ => 60); T.Vrai(ch.EnEssai != null || ch.Total > 0, "jamais commencé");
        T.Egal(Leviers.Defaut, ch.Battre(401, "j", "J", false, _ => true, _ => 60), "fenêtre perdue"); T.Vrai(ch.EnEssai == null, "essai gardé"); ch.Battre(402, null, "", true, _ => true, _ => 60); T.Vrai(ch.EnEssai == null, "jeu fermé");
    }
    [Test("Chercheur : ses leviers sont posés puis rendus sur un vrai programme", Reel = true)]
    public static string Poser()
    {
        using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--dors") { UseShellExecute = false, CreateNoWindow = true })!; try
        {
            Thread.Sleep(300); p.PriorityClass = ProcessPriorityClass.Normal; var t = new ProcessTable(); t.Refresh(); var g = new Governor(); var l = new Dictionary<int, Lane> { [p.Id] = Lane.Rapide }; g.Apply(l, t.Current); p.Refresh(); T.Egal(ProcessPriorityClass.AboveNormal, p.PriorityClass); g.Leviers = Leviers.Defaut with { Priorite = false }; T.Egal(0, g.Apply(l, t.Current).Count, "annoncé pour rien"); p.Refresh(); T.Egal(ProcessPriorityClass.Normal, p.PriorityClass, "levier");
            g.Leviers = Leviers.Defaut; g.Apply(l, t.Current); p.Refresh(); T.Egal(ProcessPriorityClass.AboveNormal, p.PriorityClass, "retour"); g.RestoreAll(); p.Refresh(); T.Egal(ProcessPriorityClass.Normal, p.PriorityClass, "rendu"); return $"bloc du jeu : {g.BlocSize} fils";
        } finally { p.Kill(); }
    }

    // ---------------- gardiens ----------------
    [Test("Sonar : désigne la box, le fournisseur, un téléchargement ou personne")]
    public static void Coupables()
    {
        Liaison L(double ms, double pire, double gigue, double perte) => new(20, ms, pire, gigue, perte); var box = L(1, 3, .5, 0); var net = L(12, 18, 2, 0);
        T.Egal(Fautif.Personne, Sonar.Juger(box, net)); T.Egal(Fautif.Maison, Sonar.Juger(L(4, 60, 14, 0), L(40, 90, 20, 0))); T.Egal(Fautif.Operateur, Sonar.Juger(box, L(15, 120, 25, 0))); T.Egal(Fautif.Encombrement, Sonar.Juger(box, L(60, 220, 40, 1), 9e6)); T.Egal(Fautif.Coupure, Sonar.Juger(box, L(0, 0, 0, 100)));
        T.Egal(Fautif.Personne, Sonar.Juger(new(20, 0, 0, 0, 100), net), "une box muette n'est pas une box en panne"); var l = Liaison.Lire([10, 12, double.NaN, 11]); T.Egal(25.0, l.Perte); T.Egal(11.0, l.Ms); T.Vrai(Liaison.Lire([double.NaN]).Muette, "muette");
    }
    [Test("Sonar : la liaison d'ici", Reel = true)]
    public static async Task<string> Liaisons() { var s = new Sonar(); var (b, n) = await s.Mesurer(); T.Vrai(b.N + n.N > 5, "aucune mesure"); return $"box {b.Ms:0.0} ms (pire {b.Pire:0}, perte {b.Perte:0} %), Internet {n.Ms:0.0} ms (pire {n.Pire:0}, gigue {n.Gigue:0.0}) : {Sonar.Dire(Sonar.Juger(b, n), s.SansFil).titre}"; }

    [Test("Souffle : l'encrassement se voit, une partie plus dure ne compte pas")]
    public static void Poussiere()
    {
        var s = new Souffle(new Dictionary<int, List<JourChaud>>()); var j = new DateTime(2026, 1, 1); for (int i = 0; i < 40; i++) { s.Noter(121, 66 + i * .25, j.AddDays(i)); if (i % 3 == 0) s.Noter(60, 52 + i * .25, j.AddDays(i)); } var d = s.Derive(); T.Vrai(d is { degres: > 7 and < 10, jours: 39 }, $"{d}");
        var p = new Souffle(new Dictionary<int, List<JourChaud>>()); for (int i = 0; i < 40; i++) p.Noter(i < 20 ? 60 : 140, i < 20 ? 52 : 71, j.AddDays(i)); T.Vrai(Math.Abs(p.Derive()?.degres ?? 0) < .5, "effort confondu avec poussière"); T.Vrai(new Souffle(new Dictionary<int, List<JourChaud>>()).Derive() == null, "sans relevé");
        T.Vrai(!Souffle.Stable(Enumerable.Range(0, 80).Select(i => (120.0, 50 + i * .2)).ToList()), "encore en train de monter"); T.Vrai(Souffle.Stable(Enumerable.Range(0, 80).Select(i => (120.0 + i % 5, 70.0)).ToList()), "stable");
    }
    [Test("Boîte noire : recolle, explique et cite ce qui est tombé en même temps")]
    public static void Pannes()
    {
        var t = new DateTime(2026, 5, 4, 20, 0, 0); var l = BoiteNoire.Raconter([new(t, "carte"), new(t.AddMinutes(20), "carte"), new(t.AddMinutes(21), "plantage", "monjeu.exe"), new(t.AddDays(2), "carte"), new(t.AddDays(3), "bleu", "", 0x124), new(t.AddDays(4), "arret"), new(t.AddDays(5), "plantage", "seul.exe"), .. Enumerable.Range(0, 9).Select(i => new Trace(t.AddDays(1).AddSeconds(i), "disque", "3"))]);
        T.Egal(5, l.Count, string.Join(" | ", l.Select(i => i.Titre))); T.Egal("Le PC s'est coupé net", l[0].Titre); T.Vrai(l[1].Pourquoi.Contains("processeur"), l[1].Pourquoi); T.Egal("Le disque n° 3 n'a pas répondu 9 fois", l[3].Titre); T.Vrai(l[4].Fois == 2 && l[4].Pourquoi.Contains("monjeu", StringComparison.OrdinalIgnoreCase), l[4].Pourquoi);
        T.Proche(1, BoiteNoire.Tranquille(l, t.AddDays(5)), .01); T.Egal(30.0, BoiteNoire.Tranquille([], t));
    }
    [Test("Boîte noire : les journaux de ce PC se lisent", Reel = true)]
    public static string Journaux() { var s = Stopwatch.StartNew(); var l = BoiteNoire.Lire(); return $"{l.Count} incidents en 30 jours, lus en {s.ElapsedMilliseconds} ms\n" + string.Join("\n", l.Take(12).Select(i => $"         {i.Debut:dd/MM HH:mm} {i.Titre}. {i.Pourquoi}")); }

    [Test("Douane : le premier passage ne dénonce personne, les suivants si")]
    public static void Passage()
    {
        StartupItem S(string n, bool on = true) => new() { Nom = n, ValueName = n, Source = "Ton compte", Actif = on }; var r = new Douane.Registre(); var m = new DateTime(2026, 3, 1); T.Egal(0, Douane.Comparer(r, [S("a"), S("b")], m).Count); T.Egal(0, Douane.Comparer(r, [S("a"), S("b"), S("c", false)], m).Count, "coupé d'avance");
        var n = Douane.Comparer(r, [S("a"), S("d")], m); T.Egal("d", n.Single().Nom); T.Egal(0, Douane.Comparer(r, [S("a"), S("b"), S("d")], m).Count, "annoncé deux fois"); Douane.Comparer(r, [S("a")], m.AddDays(40)); T.Egal(0, r.Arrivees.Count, "oubli après un mois");
    }
    [Test("Ronde : passe seulement quand personne n'est là, et ne touche pas au récent")]
    public static void Menage()
    {
        T.Vrai(Ronde.Moment(700, false, false, 10, 5), "calme"); foreach (var (i, j, d, c, q) in new[] { (30.0, false, false, 10.0, 5.0), (700, true, false, 10, 5), (700, false, true, 10, 5), (700, false, false, 80, 5), (700, false, false, 10, 90) }) T.Vrai(!Ronde.Moment(i, j, d, c, q), $"{i} {j} {d} {c} {q}");
        foreach (var i in Ronde.Restes()) { T.Vrai(i.Age >= TimeSpan.FromDays(7), i.Id); T.Vrai(i.BloquePar == null && !i.Corbeille, i.Id + " n'est pas un reste"); }
        var f = Path.Combine(Path.GetTempPath(), "survolt-ronde-" + Environment.ProcessId); Directory.CreateDirectory(f); try { var vieux = Path.Combine(f, "vieux.txt"); var neuf = Path.Combine(f, "neuf.txt"); File.WriteAllText(vieux, "x"); File.WriteAllText(neuf, "x"); File.SetLastWriteTimeUtc(vieux, DateTime.UtcNow.AddDays(-9)); var stop = new CancellationTokenSource(); stop.Cancel(); T.Egal(0, Cleaner.CleanDir(f, TimeSpan.FromDays(7), stop.Token).Fichiers, "arrêt ignoré"); T.Egal(1, Cleaner.CleanDir(f, TimeSpan.FromDays(7)).Fichiers); T.Vrai(File.Exists(neuf) && !File.Exists(vieux), "mauvais fichier"); } finally { Directory.Delete(f, true); }
    }

    [Test("Réserve : les petits fichiers d'abord, jamais plus que la place, jamais un SSD de force")]
    public static void Reserver()
    {
        const long Mo = 1L << 20, Go = 1L << 30; var l = Reserve.Choisir([("a.pak", 900 * Mo), ("b.dll", 4 * Mo), ("film.mp4", 50 * Mo), ("c.pak", 200 * Mo), ("d.bin", Mo)], 500 * Mo); T.Egal("d.bin,b.dll,c.pak,a.pak", string.Join(",", l.Select(x => x.chemin))); T.Egal(500 * Mo, l.Sum(x => x.taille), "place");
        EtatMemoire M(long dispo) => new(32 * Go, dispo, 0, 0, 0, 0, 0, 0, 0); T.Egal(10 * Go, Reserve.Place(M(20 * Go))); T.Egal(2 * Go, Reserve.Place(M(10 * Go))); T.Egal(0L, Reserve.Place(M(6 * Go)));
        var m = new DateTime(2026, 6, 1); GameEntry G(string id, int jours) => new() { Id = id, Dernier = m.AddDays(-jours) }; var jeux = new[] { G("vieux", 90), G("hier", 1), G("semaine", 6) }; T.Egal("hier", Reserve.Suivant(jeux, null, true, _ => false, m)?.Id); T.Egal("semaine", Reserve.Suivant(jeux, null, true, g => g.Id == "hier", m)?.Id); T.Vrai(Reserve.Suivant(jeux, null, false, _ => false, m) == null, "PC occupé"); T.Egal("vieux", Reserve.Suivant(jeux, jeux[0], false, _ => false, m)?.Id, "jeu lancé");
    }
    [Test("Réserve : ce qui est lu en fond reste vraiment en mémoire", Reel = true)]
    public static async Task<string> Garder()
    {
        var d = Path.Combine(Path.GetTempPath(), "survolt-reserve-" + Environment.ProcessId); Directory.CreateDirectory(d); try
        {
            var f = Path.Combine(d, "donnees.pak"); using (var w = new FileStream(f, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, FileOptions.WriteThrough)) { var b = new byte[1 << 20]; Random.Shared.NextBytes(b); for (int i = 0; i < 300; i++) w.Write(b); } double a = Reserve.Attente(f); T.Vrai(a > 0, "disque illisible"); // la lecture directe vide aussi ce fichier de la mémoire
            var r = new Reserve(); var e = await r.Remplir("x", "Jeu", d, 1L << 30); T.Vrai(e is { Fini: true, Lus: 300L << 20 }, $"{e}"); double p = Reserve.Presente(f, 80); T.Vrai(p > .9, $"{p * 100:0} % en mémoire"); return $"{a:0.00} ms par lecture sur le disque, {p * 100:0} % en mémoire après";
        } finally { Directory.Delete(d, true); }
    }
    [Test("Prélude : seules les applis de tous les jours attendent dès le début")]
    public static void Reveil() { var m = new DateTime(2026, 6, 1); Habitude H(int fois, int jours) => new() { Fois = fois, Dernier = m.AddDays(-jours) }; T.Egal("b,a", string.Join(",", Prelude.Quotidiennes(new Dictionary<string, Habitude> { ["a"] = H(6, 1), ["b"] = H(40, 2), ["rare"] = H(2, 0), ["ancienne"] = H(90, 30) }, m))); }
}
