using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using static Survolt.App.Ui;

namespace Survolt.App;

public sealed class Reglages : Planche
{
    readonly TextBlock _poids = T("", "Phrase", null, 22); TimeSpan _cpu; DateTime _at;

    public Reglages() : base("Réglages", false, "Pilote", "Fenêtre", "Règles", "Survolt") => _poids.MaxWidth = 640;
    public override void Ouvrir(string? arg) { _at = default; Choisir(Arc.Choix); Tick(); }
    protected override void Choisir(int i) { if (i == 0) Pilote(); else if (i == 1) Fenetre(); else if (i == 2) Regles(); else LuiMeme(); }
    bool Garder(Action a) { a(); _m.SaveSettings(); return true; }

    static FrameworkElement O(string t, string d, bool on, Func<bool, bool> f) => Rangee(Cols("* auto", 28, V(3, T(t, "Titre"), T(d, "Discret")), Levier(on, t, f)), 15);
    void Liste(params FrameworkElement[] l) { var p = Pile(); p.Children.Add(new Filet("FiletVif")); int r = 0; foreach (var e in l) p.Children.Add(e.Rg(r++)); Section(Page(p)); }

    void Pilote()
    {
        var s = _m.Settings; void Compter() { bool[] o = [s.CalmerEnJeu, s.Stabilisateur, s.VoieRapide, s.PlanEnergie, s.EcoAuRepos]; App.Fenetre.Scene.Crans(o.Length, o.Count(x => x)); Phrase.Text = $"Le pilote utilise {o.Count(x => x)} techniques sur {o.Length}. Il les choisit tout seul, chaque seconde."; }
        bool G(Action a) { Garder(a); Compter(); return true; } Compter();
        Liste(O("Mettre le fond en retrait pendant les jeux", "Les applis actives derrière le jeu passent en mode discret.", s.CalmerEnJeu, v => G(() => s.CalmerEnJeu = v)),
            O("Stabilisateur", "Quand le processeur sature, freine l'appli de fond qui abuse, jamais celle que tu utilises.", s.Stabilisateur, v => G(() => s.Stabilisateur = v)),
            O("Voie rapide", $"Range les applis de fond sur leur propre partie du processeur ({CpuTopology.Describe()}).", s.VoieRapide, v => G(() => s.VoieRapide = v)),
            O("Gérer l'alimentation", "Pleine puissance en jeu, puis retour à ton plan habituel.", s.PlanEnergie, v => G(() => s.PlanEnergie = v)),
            O("Économiser quand je ne suis pas là", "Après 5 minutes sans activité, le PC consomme moins.", s.EcoAuRepos, v => G(() => s.EcoAuRepos = v)));
    }

    void Fenetre()
    {
        var s = _m.Settings; Phrase.Text = "Comment Survolt se montre, et quand il s'efface."; App.Fenetre.Scene.Crans(0, 0);
        Liste(O("Lancer Survolt avec Windows", "Il démarre réduit, près de l'horloge.", SelfStart.Enabled, v => App.Fenetre.Essayer(() => SelfStart.Set(v))),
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
        Phrase.Text = $"Version {typeof(App).Assembly.GetName().Version!.ToString(2)}. Survolt est portable : tout tient dans son dossier."; App.Fenetre.Scene.Crans(0, 0); (_poids.Parent as Panel)?.Children.Remove(_poids);
        FrameworkElement R(string t, string k, bool ok) => Rangee(Cols("* auto", 20, V(1, T(t, "Fort"), ok ? null : T("Déjà pris par un autre programme.", "Petit", "Attention")), T(k, "Mesure", null, 14).Al(v: VerticalAlignment.Center)), 11, false);
        var p = Pile(); p.Children.Add(_poids.Al(HorizontalAlignment.Left).Mt(0, 0, 0, 34)); p.Children.Add(Bloc("Raccourcis", V(0, R("Afficher ou cacher Survolt", "Ctrl + Alt + S", Tray.RaccourciFenetre), R("Mini-affichage", "Ctrl + Alt + F", Tray.RaccourciMini), R("Chercher un fichier", "Ctrl + F", true), R("Changer d'écran", "Ctrl + 1 à 8", true))).Rg(2));
        p.Children.Add(H(14, Btn("Ouvrir le dossier de données", () => Shell.Open("explorer.exe", $"\"{Store.Dir}\"")), Btn("Site et code source", () => Shell.OpenAsUser("https://wantre.github.io/survolt/")), Btn("Quitter Survolt", ((App)Application.Current).Fermer)).Mt(0, 30).Rg(4)); p.Children.Add(T("Pour le retirer, clique sur « Remettre le PC comme avant » au bas des Optimisations, puis supprime son dossier.", "Discret").Mt(0, 20).Rg(5)); Section(Page(p));
    }

    public override void Tick()
    {
        using var p = Process.GetCurrentProcess(); var c = p.TotalProcessorTime; var n = DateTime.UtcNow; double pct = _at == default ? 0 : (c - _cpu).TotalSeconds / (n - _at).TotalSeconds / Environment.ProcessorCount * 100; _cpu = c; _at = n;
        _poids.Text = $"En ce moment, Survolt utilise {Fmt.N(pct)} % du processeur et {Fmt.Bytes(p.PrivateMemorySize64)} de mémoire. Fenêtre fermée, il descend encore.";
    }
}
