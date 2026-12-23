using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using static Survolt.App.Ui;

namespace Survolt.App;

/// <summary>
/// Plus la session est usée, plus la planète est dans la nuit. Chaque étape de Renaissance fait avancer l'aube : à la fin, elle est en plein jour.
/// </summary>
public sealed class PageRenaissance : UserControl, IPage
{
    readonly Engine _m = App.Moteur; readonly Titre _mot = new("", 104, null, true, 4) { HorizontalAlignment = HorizontalAlignment.Left }; readonly TextBlock _phrase = T("", "Phrase", null, 23); readonly StackPanel _actions = new() { Orientation = Orientation.Horizontal }, _corps = new(); readonly Border _bas; readonly ScrollViewer _defile;
    readonly Dictionary<Etape, (Border etat, TextBlock texte, FrameworkElement coche)> _lignes = new(); double _lumiere = -1; bool _bilan, _prepare; int _usure = -1;

    public PageRenaissance()
    {
        _phrase.MaxWidth = 600; _phrase.HorizontalAlignment = HorizontalAlignment.Left; var haut = V(0, _mot, _phrase.Mt(0, 22).Rg(1), _actions.Mt(0, 24).Rg(3)); haut.Margin = new(40, 34, 0, 0); _defile = Scroll(_corps); _corps.Margin = new(0, 0, 16, 26);
        _defile.OpacityMask = new System.Windows.Media.LinearGradientBrush([new(System.Windows.Media.Colors.Black, 0), new(System.Windows.Media.Colors.Black, .93), new(System.Windows.Media.Colors.Transparent, 1)], 90); _bas = new Border { Child = _defile, HorizontalAlignment = HorizontalAlignment.Left, Margin = new(40, 26, 0, 0) };
        SizeChanged += (_, _) => { var (x, _, r) = App.Fenetre.Scene.Cible; if (r > 5) _bas.Width = Math.Clamp(x - r * 1.16 - 40, 440, 780); _mot.MaxWidth = Math.Max(520, x - r * .86 - 40); }; Content = Rows("auto *", 0, haut, _bas); _m.Systemes.Renaissance.Change += () => Dispatcher.BeginInvoke(Suivre);
    }

    /// <summary>De 0, l'éclipse, à 1, le plein jour.</summary>
    static Pose Ciel(double f) => new(s => (s.Width - .40 * s.Height, .53 * s.Height, .335 * s.Height), 116 - 34 * f, -.93 + 1.52 * f, .34, Palette.Azur with { Villes = new(1, .80, .48, 2.4 - 1.8 * f) }, .34 + .86 * f, 1);
    void Eclairer(double f, double s = 1.1) { if (Math.Abs(f - _lumiere) < .004) return; bool premier = _lumiere < 0; _lumiere = f; App.Fenetre.Scene.Aller(Ciel(f), premier ? .16 : .035, s); }

    public void Ouvrir(string? arg)
    {
        _lumiere = -1; _bilan = arg == "bilan" && _m.Systemes.Apres != null; Etat(); var n = Usee(); App.Fenetre.Scene.Anneaux(new Anneau { K = 1.13, De = 90, Balayage = 300, Part = n / 100.0, Couleur = Scene.Accent }); App.Fenetre.Scene.Valeurs((n / 100.0, "")); _mot.Assembler(60); _defile.ScrollToTop();
        if (_m.Systemes.Renaissance.EnCours) { Montrer(); return; } Montrer(); if (_prepare) return; _prepare = true; Task.Run(() => { _m.Systemes.Chercher(); _m.Systemes.Renaissance.Preparer(); Dispatcher.BeginInvoke(() => { _prepare = false; if (!_m.Systemes.Renaissance.EnCours) { Etat(); Montrer(); } }); });
        if (arg == "lancer" && Exemple.Actif) Dispatcher.BeginInvoke(() => _ = _m.Systemes.Renaissance.Lancer());
    }
    public void Fermer() { }
    int Usee() => _m.Systemes.Renaissance is { EnCours: false, Apres: { } a } && (DateTime.Now - a.Quand).TotalMinutes < 3 || _bilan ? _m.Systemes.Apres?.Usure ?? _m.Systemes.CalculerUsure().Note : _m.Systemes.CalculerUsure().Note;

    void Etat()
    {
        var r = _m.Systemes.Renaissance; if (r.EnCours) return; int n = Usee(); var u = new Usure(n, _m.Systemes.CalculerUsure().Raisons); if (n != _usure) { _usure = n; _mot.Texte = u.Mot; } var d = TimeSpan.FromMilliseconds(Environment.TickCount64); var t = Exemple.Actif ? "9 jours" : d.TotalDays >= 1 ? Fmt.Plural((int)d.TotalDays, "jour", "jours") : Fmt.Plural(Math.Max(1, (int)d.TotalHours), "heure", "heures");
        _phrase.Text = n < 20 ? $"Ton PC est allumé depuis {t} et ça ne se sent pas." : $"Ton PC est allumé depuis {t}. Tout ce qui s'est usé peut repartir à neuf sans l'éteindre."; Eclairer(1 - n / 100.0); Boutons();
    }
    void Boutons()
    {
        var r = _m.Systemes.Renaissance; _actions.Children.Clear(); if (r.EnCours) return; _actions.Children.Add(Btn(_bilan ? "Recommencer" : "Remettre à neuf", Demander, "Primaire")); if (_m.Systemes.Apres != null) { var b = Btn(_bilan ? "Voir les étapes" : "Voir la dernière fois", () => { _bilan = !_bilan; Montrer(); Boutons(); }); b.Margin = new(14, 0, 0, 0); _actions.Children.Add(b); }
        if (!Native.IsAdmin && !Exemple.Actif && r.Etapes.Any(e => e.Admin)) { var b = Btn("Tout débloquer", () => { if (App.Elever("renaissance")) ((App)Application.Current).Fermer(); }, "Lien").Tip("Relance Survolt avec les droits administrateur : toutes les étapes deviennent possibles"); b.Margin = new(22, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; _actions.Children.Add(b); }
    }

    void Demander()
    {
        if (_bilan) { _bilan = false; Montrer(); } var r = _m.Systemes.Renaissance; bool jeu = _m.Plan.Game != null; var apps = r.Etapes.Where(e => e.Choisie && e.Id.StartsWith("spectre:") && !e.Admin).Select(e => e.Nom[(e.Nom.IndexOf(':') + 2)..]).ToList();
        App.Fenetre.Dialogue("Prêt à repartir à neuf ?", "La barre des tâches disparaît deux ou trois secondes puis revient, et tes dossiers se rouvrent. Tes applis restent ouvertes." + (apps.Count > 0 ? $" Sauf {string.Join(" et ", apps)} : enregistre ce que tu y fais, elle va se fermer puis se rouvrir." : "") + (jeu ? " Un jeu tourne : il peut passer à l'arrière-plan un instant." : ""), "Remettre à neuf", () => _ = _m.Systemes.Renaissance.Lancer());
    }

    // ---------------- étapes ----------------
    static UIElement Signe(EtatEtape e) => e switch { EtatEtape.EnCours => Triangle(17), EtatEtape.Faite => Ico("\uE73E", 16, "Glace"), EtatEtape.Ratee => Triangle(17, "Grave"), EtatEtape.Passee => new Border { Width = 12, Height = 1.5, Background = B("Sourd") }, _ => new Border { Width = 8, Height = 8, BorderBrush = B("FiletVif"), BorderThickness = new(1.2) } };
    void Montrer()
    {
        _corps.Children.Clear(); _lignes.Clear(); if (_bilan && _m.Systemes is { Avant: { } a, Apres: { } b }) { Comparer(a, b); return; } var r = _m.Systemes.Renaissance; int n = 0; _corps.Children.Add(new Filet("FiletVif"));
        foreach (var e in r.Etapes)
        {
            var etat = new Border { Width = 24, Child = Signe(e.Etat), VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 4, 0, 0) }; var texte = T(e.Resultat.Length > 0 ? e.Resultat : e.Detail, "Discret"); bool bloque = e.Admin && !Native.IsAdmin && !Exemple.Actif; FrameworkElement coche = bloque ? T("Admin", "Legende", "Sourd", 10).Tip("Demande les droits administrateur").Al(v: VerticalAlignment.Center) : Levier(e.Choisie, e.Nom, v => { e.Choisie = v; return true; }, "Case"); coche.Visibility = r.EnCours ? Visibility.Collapsed : Visibility.Visible;
            var l = Rangee(Cols("24 * auto", 16, etat, V(2, T(e.Nom, "Titre"), texte), coche.Al(v: VerticalAlignment.Center)), 11, false).Rg(n++); AutomationProperties.SetLiveSetting(texte, AutomationLiveSetting.Polite); _lignes[e] = (etat, texte, coche); _corps.Children.Add(l);
        }
        var u = _m.Systemes.CalculerUsure(); if (u.Raisons.Count == 0 || r.EnCours) return; _corps.Children.Add(T("Ce qui s'est usé", "Legende").Mt(4, 30, 0, 9).Rg(n)); _corps.Children.Add(new Filet());
        foreach (var (quoi, points, detail) in u.Raisons) _corps.Children.Add(Rangee(Cols("170 * 200", 18, T(quoi, "Fort"), new Jauge(Scene.Accent) { Value = points / 30.0, VerticalAlignment = VerticalAlignment.Center }, T(detail, "Petit").Al(v: VerticalAlignment.Center)), 9, false).Rg(n++));
    }
    int _vues;
    void Suivre()
    {
        if (App.Fenetre.PageActuelle != this) return; var r = _m.Systemes.Renaissance; if (r.EnCours && (_lignes.Count != r.Etapes.Count || _actions.Children.Count > 0)) { _bilan = false; _vues = 0; Boutons(); Montrer(); _mot.Texte = "Renaît"; _usure = -1; App.Fenetre.Scene.Decharge(); }
        foreach (var e in r.Etapes) if (_lignes.TryGetValue(e, out var l)) { l.etat.Child = Signe(e.Etat); if (e.Resultat.Length > 0 && l.texte.Text != e.Resultat) { l.texte.Text = e.Resultat; Apparaitre(l.texte); } if (e.Etat == EtatEtape.EnCours) l.etat.BringIntoView(); }
        int faites = r.Etapes.Count(e => e.Etat is EtatEtape.Faite or EtatEtape.Passee or EtatEtape.Ratee); double part = faites / (double)Math.Max(1, r.Etapes.Count);
        if (r.EnCours) { _phrase.Text = r.Etapes.FirstOrDefault(e => e.Etat == EtatEtape.EnCours) is { } c ? c.Nom + "…" : r.Avant == null ? "Je mesure d'abord ton PC tel qu'il est…" : "Je mesure le résultat…"; if (faites != _vues) { _vues = faites; double d = 1 - (r.Avant?.Usure ?? 50) / 100.0; Eclairer(d + (.97 - d) * part, .9); } App.Fenetre.Scene.Valeurs((part, "")); return; }
        if (r.Apres != null) { _bilan = true; Etat(); App.Fenetre.Scene.Valeurs((Usee() / 100.0, "")); App.Fenetre.Scene.Decharge(); Montrer(); _defile.ScrollToTop(); }
    }

    // ---------------- résultat ----------------
    void Comparer(Bilan a, Bilan b)
    {
        int n = 0; _corps.Children.Add(T($"Avant et après, le {b.Quand:d MMMM à HH:mm}", "Legende").Mt(4, 0, 0, 9)); _corps.Children.Add(new Filet("FiletVif"));
        void L(string nom, string quoi, double x, double y, Func<double, string> f, bool haut, double bruit) { bool pareil = Math.Abs(y - x) <= bruit * Math.Max(x, 1e-9); bool bien = !pareil && y > x == haut; _corps.Children.Add(Rangee(Cols("196 * 176", 20, V(1, T(nom, "Fort"), T(quoi, "Petit")), new AvantApres(x, y, false) { VerticalAlignment = VerticalAlignment.Center }, V(1, T(f(y), "Titre", bien ? "Accent" : null), T(pareil ? "Pareil" : $"{f(x)} avant", "Petit")).Al(v: VerticalAlignment.Center)), 11, false).Rg(n++)); }
        L("Marge de mémoire", "Avant que Windows en refuse", a.Marge, b.Marge, v => Fmt.Bytes(v), true, .03); L("Mémoire disponible", "Pour ce que tu ouvres", a.Disponible, b.Disponible, v => Fmt.Bytes(v), true, .03); L("Poignées ouvertes", "Ce que Windows doit retenir", a.Poignees, b.Poignees, v => $"{v:N0}", false, .02); L("Noyau de Windows", "Mémoire qu'il garde pour lui", a.Noyau, b.Noyau, v => Fmt.Bytes(v), false, .03);
        L("Ouvrir un programme", "Le plus petit possible, chronométré", a.Lancement, b.Lancement, v => $"{v:0} ms", false, .15); L("Réponse des fenêtres", "Neuf fois sur dix, plus vite que ça", Math.Max(.1, a.Reponse), Math.Max(.1, b.Reponse), v => $"{Fmt.N(v, "0.0")} ms", false, .25); if (a.MotsPerdus > 0) L("Infos illisibles", "Dans l'explorateur, sur 34 vérifiées", a.MotsPerdus, b.MotsPerdus, v => $"{v:0}", false, 0);
    }
    int _tour;
    public void Tick() { if (++_tour % 5 != 0 || _m.Systemes.Renaissance.EnCours || _bilan) return; Etat(); App.Fenetre.Scene.Valeurs((Usee() / 100.0, "")); }
}
