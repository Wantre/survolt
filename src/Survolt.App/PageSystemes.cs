using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Survolt.App.Ui;

namespace Survolt.App;

/// <summary>Les systèmes créés pour Survolt : chacun montre son chiffre du moment, se coupe, et peut prouver son effet.</summary>
public sealed class PageSystemes : Planche
{
    static readonly string[] Familles = ["Puissance", "Mémoire", "Fluidité", "Images", "Gardiens"]; readonly Dictionary<string, (TextBlock v, TextBlock l)> _vivants = new(); readonly HashSet<string> _enPreuve = []; Vitrine? _vitrine; List<(Screen s, double hz)>? _ecrans; string _sigFuites = "";
    const int Puis = 0, Mem = 1, Img = 3, Gard = 4; Systemes S => _m.Systemes;
    public PageSystemes() : base("Systèmes", false, Familles) { }

    public override void Ouvrir(string? arg) { int k = Array.FindIndex(Familles, f => Cle(f) == arg); Entete(); if (k >= 0 && k != Arc.Choix) Arc.Choix = k; else Choisir(Arc.Choix); Mesurer(); }
    public override void Fermer() { _vitrine?.Arreter(); _vitrine = null; }
    static string Cle(string f) => f.ToLowerInvariant().Replace("é", "e");
    void Entete() { int on = Systemes.Fiches.Count(f => S.Actif(f.Id)); Phrase.Text = $"{on} systèmes sur {Systemes.Fiches.Length} sont allumés. Tous ont été créés pour Survolt, et tous peuvent se couper."; App.Fenetre.Scene.Crans(Systemes.Fiches.Length, on); }
    void Mesurer() { if (_ecrans != null) return; Task.Run(() => { var l = Exemple.Actif ? [(new Screen("", "", 2560, 1440, 144, 144, false, true), 143.98)] : DisplayInfo.Screens().Where(s => !s.Virtual).Select(s => (s, Cadence.Mesurer(s.Device))).ToList(); Dispatcher.BeginInvoke(() => { _ecrans = l; if (Arc.Choix == Img) Choisir(Img); }); }); }

    protected override void Choisir(int i)
    {
        _vitrine?.Arreter(); _vitrine = null; _vivants.Clear(); var p = Pile(); int n = 0; if (i == Img) { _vitrine = new Vitrine(); p.Children.Add(_vitrine.Mt(0, 0, 0, 24).Rg(n++)); } p.Children.Add(new Filet("FiletVif"));
        foreach (var f in Systemes.Fiches.Where(f => f.Famille == Familles[i])) p.Children.Add(Ligne(f).Rg(n++)); if (i == Puis) Trouvailles(p, n); else if (i == Mem) Fuites(p, n); else if (i == Img) Ecrans(p, n); else if (i == Gard) { n = Nouveaux(p, n); Secousses(p, n); } Section(Page(p));
    }

    FrameworkElement Ligne(FicheSysteme f)
    {
        var (v, l) = S.Mesure(f.Id); var tv = T(v, "Phrase", null, 24); tv.TextAlignment = TextAlignment.Right; var tl = T(l, "Petit"); tl.TextAlignment = TextAlignment.Right; _vivants[f.Id] = (tv, tl); bool bloque = f.Admin && !Native.IsAdmin && !Exemple.Actif;
        var preuve = T(S.Preuve(f.Id) is { } q ? q : "", "Corps", "Accent"); preuve.Visibility = preuve.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; AutomationProperties.SetLiveSetting(preuve, AutomationLiveSetting.Polite); Button? b = null;
        if (Preuves.Possibles.Contains(f.Id)) { b = Btn(preuve.Text.Length > 0 ? "Mesurer à nouveau" : "Prouver", () => Prouver(f, b!, preuve), "Lien").Al(HorizontalAlignment.Left).Mt(0, 5); AutomationProperties.SetName(b, "Prouver l'effet de " + f.Nom); if (_enPreuve.Contains(f.Id)) b.IsEnabled = false; }
        var nom = new Titre(f.Nom, 25, null, false, 3, false) { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 5, 0, 0) }; var levier = Levier(S.Actif(f.Id), f.Nom, on => { S.Regler(f.Id, on); Entete(); Rafraichir(); if (bloque && on) App.Fenetre.Toast($"{f.Nom} agira quand Survolt aura les droits administrateur."); return true; });
        return Rangee(Cols("150 * 160 auto", 18, nom, V(4, T(f.Effet, "Titre"), T(f.Comment, "Discret"), bloque ? T("Agit avec les droits administrateur.", "Petit", "Sourd") : null, preuve, b), V(1, tv, tl).Al(v: VerticalAlignment.Top), levier.Al(v: VerticalAlignment.Top).Mt(0, 4)), 17);
    }

    async void Prouver(FicheSysteme f, Button b, TextBlock t)
    {
        if (!_enPreuve.Add(f.Id)) return; b.IsEnabled = false; t.Visibility = Visibility.Visible; t.Text = "Mesure en cours…"; var p = new Progress<double>(x => { if (_enPreuve.Contains(f.Id)) t.Text = $"Mesure en cours… {x * 100:0} %"; }); string r;
        try { r = await Preuves.Prouver(S, _m, f.Id, p); } catch (Exception e) { Log.Write($"Preuve {f.Id} : {e}"); r = "Mesure impossible : " + e.Message; } _enPreuve.Remove(f.Id); t.Text = r; Apparaitre(t); b.IsEnabled = true; Rafraichir();
    }

    // ---------------- mémoire : fuites et oubliés ----------------
    static string Sig(Systemes s) => string.Join(",", s.Fuites.Select(f => f.Pid)) + "|" + s.Oublies.Count;
    void Fuites(Panel p, int n)
    {
        _sigFuites = Sig(S); if (S.Fuites.Count > 0)
        {
            p.Children.Add(T("Ils ne referment rien", "Legende").Mt(4, 32, 0, 9).Rg(n)); p.Children.Add(new Filet()); foreach (var f in S.Fuites.Take(6))
            {
                var nom = f.Affiche; var b = Btn("Relancer", () => Relancer(f, nom)); b.IsEnabled = Spectres.Relancable(f) || Exemple.Actif; AutomationProperties.SetName(b, "Relancer " + nom); p.Children.Add(Rangee(Cols("auto * auto", 16, Triangle(15).Al(v: VerticalAlignment.Top).Mt(0, 5), V(2, T(nom, "Titre"), T($"{(f.Service != null ? "Ce service" : "Il")} {f.Constat}.", "Discret")), b), 12).Rg(n++));
            }
        }
        if (S.Oublies.Count == 0) return; p.Children.Add(T("Outils restés ouverts tout seuls", "Legende").Mt(4, 32, 0, 9).Rg(n)); p.Children.Add(new Filet());
        foreach (var g in S.Oublies.GroupBy(o => o.Name).OrderByDescending(g => g.Sum(x => x.Engage)).Take(6)) p.Children.Add(Rangee(Cols("* auto", 16, V(2, T(AppList.NiceName(g.Key, ""), "Titre"), T($"{Fmt.Plural(g.Count(), "exemplaire", "exemplaires")} sans fenêtre, lancé par un programme déjà fermé.", "Discret")), T(Fmt.Bytes(g.Sum(x => x.Engage)), "Phrase", null, 21).Al(v: VerticalAlignment.Center)), 12, false).Rg(n++));
    }
    void Relancer(Spectre f, string nom)
    {
        if (f.Service != null && !Native.IsAdmin && !Exemple.Actif) { App.Fenetre.DemanderAdmin(); return; } bool bt = f.Bluetooth;
        App.Fenetre.Dialogue($"Relancer {nom} ?", f.Service != null ? "Le service s'arrête et repart en une seconde." + (bt ? " Tes appareils Bluetooth se déconnectent un instant." : "") : "L'appli se ferme puis se rouvre. Enregistre d'abord ce que tu y fais.", "Relancer", () => { if (Exemple.Actif) return; Task.Run(() => { try { return Spectres.Relancer(f, _m.Procs); } catch (UnauthorizedAccessException) { return (false, 0L, "Il faut les droits administrateur."); } catch (Exception e) { return (false, 0L, e.Message); } }).ContinueWith(t => Dispatcher.BeginInvoke(() => { var (ok, rendu, msg) = t.Result; App.Fenetre.Toast(ok && rendu > 0 ? $"{msg} {rendu:N0} poignées rendues." : msg, !ok); Task.Run(() => S.Chercher()).ContinueWith(_ => Dispatcher.BeginInvoke(() => { if (Arc.Choix == Mem) Choisir(Mem); })); })); });
    }

    // ---------------- images : écrans ----------------
    void Ecrans(Panel p, int n)
    {
        if (_ecrans == null) return; p.Children.Add(T("Tes écrans, mesurés sur leur signal", "Legende").Mt(4, 32, 0, 9).Rg(n)); p.Children.Add(new Filet());
        foreach (var (s, hz) in _ecrans)
        {
            var b = H(12, s.MaxHz > s.Hz ? Btn($"Passer à {s.MaxHz} Hz", () => { if (Cadence.Regler(s.Device, s.MaxHz)) { App.Fenetre.Toast($"Ton écran est à {s.MaxHz} Hz."); _ecrans = null; Task.Delay(1500).ContinueWith(_ => Dispatcher.BeginInvoke(Mesurer)); } else App.Fenetre.Toast("L'écran a refusé cette fréquence.", true); }) : null, s.MaxHz <= s.Hz && !Exemple.Actif && NvidiaDriver.Available && Cadence.Marches(s.MaxHz) is { Count: > 0 } m ? Btn("Essayer plus haut", () => Pousser(s, m), "Lien") : null).Al(v: VerticalAlignment.Center);
            p.Children.Add(Rangee(Cols("* auto auto", 20, V(2, T(s.Primary ? "Écran principal" : "Second écran", "Titre"), T($"{s.Width} × {s.Height}, {s.MaxHz} Hz au maximum d'après lui.", "Discret")), T(hz > 0 ? $"{Fmt.N(hz, "0.00")} Hz" : $"{s.Hz} Hz", "Phrase", null, 24).Al(v: VerticalAlignment.Center), b), 13, false).Rg(n++));
        }
    }
    void Pousser(Screen s, List<int> marches)
    {
        int hz = marches[0]; var choix = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 16, 0, 0) }; foreach (var m in marches) { var k = m; var r = Radio($"{k} Hz", "marche", "Segment", k == hz, () => hz = k); r.Foreground = B("Encre"); choix.Children.Add(r); }
        App.Fenetre.Dialogue("Dépasser le maximum annoncé ?", V(0, T("Beaucoup d'écrans acceptent quelques hertz de plus que ce qu'ils annoncent. L'image peut disparaître quelques secondes : ne touche à rien. Sans réponse de ta part en 15 secondes, tout revient comme avant, même si Survolt s'arrête.", "Corps", "EncreDouce", 15), T("Certains fabricants ne couvrent pas cet usage. Monte d'une marche à la fois.", "Corps", "EncreDouce", 15).Mt(0, 8), choix), "Essayer", () => Tenter(s, hz));
    }
    void Tenter(Screen s, int hz)
    {
        Task.Run(() => new Cadence.Essai(s.Device, hz)).ContinueWith(t => Dispatcher.BeginInvoke(() =>
        {
            if (t.IsFaulted) { App.Fenetre.Toast("Essai impossible : " + t.Exception!.InnerException!.Message, true); return; } var e = t.Result; if (e.Erreur != "") { App.Fenetre.Toast(e.Erreur, true); e.Dispose(); return; } bool fini = false; var reste = T("", "Corps", "EncreDouce", 15); var h = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            void Clore(bool garder) { if (fini) return; fini = true; h.Stop(); App.Fenetre.FermerDialogue(); Task.Run(() => { bool ok = garder && e.Garder(); e.Dispose(); return ok; }).ContinueWith(x => Dispatcher.BeginInvoke(() => { App.Fenetre.Toast(x.Result ? $"{hz} Hz gardés." : "Ton écran est revenu à sa fréquence habituelle."); _ecrans = null; Mesurer(); })); }
            h.Tick += (_, _) => { double r = (e.Fin - DateTime.Now).TotalSeconds; if (r <= 0) Clore(false); else reste.Text = $"Retour automatique dans {Math.Ceiling(r):0} s."; }; h.Start(); App.Fenetre.Dialogue($"Tu vois bien l'image à {hz} Hz ?", reste, "Oui, la garder", () => Clore(true), "Revenir", false, () => Clore(false));
        }));
    }

    // ---------------- puissance : ce que le Chercheur a prouvé ----------------
    void Trouvailles(Panel p, int n)
    {
        var l = S.Chercheur.Trouvailles(); if (l.Count == 0) return; p.Children.Add(T("Ce que Chercheur a appris sur tes jeux", "Legende").Mt(4, 32, 0, 9).Rg(n)); p.Children.Add(new Filet());
        foreach (var (jeu, constat, c, essais) in l.Take(10)) p.Children.Add(Rangee(Cols("190 * auto", 20, T(jeu, "Titre"), T(constat, "Corps", c == Conclusion.Mieux ? "Accent" : null), T(Fmt.Plural(essais, "essai", "essais"), "Petit").Al(v: VerticalAlignment.Center)), 12, false).Rg(n++));
    }

    // ---------------- gardiens : nouveaux venus, secousses ----------------
    int Nouveaux(Panel p, int n)
    {
        var l = Exemple.Actif ? Exemple.Arrivants() : S.Douane.Nouveaux; if (l.Count == 0) return n; p.Children.Add(T("Nouveaux au démarrage de Windows", "Legende").Mt(4, 32, 0, 9).Rg(n)); p.Children.Add(new Filet());
        foreach (var (i, quand) in l.Take(8))
        {
            var b = Btn("Couper", () => { if (Exemple.Actif) return; if (App.Fenetre.Essayer(() => Startup.Set(i, false), $"{i.Nom} ne se lancera plus tout seul. Tu peux le remettre dans Applis.")) { S.Douane.Nouveaux.RemoveAll(x => x.i == i); Choisir(Gard); } }); AutomationProperties.SetName(b, "Couper le lancement de " + i.Nom); p.Children.Add(Rangee(Cols("* auto", 20, V(2, T(i.Nom, "Titre"), T($"Ajouté le {quand:d MMMM}. Il se lance maintenant avec Windows.", "Discret")), b), 12).Rg(n++));
        }
        return n;
    }

    void Secousses(Panel p, int n)
    {
        var l = Exemple.Actif ? Exemple.Secousses() : S.Sismographe?.Coupables() ?? []; if (l.Count == 0) return; p.Children.Add(T("Qui a fait trembler le PC", "Legende").Mt(4, 32, 0, 9).Rg(n)); p.Children.Add(new Filet()); double max = l.Max(x => x.pire);
        foreach (var (qui, fois, ms, cause) in l.Take(6)) p.Children.Add(Rangee(Cols("210 * 150", 20, V(1, T(qui.Length == 0 ? "Origine inconnue" : AppList.NiceName(qui, ""), "Titre"), T(char.ToUpper(cause[0]) + cause[1..], "Petit")), new Jauge(Scene.Accent) { Value = ms / max, VerticalAlignment = VerticalAlignment.Center }, T($"{ms:0} ms, {(fois == 1 ? "une fois" : fois + " fois")}", "Petit").Al(v: VerticalAlignment.Center)), 11, false).Rg(n++));
    }

    void Rafraichir() { foreach (var (id, (v, l)) in _vivants) { var (a, b) = S.Mesure(id); if (v.Text != a) v.Text = a; if (l.Text != b) l.Text = b; } }
    public override void Tick() { Rafraichir(); if (Arc.Choix == Mem && _sigFuites != Sig(S)) Choisir(Mem); }
}

/// <summary>Le même petit jeu deux fois : tel quel à 30 images par seconde, puis complété par Mirage. Calculé en direct, rien n'est enregistré.</summary>
sealed class Vitrine : Grid
{
    readonly WriteableBitmap _a = Toile(), _b = Toile(); readonly TextBlock _hz = T("", "Petit"); volatile bool _pris; static WriteableBitmap Toile() => new(Demonstration.L, Demonstration.H, 96, 96, PixelFormats.Bgr32, null);
    public Vitrine()
    {
        FrameworkElement Vue(WriteableBitmap w, string t, UIElement s, string nom) { var i = new Image { Source = w, Stretch = Stretch.Uniform }; AutomationProperties.SetName(i, nom); return V(8, i, Cols("auto * auto", 8, T(t, "Titre"), null, ((FrameworkElement)s).Al(v: VerticalAlignment.Center))); }
        Children.Add(Cols("* *", 16, Vue(_a, "Le jeu", T("30 images par seconde", "Petit"), "Le jeu tel quel, à 30 images par seconde"), Vue(_b, "Avec Mirage", _hz, "Le même jeu complété par Mirage"))); Loaded += (_, _) => { if (_s != null) return; var s = _s = new(); new Thread(() => Tourner(s.Token)) { IsBackground = true, Name = "Vitrine" }.Start(); }; Unloaded += (_, _) => Arreter();
    }
    CancellationTokenSource? _s; public void Arreter() { _s?.Cancel(); _s = null; }
    void Tourner(CancellationToken fin)
    {
        try
        {
            using var d = new Demonstration(); int hz = Exemple.Actif ? 144 : DisplayInfo.Hz, n = 0; var c = Stopwatch.StartNew(); double base0 = 0; long cadence = 0; var dep = Stopwatch.StartNew();
            while (!fin.IsCancellationRequested)
            {
                bool vu = false; if (Dispatcher.HasShutdownStarted) return; Dispatcher.Invoke(() => vu = IsVisible && (App.Capture || Window.GetWindow(this) is { IsActive: true, WindowState: not WindowState.Minimized })); if (!vu) { Thread.Sleep(250); continue; }
                for (int k = 0; k < hz / 2 && !fin.IsCancellationRequested; k++)
                {
                    double attendre = cadence * 1000.0 / hz - dep.Elapsed.TotalMilliseconds; if (attendre > 1) Thread.Sleep((int)attendre); else if (attendre < -200) cadence = (long)(dep.Elapsed.TotalSeconds * hz); cadence++; d.Avancer(1 + base0 + dep.Elapsed.TotalSeconds); if (_pris) continue; _pris = true; n++; var (x, y) = (d.Vraie, d.Montree);
                    Dispatcher.BeginInvoke(DispatcherPriority.Render, () => { var r = new Int32Rect(0, 0, Demonstration.L, Demonstration.H); _a.WritePixels(r, x, Demonstration.L * 4, 0); _b.WritePixels(r, y, Demonstration.L * 4, 0); _pris = false; });
                }
                double f = n / c.Elapsed.TotalSeconds; n = 0; c.Restart(); Dispatcher.BeginInvoke(() => _hz.Text = Exemple.Actif ? "144 images par seconde" : $"{f:0} images par seconde");
            }
        }
        catch (Exception e) when (e is TaskCanceledException or OperationCanceledException) { }
        catch (Exception e) { Log.Write("Vitrine : " + e.Message); Dispatcher.BeginInvoke(() => Visibility = Visibility.Collapsed); }
    }
}
