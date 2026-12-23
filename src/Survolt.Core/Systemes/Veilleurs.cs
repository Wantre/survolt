using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>
/// Écho : dès qu'un téléchargement se termine, Survolt prévient lui-même l'explorateur. Le fichier apparaît tout de suite,
/// même quand l'explorateur a manqué l'annonce de Windows.
/// </summary>
public sealed class Echo : IDisposable
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern void SHChangeNotify(int e, uint f, string? a, string? b);
    [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath(ref Guid id, uint f, IntPtr t, out IntPtr p);
    static readonly string[] Provisoires = [".crdownload", ".part", ".partial", ".tmp", ".opdownload", ".download", ".!ut", ".aria2"];
    readonly List<FileSystemWatcher> _w = []; readonly ConcurrentDictionary<string, long> _attente = new(StringComparer.OrdinalIgnoreCase); readonly Timer _t; int _n; string? _dernier;
    public int Annonces => _n; public string? Dernier => _dernier; public event Action<string>? Arrive;

    public Echo(params string[] dossiers)
    {
        foreach (var d in (dossiers.Length > 0 ? dossiers : [Telechargements, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)]).Where(d => d.Length > 0 && Directory.Exists(d)).Distinct(StringComparer.OrdinalIgnoreCase))
            try { var w = new FileSystemWatcher(d) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size, InternalBufferSize = 32768 }; void Vu(object _, FileSystemEventArgs e) { if (!Provisoire(e.FullPath)) _attente[e.FullPath] = Environment.TickCount64; } w.Created += Vu; w.Changed += Vu; w.Renamed += (o, e) => Vu(o, e); w.EnableRaisingEvents = true; _w.Add(w); } catch (Exception e) { Log.Write($"Écho sur {d} : {e.Message}"); }
        _t = new Timer(_ => Annoncer(), null, 400, 400);
    }
    public static string Telechargements { get { var g = new Guid("374DE290-123F-4565-9164-39C4925E467B"); if (SHGetKnownFolderPath(ref g, 0, 0, out var p) != 0) return ""; var s = Marshal.PtrToStringUni(p) ?? ""; Marshal.FreeCoTaskMem(p); return s; } }
    public static bool Provisoire(string f) => Provisoires.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase) || Path.GetFileName(f).StartsWith('~');

    void Annoncer()
    {
        foreach (var (f, t) in _attente) { if (Environment.TickCount64 - t < 350 || !_attente.TryRemove(f, out _) || !File.Exists(f)) continue; SHChangeNotify(2, 0x2005, f, null); SHChangeNotify(0x1000, 0x2005, Path.GetDirectoryName(f), null); _dernier = Path.GetFileName(f); Interlocked.Increment(ref _n); try { Arrive?.Invoke(f); } catch { } }
    }
    public void Dispose() { _t.Dispose(); foreach (var w in _w) w.Dispose(); }
}

/// <summary>
/// Vigie : un disque système qui se remplit d'un coup casse Windows bien avant d'être plein. La vigie calcule dans combien de temps
/// il n'y aura plus de place et nomme le programme qui écrit.
/// </summary>
public sealed class Vigie
{
    readonly Dictionary<string, List<(double t, double libre)>> _l = new(); readonly Dictionary<string, double> _dit = new(); double _prochain;
    public sealed record Alerte(string Disque, long Libre, double Minutes, string Qui);

    /// <summary>Minutes avant le disque plein au rythme habituel des dernières minutes. Un gros fichier posé d'un coup ne compte pas pour une tendance.</summary>
    public static double AvantPlein(IReadOnlyList<(double t, double libre)> l) { if (l.Count < 6 || l[^1].t - l[0].t < 45) return double.PositiveInfinity; var p = new double[l.Count - 1]; for (int i = 0; i < p.Length; i++) p[i] = (l[i].libre - l[i + 1].libre) / Math.Max(1, l[i + 1].t - l[i].t); Array.Sort(p); double v = p[p.Length / 2]; return v < 1e6 ? double.PositiveInfinity : l[^1].libre / v / 60; }

    /// <summary>À appeler quand Survolt vient lui-même de prendre de la place.</summary>
    public void Oublier() { lock (_l) _l.Clear(); }
    public Alerte? Regarder(double t, IEnumerable<ProcInfo> procs)
    {
        if (t < _prochain) return null; _prochain = t + 10; Alerte? a = null;
        foreach (var d in DriveInfo.GetDrives()) try
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady || d.TotalSize < 20L << 30) continue; long libre = d.AvailableFreeSpace; double m; lock (_l) { if (!_l.TryGetValue(d.Name, out var l)) _l[d.Name] = l = []; l.Add((t, libre)); while (l.Count > 18) l.RemoveAt(0); m = AvantPlein(l); }
                 if (libre > 2L << 30 && m > 30 || _dit.TryGetValue(d.Name, out var dit) && t - dit < 900) continue; _dit[d.Name] = t; double v = double.IsInfinity(m) ? 3e6 : libre / m / 60; var q = procs.Where(p => p.Pid > 4).MaxBy(p => p.IoBytesPerSec); a = new(d.Name[..2], libre, m, q != null && q.IoBytesPerSec > Math.Max(3e6, v * .5) ? q.Name : ""); 
            } catch (IOException) { }
        return a;
    }
}

public sealed class Habitude
{
    public int Fois { get; set; } public DateTime Dernier { get; set; }
    public List<string> Fichiers { get; set; } = []; public Dictionary<string, int> Suivants { get; set; } = new(StringComparer.OrdinalIgnoreCase); public int[] Heures { get; set; } = new int[24];
    public List<double> SansPrelude { get; set; } = []; public List<double> AvecPrelude { get; set; } = [];
}

/// <summary>
/// Prélude : apprend ce que tu ouvres, à quelle heure et après quoi. Quand la suite devient évidente, les fichiers de la prochaine appli
/// sont déjà en mémoire au moment où tu cliques. Rien ne sort du PC : ces habitudes restent dans le dossier de Survolt.
/// </summary>
public sealed class Prelude
{
    readonly Dictionary<string, Habitude> _h = Store.Load<Dictionary<string, Habitude>>("habitudes.json"); readonly HashSet<(int, long)> _vus = []; readonly ConcurrentDictionary<string, double> _pret = new(StringComparer.OrdinalIgnoreCase); readonly object _verrou = new(); string? _precedent; double _precedentA; bool _amorce, _reveil; double _heure; int _prepares;
    static readonly string Win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    public int Connues { get { lock (_verrou) return _h.Count(x => x.Value.Fois > 1); } } public int Preparees => _prepares; public string? Derniere { get; private set; }

    /// <summary>Ce qui suit d'habitude cette appli : vu au moins deux fois, et dans quatre cas sur dix.</summary>
    public static IEnumerable<string> Suite(Habitude h) { int tot = h.Suivants.Values.Sum(); return h.Suivants.Where(s => s.Value >= 2 && s.Value >= tot * .4).OrderByDescending(s => s.Value).Select(s => s.Key).Take(2); }
    /// <summary>Applis ouvertes d'habitude à cette heure-là.</summary>
    public static bool AHeure(Habitude h, int heure) => h.Fois >= 4 && h.Heures[heure] >= 3 && h.Heures[heure] >= h.Fois * .35;

    /// <summary>Les applis ouvertes presque tous les jours : elles attendent en mémoire dès le début de la session.</summary>
    public static IEnumerable<string> Quotidiennes(IReadOnlyDictionary<string, Habitude> h, DateTime m) => h.Where(x => x.Value.Fois >= 5 && (m - x.Value.Dernier).TotalDays < 10).OrderByDescending(x => x.Value.Fois).Take(8).Select(x => x.Key);

    public void Voir(double t, IReadOnlyDictionary<int, ProcInfo> procs, int session, bool calme)
    {
        // Au premier passage, tout est déjà ouvert : rien à apprendre
        if (!_amorce) { foreach (var p in procs.Values) _vus.Add(p.Key); _amorce = true; return; }
        foreach (var p in procs.Values)
        {
            if (p.Pid <= 4 || p.Session != session || !_vus.Add(p.Key) || AutoPlanner.IsVital(p.Name)) continue; if (procs.TryGetValue(p.Parent, out var par) && par.Name.Equals(p.Name, StringComparison.OrdinalIgnoreCase)) continue;
            var exe = p.Path ??= Native.ProcessPath(p.Pid) ?? ""; if (exe.Length == 0 || exe.StartsWith(Win, StringComparison.OrdinalIgnoreCase) || exe.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) continue; int pid = p.Pid; long cree = p.Created; Task.Run(() => Suivre(pid, cree, exe, t));
        }
        if (!_reveil && calme) { _reveil = true; List<string> tous; lock (_verrou) tous = Quotidiennes(_h, DateTime.Now).ToList(); foreach (var e in tous) if (!procs.Values.Any(p => e.Equals(p.Path, StringComparison.OrdinalIgnoreCase))) Preparer(e, t); }
        if (_vus.Count > 6000) _vus.RemoveWhere(k => !procs.TryGetValue(k.Item1, out var p) || p.Created != k.Item2); if (!calme || t - _heure < 300) return; _heure = t; int h = DateTime.Now.AddMinutes(10).Hour; List<string> l; lock (_verrou) l = _h.Where(x => AHeure(x.Value, h)).Select(x => x.Key).ToList(); foreach (var e in l) if (!procs.Values.Any(p => e.Equals(p.Path, StringComparison.OrdinalIgnoreCase))) Preparer(e, t);
    }

    /// <summary>Attend la première fenêtre : seules les vraies applis comptent, et ce temps est celui que tu ressens.</summary>
    void Suivre(int pid, long cree, string exe, double t)
    {
        double ms = 0; for (int i = 0; i < 400; i++) { if (Fenetres.Montre(new HashSet<int> { pid })) { ms = (DateTime.Now - DateTime.FromFileTime(cree)).TotalMilliseconds; break; } Thread.Sleep(60); try { using var q = Process.GetProcessById(pid); } catch { return; } } if (ms <= 0 || ms > 60000) return; List<string> suite;
        lock (_verrou)
        {
            if (!_h.TryGetValue(exe, out var h)) _h[exe] = h = new(); h.Fois++; h.Dernier = DateTime.Now; h.Heures[DateTime.Now.Hour]++; bool pret = _pret.TryRemove(exe, out var quand) && t - quand < 5400; var l = pret ? h.AvecPrelude : h.SansPrelude; l.Add(ms); if (l.Count > 20) l.RemoveAt(0);
            if (_precedent != null && _precedent != exe && t - _precedentA < 180 && _h.TryGetValue(_precedent, out var a)) a.Suivants[exe] = a.Suivants.GetValueOrDefault(exe) + 1; _precedent = exe; _precedentA = t; suite = Suite(h).ToList();
        }
        foreach (var s in suite) Preparer(s, t); Thread.Sleep(8000);
        var f = new List<(string f, long n)>(); try { using var p = Process.GetProcessById(pid); foreach (ProcessModule m in p.Modules) if (!m.FileName.StartsWith(Win, StringComparison.OrdinalIgnoreCase)) f.Add((m.FileName, new FileInfo(m.FileName).Length)); } catch { f.Clear(); }
        lock (_verrou) { if (f.Count > 0) _h[exe].Fichiers = f.OrderByDescending(x => x.n).Take(60).Select(x => x.f).ToList(); if (_h.Count > 150) foreach (var k in _h.OrderBy(x => x.Value.Dernier).Take(30).Select(x => x.Key).ToList()) _h.Remove(k); Store.Save("habitudes.json", _h); }
    }

    /// <summary>Lit les fichiers en priorité de fond : Windows les garde en mémoire tant que la place ne manque pas.</summary>
    public void Preparer(string exe, double t)
    {
        if (_pret.TryGetValue(exe, out var q) && t - q < 5400) return; List<string> l; lock (_verrou) { if (!_h.TryGetValue(exe, out var h)) return; l = [exe, .. h.Fichiers]; } var m = Memoire.Lire(); if (m.Disponible < m.Totale * .15) return; _pret[exe] = t; Derniere = Path.GetFileNameWithoutExtension(exe); Interlocked.Increment(ref _prepares);
        LectureDeFond.Lancer("Prélude", () => Lire(l, 600L << 20));
    }
    public static long Lire(IEnumerable<string> fichiers, long max) { long n = 0; var b = new byte[1 << 20]; foreach (var f in fichiers.Distinct(StringComparer.OrdinalIgnoreCase)) try { using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.None); int r; while (n < max && (r = s.Read(b, 0, b.Length)) > 0) n += r; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return n; }

    /// <summary>Les applis courantes les plus longues à s'ouvrir, au temps de leurs dernières ouvertures.</summary>
    public List<(string nom, double ms)> Lentes() { lock (_verrou) return _h.Where(x => x.Value.SansPrelude.Count + x.Value.AvecPrelude.Count >= 2).Select(x => (AppList.NiceName(Path.GetFileNameWithoutExtension(x.Key), x.Key), Stats.Median(x.Value.SansPrelude.TakeLast(4).Concat(x.Value.AvecPrelude.TakeLast(4))))).Where(x => x.Item2 > 1500).OrderByDescending(x => x.Item2).Take(3).ToList(); }

    /// <summary>Temps d'ouverture médian, sans puis avec Prélude, sur les applis qui ont connu les deux.</summary>
    public (double sans, double avec, int applis) Bilan() { static double M(List<double> l) { var o = l.Order().ToList(); return o[o.Count / 2]; } lock (_verrou) { var l = _h.Values.Where(h => h.SansPrelude.Count >= 2 && h.AvecPrelude.Count >= 2).ToList(); return l.Count == 0 ? default : (l.Average(h => M(h.SansPrelude)), l.Average(h => M(h.AvecPrelude)), l.Count); } }
}
