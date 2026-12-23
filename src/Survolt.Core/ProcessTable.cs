using System.Runtime.InteropServices;

namespace Survolt.Core;

public sealed class ProcInfo
{
    public int Pid, Parent, Session, Threads;
    public string Name = "";
    public long Created;
    /// <summary>Part du processeur entier, 0 à 100.</summary>
    public double Cpu;
    /// <summary>Moyenne glissante d'environ 10 s.</summary>
    public double CpuAvg;
    public long WorkingSet, PrivateSet;
    public double IoBytesPerSec;
    /// <summary>Poignées ouvertes, mémoire promise par Windows, réveils par seconde.</summary>
    public int Poignees; public long Engage; public double Reveils;
    /// <summary>Dernier instant d'activité réelle, en secondes de l'horloge du moteur.</summary>
    public double ActifA;
    public string? Path;
    internal long CpuTicks, IoTotal, Bascules;
    public (int, long) Key => (Pid, Created);
    public string Exe => Name + ".exe";
}

/// <summary>Photo de tous les processus en un seul appel système (bien plus léger que Process.GetProcesses).</summary>
public sealed unsafe class ProcessTable
{
    readonly int _cores = Environment.ProcessorCount;
    byte[] _buf = new byte[1 << 20];
    Dictionary<int, ProcInfo> _prev = new();
    long _prevStamp;

    public IReadOnlyDictionary<int, ProcInfo> Current => _prev;

    public IReadOnlyDictionary<int, ProcInfo> Refresh()
    {
        int got;
        while (true)
        {
            int st;
            fixed (byte* p = _buf) st = Native.NtQuerySystemInformation(5, p, _buf.Length, out got);
            if (st == 0) break;
            if ((uint)st == 0xC0000004) { _buf = new byte[Math.Max(got + (1 << 18), _buf.Length * 2)]; continue; }
            Log.Write($"NtQuerySystemInformation a renvoyé 0x{st:X}");
            return _prev;
        }
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        double secs = _prevStamp == 0 ? 0 : (now - _prevStamp) / (double)System.Diagnostics.Stopwatch.Frequency, instant = now / (double)System.Diagnostics.Stopwatch.Frequency;
        var next = new Dictionary<int, ProcInfo>(_prev.Count + 32);
        fixed (byte* basep = _buf)
        {
            byte* p = basep;
            while (true)
            {
                int pid = (int)*(long*)(p + 80);
                long created = *(long*)(p + 32);
                long cpu = *(long*)(p + 40) + *(long*)(p + 48);
                long io = *(long*)(p + 232) + *(long*)(p + 240), sw = 0; int fils = (int)*(uint*)(p + 4);
                if (pid != 0) { byte* t = p + 256; for (int k = 0; k < fils; k++, t += 80) sw += *(uint*)(t + 64); }
                _prev.TryGetValue(pid, out var old);
                bool same = old != null && old.Created == created;
                ProcInfo i;
                if (same) i = old!;
                else
                {
                    int len = *(ushort*)(p + 56) / 2; char* s = *(char**)(p + 64);
                    var name = s == null ? (pid == 0 ? "Inactif" : "Système") : new string(s, 0, len);
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
                    i = new ProcInfo { Pid = pid, Created = created, Name = name, Parent = (int)*(long*)(p + 88), Session = (int)*(uint*)(p + 100), ActifA = instant };
                }
                if (same && secs > 0.05)
                {
                    i.Cpu = Math.Clamp((cpu - i.CpuTicks) / (secs * 1e7 * _cores) * 100, 0, 100);
                    i.IoBytesPerSec = Math.Max(0, (io - i.IoTotal) / secs);
                    i.Reveils = Math.Max(0, (sw - i.Bascules) / secs); if (i.Cpu > .08) i.ActifA = instant;
                    double a = 1 - Math.Exp(-secs / 10);
                    i.CpuAvg += (i.Cpu - i.CpuAvg) * a;
                }
                i.CpuTicks = cpu; i.IoTotal = io; i.Bascules = sw; i.Poignees = (int)*(uint*)(p + 96); i.Engage = *(long*)(p + 200);
                i.Threads = fils;
                i.PrivateSet = *(long*)(p + 8);
                i.WorkingSet = *(long*)(p + 144);
                next[pid] = i;
                uint off = *(uint*)p;
                if (off == 0) break;
                p += off;
            }
        }
        _prev = next; _prevStamp = now;
        return next;
    }

    public string? PathOf(ProcInfo i) => i.Path ??= Native.ProcessPath(i.Pid) ?? "";

    /// <summary>Le processus, ses parents applicatifs et tous ses enfants : une appli = une famille.</summary>
    public static HashSet<int> Family(IReadOnlyDictionary<int, ProcInfo> all, int pid)
    {
        var set = new HashSet<int>();
        if (!all.TryGetValue(pid, out var root)) return set;
        // On remonte tant que le parent porte le même nom (navigateurs, Discord, Steam…)
        while (all.TryGetValue(root.Parent, out var par) && par.Created <= root.Created
               && par.Name.Equals(root.Name, StringComparison.OrdinalIgnoreCase) && par.Pid != root.Pid) root = par;
        var kids = all.Values.ToLookup(x => x.Parent);
        var q = new Queue<ProcInfo>(); q.Enqueue(root);
        while (q.Count > 0)
        {
            var x = q.Dequeue();
            if (!set.Add(x.Pid)) continue;
            foreach (var k in kids[x.Pid]) if (k.Created >= x.Created) q.Enqueue(k);
        }
        return set;
    }

    /// <summary>Les ancêtres directs (lanceur du jeu, etc.).</summary>
    public static HashSet<int> Ancestors(IReadOnlyDictionary<int, ProcInfo> all, int pid)
    {
        var set = new HashSet<int>();
        while (all.TryGetValue(pid, out var p) && all.TryGetValue(p.Parent, out var par) && par.Created <= p.Created && set.Add(par.Pid)) pid = par.Pid;
        return set;
    }
}

/// <summary>Rang : préférence de Windows entre cœurs identiques, 0 pour le plus lent. CacheKo : taille du plus gros cache partagé par son bloc.</summary>
public sealed record CpuSet(uint Id, int Logical, int Core, int Cache, int Efficiency, int Rang = 0, int CacheKo = 0);

/// <summary>Carte du processeur : blocs de cache et cœurs, pour la voie rapide.</summary>
public static unsafe class CpuTopology
{
    public static IReadOnlyList<CpuSet> Sets { get; } = Read();

    static List<CpuSet> Read()
    {
        var l = new List<CpuSet>();
        Native.GetSystemCpuSetInformation(null, 0, out var need, Native.GetCurrentProcess(), 0);
        if (need == 0) return l;
        var b = new byte[need];
        fixed (byte* p0 = b)
        {
            if (!Native.GetSystemCpuSetInformation(p0, need, out need, Native.GetCurrentProcess(), 0)) return l;
            for (byte* p = p0; p < p0 + need; p += *(uint*)p)
            {
                if (*(uint*)p == 0) break;
                if (*(uint*)(p + 4) != 0) continue;
                // Id @8, Group @12, LogicalProcessorIndex @14, CoreIndex @15, LastLevelCacheIndex @16, NumaNode @17, EfficiencyClass @18, SchedulingClass @20
                l.Add(new CpuSet(*(uint*)(p + 8), p[14], p[15], p[16], p[18], p[20]));
            }
        }
        var tailles = Caches(); return tailles.Count == 0 ? l : l.Select(s => s with { CacheKo = tailles.GetValueOrDefault(s.Logical) }).ToList();
    }
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetLogicalProcessorInformationEx(int relation, byte* b, ref int l);
    /// <summary>Taille du cache de niveau 3 vu par chaque processeur logique du premier groupe.</summary>
    static Dictionary<int, int> Caches()
    {
        var d = new Dictionary<int, int>(); int n = 0; GetLogicalProcessorInformationEx(2, null, ref n); if (n <= 0) return d; var b = new byte[n];
        fixed (byte* p0 = b) if (GetLogicalProcessorInformationEx(2, p0, ref n)) for (byte* p = p0; p < p0 + n; p += *(int*)(p + 4)) { if (*(int*)(p + 4) <= 0) break; if (p[8] != 3 || *(ushort*)(p + 48) != 0) continue; ulong m = *(ulong*)(p + 40); for (int i = 0; i < 64; i++) if ((m >> i & 1) != 0) d[i] = *(int*)(p + 12) / 1024; }
        return d;
    }

    /// <summary>
    /// Processeurs logiques où ranger le fond : le bloc de cache le moins bon s'il y en a plusieurs (cache plus petit, puis cœurs que Windows classe les plus lents),
    /// les cœurs économes sur un Intel hybride, sinon le dernier quart des cœurs.
    /// Vide si le processeur est trop petit pour partager.
    /// </summary>
    public static uint[] BackgroundLane(IReadOnlyList<CpuSet> sets)
    {
        if (sets.Count == 0) return [];
        int cores = sets.Select(s => s.Core).Distinct().Count();
        if (sets.Select(s => s.Efficiency).Distinct().Count() > 1)
        {
            int min = sets.Min(s => s.Efficiency);
            return sets.Where(s => s.Efficiency == min).Select(s => s.Id).ToArray();
        }
        var caches = sets.GroupBy(s => s.Cache).OrderBy(g => g.Max(s => s.CacheKo)).ThenBy(g => g.Max(s => s.Rang)).ThenByDescending(g => g.Min(s => s.Logical)).ToList();
        if (caches.Count > 1) return caches[0].Select(s => s.Id).ToArray();
        if (cores < 6) return [];
        int keep = Math.Max(2, cores / 4);
        var last = sets.Select(s => s.Core).Distinct().OrderDescending().Take(keep).ToHashSet();
        return sets.Where(s => last.Contains(s.Core)).Select(s => s.Id).ToArray();
    }

    /// <summary>Le bloc de cache opposé à celui du fond : là où un jeu peut vivre entier. Vide si le processeur n'a qu'un bloc.</summary>
    public static uint[] MainBlock(IReadOnlyList<CpuSet> sets) { if (sets.Select(s => s.Cache).Distinct().Count() < 2 || sets.Select(s => s.Efficiency).Distinct().Count() > 1) return []; var f = BackgroundLane(sets).ToHashSet(); return sets.Where(s => !f.Contains(s.Id)).GroupBy(s => s.Cache).OrderByDescending(g => g.Max(s => s.CacheKo)).ThenByDescending(g => g.Max(s => s.Rang)).First().Select(s => s.Id).ToArray(); }

    public static string Describe()
    {
        int caches = Sets.Select(s => s.Cache).Distinct().Count(), cores = Sets.Select(s => s.Core).Distinct().Count();
        return caches > 1 ? $"{cores} cœurs répartis sur {caches} blocs de cache" : $"{cores} cœurs, un seul bloc de cache";
    }
}
