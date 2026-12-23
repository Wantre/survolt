using System.Runtime.InteropServices;
using System.Text;

namespace Survolt.Core;

/// <summary>Compteurs de performance Windows (noms anglais, donc valables dans toutes les langues).</summary>
public sealed unsafe class Pdh : IDisposable
{
    readonly IntPtr _q;
    readonly Dictionary<string, IntPtr> _c = new();
    public Pdh() { if (Native.PdhOpenQueryW(null, IntPtr.Zero, out _q) != 0) _q = IntPtr.Zero; }
    public bool Add(string key, string path)
    {
        if (_q == IntPtr.Zero || Native.PdhAddEnglishCounterW(_q, path, IntPtr.Zero, out var c) != 0) return false;
        _c[key] = c; return true;
    }
    public void Collect() { if (_q != IntPtr.Zero) Native.PdhCollectQueryData(_q); }
    public double Get(string key, double fallback = 0) =>
        _c.TryGetValue(key, out var c) && Native.PdhGetFormattedCounterValue(c, Native.PDH_FMT_DOUBLE | Native.PDH_FMT_NOCAP100, out _, out var v) == 0 && v.CStatus <= 1 ? v.doubleValue : fallback;
    public List<(string name, double value)> GetAll(string key)
    {
        var res = new List<(string, double)>();
        if (!_c.TryGetValue(key, out var c)) return res;
        uint size = 0;
        Native.PdhGetFormattedCounterArrayW(c, Native.PDH_FMT_DOUBLE | Native.PDH_FMT_NOCAP100, ref size, out _, null);
        if (size == 0) return res;
        var b = new byte[size];
        fixed (byte* p = b)
        {
            if (Native.PdhGetFormattedCounterArrayW(c, Native.PDH_FMT_DOUBLE | Native.PDH_FMT_NOCAP100, ref size, out var n, p) != 0) return res;
            for (uint i = 0; i < n; i++)
            {
                byte* it = p + i * 24;
                if (*(uint*)(it + 8) <= 1) res.Add((new string(*(char**)it), *(double*)(it + 16)));
            }
        }
        return res;
    }
    public void Dispose() { if (_q != IntPtr.Zero) Native.PdhCloseQuery(_q); }
}

/// <summary>Capteurs NVIDIA officiels (nvml.dll est livré avec le pilote).</summary>
public static unsafe class Nvml
{
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetName(IntPtr d, byte* s, uint n);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr d, out ulong u);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr d, int sensor, out uint t);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperatureThreshold(IntPtr d, int type, out uint t);
    /// <summary>Température à laquelle la carte commence à se retenir. 0 : inconnue.</summary>
    public static double Seuil() => Available && nvmlDeviceGetTemperatureThreshold(_dev, 1, out var t) == 0 && t is > 50 and < 130 ? t : 0;
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr d, int type, out uint mhz);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxClockInfo(IntPtr d, int type, out uint mhz);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr d, out uint mw);
    [StructLayout(LayoutKind.Sequential)] struct Mem { public ulong total, free, used; }
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr d, out Mem m);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetBAR1MemoryInfo(IntPtr d, out Mem m);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr d, out ulong r);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCurrPcieLinkWidth(IntPtr d, out uint w);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxPcieLinkWidth(IntPtr d, out uint w);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxPcieLinkGeneration(IntPtr d, out uint g);

    static IntPtr _dev;
    public static string? Name { get; private set; }
    public static bool Available { get; } = Init();

    static bool Init()
    {
        if (NvidiaDriver.Ignore) return false;
        try
        {
            if (nvmlInit_v2() != 0 || nvmlDeviceGetHandleByIndex_v2(0, out _dev) != 0) return false;
            var b = new byte[128];
            fixed (byte* p = b) if (nvmlDeviceGetName(_dev, p, 128) == 0) Name = Marshal.PtrToStringAnsi((IntPtr)p);
            return true;
        }
        catch { return false; }
    }

    public static GpuSample Sample()
    {
        var g = new GpuSample();
        if (!Available) return g;
        if (nvmlDeviceGetUtilizationRates(_dev, out var u) == 0) g.Load = (uint)(u & 0xFFFFFFFF);
        if (nvmlDeviceGetTemperature(_dev, 0, out var t) == 0) g.Temp = t;
        if (nvmlDeviceGetClockInfo(_dev, 0, out var c) == 0) g.Clock = c;
        if (nvmlDeviceGetMaxClockInfo(_dev, 0, out var cm) == 0) g.MaxClock = cm;
        if (nvmlDeviceGetPowerUsage(_dev, out var w) == 0) g.Watts = w / 1000.0;
        if (nvmlDeviceGetEnforcedPowerLimit(_dev, out var wl) == 0) g.WattsMax = wl / 1000.0;
        if (nvmlDeviceGetMemoryInfo(_dev, out var m) == 0) { g.MemUsed = (long)m.used; g.MemTotal = (long)m.total; }
        if (nvmlDeviceGetCurrentClocksThrottleReasons(_dev, out var r) == 0) g.ThermalThrottle = (r & 0x68) != 0;
        return g;
    }

    /// <summary>Resizable BAR actif quand la fenêtre BAR1 couvre toute la mémoire de la carte.</summary>
    public static bool? ResizableBar() =>
        Available && nvmlDeviceGetBAR1MemoryInfo(_dev, out var b) == 0 && nvmlDeviceGetMemoryInfo(_dev, out var m) == 0 ? b.total > m.total * 0.9 : null;

    public static (uint width, uint max, uint gen)? Pcie() =>
        Available && nvmlDeviceGetCurrPcieLinkWidth(_dev, out var w) == 0 && nvmlDeviceGetMaxPcieLinkWidth(_dev, out var m) == 0 && nvmlDeviceGetMaxPcieLinkGeneration(_dev, out var g) == 0 ? (w, m, g) : null;
}

public struct GpuSample
{
    public double Load, Temp, Clock, MaxClock, Watts, WattsMax; public long MemUsed, MemTotal; public bool ThermalThrottle;
}

public sealed class Sample
{
    public DateTime When;
    public double Cpu, CpuMaxCore, CpuMhz, Dpc;
    /// <summary>Part de sa vitesse que le processeur a le droit d'atteindre, en %. En dessous de 100, la chaleur ou l'alimentation le retient. 0 : inconnu.</summary>
    public double CpuLimite;
    public double[] Cores = [];
    public GpuSample Gpu;
    public long RamTotal, RamUsed, RamFree;
    public double RamPct => RamTotal == 0 ? 0 : 100.0 * RamUsed / RamTotal;
    public double DiskPct, DiskBytes, DiskLatencyMs;
    public double NetDown, NetUp;
}

/// <summary>Lit l'état du PC. Un appel par seconde coûte quelques millisecondes.</summary>
public sealed unsafe class SystemMonitor : IDisposable
{
    readonly Pdh _pdh = new();
    readonly double _baseMhz;
    long[] _idle = [], _busy = [], _dpc = [];
    (string, double)[] _gpuEngines = [];
    int _tick; readonly Task _ouvert;
    /// <summary>Attend que tous les compteurs soient prêts.</summary>
    public void Attendre() => _ouvert.Wait();
    public const int HistoryLength = 120;
    public Queue<Sample> History { get; } = new();
    public Sample Last { get; private set; } = new();
    /// <summary>Charge 3D par processus (compteurs GPU de Windows).</summary>
    public IReadOnlyDictionary<int, double> GpuByPid { get; private set; } = new Dictionary<int, double>();

    public SystemMonitor()
    {
        _baseMhz = Convert.ToDouble(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", 0) ?? 0);
        // La première ouverture des compteurs Windows prend parfois plusieurs secondes : elle ne doit retenir personne
        _ouvert = Task.Run(() =>
        {
            _pdh.Add("perf", @"\Processor Information(_Total)\% Processor Performance");
            _pdh.Add("limite", @"\Processor Information(_Total)\% Performance Limit");
            _pdh.Add("disk", @"\PhysicalDisk(_Total)\% Idle Time");
            _pdh.Add("diskb", @"\PhysicalDisk(_Total)\Disk Bytes/sec");
            _pdh.Add("diskl", @"\PhysicalDisk(_Total)\Avg. Disk sec/Transfer");
            _pdh.Add("down", @"\Network Interface(*)\Bytes Received/sec");
            _pdh.Add("up", @"\Network Interface(*)\Bytes Sent/sec");
            _pdh.Add("gpu", @"\GPU Engine(*)\Utilization Percentage");
            _pdh.Collect();
        });
        ReadCpu(new Sample());
    }

    void ReadCpu(Sample s)
    {
        int n = Environment.ProcessorCount;
        byte* b = stackalloc byte[n * 48];
        if (Native.NtQuerySystemInformation(8, b, n * 48, out _) != 0) return;
        if (_idle.Length != n) { _idle = new long[n]; _busy = new long[n]; _dpc = new long[n]; }
        s.Cores = new double[n]; double sum = 0, dpcSum = 0;
        for (int i = 0; i < n; i++)
        {
            long* p = (long*)(b + i * 48);
            long idle = p[0], total = p[1] + p[2], dpc = p[3] + p[4];
            double di = idle - _idle[i], dt = total - _busy[i];
            s.Cores[i] = dt > 0 ? Math.Clamp(100 * (1 - di / dt), 0, 100) : 0;
            if (dt > 0) dpcSum += 100 * (dpc - _dpc[i]) / dt;
            sum += s.Cores[i];
            _idle[i] = idle; _busy[i] = total; _dpc[i] = dpc;
        }
        s.Cpu = sum / n; s.CpuMaxCore = s.Cores.Max(); s.Dpc = dpcSum / n;
    }

    public Sample Tick()
    {
        var s = new Sample { When = DateTime.Now };
        ReadCpu(s);
        s.CpuMhz = _baseMhz; bool pdh = _ouvert.IsCompleted; if (pdh) { _pdh.Collect(); s.CpuMhz = _baseMhz * _pdh.Get("perf", 100) / 100; s.CpuLimite = _pdh.Get("limite");
        s.DiskPct = Math.Clamp(100 - _pdh.Get("disk", 100), 0, 100);
        s.DiskBytes = _pdh.Get("diskb");
        s.DiskLatencyMs = _pdh.Get("diskl") * 1000;
        s.NetDown = _pdh.GetAll("down").Sum(x => x.value);
        s.NetUp = _pdh.GetAll("up").Sum(x => x.value); }
        var m = new Native.MEMORYSTATUSEX { dwLength = 64 };
        if (Native.GlobalMemoryStatusEx(ref m)) { s.RamTotal = (long)m.ullTotalPhys; s.RamFree = (long)m.ullAvailPhys; s.RamUsed = s.RamTotal - s.RamFree; }
        s.Gpu = Nvml.Sample();
        if (pdh && _tick++ % 2 == 0) ReadGpuEngines();
        if (!Nvml.Available) s.Gpu.Load = Math.Min(100, GpuByPid.Values.Sum());
        if (Exemple.Actif) Exemple.Capteurs(s);
        Last = s;
        lock (History) { History.Enqueue(s); while (History.Count > HistoryLength) History.Dequeue(); }
        return s;
    }

    void ReadGpuEngines()
    {
        var d = new Dictionary<int, double>();
        foreach (var (name, v) in _pdh.GetAll("gpu"))
        {
            if (v < 0.05 || !name.StartsWith("pid_") || !name.EndsWith("engtype_3D")) continue;
            int e = name.IndexOf('_', 4);
            if (e > 4 && int.TryParse(name.AsSpan(4, e - 4), out var pid)) d[pid] = d.GetValueOrDefault(pid) + v;
        }
        GpuByPid = d;
    }

    public Sample[] Snapshot() { lock (History) return History.ToArray(); }
    public void Dispose() => _ouvert.ContinueWith(_ => _pdh.Dispose());
}

/// <summary>Fiche d'identité de la machine.</summary>
public sealed class Machine
{
    public string Cpu = "", Gpu = "", Board = "", Windows = "";
    public int Cores, Threads; public long Ram;
    public bool IsNvidia, IsLaptop;
    public static Machine Current { get; } = Read();

    static Machine Read()
    {
        static string S(string k, string v) => (Microsoft.Win32.Registry.GetValue(k, v, "") as string ?? "").Trim();
        var m = new Machine
        {
            Cpu = System.Text.RegularExpressions.Regex.Replace(S(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString"), @"\s+\d+-Core Processor|\(R\)|\(TM\)|CPU|@.*$", "").Trim(),
            Board = S(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardProduct"),
            Threads = Environment.ProcessorCount,
            Cores = Math.Max(1, CpuTopology.Sets.Select(x => x.Core).Distinct().Count()),
            Gpu = (Nvml.Name ?? DisplayInfo.RealGpus().FirstOrDefault() ?? "Carte graphique").Replace("NVIDIA ", ""),
            IsNvidia = Nvml.Available,
        };
        var ms = new Native.MEMORYSTATUSEX { dwLength = 64 };
        if (Native.GlobalMemoryStatusEx(ref ms)) m.Ram = (long)Math.Round(ms.ullTotalPhys / 1073741824.0) * 1073741824L;
        int build = Environment.OSVersion.Version.Build;
        m.Windows = (build >= 22000 ? "Windows 11 " : "Windows 10 ") + S(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion");
        m.IsLaptop = System.Windows.SystemParameters.PowerLineStatus == System.Windows.PowerLineStatus.Unknown ? false : HasBattery();
        return m;
    }

    [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out long lo);
    static unsafe bool HasBattery()
    {
        byte* b = stackalloc byte[16];
        return GetSystemPowerStatusPtr(b) && (b[1] & 128) == 0 && b[1] != 255;
    }
    [DllImport("kernel32.dll", EntryPoint = "GetSystemPowerStatus")] static extern unsafe bool GetSystemPowerStatusPtr(byte* p);
}

public sealed record Screen(string Device, string Adapter, int Width, int Height, int Hz, int MaxHz, bool Virtual, bool Primary);

public static class DisplayInfo
{
    static readonly string[] VirtualHints = ["virtual", "parsec", "remote", "usb mobile", "indirect", "iddcx", "spacedesk", "basic display"];
    static bool IsVirtual(string s) => VirtualHints.Any(h => s.Contains(h, StringComparison.OrdinalIgnoreCase));

    static IEnumerable<Native.DISPLAY_DEVICE> Devices()
    {
        for (uint i = 0; ; i++)
        {
            var d = new Native.DISPLAY_DEVICE { cb = Marshal.SizeOf<Native.DISPLAY_DEVICE>() };
            if (!Native.EnumDisplayDevicesW(null, i, ref d, 0)) yield break;
            yield return d;
        }
    }
    public static IEnumerable<string> RealGpus() => Devices().Select(d => d.DeviceString).Where(s => !IsVirtual(s)).Distinct();
    public static IEnumerable<string> VirtualAdapters() => Devices().Select(d => d.DeviceString).Where(IsVirtual).Distinct();

    static int _hz; static long _hzVu;
    /// <summary>Fréquence de l'écran principal. Répond tout de suite ; la relecture, lente, se fait à côté.</summary>
    public static int Hz
    {
        get
        {
            static int Lire() => Screens().FirstOrDefault(s => s.Primary)?.Hz ?? 60; long t = Environment.TickCount64;
            if (_hz == 0) { _hzVu = t; _hz = Lire(); } else if (t - _hzVu > 10000) { _hzVu = t; Task.Run(() => _hz = Lire()); } return _hz;
        }
    }
    public static List<Screen> Screens()
    {
        var res = new List<Screen>();
        foreach (var d in Devices().Where(d => (d.StateFlags & 1) != 0))
        {
            var cur = new Native.DEVMODE { dmSize = (ushort)Marshal.SizeOf<Native.DEVMODE>() };
            if (!Native.EnumDisplaySettingsW(d.DeviceName, -1, ref cur)) continue;
            uint max = cur.dmDisplayFrequency;
            for (int i = 0; ; i++)
            {
                var m = new Native.DEVMODE { dmSize = (ushort)Marshal.SizeOf<Native.DEVMODE>() };
                if (!Native.EnumDisplaySettingsW(d.DeviceName, i, ref m)) break;
                if (m.dmPelsWidth == cur.dmPelsWidth && m.dmPelsHeight == cur.dmPelsHeight) max = Math.Max(max, m.dmDisplayFrequency);
            }
            res.Add(new Screen(d.DeviceName, d.DeviceString, (int)cur.dmPelsWidth, (int)cur.dmPelsHeight, (int)cur.dmDisplayFrequency, (int)max, IsVirtual(d.DeviceString), (d.StateFlags & 4) != 0));
        }
        return res;
    }
}
