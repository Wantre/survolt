using System.Runtime.InteropServices;
using System.Text;

namespace Survolt.Core;

/// <summary>
/// Réglages du pilote NVIDIA, globaux ou par jeu, par l'interface officielle NVAPI
/// (celle qu'utilise le panneau de configuration NVIDIA).
/// </summary>
public static unsafe class NvidiaDriver
{
    [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr Query(uint id);

    public const uint PowerMode = 0x1057EB71;        // PREFERRED_PSTATE : 1 = performances maximales
    public const uint ShaderCacheSize = 0x00AC8497;  // en Mo, 0xFFFFFFFF = illimité
    public const uint PreRendered = 0x007BA09E;      // images préparées d'avance
    public const uint ThreadedGl = 0x20C1221E;       // OpenGL multi-cœurs : 1 = activé
    public const uint FrameLimit = 0x10835002;       // limite de FPS
    // Smooth Motion n'est pas accessible par l'interface publique (le pilote répond « réglage inconnu ») :
    // Survolt guide vers l'appli NVIDIA au lieu de passer par une fonction cachée du pilote.

    const int SettingSize = 12320;
    const uint SettingVer = SettingSize | (1 << 16);
    const int OffId = 4 + 4096, OffType = OffId + 4, OffLoc = OffId + 8, OffPredef = OffId + 20, OffCur = OffPredef + 4100;
    const int ProfileSize = 4 + 4096 + 4 * 4;        // version, nom, gpu, prédéfini, nbApps, nbRéglages
    const uint ProfileVer = ProfileSize | (1 << 16);
    const int AppSize = 4 + 4 + 4096 * 3;            // NVDRS_APPLICATION_V1
    const uint AppVer = AppSize | (1 << 16);

    static T? Fn<T>(uint id) where T : Delegate { var p = Query(id); return p == IntPtr.Zero ? null : Marshal.GetDelegateForFunctionPointer<T>(p); }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F0();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FOut(out IntPtr s);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F1(IntPtr s);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F1Out(IntPtr s, out IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int F2(IntPtr s, IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FGet(IntPtr s, IntPtr p, uint id, byte* setting);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FSet(IntPtr s, IntPtr p, byte* setting);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FDel(IntPtr s, IntPtr p, uint id);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FFindApp(IntPtr s, byte* name, out IntPtr p, byte* app);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FFindProfile(IntPtr s, byte* name, out IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FNewProfile(IntPtr s, byte* prof, out IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FNewApp(IntPtr s, IntPtr p, byte* app);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int FName(uint id, byte* name);

    static bool? _ok;
    /// <summary>Pour vérifier l'appli telle que la voit un PC sans carte NVIDIA : variable SURVOLT_SANS_NVIDIA=1.</summary>
    public static bool Ignore { get; } = Environment.GetEnvironmentVariable("SURVOLT_SANS_NVIDIA") == "1";
    public static bool Available
    {
        get
        {
            if (Ignore) return false; if (_ok is { } b) return b;
            try { _ok = Fn<F0>(0x0150E828)?.Invoke() == 0; } catch { _ok = false; }
            return _ok.Value;
        }
    }

    static T Session<T>(Func<IntPtr, T> f)
    {
        int r = Fn<FOut>(0x0694D52E)!(out var s);
        if (r != 0) throw new InvalidOperationException($"Pilote NVIDIA : ouverture refusée ({r})");
        try
        {
            if ((r = Fn<F1>(0x375DBD6B)!(s)) != 0) throw new InvalidOperationException($"Pilote NVIDIA : lecture refusée ({r})");
            return f(s);
        }
        finally { Fn<F1>(0xDAD9CFF8)!(s); }
    }

    static IntPtr BaseProfile(IntPtr s) => Fn<F1Out>(0xDA8466A0)!(s, out var p) == 0 ? p : throw new InvalidOperationException("Profil global NVIDIA introuvable");

    static void PutString(byte* p, string v) { for (int i = 0; i < Math.Min(v.Length, 2047); i++) ((char*)p)[i] = v[i]; }

    static IntPtr FindApp(IntPtr s, string exePath)
    {
        // On cherche d'abord par chemin complet puis par nom d'exe, comme le pilote
        foreach (var n in new[] { exePath.Replace('\\', '/').ToLowerInvariant(), Path.GetFileName(exePath).ToLowerInvariant() })
        {
            var app = new byte[AppSize]; var name = new byte[4096];
            fixed (byte* a = app) fixed (byte* nm = name)
            {
                *(uint*)a = AppVer; PutString(nm, n);
                if (Fn<FFindApp>(0xEEE566B2)!(s, nm, out var p, a) == 0) return p;
            }
        }
        return IntPtr.Zero;
    }

    static IntPtr CreateAppProfile(IntPtr s, string exePath, string title)
    {
        var pname = "Survolt - " + title;
        var name = new byte[4096]; IntPtr p;
        fixed (byte* nm = name)
        {
            PutString(nm, pname);
            if (Fn<FFindProfile>(0x7E4A9A0B)!(s, nm, out p) != 0)
            {
                var prof = new byte[ProfileSize];
                fixed (byte* b = prof)
                {
                    *(uint*)b = ProfileVer; PutString(b + 4, pname);
                    int r = Fn<FNewProfile>(0xCC176068)!(s, b, out p);
                    if (r != 0) throw new InvalidOperationException($"Profil NVIDIA non créé ({r})");
                }
            }
        }
        var app = new byte[AppSize];
        fixed (byte* a = app)
        {
            *(uint*)a = AppVer;
            PutString(a + 8, Path.GetFileName(exePath).ToLowerInvariant());
            PutString(a + 8 + 4096, title);
            int r = Fn<FNewApp>(0x4347A9DE)!(s, p, a);
            if (r != 0) throw new InvalidOperationException($"Jeu non ajouté au pilote NVIDIA ({r})");
        }
        return p;
    }

    static uint? Read(IntPtr s, IntPtr p, uint id, bool onlyOwn)
    {
        var b = new byte[SettingSize];
        fixed (byte* x = b)
        {
            *(uint*)x = SettingVer;
            if (Fn<FGet>(0x73BF8338)!(s, p, id, x) != 0) return null;
            // Emplacement 0 = réglé dans ce profil ; prédéfini = valeur d'usine du pilote
            if (onlyOwn && (*(uint*)(x + OffLoc) != 0 || *(uint*)(x + OffLoc + 4) != 0)) return null;
            return *(uint*)(x + OffCur);
        }
    }

    /// <summary>Valeur en vigueur. exePath vide = profil global.</summary>
    public static uint? Get(string exePath, uint id) => !Available ? null : Session(s =>
    {
        var p = exePath.Length == 0 ? BaseProfile(s) : FindApp(s, exePath);
        return p == IntPtr.Zero ? null : Read(s, p, id, false);
    });

    /// <summary>Valeur posée explicitement (null = le pilote utilise sa valeur d'usine).</summary>
    public static uint? GetOwn(string exePath, uint id) => !Available ? null : Session(s =>
    {
        var p = exePath.Length == 0 ? BaseProfile(s) : FindApp(s, exePath);
        return p == IntPtr.Zero ? null : Read(s, p, id, true);
    });

    /// <summary>Pose une valeur, ou rend la main au pilote si value est null.</summary>
    public static void Set(string exePath, string title, uint id, uint? value)
    {
        if (!Available) throw new InvalidOperationException("Aucun pilote NVIDIA");
        Session(s =>
        {
            var p = exePath.Length == 0 ? BaseProfile(s) : FindApp(s, exePath);
            if (p == IntPtr.Zero) { if (value == null) return 0; p = CreateAppProfile(s, exePath, title); }
            int r;
            if (value is { } v)
            {
                var b = new byte[SettingSize];
                fixed (byte* x = b) { *(uint*)x = SettingVer; *(uint*)(x + OffId) = id; *(uint*)(x + OffType) = 0; *(uint*)(x + OffCur) = v; r = Fn<FSet>(0x577DD202)!(s, p, x); }
            }
            else
            {
                // Valeur d'usine du profil si elle existe, sinon on retire simplement la nôtre
                r = Fn<FDel>(0x53F0381E)!(s, p, id);
                if (r != 0 || Read(s, p, id, true) != null) r = Fn<FDel>(0xE4A26362)!(s, p, id);
                if (Read(s, p, id, true) == null) r = 0;
            }
            if (r != 0) throw new InvalidOperationException($"Réglage NVIDIA refusé par le pilote ({r})");
            if ((r = Fn<F1>(0xFCBC7E14)!(s)) != 0) throw new InvalidOperationException(r == -137 ? "Les réglages NVIDIA demandent les droits administrateur" : $"Enregistrement NVIDIA refusé ({r})");
            return 0;
        });
    }

    /// <summary>Supprime le profil créé par Survolt pour un jeu.</summary>
    public static bool DeleteProfile(string title) => Available && Session(s =>
    {
        var name = new byte[4096];
        fixed (byte* nm = name)
        {
            PutString(nm, "Survolt - " + title);
            return Fn<FFindProfile>(0x7E4A9A0B)!(s, nm, out var p) == 0 && Fn<F2>(0x17093206)!(s, p) == 0 && Fn<F1>(0xFCBC7E14)!(s) == 0;
        }
    });

    public static string? SettingName(uint id)
    {
        if (!Available) return null;
        var b = new byte[4096];
        fixed (byte* p = b) return Fn<FName>(0xD61CBE6E)?.Invoke(id, p) == 0 ? new string((char*)p) : null;
    }

    /// <summary>Smooth Motion demande une RTX 40 ou 50.</summary>
    public static bool SupportsSmoothMotion => Nvml.Name is { } n && System.Text.RegularExpressions.Regex.IsMatch(n, @"RTX [45]0\d\d");
}
