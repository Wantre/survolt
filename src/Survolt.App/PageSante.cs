using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using static Survolt.App.Ui;

namespace Survolt.App;

public sealed class Sante : Planche
{
    string? _cible; bool _occupe;
    public Sante() : base("Santé", false, "À régler", "Réparations", "Ton PC") => Actions.Children.Add(Btn("Contrôler à nouveau", Lancer));
    public override void Ouvrir(string? arg) { _cible = arg; if (arg != null) Arc.Choix = 0; Choisir(Arc.Choix); if (_m.Issues == null) Lancer(); }
    protected override void Choisir(int i) { Etat(); if (i == 0) Points(); else if (i == 1) Reparer(); else Fiche(); }

    void Etat()
    {
        if (_m.Issues is not { } l) { if (!_occupe) Phrase.Text = "Contrôle en cours…"; return; } int n = l.Count(i => i.Gravite >= Gravite.Attention); Arc.Badge(0, n);
        Phrase.Text = n == 0 ? "Tout va bien." : $"{Fmt.Plural(n, "point mérite", "points méritent")} ton attention. {l.Count - n} contrôles sur {l.Count} sont bons."; App.Fenetre.Scene.Crans(l.Count, l.Count - n);
    }

    void Lancer()
    {
        if (_occupe) return; _occupe = true; ((Button)Actions.Children[0]).IsEnabled = false; var p = new Progress<string>(s => { if (_occupe) Phrase.Text = "Contrôle : " + s.ToLower() + "…"; });
        Task.Run(() => _m.ScanHealth(p)).ContinueWith(_ => Dispatcher.BeginInvoke(() => { _occupe = false; ((Button)Actions.Children[0]).IsEnabled = true; if (_m.Issues != null) Choisir(Arc.Choix); }));
    }

    void Points()
    {
        if (_m.Issues is not { } l) { Section(new Grid()); return; } var p = Pile(); int r = 0; p.Children.Add(new Filet("FiletVif"));
        foreach (var i in l.Where(i => i.Gravite != Gravite.Bon).OrderByDescending(i => i.Gravite))
        {
            var tri = Triangle(22, i.Gravite switch { Gravite.Grave => "Grave", Gravite.Attention => "Attention", _ => "Sourd" }).Al(v: VerticalAlignment.Top).Mt(0, 4).Tip(i.Gravite switch { Gravite.Grave => "Grave", Gravite.Attention => "À surveiller", _ => "Bon à savoir" });
            var b = Rangee(Cols("24 *", 20, tri, V(5, T(i.Titre, "Titre"), T(i.Explication, "Discret"), i.Solution != null ? T(i.Solution) : null, i.Bouton != null ? Btn(i.Bouton, () => MainWindow.Suivre(i.Action)).Al(HorizontalAlignment.Left).Mt(0, 9) : null).Max(720).Al(HorizontalAlignment.Left)), 18, false).Rg(r++); p.Children.Add(b);
            if (i.Id == _cible) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => b.BringIntoView());
        }
        var ok = l.Where(i => i.Gravite == Gravite.Bon).ToList(); if (ok.Count > 0) { p.Children.Add(T("Ce qui va bien", "Legende").Mt(4, 38, 0, 10).Rg(r)); p.Children.Add(new Filet("FiletVif")); foreach (var i in ok) p.Children.Add(Rangee(Cols("24 *", 20, Ico("\uE73E", 14, "Glace").Al(v: VerticalAlignment.Top).Mt(0, 3), V(1, T(i.Titre, "Fort"), T(i.Explication, "Petit"))), 12, false).Rg(r++)); }
        Section(Page(p)); _cible = null;
    }

    void Reparer()
    {
        var p = Pile(); int n = 0; p.Children.Add(new Filet("FiletVif"));
        foreach (var r in Health.Reparations)
        {
            var b = Btn("Lancer", () => { if (r.Admin && !Native.IsAdmin) { App.Fenetre.DemanderAdmin(); return; } Task.Run(r.Lancer); App.Fenetre.Toast($"{r.Titre} : c'est parti."); }); System.Windows.Automation.AutomationProperties.SetName(b, "Lancer : " + r.Titre); p.Children.Add(Rangee(Cols("* auto", 24, V(3, T(r.Titre, "Titre"), T(r.Detail, "Discret")), b), 16).Rg(n++));
        }
        Section(Page(p));
    }

    void Fiche()
    {
        var pc = Machine.Current; var p = Pile(); int n = 0; p.Children.Add(new Filet("FiletVif")); void F(string a, string b) => p.Children.Add(Rangee(Cols("170 *", 20, T(a, "Legende").Al(v: VerticalAlignment.Center), T(b, "Phrase", null, 21)), 13, false).Rg(n++));
        F("Processeur", $"{pc.Cpu}, {pc.Cores} cœurs"); F("Carte graphique", pc.Gpu); F("Mémoire", Fmt.Bytes(pc.Ram)); F("Carte mère", pc.Board); F("Système", pc.Windows); foreach (var s in DisplayInfo.Screens().Where(s => !s.Virtual)) F(s.Primary ? "Écran principal" : "Second écran", $"{s.Width} × {s.Height} à {s.Hz} Hz"); Section(Page(p));
    }
}
