using System.Diagnostics;

namespace Survolt.Core;

public sealed class EtatSystemes { public HashSet<string> Coupes { get; set; } = []; public HashSet<string> Allumes { get; set; } = []; public Dictionary<string, double> Compteurs { get; set; } = new(); public Bilan? Avant { get; set; } public Bilan? Apres { get; set; } public Dictionary<string, string> Preuves { get; set; } = new(); }

public sealed record FicheSysteme(string Id, string Nom, string Famille, string Effet, string Comment, bool Admin = false);

/// <summary>Les systèmes maison de Survolt : un seul battement par seconde les fait vivre tous.</summary>
public sealed class Systemes : IDisposable
{
    public static readonly FicheSysteme[] Fiches =
    [
        new("digue", "Digue", "Mémoire", "Aucun programme ne se voit refuser de la mémoire.", "Surveille la limite de Windows et agrandit le fichier d'échange à chaud, avant le premier refus.", true),
        new("maree", "Marée", "Mémoire", "Le jeu a toute la place dont il a besoin.", "Quand la mémoire se fait rare, les applis endormies rendent celle qu'elles n'utilisent plus."),
        new("fusion", "Fusion", "Mémoire", "Un seul exemplaire de ce que les applis ont en double.", "Réunit les morceaux de mémoire identiques pendant que tu fais une pause.", true),
        new("spectres", "Spectres", "Mémoire", "Les fuites ont un nom.", "Suit la pente de chaque programme et montre celui qui ne referme jamais rien."),
        new("aiguillage", "Aiguillage", "Puissance", "La carte graphique et le disque servent d'abord ton jeu.", "Pendant une partie, un rendu, une vidéo ou un calcul de fond n'a plus que ce que le jeu lui laisse. Rien n'est fermé, et tout reprend sa place après."),
        new("metronome", "Métronome", "Fluidité", "Moins de réveils inutiles, un processeur plus calme.", "Les programmes sans fenêtre visible n'ont plus le droit d'accélérer l'horloge de Windows."),
        new("tremplin", "Tremplin", "Puissance", "Une appli s'ouvre vite même quand le PC est chargé.", "Ce que tu viens d'ouvrir passe devant tout le reste pendant dix secondes."),
        new("prelude", "Prélude", "Fluidité", "Tes habitudes s'ouvrent plus vite.", "Apprend ce que tu ouvres et prépare la suite en mémoire. Tout reste sur ton PC."),
        new("boussole", "Boussole", "Puissance", "Le jeu garde les meilleurs cœurs du processeur.", "Mesure chaque cœur et le temps qu'il met à parler aux autres, puis range les applis de fond du côté le plus lent."),
        new("chercheur", "Chercheur", "Puissance", "Chaque jeu reçoit les réglages qui marchent pour lui.", "Pendant que tu joues, il essaie un levier à la fois, compte les images et ne garde que ce qui est prouvé."),
        new("reserve", "Réserve", "Puissance", "Un jeu rangé sur un disque lent se charge depuis la mémoire.", "Recopie à l'avance les fichiers de tes derniers jeux dans la mémoire libre, sans rien retirer à personne. Agit pour les disques durs et USB, un SSD n'en a pas besoin."),
        new("mirage", "Mirage", "Images", "Ton écran montre plus d'images que le jeu n'en calcule.", "Tisse les images qui manquent entre les deux dernières vraies images du jeu, en séparant le décor, les personnages et l'arme. Il apprend aussi ta main : la vue tourne dès que la souris bouge."),
        new("cadence", "Cadence", "Images", "Tes écrans restent à leur fréquence maximale.", "Mesure le vrai rythme de chaque écran et le remonte si Windows ou un jeu l'a baissé."),
        new("treve", "Trêve", "Images", "Aucun entretien de Windows en pleine partie.", "Les mises à jour, l'indexation et les relevés de Windows passent derrière le jeu.", true),
        new("sismographe", "Sismographe", "Gardiens", "Chaque micro-blocage a un responsable.", "Vérifie cent fois par seconde que le PC est à l'heure et nomme celui qui le retarde."),
        new("echo", "Écho", "Gardiens", "Un téléchargement terminé se voit tout de suite.", "Prévient l'explorateur dès que le fichier est là."),
        new("vigie", "Vigie", "Gardiens", "Le disque ne se remplit plus par surprise.", "Calcule quand il sera plein et nomme le programme qui écrit."),
        new("sonar", "Sonar", "Gardiens", "Tu sais si le lag vient de ton PC ou d'Internet.", "Pendant une partie, il interroge ta box et Internet en même temps, et dit de quel côté ça bloque."),
        new("souffle", "Souffle", "Gardiens", "La poussière se voit avant la panne.", "Note la température de la carte graphique à effort égal, jour après jour, et prévient quand elle dérive."),
        new("douane", "Douane", "Gardiens", "Rien ne s'ajoute au démarrage en cachette.", "Compare ce qui se lance avec Windows à ce que tu avais, et annonce chaque nouveau venu."),
        new("ronde", "Ronde", "Gardiens", "Le ménage se fait quand tu n'es pas là.", "Après dix minutes sans toucher au PC, elle jette les restes vieux d'une semaine et entretient le SSD. Elle s'arrête au premier mouvement de souris."),
    ];

    readonly Engine _e; readonly EtatSystemes _etat = Store.Load<EtatSystemes>("systemes.json"); public Maree Maree { get; } = new(); public Spectres Spectres { get; } = new(); public Vigie Vigie { get; } = new(); public Prelude Prelude { get; } = new(); public Renaissance Renaissance { get; } public PiloteMirage Mirage { get; } public Chercheur Chercheur { get; } = new(); public Sonar Sonar { get; } = new(); public Souffle Souffle { get; } = new(); public Ronde Ronde { get; } public Douane Douane { get; } = new(); public Reserve Reserve { get; } = new(); public Sismographe? Sismographe { get; private set; } public Echo? Echo { get; private set; }
    public int Session { get; } = Process.GetCurrentProcess().SessionId; public List<Spectre> Fuites { get; private set; } = []; public List<ProcInfo> Oublies { get; private set; } = []; public EtatMemoire Memoire { get; private set; } = Survolt.Core.Memoire.Lire(); public int MotsPerdus { get; private set; }
    readonly double _debut = Maintenant; double _digue = double.MinValue, _fusion = double.MinValue, _fuites, _mots, _sauve, _avertie = double.MinValue, _cadence = double.MinValue; bool _jeu; readonly HashSet<(int, long)> _dits = []; HashSet<int> _garder = []; bool _change; readonly object _l = new();
    public static double Maintenant => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    public Systemes(Engine e) { _e = e; if (Exemple.Actif) MotsPerdus = 0; else MotsPerdus = Fenetres.Variable(Mue.PidBureau, "ProgramData") is { } v && v == Environment.GetEnvironmentVariable("ProgramData") ? Dictionnaire.Perdus() : 0; Mirage = new(e); Renaissance = new(e, this); Ronde = new((t, i) => _e.Say(t, i), Compter); Ronde.Preparer(new Ronde.Tache("boussole", "Boussole", 180, false, _ => { Boussole.Mesurer(); return null; })); Appliquer(); }

    // ---------------- réglages et comptes ----------------
    /// <summary>Ceux-là changent ce que l'on voit ou jettent des fichiers : ils attendent que l'utilisateur les allume.</summary>
    static readonly HashSet<string> AuChoix = ["mirage", "cadence", "ronde"];
    public bool Actif(string id) => AuChoix.Contains(id) ? _etat.Allumes.Contains(id) : !_etat.Coupes.Contains(id);
    public void Regler(string id, bool on) { if (AuChoix.Contains(id)) { if (on) _etat.Allumes.Add(id); else _etat.Allumes.Remove(id); } else if (on) _etat.Coupes.Remove(id); else _etat.Coupes.Add(id); Sauver(); Appliquer(); }
    void Appliquer()
    {
        _e.Planner.Tremplin = Actif("tremplin"); _e.Planner.Metronome = Actif("metronome"); _e.Planner.Treve = Actif("treve") && Native.IsAdmin; _e.Planner.Aiguillage = _e.Governor.Aiguillage = Actif("aiguillage"); _e.Governor.UseLane = Actif("boussole"); if (Exemple.Actif) return;
        if (Actif("sismographe")) Sismographe ??= new(); else { Sismographe?.Dispose(); Sismographe = null; } if (Actif("echo")) Echo ??= new(); else { Echo?.Dispose(); Echo = null; }
    }
    public double Compte(string id) { lock (_l) return _etat.Compteurs.GetValueOrDefault(id); }
    public void Compter(string id, double v) { if (v == 0) return; lock (_l) _etat.Compteurs[id] = _etat.Compteurs.GetValueOrDefault(id) + v; _change = true; }
    void Sauver() { lock (_l) Store.Save("systemes.json", _etat); _change = false; }
    public Bilan? Avant => _etat.Avant; public Bilan? Apres => _etat.Apres;
    public void DerniereRenaissance(Bilan a, Bilan b) { _etat.Avant = a; _etat.Apres = b; MotsPerdus = b.MotsPerdus; if (!Exemple.Actif) Sauver(); }
    public string? Preuve(string id) => _etat.Preuves.GetValueOrDefault(id); public void NoterPreuve(string id, string t) { _etat.Preuves[id] = t; Sauver(); }

    public int EnSourdine => _e.Plan.Lanes.Count(x => x.Value == Lane.Sourdine);
    /// <summary>Ce qu'on ne touche pas : l'appli à l'écran, le jeu, leurs familles, et tout ce qui montre une fenêtre.</summary>
    public HashSet<int> Garder() { var g = new HashSet<int>(_e.Planner.Visibles) { Environment.ProcessId }; g.UnionWith(_e.Antenne.Pids); var p = _e.Procs.Current; foreach (var x in new[] { _e.Plan.ForegroundPid, _e.Plan.GamePid }) if (x != 0) g.UnionWith(ProcessTable.Family(p, x)); return g; }

    // ---------------- battement ----------------
    public void Battre(double t, Sample s, IReadOnlyDictionary<int, ProcInfo> procs, AutoPlan plan, double inactif)
    {
        var m = Memoire = Survolt.Core.Memoire.Lire(); bool jeu = plan.Game != null, debut = jeu && !_jeu; _jeu = jeu; Spectres.Noter(t, procs.Values); if (Sismographe is { } si) si.Veille = !jeu && inactif > 120;
        Mirage.Battre(Actif("mirage"), plan, t); if (Actif("cadence") && t - _cadence > 45) { _cadence = t; Task.Run(() => { foreach (var (x, avant) in Cadence.AuMaximum()) _e.Say($"Cadence : ton écran repasse de {avant} à {x.MaxHz} Hz", ""); }); }
        if (_e.Suspended || !_e.Settings.Auto) goto passif;
        if (Actif("maree") && (Maree.Utile(m, t) || debut && m.Disponible < Math.Max(6L << 30, m.Totale / 5))) { var g = Garder(); Task.Run(() => { var (o, n) = Maree.Descendre(procs, g, Session, t); if (o > 100L << 20) { Compter("maree", o); _e.Say($"Marée : {Fmt.Bytes(o)} rendus par {Fmt.Plural(n, "appli endormie", "applis endormies")}", ""); } }); }
        if (Actif("digue") && m.PartEngagee > 86 && t - _digue > 90)
        {
            _digue = t; if (Native.IsAdmin) Task.Run(() => { try { long o = Digue.Relever(); if (o > 0) { Vigie.Oublier(); Compter("digue", o); _e.Say($"Digue : la limite de mémoire recule de {Fmt.Bytes(o)} avant le premier refus", ""); } } catch (UnauthorizedAccessException) { } });
            else if (m.PartEngagee > 93 && t - _avertie > 3600) { _avertie = t; _e.Say("Windows va bientôt refuser de la mémoire aux programmes. Relance Survolt en administrateur pour élever la digue", ""); }
        }
        if (Actif("reserve")) Reserve.Battre(t, plan.Game, _e.Games.All, inactif, _e.Antenne.Pids.Count > 0, s, m, _e.Say, Compter);
        if (Actif("fusion") && Native.IsAdmin && !jeu && inactif > 90 && s.Cpu < 45 && t - _fusion > 5400) { _fusion = t; Task.Run(() => { try { Compter("fusion", Fusion.Lancer()); } catch (UnauthorizedAccessException) { } }); }
    passif:
        if (Actif("sonar")) { Sonar.Battre(t, s, jeu && plan.ForegroundPid == plan.GamePid); if (jeu && Sonar.Alerter(t) is { } al) _e.Say(al, "\uEC05"); } if (Actif("souffle")) Souffle.Battre(t, s, DateTime.Now); if (Actif("douane")) Douane.Battre(t, _debut, procs.Values, _e.Say);
        if (Actif("ronde") && !_e.Suspended) Ronde.Battre(t, inactif, jeu, _e.Antenne.Pids.Count > 0, s);
        if (Actif("prelude")) Prelude.Voir(t, procs, Session, !jeu && s.Cpu < 60 && s.DiskPct < 40);
        if (Actif("vigie") && Vigie.Regarder(t, procs.Values) is { } a) _e.Say(a.Libre < 2L << 30 ? $"Le disque {a.Disque} est plein" + (a.Qui.Length > 0 ? $", {AppList.NiceName(a.Qui, "")} écrit dessus" : "") : $"Le disque {a.Disque} sera plein dans {Math.Max(1, a.Minutes):0} min" + (a.Qui.Length > 0 ? $" : {AppList.NiceName(a.Qui, "")} écrit beaucoup" : ""), "");
        if (t - _fuites > 60) { _fuites = t; Task.Run(() => { Chercher(procs); }); } if (t - _mots > 600) { _mots = t; Task.Run(() => { if (!Exemple.Actif && Dictionnaire.Soigner()) _e.Say("Le dictionnaire de Windows était abîmé. Survolt en a refait un : tes dossiers s'ouvrent de nouveau depuis tes applis", "\uE8B7"); int avant = MotsPerdus, n = Dictionnaire.PerdusBureau(); if (n > 0 && avant == 0) _e.Say("Le dictionnaire de l'explorateur vient de s'abîmer. Renaissance peut le refaire", ""); MotsPerdus = n; }); }
        if (_change && t - _sauve > 60) { _sauve = t; Sauver(); }
    }
    public void Chercher(IReadOnlyDictionary<int, ProcInfo>? procs = null)
    {
        procs ??= _e.Procs.Current; if (Exemple.Actif) { Fuites = Exemple.Fuites(); return; } Fuites = Spectres.Trouver(procs); Oublies = Spectres.Oublies(procs, Fenetres.Lire().Toutes, Session, DateTime.UtcNow.ToFileTimeUtc()); if (!Actif("spectres")) return;
        foreach (var f in Fuites) if (procs.TryGetValue(f.Pid, out var p) && _dits.Add(p.Key)) _e.Say($"Spectres : {f.Affiche} {f.Constat}", "");
    }
    public Usure CalculerUsure(EtatMemoire? m = null, int? perdus = null) => Exemple.Actif ? Exemple.Fatigue : Usure.Calculer(m ?? Memoire, perdus ?? MotsPerdus, _e.Procs.Current.TryGetValue(Mue.PidBureau, out var b) ? b.Poignees : 0, TimeSpan.FromMilliseconds(Environment.TickCount64));

    /// <summary>Le chiffre vivant de chaque système, et ce qu'il veut dire.</summary>
    public (string valeur, string legende) Mesure(string id)
    {
        if (Exemple.Actif) return Exemple.Mesure(id); var m = Memoire; switch (id)
        {
            case "digue": return ($"{Fmt.N(m.PartEngagee, "0")} %", Compte(id) > 0 ? $"promis, limite repoussée de {Fmt.Bytes(Compte(id))}" : $"promis, {Fmt.Bytes(m.Marge)} de marge");
            case "maree": return (Compte(id) > 0 ? Fmt.Bytes(Compte(id)) : Fmt.Bytes(m.Disponible), Compte(id) > 0 ? "rendus depuis le début" : "disponibles, rien à faire");
            case "fusion": return Compte(id) > 0 ? (Fmt.Bytes(Compte(id)), "de doublons réunis") : ("Prêt", "agit pendant tes pauses");
            case "spectres": return Fuites.Count == 0 ? ("0", "programme qui fuit") : ($"{Fuites.Count}", Fuites.Count == 1 ? "programme qui fuit" : "programmes qui fuient");
            case "aiguillage": { int n = _e.Plan.Lanes.Count(x => x.Value is Lane.Calme or Lane.Soute); return n > 0 ? ($"{n}", n == 1 ? "appli derrière le jeu" : "applis derrière le jeu") : ("Prêt", "agit pendant une partie"); }
            case "metronome": return ($"{EnSourdine}", EnSourdine == 1 ? "programme au pas" : "programmes au pas");
            case "tremplin": return Compte(id) > 0 ? ($"{Compte(id):N0}", Compte(id) < 2 ? "ouverture accélérée" : "ouvertures accélérées") : ("Prêt", "agit quand le PC est chargé");
            case "prelude": { var b = Prelude.Bilan(); return b.applis > 0 ? ($"{Fmt.N(b.sans / 1000, "0.0")} → {Fmt.N(b.avec / 1000, "0.0")} s", $"pour ouvrir {Fmt.Plural(b.applis, "appli", "applis")}") : ($"{Prelude.Connues}", Prelude.Connues == 1 ? "habitude apprise" : "habitudes apprises"); }
            case "mirage": return !Actif(id) ? ("Coupé", "Ctrl+Alt+M en jeu pour comparer") : (Mirage.Etat, Mirage.Courant != null ? "images par seconde" : "agit pendant une partie");
            case "cadence": { var l = DisplayInfo.Screens().Where(x => !x.Virtual).ToList(); return l.Count == 0 ? ("", "") : (string.Join(" et ", l.Select(x => $"{x.Hz}")) + " Hz", l.All(x => x.Hz >= x.MaxHz) ? "le maximum de tes écrans" : "en dessous du maximum"); }
            case "treve": { int n = _e.Plan.Lanes.Count(x => x.Value == Lane.Calme && _e.Procs.Current.TryGetValue(x.Key, out var p) && AutoPlanner.EstEntretien(p.Name)); return n > 0 ? ($"{n}", "tâches de Windows en attente") : ("Prêt", "agit pendant une partie"); }
            case "sismographe": { if (Sismographe is not { } x) return ("Coupé", ""); double h = x.ParHeure; return x.HeuresEcoutees < .02 ? ("Écoute", "premiers résultats dans une minute") : ($"{h:0}", h < 2 ? "secousse par heure" : "secousses par heure"); }
            case "echo": return ($"{Echo?.Annonces ?? 0}", (Echo?.Annonces ?? 0) < 2 ? "fichier annoncé" : "fichiers annoncés");
            case "vigie": { try { var d = new DriveInfo(Environment.SystemDirectory[..1]); return (Fmt.Bytes(d.AvailableFreeSpace), $"libres sur {d.Name[..2]}"); } catch { return ("", ""); } }
            case "boussole": return Boussole.Connue is { } c ? (c.Eloignes > c.Voisins * 1.3 ? ($"{Fmt.N(c.Eloignes / c.Voisins, "0.0")} fois", "plus lent d'un bloc à l'autre") : ($"{c.Coeurs.Length}", "cœurs mesurés")) : (_e.Governor.LaneSize > 0 ? $"{_e.Governor.LaneSize}" : "0", "fils réservés au fond");
            case "reserve": { if (Reserve.EnCours is { } r) return r.Total > 0 ? ($"{100.0 * r.Lus / r.Total:0} %", $"de {r.Nom} en mémoire") : ("Lecture", r.Nom); var p = Reserve.Pleins.Where(x => x.Lus > 0).ToList(); return p.Count > 0 ? (Fmt.Bytes(p.Sum(x => x.Lus)), p.Count == 1 ? $"prêts pour {p[0].Nom}" : $"prêts pour {p.Count} jeux") : ("Prête", "agit pour les disques lents"); }
            case "chercheur": { var l = Chercheur.Trouvailles(); int n = l.Count(x => x.c is Conclusion.Mieux or Conclusion.MoinsBien); return Chercheur.EnEssai is { } q ? ("En essai", Chercheur.Nom(q).ToLower()) : n > 0 ? ($"{n}", n == 1 ? "réglage prouvé" : "réglages prouvés") : ($"{Chercheur.Total}", Chercheur.Total < 2 ? "essai fait" : "essais faits"); }
            case "sonar": { var n = Liaison.Lire(Sonar.Internet.Copie()); return n.N == 0 || n.Muette ? ("Prêt", "agit pendant une partie") : ($"{n.Ms:0} ms", n.Perte > 0 ? $"d'aller-retour, {Fmt.N(n.Perte, "0.#")} % perdus" : "d'aller-retour, rien de perdu"); }
            case "souffle": { var d = Souffle.Derive(); return d is { } x ? ($"{(x.degres >= 0 ? "+" : "")}{Fmt.N(x.degres, "0.0")} °C", $"en {x.jours} jours, à effort égal") : Souffle.Effort() is { } ef ? ($"{ef.degres:0} °C", $"à {ef.watts} W, relevé de départ") : ("Écoute", "attend un effort régulier"); }
            case "douane": return ($"{Douane.Nouveaux.Count}", Douane.Nouveaux.Count < 2 ? "nouveau venu ce mois-ci" : "nouveaux venus ce mois-ci");
            case "ronde": return Ronde.EnCours is { } o ? ("En ronde", o.ToLower()) : Ronde.Carnet.Derniere is { } der ? (Fmt.Bytes(Ronde.Carnet.Rendus), $"jetés, dernière ronde le {der:d MMMM}") : Actif(id) ? ("Prête", "attend que tu fasses une pause") : ("Coupée", "à toi de l'allumer");
        }
        return ("", "");
    }
    public void Dispose() { Mirage.Dispose(); Sismographe?.Dispose(); Echo?.Dispose(); Ronde.Arreter(); Reserve.Arreter(); Souffle.Sauver(); if (_change) Sauver(); }
}
