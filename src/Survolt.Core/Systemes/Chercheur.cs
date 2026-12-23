using System.Diagnostics;

namespace Survolt.Core;

/// <summary>Ce que le chercheur sait allumer ou couper pour un jeu, sans que rien ne se voie à l'écran.</summary>
public enum Levier { Coeurs, Bloc, Plan, Priorite }
public readonly record struct Leviers(bool Coeurs = true, bool Bloc = false, bool Plan = true, bool Priorite = true)
{
    public static readonly Leviers Defaut = new(true, false, true, true);
    public bool Lire(Levier l) => l switch { Levier.Coeurs => Coeurs, Levier.Bloc => Bloc, Levier.Plan => Plan, _ => Priorite };
    public Leviers Avec(Levier l, bool on) => l switch { Levier.Coeurs => this with { Coeurs = on }, Levier.Bloc => this with { Bloc = on }, Levier.Plan => this with { Plan = on }, _ => this with { Priorite = on } };
}
public enum Conclusion { EnCours, Mieux, MoinsBien, Egal }
public sealed class CahierJeu { public string Nom { get; set; } = ""; public Dictionary<Levier, List<double>> Essais { get; set; } = new(); }

/// <summary>
/// Chercheur : un même réglage aide un jeu et en gêne un autre. Pendant que tu joues, il essaie un levier à la fois, coupé, allumé, allumé, coupé,
/// et compte les images. Il ne garde que ce qui se répète assez souvent pour ne plus être un hasard. Ses conclusions sont propres à chaque jeu.
/// </summary>
public sealed class Chercheur
{
    const string Fichier = "chercheur.json"; public const double Fenetre = 9, Pose = 2, Pause = 45, Echauffement = 180; public const int Minimum = 6, Maximum = 24;
    static readonly bool[] Ordre = [false, true, true, false];
    readonly Dictionary<string, CahierJeu> _c; readonly bool _garder; readonly Lock _l = new();
    string? _jeu; double _debut, _reprise; Levier? _levier; int _rang; double _phase; long _marque; bool _compte, _miroir; readonly List<(bool on, double v)> _mesures = [];
    public Chercheur() : this(Store.Load<Dictionary<string, CahierJeu>>(Fichier), true) { }
    public Chercheur(Dictionary<string, CahierJeu> c, bool garder = false) { _c = c; _garder = garder; }
    public Levier? EnEssai => _levier; public int Total { get { lock (_l) return _c.Values.Sum(c => c.Essais.Values.Sum(l => l.Count)); } }

    /// <summary>Un écart ne compte que s'il dépasse trois fois l'incertitude de sa moyenne, et s'il vaut la peine.</summary>
    public static Conclusion Conclure(IReadOnlyList<double> l)
    {
        if (l.Count < Minimum) return Conclusion.EnCours; double m = l.Average(), e = Stats.StdDev(l.ToList()) / Math.Sqrt(l.Count); if (Math.Abs(m) > .008 && Math.Abs(m) > 3 * Math.Max(e, .0015)) return m > 0 ? Conclusion.Mieux : Conclusion.MoinsBien; return l.Count >= Maximum ? Conclusion.Egal : Conclusion.EnCours;
    }
    /// <summary>Les leviers à tenir pour ce jeu : ceux d'origine, sauf preuve du contraire.</summary>
    public Leviers Pour(string jeu)
    {
        var r = Leviers.Defaut; lock (_l) if (_c.TryGetValue(jeu, out var c)) foreach (var (l, e) in c.Essais) r = Conclure(e) switch { Conclusion.Mieux => r.Avec(l, true), Conclusion.MoinsBien => r.Avec(l, false), _ => r }; return r;
    }
    Levier? Choisir(string jeu, Func<Levier, bool> possible) { lock (_l) { var c = _c.GetValueOrDefault(jeu); return Enum.GetValues<Levier>().Where(possible).Select(l => ((Levier?)l, n: c?.Essais.GetValueOrDefault(l) is { } e ? Conclure(e) == Conclusion.EnCours ? e.Count : int.MaxValue : 0)).Where(x => x.n < int.MaxValue).OrderBy(x => x.n).FirstOrDefault().Item1; } }

    /// <summary>Un battement. « images » donne la cadence réelle depuis une marque, ou zéro si elle n'est pas mesurable.</summary>
    public Leviers Battre(double t, string? jeu, string nom, bool propice, Func<Levier, bool> possible, Func<long, double> images)
    {
        if (jeu == null) { Oublier(); _jeu = null; return Leviers.Defaut; }
        if (jeu != _jeu) { Oublier(); _jeu = jeu; _debut = t; _reprise = t + Echauffement; } var bases = Pour(jeu);
        if (!propice) { Oublier(); _reprise = Math.Max(_reprise, t + 20); return bases; }
        if (_levier == null) { if (t < _reprise || Choisir(jeu, possible) is not { } l) return bases; _levier = l; _rang = 0; _mesures.Clear(); _miroir = !_miroir; _phase = t; _compte = false; }
        var lev = _levier.Value; bool on = Ordre[_rang] ^ _miroir;
        if (!_compte && t - _phase >= Pose) { _compte = true; _marque = Stopwatch.GetTimestamp(); _phase = t; }
        else if (_compte && t - _phase >= Fenetre)
        {
            double v = images(_marque); if (v < 10) { Oublier(); _reprise = t + Pause; return bases; } _mesures.Add((on, v)); _compte = false; _phase = t;
            if (++_rang == Ordre.Length) { Finir(jeu, nom, lev); _levier = null; _reprise = t + Pause; return Pour(jeu); } on = Ordre[_rang] ^ _miroir;
        }
        return bases.Avec(lev, on);
    }
    void Finir(string jeu, string nom, Levier l)
    {
        var a = _mesures.Where(x => !x.on).Select(x => x.v).ToList(); var b = _mesures.Where(x => x.on).Select(x => x.v).ToList(); _mesures.Clear();
        // La scène a changé pendant l'essai : il ne dit rien du levier
        if (a.Max() / a.Min() > 1.3 || b.Max() / b.Min() > 1.3) return; lock (_l) { if (!_c.TryGetValue(jeu, out var c)) _c[jeu] = c = new() { Nom = nom }; c.Nom = nom; if (!c.Essais.TryGetValue(l, out var e)) c.Essais[l] = e = []; e.Add(Math.Log(Math.Sqrt(b[0] * b[1]) / Math.Sqrt(a[0] * a[1]))); if (_garder) Store.Save(Fichier, _c); }
    }
    void Oublier() { _levier = null; _mesures.Clear(); _compte = false; }

    public static string Nom(Levier l) => l switch { Levier.Coeurs => "Réserver des cœurs au jeu", Levier.Bloc => "Garder le jeu sur un seul bloc du processeur", Levier.Plan => "Le plan pleine puissance", _ => "Passer le jeu devant les autres" };
    /// <summary>Ce qui est établi, jeu par jeu.</summary>
    public List<(string jeu, string constat, Conclusion c, int n)> Trouvailles()
    {
        if (Exemple.Actif) return Exemple.Trouvailles();
        lock (_l) return _c.Values.SelectMany(c => c.Essais.Select(e => (c.Nom, e.Key, Conclure(e.Value), e.Value.Count, m: (Math.Exp(e.Value.DefaultIfEmpty().Average()) - 1) * 100))).OrderBy(x => x.Item3 == Conclusion.EnCours).ThenByDescending(x => Math.Abs(x.m)).Select(x => (x.Nom, x.Item3 switch
        {
            Conclusion.Mieux => $"{Nom(x.Key)} : {Fmt.N(x.m, "0.0")} % d'images en plus. Gardé.", Conclusion.MoinsBien => $"{Nom(x.Key)} : {Fmt.N(-x.m, "0.0")} % d'images en moins. Coupé pour ce jeu.",
            Conclusion.Egal => $"{Nom(x.Key)} : aucune différence.", _ => $"{Nom(x.Key)} : {Fmt.Plural(x.Count, "essai", "essais")}, pas encore de réponse.",
        }, x.Item3, x.Count)).ToList();
    }
}
