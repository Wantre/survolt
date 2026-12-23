using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Survolt.App;

/// <summary>Ambiance d'un lieu : cinq teintes pour la planète et un seul accent pour l'interface.</summary>
public sealed record Palette(Point4D Ombre, Point4D Milieu, Point4D Clair, Point4D Bord, Point4D Villes, Color Accent)
{
    public static readonly Palette Azur = new(new(.004, .010, .030, 1), new(.06, .22, .60, 1), new(.88, .96, 1, 1), new(.24, .60, 1, 1.25), new(1, .84, .55, .9), Color.FromRgb(0x4A, 0xBD, 0xEA));
    public static readonly Palette Cramoisi = new(new(.030, .003, .008, 1), new(.50, .06, .09, 1), new(1, .86, .84, 1), new(1, .20, .24, 1.35), new(1, .75, .5, .6), Color.FromRgb(0xFF, 0x4D, 0x55));
    public static readonly Palette Soufre = new(new(.012, .012, .014, 1), new(.25, .255, .27, 1), new(.93, .93, .92, 1), new(.78, .78, .75, 1), new(1, .90, .02, 2.4), Color.FromRgb(0xF6, 0xE5, 0x00));
    public static readonly Palette Ambre = new(new(.008, .010, .016, 1), new(.24, .27, .33, 1), new(.95, .96, .98, 1), new(.66, .73, .85, 1), new(1, .50, .16, 2.6), Color.FromRgb(0xF5, 0x96, 0x4A));
    public static readonly Palette Glace = new(new(.016, .020, .030, 1), new(.33, .38, .45, 1), new(1, 1, 1, 1), new(.80, .90, 1, 1.35), new(1, 1, 1, .8), Color.FromRgb(0xE8, 0xF0, 0xF7));
}

/// <summary>Place de la caméra. Le cadrage se calcule en pixels à partir de la taille de la fenêtre.</summary>
public sealed record Pose(Func<Size, (double x, double y, double r)> Cadre, double SoleilAngle, double SoleilZ, double Latitude, Palette P, double Force = 1, double Ciel = 1);

/// <summary>Un anneau de données autour de la planète. Les angles sont en degrés, zéro à droite, sens direct.</summary>
public sealed class Anneau { public double K, De, Balayage, Part; public string Nom = "", Valeur = ""; public Brush? Couleur; internal double Vu; }

/// <summary>
/// La scène unique de l'appli : planète, étoiles et anneaux. Les pages ne font que déplacer la caméra.
/// Elle se fige dès que la fenêtre n'est plus devant, pour ne rien coûter pendant un jeu.
/// </summary>
public sealed class Scene : Grid
{
    sealed class Lumiere : ShaderEffect
    {
        static readonly PixelShader Ps = new() { UriSource = new("pack://application:,,,/Survolt;component/Assets/scene.ps"), ShaderRenderMode = ShaderRenderMode.HardwareOnly };
        static DependencyProperty C(string n, int i) => DependencyProperty.Register(n, typeof(Point4D), typeof(Lumiere), new UIPropertyMetadata(new Point4D(), PixelShaderConstantCallback(i)));
        static readonly DependencyProperty Fond = RegisterPixelShaderSamplerProperty("Fond", typeof(Lumiere), 0), Carte = RegisterPixelShaderSamplerProperty("Carte", typeof(Lumiere), 1);
        public static readonly DependencyProperty Vue = C("Vue", 0), Tour = C("Tour", 1), Soleil = C("Soleil", 2), Ombre = C("Ombre", 3), Milieu = C("Milieu", 4), Clair = C("Clair", 5), Bord = C("Bord", 6), Villes = C("Villes", 7);
        public Lumiere(ImageBrush carte)
        {
            PixelShader = Ps; SetValue(Carte, carte);
            foreach (var p in new[] { Fond, Carte, Vue, Tour, Soleil, Ombre, Milieu, Clair, Bord, Villes }) UpdateShaderValue(p);
        }
    }

    const int Nb = 29; // x, y, r, soleil xyz, latitude, force, 5 teintes de 4 valeurs, puis le ciel
    readonly Rectangle _planete = new() { Fill = Brushes.Black }; readonly Lumiere? _fx; readonly Etoiles _ciel = new(); readonly Reperes _reperes;
    readonly DispatcherTimer _houle = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(80) };
    readonly double[] _de = new double[Nb], _la = new double[Nb]; Pose? _pose; double _t = 1, _duree = 1, _lon = .08, _lonDe, _lonA, _nuage, _choc, _charge = .3, _chargeVue = .3; TimeSpan _dernier; bool _rendu, _visible;
    Color _accDe, _accA;
    /// <summary>Pinceau d'accent commun : tout ce qui l'utilise change de couleur en même temps que la lumière.</summary>
    public static readonly SolidColorBrush Accent = new(Palette.Azur.Accent);
    public static bool Immobile => !SystemParameters.ClientAreaAnimation || !(App.Moteur?.Settings.SceneAnimee ?? true);

    public Scene()
    {
        IsHitTestVisible = false; ClipToBounds = true; _reperes = new(this);
        if (RenderCapability.IsPixelShaderVersionSupported(3, 0))
        {
            var img = new BitmapImage(); img.BeginInit(); img.UriSource = new("pack://application:,,,/Survolt;component/Assets/planete.jpg"); img.CacheOption = BitmapCacheOption.OnLoad; img.EndInit(); img.Freeze();
            var b = new ImageBrush(img) { Stretch = Stretch.Fill }; b.Freeze(); _planete.Effect = _fx = new Lumiere(b);
        }
        else _planete.Visibility = Visibility.Collapsed;
        // Pénombre en haut et en bas : les textes restent lisibles par-dessus la planète
        var ombre = new Rectangle(); SizeChanged += (_, e) =>
        {
            static Color N(double o) => Color.FromArgb((byte)(255 * o), 4, 6, 10); double h = Math.Max(500, e.NewSize.Height); var g = new LinearGradientBrush([new(N(.88), 0), new(N(.84), 150 / h), new(N(.74), 206 / h), new(N(0), 305 / h), new(N(0), 1 - 140 / h), new(N(.9), 1 - 44 / h), new(N(.93), 1)], 90); g.Freeze(); ombre.Fill = g;
        };
        Children.Add(_ciel); Children.Add(_planete); Children.Add(ombre); Children.Add(_reperes);
        SizeChanged += (_, _) => { if (_pose != null) { Viser(_la, _pose); if (_t >= 1) Array.Copy(_la, _de, Nb); Poser(); } };
        // Au repos la planète avance d'un quart de pixel par image : douze images par seconde suffisent, et seule sa lumière est recalculée
        _houle.Tick += (_, _) => { const double dt = .08; _lon += dt * .0011; _nuage += dt * .0006; _chargeVue += (_charge - _chargeVue) * .1; if (!_rendu) Eclairer(Actuel()); };
        IsVisibleChanged += (_, _) => Veille();
    }
    public void Attacher(Window w) { w.Activated += (_, _) => Veille(); w.Deactivated += (_, _) => Veille(); w.StateChanged += (_, _) => Veille(); }
    /// <summary>L'animation ne vit que devant l'utilisateur.</summary>
    public void Veille() { var w = Window.GetWindow(this); _visible = IsVisible && w != null && (w.IsActive || App.Essai) && w.WindowState != WindowState.Minimized && !Immobile; if (_visible) _houle.Start(); else _houle.Stop(); }

    // ---------------- caméra ----------------
    void Viser(double[] v, Pose p)
    {
        var (x, y, r) = p.Cadre(new(Math.Max(1, ActualWidth), Math.Max(1, ActualHeight))); double a = p.SoleilAngle * Math.PI / 180, s = Math.Sqrt(Math.Max(0, 1 - p.SoleilZ * p.SoleilZ));
        v[0] = x; v[1] = y; v[2] = r; v[3] = Math.Cos(a) * s; v[4] = Math.Sin(a) * s; v[5] = p.SoleilZ; v[6] = p.Latitude; v[7] = p.Force;
        int i = 8; foreach (var c in new[] { p.P.Ombre, p.P.Milieu, p.P.Clair, p.P.Bord, p.P.Villes }) { v[i++] = c.X; v[i++] = c.Y; v[i++] = c.Z; v[i++] = c.W; } v[28] = p.Ciel;
    }
    double[] Actuel()
    {
        var v = new double[Nb]; double e = Douceur(_t); for (int i = 0; i < Nb; i++) v[i] = _de[i] + (_la[i] - _de[i]) * e;
        double n = Math.Sqrt(v[3] * v[3] + v[4] * v[4] + v[5] * v[5]); if (n > .01) { v[3] /= n; v[4] /= n; v[5] /= n; }
        return v;
    }
    static double Douceur(double t) => t >= 1 ? 1 : t < .5 ? 8 * t * t * t * t : 1 - Math.Pow(-2 * t + 2, 4) / 2;

    /// <summary>Emmène la caméra ailleurs. « elan » est la rotation de la planète, en tours.</summary>
    public void Aller(Pose p, double elan = .1, double secondes = .95)
    {
        if (_pose == null || Immobile || !IsLoaded) { _pose = p; Viser(_la, p); Array.Copy(_la, _de, Nb); _t = 1; Accent.BeginAnimation(SolidColorBrush.ColorProperty, null); Accent.Color = _accDe = _accA = p.P.Accent; Poser(); return; }
        var v = Actuel(); Array.Copy(v, _de, Nb); _pose = p; Viser(_la, p); _accDe = Accent.Color; _accA = p.P.Accent;
        _lonDe = _lon; _lonA = _lon + elan; _t = 0; _duree = secondes; Rendre();
    }
    public (double x, double y, double r) Cible => _pose?.Cadre(new(Math.Max(1, ActualWidth), Math.Max(1, ActualHeight))) ?? (0, 0, 1);
    internal (double x, double y, double r) Vue { get { var v = Actuel(); return (v[0], v[1], v[2]); } }
    internal double Choc => _choc;
    public void Charge(double part) => _charge = Math.Clamp(part, 0, 1);
    /// <summary>Décharge : la lumière flambe et un trait court le long de chaque anneau.</summary>
    public void Decharge() { if (Immobile) return; _choc = 1; Rendre(); }

    // ---------------- anneaux ----------------
    public void Anneaux(params Anneau[] a) { _reperes.Remplacer(a); Rendre(); }
    /// <summary>Met à jour les valeurs sans refaire l'entrée.</summary>
    public void Valeurs(params (double part, string valeur)[] v) { _reperes.Valeurs(v); Rendre(); }
    /// <summary>Une graduation par élément compté : allumée si l'élément est actif.</summary>
    public void Crans(int total, int actifs) { _reperes.Crans(total, actifs); Rendre(); }

    void Rendre() { if (_rendu) return; if (Immobile) { _reperes.Finir(); Poser(); return; } _rendu = true; _dernier = default; CompositionTarget.Rendering += Image; }
    void Image(object? s, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime; if (now == _dernier) return;
        // Quand seules les jauges bougent, soixante images par seconde suffisent, même sur un écran à 180 Hz
        if (_t >= 1 && _choc <= 0 && _dernier != default && (now - _dernier).TotalMilliseconds < 15) return;
        double dt = _dernier == default ? .008 : Math.Min(.05, (now - _dernier).TotalSeconds); _dernier = now;
        bool encore = false;
        if (_t < 1)
        {
            _t = Math.Min(1, _t + dt / _duree); double k = Douceur(_t); _lon = _lonDe + (_lonA - _lonDe) * k; encore = true;
            byte M(byte a, byte b) => (byte)Math.Round(a + (b - a) * k); Accent.Color = Color.FromRgb(M(_accDe.R, _accA.R), M(_accDe.G, _accA.G), M(_accDe.B, _accA.B));
        }
        if (_choc > 0) { _choc = Math.Max(0, _choc - dt / 1.25); encore = true; }
        if (_reperes.Avancer(dt)) encore = true;
        Poser();
        if (!encore) { CompositionTarget.Rendering -= Image; _rendu = false; }
    }

    void Poser()
    {
        double w = ActualWidth, h = ActualHeight; if (w < 2 || h < 2 || _pose == null) return; var v = Actuel();
        _ciel.Glisser(v[0] / w, v[1] / h); _ciel.Opacity = v[28];
        Eclairer(v); _reperes.InvalidateVisual();
    }
    void Eclairer(double[] v)
    {
        double w = ActualWidth, h = ActualHeight; if (_fx == null || w < 2 || h < 2 || _pose == null) return;
        double flambee = _choc > 0 ? Math.Sin(Math.PI * Math.Pow(1 - _choc, .45)) : 0, dpi = VisualTreeHelper.GetDpi(this).DpiScaleY * (App.Fenetre?.Echelle ?? 1);
        _fx.SetValue(Lumiere.Vue, new Point4D(v[0] / h, v[1] / h, v[2] / h, w / h)); _fx.SetValue(Lumiere.Tour, new Point4D(_lon % 1, v[6], _nuage % 1, h * dpi));
        _fx.SetValue(Lumiere.Soleil, new Point4D(v[3], v[4], v[5], v[7] * (.86 + .3 * _chargeVue) + flambee * 1.3));
        _fx.SetValue(Lumiere.Ombre, new Point4D(v[8], v[9], v[10], v[11])); _fx.SetValue(Lumiere.Milieu, new Point4D(v[12], v[13], v[14], v[15])); _fx.SetValue(Lumiere.Clair, new Point4D(v[16], v[17], v[18], v[19]));
        _fx.SetValue(Lumiere.Bord, new Point4D(v[20], v[21], v[22], v[23] + flambee * 1.2)); _fx.SetValue(Lumiere.Villes, new Point4D(v[24], v[25], v[26], v[27]));
    }

    /// <summary>Ciel : des points fins, quelques-uns plus vifs. Il glisse moins que la planète, ce qui donne la profondeur.</summary>
    sealed class Etoiles : FrameworkElement
    {
        readonly TranslateTransform _g = new(); public Etoiles() { RenderTransform = _g; Margin = new(-70); }
        public void Glisser(double x, double y) { _g.X = (x - .5) * 46; _g.Y = (y - .5) * 46; }
        protected override void OnRender(DrawingContext d)
        {
            var r = new Random(4); double w = ActualWidth, h = ActualHeight; int n = (int)(w * h / 5200);
            for (int i = 0; i < n; i++)
            {
                double m = Math.Pow(r.NextDouble(), 5), x = r.NextDouble() * w, y = r.NextDouble() * h; var c = r.Next(9) == 0 ? Color.FromRgb(0xFF, 0xD9, 0xB0) : r.Next(5) == 0 ? Color.FromRgb(0x9C, 0xCB, 0xFF) : Colors.White;
                var b = new SolidColorBrush(c) { Opacity = .10 + .75 * m }; b.Freeze(); double s = .55 + 1.0 * m; d.DrawEllipse(b, null, new(x, y), s, s);
            }
        }
    }

    /// <summary>Anneaux, nœuds et graduations. Chaque arc plein est une mesure réelle.</summary>
    sealed class Reperes(Scene s) : FrameworkElement
    {
        Anneau[] _a = []; int _total, _actifs; double _crans, _entree;
        static readonly Pen Fil = Geler(new Pen(Teinte(.13), 1)), FilVif = Geler(new Pen(Teinte(.34), 1)), Noeud = Geler(new Pen(Teinte(.95), 1.4)); static readonly Brush Vide = Geler(new SolidColorBrush(Color.FromRgb(4, 6, 10)));
        static Brush Teinte(double o) => Geler(new SolidColorBrush(Color.FromRgb(0xE8, 0xF0, 0xF7)) { Opacity = o }); static X Geler<X>(X x) where X : Freezable { x.Freeze(); return x; }

        public void Remplacer(Anneau[] a) { _a = a; _entree = 0; foreach (var x in a) x.Vu = 0; }
        public void Valeurs((double part, string valeur)[] v) { for (int i = 0; i < Math.Min(v.Length, _a.Length); i++) { _a[i].Part = v[i].part; _a[i].Valeur = v[i].valeur; } }
        public void Crans(int total, int actifs) { if (total != _total) _crans = 0; _total = total; _actifs = actifs; }
        public void Finir() { _entree = 1; _crans = _actifs; foreach (var x in _a) x.Vu = x.Part; }
        public bool Avancer(double dt)
        {
            bool m = false; if (_entree < 1) { _entree = Math.Min(1, _entree + dt / .9); m = true; }
            for (int i = 0; i < _a.Length; i++) { double e = _a[i].Part - _a[i].Vu; if (Math.Abs(e) > .002 && _entree > .12 * i) { _a[i].Vu += e * Math.Min(1, dt * 7); m = true; } }
            double c = _actifs - _crans; if (Math.Abs(c) > .01) { _crans += c * Math.Min(1, dt * 5); m = true; } else _crans = _actifs; return m;
        }

        protected override void OnRender(DrawingContext d)
        {
            var (cx, cy, r) = s.Vue; if (r < 5) return; double w = ActualWidth, h = ActualHeight;
            Point P(double k, double deg) { double a = deg * Math.PI / 180; return new(cx + r * k * Math.Cos(a), cy - r * k * Math.Sin(a)); }
            void Arc(Pen p, double k, double de, double bal)
            {
                if (Math.Abs(bal) < .05) return; var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(P(k, de), false, false); c.ArcTo(P(k, de + bal), new(r * k, r * k), 0, Math.Abs(bal) > 180, bal > 0 ? SweepDirection.Counterclockwise : SweepDirection.Clockwise, true, false); } g.Freeze(); d.DrawGeometry(null, p, g);
            }
            void Carre(Point p, double t, bool plein, Brush? b = null) { var q = new Rect(p.X - t / 2, p.Y - t / 2, t, t); d.DrawRectangle(plein ? b ?? Noeud.Brush : Vide, plein ? null : Noeud, q); }
            double ent = 1 - Math.Pow(1 - _entree, 3);

            for (int i = 0; i < _a.Length; i++)
            {
                var a = _a[i]; double k = a.K; d.DrawEllipse(null, Fil, new(cx, cy), r * k, r * k); Arc(FilVif, k, a.De, a.Balayage * ent);
                var plein = new Pen(a.Couleur ?? Noeud.Brush, 2.6); Arc(plein, k, a.De, a.Balayage * a.Vu);
                Carre(P(k, a.De), 5, true); Carre(P(k, a.De + a.Balayage * ent), 4, true, FilVif.Brush); Carre(P(k, a.De + a.Balayage * a.Vu), 9, false);
                if (a.Nom.Length > 0 && ent > .3)
                {
                    var p = P(k, a.De); var n = Texte(a.Nom, "Trait", 10.5, Ui.B("Brume")); var v = Texte(a.Valeur, "Trait", 15, Ui.B("Glace")); d.PushOpacity(Math.Min(1, (ent - .3) * 2));
                    d.DrawText(v, new(p.X + 16, p.Y - v.Height / 2 - 1)); d.DrawText(n, new(p.X + 16 + Math.Max(84, v.Width + 12), p.Y - n.Height / 2)); d.Pop();
                }
                if (s.Choc > 0) { double t = 1 - s.Choc, tete = -70 + 330 * t; var pen = new Pen(new SolidColorBrush(Colors.White) { Opacity = Math.Sin(Math.PI * t) }, 3); Arc(pen, k, tete + i * 9, 34); }
            }
            if (_total > 0)
            {
                double ouv = Math.Min(64, _total * 2.4), pas = ouv / Math.Max(1, _total - 1); var on = new Pen(Accent, 2.2);
                for (int i = 0; i < _total; i++) { double a = ouv / 2 - i * pas; bool vif = i < _crans - .01; d.DrawLine(vif ? on : FilVif, P(1.035, a), P(vif ? 1.075 : 1.055, a)); }
                if (s.Choc > 0) { double t = 1 - s.Choc; Arc(new Pen(new SolidColorBrush(Colors.White) { Opacity = Math.Sin(Math.PI * t) }, 3), 1.055, 80 - 160 * t, 26); }
            }
        }
        FormattedText Texte(string t, string police, double taille, Brush b) => new(t.ToUpperInvariant(), System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Ui.Police(police), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), taille, b, VisualTreeHelper.GetDpi(this).PixelsPerDip);
    }
}

/// <summary>Où se trouve chaque lieu autour de la planète.</summary>
public static class Lieux
{
    public const double Orbite = 1.16;
    /// <summary>Abscisse où commence le contenu des pages à arc, pour ne jamais recouvrir les sections.</summary>
    public static double Colonne(double h) => .115 * h + 50 + .0992 * h + 212;
    static (double, double, double) Gauche(Size s) { double r = .62 * s.Height; return (.115 * s.Height + 50 - r, .585 * s.Height, r); }
    static (double, double, double) Horizon(Size s) => (s.Width * .54, s.Height * .715 + s.Width * .78, s.Width * .78);
    static (double, double, double) Coin(Size s) => (s.Width * .79, s.Height * 1.0, s.Height * .54);
    static (double, double, double) Centre(Size s) => (s.Width * .5, s.Height * .5, s.Height * .30);

    public static readonly Pose Eclipse = new(Centre, 100, -.985, .3, Palette.Azur with { Villes = new(1, .80, .48, 1.6) }, .0), Aube = new(Centre, 62, -.62, .3, Palette.Azur with { Villes = new(1, .80, .48, 2.2) }, 1.25);
    public static Pose Accueil(Palette p, bool pilote, bool nuit) => new(Coin, nuit ? 160 : 128, !pilote ? -.93 : nuit ? -.45 : .20, .35, p, !pilote ? .55 : 1);
    public static readonly Dictionary<string, Pose> Pages = new()
    {
        ["systemes"] = new(Gauche, 34, .16, -.05, Palette.Soufre, .7, .4), ["jeux"] = new(Horizon, 74, -.10, .2, Palette.Cramoisi, 1.1, .4), ["optimisations"] = new(Gauche, -14, .05, .15, Palette.Soufre, .62, .4), ["applications"] = new(Gauche, -34, .12, .5, Palette.Ambre, .72, .4), ["internet"] = new(Gauche, -22, .02, -.2, Palette.Azur, .95, .4),
        ["fichiers"] = new(Gauche, 10, -.12, .7, Palette.Soufre, .68, .4), ["sante"] = new(Gauche, -44, -.08, .1, Palette.Ambre, .8, .4), ["gains"] = new(Gauche, -6, .22, -.35, Palette.Glace, .62, .4), ["reglages"] = new(Gauche, 16, -.16, .9, Palette.Glace, .66, .4),
    };
}
