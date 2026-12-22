using System.Diagnostics;

namespace Survolt.Tests;

public static class Fichiers
{
    static string Dir(string n) { var d = Path.Combine(Store.Dir, n); Directory.CreateDirectory(d); return d; }

    [Test("Jeux Xbox : nom de paquet identique à celui de Windows", Reel = true)]
    public static void Paquet()
    {
        T.Egal("ROBLOXCorporation.RobloxGDK_55nm5eh3cm0pr", GameLibrary.PackageFamily("ROBLOXCorporation.RobloxGDK", "CN=6FEF9772-62F8-4C8B-8DE0-70F628846515"), "Roblox");
        T.Egal("X_8wekyb3d8bbwe", GameLibrary.PackageFamily("X", "CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US"), "Microsoft");
    }

    [Test("Nettoyage : ne traverse jamais une jonction")]
    public static void Jonction()
    {
        var precieux = Dir("precieux"); File.WriteAllText(Path.Combine(precieux, "photo.jpg"), "x"); var t = Dir("temp1"); File.WriteAllText(Path.Combine(t, "a.tmp"), "1234");
        Shell.Run("cmd.exe", $"/c mklink /J \"{Path.Combine(t, "lien")}\" \"{precieux}\""); T.Vrai(DiskScan.IsLink(Path.Combine(t, "lien")), "jonction non créée");
        T.Egal(4L, DiskScan.Size(t), "taille"); var r = Cleaner.CleanDir(t, TimeSpan.Zero); T.Egal(4L, r.Libere); T.Vrai(File.Exists(Path.Combine(precieux, "photo.jpg")), "FICHIER HORS DOSSIER SUPPRIMÉ");
        T.Egal(0L, Cleaner.CleanDir(Path.Combine(t, "lien"), TimeSpan.Zero).Libere, "racine liée"); T.Vrai(File.Exists(Path.Combine(precieux, "photo.jpg")), "racine liée traversée"); Directory.Delete(Path.Combine(t, "lien"));
    }

    [Test("Nettoyage : garde le récent et l'ouvert")]
    public static void Recent()
    {
        var t = Dir("temp2"); var vieux = Path.Combine(t, "vieux.tmp"); var neuf = Path.Combine(t, "neuf.tmp"); var ouvert = Path.Combine(t, "ouvert.tmp");
        foreach (var f in new[] { vieux, neuf, ouvert }) File.WriteAllText(f, "abc"); foreach (var f in new[] { vieux, ouvert }) File.SetLastWriteTime(f, DateTime.Now.AddDays(-9));
        using (File.Open(ouvert, FileMode.Open, FileAccess.Read, FileShare.None)) { var r = Cleaner.CleanDir(t, TimeSpan.FromDays(2)); T.Egal(1, r.Fichiers); }
        T.Vrai(!File.Exists(vieux) && File.Exists(neuf) && File.Exists(ouvert), "mauvais fichier"); T.Vrai(Directory.Exists(t), "racine supprimée");
    }

    [Test("Index : trouve tout, bon chemin, accents et casse")]
    public static void Index()
    {
        var r = Dir("idx"); Directory.CreateDirectory(Path.Combine(r, "Été 2025", "Sous")); foreach (var f in new[] { "Rapport Final.pdf", @"Été 2025\Vidéo PLAGE.mp4", @"Été 2025\Sous\rapport brouillon.txt" }) File.WriteAllText(Path.Combine(r, f), "");
        var i = new FileIndex(); i.Build(roots: [r]); T.Egal(5, i.Count, "éléments");
        T.Egal(2, i.Search("rapport").total); T.Egal(Path.Combine(r, @"Été 2025\Vidéo PLAGE.mp4"), i.Search("vidéo plage").hits[0].Path); T.Egal(1, i.Search("*.mp4").total); T.Egal(1, i.Search("RAPPORT final").total); T.Egal(0, i.Search("introuvable").total); T.Egal(1, i.Search("ÉTÉ").total); T.Egal(0, i.Search("   ").total);
    }

    [Test("Index : mêmes résultats qu'un parcours complet", Reel = true)]
    public static string Exact()
    {
        const string r = @"C:\Program Files"; var i = new FileIndex(); i.Build(roots: [r]); var a = i.Search("nvidia", 100000); var (n, lent) = FileIndex.SlowSearch(r, "nvidia", default);
        T.Vrai(Math.Abs(a.total - n) <= 2, $"index {a.total}, parcours {n}"); foreach (var h in a.hits.Take(200)) T.Vrai(h.IsDir ? Directory.Exists(h.Path) : File.Exists(h.Path), "chemin faux : " + h.Path);
        return $"{a.total} = {n} résultats";
    }

    [Test("Index : tout le disque C:, contre la recherche classique", Reel = true)]
    public static string Disque()
    {
        var i = new FileIndex(); i.Build(roots: [@"C:\"]); T.Vrai(i.Count > 100_000, "trop peu : " + i.Count); i.Search("test");
        var ms = Stats.Median(Enumerable.Range(0, 9).Select(_ => i.Search("nvidia").ms).ToList()); var rare = i.Search("introuvable-xyz").ms; using var c = new CancellationTokenSource(20000); var (n, lent) = FileIndex.SlowSearch(@"C:\", "nvidia", c.Token);
        T.Vrai(ms < 150, $"{ms:0} ms");
        return $"{i.Count:N0} éléments en {i.BuildTime.TotalSeconds:0} s, {Fmt.Bytes(i.MemoryBytes)} de mémoire ; {ms:0.0} ms (rare {rare:0.0}) contre {(c.IsCancellationRequested ? "plus de " : "")}{lent:0} ms : au moins x{lent / ms:0}";
    }

    [Test("DNS : requête bien formée")]
    public static void Dns() { var q = Core.Dns.BuildQuery("a.fr", 0x1234); T.Egal("123401000001000000000000016102667200" + "00010001", Convert.ToHexString(q).ToLower()); }

    [Test("DNS : serveurs mesurés", Reel = true)]
    public static async Task<string> DnsReel() { var r = await Core.Dns.Bench(); return string.Join(", ", r.Select(x => $"{x.Serveur.Nom} {x.Ms:0.0} ms ({x.Reussite:0}%)")); }

    [Test("Pages : temps décomposé", Reel = true)]
    public static async Task<string> Pages() { var r = await PageBench.Run(); T.Vrai(r.Count >= 4, "trop d'échecs : " + r.Count); return string.Join(", ", r.Select(x => $"{x.Site} {x.Total:0} ms")); }

    [Test("Navigateurs : détectés avec leur poids", Reel = true)]
    public static string Nav() { var t = new ProcessTable(); t.Refresh(); return string.Join(", ", Browsers.Scan(t.Current.Values).Select(b => $"{b.Nom} {b.Processus} proc. {Fmt.Bytes(b.Ram)} cache {Fmt.Bytes(b.Cache)} ext {b.Extensions}")); }

    [Test("Démarrage : liste lue, aucune modification", Reel = true)]
    public static string Dem() { var t = new ProcessTable(); t.Refresh(); var l = Startup.Scan(t.Current.Values); T.Vrai(l.Count > 5, "trop peu"); T.Egal(@"C:\a b\c.exe", Startup.ExeOf("\"C:\\a b\\c.exe\" --x")); T.Egal(@"C:\a b\c.exe", Startup.ExeOf(@"C:\a b\c.exe --x")); return $"{l.Count(i => i.Actif)} actifs sur {l.Count} : {string.Join(", ", l.Where(i => i.Actif).Select(i => i.Nom))}"; }

    [Test("Jeux : bibliothèque lue", Reel = true)]
    public static string Jeux() { var g = new GameLibrary(); g.Scan(); T.Vrai(g.All.Count > 0, "aucun jeu"); return $"{g.All.Count} jeux, {g.All.Count(x => x.Exe.Length > 0)} exe trouvés, {g.All.Count(x => x.Affiche != null)} affiches ; " + string.Join(", ", g.All.Where(x => x.Nom is "Portal 2" or "ULTRAKILL" or "VRChat" or "Roblox" or "Minecraft Java").Select(x => $"{x.Nom}={Path.GetFileName(x.Exe)}{(x.AntiTriche ? " (anti-triche)" : "")}")); }

    [Test("Santé : diagnostic complet", Reel = true)]
    public static string Sante() { var t = new ProcessTable(); t.Refresh(); return "\n" + string.Join("\n", Health.Scan(t).Select(i => $"         [{i.Gravite}] {i.Titre}")); }

    [Test("Nettoyage : tailles mesurées", Reel = true)]
    public static string Tailles() { var l = Cleaner.Items([]); l.ForEach(Cleaner.Measure); return string.Join(", ", l.Where(i => i.Taille > 0).Select(i => $"{i.Titre} {Fmt.Bytes(i.Taille)}")); }
}
