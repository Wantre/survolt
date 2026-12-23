using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using static Survolt.App.Ui;

namespace Survolt.App;

/// <summary>Installer ou retirer Survolt : une seule fenêtre, où le jour se lève à mesure que ça avance.</summary>
public sealed class Installeur : Window
{
    readonly Scene _scene = new(); readonly Border _corps = new(); readonly bool _retirer, _portable; readonly (string exe, Version v, Genre g)? _deja; Choix _c; bool _marche, _annuler = true, _effacer; double _jour;
    /// <summary>« portable » propose aussi de s'en servir sans rien installer.</summary>
    public Installeur(bool retirer, bool portable)
    {
        _retirer = retirer; _portable = portable; _deja = Installation.Trouver(); _c = new(); Title = retirer ? "Désinstaller Survolt" : "Installer Survolt"; Width = 980; Height = 660; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = B("Vide"); UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); try { Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Survolt;component/Assets/survolt.ico")); } catch { }
        WindowChrome.SetWindowChrome(this, new() { CaptionHeight = 60, ResizeBorderThickness = new(0), GlassFrameThickness = new(0, 0, 0, 1), CornerRadius = new(0), UseAeroCaptionButtons = false }); var x = IcoBtn("\uE8BB", "Fermer", Close).Al(HorizontalAlignment.Right, VerticalAlignment.Top).Mt(0, 12, 14); WindowChrome.SetIsHitTestVisibleInChrome(x, true);
        Content = new Grid { Children = { _scene, new Image { Source = Marque.Logo(), Width = 30, Height = 30, Margin = new(46, 24, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }, _corps, x } }; _corps.Margin = new(46, 84, 46, 40); _scene.Attacher(this); _scene.Aller(Ciel(0)); if (retirer) Depart(); else Accueil();
        Closing += (_, e) => e.Cancel = _marche; PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }
    static Pose Ciel(double f) => new(s => (s.Width * 1.01, s.Height * .60, s.Height * .60), 150 - 30 * f, -.80 + 1.25 * f, .3, Palette.Azur with { Villes = new(1, .80, .48, 2.2 - 1.6 * f) }, .42 + .7 * f, 1);
    void Lever(double f) { _jour = f; _scene.Aller(Ciel(f), .05, 1.1); }
    void Poser(params UIElement?[] l) { var p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 540 }; int n = 0; foreach (var e in l) if (e is FrameworkElement f) p.Children.Add(f.Rg(n++)); _corps.Child = p; }
    static FrameworkElement Titre_(string t) => new Titre(t, 60) { HorizontalAlignment = HorizontalAlignment.Left };
    FrameworkElement Case(string t, string d, bool on, Action<bool> f) => Rangee(Cols("* auto", 24, V(2, T(t, "Titre"), T(d, "Discret")), Levier(on, t, v => { f(v); return true; }).Al(v: VerticalAlignment.Center)), 11, false);

    // ---------------- installer ----------------
    void Accueil()
    {
        bool maj = _deja is { } d && d.v < Installation.Actuelle, meme = _deja is { } q && q.v >= Installation.Actuelle; var v = Installation.Dire(Installation.Actuelle);
        Poser(Titre_(maj ? "Mettre à jour" : "Installer"), T(maj ? $"Survolt {Installation.Dire(_deja!.Value.v)} devient Survolt {v}. Tes réglages restent." : meme ? $"Survolt {Installation.Dire(_deja!.Value.v)} est déjà installé. Tu peux le réinstaller par-dessus, tes réglages restent." : "Il démarre avec Windows et se tient à jour tout seul.", "Phrase").Mt(0, 16, 0, 22), new Filet("FiletVif"),
            Case("Examiner et optimiser le PC à la première ouverture", "Chaque étape est chronométrée, et tout peut s'annuler.", _c.Examen, x => _c = _c with { Examen = x }), Case("Le lancer avec Windows", "Réduit près de l'horloge, sans rien te demander.", _c.Demarrage, x => _c = _c with { Demarrage = x }), Case("Se mettre à jour tout seul", "Depuis sa page GitHub, quand tu ne fais rien d'important.", _c.Majs, x => _c = _c with { Majs = x }),
            Case("Entretenir le PC pendant tes pauses", "Jette les vieux restes et soigne le SSD, une fois par semaine.", _c.Ronde, x => _c = _c with { Ronde = x }), Case("Raccourci sur le bureau", "Il est toujours dans le menu Démarrer.", _c.Bureau, x => _c = _c with { Bureau = x }),
            H(22, Btn(maj ? "Mettre à jour" : "Installer", () => Lancer(Genre.Commun), "Primaire"), _portable ? Btn("M'en servir sans installer", Portable, "Lien").Al(v: VerticalAlignment.Center) : null).Mt(0, 26));
    }
    void Portable() { try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--sans-installer") { UseShellExecute = false }); } catch (Exception e) { Log.Write("Version portable : " + e.Message); } Close(); }
    TextBlock? _fait; Jauge? _j;
    void Avancer(string titre, string texte) { _fait = T(texte, "Corps", "Brume"); _j = new Jauge(Scene.Accent) { Width = 420, HorizontalAlignment = HorizontalAlignment.Left }; Poser(Titre_(titre), _fait.Mt(0, 24, 0, 16), _j); }
    async void Lancer(Genre g)
    {
        _marche = true; var c = _c with { Genre = g }; Avancer("Un instant", g == Genre.Commun && !Native.IsAdmin ? "Windows te demande ton accord…" : "Copie du programme…"); string? souci = null; bool refus = false; int n = 0; var p = new Progress<string>(s => { _fait!.Text = s + "…"; _j!.Value = Math.Min(.9, ++n * .22); Lever(_j.Value); });
        try
        {
            if (g == Genre.Commun && !Native.IsAdmin) { var q = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas", Arguments = string.Join(" ", c.Arguments().Select(a => a.Contains(' ') ? $"\"{a}\"" : a)) })!; _fait!.Text = "Installation…"; _j!.Value = .5; Lever(.5); await q.WaitForExitAsync(); if (q.ExitCode != 0) souci = Log1(c.Donnees) ?? "L'installation s'est arrêtée."; }
            else await Task.Run(() => Installation.Poser(c, Environment.ProcessPath!, ((IProgress<string>)p).Report));
        }
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { refus = true; } catch (Exception e) { Log.Write("Installation : " + e); souci = e.Message; }
        _marche = false; if (refus) { Lever(0); Poser(Titre_("Sans accord"), T("Windows protège le dossier des programmes, il lui faut ton accord. Tu peux aussi installer Survolt pour ton compte seulement : ça marche, avec moins de pouvoirs au démarrage.", "Corps").Mt(0, 20, 0, 28), H(14, Btn("Réessayer", () => Lancer(Genre.Commun), "Primaire"), Btn("Pour mon compte seulement", () => Lancer(Genre.Perso)))); return; }
        if (souci != null) { Lever(0); Poser(Titre_("Pas encore"), T(souci, "Corps").Mt(0, 20, 0, 28), H(14, Btn("Réessayer", () => Lancer(g), "Primaire"), Btn("Fermer", Close))); return; }
        _j!.Value = 1; Lever(1); _scene.Decharge(); Poser(Titre_("Installé"), T("Survolt s'ouvre.", "Phrase").Mt(0, 20)); await Task.Delay(1300); Ouvrir(c); Close();
    }
    /// <summary>La raison donnée par l'installation lancée en administrateur, laissée dans le dossier de données.</summary>
    static string? Log1(string donnees) { try { var f = Path.Combine(donnees, "installation.txt"); if (!File.Exists(f)) return null; var t = File.ReadAllText(f); File.Delete(f); return t; } catch { return null; } }
    public static void Ouvrir(Choix c)
    {
        var exe = Path.Combine(Installation.Dossier(c.Genre), Installation.Exe); try { Directory.CreateDirectory(c.Donnees); File.WriteAllText(Path.Combine(c.Donnees, "ouvrir"), ""); AllowSetForegroundWindow(-1); if (c.Genre == Genre.Commun && Installation.Ouvrir(exe)) return; Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) }); } catch (Exception e) { Log.Write("Ouverture : " + e.Message); }
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);

    // ---------------- retirer ----------------
    void Depart()
    {
        if (!Installation.Installe && _deja == null) { Poser(Titre_("Rien ici"), T("Survolt n'est pas installé sur ce PC. Une copie portable se retire en supprimant son dossier.", "Phrase").Mt(0, 20, 0, 28), Btn("Fermer", Close).Al(HorizontalAlignment.Left)); return; }
        Poser(Titre_("Au revoir"), T("Le programme, ses raccourcis et son démarrage partent.", "Phrase").Mt(0, 16, 0, 22), new Filet("FiletVif"), Case("Remettre le PC comme avant", "Chaque réglage posé par Survolt reprend sa valeur d'origine.", _annuler, v => _annuler = v), Case("Effacer aussi mes données", "Habitudes apprises, mesures et préférences.", _effacer, v => _effacer = v), H(14, Btn("Désinstaller", Partir, "Primaire"), Btn("Le garder", Close)).Mt(0, 26));
    }
    async void Partir()
    {
        if (Installation.Protege && !Native.IsAdmin) { try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--desinstaller --silencieux --montrer" + (_annuler ? "" : " --garder-reglages") + (_effacer ? " --effacer-donnees" : "")) { UseShellExecute = true, Verb = "runas" }); Close(); } catch (Win32Exception) { } return; }
        _marche = true; Avancer("Un instant", "Je range…"); _j!.Value = .6; string? souci = null; try { await Task.Run(() => Retirer(_annuler, _effacer)); } catch (Exception e) { Log.Write("Désinstallation : " + e); souci = e.Message; } _marche = false; if (souci != null) { Poser(Titre_("Pas encore"), T(souci, "Corps").Mt(0, 20, 0, 28), Btn("Fermer", Close).Al(HorizontalAlignment.Left)); return; } Poser(Titre_("C'est fait"), T("Survolt est parti." + (_annuler ? " Ton PC est comme avant lui." : ""), "Phrase").Mt(0, 20)); await Task.Delay(1600); Close();
    }
    public static void Retirer(bool annuler, bool effacer)
    {
        Installation.Fermer(); if (annuler) { using var e = new Engine(); e.Governor.Recover(); foreach (var t in Catalogue.Tous.Where(t => e.Journal.Owns(t.Id))) try { t.Annuler(e.Journal); } catch (Exception x) { Log.Write($"Retour de {t.Titre} : {x.Message}"); } foreach (var o in e.Journal.Items.Select(c => c.Owner).Distinct().ToList()) e.Journal.UndoOwner(o); }
        Installation.Retirer(Installation.Protege ? Genre.Commun : Installation.Installe ? Genre.Perso : Installation.Trouver()?.g ?? Genre.Perso); if (effacer) Installation.EffacerDonnees();
    }
}
