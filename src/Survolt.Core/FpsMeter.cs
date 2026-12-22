using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Survolt.Core;

public readonly record struct FpsStats(double Average, double Low1, int Frames, double Seconds)
{
    public bool Valid => Frames >= 10 && Seconds > 0.2;

    /// <summary>1 % low : moyenne des FPS des 1 % d'images les plus lentes.</summary>
    public static FpsStats From(IReadOnlyList<double> frameMs)
    {
        if (frameMs.Count == 0) return default;
        double total = frameMs.Sum();
        if (total <= 0) return default;
        int n = Math.Max(1, frameMs.Count / 100);
        double slow = frameMs.OrderDescending().Take(n).Average();
        return new(1000.0 * frameMs.Count / total, slow > 0 ? 1000 / slow : 0, frameMs.Count, total / 1000);
    }
}

/// <summary>
/// Compte les images réellement envoyées à l'écran par chaque programme, avec les traces ETW de Windows.
/// Rien n'est injecté dans le jeu : les anti-triche n'y voient rien d'anormal.
/// </summary>
public sealed unsafe class FpsMeter : IDisposable
{
    const string SessionName = "SurvoltFps";
    static readonly Guid Dxgi = new("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
    static readonly Guid D3d9 = new("783ACA0A-790E-4D7F-8451-AA850511C6B9");
    static readonly Guid DxgKrnl = new("802EC45A-1E99-4B83-9920-87C98277BA9D");
    static readonly Guid SessionGuid = new("5D1E0F5A-7B5C-4C55-9B1D-5A5E0C0B0A17");

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint StartTraceW(out ulong h, string name, byte* props);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern uint ControlTraceW(ulong h, string? name, byte* props, uint code);
    [DllImport("advapi32.dll")] static extern uint EnableTraceEx2(ulong h, Guid* provider, uint code, byte level, ulong any, ulong all, uint timeout, byte* prms);
    [DllImport("advapi32.dll", SetLastError = true)] static extern ulong OpenTraceW(byte* log);
    [DllImport("advapi32.dll")] static extern uint ProcessTrace(ulong* h, uint n, IntPtr a, IntPtr b);
    [DllImport("advapi32.dll")] static extern uint CloseTrace(ulong h);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void RecordCallback(byte* rec);

    sealed class Track
    {
        public readonly object L = new();
        public long LastApi, LastKernel;
        public readonly Queue<(long t, double ms)> Frames = new();
        public bool UsesApi;
    }

    readonly Dictionary<int, Track> _tracks = new();
    ulong _session, _trace;
    Thread? _thread;
    RecordCallback? _cb;
    GCHandle _nameHandle, _logHandle;
    public bool Running { get; private set; }
    public string? Error { get; private set; }

    static byte[] Props()
    {
        var b = new byte[120 + 2 * 260];
        fixed (byte* p = b)
        {
            *(uint*)p = (uint)b.Length;
            *(Guid*)(p + 24) = SessionGuid;
            *(uint*)(p + 40) = 1;              // horodatage QPC
            *(uint*)(p + 44) = 0x00020000;     // WNODE_FLAG_TRACED_GUID
            *(uint*)(p + 48) = 64;             // Ko par tampon
            *(uint*)(p + 52) = 8;
            *(uint*)(p + 56) = 64;
            *(uint*)(p + 64) = 0x100;          // temps réel
            *(uint*)(p + 68) = 1;              // vidage chaque seconde
            *(uint*)(p + 116) = 120;           // position du nom
        }
        return b;
    }

    public bool Start()
    {
        if (Running) return true;
        try
        {
            // Une session oubliée par un plantage précédent bloquerait le démarrage
            var stop = Props(); fixed (byte* p = stop) ControlTraceW(0, SessionName, p, 1);
            var props = Props(); uint r;
            fixed (byte* p = props) r = StartTraceW(out _session, SessionName, p);
            if (r != 0)
            {
                Error = r == 5 ? "Les FPS demandent les droits administrateur." : $"Compteur de FPS indisponible (code {r}).";
                return false;
            }
            Enable(Dxgi, 0x2, 42, 55);
            Enable(D3d9, 0x2, 1);
            Enable(DxgKrnl, 0x8000001, 184);

            _cb = OnRecord;
            var name = Encoding.Unicode.GetBytes(SessionName + "\0");
            _nameHandle = GCHandle.Alloc(name, GCHandleType.Pinned);
            var log = new byte[448];
            _logHandle = GCHandle.Alloc(log, GCHandleType.Pinned);
            byte* l = (byte*)_logHandle.AddrOfPinnedObject();
            *(IntPtr*)(l + 8) = _nameHandle.AddrOfPinnedObject();
            *(uint*)(l + 28) = 0x100 | 0x10000000 | 0x1000; // temps réel, EVENT_RECORD, horodatage brut
            *(IntPtr*)(l + 424) = Marshal.GetFunctionPointerForDelegate(_cb);
            _trace = OpenTraceW(l);
            if (_trace == ulong.MaxValue || _trace == 0x00000000FFFFFFFF)
            {
                Error = $"Lecture des FPS impossible (code {Marshal.GetLastWin32Error()}).";
                StopSession(); return false;
            }
            Running = true; Error = null;
            _thread = new Thread(() => { ulong h = _trace; ProcessTrace(&h, 1, IntPtr.Zero, IntPtr.Zero); Running = false; }) { IsBackground = true, Name = "FPS", Priority = ThreadPriority.BelowNormal };
            _thread.Start();
            return true;
        }
        catch (Exception e) { Error = e.Message; Log.Write("FPS : " + e); return false; }
    }

    void Enable(Guid provider, ulong keyword, params ushort[] ids)
    {
        // Filtre par identifiant d'événement : Windows ne nous envoie que les images, le coût reste négligeable
        int fsize = 4 + ids.Length * 2;
        byte* f = stackalloc byte[fsize];
        f[0] = 1; f[1] = 0; *(ushort*)(f + 2) = (ushort)ids.Length;
        for (int i = 0; i < ids.Length; i++) *(ushort*)(f + 4 + 2 * i) = ids[i];
        byte* d = stackalloc byte[16];
        *(ulong*)d = (ulong)f; *(uint*)(d + 8) = (uint)fsize; *(uint*)(d + 12) = 0x80000200;
        byte* prm = stackalloc byte[48]; new Span<byte>(prm, 48).Clear();
        *(uint*)prm = 2; *(Guid*)(prm + 12) = SessionGuid; *(ulong*)(prm + 32) = (ulong)d; *(uint*)(prm + 40) = 1;
        uint r = EnableTraceEx2(_session, &provider, 1, 5, keyword, 0, 0, prm);
        if (r != 0) Log.Write($"Source FPS {provider} refusée : {r}");
    }

    void OnRecord(byte* rec)
    {
        try
        {
            int pid = *(int*)(rec + 12); long t = *(long*)(rec + 16);
            ushort id = *(ushort*)(rec + 40); var prov = *(Guid*)(rec + 24);
            bool api = prov != DxgKrnl;
            if (prov == Dxgi)
            {
                // DXGI_PRESENT_TEST : simple question au pilote, aucune image affichée
                int len = *(ushort*)(rec + 86); byte* data = *(byte**)(rec + 96);
                if (len >= 12 && (*(uint*)(data + 8) & 1) != 0) return;
            }
            Track tr;
            lock (_tracks) if (!_tracks.TryGetValue(pid, out tr!)) _tracks[pid] = tr = new Track();
            lock (tr.L)
            {
                long last = api ? tr.LastApi : tr.LastKernel;
                if (api) { tr.LastApi = t; if (!tr.UsesApi) { tr.UsesApi = true; tr.Frames.Clear(); } }
                else
                {
                    tr.LastKernel = t;
                    // Le noyau voit aussi les images DirectX : on ne l'écoute que pour OpenGL et Vulkan
                    if (tr.UsesApi) { if (t - tr.LastApi < 2 * Stopwatch.Frequency) return; tr.UsesApi = false; tr.Frames.Clear(); }
                }
                if (last == 0) return;
                double ms = (t - last) * 1000.0 / Stopwatch.Frequency;
                if (ms is <= 0 or > 1000) return;
                tr.Frames.Enqueue((t, ms));
                while (tr.Frames.Count > 0 && t - tr.Frames.Peek().t > 30 * Stopwatch.Frequency) tr.Frames.Dequeue();
            }
        }
        catch { /* appelé depuis Windows : aucune exception ne doit sortir */ }
    }

    public FpsStats Get(int pid, double seconds = 1)
    {
        Track? tr; lock (_tracks) if (!_tracks.TryGetValue(pid, out tr)) return default;
        long from = Stopwatch.GetTimestamp() - (long)((seconds + 1) * Stopwatch.Frequency);
        lock (tr.L) return FpsStats.From(tr.Frames.Where(f => f.t >= from).Select(f => f.ms).ToList());
    }

    /// <summary>
    /// Processus qui dessine vraiment le jeu. Les jeux à moteur web (Electron, CEF) et certains lanceurs
    /// affichent leurs images depuis un processus enfant : la fenêtre, elle, n'en produit aucune.
    /// </summary>
    public static int QuiDessine(int jeu, IEnumerable<int> famille, Func<int, FpsStats> lire)
    {
        if (jeu == 0 || lire(jeu).Valid) return jeu;
        var mieux = famille.Where(p => p != jeu).Select(p => (p, s: lire(p))).Where(x => x.s.Valid).OrderByDescending(x => x.s.Frames).FirstOrDefault(); return mieux.p == 0 ? jeu : mieux.p;
    }

    public List<double> FramesSince(int pid, long stamp)
    {
        Track? tr; lock (_tracks) if (!_tracks.TryGetValue(pid, out tr)) return [];
        lock (tr.L) return tr.Frames.Where(f => f.t >= stamp).Select(f => f.ms).ToList();
    }

    /// <summary>Tous les programmes qui affichent des images en ce moment.</summary>
    public Dictionary<int, FpsStats> GetAll(double seconds = 2)
    {
        int[] pids; lock (_tracks) pids = _tracks.Keys.ToArray();
        return pids.Select(p => (p, s: Get(p, seconds))).Where(x => x.s.Valid).ToDictionary(x => x.p, x => x.s);
    }

    public void Forget(ICollection<int> alive)
    {
        lock (_tracks) foreach (var k in _tracks.Keys.Where(k => !alive.Contains(k)).ToList()) _tracks.Remove(k);
    }

    void StopSession() { var b = Props(); fixed (byte* p = b) ControlTraceW(_session, null, p, 1); _session = 0; }

    public void Stop()
    {
        if (_session == 0) return;
        StopSession(); CloseTrace(_trace);
        _thread?.Join(2000); _thread = null; Running = false;
        if (_nameHandle.IsAllocated) _nameHandle.Free();
        if (_logHandle.IsAllocated) _logHandle.Free();
        lock (_tracks) _tracks.Clear();
    }
    public void Dispose() => Stop();
}
