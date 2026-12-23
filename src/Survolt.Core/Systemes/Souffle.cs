namespace Survolt.Core;

public sealed class JourChaud { public DateTime Jour { get; set; } public double Degres { get; set; } public int N { get; set; } }

/// <summary>
/// Souffle : une carte graphique s'encrasse si lentement que personne ne le voit. Le souffle note la température atteinte à effort égal,
/// jour après jour. Quand le même effort chauffe nettement plus qu'avant, c'est la poussière ou la pâte, et il le dit avant la panne.
/// </summary>
public sealed class Souffle
{
    const string Fichier = "souffle.json"; public const double Alerte = 7; const int Fenetre = 75;
    /// <summary>Par tranche de 20 watts, un relevé par jour.</summary>
    readonly Dictionary<int, List<JourChaud>> _h; readonly Queue<(double w, double c)> _q = new(); double _sauve; bool _change; readonly Lock _l = new();
    public double SecondesBridees { get; private set; } public double SecondesProcesseurBride { get; private set; }
    public Souffle() => _h = Store.Load<Dictionary<int, List<JourChaud>>>(Fichier);
    public Souffle(Dictionary<int, List<JourChaud>> h) => _h = h;

    /// <summary>L'effort et la température n'ont plus bougé depuis plus d'une minute : le relevé veut dire quelque chose.</summary>
    public static bool Stable(IReadOnlyCollection<(double w, double c)> q)
    {
        if (q.Count < Fenetre) return false; double m = q.Average(x => x.w); if (m < 25) return false; double e = Math.Sqrt(q.Average(x => (x.w - m) * (x.w - m))); var c = q.Select(x => x.c).ToList(); return e < m * .1 && Math.Abs(c.TakeLast(15).Average() - c.Take(15).Average()) < 1.2;
    }
    public void Battre(double t, Sample s, DateTime jour)
    {
        if (s.Gpu.ThermalThrottle) SecondesBridees++; if (s.CpuLimite is > 0 and < 99) SecondesProcesseurBride++; if (s.Gpu.Watts <= 0 || s.Gpu.Temp <= 0) return; _q.Enqueue((s.Gpu.Watts, s.Gpu.Temp)); while (_q.Count > Fenetre) _q.Dequeue();
        if (Stable(_q)) { Noter(_q.Average(x => x.w), _q.TakeLast(15).Average(x => x.c), jour); _q.Clear(); }
        if (_change && t - _sauve > 120) { _sauve = t; Sauver(); }
    }
    public void Noter(double watts, double degres, DateTime jour)
    {
        lock (_l) { int k = (int)Math.Round(watts / 20) * 20; if (!_h.TryGetValue(k, out var l)) _h[k] = l = []; var j = l.LastOrDefault(); if (j == null || j.Jour != jour.Date) l.Add(j = new() { Jour = jour.Date }); j.Degres = (j.Degres * j.N + degres) / (j.N + 1); j.N++; while (l.Count > 400) l.RemoveAt(l.Count / 2); _change = true; }
    }
    public void Sauver() { lock (_l) { if (!_change) return; Store.Save(Fichier, _h); _change = false; } }

    /// <summary>Degrés gagnés à effort égal entre les premiers jours et les derniers. Rien tant que deux semaines ne sont pas passées.</summary>
    public (double degres, int jours)? Derive()
    {
        lock (_l)
        {
            var d = new List<double>(); int jours = 0; foreach (var l in _h.Values) { if (l.Count < 6 || (l[^1].Jour - l[0].Jour).TotalDays < 14) continue; int n = Math.Min(5, l.Count / 2); d.Add(Stats.Median(l.TakeLast(n).Select(x => x.Degres)) - Stats.Median(l.Take(n).Select(x => x.Degres))); jours = Math.Max(jours, (int)(l[^1].Jour - l[0].Jour).TotalDays); }
            return d.Count == 0 ? null : (d.Average(), jours);
        }
    }
    /// <summary>Le palier le plus haut déjà vu : ce que donne la carte quand elle travaille vraiment.</summary>
    public (int watts, double degres)? Effort() { lock (_l) return _h.Count == 0 ? null : (_h.Keys.Max(), _h[_h.Keys.Max()][^1].Degres); }
    public int Releves { get { lock (_l) return _h.Values.Sum(l => l.Sum(x => x.N)); } }
}
