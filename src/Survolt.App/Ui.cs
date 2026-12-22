using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Survolt.App;

/// <summary>Petites briques pour écrire les écrans sans répétition.</summary>
public static class Ui
{
    /// <summary>Pinceau nommé. « Accent » est le seul qui change de couleur en direct.</summary>
    public static Brush B(string k) => k == "Accent" ? Scene.Accent : (Brush)Application.Current.Resources[k];
    public static FontFamily Police(string k) => (FontFamily)Application.Current.Resources[k == "Trait" ? "TraitF" : k];
    static Style St(string k) => (Style)Application.Current.Resources[k];

    public static TextBlock T(string text, string style = "Corps", string? color = null, double? size = null)
    {
        var t = new TextBlock { Text = style is "Legende" or "Mesure" or "Chiffre" ? text.ToUpper(System.Globalization.CultureInfo.CurrentCulture) : text, Style = St(style) };
        if (color != null) t.Foreground = B(color);
        if (size is { } s) t.FontSize = s;
        return t;
    }
    /// <summary>Texte coupé par « … » plutôt que replié.</summary>
    public static TextBlock UneLigne(TextBlock t) { t.TextTrimming = TextTrimming.CharacterEllipsis; t.TextWrapping = TextWrapping.NoWrap; return t; }
    public static TextBlock Ico(string glyph, double size = 16, string color = "Brume") => new() { Text = glyph, Style = St("Icone"), FontSize = size, Foreground = B(color) };

    public static Button Btn(string text, Action a, string style = "Secondaire", string? icon = null)
    {
        var b = new Button { Style = St(style) }; if (style is "Secondaire" or "Primaire" or "PrimaireEncre" or "SecondaireEncre") b.VerticalAlignment = VerticalAlignment.Center;
        if (icon == null) b.Content = text;
        else
        {
            var i = new TextBlock { Text = icon, FontFamily = (FontFamily)Application.Current.Resources["Icones"], FontWeight = FontWeights.Normal, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 9, 0) };
            b.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { i, new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center } } };
        }
        AutomationProperties.SetName(b, text);
        b.Click += (_, _) => a(); return b;
    }
    public static Button IcoBtn(string glyph, string tip, Action a)
    {
        var b = new Button { Style = St("BoutonIcone"), Content = glyph, ToolTip = tip }; AutomationProperties.SetName(b, tip); b.Click += (_, _) => a(); return b;
    }
    /// <summary>Levier. Le retour de l'action dit si le changement a été accepté.</summary>
    public static ToggleButton Levier(bool on, string name, Func<bool, bool> change, string style = "Levier")
    {
        var t = new LevierBouton(change) { Style = St(style), IsChecked = on }; AutomationProperties.SetName(t, name); return t;
    }
    public static RadioButton Radio(string text, string group, string style, bool on, Action a)
    {
        var r = new RadioButton { Content = text, GroupName = group, Style = St(style), IsChecked = on }; AutomationProperties.SetName(r, text); r.Checked += (_, _) => a(); return r;
    }
    public static FrameworkElement Segments(string group, int sel, params (string, Action)[] items)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < items.Length; i++) p.Children.Add(Radio(items[i].Item1, group, "Segment", i == sel, items[i].Item2));
        return p;
    }

    public static StackPanel V(double gap, params UIElement?[] c) => Stack(Orientation.Vertical, gap, c);
    public static StackPanel H(double gap, params UIElement?[] c) => Stack(Orientation.Horizontal, gap, c);
    static StackPanel Stack(Orientation o, double gap, UIElement?[] c)
    {
        var p = new StackPanel { Orientation = o }; bool first = true;
        foreach (var e in c)
        {
            if (e == null) continue;
            if (!first && e is FrameworkElement f) { var m = f.Margin; f.Margin = o == Orientation.Vertical ? new(m.Left, m.Top + gap, m.Right, m.Bottom) : new(m.Left + gap, m.Top, m.Right, m.Bottom); }
            p.Children.Add(e); first = false;
        }
        return p;
    }

    static GridLength Len(string s) => s == "auto" ? GridLength.Auto : s.EndsWith('*') ? new(s.Length == 1 ? 1 : double.Parse(s[..^1], System.Globalization.CultureInfo.InvariantCulture), GridUnitType.Star) : new(double.Parse(s, System.Globalization.CultureInfo.InvariantCulture));
    /// <summary>Colonnes « * auto 300 » séparées par un espace, avec un écart régulier.</summary>
    public static Grid Cols(string spec, double gap, params UIElement?[] c)
    {
        var g = new Grid(); int i = 0;
        foreach (var s in spec.Split(' '))
        {
            if (i > 0) g.ColumnDefinitions.Add(new() { Width = new(gap) });
            g.ColumnDefinitions.Add(new() { Width = Len(s) });
            if (i < c.Length && c[i] is { } e) { Grid.SetColumn(e, i * 2); g.Children.Add(e); }
            i++;
        }
        return g;
    }
    public static Grid Rows(string spec, double gap, params UIElement?[] c)
    {
        var g = new Grid(); int i = 0;
        foreach (var s in spec.Split(' '))
        {
            if (i > 0) g.RowDefinitions.Add(new() { Height = new(gap) });
            g.RowDefinitions.Add(new() { Height = Len(s) });
            if (i < c.Length && c[i] is { } e) { Grid.SetRow(e, i * 2); g.Children.Add(e); }
            i++;
        }
        return g;
    }

    /// <summary>Bloc sans cadre : une légende, un filet, le contenu.</summary>
    public static StackPanel Bloc(string titre, UIElement contenu, UIElement? action = null)
    {
        var t = T(titre, "Legende"); t.VerticalAlignment = VerticalAlignment.Center; return V(0, Cols("* auto", 10, t, action).Mt(0, 0, 0, 9), new Filet().Mt(0, 0, 0, 12), contenu);
    }
    /// <summary>Ligne de liste : un filet dessous, une lueur au survol.</summary>
    public static Border Rangee(UIElement contenu, double haut = 14, bool vivante = true)
    {
        var b = new Border { BorderBrush = B("Filet"), BorderThickness = new(0, 0, 0, 1), Padding = new(4, haut, 14, haut + 1), Background = Brushes.Transparent, Child = contenu };
        if (vivante) { b.MouseEnter += (_, _) => b.Background = B("Survol"); b.MouseLeave += (_, _) => b.Background = Brushes.Transparent; }
        return b;
    }
    /// <summary>Le triangle de la référence : il montre l'endroit où regarder.</summary>
    public static System.Windows.Shapes.Path Triangle(double t = 11, string couleur = "Accent") => new() { Data = Geometry.Parse("M 0,0 L 10,0 L 5,8 Z"), Fill = B(couleur), Width = t, Height = t * .8, Stretch = Stretch.Fill, VerticalAlignment = VerticalAlignment.Center };

    /// <summary>Entrée en scène, à son rang. Rejouée à chaque visite de la page.</summary>
    public static E Rg<E>(this E e, int rang, double dx = 30) where E : FrameworkElement
    {
        e.Loaded += (_, _) =>
        {
            if (Scene.Immobile) return; double d = 90 + Math.Min(rang, 14) * 38; var g = new TranslateTransform(); e.RenderTransform = g;
            var o = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop }; var x = new System.Windows.Media.Animation.DoubleAnimationUsingKeyFrames { FillBehavior = System.Windows.Media.Animation.FillBehavior.Stop };
            System.Windows.Media.Animation.KeyTime K(double ms) => TimeSpan.FromMilliseconds(ms); var dx0 = dx; var ks = new System.Windows.Media.Animation.KeySpline(.16, 1, .3, 1);
            o.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(0, K(0))); o.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(0, K(d))); o.KeyFrames.Add(new System.Windows.Media.Animation.LinearDoubleKeyFrame(1, K(d + 260)));
            x.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(dx0, K(0))); x.KeyFrames.Add(new System.Windows.Media.Animation.DiscreteDoubleKeyFrame(dx0, K(d))); x.KeyFrames.Add(new System.Windows.Media.Animation.SplineDoubleKeyFrame(0, K(d + 620), ks));
            e.BeginAnimation(UIElement.OpacityProperty, o); g.BeginAnimation(TranslateTransform.XProperty, x);
        };
        return e;
    }
    public static ScrollViewer Scroll(UIElement c) => new() { Content = c, Background = Brushes.Transparent, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, PanningMode = PanningMode.VerticalOnly };
    public static FrameworkElement Sep() => new Border { Height = 1, Background = B("Filet") };
    public static T Mt<T>(this T e, double l = 0, double t = 0, double r = 0, double b = 0) where T : FrameworkElement { e.Margin = new(l, t, r, b); return e; }
    public static T Al<T>(this T e, HorizontalAlignment? h = null, VerticalAlignment? v = null) where T : FrameworkElement { if (h is { } x) e.HorizontalAlignment = x; if (v is { } y) e.VerticalAlignment = y; return e; }
    public static T Tip<T>(this T e, string tip) where T : FrameworkElement { e.ToolTip = tip; return e; }
    public static T W<T>(this T e, double w) where T : FrameworkElement { e.Width = w; return e; }
    /// <summary>Écran vide : une invitation à agir, posée dans le vide comme la phrase de la référence.</summary>
    public static FrameworkElement Vide(string titre, string texte, UIElement? action = null, bool encre = false) =>
        V(10, T(titre, "Phrase", encre ? "Encre" : null, 27), T(texte, "Corps", encre ? "EncreDouce" : "Brume"), action == null ? null : ((FrameworkElement)action).Al(HorizontalAlignment.Left).Mt(0, 12)).Mt(0, 26).Al(HorizontalAlignment.Left).Max(560);
    public static X Max<X>(this X e, double w) where X : FrameworkElement { e.MaxWidth = w; return e; }

    /// <summary>Image réduite dès le chargement, pour ne pas garder des affiches 4K en mémoire.</summary>
    public static BitmapImage? Img(string? path, int width)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = width; b.UriSource = new(path); b.EndInit(); b.Freeze(); return b; } catch { return null; }
    }

    static readonly Dictionary<(string, int), WeakReference<BitmapImage>> Vues = [];
    /// <summary>Charge une image sans bloquer l'interface, puis la fait apparaître.</summary>
    public static void Charger(string? path, int width, Action<BitmapImage> pret)
    {
        if (string.IsNullOrEmpty(path)) return; var cle = (path, width); if (Vues.TryGetValue(cle, out var r) && r.TryGetTarget(out var vue)) { pret(vue); return; }
        Task.Run(() => Img(path, width)).ContinueWith(t => Application.Current?.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => { if (t.Result is { } i) { Vues[cle] = new(i); pret(i); } }));
    }
    public static void Apparaitre(UIElement e, double ms = 260) { if (!Scene.Immobile) e.BeginAnimation(UIElement.OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms))); }

    static readonly Dictionary<string, ImageSource?> Icons = new(StringComparer.OrdinalIgnoreCase); static readonly System.Collections.Concurrent.BlockingCollection<(string p, Action<ImageSource?> f)> Demandes = []; static Thread? _icones;
    /// <summary>Icône d'un programme. Windows peut mettre longtemps à la donner : un fil à part s'en charge.</summary>
    public static FrameworkElement Icone(string path, double cote = 24, string secours = "\uECAA")
    {
        var g = new Grid { Width = cote, Height = cote, VerticalAlignment = VerticalAlignment.Center }; void Mettre(ImageSource? s, bool anime) { g.Children.Clear(); if (s == null) { g.Children.Add(Ico(secours, cote * .75, "Sourd")); return; } var i = new Image { Source = s }; g.Children.Add(i); if (anime) Apparaitre(i); }
        if (path.Length == 0) { Mettre(null, false); return g; } if (Icons.TryGetValue(path, out var c)) { Mettre(c, false); return g; }
        if (_icones == null) { _icones = new Thread(() => { foreach (var (p, f) in Demandes.GetConsumingEnumerable()) f(Lire(p)); }) { IsBackground = true, Name = "Icônes" }; _icones.SetApartmentState(ApartmentState.STA); _icones.Start(); }
        Demandes.Add((path, s => Application.Current?.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () => { Icons[path] = s; Mettre(s, true); }))); return g;
    }
    static ImageSource? Lire(string path)
    {
        try
        {
            var info = new SHFILEINFO(); if (SHGetFileInfoW(path, 0, ref info, System.Runtime.InteropServices.Marshal.SizeOf<SHFILEINFO>(), 0x100) == IntPtr.Zero || info.hIcon == IntPtr.Zero) return null;
            var src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); src.Freeze(); DestroyIcon(info.hIcon); return src;
        }
        catch { return null; }
    }
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    struct SHFILEINFO { public IntPtr hIcon; public int iIcon; public uint attr; [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
    [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr SHGetFileInfoW(string p, uint a, ref SHFILEINFO i, int cb, uint f);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
}
