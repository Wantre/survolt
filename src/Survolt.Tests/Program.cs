using System.Diagnostics;
using System.Reflection;

namespace Survolt.Tests;

[AttributeUsage(AttributeTargets.Method)] public sealed class TestAttribute(string nom) : Attribute { public string Nom => nom; /// <summary>A besoin d'un vrai PC : capteurs, jeux, carte graphique, connexion</summary>
    public bool Reel { get; set; } }

public static class T
{
    public static void Vrai(bool c, string m) { if (!c) throw new Exception(m); }
    public static void Egal<X>(X attendu, X obtenu, string m = "") { if (!EqualityComparer<X>.Default.Equals(attendu, obtenu)) throw new Exception($"{m} attendu <{attendu}>, obtenu <{obtenu}>"); }
    public static void Proche(double attendu, double obtenu, double tol, string m = "") { if (Math.Abs(attendu - obtenu) > tol) throw new Exception($"{m} attendu {attendu} (± {tol}), obtenu {obtenu}"); }
}

sealed class Direct(Action<string> f) : IProgress<string> { public void Report(string v) => f(v); }

static class Program
{
    static int Main(string[] a)
    {
        if (Auxiliaires.Lancer(a) is { } code) return code;
        if (a.Length > 1 && a[0] == "--gros") { var g = new byte[int.Parse(a[1]) << 20]; for (int i = 0; i < g.Length; i += 4096) g[i] = (byte)(i >> 12); Console.WriteLine("pret"); Console.ReadLine(); bool bon = true; for (int i = 0; i < g.Length; i += 4096) bon &= g[i] == (byte)(i >> 12); Console.WriteLine(bon ? "intact" : "abime"); Console.ReadLine(); return 0; }
        if (a.Length > 0 && a[0] == "--dors") { Thread.Sleep(60000); return 0; }
        if (a.Length > 1 && a[0] == "--survolt") return Pose.Factice(a[1], a.Contains("--tetu"));
        if (a.Length > 1 && a[0] == "--index") { var ix = new FileIndex(); var sw0 = Stopwatch.StartNew(); ix.Build(new Direct(m => Console.WriteLine($"{sw0.Elapsed.TotalSeconds:0} s  {m}")), roots: [a[1]]); Console.WriteLine($"{ix.Count} en {ix.BuildTime}"); return 0; }
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Store.Dir = Path.Combine(Path.GetTempPath(), "survolt-tests-" + Environment.ProcessId);
        var filtre = a.FirstOrDefault(x => !x.StartsWith("--")); int ok = 0, ko = 0, passe = 0; var logique = a.Contains("--logique"); // --logique : seulement ce qui se vérifie sans vrai PC
        foreach (var m in typeof(Program).Assembly.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public)).Where(m => m.GetCustomAttribute<TestAttribute>() != null))
        {
            var nom = m.GetCustomAttribute<TestAttribute>()!.Nom;
            if (filtre != null && !nom.Contains(filtre, StringComparison.OrdinalIgnoreCase) && !m.DeclaringType!.Name.Contains(filtre, StringComparison.OrdinalIgnoreCase)) continue;
            if (logique && m.GetCustomAttribute<TestAttribute>()!.Reel) { passe++; continue; }
            var sw = Stopwatch.StartNew();
            try
            {
                var r = m.Invoke(null, null); if (r is Task t) t.GetAwaiter().GetResult();
                var info = r is string s ? s : r is Task<string> ts ? ts.Result : "";
                Console.WriteLine($"  OK   {nom} ({sw.ElapsedMilliseconds} ms) {info}"); ok++;
            }
            catch (Exception e) { var x = e is TargetInvocationException ? e.InnerException! : e; Console.WriteLine($"  RATE {nom} : {x.Message}\n{x.StackTrace?.Split('\n').FirstOrDefault(l => l.Contains(".cs"))}"); ko++; }
        }
        try { Directory.Delete(Store.Dir, true); } catch { }
        Console.WriteLine($"\n{ok} réussis, {ko} ratés{(passe > 0 ? $", {passe} laissés de côté (vrai PC nécessaire)" : "")}"); return ko;
    }
}
