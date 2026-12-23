using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>
/// Le cœur de Mirage. Il garde la dernière vraie image, comprend ce qui bouge dedans, et la redessine telle qu'elle devrait être à n'importe quel
/// instant qui suit. Rien n'est mélangé : chaque point vient d'une seule vraie image, donc rien ne se dédouble et rien ne clignote.
/// </summary>
public sealed class Anticipateur : IDisposable
{
    /// <summary>En dessous de cette part du décor, la caméra est dite inconnue : chaque endroit suit alors son voisinage.</summary>
    const double Seuil = .3; public const int Niveaux = 4; readonly Graphique _g; readonly int _l, _h, _base, _gros; readonly Graphique.Image[] _vraies = new Graphique.Image[3], _champ = new Graphique.Image[Niveaux], _et = new Graphique.Image[2], _decoupe = new Graphique.Image[3]; readonly Graphique.Image[,] _lum = new Graphique.Image[3, Niveaux], _rel = new Graphique.Image[3, Niveaux]; Graphique.Image _final, _passe, _tmp; readonly Graphique.Image _fond, _foi; readonly Graphique.Image _resume, _chemins; readonly Graphique.Relecture _lecture; readonly byte[] _octets; readonly Camera.Point[] _points;
    int _i = -1, _attente = -1, _nb; bool _mouvement, _sur; Camera _attendu; double _main; public int Vraies { get; private set; } public Camera Cam { get; private set; } public Camera Ancienne { get; private set; } public double Suivi { get; private set; } public double Erreur { get; private set; } public double Reflexion { get; private set; }
    /// <summary>Le jeu a changé de scène d'un coup : rien à anticiper avant l'image suivante.</summary>
    public bool Coupure { get; private set; } public double Courbure { get; private set; }

    /// <summary>« finesse » 1 : mouvement cherché sur la demi-image ; 2 : sur le quart, deux à trois fois moins cher.</summary>
    public Anticipateur(Graphique g, int l, int h, int finesse = 1, int decoupe = 0)
    {
        _g = g; _l = l; _h = h; _base = finesse; _gros = decoupe > 0 ? decoupe : h >= 500 ? 2 : 1; Courbure = Camera.DeChamp(84, l); for (int k = 0; k < 3; k++) _vraies[k] = g.Creer(l, h, Graphique.BGRA, cible: true); for (int n = 0; n < Niveaux; n++) { var (a, b) = Dim(n); for (int k = 0; k < 3; k++) { _lum[k, n] = g.Creer(a, b, Graphique.R16F, true); _rel[k, n] = g.Creer(a, b, Graphique.R16F, true); } _champ[n] = g.Creer((a + 3) / 4, (b + 3) / 4, Graphique.RGBA16F, true); }
        var c = _champ[0]; Graphique.Image T() => g.Creer(c.L, c.H, Graphique.RGBA16F, true); _final = T(); _passe = T(); _tmp = T(); _fond = T(); _foi = T(); _et[0] = T(); _et[1] = T(); for (int k = 0; k < 3; k++) _decoupe[k] = g.Creer((l + _gros - 1) / _gros, (h + _gros - 1) / _gros, Graphique.RGBA16F, true); _chemins = g.Creer(l, h, Graphique.RGBA16F, cible: true); _resume = g.Creer((c.L + 3) / 4, (c.H + 3) / 4, Graphique.RGBA16F, true); _lecture = new(g, _resume.L, _resume.H, Graphique.RGBA16F, 8); _octets = new byte[_resume.L * _resume.H * 8]; _points = new Camera.Point[_resume.L * _resume.H];
    }
    int Pas(int n) => 1 << (_base + n); (int, int) Dim(int n) => (Math.Max(1, (_l + Pas(n) - 1) / Pas(n)), Math.Max(1, (_h + Pas(n) - 1) / Pas(n)));
    /// <summary>Place pour la prochaine vraie image.</summary>
    public Graphique.Image Place => _vraies[Libre]; int Libre { get { for (int k = 0; k < 3; k++) if (k != _i && k != _attente) return k; return 0; } } public IntPtr TexDerniere => _vraies[Math.Max(0, _i)].Tex; public bool EnAttente => _attente >= 0;

    void Regler(int n, float lien = 0, float premier = 0, float avance = 0, Camera prevu = default)
    {
        var (a, b) = Dim(n); var c = Cam; var o = Ancienne; _g.Constantes([_l, _h, a, b, Pas(n), lien, premier, avance, (float)c.X, (float)c.Y, (float)c.Courbure, (float)c.Zoom, (float)c.Tour, _gros, _sur ? (float)Suivi : 0, 0, (float)prevu.X, (float)prevu.Y, (float)prevu.Courbure, (float)prevu.Zoom, (float)prevu.Tour, 0, 0, 0, (float)o.X, (float)o.Y, (float)o.Courbure, (float)o.Zoom, (float)o.Tour, 0, 0, 0]);
    }
    /// <summary>La place a été remplie : on lance la recherche du mouvement. L'ancienne image reste affichable en attendant. « prevu » : mouvement de caméra attendu.</summary>
    public void Arriver(Camera prevu = default, double main = 0)
    {
        _attendu = prevu; _main = main;
        if (_attente >= 0) Comprendre(true); int k = Libre; Vraies++; for (int n = 0; n < Niveaux; n++) { var o = _lum[k, n]; Regler(n); if (n == 0) _g.Calculer("Lumiere", o, o.L, o.H, _vraies[k].Srv); else _g.Calculer("Moitie", o, o.L, o.H, _lum[k, n - 1].Srv); _g.Calculer("Relief", _rel[k, n], o.L, o.H, o.Srv); } if (_i < 0) { _i = k; return; }
        _attente = k; int p = _i; (_final, _passe) = (_passe, _final); for (int n = Niveaux - 1; n >= 0; n--) { var c = _champ[n]; Regler(n, n == Niveaux - 1 ? .006f : .012f, n == Niveaux - 1 ? 1 : 0, 0, prevu); _g.Calculer("Chercher", c, c.L, c.H, _rel[p, n].Srv, _rel[k, n].Srv, n == Niveaux - 1 ? 0 : _champ[n + 1].Srv, _passe.Srv); }
        Regler(0); var f = _champ[0]; _g.Calculer("Accorder", _tmp, f.L, f.H, _rel[p, 0].Srv, _rel[k, 0].Srv, f.Srv); _g.Calculer("Accorder", _final, f.L, f.H, _rel[p, 0].Srv, _rel[k, 0].Srv, _tmp.Srv); _g.Calculer("Extraire", _resume, _resume.L, _resume.H, _rel[p, 0].Srv, _rel[k, 0].Srv, _final.Srv); _lecture.Demander(_resume); _g.Pousser();
    }
    /// <summary>Vrai quand la nouvelle image vient de remplacer l'ancienne, mouvement compris. Faux si la carte graphique n'a pas fini.</summary>
    public bool Comprendre(bool attendre)
    {
        if (_attente < 0 || !_lecture.Prendre(_octets, attendre)) return false; long t0 = System.Diagnostics.Stopwatch.GetTimestamp(); int k = _attente, p = _i; var l = MemoryMarshal.Cast<byte, Half>(_octets); int pas = Pas(0) * 4, n = 0, tous = 0, saut = Math.Max(1, _resume.L * _resume.H / 650); double err = 0;
        // Quelques centaines de points bien répartis suffisent : au-delà, le processeur travaille sans rien apprendre de plus
        for (int y = 0; y < _resume.H; y++) for (int x = (y * 7) % saut; x < _resume.L; x += saut) { tous++; int o = (y * _resume.L + x) * 4; float c = (float)l[o + 2], e = (float)l[o + 3]; err += Math.Min(e, 1); if (c < .15f) continue; _points[n++] = new(((x + .5f) * 4) * pas - _l * .5f, ((y + .5f) * 4) * pas - _h * .5f, (float)l[o], (float)l[o + 1], Math.Clamp(c / .8f, 0, 1) * Math.Clamp(1.25f - e / .5f, 0, 1)); }
        _nb = n; Erreur = err / tous; var avant = Cam; var (cam, part) = Camera.Trouver(_points.AsSpan(0, n), Courbure, avant); Coupure = Erreur > .55 && part < .35; Suivi = part; _sur = part >= Seuil; if (!_sur) cam = _main > .5 ? new(_attendu.X, _attendu.Y, Courbure, 0, 0) : new(0, 0, Courbure, 0, 0); if (_sur && cam.Force > 5) Champ(cam); Ancienne = _mouvement ? avant : cam; Cam = cam; _mouvement = !Coupure;
        Reflexion = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds; var f = _final; Regler(0); _g.Calculer("Fonder", _et[0], f.L, f.H, _rel[p, 0].Srv, _rel[k, 0].Srv, f.Srv, 0, _lum[k, 0].Srv); for (int e = 0; e < 5; e++) { Regler(0, 1 << e); _g.Calculer("Etaler", e == 4 ? _fond : _et[(e + 1) & 1], f.L, f.H, 0, 0, _et[e & 1].Srv); } Regler(0); _g.Calculer("Semer", _et[0], f.L, f.H, _rel[p, 0].Srv, _rel[k, 0].Srv, f.Srv, _passe.Srv, 0, 0, 0, _fond.Srv); _g.Copier(_tmp.Tex, _et[0].Tex); for (int e = 0; e < 4; e++) _g.Calculer("Etendre", _et[(e + 1) & 1], f.L, f.H, 0, 0, _et[e & 1].Srv); _g.Calculer("Decouper", _decoupe[0], _decoupe[0].L, _decoupe[0].H, _vraies[p].Srv, _vraies[k].Srv, _tmp.Srv, _decoupe[1].Srv, _lum[p, 0].Srv, _lum[k, 0].Srv, f.Srv, _fond.Srv);
        Regler(0, 7); _g.Calculer("Lisser", _decoupe[1], _decoupe[1].L, _decoupe[1].H, _decoupe[0].Srv, _vraies[k].Srv, _et[0].Srv); Regler(0, 3); _g.Calculer("Lisser", _decoupe[2], _decoupe[2].L, _decoupe[2].H, _decoupe[1].Srv, _vraies[k].Srv); Regler(0, 1); _g.Calculer("Lisser", _decoupe[1], _decoupe[1].L, _decoupe[1].H, _decoupe[2].Srv, _vraies[k].Srv); _g.Calculer("Juger", _tmp, f.L, f.H, _vraies[p].Srv, _vraies[k].Srv, 0, _decoupe[1].Srv); _g.Calculer("Douter", _foi, f.L, f.H, 0, 0, _tmp.Srv); _i = k; _attente = -1; return true;
    }
    /// <summary>Le champ de vision du jeu se lit dans la façon dont les bords s'étirent. On l'affine doucement.</summary>
    void Champ(Camera c)
    {
        // Une courbure fausse serait compensée par une rotation fausse : pour chaque champ essayé, la rotation est donc recalculée
        double Note(double k)
        {
            var d = c with { Courbure = k }; for (int t = 0; t < 2; t++) { double a = 1e-6, b = 0, e = 1e-6, x = 0, y = 0; foreach (var p in _points.AsSpan(0, _nb)) { if (p.Poids < .3) continue; var (u, v) = d.En(p.X, p.Y); double r = ((p.U - u) * (p.U - u) + (p.V - v) * (p.V - v)) / 6, w = p.Poids / ((1 + r) * (1 + r)), a0 = 1 + k * p.X * p.X, a1 = k * p.X * p.Y, b1 = 1 + k * p.Y * p.Y, pu = p.U - d.Zoom * p.X + d.Tour * p.Y, pv = p.V - d.Zoom * p.Y - d.Tour * p.X; a += w * (a0 * a0 + a1 * a1); b += w * (a0 * a1 + a1 * b1); e += w * (a1 * a1 + b1 * b1); x += w * (a0 * pu + a1 * pv); y += w * (a1 * pu + b1 * pv); } double q = a * e - b * b; if (q < 1e-9) return 1e9; d = d with { X = (x * e - y * b) / q, Y = (a * y - b * x) / q }; }
            double s = 0; foreach (var p in _points.AsSpan(0, _nb)) { if (p.Poids < .3) continue; var (u, v) = d.En(p.X, p.Y); double e = (p.U - u) * (p.U - u) + (p.V - v) * (p.V - v); s += p.Poids * e / (e + 2); } return s;
        }
        double m = Note(Courbure), plus = Note(Courbure * 1.25), moins = Note(Courbure / 1.25); double pas = Math.Clamp(c.Force / 20, .3, 1) * .06; if (plus < m * .99 && plus < moins) Courbure *= 1 + pas; else if (moins < m * .99) Courbure /= 1 + pas; Courbure = Math.Clamp(Courbure, Camera.DeChamp(35, _l), Camera.DeChamp(125, _l));
    }

    /// <summary>Peint l'instant voulu. « avance » : part d'image écoulée depuis la dernière vraie. « camera » : ce que la caméra a tourné depuis.</summary>
    public void Peindre(IntPtr cible, double avance, Camera camera)
    {
        if (_i < 0) return; if (!_mouvement || avance < .004 && camera.Force < .02) { _g.Peindre("Copier", cible, _l, _h, _vraies[_i].Srv); return; } Regler(0, 0, 0, (float)avance, camera with { Courbure = Courbure }); _g.Peindre("Viser", _chemins.Rtv, _l, _h, 0, _decoupe[1].Srv, _et[0].Srv, _vraies[_i].Srv, 0, _foi.Srv, 0, _fond.Srv); _g.Peindre("Peindre", cible, _l, _h, _vraies[_i].Srv, _chemins.Srv);
    }
    public void Oublier() { _mouvement = false; Cam = Ancienne = default; }
    /// <summary>Découpe de la dernière image, pour les contrôles : mouvement, fixité, confiance.</summary>
    public (Half x, Half y, Half fixe, Half sur)[] Decoupe() => MemoryMarshal.Cast<byte, (Half, Half, Half, Half)>(_g.Lire(_decoupe[1].Tex, _decoupe[1].L, _decoupe[1].H, Graphique.RGBA16F, 8)).ToArray();
    public void Dispose() { foreach (var v in _vraies) v.Dispose(); foreach (var v in _lum) v.Dispose(); foreach (var v in _rel) v.Dispose(); foreach (var v in _champ) v.Dispose(); foreach (var v in _et) v.Dispose(); foreach (var v in _decoupe) v.Dispose(); _final.Dispose(); _passe.Dispose(); _tmp.Dispose(); _fond.Dispose(); _foi.Dispose(); _resume.Dispose(); _chemins.Dispose(); _lecture.Dispose(); }
}
