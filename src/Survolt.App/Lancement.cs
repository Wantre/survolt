using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using static Survolt.App.Ui;

namespace Survolt.App;

/// <summary>
/// Générique de lancement. Une étoile s'allume, un filet s'ouvre en deux, le nom s'assemble entre les deux bords,
/// les anneaux se tracent et le soleil passe derrière la planète. Le moteur se charge pendant ce temps.
/// Un clic ou une touche passe directement à la suite.
/// </summary>
public sealed class Lancement : Canvas
{
    const double Haut = 74; // demi-ouverture du filet
    readonly Scene _s; readonly System.Windows.Shapes.Path _etoile; readonly Rectangle _a, _b; readonly List<Ellipse> _anneaux = []; readonly Titre _nom = new("SURVOLT", 138, null, true, 4, false) { Opacity = 0 };
    readonly StackPanel _infos = new() { Orientation = Orientation.Horizontal, Opacity = 0 }; readonly TaskCompletionSource _passer = new(); readonly TextBlock _attente = T("Lecture de ton PC", "Legende");
    readonly TranslateTransform _ta = new(), _tb = new(), _te = new(); readonly RotateTransform _re = new(); readonly ScaleTransform _se = new(0, 0), _sa = new(0, 1), _sb = new(0, 1);

    public Lancement(Scene s)
    {
        _s = s; Background = Brushes.Transparent; Focusable = true; FocusVisualStyle = null; ClipToBounds = true;
        TransformGroup G(params Transform[] t) { var g = new TransformGroup(); foreach (var x in t) g.Children.Add(x); return g; }
        _etoile = new System.Windows.Shapes.Path { Data = ArcMenu.Etoile(new(0, 0), 46, .1), Fill = B("Glace"), RenderTransform = G(_se, _te, _re), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 40, ShadowDepth = 0, Color = Color.FromRgb(0x9A, 0xD4, 0xFF), Opacity = .9 } };
        _a = new Rectangle { Height = 1, Fill = B("Glace"), RenderTransformOrigin = new(.5, .5), RenderTransform = G(_sa, _ta) }; _b = new Rectangle { Height = 1, Fill = B("Glace"), RenderTransformOrigin = new(.5, .5), RenderTransform = G(_sb, _tb) };
        _attente.Opacity = 0;
        for (int i = 0; i < 3; i++) { var e = new Ellipse { Stroke = B("Glace"), StrokeThickness = i == 1 ? 1.6 : 1, Opacity = 0, RenderTransformOrigin = new(.5, .5), RenderTransform = new RotateTransform(-90 + i * 70) }; _anneaux.Add(e); Children.Add(e); }
        Children.Add(_a); Children.Add(_b); Children.Add(_nom); Children.Add(_infos); Children.Add(_etoile); Children.Add(_attente);
        MouseDown += (_, _) => _passer.TrySetResult(); KeyDown += (_, e) => { _passer.TrySetResult(); e.Handled = true; }; SizeChanged += (_, _) => Placer();
    }

    void Placer()
    {
        double w = ActualWidth, h = ActualHeight; if (w < 10) return; double cx = w / 2, cy = h / 2, r = h * .30;
        SetLeft(_etoile, cx); SetTop(_etoile, cy); foreach (var l in new[] { _a, _b }) { l.Width = w; SetTop(l, cy); }
        _nom.Measure(new(w, h)); SetLeft(_nom, cx - _nom.DesiredSize.Width / 2); SetTop(_nom, cy - _nom.DesiredSize.Height / 2);
        double[] k = [1.0, 1.16, 1.42]; for (int i = 0; i < 3; i++) { double d = 2 * r * k[i]; var e = _anneaux[i]; e.Width = e.Height = d; SetLeft(e, cx - d / 2); SetTop(e, cy - d / 2); double tour = Math.PI * d / e.StrokeThickness; e.StrokeDashArray = [tour, tour]; e.StrokeDashOffset = tour; }
        _infos.Measure(new(w, 60)); SetLeft(_infos, cx - _infos.DesiredSize.Width / 2); SetTop(_infos, cy + Haut + 14); _attente.Measure(new(w, 40)); SetLeft(_attente, cx - _attente.DesiredSize.Width / 2); SetTop(_attente, h - 64);
    }

    static readonly IEasingFunction Doux = new QuinticEase { EasingMode = EasingMode.EaseOut }, Fluide = new CubicEase { EasingMode = EasingMode.EaseInOut };
    static void An(IAnimatable o, DependencyProperty p, double a, double ms, double delai = 0, IEasingFunction? e = null, double? de = null)
    {
        var d = new DoubleAnimation(a, TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(delai), EasingFunction = e ?? Doux }; if (de != null) d.From = de; o.BeginAnimation(p, d);
    }
    Task Pause(double ms) => Task.WhenAny(Task.Delay((int)ms), _passer.Task);

    /// <summary>Joue le générique. Rend la main quand la fenêtre peut entrer.</summary>
    public async Task Jouer(Task moteur, Func<Task<string[]>> materiel)
    {
        Placer(); Focus(); _s.Aller(Lieux.Eclipse); _s.UpdateLayout();
        // 1. l'étoile
        An(_se, ScaleTransform.ScaleXProperty, 1, 520); An(_se, ScaleTransform.ScaleYProperty, 1, 520);
        An(_sa, ScaleTransform.ScaleXProperty, 1, 900, 260); An(_sb, ScaleTransform.ScaleXProperty, 1, 900, 260);
        _ = materiel().ContinueWith(t => Dispatcher.BeginInvoke(() => { if (!t.IsFaulted) Materiel(t.Result); }));
        await Pause(720);
        // 2. le filet s'ouvre, le nom s'assemble, l'étoile monte sur l'orbite
        double r = ActualHeight * .30; An(_ta, TranslateTransform.YProperty, -Haut, 760); An(_tb, TranslateTransform.YProperty, Haut, 760);
        An(_te, TranslateTransform.YProperty, -r * 1.16, 900, 0, Fluide); An(_se, ScaleTransform.ScaleXProperty, .5, 900, 0, Fluide); An(_se, ScaleTransform.ScaleYProperty, .5, 900, 0, Fluide);
        _nom.Opacity = 1; _nom.Assembler();
        for (int i = 0; i < 3; i++) { var e = _anneaux[i]; e.Opacity = i == 1 ? .75 : .28; An(e, Shape.StrokeDashOffsetProperty, 0, 1500, i * 110, Fluide, e.StrokeDashArray[0]); }
        await Pause(620);
        // 3. le jour se lève
        _s.Aller(Lieux.Aube, .05, 1.7); An(_infos, OpacityProperty, 1, 400);
        await Pause(1500);
        if (moteur.IsCompleted) return;
        // Le moteur n'a pas fini : l'étoile fait le tour de l'orbite en attendant
        An(_attente, OpacityProperty, 1, 300); _re.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(3)) { RepeatBehavior = RepeatBehavior.Forever }); await moteur;
    }

    void Materiel(string[] l)
    {
        for (int i = 0; i < l.Length; i++) { var t = T(l[i], "Legende"); t.Margin = new(i > 0 ? 44 : 0, 0, 0, 0); _infos.Children.Add(t); }
        Placer();
    }

    /// <summary>Le nom se défait par tranches, le filet du haut s'en va et celui du bas devient le filet des capteurs.</summary>
    public async Task Sortir(double basFilet)
    {
        IsHitTestVisible = false; double cy = ActualHeight / 2; const double ms = 780; _nom.Defaire();
        An(_ta, TranslateTransform.YProperty, -cy, ms, 0, Fluide); An(_tb, TranslateTransform.YProperty, basFilet - cy, ms, 0, Fluide); An(_a, OpacityProperty, 0, ms); An(_b, OpacityProperty, 0, 200, ms - 60);
        An(_infos, OpacityProperty, 0, 180); An(_attente, OpacityProperty, 0, 180); An(_etoile, OpacityProperty, 0, 420); foreach (var e in _anneaux) An(e, OpacityProperty, 0, 420);
        await Task.Delay((int)ms + 60);
    }
}
