using System.Runtime.InteropServices;

namespace Survolt.Core;

public enum Niveau { Recommande, Maximum, AuChoix }
public enum Apres { Rien, Explorateur, Session, Redemarrage }
public enum TweakState { Actif, Inactif, Indisponible }

public abstract class Tweak
{
    public required string Id { get; init; }
    public required string Titre { get; init; }
    /// <summary>Ce que l'utilisateur va ressentir.</summary>
    public required string Effet { get; init; }
    /// <summary>Contrepartie honnête, s'il y en a une.</summary>
    public string? Contrepartie { get; init; }
    public required string Categorie { get; init; }
    /// <summary>1 = léger, 2 = sensible, 3 = fort.</summary>
    public int Impact { get; init; } = 1;
    public Niveau Niveau { get; init; } = Niveau.Recommande;
    public Apres Apres { get; init; } = Apres.Rien;
    public bool Admin { get; init; }
    public Func<bool>? Disponible { get; init; }
    public Action? Rafraichir { get; init; }

    protected abstract bool IsOn();
    protected abstract void On(Journal j);
    protected abstract void OffDefault(Journal j);

    public TweakState Etat()
    {
        try { return Disponible?.Invoke() == false ? TweakState.Indisponible : IsOn() ? TweakState.Actif : TweakState.Inactif; }
        catch (Exception e) { Log.Write($"{Id} : {e.Message}"); return TweakState.Indisponible; }
    }

    public void Appliquer(Journal j)
    {
        if (Admin && !Native.IsAdmin) throw new UnauthorizedAccessException("Ce réglage demande les droits administrateur.");
        On(j); Rafraichir?.Invoke();
        Log.Write($"Activé : {Titre}");
    }

    public void Annuler(Journal j)
    {
        if (Admin && !Native.IsAdmin) throw new UnauthorizedAccessException("Ce réglage demande les droits administrateur.");
        // Posé par Survolt : on rend la valeur d'origine. Sinon : on remet la valeur Windows normale.
        if (j.Owns(Id)) j.UndoOwner(Id); else OffDefault(j);
        Rafraichir?.Invoke();
        Log.Write($"Désactivé : {Titre}");
    }
}

public sealed record RegVal(string Path, string Name, RegData On, RegData? Default, bool AbsentIsOn = false);

public sealed class RegTweak : Tweak
{
    public required RegVal[] Valeurs { get; init; }
    protected override bool IsOn() => Valeurs.All(v => Reg.Read(v.Path, v.Name) is { } r ? r.Text.Equals(v.On.Text, StringComparison.OrdinalIgnoreCase) : v.AbsentIsOn);
    protected override void On(Journal j) { foreach (var v in Valeurs) j.WriteReg(Id, v.Path, v.Name, v.On); }
    protected override void OffDefault(Journal j) { foreach (var v in Valeurs) j.WriteReg(Id + ".off", v.Path, v.Name, v.Default); }
}

/// <summary>Service Windows mis en pause durable. Le type de démarrage d'origine est conservé.</summary>
public sealed class ServiceTweak : Tweak
{
    public required string Service { get; init; }
    public uint DefautStart { get; init; } = 2;
    string Key => @"HKLM\SYSTEM\CurrentControlSet\Services\" + Service;
    protected override bool IsOn() => Reg.Text(Key, "Start") == "4";
    protected override void On(Journal j)
    {
        j.WriteReg(Id, Key, "Start", RegData.Dword(4));
        Shell.Run("sc.exe", $"stop {Service}");
    }
    protected override void OffDefault(Journal j) => j.WriteReg(Id + ".off", Key, "Start", RegData.Dword(DefautStart));
}

public sealed class ActionTweak : Tweak
{
    public required Func<bool> Lire { get; init; }
    public required Action<Journal> Poser { get; init; }
    public required Action<Journal> Retirer { get; init; }
    protected override bool IsOn() => Lire();
    protected override void On(Journal j) => Poser(j);
    protected override void OffDefault(Journal j) => Retirer(j);
}

public static unsafe class Catalogue
{
    const string Desk = @"HKCU\Control Panel\Desktop";
    const string Adv = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    const string Cdm = @"HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    const string Mm = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
    const string Fs = @"HKLM\SYSTEM\CurrentControlSet\Control\FileSystem";
    const string DxPath = @"HKCU\Software\Microsoft\DirectX\UserGpuPreferences";
    const string DxName = "DirectXUserGlobalSettings";

    static RegData D(uint v) => RegData.Dword(v);
    static RegData S(string v) => RegData.Sz(v);

    /// <summary>Change une clé dans une chaîne « a=1;b=0; » sans toucher aux autres.</summary>
    public static string MergeFlags(string? current, string key, string value)
    {
        var parts = (current ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Where(p => !p.StartsWith(key + "=", StringComparison.OrdinalIgnoreCase)).ToList();
        parts.Add($"{key}={value}");
        return string.Join(";", parts) + ";";
    }

    static void Broadcast(string what) => Native.SendMessageTimeoutW(0xffff, 0x1A, 0, what, 2, 200, out _);
    static void Spi(uint action, uint ui, void* pv = null) => Native.SystemParametersInfoW(action, ui, pv, 3);
    static void MouseSpi()
    {
        int* v = stackalloc int[3];
        int G(string n, int d) => int.TryParse(Reg.Text(@"HKCU\Control Panel\Mouse", n), out var x) ? x : d;
        v[0] = G("MouseThreshold1", 6); v[1] = G("MouseThreshold2", 10); v[2] = G("MouseSpeed", 1);
        Spi(4, 0, v);
    }

    public static readonly string[] Categories = ["Jeux", "Réactivité", "Applis de fond", "Disque", "Affichage et énergie"];

    public static IReadOnlyList<Tweak> Tous { get; } = Construire();

    static List<Tweak> Construire() =>
    [
        // ---------------- Jeux ----------------
        new RegTweak
        {
            Id = "jeu.mode", Categorie = "Jeux", Titre = "Mode Jeu de Windows", Impact = 1,
            Effet = "Windows Update et les notifications se taisent pendant que tu joues.",
            Valeurs = [new(@"HKCU\Software\Microsoft\GameBar", "AutoGameModeEnabled", D(1), D(0), true), new(@"HKCU\Software\Microsoft\GameBar", "AllowAutoGameMode", D(1), D(0), true)],
        },
        new RegTweak
        {
            Id = "jeu.capture", Categorie = "Jeux", Titre = "Couper l'enregistrement permanent Xbox", Impact = 2,
            Effet = "La carte graphique n'encode plus de vidéo en continu pendant tes parties.",
            Contrepartie = "Le raccourci « enregistrer les 30 dernières secondes » de la Xbox Game Bar ne marche plus.",
            Valeurs = [new(@"HKCU\System\GameConfigStore", "GameDVR_Enabled", D(0), D(1)), new(@"HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", D(0), D(1))],
        },
        new RegTweak
        {
            Id = "jeu.hags", Categorie = "Jeux", Titre = "Planification par la carte graphique", Impact = 2, Admin = true, Apres = Apres.Redemarrage,
            Effet = "La carte gère sa propre file d'attente. Obligatoire pour la génération d'images DLSS.",
            Valeurs = [new(@"HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", D(2), D(1))],
        },
        new ActionTweak
        {
            Id = "jeu.fenetre", Categorie = "Jeux", Titre = "Optimiser les jeux en fenêtre", Impact = 2,
            Effet = "Les jeux fenêtrés ou sans bordure ont la même latence qu'en plein écran, et G-Sync y fonctionne.",
            Lire = () => (Reg.Text(DxPath, DxName) ?? "").Contains("SwapEffectUpgradeEnable=1", StringComparison.OrdinalIgnoreCase),
            Poser = j => j.WriteReg("jeu.fenetre", DxPath, DxName, S(MergeFlags(Reg.Text(DxPath, DxName), "SwapEffectUpgradeEnable", "1"))),
            Retirer = j => j.WriteReg("jeu.fenetre.off", DxPath, DxName, S(MergeFlags(Reg.Text(DxPath, DxName), "SwapEffectUpgradeEnable", "0"))),
        },
        new RegTweak
        {
            Id = "jeu.multimedia", Categorie = "Jeux", Titre = "Priorité multimédia aux jeux", Impact = 1, Admin = true, Apres = Apres.Redemarrage,
            Effet = "Le son et l'image des jeux passent avant les autres tâches quand le processeur est chargé.",
            Valeurs =
            [
                new(Mm + @"\Tasks\Games", "GPU Priority", D(8), D(8)), new(Mm + @"\Tasks\Games", "Priority", D(6), D(2)),
                new(Mm + @"\Tasks\Games", "Scheduling Category", S("High"), S("Medium")), new(Mm + @"\Tasks\Games", "SFIO Priority", S("High"), S("Normal")),
            ],
        },
        new RegTweak
        {
            Id = "jeu.reseau", Categorie = "Jeux", Titre = "Réseau sans bride pendant le jeu", Impact = 1, Admin = true, Apres = Apres.Redemarrage,
            Effet = "Windows ne limite plus le débit réseau quand un son ou une vidéo est en cours.",
            Valeurs = [new(Mm, "NetworkThrottlingIndex", D(0xFFFFFFFF), D(10))],
        },
        new RegTweak
        {
            Id = "jeu.touches", Categorie = "Jeux", Titre = "Couper le pop-up des touches rémanentes", Impact = 1, Apres = Apres.Session,
            Effet = "Appuyer cinq fois sur Maj ne te sort plus du jeu.",
            Valeurs =
            [
                new(@"HKCU\Control Panel\Accessibility\StickyKeys", "Flags", S("506"), S("510")),
                new(@"HKCU\Control Panel\Accessibility\ToggleKeys", "Flags", S("58"), S("62")),
                new(@"HKCU\Control Panel\Accessibility\Keyboard Response", "Flags", S("122"), S("126")),
            ],
        },
        new RegTweak
        {
            Id = "jeu.souris", Categorie = "Jeux", Titre = "Souris sans accélération", Impact = 1, Niveau = Niveau.AuChoix,
            Effet = "Le même geste donne toujours la même distance à l'écran. Utile pour viser.",
            Contrepartie = "La souris paraît différente les premiers jours.",
            Rafraichir = MouseSpi,
            Valeurs = [new(@"HKCU\Control Panel\Mouse", "MouseSpeed", S("0"), S("1")), new(@"HKCU\Control Panel\Mouse", "MouseThreshold1", S("0"), S("6")), new(@"HKCU\Control Panel\Mouse", "MouseThreshold2", S("0"), S("10"))],
        },
        new ActionTweak
        {
            Id = "jeu.shaders", Categorie = "Jeux", Titre = "Grand cache de shaders NVIDIA (10 Go)", Impact = 2,
            Effet = "Les effets graphiques déjà calculés sont gardés : moins de saccades quand tu reviens dans un jeu.",
            Contrepartie = "Peut occuper jusqu'à 10 Go sur le disque.",
            Disponible = () => NvidiaDriver.Available,
            Lire = () => NvidiaDriver.Get("", NvidiaDriver.ShaderCacheSize) is >= 0x2800,
            Poser = j => NvidiaChange.Set(j, "jeu.shaders", "", "", NvidiaDriver.ShaderCacheSize, 0x2800),
            Retirer = j => NvidiaChange.Set(j, "jeu.shaders.off", "", "", NvidiaDriver.ShaderCacheSize, null),
        },

        // ---------------- Réactivité ----------------
        new RegTweak
        {
            Id = "sys.menus", Categorie = "Réactivité", Titre = "Menus instantanés", Impact = 1, Apres = Apres.Session,
            Effet = "Les sous-menus s'ouvrent tout de suite au lieu d'attendre 0,4 seconde.",
            Rafraichir = () => { if (uint.TryParse(Reg.Text(Desk, "MenuShowDelay"), out var d)) Spi(0x6B, d); },
            Valeurs = [new(Desk, "MenuShowDelay", S("0"), S("400"))],
        },
        new RegTweak
        {
            Id = "sys.recherche", Categorie = "Réactivité", Titre = "Recherche Windows sans le web", Impact = 2, Admin = true, Apres = Apres.Explorateur,
            Effet = "Le menu Démarrer cherche seulement sur ton PC : les résultats arrivent bien plus vite.",
            Contrepartie = "Plus de résultats Bing dans le menu Démarrer.",
            Valeurs = [new(@"HKCU\Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", D(1), null)],
        },
        new RegTweak
        {
            Id = "sys.dossiers", Categorie = "Réactivité", Titre = "Ouverture rapide des gros dossiers", Impact = 2, Apres = Apres.Explorateur,
            Effet = "L'explorateur n'analyse plus chaque fichier avant d'afficher un dossier comme Téléchargements.",
            Contrepartie = "Les dossiers de photos et musique s'affichent comme les autres.",
            Valeurs = [new(@"HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell", "FolderType", S("NotSpecified"), null)],
        },
        new RegTweak
        {
            Id = "sys.lancement", Categorie = "Réactivité", Titre = "Démarrage des applis sans attente", Impact = 1,
            Effet = "Tes programmes de démarrage n'attendent plus que Windows soit au repos.",
            Valeurs = [new(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", D(0), null), new(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "WaitForIdleState", D(0), null)],
        },
        new RegTweak
        {
            Id = "sys.cepc", Categorie = "Réactivité", Titre = "Explorateur ouvert sur Ce PC", Impact = 1, Niveau = Niveau.AuChoix,
            Effet = "L'explorateur s'ouvre sans charger les fichiers récents ni OneDrive.",
            Valeurs = [new(Adv, "LaunchTo", D(1), D(2))],
        },
        new RegTweak
        {
            Id = "sys.animations", Categorie = "Réactivité", Titre = "Fenêtres sans animation", Impact = 1, Niveau = Niveau.Maximum, Apres = Apres.Session,
            Effet = "Réduire, agrandir et changer de fenêtre devient immédiat.",
            Contrepartie = "Windows est moins joli.",
            Valeurs = [new(Desk + @"\WindowMetrics", "MinAnimate", S("0"), S("1")), new(Adv, "TaskbarAnimations", D(0), D(1))],
        },
        new RegTweak
        {
            Id = "sys.transparence", Categorie = "Réactivité", Titre = "Fenêtres sans transparence", Impact = 1, Niveau = Niveau.Maximum,
            Effet = "Un peu de travail en moins pour la carte graphique à chaque image du bureau.",
            Contrepartie = "La barre des tâches et les menus deviennent opaques.",
            Rafraichir = () => Broadcast("ImmersiveColorSet"),
            Valeurs = [new(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", D(0), D(1))],
        },

        // ---------------- Applis de fond ----------------
        new RegTweak
        {
            Id = "fond.edge", Categorie = "Applis de fond", Titre = "Edge ne tourne plus en cachette", Impact = 2, Admin = true,
            Effet = "Edge ne se précharge plus au démarrage et se ferme vraiment quand tu le fermes.",
            Contrepartie = "Edge affiche « Géré par votre organisation » dans ses réglages.",
            Valeurs = [new(@"HKLM\SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", D(0), null), new(@"HKLM\SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", D(0), null)],
        },
        new RegTweak
        {
            Id = "fond.pubs", Categorie = "Applis de fond", Titre = "Pas d'applis installées sans demander", Impact = 1,
            Effet = "Windows n'installe plus de jeux et d'applis sponsorisés, et n'affiche plus de suggestions.",
            Valeurs =
            [
                new(Cdm, "SilentInstalledAppsEnabled", D(0), D(1)), new(Cdm, "SystemPaneSuggestionsEnabled", D(0), D(1)),
                new(Cdm, "SoftLandingEnabled", D(0), D(1)), new(Cdm, "SubscribedContent-338388Enabled", D(0), D(1)), new(Cdm, "SubscribedContent-338389Enabled", D(0), D(1)),
            ],
        },
        new RegTweak
        {
            Id = "fond.partage", Categorie = "Applis de fond", Titre = "Ne plus partager ses mises à jour", Impact = 1, Admin = true,
            Effet = "Ta connexion ne sert plus à envoyer les mises à jour Windows à d'autres PC.",
            Valeurs = [new(@"HKLM\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", D(0), null)],
        },
        new RegTweak
        {
            Id = "fond.widgets", Categorie = "Applis de fond", Titre = "Couper les widgets", Impact = 1, Admin = true, Niveau = Niveau.Maximum, Apres = Apres.Explorateur,
            Effet = "Le panneau météo et actualités ne garde plus de pages web ouvertes en mémoire.",
            Contrepartie = "Le bouton Widgets disparaît de la barre des tâches.",
            Valeurs = [new(@"HKLM\SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", D(0), null)],
        },
        new ServiceTweak
        {
            Id = "fond.suivi", Categorie = "Applis de fond", Titre = "Arrêter le service de télémétrie", Impact = 1, Admin = true, Niveau = Niveau.Maximum, Service = "DiagTrack",
            Effet = "Windows n'enregistre plus en continu des statistiques d'utilisation à envoyer.",
        },
        new ServiceTweak
        {
            Id = "fond.cartes", Categorie = "Applis de fond", Titre = "Arrêter le service des cartes hors ligne", Impact = 1, Admin = true, Niveau = Niveau.Maximum, Service = "MapsBroker",
            Effet = "Un service inutile de moins, sauf si tu télécharges des cartes dans l'appli Cartes.",
        },

        // ---------------- Disque ----------------
        new RegTweak
        {
            Id = "disque.acces", Categorie = "Disque", Titre = "Ne plus noter chaque lecture de fichier", Impact = 1, Admin = true, Apres = Apres.Redemarrage,
            Effet = "Lire un fichier ne provoque plus une écriture sur le disque.",
            Valeurs = [new(Fs, "NtfsDisableLastAccessUpdate", D(0x80000001), D(0x80000002))],
        },
        new RegTweak
        {
            Id = "disque.trim", Categorie = "Disque", Titre = "Entretien du SSD (TRIM)", Impact = 2, Admin = true,
            Effet = "Le SSD sait quelles zones sont libres et garde sa vitesse d'écriture.",
            Valeurs = [new(Fs, "DisableDeleteNotification", D(0), D(1), true)],
        },
        new RegTweak
        {
            Id = "disque.8p3", Categorie = "Disque", Titre = "Plus de noms de fichiers en double", Impact = 1, Admin = true, Niveau = Niveau.Maximum, Apres = Apres.Redemarrage,
            Effet = "Windows ne crée plus de second nom court (format DOS) : les dossiers à milliers de fichiers vont plus vite.",
            Contrepartie = "De très vieux programmes (avant 2000) peuvent en avoir besoin.",
            Valeurs = [new(Fs, "NtfsDisable8dot3NameCreation", D(1), D(2))],
        },

        // ---------------- Affichage et énergie ----------------
        new ActionTweak
        {
            Id = "energie.plan", Categorie = "Affichage et énergie", Titre = "Plan Survolt en permanence", Impact = 2, Niveau = Niveau.AuChoix,
            Effet = "Processeur, PCIe et USB toujours éveillés. En mode Auto, Survolt l'active seulement quand il sert.",
            Contrepartie = "Le PC consomme et chauffe un peu plus au repos.",
            Lire = () => Power.Active() == Power.Survolt,
            Poser = j =>
            {
                var old = Power.Active(); var g = Power.EnsurePerformancePlan();
                j.Record(new Change { Owner = "energie.plan", Kind = "power", Target = "plan", Old = old.ToString(), New = g.ToString() });
                Power.SetActive(g);
            },
            Retirer = _ => Power.SetActive(Power.Balanced),
        },
        new RegTweak
        {
            Id = "aff.mpo", Categorie = "Affichage et énergie", Titre = "Corriger les scintillements (MPO)", Impact = 2, Admin = true, Niveau = Niveau.AuChoix, Apres = Apres.Redemarrage,
            Effet = "À essayer si l'écran clignote ou se fige avec une vidéo ou Discord, surtout avec deux écrans.",
            Contrepartie = "Si tu n'as pas ce problème, laisse-le éteint : les jeux en fenêtre y perdent un peu de latence.",
            Valeurs = [new(@"HKLM\SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", D(5), null)],
        },
        new RegTweak
        {
            Id = "sys.demarragepropre", Categorie = "Affichage et énergie", Titre = "Arrêt complet du PC", Impact = 1, Admin = true, Niveau = Niveau.AuChoix,
            Effet = "Éteindre remet vraiment Windows à zéro. Corrige beaucoup de bugs qui survivent à un redémarrage.",
            Contrepartie = "Le démarrage prend quelques secondes de plus.",
            Valeurs = [new(@"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", D(0), D(1))],
        },
    ];

    public static void RegisterHandlers(Journal j)
    {
        j.Register("power", _ => Power.Active().ToString(), c => { if (Guid.TryParse(c.Old, out var g)) Power.SetActive(g); });
        NvidiaChange.Register(j);
        Dns.Register(j);
    }

    /// <summary>Redémarre l'explorateur pour prendre en compte un réglage, sans toucher aux applis ouvertes.</summary>
    public static void RestartExplorer()
    {
        int session = System.Diagnostics.Process.GetCurrentProcess().SessionId;
        foreach (var p in System.Diagnostics.Process.GetProcessesByName("explorer").Where(p => p.SessionId == session)) { try { p.Kill(); } catch { } }
        // Windows relance l'explorateur tout seul ; on ne le fait nous-mêmes que s'il tarde
        Thread.Sleep(1500);
        if (System.Diagnostics.Process.GetProcessesByName("explorer").Length == 0) System.Diagnostics.Process.Start("explorer.exe");
    }
}

/// <summary>Réglages NVIDIA passés par le journal, donc annulables.</summary>
public static class NvidiaChange
{
    static string? Txt(uint? v) => v?.ToString();
    public static void Set(Journal j, string owner, string exe, string title, uint id, uint? value)
    {
        var old = NvidiaDriver.GetOwn(exe, id);
        if (old == value) return;
        var c = new Change { Owner = owner, Kind = "nvidia", Target = exe, Name = id.ToString(), OldKind = title, Old = Txt(old), New = Txt(value) };
        NvidiaDriver.Set(exe, title, id, value);
        j.Record(c);
    }
    internal static void Register(Journal j) => j.Register("nvidia",
        c => Txt(NvidiaDriver.GetOwn(c.Target, uint.Parse(c.Name))),
        c => NvidiaDriver.Set(c.Target, c.OldKind ?? "", uint.Parse(c.Name), c.Old == null ? null : uint.Parse(c.Old)));
}
