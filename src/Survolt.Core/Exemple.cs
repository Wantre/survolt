namespace Survolt.Core;

/// <summary>
/// Données inventées pour les captures du site (« --capture dossier exemple … »). Jamais utilisées en marche normale :
/// elles évitent de publier les programmes, les jeux et les fichiers du PC qui prend les photos.
/// </summary>
public static class Exemple
{
    public static bool Actif { get; set; }
    const long Mo = 1L << 20, Go = 1L << 30;
    const string Pf = @"C:\Program Files\", Win = @"C:\Windows\";

    /// <summary>Écrit la bibliothèque de jeux fictive dans le dossier de données des captures.</summary>
    public static void Preparer(string affiches)
    {
        GameEntry J(int i, string nom, string source, double minutes, double fps, double creux, double gpu, double coeur, int heures) => new()
        {
            Id = "exemple:" + i, Nom = nom, Source = source, Affiche = Path.Combine(affiches, $"affiche{i}.jpg"), Fond = Path.Combine(affiches, $"fond{i}.jpg"), MinutesTotal = minutes, Dernier = DateTime.Now.AddHours(-heures),
            Sessions = [new() { Debut = DateTime.Now.AddHours(-heures), Minutes = 48, Fps = fps, Low1 = creux, GpuPct = gpu, CpuMaxCore = coeur, Boost = true }],
        };
        Store.Save("jeux.json", new List<GameEntry>
        {
            J(1, "Orbite Rouge", "Steam", 2760, 94, 61, 97, 58, 2), J(2, "Dernier Phare", "Steam", 1220, 118, 82, 88, 64, 20), J(3, "Vallée Froide", "Epic", 640, 71, 38, 62, 95, 44), J(4, "Néon 88", "GOG", 415, 160, 121, 74, 70, 70),
            J(5, "Sable", "Steam", 300, 103, 76, 92, 61, 96), J(6, "Haute Mer", "Xbox", 190, 87, 59, 96, 52, 130), J(7, "Canopée", "Steam", 85, 66, 41, 98, 49, 200), J(8, "Monolithe", "Epic", 40, 144, 110, 69, 72, 300),
        });
    }

    static int _n;
    public static void Capteurs(Sample s)
    {
        double o = Math.Sin(_n++ * .7); s.Cpu = 23 + 4 * o; s.CpuMaxCore = 41 + 5 * o; s.CpuMhz = 4320 + 60 * o; s.DiskPct = 6 + 3 * o; s.DiskBytes = (18 + 7 * o) * Mo; s.RamTotal = 32 * Go; s.RamUsed = (long)(13.4 * Go); s.RamFree = s.RamTotal - s.RamUsed;
        s.Gpu = new() { Load = 31 + 5 * o, Temp = 47, Clock = 1980, MaxClock = 2600, Watts = 62, WattsMax = 200, MemUsed = 3 * Go, MemTotal = 12 * Go };
    }

    public static AutoPlan Plan() => new() { Activity = Activity.Navigation, Why = "Tu navigues. Rien ne gêne ton navigateur." };
    // Mêmes phrases que le vrai pilote
    public static IEnumerable<AutoEvent> Evenements()
    {
        var t = DateTime.Now; yield return new(t.AddMinutes(-3), "Freiné, il prenait trop de processeur : Compression d'archives", ""); yield return new(t.AddMinutes(-26), "Retour au plan « Équilibré »", "");
        yield return new(t.AddMinutes(-26), "Orbite Rouge fermé, 94 FPS en moyenne", ""); yield return new(t.AddMinutes(-74), "Pleine puissance activée", "");
    }

    public static List<HealthIssue> Problemes() =>
    [
        new() { Id = "hz:1", Gravite = Gravite.Attention, Titre = "Ton écran tourne à 60 Hz au lieu de 144", Explication = "Tu ne vois pas les images que ta carte calcule. C'est le réglage gratuit qui change le plus la fluidité.", Solution = "Choisis la fréquence la plus haute dans les paramètres d'affichage avancés.", Bouton = "Ouvrir les paramètres", Action = "ms-settings:display-advanced" },
        new() { Id = "rebar", Gravite = Gravite.Attention, Titre = "Resizable BAR est coupé", Explication = "Beaucoup de jeux récents y gagnent quelques pour cent, parfois 10.", Solution = "Dans le BIOS : active « Above 4G Decoding » puis « Re-Size BAR »." },
        new() { Id = "demarrage", Gravite = Gravite.Attention, Titre = "14 programmes se lancent avec Windows", Explication = "Ils occupent 2,3 Go de mémoire en ce moment.", Solution = "Garde seulement ce que tu utilises tous les jours.", Bouton = "Faire le tri", Action = "page:applications" },
        new() { Id = "espace", Gravite = Gravite.Bon, Titre = "Assez de place sur le disque système", Explication = "412 Go libres." }, new() { Id = "disques", Gravite = Gravite.Bon, Titre = "Disques en bonne santé", Explication = "Aucune erreur en 14 jours." },
        new() { Id = "plantages", Gravite = Gravite.Bon, Titre = "Aucun plantage répété", Explication = "Rien d'anormal en 14 jours." }, new() { Id = "pilotes", Gravite = Gravite.Bon, Titre = "Tous les pilotes répondent", Explication = "Aucun périphérique en erreur." },
    ];
    public static readonly string[] Materiel = ["Processeur 8 cœurs", "Carte graphique 12 Go", "32 Go", "144 Hz"];

    public static List<AppGroup> Programmes()
    {
        AppGroup A(string nom, string exe, string chemin, int nb, double ram, double cpu, double gpu, Lane l = Lane.Normal, AppRule r = AppRule.Auto, bool vital = false) => new() { Nom = nom, Exe = exe, Path = chemin, Count = nb, Ram = (long)(ram * Mo), Cpu = cpu, Gpu = gpu, Lane = l, Rule = r, Vital = vital };
        return
        [
            A("Google Chrome", "chrome", Pf + @"Google\Chrome\Application\chrome.exe", 22, 2140, 6.2, 9), A("Compression d'archives", "archive", "", 1, 640, 4.8, 0, Lane.Freine), A("Lecteur multimédia VLC", "vlc", Pf + @"VideoLAN\VLC\vlc.exe", 1, 210, 2.1, 6),
            A("Steam", "steam", @"C:\Program Files (x86)\Steam\steam.exe", 7, 780, .9, 1, Lane.Calme, AppRule.ToujoursCalmer), A("Affichage de Windows", "dwm", Win + @"System32\dwm.exe", 1, 190, .8, 7, vital: true), A("Explorateur Windows", "explorer", Win + "explorer.exe", 1, 260, .4, 0, vital: true),
            A("Microsoft Edge", "msedge", @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", 9, 520, .2, 0), A("Bloc-notes", "notepad", Win + @"System32\notepad.exe", 1, 48, 0, 0),
        ];
    }

    public static List<StartupItem> Demarrage()
    {
        StartupItem S(string nom, string exe, bool on, double ram, string? conseil = null) => new() { Nom = nom, Exe = exe, Actif = on, Ram = (long)(ram * Mo), Conseil = conseil, Source = "Registre" };
        return [S("Steam", @"C:\Program Files (x86)\Steam\steam.exe", true, 780, "Se lance très bien à la demande, quand tu veux jouer."), S("Google Chrome", Pf + @"Google\Chrome\Application\chrome.exe", true, 0), S("Lecteur multimédia VLC", Pf + @"VideoLAN\VLC\vlc.exe", true, 210), S("Explorateur Windows", Win + "explorer.exe", true, 260),
            S("Microsoft Edge", @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", false, 0), S("Bloc-notes", Win + @"System32\notepad.exe", false, 0), S("Gestionnaire des tâches", Win + @"System32\Taskmgr.exe", false, 0)];
    }

    public static List<Browser> Navigateurs() =>
    [
        new() { Nom = "Chrome", Exe = "exemple-chrome", Policy = @"HKLM\SOFTWARE\Policies\Exemple\Chrome", Installe = true, Ouvert = true, Processus = 22, Extensions = 31, Ram = 2140 * Mo, Cache = 1240 * Mo },
        new() { Nom = "Edge", Exe = "exemple-edge", Policy = @"HKLM\SOFTWARE\Policies\Exemple\Edge", Installe = true, Extensions = 4, Cache = 310 * Mo, ResteEnFond = true },
    ];

    public static List<Tweak> Proposes() => Catalogue.Tous.Where(t => t.Niveau == Niveau.Recommande).Take(12).ToList();
    static readonly Dictionary<string, double> Tailles = new() { ["temp"] = 3.1, ["wintemp"] = .4, ["wu"] = 2.2, ["corbeille"] = 4.6 };
    public static long Taille(string id) => (long)(Tailles.GetValueOrDefault(id, .18 + id.Length * .035) * Go);
}
