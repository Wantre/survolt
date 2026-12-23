using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Survolt.App;

/// <summary>
/// Contrôle visuel : photographie chaque écran sans rien montrer. Le pilote y est suspendu.
/// « film:page » prend plusieurs images pendant le passage, « generique » filme le lancement.
/// </summary>
static class Captures
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int n);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Dib i, uint u, out IntPtr bits, IntPtr s, uint o);
    [StructLayout(LayoutKind.Sequential)] struct Dib { public int Taille, L, H; public short Plans, Bits; public int C, T, X, Y, U, I; }
    [StructLayout(LayoutKind.Sequential)] struct R { public int L, T, D, B; }

    static readonly List<Task> Ecritures = [];
    /// <summary>Filme la fenêtre en continu : images brutes dans film.raw, instants (ms) dans film.txt, à assembler avec ffmpeg.</summary>
    static Action Tourner(string dossier, double ips = 30)
    {
        var h = new WindowInteropHelper(App.Fenetre).Handle; bool fin = false; GetWindowRect(h, out var r); int w = r.D - r.L, t = r.B - r.T; var file = new System.Collections.Concurrent.BlockingCollection<byte[]>(400);
        var ecrit = Task.Run(() => { using var f = File.Create(Path.Combine(dossier, "film.raw")); foreach (var b in file.GetConsumingEnumerable()) f.Write(b); });
        var prend = new Thread(() =>
        {
            var e = GetDC(IntPtr.Zero); var m = CreateCompatibleDC(e); var i = new Dib { Taille = 40, L = w, H = -t, Plans = 1, Bits = 32 }; var b = CreateDIBSection(e, ref i, 0, out var bits, IntPtr.Zero, 0); var o = SelectObject(m, b); var c = Stopwatch.StartNew(); var ms = new List<string> { $"{w}x{t}" };
            for (int k = 0; !fin; k++) { double d = k * 1000 / ips - c.ElapsedMilliseconds; if (d > 0) Thread.Sleep((int)d); else k = (int)(c.ElapsedMilliseconds * ips / 1000); ms.Add(c.ElapsedMilliseconds.ToString()); PrintWindow(h, m, 2); var a = new byte[w * t * 4]; Marshal.Copy(bits, a, 0, a.Length); file.Add(a); }
            SelectObject(m, o); DeleteObject(b); DeleteDC(m); ReleaseDC(IntPtr.Zero, e); file.CompleteAdding(); File.WriteAllLines(Path.Combine(dossier, "film.txt"), ms);
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; prend.Start();
        lock (Ecritures) Ecritures.Add(ecrit); return () => { fin = true; prend.Join(); };
    }
    static void Photo(string chemin, Window? de = null)
    {
        var h = new WindowInteropHelper(de ?? App.Fenetre).Handle; GetWindowRect(h, out var r); int w = r.D - r.L, t = r.B - r.T; var e = GetDC(IntPtr.Zero); var m = CreateCompatibleDC(e); var b = CreateCompatibleBitmap(e, w, t); var o = SelectObject(m, b); PrintWindow(h, m, 2); SelectObject(m, o);
        var s = Imaging.CreateBitmapSourceFromHBitmap(b, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); DeleteObject(b); DeleteDC(m); ReleaseDC(IntPtr.Zero, e);
        s.Freeze(); lock (Ecritures) Ecritures.Add(Task.Run(() => { var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(s)); using var f = File.Create(chemin); p.Save(f); }));
    }
    static async Task Film(string prefixe, int[] ms) { var c = Stopwatch.StartNew(); foreach (var t in ms) { int d = t - (int)c.ElapsedMilliseconds; if (d > 0) await Task.Delay(d); Photo($"{prefixe}-{t:0000}.png"); } }

    public static async Task Tout(Task moteur, string[] a)
    {
        var dossier = a[0]; var l = a.Skip(1).ToList(); int ex = l.IndexOf("exemple"); if (ex >= 0) l.RemoveRange(ex, 2); Directory.CreateDirectory(dossier); var f = App.Fenetre; f.WindowStartupLocation = WindowStartupLocation.Manual; f.Left = 60; f.Top = 40; f.ShowActivated = false; f.ShowInTaskbar = false;
        var taille = l.FirstOrDefault(p => p.Contains('x') && char.IsDigit(p[0])); if (taille != null) { l.Remove(taille); f.Width = double.Parse(taille.Split('x')[0]); f.Height = double.Parse(taille.Split('x')[1]); }
        // Voilée : Windows la dessine pour de vrai mais ne la montre pas
        int un = 1; DwmSetWindowAttribute(new WindowInteropHelper(f).EnsureHandle(), 13, ref un, 4); f.Show(); bool tourne = l.Remove("tournage"), gen = l.Remove("generique") || tourne; var coupez = tourne ? Tourner(dossier) : null; var film = gen && !tourne ? Film(Path.Combine(dossier, "generique"), [150, 400, 700, 950, 1250, 1700, 2300, 2900, 3150, 3400, 3700, 4100, 5200]) : Task.CompletedTask;
        await f.Entrer(moteur, gen, "accueil"); App.Moteur.Ticked += () => f.Dispatcher.BeginInvoke(f.Tick); f.Tick(); await film; await Task.Delay(tourne ? 2200 : gen ? 500 : 5000);
        foreach (var p in l)
        {
            if (tourne) { var q = p.Split('@'); if (q[0].StartsWith("taper:")) (f.PageActuelle as Fichiers)?.Taper(q[0][6..]); else f.Aller(q[0]); await Task.Delay(q.Length > 1 ? int.Parse(q[1]) : 2400); continue; }
            bool mv = p.StartsWith("film:"); var c = mv ? p[5..] : p; var nom = Path.Combine(dossier, c.Replace(':', '-'));
            if (c.StartsWith("installeur") || c == "depart") { var w = new Installeur(c == "depart", c == "installeur:portable") { ShowActivated = false, ShowInTaskbar = false }; DwmSetWindowAttribute(new WindowInteropHelper(w).EnsureHandle(), 13, ref un, 4); w.Show(); await Task.Delay(2600); Photo(nom + ".png", w); w.Close(); continue; }
            if (c == "dialogue") f.DemanderAdmin(); else if (c == "message") { f.FermerDialogue(); f.Toast("9 réglages appliqués. Redémarre quand tu peux pour tout activer."); f.Toast("Ferme d'abord Comet, puis réessaie.", true); } else if (c.StartsWith("taper:")) (f.PageActuelle as Fichiers)?.Taper(c[6..]); else f.Aller(c); if (mv) await Film(nom, c.EndsWith("lancer") ? [600, 1800, 3000, 4200, 5400] : [90, 200, 350, 550, 900]); await Task.Delay(c.StartsWith("sante") && !Exemple.Actif ? 12000 : c.StartsWith("fichiers") ? Exemple.Actif && c.EndsWith("recherche") ? 40000 : 7000 : c.StartsWith("optim") ? 9000 : 3600); Photo(nom + ".png");
        }
        coupez?.Invoke(); await Task.WhenAll(Ecritures); ((App)Application.Current).Fermer();
    }
}
