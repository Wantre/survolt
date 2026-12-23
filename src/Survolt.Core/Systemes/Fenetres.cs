using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>Qui a une fenêtre, et qui en montre une.</summary>
public static unsafe class Fenetres
{
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint t, out IntPtr r);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);

    public sealed record Relevé(HashSet<int> Visibles, HashSet<int> Toutes);
    /// <summary>Visibles : à l'écran et pas réduites. Toutes : y compris cachées, comme celles des applis rangées près de l'horloge.</summary>
    public static Relevé Lire()
    {
        var v = new HashSet<int>(); var t = new HashSet<int>();
        Native.EnumWindows((h, _) => { Native.GetWindowThreadProcessId(h, out int p); t.Add(p); if (!v.Contains(p) && Montree(h)) v.Add(p); return true; }, 0); return new(v, t);
    }
    static bool Montree(IntPtr h) => Native.IsWindowVisible(h) && !IsIconic(h) && Native.GetWindowRect(h, out var r) && r.Right - r.Left > 60 && r.Bottom - r.Top > 40 && (DwmGetWindowAttribute(h, 14, out int c, 4) != 0 || c == 0);
    /// <summary>Vrai dès que ce programme, ou un de ses enfants, montre une fenêtre.</summary>
    public static bool Montre(ISet<int> pids) { bool oui = false; Native.EnumWindows((h, _) => { Native.GetWindowThreadProcessId(h, out int p); if (pids.Contains(p) && Montree(h)) { oui = true; return false; } return true; }, 0); return oui; }
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr h, int c, void* b, int l, out int r);
    [DllImport("kernel32.dll")] static extern bool ReadProcessMemory(IntPtr h, IntPtr a, void* b, nint n, out nint lu);
    /// <summary>Variable d'environnement d'un autre programme, lue telle qu'il la voit. Null s'il est protégé.</summary>
    public static string? Variable(int pid, string nom)
    {
        if (pid == 0) return null; var h = Native.OpenProcess(0x0410, false, pid); if (h == IntPtr.Zero) return null;
        try
        {
            var b = stackalloc IntPtr[6]; if (NtQueryInformationProcess(h, 0, b, 48, out _) != 0) return null; IntPtr par, env; nint n; if (!ReadProcessMemory(h, b[1] + 0x20, &par, 8, out _) || !ReadProcessMemory(h, par + 0x80, &env, 8, out _) || !ReadProcessMemory(h, par + 0x3F0, &n, 8, out _) || n is <= 0 or > 1 << 20) return null;
            var t = new char[n / 2]; fixed (char* p = t) if (!ReadProcessMemory(h, env, p, n / 2 * 2, out _)) return null; foreach (var l in new string(t).Split('\0')) if (l.Length > nom.Length && l[nom.Length] == '=' && l.StartsWith(nom, StringComparison.OrdinalIgnoreCase)) return l[(nom.Length + 1)..]; return null;
        }
        finally { Native.CloseHandle(h); }
    }

    public static void Fermer(ISet<int> pids) => Native.EnumWindows((h, _) => { Native.GetWindowThreadProcessId(h, out int p); if (pids.Contains(p) && Native.IsWindowVisible(h)) PostMessageW(h, 0x10, 0, 0); return true; }, 0);

    /// <summary>Temps que mettent les fenêtres ouvertes à répondre à un simple bonjour, en millisecondes. C'est ce que l'on ressent comme de la lourdeur.</summary>
    public static double Reponse()
    {
        var l = new List<double>(); Native.EnumWindows((h, _) => { if (!Montree(h)) return true; long t = System.Diagnostics.Stopwatch.GetTimestamp(); SendMessageTimeoutW(h, 0, 0, 0, 2, 400, out IntPtr _); l.Add(System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds); return l.Count < 40; }, 0);
        if (l.Count == 0) return 0; l.Sort(); return l[(int)(l.Count * .9)];
    }
}
