using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace Survolt.App;

/// <summary>Levier qui obéit aussi au clavier et aux lecteurs d'écran. Le changement peut être refusé.</summary>
public sealed class LevierBouton(Func<bool, bool> change) : ToggleButton
{
    protected override void OnToggle() { bool want = IsChecked != true; if (change(want)) IsChecked = want; }
}

/// <summary>Dalle aux deux coins tranchés. « Part » la découvre depuis la gauche.</summary>
public sealed class Dalle : FrameworkElement
{
    static DependencyProperty R(string n, Type t, object? d) => DependencyProperty.Register(n, t, typeof(Dalle), new FrameworkPropertyMetadata(d, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty FondProperty = R("Fond", typeof(Brush), null), ContourProperty = R("Contour", typeof(Brush), null), PartProperty = R("Part", typeof(double), 1.0), CoinProperty = R("Coin", typeof(double), 10.0);
    public Brush? Fond { get => (Brush?)GetValue(FondProperty); set => SetValue(FondProperty, value); }
    public Brush? Contour { get => (Brush?)GetValue(ContourProperty); set => SetValue(ContourProperty, value); }
    public double Part { get => (double)GetValue(PartProperty); set => SetValue(PartProperty, value); }
    public double Coin { get => (double)GetValue(CoinProperty); set => SetValue(CoinProperty, value); }

    public static StreamGeometry Forme(double x, double y, double w, double h, double c)
    {
        var g = new StreamGeometry(); using (var k = g.Open()) { k.BeginFigure(new(x + c, y), true, true); k.LineTo(new(x + w, y), true, false); k.LineTo(new(x + w, y + h - c), true, false); k.LineTo(new(x + w - c, y + h), true, false); k.LineTo(new(x, y + h), true, false); k.LineTo(new(x, y + c), true, false); }
        g.Freeze(); return g;
    }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 2 || h < 2 || Part <= 0) return; double c = Math.Min(Coin, h / 2);
        if (Part < 1) { double x = Part * (w + h * .5); var clip = new StreamGeometry(); using (var k = clip.Open()) { k.BeginFigure(new(0, 0), true, true); k.LineTo(new(x, 0), false, false); k.LineTo(new(x - h * .5, h), false, false); k.LineTo(new(0, h), false, false); } d.PushClip(clip); }
        if (Fond != null) d.DrawGeometry(Fond, null, Forme(0, 0, w, h, c));
        if (Contour != null) d.DrawGeometry(null, new Pen(Contour, 1), Forme(.5, .5, w - 1, h - 1, c));
        if (Part < 1) d.Pop();
    }
}

/// <summary>Grand mot en Survolt Bloc. Il s'assemble par tranches qui arrivent de côtés opposés.</summary>
public sealed class Titre : FrameworkElement
{
    readonly VisualCollection _v; readonly List<(DrawingVisual v, TranslateTransform t)> _tr = []; string _txt = ""; readonly double _taille; readonly Brush _b; double _echelle = 1, _lw, _lh; Geometry? _g; readonly int _n; readonly bool _auto; bool _attente;
    public Titre(string txt, double taille, Brush? b = null, bool lueur = true, int tranches = 3, bool auto = true)
    {
        _v = new(this); _taille = taille; _b = b ?? Ui.B("Glace"); _n = tranches; _auto = auto; IsHitTestVisible = false; ClipToBounds = false;
        if (lueur) Effect = new DropShadowEffect { BlurRadius = 34, ShadowDepth = 0, Color = Color.FromRgb(0xBF, 0xDD, 0xFF), Opacity = .38, RenderingBias = RenderingBias.Performance };
        Texte = txt;
    }
    public string Texte
    {
        get => _txt;
        set { value = value.ToUpper(CultureInfo.CurrentCulture); if (value == _txt) return; _txt = value; AutomationProperties.SetName(this, value); Batir(); InvalidateMeasure(); if (_auto) Assembler(); }
    }
    protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new Pair(this);
    sealed class Pair(Titre t) : System.Windows.Automation.Peers.FrameworkElementAutomationPeer(t) { protected override System.Windows.Automation.Peers.AutomationControlType GetAutomationControlTypeCore() => System.Windows.Automation.Peers.AutomationControlType.Text; protected override string GetNameCore() => t._txt; }

    void Batir()
    {
        var f = new FormattedText(_txt, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Ui.Police("Bloc"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), _taille, _b, 1.25);
        // La boîte colle aux capitales : pas de vide invisible au-dessus du mot
        double haut = f.Baseline - _taille * .7; _g = f.BuildGeometry(new(-_taille * .035, -haut)); _lw = f.WidthIncludingTrailingWhitespace - _taille * .07; _lh = _taille * .7;
        _v.Clear(); _tr.Clear();
        for (int i = 0; i < _n; i++)
        {
            double y0 = i == 0 ? -_taille : _lh * i / _n, y1 = i == _n - 1 ? _lh + _taille : (_lh * (i + 1) / _n) + .8; var t = new TranslateTransform(); var v = new DrawingVisual { Transform = t };
            using (var d = v.RenderOpen()) { d.PushClip(new RectangleGeometry(new(-_lw, y0, _lw * 3, y1 - y0))); d.DrawGeometry(_b, null, _g); }
            _v.Add(v); _tr.Add((v, t));
        }
    }
    /// <summary>Rejoue l'assemblage du mot.</summary>
    public void Assembler(double delai = 0)
    {
        if (Scene.Immobile) return; if (!IsLoaded) { if (!_attente) { _attente = true; Loaded += Une; } return; }
        for (int i = 0; i < _tr.Count; i++)
        {
            var (v, t) = _tr[i]; double de = (i % 2 == 0 ? -1 : 1) * Math.Min(260, _lw * .55); var dt = TimeSpan.FromMilliseconds(delai + i * 55);
            t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(de, 0, TimeSpan.FromMilliseconds(620)) { BeginTime = dt, EasingFunction = new ExponentialEase { Exponent = 6.5, EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop }); if (delai > 0) t.X = 0;
            v.Opacity = 1; BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { BeginTime = TimeSpan.FromMilliseconds(delai), FillBehavior = FillBehavior.Stop });
        }
    }
    /// <summary>L'inverse : les tranches repartent chacune de leur côté.</summary>
    public void Defaire(double ms = 380)
    {
        for (int i = 0; i < _tr.Count; i++) _tr[i].t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation((i % 2 == 0 ? 1 : -1) * Math.Min(520, _lw * .8), TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(i * 30), EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
    }
    void Une(object s, RoutedEventArgs e) { _attente = false; Loaded -= Une; Assembler(); }

    protected override int VisualChildrenCount => _v.Count; protected override Visual GetVisualChild(int i) => _v[i];
    protected override Size MeasureOverride(Size a) { _echelle = a.Width < _lw && a.Width > 40 ? a.Width / _lw : 1; return new(Math.Max(0, _lw * _echelle), Math.Max(0, _lh * _echelle)); }
    protected override Size ArrangeOverride(Size f) { foreach (var (v, t) in _tr) if (_echelle < 1) { var g = new TransformGroup(); g.Children.Add(t); g.Children.Add(new ScaleTransform(_echelle, _echelle)); v.Transform = g; } else v.Transform = t; return f; }
}

/// <summary>Filet horizontal qui se tire depuis la gauche.</summary>
public sealed class Filet : FrameworkElement
{
    public Filet(string couleur = "Filet") { _b = Ui.B(couleur); Height = 1; SnapsToDevicePixels = true; RenderTransform = new ScaleTransform(1, 1); Loaded += (_, _) => Tirer(); }
    readonly Brush _b;
    void Tirer() { if (!Scene.Immobile) ((ScaleTransform)RenderTransform).BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(700)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop }); }
    protected override void OnRender(DrawingContext d) => d.DrawRectangle(_b, null, new(0, 0, ActualWidth, 1));
}

/// <summary>Boîte fine dont la légende coupe le bord supérieur.</summary>
public sealed class Boite : Decorator
{
    readonly FormattedText _t; readonly Pen _p;
    public Boite(string legende, UIElement contenu, double taille = 9.5) { Child = contenu; _p = new(Ui.B("FiletVif"), 1); _t = new(legende.ToUpper(CultureInfo.CurrentCulture), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Ui.Police("Trait"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), taille, Ui.B("Brume"), 1.25); }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight, l = _t.Width + 12, x = (w - l) / 2; if (w < l + 8) { x = 4; l = w - 8; }
        d.DrawRectangle(Brushes.Transparent, null, new(0, 0, w, h)); var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new(x, .5), false, false); c.LineTo(new(.5, .5), true, false); c.LineTo(new(.5, h - .5), true, false); c.LineTo(new(w - .5, h - .5), true, false); c.LineTo(new(w - .5, .5), true, false); c.LineTo(new(x + l, .5), true, false); }
        d.DrawGeometry(null, _p, g); d.DrawText(_t, new(x + 6, -_t.Height / 2));
    }
}

/// <summary>Mesure sur un fil : trait plein, puis nœud carré à la valeur.</summary>
public sealed class Jauge : FrameworkElement
{
    static readonly DependencyProperty VuProperty = DependencyProperty.Register("Vu", typeof(double), typeof(Jauge), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    readonly Brush? _c; readonly bool _encre; double _v = -1; bool _nd;
    public Jauge(Brush? couleur = null, bool encre = false, bool noeud = true) { _c = couleur; _encre = encre; _nd = noeud; Height = 9; }
    public double Value { get => Math.Max(0, _v); set { value = double.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0; if (Math.Abs(value - _v) < .001) return; _v = value; if (Scene.Immobile) { BeginAnimation(VuProperty, null); SetValue(VuProperty, value); } else BeginAnimation(VuProperty, new DoubleAnimation(value, TimeSpan.FromMilliseconds(650)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); } }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, y = 4.5, x = Math.Max(1, (w - 7) * (double)GetValue(VuProperty)); if (w < 10) return;
        d.DrawRectangle(Ui.B(_encre ? "EncreFilet" : "Filet"), null, new(0, y - .5, w, 1)); var b = _c ?? Ui.B(_encre ? "Encre" : "Glace"); d.DrawRectangle(b, null, new(0, y - 1, x, 2)); if (_nd) d.DrawRectangle(b, null, new(x, y - 3.5, 7, 7));
    }
}

/// <summary>Force d'un réglage : une à trois barres en escalier, comme les trois barres jaunes de la référence.</summary>
public sealed class Force : FrameworkElement
{
    readonly int _n; public Force(int n) { _n = n; Width = 26; Height = 40; ToolTip = n switch { 1 => "Effet léger", 2 => "Effet sensible", _ => "Effet fort" }; AutomationProperties.SetName(this, (string)ToolTip); }
    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new(0, 0, 26, 40)); double[] y = [0, 9, 20], h = [7, 13, 20];
        for (int i = 0; i < 3; i++) { var r = new Rect(1 + i * 8, y[i], 5, h[i]); if (i < _n) d.DrawRectangle(Scene.Accent, null, r); else d.DrawRectangle(null, new Pen(Ui.B("Filet"), 1), new(r.X + .5, r.Y + .5, 4, r.Height - 1)); }
    }
}

/// <summary>Deux barres sur la même échelle, imprimées à l'encre : avant en gris, maintenant en noir.</summary>
public sealed class AvantApres : FrameworkElement
{
    static readonly DependencyProperty TProperty = DependencyProperty.Register("T", typeof(double), typeof(AvantApres), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender)); readonly double _a, _b;
    readonly string _fond, _forme; public AvantApres(double avant, double apres, bool encre = true) { (_fond, _forme) = encre ? ("Sourd", "Encre") : ("Sourd", "Glace"); _a = avant; _b = apres; Height = 26; Loaded += (_, _) => { if (!Scene.Immobile) BeginAnimation(TProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(900)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } }); }; }
    protected override void OnRender(DrawingContext d)
    {
        double max = Math.Max(Math.Max(_a, _b), 1e-9), w = ActualWidth, t = (double)GetValue(TProperty);
        d.DrawRectangle(Ui.B(_fond), null, new(0, 1, Math.Max(3, w * _a / max * t), 9)); d.DrawRectangle(Ui.B(_forme), null, new(0, 14, Math.Max(3, w * _b / max * t), 11));
    }
}

/// <summary>Courbe fine des deux dernières minutes.</summary>
public sealed class Trace : FrameworkElement
{
    double[] _v = []; public Trace() => IsHitTestVisible = false; public void Set(IEnumerable<double> v) { _v = v.ToArray(); InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 4 || h < 4) return; d.DrawRectangle(Ui.B("Filet"), null, new(0, h - 1, w, 1)); if (_v.Length < 2) return;
        double max = Math.Max(1, _v.Max() * 1.12), pas = w / (Core.SystemMonitor.HistoryLength - 1); Point P(int i) => new(w - (_v.Length - 1 - i) * pas - 4, h - 3 - Math.Clamp(_v[i] / max, 0, 1) * (h - 8));
        var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(P(0), false, false); for (int i = 1; i < _v.Length; i++) c.LineTo(P(i), true, true); } g.Freeze(); d.DrawGeometry(null, new Pen(Ui.B("Glace"), 1.5), g); var f = P(_v.Length - 1); d.DrawRectangle(Scene.Accent, null, new(f.X - 3.5, f.Y - 3.5, 7, 7));
    }
}

/// <summary>
/// Les sections d'une page, posées sur l'orbite de la planète. Elles entrent en roulant dans le sens du déplacement
/// et l'étoile glisse d'un nœud à l'autre.
/// </summary>
public sealed class ArcMenu : Panel
{
    static readonly DependencyProperty RoulisProperty = DependencyProperty.Register("Roulis", typeof(double), typeof(ArcMenu), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));
    static readonly DependencyProperty RangProperty = DependencyProperty.Register("Rang", typeof(double), typeof(ArcMenu), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    readonly List<(RadioButton b, Border badge, TextBlock n)> _l = []; int _sel; readonly string _groupe = Guid.NewGuid().ToString("N");
    public ArcMenu(string[] sections, Action<int> ouvrir)
    {
        int i = 0;
        foreach (var nom in sections)
        {
            int k = i++; var n = new TextBlock { FontFamily = Ui.Police("Trait"), FontSize = 11, Foreground = Ui.B("Encre"), VerticalAlignment = VerticalAlignment.Center }; var badge = new Border { Background = Scene.Accent, Padding = new(6, 2, 6, 3), Margin = new(11, 2, 0, 0), Child = n, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            var b = new RadioButton { Style = (Style)Application.Current.Resources["Noeud"], GroupName = _groupe, IsChecked = k == 0, Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { new TextBlock { Text = nom, VerticalAlignment = VerticalAlignment.Center }, badge } } }; AutomationProperties.SetName(b, nom);
            b.Checked += (_, _) => { _sel = k; Glisser(k); ouvrir(k); }; _l.Add((b, badge, n)); Children.Add(b);
        }
        SizeChanged += (_, _) => InvalidateArrange();
    }
    public int Choix { get => _sel; set { if (value >= 0 && value < _l.Count) { if (_l[value].b.IsChecked == true) return; _l[value].b.IsChecked = true; } } }
    public void Badge(int i, int n) { _l[i].n.Text = $"{n}"; _l[i].badge.Visibility = n > 0 ? Visibility.Visible : Visibility.Collapsed; }
    void Glisser(int k) { if (Scene.Immobile) { BeginAnimation(RangProperty, null); SetValue(RangProperty, (double)k); } else BeginAnimation(RangProperty, new DoubleAnimation(k, TimeSpan.FromMilliseconds(480)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseInOut } }); }
    public void Entrer(int sens)
    {
        if (Scene.Immobile) return; BeginAnimation(RoulisProperty, new DoubleAnimation(sens * 58, 0, TimeSpan.FromMilliseconds(1000)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } });
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(420)) { BeginTime = TimeSpan.FromMilliseconds(160), FillBehavior = FillBehavior.Stop }); Opacity = 1;
    }

    Point Place(double i)
    {
        var sc = App.Fenetre.Scene; var (cx, cy, r) = sc.Cible; double pas = Math.Min(11, 46.0 / Math.Max(3, _l.Count - 1)), a = (((_l.Count - 1) / 2.0 - i) * pas + (double)GetValue(RoulisProperty) * (1 + i * .12)) * Math.PI / 180;
        var p = new Point(cx + r * Lieux.Orbite * Math.Cos(a), cy - r * Lieux.Orbite * Math.Sin(a)); return IsAncestorOf(this) && PresentationSource.FromVisual(this) != null ? sc.TranslatePoint(p, this) : p;
    }
    protected override Size MeasureOverride(Size a) { foreach (UIElement e in Children) e.Measure(new(340, 80)); return new(double.IsFinite(a.Width) ? a.Width : 400, double.IsFinite(a.Height) ? a.Height : 400); }
    protected override Size ArrangeOverride(Size f) { for (int i = 0; i < _l.Count; i++) { var p = Place(i); var b = _l[i].b; b.Arrange(new(p.X - 8, p.Y - b.DesiredSize.Height / 2, b.DesiredSize.Width, b.DesiredSize.Height)); } return f; }
    protected override void OnRender(DrawingContext d)
    {
        if (_l.Count > 0)
        {
            var (_, _, r) = App.Fenetre.Scene.Cible; r *= Lieux.Orbite; var fil = new Pen(new SolidColorBrush(Color.FromRgb(0xE8, 0xF0, 0xF7)) { Opacity = .26 }, 1); var g = new StreamGeometry(); double m = (_l.Count - 1) / 2.0, ext = 40 / Math.Min(11, 46.0 / Math.Max(3, _l.Count - 1));
            using (var c = g.Open()) { c.BeginFigure(Place(m - ext), false, false); c.ArcTo(Place(m + ext), new(r, r), 0, false, SweepDirection.Clockwise, true, false); } d.DrawGeometry(null, fil, g);
        }
        var pen = new Pen(Ui.B("Glace"), 1.2); for (int i = 0; i < _l.Count; i++) { var p = Place(i); d.DrawRectangle(Ui.B("Vide"), pen, new(p.X - 3.5, p.Y - 3.5, 7, 7)); }
        var q = Place((double)GetValue(RangProperty)); d.DrawEllipse(Ui.B("Vide"), null, q, 11, 11); d.DrawGeometry(Scene.Accent, null, Etoile(q, 12));
    }
    /// <summary>L'étoile à quatre branches.</summary>
    public static StreamGeometry Etoile(Point c, double r, double creux = .16)
    {
        var g = new StreamGeometry(); using (var k = g.Open()) { for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4, l = i % 2 == 0 ? r : r * creux * 1.4; var p = new Point(c.X + l * Math.Sin(a), c.Y - l * Math.Cos(a)); if (i == 0) k.BeginFigure(p, true, true); else k.LineTo(p, false, false); } }
        g.Freeze(); return g;
    }
}

/// <summary>La marque : deux dalles tranchées qui forment un S et un éclair. Sert au logo, à l'icône et près de l'horloge.</summary>
public static class Marque
{
    static readonly Geometry Haut = Geometry.Parse("M 26,8 L 92,8 L 92,24 L 58,46.5 L 8,46.5 L 8,26 Z"), Bas = Geometry.Parse("M 74,92 L 8,92 L 8,76 L 42,53.5 L 92,53.5 L 92,74 Z");
    public static DrawingImage Logo(bool on = true) { var g = new DrawingGroup(); using (var d = g.Open()) { d.DrawRectangle(Brushes.Transparent, null, new(0, 0, 100, 100)); Signe(d, on); } g.Freeze(); return new(g); }
    static void Signe(DrawingContext d, bool on) { d.DrawGeometry(Ui.B("Glace"), null, Haut); d.DrawGeometry(on ? new SolidColorBrush(Palette.Azur.Accent) : Ui.B("Sourd"), null, Bas); }
    static void Draw(DrawingContext d, double s, bool on)
    {
        // Sur fond sombre pour rester lisible dans une barre des tâches claire comme foncée
        d.PushTransform(new ScaleTransform(s / 100, s / 100)); d.DrawGeometry(Ui.B("Vide"), null, Dalle.Forme(0, 0, 100, 100, 16)); d.PushTransform(new ScaleTransform(.74, .74, 50, 50)); Signe(d, on); d.Pop(); d.Pop();
    }
    public static System.Windows.Media.Imaging.RenderTargetBitmap Bitmap(int px, bool on = true)
    {
        var v = new DrawingVisual(); using (var d = v.RenderOpen()) Draw(d, px, on); var b = new System.Windows.Media.Imaging.RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
    }
    public static byte[] Ico(bool on = true)
    {
        int[] sizes = [16, 20, 24, 32, 48, 64, 128, 256]; var pngs = sizes.Select(s => { var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(Bitmap(s, on))); var m = new MemoryStream(); e.Save(m); return m.ToArray(); }).ToArray();
        var o = new MemoryStream(); var w = new BinaryWriter(o); w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int off = 6 + 16 * sizes.Length;
        for (int i = 0; i < sizes.Length; i++) { byte z = (byte)(sizes[i] == 256 ? 0 : sizes[i]); w.Write(z); w.Write(z); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(pngs[i].Length); w.Write(off); off += pngs[i].Length; }
        foreach (var p in pngs) w.Write(p); return o.ToArray();
    }
}
