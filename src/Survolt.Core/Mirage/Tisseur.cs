using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>Ce qu'il faut montrer à un tour d'écran : entre quelles vraies images, à quel moment entre les deux, et où regarde la tête.</summary>
public readonly record struct Instant(int Paire, double Temps, double Lacet, double Tangage, Pivot Montre, Pivot Recente, bool Coupe);

/// <summary>Une vraie image du jeu, et ce que Mirage a compris du chemin depuis la précédente.</summary>
public sealed class Vraie : IDisposable
{
    internal Graphique.Image Couleur = null!, Petite = null!, ChampB = null!, ChampA = null!, Poses = null!; internal Graphique.Image[] Lum = [], Rel = [];
    /// <summary>Instant du jeu que montre cette image.</summary>
    public double Heure;
    /// <summary>Où regarde la tête : mesuré dans l'image (X, Y), puis accordé à la main (Ax, Ay), en points comptés au centre.</summary>
    public double X, Y, Ax, Ay; public double Tangage;
    /// <summary>Du regard de cette image à celui de la précédente.</summary>
    public Pivot Vers = Pivot.Neutre; public bool Coupure;
    /// <summary>Voile qui a teint toute l'image depuis la précédente : gain puis décalage, pour le rouge, le vert, le bleu et la clarté.</summary>
    public float[] Voile = SansVoile; internal static readonly float[] SansVoile = [1, 1, 1, 1, 0, 0, 0, 0];
    public void Dispose() { foreach (var i in Lum) i.Dispose(); foreach (var i in Rel) i.Dispose(); Couleur.Dispose(); Petite.Dispose(); ChampB.Dispose(); ChampA.Dispose(); Poses.Dispose(); }
}

/// <summary>
/// Le cœur de Mirage. Il garde les dernières vraies images, comprend ce qui bouge de l'une à l'autre, et tisse celles qui manquent entre les deux.
/// La rotation de la tête est exacte et traitée à part : elle peut donc suivre la main, même quand le jeu n'a pas encore redessiné.
/// </summary>
public sealed class Tisseur : IDisposable
{
    /// <summary>En dessous de cette part du décor, la rotation est dite inconnue : chaque endroit suit alors ce qu'il a trouvé tout seul.</summary>
    const double Seuil = .22; const int Niveaux = 4, Reserve = 5; readonly Graphique _g; readonly int _l, _h, _base; readonly Vraie[] _toutes = new Vraie[Reserve]; readonly List<Vraie> _file = []; Vraie? _attente; readonly Graphique.Image[,] _champ = new Graphique.Image[2, Niveaux]; readonly Graphique.Image[] _final = new Graphique.Image[2], _sur = new Graphique.Image[2]; readonly Graphique.Image _tmp, _tmp2, _pose, _vif, _calme, _brut, _choix, _resume; readonly Graphique.Relecture _lecture; readonly byte[] _octets; readonly Camera.Point[] _points; Pivot _prevu = Pivot.Neutre; (double x, double y, double z) _marche; public bool Marche { get; private set; } bool _main; int _nb; readonly Objectif _objectif; double _vise; readonly int _rangs; readonly double[][] _couleurs;
    public int Largeur => _l; public int Vraies { get; private set; } public double Suivi { get; private set; } public double Erreur { get; private set; } public double Reflexion { get; private set; }
    /// <summary>Distance focale du jeu, en points. Elle se lit dans la façon dont les bords s'étirent quand la tête tourne.</summary>
    public double Foyer { get; private set; }
    /// <summary>Vraies images comprises, de la plus ancienne à la plus récente.</summary>
    public IReadOnlyList<Vraie> File => _file;

    /// <summary>« finesse » 1 : mouvement cherché sur la demi-image ; 2 : sur le quart, deux à trois fois moins cher. « champ » : objectif supposé en attendant de l'avoir mesuré, en degrés.</summary>
    public Tisseur(Graphique g, int l, int h, int finesse = 1, double champ = 84)
    {
        _g = g; _l = l; _h = h; _base = finesse; Foyer = _vise = Camera.DeChamp(champ, l); _objectif = new(l); var (ca, cb) = Dim(0); ca = (ca + 3) / 4; cb = (cb + 3) / 4; int pl = (l + 1) / 2, ph = (h + 1) / 2; Graphique.Image T() => g.Creer(ca, cb, Graphique.RGBA16F, true);
        for (int k = 0; k < Reserve; k++) { var v = _toutes[k] = new Vraie { Couleur = g.Creer(l, h, Graphique.BGRA, cible: true), Petite = g.Creer(pl, ph, Graphique.RGBA8, true), ChampB = T(), ChampA = T(), Poses = g.Creer(pl, ph, Graphique.RGBA16F, true), Lum = new Graphique.Image[Niveaux], Rel = new Graphique.Image[Niveaux] }; for (int n = 0; n < Niveaux; n++) { var (a, b) = Dim(n); v.Lum[n] = g.Creer(a, b, Graphique.R16F, true); v.Rel[n] = g.Creer(a, b, Graphique.R16F, true); } }
        for (int s = 0; s < 2; s++) { for (int n = 0; n < Niveaux; n++) { var (a, b) = Dim(n); _champ[s, n] = g.Creer((a + 3) / 4, (b + 3) / 4, Graphique.RGBA16F, true); } _final[s] = T(); _sur[s] = T(); }
        _tmp = T(); _tmp2 = T(); _vif = g.Creer(ca, cb, Graphique.R32U, true); _calme = g.Creer(ca, cb, Graphique.R32U, true); _pose = g.Creer(pl, ph, Graphique.RGBA16F, true); _brut = g.Creer(pl, ph, Graphique.RGBA16F, true); _choix = g.Creer(pl, ph, Graphique.RGBA16F, true); _resume = g.Creer((ca + 3) / 4, (cb + 3) / 4 * 3, Graphique.RGBA16F, true); _rangs = _resume.H / 3; _lecture = new(g, _resume.L, _resume.H, Graphique.RGBA16F, 8); _octets = new byte[_resume.L * _resume.H * 8]; _points = new Camera.Point[_resume.L * _rangs]; _couleurs = new double[9][]; for (int k = 0; k < 9; k++) _couleurs[k] = new double[_points.Length];
    }
    int Pas(int n) => 1 << (_base + n); (int, int) Dim(int n) => (Math.Max(1, (_l + Pas(n) - 1) / Pas(n)), Math.Max(1, (_h + Pas(n) - 1) / Pas(n)));
    /// <summary>Place pour la prochaine vraie image. S'il n'y en a plus, la plus ancienne la cède.</summary>
    public Graphique.Image Place => Libre.Couleur; Vraie Libre { get { foreach (var v in _toutes) if (v != _attente && !_file.Contains(v)) return v; _file.RemoveAt(0); return Libre; } } public bool EnAttente => _attente != null; public IntPtr TexDerniere => _file[^1].Couleur.Tex;
    /// <summary>De combien de largeurs d'écran la tête a tourné depuis le début, et à partir de quand le compteur et le viseur devraient être connus.</summary>
    double _tourne; const double Apprentissage = 2.5;
    /// <summary>Les images d'avant ne serviront plus.</summary>
    public void Jeter(int nombre) => _file.RemoveRange(0, nombre);

    void Regler(int n, float lien = 0, float premier = 0, double temps = 0, float sens = 0, Pivot m = default, Pivot p = default, Pivot d = default, Pivot r = default, bool recente = false, int bords = 0, float[]? voile = null)
    {
        var (a, b) = Dim(n); var o = voile ?? Vraie.SansVoile; _g.Constantes([_l, _h, a, b, Pas(n), lien, premier, (float)temps,
            (float)m.A, (float)m.B, (float)m.C, (float)Foyer, (float)m.D, (float)m.E, (float)m.F, sens, (float)m.G, (float)m.H, (float)m.I, o[3], (float)p.A, (float)p.B, (float)p.C, o[0], (float)p.D, (float)p.E, (float)p.F, o[1], (float)p.G, (float)p.H, (float)p.I, o[2],
            (float)d.A, (float)d.B, (float)d.C, recente ? 1 : 0, (float)d.D, (float)d.E, (float)d.F, bords, (float)d.G, (float)d.H, (float)d.I, o[7], (float)r.A, (float)r.B, (float)r.C, o[4], (float)r.D, (float)r.E, (float)r.F, o[5], (float)r.G, (float)r.H, (float)r.I, o[6]]);
    }
    /// <summary>La place a été remplie : on lance la recherche du mouvement. Les images d'avant restent affichables en attendant. « prevu » : rotation attendue, de la nouvelle vers l'ancienne ; « main » : elle vient de la souris, on peut s'y fier.</summary>
    public void Arriver(Pivot prevu, bool main = false)
    {
        if (_attente != null) Comprendre(true); if (_vise != Foyer) prevu = Zoomer(prevu); var v = Libre; Vraies++; for (int n = 0; n < Niveaux; n++) { var o = v.Lum[n]; Regler(n); if (n == 0) _g.Calculer("Lumiere", o, o.L, o.H, v.Couleur.Srv); else _g.Calculer("Moitie", o, o.L, o.H, v.Lum[n - 1].Srv); _g.Calculer("Relief", v.Rel[n], o.L, o.H, o.Srv); } _g.Calculer("Reduire", v.Petite, v.Petite.L, v.Petite.H, v.Couleur.Srv);
        v.Vers = Pivot.Neutre; v.Coupure = false; if (_file.Count == 0) { _file.Add(v); return; } var u = _file[^1]; _attente = v; _prevu = prevu; _main = main; for (int s = 0; s < 2; s++)
        {
            for (int n = Niveaux - 1; n >= 0; n--) { var c = _champ[s, n]; bool haut = n == Niveaux - 1; Regler(n, haut ? .006f : .012f, haut ? 1 : 0, sens: s, p: prevu); _g.Calculer("Chercher", c, c.L, c.H, u.Rel[n].Srv, v.Rel[n].Srv, haut ? 0 : _champ[s, n + 1].Srv, (s == 0 ? u.ChampB : u.ChampA).Srv); }
            Regler(0, premier: 1, sens: s, p: prevu); var f = _champ[s, 0]; _g.Calculer("Accorder", _tmp, f.L, f.H, u.Rel[0].Srv, v.Rel[0].Srv, f.Srv); Regler(0, sens: s, p: prevu); _g.Calculer("Accorder", _final[s], f.L, f.H, u.Rel[0].Srv, v.Rel[0].Srv, _tmp.Srv);
        }
        _g.Calculer("Extraire", _resume, _resume.L, _resume.H, u.Rel[0].Srv, v.Rel[0].Srv, _final[0].Srv, 0, u.Poses.Srv, u.Petite.Srv, v.Petite.Srv); _lecture.Demander(_resume); _g.Pousser();
    }
    /// <summary>Vrai quand la nouvelle image est comprise et peut servir. Faux si la carte graphique n'a pas fini.</summary>
    public bool Comprendre(bool attendre)
    {
        if (_attente == null || !_lecture.Prendre(_octets, attendre)) return false; long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); var v = _attente; var u = _file[^1]; var l = MemoryMarshal.Cast<byte, Half>(_octets); int pas = Pas(0) * 4, n = 0, tous = 0, nc = 0, saut = Math.Max(1, _resume.L * _rangs / 440); double err = 0;
        // Quelques centaines de points bien répartis suffisent : au-delà, le processeur travaille sans rien apprendre de plus
        for (int y = 0; y < _rangs; y++) for (int x = (y * 7) % saut; x < _resume.L; x += saut) { tous++; int o = (y * _resume.L + x) * 4; float c = (float)l[o + 2], e = (float)l[o + 3]; err += Math.Min(e, 1); if (tous % 3 == 0 && o + 4 * _resume.L * _rangs is var oa && (float)l[oa + 3] > .5f && e < .45f) { int ob = oa + 4 * _resume.L * _rangs; for (int k = 0; k < 3; k++) { _couleurs[k][nc] = (float)l[oa + k]; _couleurs[4 + k][nc] = (float)l[ob + k]; } for (int k = 0; k < 8; k += 4) _couleurs[3 + k][nc] = _couleurs[k][nc] * .299 + _couleurs[k + 1][nc] * .587 + _couleurs[k + 2][nc] * .114; _couleurs[8][nc++] = .5 - e; } if (c < .15f) continue; double bx = (x + .5) * 4 * pas - _l * .5, by = (y + .5) * 4 * pas - _h * .5; var (ax, ay) = _prevu.Vers(bx - (float)l[o], by - (float)l[o + 1], Foyer); _points[n++] = new(bx, by, ax, ay, Math.Clamp(c / .8, 0, 1) * Math.Clamp(1.25 - e / .5, 0, 1)); }
        _nb = n; Erreur = err / tous; v.Voile = Voiler(nc); var (m, part) = Camera.Trouver(_points.AsSpan(0, n), Foyer, _prevu); Marche = false; if (part < .8)
        {
            // En marchant, les choses proches filent plus vite que les autres : la rotation se cherche alors avec la direction du pas
            var sens = _marche; var (s, p2, _, elan) = Camera.Separer(_points.AsSpan(0, n), Foyer, part < .15 ? _prevu : m, _prevu, _main ? .15 : .03, _prevu.Inverse.Lire(u.Tangage).hauteur, ref sens); if (elan > .3 && p2 > part * 1.15 && p2 > Seuil) { m = s; part = p2; Marche = true; _marche = sens; }
        }
         Suivi = part; v.Coupure = Erreur > .55 && part < .3; if (part < Seuil) m = _main ? _prevu : Pivot.Neutre; v.Vers = m; if (Erreur < .45) _vise = _objectif.Voir(_points.AsSpan(0, n), Foyer); var f = _final[0]; Reflexion = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        for (int s = 0; s < 2; s++) { Regler(0, sens: s, m: m, p: _prevu); _g.Calculer("Redresser", _tmp, f.L, f.H, u.Rel[0].Srv, v.Rel[0].Srv, _final[s].Srv, 0, (s == 0 ? v : u).Lum[0].Srv); for (int e = 0; e < 5; e++) { Regler(0, 1 << e); _g.Calculer("Etaler", e == 4 ? _sur[s] : e % 2 == 0 ? _tmp2 : _tmp, f.L, f.H, 0, 0, (e % 2 == 0 ? _tmp : _tmp2).Srv); } }
        for (int s = 0; s < 2; s++) { Regler(0, sens: s, m: m, voile: v.Voile); _g.Calculer("Croiser", s == 0 ? _tmp : _tmp2, f.L, f.H, u.Rel[0].Srv, v.Rel[0].Srv, _sur[s].Srv, _sur[1 - s].Srv, u.Lum[0].Srv, v.Lum[0].Srv); }
        _g.Calculer("Calmer", v.ChampB, f.L, f.H, 0, 0, _tmp.Srv, _tmp2.Srv); _g.Calculer("Calmer", v.ChampA, f.L, f.H, 0, 0, _tmp2.Srv, _tmp.Srv);
        // Le viseur et les compteurs s'apprennent vite au début de la partie. Une fois connus, on devient exigeant : ce qui a l'air posé sur l'écran est alors presque toujours
        // quelqu'un que le joueur suit du regard
        { var (x, y, z) = m.Axe; if (!v.Coupure) _tourne += Math.Sqrt(x * x + y * y) * Foyer / _l; } Regler(0, premier: _tourne < Apprentissage ? 1 : .25f, m: m, voile: v.Voile); _g.Calculer("Poser", _pose, _pose.L, _pose.H, u.Petite.Srv, v.Petite.Srv, v.ChampB.Srv, v.ChampA.Srv, u.Poses.Srv); _g.Calculer("Voter", v.Poses, _pose.L, _pose.H, 0, v.Petite.Srv, _pose.Srv); _file.Add(v); _attente = null; return true;
    }
    /// <summary>Toute l'image a-t-elle changé de teinte ? Il faut que les mêmes endroits, partout, aient changé de la même façon.</summary>
    float[] Voiler(int n)
    {
        if (n < 40) return Vraie.SansVoile; var r = new float[8]; bool un = false; for (int k = 0; k < 4; k++) { var (g, o) = Camera.Teinter(_couleurs[k].AsSpan(0, n), _couleurs[4 + k].AsSpan(0, n), _couleurs[8].AsSpan(0, n)); r[k] = (float)g; r[4 + k] = (float)o; un |= g != 1 || o != 0; } return un ? r : Vraie.SansVoile;
    }
    double Ecart(Pivot a, Pivot b) { var (x, y, z) = (a * b.Inverse).Axe; return Math.Sqrt(x * x + y * y + z * z) * Foyer; }
    /// <summary>L'objectif du jeu est mieux connu : ce que l'on savait des rotations, compté en points au centre, reste vrai et change d'angle. Entre deux recherches seulement.</summary>
    Pivot Zoomer(Pivot prevu)
    {
        double k = Foyer / _vise; Pivot Autre(Pivot p) { var (x, y, z) = p.Axe; return Pivot.Autour(x * k, y * k, z); } foreach (var v in _file) { v.Vers = Autre(v.Vers); v.Tangage *= k; } Foyer = _vise; return Autre(prevu);
    }

    /// <summary>Tisse l'instant voulu.</summary>
    public void Peindre(IntPtr cible, Instant i)
    {
        if (_file.Count == 0) return; if (_file.Count < 2 || i.Paire < 1 || i.Coupe) { _g.Peindre("Copier", cible, _l, _h, _file[Math.Clamp(i.Paire, 0, _file.Count - 1)].Couleur.Srv); return; } var a = _file[i.Paire - 1]; var b = _file[i.Paire]; bool r = i.Paire < _file.Count - 1;
        Regler(0, temps: i.Temps, m: b.Vers, d: i.Montre, r: i.Recente, recente: r, bords: Bords(i.Montre, b.Vers, i.Recente, r), voile: b.Voile); _g.Calculer2("Vider", _vif, _calme, _vif.L, _vif.H); _g.Calculer2("Semer", _vif, _calme, _vif.L, _vif.H, 0, 0, b.ChampB.Srv, b.ChampA.Srv);
        _g.Calculer("Choisir", _brut, _brut.L, _brut.H, a.Petite.Srv, b.Petite.Srv, b.ChampB.Srv, b.ChampA.Srv, _vif.Srv, _calme.Srv, b.Poses.Srv, a.Poses.Srv); _g.Calculer("Trier", _choix, _choix.L, _choix.H, 0, 0, _brut.Srv); _g.Peindre("Peindre", cible, _l, _h, a.Couleur.Srv, b.Couleur.Srv, _choix.Srv, _file[^1].Couleur.Srv);
    }
    /// <summary>De quels côtés le regard dépasse ce que le jeu a dessiné. La plupart du temps, aucun : la carte graphique s'épargne alors tout le calcul du bord.</summary>
    int Bords(Pivot montre, Pivot ancienne, Pivot recente, bool r)
    {
        int b = 0; double x = _l * .5, y = _h * .5; var ia = ancienne.Inverse; var ir = recente.Inverse; for (int k = 0; k < 5; k++)
        {
            double u = (k - 2) * x / 2, w = (k - 2) * y / 2; double X(Pivot p, double s) => p.Vers(s * x, w, Foyer).x; double Y(Pivot p, double s) => p.Vers(u, s * y, Foyer).y;
            if (X(montre, 1) > Math.Max(x, Math.Max(X(ia, 1), r ? X(ir, 1) : 0)) - .5) b |= 1; if (X(montre, -1) < Math.Min(-x, Math.Min(X(ia, -1), r ? X(ir, -1) : 0)) + .5) b |= 2; if (Y(montre, 1) > Math.Max(y, Math.Max(Y(ia, 1), r ? Y(ir, 1) : 0)) - .5) b |= 4; if (Y(montre, -1) < Math.Min(-y, Math.Min(Y(ia, -1), r ? Y(ir, -1) : 0)) + .5) b |= 8;
        }
        return b;
    }
    /// <summary>Ce qui est tenu pour posé sur l'écran dans la dernière image, sur une grille deux fois moins fine : au-dessus de 0,5, le point l'est.</summary>
    public (Half fixe, Half x, Half y, Half large)[] Decoupe() { var p = _file[^1].Poses; return MemoryMarshal.Cast<byte, (Half, Half, Half, Half)>(_g.Lire(p.Tex, p.L, p.H, Graphique.RGBA16F, 8)).ToArray(); }
    public void Oublier() { if (_attente != null) Comprendre(true); if (_file.Count > 1) Jeter(_file.Count - 1); }
    public void Dispose() { foreach (var v in _toutes) v.Dispose(); foreach (var c in _champ) c.Dispose(); for (int s = 0; s < 2; s++) { _final[s].Dispose(); _sur[s].Dispose(); } foreach (var i in new[] { _tmp, _tmp2, _pose, _vif, _calme, _brut, _choix, _resume }) i.Dispose(); _lecture.Dispose(); }
}
