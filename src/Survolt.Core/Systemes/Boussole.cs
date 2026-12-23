using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>Plan du processeur : un cœur physique par ligne, son bloc de cache, son rang pour Windows, sa vitesse et le temps qu'il met à parler aux autres.</summary>
public sealed class CarteCoeurs
{
    public string Processeur { get; set; } = ""; public DateTime Quand { get; set; }
    public int[] Coeurs { get; set; } = []; public int[] Blocs { get; set; } = []; public int[] Rangs { get; set; } = []; public bool[] Fond { get; set; } = [];
    /// <summary>Millisecondes pour un même petit calcul. Moins, c'est mieux.</summary>
    public double[] Vitesse { get; set; } = [];
    /// <summary>Nanosecondes d'un aller-retour entre deux cœurs.</summary>
    public double[][] Trajets { get; set; } = [];

    public double Voisins => Moyenne((i, j) => Blocs[i] == Blocs[j]); public double Eloignes => Moyenne((i, j) => Blocs[i] != Blocs[j]);
    double Moyenne(Func<int, int, bool> f) { double s = 0; int n = 0; for (int i = 0; i < Trajets.Length; i++) for (int j = 0; j < Trajets.Length; j++) if (i != j && Trajets[i][j] > 0 && f(i, j)) { s += Trajets[i][j]; n++; } return n == 0 ? 0 : s / n; }
}

/// <summary>
/// Boussole : deux cœurs du même processeur ne se valent pas. Certains montent plus haut, et deux cœurs éloignés mettent plus du double
/// de temps à se passer une information. La boussole mesure tout cela une fois, puis range le fond du côté le plus lent.
/// </summary>
public static class Boussole
{
    [DllImport("kernel32.dll")] static extern IntPtr SetThreadAffinityMask(IntPtr h, IntPtr m); [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread(); [DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr h, int p);
    const string Fichier = "boussole.json"; static CarteCoeurs? _carte; static readonly Lock Verrou = new();
    /// <summary>La carte déjà mesurée sur ce processeur, sans rien lancer.</summary>
    public static CarteCoeurs? Connue { get { if (Exemple.Actif) return Exemple.Carte; lock (Verrou) { if (_carte == null && Store.Load<CarteCoeurs>(Fichier) is { Coeurs.Length: > 0 } c && c.Processeur == Machine.Current.Cpu) _carte = c; return _carte; } } }

    static void Sur(int logique, Action a) { var t = new Thread(() => { SetThreadAffinityMask(GetCurrentThread(), (IntPtr)(1L << logique)); SetThreadPriority(GetCurrentThread(), 2); Thread.Sleep(1); a(); }) { IsBackground = true }; t.Start(); t.Join(); }
    static double Calcul() { long t = Stopwatch.GetTimestamp(); double x = 1.0001; for (int i = 0; i < 1_500_000; i++) x = x * 1.0000001 + 1e-9; GC.KeepAlive(x); return Stopwatch.GetElapsedTime(t).TotalMilliseconds; }

    public static CarteCoeurs Mesurer(IProgress<double>? p = null)
    {
        var l = CpuTopology.Sets.Where(s => s.Logical < 64).GroupBy(s => s.Core).Select(g => g.MinBy(s => s.Logical)!).OrderBy(s => s.Logical).Take(16).ToList(); int n = l.Count; var fond = CpuTopology.BackgroundLane(CpuTopology.Sets);
        var c = new CarteCoeurs { Processeur = Machine.Current.Cpu, Quand = DateTime.Now, Coeurs = l.Select(s => s.Core).ToArray(), Blocs = l.Select(s => s.Cache).ToArray(), Rangs = l.Select(s => s.Rang).ToArray(), Fond = l.Select(s => fond.Contains(s.Id)).ToArray(), Vitesse = new double[n], Trajets = l.Select(_ => new double[n]).ToArray() };
        // Le meilleur de plusieurs essais : ce que le cœur sait faire, pas ce que les autres programmes lui laissent
        for (int i = 0; i < n; i++) { double m = double.MaxValue; Sur(l[i].Logical, () => { for (int k = 0; k < 8; k++) m = Math.Min(m, Calcul()); }); c.Vitesse[i] = m; }
        int fait = 0, total = Math.Max(1, n * (n - 1) / 2); for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++) { c.Trajets[i][j] = c.Trajets[j][i] = Trajet(l[i].Logical, l[j].Logical); p?.Report(++fait / (double)total); }
        lock (Verrou) { _carte = c; Store.Save(Fichier, c); } return c;
    }

    /// <summary>Deux fils se renvoient un nombre sur la même ligne de mémoire. Un autre programme peut occuper un des deux cœurs : la partie a une durée limitée.</summary>
    static unsafe double Trajet(int a, int b)
    {
        long* m = (long*)NativeMemory.AlignedAlloc(256, 128); m[0] = 0; bool fini = false; double mieux = double.MaxValue; try
        {
            var autre = new Thread(() => { SetThreadAffinityMask(GetCurrentThread(), (IntPtr)(1L << b)); SetThreadPriority(GetCurrentThread(), 2); long k = 1; while (!Volatile.Read(ref fini)) if (Volatile.Read(ref m[0]) == k) { Volatile.Write(ref m[0], k + 1); k += 2; } }) { IsBackground = true }; autre.Start();
            Sur(a, () =>
            {
                long k = 0, fin = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 25; for (int r = 0; r < 12 && Stopwatch.GetTimestamp() < fin; r++) { long t = Stopwatch.GetTimestamp(); bool bon = true; for (int i = 0; i < 400 && bon; i++) { Volatile.Write(ref m[0], k + 1); k += 2; int tours = 0; while (Volatile.Read(ref m[0]) != k) if (++tours > 2000 && Stopwatch.GetTimestamp() > fin) { bon = false; break; } } if (bon) mieux = Math.Min(mieux, Stopwatch.GetElapsedTime(t).TotalNanoseconds / 400); }
            }); Volatile.Write(ref fini, true); autre.Join();
        } finally { NativeMemory.AlignedFree(m); }
        return mieux == double.MaxValue ? 0 : mieux;
    }

    /// <summary>« 9 à 16 » plutôt qu'une liste.</summary>
    public static string Noms(IEnumerable<int> rangs)
    {
        var l = rangs.Order().ToList(); var o = new List<string>(); for (int i = 0; i < l.Count;) { int j = i; while (j + 1 < l.Count && l[j + 1] == l[j] + 1) j++; o.Add(j == i ? $"{l[i] + 1}" : $"{l[i] + 1} à {l[j] + 1}"); i = j + 1; } return string.Join(", ", o);
    }
    public static string Resumer(CarteCoeurs c)
    {
        var f = Enumerable.Range(0, c.Fond.Length).Where(i => c.Fond[i]).ToList(); var fin = f.Count == 0 ? "Ce processeur est trop petit pour réserver des cœurs." : $"Le fond va sur les cœurs {Noms(f)}, les autres restent à toi.";
        return (c.Eloignes > c.Voisins * 1.3 ? $"Deux cœurs voisins se répondent en {c.Voisins:0} milliardièmes de seconde, deux cœurs éloignés en {c.Eloignes:0}. " : "") + fin;
    }
}
