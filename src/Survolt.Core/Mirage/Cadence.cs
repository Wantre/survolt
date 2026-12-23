using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Survolt.Core;

/// <summary>
/// Cadence : mesure la vraie fréquence de l'écran, le met à son maximum, et propose de le pousser un peu au-delà.
/// L'essai est sans danger pour l'image : rien n'est enregistré tant que l'utilisateur n'a pas dit « je vois bien », et un second programme
/// rétablit l'écran au bout de quinze secondes même si Survolt s'est arrêté entre-temps.
/// </summary>
public static unsafe class Cadence
{
    // ---------------- mesure
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)] struct OPENGDI { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string nom; public uint carte; public long luid; public uint source; }
    [StructLayout(LayoutKind.Sequential)] struct VBL { public uint carte, appareil, source; }
    [DllImport("gdi32.dll")] static extern int D3DKMTOpenAdapterFromGdiDisplayName(ref OPENGDI o); [DllImport("gdi32.dll")] static extern int D3DKMTWaitForVerticalBlankEvent(ref VBL v); [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint h);
    /// <summary>Fréquence mesurée sur le signal de l'écran lui-même, pas celle qu'il annonce. 0 si la mesure est impossible.</summary>
    public static double Mesurer(string appareil, double secondes = 1)
    {
        var o = new OPENGDI { nom = appareil }; if (D3DKMTOpenAdapterFromGdiDisplayName(ref o) != 0) return 0; try
        {
            var v = new VBL { carte = o.carte, source = o.source }; if (D3DKMTWaitForVerticalBlankEvent(ref v) != 0) return 0; var l = new List<double>(); long a = Stopwatch.GetTimestamp(), debut = a; while (Stopwatch.GetElapsedTime(debut).TotalSeconds < secondes && l.Count < 2000) { if (D3DKMTWaitForVerticalBlankEvent(ref v) != 0) break; long b = Stopwatch.GetTimestamp(); l.Add((b - a) / (double)Stopwatch.Frequency); a = b; } return DepuisIntervalles(l);
        }
        finally { D3DKMTCloseAdapter(ref o.carte); }
    }
    /// <summary>Compte les tours d'écran sur une durée de plus en plus longue : un réveil en retard ne fausse plus rien.</summary>
    public static double DepuisIntervalles(IReadOnlyList<double> l)
    {
        if (l.Count < 8) return 0; double tour = l.Order().ElementAt(l.Count / 2); if (tour <= 0) return 0; double t = 0; var sommes = l.Select(x => t += x).ToArray(); for (int k = 8; ; k = Math.Min(l.Count, k * 3 / 2)) { double n = Math.Round(sommes[k - 1] / tour); if (n > 0) tour = sommes[k - 1] / n; if (k == l.Count) break; }
        // Droite passant au mieux par tous les tours : les réveils en retard s'annulent
        double mx = 0, my = 0, xy = 0, xx = 0; var n2 = sommes.Select(x => Math.Round(x / tour)).ToArray(); mx = n2.Average(); my = sommes.Average(); for (int i = 0; i < n2.Length; i++) { xy += (n2[i] - mx) * (sommes[i] - my); xx += (n2[i] - mx) * (n2[i] - mx); } return xx > 0 && xy > 0 ? xx / xy : 1 / tour;
    }

    // ---------------- réglage ordinaire
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string? dev, ref Native.DEVMODE m, IntPtr h, uint f, IntPtr p); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string? dev, IntPtr m, IntPtr h, uint f, IntPtr p);
    public static bool Regler(string appareil, int hz)
    {
        var d = new Native.DEVMODE { dmSize = (ushort)Marshal.SizeOf<Native.DEVMODE>() }; if (!Native.EnumDisplaySettingsW(appareil, -1, ref d)) return false; d.dmDisplayFrequency = (uint)hz; d.dmFields = 0x400000 | 0x80000 | 0x100000; if (ChangeDisplaySettingsExW(appareil, ref d, 0, 2, 0) != 0) return false; int r = ChangeDisplaySettingsExW(appareil, ref d, 0, 1, 0); Log.Write($"Cadence : {appareil} à {hz} Hz ({r})"); return r == 0;
    }
    /// <summary>Met chaque écran à la plus haute fréquence qu'il annonce. Rend ceux qui ont changé, avec leur ancienne fréquence.</summary>
    public static List<(Screen ecran, int avant)> AuMaximum() { var r = new List<(Screen, int)>(); foreach (var s in DisplayInfo.Screens().Where(s => !s.Virtual && s.MaxHz > s.Hz)) if (Regler(s.Device, s.MaxHz)) r.Add((s, s.Hz)); return r; }

    // ---------------- au-delà du maximum annoncé (cartes NVIDIA)
    [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)] static extern IntPtr Query(uint id);
    const int TailleTiming = 96, TailleEcran = 144, TailleEntree = 32;
    /// <summary>Signal envoyé à l'écran : dimensions totales, images par seconde et débit de points.</summary>
    public readonly record struct Signal(int LargeurVue, int LargeurTotale, int HauteurVue, int HauteurTotale, uint Horloge10kHz, uint MilliHz) { public double Hz => LargeurTotale * (double)HauteurTotale is > 0 and var t ? Horloge10kHz * 10_000.0 / t : 0; }
    static uint Identite(string appareil) { var f = (delegate* unmanaged[Cdecl]<byte*, uint*, int>)Query(0xAE457190); if (f == null) return 0; uint id = 0; fixed (byte* n = Encoding.ASCII.GetBytes(appareil + "\0")) return f(n, &id) == 0 ? id : 0; }
    static bool LireTiming(uint id, byte* t)
    {
        var f = (delegate* unmanaged[Cdecl]<uint, void*, void*, int>)Query(0x175167E9); if (f == null) return false; byte* e = stackalloc byte[TailleEntree]; new Span<byte>(e, TailleEntree).Clear(); *(uint*)e = TailleEntree | 1 << 16; int r = f(id, e, t); if (r != 0) Log.Write($"Cadence : lecture du signal refusée ({r})"); return r == 0; // type 0 : signal en cours
    }
    static Signal Decoder(byte* t) => new(*(ushort*)t, *(ushort*)(t + 8), *(ushort*)(t + 12), *(ushort*)(t + 20), *(uint*)(t + 28), *(uint*)(t + 40));
    public static Signal? Lire(string appareil) { if (!NvidiaDriver.Available || Identite(appareil) is not (> 0 and var id)) return null; byte* t = stackalloc byte[TailleTiming + 32]; new Span<byte>(t, TailleTiming + 32).Clear(); return LireTiming(id, t) ? Decoder(t) : null; }

    /// <summary>Marches raisonnables au-dessus du maximum : au plus 15 %, par pas de 5 Hz.</summary>
    public static List<int> Marches(int max) { var l = new List<int>(); for (int h = (max / 5 + 1) * 5; h <= max * 1.15 && l.Count < 5; h += 5) l.Add(h); return l; }
    /// <summary>Même image, même découpage : seule l'horloge change. C'est ce qui a le plus de chances d'être accepté par l'écran.</summary>
    public static (uint horloge, uint milliHz) Pousser(Signal s, double hz) => ((uint)Math.Round(hz * s.LargeurTotale * s.HauteurTotale / 10_000.0), (uint)Math.Round(hz * 1000));

    public static string Commander(string appareil, double hz)
    {
        uint id = Identite(appareil); if (id == 0) return "Cet écran n'est pas branché sur une carte NVIDIA."; byte* c = stackalloc byte[TailleEcran]; new Span<byte>(c, TailleEcran).Clear(); byte* t = c + 44; if (!LireTiming(id, t)) return "Le pilote n'a pas donné le signal de l'écran."; var s = Decoder(t); if (s.LargeurVue < 640 || s.Hz < 20) return "Le signal de l'écran n'a pas pu être lu.";
        var (h, m) = Pousser(s, hz); *(uint*)(t + 28) = h; *(ushort*)(t + 36) = (ushort)Math.Round(hz); *(uint*)(t + 40) = m; *(uint*)(t + 52) = 0; *(uint*)c = TailleEcran | 1 << 16; *(uint*)(c + 4) = (uint)s.LargeurVue; *(uint*)(c + 8) = (uint)s.HauteurVue; *(uint*)(c + 12) = 32; *(uint*)(c + 16) = 21; *(float*)(c + 28) = 1; *(float*)(c + 32) = 1; *(float*)(c + 36) = 1; *(float*)(c + 40) = 1;
        var f = (delegate* unmanaged[Cdecl]<uint*, uint, void*, int>)Query(0x1F7DB630); if (f == null) return "Ce pilote ne sait pas essayer une fréquence."; int r = f(&id, 1, c); Log.Write($"Cadence : essai de {hz} Hz sur {appareil} ({r})"); return r == 0 ? "" : "L'écran ou le pilote refuse cette fréquence.";
    }
    public static void Annuler(string appareil) { uint id = Identite(appareil); var f = (delegate* unmanaged[Cdecl]<uint*, uint, int>)Query(0xCBBD40F0); int r = id != 0 && f != null ? f(&id, 1) : -1; int w = ChangeDisplaySettingsExW(null, 0, 0, 0, 0); Log.Write($"Cadence : retour au signal d'origine ({r}, {w})"); }
    static bool Enregistrer(string appareil) { uint id = Identite(appareil); var f = (delegate* unmanaged[Cdecl]<uint*, uint, uint, uint, int>)Query(0x49882876); return id != 0 && f != null && f(&id, 1, 1, 1) == 0; }

    /// <summary>Un essai en cours. Sans « Garder », tout revient en place tout seul.</summary>
    public sealed class Essai : IDisposable
    {
        public const int Delai = 15; readonly string _app; readonly EventWaitHandle _garde; readonly Process? _veille; bool _fini; public string Erreur { get; } = ""; public double Hz { get; } public DateTime Fin { get; }
        public Essai(string appareil, double hz, string? moi = null)
        {
            _app = appareil; Hz = hz; Fin = DateTime.Now.AddSeconds(Delai); var nom = "SurvoltCadence" + Environment.ProcessId + "_" + Environment.TickCount64; _garde = new(false, EventResetMode.ManualReset, nom); var i = new ProcessStartInfo(moi ?? Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true }; foreach (var x in new[] { "--veille-ecran", appareil, nom, (Delai + 2).ToString() }) i.ArgumentList.Add(x);
            // Le gardien d'abord : s'il ne démarre pas, on n'essaie rien
            _veille = Process.Start(i); if (_veille == null || _veille.WaitForExit(700)) { Erreur = "Le gardien de l'écran n'a pas démarré : essai annulé."; _fini = true; return; } Erreur = Commander(appareil, hz); if (Erreur != "") { _fini = true; _garde.Set(); }
        }
        public bool Garder() { if (_fini) return false; _fini = true; bool ok = Enregistrer(_app); if (!ok) Annuler(_app); _garde.Set(); Log.Write($"Cadence : {Hz} Hz {(ok ? "gardés" : "non enregistrés")} sur {_app}"); return ok; }
        public void Dispose() { if (!_fini) { _fini = true; Annuler(_app); } _garde.Set(); _garde.Dispose(); _veille?.Dispose(); }
    }
    /// <summary>Le gardien, dans son propre programme : attend l'accord, sinon rétablit l'écran.</summary>
    public static int Veiller(string appareil, string nom, int secondes) { using var e = new EventWaitHandle(false, EventResetMode.ManualReset, nom); if (e.WaitOne(secondes * 1000)) return 0; _ = NvidiaDriver.Available; Annuler(appareil); return 1; }
}
