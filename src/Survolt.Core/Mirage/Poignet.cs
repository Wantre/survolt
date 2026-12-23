namespace Survolt.Core;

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

    /// <summary>Entre ces deux instants d'image, la caméra a tourné de (gx, gy) points. « large » : erreur que l'on pardonne, plus grande quand on marche.</summary>
    public void Apprendre(double avant, double apres, double gx, double gy, bool curseurCache, double large = 14)
    {
        // Un menu s'est ouvert : on se tait, mais on garde ce qui a été appris
        if (!curseurCache) { ConfianceX = ConfianceY = 0; _ex = _ey = .5; _serie++; return; } if (_p.Count > 0 && Math.Abs(_p.Last().Apres - avant) > 1) _serie++; _p.Enqueue(new(avant, apres, gx, gy, _serie)); while (_p.Count > 240 && (_p.Count > 960 || apres - _p.Peek().Avant > 40_000_000)) _p.Dequeue();
        // Jugé sur quatre images d'affilée : une image livrée un peu tôt ou un peu tard n'est pas une erreur de la main. Chaque direction à part :
        // quand le regard bute vers le haut ou vers le bas, la main continue mais pas l'image
        if (Accord > .6 && _p.Count >= 4 && _p.ElementAt(_p.Count - 4).Serie == _serie)
        {
            double sx = 0, sy = 0; foreach (var q in _p.Skip(_p.Count - 4)) { sx += q.Gx; sy += q.Gy; } var (px, py) = Entre(_p.ElementAt(_p.Count - 4).Avant, apres, Retard); Juger(ref _ex, sx, Kx * px, large); Juger(ref _ey, sy, Ky * py, large);
            static void Juger(ref double e, double vu, double prevu, double large) { double f = Math.Abs(vu) + Math.Abs(prevu); if (f < 4) { e += (.12 - e) * .01; return; } double x = Math.Abs(vu - prevu) / (f * .5 + large); e += (x - e) * (x > e ? .22 : .12); }
            if (Math.Max(_ex, _ey) > .2 && Accord > .7 && (_stable >= 4 || _kAvant != 0)) Reviser();
        }
        if (++_depuis >= (Accord > .6 ? 15 : 6)) { _depuis = 0; if (AppartDuFil) { if (_etude == null) { var l = _p.ToArray(); int v = Revisions; double kx = Kx, ky = Ky; _etude = Task.Run(() => (v, Etudier(l, kx, ky))); } } else Retenir(Etudier([.. _p], Kx, Ky)); } if (_etude is { IsCompleted: true } fait) { _etude = null; if (fait.IsCompletedSuccessfully && fait.Result.v == Revisions) Retenir(fait.Result.r); } ConfianceX = Accord < .6 || Kx == 0 ? 0 : Math.Clamp((.42 - _ex) / .2, 0, 1); ConfianceY = Accord < .6 || Ky == 0 ? 0 : Math.Clamp((.42 - _ey) / .2, 0, 1);
    }
    /// <summary>Le joueur vise à la lunette : la même main tourne soudain deux fois moins l'image. Dix images suffisent pour le comprendre.</summary>
    public int Revisions { get; private set; } double _kAvant;
    /// <summary>L'horloge des images vient d'être recalée : tout ce qui a été relevé la suit.</summary>
    public void Decaler(double saut) { Retard += saut; var l = _p.ToArray(); _p.Clear(); foreach (var q in l) _p.Enqueue(q with { Avant = q.Avant + saut, Apres = q.Apres + saut }); Revisions++; }
    void Reviser()
    {
        // Deux moitiés, qui doivent dire la même chose : un simple décalage d'horloge donnerait un rapport différent quand la main part et quand elle s'arrête
        var l = _p.Skip(_p.Count - 9).ToArray(); if (l[0].Serie != _serie) return; Span<double> c = stackalloc double[12]; for (int i = 1; i < l.Length; i += 2) { int o = i < 5 ? 0 : 6; var (dx, dy) = Entre(l[i - 1].Avant, l[i].Apres, Retard); double gx = l[i].Gx + l[i - 1].Gx, gy = l[i].Gy + l[i - 1].Gy; c[o] += gx * dx; c[o + 1] += dx * dx; c[o + 2] += gx * gx; c[o + 3] += gy * dy; c[o + 4] += dy * dy; c[o + 5] += gy * gy; }
        double Neuf(double k, Span<double> c, int o)
        {
            double m = c[o] + c[o + 6], d = c[o + 1] + c[o + 7], g = c[o + 2] + c[o + 8]; if (c[o + 1] < 1 || c[o + 7] < 1 || g < 60 || k == 0) return k; double n = m / d, n0 = c[o] / c[o + 1], n1 = c[o + 6] / c[o + 7], reste = (g - 2 * n * m + n * n * d) / g; return reste < .02 && Math.Abs(n0 / n - 1) < .1 && Math.Abs(n1 / n - 1) < .1 && (n / k is > 1.3 or < .77 and > .05) ? n : k;
        }
        double kx = Neuf(Kx, c, 0), ky = Neuf(Ky, c, 3), xx = c[2] + c[8], yy = c[5] + c[11]; if (kx == Kx && ky == Ky) return;
        // Entrer dans la lunette et en sortir, oui. Changer sans cesse d'avis, non : ce serait une autre erreur, prise pour un changement de lunette
        if (_stable < 4 && (kx == Kx || Math.Abs(kx / _kAvant - 1) > .1)) return; _kAvant = Kx; _stable = 0;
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
        for (double r = -240_000; r <= 1_100_000; r += 40_000) Essayer(r); for (double pas = 8_000, c = br; pas >= 2_000; pas /= 4, c = br) for (double r = c - pas * 4; r <= c + pas * 4; r += pas) Essayer(r); Essayer(br); return new(dernier, bk, bky, br);
    }
    void Retenir(Trouve? r)
    {
        if (r == null) { if (_p.Count >= 200) Accord *= .97; return; } var (mieux, bk, bky, br) = r;
        if (mieux > .6) { bool neuf = Accord < .6; _stable = !neuf && Kx != 0 && Math.Abs(bk / Kx - 1) < .06 && Math.Abs(br - Retard) < 45_000 ? _stable + 1 : 0; Kx = neuf || Kx == 0 ? bk : Kx + (bk - Kx) * .4; Ky = neuf || Ky == 0 ? bky : Ky + (bky - Ky) * .4; Retard = neuf ? br : Retard + (br - Retard) * .3; if (neuf) _ex = _ey = .4; } Accord = mieux;
    }
}
