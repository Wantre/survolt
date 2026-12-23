using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using static Survolt.App.Ui;

namespace Survolt.App;

public sealed class Reglages : Planche
{
    readonly TextBlock _poids = T("", "Phrase", null, 22); TimeSpan _cpu; DateTime _at;

    public Reglages() : base("Réglages", false, "Pilote", "Fenêtre", "Règles", "Survolt") => _poids.MaxWidth = 640;
    public override void Ouvrir(string? arg) { _at = default; if (arg == "maj") Arc.Choix = 3; Choisir(Arc.Choix); Tick(); }
    protected override void Choisir(int i) { if (i == 0) Pilote(); else if (i == 1) Fenetre(); else if (i == 2) Regles(); else LuiMeme(); }
    bool Garder(Action a) { a(); _m.SaveSettings(); return true; }

    static FrameworkElement O(string t, string d, bool on, Func<bool, bool> f) => Rangee(Cols("* auto", 28, V(3, T(t, "Titre"), T(d, "Discret")), Levier(on, t, f)), 15);
    void Liste(params FrameworkElement[] l) { var p = Pile(); p.Children.Add(new Filet("FiletVif")); int r = 0; foreach (var e in l) p.Children.Add(e.Rg(r++)); Section(Page(p)); }

    void Pilote()
    {
        var s = _m.Settings; void Compter() { bool[] o = [s.CalmerEnJeu, s.Stabilisateur, s.PlanEnergie, s.EcoAuRepos]; App.Fenetre.Scene.Crans(o.Length, o.Count(x => x)); Phrase.Text = $"Le pilote utilise {o.Count(x => x)} techniques sur {o.Length}. Il les choisit tout seul, chaque seconde."; }
        bool G(Action a) { Garder(a); Compter(); return true; } Compter();
        Liste(O("Mettre le fond en retrait pendant les jeux", "Les applis actives derrière le jeu passent en mode discret.", s.CalmerEnJeu, v => G(() => s.CalmerEnJeu = v)),
            O("Stabilisateur", "Quand le processeur sature, freine l'appli de fond qui abuse, jamais celle que tu utilises.", s.Stabilisateur, v => G(() => s.Stabilisateur = v)),
            O("Gérer l'alimentation", "Pleine puissance en jeu, puis retour à ton plan habituel.", s.PlanEnergie, v => G(() => s.PlanEnergie = v)),
            O("Économiser quand je ne suis pas là", "Après 5 minutes sans activité, le PC consomme moins.", s.EcoAuRepos, v => G(() => s.EcoAuRepos = v)));
    }

    void Fenetre()
    {
        var s = _m.Settings; Phrase.Text = "Comment Survolt se montre, et quand il s'efface."; App.Fenetre.Scene.Crans(0, 0);
        Liste(O("Lancer Survolt avec Windows", "Il démarre réduit, près de l'horloge.", Installation.AvecWindows, v => App.Fenetre.Essayer(() => Installation.AvecWindows = v)),
            O("Garder Survolt en fond quand je ferme la fenêtre", "Sinon la croix quitte vraiment et rend tout à l'état normal.", s.FermerReduit, v => Garder(() => s.FermerReduit = v)),
            O("Mini-affichage", "FPS, processeur et carte graphique par-dessus le jeu, en fenêtre ou sans bordure.", s.MiniAffichage, v => Garder(() => s.MiniAffichage = v)),
            O("Mini-affichage seulement en jeu", "Éteins ce réglage pour le voir aussi sur le bureau.", s.MiniEnJeuSeulement, v => Garder(() => s.MiniEnJeuSeulement = v)),
            Rangee(Cols("* auto", 28, V(3, T("Coin du mini-affichage", "Titre"), T("Clique pour changer de coin.", "Discret")), Coins()), 15),
            O("Scène animée", "La planète tourne et les écrans s'enchaînent. Elle se fige toute seule dès que tu passes à autre chose.", s.SceneAnimee, v => { Garder(() => s.SceneAnimee = v); App.Fenetre.Scene.Veille(); return true; }),
            O("Animation de lancement", "Le lever de soleil à l'ouverture. Un clic la passe.", s.Lancement, v => Garder(() => s.Lancement = v)));
    }
    FrameworkElement Coins()
    {
        (string nom, string id)[] l = [("Haut gauche", "haut-gauche"), ("Haut droite", "haut-droite"), ("Bas gauche", "bas-gauche"), ("Bas droite", "bas-droite")]; Button b = null!;
        b = Btn(l.FirstOrDefault(x => x.id == _m.Settings.MiniCoin).nom ?? l[0].nom, () => { int i = (Array.FindIndex(l, x => x.id == _m.Settings.MiniCoin) + 1) % 4; _m.Settings.MiniCoin = l[i].id; b.Content = l[i].nom; _m.SaveSettings(); }); b.Width = 150; return b;
    }

    void Regles()
    {
        Phrase.Text = "Ce que tu as décidé passe toujours avant le pilote."; App.Fenetre.Scene.Crans(0, 0);
        if (_m.Settings.Regles.Count == 0) { Section(Vide("Aucune règle pour l'instant", "Dans Applications, le bouton au bout de chaque ligne permet de rendre un programme prioritaire ou de le laisser tranquille.", Btn("Voir les applications", () => App.Fenetre.Aller("applications"), "Primaire")).Rg(1)); return; }
        Liste(_m.Settings.Regles.ToList().Select(x => (FrameworkElement)Rangee(Cols("* auto auto", 24, T(AppList.NiceName(x.Key, ""), "Titre"), T(x.Value switch { AppRule.ToujoursCalmer => "Toujours en retrait", AppRule.ToujoursRapide => "Toujours prioritaire", _ => "Laissé tranquille" }, "Discret").Al(v: VerticalAlignment.Center), Btn("Retirer", () => { _m.SetRule(x.Key, AppRule.Auto); Regles(); }, "Lien")))).ToArray());
    }

    void LuiMeme()
    {
        bool pose = Installation.Installe; Phrase.Text = $"Version {Installation.Dire(Installation.Actuelle)}, {(pose ? "installée sur ce PC" : "portable : tout tient dans son dossier")}."; App.Fenetre.Scene.Crans(0, 0); (_poids.Parent as Panel)?.Children.Remove(_poids);
        FrameworkElement R(string t, string k, bool ok) => Rangee(Cols("* auto", 20, V(1, T(t, "Fort"), ok ? null : T("Déjà pris par un autre programme.", "Petit", "Attention")), T(k, "Mesure", null, 14).Al(v: VerticalAlignment.Center)), 11, false);
        _maj = T("", "Discret"); _chercher = Btn("Chercher maintenant", () => { if (_m.Majs.Prete) ((App)Application.Current).MettreAJour(); else _ = _m.Majs.Chercher(true); Suivre(); }); var p = Pile(); p.Children.Add(_poids.Al(HorizontalAlignment.Left).Mt(0, 0, 0, 30)); int n = 1;
        p.Children.Add(Bloc("Mises à jour", V(0, O("Se mettre à jour tout seul", "Survolt regarde sa page GitHub quatre fois par jour, vérifie le fichier reçu et attend une pause pour le mettre en place.", _m.Settings.MisesAJour, v => Garder(() => _m.Settings.MisesAJour = v)), Rangee(Cols("* auto", 28, _maj.Al(v: VerticalAlignment.Center), _chercher), 13, false))).Rg(n++)); Suivre();
        if (!pose) p.Children.Add(Bloc("Installation", Rangee(Cols("* auto", 28, V(3, T("Installer Survolt sur ce PC", "Titre"), T("Il se range dans tes programmes et démarre avec tous ses pouvoirs. Tes réglages le suivent.", "Discret")), Btn("Installer", () => Autre("--installer"), "Primaire")), 13, false)).Mt(0, 32).Rg(n++));
        p.Children.Add(Bloc("Raccourcis", V(0, R("Afficher ou cacher Survolt", "Ctrl + Alt + S", Tray.RaccourciFenetre), R("Mini-affichage", "Ctrl + Alt + F", Tray.RaccourciMini), R("Allumer ou couper Mirage", "Ctrl + Alt + M", true), R("Chercher un fichier", "Ctrl + F", true), R("Changer d'écran", "Ctrl + 1 à 0", true))).Mt(0, 32).Rg(n++));
        p.Children.Add(H(14, Btn("Ouvrir le dossier de données", () => Shell.Open("explorer.exe", $"\"{Store.Dir}\"")), Btn("Site et code source", () => Shell.OpenAsUser(MisesAJour.Site)), Btn("Quitter Survolt", ((App)Application.Current).Fermer)).Mt(0, 30).Rg(n++));
        p.Children.Add(pose ? Btn("Désinstaller Survolt", () => Autre("--desinstaller"), "Lien").Al(HorizontalAlignment.Left).Mt(0, 22).Rg(n) : T("Pour le retirer, clique sur « Remettre le PC comme avant » au bas des Optimisations, puis supprime son dossier.", "Discret").Mt(0, 20).Rg(n)); Section(Page(p));
    }
    TextBlock? _maj; Button? _chercher;
    static void Autre(string a) { try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, a) { UseShellExecute = false }); } catch (Exception e) { App.Fenetre.Toast(e.Message, true); } }
    static string Quand(DateTime d) => d.Date == DateTime.Today ? $"aujourd'hui à {d:HH:mm}" : d.Date == DateTime.Today.AddDays(-1) ? $"hier à {d:HH:mm}" : $"le {d:d MMMM}";
    void Suivre()
    {
        if (_maj == null || _chercher == null) return; var m = _m.Majs; var v = m.Trouvee is { } p ? Installation.Dire(p.V) : ""; _maj.Text = Exemple.Actif ? $"Tu as la dernière version. Vérifié {Quand(DateTime.Today.AddHours(8.2))}." : m.Phase switch
        {
            PhaseMaj.Cherche => "Je regarde…", PhaseMaj.Telecharge => $"Survolt {v} arrive, {m.Avance * 100:0} %", PhaseMaj.Prete => $"Survolt {v} est prêt. Il se mettra en place à ta prochaine pause.", PhaseMaj.Ratee => (v.Length > 0 ? $"Survolt {v} existe. " : "") + m.Souci, _ => m.Suivi.Vue is { } d ? $"Tu as la dernière version. Vérifié {Quand(d)}." : "Première vérification dans une minute.",
        }; _chercher.Content = m.Phase == PhaseMaj.Prete ? "Mettre en place maintenant" : "Chercher maintenant"; _chercher.IsEnabled = m.Phase is not (PhaseMaj.Cherche or PhaseMaj.Telecharge);
    }

    public override void Tick()
    {
        Suivre();
        using var p = Process.GetCurrentProcess(); var c = p.TotalProcessorTime; var n = DateTime.UtcNow; double pct = _at == default ? 0 : (c - _cpu).TotalSeconds / (n - _at).TotalSeconds / Environment.ProcessorCount * 100; _cpu = c; _at = n;
        _poids.Text = $"En ce moment, Survolt utilise {Fmt.N(pct)} % du processeur et {Fmt.Bytes(p.PrivateMemorySize64)} de mémoire. Fenêtre fermée, il descend encore.";
    }
}
