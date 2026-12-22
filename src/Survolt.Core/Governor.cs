using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>État d'origine d'un processus avant que Survolt le déplace.</summary>
public sealed class Touched
{
    public int Pid { get; set; }
    public long Created { get; set; }
    public string Name { get; set; } = "";
    public uint Priority { get; set; }
    public uint EcoControl { get; set; }
    public uint EcoState { get; set; }
    public uint MemPriority { get; set; }
    public uint[] CpuSets { get; set; } = [];
    public Lane Lane { get; set; }
}

/// <summary>
/// Applique les décisions du pilote : priorité, mode éco (EcoQoS), cœurs réservés.
/// Tout est noté sur le disque pour être rendu même si Survolt est coupé brutalement.
/// </summary>
public sealed unsafe class Governor
{
    const string File = "en-cours.json";
    readonly Dictionary<(int, long), Touched> _touched = new();
    readonly HashSet<(int, long)> _refused = new();
    readonly uint[] _lane = CpuTopology.BackgroundLane(CpuTopology.Sets);
    readonly object _l = new();
    public bool UseLane { get; set; } = true;
    public int LaneSize => _lane.Length;
    public IReadOnlyCollection<Touched> Active { get { lock (_l) return _touched.Values.ToList(); } }

    /// <summary>À appeler au lancement : rend ce qu'une session précédente n'a pas pu rendre.</summary>
    public int Recover()
    {
        var left = Store.Load<List<Touched>>(File); int n = 0;
        foreach (var t in left) if (Restore(t)) n++;
        if (left.Count > 0) Store.Save(File, new List<Touched>());
        return n;
    }

    /// <summary>Applique le plan. Renvoie les changements lisibles (nom, voie).</summary>
    public List<(string name, Lane lane, bool ok)> Apply(IReadOnlyDictionary<int, Lane> lanes, IReadOnlyDictionary<int, ProcInfo> procs)
    {
        var log = new List<(string, Lane, bool)>(); bool dirty = false;
        lock (_l)
        {
            foreach (var (key, t) in _touched.ToList())
            {
                bool alive = procs.TryGetValue(t.Pid, out var p) && p.Created == t.Created;
                if (!alive) { _touched.Remove(key); dirty = true; continue; }
                if (!lanes.ContainsKey(t.Pid)) { Restore(t); _touched.Remove(key); dirty = true; log.Add((t.Name, Lane.Normal, true)); }
            }
            foreach (var (pid, lane) in lanes)
            {
                if (!procs.TryGetValue(pid, out var p) || _refused.Contains(p.Key)) continue;
                _touched.TryGetValue(p.Key, out var t);
                if (t?.Lane == lane) continue;
                if (t == null)
                {
                    t = Capture(p);
                    if (t == null) { _refused.Add(p.Key); continue; }
                    _touched[p.Key] = t;
                    // Écrit avant d'agir, pour que la restauration après plantage soit complète
                    t.Lane = lane; Store.Save(File, _touched.Values.ToList()); dirty = false;
                }
                t.Lane = lane;
                bool ok = Move(t, lane);
                if (!ok) { _refused.Add(p.Key); Restore(t); _touched.Remove(p.Key); dirty = true; }
                log.Add((p.Name, lane, ok));
            }
            _refused.RemoveWhere(k => !procs.TryGetValue(k.Item1, out var p) || p.Created != k.Item2);
            if (dirty) Store.Save(File, _touched.Values.ToList());
        }
        return log;
    }

    public int RestoreAll()
    {
        lock (_l)
        {
            int n = 0;
            foreach (var t in _touched.Values) if (Restore(t)) n++;
            _touched.Clear(); Store.Save(File, new List<Touched>());
            return n;
        }
    }

    static Touched? Capture(ProcInfo p)
    {
        var h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION | Native.PROCESS_SET_INFORMATION | Native.PROCESS_SET_LIMITED_INFORMATION, false, p.Pid);
        if (h == IntPtr.Zero) return null;
        try
        {
            var t = new Touched { Pid = p.Pid, Created = p.Created, Name = p.Name, Priority = Native.GetPriorityClass(h) };
            if (t.Priority is 0 or Native.REALTIME_PRIORITY_CLASS) return null;
            var e = new Native.PROCESS_POWER_THROTTLING_STATE { Version = 1 };
            if (Native.GetProcessInformation(h, Native.ProcessPowerThrottling, &e, 12)) { t.EcoControl = e.ControlMask; t.EcoState = e.StateMask; }
            uint mem = 5; if (Native.GetProcessInformation(h, Native.ProcessMemoryPriority, &mem, 4)) t.MemPriority = mem; else t.MemPriority = 5;
            Native.GetProcessDefaultCpuSets(h, null, 0, out var need);
            if (need > 0) { var ids = new uint[need]; fixed (uint* i = ids) if (Native.GetProcessDefaultCpuSets(h, i, need, out _)) t.CpuSets = ids; }
            return t;
        }
        finally { Native.CloseHandle(h); }
    }

    static bool SameProcess(IntPtr h, Touched t) => Native.GetProcessTimes(h, out var c, out _, out _, out _) && c == t.Created;

    static void Eco(IntPtr h, uint control, uint state)
    {
        var e = new Native.PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = control, StateMask = state };
        Native.SetProcessInformation(h, Native.ProcessPowerThrottling, &e, 12);
    }
    static void Sets(IntPtr h, uint[] ids) { if (ids.Length == 0) Native.SetProcessDefaultCpuSets(h, null, 0); else fixed (uint* p = ids) Native.SetProcessDefaultCpuSets(h, p, (uint)ids.Length); }

    bool Move(Touched t, Lane lane)
    {
        var h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION | Native.PROCESS_SET_INFORMATION | Native.PROCESS_SET_LIMITED_INFORMATION, false, t.Pid);
        if (h == IntPtr.Zero) return false;
        try
        {
            if (!SameProcess(h, t)) return false;
            bool ok; uint mem;
            switch (lane)
            {
                case Lane.Calme:
                    // Jamais plus haut que l'origine : une appli déjà discrète le reste
                    ok = Native.SetPriorityClass(h, t.Priority == Native.IDLE_PRIORITY_CLASS ? t.Priority : Native.BELOW_NORMAL_PRIORITY_CLASS);
                    Eco(h, Native.THROTTLE_EXECUTION_SPEED, Native.THROTTLE_EXECUTION_SPEED);
                    mem = Math.Min(t.MemPriority, 3); Native.SetProcessInformation(h, Native.ProcessMemoryPriority, &mem, 4);
                    if (UseLane && _lane.Length > 0) Sets(h, _lane);
                    return ok;
                case Lane.Freine:
                    return Native.SetPriorityClass(h, t.Priority == Native.IDLE_PRIORITY_CLASS ? t.Priority : Native.BELOW_NORMAL_PRIORITY_CLASS);
                case Lane.Rapide:
                    ok = t.Priority is Native.HIGH_PRIORITY_CLASS or Native.ABOVE_NORMAL_PRIORITY_CLASS || Native.SetPriorityClass(h, Native.ABOVE_NORMAL_PRIORITY_CLASS);
                    Eco(h, Native.THROTTLE_EXECUTION_SPEED, 0);
                    return ok;
                default: return Restore(t);
            }
        }
        finally { Native.CloseHandle(h); }
    }

    static bool Restore(Touched t)
    {
        var h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION | Native.PROCESS_SET_INFORMATION | Native.PROCESS_SET_LIMITED_INFORMATION, false, t.Pid);
        if (h == IntPtr.Zero) return false;
        try
        {
            if (!SameProcess(h, t)) return false;
            bool ok = Native.SetPriorityClass(h, t.Priority);
            Eco(h, t.EcoControl, t.EcoState);
            uint mem = t.MemPriority; Native.SetProcessInformation(h, Native.ProcessMemoryPriority, &mem, 4);
            Sets(h, t.CpuSets);
            return ok;
        }
        finally { Native.CloseHandle(h); }
    }
}
