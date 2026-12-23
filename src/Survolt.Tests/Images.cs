namespace Survolt.Tests;

/// <summary>Mirage jugé sur des scènes dont on connaît la vraie image du milieu.</summary>
public static class Images
{
    public static double Psnr(byte[] a, byte[] b) { double s = 0; int n = 0; for (int i = 0; i < a.Length; i++) if (i % 4 != 3) { double d = a[i] - b[i]; s += d * d; n++; } return s == 0 ? 99 : 10 * Math.Log10(255 * 255 / (s / n)); }

    // ---------------- une partie simulée de bout en bout, comparée à la vérité ----------------
    /// <summary>Résultat d'une partie : ressemblance à la vérité et retard qui colle le mieux, pour Mirage et pour le jeu seul.</summary>
    public sealed record Partie(double Mirage, double RetardMirage, double RetardMonde, double Seul, double RetardSeul, double Pire, double PireSeul, double Clignote, double ClignoteSeul, double Tremble, double TrembleSeul, string Detail);
    static double Geste(double t) => 210 * Math.Sin(t * 1.7) + 90 * Math.Sin(t * 4.3 + 1) + 30 * Math.Sin(t * 9.1) + 260 * (1 / (1 + Math.Exp(-(t - 1.9) * 22))) - 200 * (1 / (1 + Math.Exp(-(t - 2.7) * 16)));
    static double Haut(double t) => 50 * Math.Sin(t * 1.1 + 2) + 22 * Math.Sin(t * 3.7);
    public static Partie Jouer(Graphique g, double ips, double hz, bool souris, double marche = 1, double gigue = 1.5, double debut = 2.45, int montrer = 54, int l = 960, int h = 540, string? images = null, bool bouge = true, double latence = 12, double lunette = 0)
    {
        const double Sens = .0032; using var jeu = new PetitJeu(g, l, h); using var ant = new Anticipateur(g, l, h); using var cible = g.Creer(l, h, Graphique.BGRA, cible: true); var men = new Meneur(ant, l); var r = new Random(4); double tour = 1000 / hz; double Lunette(Func<double, double> f, double t) => lunette == 0 || t < 4.35 ? f(t) : f(4.35) + (f(t) - f(4.35)) * lunette; double Geste(double t) => Lunette(Images.Geste, t); double Haut(double t) => Lunette(Images.Haut, t);
        void Dessiner(double t, double regard = double.NaN) { t /= 1000; regard = double.IsNaN(regard) ? t : regard / 1000; jeu.Dessiner(t, bouge ? Geste(regard) * Sens : 0, bouge ? Haut(regard) * Sens : 0, marche * t, true, 2); }
        // La souris parle mille fois par seconde, par crans entiers
        double fin = (debut + 3) * 1000; double cx = 0, cy = 0; if (souris) for (double t = 0; t < fin; t += 1) { double x = Math.Round(Images.Geste(t / 1000) * 4), y = Math.Round(Images.Haut(t / 1000) * 4); if (x != cx || y != cy) men.Main.Bouger((long)(t * 1e4), x - cx, y - cy); cx = x; cy = y; }
        var arrivees = new Queue<(double vue, double jeton, double sim)>(); for (int n = 1; n / ips * 1000 < fin; n++) { double sim = n * 1000 / ips + (r.NextDouble() - .5) * 2 * gigue, pres = Math.Ceiling((sim + latence) / tour) * tour; arrivees.Enqueue((pres + 1.2, pres, sim)); }
        double montre = 0, dernierSim = 0; int pris = 0; var mir = new List<(double t, byte[] img)>(); var seul = new List<(double t, byte[] img)>(); byte[] vraie = []; double fpsPrec = -1; var chemin = new List<(double t, double x, double brut)>();
        for (double v = 0; pris < montrer && v < fin; v += tour)
        {
            // On peint juste avant le tour d'écran ; ce que l'on peint se voit au tour suivant
            double peint = v - 2; int nb = 0; (double, double, double) a = default; while (arrivees.Count > 0 && arrivees.Peek().vue <= peint) { a = arrivees.Dequeue(); nb++; } if (nb > 0) { dernierSim = a.Item3; Dessiner(dernierSim); g.Copier(ant.Place.Tex, jeu.Image.Tex); men.Recevoir(a.Item2 * 1e4, nb); men.Conclure(true); }
            if (ant.Vraies < 3) continue; var (av, cam) = men.Viser(peint * 1e4); if (v < debut * 1000) continue; ant.Peindre(cible.Rtv, av, cam); double fo = PetitJeu.Focale * l; chemin.Add((v + tour, -Geste(dernierSim / 1000) * Sens * fo + cam.X, -Geste(dernierSim / 1000) * Sens * fo)); mir.Add((v + tour, g.Lire(cible.Tex, l, h))); if (fpsPrec != dernierSim) { fpsPrec = dernierSim; vraie = g.Lire(ant.TexDerniere, l, h); } seul.Add((v + tour, vraie)); pris++; montre = v;
        }
        // Pour chaque retard possible, la vérité à cet instant-là : le meilleur accord dit à la fois la qualité et le retard ressenti.
        // Le regard et le monde ont chacun le leur : avec la souris, le regard est en avance sur les personnages
        double[] Noter(List<(double t, byte[] img)> l2, double monde, double regard) { var p = new double[l2.Count / 3]; for (int i = 0; i < p.Length; i++) { Dessiner(l2[i * 3].t - monde, l2[i * 3].t - regard); p[i] = Psnr(l2[i * 3].img, g.Lire(jeu.Image.Tex, l, h)); } return p; }
        double Moy(double[] p) => 10 * Math.Log10(1 / p.Average(x => Math.Pow(10, -x / 10)));
        (double[] par, double monde, double regard) Meilleur(List<(double t, byte[] img)> l2, bool separe)
        {
            double m = -1, rm2 = 0, rr = 0; double[] mp = []; void Voir(double w, double r) { var p = Noter(l2, w, r); double q = Moy(p); if (q > m) { m = q; rm2 = w; rr = r; mp = p; } } for (double r = -8; r <= 60; r += 4) Voir(r, r);
            if (separe && bouge) for (int tour = 0; tour < 2; tour++) { double w = rm2; for (double r = -8; r <= 48; r += tour == 0 ? 4 : 2) Voir(w, r); double q = rr; for (double r = Math.Max(-8, w - 24); r <= w + 24; r += 4) Voir(r, q); } return (mp, rm2, rr);
        }
        var (pm, wm, rm) = Meilleur(mir, true); var (ps, ws, rs) = Meilleur(seul, false); double nm = Moy(pm), ns = Moy(ps);
        // Clignotement : l'image change-t-elle d'un tour d'écran à l'autre autrement que la vérité ne change ?
        double Clig(List<(double t, byte[] img)> l2, double monde, double regard) { double s = 0; int n = 0; byte[] v0 = [], e0 = []; for (int i = 0; i < Math.Min(18, l2.Count); i++) { Dessiner(l2[i].t - monde, l2[i].t - regard); var v1 = g.Lire(jeu.Image.Tex, l, h); if (i > 0) { double d = 0; for (int k = 1; k < v1.Length; k += 4) { double x = (l2[i].img[k] - e0[k]) - (v1[k] - v0[k]); d += x * x; } s += Math.Sqrt(d / (v1.Length / 4)); n++; } v0 = v1; e0 = l2[i].img; } return s / n; }
        // Tremblement : écart entre le chemin du regard affiché et le vrai, une fois retirés le retard constant et les dérives lentes, que l'œil ne voit pas
        double Tremble(Func<(double t, double x, double brut), double> f) { double m = 1e9; double fo = PetitJeu.Focale * l; int w = (int)(.045 * hz); for (double r = -8; r <= 60; r += .5) { var e = chemin.Select(c => f(c) + Geste((c.t - r) / 1000) * Sens * fo).ToArray(); double q = 0; for (int i = 0; i < e.Length; i++) { int a = Math.Max(0, i - w), b = Math.Min(e.Length - 1, i + w); double x = e[i] - e[a..(b + 1)].Average(); q += x * x; } q = Math.Sqrt(q / e.Length); if (q < m) m = q; } return m; }
        if (Environment.GetEnvironmentVariable("SURVOLT_TRACE") != null) { double fo = PetitJeu.Focale * l; Console.WriteLine(string.Join(" ", chemin.Select(c => $"{c.t:0}:{c.x + Geste((c.t - 12) / 1000) * Sens * fo:0.0}/{c.x - c.brut:0}"))); }
        if (images != null) for (int i = 0; i < 6; i++) { File.WriteAllBytes($"{images}_{i}_m.raw", mir[i * 2].img); File.WriteAllBytes($"{images}_{i}_s.raw", seul[i * 2].img); Dessiner(mir[i * 2].t - wm, mir[i * 2].t - rm); File.WriteAllBytes($"{images}_{i}_v.raw", g.Lire(jeu.Image.Tex, l, h)); }
        return new(nm, rm, wm, ns, rs, pm.Min(), ps.Min(), Clig(mir, wm, rm), Clig(seul, ws, rs), bouge ? Tremble(c => c.x) : 0, bouge ? Tremble(c => c.brut) : 0, $"accord souris {men.Main.Accord:0.00}, gain {men.Main.Kx:0.000} (vrai {-Sens * PetitJeu.Focale * l / 4:0.000}), retard appris {men.Main.Retard / 1e4:0} ms (vrai {latence + tour / 2:0}), confiance {men.Main.Confiance:0.00}, {men.Main.Revisions} révisions, caméra suivie par {ant.Suivi:P0}, champ {2 * Math.Atan(l * .5 * Math.Sqrt(ant.Courbure)) * 180 / Math.PI:0}°");
    }

    [Test("Labo couts", Reel = true)]
    public static string LaboCouts() { if (Environment.GetEnvironmentVariable("SURVOLT_LABO") == null) return "demande SURVOLT_LABO"; using var g = new Graphique(); foreach (var (l, h, f) in new[] { (1920, 1080, 1), (1920, 1080, 2), (2560, 1440, 1), (2560, 1440, 2), (3840, 2160, 2) }) { var (v, m, r) = Demonstration.Couts(g, l, h, f, 60); Console.WriteLine($"  {l}x{h} finesse {f} : {v:0.00} ms par vraie image, {m:0.00} ms par image inventee, {r:0.00} ms de processeur"); } return ""; }

    [Test("Labo Mirage", Reel = true)]
    public static string Labo()
    {
        var seul = Environment.GetEnvironmentVariable("SURVOLT_CAS");         var dir = Environment.GetEnvironmentVariable("SURVOLT_LABO"); if (dir == null) return "demande SURVOLT_LABO"; using var g = new Graphique(); foreach (var (nom, ips, hz, souris, marche, bouge) in new[] { ("60 vers 180, souris", 60.0, 180.0, true, 1.0, true), ("60 vers 180, lunette souris", 60, 180, true, 1, true), ("60 vers 180, manette", 60, 180, false, 1, true), ("60 vers 180, camera fixe", 60, 180, false, 0, false), ("40 vers 180, souris", 40, 180, true, 1, true), ("90 vers 180, souris", 90, 180, true, 1, true) })
        { if (seul != null && !nom.Contains(seul)) continue; var c = System.Diagnostics.Stopwatch.StartNew(); var p = Jouer(g, ips, hz, souris, marche, images: Path.Combine(dir, nom.Replace(" ", "_").Replace(",", "")), bouge: bouge, lunette: nom.Contains("lunette") ? .4 : 0, debut: nom.Contains("lunette") ? 4.25 : 2.45); Console.WriteLine($"  {nom,-26} Mirage {p.Mirage:0.0} dB (pire {p.Pire:0.0}) regard {p.RetardMirage:0} ms monde {p.RetardMonde:0} ms, clignote {p.Clignote:0.00} tremble {p.Tremble:0.00} | jeu seul {p.Seul:0.0} dB (pire {p.PireSeul:0.0}) a {p.RetardSeul:0} ms, saute {p.ClignoteSeul:0.00} tremble {p.TrembleSeul:0.00} | {p.Detail} [{c.Elapsed.TotalSeconds:0} s]"); } return "";
    }

    [Test("Mirage : la caméra se retrouve malgré les personnages et l'arme")]
    public static void CameraJuste()
    {
        var r = new Random(3); var v = new Camera(17.4, -3.2, Camera.DeChamp(84, 1920), .0021, -.0034); var l = new List<Camera.Point>(); for (int i = 0; i < 500; i++) { double x = r.NextDouble() * 1920 - 960, y = r.NextDouble() * 1080 - 540; var (a, b) = v.En(x, y); if (i % 10 < 3) (a, b) = i % 10 == 0 ? (0, 0) : (a - 25 + r.NextDouble() * 6, b + r.NextDouble() * 4); l.Add(new((float)x, (float)y, (float)(a + r.NextDouble() * .4 - .2), (float)(b + r.NextDouble() * .4 - .2), 1)); }
        var (c, part) = Camera.Trouver(l.ToArray(), v.Courbure); T.Vrai(Math.Abs(c.X - v.X) < .1 && Math.Abs(c.Y - v.Y) < .1, $"glissement {c.X:0.00} {c.Y:0.00}"); T.Vrai(Math.Abs(c.Zoom - v.Zoom) < 3e-4 && Math.Abs(c.Tour - v.Tour) < 3e-4, $"zoom {c.Zoom:0.0000}, rotation {c.Tour:0.0000}"); T.Vrai(part is > .6 and < .8, $"part du décor {part:0.00}");
    }
    static Poignet Eleve(double k, double retard, double secondes, Func<double, double>? autre = null, double gigue = 2, double lunette = 1)
    {
        var p = new Poignet(); var r = new Random(5); double cx = 0, cy = 0, avant = 0, ax = 0, ay = 0, tz = secondes - .6; double Vu(double t) => t < tz ? Geste(t) : Geste(tz) + (Geste(t) - Geste(tz)) * lunette;
        for (double t = 0; t < secondes; t += .001) { double x = Math.Round(Geste(t) * 4), y = Math.Round(Haut(t) * 4); if (x != cx || y != cy) p.Bouger((long)(t * 1e7), x - cx, y - cy); cx = x; cy = y; double n = Math.Floor(t * 60) / 60; if (n <= avant) continue; double s = n - retard / 1000 + (r.NextDouble() - .5) * gigue / 1000, gx = (autre == null ? Vu(s) : autre(s)) * 4 * k, gy = autre == null ? Haut(s) * 4 * k : 0; if (avant > 0) p.Apprendre(avant * 1e7, n * 1e7, gx - ax, gy - ay, true); (ax, ay, avant) = (gx, gy, n); } return p;
    }
    [Test("Mirage : la main est apprise, avec son retard, malgré un jeu irrégulier")]
    public static void MainApprise() { var p = Eleve(-.42, 24, 5); T.Vrai(Math.Abs(p.Kx / -.42 - 1) < .03 && Math.Abs(p.Ky / -.42 - 1) < .05, $"échelle {p.Kx:0.000} {p.Ky:0.000}"); T.Vrai(Math.Abs(p.Retard / 1e4 - 24) < 3, $"retard {p.Retard / 1e4:0.0} ms"); T.Vrai(p.Confiance > .9, $"confiance {p.Confiance:0.00}"); }
    [Test("Mirage : une main régulière et des pas de côté ne trompent pas le retard")]
    public static string MainReguliere()
    {
        double pire = 0;
        // Une visite toute en douceur : rien de brusque pour trahir le retard, et le jeu glisse de côté pendant que la tête tourne
        foreach (var (retard, ips, releves) in new[] { (12.0, 60, 1000), (24.0, 60, 8000), (30.0, 30, 1000), (18.0, 120, 8000) })
        {
            var p = new Poignet(); var r = new Random(7); double cx = 0, avant = 0, ax = 0; double Main(double t) => 420 * Math.Sin(t * 1.4) + 100 * Math.Sin(t * 2.8); double Pas(double t) => 64 * Math.Sin(t * .5) + 25 * t;
            for (double t = 0; t < 9; t += 1.0 / releves) { double x = Math.Round(Main(t) * 16) / 4; if (x != cx) p.Bouger((long)(t * 1e7), x - cx, 0); cx = x; double n = Math.Floor(t * ips) / ips; if (n <= avant) continue; long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); double s = n - retard / 1000 + (r.NextDouble() - .5) * .001, gx = Main(s) * 4 * -.42 + Pas(n) + (r.NextDouble() - .5) * .2; if (avant > 0) p.Apprendre(avant * 1e7, n * 1e7, gx - ax, 0, true); (ax, avant) = (gx, n); if (t > 1) pire = Math.Max(pire, System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds); }
            T.Vrai(Math.Abs(p.Retard / 1e4 - retard) < 4, $"retard {p.Retard / 1e4:0.0} ms au lieu de {retard:0}, à {ips} images et {releves} relevés par seconde"); T.Vrai(Math.Abs(p.Kx / -.42 - 1) < .05, $"échelle {p.Kx:0.000}");
        }
        return $"au pire {pire:0.0} ms de calcul par image";
    }
    [Test("Mirage : une souris qui ne commande pas l'image est ignorée")]
    public static void MainIgnoree() { var p = Eleve(-.42, 24, 5, t => 160 * Math.Sin(t * 2.9 + .4)); T.Vrai(p.Confiance < .1, $"confiance {p.Confiance:0.00}, accord {p.Accord:0.00}"); }
    [Test("Mirage : viser à la lunette est compris en une demi-seconde")]
    public static void Lunette() { var p = Eleve(-.42, 24, 6.6, lunette: .4); T.Vrai(Math.Abs(p.Kx / -.168 - 1) < .12, $"échelle {p.Kx:0.000} au lieu de -0,168"); }
    [Test("Tempo : une horloge droite sort d'arrivées irrégulières")]
    public static void Horloge() { var t = new Tempo(); var r = new Random(2); double pire = 0; for (int i = 0; i < 90; i++) { double vrai = i * 166_667.0; t.Recevoir(Math.Ceiling((vrai + r.NextDouble() * 20_000) / 55_555) * 55_555); if (i > 30) pire = Math.Max(pire, Math.Abs(t.Heure - vrai - 38_000)); } T.Vrai(Math.Abs(t.Pas - 166_667) < 1_500, $"pas {t.Pas:0}"); T.Vrai(pire < 28_000, $"écart {pire / 1e4:0.0} ms, contre 5,5 à l'arrivée"); }
    [Test("Arbitre : Mirage s'allège puis renonce s'il coûte des images, pas si la scène est lourde")]
    public static void ArbitreJuste()
    {
        static List<Arbitre.Avis> Jouer(Func<bool, int, double, double> fps, Arbitre a) { var l = new List<Arbitre.Avis>(); bool on = true; double t = 0; a.Partir(fps(false, 1, 0), 0); for (; t < 60; t++) { var v = on ? a.Pendant(fps(true, a.Finesse, t), t) : a.Sans(fps(false, a.Finesse, t), t); if (on && v == Arbitre.Avis.Couper) { on = false; l.Add(v); } else if (!on && v != Arbitre.Avis.Couper) { l.Add(v); if (v == Arbitre.Avis.Renoncer) return l; on = true; a.Partir(fps(false, 1, t), t); } } return l; }
        T.Egal(0, Jouer((on, f, t) => on ? 57 : 60, new()).Count, "aucune alerte pour 5 %"); var a = new Arbitre(); var l1 = Jouer((on, f, t) => on ? 40 : 60, a); T.Egal(Arbitre.Avis.Renoncer, l1[^1], "renonce"); T.Vrai(l1.Contains(Arbitre.Avis.Alleger) && a.Perte is > .3 and < .36, $"allégé d'abord, perte {a.Perte:0.00}"); var l2 = Jouer((on, f, t) => t < 2 ? 60 : 41, new()); T.Egal(Arbitre.Avis.Continuer, l2[^1], "scène lourde : Mirage reste"); var b = new Arbitre(); Jouer((on, f, t) => on ? f == 1 ? 45 : 58 : 60, b); T.Egal(2, b.Finesse, "la version légère suffit");
    }
    [Test("Mirage : le regard suit la main, quatre fois moins saccadé que le jeu seul", Reel = true)]
    public static string MirageMain() { using var g = new Graphique(); var p = Jouer(g, 60, 180, true, montrer: 27); T.Vrai(p.Tremble < p.TrembleSeul / 4, $"tremblement {p.Tremble:0.00} contre {p.TrembleSeul:0.00}"); T.Vrai(p.RetardMirage <= p.RetardSeul - 16, $"retard {p.RetardMirage} contre {p.RetardSeul} ms"); return $"tremblement {p.Tremble:0.00} point contre {p.TrembleSeul:0.00}, regard {p.RetardMirage:0} ms après la main contre {p.RetardSeul:0}"; }
    [Test("Mirage : à la manette aussi, plus fluide et sans retard ajouté", Reel = true)]
    public static string MirageManette() { using var g = new Graphique(); var p = Jouer(g, 60, 180, false, montrer: 27); T.Vrai(p.Tremble < p.TrembleSeul / 2, $"tremblement {p.Tremble:0.00} contre {p.TrembleSeul:0.00}"); T.Vrai(p.RetardMirage <= p.RetardSeul, $"retard {p.RetardMirage} contre {p.RetardSeul} ms"); return $"tremblement {p.Tremble:0.00} point contre {p.TrembleSeul:0.00}, retard {p.RetardMirage:0} ms contre {p.RetardSeul:0}"; }
    [Test("Mirage : l'arme et les compteurs ne tremblent pas quand le regard tourne", Reel = true)]
    public static void ArmeFixe()
    {
        using var g = new Graphique(); const int l = 960, h = 540; using var jeu = new PetitJeu(g, l, h); using var a = new Anticipateur(g, l, h); using var c = g.Creer(l, h, Graphique.BGRA, cible: true); for (int i = 0; i < 9; i++) { jeu.Dessiner(1 + i / 60.0, i * .03, 0, 0, true, 2); g.Copier(a.Place.Tex, jeu.Image.Tex); a.Arriver(a.Cam); a.Comprendre(true); }
        T.Vrai(Math.Abs(a.Cam.X + .03 * PetitJeu.Focale * l) < .6, $"caméra {a.Cam.X:0.0}"); a.Peindre(c.Rtv, .5, a.Cam.Fois(.5)); var v = g.Lire(a.TexDerniere, l, h); var m = g.Lire(c.Tex, l, h); int faux = 0, n = 0; for (int y = 430; y < 535; y++) for (int x = 690; x < 720; x++) { int o = (y * l + x) * 4; n++; if (Math.Abs(v[o] - m[o]) > 12) faux++; } T.Vrai(faux < n * .02, $"{faux} points de l'arme déplacés sur {n}"); int bouge = 0; for (int x = 200; x < 600; x++) { int o = (300 * l + x) * 4; if (Math.Abs(v[o + 1] - m[o + 1]) > 6) bouge++; } T.Vrai(bouge > 40, "le décor, lui, avance");
    }
    /// <summary>Un sol sombre et peu contrasté, une lampe posée sur l'écran qui s'éteint, un compteur. Le sol restait collé à l'écran pour toujours pendant que le reste tournait.</summary>
    [Test("Mirage : un sol sombre ne reste pas collé à l'écran, le compteur si", Reel = true)]
    public static string SolSombre()
    {
        const int l = 960, h = 540, large = 2400; var r = new Random(4); var sol = new float[large * h]; for (int i = 0; i < 9000; i++) { int x0 = r.Next(large), y0 = r.Next(h), t = r.Next(3, 9); float v = r.Next(-3, 4); for (int y = y0; y < Math.Min(h, y0 + t); y++) for (int x = x0; x < Math.Min(large, x0 + t); x++) sol[y * large + x] = v; }
        for (int y = 0; y < h; y++) for (int x = 0; x < large; x++) if (y % 90 < 2 || x % 130 < 2) sol[y * large + x] = -9; using var g = new Graphique(); using var a = new Anticipateur(g, l, h); using var env = g.Creer(l, h, Graphique.BGRA); using var c = g.Creer(l, h, Graphique.BGRA, cible: true);
        bool Compteur(int x, int y) => x is >= 40 and < 200 && y is >= 480 and < 510; byte[] Voir(double pos, bool lampe)
        {
            var b = new byte[l * h * 4]; for (int y = 0; y < h; y++) for (int x = 0; x < l; x++) { double q = pos + x; int i = (int)q; double f = q - i, v = 34 + sol[y * large + i] * (1 - f) + sol[y * large + i + 1] * f; if (lampe) v += 90 * Math.Clamp((230 - Math.Sqrt((x - 480.0) * (x - 480) + (y - 270.0) * (y - 270))) / 60, 0, 1); if (Compteur(x, y)) v = x % 20 < 12 ? 210 : 60; int o = (y * l + x) * 4; b[o] = b[o + 1] = b[o + 2] = (byte)v; b[o + 3] = 255; } return b;
        }
        double p = 0; for (int i = 0; i < 44; i++) { p = 20 + i * 14.3; g.Envoyer(env, Voir(p, i < 16)); g.Copier(a.Place.Tex, env.Tex); a.Arriver(a.Cam); a.Comprendre(true); }
        var d = a.Decoupe(); int dl = d.Length > l * h / 2 ? l : l / 2, k = l / dl, colle = 0, n = 0; for (int y = 0; y < h / k; y++) for (int x = 0; x < dl; x++) { int X = x * k, Y = y * k; if (X is >= 10 and < 230 && Y is >= 450) continue; n++; if ((float)d[y * dl + x].fixe > .5f) colle++; }
        a.Peindre(c.Rtv, .5, a.Cam.Fois(.5)); var m = g.Lire(c.Tex, l, h); var vrai = Voir(p + 7.15, false); int casse = 0, nc = 0; double faux = 0, seul = 0; var avant = Voir(p, false); for (int y = 0; y < h; y++) for (int x = 0; x < l; x++) { int o = (y * l + x) * 4; if (Compteur(x, y)) { nc++; if (Math.Abs(m[o] - vrai[o]) > 12) casse++; } else { faux += Math.Abs(m[o] - vrai[o]); seul += Math.Abs(avant[o] - vrai[o]); } }
        string dit = $"{100.0 * colle / n:0.0} % du sol collé, compteur abîmé à {100.0 * casse / nc:0.0} %, {seul / faux:0.0} fois plus juste que l'image répétée"; T.Vrai(colle < n * .05, dit); T.Vrai(casse < nc * .02, dit); T.Vrai(faux < seul * .6, dit); return dit;
    }
    [Test("Cadence : la fréquence se calcule juste, même avec des réveils en retard")]
    public static string Frequence()
    {
        var r = new Random(5); var l = Enumerable.Range(0, 300).Select(i => (i % 37 == 0 ? 2 : 1) / 143.98 + (r.NextDouble() - .5) * .0004).ToList(); double h = Cadence.DepuisIntervalles(l); T.Vrai(Math.Abs(h - 143.98) < .6, $"{h:0.00}"); T.Egal(0.0, Cadence.DepuisIntervalles([.01]), "trop court"); T.Vrai(Cadence.Marches(75).SequenceEqual([80, 85]), "marches à 75"); T.Vrai(Cadence.Marches(144).SequenceEqual([145, 150, 155, 160, 165]), "marches à 144"); var (c, m) = Cadence.Pousser(new(1920, 2080, 1080, 1111, 17333, 75000), 80); T.Vrai(Math.Abs(c * 1e4 / 2080 / 1111 - 80) < .01 && m == 80000, "horloge"); return $"{h:0.00} Hz";
    }

    [Test("Cadence : le signal lu dans le pilote est celui mesuré sur l'écran", Reel = true)]
    public static string Reelle()
    {
        var l = new List<string>(); foreach (var s in DisplayInfo.Screens().Where(s => !s.Virtual)) { double m = Cadence.Mesurer(s.Device); T.Vrai(Math.Abs(m - s.Hz) < 1.5, $"{s.Device} : mesuré {m:0.00}, annoncé {s.Hz}"); var p = Cadence.Lire(s.Device); if (p is { } x) { T.Vrai(x.LargeurVue == s.Width && x.HauteurVue == s.Height, $"{x} contre {s}"); T.Vrai(Math.Abs(x.Hz - m) < .5, $"pilote {x.Hz:0.00}, mesuré {m:0.00}"); } l.Add($"{s.Width} × {s.Height} : {m:0.00} Hz mesurés, {(p?.Hz ?? 0):0.00} au pilote"); } return string.Join(" ; ", l);
    }

    [Test("Cadence : le gardien rend l'écran seulement sans accord")]
    public static string Gardien() { using var e = new EventWaitHandle(false, EventResetMode.ManualReset, "SurvoltEssaiGarde"); e.Set(); T.Egal(0, Cadence.Veiller("", "SurvoltEssaiGarde", 5), "accord donné"); return "accord entendu"; }

    /// <summary>Points isolés que la vraie image n'a pas, et gros écarts avec elle, par image. Un personnage qui « clignote », c'est ça.</summary>
    static (double grains, double ecarts) Defauts(byte[] m, byte[] v, int l, int h)
    {
        int Lum(byte[] z, int o) => (z[o] * 29 + z[o + 1] * 150 + z[o + 2] * 77) >> 8; int g = 0, e = 0; Span<int> t = stackalloc int[9]; for (int y = 1; y < h - 1; y++) for (int x = 1; x < l - 1; x++)
        {
            int o = (y * l + x) * 4, a = Lum(m, o), b = Lum(v, o); if (Math.Abs(a - b) < 25) continue; if (Math.Abs(a - b) > 50) e++; for (int k = 0; k < 9; k++) t[k] = Lum(m, o + ((k / 3 - 1) * l + k % 3 - 1) * 4); t.Sort(); if (Math.Abs(a - t[4]) < 25) continue; for (int k = 0; k < 9; k++) t[k] = Lum(v, o + ((k / 3 - 1) * l + k % 3 - 1) * 4); t.Sort(); if (Math.Abs(b - t[4]) < 14) g++;
        } return (g, e);
    }
    [Test("Mirage : un personnage ne se couvre pas de points et ne reste pas en arrière", Reel = true)]
    public static string SansGrains()
    {
        const int l = 960, h = 540; const double ips = 60, hz = 180, retard = .025, tour = 9; using var g = new Graphique(); using var jeu = new PetitJeu(g, l, h); using var ant = new Anticipateur(g, l, h); using var cible = g.Creer(l, h, Graphique.BGRA, cible: true); var men = new Meneur(ant, l); double fo = PetitJeu.Focale * l;
        static (double t, double lacet, double tangage) Visite(double t) { double u = t % tour, p = u < tour / 2 ? u : tour - u; return (p * .82, .42 * Math.Sin(t * Math.PI * 4 / tour) + .1 * Math.Sin(t * Math.PI * 8 / tour), .05 * Math.Sin(t * Math.PI * 2 / tour) + .02); }
        double main = 9, mx = 0, my = 0, grains = 0, ecarts = 0, repete = 0; long rang = (long)(9 * ips); int n = 0; byte[] vraie = []; for (int i = 0; i < (int)(9 * hz); i++)
        {
            double t = 9 + i / hz; for (; main < t; main += .001) { var (_, y, p) = Visite(main); double x = Math.Round(y * 1200), z = Math.Round(p * 1200); if (x != mx || z != my) men.Main.Bouger((long)(main * 1e7), x - mx, z - my); mx = x; my = z; }
            long r = (long)Math.Floor(t * ips + 1e-6); while (rang < r) { rang++; var (s, _, _) = Visite(rang / ips); var (_, y, p) = Visite(rang / ips - retard); jeu.Dessiner(s, y, p, .5 * s); g.Copier(ant.Place.Tex, jeu.Image.Tex); men.Recevoir(rang / ips * 1e7, 1); men.Conclure(true); }
            var (av, cam) = men.Viser(t * 1e7); if (i < 4 * hz || i % 23 != 0 || av < .1) continue; ant.Peindre(cible.Rtv, av, cam); var m = g.Lire(cible.Tex, l, h); vraie = g.Lire(ant.TexDerniere, l, h); var (s2, _, _) = Visite((rang + av) / ips); var (_, y2, p2) = Visite(rang / ips - retard); jeu.Dessiner(s2, y2 - cam.X / fo, p2 + (men.Main.Ky < 0 ? -1 : 1) * cam.Y / fo, .5 * s2); var juste = g.Lire(jeu.Image.Tex, l, h); var d = Defauts(m, juste, l, h); grains += d.grains; ecarts += d.ecarts; repete += Defauts(vraie, juste, l, h).ecarts; n++;
        }
        grains /= n; ecarts /= n; repete /= n; T.Vrai(grains < 330, $"{grains:0} points isolés par image"); T.Vrai(ecarts < repete / 10, $"{ecarts:0} gros écarts contre {repete:0}"); return $"{grains:0} points isolés sur 518 400, {repete / ecarts:0} fois moins d'écarts qu'en répétant l'image";
    }
    [Test("Mirage : utile seulement quand le jeu est sous la fréquence de l'écran")]
    public static string QuandUtile() { T.Vrai(PiloteMirage.Utile(60, 144) && !PiloteMirage.Utile(140, 144) && !PiloteMirage.Utile(9, 144), "règle"); _ = Hdr.Actif; return $"HDR {(Hdr.Actif ? "actif" : "absent")}"; }
}
