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

    public static List<Incident> Incidents() { var t = DateTime.Today; return
    [
        new(t.AddDays(-4).AddHours(21.4), t.AddDays(-4).AddHours(21.4), 1, Gravite.Attention, "carte", "La carte graphique a décroché", "Son pilote ne répondait plus et Windows l'a relancé : écran noir une seconde, ou jeu fermé.", "Enlève tout overclock de la carte. Si ça continue, réinstalle le pilote avec l'option « Nouvelle installation »."),
        new(t.AddDays(-11).AddHours(18.1), t.AddDays(-11).AddHours(18.6), 12, Gravite.Attention, "disque", "Le disque n° 2 n'a pas répondu 12 fois", "Pendant une erreur de disque, l'explorateur et les jeux peuvent se figer plusieurs secondes. C'est souvent un disque USB mal branché.", "Change de câble ou de port USB. Si c'est un disque interne, copie son contenu ailleurs."),
        new(t.AddDays(-19).AddHours(9.2), t.AddDays(-19).AddHours(9.2), 1, Gravite.Info, "arret", "Le PC s'est coupé net", "Windows n'a rien vu venir : coupure de courant, bouton maintenu ou alimentation fatiguée.", null),
    ]; }

    // ---------------- diagnostic ----------------
    public static CarteCoeurs Carte { get; } = new() { Coeurs = [.. Enumerable.Range(0, 8)], Blocs = [0, 0, 0, 0, 1, 1, 1, 1], Rangs = [7, 6, 5, 4, 3, 2, 1, 0], Fond = [false, false, false, false, true, true, true, true], Vitesse = [1, 1, .99, .99, .97, .97, .96, .96], Quand = DateTime.Today };
    public static List<(StartupItem i, DateTime quand)> Arrivants() => [(new StartupItem { Nom = "Lanceur Boréal", Exe = "", Source = "Registre", Actif = true }, DateTime.Today.AddDays(-2))];
    public static List<(string jeu, string constat, Conclusion c, int n)> Trouvailles() => [("Orbite Rouge", "Réserver des cœurs au jeu : 3,1 % d'images en plus. Gardé.", Conclusion.Mieux, 14), ("Dernier Phare", "Garder le jeu sur un seul bloc du processeur : 4,6 % d'images en plus. Gardé.", Conclusion.Mieux, 11), ("Neon Abysse", "Garder le jeu sur un seul bloc du processeur : 6,2 % d'images en moins. Coupé pour ce jeu.", Conclusion.MoinsBien, 7), ("Orbite Rouge", "Le plan pleine puissance : aucune différence.", Conclusion.Egal, 24)];
    public static List<Domaine> Domaines()
    {
        Domaine D(string id, int note, string phrase, params (string, string)[] faits) { var d = new Domaine { Id = id, Nom = Diagnostic.Liste.First(x => x.id == id).nom, Note = note, Phrase = phrase }; d.Faits.AddRange(faits); foreach (var p in Problemes().Where(p => p.Gravite != Gravite.Bon && Diagnostic.DomaineDe(p.Id) == id)) d.Points.Add(p); return d; }
        return
        [
            D("processeur", 94, "2 réglages peuvent encore l'améliorer", ("Modèle", "Processeur 8 cœurs, 16 fils"), ("Vitesse en ce moment", "4,32 GHz, sans limite"), ("Occupation", "23 %, surtout Google Chrome (6 %)"), ("Boussole", "Le fond va sur les cœurs 5 à 8, les autres restent à toi.")), D("memoire", 100, "Rien à redire", ("Occupée", "13,4 Go sur 32 Go"), ("Promise aux programmes", "71 % de la limite de Windows"), ("Barrettes", "2 à 3200 MHz")),
            D("graphique", 84, "Resizable BAR est coupé", ("Modèle", "Carte graphique 12 Go"), ("Puissance", "62 W sur 200"), ("Liaison", "16 voies sur 16")), D("stockage", 100, "Rien à redire", ("Disque C:", "412 Go libres sur 1 To"), ("SSD NVMe", "usé à 4 %, 41 °C, 38 To écrits")), D("windows", 97, "1 réglage peut encore l'améliorer", ("Version", "Windows 11"), ("Allumé depuis", "9 j 4 h"), ("Usure de la session", "9 sur 100")),
            D("reseau", 100, "Rien à redire", ("Liaison", "Câble, 1 Gb/s"), ("Jusqu'à la box", "0,8 ms, 2 au pire"), ("Jusqu'à Internet", "14 ms, 19 au pire")), D("chaleur", 100, "Rien à redire", ("Carte graphique", "47 °C, elle se retient à 90"), ("SSD", "41 °C"), ("Encrassement", "+1,2 °C en 64 jours, à effort égal")), D("stabilite", 84, "La carte graphique a décroché", ("Depuis la dernière panne", "4 jours"), ("Pannes en 30 jours", "3")),
            D("entretien", 100, "Rien à redire", ("Restes à jeter", "240 Mo"), ("Dernière ronde", "hier à 03:12"), ("Mises à jour de Windows", "rien en attente")), D("ouvertures", 78, "14 programmes se lancent avec Windows", ("Habitudes apprises", "19"), ("Avec Prélude", "3,1 s puis 1,9 s pour ouvrir une appli")), D("jeux", 81, "Ton écran tourne à 60 Hz au lieu de 144", ("Jeux trouvés", "8"), ("Écran principal", "2560 × 1440 à 60 Hz"), ("Sur un disque lent", "Dernier Phare")), D("autonomie", 100, "Rien à redire", ("Pilote automatique", "en marche"), ("Systèmes allumés", $"{Systemes.Fiches.Length - 1} sur {Systemes.Fiches.Length}"), ("Orbite Rouge", "Réserver des cœurs au jeu : 3,1 % d'images en plus. Gardé.")),
        ];
    }
    public static CarnetDiagnostic Carnet()
    {
        Repere R(string id, string nom, string u, double v, bool plus) => new() { Id = id, Nom = nom, Unite = u, Valeur = v, PlusEstMieux = plus, Ecart = .03, Quand = DateTime.Now }; var c = new CarnetDiagnostic { Quand = DateTime.Now, Etapes = EtapesMesurees() };
        foreach (var (a, b) in new[] { (R("processeur", "Calculs par seconde, tous les cœurs ensemble", "milliards", 21.4, true), R("processeur", "", "", 24.9, true)), (R("memoire", "Attente d'une donnée en mémoire", "ns", 84, false), R("memoire", "", "", 83, false)), (R("graphique", "Images d'une petite scène en 1080p", "par seconde", 412, true), R("graphique", "", "", 418, true)), (R("stockage", "Petites lectures au hasard", "par seconde", 9800, true), R("stockage", "", "", 10900, true)), (R("windows", "Retard dans les pires moments", "ms", 3.4, false), R("windows", "", "", 1.6, false)), (R("reseau", "Aller-retour vers Internet", "ms", 14, false), R("reseau", "", "", 14, false)), (R("ouvertures", "Lancer un petit programme", "ms", 41, false), R("ouvertures", "", "", 29, false)) }) { b.Nom = a.Nom; b.Unite = a.Unite; c.Depart[a.Id] = a; c.Dernier[a.Id] = b; } return c;
    }
    public static List<EtapeMesuree> EtapesMesurees()
    {
        EtapeMesuree E(string dom, string titre, string[] gestes, double a, double b, string u, bool plus, Verdict v, bool tard = false, string nom = "") => new() { Quand = DateTime.Now, Domaine = dom, Titre = titre, Gestes = [.. gestes], Avant = new() { Id = dom, Nom = nom, Unite = u, Valeur = a, PlusEstMieux = plus }, Apres = new() { Id = dom, Unite = u, Valeur = b, PlusEstMieux = plus }, Verdict = v, PlusTard = tard };
        return [E("processeur", "Alléger ce qui tourne en fond", ["Edge ne tourne plus en cachette", "Pas d'applis installées sans demander"], 21.4, 24.9, "milliards", true, Verdict.Mieux, false, "Calculs par seconde"), E("ouvertures", "Rendre Windows plus vif", ["Menus instantanés", "Recherche Windows sans le web"], 41, 29, "ms", false, Verdict.Mieux, false, "Lancer un petit programme"), E("stockage", "Soulager le disque", ["Ne plus noter chaque lecture de fichier"], 10400, 10900, "par seconde", true, Verdict.Pareil, true), new() { Quand = DateTime.Now, Domaine = "autonomie", Titre = "Aiguillage à l'épreuve", Preuve = Preuve("aiguillage") }];
    }

    // ---------------- systèmes maison ----------------
    public static readonly Usure Fatigue = new(47, [("Mémoire promise", 21, "88 % de la limite de Windows"), ("Fuites", 13, "640 000 poignées ouvertes"), ("Noyau de Windows", 7, "3,1 Go occupés"), ("Temps allumé", 6, "9 j 4 h")]);
    public static List<Spectre> Fuites() => [new(4120, 0, "Service Bluetooth", false, 412_300, 9200, "exemple", "Service Bluetooth"), new(8812, 0, "Compression d'archives", true, 2.4 * Go, 410 * Mo, null, null)];
    public static List<Etape> Etapes()
    {
        Etape E(string id, string nom, string detail, string res, bool admin = false) => new(id, nom, detail, admin, true, () => { Thread.Sleep(500); return res; });
        return
        [
            E("mue", "Mue", "Relance l'explorateur, la barre des tâches et le menu Démarrer, puis rouvre tes dossiers.", "Bureau neuf en 2,1 s, 3 dossiers rouverts."), E("spectre:1", "Spectres : Service Bluetooth", "Ce service n'a pas refermé 412 300 poignées, 9 200 de plus chaque heure.", "Service Bluetooth est reparti à neuf. 411 900 poignées rendues.", true),
            E("maree", "Marée", "Les applis qui dorment rendent la mémoire qu'elles n'utilisent plus.", "3,4 Go rendus par 27 programmes."), E("fusion", "Fusion", "Réunit les morceaux de mémoire identiques d'une appli à l'autre.", "612 Mo de doublons réunis.", true), E("digue", "Digue", "Repousse la limite à partir de laquelle Windows refuse de la mémoire aux programmes.", "Limite repoussée de 9 Go.", true),
            E("metronome", "Métronome", "Remet au pas les programmes de fond qui réveillent le processeur pour rien.", "64 programmes remis au pas."), E("reseau", "Réseau", "Oublie les anciennes adresses de sites.", "Adresses oubliées."),
        ];
    }
    public static readonly Bilan AvantRenaissance = new() { Engagee = (long)(33.4 * Go), Limite = 38 * Go, Disponible = (long)(6.1 * Go), Poignees = 641_200, Noyau = (long)(3.1 * Go), Lancement = 41, Reponse = 18, Usure = 47, Reveils = 61_000 }, ApresRenaissance = new() { Engagee = (long)(32.1 * Go), Limite = 47 * Go, Disponible = (long)(10.2 * Go), Poignees = 218_400, Noyau = (long)(2.2 * Go), Lancement = 29, Reponse = 5, Usure = 9, Reveils = 44_000 };
    public static string Preuve(string id) => id switch { "aiguillage" => "Un petit jeu à côté d'un gros rendu : 46 images par seconde sans, 69 avec, soit 50 % de plus.", "reserve" => "Dernier Phare : une petite lecture prend 8,9 ms sur son disque, 0,004 ms depuis la mémoire, soit 2 200 fois moins d'attente.", "boussole" => "Deux cœurs voisins se répondent en 70 milliardièmes de seconde, deux cœurs éloignés en 162. Le fond va sur les cœurs 5 à 8, les autres restent à toi.", "metronome" => "24 100 réveils par seconde sans, 15 900 avec : 34 % de moins pour 64 programmes.", "tremplin" => "PC saturé, un programme s'ouvre en 118 ms au lieu de 402 : 3,4 fois plus vite.", "maree" => "3,4 Go rendus par 27 programmes endormis : 6,1 Go disponibles, puis 9,5 Go.", "mirage" => "À chaque instant, l'écran montre la bonne image à 97 %, contre 88 % sans Mirage. En 1080p : 0,31 ms de carte graphique par vraie image, 0,14 ms par image ajoutée.", "echo" => "Fichier annoncé 640 ms après sa création.", _ => "" };
    public static List<(string qui, int fois, double pire, string cause)> Secousses() => [("Service de mise à jour", 3, 184, "processeur saturé"), ("Google Chrome", 2, 71, "lectures disque")];
    public static (string, string) Mesure(string id) => id switch
    {
        "digue" => ("71 %", "promis, limite repoussée de 9 Go"), "maree" => ("41 Go", "rendus depuis le début"), "fusion" => ("3,8 Go", "de doublons réunis"), "spectres" => ("2", "programmes qui fuient"), "aiguillage" => ("Prêt", "agit pendant une partie"), "reserve" => ("8,2 Go", "prêts pour Dernier Phare"), "boussole" => ("2,3 fois", "plus lent d'un bloc à l'autre"), "chercheur" => ("3", "réglages prouvés"), "sonar" => ("14 ms", "d'aller-retour, rien de perdu"), "souffle" => ("+1,2 °C", "en 64 jours, à effort égal"), "douane" => ("1", "nouveau venu ce mois-ci"), "ronde" => ("2,8 Go", "jetés, dernière ronde hier"), "metronome" => ("64", "programmes au pas"),
        "tremplin" => ("126", "ouvertures accélérées"), "prelude" => ("3,1 → 1,9 s", "pour ouvrir 6 applis"), "treve" => ("Prêt", "agit pendant une partie"), "mirage" => ("60 → 144", "images par seconde"), "cadence" => ("144 Hz", "le maximum de ton écran"), "sismographe" => ("2", "secousses par heure"), "echo" => ("18", "fichiers annoncés"), "vigie" => ("412 Go", "libres sur C:"), _ => ("", ""),
    };
}
