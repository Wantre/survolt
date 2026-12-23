using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>Une valeur de référence : ce qu'une pièce du PC sait faire, chronométré.</summary>
public sealed class Repere
{
    public string Id { get; set; } = ""; public string Nom { get; set; } = ""; public string Unite { get; set; } = ""; public double Valeur { get; set; } public bool PlusEstMieux { get; set; }
    /// <summary>Variation d'une passe à l'autre, en part de la valeur.</summary>
    public double Ecart { get; set; } public DateTime Quand { get; set; }
    public string Nombre => Valeur >= 100 ? Valeur.ToString("N0") : Fmt.N(Valeur, Valeur >= 10 ? "0" : "0.0"); public string Texte => $"{Nombre} {Unite}".Trim();

    /// <summary>Un écart ne compte que s'il dépasse nettement le bruit des deux mesures.</summary>
    public static Verdict Juger(Repere? a, Repere? b)
    {
        if (a is not { Valeur: > 0 } || b is not { Valeur: > 0 } || a.Id != b.Id) return Verdict.PasComparable; double q = b.Valeur / a.Valeur - 1; if (Math.Max(a.Ecart, b.Ecart) > .5) return Verdict.PasComparable; if (Math.Abs(q) < Math.Max(.07, a.Ecart + b.Ecart)) return Verdict.Pareil; return a.PlusEstMieux == q > 0 ? Verdict.Mieux : Verdict.MoinsBien;
    }
}

/// <summary>Un des douze domaines du PC : une note, une phrase, des faits et ce qu'il y a à régler.</summary>
public sealed class Domaine
{
    public required string Id, Nom; public int Note = 100; public string Phrase = ""; public List<(string quoi, string valeur)> Faits { get; } = []; public List<HealthIssue> Points { get; } = []; public int EnAttente;
}
/// <summary>Une étape d'optimisation : ce qui a été fait, et ce que la mesure en dit.</summary>
public sealed class EtapeMesuree { public DateTime Quand { get; set; } public string Domaine { get; set; } = ""; public string Titre { get; set; } = ""; public List<string> Gestes { get; set; } = []; public Repere? Avant { get; set; } public Repere? Apres { get; set; } public Verdict Verdict { get; set; } public bool Annulee { get; set; } public bool PlusTard { get; set; } public string? Note { get; set; }
    /// <summary>Un système maison mis à l'épreuve : ce que la mesure a dit, en toutes lettres.</summary>
    public string? Preuve { get; set; } }
public sealed class CarnetDiagnostic { public DateTime? Quand { get; set; } public Dictionary<string, Repere> Depart { get; set; } = new(); public Dictionary<string, Repere> Dernier { get; set; } = new(); public List<EtapeMesuree> Etapes { get; set; } = []; }

/// <summary>Examine le PC pièce par pièce, chronomètre chacune, puis applique les réglages par étapes en mesurant ce que chacune apporte.</summary>
public sealed class Diagnostic(Engine e)
{
    const string Fichier = "diagnostic.json"; public CarnetDiagnostic Carnet { get; } = Exemple.Actif ? Exemple.Carnet() : Store.Load<CarnetDiagnostic>(Fichier); public List<Domaine>? Domaines { get; private set; } public List<Incident> Incidents { get; private set; } = [];
    public static readonly (string id, string nom)[] Liste = [("processeur", "Processeur"), ("memoire", "Mémoire"), ("graphique", "Carte graphique"), ("stockage", "Stockage"), ("windows", "Windows"), ("reseau", "Réseau"), ("chaleur", "Température"), ("stabilite", "Stabilité"), ("entretien", "Entretien"), ("ouvertures", "Ouvertures"), ("jeux", "Jeux"), ("autonomie", "Pilote")];
    public int Note => Domaines is { Count: > 0 } d ? (int)Math.Round(d.Average(x => x.Note)) : 0;

    // ---------------- examen ----------------
    /// <summary>À quel domaine appartient un point relevé par l'examen de santé.</summary>
    public static string DomaineDe(string id) => id.Split(':')[0] switch
    {
        "limite" or "fuite" or "ram" => "memoire", "espace" or "disque" or "disques" => "stockage", "rebar" or "pcie" or "gpu" => "graphique", "plan" or "eco" or "hvci" or "bride" => "processeur", "chaud" or "derive" => "chaleur", "plantage" or "plantages" or "coupures" or "whea" => "stabilite",
        "demarrage" => "ouvertures", "hz" or "virtuels" => "jeux", "rivaux" or "admin" => "autonomie", "cable" or "liaison" => "reseau", "restes" or "attente" => "entretien", _ => "windows",
    };
    public static string DomaineDuReglage(string categorie) => categorie switch { "Jeux" => "jeux", "Réactivité" => "ouvertures", "Applis de fond" => "processeur", "Disque" => "stockage", _ => "windows" };
    /// <summary>Part de cent, retire selon la gravité. Un réglage en attente pèse peu : il manque un gain, rien n'est cassé.</summary>
    public static int Noter(IEnumerable<Gravite> points, int enAttente) => Math.Clamp(100 - points.Sum(g => g switch { Gravite.Grave => 45, Gravite.Attention => 16, Gravite.Info => 3, _ => 0 }) - Math.Min(18, enAttente * 3), 5, 100);

    public List<Domaine> Examiner(IProgress<string>? p = null)
    {
        if (Exemple.Actif) { Incidents = Exemple.Incidents(); return Domaines = Exemple.Domaines(); }
        e.ScanHealth(p); var points = e.Issues!.ToList(); var d = Liste.Select(x => new Domaine { Id = x.id, Nom = x.nom }).ToDictionary(x => x.Id); void Etape(string quoi, string id, Action<Domaine> a) { p?.Report(quoi); try { a(d[id]); } catch (Exception x) { Log.Write($"Diagnostic, {quoi} : {x.Message}"); } }
        void P(string id, Gravite g, string titre, string explication, string? solution = null, string? bouton = null, string? action = null) => points.Add(new() { Id = id, Gravite = g, Titre = titre, Explication = explication, Solution = solution, Bouton = bouton, Action = action });
        var s = e.Monitor.Last; var procs = e.Procs.Current; var pc = Machine.Current; var sy = e.Systemes; string Qui(int pid) => procs.TryGetValue(pid, out var q) ? AppList.NiceName(q.Name, "") : "Un programme";
        Etape("Processeur", "processeur", x =>
        {
            x.Faits.Add(("Modèle", $"{pc.Cpu}, {pc.Cores} cœurs, {pc.Threads} fils")); x.Faits.Add(("Vitesse en ce moment", $"{Fmt.N(s.CpuMhz / 1000, "0.00")} GHz" + (s.CpuLimite is > 0 and < 99 ? $", retenu à {s.CpuLimite:0} %" : ", sans limite"))); var g = procs.Values.Where(q => q.Pid > 4).GroupBy(q => q.Name).Select(q => (q.Key, c: q.Sum(z => z.CpuAvg))).MaxBy(q => q.c);
            x.Faits.Add(("Occupation", $"{s.Cpu:0} %" + (g.c > 3 ? $", surtout {AppList.NiceName(g.Key, "")} ({g.c:0} %)" : ""))); x.Faits.Add(("Plan d'alimentation", Power.NameOf(Power.Active()))); if (Boussole.Connue is { } c) x.Faits.Add(("Boussole", Boussole.Resumer(c)));
            if (s.CpuLimite is > 0 and < 95) P("bride", Gravite.Attention, $"Le processeur est retenu à {s.CpuLimite:0} % de sa vitesse", "Windows, le BIOS ou la chaleur l'empêche d'aller plus vite.", "Vérifie que le ventilateur du processeur tourne et n'est pas plein de poussière.");
        });
        Etape("Mémoire", "memoire", x =>
        {
            var m = Memoire.Lire(); x.Faits.Add(("Occupée", $"{Fmt.Bytes(m.Totale - m.Disponible)} sur {Fmt.Bytes(m.Totale)}")); x.Faits.Add(("Promise aux programmes", $"{Fmt.N(m.PartEngagee, "0")} % de la limite de Windows"));
            var b = Shell.Ps("Get-CimInstance Win32_PhysicalMemory | Select-Object Capacity,Speed,ConfiguredClockSpeed").Select(q => (mhz: Nombre(q.Str("Speed")), reel: Nombre(q.Str("ConfiguredClockSpeed")))).ToList(); if (b.Count == 0) return; double reel = b.Min(q => q.reel), max = b.Min(q => q.mhz); x.Faits.Add(("Barrettes", $"{b.Count} à {reel:0} MHz"));
            if (max > 0 && reel > 0 && reel < max * .93) P("ram:vitesse", Gravite.Attention, $"Ta mémoire tourne à {reel:0} MHz au lieu de {max:0}", "Les jeux limités par le processeur y perdent souvent 10 %.", "Dans le BIOS, active le profil XMP, DOCP ou EXPO.");
            if (b.Count == 1 && !pc.IsLaptop) P("ram:seule", Gravite.Attention, "Une seule barrette de mémoire", "Le processeur lit la mémoire par deux chemins à la fois. Avec une seule barrette, il en perd un.", "Une seconde barrette identique double ce débit.");
        });
        Etape("Carte graphique", "graphique", x =>
        {
            x.Faits.Add(("Modèle", pc.Gpu)); if (s.Gpu.MemTotal > 0) x.Faits.Add(("Mémoire vidéo", $"{Fmt.Bytes(s.Gpu.MemUsed)} sur {Fmt.Bytes(s.Gpu.MemTotal)}")); if (s.Gpu.WattsMax > 0) x.Faits.Add(("Puissance", $"{s.Gpu.Watts:0} W sur {s.Gpu.WattsMax:0}")); if (Nvml.Pcie() is { } pci) x.Faits.Add(("Liaison", $"{pci.width} voies sur {pci.max}"));
            x.Faits.Add(("Occupation", $"{s.Gpu.Load:0} %")); var g = e.Monitor.GpuByPid.Where(q => q.Value > 15 && q.Key != Environment.ProcessId && q.Key != e.Plan.GamePid).OrderByDescending(q => q.Value).FirstOrDefault(); if (g.Value > 15) P("gpu:fond", Gravite.Info, $"{Qui(g.Key)} occupe {g.Value:0} % de la carte graphique", "Dès qu'un jeu démarre, Aiguillage le fait passer après. En dehors des jeux, il garde toute sa place.", null, "Voir Aiguillage", "page:systemes:puissance");
        });
        Etape("Stockage", "stockage", x =>
        {
            foreach (var v in DriveInfo.GetDrives().Where(v => v.IsReady && v.DriveType == DriveType.Fixed && v.TotalSize > 20L << 30)) x.Faits.Add(($"Disque {v.Name[..2]}", $"{Fmt.Bytes(v.AvailableFreeSpace)} libres sur {Fmt.Bytes(v.TotalSize)}"));
            foreach (var n in Nvme.Lire()) { x.Faits.Add(("SSD NVMe", $"usé à {n.Usure} %, {n.Degres} °C, {Fmt.N(n.ToEcrits, "0")} To écrits")); if (n.Usure >= 90 || n.Alerte) P("disque:usure", Gravite.Grave, $"Le SSD est usé à {n.Usure} %", "Il approche de la fin de vie annoncée par son fabricant.", "Prévois son remplacement et garde une copie de tes fichiers."); else if (n.Degres >= 75) P("disque:chaud", Gravite.Attention, $"Le SSD est à {n.Degres} °C", "Au-dessus de 75 °C, il ralentit pour se protéger.", "Un petit radiateur collé dessus suffit."); }
        });
        Etape("Windows", "windows", x =>
        {
            var u = sy.CalculerUsure(); x.Faits.Add(("Version", pc.Windows)); x.Faits.Add(("Allumé depuis", Fmt.Duration(TimeSpan.FromMilliseconds(Environment.TickCount64)))); x.Faits.Add(("Usure de la session", $"{u.Note} sur 100")); x.Faits.Add(("Programmes en marche", $"{procs.Count}"));
            if (u.Note >= 45) P("usure", Gravite.Attention, "La session est fatiguée", "Le PC tourne depuis longtemps et des programmes n'ont pas tout rendu.", "Renaissance remet tout à neuf sans redémarrer.", "Ouvrir Renaissance", "page:renaissance");
        });
        Etape("Réseau", "reseau", x =>
        {
            var n = Dns.MainInterface(); if (n == null) { P("liaison", Gravite.Grave, "Aucune connexion", "Le PC n'est relié à aucun réseau."); return; } bool wifi = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211; double mb = n.Speed / 1e6; x.Faits.Add(("Liaison", $"{(wifi ? "Wi-Fi" : "Câble")}, {(mb >= 1000 ? $"{Fmt.N(mb / 1000, "0.#")} Gb/s" : $"{mb:0} Mb/s")}"));
            if (!wifi && mb is > 0 and <= 100) P("cable", Gravite.Attention, "Le câble réseau limite ta connexion à 100 Mb/s", "Presque toutes les box et les cartes vont dix fois plus vite. C'est le câble ou la prise.", "Change le câble pour un modèle Cat 5e ou plus récent.");
            var (box, net) = sy.Sonar.Mesurer(10).GetAwaiter().GetResult(); if (Sonar.Juger(box, net, s.NetDown) != Fautif.Personne) (box, net) = sy.Sonar.Mesurer(40).GetAwaiter().GetResult(); /* une réponse perdue sur dix peut être un hasard : on vérifie plus longuement avant d'accuser */ if (box.N > 0 && !box.Muette) x.Faits.Add(("Jusqu'à la box", $"{Fmt.N(box.Ms, "0.0")} ms, {Fmt.N(box.Pire, "0")} au pire")); if (!net.Muette) x.Faits.Add(("Jusqu'à Internet", $"{Fmt.N(net.Ms, "0")} ms, {Fmt.N(net.Pire, "0")} au pire")); var f = Sonar.Juger(box, net, Math.Max(s.NetDown, s.NetUp * 4)); if (f != Fautif.Personne) { var (a, b) = Sonar.Dire(f, wifi); P("liaison", Gravite.Attention, a, $"Mesuré à l'instant : {Fmt.N(net.Perte, "0.#")} % de réponses perdues, {net.Pire:0} ms au pire.", b, "Ouvrir Internet", "page:internet"); }
        });
        Etape("Température", "chaleur", x =>
        {
            double seuil = Nvml.Seuil(); if (s.Gpu.Temp > 0) x.Faits.Add(("Carte graphique", $"{s.Gpu.Temp:0} °C" + (seuil > 0 ? $", elle se retient à {seuil:0}" : ""))); foreach (var n in Nvme.Lire()) x.Faits.Add(("SSD", $"{n.Degres} °C")); x.Faits.Add(("Processeur", s.CpuLimite is > 0 and < 99 ? $"retenu à {s.CpuLimite:0} %" : "à pleine vitesse, il ne se retient pas"));
            if (sy.Souffle.SecondesBridees > 20) P("chaud", Gravite.Attention, "La carte graphique s'est retenue à cause de la chaleur", $"Pendant {Fmt.Duration(TimeSpan.FromSeconds(sy.Souffle.SecondesBridees))} depuis le lancement de Survolt.", "Dépoussière les ventilateurs et dégage les grilles du boîtier.");
            if (sy.Souffle.Derive() is { } dv) { x.Faits.Add(("Encrassement", $"{(dv.degres >= 0 ? "+" : "")}{Fmt.N(dv.degres, "0.0")} °C en {dv.jours} jours, à effort égal")); if (dv.degres >= Souffle.Alerte) P("derive", Gravite.Attention, $"La carte graphique chauffe {dv.degres:0} °C de plus qu'avant", "À effort égal, seule la poussière ou une pâte thermique sèche explique ça.", "PC éteint, dépoussière la carte et le boîtier."); } else x.Faits.Add(("Encrassement", "Souffle prend ses repères, réponse dans deux semaines"));
        });
        Etape("Stabilité", "stabilite", x => { Incidents = BoiteNoire.Lire(); double j = BoiteNoire.Tranquille(Incidents, DateTime.Now); x.Faits.Add(("Depuis la dernière panne", j >= 29.5 ? "plus de 30 jours" : j < 1 ? "moins d'un jour" : $"{Fmt.Plural((int)j, "jour", "jours")}")); x.Faits.Add(("Pannes en 30 jours", $"{Incidents.Count(i => i.Genre is not ("plantage" or "fige" or "alerte"))}")); });
        Etape("Entretien", "entretien", x =>
        {
            long o = 0; foreach (var i in Ronde.Restes()) { Cleaner.Measure(i); o += i.Taille; } x.Faits.Add(("Restes à jeter", Fmt.Bytes(o))); var c = sy.Ronde.Carnet; x.Faits.Add(("Dernière ronde", c.Derniere is { } der ? $"{der:d MMMM à HH:mm}" : sy.Actif("ronde") ? "pas encore, elle attend une pause" : "coupée")); if (o > 3L << 30) P("restes", Gravite.Info, $"{Fmt.Bytes(o)} de restes à jeter", "Des fichiers temporaires vieux de plus d'une semaine.", null, "Faire le ménage", "page:fichiers");
            bool att = Reg.SubKeys(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update").Contains("RebootRequired") || Reg.SubKeys(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing").Contains("RebootPending"); x.Faits.Add(("Mises à jour de Windows", att ? "un redémarrage est attendu" : "rien en attente")); if (att) P("attente", Gravite.Info, "Windows attend un redémarrage", "Une mise à jour est installée à moitié. Tant qu'elle n'est pas finie, Windows garde deux versions de certains fichiers.", "Redémarre quand tu auras fini.");
        });
        Etape("Ouvertures", "ouvertures", x => { var b = sy.Prelude.Bilan(); x.Faits.Add(("Habitudes apprises", $"{sy.Prelude.Connues}")); if (b.applis > 0) x.Faits.Add(("Avec Prélude", $"{Fmt.N(b.sans / 1000, "0.0")} s puis {Fmt.N(b.avec / 1000, "0.0")} s pour ouvrir une appli")); foreach (var (nom, ms) in sy.Prelude.Lentes()) x.Faits.Add((nom, $"{Fmt.N(ms / 1000, "0.0")} s pour s'ouvrir")); });
        Etape("Jeux", "jeux", x =>
        {
            var g = e.Games.All.Where(q => !q.Masque).ToList(); x.Faits.Add(("Jeux trouvés", $"{g.Count}")); foreach (var c in DisplayInfo.Screens().Where(q => !q.Virtual)) x.Faits.Add((c.Primary ? "Écran principal" : "Second écran", $"{c.Width} × {c.Height} à {c.Hz} Hz")); var lents = g.Where(q => q.Dossier.Length > 3 && Directory.Exists(q.Dossier) && sy.Reserve.EstLent(q.Dossier)).ToList();
            if (lents.Count > 0) { x.Faits.Add(("Sur un disque lent", string.Join(", ", lents.Take(4).Select(q => q.Nom)))); if (!sy.Actif("reserve")) P("hz:lent", Gravite.Info, $"{Fmt.Plural(lents.Count, "jeu est", "jeux sont")} sur un disque lent", "Ils attendent leurs fichiers pendant les chargements.", "Réserve les prépare en mémoire.", "Voir Réserve", "page:systemes:puissance"); } var pr = g.Where(q => q.Preuve is { Fiable: true }).ToList(); if (pr.Count > 0) x.Faits.Add(("Gains prouvés", string.Join(", ", pr.Take(3).Select(q => $"{q.Nom} {(q.Preuve!.FpsAvec / q.Preuve.FpsSans - 1) * 100:+0;-0} %"))));
        });
        Etape("Pilote", "autonomie", x =>
        {
            int on = Systemes.Fiches.Count(f => sy.Actif(f.Id)); x.Faits.Add(("Pilote automatique", e.Settings.Auto ? "en marche" : "coupé")); x.Faits.Add(("Systèmes allumés", $"{on} sur {Systemes.Fiches.Length}")); x.Faits.Add(("Droits administrateur", Native.IsAdmin ? "oui" : "non")); foreach (var (jeu, c, z, _) in sy.Chercheur.Trouvailles().Where(q => q.c is Conclusion.Mieux or Conclusion.MoinsBien).Take(3)) x.Faits.Add((jeu, c));
            if (!e.Settings.Auto) P("admin:auto", Gravite.Attention, "Le pilote automatique est coupé", "Rien ne s'adapte à ce que tu fais.", "Rallume-le en bas à droite."); if (!Native.IsAdmin) P("admin", Gravite.Info, "Survolt n'a pas les droits administrateur", "Certains systèmes et réglages attendent.", null, "Tout débloquer", "admin");
        });
        foreach (var i in points.Where(i => i.Gravite != Gravite.Bon)) d[DomaineDe(i.Id)].Points.Add(i);
        foreach (var t in e.Pending(false)) d[DomaineDuReglage(t.Categorie)].EnAttente++;
        foreach (var x in d.Values) { x.Note = Noter(x.Points.Select(i => i.Gravite), x.EnAttente); x.Phrase = Dire(x); } e.NoterPoints(points); return Domaines = d.Values.ToList();
    }
    static double Nombre(string s) => double.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;
    static string Dire(Domaine d) => d.Points.OrderByDescending(i => i.Gravite).FirstOrDefault(i => i.Gravite >= Gravite.Attention)?.Titre ?? (d.EnAttente > 0 ? $"{Fmt.Plural(d.EnAttente, "réglage peut", "réglages peuvent")} encore l'améliorer" : d.Points.FirstOrDefault()?.Titre ?? "Rien à redire");

    // ---------------- mesures de référence ----------------
    public static readonly string[] Mesurables = ["processeur", "memoire", "graphique", "stockage", "windows", "reseau", "ouvertures"];
    static Repere R(string id, string nom, string u, bool plus, IReadOnlyList<double> v) { double m = Stats.Median(v); return new() { Id = id, Nom = nom, Unite = u, Valeur = m, PlusEstMieux = plus, Quand = DateTime.Now, Ecart = v.Count > 1 && m > 0 ? (v.Order().ElementAt(v.Count - 1 - v.Count / 4) - v.Order().ElementAt(v.Count / 4)) / 2 / m : 0 }; }
    static List<double> Passes(int n, Func<double> f) { var l = new List<double>(); for (int i = 0; i < n; i++) l.Add(f()); return l; }
    public Repere? Mesurer(string id)
    {
        try
        {
            switch (id)
            {
                case "processeur": return R(id, "Calculs par seconde, tous les cœurs ensemble", "milliards", true, Passes(5, () => Bench.Throughput(.3, Environment.ProcessorCount) / 1000));
                case "memoire": return R(id, "Attente d'une donnée en mémoire", "ns", false, Passes(5, LatenceMemoire));
                case "graphique": using (var g = new Graphique()) using (var j = new PetitJeu(g, 1920, 1080)) { using var coin = g.Creer(2, 2, Graphique.BGRA); using var r = new Graphique.Relecture(g, 2, 2, Graphique.BGRA, 4); var o = new byte[16]; double Tour() { int n = 0; var c = Stopwatch.StartNew(); while (c.Elapsed.TotalSeconds < .4) { j.Dessiner(3 + n * .01, 0, 0, 0, true, 3); g.CopierZone(coin.Tex, j.Image.Tex, 0, 0, 2, 2); r.Demander(coin); r.Prendre(o, true); n++; } return n / c.Elapsed.TotalSeconds; } Tour(); return R(id, "Images d'une petite scène en 1080p", "par seconde", true, Passes(5, Tour)); }
                case "stockage": return R(id, "Petites lectures au hasard", "par seconde", true, Bench.DiskPasses(Store.Dir, 1.6, 4));
                case "windows": return R(id, "Retard dans les pires moments", "ms", false, Passes(4, () => Bench.Jitter(.9).p99));
                case "reseau": { var (_, net) = e.Systemes.Sonar.Mesurer(12).GetAwaiter().GetResult(); return net.Muette || net.N == 0 ? null : new() { Id = id, Nom = "Aller-retour vers Internet", Unite = "ms", Valeur = net.Ms, Quand = DateTime.Now, Ecart = Math.Min(.5, net.Gigue / Math.Max(1, net.Ms)) }; }
                case "ouvertures": return R(id, "Lancer un petit programme", "ms", false, Passes(5, () => Renaissance.Reflexe(3)));
            }
        }
        catch (Exception x) { Log.Write($"Mesure {id} : {x.Message}"); }
        return null;
    }
    /// <summary>Saute au hasard dans un bloc bien plus grand que le cache : chaque pas attend la mémoire, rien ne peut être deviné.</summary>
    static unsafe double LatenceMemoire()
    {
        const int n = 96 << 20 >> 6; var suite = new int[n]; var r = new Random(7); for (int i = 0; i < n; i++) suite[i] = i; for (int i = n - 1; i > 0; i--) { int k = r.Next(i); (suite[i], suite[k]) = (suite[k], suite[i]); }
        long* m = (long*)NativeMemory.AlignedAlloc((nuint)n * 64, 64); try { for (int i = 0; i < n; i++) m[(long)i * 8] = (long)suite[i] * 8; const int pas = 400_000; double mieux = double.MaxValue; long p = 0; for (int t = 0; t < 3; t++) { long d = Stopwatch.GetTimestamp(); for (int i = 0; i < pas; i++) p = m[p]; mieux = Math.Min(mieux, Stopwatch.GetElapsedTime(d).TotalNanoseconds / pas); } GC.KeepAlive(p); return mieux; } finally { NativeMemory.AlignedFree(m); }
    }
    /// <summary>Chronomètre tout. La première fois, ces valeurs deviennent le point de départ.</summary>
    public void Referencer(IProgress<(string, double)>? p = null)
    {
        if (Exemple.Actif) return; bool avant = e.Suspended; e.Suspended = true; try { for (int i = 0; i < Mesurables.Length; i++) { p?.Report((Liste.First(x => x.id == Mesurables[i]).nom, i / (double)Mesurables.Length)); if (Mesurer(Mesurables[i]) is { } r) { Carnet.Dernier[r.Id] = r; Carnet.Depart.TryAdd(r.Id, r); } } Carnet.Quand = DateTime.Now; Sauver(); } finally { e.Suspended = avant; } p?.Report(("Terminé", 1));
    }
    void Sauver() { if (!Exemple.Actif) Store.Save(Fichier, Carnet); }

    // ---------------- optimiser étape par étape ----------------
    public sealed record Travail(string Domaine, string Titre, string Mesure, List<Tweak> Reglages, Func<string?>? Geste = null, string? Epreuve = null);
    /// <summary>« max » ajoute les réglages qui changent un peu l'allure ou les habitudes de Windows. Les systèmes maison passent à l'épreuve à la fin.</summary>
    public List<Travail> Prevoir(bool max = false)
    {
        if (Exemple.Actif) return [new("processeur", "Alléger ce qui tourne en fond", "processeur", Exemple.Proposes().Take(2).ToList())];
        var l = new List<Travail>(); var att = e.Pending(max); foreach (var (cat, dom, mes, titre) in new[] { ("Applis de fond", "processeur", "processeur", "Alléger ce qui tourne en fond"), ("Réactivité", "ouvertures", "ouvertures", "Rendre Windows plus vif"), ("Disque", "stockage", "stockage", "Soulager le disque"), ("Jeux", "jeux", "graphique", "Donner la carte graphique aux jeux"), ("Affichage et énergie", "windows", "windows", "Régler l'affichage et l'énergie") }) if (att.Where(t => t.Categorie == cat).ToList() is { Count: > 0 } r) l.Add(new(dom, titre, mes, r));
        var m = Memoire.Lire(); if (m.Disponible < m.Totale * .45) l.Add(new("memoire", "Rendre la mémoire des applis endormies", "memoire", [], () => { var (o, n) = e.Systemes.Maree.Descendre(e.Procs.Current, e.Systemes.Garder(), e.Systemes.Session, Systemes.Maintenant); e.Systemes.Compter("maree", o); return n == 0 ? null : $"{Fmt.Bytes(o)} rendus par {Fmt.Plural(n, "programme", "programmes")}"; }));
        if (e.Systemes.Actif("ronde") && e.Systemes.Ronde.Taches.Any(t => e.Systemes.Ronde.Due(t, DateTime.Now))) l.Add(new("entretien", "Jeter les vieux restes", "stockage", [], () => e.Systemes.Ronde.Tout().GetAwaiter().GetResult().FirstOrDefault()));
        foreach (var id in new[] { "aiguillage", "tremplin", "reserve" }) if (e.Systemes.Actif(id) && (id != "reserve" || e.Games.All.Any(g => !g.Masque && g.Dossier.Length > 3 && Directory.Exists(g.Dossier) && e.Systemes.Reserve.EstLent(g.Dossier)))) l.Add(new("autonomie", Systemes.Fiches.First(f => f.Id == id).Nom + " à l'épreuve", "", [], null, id)); return l;
    }
    /// <summary>
    /// Mesure, applique, mesure. Une étape qui ralentit vraiment, deux mesures d'affilée, est annulée sur-le-champ.
    /// Ce qui ne prend effet qu'au redémarrage est dit tel quel : aucun gain n'est inventé.
    /// </summary>
    public List<EtapeMesuree> Optimiser(IProgress<(string, double)>? p = null) => Optimiser(p, null, null);
    public List<EtapeMesuree> Optimiser(List<Travail> l, IProgress<(string, double)>? p) => Optimiser(p, l, null);
    internal List<EtapeMesuree> Optimiser(IProgress<(string, double)>? p, List<Travail>? l, Func<string, Repere?>? mesurer, int pause = 1200)
    {
        mesurer ??= Mesurer; if (Exemple.Actif) return Carnet.Etapes = Exemple.EtapesMesurees(); var faits = new List<EtapeMesuree>(); l ??= Prevoir(); bool avant = e.Suspended; e.Suspended = true; try
        {
            for (int i = 0; i < l.Count; i++)
            {
                var t = l[i]; p?.Report((t.Titre, i / (double)l.Count)); if (t.Epreuve is { } ep) { var r = Preuves.Prouver(e.Systemes, e, ep).GetAwaiter().GetResult(); if (r.Length > 0) faits.Add(new() { Quand = DateTime.Now, Domaine = t.Domaine, Titre = t.Titre, Preuve = r }); continue; } var x = new EtapeMesuree { Quand = DateTime.Now, Domaine = t.Domaine, Titre = t.Titre, Avant = mesurer(t.Mesure) }; var poses = new List<Tweak>();
                foreach (var r in t.Reglages) try { r.Appliquer(e.Journal); if (r.Etat() == TweakState.Actif) { poses.Add(r); x.Gestes.Add(r.Titre); } } catch (UnauthorizedAccessException) { x.Note = "Certains réglages attendent les droits administrateur."; } catch (Exception q) { Log.Write($"{r.Titre} : {q.Message}"); }
                if (t.Geste?.Invoke() is { } g) x.Gestes.Add(g); if (x.Gestes.Count == 0) { if (x.Note != null) faits.Add(x); continue; } Thread.Sleep(pause); p?.Report((t.Titre + ", vérification", (i + .5) / l.Count)); x.Apres = mesurer(t.Mesure); x.Verdict = Repere.Juger(x.Avant, x.Apres); x.PlusTard = poses.Any(r => r.Apres != Apres.Rien);
                if (x.Verdict == Verdict.MoinsBien) { Thread.Sleep(pause); var b = mesurer(t.Mesure); x.Verdict = Repere.Juger(x.Avant, b); x.Apres = b; if (x.Verdict == Verdict.MoinsBien && poses.Count > 0) { foreach (var r in poses) try { r.Annuler(e.Journal); } catch (Exception q) { Log.Write($"Retour de {r.Titre} : {q.Message}"); } x.Annulee = true; } }
                if (x.Apres != null) Carnet.Dernier[x.Apres.Id] = x.Apres; faits.Add(x);
            }
        }
        finally { e.Suspended = avant; }
        Carnet.Etapes = [.. faits, .. Carnet.Etapes]; while (Carnet.Etapes.Count > 40) Carnet.Etapes.RemoveAt(40); Sauver(); int n = faits.Sum(x => x.Annulee ? 0 : x.Gestes.Count); if (n > 0) e.Say($"Diagnostic : {Fmt.Plural(n, "amélioration posée et mesurée", "améliorations posées et mesurées")}", "\uE73E"); p?.Report(("Terminé", 1)); return faits;
    }
}

/// <summary>Carnet de santé que tout SSD NVMe tient lui-même : usure, température, quantité écrite.</summary>
public static unsafe class Nvme
{
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint c, void* i, int il, void* o, int ol, out int r, IntPtr ov);
    public sealed record Carnet(int Disque, int Usure, int Degres, double ToEcrits, bool Alerte);
    public static List<Carnet> Lire()
    {
        var l = new List<Carnet>(); const int tete = 48, taille = 512; byte* p = stackalloc byte[tete + taille]; for (int d = 0; d < 8; d++)
        {
            using var h = Native.CreateFileW($@"\\.\PhysicalDrive{d}", 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h.IsInvalid) continue; new Span<byte>(p, tete + taille).Clear(); int* q = (int*)p;
            q[0] = 50; q[2] = 3; q[3] = 2; q[4] = 2; q[6] = 40; q[7] = taille; if (!DeviceIoControl(h, 0x2D1400, p, tete + taille, p, tete + taille, out _, 0)) continue; byte* j = p + tete; int k = *(ushort*)(j + 1); if (k is < 250 or > 420) continue; l.Add(new(d, j[5], k - 273, *(ulong*)(j + 48) * 512000 / 1e12, (j[0] & 0x1D) != 0));
        }
        return l;
    }
}
