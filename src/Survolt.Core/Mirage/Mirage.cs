using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>Regarde une fenêtre de jeu par la voie officielle de Windows, celle des enregistreurs d'écran. Le jeu n'est ni ouvert ni modifié.</summary>
sealed unsafe class Regard : IDisposable
{
    [DllImport("combase.dll")] static extern int RoInitialize(int t);
    [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr nom, ref Guid iid, out IntPtr f);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int n, out IntPtr h);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr h);
    [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi, out IntPtr dev);
    static void** T(IntPtr o) => *(void***)o;
    internal static IntPtr Demander(IntPtr o, string iid) { var g = new Guid(iid); IntPtr r = 0; ((delegate* unmanaged<IntPtr, Guid*, IntPtr*, int>)T(o)[0])(o, &g, &r); return r; }
    static IntPtr Fabrique(string nom, string iid) { WindowsCreateString(nom, nom.Length, out var h); var g = new Guid(iid); int r = RoGetActivationFactory(h, ref g, out var f); WindowsDeleteString(h); Graphique.Ok(r, nom); return f; }

    IntPtr _dev, _item, _pool, _session; public int L { get; } public int H { get; }
    public Regard(Graphique g, IntPtr fenetre)
    {
        RoInitialize(1); try
        {
            var dxgi = Demander(g.Dev, "54ec77fa-1377-44e6-8c32-88fd5f44c84c"); int r = CreateDirect3D11DeviceFromDXGIDevice(dxgi, out _dev); Marshal.Release(dxgi); Graphique.Ok(r, "Capture");
            var fi = Fabrique("Windows.Graphics.Capture.GraphicsCaptureItem", "3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"); var ii = new Guid("79c3f95b-31f7-4ec2-a464-632ef5d30760"); IntPtr o = 0; r = ((delegate* unmanaged<IntPtr, IntPtr, Guid*, IntPtr*, int>)T(fi)[3])(fi, fenetre, &ii, &o); Marshal.Release(fi); Graphique.Ok(r, "Fenêtre du jeu"); _item = o;
            long t; Graphique.Ok(((delegate* unmanaged<IntPtr, long*, int>)T(_item)[7])(_item, &t), "Taille du jeu"); L = (int)t; H = (int)(t >> 32); var fp = Fabrique("Windows.Graphics.Capture.Direct3D11CaptureFramePool", "589b103f-6bbc-5df5-a991-02e28b3b66d5"); r = ((delegate* unmanaged<IntPtr, IntPtr, int, int, long, IntPtr*, int>)T(fp)[6])(fp, _dev, 87, 3, t, &o); Marshal.Release(fp); Graphique.Ok(r, "Capture"); _pool = o;
            Graphique.Ok(((delegate* unmanaged<IntPtr, IntPtr, IntPtr*, int>)T(_pool)[10])(_pool, _item, &o), "Capture"); _session = o; Couper("2c39ae40-7d2e-5044-804e-8b6799d4cf9e"); Couper("f2cdd966-22ae-5ea1-9596-3a289344c3be"); // ni curseur ni cadre jaune
            var s5 = Demander(_session, "67c0ea62-1f85-5061-925a-239be0ac09cb"); if (s5 != 0) { ((delegate* unmanaged<IntPtr, long, int>)T(s5)[7])(s5, 10000); Marshal.Release(s5); } Graphique.Ok(((delegate* unmanaged<IntPtr, int>)T(_session)[6])(_session), "Capture");
        }
        catch { Dispose(); throw; }
    }
    void Couper(string iid) { var s = Demander(_session, iid); if (s == 0) return; ((delegate* unmanaged<IntPtr, byte, int>)T(s)[7])(s, 0); Marshal.Release(s); }

    /// <summary>Dernière image du jeu et son heure exacte, ou rien si le jeu n'a rien dessiné de neuf.</summary>
    public bool Suivante(Action<IntPtr> prendre, out long quand, out int neuves)
    {
        IntPtr f = 0; neuves = 0; quand = 0; while (true) { IntPtr n = 0; if (((delegate* unmanaged<IntPtr, IntPtr*, int>)T(_pool)[7])(_pool, &n) < 0 || n == 0) break; if (f != 0) Marshal.Release(f); f = n; neuves++; } if (f == 0) return false;
        try { long t; ((delegate* unmanaged<IntPtr, long*, int>)T(f)[7])(f, &t); quand = t; IntPtr s = 0; if (((delegate* unmanaged<IntPtr, IntPtr*, int>)T(f)[6])(f, &s) < 0 || s == 0) return false; var a = Demander(s, "A9B3D012-3DF2-4EE3-B8D1-8695F457D3C1"); Marshal.Release(s); if (a == 0) return false; var it = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); IntPtr tex = 0; ((delegate* unmanaged<IntPtr, Guid*, IntPtr*, int>)T(a)[3])(a, &it, &tex); Marshal.Release(a); if (tex == 0) return false; prendre(tex); Marshal.Release(tex); return true; }
        finally { Marshal.Release(f); }
    }
    static void Clore(ref IntPtr o) { if (o == 0) return; var c = Demander(o, "30D5A829-7FA4-4026-83BB-D75BAE4EA99E"); if (c != 0) { ((delegate* unmanaged<IntPtr, int>)T(c)[6])(c); Marshal.Release(c); } Graphique.Lacher(ref o); }
    public void Dispose() { Clore(ref _session); Clore(ref _pool); Graphique.Lacher(ref _item); Graphique.Lacher(ref _dev); }
}

/// <summary>Voile transparent aux clics, posé sur le jeu, où Mirage peint à la cadence de l'écran.</summary>
public sealed unsafe class Voile : IDisposable
{
    delegate IntPtr Proc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WC { public int cb; public uint style; public IntPtr proc; public int a, b; public IntPtr inst, ico, cur, bg; public string? menu, cls; public IntPtr small; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassExW(ref WC c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowExW(uint ex, string c, string n, uint s, int x, int y, int l, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr z);
    [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h); [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c); [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int l, int t, uint f);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f); [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandleW(IntPtr n);
    [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; }
    [DllImport("user32.dll")] static extern bool PeekMessageW(out MSG m, IntPtr h, uint a, uint b, uint r); [DllImport("user32.dll")] static extern IntPtr DispatchMessageW(ref MSG m);
    static readonly Proc P = (h, m, w, l) => m == 0x84 ? -1 : DefWindowProcW(h, m, w, l); static bool _classe;
    static void** T(IntPtr o) => *(void***)o;

    readonly Graphique _g; public IntPtr Fenetre { get; private set; } IntPtr _chaine, _attente; readonly IntPtr[] _cibles = new IntPtr[1]; int _x, _y; readonly int _l, _h; bool _vu;
    public Voile(Graphique g, int x, int y, int l, int h)
    {
        _g = g; _x = x; _y = y; _l = l; _h = h; var inst = GetModuleHandleW(0); if (!_classe) { var c = new WC { cb = Marshal.SizeOf<WC>(), proc = Marshal.GetFunctionPointerForDelegate(P), inst = inst, cls = "SurvoltMirage" }; RegisterClassExW(ref c); _classe = true; }
        Fenetre = CreateWindowExW(0x8 | 0x20 | 0x80000 | 0x08000000 | 0x80, "SurvoltMirage", "Survolt Mirage", 0x80000000, x, y, l, h, 0, 0, inst, 0); if (Fenetre == 0) throw new InvalidOperationException("Le voile de Mirage n'a pas pu s'ouvrir"); SetLayeredWindowAttributes(Fenetre, 0, 255, 2);
        var dxgi = Regard.Demander(g.Dev, "54ec77fa-1377-44e6-8c32-88fd5f44c84c"); IntPtr ad = 0, fa = 0; ((delegate* unmanaged<IntPtr, IntPtr*, int>)T(dxgi)[7])(dxgi, &ad); Priorite = ((delegate* unmanaged<IntPtr, int, int>)T(dxgi)[10])(dxgi, 7); Marshal.Release(dxgi); var f2 = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"); ((delegate* unmanaged<IntPtr, Guid*, IntPtr*, int>)T(ad)[6])(ad, &f2, &fa); Marshal.Release(ad);
        uint* d = stackalloc uint[12] { (uint)l, (uint)h, 87, 0, 1, 0, 0x20, 2, 0, 4, 3, 0x40 }; IntPtr o = 0; int r = ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, void*, void*, IntPtr, IntPtr*, int>)T(fa)[15])(fa, g.Dev, Fenetre, d, null, 0, &o); if (r >= 0) ((delegate* unmanaged<IntPtr, IntPtr, uint, int>)T(fa)[8])(fa, Fenetre, 3); Marshal.Release(fa); if (r < 0) { DestroyWindow(Fenetre); Graphique.Ok(r, "Voile"); }
        _chaine = Regard.Demander(o, "a8be2ac4-199f-4946-b331-79599fb98de7"); Marshal.Release(o); ((delegate* unmanaged<IntPtr, uint, int>)T(_chaine)[31])(_chaine, 1); _attente = ((delegate* unmanaged<IntPtr, IntPtr>)T(_chaine)[33])(_chaine); IntPtr b = 0; var it = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); Graphique.Ok(((delegate* unmanaged<IntPtr, uint, Guid*, IntPtr*, int>)T(_chaine)[9])(_chaine, 0, &it, &b), "Voile"); _cibles[0] = g.Vue(9, b); Tampon = b;
    }
    /// <summary>0 si Windows a accepté de faire passer nos images avant les calculs de fond.</summary>
    public int Priorite { get; private set; }
    public IntPtr Tampon { get; private set; } public IntPtr Cible => _cibles[0];
    public bool Attendre(uint ms) => Native.WaitForSingleObject(_attente, ms) == 0;
    /// <summary>Numéro du dernier passage à l'écran et tour d'écran où il a eu lieu, pour savoir si l'on arrive à temps.</summary>
    public bool Passage(out uint image, out uint tour) { uint* s = stackalloc uint[8]; bool ok = ((delegate* unmanaged<IntPtr, void*, int>)T(_chaine)[16])(_chaine, s) >= 0; image = s[0]; tour = s[1]; return ok; }
    public int Presenter() => ((delegate* unmanaged<IntPtr, uint, uint, int>)T(_chaine)[8])(_chaine, 1, 0);
    public void Montrer(bool oui) { if (oui == _vu) return; _vu = oui; ShowWindow(Fenetre, oui ? 4 : 0); if (oui) SetWindowPos(Fenetre, -1, 0, 0, 0, 0, 0x13); }
    public bool Vu => _vu;
    public void Suivre(int x, int y) { if (x == _x && y == _y) return; _x = x; _y = y; SetWindowPos(Fenetre, -1, x, y, 0, 0, 0x11); }
    public static void Pomper() { while (PeekMessageW(out var m, 0, 0, 0, 1)) DispatchMessageW(ref m); }
    public void Dispose() { Montrer(false); for (int i = 0; i < _cibles.Length; i++) Graphique.Lacher(ref _cibles[i]); var t = Tampon; Graphique.Lacher(ref t); Tampon = 0; if (_attente != 0) Native.CloseHandle(_attente); Graphique.Lacher(ref _chaine); if (Fenetre != 0) DestroyWindow(Fenetre); Fenetre = 0; }
}

public readonly record struct MesureMirage(double Vraies, double Montrees, double RetardMs, double TravailMs, int Hz, double Souris, double Manques);

/// <summary>Suit le balayage de l'écran, pour peindre au tout dernier moment : plus on peint tard, plus l'image est fraîche.</summary>
sealed class Balayage : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)] struct OPENGDI { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string nom; public uint carte; public long luid; public uint source; }
    [StructLayout(LayoutKind.Sequential)] struct VBL { public uint carte, appareil, source; }
    [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromGdiDisplayName(ref OPENGDI o); [DllImport("gdi32.dll")] static extern int D3DKMTWaitForVerticalBlankEvent(ref VBL v); [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint h);
    volatile bool _fin; readonly Thread _t; double _tour, _phase; readonly object _l = new();
    public Balayage(string ecran, int hz)
    {
        _tour = Stopwatch.Frequency / (double)hz; _phase = Stopwatch.GetTimestamp(); _t = new Thread(() =>
        {
            var o = new OPENGDI { nom = ecran }; if (D3DKMTOpenAdapterFromGdiDisplayName(ref o) != 0) return; try
            {
                var v = new VBL { carte = o.carte, source = o.source }; int faux = 0; while (!_fin) { if (D3DKMTWaitForVerticalBlankEvent(ref v) != 0) { if (++faux > 20) return; Thread.Sleep(5); continue; } double n = Stopwatch.GetTimestamp(); lock (_l) { double k = Math.Max(1, Math.Round((n - _phase) / _tour)), e = n - (_phase + k * _tour); if (Math.Abs(e) > _tour * .4 && k < 4) { _phase = n; continue; } if (k > 20) { _phase = n; continue; } _phase += k * _tour; if (e < 0) { _phase += e; _tour += e * .02 / k; } else { _phase += e * .06; _tour += e * .002 / k; } } }
            }
            finally { D3DKMTCloseAdapter(ref o.carte); }
        }) { IsBackground = true, Name = "Balayage", Priority = ThreadPriority.Highest }; _t.Start();
    }
    public double Tour { get { lock (_l) return _tour; } }
    /// <summary>Prochain tour d'écran après cet instant.</summary>
    public double Apres(double t) { lock (_l) return _phase + Math.Max(0, Math.Ceiling((t - _phase) / _tour)) * _tour; }
    public void Dispose() { _fin = true; _t.Join(300); }
}

/// <summary>Écoute la souris sans la gêner, comme le font les jeux : seulement ses déplacements, jamais les clics ni le clavier.</summary>
sealed unsafe class Souris : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct RID { public ushort page, usage; public uint f; public IntPtr h; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RID* d, uint n, uint t); [DllImport("user32.dll")] static extern uint GetRawInputBuffer(byte* d, ref uint t, uint e);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string c, string n, uint s, int x, int y, int l, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr z); [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h); [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjects(uint n, IntPtr h, bool t, uint ms, uint q);
    [StructLayout(LayoutKind.Sequential)] struct CI { public int cb, f; public IntPtr h; public int x, y; } [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CI c);
    volatile bool _fin; readonly Thread _t; readonly Action<long, double, double> _dit; long _depuis; int _x, _y; double _chemin;
    public Souris(Action<long, double, double> dit) { _dit = dit; _t = new Thread(Ecouter) { IsBackground = true, Name = "Souris", Priority = ThreadPriority.Highest }; _t.Start(); }
    /// <summary>Le jeu tient-il la souris ? Curseur caché, ou cloué sur place pendant que la main bouge.</summary>
    public bool Tenue { get { var c = new CI { cb = sizeof(CI) }; if (!GetCursorInfo(ref c) || (c.f & 1) == 0) return true; long n = Stopwatch.GetTimestamp(); if (c.x != _x || c.y != _y) { _x = c.x; _y = c.y; _depuis = n; _chemin = 0; } return _chemin > 40 && Stopwatch.GetElapsedTime(_depuis, n).TotalMilliseconds > 120; } }
    void Ecouter()
    {
        var h = CreateWindowExW(0, "Static", "Survolt Souris", 0, 0, 0, 0, 0, -3, 0, 0, 0); if (h == 0) return; var r = new RID { page = 1, usage = 2, f = 0x100, h = h }; if (!RegisterRawInputDevices(&r, 1, (uint)sizeof(RID))) { DestroyWindow(h); return; } var b = (byte*)NativeMemory.AlignedAlloc(1 << 16, 16); try
        {
            while (!_fin)
            {
                MsgWaitForMultipleObjects(0, 0, false, 200, 0x400); long t = Stopwatch.GetTimestamp(); double dx = 0, dy = 0; while (true) { uint n = 1 << 16; uint k = GetRawInputBuffer(b, ref n, 24); if (k is 0 or uint.MaxValue) break; byte* p = b; for (uint i = 0; i < k; i++) { if (*(uint*)p == 0 && (*(ushort*)(p + 24) & 1) == 0) { dx += *(int*)(p + 36); dy += *(int*)(p + 40); } p += (*(uint*)(p + 4) + 7) & ~7u; } } Voile.Pomper(); if (dx != 0 || dy != 0) { _chemin += Math.Abs(dx) + Math.Abs(dy); _dit(Mirage.Heure(t), dx, dy); } Thread.Sleep(1);
            }
        }
        finally { r.f = 1; r.h = 0; RegisterRawInputDevices(&r, 1, (uint)sizeof(RID)); NativeMemory.AlignedFree(b); DestroyWindow(h); }
    }
    public void Dispose() { _fin = true; _t.Join(400); }
}

/// <summary>
/// Mirage : le jeu dessine 40 ou 60 images, l'écran en montre 120, 144 ou 180. Celles qui manquent sont tissées entre deux vraies images du jeu : rien n'est
/// deviné. La rotation de la tête est calculée à part et suit la souris, pour que le regard ne traîne pas derrière la main.
/// </summary>
public sealed class Mirage : IDisposable
{
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref P p); [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Native.RECT r); [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h); [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int e); [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Native.RECT r, int n); [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint p); [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint p);
    [DllImport("gdi32.dll")] static extern int D3DKMTSetProcessSchedulingPriorityClass(IntPtr h, int c); [StructLayout(LayoutKind.Sequential)] struct P { public int X, Y; }
    readonly IntPtr _jeu; readonly Thread _t; volatile bool _fin; readonly bool _toujours; readonly int _finesse; public string? Erreur { get; private set; } public bool Actif => _t.IsAlive && !_fin; public MesureMirage Mesure { get; private set; } public event Action? Arrete; public Action<Graphique, IntPtr, int, int, Meneur>? Controle;

    /// <summary>« toujours » : peint même si le jeu n'est pas au premier plan, pour les contrôles. « finesse » 2 : recherche allégée pour une carte graphique déjà pleine.</summary>
    public Mirage(IntPtr fenetreJeu, bool toujours = false, int finesse = 1)
    {
        _jeu = fenetreJeu; _toujours = toujours; _finesse = finesse; _t = new Thread(() => { try { Boucle(); } catch (Exception e) { Erreur = e.Message; Log.Write("Mirage : " + e); } finally { _fin = true; try { Arrete?.Invoke(); } catch { } } }) { IsBackground = true, Name = "Mirage", Priority = ThreadPriority.Highest }; _t.Start();
    }
    /// <summary>Raison pour laquelle Mirage ne peut pas servir ici, ou rien si tout va bien.</summary>
    public static string? Empechement(IntPtr h) => h == 0 || !IsWindow(h) ? "La fenêtre du jeu est introuvable." : SHQueryUserNotificationState(out int e) == 0 && e == 3 ? "Le jeu est en plein écran exclusif : passe-le en « fenêtré sans bordure » dans ses options vidéo." : null;

    internal static long Heure(long jeton) => (long)(jeton * (1e7 / Stopwatch.Frequency));
    void Boucle()
    {
        // Nos images demandent moins d'un demi-millième de seconde à la carte graphique : elles passent avant tout le reste, sinon elles arrivent trop tard.
        // Il faut la demander avant d'ouvrir la carte graphique : demandée après, elle ne vaut que pour le départ suivant (mesuré : 38 images manquées par seconde,
        // puis zéro). On la garde ensuite, car une fois rendue elle ne revient plus vraiment
        if (D3DKMTSetProcessSchedulingPriorityClass(Native.GetCurrentProcess(), 5) != 0) D3DKMTSetProcessSchedulingPriorityClass(Native.GetCurrentProcess(), 4); using var g = new Graphique(); timeBeginPeriod(1); var (ecran, hz) = EcranDe(_jeu); hz = Math.Max(30, hz); GetClientRect(_jeu, out var cr); int l = cr.Right & ~1, h = cr.Bottom & ~1; if (l < 200 || h < 150) throw new InvalidOperationException("La fenêtre du jeu est trop petite."); var o = new P(); ClientToScreen(_jeu, ref o);
        using var regard = new Regard(g, _jeu); using var voile = new Voile(g, o.X, o.Y, l, h); using var ant = new Tisseur(g, l, h, _finesse + (l > 2000 ? 1 : 0)); var men = new Meneur(ant); men.Main.AppartDuFil = true; using var souris = new Souris(men.Main.Bouger); using var bal = new Balayage(ecran, hz);
        var minuteur = Native.CreateWaitableTimerExW(IntPtr.Zero, null, 2, 0x1F0003); double ms = Stopwatch.Frequency / 1000.0, marge = 2.4, vise = 0, travail = 0, retard = 0; long dernier = Stopwatch.GetTimestamp(); int vraies = 0, montrees = 0, manques = 0, tours = 0; uint im0 = 0, to0 = 0; var chrono = Stopwatch.StartNew();
        void Prendre(IntPtr tex)
        {
            var q = new P(); ClientToScreen(_jeu, ref q); o = q; int dx = 0, dy = 0; if (DwmGetWindowAttribute(_jeu, 9, out var e, 16) == 0) { dx = q.X - e.Left; dy = q.Y - e.Top; } dx = Math.Clamp(dx, 0, Math.Max(0, regard.L - l)); dy = Math.Clamp(dy, 0, Math.Max(0, regard.H - h)); if (ant.EnAttente) men.Conclure(true); g.CopierZone(ant.Place.Tex, tex, dx, dy, Math.Min(l, regard.L - dx), Math.Min(h, regard.H - dy));
        }
        void Dormir(double jusque) { double r = (jusque - Stopwatch.GetTimestamp()) / ms; if (r < .15) return; long d = -(long)(Math.Min(r - .1, 1) * 1e4); if (minuteur != 0 && Native.SetWaitableTimer(minuteur, ref d, 0, IntPtr.Zero, IntPtr.Zero, false)) Native.WaitForSingleObject(minuteur, 20); else Thread.Sleep(1); }
        try
        {
            while (!_fin)
            {
                Voile.Pomper(); if (tours++ % 30 == 0) { if (!IsWindow(_jeu)) break; GetClientRect(_jeu, out var r); if (!IsIconic(_jeu) && (Math.Abs(r.Right - l) > 1 || Math.Abs(r.Bottom - h) > 1)) { Erreur = "taille"; break; } men.CurseurCache = _toujours || souris.Tenue; }
                if (!_toujours && Native.GetForegroundWindow() != _jeu || IsIconic(_jeu)) { voile.Montrer(false); Thread.Sleep(40); while (regard.Suivante(_ => { }, out _, out _)) { } men.Oublier(); continue; }
                // On guette la prochaine vraie image jusqu'au dernier moment utile, puis on peint juste avant que l'écran ne se rafraîchisse
                double tour = bal.Tour; vise = bal.Apres(Math.Max(Stopwatch.GetTimestamp() + marge * ms, vise + marge * ms + tour * .5)) - marge * ms; while (true)
                {
                    if (regard.Suivante(Prendre, out long quand, out int n)) { men.Recevoir(quand, n); vraies += n; dernier = Stopwatch.GetTimestamp(); } men.Conclure(); if (Stopwatch.GetTimestamp() >= vise || _fin) break; Dormir(vise);
                }
                double silence = Stopwatch.GetElapsedTime(dernier).TotalMilliseconds; if (silence > 400) { voile.Montrer(false); men.Oublier(); Thread.Sleep(4); continue; } if (ant.Vraies < 3) continue; voile.Suivre(o.X, o.Y); if (voile.Vu && !voile.Attendre(30)) continue;
                long debut = Stopwatch.GetTimestamp(); ant.Peindre(voile.Cible, men.Viser(Heure(debut))); Controle?.Invoke(g, voile.Tampon, l, h, men); int p = voile.Presenter(); travail += (Stopwatch.GetElapsedTime(debut).TotalMilliseconds - travail) * .05; voile.Montrer(true); montrees++; if (p < 0) throw new InvalidOperationException($"L'affichage s'est arrêté (0x{p:X8})");
                // Une image arrivée trop tard pour son tour d'écran : on partira un peu plus tôt. Tout va bien : on repousse le départ, pour rester au plus frais
                if (voile.Passage(out var im, out var to) && im != im0) { if (im0 != 0 && im > im0) { int perdus = (int)(to - to0) - (int)(im - im0); if (perdus > 0 && perdus < 8) { manques += perdus; marge = Math.Min(marge + .25, tour / ms * .75); } else marge = Math.Max(1.3, marge - .004); } im0 = im; to0 = to; }
                retard += ((debut - dernier) / ms - retard) * .02; if (chrono.ElapsedMilliseconds >= 1000) { double s = chrono.Elapsed.TotalSeconds; Mesure = new(vraies / s, montrees / s, marge + tour / ms, travail, hz, men.Main.Confiance, manques / s); vraies = montrees = manques = 0; chrono.Restart(); }
            }
        }
        finally { timeEndPeriod(1); if (minuteur != 0) Native.CloseHandle(minuteur); }
    }
    static (string nom, int hz) EcranDe(IntPtr h) { var mi = new MIX { cb = Marshal.SizeOf<MIX>() }; if (GetMonitorInfoW(Native.MonitorFromWindow(h, 2), ref mi)) { var d = new Native.DEVMODE { dmSize = (ushort)Marshal.SizeOf<Native.DEVMODE>() }; if (Native.EnumDisplaySettingsW(mi.nom, -1, ref d) && d.dmDisplayFrequency > 1) return (mi.nom, (int)d.dmDisplayFrequency); } return (@"\\.\DISPLAY1", DisplayInfo.Hz); }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct MIX { public int cb; public Native.RECT a, b; public uint f; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string nom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr m, ref MIX i);
    /// <summary>Plus grande fenêtre visible d'un jeu.</summary>
    public static IntPtr FenetreDe(ISet<int> pids) { IntPtr m = 0; long aire = 0; Native.EnumWindows((h, _) => { Native.GetWindowThreadProcessId(h, out int p); if (!pids.Contains(p) || !Native.IsWindowVisible(h) || !GetClientRect(h, out var r)) return true; long a = (long)r.Right * r.Bottom; if (a > aire) { aire = a; m = h; } return true; }, 0); return m; }
    public void Dispose() { _fin = true; if (Thread.CurrentThread != _t) _t.Join(3000); }
}
