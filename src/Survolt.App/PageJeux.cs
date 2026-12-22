using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using static Survolt.App.Ui;

namespace Survolt.App;

/// <summary>Deux tons cramoisis sur l'image du jeu. Elle retrouve ses couleurs quand on s'apprête à jouer.</summary>
sealed class Bichromie : ShaderEffect
{
    static readonly PixelShader Ps = new() { UriSource = new("pack://application:,,,/Survolt;component/Assets/bichromie.ps") };
    static readonly DependencyProperty Src = RegisterPixelShaderSamplerProperty("Src", typeof(Bichromie), 0), Ombre = DependencyProperty.Register("Ombre", typeof(Point4D), typeof(Bichromie), new UIPropertyMetadata(new Point4D(.075, .008, .016, 1), PixelShaderConstantCallback(0))), Clair = DependencyProperty.Register("Clair", typeof(Point4D), typeof(Bichromie), new UIPropertyMetadata(new Point4D(1, .62, .60, 1), PixelShaderConstantCallback(1)));
    public static readonly DependencyProperty Reglage = DependencyProperty.Register("Reglage", typeof(Point4D), typeof(Bichromie), new UIPropertyMetadata(new Point4D(1, 1, 0, 0), PixelShaderConstantCallback(2)));
    public Bichromie() { PixelShader = Ps; foreach (var p in new[] { Src, Ombre, Clair, Reglage }) UpdateShaderValue(p); }
}

/// <summary>Anneaux épais imprimés sur la dalle : chacun est une mesure du jeu, en part du maximum de l'écran.</summary>
sealed class Cible : FrameworkElement
{
    static readonly DependencyProperty TProperty = DependencyProperty.Register("T", typeof(double), typeof(Cible), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender)); double[] _p = [];
    public Cible() { IsHitTestVisible = false; ClipToBounds = true; }
    public void Set(params double[] parts) { _p = parts; if (!Scene.Immobile) BeginAnimation(TProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(1100)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } }); InvalidateVisual(); }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight, t = (double)GetValue(TProperty); var c = new Point(w, h * .46); var pale = new SolidColorBrush(Color.FromRgb(0xB9, 0x2E, 0x37)) { Opacity = .16 }; var vif = new SolidColorBrush(Color.FromRgb(0xC0, 0x24, 0x2E));
        for (int i = 0; i < 4; i++)
        {
            double r = 54 + i * 45; Arc(new Pen(pale, 9), r, 92, 268); double part = i < _p.Length ? Math.Clamp(_p[i], 0, 1) : 0; if (part > 0) Arc(new Pen(vif, 9), r, 92, 92 + 176 * part * t);
        }
        void Arc(Pen p, double r, double a, double b) { if (b - a < 1) return; Point P(double q) => new(c.X + r * Math.Cos(q * Math.PI / 180), c.Y - r * Math.Sin(q * Math.PI / 180)); var g = new StreamGeometry(); using (var k = g.Open()) { k.BeginFigure(P(a), false, false); k.ArcTo(P(b), new(r, r), 0, b - a > 180, SweepDirection.Counterclockwise, true, false); } d.DrawGeometry(null, p, g); }
    }
}

public sealed class Jeux : UserControl, IPage
{
    const double Dalle = 452;
    readonly Engine _m = App.Moteur; readonly Grid _art = new(); readonly Border _feuille = new() { Width = Dalle, HorizontalAlignment = HorizontalAlignment.Left }, _cote = new(); readonly Cible _cible = new(); readonly StackPanel _bande = new() { Orientation = Orientation.Horizontal };
    readonly ScrollViewer _defile; readonly TextBox _filtre; readonly StackPanel _direct = new(); readonly TextBlock _dFps = T("", "Chiffre", "Encre", 40), _dLow = T("", "Petit", "EncreDouce"), _dLim = T("", "Corps", "Encre"), _dAb = T("", "Petit", "EncreDouce"); readonly Button _ab, _tout;
    GameEntry? _sel; string _sig = ""; bool _masques; readonly Dictionary<string, Border> _cartes = new();

    public Jeux()
    {
        _filtre = new TextBox { Style = (Style)Application.Current.Resources["Champ"], Tag = "Chercher un jeu", Width = 210, Height = 32, FontSize = 14 }; AutomationProperties.SetName(_filtre, "Chercher un jeu"); _filtre.TextChanged += (_, _) => Grille();
        _defile = new ScrollViewer { Content = _bande, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, PanningMode = PanningMode.HorizontalOnly };
        _defile.PreviewMouseWheel += (_, e) => { Defiler(_defile.HorizontalOffset - e.Delta * 1.6); e.Handled = true; };
        _tout = Btn("Jeux masqués", () => { _masques = !_masques; ((TextBlock)((StackPanel)_tout!.Content).Children[1]).Text = _masques ? "Retour aux jeux" : "Jeux masqués"; Grille(); }, "Lien", "\uED1A");
        var outils = H(22, _filtre, Btn("Ajouter", Ajouter, "Lien", "\uE710"), Btn("Chercher à nouveau", Rechercher, "Lien", "\uE72C"), _tout); foreach (FrameworkElement e in outils.Children) e.VerticalAlignment = VerticalAlignment.Center;
        _ab = Btn("Prouver le gain", Prouver, "SecondaireEncre"); _ab.HorizontalAlignment = HorizontalAlignment.Left; foreach (var e in new UIElement[] { _dFps, _dLow, _dLim.Mt(0, 8), _ab.Mt(0, 12), _dAb.Mt(0, 6) }) _direct.Children.Add(e);

        _feuille.Background = B("Glace"); _feuille.Margin = new(0, 26, 0, 24); _cote.Width = 400; _cote.HorizontalAlignment = HorizontalAlignment.Right; _cote.Margin = new(0, -MainWindow.Tete, 0, 24); _cote.Background = new LinearGradientBrush([new(Color.FromArgb(0, 4, 6, 10), 0), new(Color.FromArgb(0xD8, 4, 6, 10), .16), new(Color.FromArgb(0xEE, 4, 6, 10), 1)], 0);
        _art.Margin = new(0, -MainWindow.Tete, 0, -40); _art.OpacityMask = new LinearGradientBrush([new(Color.FromArgb(150, 0, 0, 0), 0), new(Colors.Black, .16), new(Colors.Black, .70), new(Colors.Transparent, 1)], 90);
        var haut = new Border { Height = 150, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, -MainWindow.Tete, 0, 0), IsHitTestVisible = false, Background = new LinearGradientBrush([new(Color.FromArgb(0xDC, 4, 6, 10), 0), new(Color.FromArgb(0xB4, 4, 6, 10), .42), new(Color.FromArgb(0, 4, 6, 10), 1)], 90) };
        var scene = new Grid { Children = { _art, haut, _feuille.Rg(0, -Dalle), _cote.Rg(4) } };
        Content = Rows("* auto 224", 0, scene, outils.Mt(40, 0, 40, 6).Rg(5), _defile.Rg(7, 90));
        SizeChanged += (_, _) => _bande.Margin = new(40, 22, 40, 0);
    }

    public void Ouvrir(string? arg) { if (arg != null) _sel = _m.Games.All.FirstOrDefault(g => g.Id == arg) ?? _sel; else if (_m.Plan.Game != null) _sel = _m.Plan.Game; _sig = ""; Tick(); }
    public void Fermer() { }

    public void Tick()
    {
        var sig = $"{_m.Games.All.Count}/{_m.Games.All.Count(g => g.Masque)}/{_m.Plan.Game?.Id}/{_m.Ab != null}"; if (sig != _sig) { _sig = sig; Grille(); }
        var f = _m.GameFps; if (_sel == null || _sel.Id != _m.Plan.Game?.Id && _m.Ab == null) return;
        _dFps.Text = f.Valid ? $"{f.Average:0} FPS" : "…"; _dLow.Text = f.Valid ? $"Dans les creux : {f.Low1:0}" : _m.Fps.Error ?? "En attente des images du jeu"; _dLim.Text = Goulot.Phrase(_m.LiveLimit());
        if (_m.Ab is { } ab) { _ab.IsEnabled = false; _dAb.Text = $"{ab.Status}, {ab.Progress * 100:0} %"; } else { _ab.IsEnabled = f.Valid; _dAb.Text = ""; }
    }

    void Rechercher() => Task.Run(() => { _m.Games.Scan(); Dispatcher.BeginInvoke(() => { Grille(); App.Fenetre.Toast($"{Fmt.Plural(_m.Games.All.Count, "jeu trouvé", "jeux trouvés")}."); }); });
    void Ajouter() { var o = new Microsoft.Win32.OpenFileDialog { Title = "Choisis le programme du jeu", Filter = "Programmes (*.exe)|*.exe" }; if (o.ShowDialog(App.Fenetre) == true) { _sel = _m.Games.AddManual(o.FileName); Grille(); } }

    // ---------------- bande des affiches ----------------
    static readonly DependencyProperty OffsetProperty = DependencyProperty.RegisterAttached("Offset", typeof(double), typeof(Jeux), new PropertyMetadata(0.0, (o, e) => ((ScrollViewer)o).ScrollToHorizontalOffset((double)e.NewValue))); double _vers = -1;
    void Defiler(double x)
    {
        x = Math.Clamp(x, 0, _defile.ScrollableWidth); if (Scene.Immobile) { _defile.ScrollToHorizontalOffset(x); return; }
        _vers = x; _defile.BeginAnimation(OffsetProperty, new DoubleAnimation(_defile.HorizontalOffset, x, TimeSpan.FromMilliseconds(420)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } });
    }

    void Grille()
    {
        _bande.Children.Clear(); _cartes.Clear(); var q = _filtre.Text.Trim();
        var l = _m.Games.All.Where(g => g.Masque == _masques && (q.Length == 0 || g.Nom.Contains(q, StringComparison.CurrentCultureIgnoreCase))).OrderByDescending(g => g.Id == _m.Plan.Game?.Id).ThenByDescending(g => g.Favori).ThenByDescending(g => g.Dernier ?? DateTime.MinValue).ThenByDescending(g => g.Affiche != null).ThenBy(g => g.Nom, StringComparer.CurrentCultureIgnoreCase).ToList();
        foreach (var g in l) { var c = Carte(g); _cartes[g.Id] = c; _bande.Children.Add(c); }
        if (l.Count == 0) _bande.Children.Add(Vide(_masques ? "Aucun jeu masqué" : "Aucun jeu ici", q.Length > 0 ? "Essaie un autre nom." : "Ajoute le programme du jeu à la main s'il n'a pas été trouvé."));
        if (_sel == null || !_m.Games.All.Contains(_sel) || !_cartes.ContainsKey(_sel.Id) && q.Length == 0) _sel = l.FirstOrDefault(); Marquer(); Fiche();
    }

    Border Carte(GameEntry g)
    {
        UIElement face; var sombre = new SolidColorBrush(Color.FromArgb(0xE6, 0x16, 0x0A, 0x0E));
        if (g.Affiche != null && File.Exists(g.Affiche)) { var a = new System.Windows.Shapes.Rectangle(); Charger(g.Affiche, 232, i => { a.Fill = new ImageBrush(i) { Stretch = Stretch.UniformToFill }; Apparaitre(a, 380); }); face = new Border { Background = sombre, Child = a }; }
        else { FrameworkElement ic; if (g.Logo != null && File.Exists(g.Logo)) { var l = new Image { Width = 62, Height = 62 }; Charger(g.Logo, 160, i => { l.Source = i; Apparaitre(l); }); ic = l; } else ic = Icone(g.Exe, 34, "\uE7FC"); var nom = T(g.Nom, "Fort"); nom.TextAlignment = TextAlignment.Center; var b = V(12, ic, nom); b.VerticalAlignment = VerticalAlignment.Center; b.Margin = new(8, 0, 8, 0); face = new Border { Background = sombre, Child = b }; }
        var but = new Button { Style = (Style)Application.Current.Resources["Nu"], Width = 116, Height = 174, Content = new Grid { Children = { face } }, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, ToolTip = g.Nom }; AutomationProperties.SetName(but, g.Nom);
        ((Grid)but.Content).Width = 116; ((Grid)but.Content).Height = 174; var tri = Triangle(13); tri.Opacity = 0; tri.Margin = new(0, 0, 0, 7); tri.HorizontalAlignment = HorizontalAlignment.Center; var lift = new TranslateTransform();
        var carte = new Border { Margin = new(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top, RenderTransform = lift, Child = new StackPanel { Children = { tri, new Border { BorderThickness = new(2), BorderBrush = Brushes.Transparent, Child = but } } }, Tag = tri };
        void Lever(double y) { if (!Scene.Immobile) lift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(y, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); }
        carte.MouseEnter += (_, _) => Lever(-10); carte.MouseLeave += (_, _) => Lever(_sel?.Id == g.Id ? -6 : 0); but.Click += (_, _) => { if (_sel?.Id == g.Id) return; _sel = g; Marquer(); Fiche(); }; but.MouseDoubleClick += (_, _) => Lancer(g); return carte;
    }
    void Marquer()
    {
        foreach (var (id, c) in _cartes) { bool on = id == _sel?.Id; ((UIElement)c.Tag).Opacity = on ? 1 : 0; ((Border)((StackPanel)c.Child).Children[1]).BorderBrush = on ? B("Glace") : Brushes.Transparent; c.Opacity = on ? 1 : .82; }
        if (_sel != null && _cartes.TryGetValue(_sel.Id, out var s) && s.IsLoaded) { double x = s.TranslatePoint(new(), _bande).X; if (x < _defile.HorizontalOffset + 20 || x > _defile.HorizontalOffset + _defile.ViewportWidth - 220) Defiler(x - 240); }
    }

    public static void Lancer(GameEntry g)
    {
        var cible = g.Lancer.Length > 0 ? g.Lancer : g.Exe; if (cible.Length == 0) { App.Fenetre.Toast("Survolt ne sait pas comment lancer ce jeu. Ouvre-le comme d'habitude, il sera détecté.", true); return; }
        App.Fenetre.Scene.Decharge(); Shell.OpenAsUser(cible); App.Fenetre.Toast($"{g.Nom} se lance. Survolt le détectera tout seul.");
    }

    // ---------------- fiche ----------------
    void Affiche(GameEntry g)
    {
        foreach (UIElement e in _art.Children.Cast<UIElement>().ToList()) { if (Scene.Immobile) { _art.Children.Remove(e); continue; } var o = new DoubleAnimation(0, TimeSpan.FromMilliseconds(420)); o.Completed += (_, _) => _art.Children.Remove(e); e.BeginAnimation(OpacityProperty, o); }
        Charger(g.Fond ?? g.Affiche, 1920, i => { if (_sel?.Id == g.Id) Poser(i); });
    }
    void Poser(System.Windows.Media.Imaging.BitmapImage img)
    {
        var fx = new Bichromie(); var r = new System.Windows.Shapes.Rectangle { Fill = new ImageBrush(img) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Center }, Effect = fx, Margin = new(Dalle - 240, 0, 0, 0), OpacityMask = new LinearGradientBrush([new(Colors.Transparent, 0), new(Colors.Black, .26)], 0) }; r.Tag = fx; _art.Children.Add(r); if (Scene.Immobile) return;
        // La nouvelle image se découvre depuis la dalle, et avance très légèrement
        var t = new ScaleTransform(1, 1); r.RenderTransformOrigin = new(.5, .5); r.RenderTransform = t; foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) t.BeginAnimation(p, new DoubleAnimation(1.07, 1, TimeSpan.FromMilliseconds(1400)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } });
        r.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(420)));
    }
    void Couleurs(bool vraies) { if (_art.Children.Count > 0 && ((FrameworkElement)_art.Children[^1]).Tag is Bichromie b) b.BeginAnimation(Bichromie.Reglage, new Point4DAnim(new(vraies ? 0 : 1, 1, 0, 0), TimeSpan.FromMilliseconds(Scene.Immobile ? 1 : 520))); }
    sealed class Point4DAnim : AnimationTimeline
    {
        readonly Point4D _a; Point4DAnim() { } public Point4DAnim(Point4D a, Duration d) { _a = a; Duration = d; } Point4DAnim(Point4D a) => _a = a; protected override Freezable CreateInstanceCore() => new Point4DAnim(_a); public override Type TargetPropertyType => typeof(Point4D);
        public override object GetCurrentValue(object o, object d, AnimationClock c) { var x = (Point4D)o; double t = c.CurrentProgress ?? 1; t = t * t * (3 - 2 * t); return new Point4D(x.X + (_a.X - x.X) * t, x.Y + (_a.Y - x.Y) * t, 0, 0); }
    }

    void Fiche()
    {
        (_direct.Parent as Panel)?.Children.Remove(_direct); (_cible.Parent as Panel)?.Children.Remove(_cible);
        if (_sel == null) { _feuille.Child = null; _cote.Child = null; _art.Children.Clear(); return; }
        var g = _sel; Affiche(g); bool vit = _m.Plan.Game?.Id == g.Id || _m.Ab?.Game.Id == g.Id; double taille = g.Nom.Length switch { <= 9 => 50, <= 16 => 40, <= 28 => 32, _ => 25 };
        var nom = T(g.Nom.ToUpper(), "Chiffre", "Encre", taille); nom.TextWrapping = TextWrapping.Wrap; nom.LineHeight = taille * 1.02; nom.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        var jouer = Btn("Jouer", () => Lancer(g), "PrimaireEncre"); jouer.Padding = new(34, 11, 36, 12); jouer.MouseEnter += (_, _) => Couleurs(true); jouer.MouseLeave += (_, _) => Couleurs(false); jouer.GotKeyboardFocus += (_, _) => Couleurs(true); jouer.LostKeyboardFocus += (_, _) => Couleurs(false);
        var fav = IcoBtn(g.Favori ? "\uE735" : "\uE734", g.Favori ? "Retirer des favoris" : "Mettre en favori", () => { g.Favori = !g.Favori; _m.Games.Save(); Grille(); }); var cache = IcoBtn(g.Masque ? "\uE7B3" : "\uED1A", g.Masque ? "Ne plus masquer" : "Masquer ce jeu", () => { g.Masque = !g.Masque; _m.Games.Save(); _sel = null; Grille(); }); fav.Foreground = cache.Foreground = B("Encre");

        int hz = DisplayInfo.Hz; var info = new StackPanel(); var der = g.Sessions.LastOrDefault(s => s.Fps > 0);
        if (vit) info.Children.Add(_direct);
        else if (g.FpsMoyen is > 0) { info.Children.Add(T($"{g.FpsMoyen:0} FPS", "Chiffre", "Encre", 40)); info.Children.Add(T($"en moyenne, {g.LowMoyen:0} dans les creux. Ton écran en affiche {hz}." + (der != null ? $" Carte graphique à {der.GpuPct:0} %, cœur le plus chargé à {der.CpuMaxCore:0} %." : ""), "Corps", "EncreDouce").Max(222).Al(HorizontalAlignment.Left)); }
        else info.Children.Add(T("Joue une fois avec Survolt ouvert : tes FPS et ce qui les limite s'afficheront ici.", "Corps", "EncreDouce").Max(222).Al(HorizontalAlignment.Left));
        if (g.Preuve is { } pr && !vit) info.Children.Add(T(pr.Fiable ? $"{(pr.GainPct >= 0 ? "+" : "")}{Fmt.N(pr.GainPct)} % de FPS avec Survolt, mesuré le {pr.Quand:d MMMM}." : $"Testé le {pr.Quand:d MMMM} : pas de différence nette sur les FPS.", "Fort", "Encre").Max(222).Al(HorizontalAlignment.Left).Mt(0, 10));
        _cible.Set((g.FpsMoyen ?? 0) / hz, (g.LowMoyen ?? 0) / hz, (der?.GpuPct ?? 0) / 100, (der?.CpuMaxCore ?? 0) / 100);
        var haut = V(8, T(g.Source + (g.MinutesTotal >= 1 ? $", {Fmt.Duration(TimeSpan.FromMinutes(g.MinutesTotal))} de jeu" : ""), "Legende", "EncreDouce"), nom); var texte = Rows("auto * auto", 0, haut, info.Al(v: VerticalAlignment.Center), H(8, jouer, fav, cache)); texte.Margin = new(40, 24, 34, 26);
        _feuille.Child = new Grid { Children = { _cible, texte } };

        var p = new StackPanel { Margin = new(66, 26, 26, 40) }; Options(g, p); Nvidia(g, p); Cent(g, p, der, hz); if (g.AjouteMain) p.Children.Add(Btn("Retirer de la liste", () => { _m.Games.Remove(g); _sel = null; Grille(); }, "Lien").Al(HorizontalAlignment.Left)); 
        var sv = Scroll(p); sv.OpacityMask = new LinearGradientBrush([new(Colors.Black, 0), new(Colors.Black, .9), new(Colors.Transparent, 1)], 90); sv.Margin = new(0, MainWindow.Tete, 0, 0); _cote.Child = sv;
    }
    static FrameworkElement Option(string t, string d, bool on, Func<bool, bool> f) => Cols("* auto", 16, V(2, T(t, "Fort"), T(d, "Petit")), Levier(on, t, f)).Mt(0, 0, 0, 15);

    void Options(GameEntry g, StackPanel p)
    {
        var o = new StackPanel(); o.Children.Add(Option("Boost automatique", "Pleine puissance et applis de fond en retrait dès que le jeu s'ouvre.", g.Boost, v => { g.Boost = v; _m.Games.Save(); return true; }));
        o.Children.Add(Option("Agir sans toucher au jeu", g.AntiTriche ? "Ce jeu a un anti-triche : Survolt agit seulement autour de lui." : "À activer si un anti-triche se plaint.", g.SansContact, v => { g.SansContact = v; _m.Games.Save(); return true; }));
        if (g.Exe.Length > 0) o.Children.Add(Option("Toujours la carte graphique puissante", "Évite que Windows choisisse la puce intégrée.", GameLibrary.ForcesGpu(g), v => App.Fenetre.Essayer(() => GameLibrary.ForceGpu(_m.Journal, g, v)))); p.Children.Add(Bloc("Réglages", o).Mt(0, 0, 0, 12));
    }

    void Nvidia(GameEntry g, StackPanel p)
    {
        if (!NvidiaDriver.Available || g.Exe.Length == 0) return; var nv = new StackPanel { Children = { T("Lecture du pilote…", "Petit") } }; p.Children.Add(Bloc("Pilote NVIDIA", nv).Mt(0, 0, 0, 12)); var owner = "nv:" + g.Id;
        void Poser(uint id, uint val, bool on)
        {
            if (on) { NvidiaChange.Set(_m.Journal, owner, g.Exe, g.Nom, id, val); return; }
            foreach (var c in _m.Journal.Items.Where(c => c.Owner == owner && c.Name == id.ToString())) _m.Journal.Undo(c);
            // Encore actif : le réglage vient du profil global, on le coupe donc pour ce jeu
            if ((NvidiaDriver.Get(g.Exe, id) ?? NvidiaDriver.Get("", id)) == val) NvidiaChange.Set(_m.Journal, owner, g.Exe, g.Nom, id, 0);
        }
        Task.Run(() =>
        {
            uint? pm = null, pre = null; try { pm = NvidiaDriver.Get(g.Exe, NvidiaDriver.PowerMode) ?? NvidiaDriver.Get("", NvidiaDriver.PowerMode); pre = NvidiaDriver.Get(g.Exe, NvidiaDriver.PreRendered) ?? NvidiaDriver.Get("", NvidiaDriver.PreRendered); } catch (Exception e) { Log.Write("NVIDIA : " + e.Message); }
            Dispatcher.BeginInvoke(() =>
            {
                nv.Children.Clear(); nv.Children.Add(Option("Fréquences au maximum", "La carte ne ralentit plus entre deux scènes. Plus chaud, plus stable.", pm == 1, v => App.Fenetre.Essayer(() => Poser(NvidiaDriver.PowerMode, 1, v))));
                nv.Children.Add(Option("Latence basse", "Une seule image préparée d'avance : la souris répond plus vite.", pre == 1, v => App.Fenetre.Essayer(() => Poser(NvidiaDriver.PreRendered, 1, v))));
            });
        });
    }

    static void Cent(GameEntry g, StackPanel p, GameSession? last, int hz)
    {
        var lim = last == null ? Goulot.Limite.Inconnu : Goulot.Trouver(last.Fps, last.GpuPct, last.CpuMaxCore, 0, hz); var cs = new StackPanel { Children = { T(Goulot.Phrase(lim), "Discret").Mt(0, 0, 0, 14) } };
        foreach (var c in Goulot.Conseils(lim, Machine.Current)) cs.Children.Add(V(3, T(c.Titre, "Fort"), T(c.Detail, "Petit"), c.Gain != null ? T("Gain habituel : " + c.Gain, "Petit", "Accent") : null, c.Lien != null ? Btn("Ouvrir l'appli NVIDIA", () => MainWindow.Suivre(c.Lien), "Lien").Al(HorizontalAlignment.Left) : null).Mt(0, 0, 0, 16));
        p.Children.Add(Bloc("Dépasser 100 FPS", cs));
    }

    void Prouver() => App.Fenetre.Dialogue("Prouver le gain en pleine partie", "Pendant 2 minutes, Survolt s'éteint et se rallume 4 fois en mesurant tes vrais FPS. Reste dans un endroit calme du jeu, sans menu ni chargement, sinon la comparaison ne veut rien dire. Le résultat t'attendra sur la fiche du jeu.",
        "Démarrer dans 5 secondes", () =>
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            t.Tick += (_, _) =>
            {
                t.Stop(); if (_m.Plan.Game == null || _m.Ab != null) { App.Fenetre.Toast("Le jeu n'est plus ouvert.", true); return; } var ab = _m.StartAb();
                ab.Done += () => Dispatcher.BeginInvoke(() => { if (ab.Error != null) App.Fenetre.Toast(ab.Error, true); else { _sel = ab.Game; Grille(); App.Fenetre.Toast("Test terminé. Le résultat est sur la fiche du jeu."); } });
            }; t.Start();
        });
}
