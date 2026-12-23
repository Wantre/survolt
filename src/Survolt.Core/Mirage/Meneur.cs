namespace Survolt.Core;

/// <summary>
/// Meneur : décide, pour chaque tour d'écran, où en est le jeu. Il relie l'horloge, la main et la caméra, et gomme les petites erreurs de
/// prévision quand la vraie image arrive : elles se résorbent en quelques millisecondes au lieu de faire un à-coup.
/// </summary>
public sealed class Meneur(Anticipateur a, int largeur)
{
    public Anticipateur Moteur => a; public double Heure => _h; public (double x, double ancre, double glisse) Etat => (_cx, _ax, _gx); public Tempo Tempo { get; } = new(); public Poignet Main { get; } = new(); double _h, _hSuite, _origine = double.NaN, _dx, _dy, _px, _py, _vu, _cx, _cy, _ax, _ay, _gx, _gy; bool _ancre; int _nb = 1, _nbSuite = 1; bool _neuve; public bool CurseurCache { get; set; } = true;
    /// <summary>Plus longue anticipation demandée à la souris : le retard du jeu et une image et demie, sans jamais dépasser un dixième de seconde.</summary>
    public double Portee => Math.Clamp(Main.Retard + Tempo.Pas * 1.6 + 80_000, 300_000, 1_000_000); public double Avance { get; private set; } public Camera Camera { get; private set; }

    /// <summary>Une vraie image vient d'être rangée dans la place libre.</summary>
    public void Recevoir(double quand, int nombre)
    {
        bool suite = a.Vraies > 0; if (a.EnAttente) Conclure(true); double avant = Tempo.Heure; Tempo.Recevoir(quand, nombre); _hSuite = Tempo.Heure; _nbSuite = Math.Max(1, (int)Math.Round((_hSuite - (_h > 0 ? _h : _hSuite - Tempo.Pas)) / Tempo.Pas)); if (!suite) { _h = _hSuite; a.Arriver(); return; }
        var prevu = a.Cam.Fois(_nbSuite / (double)_nb); if (Main.Confiance > 0) { var p = Main.A(_h - Main.Retard); var q = Main.A(_hSuite - Main.Retard); double c = Main.ConfianceX, d = Main.ConfianceY; prevu = prevu with { X = prevu.X * (1 - c) + c * Main.Kx * (q.x - p.x), Y = prevu.Y * (1 - d) + d * Main.Ky * (q.y - p.y) }; } a.Arriver(prevu with { Courbure = a.Courbure }, Math.Min(Main.ConfianceX, Main.ConfianceY));
    }
    /// <summary>La nouvelle image est-elle comprise ? Si oui, elle remplace l'ancienne sans que l'œil le voie.</summary>
    public bool Conclure(bool attendre = false)
    {
        if (!a.Comprendre(attendre)) return false; double h0 = _h, t = _vu; var (vx, vy) = (_px, _py); _h = _hSuite; _nb = _nbSuite; _neuve = true; if (a.Coupure) { _dx = _dy = 0; _ancre = false; return true; } 
        // La main n'apprend que des images claires : en pleine course, la caméra est incertaine, et une leçon fausse serait pire que pas de leçon
        if (a.Suivi >= .45 || !CurseurCache) Main.Apprendre(h0, _h, a.Cam.X, a.Cam.Y, CurseurCache);
        // L'ancre : où regarde vraiment la dernière image, compté depuis la main. Quand la main va vite, un millième de seconde d'irrégularité
        // du jeu vaut plusieurs points : on croit la main. Quand elle est calme, on croit l'image. Le glissement des pas de côté est appris aussi
        _cx += a.Cam.X; _cy += a.Cam.Y; if (Main.Confiance > 0)
        {
            var m0 = Main.A(h0 - Main.Retard); var m1 = Main.A(_h - Main.Retard); double pas = Math.Max(.1, (_h - h0) / 1e5), px = Main.Kx * (m1.x - m0.x), py = Main.Ky * (m1.y - m0.y); double bruit = Math.Sqrt(px * px + py * py) / pas * .13;
            // Le glissement des pas : ce que l'image a fait et que la main n'explique pas. Un écart net s'apprend tout de suite, une irrégularité d'un millième de seconde non
            double nx = (a.Cam.X - px) / pas - _gx, ny = (a.Cam.Y - py) / pas - _gy, net = (nx * nx + ny * ny) * pas * pas, k = Math.Clamp(net / (net + 4 * (bruit + .2) * (bruit + .2)), .05, .85); if (_ancre) { _gx += nx * k; _gy += ny * k; }
            _ax += px + _gx * pas; _ay += py + _gy * pas; double ex = _cx - _ax, ey = _cy - _ay;
            if (!_ancre || Math.Sqrt(ex * ex + ey * ey) > largeur * .03) { _ax = _cx; _ay = _cy; _gx = _gy = 0; _ancre = true; } else { double q = .03 + .5 * .25 / (.25 + bruit * bruit); _ax += ex * q; _ay += ey * q; }
        }
        else _ancre = false;
        // Ce qui était affiché et ce que la nouvelle image prévoit pour le même instant : la différence se résorbe en douceur
        if (t > 0 && !double.IsNaN(_origine)) { var (_, c) = Ou(t); double ex = vx - a.Cam.X - c.X, ey = vy - a.Cam.Y - c.Y, n = Math.Sqrt(ex * ex + ey * ey), max = largeur * .02; if (n > max) { ex *= max / n; ey *= max / n; } _dx = ex; _dy = ey; } return true;
    }
    (double avance, Camera c) Ou(double t)
    {
        double x = (t - _h - (double.IsNaN(_origine) ? 0 : _origine)) / (Tempo.Pas * _nb); x = x <= 0 ? 0 : x <= .9 ? x : .9 + .3 * (1 - Math.Exp(-(x - .9) / .3)); var c = a.Cam.Fois(x); double f = Main.ConfianceX, v = Main.ConfianceY; if (f + v > 0 && _ancre) { double debut = _h - Main.Retard; var m0 = Main.A(debut); var m = Main.A(Math.Clamp(t, debut, debut + Portee)); double suite = Math.Min(t - _h, Tempo.Pas * 1.5) / 1e5, mx = Main.Kx * (m.x - m0.x) + _ax + _gx * suite - _cx, my = Main.Ky * (m.y - m0.y) + _ay + _gy * suite - _cy; c = c with { X = c.X * (1 - f) + mx * f, Y = c.Y * (1 - v) + my * v }; } return (x, c);
    }
    /// <summary>Avance et caméra pour l'instant qui va s'afficher.</summary>
    public (double avance, Camera camera) Viser(double t)
    {
        if (_neuve) { _neuve = false; double o = t - _h; _origine = double.IsNaN(_origine) || Math.Abs(o - _origine) > Tempo.Pas ? o : _origine + (o - _origine) * .08; } var (x, c) = Ou(t); double d = _vu > 0 ? Math.Exp(-(t - _vu) / 110_000) : 0; _dx *= d; _dy *= d; double X = c.X + _dx, Y = c.Y + _dy, n = Math.Sqrt(X * X + Y * Y), max = largeur * .09; if (n > max) { double k = max * (1 + .3 * (1 - Math.Exp(-(n / max - 1)))) / n; X *= k; Y *= k; } _px = X; _py = Y; _vu = t; Avance = x; Camera = c with { X = X, Y = Y }; return (x, Camera);
    }
    public void Oublier() { Tempo.Oublier(); a.Oublier(); _h = _hSuite = _vu = 0; _dx = _dy = 0; _ancre = false; _origine = double.NaN; }
}

/// <summary>Le petit jeu qui sert de vérité : dessiné par la carte graphique à n'importe quel instant et sous n'importe quel angle.</summary>
public sealed class PetitJeu(Graphique g, int l, int h) : IDisposable
{
    public Graphique.Image Image { get; } = g.Creer(l, h, Graphique.BGRA, cible: true); public const float Focale = .5553f; // champ de 84 degrés
    public void Dessiner(double temps, double lacet, double tangage, double avancee = 0, bool arme = true, int finesse = 3, IntPtr cible = 0) { g.Constantes([l, h, (float)temps, (float)lacet, (float)tangage, (float)(.6 * Math.Sin(temps * .5)), 1.62f, (float)(-1.5 + avancee), Focale, finesse, arme ? 1 : 0, 0]); g.Peindre("Jeu", cible != 0 ? cible : Image.Rtv, l, h); }
    public void Dispose() => Image.Dispose();
}
