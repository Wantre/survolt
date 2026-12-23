using System.Diagnostics;

namespace Survolt.Tests;

public static class Examen
{
    sealed class Faux(Dictionary<string, bool> e) : Tweak { protected override bool IsOn() => e[Id]; protected override void On(Journal j) => e[Id] = true; protected override void OffDefault(Journal j) => e[Id] = false; }
    static Repere R(double v, double ecart = .02, bool plus = true, string id = "x") => new() { Id = id, Valeur = v, Ecart = ecart, PlusEstMieux = plus };
    [Test("Diagnostic : un gain n'est annoncé que s'il dépasse le bruit")]
    public static void Verdicts()
    {
        T.Egal(Verdict.Mieux, Repere.Juger(R(100), R(120))); T.Egal(Verdict.MoinsBien, Repere.Juger(R(100), R(80))); T.Egal(Verdict.Mieux, Repere.Juger(R(40, .02, false), R(30, .02, false))); T.Egal(Verdict.Pareil, Repere.Juger(R(100), R(105)), "sous le seuil"); T.Egal(Verdict.Pareil, Repere.Juger(R(100, .1), R(118, .1)), "bruit");
        T.Egal(Verdict.PasComparable, Repere.Juger(R(100, .7), R(300))); T.Egal(Verdict.PasComparable, Repere.Juger(null, R(1))); T.Egal(Verdict.PasComparable, Repere.Juger(R(100), R(120, .02, true, "y")));
    }
    [Test("Diagnostic : douze domaines, chaque point trouve sa place, les notes restent justes")]
    public static void Domaines()
    {
        T.Egal(12, Diagnostic.Liste.Length); var ids = Diagnostic.Liste.Select(x => x.id).ToHashSet(); foreach (var c in Catalogue.Categories) T.Vrai(ids.Contains(Diagnostic.DomaineDuReglage(c)), c); foreach (var i in new[] { "fuite:x", "disque:erreurs", "hz:1", "inconnu", "coupures", "cable", "gpu:fond", "admin:auto" }) T.Vrai(ids.Contains(Diagnostic.DomaineDe(i)), i); T.Egal("jeux", Diagnostic.DomaineDe("hz:DISPLAY1"));
        T.Egal(100, Diagnostic.Noter([], 0)); T.Egal(100, Diagnostic.Noter([Gravite.Bon], 0)); T.Vrai(Diagnostic.Noter([Gravite.Grave], 0) < Diagnostic.Noter([Gravite.Attention, Gravite.Info], 2), "gravité"); T.Vrai(Diagnostic.Noter([], 40) >= 80, "des réglages en attente ne sont pas une panne"); T.Egal(5, Diagnostic.Noter(Enumerable.Repeat(Gravite.Grave, 9), 0));
    }
    [Test("Diagnostic : examen complet de ce PC", Reel = true)]
    public static string Complet()
    {
        using var e = new Engine(); e.Monitor.Attendre(); for (int i = 0; i < 4; i++) { e.Monitor.Tick(); e.Procs.Refresh(); Thread.Sleep(500); } e.Games.Scan(); var s = Stopwatch.StartNew(); var l = e.Diagnostic.Examiner(); T.Egal(12, l.Count); foreach (var d in l) { T.Vrai(d.Faits.Count > 0, d.Nom + " sans aucun fait"); T.Vrai(d.Note is >= 5 and <= 100 && d.Phrase.Length > 0, d.Nom); }
        return $"{s.Elapsed.TotalSeconds:0.0} s, note {e.Diagnostic.Note}\n" + string.Join("\n", l.Select(d => $"   {d.Note,3} {d.Nom} : {d.Phrase}\n" + string.Join("\n", d.Faits.Select(f => $"         {f.quoi} : {f.valeur}").Concat(d.Points.Select(p => $"         [{p.Gravite}] {p.Titre}")))));
    }
    [Test("Diagnostic : mesures de référence de ce PC", Reel = true)]
    public static string References()
    {
        using var e = new Engine(); var s = Stopwatch.StartNew(); e.Diagnostic.Referencer(); var a = e.Diagnostic.Carnet.Depart.ToDictionary(x => x.Key, x => x.Value); double t = s.Elapsed.TotalSeconds; e.Diagnostic.Referencer(); T.Vrai(a.Count >= 6, "mesures manquantes : " + string.Join(", ", Diagnostic.Mesurables.Except(a.Keys))); T.Egal(a["processeur"].Valeur, e.Diagnostic.Carnet.Depart["processeur"].Valeur, "départ écrasé");
        return $"{t:0} s\n" + string.Join("\n", a.Values.Select(r => $"         {r.Nom} : {r.Texte} (±{r.Ecart * 100:0} %), puis {e.Diagnostic.Carnet.Dernier[r.Id].Texte} : {Repere.Juger(r, e.Diagnostic.Carnet.Dernier[r.Id])}"));
    }
    [Test("Diagnostic : une étape qui ralentit est annulée, une étape utile est gardée")]
    public static void Parcours()
    {
        var avant = Store.Dir; var d = Path.Combine(Path.GetTempPath(), "survolt-parcours-" + Environment.ProcessId); Store.Dir = d; try
        {
            using var e = new Engine(); var etat = new Dictionary<string, bool>(); Tweak F(string id) { etat[id] = false; return new Faux(etat) { Id = id, Categorie = "Jeux", Titre = id, Effet = "" }; }
            var l = new List<Diagnostic.Travail> { new("processeur", "utile", "utile", [F("a")]), new("processeur", "nuisible", "nuisible", [F("b"), F("c")]), new("processeur", "neutre", "neutre", [F("d")]), new("processeur", "hoquet", "hoquet", [F("e")]), new("processeur", "vide", "vide", []) }; int hoquet = 0;
            var r = e.Diagnostic.Optimiser(null, l, m => R(m switch { "utile" => etat["a"] ? 130 : 100, "nuisible" => etat["b"] ? 70 : 100, "hoquet" => ++hoquet == 2 ? 60 : 100, _ => 100 }), 1); T.Egal("Mieux,MoinsBien,Pareil,Pareil", string.Join(",", r.Select(x => x.Verdict))); T.Vrai(etat["a"] && !etat["b"] && !etat["c"] && etat["d"] && etat["e"], "réglages : " + string.Join(" ", etat)); T.Vrai(r[1].Annulee && !r[3].Annulee, "annulation"); T.Vrai(!e.Suspended, "pilote resté suspendu"); T.Egal(4, Store.Load<CarnetDiagnostic>("diagnostic.json").Etapes.Count);
        } finally { Store.Dir = avant; Directory.Delete(d, true); }
    }
}
