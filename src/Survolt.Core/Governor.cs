using System.ComponentModel;
using System.Diagnostics;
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
    /// <summary>Rang dans la file de la carte graphique et du disque. -1 : inconnu, on n'y touche pas.</summary>
    public int Gpu { get; set; } = -1;
    public int Disque { get; set; } = -1;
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
    readonly uint[] _lane = CpuTopology.BackgroundLane(CpuTopology.Sets), _bloc = CpuTopology.MainBlock(CpuTopology.Sets);
    readonly object _l = new();
    public bool UseLane { get; set; } = true;
    /// <summary>Aiguillage : le fond passe aussi après le jeu pour la carte graphique et le disque.</summary>
    public bool Aiguillage { get; set; } = true;
    public int LaneSize => _lane.Length; public int BlocSize => _bloc.Length;
    Leviers _leviers = Leviers.Defaut; bool _refaire;
    /// <summary>Choix du chercheur pour le jeu en cours. Un changement est posé au tour suivant sur tout ce qui est déjà en place.</summary>
    public Leviers Leviers { get => _leviers; set { if (value == _leviers) return; _refaire |= value with { Plan = _leviers.Plan } != _leviers; _leviers = value; } }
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
            var faire = new List<(ProcInfo p, Touched t, Lane? avant, Lane lane)>(); bool neuf = false;
            foreach (var (pid, lane) in lanes)
            {
                if (!procs.TryGetValue(pid, out var p) || _refused.Contains(p.Key)) continue;
                _touched.TryGetValue(p.Key, out var t);
                if (t?.Lane == lane && !(_refaire && lane is not (Lane.Sourdine or Lane.Freine))) continue; var avant = t?.Lane;
                if (t == null) { t = Capture(p); if (t == null) { _refused.Add(p.Key); continue; } _touched[p.Key] = t; neuf = true; }
                faire.Add((p, t, avant, lane));
            }
            // Écrit avant d'agir, une seule fois pour tous, pour que la restauration après plantage soit complète
            if (neuf) { foreach (var x in faire) x.t.Lane = x.lane; Store.Save(File, _touched.Values.ToList()); dirty = false; }
            foreach (var (p, t, avant, lane) in faire)
            {
                // D'une voie à l'autre, on repart de l'état d'origine : rien de l'ancienne voie ne doit rester
                if (avant != null) { Restore(t); dirty = true; } t.Lane = lane;
                bool ok = Move(t, lane);
                if (!ok) { _refused.Add(p.Key); Restore(t); _touched.Remove(p.Key); dirty = true; }
                if (avant != lane) log.Add((p.Name, lane, ok));
            }
            _refaire = false;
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
            (t.Gpu, t.Disque) = Files(h);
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
    [DllImport("gdi32.dll")] static extern int D3DKMTGetProcessSchedulingPriorityClass(IntPtr h, out int c);
    [DllImport("gdi32.dll")] static extern int D3DKMTSetProcessSchedulingPriorityClass(IntPtr h, int c);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr h, int c, void* b, int l, out int r);
    [DllImport("ntdll.dll")] static extern int NtSetInformationProcess(IntPtr h, int c, void* b, int l);
    static (int gpu, int disque) Files(IntPtr h) { int io; bool d = NtQueryInformationProcess(h, 33, &io, 4, out _) == 0; bool g = D3DKMTGetProcessSchedulingPriorityClass(h, out int c) == 0; return (g ? c : -1, d ? io : -1); }
    static void Ranger(IntPtr h, int gpu, int disque) { if (gpu is >= 0 and <= 4) D3DKMTSetProcessSchedulingPriorityClass(h, gpu); if (disque is >= 0 and <= 2) NtSetInformationProcess(h, 33, &disque, 4); }
    /// <summary>Rangs actuels d'un programme, pour les vérifier.</summary>
    public static (int gpu, int disque) Rangs(int pid) { var h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION | Native.PROCESS_SET_INFORMATION, false, pid); if (h == IntPtr.Zero) return (-1, -1); try { return Files(h); } finally { Native.CloseHandle(h); } }
    /// <summary>Place un programme dans une file de la carte graphique, le temps d'une mesure.</summary>
    public static bool FileGraphique(Process p, int file) => D3DKMTSetProcessSchedulingPriorityClass(p.Handle, file) == 0;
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
                case Lane.Calme or Lane.Soute:
                    // Jamais plus haut que l'origine : une appli déjà discrète le reste
                    ok = Native.SetPriorityClass(h, t.Priority == Native.IDLE_PRIORITY_CLASS ? t.Priority : Native.BELOW_NORMAL_PRIORITY_CLASS);
                    Eco(h, Native.THROTTLE_EXECUTION_SPEED | Native.THROTTLE_TIMER, Native.THROTTLE_EXECUTION_SPEED | Native.THROTTLE_TIMER);
                    mem = Math.Min(t.MemPriority, 3); Native.SetProcessInformation(h, Native.ProcessMemoryPriority, &mem, 4);
                    if (UseLane && _leviers.Coeurs && _lane.Length > 0) Sets(h, _lane);
                    // Mesuré : un cran plus bas ne change rien pour le jeu, seule la dernière file (0) lui rend ses images
                    if (Aiguillage) Ranger(h, lane == Lane.Soute ? 0 : t.Gpu > 1 ? 1 : -1, t.Disque > 1 ? 1 : -1);
                    return ok;
                case Lane.Sourdine:
                    Eco(h, t.EcoControl | Native.THROTTLE_TIMER, t.EcoState | Native.THROTTLE_TIMER); return true;
                case Lane.Freine:
                    return Native.SetPriorityClass(h, t.Priority == Native.IDLE_PRIORITY_CLASS ? t.Priority : Native.BELOW_NORMAL_PRIORITY_CLASS);
                case Lane.Rapide:
                    ok = !_leviers.Priorite || t.Priority is Native.HIGH_PRIORITY_CLASS or Native.ABOVE_NORMAL_PRIORITY_CLASS || Native.SetPriorityClass(h, Native.ABOVE_NORMAL_PRIORITY_CLASS);
                    if (_leviers.Bloc && _bloc.Length > 0) Sets(h, _bloc);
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
            Sets(h, t.CpuSets); Ranger(h, t.Gpu, t.Disque);
            return ok;
        }
        finally { Native.CloseHandle(h); }
    }
}
