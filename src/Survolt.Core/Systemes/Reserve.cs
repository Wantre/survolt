using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>
/// Lire sans gêner, et sans perdre ce qu'on lit. Le mode de fond de Windows met le disque en dernière priorité, mais aussi la mémoire :
/// les fichiers préparés étaient alors jetés aussitôt (mesuré : 1,2 Go relus en 12 s au lieu de 0,3). Ici, seul le disque passe en dernier.
/// </summary>
static unsafe class LectureDeFond
{
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread(); [DllImport("kernel32.dll")] static extern bool SetThreadPriority(IntPtr h, int p); [DllImport("kernel32.dll")] static extern bool SetThreadInformation(IntPtr h, int c, void* i, int l);
    public static Thread Lancer(string nom, Action a) { var t = new Thread(() => { SetThreadPriority(GetCurrentThread(), 0x10000); uint normale = 5; SetThreadInformation(GetCurrentThread(), 0, &normale, 4); a(); }) { IsBackground = true, Name = nom }; t.Start(); return t; }
}

/// <summary>
/// Réserve : un jeu rangé sur un disque dur ou un disque USB attend dix millisecondes à chaque petite lecture, et il en fait des milliers.
/// La mémoire libre du PC, elle, ne sert à rien. La réserve y recopie à l'avance les fichiers du jeu : il les trouve déjà là.
/// Windows reprend cette place dès qu'un programme en a besoin, donc rien n'est retiré à personne.
/// </summary>
public sealed class Reserve
{
    public sealed record Etat(string Id, string Nom, long Lus, long Total, DateTime Quand, bool Fini);
    /// <summary>Au-delà d'une milliseconde par petite lecture, le disque fait attendre le jeu. Un SSD répond en un dixième.</summary>
    public const double Lent = 1; readonly Dictionary<string, double> _disques = new(StringComparer.OrdinalIgnoreCase); readonly Dictionary<string, Etat> _pleins = new(); readonly Lock _l = new(); CancellationTokenSource? _s; double _essai = double.MinValue; public Etat? EnCours { get; private set; }
    public IReadOnlyList<Etat> Pleins { get { lock (_l) return _pleins.Values.OrderByDescending(e => e.Quand).ToList(); } }

    /// <summary>Temps d'une petite lecture au hasard, sans passer par la mémoire. 0 si le fichier ne se laisse pas lire.</summary>
    public static unsafe double Attente(string fichier, int fois = 15)
    {
        try
        {
            using var h = Native.CreateFileW(fichier, 0x80000000, 7, IntPtr.Zero, 3, 0x20000000, IntPtr.Zero); if (h.IsInvalid) return 0; long n = RandomAccess.GetLength(h) / 4096; if (n < 64) return 0; byte* b = (byte*)NativeMemory.AlignedAlloc(4096, 4096);
            try { var l = new List<double>(); for (int i = 0; i < fois; i++) { long o = Random.Shared.NextInt64(n) * 4096, t = Stopwatch.GetTimestamp(); RandomAccess.Read(h, new Span<byte>(b, 4096), o); l.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds); } return Stats.Median(l); } finally { NativeMemory.AlignedFree(b); }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return 0; }
    }
    /// <summary>Part d'un fichier déjà en mémoire, d'après des lectures prises au hasard.</summary>
    public static double Presente(string fichier, int fois = 24)
    {
        try { using var h = File.OpenHandle(fichier, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, FileOptions.RandomAccess); long n = RandomAccess.GetLength(h) / 4096; if (n < 2) return 1; var b = new byte[4096]; int bon = 0; for (int i = 0; i < fois; i++) { long o = Random.Shared.NextInt64(n) * 4096, t = Stopwatch.GetTimestamp(); RandomAccess.Read(h, b, o); if (Stopwatch.GetElapsedTime(t).TotalMilliseconds < .08) bon++; } return bon / (double)fois; } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return 0; }
    }

    static List<FileInfo> Fichiers(string dossier) { try { return new DirectoryInfo(dossier).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Offline }).Where(f => f.Length > 0).ToList(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; } }
    static readonly HashSet<string> Inutiles = new(StringComparer.OrdinalIgnoreCase) { ".log", ".txt", ".dmp", ".pdb", ".mp4", ".bik", ".bk2", ".webm", ".wmv", ".zip", ".rar", ".7z" };
    /// <summary>Les petits d'abord : ce sont eux qui obligent le disque à courir partout. Les films et les archives n'y gagnent rien.</summary>
    public static List<(string chemin, long taille)> Choisir(IEnumerable<(string chemin, long taille)> tout, long place) { var o = new List<(string, long)>(); long n = 0; foreach (var f in tout.Where(f => !Inutiles.Contains(Path.GetExtension(f.chemin))).OrderBy(f => f.taille)) { if (n + f.taille > place) { if (o.Count > 0 && f.taille > place / 4) o.Add((f.chemin, place - n)); break; } n += f.taille; o.Add(f); } return o; }
    /// <summary>La moitié de la mémoire libre au plus, et toujours huit gigaoctets de marge.</summary>
    public static long Place(EtatMemoire m) => Math.Max(0, Math.Min(m.Disponible / 2, m.Disponible - (8L << 30)));

    public bool EstLent(string dossier)
    {
        var d = Path.GetPathRoot(dossier) ?? ""; lock (_l) if (_disques.TryGetValue(d, out var v)) return v > Lent; var g = Fichiers(dossier).MaxBy(f => f.Length); double a = g == null ? 0 : Attente(g.FullName); if (a > 0) lock (_l) _disques[d] = a; return a > Lent;
    }

    /// <summary>Lit en dernière priorité : le moindre accès du jeu passe devant.</summary>
    public Task<Etat?> Remplir(string id, string nom, string dossier, long place, IProgress<double>? p = null)
    {
        var s = new CancellationTokenSource(); lock (_l) { if (_s != null) return Task.FromResult<Etat?>(null); _s = s; } EnCours = new(id, nom, 0, 0, DateTime.Now, false); var fin = new TaskCompletionSource<Etat?>();
        LectureDeFond.Lancer("Réserve", () =>
        {
            Etat? e = null; try
            {
                var l = Choisir(Fichiers(dossier).Select(f => (f.FullName, f.Length)), place); long total = l.Sum(x => x.taille), lus = 0; var b = new byte[256 << 10];
                foreach (var (f, max) in l)
                {
                    if (s.IsCancellationRequested) break; try { using var h = File.OpenHandle(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, FileOptions.None); int r; for (long o = 0; o < max && !s.IsCancellationRequested && (r = RandomAccess.Read(h, b, o)) > 0; o += r) { lus += r; if ((o & 0x3FFFFFF) < b.Length) { EnCours = new(id, nom, lus, total, DateTime.Now, false); p?.Report(lus / (double)Math.Max(1, total)); } } } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { if (!Directory.Exists(dossier)) break; }
                }
                e = new(id, nom, lus, total, DateTime.Now, lus >= total * .98); if (lus > 0) lock (_l) _pleins[id] = e;
            }
            catch (Exception x) { Log.Write("Réserve : " + x.Message); }
            finally { EnCours = null; lock (_l) _s = null; fin.SetResult(e); }
        }); return fin.Task;
    }
    public void Arreter() { lock (_l) _s?.Cancel(); }

    /// <summary>Quel jeu mettre en réserve maintenant : celui qui tourne, sinon les derniers joués quand le PC est tranquille.</summary>
    public static GameEntry? Suivant(IEnumerable<GameEntry> jeux, GameEntry? enJeu, bool tranquille, Func<GameEntry, bool> plein, DateTime m) => enJeu != null ? plein(enJeu) ? null : enJeu : tranquille ? jeux.Where(g => g.Dernier is { } d && (m - d).TotalDays < 21 && !plein(g)).OrderByDescending(g => g.Dernier).Take(3).FirstOrDefault() : null;
    bool Plein(GameEntry g, DateTime m) { lock (_l) return _pleins.TryGetValue(g.Id, out var e) && (m - e.Quand).TotalHours < 4; }
    public void Battre(double t, GameEntry? enJeu, IEnumerable<GameEntry> jeux, double inactif, bool direct, Sample s, EtatMemoire mem, Action<string, string> dire, Action<string, double> compter)
    {
        if (EnCours != null) { if (Place(mem) <= 0 || direct && enJeu == null) Arreter(); return; } if (t - _essai < 30) return; _essai = t; var m = DateTime.Now; long place = Place(mem); if (place < 1L << 30) return;
        if (Suivant(jeux.Where(g => g.Dossier.Length > 3), enJeu, inactif > 120 && !direct && s.Cpu < 60, g => Plein(g, m), m) is not { } g || g.Dossier.Length < 4) return;
        Task.Run(async () => { if (!Directory.Exists(g.Dossier)) return; if (!EstLent(g.Dossier)) { lock (_l) _pleins[g.Id] = new(g.Id, g.Nom, 0, 0, m, true); return; } if (await Remplir(g.Id, g.Nom, g.Dossier, place) is { Lus: > 100 << 20 } e) { compter("reserve", e.Lus); dire($"Réserve : {Fmt.Bytes(e.Lus)} de {g.Nom} sont déjà en mémoire", "\uE896"); } });
    }

    /// <summary>Cent petites lectures au hasard sur le disque, puis les mêmes depuis la mémoire.</summary>
    public string Prouver(IEnumerable<GameEntry> jeux)
    {
        foreach (var g in jeux.Where(g => g.Dossier.Length > 3 && Directory.Exists(g.Dossier)).OrderByDescending(g => EstLent(g.Dossier)).ThenByDescending(g => g.Dernier).Take(1))
        {
            var f = Fichiers(g.Dossier).Where(x => x.Length > 32 << 20).MinBy(x => x.Length) ?? Fichiers(g.Dossier).MaxBy(x => x.Length); if (f == null) continue; double sans = Attente(f.FullName, 60); if (sans <= 0) continue; Prelude.Lire([f.FullName], 2L << 30); using var h = File.OpenHandle(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); long n = f.Length / 4096; var b = new byte[4096]; var l = new List<double>(); for (int i = 0; i < 300; i++) { long o = Random.Shared.NextInt64(n) * 4096, t = Stopwatch.GetTimestamp(); RandomAccess.Read(h, b, o); l.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds); } double avec = Stats.Median(l);
            return $"{g.Nom} : une petite lecture prend {Fmt.N(sans, sans < 1 ? "0.00" : "0.0")} ms sur son disque, {Fmt.N(avec, "0.000")} ms depuis la mémoire, soit {sans / Math.Max(avec, 1e-4):N0} fois moins d'attente." + (sans <= Lent ? " Son disque est déjà rapide : la réserve n'agit pas pour lui." : "");
        }
        return "Aucun jeu trouvé sur tes disques.";
    }
}
