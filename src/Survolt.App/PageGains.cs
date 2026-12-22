using System.Windows;
using System.Windows.Controls;
using static Survolt.App.Ui;

namespace Survolt.App;

/// <summary>Les preuves, imprimées à l'encre sur une dalle blanche : rien d'autre que des mesures.</summary>
public sealed class GainsPage : Planche
{
    bool _run;
    public GainsPage() : base("Gains", true, "Avant et après", "PC surchargé", "En jeu") => Phrase.Text = "Uniquement des chiffres chronométrés sur ton PC, même quand ils sont décevants.";
    public override void Ouvrir(string? arg) { if (Array.IndexOf(["avant", "charge", "jeu"], arg) is var k and >= 0) Arc.Choix = k; Choisir(Arc.Choix); if (arg == "avant" && !_run) Mesurer(true, true); }
    protected override void Choisir(int i) { Barre(); if (_run) return; if (i == 0) Comparer(); else if (i == 1) Charge(); else EnJeu(); }

    void Barre()
    {
        Actions.Children.Clear(); if (Arc.Choix != 0 || _run) return;
        if (_m.Gains.Avant == null) return; Actions.Children.Add(Btn("Nouvelle référence", () => Mesurer(true, false), "Lien").Al(v: VerticalAlignment.Center)); var b = Btn("Mesurer à nouveau", () => Mesurer(false, false), "Primaire"); b.Margin = new(26, 0, 0, 0); Actions.Children.Add(b);
    }

    static TextBlock E(string t, string style = "Corps", bool doux = false, double? taille = null) => T(t, style, doux ? "EncreDouce" : "Encre", taille);
    static FrameworkElement Cle(string c, double h, string t) => H(9, new Border { Width = 24, Height = h, Background = B(c), VerticalAlignment = VerticalAlignment.Center }, E(t, "Petit"));
    static Border Trait(UIElement c, double haut = 15) => new() { BorderBrush = B("EncreFilet"), BorderThickness = new(0, 0, 0, 1), Padding = new(0, haut, 14, haut + 1), Child = c };
    static string Explique(string id) => id switch
    {
        "retard" => "Attente d'une appli dans les pires moments", "puissance" => "Calculs possibles malgré ce qui tourne", "disque" => "Petites lectures au hasard", "web" => "Avant la première réponse", "ram" => "Au moment de la mesure", "procs" => "Moins il y en a, mieux c'est", _ => "Programmes ouverts avec Windows",
    };

    // ---------------- avant et après ----------------
    void Comparer()
    {
        var (a, b) = (_m.Gains.Avant, _m.Gains.Apres); App.Fenetre.Scene.Crans(0, 0);
        if (a == null)
        {
            var q = Pile(); q.Children.Add(Vide("Une première mesure, puis la preuve", "Survolt chronomètre ton PC pendant une vingtaine de secondes. Applique ensuite les réglages, redémarre et mesure à nouveau avec les mêmes programmes ouverts : l'écart s'affichera ici.", Btn("Mesurer mon PC", () => Mesurer(true, false), "PrimaireEncre"), true).Mt(0, 6, 0, 36).Rg(1)); int k = 2;
            foreach (var (nom, id) in new[] { ("Retard de réaction", "retard"), ("Puissance disponible", "puissance"), ("Lectures disque", "disque"), ("Réponse d'un site", "web"), ("Mémoire occupée", "ram"), ("Programmes en marche", "procs"), ("Lancés au démarrage", "demarrage") })
                q.Children.Add(Trait(Cols("236 *", 22, E(nom, "Fort"), E(Explique(id), "Petit", true).Al(v: VerticalAlignment.Center)), 11).Rg(k++)); Section(Page(q)); return;
        }
        var p = Pile(); int mieux = 0, r = 1; p.Children.Add(H(30, Cle("Sourd", 9, $"Avant, {a.Quand:d MMMM HH:mm}"), b != null ? Cle("Encre", 11, $"Maintenant, {b.Quand:d MMMM HH:mm}") : null).Mt(0, 0, 0, 8).Rg(0));
        if (b != null && !Comparaison.MemesConditions(a, b)) p.Children.Add(Cols("auto *", 12, Triangle(12, "Encre").Al(v: VerticalAlignment.Top).Mt(0, 6), V(3, E("Ces deux mesures ne se comparent pas", "Titre"), E($"D'autres programmes prenaient {a.Occupation:0} % du processeur la première fois, {b.Occupation:0} % cette fois. Ferme-les ou attends un moment calme, puis mesure à nouveau.", "Corps", true))).Mt(0, 6, 14, 14).Rg(1));
        foreach (var x in a.Mesures)
        {
            var y = b?[x.Id]; string V1(double v) => $"{(v >= 100 ? v.ToString("N0") : Fmt.N(v, v >= 10 ? "0" : "0.##"))} {x.Unite}".Trim(); string? txt = null; bool bien = false;
            if (y != null)
            {
                double q = y.Valeur / x.Valeur - 1; var v = Comparaison.Juger(a, b!, x.Id); bien = v == Verdict.Mieux; if (bien) mieux++;
                // Sous le bruit de mesure, on n'annonce ni gain ni perte
                txt = v switch { Verdict.Pareil => "Pareil", Verdict.PasComparable => "Pas comparable", _ => (Math.Abs(q) >= 2 ? $"{Fmt.N(1 + q, "0.#")} fois plus" : $"{Math.Abs(q) * 100:0} % de {(q > 0 ? "plus" : "moins")}") + (bien ? "" : ", moins bien") };
            }
            var valeur = V(2, E(y != null ? $"{V1(x.Valeur)} puis {V1(y.Valeur)}" : V1(x.Valeur), y != null ? "Petit" : "Titre", y != null), txt != null ? E(txt, bien ? "Titre" : "Corps", !bien) : null).Al(v: VerticalAlignment.Center);
            p.Children.Add(Trait(Cols("236 * 158", 22, V(1, E(x.Nom, "Fort"), E(Explique(x.Id), "Petit", true)), y != null ? new AvantApres(x.Valeur, y.Valeur).Al(v: VerticalAlignment.Center) : null, valeur)).Rg(r++));
        }
        if (b == null) p.Children.Add(E("La référence est enregistrée. Applique les réglages, redémarre, puis mesure à nouveau.", "Phrase", false, 20).Mt(0, 24)); else App.Fenetre.Scene.Crans(a.Mesures.Count, mieux); Section(Page(p));
    }

    (TextBlock st, Jauge j) Attente(string conseil)
    {
        var st = E("Préparation…", "Phrase", false, 31); var j = new Jauge(null, true); Section(V(18, st, j, E(conseil, "Corps", true)).Mt(0, 40).Max(620).Al(HorizontalAlignment.Left).W(620)); return (st, j);
    }

    async void Mesurer(bool reference, bool puisSurvolter)
    {
        if (_run) return; _run = true; Barre(); var (st, j) = Attente("Ne touche à rien pendant une vingtaine de secondes."); bool ok = false;
        try
        {
            _m.Suspended = true; var prog = new Progress<(string, double)>(p => { st.Text = p.Item1; j.Value = p.Item2; }); int n = await Task.Run(() => Catalogue.Tous.Count(t => t.Etat() == TweakState.Actif)); var r = await Bench.Run(reference ? "Avant" : "Maintenant", n, new ProcessTable(), _m.Index, prog);
            if (reference) { _m.Gains.Avant = r; _m.Gains.Apres = null; } else _m.Gains.Apres = r; _m.SaveGains(); ok = true;
        }
        catch (Exception e) { Log.Write("Mesure : " + e); App.Fenetre.Toast("La mesure a échoué. Détails dans survolt.log.", true); }
        finally { _m.Suspended = false; _run = false; Choisir(Arc.Choix); }
        if (puisSurvolter && ok) Accueil.Appliquer(this, () => Choisir(Arc.Choix));
    }

    // ---------------- PC surchargé ----------------
    void Charge()
    {
        var c = _m.Gains.Charge; App.Fenetre.Scene.Crans(0, 0);
        if (c == null) { Section(Vide("Et quand tout tourne en même temps ?", "Survolt lance deux programmes très gourmands, puis mesure ce qu'il reste à l'appli que tu utilises, sans puis avec le pilote. Le test dure 20 secondes.", Btn("Lancer le test", Tester, "PrimaireEncre"), true).Rg(1)); return; }
        string N(double v) => v >= 100 ? v.ToString("N0") : Fmt.N(v, "0.0"); double x = c.TravailAvec / Math.Max(1, c.TravailSans); var geant = new Titre(Fmt.N(x, "0.0") + " fois", 128, B("Encre"), false, 4) { HorizontalAlignment = HorizontalAlignment.Left };
        FrameworkElement L(string t, double a, double b, string u) => Trait(Cols("236 * 230", 22, E(t, "Fort").Al(v: VerticalAlignment.Center), new AvantApres(a, b), E($"{N(a)} {u} sans, {N(b)} {u} avec", "Petit", true).Al(v: VerticalAlignment.Center)));
        var p = Pile(); p.Children.Add(geant.Mt(0, 10, 0, 24)); p.Children.Add(E(x > 1.1 ? "plus de puissance pour ton appli quand deux programmes gourmands tournent derrière." : "Le pilote n'a rien changé sur ce test : ton PC avait assez de marge.", "Phrase", false, 24).Max(620).Al(HorizontalAlignment.Left).Mt(0, 0, 0, 16).Rg(2));
        p.Children.Add(L("Puissance pour ton appli", c.TravailSans, c.TravailAvec, "M/s").Rg(3)); p.Children.Add(L("Retard de réaction", c.RetardSans, c.RetardAvec, "ms").Rg(4)); p.Children.Add(Btn("Refaire le test", Tester, "SecondaireEncre").Al(HorizontalAlignment.Left).Mt(0, 26).Rg(5)); Section(Page(p));
    }

    async void Tester()
    {
        if (_run) return; _run = true; Barre(); var (st, j) = Attente("Le PC va être volontairement saturé pendant 20 secondes, c'est normal qu'il chauffe."); _m.Suspended = true; var prog = new Progress<(string, double)>(p => { st.Text = p.Item1; j.Value = p.Item2; });
        try { _m.Governor.RestoreAll(); _m.Gains.Charge = await Task.Run(() => Bench.UnderLoad(_m.Governor, new ProcessTable(), prog)); _m.SaveGains(); }
        catch (Exception e) { Log.Write("Test sous charge : " + e); App.Fenetre.Toast("Test impossible : " + e.Message, true); }
        finally { _m.Suspended = false; _run = false; Choisir(Arc.Choix); }
    }

    // ---------------- en jeu ----------------
    void EnJeu()
    {
        App.Fenetre.Scene.Crans(0, 0); var l = _m.Games.All.Where(g => g.Preuve != null).OrderByDescending(g => g.Preuve!.Quand).ToList();
        if (l.Count == 0) { Section(Vide("Tes vrais FPS, avec et sans Survolt", "Lance un jeu, ouvre l'écran Jeux et clique sur « Prouver le gain ». Survolt s'éteint et se rallume pendant 2 minutes, puis compare.", Btn("Voir mes jeux", () => App.Fenetre.Aller("jeux"), "PrimaireEncre"), true).Rg(1)); return; }
        var p = Pile(); int r = 0; foreach (var g in l) { var q = g.Preuve!; p.Children.Add(Trait(Cols("236 * 158", 22, V(1, E(g.Nom, "Fort"), E($"Creux : {q.LowSans:0} puis {q.LowAvec:0} FPS", "Petit", true)), new AvantApres(q.FpsSans, q.FpsAvec).Al(v: VerticalAlignment.Center), V(2, E($"{q.FpsSans:0} puis {q.FpsAvec:0} FPS", "Petit", true), E(q.Fiable ? $"{(q.GainPct >= 0 ? "+" : "")}{Fmt.N(q.GainPct)} %" : "Pareil", q.Fiable ? "Titre" : "Corps", !q.Fiable)))).Rg(r++)); } Section(Page(p));
    }
}
