using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Text.RegularExpressions;

namespace Survolt.Core;

public enum Gravite { Bon, Info, Attention, Grave }

public sealed class HealthIssue
{
    public required string Id, Titre, Explication;
    public Gravite Gravite;
    public string? Solution, Bouton;
    /// <summary>Page de l'appli (« page:… »), réglage Windows (« ms-settings:… ») ou réglage Survolt (« tweak:… »).</summary>
    public string? Action;
}

public static class Health
{
    static HealthIssue Ok(string id, string t, string e) => new() { Id = id, Titre = t, Explication = e, Gravite = Gravite.Bon };

    public static List<HealthIssue> Scan(ProcessTable procs, IProgress<string>? p = null)
    {
        if (Exemple.Actif) return Exemple.Problemes();
        var l = new List<HealthIssue>();
        void Try(string step, Action a) { p?.Report(step); try { a(); } catch (Exception e) { Log.Write($"Diagnostic « {step} » : {e.Message}"); } }

        Try("Usure de la session", () => Session(l, procs));
        Try("Espace disque", () => Space(l));
        Try("État des disques", () => Disks(l));
        Try("Plantages récents", () => Crashes(l));
        Try("Écrans", () => Screens(l));
        Try("Carte graphique", () => Gpu(l));
        Try("Pilotes", () => Drivers(l));
        Try("Programmes en conflit", () => Conflicts(l, procs));
        Try("Démarrage", () => Boot(l, procs));
        Try("Protection du noyau", () => Kernel(l));
        return l.OrderByDescending(i => i.Gravite).ToList();
    }

    /// <summary>Ce qui s'abîme quand un PC reste allumé longtemps, et que Renaissance remet à neuf.</summary>
    static void Session(List<HealthIssue> l, ProcessTable procs)
    {
        int perdus = Dictionnaire.PerdusBureau(); if (perdus > 0) l.Add(new() { Id = "dictionnaire", Gravite = Gravite.Attention, Titre = "L'explorateur ne sait plus lire certaines informations", Explication = "Le dictionnaire que Windows partage entre tous les programmes est abîmé en mémoire. L'espace libre des disques disparaît de « Ce PC », et les fichiers récents ne remontent plus en haut des téléchargements. Tes fichiers vont bien.", Solution = "Renaissance refait le dictionnaire sans redémarrer.", Bouton = "Ouvrir Renaissance", Action = "page:renaissance" });
        else l.Add(Ok("dictionnaire", "Dictionnaire de l'explorateur intact", "Espace libre, dates et tailles se lisent bien."));
        var m = Memoire.Lire(); if (m.PartEngagee > 88) l.Add(new() { Id = "limite", Gravite = m.PartEngagee > 95 ? Gravite.Grave : Gravite.Attention, Titre = "Windows va bientôt refuser de la mémoire", Explication = $"Les programmes en ont réservé {Fmt.Bytes(m.Engagee)} sur {Fmt.Bytes(m.Limite)} possibles, même si la mémoire elle-même n'est pas pleine. Au bout, les applis se ferment toutes seules.", Solution = "Digue repousse cette limite à chaud.", Bouton = "Ouvrir Renaissance", Action = "page:renaissance" });
        else l.Add(Ok("limite", "Marge de mémoire suffisante", $"{Fmt.Bytes(m.Marge)} avant la limite de Windows."));
        foreach (var p in procs.Current.Values.Where(p => p.Pid > 4 && p.Poignees > 50_000).OrderByDescending(p => p.Poignees).Take(3)) { var s = Spectres.Services().GetValueOrDefault(p.Pid); var nom = s.Item2 ?? AppList.NiceName(p.Name, ""); l.Add(new() { Id = "fuite:" + p.Name, Gravite = Gravite.Attention, Titre = $"{nom} ne referme rien derrière lui", Explication = $"Il garde {p.Poignees:N0} poignées ouvertes, là où un programme normal en a moins de 5 000. Windows doit toutes les garder en mémoire.", Solution = "Le relancer suffit à tout rendre. S'il recommence chaque jour, cherche une mise à jour.", Bouton = "Ouvrir Systèmes", Action = "page:systemes:memoire" }); }
    }

    static void Space(List<HealthIssue> l)
    {
        foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed && d.TotalSize > 20L << 30))
        {
            double pct = 100.0 * d.AvailableFreeSpace / d.TotalSize; bool sys = Environment.SystemDirectory.StartsWith(d.Name, StringComparison.OrdinalIgnoreCase);
            if (pct < 12)
                l.Add(new()
                {
                    Id = "espace:" + d.Name, Gravite = pct < 5 ? Gravite.Grave : Gravite.Attention, Titre = $"Le disque {d.Name[..2]} est presque plein",
                    Explication = $"Il reste {Fmt.Bytes(d.AvailableFreeSpace)} sur {Fmt.Bytes(d.TotalSize)} ({Fmt.N(pct, "0")} %). " + (sys ? "Un SSD aussi rempli écrit nettement moins vite, et Windows manque de place pour travailler." : "Vise au moins 15 % de libre."),
                    Solution = "Fais le ménage, puis regarde les plus gros fichiers.", Bouton = "Libérer de la place", Action = "page:fichiers",
                });
            else if (sys) l.Add(Ok("espace", "Assez de place sur le disque système", $"{Fmt.Bytes(d.AvailableFreeSpace)} libres."));
        }
    }

    static void Disks(List<HealthIssue> l)
    {
        bool bad = false;
        foreach (var d in Shell.Ps("Get-PhysicalDisk | Select-Object FriendlyName,DeviceId,@{n='Media';e={[string]$_.MediaType}},@{n='Bus';e={[string]$_.BusType}},@{n='Health';e={[string]$_.HealthStatus}}"))
            if (d.Str("Health") is { Length: > 0 } h && !h.Equals("Healthy", StringComparison.OrdinalIgnoreCase))
            {
                bad = true;
                l.Add(new() { Id = "disque:" + d.Str("DeviceId"), Gravite = Gravite.Grave, Titre = $"Le disque {d.Str("FriendlyName")} signale un problème", Explication = $"Windows le note « {h} ». Il peut lâcher sans prévenir.", Solution = "Copie tes fichiers importants ailleurs dès maintenant." });
            }
        // 7 = secteur illisible, 51/153 = nouvelle tentative, 154 = erreur matérielle
        var errs = Events("System", "Provider[@Name='disk'] and (EventID=7 or EventID=51 or EventID=153 or EventID=154)", 14);
        if (errs.Count > 0)
        {
            var nums = errs.Select(e => Regex.Match(e.msg, @"(?:disque|disk|Harddisk)\s*(\d+)", RegexOptions.IgnoreCase).Groups[1].Value).Where(s => s.Length > 0).Distinct().ToList();
            l.Add(new()
            {
                Id = "disque:erreurs", Gravite = errs.Count > 5 ? Gravite.Attention : Gravite.Info, Titre = $"{Fmt.Plural(errs.Count, "erreur de disque", "erreurs de disque")} en 14 jours",
                Explication = $"Sur le disque n° {string.Join(", ", nums)}, la dernière le {errs.Max(e => e.when):d MMMM à HH:mm}. Souvent un disque ou une clé USB mal branché ou fatigué. Pendant une erreur, l'explorateur et les jeux peuvent se figer plusieurs secondes.",
                Solution = "Change de câble ou de port USB. Si ça continue, copie le contenu ailleurs.", Bouton = "Voir les disques", Action = "run:diskmgmt.msc",
            });
        }
        else if (!bad) l.Add(Ok("disques", "Disques en bonne santé", "Aucune erreur en 14 jours."));
    }

    internal static List<(DateTime when, string msg, IList<EventProperty> props)> Events(string log, string filter, int days, int max = 400, bool texte = true)
    {
        var res = new List<(DateTime, string, IList<EventProperty>)>();
        var q = new EventLogQuery(log, PathType.LogName, $"*[System[{filter} and TimeCreated[timediff(@SystemTime) <= {days * 86400000L}]]]") { ReverseDirection = true };
        using var r = new EventLogReader(q);
        while (res.Count < max && r.ReadEvent() is { } e) using (e) { string m = ""; if (texte && res.Count < 60) try { m = e.FormatDescription() ?? ""; } catch { } res.Add((e.TimeCreated ?? DateTime.MinValue, m, e.Properties)); }
        return res;
    }

    static void Crashes(List<HealthIssue> l)
    {
        int before = l.Count;
        var apps = Events("Application", "Provider[@Name='Application Error'] and EventID=1000", 14).GroupBy(e => e.props.Count > 0 ? e.props[0].Value?.ToString() ?? "?" : "?").Select(g => (g.Key, n: g.Count(), mod: g.First().props.Count > 3 ? g.First().props[3].Value?.ToString() : null)).OrderByDescending(x => x.n).Take(3);
        foreach (var (app, n, mod) in apps.Where(a => a.n >= 2))
        {
            bool gpu = mod != null && Regex.IsMatch(mod, "nvwgf2|nvoglv|nvgpucomp|atidxx|amdxc|d3d1|dxgi", RegexOptions.IgnoreCase);
            l.Add(new()
            {
                Id = "plantage:" + app, Gravite = n >= 6 ? Gravite.Attention : Gravite.Info, Titre = $"{app} a planté {n} fois en 14 jours",
                Explication = gpu ? $"Le plantage vient du pilote graphique ({mod})." : $"Module en cause : {mod ?? "inconnu"}.",
                Solution = gpu ? "Mets à jour le pilote NVIDIA avec l'option « Nouvelle installation »." : "Mets-la à jour ou réinstalle-la. Pour un jeu Steam : Propriétés, Fichiers installés, Vérifier l'intégrité.",
            });
        }
        var tdr = Events("System", "(Provider[@Name='Display'] and EventID=4101) or (Provider[@Name='nvlddmkm'] and (EventID=153 or EventID=13 or EventID=14))", 14).Where(e => BoiteNoire.Relance(e.props)).ToList();
        if (tdr.Count > 0) l.Add(new() { Id = "gpu:reset", Gravite = tdr.Count > 3 ? Gravite.Grave : Gravite.Attention, Titre = $"Le pilote graphique a redémarré {tdr.Count} fois", Explication = "C'est l'écran noir de quelques secondes ou le jeu qui se ferme. Causes courantes : overclock, pilote abîmé, alimentation trop juste.", Solution = "Enlève tout overclock de la carte, puis réinstalle le pilote proprement.", Bouton = "Page des pilotes NVIDIA", Action = "https://www.nvidia.com/fr-fr/drivers/" });
        var whea = Events("System", "Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2 or Level=3)", 14);
        if (whea.Count > 0) l.Add(new() { Id = "whea", Gravite = Gravite.Grave, Titre = $"{Fmt.Plural(whea.Count, "erreur matérielle", "erreurs matérielles")} du processeur ou de la mémoire", Explication = "Windows a corrigé des erreurs électriques. Sur un Ryzen, la RAM réglée trop haut ou un overclock en est la cause habituelle.", Solution = "Remets les réglages d'usine du BIOS (garde seulement XMP), puis teste la mémoire.", Bouton = "Tester la mémoire", Action = "run:mdsched.exe" });
        var cut = Events("System", "Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41", 14);
        if (cut.Count > 0) l.Add(new() { Id = "coupures", Gravite = cut.Count > 2 ? Gravite.Attention : Gravite.Info, Titre = $"Le PC s'est coupé brutalement {cut.Count} fois", Explication = $"Dernière fois le {cut.Max(e => e.when):d MMMM à HH:mm}. Coupure de courant, bouton maintenu, écran bleu ou alimentation fatiguée.", Solution = cut.Count > 2 ? "Si tu n'as rien fait pour ça, surveille les températures et l'alimentation." : null });
        if (l.Count == before) l.Add(Ok("plantages", "Aucun plantage répété", "Rien d'anormal en 14 jours."));
    }

    static void Screens(List<HealthIssue> l)
    {
        foreach (var s in DisplayInfo.Screens().Where(s => !s.Virtual))
            if (s.MaxHz - s.Hz >= 10)
                l.Add(new() { Id = "hz:" + s.Device, Gravite = Gravite.Attention, Titre = $"Ton écran tourne à {s.Hz} Hz au lieu de {s.MaxHz}", Explication = "Tu ne vois pas les images que ta carte calcule. C'est le réglage gratuit qui change le plus la fluidité.", Solution = "Choisis la fréquence la plus haute dans les paramètres d'affichage avancés.", Bouton = "Ouvrir les paramètres", Action = "ms-settings:display-advanced" });
            else l.Add(Ok("hz:" + s.Device, $"Écran à sa fréquence maximale", $"{s.Width} × {s.Height} à {s.Hz} Hz."));
        var v = DisplayInfo.VirtualAdapters().ToList();
        if (v.Count >= 2) l.Add(new() { Id = "virtuels", Gravite = Gravite.Info, Titre = $"{v.Count} écrans virtuels installés", Explication = string.Join(", ", v) + ". Certains jeux choisissent la mauvaise carte graphique à cause d'eux.", Solution = "Dans la fiche d'un jeu, active « Toujours sur la carte graphique puissante »." });
    }

    static void Gpu(List<HealthIssue> l)
    {
        if (Nvml.ResizableBar() is { } rb)
            l.Add(rb ? Ok("rebar", "Resizable BAR actif", "Le processeur accède à toute la mémoire de la carte graphique d'un coup.")
                     : new() { Id = "rebar", Gravite = Gravite.Attention, Titre = "Resizable BAR est coupé", Explication = "Beaucoup de jeux récents y gagnent quelques pour cent, parfois 10.", Solution = "Dans le BIOS : active « Above 4G Decoding » puis « Re-Size BAR »." });
        if (Nvml.Pcie() is { } pc && pc.width < 8 && pc.max >= 8)
            l.Add(new() { Id = "pcie", Gravite = Gravite.Attention, Titre = $"La carte graphique n'utilise que {pc.width} voies PCIe", Explication = "Elle est peut-être dans le mauvais emplacement ou mal enfoncée.", Solution = "PC éteint, vérifie qu'elle est dans l'emplacement le plus proche du processeur." });
        var t = Nvml.Sample();
        if (t.ThermalThrottle || t.Temp >= 87) l.Add(new() { Id = "chaud", Gravite = Gravite.Grave, Titre = $"La carte graphique surchauffe ({t.Temp:0} °C)", Explication = "Elle baisse sa vitesse pour se protéger.", Solution = "Dépoussière les ventilateurs et vérifie que l'air circule dans le boîtier." });
    }

    static void Drivers(List<HealthIssue> l)
    {
        var bad = Shell.Ps("Get-PnpDevice -PresentOnly -Status ERROR | Select-Object FriendlyName,@{n='Code';e={[int]$_.Problem}}").Select(d => (n: d.Str("FriendlyName"), c: d.Str("Code"))).Where(d => d.n.Length > 0 && d.c != "22").ToList();
        if (bad.Count == 0) l.Add(Ok("pilotes", "Tous les pilotes répondent", "Aucun périphérique en erreur."));
        else l.Add(new() { Id = "pilotes", Gravite = Gravite.Attention, Titre = $"{Fmt.Plural(bad.Count, "périphérique en erreur", "périphériques en erreur")}", Explication = string.Join(", ", bad.Take(4).Select(b => b.n)) + ".", Solution = "Réinstalle le pilote, ou désactive le périphérique si tu ne t'en sers pas.", Bouton = "Gestionnaire de périphériques", Action = "run:devmgmt.msc" });
    }

    static readonly Dictionary<string, string> Rivals = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RazerCortex"] = "Razer Cortex", ["Razer Cortex"] = "Razer Cortex", ["CortexLauncherService"] = "Razer Cortex", ["ProcessLasso"] = "Process Lasso", ["ProcessGovernor"] = "Process Lasso", ["ParkControl"] = "ParkControl",
        ["ASC"] = "Advanced SystemCare", ["CCleaner64"] = "CCleaner", ["WiseGameBooster"] = "Wise Game Booster", ["GameBooster"] = "un autre booster", ["MSI.CentralServer"] = "MSI Center", ["ISLC"] = "ISLC", ["Intelligent standby list cleaner ISLC"] = "ISLC",
    };

    static void Conflicts(List<HealthIssue> l, ProcessTable procs)
    {
        var r = procs.Current.Values.Select(p => Rivals.GetValueOrDefault(p.Name)).OfType<string>().Distinct().ToList();
        if (r.Count > 0) l.Add(new() { Id = "rivaux", Gravite = Gravite.Attention, Titre = $"{string.Join(" et ", r)} fait le même travail", Explication = "Deux optimiseurs se défont l'un l'autre : priorités et plan d'alimentation changent sans arrêt.", Solution = "Garde-en un seul. Tu peux couper l'autre au démarrage.", Bouton = "Voir le démarrage", Action = "page:applications" });
        if (Power.NameOf(Power.Active()) is { } plan && plan.Contains("Razer", StringComparison.OrdinalIgnoreCase) && r.Count == 0)
            l.Add(new() { Id = "plan", Gravite = Gravite.Info, Titre = $"Plan d'alimentation « {plan} »", Explication = "Il a été laissé par Razer Cortex. Survolt bascule sur le sien en jeu et te rend celui-ci après." });
        // PowerThrottlingOff annulerait le mode éco des applis de fond
        if (Reg.Text(@"HKLM\SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff") == "1")
            l.Add(new() { Id = "eco", Gravite = Gravite.Info, Titre = "Le mode éco de Windows est bloqué", Explication = "Un ancien réglage de « boost » empêche Windows de ralentir les applis de fond. La mise en retrait de Survolt reste efficace, mais un peu moins." });
    }

    static void Boot(List<HealthIssue> l, ProcessTable procs)
    {
        var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
        if (up.TotalDays > 7) l.Add(new() { Id = "allume", Gravite = Gravite.Info, Titre = $"PC allumé depuis {(int)up.TotalDays} jours", Explication = "Les petites fuites de mémoire s'accumulent.", Solution = "Un redémarrage par semaine suffit." });
        var on = Startup.Scan(procs.Current.Values).Where(i => i.Actif).ToList();
        if (on.Count > 10) l.Add(new() { Id = "demarrage", Gravite = Gravite.Attention, Titre = $"{on.Count} programmes se lancent avec Windows", Explication = $"Ils occupent {Fmt.Bytes(on.GroupBy(i => i.Exe).Sum(g => g.First().Ram))} de mémoire en ce moment.", Solution = "Garde seulement ce que tu utilises tous les jours.", Bouton = "Faire le tri", Action = "page:applications" });
    }

    static void Kernel(List<HealthIssue> l)
    {
        if (Reg.Text(@"HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled") == "1")
            l.Add(new() { Id = "hvci", Gravite = Gravite.Info, Titre = "Intégrité de la mémoire activée", Explication = "Cette protection coûte quelques pour cent de FPS sur les processeurs d'avant 2021. Elle bloque de vrais virus : Survolt ne la coupe pas à ta place.", Bouton = "Ouvrir la page Windows", Action = "windowsdefender://coreisolation" });
    }

    // ---------------- réparations ----------------
    public sealed record Reparation(string Id, string Titre, string Detail, bool Admin, Action Lancer);
    public static readonly Reparation[] Reparations =
    [
        new("sfc", "Réparer les fichiers de Windows", "Contrôle puis répare les fichiers système abîmés. Entre 10 et 30 minutes, dans une fenêtre à part.", true,
            () => Shell.Open("cmd.exe", "/c title Survolt - reparation de Windows & DISM /Online /Cleanup-Image /RestoreHealth & sfc /scannow & pause")),
        new("trim", "Entretenir le SSD", "Demande au SSD de nettoyer ses zones libres. Quelques secondes.", true, () => Shell.Open("cmd.exe", "/c title Survolt - entretien du SSD & defrag C: /L /U /V & pause")),
        new("explorer", "Relancer l'explorateur", "Règle une barre des tâches figée ou des icônes absentes. Tes applis restent ouvertes.", false, Catalogue.RestartExplorer),
        new("dns", "Vider le cache DNS", "Utile quand un site ne s'ouvre plus alors que les autres marchent.", false, () => Native.DnsFlushResolverCache()),
        new("reseau", "Remettre le réseau à zéro", "Répare une connexion cassée par un VPN ou un pilote. Redémarrage nécessaire.", true, () => Shell.Open("cmd.exe", "/c title Survolt - reseau & netsh winsock reset & netsh int ip reset & pause")),
        new("disque", "Vérifier le disque C:", "Cherche des erreurs sans rien modifier.", true, () => Shell.Open("cmd.exe", "/c title Survolt - verification & chkdsk C: /scan & pause")),
    ];
}
