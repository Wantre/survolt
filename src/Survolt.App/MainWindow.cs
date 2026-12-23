using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using static Survolt.App.Ui;

namespace Survolt.App;

public interface IPage { void Ouvrir(string? arg); void Tick(); void Fermer(); }

public sealed class MainWindow : Window
{
    public const double Tete = 64, Pied = 44;
    public Scene Scene { get; } = new();
    readonly Dictionary<string, (RadioButton? tab, Func<UserControl> make)> _pages; readonly List<string> _ordre; readonly Dictionary<string, UserControl> _made = new();
    readonly Grid _root = new(), _hote = new(), _barre = new(), _pied = new(); readonly StackPanel _toasts = new() { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new(0, 0, 0, Pied + 18) };
    readonly ToggleButton _auto; readonly Button _admin, _reglages; readonly Image _logo; readonly System.Windows.Shapes.Path _ici = Triangle(13); readonly TranslateTransform _iciT = new(); readonly Run[] _capteurs; readonly TextBlock _heure;
    public IPage? PageActuelle => _cur;
    Grid? _dialog; IPage? _cur; string _curName = ""; Border? _vue; bool _entree;

    public MainWindow()
    {
        Title = "Survolt"; Width = 1360; Height = 860; MinWidth = 1160; MinHeight = 700; Background = B("Vide"); WindowStartupLocation = WindowStartupLocation.CenterScreen; UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); TextOptions.SetTextRenderingMode(this, TextRenderingMode.Grayscale);
        try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Survolt;component/Assets/survolt.ico")); } catch { Icon = Marque.Bitmap(64); }
        WindowChrome.SetWindowChrome(this, new() { CaptionHeight = Tete, ResizeBorderThickness = new(6), GlassFrameThickness = new(0, 0, 0, 1), CornerRadius = new(0), UseAeroCaptionButtons = false });
        var a = SystemParameters.WorkArea; if (a.Height < Height + 20) Height = Math.Max(MinHeight, a.Height - 20); if (a.Width < Width + 20) Width = Math.Max(MinWidth, a.Width - 20);

        RadioButton Tab(string n, string? court = null, string? cle = null) { var id = cle ?? n.ToLowerInvariant().Replace("é", "e").Replace("è", "e"); var r = Radio((court ?? n).ToUpper(), "nav", "Onglet", false, () => Aller(id)); AutomationProperties.SetName(r, n); return Hit(r); }
        _pages = new() { ["accueil"] = (Tab("Accueil"), () => new Accueil()), ["renaissance"] = (Tab("Renaissance"), () => new PageRenaissance()), ["systemes"] = (Tab("Systèmes"), () => new PageSystemes()), ["jeux"] = (Tab("Jeux"), () => new Jeux()), ["optimisations"] = (Tab("Optimisations"), () => new Optimisations()), ["applications"] = (Tab("Applications", "Applis"), () => new Applications()), ["internet"] = (Tab("Internet"), () => new Internet()), ["fichiers"] = (Tab("Fichiers"), () => new Fichiers()), ["sante"] = (Tab("Diagnostic", null, "sante"), () => new PageDiagnostic()), ["gains"] = (Tab("Gains"), () => new GainsPage()), ["reglages"] = (null, () => new Reglages()) };
        _ordre = _pages.Keys.ToList();

        // ---- barre du haut : boîtes légendées, un triangle qui suit
        FrameworkElement Groupe(string l, params string[] ids) { var p = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(5, 0, 5, 0) }; foreach (var i in ids) p.Children.Add(_pages[i].tab!); return new Boite(l, p) { Height = 32, Margin = new(0, 0, 9, 0) }; }
        var nav = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 5, 0, 0), Children = { Groupe("Voir", "accueil"), Groupe("Régénérer", "renaissance", "systemes"), Groupe("Jouer", "jeux"), Groupe("Accélérer", "optimisations", "applications", "internet", "fichiers"), Groupe("Vérifier", "sante", "gains") } };
        // Fenêtre étroite : le menu rapetisse plutôt que de recouvrir les boutons
        var serre = new ScaleTransform(1, 1); nav.LayoutTransform = serre; void Serrer() { if (_barre.ActualWidth < 100) return; double large = nav.DesiredSize.Width / serre.ScaleX, k = Math.Round(Math.Clamp((_barre.ActualWidth - 87 - (_admin!.IsVisible ? 214 : 176)) / Math.Max(1, large), .78, 1), 3); if (k != serre.ScaleX) { serre.ScaleX = serre.ScaleY = k; Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Pointer(false)); } } _barre.SizeChanged += (_, _) => Serrer(); _barre.Loaded += (_, _) => Serrer();
        _logo = new Image { Source = Marque.Logo(), Width = 27, Height = 27, Margin = new(34, 4, 26, 0), VerticalAlignment = VerticalAlignment.Center };
        _admin = Hit(IcoBtn("\uEA18", "Tout débloquer : relance Survolt avec les droits administrateur", () => { if (App.Elever(_curName)) ((App)Application.Current).Fermer(); else Toast("Sans les droits administrateur, certains réglages restent verrouillés."); })); _admin.Visibility = Native.IsAdmin ? Visibility.Collapsed : Visibility.Visible; _admin.Foreground = Scene.Accent;
        _reglages = Hit(IcoBtn("\uE713", "Réglages", () => Aller("reglages"))); var max = Hit(IcoBtn("\uE922", "Agrandir", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized)); var min = Hit(IcoBtn("\uE921", "Réduire", () => WindowState = WindowState.Minimized)); var fermer = Hit(IcoBtn("\uE8BB", "Fermer", Close)); foreach (var b in new[] { min, max, fermer }) b.FontSize = 10;
        var droite = H(0, _admin, _reglages, min.Mt(10), max, fermer); droite.Margin = new(0, 4, 14, 0); droite.VerticalAlignment = VerticalAlignment.Center;
        _ici.HorizontalAlignment = HorizontalAlignment.Left; _ici.VerticalAlignment = VerticalAlignment.Top; _ici.Margin = new(0, 48, 0, 0); _ici.RenderTransform = _iciT; _ici.IsHitTestVisible = false; _ici.Visibility = Visibility.Hidden;
        _barre.Height = Tete; _barre.VerticalAlignment = VerticalAlignment.Top; _barre.Children.Add(Cols("auto auto * auto", 0, _logo, nav, null, droite)); _barre.Children.Add(_ici);

        // ---- filet du bas : les vraies mesures, à la place des coordonnées de la référence
        string[] noms = ["Processeur", "Graphique", "Mémoire", "Disque", "Processus"], aides = ["Fréquence du processeur", "Température de la carte graphique", "Mémoire utilisée", "Débit du disque", "Programmes en marche"]; _capteurs = new Run[5]; var ligne = new Grid();
        for (int i = 0; i < 5; i++) { var t = T("", "Legende", "Sourd", 10.5); t.Inlines.Add(new Run(noms[i].ToUpper() + " ")); t.Inlines.Add(_capteurs[i] = new Run("") { Foreground = B("Glace") }); t.TextWrapping = TextWrapping.NoWrap; t.ToolTip = aides[i]; ligne.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) }); Grid.SetColumn(t, i); ligne.Children.Add(t); }
        _heure = T("", "Legende", "Accent", 10.5); _heure.Margin = new(0, 0, 30, 0); ligne.VerticalAlignment = VerticalAlignment.Center;
        _auto = Levier(true, "Pilote automatique", on => { App.Moteur.Settings.Auto = on; App.Moteur.SaveSettings(); if (!on) Toast("Pilote coupé. Tout est rendu à son état normal."); else Scene.Decharge(); Dispatcher.BeginInvoke(Tick); return true; }).Tip("Le pilote s'adapte à ce que tu fais, chaque seconde");
        var pilote = H(12, T("Pilote", "Legende", null, 10.5).Al(v: VerticalAlignment.Center), _auto); _pied.Height = Pied; _pied.VerticalAlignment = VerticalAlignment.Bottom;
        _pied.Children.Add(new Filet("FiletVif").Al(v: VerticalAlignment.Top).Mt(34, 0, 34)); _pied.Children.Add(Cols("* auto auto", 0, ligne, _heure.Al(v: VerticalAlignment.Center), pilote.Al(v: VerticalAlignment.Center)).Mt(34, 2, 34));

        // ---- grain : donne de la matière au noir
        var grain = new System.Windows.Shapes.Rectangle { IsHitTestVisible = false, Opacity = .085 }; try { grain.Fill = new ImageBrush(new BitmapImage(new("pack://application:,,,/Survolt;component/Assets/grain.png"))) { TileMode = TileMode.Tile, Viewport = new(0, 0, 256, 256), ViewportUnits = BrushMappingMode.Absolute }; grain.Fill.Freeze(); } catch { }
        _hote.Margin = new(0, Tete, 0, Pied); foreach (var e in new UIElement[] { Scene, grain, _hote, _pied, _barre, _toasts }) _root.Children.Add(e); Content = _root; Scene.Attacher(this);
        StateChanged += (_, _) => { _root.Margin = WindowState == WindowState.Maximized ? new(7) : new(0); max.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922"; if (WindowState == WindowState.Minimized) App.Alleger(); };
        Closing += (_, e) => { if (App.Moteur == null || App.Capture) return; e.Cancel = true; if (App.Moteur.Settings.FermerReduit) Reduire(); else Dispatcher.BeginInvoke(((App)Application.Current).Fermer); };
        PreviewKeyDown += (_, e) =>
        {
            if (!_entree) return;
            if (e.Key == Key.Escape && _dialog != null) { Refuser(); e.Handled = true; }
            else if (_dialog != null) return;
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key >= Key.D0 && e.Key <= Key.D9) { Aller(_ordre[e.Key == Key.D0 ? 9 : e.Key - Key.D1]); e.Handled = true; }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { Aller("fichiers:recherche"); e.Handled = true; }
        };
        _root.LayoutTransform = _zoom; SizeChanged += (_, _) => { Grandir(); Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Pointer(false)); }; _barre.Opacity = _pied.Opacity = 0;
    }
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    /// <summary>Garde la fenêtre voilée jusqu'à sa première image : pas d'éclair blanc à l'ouverture.</summary>
    public void Voiler() { var h = new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle(); int v = 1; DwmSetWindowAttribute(h, 13, ref v, 4); if (App.Essai) return; void F(object? s, EventArgs e) { ContentRendered -= F; int z = 0; DwmSetWindowAttribute(h, 13, ref z, 4); } ContentRendered += F; }
    readonly ScaleTransform _zoom = new(1, 1);
    /// <summary>Taille de l'interface : elle grandit avec la fenêtre, pour rester lisible en plein écran sur un écran 1440p ou 4K.</summary>
    public double Echelle => _zoom.ScaleX;
    void Grandir()
    {
        double k = Math.Round(Math.Clamp(Math.Min(ActualWidth / 1500, ActualHeight / 930), 1, 2.2), 2); if (k == _zoom.ScaleX) return;
        _zoom.ScaleX = _zoom.ScaleY = k; WindowChrome.GetWindowChrome(this).CaptionHeight = Tete * k;
    }
    static X Hit<X>(X e) where X : UIElement { WindowChrome.SetIsHitTestVisibleInChrome(e, true); return e; }

    // ---------------- entrée ----------------
    /// <summary>Attend le moteur, avec le générique si l'utilisateur le garde, puis ouvre la première page.</summary>
    public async Task Entrer(Task moteur, bool generique, string page)
    {
        Lancement? l = null;
        if (generique)
        {
            var vu = new TaskCompletionSource(); void Vu(object? o, EventArgs e) => vu.TrySetResult(); ContentRendered += Vu;
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded); l = new Lancement(Scene); _root.Children.Add(l); l.UpdateLayout();
            // Le film ne démarre qu'une fois la première image à l'écran : même sur un PC chargé, on voit l'étoile s'allumer
            await Task.WhenAny(vu.Task, Task.Delay(2500)); ContentRendered -= Vu; await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            await l.Jouer(moteur, () => Task.Run(() => { if (Exemple.Actif) return Exemple.Materiel; var m = Machine.Current; return new[] { m.Cpu, m.Gpu, Fmt.Bytes(m.Ram), $"{DisplayInfo.Hz} Hz" }.Where(x => x.Length > 0).ToArray(); }));
        }
        else { Scene.Aller(Lieux.Eclipse); await moteur; }
        _auto.IsChecked = App.Moteur.Settings.Auto; _entree = true; var sortie = l?.Sortir(_root.ActualHeight - Pied) ?? Task.CompletedTask;
        // Un lecteur d'écran branché dès l'ouverture a pu retenir une fenêtre vide : on lui redonne le contenu
        _ = Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, () => System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(this)?.ResetChildrenCache());
        if (!generique) { _barre.Opacity = _pied.Opacity = 1; Aller(page); return; }
        var t = new TranslateTransform(); _barre.RenderTransform = t; t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-Tete, 0, TimeSpan.FromMilliseconds(700)) { BeginTime = TimeSpan.FromMilliseconds(380), EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } });
        foreach (var e in new[] { _barre, _pied }) e.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(420)) { BeginTime = TimeSpan.FromMilliseconds(480) });
        Aller(page); await sortie; _root.Children.Remove(l);
    }

    // ---------------- navigation ----------------
    public void Aller(string cible)
    {
        if (!_entree) return; var (id, arg) = cible.Split(':', 2) is { Length: 2 } s ? (s[0], s[1]) : (cible, null); if (!_pages.TryGetValue(id, out var p)) return;
        if (id == _curName && _cur != null) { if (arg != null) _cur.Ouvrir(arg); return; }
        var chrono = App.Capture ? System.Diagnostics.Stopwatch.StartNew() : null; int sens = _curName == "" || _ordre.IndexOf(id) >= _ordre.IndexOf(_curName) ? 1 : -1; bool premiere = _curName == ""; _cur?.Fermer(); _curName = id;
        foreach (var x in _pages) if (x.Value.tab is { } t) t.IsChecked = x.Key == id;
        if (!_made.TryGetValue(id, out var c)) _made[id] = c = p.make();
        Partir(_vue, sens); if (c.Parent is Border b) b.Child = null; _vue = new Border { Child = c }; _hote.Children.Add(_vue); _cur = (IPage)c;
        Scene.Crans(0, 0); Scene.Anneaux(); if (Lieux.Pages.TryGetValue(id, out var lieu)) Scene.Aller(lieu, sens * .17, premiere ? 1.3 : .95);
        if (c is Planche pl) pl.Arc.Entrer(sens);
        _cur.Ouvrir(arg); if (chrono != null) { var a = chrono.ElapsedMilliseconds; Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Log.Write($"Passage {id} : {a} ms puis {chrono.ElapsedMilliseconds} ms")); } Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => Pointer(!premiere));
    }
    void Partir(Border? v, int sens)
    {
        if (v == null) return; v.IsHitTestVisible = false; if (Scene.Immobile) { v.Child = null; _hote.Children.Remove(v); return; }
        // La page quittée laisse son image et rend tout de suite ses vrais contrôles
        var t = new TranslateTransform(); v.RenderTransform = t; var d = TimeSpan.FromMilliseconds(170); t.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-sens * 46, d) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } });
        var o = new DoubleAnimation(0, d); o.Completed += (_, _) => { v.Child = null; _hote.Children.Remove(v); }; v.BeginAnimation(OpacityProperty, o);
    }
    void Pointer(bool anime)
    {
        FrameworkElement? c = _pages.TryGetValue(_curName, out var p) ? p.tab ?? (FrameworkElement)_reglages : null; if (c == null || !c.IsLoaded) return; double x = c.TranslatePoint(new(c.ActualWidth / 2, 0), _barre).X - _ici.Width / 2; _ici.Visibility = Visibility.Visible;
        if (anime && !Scene.Immobile) _iciT.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(x, TimeSpan.FromMilliseconds(620)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseInOut } }); else { _iciT.BeginAnimation(TranslateTransform.XProperty, null); _iciT.X = x; }
    }

    public void Tick()
    {
        if (!_entree) return; bool on = App.Moteur.Settings.Auto; if (_auto.IsChecked != on) _auto.IsChecked = on; if (_logo.Tag as bool? != on) { _logo.Tag = on; _logo.Source = Marque.Logo(on); }
        if (!IsVisible || WindowState == WindowState.Minimized) return;
        var s = App.Moteur.Monitor.Last; _capteurs[0].Text = $"{Fmt.N(s.CpuMhz / 1000, "0.0")} GHZ"; _capteurs[1].Text = s.Gpu.Temp > 0 ? $"{s.Gpu.Temp:0} °C" : $"{s.Gpu.Load:0} %"; _capteurs[2].Text = Fmt.Bytes(s.RamUsed).ToUpper(); _capteurs[3].Text = Fmt.Bytes(s.DiskBytes).ToUpper() + "/S"; _capteurs[4].Text = $"{App.Moteur.Procs.Current.Count}"; _heure.Text = DateTime.Now.ToString("HH:mm");
        Scene.Charge(Math.Max(s.Cpu, s.Gpu.Load) / 100); _cur?.Tick();
    }
    /// <summary>Fenêtre cachée depuis un moment : on rend les écrans qui ne servent pas.</summary>
    public void Vider() { foreach (var k in _made.Keys.Where(k => k != _curName).ToList()) _made.Remove(k); }
    public void Montrer() { Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; if (!App.Essai) Activate(); Tick(); }
    public void Reduire()
    {
        Hide(); App.Alleger();
        if (App.Moteur.Settings.RetourProposer) { App.Moteur.Settings.RetourProposer = false; App.Moteur.SaveSettings(); ((App)Application.Current).Annoncer("Survolt continue en fond", "Il reste près de l'horloge. Clic droit sur l'icône pour quitter."); }
    }

    // ---------------- messages ----------------
    static void Glisser(FrameworkElement e, DependencyProperty p, double de, double ms) { if (Scene.Immobile) return; var t = e.RenderTransform as TranslateTransform ?? new TranslateTransform(); e.RenderTransform = t; t.BeginAnimation(p, new DoubleAnimation(de, 0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } }); e.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms * .4))); }
    public void Toast(string text, bool bad = false)
    {
        var tri = Triangle(12, bad ? "Grave" : "Encre"); tri.Margin = new(0, 1, 13, 0); var b = new Grid { Margin = new(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 680, Children = { new Dalle { Fond = B("Glace") }, new Border { Padding = new(20, 11, 24, 12), Child = Cols("auto *", 0, tri, T(text, "Corps", "Encre")) } } };
        AutomationProperties.SetLiveSetting(b, AutomationLiveSetting.Polite); _toasts.Children.Add(b); Glisser(b, TranslateTransform.YProperty, 34, 460); while (_toasts.Children.Count > 3) _toasts.Children.RemoveAt(0);
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(bad ? 7 : 4.5) }; t.Tick += (_, _) => { t.Stop(); var o = new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)); o.Completed += (_, _) => _toasts.Children.Remove(b); b.BeginAnimation(OpacityProperty, o); }; t.Start();
    }

    /// <summary>Question posée sur une bande blanche qui traverse la fenêtre. « corps » est un texte ou un élément à l'encre.</summary>
    public void Dialogue(string titre, object corps, string? oui, Action? act, string non = "Annuler", bool danger = false, Action? refus = null)
    {
        FermerDialogue(); _refus = refus; var ok = oui == null ? null : Btn(oui, () => { FermerDialogue(); act?.Invoke(); }, "PrimaireEncre"); if (danger && ok != null) { ok.Background = B("Grave"); ok.Foreground = B("Encre"); }
        var close = Btn(non, Refuser, "SecondaireEncre"); var texte = corps as UIElement ?? T((string)corps, "Corps", "EncreDouce", 15);
        var bande = new Border { Background = B("Glace"), VerticalAlignment = VerticalAlignment.Center, Child = Rows("auto auto auto", 0, T(titre, "Phrase", "Encre", 31), new Border { Child = Scroll(texte), MaxHeight = 330, Margin = new(0, 12, 0, 26) }, H(12, ok, close)).Al(HorizontalAlignment.Center).W(640) }; bande.Padding = new(0, 38, 0, 40);
        _dialog = new Grid { Background = new SolidColorBrush(Color.FromArgb(0xB4, 2, 3, 6)), Children = { bande } }; WindowChrome.SetIsHitTestVisibleInChrome(_dialog, true); KeyboardNavigation.SetTabNavigation(_dialog, KeyboardNavigationMode.Cycle); KeyboardNavigation.SetControlTabNavigation(_dialog, KeyboardNavigationMode.Cycle);
        foreach (var e in new UIElement[] { _hote, _barre, _pied }) e.IsEnabled = false; _root.Children.Add(_dialog);
        if (!Scene.Immobile) { _dialog.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))); bande.RenderTransformOrigin = new(0, .5); var s = new ScaleTransform(1, 1); bande.RenderTransform = s; s.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(420)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } }); ((FrameworkElement)bande.Child).Rg(3); }
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () => (danger ? close : ok ?? close).Focus());
    }
    Action? _refus; void Refuser() { var r = _refus; FermerDialogue(); r?.Invoke(); }
    public void FermerDialogue() { if (_dialog == null) return; _root.Children.Remove(_dialog); _dialog = null; foreach (var e in new UIElement[] { _hote, _barre, _pied }) e.IsEnabled = true; }

    /// <summary>Exécute un réglage et traduit tout échec en phrase utile.</summary>
    public bool Essayer(Action a, string? ok = null)
    {
        try { a(); if (ok != null) Toast(ok); return true; }
        catch (UnauthorizedAccessException) { DemanderAdmin(); return false; }
        catch (Exception e) { Log.Write(e.ToString()); Toast(e.Message, true); return false; }
    }
    public void DemanderAdmin() => Dialogue("Il faut les droits administrateur", "Ce réglage modifie Windows lui-même. Survolt va se relancer et Windows te demandera ton accord.", "Relancer Survolt", () => { if (App.Elever(_curName)) ((App)Application.Current).Fermer(); });

    public static void Suivre(string? action)
    {
        if (string.IsNullOrEmpty(action)) return;
        if (action == "admin") App.Fenetre.DemanderAdmin();
        else if (action.StartsWith("page:")) App.Fenetre.Aller(action[5..]);
        else if (action.StartsWith("run:")) Shell.Open(action[4..]);
        else if (action == "nvidia") { var p = @"C:\Program Files\NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe"; if (File.Exists(p)) Shell.OpenAsUser(p); else Shell.OpenAsUser("https://www.nvidia.com/fr-fr/software/nvidia-app/"); }
        else Shell.OpenAsUser(action);
    }
}
