namespace Survolt.Core;

/// <summary>
/// La preuve par l'image : un petit jeu en trois dimensions, dessiné à peu d'images par seconde, puis le même complété par Mirage.
/// Tout est calculé pour de vrai sur la carte graphique de l'utilisateur, rien n'est enregistré.
/// </summary>
public sealed class Demonstration : IDisposable
{
    public const int L = 640, H = 360; const double Tour = 9;
    readonly Graphique _g; readonly PetitJeu _jeu; readonly Tisseur _ant; readonly Meneur _men; readonly Graphique.Image _cible; long _rang = -1; double _main = double.NaN, _mx, _my; public double Ips { get; } public byte[] Vraie { get; private set; } = []; public byte[] Montree { get; private set; } = new byte[L * H * 4];
    public Demonstration(double ips = 30) { Ips = ips; _g = new Graphique(); _jeu = new(_g, L, H); _ant = new(_g, L, H); _men = new(_ant); _cible = _g.Creer(L, H, Graphique.BGRA, cible: true); }

    /// <summary>La visite : le regard balaie la cour pendant que les personnages passent. Elle boucle.</summary>
    static (double t, double lacet, double tangage) Visite(double t) { double u = t % Tour; double p = u < Tour / 2 ? u : Tour - u; return (p * .82, .42 * Math.Sin(t * 1.15) + .10 * Math.Sin(t * 2.9), .05 * Math.Sin(t * .8) + .02); }
    void Dessiner(double t, double regard = double.NaN, IntPtr cible = 0) { var (s, y, p) = Visite(t); if (!double.IsNaN(regard)) (_, y, p) = Visite(regard); _jeu.Dessiner(s, y, p, .5 * s, true, 3, cible); }

    /// <summary>Avance jusqu'à l'instant voulu, en secondes : remplit la dernière vraie image et celle que Mirage montre.</summary>
    public void Avancer(double t)
    {
        // La main du joueur : la souris parle cinq cents fois par seconde, le jeu n'en tient compte qu'à l'image suivante
        if (double.IsNaN(_main) || t < _main || t - _main > .5) { _main = t - 3; } for (; _main < t; _main += .002) { var (_, y, p) = Visite(_main); double x = Math.Round(y * 1200), h = Math.Round(p * 1200); if (x != _mx || h != _my) _men.Main.Bouger((long)(_main * 1e7), x - _mx, h - _my); _mx = x; _my = h; }
        long r = (long)Math.Floor(t * Ips); if (_rang < 0 || r > _rang + 6 || r < _rang) { _rang = r - (long)(2.5 * Ips); _men.Oublier(); } // d'abord deux secondes de jeu à l'abri des regards : le temps de connaître la main et le compteur
         while (_rang < r) { _rang++; Dessiner(_rang / Ips); _g.Copier(_ant.Place.Tex, _jeu.Image.Tex); _men.Recevoir(_rang / Ips * 1e7, 1); _men.Conclure(true); if (_rang == r) Vraie = _g.Lire(_jeu.Image.Tex, L, H); }
        _ant.Peindre(_cible.Rtv, _men.Viser(t * 1e7)); Montree = _g.Lire(_cible.Tex, L, H);
    }
    /// <summary>Compare à la vraie image de l'instant visé, que l'on sait dessiner ici : ressemblance de Mirage, d'une image simplement répétée, et temps de carte graphique par vraie image et par image inventée.</summary>
    public (double mirage, double repetee, double parVraie, double parInventee) Noter(int fois = 14)
    {
        // D'abord quelques secondes de jeu, le temps que Mirage apprenne la main du joueur
        double a = 0, b = 0, t = Tour + 1; for (int i = 0; i < 6 * Ips; i++) Avancer(t += .5 / Ips); for (int k = 0; k < fois; k++)
        {
            for (int q = 0; q < 7; q++) Avancer(t += .25 / Ips); var i = _men.Dernier; int r = (int)_rang - (_ant.File.Count - 1 - i.Paire); double vise = (r - 1 + i.Temps) / Ips; var (_, y, p) = Visite(r / Ips); var (s, _, _) = Visite(vise); _jeu.Dessiner(s, y + i.Lacet, p + i.Tangage, .5 * s, true, 3); var vraie = _g.Lire(_jeu.Image.Tex, L, H); a += Ressemblance(Montree, vraie); b += Ressemblance(Vraie, vraie);
        }
        var (v, m, _) = Couts(_g, 1920, 1080); return (a / fois, b / fois, v, m);
    }
    /// <summary>Temps de carte graphique à cette taille : pour comprendre une vraie image, puis pour en peindre une.</summary>
    public static (double vraie, double inventee, double reflexion) Couts(Graphique g, int l, int h, int finesse = 1, int fois = 7)
    {
        using var jeu = new PetitJeu(g, l, h); using var ant = new Tisseur(g, l, h, finesse); using var c = g.Creer(l, h, Graphique.BGRA, cible: true); for (int i = 0; i < 3; i++) { jeu.Dessiner(1 + i * .016, i * .02, 0, 0, true, 1); g.Copier(ant.Place.Tex, jeu.Image.Tex); ant.Arriver(Pivot.Neutre); ant.Comprendre(true); }
        var v = new List<double>(); var m = new List<double>(); var r = new List<double>(); for (int i = 0; i < fois; i++) { double a = g.Chronometrer(() => { g.Copier(ant.Place.Tex, jeu.Image.Tex); ant.Arriver(Pivot.Neutre); }), b = g.Chronometrer(() => ant.Comprendre(true)); v.Add(a + b); r.Add(ant.Reflexion); m.Add(g.Chronometrer(() => ant.Peindre(c.Rtv, new(ant.File.Count - 1, .5, .01, .002, Pivot.Debout(.002, -.01, 0), Pivot.Neutre, false)))); } v.Sort(); m.Sort(); r.Sort(); return (v[fois / 8], m[fois / 8], r[fois / 2]);
    }
    /// <summary>Part de l'image fidèle à la vraie, de 0 à 100 : un point compte s'il s'en écarte de moins de 6 %.</summary>
    public static double Ressemblance(byte[] a, byte[] b) { int n = 0, t = a.Length / 4; for (int i = 0; i < a.Length; i += 4) if (Math.Abs(a[i] - b[i]) <= 15 && Math.Abs(a[i + 1] - b[i + 1]) <= 15 && Math.Abs(a[i + 2] - b[i + 2]) <= 15) n++; return 100.0 * n / t; }
    public void Dispose() { _cible.Dispose(); _ant.Dispose(); _jeu.Dispose(); _g.Dispose(); }
}
