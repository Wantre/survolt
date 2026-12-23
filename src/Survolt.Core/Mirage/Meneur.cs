namespace Survolt.Core;

/// <summary>
/// Meneur : décide, à chaque tour d'écran, quel instant du jeu montrer et où regarde la tête. Le monde avance d'un pas régulier, juste assez en retard pour
/// avoir toujours une vraie image de chaque côté. Le regard, lui, suit la main presque tout de suite : c'est lui que l'on sent.
/// </summary>
public sealed class Meneur(Tisseur a)
{
    public Tisseur Moteur => a; public Tempo Tempo { get; } = new(); public Poignet Main { get; } = new(); public bool CurseurCache { get; set; } = true; readonly List<double> _besoins = []; double _retenue, _vu, _dx, _dy, _mx, _my, _gx, _gy, _vif, _pas = 1, _pasAvant = 1, _glisse; bool _ancre, _arrivee; double _hSuite;
    /// <summary>Retard du monde sur le jeu, et du regard sur la main, en dix-millionièmes de seconde.</summary>
    public double Retenue => _retenue; public double Attente { get; private set; } public Instant Dernier { get; private set; }
    /// <summary>
    /// Part de la largeur que le regard peut prendre d'avance sur la dernière image du jeu. Plus il devance, plus il répond vite, mais plus il faut inventer ce que le jeu n'a pas
    /// encore montré. À quarante images irrégulières, le double d'avance gagnait 26 millièmes de seconde et laissait trois fois plus de taches.
    /// </summary>
    const double Avance = .028;

    /// <summary>Une vraie image vient d'être rangée dans la place libre.</summary>
    public void Recevoir(double quand, int nombre)
    {
        if (a.EnAttente) Conclure(true); double avant = a.File.Count > 0 ? a.File[^1].Heure : 0; Tempo.Recevoir(quand, nombre); _hSuite = Tempo.Heure; if (a.File.Count == 0) { a.Arriver(Pivot.Neutre); var v0 = a.File[^1]; v0.Heure = _hSuite; v0.X = v0.Y = v0.Ax = v0.Ay = 0; v0.Tangage = 0; return; }
        // Où la tête devrait être : là où la main l'a menée, sinon à la même allure qu'avant
        _pasAvant = _pas; _pas = Math.Max(1, _hSuite - avant); var u = a.File[^1]; double x = 0, y = 0; if (a.File.Count > 1) { x = (u.X - a.File[^2].X) * _pas / _pasAvant; y = (u.Y - a.File[^2].Y) * _pas / _pasAvant; }
        if (Main.Confiance > 0) { var p = Main.A(avant - Main.Retard); var q = Main.A(_hSuite - Main.Retard); double c = Main.ConfianceX, d = Main.ConfianceY; x = x * (1 - c) + c * Main.Kx * (q.x - p.x); y = y * (1 - d) + d * Main.Ky * (q.y - p.y); } double f = a.Foyer, h1 = u.Tangage + y / f; a.Arriver(Pivot.Debout(h1, x / f, u.Tangage), Math.Min(Main.ConfianceX, Main.ConfianceY) > .5);
    }
    /// <summary>La nouvelle image est-elle comprise ? Si oui, elle rejoint la file, sans que l'œil le voie.</summary>
    public bool Conclure(bool attendre = false)
    {
        if (!a.Comprendre(attendre)) return false; var v = a.File[^1]; var u = a.File[^2]; v.Heure = Math.Max(_hSuite, u.Heure + 1); double f = a.Foyer; var r = v.Vers.Inverse; var (lacet, h) = r.Lire(u.Tangage); double dx = -lacet * f, dy = (h - u.Tangage) * f; if (v.Coupure) dx = dy = 0;
        // La hauteur du regard se lit dans la façon dont l'image penche en tournant : elle recale celle que l'on avait additionnée
        double poids = lacet * lacet / (lacet * lacet + 3e-4) * .35 * Math.Clamp((a.Suivi - .3) / .3, 0, 1); if (v.Coupure) h = 0; else if (poids > .02) { var (_, vue) = r.Hauteurs; if (Math.Abs(vue) < 1.55) h += (vue - h) * poids; } v.Tangage = Math.Clamp(h, -1.55, 1.55); v.X = u.X + dx; v.Y = u.Y + dy; _arrivee = true;
        if (v.Coupure) { v.Ax = v.X; v.Ay = v.Y; _dx = _dy = 0; _ancre = false; return true; } double saut = Tempo.Juger(dx, dy, Main.ConfianceX > .5 && Main.ConfianceY > .5 ? (p, q) => { var m = Main.A(p - Main.Retard); var n = Main.A(q - Main.Retard); return (Main.Kx * (n.x - m.x), Main.Ky * (n.y - m.y)); } : null);
        if (saut != 0) { foreach (var i in a.File) i.Heure += saut; _hSuite += saut; _retenue -= saut; for (int i = 0; i < _besoins.Count; i++) _besoins[i] -= saut; Main.Decaler(saut); } double avantX = _mx, avantY = _my; bool deja = _vu > 0;
        // La main n'apprend que des images claires : en pleine course, la rotation est incertaine, et une leçon fausse serait pire que pas de leçon
        if (a.Suivi >= .4 || !CurseurCache) Main.Apprendre(u.Heure, v.Heure, dx, dy, CurseurCache, (a.Marche ? 40 : 14) * a.Largeur / 1280.0);
        // L'ancre : où regarde vraiment la dernière image, compté depuis la main. Quand la main va vite, un millième de seconde d'irrégularité du jeu vaut plusieurs
        // points : on croit la main. Quand elle est calme, on croit l'image. Le glissement des pas de côté est appris aussi
        if (Main.Confiance > 0)
        {
            var m0 = Main.A(u.Heure - Main.Retard); var m1 = Main.A(v.Heure - Main.Retard); double pas = Math.Max(.1, (v.Heure - u.Heure) / 1e5), px = Main.Kx * (m1.x - m0.x), py = Main.Ky * (m1.y - m0.y), bruit = Math.Sqrt(px * px + py * py) / pas * .13;
            double nx = (dx - px) / pas - _gx, ny = (dy - py) / pas - _gy, net = (nx * nx + ny * ny) * pas * pas, k = Math.Clamp(net / (net + 4 * (bruit + .2) * (bruit + .2)), .05, .6); if (_ancre) { _gx += nx * k; _gy += ny * k; double g = Math.Sqrt(_gx * _gx + _gy * _gy), max = a.Largeur * .006; if (g > max) { _gx *= max / g; _gy *= max / g; } }
            v.Ax = u.Ax + px + _gx * pas; v.Ay = u.Ay + py + _gy * pas; double ex = v.X - v.Ax, ey = v.Y - v.Ay; if (!_ancre || Math.Sqrt(ex * ex + ey * ey) > a.Largeur * .05) { v.Ax = v.X; v.Ay = v.Y; _gx = _gy = 0; _ancre = true; } else { double q = .03 + .5 * .25 / (.25 + bruit * bruit); v.Ax += ex * q; v.Ay += ey * q; }
        }
        else { v.Ax = v.X; v.Ay = v.Y; _ancre = false; }
        // Ce qui était affiché et ce que la nouvelle image dit pour le même instant : la différence se résorbe en douceur
        if (deja) { var (x, y, _, _) = Ou(_vu); double ex = avantX - x, ey = avantY - y, n = Math.Sqrt(ex * ex + ey * ey), max = a.Largeur * .15; if (n > max) { ex *= max / n; ey *= max / n; } _dx = ex; _dy = ey; } return true;
    }
    /// <summary>Regard à cet instant, en points comptés comme ceux des images ; paire de vraies images et moment entre les deux.</summary>
    (double x, double y, int paire, double temps) Ou(double t)
    {
        var l = a.File; int n = l.Count - 1; double c = t - _retenue; int p = 1; while (p < n && c >= l[p].Heure) p++; var u = l[p - 1]; var v = l[p]; double pas = Math.Max(1, v.Heure - u.Heure), q = (c - u.Heure) / pas; if (q < 0) q = 0;
        // La prochaine image tarde : on prolonge un peu le mouvement, puis on ralentit au lieu de s'arrêter net
        if (q > 1) { double e = Math.Min(.6, 150_000 / pas); q = 1 + e * (1 - Math.Exp(-(q - 1) / e)); }
        double x = u.X + (v.X - u.X) * q, y = u.Y + (v.Y - u.Y) * q, f = Main.ConfianceX, g = Main.ConfianceY; if (f + g > 0 && _ancre) { var d = l[n]; double debut = d.Heure - Main.Retard, s = Math.Min(t - Attente, debut + 1_200_000); var m0 = Main.A(debut); var m = Main.A(s); double suite = Math.Clamp((s - debut) / 1e5, -6, 3); x += (Main.Kx * (m.x - m0.x) + d.Ax + _gx * suite - x) * f; y += (Main.Ky * (m.y - m0.y) + d.Ay + _gy * suite - y) * g; } return (x, y, p, q);
    }
    /// <summary>Ce qu'il faut montrer à l'instant qui va s'afficher.</summary>
    public Instant Viser(double t)
    {
        var l = a.File; double dt = _vu > 0 ? Math.Clamp(t - _vu, 0, 500_000) : 0; if (l.Count < 2) return new(0, 0, 0, 0, Pivot.Neutre, Pivot.Neutre, true);
        // La retenue : le temps qu'il faut pour que la prochaine vraie image arrive presque toujours avant que l'on en ait besoin
        if (_arrivee) { _arrivee = false; _besoins.Add(t - l[^2].Heure); if (_besoins.Count > 30) _besoins.RemoveAt(0); } if (_besoins.Count > 0) { var o = _besoins.Order().ToArray(); double vise = o[(int)((o.Length - 1) * .82)] + 5_000, e = vise - _retenue; if (_retenue == 0 || Math.Abs(e) > 800_000) _retenue = vise; else _retenue += Math.Clamp(e, -.05 * dt, .10 * dt); }
        // Le regard : aussi près de la main que possible, sans dépasser de plus de quelques centièmes d'écran ce que le jeu a déjà dessiné. Plus la main va vite, plus on
        // se rapproche de la dernière image ; ce retard change en douceur, donc le regard ne bute jamais
        if (Main.Confiance > 0) { var m0 = Main.A(t - 350_000); var m1 = Main.A(t); double x0 = Main.Kx * (m1.x - m0.x), y0 = Main.Ky * (m1.y - m0.y), v = Math.Sqrt(x0 * x0 + y0 * y0) / 350_000; _vif = Math.Max(v, _vif * Math.Exp(-dt / 2_500_000)); double fond = Math.Max(0, Main.Retard + _retenue), vise = Math.Clamp(fond - a.Largeur * Avance / Math.Max(_vif, 1e-6), 0, fond); // Même ce changement commence et finit en douceur : l'œil sent les à-coups de vitesse, pas la vitesse
            double veut = Math.Clamp((vise - Attente) / 400_000, -.12, .38); _glisse += Math.Clamp(veut - _glisse, -dt / 1_000_000, dt / 1_000_000); Attente = Math.Clamp(Attente + _glisse * dt, 0, fond); if (Attente == 0 && _glisse < 0) _glisse = 0; }
        var (x, y, p, q) = Ou(t); double d = Math.Exp(-dt / 160_000); _dx *= d; _dy *= d; x += _dx; y += _dy; _mx = x; _my = y; _vu = t; var b = l[p]; var fin = l[^1]; double f = a.Foyer; if (p > 1) { a.Jeter(p - 1); p = 1; }
        // Garde-fou : jamais plus d'un cinquième d'écran au-delà de la dernière image
        double ex = x - fin.X, ey = y - fin.Y, n = Math.Sqrt(ex * ex + ey * ey), max = a.Largeur * .16; if (n > max) { double k = max * (1 + .25 * (1 - Math.Exp(-(n / max - 1) / .25))) / n; x = fin.X + ex * k; y = fin.Y + ey * k; } double lac = -(x - b.X) / f, tan = (y - b.Y) / f; var r = l.Count > 2 ? Entre(l, 1) : Pivot.Neutre;
        return Dernier = new(p, q, lac, tan, Pivot.Debout(b.Tangage + tan, -lac, b.Tangage), r, b.Coupure);
    }
    /// <summary>De cette image à la plus récente.</summary>
    static Pivot Entre(IReadOnlyList<Vraie> l, int i) { var r = Pivot.Neutre; for (int k = i + 1; k < l.Count; k++) r = l[k].Vers.Inverse * r; return r; }
    public void Oublier() { Tempo.Oublier(); a.Oublier(); _besoins.Clear(); _retenue = _vu = 0; _dx = _dy = _mx = _my = 0; _ancre = _arrivee = false; }
}

/// <summary>Le petit jeu qui sert de vérité : dessiné par la carte graphique à n'importe quel instant et sous n'importe quel angle.</summary>
public sealed class PetitJeu(Graphique g, int l, int h) : IDisposable
{
    public Graphique.Image Image { get; } = g.Creer(l, h, Graphique.BGRA, cible: true); public const float Focale = .5553f; // champ de 84 degrés
    public void Dessiner(double temps, double lacet, double tangage, double avancee = 0, bool arme = true, int finesse = 3, IntPtr cible = 0) { g.Constantes([l, h, (float)temps, (float)lacet, (float)tangage, (float)(.6 * Math.Sin(temps * .5)), 1.62f, (float)(-1.5 + avancee), Focale, finesse, arme ? 1 : 0, 0]); g.Peindre("Jeu", cible != 0 ? cible : Image.Rtv, l, h); }
    public void Dispose() => Image.Dispose();
}
