using System.Windows;
using System.Windows.Controls;
using static Survolt.App.Ui;

namespace Survolt.App;

/// <summary>Une graduation par réglage autour de la planète : elle s'allume quand le réglage est actif.</summary>
public sealed class Optimisations : Planche
{
    readonly StackPanel _liste = new(); static readonly string[] Cats = ["Tout", .. Catalogue.Categories]; Dictionary<string, TweakState> _etats = new(); bool _max;

    public Optimisations() : base("Optimisations", false, Cats) => Section(Page(_liste));
    public override void Ouvrir(string? arg) { if (_etats.Count == 0) Phrase.Text = "Lecture de tes réglages…"; if (arg != null && Catalogue.Tous.FirstOrDefault(t => t.Id == arg) is { } t) Arc.Choix = Array.IndexOf(Cats, t.Categorie); Lire(); }
    protected override void Choisir(int i) => Lignes();

    void Lire() => Task.Run(() => { var c = System.Diagnostics.Stopwatch.StartNew(); var e = Catalogue.Tous.ToDictionary(t => t.Id, t => { long a = c.ElapsedMilliseconds; var x = t.Etat(); if (App.Capture && c.ElapsedMilliseconds - a > 40) Log.Write($"État de {t.Id} : {c.ElapsedMilliseconds - a} ms"); return x; }); Dispatcher.BeginInvoke(() => { bool premier = _etats.Count == 0; var avant = _etats; _etats = e; Entete(); if (premier || avant.Any(x => e[x.Key] != x.Value) || _liste.Children.Count == 0) Lignes(); }); });
    List<Tweak> Visibles => Catalogue.Tous.Where(t => _etats.GetValueOrDefault(t.Id, TweakState.Indisponible) != TweakState.Indisponible).ToList();

    void Entete()
    {
        var l = Visibles; int on = l.Count(t => _etats[t.Id] == TweakState.Actif), reste = l.Count(t => _etats[t.Id] == TweakState.Inactif && (t.Niveau == Niveau.Recommande || _max && t.Niveau == Niveau.Maximum));
        Phrase.Text = $"{on} réglages actifs sur {l.Count}. Chacun s'annule, ta valeur d'origine est gardée."; App.Fenetre.Scene.Crans(l.Count, on);
        for (int i = 0; i < Cats.Length; i++) Arc.Badge(i, l.Count(t => (i == 0 || t.Categorie == Cats[i]) && _etats[t.Id] == TweakState.Inactif && t.Niveau == Niveau.Recommande));
        Actions.Children.Clear(); Actions.Children.Add(Segments("niveau", _max ? 1 : 0, ("Équilibré", () => { if (_max) { _max = false; Entete(); } }), ("Maximum", () => { if (!_max) { _max = true; Entete(); } })).Tip("Maximum ajoute les réglages qui retirent un peu de confort : animations, transparence, widgets"));
        var b = Btn(reste == 0 ? "Tout est appliqué" : reste == 1 ? "Appliquer le réglage" : $"Appliquer les {reste} réglages", () => Accueil.Appliquer(this, Lire, _max), "Primaire"); b.IsEnabled = reste > 0; b.Margin = new(18, 0, 0, 0); Actions.Children.Add(b);
    }

    void Lignes()
    {
        if (_etats.Count == 0) return; _liste.Children.Clear(); _liste.Children.Add(new Filet()); int r = 0;
        foreach (var t in Visibles.Where(t => Arc.Choix == 0 || t.Categorie == Cats[Arc.Choix]).OrderBy(t => Arc.Choix == 0 ? _etats[t.Id] == TweakState.Inactif && t.Niveau == Niveau.Recommande ? 0 : 1 : 0).ThenBy(t => t.Niveau)) _liste.Children.Add(Ligne(t).Rg(r++));
        _liste.Children.Add(Btn("Remettre le PC comme avant", ToutAnnuler, "Lien").Al(HorizontalAlignment.Left).Mt(4, 26).Rg(r));
    }

    FrameworkElement Ligne(Tweak t)
    {
        bool on = _etats[t.Id] == TweakState.Actif; var notes = new List<string>();
        if (t.Niveau == Niveau.AuChoix) notes.Add("question de goût"); if (t.Niveau == Niveau.Maximum) notes.Add("mode Maximum");
        if (t.Apres != Apres.Rien) notes.Add(t.Apres switch { Apres.Redemarrage => "actif après redémarrage", Apres.Session => "actif à la prochaine session", _ => "actif après relance de l'explorateur" }); if (t.Admin && !Native.IsAdmin) notes.Add("droits administrateur");
        var levier = Levier(on, t.Titre, v => { bool ok = App.Fenetre.Essayer(() => { if (v) t.Appliquer(_m.Journal); else t.Annuler(_m.Journal); }); if (ok) Task.Delay(280).ContinueWith(_ => Dispatcher.BeginInvoke(Lire)); return ok; });
        var bas = string.Join(", ", notes); if (bas.Length > 0) bas = char.ToUpper(bas[0]) + bas[1..] + ".";
        if (t.Contrepartie != null) bas = $"En échange : {char.ToLower(t.Contrepartie[0])}{t.Contrepartie[1..]} {bas}".Trim();
        return Rangee(Cols("auto * auto", 22, new Force(t.Impact).Al(v: VerticalAlignment.Center), V(3, T(t.Titre, "Titre"), T(t.Effet, "Discret"), bas.Length > 0 ? T(bas, "Petit", "Sourd") : null), levier));
    }

    void ToutAnnuler()
    {
        int n = _m.Journal.Items.Count; if (n == 0) { App.Fenetre.Toast("Rien à annuler : Survolt n'a encore rien modifié."); return; }
        App.Fenetre.Dialogue("Remettre le PC comme avant ?", $"Survolt va rendre {Fmt.Plural(n, "valeur modifiée", "valeurs modifiées")} à leur état d'origine : réglages Windows, plan d'alimentation, DNS et pilote NVIDIA.", "Tout annuler", () => Task.Run(_m.UndoEverything).ContinueWith(r => Dispatcher.BeginInvoke(() =>
        {
            var (ok, kept, bad) = r.Result; App.Fenetre.Toast(bad > 0 ? $"{ok} valeurs rendues, {bad} demandent les droits administrateur." : $"{Fmt.Plural(ok, "valeur rendue", "valeurs rendues")}." + (kept > 0 ? $" {kept} avaient été changées ailleurs et sont restées." : ""), bad > 0); Lire();
        })));
    }
}
