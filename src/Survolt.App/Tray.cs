using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace Survolt.App;

/// <summary>Icône près de l'horloge et raccourcis clavier globaux.</summary>
public sealed class Tray : IDisposable
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct NOTIFYICONDATA
    {
        public int cbSize; public IntPtr hWnd; public uint uID, uFlags, uCallbackMessage; public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip; public uint dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo; public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle; public uint dwInfoFlags; public Guid guidItem; public IntPtr hBalloonIcon;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIconW(uint m, ref NOTIFYICONDATA d);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr CreateIconFromResourceEx(byte[] b, int n, bool icon, uint ver, int cx, int cy, uint f);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string s);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);

    readonly HwndSource _w; readonly uint _restart = RegisterWindowMessageW("TaskbarCreated"); readonly IntPtr _on, _off; string _tip = ""; bool _auto = true;
    public static bool RaccourciFenetre { get; private set; } = true; public static bool RaccourciMini { get; private set; } = true;

    public Tray()
    {
        _w = new HwndSource(new HwndSourceParameters("SurvoltTray") { Width = 0, Height = 0, WindowStyle = 0 }); _w.AddHook(Hook);
        _on = Icon(true); _off = Icon(false); Send(0);
        RaccourciFenetre = RegisterHotKey(_w.Handle, 1, 0x4003, 'S'); RaccourciMini = RegisterHotKey(_w.Handle, 2, 0x4003, 'F'); RegisterHotKey(_w.Handle, 3, 0x4003, 'M'); // Ctrl+Alt
    }

    static IntPtr Icon(bool on)
    {
        int s = Math.Max(16, GetSystemMetrics(49)); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(Marque.Bitmap(s, on)));
        using var m = new MemoryStream(); e.Save(m); var b = m.ToArray(); return CreateIconFromResourceEx(b, b.Length, true, 0x30000, s, s, 0);
    }
    void Send(uint msg, string? title = null, string? text = null)
    {
        if (App.Essai) return; // une instance de contrôle ne se montre nulle part
        var d = new NOTIFYICONDATA { hWnd = _w.Handle, uID = 1, uFlags = 1 | 2 | 4 | 0x80, uCallbackMessage = 0x8001, hIcon = _auto ? _on : _off, szTip = _tip.Length > 120 ? _tip[..120] : _tip, szInfo = text ?? "", szInfoTitle = title ?? "" };
        if (text != null) { d.uFlags |= 0x10; d.dwInfoFlags = 0x10; }
        d.cbSize = Marshal.SizeOf<NOTIFYICONDATA>(); Shell_NotifyIconW(msg, ref d);
    }

    public void Bulle(string title, string text) => Send(1, title, text);

    public void Tick()
    {
        var m = App.Moteur; var s = m.Monitor.Last; bool auto = m.Settings.Auto;
        var tip = $"Survolt {(auto ? "" : "(Auto coupé)")}\nProcesseur {s.Cpu:0} %, carte graphique {s.Gpu.Load:0} %" + (m.GameFps.Valid ? $"\n{m.GameFps.Average:0} FPS" : "");
        if (tip != _tip || auto != _auto) { _tip = tip; _auto = auto; Send(1); }
    }

    IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if ((uint)msg == _restart) Send(0); // l'explorateur a redémarré : on remet l'icône
        else if (msg == 0x312) { if (w == 1) { if (App.Fenetre.IsVisible && App.Fenetre.IsActive) App.Fenetre.Reduire(); else App.Fenetre.Montrer(); } else if (w == 3) { var s = App.Moteur.Systemes; s.Regler("mirage", !s.Actif("mirage")); App.Moteur.Say(s.Actif("mirage") ? "Mirage allumé" : "Mirage coupé"); } else ((App)Application.Current).BasculerMini(); }
        else if (msg == 0x8001) switch ((int)l & 0xFFFF) { case 0x202: App.Fenetre.Montrer(); break; case 0x205: Menu(); break; }
        return IntPtr.Zero;
    }

    void Menu()
    {
        var m = App.Moteur; var c = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
        void Add(string t, Action a, bool check = false) { var i = new MenuItem { Header = t, IsChecked = check }; i.Click += (_, _) => a(); c.Items.Add(i); }
        Add("Ouvrir Survolt", App.Fenetre.Montrer);
        Add("Pilote automatique", () => { m.Settings.Auto = !m.Settings.Auto; m.SaveSettings(); App.Fenetre.Tick(); }, m.Settings.Auto);
        Add("Mini-affichage", ((App)Application.Current).BasculerMini, m.Settings.MiniAffichage);
        Add("Quitter et tout remettre au repos", ((App)Application.Current).Fermer);
        SetForegroundWindow(_w.Handle); c.IsOpen = true;
    }

    public void Dispose() { UnregisterHotKey(_w.Handle, 1); UnregisterHotKey(_w.Handle, 2); UnregisterHotKey(_w.Handle, 3); Send(2); DestroyIcon(_on); DestroyIcon(_off); _w.Dispose(); }
}
