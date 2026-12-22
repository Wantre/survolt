using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;

namespace Survolt.App;

public sealed class App : Application
{
    public static Engine Moteur { get; private set; } = null!;
    public static MainWindow Fenetre { get; private set; } = null!;
    public static bool Capture { get; private set; }
    /// <summary>Instance de contrôle : invisible, séparée de celle de l'utilisateur, avec ses propres données.</summary>
    public static bool Essai { get; private set; }
    static string Nom(string n) => @"Local\Survolt." + n + (Essai ? ".Essai" : "");
    static Mutex? _mutex; Tray? _tray; Mini? _mini; bool _closing; Task<Engine>? _charge;

    [STAThread]
    public static int Main(string[] a)
    {
        if (a.Length > 1 && a[0] == "--charge") { Bench.Hog(int.Parse(a[1])); return 0; }
        if (a.Length > 1 && a[0] == "--attendre") try { Process.GetProcessById(int.Parse(a[1])).WaitForExit(8000); } catch { }
        bool icone = a.Length > 1 && a[0] == "--icone"; Capture = a.Contains("--capture"); Essai = a.Contains("--essai"); bool reduit = a.Contains("--reduit");
        if (Capture) { Store.Dir = Path.Combine(Path.GetTempPath(), "survolt-capture"); int x = Array.IndexOf(a, "exemple"); if (x >= 0 && x + 1 < a.Length) { Exemple.Actif = true; Exemple.Preparer(Path.GetFullPath(a[x + 1])); } }
        if (!Capture && !icone && !Unique()) return 0;
        // Les droits administrateur débloquent les réglages système. Un refus n'empêche pas d'utiliser l'appli.
        if (!Capture && !icone && !reduit && !Native.IsAdmin && !Essai && !a.Contains("--sans-admin") && Elever("")) return 0;
        // Version remplacée pendant qu'elle tournait : elle n'est plus utilisée, on l'efface
        if (!Capture && !icone) try { File.Delete(Path.Combine(AppContext.BaseDirectory, "Survolt.ancien.exe")); } catch { }
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new() { Source = new("pack://application:,,,/Survolt;component/Theme.xaml") });
        if (icone) { File.WriteAllBytes(a[1], Marque.Ico()); return 0; }
        app.Startup += async (_, _) => await app.Demarrer(reduit, a); return app.Run();
    }

    static bool Unique()
    {
        try { _mutex = new Mutex(true, Nom("Instance"), out bool neuf); if (neuf) return true; }
        catch (UnauthorizedAccessException) { }
        try { using var e = EventWaitHandle.OpenExisting(Nom("Montrer")); e.Set(); }
        // Une instance administrateur ne peut pas être réveillée directement : elle verra ce fichier au prochain battement
        catch { try { File.WriteAllText(Store.PathOf("montrer"), ""); } catch { } }
        return false;
    }

    /// <summary>Relance avec les droits administrateur. Renvoie faux si l'utilisateur refuse.</summary>
    public static bool Elever(string page)
    {
        try
        {
            _mutex?.Dispose(); _mutex = null;
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--attendre {Environment.ProcessId}" + (page.Length > 0 ? $" --page {page}" : "")) { UseShellExecute = true, Verb = "runas" }); return true;
        }
        catch (System.ComponentModel.Win32Exception) { Unique(); return false; }
    }

    async Task Demarrer(bool reduit, string[] a)
    {
        DispatcherUnhandledException += (_, e) => { Log.Write("Interface : " + e.Exception); e.Handled = true; try { Fenetre?.Toast("Une erreur est survenue. Détails dans survolt.log.", true); } catch { } };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { Log.Write("Fatal : " + e.ExceptionObject); try { Moteur.Governor.RestoreAll(); } catch { } };
        try
        {
            var regl = Store.Load<Settings>("reglages.json"); bool generique = regl.Lancement && regl.SceneAnimee && SystemParameters.ClientAreaAnimation && !a.Contains("--page"); // la relance en administrateur au double-clic garde le générique
            new Thread(Prechauffer) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "Préchauffage" }.Start();
            // La fenêtre s'ouvre tout de suite ; le moteur se charge à côté, pendant le générique
            _charge = Task.Run(() => { var t0 = System.Diagnostics.Stopwatch.StartNew(); var m = new Engine(); if (Capture) m.Suspended = true; m.Start(); if (Capture) Log.Write($"Moteur prêt en {t0.ElapsedMilliseconds} ms, {(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds:0} ms après le lancement"); return m; });
            var pret = _charge.ContinueWith(t => Moteur = t.Result, TaskScheduler.FromCurrentSynchronizationContext());
            Fenetre = new MainWindow(); MainWindow = Fenetre;
            if (Capture) { await Captures.Tout(pret, a.Skip(Array.IndexOf(a, "--capture") + 1).ToArray()); return; }
            int i = Array.IndexOf(a, "--page"); var page = i >= 0 && i + 1 < a.Length ? a[i + 1] : "accueil";
            if (reduit) { await Fenetre.Entrer(pret, false, page); Alleger(); }
            else { if (Essai) { Fenetre.ShowActivated = false; Fenetre.ShowInTaskbar = false; } Fenetre.Voiler(); Fenetre.Show(); if (!Essai) Fenetre.Activate(); await Fenetre.Entrer(pret, generique, page); }
            Brancher();
        }
        catch (Exception e) { Log.Write("Démarrage : " + e); MessageBox.Show("Survolt n'a pas pu démarrer.\n\n" + (e.InnerException ?? e).Message + "\n\nLe détail est dans Survolt-donnees\\survolt.log.", "Survolt"); Shutdown(1); }
    }

    /// <summary>Compile tout le code de Survolt pendant le générique : le premier passage sur un écran est aussi fluide que les suivants.</summary>
    static void Prechauffer()
    {
        var t0 = Stopwatch.StartNew(); int n = 0;
        foreach (var a in new[] { typeof(App).Assembly, typeof(Engine).Assembly }) foreach (var t in a.GetTypes().Where(t => !t.ContainsGenericParameters))
            foreach (var m in t.GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly).OfType<System.Reflection.MethodBase>())
                if (!m.IsAbstract && !m.ContainsGenericParameters && (m.Attributes & System.Reflection.MethodAttributes.PinvokeImpl) == 0) try { System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(m.MethodHandle); n++; } catch { }
        _ = DisplayInfo.Hz; if (Capture) Log.Write($"Préchauffage : {n} méthodes en {t0.ElapsedMilliseconds} ms");
    }

    void Brancher()
    {
        try
        {
            var ev = new EventWaitHandle(false, EventResetMode.AutoReset, Nom("Montrer"));
            new Thread(() => { while (ev.WaitOne()) Dispatcher.BeginInvoke(Fenetre.Montrer); }) { IsBackground = true }.Start();
        }
        catch (Exception e) { Log.Write("Signal d'affichage : " + e.Message); }
        _tray = new Tray(); _mini = new Mini(); var appel = Store.PathOf("montrer"); File.Delete(appel);
        Moteur.Ticked += () =>
        {
            if (_closing) return; if (File.Exists(appel)) { File.Delete(appel); Dispatcher.BeginInvoke(Fenetre.Montrer); }
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { Fenetre.Tick(); _tray.Tick(); _mini.Tick(); Veiller(); });
        };
        SessionEnding += (_, _) => Fermer(); Fenetre.Tick();
    }

    DateTime _cache = DateTime.MaxValue; bool _vide;
    void Veiller()
    {
        bool vu = Fenetre.IsVisible && Fenetre.WindowState != WindowState.Minimized; Moteur.Discret = !vu && !_mini!.IsVisible;
        if (vu) { _cache = DateTime.MaxValue; _vide = false; return; }
        if (_cache == DateTime.MaxValue) _cache = DateTime.Now;
        if (DateTime.Now - _cache > TimeSpan.FromMinutes(1) && !_vide) { _vide = true; Fenetre.Vider(); Alleger(); }
        // L'index de recherche pèse près de 200 Mo : inutile de le garder si personne ne cherche
        if (Moteur.Index.Ready && DateTime.Now - _cache > TimeSpan.FromMinutes(30)) { Moteur.Index.Clear(); Alleger(); }
    }

    public void Annoncer(string titre, string texte) => _tray?.Bulle(titre, texte);
    public void BasculerMini() { Moteur.Settings.MiniAffichage = !Moteur.Settings.MiniAffichage; Moteur.SaveSettings(); _mini?.Tick(); }

    /// <summary>En fond, Survolt rend sa propre mémoire : un booster ne doit rien coûter.</summary>
    public static void Alleger() => Task.Delay(1500).ContinueWith(_ => { GC.Collect(2, GCCollectionMode.Aggressive, true, true); Native.EmptyWorkingSet(Native.GetCurrentProcess()); });

    public void Fermer()
    {
        if (_closing) return; _closing = true;
        _tray?.Dispose(); _mini?.Close(); Fenetre.Hide(); Moteur?.Dispose(); Shutdown();
    }
}
