namespace Survolt.Core;

/// <summary>Mouvement de la caméra entre deux images, en points d'écran : glissement au centre, étirement vers les bords, zoom et rotation.</summary>
public readonly record struct Camera(double X, double Y, double Courbure, double Zoom, double Tour)
{
    public double Force => Math.Sqrt(X * X + Y * Y);
    public (double u, double v) En(double x, double y) => (X * (1 + Courbure * x * x) + Y * Courbure * x * y + Zoom * x - Tour * y, Y * (1 + Courbure * y * y) + X * Courbure * x * y + Zoom * y + Tour * x);
    public Camera Fois(double k) => this with { X = X * k, Y = Y * k, Zoom = Zoom * k, Tour = Tour * k };

    public readonly record struct Point(float X, float Y, float U, float V, float Poids);
    /// <summary>
    /// Le mouvement qui explique le plus de points à la fois. Les personnages et l'arme ne sont pas d'accord avec le décor :
    /// à chaque tour, ceux qui s'écartent comptent un peu moins. « Part » dit combien de points suivent vraiment la caméra.
    /// </summary>
    public static (Camera c, double part) Trouver(ReadOnlySpan<Point> l, double courbure, Camera depart = default)
    {
        if (l.Length < 12) return (default, 0); double total = 0; foreach (var p in l) total += p.Poids; if (total < 3) return (default, 0); Span<double> a = stackalloc double[20];
        // Trois points de départ : la prévision, l'immobilité et le milieu des mouvements. Le plus suivi l'emporte
        var us = new float[l.Length]; var vs = new float[l.Length]; for (int i = 0; i < l.Length; i++) { us[i] = l[i].U; vs[i] = l[i].V; } Array.Sort(us); Array.Sort(vs); Camera mieux = default; double note = -1;
        foreach (var c0 in new[] { depart with { Courbure = courbure }, new Camera(0, 0, courbure, 0, 0), new Camera(us[us.Length / 2], vs[vs.Length / 2], courbure, 0, 0) })
        {
            var c = c0; double suivi = 0; for (int tour = 0; tour < 6; tour++)
            {
                a.Clear(); suivi = 0; double tol = tour < 2 ? 5 : tour < 4 ? 2.2 : 1.2; foreach (var p in l)
                {
                    var (u, v) = c.En(p.X, p.Y); double e = ((p.U - u) * (p.U - u) + (p.V - v) * (p.V - v)) / (tol * tol), w = p.Poids / ((1 + e) * (1 + e)); if (e < 1) suivi += p.Poids; double x = p.X, y = p.Y, k = courbure, x3 = x * 1e-3, y3 = y * 1e-3;
                    double a0 = 1 + k * x * x, a1 = k * x * y, b1 = 1 + k * y * y; Ligne(a, w, a0, a1, x3, -y3, p.U); Ligne(a, w, a1, b1, y3, x3, p.V);
                }
                a[0] += 1e-6; a[6] += 1e-6; a[12] += total * .002; a[18] += total * .002; if (!Resoudre(a, out var s0, out var s1, out var s2, out var s3)) break; c = new(s0, s1, courbure, s2 * 1e-3, s3 * 1e-3);
            }
            if (suivi > note * 1.03) { note = suivi; mieux = c; }
        }
        return (mieux, note / total);
    }
    static void Ligne(Span<double> a, double w, double p, double q, double r, double s, double b)
    {
        double wp = w * p, wq = w * q, wr = w * r, ws = w * s; a[0] += wp * p; a[1] += wp * q; a[2] += wp * r; a[3] += wp * s; a[4] += wp * b; a[6] += wq * q; a[7] += wq * r; a[8] += wq * s; a[9] += wq * b; a[12] += wr * r; a[13] += wr * s; a[14] += wr * b; a[18] += ws * s; a[19] += ws * b;
    }
    static bool Resoudre(Span<double> a, out double x0, out double x1, out double x2, out double x3)
    {
        a[5] = a[1]; a[10] = a[2]; a[11] = a[7]; a[15] = a[3]; a[16] = a[8]; a[17] = a[13]; x0 = x1 = x2 = x3 = 0; for (int i = 0; i < 4; i++) { int p = i; for (int r = i + 1; r < 4; r++) if (Math.Abs(a[r * 5 + i]) > Math.Abs(a[p * 5 + i])) p = r; if (Math.Abs(a[p * 5 + i]) < 1e-12) return false; if (p != i) for (int k = 0; k < 5; k++) (a[i * 5 + k], a[p * 5 + k]) = (a[p * 5 + k], a[i * 5 + k]); for (int r = 0; r < 4; r++) if (r != i) { double f = a[r * 5 + i] / a[i * 5 + i]; for (int k = i; k < 5; k++) a[r * 5 + k] -= f * a[i * 5 + k]; } }
        x0 = a[4] / a[0]; x1 = a[9] / a[6]; x2 = a[14] / a[12]; x3 = a[19] / a[18]; return double.IsFinite(x0 + x1 + x2 + x3);
    }
    /// <summary>Courbure d'un objectif de champ donné, en degrés, pour une image de cette largeur.</summary>
    public static double DeChamp(double degres, int largeur) { double f = largeur * .5 / Math.Tan(degres * Math.PI / 360); return 1 / (f * f); }
}

/// <summary>
/// Poignet : apprend tout seul de combien l'image tourne quand la souris avance, et avec quel retard. Une fois le lien connu, Mirage tourne
/// l'image dès que la main bouge, sans attendre que le jeu ait calculé la suite. Si le lien se casse, dans un menu par exemple, il se tait.
/// </summary>
public sealed class Poignet
{
    const int Tour = 16383; readonly (long t, double x, double y)[] _m = new (long, double, double)[Tour + 1]; int _n; double _x, _y; readonly object _l = new();
    readonly record struct Paire(double Avant, double Apres, double Gx, double Gy, int Serie); readonly Queue<Paire> _p = new(); int _depuis, _serie, _stable; double _ex = 1, _ey = 1;
    /// <summary>Points d'écran par cran de souris.</summary>
    public double Kx { get; private set; } public double Ky { get; private set; }
    /// <summary>Temps entre la main et l'image du jeu, en dix-millionièmes de seconde.</summary>
    public double Retard { get; private set; } = 300_000; public double Accord { get; private set; } 
    /// <summary>0 : on ne se fie pas à la souris. 1 : elle prédit la caméra parfaitement.</summary>
    public double Confiance => Math.Max(ConfianceX, ConfianceY); public double ConfianceX { get; private set; } public double ConfianceY { get; private set; }

    /// <summary>La main a bougé de tant de crans à cet instant. Certaines souris parlent huit mille fois par seconde : un relevé par millième suffit, et la mémoire couvre seize secondes.</summary>
    public void Bouger(long t, double dx, double dy) { lock (_l) { _x += dx; _y += dy; if (_n > 1 && t - _m[(_n - 2) & Tour].t < 10_000) _n--; _m[_n++ & Tour] = (t, _x, _y); } }
    /// <summary>Position de la main à un instant passé, entre deux relevés si besoin.</summary>
    public (double x, double y) A(double t)
    {
        lock (_l)
        {
            if (_n == 0) return (0, 0); int i = _n - 1, fin = Math.Max(0, _n - Tour - 1); if (t >= _m[i & Tour].t) return (_m[i & Tour].x, _m[i & Tour].y); int bas = fin, haut = i; while (haut - bas > 1) { int k = (bas + haut) / 2; if (_m[k & Tour].t <= t) bas = k; else haut = k; } var a = _m[bas & Tour]; var b = _m[haut & Tour];
            // Un relevé vaut pour le petit intervalle qui le précède ; une longue pause n'est pas un mouvement lent
            double debut = Math.Max(a.t, b.t - 80_000); double f = b.t > debut ? Math.Clamp((t - debut) / (b.t - debut), 0, 1) : 1; return (a.x + (b.x - a.x) * f, a.y + (b.y - a.y) * f);
        }
    }

    /// <summary>Entre ces deux instants d'image, la caméra a tourné de (gx, gy) points.</summary>
    public void Apprendre(double avant, double apres, double gx, double gy, bool curseurCache)
    {
        // Un menu s'est ouvert : on se tait, mais on garde ce qui a été appris
        if (!curseurCache) { ConfianceX = ConfianceY = 0; _ex = _ey = .5; _serie++; return; } if (_p.Count > 0 && Math.Abs(_p.Last().Apres - avant) > 1) _serie++; _p.Enqueue(new(avant, apres, gx, gy, _serie)); while (_p.Count > 240 && (_p.Count > 960 || apres - _p.Peek().Avant > 40_000_000)) _p.Dequeue();
        // Jugé sur quatre images d'affilée : une image livrée un peu tôt ou un peu tard n'est pas une erreur de la main. Chaque direction à part :
        // quand le regard bute vers le haut ou vers le bas, la main continue mais pas l'image
        if (Accord > .6 && _p.Count >= 4 && _p.ElementAt(_p.Count - 4).Serie == _serie)
        {
            double sx = 0, sy = 0; foreach (var q in _p.Skip(_p.Count - 4)) { sx += q.Gx; sy += q.Gy; } var (px, py) = Entre(_p.ElementAt(_p.Count - 4).Avant, apres, Retard); Juger(ref _ex, sx, Kx * px); Juger(ref _ey, sy, Ky * py);
            static void Juger(ref double e, double vu, double prevu) { double f = Math.Abs(vu) + Math.Abs(prevu); if (f < 4) { e += (.12 - e) * .01; return; } double x = Math.Abs(vu - prevu) / (f * .5 + 4); e += (x - e) * (x > e ? .22 : .12); }
            if (Math.Max(_ex, _ey) > .2 && Accord > .7 && _stable >= 4) Reviser();
        }
        if (++_depuis >= (Accord > .6 ? 15 : 6)) { _depuis = 0; if (AppartDuFil) { if (_etude == null) { var l = _p.ToArray(); int v = Revisions; double kx = Kx, ky = Ky; _etude = Task.Run(() => (v, Etudier(l, kx, ky))); } } else Retenir(Etudier([.. _p], Kx, Ky)); } if (_etude is { IsCompleted: true } fait) { _etude = null; if (fait.IsCompletedSuccessfully && fait.Result.v == Revisions) Retenir(fait.Result.r); } ConfianceX = Accord < .6 || Kx == 0 ? 0 : Math.Clamp((.42 - _ex) / .2, 0, 1); ConfianceY = Accord < .6 || Ky == 0 ? 0 : Math.Clamp((.42 - _ey) / .2, 0, 1);
    }
    /// <summary>Le joueur vise à la lunette : la même main tourne soudain deux fois moins l'image. Dix images suffisent pour le comprendre.</summary>
    public int Revisions { get; private set; }
    void Reviser()
    {
        double xm = 0, mm = 0, xx = 0, ym = 0, my = 0, yy = 0; var l = _p.Skip(_p.Count - 9).ToArray(); if (l[0].Serie != _serie) return; for (int i = 1; i < l.Length; i += 2) { var (dx, dy) = Entre(l[i - 1].Avant, l[i].Apres, Retard); double gx = l[i].Gx + l[i - 1].Gx, gy = l[i].Gy + l[i - 1].Gy; xm += gx * dx; mm += dx * dx; xx += gx * gx; ym += gy * dy; my += dy * dy; yy += gy * gy; }
        double Neuf(double k, double c, double m, double g) { if (m < 1 || g < 30 || k == 0) return k; double n = c / m, reste = (g - 2 * n * c + n * n * m) / g; return reste < .06 && (n / k is > 1.25 or < .8 and > .05) ? n : k; } double kx = Neuf(Kx, xm, mm, xx), ky = Neuf(Ky, ym, my, yy); if (kx == Kx && ky == Ky) return;
        // Une seule direction a bougé : l'autre suit dans la même proportion
        if (kx != Kx) { if (ky == Ky && yy < 30) ky *= kx / Kx; } else if (xx < 30) kx *= ky / Ky; // Les anciens relevés sont remis à la nouvelle échelle : ils servent encore à connaître le retard
        double rx = Kx == 0 ? 1 : kx / Kx, ry = Ky == 0 ? 1 : ky / Ky; int n0 = _p.Count - 9, n1 = 0; var suite = _p.ToArray(); _p.Clear(); foreach (var q in suite) _p.Enqueue(n1++ < n0 ? q with { Gx = q.Gx * rx, Gy = q.Gy * ry } : q); Kx = kx; Ky = ky; _ex = Math.Min(_ex, .15); _ey = Math.Min(_ey, .15); _depuis = -9; Revisions++;
    }
    (double x, double y) Entre(double a, double b, double retard) { var p = A(a - retard); var q = A(b - retard); return (q.x - p.x, q.y - p.y); }
    /// <summary>Étudier la main demande quelques millisecondes : assez pour rater un tour d'écran. En jeu, un autre fil s'en charge et la réponse arrive une image plus tard.</summary>
    public bool AppartDuFil { get; set; } Task<(int v, Trouve? r)>? _etude; sealed record Trouve(double Accord, double Kx, double Ky, double Retard);
    Trouve? Etudier(Paire[] l, double Kx, double Ky)
    {
        // On essaie tous les retards possibles : le bon est celui pour lequel la main et l'image racontent la même histoire
        double mieux = 0, bk = 0, bky = 0, br = 0; int utiles = 0; foreach (var p in l) if (Math.Abs(p.Gx) + Math.Abs(p.Gy) > 1.5) utiles++; if (utiles < 14) return null; int fin = l.Length;
        // Un dixième de seconde d'images d'un coup : l'irrégularité du jeu pèse d'autant moins
        int N = Math.Clamp((int)Math.Round(1_000_000 / Math.Max(10_000, l.Skip(Math.Max(0, fin - 30)).Average(p => p.Apres - p.Avant))), 4, 24); if (fin < N + 8) return null; double oubli = Math.Max(110, N * 18), dernier = 0, sx = 0, sy = 0; var gx = new double[fin + 1]; var gy = new double[fin + 1]; var hx = new double[fin + 1]; var hy = new double[fin + 1]; var ax = new double[fin]; var ay = new double[fin]; for (int i = 0; i < fin; i++) { gx[i + 1] = gx[i] + l[i].Gx; gy[i + 1] = gy[i] + l[i].Gy; }
        // Où était la main à chaque image, pour ce retard : lu une fois, compté deux fois
        void Placer(double r) { sx = sy = 0; for (int i = 0; i < fin; i++) { var a = i > 0 && l[i].Serie == l[i - 1].Serie ? (ax[i - 1], ay[i - 1]) : A(l[i].Avant - r); var b = A(l[i].Apres - r); ax[i] = b.x; ay[i] = b.y; hx[i + 1] = sx += b.x - a.Item1; hy[i + 1] = sy += b.y - a.Item2; } }
        // Un pas de côté fait aussi glisser l'image, lentement. On compare donc les changements d'allure de la main à ceux de l'image : le pas de côté s'y
        // efface, et le retard se lit bien plus juste
        double Noter(bool elan, out double k, out double ky)
        {
            double xm = 0, mm = 0, xx = 0, ym = 0, my = 0, yy = 0; for (int i = (elan ? 2 * N : N) - 1; i < fin; i++)
            {
                int d = i + 1 - N; if (l[i].Serie != l[elan ? d - N : d].Serie) continue; double w = Math.Exp((i - fin + 1) / oubli), u = gx[i + 1] - gx[d], v = gy[i + 1] - gy[d], x = hx[i + 1] - hx[d], y = hy[i + 1] - hy[d]; if (elan) { u -= gx[d] - gx[d - N]; v -= gy[d] - gy[d - N]; x -= hx[d] - hx[d - N]; y -= hy[d] - hy[d - N]; }
                xm += w * u * x; mm += w * x * x; xx += w * u * u; ym += w * v * y; my += w * y * y; yy += w * v * v;
            }
            k = mm > 1 ? xm / mm : 0; ky = my > 1 ? ym / my : 0; double t = xx + yy; if (my < mm * .02) ky = Ky; if (mm < my * .02) k = Kx; // une direction que l'on n'a pas bougée garde ce qu'on en savait
            return t > 0 ? (2 * k * xm - k * k * mm + 2 * ky * ym - ky * ky * my) / t : 0;
        }
        void Essayer(double r) { Placer(r); double n = Noter(false, out var k, out var ky), e = Noter(true, out _, out _); dernier = n; if (e > .5) n = 1 + e; if (n > mieux) { mieux = n; bk = k; bky = ky; br = r; } }
        for (double r = 0; r <= 1_100_000; r += 40_000) Essayer(r); for (double pas = 8_000, c = br; pas >= 2_000; pas /= 4, c = br) for (double r = Math.Max(0, c - pas * 4); r <= c + pas * 4; r += pas) Essayer(r); Essayer(br); return new(dernier, bk, bky, br);
    }
    void Retenir(Trouve? r)
    {
        if (r == null) { if (_p.Count >= 200) Accord *= .97; return; } var (mieux, bk, bky, br) = r;
        if (mieux > .6) { bool neuf = Accord < .6; _stable = !neuf && Kx != 0 && Math.Abs(bk / Kx - 1) < .06 && Math.Abs(br - Retard) < 45_000 ? _stable + 1 : 0; Kx = neuf || Kx == 0 ? bk : Kx + (bk - Kx) * .4; Ky = neuf || Ky == 0 ? bky : Ky + (bky - Ky) * .4; Retard = neuf ? br : Retard + (br - Retard) * .3; if (neuf) _ex = _ey = .4; } Accord = mieux;
    }
}
