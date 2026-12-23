using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static Survolt.App.Ui;
using Activity = Survolt.Core.Activity;

namespace Survolt.App;

/// <summary>L'état du PC en un mot, la planète pour cadran, et ce qu'il y a à faire.</summary>
public sealed class Accueil : UserControl, IPage
{
    readonly Engine _m = App.Moteur; readonly Titre _etat = new("", 124, null, true, 4) { HorizontalAlignment = HorizontalAlignment.Left };
    readonly TextBlock _phrase = T("", "Phrase", null, 23), _gain = T("", "Corps", "Brume", 14); readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal }, _journal = new(), _regler = new(); readonly FrameworkElement _ligneGain;
    string _sigEvt = "", _sigAct = "", _sigScene = ""; bool _scan; int _pending = -1, _elan; bool _charge; DateTime _pendingAt;

    public Accueil()
    {
        _phrase.MaxWidth = 560; _phrase.HorizontalAlignment = HorizontalAlignment.Left; _gain.MaxWidth = 470; _gain.HorizontalAlignment = HorizontalAlignment.Left; _ligneGain = Cols("auto *", 12, Triangle(11).Al(v: VerticalAlignment.Top).Mt(0, 6), _gain).Rg(4); _ligneGain.Visibility = Visibility.Collapsed;
        var haut = V(0, _etat, _phrase.Mt(0, 26).Rg(1), _actions.Mt(0, 28).Rg(3), _ligneGain.Mt(0, 22)); haut.Margin = new(40, 44, 0, 0);
        var bas = Cols("* 34 *", 0, Bloc("À régler", _regler), null, Bloc("Journal du pilote", new Border { Height = 118, ClipToBounds = true, Child = _journal })).Mt(40, 0, 0, 20).Al(HorizontalAlignment.Left).Rg(6);
        // Les deux colonnes s'arrêtent là où commence la planète
        SizeChanged += (_, e) => { double w = e.NewSize.Width, h = App.Fenetre.Scene.ActualHeight, r = h * .54, dy = 200; bas.Width = Math.Clamp(w * .79 - Math.Sqrt(Math.Max(0, r * r - dy * dy)) - 40 - 34, 420, 640); };
        Content = Rows("auto * auto", 0, haut, null, bas);
    }

    public void Ouvrir(string? arg)
    {
        _sigScene = ""; Placer(); var h = B("Glace");
        App.Fenetre.Scene.Anneaux(new Anneau { K = 1.43, De = 90, Balayage = 58, Nom = "Processeur" }, new Anneau { K = 1.32, De = 90, Balayage = 58, Nom = "Graphique" }, new Anneau { K = 1.21, De = 90, Balayage = 58, Nom = "Mémoire" }, new Anneau { K = 1.10, De = 90, Balayage = 58, Nom = "Disque" });
        Tick(); _etat.Assembler(60); Regler();
        if (_scan) return; _scan = true; Task.Run(() => { _m.ScanHealth(); Dispatcher.BeginInvoke(Regler); });
    }
    public void Fermer() { }

    /// <summary>La lumière raconte l'état : bleu au calme, rouge en jeu, ambre sous la charge, nuit au repos, éclipse si le pilote est coupé.</summary>
    void Placer()
    {
        bool on = _m.Settings.Auto; var a = _m.Plan.Activity; var p = on && a == Activity.Jeu ? Palette.Cramoisi : on && _charge ? Palette.Ambre : Palette.Azur; var sig = $"{on}{a == Activity.Repos}{p.Accent}"; if (sig == _sigScene) return;
        bool premier = _sigScene == ""; _sigScene = sig; App.Fenetre.Scene.Aller(Lieux.Accueil(p, on, on && a == Activity.Repos), premier ? .14 : .02, premier ? 1.25 : 1.8);
    }

    void Compter()
    {
        if ((DateTime.Now - _pendingAt).TotalSeconds < 20) return; _pendingAt = DateTime.Now;
        Task.Run(() => { int n = _m.Pending(false).Count; Dispatcher.BeginInvoke(() => { _pending = n; Actions(); }); });
    }

    public void Tick()
    {
        var s = _m.Monitor.Last; var g = s.Gpu; var p = _m.Plan; bool on = _m.Settings.Auto;
        // Il faut trois secondes nettes pour changer d'état : le mot ne clignote pas au moindre pic
        _elan = (_charge ? s.Cpu < 70 : s.Cpu > 85) ? _elan + 1 : 0; if (_elan >= 3) { _charge = !_charge; _elan = 0; } Placer(); Compter();
        _etat.Texte = !on ? "En pause" : p.Activity switch { Activity.Jeu => "En jeu", Activity.Repos => "Repos", _ => _charge ? "Chargé" : "Fluide" };
        _phrase.Text = !on ? "Le pilote est coupé. Rallume-le en bas à droite quand tu veux." : p.Activity == Activity.Jeu && _m.GameFps.Valid ? $"{p.Game!.Nom} tourne à {_m.GameFps.Average:0} images par seconde." : _charge && !p.Lanes.ContainsValue(Lane.Freine) ? "Ton processeur est très sollicité. Je surveille qui abuse." : p.Why;
        App.Fenetre.Scene.Valeurs((s.Cpu / 100, $"{s.Cpu:0} %"), (g.Load / 100, $"{g.Load:0} %"), (s.RamPct / 100, $"{s.RamPct:0} %"), (s.DiskPct / 100, $"{s.DiskPct:0} %")); Journal(); Gain();
    }

    void Actions()
    {
        var der = _m.Games.All.Where(g => !g.Masque && g.Dernier != null).MaxBy(g => g.Dernier); int usure = _m.Systemes.CalculerUsure().Note; bool use = usure >= 45; var sig = $"{_pending}{der?.Id}{use}"; if (sig == _sigAct) return; _sigAct = sig; _actions.Children.Clear();
        void Suite(Button b) { b.Margin = new(_actions.Children.Count > 0 ? 14 : 0, 0, 0, 0); _actions.Children.Add(b); }
        if (_pending > 0) { Suite(Btn("Survolter mon PC", Survolter, "Primaire")); Suite(Btn(_pending == 1 ? "Voir le réglage proposé" : $"Voir les {_pending} réglages proposés", () => App.Fenetre.Aller("optimisations"))); }
        else Suite(Btn("Mesurer mon PC", () => App.Fenetre.Aller("gains"), "Primaire"));
        if (use) Suite(Btn("Remettre à neuf", () => App.Fenetre.Aller("renaissance")).Tip("Ton PC a besoin d'un coup de neuf : Renaissance le fait sans redémarrer")); else if (der != null) Suite(Btn("Reprendre " + (der.Nom.Length > 22 ? der.Nom[..20].TrimEnd() + "…" : der.Nom), () => Jeux.Lancer(der)));
    }

    void Survolter()
    {
        if (_m.Gains.Avant == null) App.Fenetre.Dialogue("On mesure avant de commencer ?", "Survolt chronomètre d'abord ton PC pendant une vingtaine de secondes, puis applique les réglages. C'est ce qui permettra de te montrer le vrai gain ensuite.", "Mesurer puis survolter", () => App.Fenetre.Aller("gains:avant"));
        else Appliquer(this, () => { _pendingAt = default; Compter(); });
    }

    /// <summary>Applique tout ce qui est recommandé et raconte le résultat.</summary>
    public static void Appliquer(UserControl page, Action done, bool max = false)
    {
        App.Fenetre.Scene.Decharge(); page.IsEnabled = false;
        Task.Run(() => App.Moteur.ApplyAll(max)).ContinueWith(t => page.Dispatcher.BeginInvoke(() =>
        {
            page.IsEnabled = true; done(); if (t.IsFaulted) { App.Fenetre.Toast(t.Exception!.InnerException!.Message, true); return; } var (ok, adm, err) = t.Result;
            if (adm > 0) App.Fenetre.Dialogue(ok > 0 ? $"{Fmt.Plural(ok, "réglage appliqué", "réglages appliqués")}, {adm} en attente" : "Il manque les droits administrateur",
                $"{Fmt.Plural(adm, "réglage touche", "réglages touchent")} à Windows lui-même. Relance Survolt en administrateur pour les activer aussi.", "Relancer Survolt", () => { if (App.Elever("optimisations")) ((App)Application.Current).Fermer(); }, "Plus tard");
            else if (err.Count > 0) App.Fenetre.Toast(err[0], true);
            else App.Fenetre.Toast(ok > 0 ? $"{Fmt.Plural(ok, "réglage appliqué", "réglages appliqués")}. Redémarre quand tu peux pour tout activer." : "Tout était déjà en place.");
        }));
    }

    void Regler()
    {
        _regler.Children.Clear(); var l = _m.Issues?.Where(i => i.Gravite >= Gravite.Attention).Take(3).ToList();
        if (l == null) { _regler.Children.Add(T("Contrôle en cours…", "Discret")); return; } if (l.Count == 0) { _regler.Children.Add(T("Rien à signaler.", "Discret")); return; }
        foreach (var i in l)
        {
            var b = Btn("", () => App.Fenetre.Aller("sante:" + i.Id), "Nu"); var t = T(i.Titre); b.Padding = new(0, 0, 0, 11); b.Content = Cols("auto *", 12, Triangle(11, i.Gravite == Gravite.Grave ? "Grave" : "Attention").Al(v: VerticalAlignment.Top).Mt(0, 6), t);
            b.MouseEnter += (_, _) => t.Foreground = B("Accent"); b.MouseLeave += (_, _) => t.Foreground = B("Glace"); AutomationProperties.SetName(b, i.Titre); _regler.Children.Add(b);
        }
    }

    void Journal()
    {
        AutoEvent[] e; lock (_m.Events) e = _m.Events.Take(4).ToArray(); var sig = e.Length == 0 ? "vide" : string.Join("|", e.Select(x => x.Text)); if (sig == _sigEvt) return; _sigEvt = sig; _journal.Children.Clear();
        if (e.Length == 0) { _journal.Children.Add(T("Rien à faire pour l'instant. Chaque action du pilote s'écrira ici.", "Discret")); return; }
        foreach (var x in e) _journal.Children.Add(Cols("44 *", 8, T(x.When.ToString("HH:mm"), "Legende", "Sourd").Mt(0, 3), T(x.Text)).Mt(0, 0, 0, 9));
    }

    void Gain()
    {
        var g = _m.Gains; var l = new List<string>(); if (g.Charge is { GainTravail: > 3 } c) l.Add($"{Fmt.N(1 + c.GainTravail / 100, "0.0")} fois plus de puissance pour ton appli quand le PC est surchargé");
        if (g.RechercheRapport > 1) l.Add($"recherche de fichiers {Math.Min(9999, g.RechercheRapport):N0} fois plus rapide"); if (g.OctetsLiberes > 1 << 20) l.Add($"{Fmt.Bytes(g.OctetsLiberes)} rendus au disque");
        _ligneGain.Visibility = l.Count > 0 ? Visibility.Visible : Visibility.Collapsed; if (l.Count > 0) _gain.Text = "Mesuré ici : " + string.Join(", ", l) + ".";
    }
}
