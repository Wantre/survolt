using System.Diagnostics;

namespace Survolt.Core;

/// <summary>État du PC à un instant : ce que Renaissance compare avant et après.</summary>
public sealed class Bilan
{
    public DateTime Quand { get; set; } public long Engagee { get; set; } public long Limite { get; set; } public long Disponible { get; set; } public int Poignees { get; set; } public long Noyau { get; set; }
    public int MotsPerdus { get; set; } public double Lancement { get; set; } public double Reponse { get; set; } public int Usure { get; set; } public double Reveils { get; set; }
    public long Marge => Limite - Engagee;
}

public enum EtatEtape { Attente, EnCours, Faite, Passee, Ratee }
public sealed class Etape(string id, string nom, string detail, bool admin, bool choisie, Func<string> faire)
{
    public string Id => id; public string Nom => nom; public string Detail => detail; public bool Admin => admin; public bool Choisie { get; set; } = choisie; public Func<string> Faire => faire;
    public EtatEtape Etat { get; internal set; } public string Resultat { get; internal set; } = "";
}

/// <summary>
/// Renaissance : ce qu'un redémarrage apporte, sans redémarrer. Chaque morceau usé de la session est remplacé ou vidé l'un après l'autre,
/// tes applis restent ouvertes, et le résultat est mesuré.
/// </summary>
public sealed class Renaissance
{
    readonly Engine _e; readonly Systemes _s; public List<Etape> Etapes { get; } = []; public Bilan? Avant { get; private set; } public Bilan? Apres { get; private set; } public bool EnCours { get; private set; } public event Action? Change;

    public Renaissance(Engine e, Systemes s) { _e = e; _s = s; Preparer(); }

    /// <summary>Prépare la liste d'après l'état réel : une étape sans objet n'apparaît pas.</summary>
    public void Preparer()
    {
        if (EnCours) return; Etapes.Clear(); if (Exemple.Actif) { Etapes.AddRange(Exemple.Etapes()); return; } int perdus = _s.MotsPerdus;
        Etapes.Add(new("mue", "Mue", (perdus > 0 ? $"Le dictionnaire de l'explorateur est abîmé : {perdus} propriétés illisibles. " : "") + "Relance l'explorateur, la barre des tâches et le menu Démarrer, puis rouvre tes dossiers.", false, true, () =>
        {
            Dictionnaire.RecreerDossier(); var sain = Dictionnaire.Sain(); var r = Mue.Faire(sain == Dictionnaire.Ordinaire ? null : sain); if (!r.Ok) throw new InvalidOperationException("La barre des tâches tarde à revenir."); int reste = r.DictionnaireNeuf ? Dictionnaire.PerdusBureau() : 0;
            return $"Bureau neuf en {Fmt.N(r.Secondes)} s" + (r.Dossiers > 0 ? $", {Fmt.Plural(r.Dossiers, "dossier rouvert", "dossiers rouverts")}" : "") + (r.DictionnaireNeuf ? reste == 0 ? ", dictionnaire réparé" : $", dictionnaire réparé sauf {reste} mots" : "") + ".";
        }));
        foreach (var f in _s.Fuites.Where(f => !f.Memoire && Spectres.Relancable(f)).Take(4))
        {
            var g = f; bool service = g.Service != null, bt = g.Bluetooth; var nom = g.Affiche;
            // Une appli de l'utilisateur n'est jamais relancée sans qu'il l'ait cochée
            Etapes.Add(new("spectre:" + g.Pid, "Spectres : " + nom, $"{(service ? "Ce service" : "Cette appli")} {g.Constat}. " + (service ? "Il repart en une seconde" + (bt ? ", le Bluetooth se coupe pendant ce temps." : ".") : "Elle va se fermer puis se rouvrir."), service, service && !bt, () => { var (ok, rendu, msg) = Spectres.Relancer(g, _e.Procs); if (!ok) throw new InvalidOperationException(msg); _s.Compter("poignees", rendu); return $"{msg} {rendu:N0} poignées rendues."; }));
        }
        Etapes.Add(new("maree", "Marée", "Les applis qui dorment rendent la mémoire qu'elles n'utilisent plus.", false, true, () => { var (o, n) = _s.Maree.Descendre(_e.Procs.Current, _s.Garder(), _s.Session, Systemes.Maintenant, 60); if (Native.IsAdmin) { Memoire.EcrireEnAttente(); Memoire.JeterReserveBasse(); } _s.Compter("maree", o); return n == 0 ? "Rien à rendre : tout ce qui est ouvert travaille." : $"{Fmt.Bytes(o)} rendus par {Fmt.Plural(n, "programme", "programmes")}."; }));
        Etapes.Add(new("fusion", "Fusion", "Réunit les morceaux de mémoire identiques d'une appli à l'autre.", true, true, () => { long o = Fusion.Lancer(); _s.Compter("fusion", o); return o == 0 ? "Aucun doublon trouvé." : $"{Fmt.Bytes(o)} de doublons réunis."; }));
        if (Memoire.Lire().PartEngagee > 74) Etapes.Add(new("digue", "Digue", "Repousse la limite à partir de laquelle Windows refuse de la mémoire aux programmes.", true, true, () => { long o = Digue.Relever(74); _s.Vigie.Oublier(); _s.Compter("digue", o); return o == 0 ? "La marge est déjà bonne, ou le disque manque de place." : $"Limite repoussée de {Fmt.Bytes(o)}."; }));
        Etapes.Add(new("metronome", "Métronome", "Remet au pas les programmes de fond qui réveillent le processeur pour rien.", false, true, () => { _e.Planner.OublierSourdine(); return $"{Fmt.Plural(_s.EnSourdine, "programme remis", "programmes remis")} au pas."; }));
        Etapes.Add(new("reseau", "Réseau", "Oublie les anciennes adresses de sites.", false, true, () => { Native.DnsFlushResolverCache(); return "Adresses oubliées."; }));
    }

    public Bilan Mesurer()
    {
        var m = Memoire.Lire(); int perdus = Dictionnaire.PerdusBureau(); var u = _s.CalculerUsure(m, perdus);
        return new() { Quand = DateTime.Now, Engagee = m.Engagee, Limite = m.Limite, Disponible = m.Disponible, Poignees = m.Poignees, Noyau = m.NoyauFixe + m.NoyauPagine, MotsPerdus = perdus, Lancement = Reflexe(), Reponse = Fenetres.Reponse(), Usure = u.Note, Reveils = _e.Procs.Current.Values.Sum(p => p.Reveils) };
    }
    /// <summary>Temps pour lancer puis fermer un programme minuscule : le réflexe du PC.</summary>
    public static double Reflexe(int fois = 7)
    {
        var l = new List<double>(); var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe"); for (int i = 0; i < fois; i++) { long t = Stopwatch.GetTimestamp(); using var p = Process.Start(new ProcessStartInfo(cmd, "/d /c exit") { UseShellExecute = false, CreateNoWindow = true })!; p.WaitForExit(5000); l.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds); } l.Sort(); return l[l.Count / 2];
    }

    public async Task Lancer()
    {
        if (EnCours) return; EnCours = true; Apres = null; try
        {
            foreach (var x in Etapes) { x.Etat = EtatEtape.Attente; x.Resultat = ""; } if (Exemple.Actif) { await Jouer(); return; } Avant = null; Change?.Invoke(); Avant = await Task.Run(Mesurer); Change?.Invoke();
            foreach (var x in Etapes)
            {
                if (!x.Choisie) { x.Etat = EtatEtape.Passee; x.Resultat = "Laissé de côté."; Change?.Invoke(); continue; } if (x.Admin && !Native.IsAdmin) { x.Etat = EtatEtape.Passee; x.Resultat = "Demande les droits administrateur."; Change?.Invoke(); continue; }
                x.Etat = EtatEtape.EnCours; Change?.Invoke(); var c = Stopwatch.StartNew(); try { x.Resultat = await Task.Run(x.Faire); x.Etat = EtatEtape.Faite; } catch (UnauthorizedAccessException) { x.Etat = EtatEtape.Passee; x.Resultat = "Demande les droits administrateur."; } catch (Exception e) { x.Etat = EtatEtape.Ratee; x.Resultat = e.Message; Log.Write($"Renaissance, {x.Id} : {e}"); }
                Log.Write($"Renaissance, {x.Id} : {x.Resultat}"); if (c.ElapsedMilliseconds < 350) await Task.Delay(350 - (int)c.ElapsedMilliseconds); Change?.Invoke();
            }
            await Task.Delay(1500); Apres = await Task.Run(() => { _e.Procs.Refresh(); return Mesurer(); });
            _s.Compter("renaissances", 1); _s.DerniereRenaissance(Avant!, Apres); _e.Say("Renaissance terminée, le PC repart à neuf", "");
        }
        finally { EnCours = false; Change?.Invoke(); }
    }
    async Task Jouer() { Avant = Exemple.AvantRenaissance; Change?.Invoke(); foreach (var x in Etapes) { x.Etat = EtatEtape.EnCours; Change?.Invoke(); await Task.Delay(260); x.Resultat = await Task.Run(x.Faire); x.Etat = EtatEtape.Faite; Change?.Invoke(); } Apres = Exemple.ApresRenaissance; Avant.Quand = Apres.Quand = DateTime.Now; _s.DerniereRenaissance(Avant, Apres); }
}
