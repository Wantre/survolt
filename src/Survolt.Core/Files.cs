using System.Diagnostics;
using System.IO.Enumeration;
using System.Runtime.InteropServices;
using System.Text;

namespace Survolt.Core;

public static class DiskScan
{
    static readonly EnumerationOptions Opt = new() { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint, BufferSize = 65536 };

    /// <summary>Taille d'un dossier. Les liens et jonctions ne sont jamais suivis.</summary>
    public static long Size(string dir, TimeSpan? olderThan = null)
    {
        if (!Directory.Exists(dir) || IsLink(dir)) return 0;
        var limit = olderThan is { } o ? DateTimeOffset.UtcNow - o : DateTimeOffset.MaxValue; long n = 0;
        try
        {
            foreach (var l in new FileSystemEnumerable<long>(dir, (ref FileSystemEntry e) => e.Length, Opt)
            { ShouldIncludePredicate = (ref FileSystemEntry e) => !e.IsDirectory && (e.LastWriteTimeUtc < limit) }) n += l;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return n;
    }

    public static bool IsLink(string p) { try { return (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0; } catch { return false; } }

    public sealed record BigFile(string Path, long Size, DateTime Modified);

    /// <summary>Les plus gros fichiers du disque, dossiers analysés en parallèle.</summary>
    public static List<BigFile> Biggest(string root, int count, IProgress<string>? p, CancellationToken ct)
    {
        var top = new PriorityQueue<BigFile, long>(); long seen = 0;
        var firsts = new List<string>();
        foreach (var d in SafeDirs(root)) { var subs = SafeDirs(d).ToList(); if (subs.Count > 0) firsts.AddRange(subs); }
        void Add(BigFile f) { lock (top) { if (top.Count < count) top.Enqueue(f, f.Size); else if (f.Size > top.Peek().Size) top.DequeueEnqueue(f, f.Size); } }
        void Walk(string dir, bool deep)
        {
            var o = new EnumerationOptions { RecurseSubdirectories = deep, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint, BufferSize = 65536 };
            foreach (var f in new FileSystemEnumerable<BigFile>(dir, (ref FileSystemEntry e) => new BigFile(e.ToFullPath(), e.Length, e.LastWriteTimeUtc.LocalDateTime), o)
            { ShouldIncludePredicate = (ref FileSystemEntry e) => !e.IsDirectory && e.Length > 50 << 20 })
            {
                ct.ThrowIfCancellationRequested(); Add(f);
                if (Interlocked.Increment(ref seen) % 50 == 0) p?.Report($"{seen} gros fichiers vus");
            }
        }
        Try(() => Walk(root, false));
        foreach (var d in SafeDirs(root)) Try(() => Walk(d, false));
        Parallel.ForEach(firsts, new ParallelOptions { MaxDegreeOfParallelism = 6, CancellationToken = ct }, d => Try(() => Walk(d, true)));
        return top.UnorderedItems.Select(x => x.Element).OrderByDescending(f => f.Size).ToList();

        void Try(Action a) { try { a(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    }
    static IEnumerable<string> SafeDirs(string d) { try { return Directory.EnumerateDirectories(d, "*", new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }).ToList(); } catch { return []; } }
}

public sealed class CleanItem
{
    public required string Id, Titre, Detail;
    public required Func<IEnumerable<string>> Dossiers;
    public TimeSpan Age = TimeSpan.Zero;
    public bool ParDefaut, Admin;
    public string? BloquePar;          // nom d'exe qui doit être fermé
    public long Taille;
    public bool Corbeille;
}

public sealed record CleanResult(long Libere, int Fichiers, int Ignores);

/// <summary>Nettoyage limité à des dossiers connus. Ne suit aucun lien et saute tout ce qui est utilisé.</summary>
public static class Cleaner
{
    static string Local => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static string Roaming => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    static string Win => Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    static string User => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static string ProgData => Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

    public static List<CleanItem> Items(IEnumerable<Browser> browsers)
    {
        var l = new List<CleanItem>
        {
            new() { Id = "temp", Titre = "Fichiers temporaires", Detail = "Restes d'installations et de programmes, vieux de plus de 2 jours.", Dossiers = () => [Path.Combine(Local, "Temp")], Age = TimeSpan.FromDays(2), ParDefaut = true },
            new() { Id = "wintemp", Titre = "Temporaires de Windows", Detail = "Même chose, côté système.", Dossiers = () => [Path.Combine(Win, "Temp")], Age = TimeSpan.FromDays(2), ParDefaut = true, Admin = true },
            new() { Id = "wu", Titre = "Mises à jour déjà installées", Detail = "Fichiers téléchargés par Windows Update et devenus inutiles.", Dossiers = () => [Path.Combine(Win, @"SoftwareDistribution\Download")], Age = TimeSpan.FromDays(7), ParDefaut = true, Admin = true },
            new() { Id = "partage", Titre = "Cache de partage des mises à jour", Detail = "Copies gardées pour les envoyer à d'autres PC.", Dossiers = () => [Path.Combine(Win, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache")], ParDefaut = true, Admin = true },
            new() { Id = "rapports", Titre = "Rapports de plantage", Detail = "Envoyés à Microsoft ou gardés pour rien.", Dossiers = () => [Path.Combine(ProgData, @"Microsoft\Windows\WER\ReportArchive"), Path.Combine(ProgData, @"Microsoft\Windows\WER\ReportQueue"), Path.Combine(Local, @"Microsoft\Windows\WER"), Path.Combine(Local, "CrashDumps")], Age = TimeSpan.FromDays(3), ParDefaut = true },
        };
        foreach (var b in browsers)
            l.Add(new() { Id = "nav:" + b.Nom, Titre = "Cache de " + b.Nom, Detail = "Images et pages gardées. Tes mots de passe, onglets et historique ne sont pas touchés. Les premières pages seront plus lentes.", Dossiers = () => Browsers.CachePaths(b), BloquePar = b.Exe });
        l.AddRange(
        [
            new() { Id = "discord", Titre = "Cache de Discord", Detail = "Images et vidéos déjà vues.", Dossiers = () => new[] { "Cache", "Code Cache", "GPUCache" }.Select(c => Path.Combine(Roaming, "discord", c)), BloquePar = "Discord" },
            new() { Id = "npm", Titre = "Paquets npm en réserve", Detail = "Se retéléchargent à la demande. Utile si tu développes.", Dossiers = () => [Path.Combine(Local, @"npm-cache\_cacache")] },
            new() { Id = "pip", Titre = "Paquets Python en réserve", Detail = "Se retéléchargent à la demande.", Dossiers = () => [Path.Combine(Local, @"pip\cache")] },
            new() { Id = "gradle", Titre = "Vieux caches Gradle", Detail = "Fichiers de compilation Java et Minecraft non utilisés depuis 60 jours.", Dossiers = () => [Path.Combine(User, @".gradle\caches")], Age = TimeSpan.FromDays(60), BloquePar = "java" },
            new() { Id = "shaders", Titre = "Effets graphiques en réserve", Detail = "À vider seulement si un jeu affiche des bugs visuels : les jeux saccaderont le temps de tout recalculer.", Dossiers = () => [Path.Combine(Local, "D3DSCache"), Path.Combine(Local, @"NVIDIA\DXCache"), Path.Combine(Local, @"NVIDIA\GLCache"), Path.Combine(User, @"AppData\LocalLow\NVIDIA\PerDriverVersion\DXCache")] },
            new() { Id = "corbeille", Titre = "Corbeille", Detail = "Tout ce que tu as déjà jeté.", Dossiers = () => [], Corbeille = true },
        ]);
        return l;
    }

    public static void Measure(CleanItem i)
    {
        if (Exemple.Actif) { i.Taille = Exemple.Taille(i.Id); return; }
        if (i.Corbeille)
        {
            var q = new Native.SHQUERYRBINFO { cbSize = Marshal.SizeOf<Native.SHQUERYRBINFO>() };
            i.Taille = Native.SHQueryRecycleBinW(null, ref q) == 0 ? q.i64Size : 0; return;
        }
        i.Taille = i.Dossiers().Sum(d => DiskScan.Size(d, i.Age == TimeSpan.Zero ? null : i.Age));
    }

    public static bool Blocked(CleanItem i) => i.BloquePar != null && Process.GetProcessesByName(i.BloquePar).Length > 0;

    public static CleanResult Clean(CleanItem i)
    {
        if (i.Admin && !Native.IsAdmin) return new(0, 0, 0);
        if (Blocked(i)) return new(0, 0, 0);
        if (i.Corbeille) { long s = i.Taille; int r = Native.SHEmptyRecycleBinW(IntPtr.Zero, null, 7); return r == 0 ? new(s, 1, 0) : new(0, 0, 1); }
        long freed = 0; int n = 0, skip = 0;
        foreach (var d in i.Dossiers()) { var r = CleanDir(d, i.Age); freed += r.Libere; n += r.Fichiers; skip += r.Ignores; }
        Log.Write($"Nettoyage « {i.Titre} » : {Fmt.Bytes(freed)}, {n} fichiers, {skip} ignorés");
        return new(freed, n, skip);
    }

    /// <summary>Vide un dossier sans le supprimer. Un lien est laissé en place, jamais traversé.</summary>
    public static CleanResult CleanDir(string root, TimeSpan age, CancellationToken ct = default)
    {
        long freed = 0; int n = 0, skip = 0;
        if (!Directory.Exists(root) || DiskScan.IsLink(root)) return new(0, 0, 0);
        var limit = DateTime.UtcNow - age;
        void Walk(DirectoryInfo dir, bool top)
        {
            FileSystemInfo[] items; try { items = dir.GetFileSystemInfos(); } catch { return; }
            foreach (var e in items)
            {
                if (ct.IsCancellationRequested) return;
                if ((e.Attributes & FileAttributes.ReparsePoint) != 0) { skip++; continue; }
                if (e is DirectoryInfo sub) { Walk(sub, false); continue; }
                var f = (FileInfo)e;
                if (age > TimeSpan.Zero && f.LastWriteTimeUtc > limit) { skip++; continue; }
                try { long s = f.Length; if (f.IsReadOnly) f.IsReadOnly = false; f.Delete(); freed += s; n++; } catch { skip++; }
            }
            // Un dossier n'est retiré que s'il est vide et assez vieux
            if (!top) try { if ((age == TimeSpan.Zero || dir.LastWriteTimeUtc < limit) && !dir.EnumerateFileSystemInfos().Any()) dir.Delete(false); } catch { }
        }
        Walk(new DirectoryInfo(root), true);
        return new(freed, n, skip);
    }
}

/// <summary>
/// Index éclair des fichiers. En administrateur, il lit directement la table NTFS (quelques secondes
/// pour des millions de fichiers). Sinon il parcourt les dossiers en parallèle.
/// </summary>
public sealed unsafe class FileIndex
{
    public sealed record Hit(string Path, string Name, bool IsDir);

    sealed class Volume
    {
        public string Root = "";
        public byte[] Lower = [];            // tous les noms en minuscules, bout à bout (UTF-8)
        public byte[] Case = [];             // un bit par octet : était-ce une majuscule ?
        public Dictionary<int, string> Odd = []; // noms dont la casse ne tient pas dans un bit
        public int[] Offset = [];            // début de chaque nom
        public int[] Parent = [];            // position du dossier parent, -1 = racine
        public System.Collections.BitArray IsDir = new(0);
        public int Count;
    }

    List<Volume> _vols = [];
    public int Count => _vols.Sum(v => v.Count);
    public long MemoryBytes => _vols.Sum(v => (long)v.Lower.Length + v.Case.Length + 8L * v.Count + v.Count / 8);
    public TimeSpan BuildTime { get; private set; }
    public DateTime? BuiltAt { get; private set; }
    public bool FromMft { get; private set; }
    public bool Ready => BuiltAt != null;
    public bool Building { get; private set; }

    public void Clear() { _vols = []; BuiltAt = null; GC.Collect(2, GCCollectionMode.Aggressive, true, true); }

    public void Build(IProgress<string>? p = null, CancellationToken ct = default, string[]? roots = null)
    {
        if (Building) return;
        Building = true; var sw = Stopwatch.StartNew(); var vols = new List<Volume>(); bool mft = false;
        try
        {
            foreach (var r in roots ?? DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed).Select(d => d.Name).ToArray())
            {
                p?.Report($"Lecture de {r}");
                Volume? v = null;
                if (Native.IsAdmin && r.Length == 3) try { v = ReadMft(r, p, ct); mft |= v != null; } catch (Exception e) when (e is not OperationCanceledException) { Log.Write($"Table NTFS de {r} : {e.Message}"); }
                vols.Add(v ?? Walk(r, p, ct));
            }
            _vols = vols; BuildTime = sw.Elapsed; BuiltAt = DateTime.Now; FromMft = mft;
            System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(2, GCCollectionMode.Aggressive, true, true);
        }
        finally { Building = false; }
    }

    sealed class Builder(string root)
    {
        readonly MemoryStream _lower = new(1 << 24), _case = new(1 << 21);
        readonly List<int> _off = new(1 << 20); readonly List<int> _par = new(1 << 20); readonly List<bool> _dir = new(1 << 20);
        readonly Dictionary<int, string> _odd = [];
        readonly byte[] _a = new byte[1024], _b = new byte[1024]; readonly char[] _c = new char[512];
        int _bits, _nbits;
        public int Add(ReadOnlySpan<char> name, int parent, bool dir)
        {
            if (name.Length > 300) name = name[..300];
            int id = _off.Count; _off.Add((int)_lower.Length); _par.Add(parent); _dir.Add(dir);
            int n = Encoding.UTF8.GetBytes(name, _a), m = name.ToLowerInvariant(_c), k = Encoding.UTF8.GetBytes(_c.AsSpan(0, m), _b);
            // En UTF-8, passer en minuscule ajoute presque toujours 0x20 à un octet : un bit suffit pour revenir en arrière
            bool simple = k == n; for (int i = 0; simple && i < n; i++) simple = _a[i] == _b[i] || _a[i] + 32 == _b[i];
            if (!simple) _odd[id] = name.ToString();
            _lower.Write(_b, 0, k);
            for (int i = 0; i < k; i++) { if (simple && _a[i] != _b[i]) _bits |= 1 << _nbits; if (++_nbits == 8) Flush(); }
            return id;
        }
        void Flush() { _case.WriteByte((byte)_bits); _bits = _nbits = 0; }
        public void SetParent(int i, int p) => _par[i] = p;
        public int Count => _off.Count;
        public Volume Done()
        {
            _off.Add((int)_lower.Length); if (_nbits > 0) Flush();
            return new() { Root = root, Lower = _lower.ToArray(), Case = _case.ToArray(), Odd = _odd, Offset = _off.ToArray(), Parent = _par.ToArray(), IsDir = new(_dir.ToArray()), Count = _par.Count };
        }
    }

    static Volume? ReadMft(string root, IProgress<string>? p, CancellationToken ct)
    {
        if (!new DriveInfo(root).DriveFormat.Equals("NTFS", StringComparison.OrdinalIgnoreCase)) return null;
        using var h = Native.CreateFileW(@"\\.\" + root[..2], 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (h.IsInvalid) return null;
        var b = new Builder(root); var ids = new Dictionary<ulong, int>(1 << 20); var parents = new List<ulong>(1 << 20);
        var buf = new byte[1 << 20]; ulong* input = stackalloc ulong[3]; input[0] = 0; input[1] = 0; input[2] = long.MaxValue;
        fixed (byte* o = buf)
            while (Native.DeviceIoControl(h, 0x900B3, input, 24, o, buf.Length, out int got, IntPtr.Zero) && got > 8)
            {
                ct.ThrowIfCancellationRequested();
                input[0] = *(ulong*)o;
                for (byte* r = o + 8; r < o + got; r += *(uint*)r)
                {
                    if (*(uint*)r == 0) break;
                    if (*(ushort*)(r + 4) != 2) continue;
                    uint attr = *(uint*)(r + 52);
                    var name = new ReadOnlySpan<char>(r + *(ushort*)(r + 58), *(ushort*)(r + 56) / 2);
                    int i = b.Add(name, -1, (attr & 16) != 0);
                    ids[*(ulong*)(r + 8) & 0xFFFFFFFFFFFF] = i; parents.Add(*(ulong*)(r + 16) & 0xFFFFFFFFFFFF);
                }
                if (b.Count % 100_000 < 4000) p?.Report($"{root} : {b.Count:N0} éléments");
            }
        if (b.Count == 0) return null;
        for (int i = 0; i < parents.Count; i++) b.SetParent(i, ids.TryGetValue(parents[i], out var pi) && pi != i ? pi : -1);
        return b.Done();
    }

    static Volume Walk(string root, IProgress<string>? p, CancellationToken ct)
    {
        var b = new Builder(root); var gate = new object(); int pending = 1; long tick = 0;
        var q = new System.Collections.Concurrent.BlockingCollection<(string path, int id)> { (root, -1) };
        var o = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0, BufferSize = 65536 };
        void Work()
        {
            var batch = new List<(string name, bool dir, bool link)>();
            foreach (var (path, id) in q.GetConsumingEnumerable(ct))
            {
                batch.Clear();
                try { foreach (var e in new FileSystemEnumerable<(string, bool, bool)>(path, (ref FileSystemEntry e) => (e.FileName.ToString(), e.IsDirectory, (e.Attributes & FileAttributes.ReparsePoint) != 0), o)) batch.Add(e); }
                catch (Exception e) when (e is not OperationCanceledException) { /* dossier illisible : on continue, sinon tout l'index attendrait */ }
                lock (gate)
                    foreach (var (n, d, l) in batch)
                    {
                        int i = b.Add(n, id, d);
                        if (d && !l) { Interlocked.Increment(ref pending); q.Add((Path.Combine(path, n), i)); }
                    }
                if (Interlocked.Increment(ref tick) % 5000 == 0) p?.Report($"{root} : {b.Count:N0} éléments");
                if (Interlocked.Decrement(ref pending) == 0) q.CompleteAdding();
            }
        }
        Task.WaitAll(Enumerable.Range(0, Math.Clamp(Environment.ProcessorCount / 2, 2, 8)).Select(_ => Task.Factory.StartNew(Work, TaskCreationOptions.LongRunning)).ToArray(), ct);
        return b.Done();
    }

    /// <summary>Tous les mots doivent être dans le nom. « *.mp4 » ou « .mp4 » filtre par type.</summary>
    public (List<Hit> hits, int total, double ms) Search(string text, int max = 300)
    {
        long t = Stopwatch.GetTimestamp();
        var words = text.ToLowerInvariant().Replace("*", "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Encoding.UTF8.GetBytes).ToArray();
        if (words.Length == 0) return ([], 0, 0);
        var first = words.OrderByDescending(w => w.Length).First();
        var found = new List<(Volume v, int i, int score)>(); int total = 0;
        foreach (var v in _vols)
        {
            int parts = Environment.ProcessorCount, size = Math.Max(1, v.Count / parts + 1);
            Parallel.For(0, parts, k =>
            {
                int a = k * size, z = Math.Min(v.Count, a + size); if (a >= z) return;
                var mine = new List<(Volume, int, int)>(); int count = 0;
                // Recherche dans le bloc entier d'un coup, puis on retrouve à quel nom appartient chaque résultat
                int pos = v.Offset[a], end = v.Offset[z], cur = a; var hay = v.Lower.AsSpan();
                while (pos < end)
                {
                    int at = hay[pos..end].IndexOf(first); if (at < 0) break;
                    at += pos;
                    int lo = cur, hi = z - 1; while (lo < hi) { int mid = (lo + hi + 1) >> 1; if (v.Offset[mid] <= at) lo = mid; else hi = mid - 1; }
                    cur = lo; int ne = v.Offset[cur + 1]; var name = hay[v.Offset[cur]..ne];
                    if (at + first.Length <= ne)
                    {
                        bool ok = true; foreach (var w in words) if (name.IndexOf(w) < 0) { ok = false; break; }
                        if (ok)
                        {
                            count++;
                            int s = name.StartsWith(first) ? 0 : 1000; s += name.Length; if (v.IsDir[cur]) s -= 5;
                            if (mine.Count < 2000) mine.Add((v, cur, s));
                        }
                        pos = ne; cur = Math.Min(cur + 1, z - 1);
                    }
                    else pos = at + 1;
                }
                lock (found) { found.AddRange(mine); total += count; }
            });
        }
        var res = found.OrderBy(x => x.score).Take(max).Select(x => new Hit(PathOf(x.v, x.i), Name(x.v, x.i), x.v.IsDir[x.i])).ToList();
        return (res, total, Stopwatch.GetElapsedTime(t).TotalMilliseconds);
    }

    static string Name(Volume v, int i)
    {
        if (v.Odd.TryGetValue(i, out var o)) return o;
        int from = v.Offset[i], n = v.Offset[i + 1] - from; Span<byte> b = stackalloc byte[1024]; v.Lower.AsSpan(from, n).CopyTo(b);
        for (int k = 0; k < n; k++) if ((v.Case[(from + k) >> 3] >> ((from + k) & 7) & 1) != 0) b[k] -= 32;
        return Encoding.UTF8.GetString(b[..n]);
    }
    static string PathOf(Volume v, int i)
    {
        var st = new Stack<string>(); int guard = 0;
        while (i >= 0 && guard++ < 128) { st.Push(Name(v, i)); i = v.Parent[i]; }
        if (st.Count > 0 && st.Peek() == ".") st.Pop();
        return v.Root.TrimEnd('\\') + '\\' + string.Join('\\', st);
    }

    /// <summary>La même recherche faite sans index, comme l'explorateur, pour comparer honnêtement.</summary>
    public static (int found, double ms) SlowSearch(string root, string word, CancellationToken ct)
    {
        long t = Stopwatch.GetTimestamp(); int n = 0;
        foreach (var _ in new FileSystemEnumerable<int>(root, (ref FileSystemEntry e) => 0, new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 })
        {
            ShouldIncludePredicate = (ref FileSystemEntry e) => e.FileName.Contains(word, StringComparison.OrdinalIgnoreCase),
            ShouldRecursePredicate = (ref FileSystemEntry e) => !ct.IsCancellationRequested && (e.Attributes & FileAttributes.ReparsePoint) == 0,
        }) n++;
        return (n, Stopwatch.GetElapsedTime(t).TotalMilliseconds);
    }
}
