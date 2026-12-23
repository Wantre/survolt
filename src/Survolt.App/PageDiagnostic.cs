using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using static Survolt.App.Ui;

namespace Survolt.App;

/// <summary>Le PC examiné pièce par pièce, chronométré, puis amélioré étape par étape avec une mesure avant et après chacune.</summary>
public sealed class PageDiagnostic : Planche
{
    const int Vue = 0, Etapes = 1, Regler = 2, Noire = 3, Reparer = 4;
    string? _cible; bool _occupe; string? _ouvert; readonly Button _examiner, _optimiser; List<Diagnostic.Travail>? _prevu; Diagnostic D => _m.Diagnostic;
    public PageDiagnostic() : base("Diagnostic", false, "Les douze domaines", "Étapes mesurées", "À régler", "Boîte noire", "Réparations")
    {
        _examiner = Btn("Examiner", () => Lancer(true)); _optimiser = Btn("Optimiser et mesurer", Demander, "Primaire"); Actions.Children.Add(_examiner); _optimiser.Margin = new(12, 0, 0, 0); Actions.Children.Add(_optimiser);
    }
    public override void Ouvrir(string? arg)
    {
        if (arg == "depart") { Premier(); return; } if (arg == "etapes") Arc.Choix = Etapes; else if (arg == "noire") Arc.Choix = Noire; else if (arg == "reparer") Arc.Choix = Reparer; else if (Diagnostic.Liste.Any(x => x.id == arg)) { _ouvert = arg; Arc.Choix = Vue; } else if (arg != null) { _cible = arg; Arc.Choix = Regler; }
        Choisir(Arc.Choix); if (D.Domaines == null) Lancer(false);
    }
    protected override void Choisir(int i) { Etat(); switch (i) { case Vue: Domaines(); break; case Etapes: Parcours(); break; case Regler: Points(); break; case Noire: Incidents(); break; default: Reparations(); break; } }

    void Etat()
    {
        if (_occupe) return; if (D.Domaines is not { } l) { Phrase.Text = "Examen en cours…"; return; } int n = l.Sum(d => d.Points.Count(p => p.Gravite >= Gravite.Attention)), att = l.Sum(d => d.EnAttente); Arc.Badge(Regler, n);
        Phrase.Text = $"Ton PC obtient {D.Note} sur 100. " + (n > 0 ? $"{Fmt.Plural(n, "point mérite", "points méritent")} ton attention" : "Rien ne va de travers") + (att > 0 ? $", {Fmt.Plural(att, "réglage attend", "réglages attendent")}." : "."); App.Fenetre.Scene.Crans(100, D.Note);
    }
    void Occuper(bool oui) { _occupe = oui; _examiner.IsEnabled = _optimiser.IsEnabled = !oui; }

    // ---------------- lancer ----------------
    /// <summary>L'examen seul se fait à chaque visite. Le bouton ajoute les mesures, qui font travailler le PC une quinzaine de secondes.</summary>
    async void Lancer(bool mesurer)
    {
        if (_occupe || mesurer && Refuse()) return; Occuper(true); var p = new Progress<string>(s => { if (_occupe) Phrase.Text = $"Examen : {s.ToLower()}…"; }); var q = new Progress<(string, double)>(x => { if (_occupe) Phrase.Text = $"Chronométrage : {x.Item1.ToLower()}, {x.Item2 * 100:0} %"; });
        try { await Task.Run(() => D.Examiner(p)); if (mesurer) await Task.Run(() => D.Referencer(q)); } catch (Exception e) { Log.Write("Examen : " + e); App.Fenetre.Toast("Examen interrompu : " + e.Message, true); } Occuper(false); _prevu = null; Choisir(Arc.Choix);
    }
    bool Refuse()
    {
        string? r = _m.Plan.Game is { } g && !Exemple.Actif ? $"Quitte d'abord {g.Nom} : les mesures seraient fausses et le jeu ralentirait." : _m.Antenne.Pids.Count > 0 && !Exemple.Actif ? "Un direct ou un enregistrement est en cours. Attends qu'il soit fini." : null; if (r != null) App.Fenetre.Toast(r, true); return r != null;
    }
    /// <summary>Première ouverture après l'installation : tout l'enchaînement, sans rien demander de plus.</summary>
    async void Premier()
    {
        Choisir(Arc.Choix); if (_occupe) return; if (Refuse()) { Lancer(false); return; } _m.Settings.PremierDiagnostic = false; _m.SaveSettings(); Occuper(true); var p = new Progress<string>(s => { if (_occupe) Phrase.Text = $"Examen : {s.ToLower()}…"; });
        try { await Task.Run(() => { D.Examiner(p); _prevu = D.Prevoir(_m.Settings.NiveauMax); }); } catch (Exception e) { Log.Write("Premier examen : " + e); } Occuper(false); Choisir(Arc.Choix); await Task.Delay(1200); if (!_occupe && IsVisible) Optimiser(); else if (!_occupe) Lancer(true);
    }
    async void Demander()
    {
        if (_occupe || Refuse()) return; Arc.Choix = Etapes; Occuper(true); Phrase.Text = "Je prépare les étapes…"; List<Diagnostic.Travail> juste = [], fond = []; try { (juste, fond) = await Task.Run(() => (D.Prevoir(false), D.Prevoir(true))); } catch (Exception e) { Log.Write("Étapes : " + e); } Occuper(false); bool max = _m.Settings.NiveauMax; _prevu = max ? fond : juste; Choisir(Etapes); if (juste.Count + fond.Count == 0) { App.Fenetre.Toast("Tout est déjà en place."); return; }
        static string Dire(List<Diagnostic.Travail> l) { int n = l.Sum(t => t.Reglages.Count), e = l.Count(t => t.Epreuve != null); return (n > 0 ? $"{Fmt.Plural(n, "réglage", "réglages")} à poser, chacun chronométré avant et après. Ce qui ralentit ton PC est annulé aussitôt, et tout le reste peut s'annuler plus tard. " : "Tous ces réglages sont déjà posés. ") + (e > 0 ? $"Puis {Fmt.Plural(e, "système passe", "systèmes passent")} à l'épreuve sur ton PC. " : "") + "Compte deux minutes, sans toucher au PC."; }
        var texte = T(Dire(_prevu), "Corps", "EncreDouce", 15); int plus = fond.Sum(t => t.Reglages.Count) - juste.Sum(t => t.Reglages.Count); var choix = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 0, 0, 16) }; foreach (var (nom, m) in new[] { ("Équilibré", false), ("Maximum", true) }) { var k = m; var r = Radio(nom, "niveau", "Segment", k == max, () => { max = k; _prevu = k ? fond : juste; texte.Text = Dire(_prevu); Parcours(); }); r.Foreground = B("Encre"); choix.Children.Add(r); }
        App.Fenetre.Dialogue("Optimiser et mesurer ?", V(0, plus > 0 ? choix : null, texte, plus > 0 ? T("Maximum retire aussi les animations, la transparence et les widgets de Windows.", "Petit", "EncreDouce").Mt(0, 10) : null, !Native.IsAdmin && !Exemple.Actif && fond.Any(t => t.Reglages.Any(r => r.Admin)) ? T("Sans les droits administrateur, une partie sera laissée de côté.", "Petit", "EncreDouce").Mt(0, 6) : null), "Commencer", () => { _m.Settings.NiveauMax = max; _m.SaveSettings(); Optimiser(); });
    }
    async void Optimiser()
    {
        Occuper(true); var q = new Progress<(string, double)>(x => { if (_occupe) Phrase.Text = $"{x.Item1}, {x.Item2 * 100:0} %"; }); List<EtapeMesuree> l = []; try { l = await Task.Run(() => { if (D.Carnet.Depart.Count == 0) D.Referencer(q); var r = D.Optimiser(_prevu ?? D.Prevoir(_m.Settings.NiveauMax), q); D.Examiner(); return r; }); } catch (Exception e) { Log.Write("Optimiser : " + e); App.Fenetre.Toast("Interrompu : " + e.Message, true); }
        Occuper(false); _prevu = null; Choisir(Arc.Choix = Etapes); int n = l.Count(x => x.Verdict == Verdict.Mieux), g = l.Sum(x => x.Annulee ? 0 : x.Gestes.Count); App.Fenetre.Scene.Decharge(); App.Fenetre.Toast(g == 0 ? "Rien de plus à poser. Les systèmes mis à l'épreuve sont dans la liste." : $"{Fmt.Plural(g, "amélioration posée", "améliorations posées")}, {(n == 0 ? "sans écart net à la mesure pour l'instant" : $"{Fmt.Plural(n, "gain confirmé", "gains confirmés")} par la mesure")}." + (l.Any(x => x.PlusTard) ? " Redémarre quand tu peux pour tout activer." : ""));
    }

    // ---------------- les douze domaines ----------------
    static Brush Teinte(int note) => note >= 90 ? B("Glace") : note >= 60 ? Scene.Accent : B("Grave");
    static string Suite(Repere? d, Repere? v) => Repere.Juger(d, v) switch { Verdict.Mieux => $", contre {d!.Nombre} au départ", Verdict.MoinsBien => $", contre {d!.Nombre} au départ : moins bien aujourd'hui", _ => "" };
    void Domaines()
    {
        if (D.Domaines is not { } l) { Section(Page(Vide("Je regarde tout", "Processeur, mémoire, disques, écran, réseau, chaleur, pannes passées : une dizaine de secondes suffisent."))); return; } var p = Pile(); int n = 0; p.Children.Add(new Filet("FiletVif"));
        foreach (var d in l)
        {
            D.Carnet.Depart.TryGetValue(d.Id, out var dep); D.Carnet.Dernier.TryGetValue(d.Id, out var der); var plus = new StackPanel { Margin = new(154, 0, 0, 16), Visibility = d.Id == _ouvert ? Visibility.Visible : Visibility.Collapsed }; var tri = Triangle(10, "Sourd"); tri.RenderTransformOrigin = new(.5, .5); tri.RenderTransform = new RotateTransform(d.Id == _ouvert ? 0 : -90);
            foreach (var (a, v) in d.Faits) plus.Children.Add(Cols("190 *", 14, T(a, "Discret"), T(v, "Corps")).Mt(0, 3)); if (d.Id == "processeur" && Boussole.Connue is { } c) plus.Children.Add(new CarteVue(c).Mt(0, 16, 0, 4)); foreach (var i in d.Points) { var id = i.Id; plus.Children.Add(Btn(i.Titre, () => { _cible = id; Arc.Choix = Regler; }, "Lien").Al(HorizontalAlignment.Left).Mt(0, 8)); }
            var nom = new Titre(d.Nom, 23, null, false, 3, false) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 4, 0, 0) }; var texte = V(3, T(d.Phrase, "Titre"), der != null ? T($"{der.Nom} : {der.Texte}{Suite(dep, der)}", "Discret") : null);
            var b = Btn("", () => { bool on = plus.Visibility != Visibility.Visible; plus.Visibility = on ? Visibility.Visible : Visibility.Collapsed; ((RotateTransform)tri.RenderTransform).Angle = on ? 0 : -90; _ouvert = on ? d.Id : null; if (on) Apparaitre(plus); }, "Nu"); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Padding = new(4, 14, 14, 15); AutomationProperties.SetName(b, $"{d.Nom}, {d.Note} sur 100. {d.Phrase}");
            b.Content = Cols("132 * 120 38 14", 18, nom, texte, new Jauge(Teinte(d.Note)) { Value = d.Note / 100.0, VerticalAlignment = VerticalAlignment.Center }, T($"{d.Note}", "Phrase", null, 24).Al(HorizontalAlignment.Right, VerticalAlignment.Center), tri);
            p.Children.Add(new Border { BorderBrush = B("Filet"), BorderThickness = new(0, 0, 0, 1), Child = V(0, b, plus) }.Rg(n++)); if (d.Id == _ouvert) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => plus.BringIntoView());
        }
        if (D.Carnet.Dernier.Count == 0) p.Children.Add(T("Le bouton Examiner chronomètre aussi ton processeur, ta mémoire, ta carte graphique et tes disques. Ces temps servent de point de départ.", "Discret").Mt(4, 20).Rg(n)); Section(Page(p));
    }

    // ---------------- étapes mesurées ----------------
    static string Dire(EtapeMesuree x) => x.Annulee ? "Ça ralentissait ton PC : annulé aussitôt." : x.Verdict switch
    {
        Verdict.Mieux when x is { Avant: { } a, Apres: { } b } => $"{a.Nom} : {(a.PlusEstMieux ? $"{(b.Valeur / a.Valeur - 1) * 100:0} % de plus" : $"{(1 - b.Valeur / a.Valeur) * 100:0} % de moins")}, vérifié.", Verdict.MoinsBien => "Un peu moins bien sur cette mesure, mais rien à annuler.", Verdict.PasComparable => "Pas de mesure assez stable pour conclure.", _ => "Pas d'écart net à la mesure."
    } + (x.PlusTard && !x.Annulee ? " L'effet complet vient après un redémarrage." : "");
    void Parcours()
    {
        var p = Pile(); int n = 0; if (_prevu is { Count: > 0 } l) { p.Children.Add(T("Prêt à être posé", "Legende").Mt(4, 0, 0, 9)); p.Children.Add(new Filet("FiletVif")); foreach (var t in l) p.Children.Add(Rangee(V(3, T(t.Titre, "Titre"), T(t.Reglages.Count > 0 ? string.Join(". ", t.Reglages.Select(r => r.Titre)) + "." : t.Epreuve != null ? "Sans, puis avec, sur ton PC." : "Mesuré avant et après.", "Discret")), 13, false).Rg(n++)); }
        if (D.Carnet.Etapes.Count == 0) { if (_prevu is not { Count: > 0 }) p.Children.Add(Vide("Aucune étape pour l'instant", "Survolt chronomètre ton PC, pose un groupe de réglages, puis chronomètre de nouveau. Tu vois ce que chaque étape apporte vraiment, même quand c'est rien.")); Section(Page(p)); return; }
        foreach (var g in D.Carnet.Etapes.GroupBy(x => x.Quand.Date))
        {
            p.Children.Add(T(g.Key == DateTime.Today ? "Aujourd'hui" : $"{g.Key:d MMMM}", "Legende").Mt(4, p.Children.Count == 0 ? 0 : 30, 0, 9).Rg(n)); p.Children.Add(new Filet("FiletVif"));
            foreach (var x in g)
            {
                if (x.Preuve != null) { p.Children.Add(Rangee(V(4, T(x.Titre, "Titre"), T(x.Preuve, "Corps", "Accent")).Max(760).Al(HorizontalAlignment.Left), 16, false).Rg(n++)); continue; }
                FrameworkElement? m = x is { Avant: { } a, Apres: { } b } ? V(7, T($"{a.Nombre}, puis {b.Texte}", "Petit"), new AvantApres(a.Valeur, b.Valeur, false)) : null; p.Children.Add(Rangee(Cols("* 230", 28, V(4, T(x.Titre, "Titre"), T(string.Join(". ", x.Gestes) + (x.Gestes.Count > 0 ? "." : ""), "Discret"), T(Dire(x), "Corps", x.Verdict == Verdict.Mieux ? "Accent" : null), x.Note != null ? T(x.Note, "Petit", "Sourd") : null), m?.Al(v: VerticalAlignment.Center)), 16, false).Rg(n++));
            }
        }
        Section(Page(p));
    }

    // ---------------- à régler ----------------
    void Points()
    {
        if (_m.Issues is not { } l) { Section(new Grid()); return; } var p = Pile(); int r = 0; p.Children.Add(new Filet("FiletVif"));
        foreach (var i in l.Where(i => i.Gravite != Gravite.Bon).OrderByDescending(i => i.Gravite))
        {
            var tri = Triangle(22, i.Gravite switch { Gravite.Grave => "Grave", Gravite.Attention => "Attention", _ => "Sourd" }).Al(v: VerticalAlignment.Top).Mt(0, 4).Tip(i.Gravite switch { Gravite.Grave => "Grave", Gravite.Attention => "À surveiller", _ => "Bon à savoir" });
            var b = Rangee(Cols("24 *", 20, tri, V(5, T(i.Titre, "Titre"), T(i.Explication, "Discret"), i.Solution != null ? T(i.Solution) : null, i.Bouton != null ? Btn(i.Bouton, () => MainWindow.Suivre(i.Action)).Al(HorizontalAlignment.Left).Mt(0, 9) : null).Max(720).Al(HorizontalAlignment.Left)), 18, false).Rg(r++); p.Children.Add(b);
            if (i.Id == _cible) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => b.BringIntoView());
        }
        if (r == 0) p.Children.Add(Vide("Rien à régler", "Tout ce que Survolt sait contrôler est en ordre."));
        var ok = l.Where(i => i.Gravite == Gravite.Bon).ToList(); if (ok.Count > 0) { p.Children.Add(T("Ce qui va bien", "Legende").Mt(4, 38, 0, 10).Rg(r)); p.Children.Add(new Filet("FiletVif")); foreach (var i in ok) p.Children.Add(Rangee(Cols("24 *", 20, Ico("\uE73E", 14, "Glace").Al(v: VerticalAlignment.Top).Mt(0, 3), V(1, T(i.Titre, "Fort"), T(i.Explication, "Petit"))), 12, false).Rg(r++)); }
        Section(Page(p)); _cible = null;
    }

    // ---------------- boîte noire ----------------
    void Incidents()
    {
        var p = Pile(); int n = 0; if (D.Domaines == null) { Section(new Grid()); return; } if (D.Incidents.Count == 0) { Section(Page(Vide("Trente jours sans une panne", "Aucun écran bleu, aucune coupure, aucun disque muet, aucun programme planté."))); return; } p.Children.Add(new FriseVue(D.Incidents).Mt(0, 2, 0, 22).Rg(n++)); p.Children.Add(new Filet("FiletVif"));
        foreach (var i in D.Incidents.OrderByDescending(i => i.Fin)) p.Children.Add(Rangee(Cols("120 22 *", 16, V(0, T($"{i.Debut:d MMMM}", "Fort"), T(i.Fois > 1 && i.Fin.Date != i.Debut.Date ? $"jusqu'au {i.Fin:d MMMM}" : $"{i.Debut:HH:mm}", "Petit")), Triangle(17, i.Gravite switch { Gravite.Grave => "Grave", Gravite.Attention => "Attention", _ => "Sourd" }).Al(v: VerticalAlignment.Top).Mt(0, 4), V(4, T(i.Titre, "Titre"), T(i.Pourquoi, "Discret"), i.Faire != null ? T(i.Faire) : null).Max(660).Al(HorizontalAlignment.Left)), 15, false).Rg(n++)); Section(Page(p));
    }

    void Reparations()
    {
        var p = Pile(); int n = 0; p.Children.Add(new Filet("FiletVif"));
        foreach (var r in Health.Reparations)
        {
            var b = Btn("Lancer", () => { if (r.Admin && !Native.IsAdmin) { App.Fenetre.DemanderAdmin(); return; } Task.Run(r.Lancer); App.Fenetre.Toast($"{r.Titre} : c'est parti."); }); AutomationProperties.SetName(b, "Lancer : " + r.Titre); p.Children.Add(Rangee(Cols("* auto", 24, V(3, T(r.Titre, "Titre"), T(r.Detail, "Discret")), b), 16).Rg(n++));
        }
        Section(Page(p));
    }
}

/// <summary>Le processeur vu par la Boussole : ses blocs, ses cœurs, et à qui chacun sert.</summary>
sealed class CarteVue : FrameworkElement
{
    readonly CarteCoeurs _c; const double Cote = 30, Pas = 37; public CarteVue(CarteCoeurs c) { _c = c; Height = 74; AutomationProperties.SetName(this, Boussole.Resumer(c)); }
    static FormattedText Mot(string t, double taille, string couleur) => new(t, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(Police("Texte") ?? new("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal), taille, B(couleur), 1.25);
    protected override void OnRender(DrawingContext d)
    {
        double x = 0; int n = _c.Coeurs.Length; foreach (var bloc in Enumerable.Range(0, n).GroupBy(i => _c.Blocs[i]).OrderBy(g => g.Key))
        {
            double x0 = x; foreach (var i in bloc) { bool fond = i < _c.Fond.Length && _c.Fond[i]; var r = new Rect(x + .5, .5, Cote - 1, Cote - 1); d.DrawRectangle(fond ? null : B("Glace"), new Pen(B(fond ? "Brume" : "Glace"), 1), r); var t = Mot($"{i + 1}", 13, fond ? "Brume" : "Encre"); d.DrawText(t, new(x + (Cote - t.Width) / 2, (Cote - t.Height) / 2)); x += Pas; }
            d.DrawRectangle(B("FiletVif"), null, new(x0, Cote + 7, x - x0 - (Pas - Cote), 1)); bool f = bloc.All(i => i < _c.Fond.Length && _c.Fond[i]); d.DrawText(Mot(f ? "pour le fond" : bloc.Any(i => i < _c.Fond.Length && _c.Fond[i]) ? "à toi, et un peu au fond" : "pour toi et tes jeux", 12.5, "Brume"), new(x0, Cote + 13)); x += 26;
        }
    }
}

/// <summary>Trente jours sur une ligne : chaque trait est un incident, sa hauteur dit sa gravité.</summary>
sealed class FriseVue : FrameworkElement
{
    readonly List<Incident> _l; public FriseVue(List<Incident> l) { _l = l; Height = 66; AutomationProperties.SetName(this, $"{l.Count} incidents en trente jours"); }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth - 8; var fin = DateTime.Today.AddDays(1); double X(DateTime t) => Math.Clamp(1 - (fin - t).TotalDays / 31, 0, 1) * w; d.DrawRectangle(B("FiletVif"), null, new(0, 44, w, 1)); for (int j = 0; j <= 30; j += 5) d.DrawRectangle(B("Filet"), null, new(X(fin.AddDays(-j - 1)), 41, 1, 7));
        foreach (var i in _l.OrderBy(i => i.Gravite)) { double h = i.Gravite switch { Gravite.Grave => 38, Gravite.Attention => 26, _ => 14 }, a = X(i.Debut), b = Math.Max(4, X(i.Fin) - a); d.DrawRectangle(i.Gravite switch { Gravite.Grave => B("Grave"), Gravite.Attention => Scene.Accent, _ => B("Brume") }, null, new(a, 44 - h, b, h)); }
        FormattedText M(string t) => new(t, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 12, B("Brume"), 1.25); d.DrawText(M("il y a un mois"), new(0, 50)); var q = M("aujourd'hui"); d.DrawText(q, new(w - q.Width, 50));
    }
}
