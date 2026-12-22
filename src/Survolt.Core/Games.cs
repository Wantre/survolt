using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Survolt.Core;

public sealed class GameSession
{
    public DateTime Debut { get; set; }
    public double Minutes { get; set; }
    public double Fps { get; set; }
    public double Low1 { get; set; }
    public double GpuPct { get; set; }
    public double CpuMaxCore { get; set; }
    public bool Boost { get; set; }
}

public sealed class AbResult
{
    public DateTime Quand { get; set; }
    public double FpsSans { get; set; }
    public double FpsAvec { get; set; }
    public double LowSans { get; set; }
    public double LowAvec { get; set; }
    public bool Fiable { get; set; }
    public double GainPct => FpsSans > 0 ? 100 * (FpsAvec / FpsSans - 1) : 0;
    public double GainLowPct => LowSans > 0 ? 100 * (LowAvec / LowSans - 1) : 0;
}

public sealed class GameEntry
{
    public string Id { get; set; } = "";
    public string Nom { get; set; } = "";
    public string Source { get; set; } = "";
    public string Dossier { get; set; } = "";
    public string Exe { get; set; } = "";
    public string Lancer { get; set; } = "";
    public string? Affiche { get; set; }
    public string? Fond { get; set; }
    public string? Logo { get; set; }
    public bool AntiTriche { get; set; }

    // Réglages choisis par l'utilisateur
    public bool Boost { get; set; } = true;
    public bool SansContact { get; set; }
    public bool Masque { get; set; }
    public bool Favori { get; set; }
    public bool AjouteMain { get; set; }

    public double MinutesTotal { get; set; }
    public DateTime? Dernier { get; set; }
    public List<GameSession> Sessions { get; set; } = [];
    public AbResult? Preuve { get; set; }

    [JsonIgnore] public double? FpsMoyen => Sessions.Where(s => s.Fps > 0).Select(s => (double?)s.Fps).TakeLast(5).Average();
    [JsonIgnore] public double? LowMoyen => Sessions.Where(s => s.Low1 > 0).Select(s => (double?)s.Low1).TakeLast(5).Average();
}

public sealed class GameLibrary
{
    const string FileName = "jeux.json";
    readonly object _l = new();
    List<GameEntry> _games = Store.Load<List<GameEntry>>(FileName);
    readonly Dictionary<string, GameEntry?> _cache = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<GameEntry> All { get { lock (_l) return _games.ToList(); } }
    public void Save() { lock (_l) Store.Save(FileName, _games); }

    static readonly Regex NotGames = new(@"redistributable|steamworks|proton|steam linux|soundtrack|wallpaper engine|dedicated server|benchmark tool|authoring tools|sdk\b|SteamVR|OVR Advanced|Controller Companion", RegexOptions.IgnoreCase);
    static readonly Regex NotExe = new(@"unins|setup|install|crash|report|redist|vc_|dxweb|dotnet|launcherhelper|helper|updater|cefprocess|easyanticheat|battleye|beservice|overlay|unitycrash|notification|prereq|quicksfv|touchup|activation|cleanup|server", RegexOptions.IgnoreCase);

    public void Scan()
    {
        var found = new List<GameEntry>();
        foreach (var f in new Func<IEnumerable<GameEntry>>[] { Steam, Epic, Gog, Xbox, Roblox, Minecraft, Riot })
        {
            try { found.AddRange(f()); } catch (Exception e) { Log.Write($"Recherche de jeux ({f.Method.Name}) : {e.Message}"); }
        }
        lock (_l)
        {
            var old = _games.ToDictionary(g => g.Id, StringComparer.OrdinalIgnoreCase);
            var next = new List<GameEntry>();
            foreach (var g in found.GroupBy(g => g.Id, StringComparer.OrdinalIgnoreCase).Select(x => x.First()))
            {
                if (old.TryGetValue(g.Id, out var o))
                {
                    // On rafraîchit les chemins, on garde les choix et l'historique
                    o.Nom = g.Nom; o.Dossier = g.Dossier; o.Lancer = g.Lancer; o.Affiche = g.Affiche; o.Fond = g.Fond; o.Logo = g.Logo; o.AntiTriche = g.AntiTriche;
                    if (o.Exe.Length == 0 || !File.Exists(o.Exe)) o.Exe = g.Exe;
                    next.Add(o);
                }
                else { g.SansContact = g.AntiTriche; next.Add(g); }
            }
            foreach (var doubles in next.GroupBy(g => g.Nom, StringComparer.CurrentCultureIgnoreCase).Where(x => x.Count() > 1))
                foreach (var g in doubles.Where(g => g.Nom != g.Source)) g.Nom += $" ({g.Source})";
            // Un jeu sur un disque débranché n'est pas oublié : son historique reste
            next.AddRange(_games.Where(o => !next.Contains(o) && (o.AjouteMain || o.Sessions.Count > 0)));
            _games = next.OrderBy(g => g.Nom, StringComparer.CurrentCultureIgnoreCase).ToList();
            _cache.Clear();
            Store.Save(FileName, _games);
        }
    }

    public GameEntry? Find(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        lock (_l)
        {
            if (_cache.TryGetValue(path, out var c)) return c;
            GameEntry? g = _games.FirstOrDefault(x => x.Exe.Equals(path, StringComparison.OrdinalIgnoreCase));
            // Java n'est un jeu que s'il vient d'un lanceur Minecraft
            g ??= _games.FirstOrDefault(x => x.Dossier.Length > 3 && path.StartsWith(x.Dossier.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) && !NotExe.IsMatch(Path.GetFileName(path)));
            return _cache[path] = g;
        }
    }

    public GameEntry AddManual(string exe)
    {
        lock (_l)
        {
            var g = _games.FirstOrDefault(x => x.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase));
            if (g != null) { g.Masque = false; Save(); return g; }
            var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe);
            g = new GameEntry
            {
                Id = "manuel:" + exe.ToLowerInvariant(), Nom = string.IsNullOrWhiteSpace(info.ProductName) ? Path.GetFileNameWithoutExtension(exe) : info.ProductName.Trim(),
                Exe = exe, Dossier = "", Lancer = exe, Source = "Ajouté", AjouteMain = true,
            };
            _games.Add(g); _cache.Clear(); Save(); return g;
        }
    }

    /// <summary>Garde les jeux détectés pendant qu'ils tournaient.</summary>
    public GameEntry Keep(GameEntry g)
    {
        lock (_l)
        {
            var known = _games.FirstOrDefault(x => x.Id.Equals(g.Id, StringComparison.OrdinalIgnoreCase));
            if (known != null) return known;
            g.AjouteMain = true; g.Lancer = g.Exe; _games.Add(g); _cache.Clear(); Save(); return g;
        }
    }

    public void Remove(GameEntry g) { lock (_l) { _games.Remove(g); _cache.Clear(); Save(); } }

    // ---------------- sources ----------------

    public static IEnumerable<string> SteamLibraries()
    {
        var root = (Reg.Text(@"HKCU\Software\Valve\Steam", "SteamPath") ?? "").Replace('/', '\\');
        if (root.Length == 0) yield break;
        var vdf = Path.Combine(root, @"steamapps\libraryfolders.vdf");
        if (!File.Exists(vdf)) yield break;
        foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"")) { var p = m.Groups[1].Value.Replace(@"\\", @"\"); if (Directory.Exists(p)) yield return p; }
    }

    static IEnumerable<GameEntry> Steam()
    {
        var root = (Reg.Text(@"HKCU\Software\Valve\Steam", "SteamPath") ?? "").Replace('/', '\\');
        foreach (var lib in SteamLibraries())
            foreach (var acf in Directory.EnumerateFiles(Path.Combine(lib, "steamapps"), "appmanifest_*.acf"))
            {
                var t = File.ReadAllText(acf);
                string V(string k) => Regex.Match(t, $"\"{k}\"\\s+\"([^\"]*)\"").Groups[1].Value;
                string id = V("appid"), name = V("name"), dir = Path.Combine(lib, @"steamapps\common", V("installdir"));
                if (name.Length == 0 || NotGames.IsMatch(name) || !Directory.Exists(dir)) continue;
                var art = Path.Combine(root, @"appcache\librarycache", id);
                yield return Make("steam:" + id, name, "Steam", dir, $"steam://rungameid/{id}", Art(art, "library_600x900.jpg"), Art(art, "library_hero.jpg"));
            }
    }

    /// <summary>Steam range ses images à plat ou dans des sous-dossiers selon la version.</summary>
    static string? Art(string dir, string file)
    {
        if (!Directory.Exists(dir)) return File.Exists(dir + "_" + file) ? dir + "_" + file : null;
        var p = Path.Combine(dir, file);
        return File.Exists(p) ? p : Directory.EnumerateFiles(dir, file, SearchOption.AllDirectories).FirstOrDefault()
               ?? (file.StartsWith("library_600") ? Directory.EnumerateFiles(dir, "library_capsule.jpg", SearchOption.AllDirectories).FirstOrDefault() : null);
    }

    static IEnumerable<GameEntry> Epic()
    {
        var d = @"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests";
        if (!Directory.Exists(d)) yield break;
        foreach (var f in Directory.EnumerateFiles(d, "*.item"))
        {
            using var j = JsonDocument.Parse(File.ReadAllText(f)); var r = j.RootElement;
            var dir = r.Str("InstallLocation"); var app = r.Str("AppName");
            if (!Directory.Exists(dir)) continue;
            var g = Make("epic:" + app, r.Str("DisplayName"), "Epic Games", dir, $"com.epicgames.launcher://apps/{app}?action=launch&silent=true");
            var exe = Path.Combine(dir, r.Str("LaunchExecutable")); if (File.Exists(exe)) g.Exe = exe;
            yield return g;
        }
    }

    static IEnumerable<GameEntry> Gog()
    {
        const string k = @"HKLM\SOFTWARE\WOW6432Node\GOG.com\Games";
        foreach (var id in Reg.SubKeys(k))
        {
            var dir = Reg.Text($@"{k}\{id}", "path") ?? ""; var exe = Reg.Text($@"{k}\{id}", "exe") ?? "";
            if (Directory.Exists(dir)) { var g = Make("gog:" + id, Reg.Text($@"{k}\{id}", "gameName") ?? id, "GOG", dir, exe); if (File.Exists(exe)) g.Exe = exe; yield return g; }
        }
    }

    static IEnumerable<GameEntry> Xbox()
    {
        foreach (var dr in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
        {
            var root = Path.Combine(dr.Name, "XboxGames");
            if (!Directory.Exists(root)) continue;
            foreach (var d in Directory.EnumerateDirectories(root))
            {
                var id = Path.GetFileName(d); if (id.Equals("GameSave", StringComparison.OrdinalIgnoreCase)) continue;
                var content = Path.Combine(d, "Content"); var conf = Path.Combine(content, "MicrosoftGame.config"); if (!File.Exists(conf)) continue;
                XElement x; try { x = XDocument.Load(conf).Root!; } catch (Exception e) { Log.Write($"Jeu Xbox {id} : {e.Message}"); continue; }
                XElement? One(string n) => x.Descendants().FirstOrDefault(e => e.Name.LocalName == n);
                var vis = One("ShellVisuals"); var nom = (string?)vis?.Attribute("DefaultDisplayName") ?? id; if (nom.StartsWith("ms-resource")) nom = id;
                if (Guid.TryParse(nom, out _)) continue;
                var g = Make("xbox:" + id, nom, "Xbox", content, "");
                var exe = Path.Combine(content, (string?)One("Executable")?.Attribute("Name") ?? "?"); if (File.Exists(exe)) g.Exe = exe;
                g.Logo = new[] { "Square480x480Logo", "Square150x150Logo", "StoreLogo" }.Select(n => (string?)vis?.Attribute(n)).Where(l => l != null).Select(l => Path.Combine(content, l!.Replace('/', '\\'))).FirstOrDefault(File.Exists);
                // Un jeu du Store s'ouvre par son paquet ; son .exe seul peut refuser de démarrer
                var ident = One("Identity"); var pfn = PackageFamily((string?)ident?.Attribute("Name") ?? "", (string?)ident?.Attribute("Publisher") ?? "");
                g.Lancer = Reg.SubKeys(@"HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Families\" + pfn).Any() ? $@"shell:AppsFolder\{pfn}!{(string?)One("Executable")?.Attribute("Id") ?? "Game"}" : g.Exe;
                if (g.Exe.Length > 0) yield return g;
            }
        }
    }

    /// <summary>Nom de famille d'un paquet Windows : le nom, puis les 8 premiers octets du SHA-256 de l'éditeur en base 32.</summary>
    public static string PackageFamily(string name, string publisher)
    {
        var h = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.Unicode.GetBytes(publisher)); var bits = string.Concat(h.Take(8).Select(b => Convert.ToString(b, 2).PadLeft(8, '0'))) + "0";
        return name + "_" + string.Concat(Enumerable.Range(0, 13).Select(i => "0123456789abcdefghjkmnpqrstvwxyz"[Convert.ToInt32(bits.Substring(i * 5, 5), 2)]));
    }

    static IEnumerable<GameEntry> Roblox()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\Versions");
        if (!Directory.Exists(root)) yield break;
        var exe = Directory.EnumerateDirectories(root).Select(d => Path.Combine(d, "RobloxPlayerBeta.exe")).Where(File.Exists).OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
        if (exe != null) yield return new GameEntry { Id = "roblox", Nom = "Roblox", Source = "Roblox", Dossier = root, Exe = exe, Lancer = exe, AntiTriche = true };
    }

    static IEnumerable<GameEntry> Minecraft()
    {
        var app = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var mc = Path.Combine(app, ".minecraft"); if (!Directory.Exists(mc)) yield break;
        // Le Java du lanceur officiel vit dans .minecraft\runtime ou dans le paquet du Store
        var rt = new[] { Path.Combine(mc, "runtime"), Path.Combine(local, @"Packages\Microsoft.4297127D64EC6_8wekyb3d8bbwe\LocalCache\Local\runtime") }.FirstOrDefault(Directory.Exists);
        var exe = rt == null ? "" : Safe(rt, "javaw.exe").FirstOrDefault() ?? "";
        yield return new GameEntry { Id = "minecraft", Nom = "Minecraft Java", Source = "Minecraft", Dossier = rt ?? "", Exe = exe, Lancer = new[] { @"C:\Program Files (x86)\Minecraft Launcher\MinecraftLauncher.exe", @"C:\XboxGames\Minecraft Launcher\Content\Minecraft.exe" }.FirstOrDefault(File.Exists) ?? (Directory.Exists(Path.Combine(local, @"Packages\Microsoft.4297127D64EC6_8wekyb3d8bbwe")) ? @"shell:AppsFolder\Microsoft.4297127D64EC6_8wekyb3d8bbwe!Minecraft" : "") };
    }

    static IEnumerable<GameEntry> Riot()
    {
        foreach (var (id, name, dir, exe) in new[]
        {
            ("riot:valorant", "VALORANT", @"C:\Riot Games\VALORANT\live", @"ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe"),
            ("riot:lol", "League of Legends", @"C:\Riot Games\League of Legends", @"Game\League of Legends.exe"),
        })
            if (Directory.Exists(dir)) yield return new GameEntry { Id = id, Nom = name, Source = "Riot", Dossier = dir, Exe = Path.Combine(dir, exe), Lancer = @"C:\Riot Games\Riot Client\RiotClientServices.exe", AntiTriche = true };
    }

    static GameEntry Make(string id, string name, string src, string dir, string launch, string? art = null, string? hero = null) => new()
    {
        Id = id, Nom = name.Replace("™", "").Replace("®", "").Trim(), Source = src, Dossier = dir, Lancer = launch, Affiche = art, Fond = hero, Exe = MainExe(dir, name) ?? "",
        AntiTriche = HasAntiCheat(dir),
    };

    static IEnumerable<string> Safe(string dir, string pattern, int depth = 6) =>
        Directory.EnumerateFiles(dir, pattern, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = depth, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint });

    static bool HasAntiCheat(string dir)
    {
        try { return Directory.EnumerateDirectories(dir, "*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 1, IgnoreInaccessible = true }).Any(d => Path.GetFileName(d) is var n && (n.Contains("EasyAntiCheat", StringComparison.OrdinalIgnoreCase) || n.Equals("BattlEye", StringComparison.OrdinalIgnoreCase))); }
        catch { return false; }
    }

    /// <summary>L'exe le plus plausible : nom proche du jeu, dossier Shipping, taille.</summary>
    static string? MainExe(string dir, string name)
    {
        try
        {
            var key = Regex.Replace(name, "[^a-zA-Z0-9]", "").ToLowerInvariant();
            return Safe(dir, "*.exe", 5).Where(f => !NotExe.IsMatch(Path.GetFileName(f))).Take(200)
                .Select(f =>
                {
                    var n = Regex.Replace(Path.GetFileNameWithoutExtension(f), "[^a-zA-Z0-9]", "").ToLowerInvariant();
                    double score = Math.Log10(new FileInfo(f).Length + 1);
                    if (n == key) score += 6; else if (n.Length > 2 && (key.Contains(n) || n.Contains(key))) score += 3;
                    if (n.Contains("shipping")) score += 7;
                    if (Directory.Exists(Path.Combine(Path.GetDirectoryName(f)!, Path.GetFileNameWithoutExtension(f) + "_Data"))) score += 6; // Unity
                    if (f.Contains("launcher", StringComparison.OrdinalIgnoreCase)) score -= 4;
                    return (f, score);
                }).OrderByDescending(x => x.score).Select(x => x.f).FirstOrDefault();
        }
        catch { return null; }
    }

    // ---------------- carte graphique dédiée à un jeu ----------------
    const string GpuPref = @"HKCU\Software\Microsoft\DirectX\UserGpuPreferences";
    public static bool ForcesGpu(GameEntry g) => g.Exe.Length > 0 && (Reg.Text(GpuPref, g.Exe) ?? "").Contains("GpuPreference=2");
    public static void ForceGpu(Journal j, GameEntry g, bool on)
    {
        if (g.Exe.Length == 0) return;
        if (on) j.WriteReg("gpu:" + g.Id, GpuPref, g.Exe, RegData.Sz(Catalogue.MergeFlags(Reg.Text(GpuPref, g.Exe), "GpuPreference", "2")));
        else if (j.Owns("gpu:" + g.Id)) j.UndoOwner("gpu:" + g.Id);
        else j.WriteReg("gpu:" + g.Id, GpuPref, g.Exe, RegData.Sz(Catalogue.MergeFlags(Reg.Text(GpuPref, g.Exe), "GpuPreference", "0")));
    }
}

public sealed record Conseil(string Titre, string Detail, string? Gain = null, string? Lien = null);

/// <summary>Explique ce qui limite les FPS et comment dépasser 100.</summary>
public static class Goulot
{
    public enum Limite { Inconnu, CarteGraphique, Processeur, Plafond, Memoire }

    public static Limite Trouver(double fps, double gpuPct, double cpuMaxCore, double vramPct, int hz)
    {
        if (fps <= 0) return Limite.Inconnu;
        if (vramPct > 96 && gpuPct < 95) return Limite.Memoire;
        if (gpuPct >= 93) return Limite.CarteGraphique;
        // FPS collés à une valeur ronde avec de la marge des deux côtés : c'est une limite volontaire
        int[] caps = [30, 60, 75, 90, 100, 120, 144, 165, 180, 240, hz, hz / 2];
        if (gpuPct < 85 && cpuMaxCore < 88 && caps.Any(c => c > 0 && Math.Abs(fps - c) <= Math.Max(1, c * 0.02))) return Limite.Plafond;
        return gpuPct < 85 ? Limite.Processeur : Limite.CarteGraphique;
    }

    public static string Phrase(Limite l) => l switch
    {
        Limite.CarteGraphique => "La carte graphique est à fond. C'est elle qui fixe tes FPS.",
        Limite.Processeur => "Le processeur n'arrive pas à nourrir la carte graphique.",
        Limite.Plafond => "Quelque chose bloque volontairement les FPS : synchro verticale ou limite du jeu.",
        Limite.Memoire => "La mémoire de la carte graphique est pleine.",
        _ => "Lance le jeu une fois avec Survolt ouvert, et je te dirai ce qui limite tes FPS.",
    };

    public static List<Conseil> Conseils(Limite l, Machine m)
    {
        var smooth = new Conseil("Smooth Motion", "Ta carte RTX crée une image de plus entre deux images, même dans les jeux sans DLSS. Dans l'appli NVIDIA : Graphismes, choisis le jeu, puis « Smooth Motion » sur Activé.", "jusqu'à ×2 à l'écran, sans réduire la latence", "nvidia");
        var fg = new Conseil("DLSS et génération d'images", "Dans les options vidéo du jeu : DLSS sur « Qualité » ou « Équilibré », puis « Génération d'images » si l'option existe.", "×1,3 à ×2, voire plus en génération multiple");
        var res = new List<Conseil>();
        bool rtx = NvidiaDriver.SupportsSmoothMotion;
        switch (l)
        {
            case Limite.CarteGraphique:
                if (rtx) { res.Add(fg); res.Add(smooth); }
                res.Add(new("Baisser ombres, reflets et volumétrique", "Ces trois options coûtent le plus cher et se voient le moins en mouvement. Garde les textures hautes.", "+15 à +40 %"));
                res.Add(new("Couper le ray tracing", "S'il est actif, c'est le premier levier.", "+30 à +100 %"));
                break;
            case Limite.Processeur:
                if (rtx) { res.Add(smooth); res.Add(fg with { Gain = "la génération d'images contourne la limite du processeur" }); }
                res.Add(new("Baisser distance d'affichage, foule et physique", "Ce sont les options calculées par le processeur. Baisser la résolution ne changera rien.", "+10 à +40 %"));
                res.Add(new("Fermer ce qui consomme derrière", "Regarde l'onglet Applications : en jeu, chaque pour cent de processeur compte."));
                break;
            case Limite.Plafond:
                res.Add(new("Couper la synchro verticale ou la limite de FPS", "Dans les options vidéo du jeu. Avec un écran G-Sync, limite plutôt à 3 FPS sous sa fréquence.", "libère toute la marge restante"));
                break;
            case Limite.Memoire:
                res.Add(new("Baisser les textures d'un cran", "La carte passe son temps à échanger des textures avec la RAM : c'est la cause des grosses saccades.", "supprime les saccades"));
                res.Add(new("Fermer navigateur et Discord", "Ils occupent souvent 1 à 2 Go de mémoire graphique."));
                break;
            default:
                if (rtx) { res.Add(fg); res.Add(smooth); }
                break;
        }
        return res;
    }
}
