using System.Windows;
using System.Windows.Controls;
using static Survolt.App.Ui;

namespace Survolt.App;

public sealed class Internet : Planche
{
    List<Browser>? _nav; List<DnsScore>? _dns; List<PageTiming>? _pages; bool _occupe;

    public Internet() : base("Internet", false, "Navigateurs", "DNS", "Vitesse des pages") { }
    public override void Ouvrir(string? arg) { if (Array.IndexOf(["navigateurs", "dns", "pages"], arg) is var i and >= 0) Arc.Choix = i; Choisir(Arc.Choix); }
    protected override void Choisir(int i) { if (i == 0) { Navigateurs(); Lire(); } else if (i == 1) MontrerDns(); else MontrerPages(); }

    // ---------------- navigateurs ----------------
    void Lire() => Task.Run(() => Browsers.Scan(_m.Procs.Current.Values)).ContinueWith(t => Dispatcher.BeginInvoke(() => { bool premier = _nav == null; _nav = t.IsFaulted ? [] : t.Result; if (Arc.Choix == 0) Navigateurs(premier); }));

    void Navigateurs(bool entree = true)
    {
        if (_nav == null) { Phrase.Text = "Des navigateurs légers et des pages qui partent tout de suite."; Section(T("Lecture des navigateurs…", "Discret")); return; }
        int turbo = _nav.Count(b => b.Policy.Length > 0 && Browsers.TurboOn(b)), total = _nav.Count(b => b.Policy.Length > 0); App.Fenetre.Scene.Crans(total, turbo);
        Phrase.Text = _nav.Count == 0 ? "Des navigateurs légers et des pages qui partent tout de suite." : turbo == total ? "Tous tes navigateurs sont en mode turbo." : turbo == 0 ? $"Aucun de tes {total} navigateurs n'est encore en mode turbo." : $"{Fmt.Plural(turbo, "navigateur", "navigateurs")} sur {total} en mode turbo.";
        if (_nav.Count == 0) { Section(Vide("Aucun navigateur trouvé", "Survolt connaît Comet, Chrome, Edge, Brave, Opera, Vivaldi et Firefox.")); return; }
        var p = Pile(); int r = 0; foreach (var b in _nav) { var f = Fiche(b); p.Children.Add(entree ? f.Rg(1 + 2 * r++) : f); } Section(Page(p));
    }

    FrameworkElement Fiche(Browser b)
    {
        static StackPanel C(string v, string t) => V(3, T(v, "Mesure", null, 19), T(t, "Petit"));
        var infos = Cols("* * * *", 10, C(b.Ouvert ? Fmt.Bytes(b.Ram) : "Fermé", b.Ouvert ? "de mémoire" : "ne consomme rien"), C($"{b.Processus}", "processus"), C(Fmt.Bytes(b.Cache), "de cache"), b.Chromium ? C($"{b.Extensions}", "extensions") : null);
        var notes = new StackPanel(); void N(string t, bool alerte = true) => notes.Children.Add(Cols("auto *", 12, Triangle(11, alerte ? "Attention" : "Sourd").Al(v: VerticalAlignment.Top).Mt(0, 5), T(t, "Discret")).Mt(0, 0, 0, 7));
        if (b.AccelerationGpu == false) N("L'accélération matérielle est coupée : vidéos et défilement passent par le processeur. Réactive-la dans Paramètres, Système.");
        if (b.Extensions > 25) N($"{b.Extensions} extensions, et la plupart s'exécutent sur chaque page. C'est la première cause de lenteur : retire celles que tu n'utilises plus.");
        if (b.ResteEnFond == true && b.Policy.Length > 0) N("Il peut continuer à tourner après que tu l'as fermé.", false);
        UIElement? turbo = null, vider = null;
        if (b.Policy.Length > 0)
        {
            var levier = Levier(Browsers.TurboOn(b), "Navigation turbo pour " + b.Nom, v => { bool ok = App.Fenetre.Essayer(() => Browsers.Turbo(_m.Journal, b, v), v ? $"{b.Nom} passera en mode turbo à son prochain démarrage." : $"{b.Nom} a retrouvé ses réglages."); if (ok) Task.Delay(300).ContinueWith(_ => Lire()); return ok; });
            turbo = Cols("auto *", 16, levier, V(1, T("Navigation turbo", "Fort"), T("Onglets inactifs endormis, pages préchargées, rien ne tourne une fois fermé.", "Petit")));
        }
        if (b.Cache > 20 << 20) vider = Btn("Vider le cache", () => Vider(b)).Al(v: VerticalAlignment.Center);
        var etat = b.Ouvert ? T("Ouvert", "Legende", "Accent").Al(v: VerticalAlignment.Bottom).Mt(0, 0, 0, 6) : null;
        return V(18, V(10, Cols("auto auto *", 14, T(b.Nom, "Phrase", null, 30), etat), new Filet("FiletVif")), infos, notes.Children.Count > 0 ? notes : null, turbo == null && vider == null ? null : Cols("* auto", 20, turbo, vider)).Mt(0, 0, 0, 46);
    }

    void Vider(Browser b)
    {
        var i = Cleaner.Items([b]).First(x => x.Id == "nav:" + b.Nom); if (Cleaner.Blocked(i)) { App.Fenetre.Toast($"Ferme d'abord {b.Nom}, puis réessaie.", true); return; }
        App.Fenetre.Dialogue($"Vider le cache de {b.Nom} ?", $"{Fmt.Bytes(b.Cache)} seront supprimés pour de bon. Mots de passe, onglets et historique restent. Les premières pages mettront un peu plus de temps à s'afficher.", "Vider le cache",
            () => Task.Run(() => Cleaner.Clean(i)).ContinueWith(t => Dispatcher.BeginInvoke(() => { _m.Gains.OctetsLiberes += t.Result.Libere; _m.SaveGains(); App.Fenetre.Toast($"{Fmt.Bytes(t.Result.Libere)} libérés."); Lire(); })));
    }

    // ---------------- DNS ----------------
    void MontrerDns()
    {
        Phrase.Text = "Le DNS trouve l'adresse d'un site. S'il est lent, chaque nouvelle page attend."; App.Fenetre.Scene.Crans(0, 0);
        if (_dns == null) { Section(Vide("Ton DNS est-il rapide ?", "Survolt interroge les principaux serveurs depuis ta connexion et les classe. Compte une dizaine de secondes.", Btn("Comparer les DNS", MesurerDns, "Primaire")).Rg(1)); return; }
        var ok = _dns.Where(x => double.IsFinite(x.Ms)).ToList(); if (ok.Count == 0) { Section(Vide("Aucun DNS n'a répondu", "Vérifie ta connexion, puis réessaie.", Btn("Comparer à nouveau", MesurerDns, "Primaire"))); return; }
        var cur = ok.FirstOrDefault(x => x.Actuel); var best = ok[0]; double mx = ok.Max(x => x.Ms); var p = Pile(); int r = 1;
        p.Children.Add(T(cur == null ? "Voici le classement." : best.Actuel ? "Ton DNS actuel est déjà le plus rapide. Ne change rien." : cur.Ms - best.Ms < 5 ? $"{best.Serveur.Nom} est à peine plus rapide : tu ne sentirais pas la différence." : $"{best.Serveur.Nom} répond {Fmt.N(cur.Ms / best.Ms)} fois plus vite que ton DNS actuel.", "Phrase", null, 24).Mt(0, 0, 0, 20).Rg(0)); p.Children.Add(new Filet("FiletVif"));
        foreach (var x in ok)
        {
            FrameworkElement act = x.Actuel ? T("Actuel", "Legende", "Accent").Al(v: VerticalAlignment.Center) : Btn("Utiliser", () => { if (App.Fenetre.Essayer(() => Dns.Use(_m.Journal, x.Serveur), $"DNS {x.Serveur.Nom} activé.")) MesurerDns(); }, "Lien").Al(HorizontalAlignment.Left, VerticalAlignment.Center);
            p.Children.Add(Rangee(Cols("190 * 74 64", 18, V(1, T(x.Serveur.Nom, "Fort"), T(x.Serveur.Note, "Petit")), new Jauge(x.Actuel ? Scene.Accent : null) { Value = x.Ms / mx }.Al(v: VerticalAlignment.Center), T($"{x.Ms:0} ms", "Mesure").Al(v: VerticalAlignment.Center), act), 12).Rg(r++));
        }
        foreach (var x in _dns.Where(x => !double.IsFinite(x.Ms))) p.Children.Add(T($"{x.Serveur.Nom} ne répond pas depuis ta connexion.", "Petit").Mt(4, 12));
        p.Children.Add(H(26, Btn("Comparer à nouveau", MesurerDns, "Lien"), _m.Journal.Owns("net.dns") ? Btn("Revenir à mon DNS d'origine", () => { if (App.Fenetre.Essayer(() => _m.Journal.UndoOwner("net.dns"), "DNS d'origine rétabli.")) MesurerDns(); }, "Lien") : null).Mt(4, 24)); Section(Page(p));
    }

    async void MesurerDns()
    {
        if (_occupe) return; _occupe = true; var st = T("Mesure…", "Phrase", null, 24); Section(st);
        try { var prog = new Progress<string>(s => st.Text = s + "…"); _dns = await Task.Run(() => Dns.Bench(prog)); if (Arc.Choix == 1) MontrerDns(); }
        catch (Exception e) { Log.Write("DNS : " + e); App.Fenetre.Toast("La mesure a échoué. Détails dans survolt.log.", true); if (Arc.Choix == 1) MontrerDns(); }
        finally { _occupe = false; }
    }

    // ---------------- pages ----------------
    void MontrerPages()
    {
        Phrase.Text = "Six sites connus, chronométrés étape par étape."; App.Fenetre.Scene.Crans(0, 0);
        if (_pages == null) { Section(Vide("Où part le temps ?", "Survolt ouvre une connexion vers chaque site et mesure ce qui te fait attendre : l'adresse, la connexion, la sécurité ou le site lui-même.", Btn("Tester les pages", MesurerPages, "Primaire")).Rg(1)); return; }
        if (_pages.Count == 0) { Section(Vide("Aucun site n'a répondu", "Vérifie ta connexion, puis réessaie.", Btn("Recommencer", MesurerPages, "Primaire"))); return; }
        var r = _pages; double mx = r.Max(x => x.Total); var pire = new[] { ("trouver l'adresse", r.Average(x => x.Dns)), ("se connecter", r.Average(x => x.Connexion)), ("sécuriser la connexion", r.Average(x => x.Securite)), ("attendre le site", r.Average(x => x.Reponse)) }.MaxBy(x => x.Item2); var p = Pile(); int n = 2;
        p.Children.Add(Cols("auto *", 22, T($"{Stats.Median(r.Select(x => x.Total)):0} ms", "Chiffre", null, 62), V(2, T("avant qu'un site réponde", "Phrase"), T($"L'étape la plus longue : {pire.Item1}, {pire.Item2:0} ms.", "Discret")).Al(v: VerticalAlignment.Bottom)).Mt(0, 0, 0, 24).Rg(0)); p.Children.Add(new Filet("FiletVif"));
        foreach (var x in r.OrderBy(x => x.Total)) p.Children.Add(Rangee(Cols("190 * 80", 18, T(x.Site, "Fort"), new Jauge { Value = x.Total / mx }.Al(v: VerticalAlignment.Center), T($"{x.Total:0} ms", "Mesure")), 13).Tip($"Adresse {x.Dns:0} ms, connexion {x.Connexion:0} ms, sécurité {x.Securite:0} ms, réponse {x.Reponse:0} ms").Rg(n++));
        p.Children.Add(Btn("Recommencer", MesurerPages, "Lien").Al(HorizontalAlignment.Left).Mt(4, 24)); Section(Page(p));
    }

    async void MesurerPages()
    {
        if (_occupe) return; _occupe = true; var st = T("Ouverture…", "Phrase", null, 24); Section(st);
        try { var prog = new Progress<string>(s => st.Text = s + "…"); _pages = await Task.Run(() => PageBench.Run(prog)); if (Arc.Choix == 2) MontrerPages(); }
        catch (Exception e) { Log.Write("Pages : " + e); App.Fenetre.Toast("La mesure a échoué. Détails dans survolt.log.", true); if (Arc.Choix == 2) MontrerPages(); }
        finally { _occupe = false; }
    }
}
