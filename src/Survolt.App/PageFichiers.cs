using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using static Survolt.App.Ui;

namespace Survolt.App;

public sealed class Fichiers : Planche
{
    readonly TextBox _q; readonly ListBox _res = new() { Style = (Style)Application.Current.Resources["Liste"] }; readonly TextBlock _info = T("", "Discret"); readonly FrameworkElement _aide; readonly UIElement _recherche; readonly DispatcherTimer _frappe = new() { Interval = TimeSpan.FromMilliseconds(60) };
    readonly Dictionary<string, bool> _coche = []; CancellationTokenSource _cts = new(); List<CleanItem>? _items; List<DiskScan.BigFile>? _gros; bool _analyse;

    public Fichiers() : base("Fichiers", false, "Recherche", "Nettoyage", "Gros fichiers")
    {
        _q = new TextBox { Style = (Style)Application.Current.Resources["Champ"], Tag = "Un nom, ou un type comme .mp4", Height = 58, FontSize = 30, FontFamily = Police("Maigre") }; AutomationProperties.SetName(_q, "Chercher un fichier");
        _q.TextChanged += (_, _) => { _frappe.Stop(); _frappe.Start(); }; _frappe.Tick += (_, _) => { _frappe.Stop(); Chercher(); };
        _q.PreviewKeyDown += (_, e) => { if (e.Key == Key.Down && _res.Items.Count > 0) { _res.SelectedIndex = 0; (_res.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus(); e.Handled = true; } };
        _res.MouseDoubleClick += (_, _) => OuvrirChoix(); _res.KeyDown += (_, e) => { if (e.Key == Key.Enter) OuvrirChoix(); };
        // Une ligne n'est construite que lorsqu'elle devient visible
        var f = new FrameworkElementFactory(typeof(ContentControl)); f.SetValue(FocusableProperty, false);
        f.AddHandler(LoadedEvent, new RoutedEventHandler((s, _) => { var c = (ContentControl)s; Remplir(c); c.DataContextChanged -= Change; c.DataContextChanged += Change; })); _res.ItemTemplate = new DataTemplate { VisualTree = f };
        var ex = H(0); foreach (var x in new[] { ".mp4", ".pdf", ".zip", ".exe" }) { var b = Btn(x, () => { _q.Text = x; _q.CaretIndex = x.Length; _q.Focus(); }); b.Margin = new(ex.Children.Count > 0 ? 10 : 0, 0, 0, 0); ex.Children.Add(b); }
        _aide = Vide("Trouve n'importe quel fichier", "Les résultats s'affichent pendant que tu écris. Essaie avec un type de fichier.", ex); _info.VerticalAlignment = VerticalAlignment.Center;
        _recherche = Rows("auto auto *", 14, _q.Rg(1), Cols("* auto", 18, _info, H(22, Btn("Comparer avec Windows", Comparer, "Lien"), Btn("Relire le disque", () => Indexer(), "Lien"))).Rg(3), new Grid { Children = { _res, _aide } }.Rg(4));
    }
    static void Change(object s, DependencyPropertyChangedEventArgs e) => Remplir((ContentControl)s);

    public override void Ouvrir(string? arg) { if (Array.IndexOf(["recherche", "nettoyage", "gros"], arg) is var i and >= 0) Arc.Choix = i; Choisir(Arc.Choix); }
    protected override void Choisir(int i)
    {
        var d = new DriveInfo(@"C:\"); double plein = 1 - (double)d.AvailableFreeSpace / d.TotalSize, libre = d.AvailableFreeSpace; if (Exemple.Actif) { plein = .58; libre = 412d * (1 << 30); } App.Fenetre.Scene.Crans(27, (int)Math.Round(27 * plein));
        Phrase.Text = $"Le disque C: est plein à {plein * 100:0} %, il reste {Fmt.Bytes(libre)}." + (plein > .88 ? " Vise 15 % de libre pour que le SSD garde sa vitesse." : "");
        if (i == 0) Recherche(); else if (i == 1) Nettoyage(); else Gros();
    }

    // ---------------- recherche ----------------
    void Recherche()
    {
        Section(_recherche); Dispatcher.BeginInvoke(DispatcherPriority.Input, () => { if (Arc.Choix == 0 && IsVisible) _q.Focus(); });
        if (_m.Index.Ready) Chercher(); else if (!_m.Index.Building) Indexer(Exemple.Actif ? [@"C:\Windows"] : App.Capture || App.Essai ? [@"C:\Program Files"] : null);
    }

    void Indexer(string[]? roots = null)
    {
        var p = new Progress<string>(s => { if (_m.Index.Building) _info.Text = "Lecture du disque… " + s; });
        Task.Run(() => _m.Index.Build(p, roots: roots)).ContinueWith(t => Dispatcher.BeginInvoke(() => { if (t.IsFaulted) App.Fenetre.Toast("Lecture du disque impossible : " + t.Exception!.InnerException!.Message, true); else Chercher(); }));
    }

    async void Chercher()
    {
        if (!_m.Index.Ready) return; var t = _q.Text;
        if (t.Trim().Length == 0)
        {
            _res.ItemsSource = null; _aide.Visibility = Visibility.Visible; _info.Text = $"{_m.Index.Count:N0} fichiers et dossiers prêts, lus en {_m.Index.BuildTime.TotalSeconds:0} s." + (Native.IsAdmin ? "" : " En administrateur, la lecture est plus rapide."); return;
        }
        _cts.Cancel(); var c = _cts = new(); var (h, n, ms) = await Task.Run(() => _m.Index.Search(t, 200)); if (c.IsCancellationRequested) return;
        _aide.Visibility = Visibility.Collapsed; _info.Text = n == 0 ? "Aucun fichier avec ce nom." : $"{n:N0} résultat{(n > 1 ? "s" : "")} en {Fmt.N(ms, "0.0")} ms" + (n > 200 ? ", les 200 meilleurs affichés." : "."); _res.ItemsSource = h;
    }

    static void Remplir(ContentControl c)
    {
        if (c.DataContext is not FileIndex.Hit h) return;
        c.Content = Cols("20 * auto auto", 16, Ico(h.IsDir ? "\uE8B7" : "\uE7C3", 16, h.IsDir ? "Accent" : "Brume"), V(1, UneLigne(T(h.Name, "Fort")), UneLigne(T(Path.GetDirectoryName(h.Path) ?? h.Path, "Petit", "Sourd"))),
            Btn("Ouvrir", () => Lancer(h.Path), "Lien").Al(v: VerticalAlignment.Center), Btn("Dossier", () => Shell.Open("explorer.exe", $"/select,\"{h.Path}\""), "Lien").Al(v: VerticalAlignment.Center));
    }
    static void Lancer(string p) { if (File.Exists(p) || Directory.Exists(p)) Shell.OpenAsUser(p); else App.Fenetre.Toast("Ce fichier n'existe plus. Clique sur « Relire le disque ».", true); }
    /// <summary>Écrit dans la recherche, pour les captures.</summary>
    public void Taper(string t) => _q.Text = t;
    void OuvrirChoix() { if (_res.SelectedItem is FileIndex.Hit h) Lancer(h.Path); }

    void Comparer()
    {
        var mot = _q.Text.Trim().Trim('*'); if (mot.Length == 0 || mot.Contains(' ')) { App.Fenetre.Toast("Écris d'abord un seul mot à chercher.", true); return; }
        if (!_m.Index.Ready) return; _info.Text = "Recherche classique en cours, 30 secondes au maximum…";
        Task.Run(() =>
        {
            double ms = Math.Max(.1, Stats.Median(Enumerable.Range(0, 5).Select(_ => _m.Index.Search(mot).ms).ToList()));
            using var c = new CancellationTokenSource(30000); var (_, lent) = FileIndex.SlowSearch(@"C:\", mot, c.Token); bool coupe = c.IsCancellationRequested; _m.Gains.RechercheRapport = lent / ms; _m.SaveGains();
            return $"Survolt : {Fmt.N(ms, "0.0")} ms. En parcourant le disque : {(coupe ? "plus de " : "")}{Fmt.N(lent / 1000)} s. {(coupe ? "Au moins " : "")}{lent / ms:N0} fois plus rapide.";
        }).ContinueWith(t => Dispatcher.BeginInvoke(() => _info.Text = t.IsFaulted ? "Comparaison impossible." : t.Result));
    }

    // ---------------- nettoyage ----------------
    void Nettoyage()
    {
        if (_items == null) { Section(Vide("Recherche de ce qui peut partir", "Cela prend quelques secondes.")); Analyser(); return; }
        var p = Pile(); int r = 2; var total = new Titre("0", 60, null, false) { HorizontalAlignment = HorizontalAlignment.Left }; var btn = Btn("Libérer", Confirmer, "Primaire"); btn.VerticalAlignment = VerticalAlignment.Bottom;
        void Calc() { var s = _items.Where(i => _coche.GetValueOrDefault(i.Id)).Sum(i => i.Taille); total.Texte = Fmt.Bytes(s); btn.IsEnabled = s > 0; }
        p.Children.Add(Cols("* auto", 24, V(12, total, T("sélectionnés. Les fichiers en cours d'utilisation seront sautés.", "Discret")), btn).Mt(0, 4, 0, 24).Rg(0)); p.Children.Add(new Filet("FiletVif"));
        foreach (var i in _items.Where(i => i.Taille > 1 << 20 || i.ParDefaut).OrderByDescending(i => i.ParDefaut).ThenByDescending(i => i.Taille))
        {
            bool verrou = i.Admin && !Native.IsAdmin && !Exemple.Actif, ouvert = !Exemple.Actif && Cleaner.Blocked(i), libre = !verrou && !ouvert && i.Taille > 0;
            if (!_coche.ContainsKey(i.Id)) _coche[i.Id] = i.ParDefaut; if (!libre) _coche[i.Id] = false;
            var c = new ToggleButton { Style = (Style)Application.Current.Resources["Case"], IsChecked = _coche[i.Id], IsEnabled = libre }; AutomationProperties.SetName(c, i.Titre); c.Checked += (_, _) => { _coche[i.Id] = true; Calc(); }; c.Unchecked += (_, _) => { _coche[i.Id] = false; Calc(); };
            var alerte = verrou ? "Demande les droits administrateur." : ouvert ? "Ferme d'abord le programme." : null;
            var li = Rangee(Cols("auto * auto", 18, c, V(1, T(i.Titre, "Fort"), T(i.Detail, "Petit"), alerte == null ? null : T(alerte, "Petit", "Accent")), T(i.Taille > 0 ? Fmt.Bytes(i.Taille) : verrou ? "" : "Propre", i.Taille > 0 ? "Mesure" : "Petit").Al(v: VerticalAlignment.Center)), 11);
            if (libre) { li.Cursor = Cursors.Hand; li.MouseLeftButtonUp += (_, e) => { if (e.OriginalSource is not DependencyObject o || !c.IsAncestorOf(o)) c.IsChecked = c.IsChecked != true; }; } p.Children.Add(li.Rg(r++));
        }
        p.Children.Add(Btn("Analyser à nouveau", () => { _items = null; Nettoyage(); }, "Lien").Al(HorizontalAlignment.Left).Mt(4, 24)); Calc(); Section(Page(p));
    }

    void Analyser()
    {
        if (_analyse) return; _analyse = true;
        Task.Run(() => { var l = Cleaner.Items(Browsers.Scan(_m.Procs.Current.Values)); Parallel.ForEach(l, new ParallelOptions { MaxDegreeOfParallelism = 4 }, Cleaner.Measure); return l; })
            .ContinueWith(t => Dispatcher.BeginInvoke(() => { _analyse = false; if (t.IsFaulted) { App.Fenetre.Toast("Analyse impossible. Détails dans survolt.log.", true); Log.Write("Analyse : " + t.Exception); return; } _items = t.Result; if (Arc.Choix == 1) Nettoyage(); }));
    }

    void Confirmer()
    {
        var l = _items!.Where(i => _coche.GetValueOrDefault(i.Id)).ToList(); var p = V(8, T("C'est définitif, ces fichiers ne passent pas par la corbeille.", "Corps", "EncreDouce", 15));
        foreach (var i in l) p.Children.Add(Cols("* auto", 12, T(i.Titre, "Corps", "Encre"), T(Fmt.Bytes(i.Taille), "Corps", "EncreDouce")).Mt(0, 6, 12));
        App.Fenetre.Dialogue($"Supprimer {Fmt.Bytes(l.Sum(i => i.Taille))} ?", p, "Supprimer", () =>
        {
            IsEnabled = false;
            Task.Run(() => l.Select(Cleaner.Clean).ToList()).ContinueWith(t => Dispatcher.BeginInvoke(() =>
            {
                IsEnabled = true; _items = null; _coche.Clear(); Choisir(Arc.Choix); if (t.IsFaulted) { App.Fenetre.Toast("Nettoyage interrompu. Détails dans survolt.log.", true); return; }
                long f = t.Result.Sum(r => r.Libere); int sk = t.Result.Sum(r => r.Ignores); _m.Gains.OctetsLiberes += f; _m.SaveGains(); App.Fenetre.Scene.Decharge();
                App.Fenetre.Toast($"{Fmt.Bytes(f)} libérés." + (sk > 0 ? $" {sk:N0} fichiers récents ou utilisés sont restés." : ""));
            }));
        }, "Annuler", true);
    }

    // ---------------- gros fichiers ----------------
    void Gros()
    {
        if (_gros == null)
        {
            var st = T("", "Petit"); Button b = null!;
            b = Btn("Chercher", () =>
            {
                b.IsEnabled = false; st.Text = "Recherche…"; var prog = new Progress<string>(s => st.Text = s);
                Task.Run(() => DiskScan.Biggest(@"C:\", 100, prog, default)).ContinueWith(t => Dispatcher.BeginInvoke(() => { _gros = t.IsFaulted ? [] : t.Result; if (Arc.Choix == 2) Gros(); }));
            }, "Primaire");
            Section(Vide("Tes plus gros fichiers", "Survolt cherche les 100 plus gros fichiers du disque C:. Il te les montre, c'est toi qui décides quoi en faire.", V(12, b.Al(HorizontalAlignment.Left), st)).Rg(1)); return;
        }
        var p = Pile(); double mx = _gros.Count > 0 ? _gros[0].Size : 1; int r = 1; p.Children.Add(T($"Ces {_gros.Count} fichiers occupent {Fmt.Bytes(_gros.Sum(f => (double)f.Size))}.", "Phrase", null, 24).Mt(0, 0, 0, 18).Rg(0)); p.Children.Add(new Filet("FiletVif"));
        foreach (var f in _gros)
            p.Children.Add(Rangee(Cols("* 120 90 auto", 16, V(1, UneLigne(T(Path.GetFileName(f.Path), "Fort")), UneLigne(T(Path.GetDirectoryName(f.Path) ?? "", "Petit", "Sourd"))), V(2, T(Fmt.Bytes(f.Size)), new Jauge { Value = f.Size / mx }), T(f.Modified.ToString("d MMM yyyy"), "Petit").Al(v: VerticalAlignment.Center), Btn("Dossier", () => Shell.Open("explorer.exe", $"/select,\"{f.Path}\""), "Lien").Al(v: VerticalAlignment.Center)), 9).Rg(r++));
        p.Children.Add(Btn("Chercher à nouveau", () => { _gros = null; Gros(); }, "Lien").Al(HorizontalAlignment.Left).Mt(4, 24)); Section(Page(p));
    }
}
