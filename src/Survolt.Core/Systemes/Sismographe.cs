using System.Diagnostics;

namespace Survolt.Core;

public sealed record Secousse(DateTime Quand, double Ms, string Cause, string Qui);

/// <summary>
/// Sismographe : un fil d'exécution se réveille cent fois par seconde et regarde s'il est à l'heure. Quand il est en retard,
/// c'est que tout le PC a bronché. Survolt compare alors ce qui vient de se passer et nomme le responsable.
/// </summary>
public sealed unsafe class Sismographe : IDisposable
{
    public const double Seuil = 40, Pas = 10;
    readonly Thread _t; volatile bool _fin, _veille; readonly List<Secousse> _l = []; long _debut = Stopwatch.GetTimestamp(); double _ecoute; readonly ProcessTable _table = new();
    public Sismographe() { _t = new Thread(Boucle) { IsBackground = true, Name = "Sismographe" }; _t.Start(); }
    /// <summary>Personne devant l'écran : on arrête d'écouter.</summary>
    public bool Veille { get => _veille; set => _veille = value; }
    public Secousse[] Dernieres { get { lock (_l) return _l.ToArray(); } }
    public double HeuresEcoutees => _ecoute / 3600;
    public double ParHeure { get { lock (_l) return _ecoute < 60 ? 0 : _l.Count(s => (DateTime.Now - s.Quand).TotalHours < 1) / Math.Min(1, _ecoute / 3600); } }

    readonly record struct Compteurs(long Interruptions, long Lectures, long[] Coeurs);
    static Compteurs Lire()
    {
        int n = Math.Min(256, Environment.ProcessorCount); long* c = stackalloc long[6 * n]; long pire = 0; var d = new long[n]; if (Native.NtQuerySystemInformation(8, c, 48 * n, out _) == 0) for (int i = 0; i < n; i++) { d[i] = c[i * 6 + 3] + c[i * 6 + 4]; pire += d[i]; }
        byte* p = stackalloc byte[512]; long pages = Native.NtQuerySystemInformation(2, p, 512, out _) == 0 ? *(uint*)(p + 80) : 0; return new(pire, pages, d);
    }

    void Boucle()
    {
        var h = Native.CreateWaitableTimerExW(0, null, 2, 0x1F0003); if (h == IntPtr.Zero) h = Native.CreateWaitableTimerExW(0, null, 0, 0x1F0003); long photo = 0, derniere = 0; Compteurs avant = default;
        while (!_fin)
        {
            if (_veille) { Thread.Sleep(500); photo = 0; continue; }
            long t = Stopwatch.GetTimestamp(); if (photo == 0 || Stopwatch.GetElapsedTime(photo, t).TotalSeconds > 1) { _table.Refresh(); avant = Lire(); photo = t = Stopwatch.GetTimestamp(); }
            long due = -(long)(Pas * 10000); Native.SetWaitableTimer(h, ref due, 0, 0, 0, false); Native.WaitForSingleObject(h, 2000); double ms = Stopwatch.GetElapsedTime(t).TotalMilliseconds; _ecoute += ms / 1000; if (ms - Pas < Seuil || ms > 1900) continue;
            // Une seule secousse par demi-seconde : les répliques ont la même cause
            if (derniere != 0 && Stopwatch.GetElapsedTime(derniere).TotalSeconds < .5) continue; derniere = Stopwatch.GetTimestamp();
            var procs = _table.Refresh(); var apres = Lire(); double fen = Stopwatch.GetElapsedTime(photo).TotalSeconds; photo = 0; double coeur = 0; for (int i = 0; i < apres.Coeurs.Length && i < (avant.Coeurs?.Length ?? 0); i++) coeur = Math.Max(coeur, (apres.Coeurs[i] - avant.Coeurs![i]) / (fen * 1e7));
            var (cause, qui) = Juger(ms - Pas, coeur, (apres.Lectures - avant.Lectures) / fen, procs.Values); lock (_l) { _l.Insert(0, new(DateTime.Now, ms - Pas, cause, qui)); if (_l.Count > 400) _l.RemoveAt(400); }
        }
        Native.CloseHandle(h);
    }

    /// <summary>Cherche la cause la plus probable : un pilote qui bloque un cœur, la mémoire relue sur le disque, ou un programme qui prend tout.</summary>
    public static (string cause, string qui) Juger(double ms, double interruptions, double lectures, IEnumerable<ProcInfo> procs)
    {
        if (interruptions > .35) return ("Un pilote a bloqué un cœur du processeur", "Pilote"); var l = procs.Where(p => p.Pid > 4).ToList(); var top = l.MaxBy(p => p.Cpu); double tout = l.Sum(p => p.Cpu); var disque = l.MaxBy(p => p.IoBytesPerSec);
        if (lectures > 2500 && tout < 85) return ("Windows relisait de la mémoire rangée sur le disque", disque is { IoBytesPerSec: > 20e6 } ? disque.Name : "Mémoire");
        if (tout > 88 && top != null) return ("Le processeur était plein", top.Name); if (disque is { IoBytesPerSec: > 150e6 }) return ("Le disque était saturé", disque.Name); if (top is { Cpu: > 12 }) return ("Pic soudain", top.Name); return ("Cause non visible depuis ici", "Inconnu");
    }

    /// <summary>Les responsables les plus fréquents sur une heure.</summary>
    public List<(string qui, int fois, double pire, string cause)> Coupables() { lock (_l) return _l.Where(s => (DateTime.Now - s.Quand).TotalHours < 1).GroupBy(s => s.Qui).Select(g => (g.Key, g.Count(), g.Max(s => s.Ms), g.GroupBy(s => s.Cause).MaxBy(c => c.Count())!.Key)).OrderByDescending(x => x.Item2).ToList(); }
    public void Dispose() { _fin = true; _t.Join(2500); }
}
