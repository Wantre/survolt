namespace Survolt.Tests;

/// <summary>Mirage jugé sur des scènes dont on connaît la vraie image du milieu.</summary>
public static class Images
{
    // ---------------- une partie simulée de bout en bout, comparée à la vérité ----------------
    /// <summary>
    /// Ce que vaut une partie. « Taches » : part de l'image, en carrés de seize points, où l'on verrait une différence avec ce que le jeu aurait dessiné à cet instant.
    /// « Tremble » : écart du regard affiché au vrai, une fois retirés le retard constant et les dérives lentes, que l'œil ne voit pas. « Seul » : le jeu sans Mirage.
    /// </summary>
    public sealed record Partie(double Taches, double TachesSeul, double Grains, double Tremble, double TrembleSeul, double Retard, double RetardSeul, double Foyer, double Rotation, string Detail);
    const double Sens = .0032;
    static double Geste(double t) => 210 * Math.Sin(t * 1.7) + 90 * Math.Sin(t * 4.3 + 1) + 30 * Math.Sin(t * 9.1) + 260 * (1 / (1 + Math.Exp(-(t - 1.9) * 22))) - 200 * (1 / (1 + Math.Exp(-(t - 2.7) * 16)));
    static double Haut(double t) => 50 * Math.Sin(t * 1.1 + 2) + 22 * Math.Sin(t * 3.7);
    static int Lum(byte[] z, int o) => (z[o] * 29 + z[o + 1] * 150 + z[o + 2] * 77) >> 8;
    /// <summary>Part des carrés qui ne ressemblent pas à la vérité, et points isolés qu'elle n'a pas.</summary>
    static (double taches, double grains) Defauts(byte[] m, byte[] v, int l, int h)
    {
        int bx = l / 16, by = h / 16; var b = new double[bx * by]; int g = 0; Span<int> t = stackalloc int[9]; for (int y = 0; y < by * 16; y++) for (int x = 0; x < bx * 16; x++)
        {
            int o = (y * l + x) * 4; b[y / 16 * bx + x / 16] += Math.Max(Math.Abs(m[o] - v[o]), Math.Max(Math.Abs(m[o + 1] - v[o + 1]), Math.Abs(m[o + 2] - v[o + 2]))) / 256.0; int c = Lum(m, o), d = Lum(v, o); if (Math.Abs(c - d) < 25 || x < 1 || y < 1 || x > l - 2 || y > h - 2) continue;
            for (int k = 0; k < 9; k++) t[k] = Lum(m, o + ((k / 3 - 1) * l + k % 3 - 1) * 4); t.Sort(); if (Math.Abs(c - t[4]) < 25) continue; for (int k = 0; k < 9; k++) t[k] = Lum(v, o + ((k / 3 - 1) * l + k % 3 - 1) * 4); t.Sort(); if (Math.Abs(d - t[4]) < 14) g++;
        } return (b.Count(x => x > 22) * 100.0 / b.Length, g);
    }
    /// <summary>Joue une partie. « irregulier » : 0 pour un jeu bien réglé, 1 pour un jeu qui peine. « champ » : l'objectif que Mirage imagine en arrivant, celui du jeu étant de 84 degrés. « voile » : teinte posée sur l'image à cet instant.</summary>
    public static Partie Jouer(Graphique g, double ips, double hz, bool souris, double irregulier = 0, double marche = 1, double debut = 1.7, double duree = 1.3, int regarder = 5, double champ = 84, Func<double, double>? voile = null, bool arme = true)
    {
        const int l = 960, h = 540; const double fo = PetitJeu.Focale * l; using var jeu = new PetitJeu(g, l, h); using var ant = new Tisseur(g, l, h, champ: champ); using var cible = g.Creer(l, h, Graphique.BGRA, cible: true); using var env = g.Creer(l, h, Graphique.BGRA); var men = new Meneur(ant); var r = new Random(4); double tour = 1 / hz, fin = debut + duree;
        // La souris parle mille fois par seconde, par crans entiers, et le jeu ne connaît qu'elle
        static (double, double) Main(double t) => (Math.Round(Geste(t) * 4), Math.Round(Haut(t) * 4)); static (double lacet, double tangage) Vue(double t) { var (x, y) = Main(t); return (x / 4 * Sens, y / 4 * Sens); } byte[] Voir(double monde, double lacet, double tangage)
        {
            jeu.Dessiner(monde, lacet, tangage, marche * monde, arme, 2); var b = g.Lire(jeu.Image.Tex, l, h); if (voile?.Invoke(monde) is > 0 and var q) for (int i = 0; i < b.Length; i += 4) { b[i] = (byte)(b[i] * (1 - q)); b[i + 1] = (byte)(b[i + 1] * (1 - q)); b[i + 2] = (byte)(b[i + 2] * (1 - q) + 200 * q); } return b;
        }
        if (souris) { double cx = 0, cy = 0; for (double t = 0; t < fin; t += .001) { var (x, y) = Main(t); if (x != cx || y != cy) men.Main.Bouger((long)(t * 1e7), x - cx, y - cy); cx = x; cy = y; } }
        var arrivees = new Queue<(double jeton, double sim)>(); double lent = 0; for (double s = .02; s < fin;) { lent = lent * .8 + (r.NextDouble() - .5) * .6; double w = 1 / ips * Math.Exp(irregulier * (.45 * (r.NextDouble() + r.NextDouble() - 1) + .35 * lent)); arrivees.Enqueue((Math.Ceiling((s + w + .006) / tour) * tour, s)); s += w; }
        var sims = new List<double>(); var chemin = new List<(double t, double vu, double brut)>(); double ta = 0, ts = 0, gr = 0, rot = 0; int n = 0, nr = 0, num = 0; byte[] vraie = [];
        for (double v = 0; v < fin; v += tour)
        {
            // On peint juste avant le tour d'écran ; ce que l'on peint se voit au tour suivant
            double peint = v - .002; int nb = 0; (double jeton, double sim) a = default; while (arrivees.Count > 0 && arrivees.Peek().jeton + .001 <= peint) { a = arrivees.Dequeue(); nb++; } if (nb > 0)
            {
                sims.Add(a.sim); var (lx, ty) = Vue(a.sim); if (voile == null) { jeu.Dessiner(a.sim, lx, ty, marche * a.sim, arme, 2); g.Copier(ant.Place.Tex, jeu.Image.Tex); } else { g.Envoyer(env, Voir(a.sim, lx, ty)); g.Copier(ant.Place.Tex, env.Tex); } men.Recevoir(a.jeton * 1e7, nb); men.Conclure(true);
                if (sims.Count > 1 && v > debut) { double k = fo / ant.Foyer; var (l0, t0) = Vue(sims[^2]); var (x, y, z) = (ant.File[^1].Vers * Pivot.Debout(ty * k, (l0 - lx) * k, t0 * k).Inverse).Axe; rot += Math.Sqrt(x * x + y * y + z * z) * ant.Foyer; nr++; }
            }
            // La tête est connue en points au centre de l'image : l'angle vrai s'en déduit, même si l'objectif est encore mal connu
            if (ant.Vraies < 3) continue; var vi = men.Viser(peint * 1e7); if (v < debut) continue; int rang = ant.File.Count - vi.Paire; double sb = sims[^rang], sa = sims[^(rang + 1)], u = ant.Foyer / fo; var (lb, tb) = Vue(sb); double la = lb + vi.Lacet * u; chemin.Add((v + tour, la * fo, Vue(sims[^1]).lacet * fo)); if (num++ % regarder != 0) continue;
            ant.Peindre(cible.Rtv, vi); var m = g.Lire(cible.Tex, l, h); var juste = Voir(sa + vi.Temps * (sb - sa), la, tb + vi.Tangage * u); vraie = g.Lire(ant.TexDerniere, l, h); var d = Defauts(m, juste, l, h); ta += d.taches; gr += d.grains; var (ld, td) = Vue(v + tour - .035); ts += Defauts(vraie, Voir(v + tour - .035, ld, td), l, h).taches; n++;
        }
        (double tremble, double retard) Suivre(Func<(double t, double vu, double brut), double> f) { double mieux = 1e18, rr = 0; for (double q = -.01; q < .14; q += .001) { double e = chemin.Average(c => Math.Pow(f(c) - Geste(c.t - q) * Sens * fo, 2)); if (e < mieux) { mieux = e; rr = q; } } var x = chemin.Select(c => f(c) - Geste(c.t - rr) * Sens * fo).ToArray(); int w = (int)(.045 * hz); double s = 0; for (int i = 0; i < x.Length; i++) { double e = x[i] - x[Math.Max(0, i - w)..Math.Min(x.Length, i + w + 1)].Average(); s += e * e; } return (Math.Sqrt(s / x.Length), rr * 1000); }
        var (tm, rm) = Suivre(c => c.vu); var (tj, rj) = Suivre(c => c.brut); return new(ta / n, ts / n, gr / n, tm, tj, rm, rj, ant.Foyer / fo, rot / Math.Max(1, nr), $"accord souris {men.Main.Accord:0.00}, retard appris {men.Main.Retard / 1e4:0} ms, confiance {men.Main.Confiance:0.00}, décor suivi à {ant.Suivi:P0}");
    }

    [Test("Labo couts", Reel = true)]
    public static string LaboCouts() { if (Environment.GetEnvironmentVariable("SURVOLT_LABO") == null) return "demande SURVOLT_LABO"; using var g = new Graphique(); foreach (var (l, h, f) in new[] { (1920, 1080, 1), (1920, 1080, 2), (2560, 1440, 1), (2560, 1440, 2), (3840, 2160, 2) }) { var (v, m, r) = Demonstration.Couts(g, l, h, f, 60); Console.WriteLine($"  {l}x{h} finesse {f} : {v:0.00} ms par vraie image, {m:0.00} ms par image tissee, {r:0.00} ms de processeur"); } return ""; }

    [Test("Labo Mirage", Reel = true)]
    public static string Labo()
    {
        if (Environment.GetEnvironmentVariable("SURVOLT_LABO") == null) return "demande SURVOLT_LABO"; using var g = new Graphique(); foreach (var (ips, irr, hz, souris) in new[] { (60.0, 0.0, 180.0, true), (60, 1, 180, false), (40, 1, 180, true), (30, 1, 180, true), (25, 1, 144, true), (90, .5, 180, true), (45, 1, 75, true) }) { var p = Jouer(g, ips, hz, souris, irr); Console.WriteLine($"  {ips} vers {hz}{(irr > 0 ? " irregulier" : "")}, {(souris ? "souris" : "manette")} : taches {p.Taches:0.0} % (jeu seul {p.TachesSeul:0.0}), grains {p.Grains:0}, tremble {p.Tremble:0.00} ({p.TrembleSeul:0.0}), regard {p.Retard:0} ms ({p.RetardSeul:0}), rotation a {p.Rotation:0.0} point | {p.Detail}"); } return "";
    }

    /// <summary>Des points vus par un œil qui tourne, et qui avance peut-être, dans un décor à profondeurs variées. Une partie suit des passants.</summary>
    static Camera.Point[] Decor(Random r, Pivot m, double foyer, int n, double passants, (double x, double y, double z) pas = default)
    {
        var l = new Camera.Point[n]; for (int i = 0; i < n; i++)
        {
            double x = r.NextDouble() * 1880 - 940, y = r.NextDouble() * 1060 - 530, z = 3 + r.NextDouble() * r.NextDouble() * 60, X = x * z / foyer + pas.x, Y = y * z / foyer + pas.y, Z = z + pas.z; var (u, v) = m.Vers(X * foyer / Z, Y * foyer / Z, foyer); if (r.NextDouble() < passants) { u += r.NextDouble() * 60 - 30; v += r.NextDouble() * 20 - 10; } l[i] = new(x, y, u + r.NextDouble() * .4 - .2, v + r.NextDouble() * .4 - .2, Math.Abs(u) < 960 && Math.Abs(v) < 540 ? 1 : 0); // ce qui est sorti de l'écran ne se voit plus
        } return l;
    }
    static double Ecart(Pivot a, Pivot b, double foyer) { var (x, y, z) = (a * b.Inverse).Axe; return Math.Sqrt(x * x + y * y + z * z) * foyer; }
    [Test("Mirage : la rotation de la tête est exacte, même de dix degrés, malgré les passants")]
    public static string CameraJuste()
    {
        var r = new Random(3); double f = Camera.DeChamp(84, 1920), pire = 0; foreach (var d in new[] { 2.0, 6, 10 }) { var v = Pivot.Debout(.15, d * Math.PI / 180, .1); var (m, part) = Camera.Trouver(Decor(r, v, f, 450, .3), f, Pivot.Neutre); double e = Ecart(m, v, f); pire = Math.Max(pire, e); T.Vrai(e < .5, $"{d}° : {e:0.00} point d'erreur"); T.Vrai(part is > .5 and < .85, $"part du décor {part:0.00}"); } return $"au pire {pire:0.00} point d'erreur";
    }
    [Test("Mirage : marcher en tournant la tête ne trompe pas la rotation")]
    public static string CameraEnMarche()
    {
        var r = new Random(6); double f = Camera.DeChamp(84, 1920), pire = 0; for (int i = 0; i < 6; i++) { double cap = i * Math.PI / 3, d = (i - 2.5) * 2; var v = Pivot.Debout(.05, d * Math.PI / 180, .05); (double x, double y, double z) sens = default; var (m, part, _, elan) = Camera.Separer(Decor(r, v, f, 450, .1, (.12 * Math.Sin(cap), 0, .12 * Math.Cos(cap))), f, Pivot.Neutre, v * Pivot.Autour(.002, .003, 0), .15, .05, ref sens); double e = Ecart(m, v, f); pire = Math.Max(pire, e); T.Vrai(e < 3, $"pas vers {cap * 180 / Math.PI:0}° en tournant de {d}° : {e:0.0} points d'erreur"); } return $"au pire {pire:0.0} points d'erreur";
    }
    [Test("Mirage : l'objectif du jeu est reconnu, et le zoom en pleine partie aussi")]
    public static string ObjectifJuste()
    {
        var r = new Random(9); var l = new List<string>(); foreach (double champ in new[] { 60.0, 103, 120 })
        {
            double vrai = Camera.DeChamp(champ, 1920), f = Camera.DeChamp(84, 1920); var o = new Objectif(1920); int n = 0; void Tourner(double foyer, int fois) { for (int i = 0; i < fois; i++, n++) { double d = (30 + r.NextDouble() * 60) * (i / 8 % 2 == 0 ? 1 : -1) / foyer; f = o.Voir(Decor(r, Pivot.Debout(.05, d, .05), foyer, 450, .2), f); } }
            Tourner(vrai, 12); T.Vrai(Math.Abs(f / vrai - 1) < .07, $"champ de {champ}° : {f:0} au lieu de {vrai:0} après douze images"); Tourner(vrai, 80); T.Vrai(Math.Abs(f / vrai - 1) < .05, $"puis {f:0}"); Tourner(vrai * 2, 40); T.Vrai(Math.Abs(f / vrai / 2 - 1) < .08, $"en visant : {f:0} au lieu de {vrai * 2:0}"); l.Add($"{champ}°"); var p = new Camera.Point[450]; for (int i = 0; i < 450; i++) p[i] = new(r.NextDouble() * 1880 - 940, r.NextDouble() * 1060 - 530, r.NextDouble() * 1880 - 940, r.NextDouble() * 1060 - 530, 1); double avant = f; for (int i = 0; i < 40; i++) f = o.Voir(p, f); T.Egal(avant, f, "du bruit ne change pas l'objectif");
        } return string.Join(", ", l);
    }
    [Test("Mirage : un voile sur toute l'image est reconnu, un simple mouvement non")]
    public static void VoileJuste()
    {
        var r = new Random(2); int n = 140; var a = new double[n]; var b = new double[n]; var w = new double[n]; for (int i = 0; i < n; i++) { a[i] = r.NextDouble() * .7; w[i] = .4; b[i] = a[i] * .78 + .15 + (r.NextDouble() - .5) * .02 + (i % 5 == 0 ? (r.NextDouble() - .5) * .5 : 0); } var (g, o) = Camera.Teinter(a, b, w); T.Proche(.78, g, .04, "gain"); T.Proche(.15, o, .02, "décalage");
        for (int i = 0; i < n; i++) b[i] = a[i] + (r.NextDouble() - .5) * .05 + (i % 4 == 0 ? (r.NextDouble() - .5) * .4 : 0); T.Egal((1.0, 0.0), Camera.Teinter(a, b, w), "rien n'a changé"); for (int i = 0; i < n; i++) { a[i] = .4 + r.NextDouble() * .004; b[i] = .1; } (g, o) = Camera.Teinter(a, b, w); T.Proche(.1, .4 * g + o, .02, "un mur uni s'éteint");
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
    public static void Horloge() { var t = new Tempo(); var r = new Random(2); double pire = 0; for (int i = 0; i < 90; i++) { double vrai = i * 166_667.0; t.Recevoir(Math.Ceiling((vrai + r.NextDouble() * 20_000) / 55_555) * 55_555); if (i > 30) pire = Math.Max(pire, Math.Abs(t.Heure + t.Reserve * t.Pas - vrai - 38_000)); } T.Vrai(Math.Abs(t.Pas - 166_667) < 1_500, $"pas {t.Pas:0}"); T.Vrai(pire < 28_000, $"écart {pire / 1e4:0.0} ms, contre 5,5 à l'arrivée"); }
    [Test("Arbitre : Mirage s'allège puis renonce s'il coûte des images, pas si la scène est lourde")]
    public static void ArbitreJuste()
    {
        static List<Arbitre.Avis> Jouer(Func<bool, int, double, double> fps, Arbitre a) { var l = new List<Arbitre.Avis>(); bool on = true; double t = 0; a.Partir(fps(false, 1, 0), 0); for (; t < 60; t++) { var v = on ? a.Pendant(fps(true, a.Finesse, t), t) : a.Sans(fps(false, a.Finesse, t), t); if (on && v == Arbitre.Avis.Couper) { on = false; l.Add(v); } else if (!on && v != Arbitre.Avis.Couper) { l.Add(v); if (v == Arbitre.Avis.Renoncer) return l; on = true; a.Partir(fps(false, 1, t), t); } } return l; }
        T.Egal(0, Jouer((on, f, t) => on ? 57 : 60, new()).Count, "aucune alerte pour 5 %"); var a = new Arbitre(); var l1 = Jouer((on, f, t) => on ? 40 : 60, a); T.Egal(Arbitre.Avis.Renoncer, l1[^1], "renonce"); T.Vrai(l1.Contains(Arbitre.Avis.Alleger) && a.Perte is > .3 and < .36, $"allégé d'abord, perte {a.Perte:0.00}"); var l2 = Jouer((on, f, t) => t < 2 ? 60 : 41, new()); T.Egal(Arbitre.Avis.Continuer, l2[^1], "scène lourde : Mirage reste"); var b = new Arbitre(); Jouer((on, f, t) => on ? f == 1 ? 45 : 58 : 60, b); T.Egal(2, b.Finesse, "la version légère suffit");
    }
    [Test("Mirage : à quarante images irrégulières, le regard glisse et l'image reste entière", Reel = true)]
    public static string MirageMain() { using var g = new Graphique(); var p = Jouer(g, 40, 180, true, .8); string dit = $"taches {p.Taches:0.0} % contre {p.TachesSeul:0.0}, tremblement {p.Tremble:0.0} points contre {p.TrembleSeul:0.0}, regard à {p.Retard:0} ms contre {p.RetardSeul:0}"; T.Vrai(p.Tremble < p.TrembleSeul / 3, dit); T.Vrai(p.Taches < p.TachesSeul / 4 && p.Taches < 9, dit); T.Vrai(p.Retard < p.RetardSeul + 25, dit); return dit; }
    [Test("Mirage : à la manette aussi", Reel = true)]
    public static string MirageManette() { using var g = new Graphique(); var p = Jouer(g, 60, 180, false, .5); string dit = $"taches {p.Taches:0.0} % contre {p.TachesSeul:0.0}, tremblement {p.Tremble:0.0} points contre {p.TrembleSeul:0.0}"; T.Vrai(p.Tremble < p.TrembleSeul / 2, dit); T.Vrai(p.Taches < p.TachesSeul / 4 && p.Taches < 9, dit); return dit; }
    [Test("Mirage : à soixante images, le regard répond presque comme le jeu seul", Reel = true)]
    public static string MirageVif() { using var g = new Graphique(); var p = Jouer(g, 60, 180, true); string dit = $"regard à {p.Retard:0} ms contre {p.RetardSeul:0} sans Mirage, taches {p.Taches:0.0} %, {p.Grains:0} points isolés sur 518 400, tremblement {p.Tremble:0.0} contre {p.TrembleSeul:0.0}"; T.Vrai(p.Retard <= p.RetardSeul + 8, dit); T.Vrai(p.Grains < 900, dit); T.Vrai(p.Taches < 8, dit); return dit; }
    [Test("Mirage : grand angle ou zoom, l'image reste entière", Reel = true)]
    public static string MirageObjectif() { using var g = new Graphique(); var l = new List<string>(); foreach (double champ in new[] { 118.0, 55 }) { var p = Jouer(g, 60, 180, true, champ: champ, regarder: 9); string dit = $"parti de {champ}° : objectif à {Math.Abs(p.Foyer - 1) * 100:0} % près, taches {p.Taches:0.0} %"; T.Vrai(Math.Abs(p.Foyer - 1) < .08 && p.Taches < 9, dit); l.Add(dit); } return string.Join(" ; ", l); }
    [Test("Mirage : un voile rouge passe en douceur, sans nuages", Reel = true)]
    public static string MirageVoile() { using var g = new Graphique(); double Coup(double t) => t % .5 < .3 ? .45 * (1 - t % .5 / .3) : 0; var p = Jouer(g, 40, 180, true, voile: Coup, regarder: 3); var q = Jouer(g, 40, 180, true, regarder: 3); string dit = $"taches {p.Taches:0.0} % avec le voile, {q.Taches:0.0} % sans, jeu seul {p.TachesSeul:0.0} %"; T.Vrai(p.Taches < p.TachesSeul / 2.5 && p.Taches < q.Taches + 16, dit); return dit; }
    /// <summary>Quelqu'un que l'on suit du regard reste au milieu de l'écran, comme un compteur. Mirage le prenait pour un compteur, par morceaux, et le mettait en pièces.</summary>
    [Test("Mirage : un personnage suivi du regard reste entier", Reel = true)]
    public static string Poursuite()
    {
        using var g = new Graphique(); const int l = 960, h = 540; using var jeu = new PetitJeu(g, l, h); using var ant = new Tisseur(g, l, h); using var c = g.Creer(l, h, Graphique.BGRA, cible: true); double pire = 0, ta = 0, seul = 0, colles = 0; int n = 0;
        // Le premier passant traverse la cour ; le regard l'accompagne, à un demi-degré près
        // On joue depuis un moment : le viseur est connu. La tête a balayé la cour à gauche et à droite
        static double Balayage(double t) => .5 * Math.Sin(t * 2.2); for (int i = 0; i < 300; i++) { double t = .2 + i / 30.0, a = Balayage(t), b = Balayage(t - 1 / 30.0); jeu.Dessiner(t, a, .02, .3 * (t % 6), true, 2); g.Copier(ant.Place.Tex, jeu.Image.Tex); ant.Arriver(i == 0 ? Pivot.Neutre : Pivot.Debout(.02, b - a, .02)); ant.Comprendre(true); if (ant.File.Count > 3) ant.Jeter(1); }
        static double Vue(double t) => Math.Atan2(-5 + 3.2 * t, 9.4 - .5 * t) + .010 * Math.Sin(t * 3.7) + .004 * Math.Sin(t * 8.9); byte[] avant = []; for (int i = 0; i < 100; i++)
        {
            double t = .2 + i / 30.0; jeu.Dessiner(t, Vue(t), .02, .5 * t, true, 2); g.Copier(ant.Place.Tex, jeu.Image.Tex); double tourne = i == 0 ? 0 : Vue(t) - Vue(t - 1 / 30.0); ant.Arriver(i == 0 ? Pivot.Neutre : Pivot.Debout(.02, -tourne, .02)); ant.Comprendre(true); if (ant.File.Count > 3) ant.Jeter(1); var vraie = g.Lire(jeu.Image.Tex, l, h); if (i < 6) { avant = vraie; continue; }
            // Le monde est montré entre les deux dernières images, mais le regard, lui, a déjà avancé : c'est là que les morceaux se séparaient
            double u = t - 1 / 60.0, la = Vue(t + 1 / 60.0) - Vue(t); ant.Peindre(c.Rtv, new(ant.File.Count - 1, .5, la, 0, Pivot.Debout(.02, -la, .02), Pivot.Neutre, false)); jeu.Dessiner(u, Vue(t) + la, .02, .5 * u, true, 2); var juste = Autour(g.Lire(jeu.Image.Tex, l, h)); double d = Defauts(Autour(g.Lire(c.Tex, l, h)), juste, 192, 240).taches; { var q = ant.Decoupe(); for (int y = 85; y < 205; y++) for (int x = 192; x < 288; x++) if ((float)q[y * 480 + x].fixe > .5f && (Math.Abs(x - 239.5) > 7 || Math.Abs(y - 134.5) > 7)) colles++; } ta += d; pire = Math.Max(pire, d); seul += Defauts(Autour(avant), juste, 192, 240).taches; n++; avant = vraie;
        } static byte[] Autour(byte[] b) { var r = new byte[192 * 240 * 4]; for (int y = 0; y < 240; y++) Buffer.BlockCopy(b, ((170 + y) * 960 + 384) * 4, r, y * 192 * 4, 192 * 4); return r;
        } string dit = $"{colles / n:0.0} points de lui collés à l'écran, taches {ta / n:0.0} % en moyenne, contre {seul / n:0.0} pour l'image répétée ; {pire:0.0} au pire, quand un autre passe devant lui"; T.Vrai(colles / n < 5 && ta / n < 1.8 && pire < 14, dit); return dit;
    }
    [Test("Mirage : l'arme et les compteurs ne tremblent pas quand le regard tourne", Reel = true)]
    public static void ArmeFixe()
    {
        using var g = new Graphique(); const int l = 960, h = 540; using var jeu = new PetitJeu(g, l, h); using var a = new Tisseur(g, l, h); using var c = g.Creer(l, h, Graphique.BGRA, cible: true); for (int i = 0; i < 12; i++) { jeu.Dessiner(1 + i / 60.0, i * .03, 0, 0, true, 2); g.Copier(a.Place.Tex, jeu.Image.Tex); a.Arriver(i == 0 ? Pivot.Neutre : a.File[^1].Vers); a.Comprendre(true); if (a.File.Count > 3) a.Jeter(1); }
        double tourne = a.File[^1].Vers.Lire(0).lacet; T.Vrai(Math.Abs(Math.Abs(tourne) * a.Foyer - .03 * PetitJeu.Focale * l) < .6, $"tête {tourne:0.0000}"); a.Peindre(c.Rtv, new(a.File.Count - 1, .5, -.015, 0, Pivot.Debout(0, .015, 0), Pivot.Neutre, false)); var v = g.Lire(a.TexDerniere, l, h); var m = g.Lire(c.Tex, l, h); int faux = 0, n = 0; for (int y = 430; y < 535; y++) for (int x = 690; x < 720; x++) { int o = (y * l + x) * 4; n++; if (Math.Abs(v[o] - m[o]) > 12) faux++; } T.Vrai(faux < n * .02, $"{faux} points de l'arme déplacés sur {n}"); int bouge = 0; for (int x = 200; x < 600; x++) { int o = (300 * l + x) * 4; if (Math.Abs(v[o + 1] - m[o + 1]) > 6) bouge++; } T.Vrai(bouge > 40, "le décor, lui, avance");
    }
    /// <summary>Un sol sombre et peu contrasté, une lampe posée sur l'écran qui s'éteint, un compteur, et un viseur d'un seul trait. Le sol restait collé à l'écran, et le viseur partait avec le décor.</summary>
    [Test("Mirage : un sol sombre ne reste pas collé à l'écran, le compteur et le viseur si", Reel = true)]
    public static string SolSombre()
    {
        const int l = 960, h = 540, large = 2400; var r = new Random(4); var sol = new float[large * h]; for (int i = 0; i < 9000; i++) { int x0 = r.Next(large), y0 = r.Next(h), t = r.Next(3, 9); float v = r.Next(-3, 4); for (int y = y0; y < Math.Min(h, y0 + t); y++) for (int x = x0; x < Math.Min(large, x0 + t); x++) sol[y * large + x] = v; }
        for (int y = 0; y < h; y++) for (int x = 0; x < large; x++) if (y % 90 < 2 || x % 130 < 2) sol[y * large + x] = -9; using var g = new Graphique(); using var a = new Tisseur(g, l, h); using var env = g.Creer(l, h, Graphique.BGRA); using var c = g.Creer(l, h, Graphique.BGRA, cible: true);
        static bool Compteur(int x, int y) => x is >= 40 and < 200 && y is >= 480 and < 510; static bool Viseur(int x, int y) => x is 480 or 481 && Math.Abs(y - 270) is > 4 and < 16 || y is 270 or 271 && Math.Abs(x - 480) is > 4 and < 16; byte[] Voir(double pos, bool lampe)
        {
            var b = new byte[l * h * 4]; for (int y = 0; y < h; y++) for (int x = 0; x < l; x++) { double q = pos + x; int i = (int)q; double f = q - i, v = 34 + sol[y * large + i] * (1 - f) + sol[y * large + i + 1] * f; if (lampe) v += 90 * Math.Clamp((230 - Math.Sqrt((x - 480.0) * (x - 480) + (y - 270.0) * (y - 270))) / 60, 0, 1); if (Compteur(x, y)) v = x % 20 < 12 ? 210 : 60; if (Viseur(x, y)) v = 235; int o = (y * l + x) * 4; b[o] = b[o + 1] = b[o + 2] = (byte)v; b[o + 3] = 255; } return b;
        }
        double p = 0; for (int i = 0; i < 44; i++) { p = 20 + i * 14.3; g.Envoyer(env, Voir(p, i < 16)); g.Copier(a.Place.Tex, env.Tex); a.Arriver(i == 0 ? Pivot.Neutre : a.File[^1].Vers); a.Comprendre(true); if (a.File.Count > 3) a.Jeter(1); }
        var d = a.Decoupe(); int colle = 0, n = 0; for (int y = 0; y < h / 2; y++) for (int x = 0; x < l / 2; x++) { int X = x * 2, Y = y * 2; if (X is >= 10 and < 230 && Y is >= 450 || Math.Abs(X - 480) < 26 && Math.Abs(Y - 270) < 26) continue; n++; if ((float)d[y * (l / 2) + x].fixe > .5f) colle++; }
        double demi = -7.15 / a.Foyer * Math.Sign(a.File[^1].Vers.Lire(0).lacet); a.Peindre(c.Rtv, new(a.File.Count - 1, .5, -demi, 0, Pivot.Debout(0, demi, 0), Pivot.Neutre, false)); var m = g.Lire(c.Tex, l, h); var vrai = Voir(p - 7.15, false); int casse = 0, nc = 0, perdu = 0, nv = 0; double faux = 0, seul = 0; var avant = Voir(p, false); for (int y = 0; y < h; y++) for (int x = 0; x < l; x++) { int o = (y * l + x) * 4; if (Compteur(x, y)) { nc++; if (Math.Abs(m[o] - vrai[o]) > 12) casse++; } else if (Viseur(x, y)) { nv++; if (m[o] < 180) perdu++; } else { faux += Math.Abs(m[o] - vrai[o]); seul += Math.Abs(avant[o] - vrai[o]); } }
        string dit = $"{100.0 * colle / n:0.0} % du sol collé, compteur abîmé à {100.0 * casse / nc:0.0} %, viseur à {100.0 * perdu / nv:0} %, {seul / faux:0.0} fois plus juste que l'image répétée"; T.Vrai(colle < n * .05, dit); T.Vrai(casse < nc * .02, dit); T.Vrai(perdu < nv * .1, dit); T.Vrai(faux < seul * .6, dit); return dit;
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

    [Test("Mirage : les quatre branches du viseur tiennent, même quand quelqu'un passe derrière", Reel = true)]
    public static string Viseur()
    {
        const int l = 960, h = 540; var dit = new List<string>(); using var g = new Graphique(); using var jeu = new PetitJeu(g, l, h); foreach (int ips in new[] { 30, 60 })
        {
            using var ant = new Tisseur(g, l, h); static (double s, double y, double p) Visite(double t) { double u = t % 9, q = u < 4.5 ? u : 9 - u; return (q * .82, .42 * Math.Sin(t * Math.PI * 4 / 9) + .10 * Math.Sin(t * Math.PI * 8 / 9), .05 * Math.Sin(t * Math.PI * 2 / 9) + .02); }
            // Les deux premières secondes servent à apprendre
            var tenu = new int[4]; int n = 0; for (int r = 0; r < 14 * ips; r++)
            {
                var (s, y, p) = Visite((double)r / ips); var (_, y0, p0) = Visite((r - 1.0) / ips); jeu.Dessiner(s, y, p, .5 * s, true, 2); g.Copier(ant.Place.Tex, jeu.Image.Tex); ant.Arriver(r == 0 ? Pivot.Neutre : Pivot.Debout(p, y - y0, p0), true); ant.Comprendre(true); if (r < 2 * ips) continue; var q = ant.Decoupe(); n++;
                int k = 0; foreach (var (a, b, c, d) in new[] { (235, 237, 134, 135), (242, 244, 134, 135), (239, 240, 129, 131), (239, 240, 138, 140) }) { bool oui = false; for (int j = c; j <= d; j++) for (int i = a; i <= b; i++) oui |= (float)q[j * 480 + i].fixe > .5f; if (oui) tenu[k]++; k++; }
            }
            double pire = tenu.Min() * 100.0 / n; dit.Add($"{pire:0} % du temps à {ips} images par seconde"); T.Vrai(pire > 90, dit[^1]);
        } return "la branche la moins bien tenue : " + string.Join(", ", dit);
    }
    [Test("Mirage : la démonstration de l'écran Systèmes montre un vrai gain", Reel = true)]
    public static string Vitrine() { using var d = new Demonstration(); var (m, r, v, i) = d.Noter(); string dit = $"bonne image à {m:0.0} %, contre {r:0.0} % sans Mirage ; {v:0.00} ms par vraie image, {i:0.00} ms par image ajoutée"; T.Vrai(m > 94 && m > r + 8, dit); return dit; }
    [Test("Mirage : utile seulement quand le jeu est sous la fréquence de l'écran")]
    public static string QuandUtile() { T.Vrai(PiloteMirage.Utile(60, 144) && !PiloteMirage.Utile(140, 144) && !PiloteMirage.Utile(9, 144), "règle"); _ = Hdr.Actif; return $"HDR {(Hdr.Actif ? "actif" : "absent")}"; }
}
