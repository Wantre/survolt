using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using static Survolt.App.Ui;

namespace Survolt.App;

public sealed class Applications : Planche
{
    const string Colonnes = "* 106 74 48 112 38"; const double Haut = 58;
    sealed class Ligne { public required Border Box; public required TextBlock Cpu, Ram, Gpu, Etat; public required Jauge J; public required AppGroup G; public int Rang = -1; }

    readonly StackPanel _apps = new(); readonly Dictionary<string, Ligne> _lignes = new(StringComparer.OrdinalIgnoreCase); readonly int _session = Process.GetCurrentProcess().SessionId; readonly UIElement _marche; int _tri, _n;

    public Applications() : base("Applications", false, "Ce qui tourne", "Au démarrage")
    {
        var tri = Segments("tri", _tri, ("Processeur", () => { _tri = 0; Liste(); }), ("Mémoire", () => { _tri = 1; Liste(); }), ("Carte graphique", () => { _tri = 2; Liste(); }));
        TextBlock L(string t) => T(t, "Legende", null, 10); var tete = new Border { BorderBrush = B("FiletVif"), BorderThickness = new(0, 0, 0, 1), Padding = new(4, 0, 39, 8), Child = Cols(Colonnes, 12, L("Programme"), L("Processeur"), L("Mémoire"), L("GPU"), L("Pilote"), null) };
        _marche = Rows("auto auto *", 0, tri.Al(HorizontalAlignment.Left).Mt(0, 0, 0, 20).Rg(1), tete.Rg(2), Page(_apps).Rg(3)); Section(_marche);
    }
    public override void Ouvrir(string? arg) { if (arg == "demarrage") Arc.Choix = 1; else if (Arc.Choix == 0) Liste(); else Demarrage(); }
    public override void Tick() { if (Arc.Choix == 0 && _n++ % 2 == 0) Liste(); }
    protected override void Choisir(int i) { if (i == 0) { Section(_marche); Liste(); } else Demarrage(); }

    // ---------------- ce qui tourne ----------------
    bool _lit;
    void Liste()
    {
        if (_lit) return; _lit = true;
        Task.Run(() => AppList.Build(_m.Procs, _m.Monitor.GpuByPid, _m.Governor.Active, _m.RuleOf, _session)).ContinueWith(t => Dispatcher.BeginInvoke(() => { _lit = false; if (t.IsFaulted) Log.Write("Programmes : " + t.Exception); else if (Arc.Choix == 0 && IsLoaded) Dessiner(t.Result); }));
    }
    void Dessiner(List<AppGroup> l)
    {
        if (l.Count == 0) return; double pct = _m.Monitor.Last.RamPct;
        Phrase.Text = $"{l.Count} programmes occupent {Fmt.Bytes(l.Sum(g => (double)g.Ram))} de mémoire. Les {pct:0} % utilisés sont allumés sur le cadran."; App.Fenetre.Scene.Crans(27, (int)Math.Round(27 * pct / 100));
        double Val(AppGroup g) => _tri switch { 0 => g.Cpu, 1 => g.Ram, _ => g.Gpu };
        l = l.OrderByDescending(g => _tri == 1 ? g.Ram : Math.Round(Val(g), 1)).ThenByDescending(g => g.Ram).Take(40).ToList(); double mx = _tri == 1 ? l.Max(g => g.Ram) : Math.Max(5, l.Max(Val));
        // Réordonner sous la souris ferait cliquer sur la mauvaise appli
        bool fige = _apps.IsMouseOver && _apps.Children.Count > 0; var garde = new List<Ligne>();
        foreach (var g in l)
        {
            if (!_lignes.TryGetValue(g.Exe, out var x)) { if (fige) continue; _lignes[g.Exe] = x = Creer(g); }
            x.G = g; x.Cpu.Text = g.Cpu < .05 ? "0 %" : $"{Fmt.N(g.Cpu)} %"; x.Ram.Text = Fmt.Bytes(g.Ram); x.Gpu.Text = g.Gpu < .5 ? "" : $"{g.Gpu:0} %"; x.J.Value = Val(g) / mx;
            (x.Etat.Text, var c) = g.Rule switch
            {
                AppRule.NePasToucher => ("Laissé tranquille", "Brume"), AppRule.ToujoursRapide => ("Toujours prioritaire", "Glace"), AppRule.ToujoursCalmer => ("Toujours en retrait", "Brume"),
                _ => g.Lane switch { Lane.Calme => ("En retrait", "Brume"), Lane.Soute => ("Après le jeu", "Brume"), Lane.Freine => ("Freiné", "Accent"), Lane.Rapide => ("Prioritaire", "Glace"), _ => (g.Vital ? "Protégé" : "", "Sourd") },
            };
            x.Etat.Foreground = B(c); garde.Add(x);
        }
        if (fige || garde.Select(x => x.Box).SequenceEqual(_apps.Children.Cast<Border>())) return;
        _apps.Children.Clear(); int r = 0;
        foreach (var x in garde)
        {
            // Chaque ligne glisse de son ancienne place à la nouvelle
            int avant = x.Rang; x.Rang = r; _apps.Children.Add(x.Box); if (avant >= 0 && avant != r && !Scene.Immobile) { var t = new TranslateTransform(); x.Box.RenderTransform = t; t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(Math.Clamp((avant - r) * Haut, -420, 420), 0, TimeSpan.FromMilliseconds(520)) { EasingFunction = new QuinticEase { EasingMode = EasingMode.EaseOut } }); }
            r++;
        }
        foreach (var x in _lignes.Values.Except(garde)) x.Rang = -1;
        if (_lignes.Count > 150) foreach (var k in _lignes.Keys.Except(l.Select(g => g.Exe), StringComparer.OrdinalIgnoreCase).ToList()) _lignes.Remove(k);
    }

    Ligne Creer(AppGroup g)
    {
        var plus = IcoBtn("\uE712", "Actions pour " + g.Nom, () => { }); var j = new Jauge(); TextBlock M(string s = "Corps") => UneLigne(T("", s)).Al(v: VerticalAlignment.Center); TextBlock cpu = T(""), ram = M(), gpu = M(), etat = M("Petit");
        var nom = Cols("24 *", 14, Icone(g.Path), V(0, UneLigne(T(g.Nom, "Fort")), UneLigne(T(g.Exe + ".exe", "Petit", "Sourd"))).Al(v: VerticalAlignment.Center)); var box = Rangee(Cols(Colonnes, 12, nom, V(2, cpu, j).Al(v: VerticalAlignment.Center), ram, gpu, etat, plus), 4); box.Height = Haut;
        var x = new Ligne { Box = box, Cpu = cpu, Ram = ram, Gpu = gpu, Etat = etat, J = j, G = g }; plus.Click += (_, _) => Menu(x, plus); return x;
    }

    void Menu(Ligne x, UIElement at)
    {
        var g = x.G; var c = new ContextMenu { PlacementTarget = at, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        void Item(string t, Action a, bool on = false, bool actif = true) { var i = new MenuItem { Header = t, IsChecked = on, IsEnabled = actif }; i.Click += (_, _) => a(); c.Items.Add(i); }
        foreach (var (t, r) in new[] { ("Laisser le pilote décider", AppRule.Auto), ("Toujours prioritaire", AppRule.ToujoursRapide), ("Toujours en retrait", AppRule.ToujoursCalmer), ("Ne jamais toucher", AppRule.NePasToucher) })
            Item(t, () => { _m.SetRule(g.Exe, r); App.Fenetre.Toast($"{g.Nom} : {t.ToLower()}."); Liste(); }, g.Rule == r);
        Item("Ouvrir son dossier", () => Shell.Open("explorer.exe", $"/select,\"{g.Path}\""), actif: g.Path.Length > 0);
        Item("Fermer le programme", () => App.Fenetre.Dialogue($"Fermer {g.Nom} ?", "Ce qui n'est pas enregistré sera perdu.", "Fermer le programme",
            async () => App.Fenetre.Toast(await AppList.Close(g) ? $"{g.Nom} est fermé." : $"{g.Nom} refuse de se fermer. Essaie en administrateur."), "Annuler", true), actif: !g.Vital || g.Exe.StartsWith("Discord"));
        c.IsOpen = true;
    }

    // ---------------- au démarrage ----------------
    void Demarrage()
    {
        Phrase.Text = "Coupe ce que tu n'utilises pas tous les jours. Rien n'est désinstallé."; var p = Pile(); p.Children.Add(T("Lecture…", "Discret")); Section(Page(p));
        Task.Run(() => Startup.Scan(_m.Procs.Current.Values)).ContinueWith(t => Dispatcher.BeginInvoke(() =>
        {
            if (Arc.Choix != 1) return; p.Children.Clear(); if (t.IsFaulted) { p.Children.Add(T("Lecture impossible. Détails dans survolt.log.", "Discret")); return; }
            var l = t.Result; int on = l.Count(i => i.Actif), r = 0; App.Fenetre.Scene.Crans(l.Count, on); Phrase.Text = $"{on} programmes sur {l.Count} se lancent avec Windows. Coupe ce que tu n'utilises pas tous les jours.";
            foreach (var (titre, sel) in new[] { ("Se lancent avec Windows", true), ("Coupés", false) })
            {
                var q = l.Where(i => i.Actif == sel).ToList(); if (q.Count == 0) continue; p.Children.Add(T(titre, "Legende").Mt(4, r == 0 ? 0 : 34, 0, 10).Rg(r)); p.Children.Add(new Filet("FiletVif"));
                foreach (var i in q) p.Children.Add(LigneDemarrage(i).Rg(r++));
            }
        }));
    }
    static FrameworkElement LigneDemarrage(StartupItem i)
    {
        bool existe = File.Exists(i.Exe); var detail = i.Conseil != null ? T(i.Conseil, "Petit") : UneLigne(T(existe || i.TaskPath != null ? i.Exe : "Le programme n'existe plus sur le disque.", "Petit", "Sourd"));
        return Rangee(Cols("24 * 74 auto", 16, Icone(existe ? i.Exe : ""), V(1, T(i.Nom, "Fort"), detail), T(i.Ram > 0 ? Fmt.Bytes(i.Ram) : "").Al(v: VerticalAlignment.Center).Tip("Mémoire occupée en ce moment"),
            Levier(i.Actif, i.Nom, v => App.Fenetre.Essayer(() => Startup.Set(i, v), v ? $"{i.Nom} se lancera avec Windows." : $"{i.Nom} ne se lancera plus avec Windows."))), 11).Tip("Lancé par : " + i.Source);
    }
}
