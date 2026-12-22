using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Survolt.Core;

public sealed class Mesure
{
    public string Id { get; set; } = "";
    public string Nom { get; set; } = "";
    public string Unite { get; set; } = "";
    public double Valeur { get; set; }
    public bool PlusEstMieux { get; set; }
    /// <summary>Variation observée d'une passe à l'autre, en part de la valeur. C'est le bruit propre à cette mesure.</summary>
    public double Ecart { get; set; }
}

public sealed class Releve
{
    public DateTime Quand { get; set; }
    public string Titre { get; set; } = "";
    public int Reglages { get; set; }
    /// <summary>Part du processeur déjà prise par les autres programmes entre les passes, en %.</summary>
    public double? Occupation { get; set; }
    public List<Mesure> Mesures { get; set; } = [];
    public Mesure? this[string id] => Mesures.FirstOrDefault(m => m.Id == id);
}

public enum Verdict { Pareil, Mieux, MoinsBien, PasComparable }

/// <summary>Décide si l'écart entre deux relevés veut dire quelque chose. Dans le doute, la réponse est « pareil ».</summary>
public static class Comparaison
{
    /// <summary>Au-delà de cet écart d'occupation, les chronos comparent deux situations différentes.</summary>
    public const double EcartOccupation = 12;
    /// <summary>Une mesure dont les passes diffèrent à ce point a été dérangée : elle ne prouve rien.</summary>
    public const double Instable = .6;
    static double Plancher(string id) => id switch { "demarrage" => .001, "procs" => .04, "ram" => .08, "puissance" => .15, "disque" => .20, _ => .25 };

    public static bool MemesConditions(Releve a, Releve b) => a.Occupation is not { } x || b.Occupation is not { } y || Math.Abs(x - y) <= EcartOccupation;

    public static Verdict Juger(Releve a, Releve b, string id)
    {
        if (a[id] is not { Valeur: > 0 } x || b[id] is not { } y) return Verdict.PasComparable;
        if (id is not ("procs" or "demarrage") && !MemesConditions(a, b) || Math.Max(x.Ecart, y.Ecart) > Instable) return Verdict.PasComparable;
        double q = y.Valeur / x.Valeur - 1, bon = x.PlusEstMieux ? q : -q;
        if (Math.Abs(q) < Math.Max(Plancher(id), x.Ecart + y.Ecart)) return Verdict.Pareil;
        if (id == "retard" && Math.Abs(y.Valeur - x.Valeur) < 1) return Verdict.Pareil; // moins d'une milliseconde : personne ne le sent
        return bon > 0 ? Verdict.Mieux : Verdict.MoinsBien;
    }
}

public sealed class ChargeResult
{
    public DateTime Quand { get; set; }
    public double RetardSans { get; set; }
    public double RetardAvec { get; set; }
    public double TravailSans { get; set; }
    public double TravailAvec { get; set; }
    public double GainTravail => TravailSans > 0 ? 100 * (TravailAvec / TravailSans - 1) : 0;
    public double GainRetard => RetardAvec > 0 ? RetardSans / RetardAvec : 0;
}

/// <summary>Mesures répétables. Chaque valeur est une médiane pour qu'un hasard ne passe pas pour un gain.</summary>
public static class Bench
{
    /// <summary>Retard de réveil d'un programme qui dessine 250 fois par seconde. 99e centile, en ms.</summary>
    public static (double p99, double median) Jitter(double seconds, CancellationToken ct = default)
    {
        var late = new List<double>(); var res = (0.0, 0.0);
        var th = new Thread(() =>
        {
            var h = Native.CreateWaitableTimerExW(IntPtr.Zero, null, 2, 0x1F0003); // haute résolution
            if (h == IntPtr.Zero) return;
            long end = Stopwatch.GetTimestamp() + (long)(seconds * Stopwatch.Frequency);
            while (Stopwatch.GetTimestamp() < end && !ct.IsCancellationRequested)
            {
                long due = -40000; long t = Stopwatch.GetTimestamp();
                Native.SetWaitableTimer(h, ref due, 0, IntPtr.Zero, IntPtr.Zero, false); Native.WaitForSingleObject(h, 500);
                late.Add(Math.Max(0, Stopwatch.GetElapsedTime(t).TotalMilliseconds - 4));
            }
            Native.CloseHandle(h);
        }) { IsBackground = true };
        th.Start(); th.Join();
        if (late.Count > 20) { late.RemoveRange(0, 10); res = (Stats.Percentile(late, 99), Stats.Median(late)); }
        return res;
    }

    static double Work(double seconds)
    {
        long n = 0; long end = Stopwatch.GetTimestamp() + (long)(seconds * Stopwatch.Frequency); double x = 1.0001;
        while (Stopwatch.GetTimestamp() < end) { for (int i = 0; i < 20000; i++) x = x * 1.0000001 + 1e-9; n += 20000; }
        GC.KeepAlive(x); return n / seconds / 1e6;
    }

    /// <summary>Puissance réellement disponible sur tous les cœurs, en millions de calculs par seconde.</summary>
    public static double Throughput(double seconds, int threads)
    {
        double sum = 0; var l = new object();
        var ts = Enumerable.Range(0, threads).Select(_ => new Thread(() => { var w = Work(seconds); lock (l) sum += w; }) { IsBackground = true }).ToList();
        ts.ForEach(t => t.Start()); ts.ForEach(t => t.Join()); return sum;
    }

    /// <summary>Lectures de 4 Ko au hasard, sans le cache de Windows : la vraie vitesse ressentie d'un disque.</summary>
    public static double DiskRandom(string dir, double seconds) => Stats.Median(DiskPasses(dir, seconds, 1));

    /// <summary>La même mesure en plusieurs passes, pour connaître son bruit.</summary>
    public static unsafe List<double> DiskPasses(string dir, double seconds, int passes)
    {
        var f = Path.Combine(dir, "survolt-mesure.tmp"); const int size = 128 << 20;
        try
        {
            using (var w = new FileStream(f, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, FileOptions.WriteThrough)) { var b = new byte[1 << 20]; Random.Shared.NextBytes(b); for (int i = 0; i < size >> 20; i++) w.Write(b); }
            using var h = Native.CreateFileW(f, 0x80000000, 1, IntPtr.Zero, 3, 0x20000000, IntPtr.Zero);
            if (h.IsInvalid) return [];
            byte* buf = (byte*)NativeMemory.AlignedAlloc(4096, 4096); var res = new List<double>();
            try
            {
                for (int i = 0; i < passes; i++)
                {
                    var ms = new List<double>(); long end = Stopwatch.GetTimestamp() + (long)(seconds / passes * Stopwatch.Frequency);
                    while (Stopwatch.GetTimestamp() < end)
                    {
                        long off = Random.Shared.Next(0, size / 4096) * 4096L; long t = Stopwatch.GetTimestamp();
                        RandomAccess.Read(h, new Span<byte>(buf, 4096), off); ms.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);
                    }
                    double med = Stats.Median(ms); if (med > 0) res.Add(1000 / med);
                }
            }
            finally { NativeMemory.AlignedFree(buf); }
            return res;
        }
        catch (Exception e) { Log.Write("Mesure disque : " + e.Message); return []; }
        finally { try { File.Delete(f); } catch { } }
    }

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long repos, out long noyau, out long utilisateur);
    /// <summary>Part du processeur prise par tout le PC pendant un court instant où Survolt ne fait rien.</summary>
    static double Occupation(int ms)
    {
        GetSystemTimes(out var r0, out var k0, out var u0); Thread.Sleep(ms); GetSystemTimes(out var r1, out var k1, out var u1);
        double total = k1 - k0 + (u1 - u0); return total > 0 ? Math.Clamp(100 * (1 - (r1 - r0) / total), 0, 100) : 0;
    }

    public static async Task<Releve> Run(string titre, int reglages, ProcessTable table, FileIndex index, IProgress<(string, double)>? p = null)
    {
        var r = new Releve { Quand = DateTime.Now, Titre = titre, Reglages = reglages };
        void Add(string id, string nom, string u, IReadOnlyCollection<double> v, bool up)
        {
            double m = Stats.Median(v); if (m <= 0 || !double.IsFinite(m)) return;
            r.Mesures.Add(new() { Id = id, Nom = nom, Unite = u, Valeur = m, PlusEstMieux = up, Ecart = v.Count > 1 ? (v.Max() - v.Min()) / 2 / m : 0 });
        }
        await Task.Run(async () =>
        {
            // Passes entrelacées : un pic passager touche une passe, pas toute une mesure
            const int passes = 4; List<double> j = [], w = [], libre = [];
            for (int i = 0; i < passes; i++)
            {
                p?.Report(("Réactivité", .04 + .13 * i)); libre.Add(Occupation(600)); j.Add(Jitter(1.3).p99);
                p?.Report(("Puissance disponible", .10 + .13 * i)); w.Add(Throughput(.7, Environment.ProcessorCount));
            }
            Add("retard", "Retard de réaction", "ms", j, false); Add("puissance", "Puissance disponible", "M/s", w, true);
            p?.Report(("Disque", .58)); Add("disque", "Lectures disque", "/s", DiskPasses(Store.Dir, 2, passes), true); libre.Add(Occupation(600));
            var web = new List<double>();
            for (int i = 0; i < 2; i++)
            {
                p?.Report(("Pages web", .70 + .1 * i));
                try { var l = await PageBench.Run(); if (l.Count > 2) web.Add(Stats.Median(l.Select(x => x.Total))); } catch (Exception e) { Log.Write("Mesure web : " + e.Message); }
            }
            Add("web", "Réponse d'un site", "ms", web, false); r.Occupation = Stats.Median(libre);
            p?.Report(("Mémoire et programmes", .92));
            var m = new Native.MEMORYSTATUSEX { dwLength = 64 }; Native.GlobalMemoryStatusEx(ref m);
            Add("ram", "Mémoire occupée", "Go", [(m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0], false);
            Add("procs", "Programmes en marche", "", [table.Refresh().Count], false);
            Add("demarrage", "Lancés au démarrage", "", [Startup.Scan(table.Current.Values).Count(i => i.Actif)], false);
        });
        p?.Report(("Terminé", 1));
        return r;
    }

    // ---------------- test sous charge ----------------

    /// <summary>Corps du programme gourmand lancé pour le test (« --charge »).</summary>
    public static void Hog(int seconds)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        for (int i = 0; i < Environment.ProcessorCount; i++) new Thread(() => { while (DateTime.UtcNow < end) Work(0.2); }) { IsBackground = false }.Start();
    }

    /// <summary>
    /// Lance deux programmes très gourmands et mesure ce qu'il reste à une appli au premier plan,
    /// sans puis avec l'action de Survolt, en alternance.
    /// </summary>
    public static async Task<ChargeResult> UnderLoad(Governor gov, ProcessTable table, IProgress<(string, double)>? p = null, CancellationToken ct = default)
    {
        const int rounds = 3; var js = new List<double>(); var ja = new List<double>(); var ws = new List<double>(); var wa = new List<double>();
        int fgThreads = Math.Max(1, CpuTopology.Sets.Select(s => s.Core).Distinct().Count() / 2);
        var hogs = Enumerable.Range(0, 2).Select(_ => Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--charge 60") { UseShellExecute = false, CreateNoWindow = true })!).ToList();
        try
        {
            await Task.Delay(1200, ct);
            for (int i = 0; i < rounds * 2; i++)
            {
                bool on = i % 2 == 1; p?.Report((on ? "Avec Survolt" : "Sans Survolt", (i + 0.5) / (rounds * 2)));
                var procs = table.Refresh();
                gov.Apply(on ? hogs.ToDictionary(h => h.Id, _ => Lane.Calme) : new Dictionary<int, Lane>(), procs);
                await Task.Delay(400, ct);
                var (jit, wk) = await Task.Run(() => { double w = 0; var th = new Thread(() => w = Throughput(2, fgThreads)); th.Start(); var x = Jitter(2, ct).p99; th.Join(); return (x, w); }, ct);
                (on ? ja : js).Add(jit); (on ? wa : ws).Add(wk);
            }
        }
        finally { gov.Apply(new Dictionary<int, Lane>(), table.Refresh()); foreach (var h in hogs) { try { h.Kill(); } catch { } h.Dispose(); } }
        return new() { Quand = DateTime.Now, RetardSans = Stats.Median(js), RetardAvec = Stats.Median(ja), TravailSans = Stats.Median(ws), TravailAvec = Stats.Median(wa) };
    }
}
