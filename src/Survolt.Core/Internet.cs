using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Survolt.Core;

public sealed record DnsServer(string Nom, string Ip, string? Ip2, string Note);
public sealed record DnsScore(DnsServer Serveur, double Ms, double Reussite, bool Actuel);

/// <summary>Mesure et changement de DNS (l'annuaire qui traduit les noms de sites).</summary>
public static class Dns
{
    static readonly DnsServer[] Publics =
    [
        new("Cloudflare", "1.1.1.1", "1.0.0.1", "Ne garde pas l'historique"),
        new("Google", "8.8.8.8", "8.8.4.4", "Très répandu"),
        new("Quad9", "9.9.9.9", "149.112.112.112", "Bloque les sites malveillants"),
        new("AdGuard", "94.140.14.14", "94.140.15.15", "Bloque les publicités"),
    ];
    static readonly string[] Names = ["www.wikipedia.org", "www.youtube.com", "github.com", "www.reddit.com", "store.steampowered.com", "discord.com", "www.lemonde.fr", "www.twitch.tv"];

    public static NetworkInterface? MainInterface() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
        .Where(n => n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
        .OrderBy(n => n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || n.Description.Contains("VPN", StringComparison.OrdinalIgnoreCase)).FirstOrDefault();

    public static string[] Current() => MainInterface()?.GetIPProperties().DnsAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString()).ToArray() ?? [];

    public static byte[] BuildQuery(string host, ushort id)
    {
        var ms = new MemoryStream();
        ms.Write([(byte)(id >> 8), (byte)id, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0]);
        foreach (var l in host.Split('.')) { ms.WriteByte((byte)l.Length); ms.Write(Encoding.ASCII.GetBytes(l)); }
        ms.Write([0, 0, 1, 0, 1]);
        return ms.ToArray();
    }

    static async Task<double?> Ask(string ip, string host)
    {
        using var u = new UdpClient(); u.Connect(ip, 53);
        ushort id = (ushort)Random.Shared.Next(1, 65535);
        long t = Stopwatch.GetTimestamp();
        await u.SendAsync(BuildQuery(host, id));
        using var cts = new CancellationTokenSource(900);
        try
        {
            while (true)
            {
                var r = await u.ReceiveAsync(cts.Token);
                if (r.Buffer.Length > 12 && r.Buffer[0] == id >> 8 && r.Buffer[1] == (byte)id) return (r.Buffer[3] & 15) == 0 ? Stopwatch.GetElapsedTime(t).TotalMilliseconds : null;
            }
        }
        catch { return null; }
    }

    public static async Task<List<DnsScore>> Bench(IProgress<string>? p = null)
    {
        var cur = Current();
        var list = Publics.ToList();
        if (cur.Length > 0 && !list.Any(s => s.Ip == cur[0])) list.Insert(0, new("Ta box ou ton réseau", cur[0], cur.ElementAtOrDefault(1), "Réglage actuel"));
        var res = new List<DnsScore>();
        foreach (var s in list)
        {
            p?.Report($"Mesure de {s.Nom}");
            var ok = new List<double>(); int n = 0;
            for (int round = 0; round < 2; round++)
                foreach (var h in Names) { n++; try { if (await Ask(s.Ip, h) is { } ms) ok.Add(ms); } catch (SocketException) { } }
            res.Add(new(s, ok.Count == 0 ? double.PositiveInfinity : Stats.Median(ok), 100.0 * ok.Count / n, cur.Length > 0 && s.Ip == cur[0]));
        }
        return res.OrderBy(r => r.Ms).ToList();
    }

    static string StaticKey(string guid) => $@"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\{guid}";
    static string? ReadStatic(string guid) { var s = Reg.Text(StaticKey(guid), "NameServer"); return string.IsNullOrWhiteSpace(s) ? "auto" : s.Replace(' ', ','); }

    static void Apply(string guid, string servers)
    {
        var name = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Id == guid)?.Name ?? throw new InvalidOperationException("Carte réseau introuvable");
        if (servers == "auto") Netsh($"interface ipv4 set dnsservers name=\"{name}\" source=dhcp");
        else
        {
            var ips = servers.Split(',');
            Netsh($"interface ipv4 set dnsservers name=\"{name}\" static {ips[0]} primary validate=no");
            foreach (var ip in ips.Skip(1)) Netsh($"interface ipv4 add dnsservers name=\"{name}\" address={ip} validate=no");
        }
        Native.DnsFlushResolverCache();
    }
    static void Netsh(string a) { var (c, o) = Shell.Run("netsh.exe", a); if (c != 0) throw new InvalidOperationException("Changement de DNS refusé : " + o.Trim()); }

    public static void Use(Journal j, DnsServer s)
    {
        if (!Native.IsAdmin) throw new UnauthorizedAccessException("Changer de DNS demande les droits administrateur.");
        var i = MainInterface() ?? throw new InvalidOperationException("Aucune connexion active");
        var val = s.Ip2 == null ? s.Ip : $"{s.Ip},{s.Ip2}";
        j.Record(new Change { Owner = "net.dns", Kind = "dns", Target = i.Id, Name = "dns", Old = ReadStatic(i.Id), New = val });
        Apply(i.Id, val);
    }
    internal static void Register(Journal j) => j.Register("dns", c => ReadStatic(c.Target), c => Apply(c.Target, c.Old ?? "auto"));
}

public static class Stats
{
    public static double Median(IEnumerable<double> v) { var a = v.Order().ToArray(); return a.Length == 0 ? 0 : a.Length % 2 == 1 ? a[a.Length / 2] : (a[a.Length / 2 - 1] + a[a.Length / 2]) / 2; }
    public static double Percentile(IEnumerable<double> v, double p) { var a = v.Order().ToArray(); return a.Length == 0 ? 0 : a[Math.Clamp((int)Math.Ceiling(p / 100 * a.Length) - 1, 0, a.Length - 1)]; }
    public static double StdDev(IReadOnlyCollection<double> v) { if (v.Count < 2) return 0; double m = v.Average(); return Math.Sqrt(v.Sum(x => (x - m) * (x - m)) / (v.Count - 1)); }
}

public sealed record PageTiming(string Site, double Dns, double Connexion, double Securite, double Reponse)
{ public double Total => Dns + Connexion + Securite + Reponse; }

/// <summary>Décompose l'ouverture d'une page : annuaire, connexion, sécurité, première réponse.</summary>
public static class PageBench
{
    static readonly string[] Sites = ["www.wikipedia.org", "www.youtube.com", "www.google.com", "github.com", "www.lemonde.fr", "store.steampowered.com"];

    static async Task<PageTiming?> One(string host)
    {
        double dns = 0, tcp = 0, tls = 0;
        using var h = new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseCookies = false,
            ConnectCallback = async (ctx, ct) =>
            {
                long t = Stopwatch.GetTimestamp();
                var ips = await System.Net.Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, AddressFamily.InterNetwork, ct);
                dns = Stopwatch.GetElapsedTime(t).TotalMilliseconds; t = Stopwatch.GetTimestamp();
                var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                await s.ConnectAsync(ips[0], ctx.DnsEndPoint.Port, ct);
                tcp = Stopwatch.GetElapsedTime(t).TotalMilliseconds; t = Stopwatch.GetTimestamp();
                var ssl = new SslStream(new NetworkStream(s, true));
                await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host }, ct);
                tls = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                return ssl;
            },
        };
        using var c = new HttpClient(h) { Timeout = TimeSpan.FromSeconds(6) };
        // http:// ici car le chiffrement est déjà établi (et chronométré) juste au-dessus
        var req = new HttpRequestMessage(HttpMethod.Get, $"http://{host}:443/"); req.Headers.Host = host; req.Headers.UserAgent.ParseAdd("Mozilla/5.0");
        try
        {
            long t = Stopwatch.GetTimestamp();
            using var r = await c.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
            double all = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            return new(host.Replace("www.", ""), dns, tcp, tls, Math.Max(0, all - dns - tcp - tls));
        }
        catch (Exception e) { Log.Write($"Page {host} : {e.Message}"); return null; }
    }

    public static async Task<List<PageTiming>> Run(IProgress<string>? p = null)
    {
        await One("www.wikipedia.org"); // chauffe
        Native.DnsFlushResolverCache();
        var l = new List<PageTiming>();
        foreach (var s in Sites) { p?.Report($"Ouverture de {s.Replace("www.", "")}"); if (await One(s) is { } t) l.Add(t); }
        return l;
    }
}

public sealed class Browser
{
    public string Nom = "", Exe = "", Data = "", Policy = "";
    public bool Installe, Ouvert, Chromium = true;
    public int Processus, Extensions; public long Ram, Cache; public double Cpu;
    public bool? AccelerationGpu, EconomieMemoire, ResteEnFond;
}

public static class Browsers
{
    static string L(string s) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), s);
    static string R(string s) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), s);

    static Browser[] Known() =>
    [
        new() { Nom = "Comet", Exe = "comet", Data = L(@"Perplexity\Comet\User Data"), Policy = @"HKLM\SOFTWARE\Policies\Perplexity\Comet" },
        new() { Nom = "Google Chrome", Exe = "chrome", Data = L(@"Google\Chrome\User Data"), Policy = @"HKLM\SOFTWARE\Policies\Google\Chrome" },
        new() { Nom = "Microsoft Edge", Exe = "msedge", Data = L(@"Microsoft\Edge\User Data"), Policy = @"HKLM\SOFTWARE\Policies\Microsoft\Edge" },
        new() { Nom = "Brave", Exe = "brave", Data = L(@"BraveSoftware\Brave-Browser\User Data"), Policy = @"HKLM\SOFTWARE\Policies\BraveSoftware\Brave" },
        new() { Nom = "Opera GX", Exe = "opera", Data = R(@"Opera Software\Opera GX Stable"), Policy = "" },
        new() { Nom = "Opera", Exe = "opera", Data = R(@"Opera Software\Opera Stable"), Policy = "" },
        new() { Nom = "Vivaldi", Exe = "vivaldi", Data = L(@"Vivaldi\User Data"), Policy = @"HKLM\SOFTWARE\Policies\Vivaldi" },
        new() { Nom = "Firefox", Exe = "firefox", Data = R(@"Mozilla\Firefox"), Chromium = false, Policy = "" },
    ];

    static readonly string[] CacheDirs = ["Cache", "Code Cache", "GPUCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache", "GrShaderCache", "ShaderCache", "GraphiteDawnCache", @"Service Worker\CacheStorage", @"Service Worker\ScriptCache"];

    public static IEnumerable<string> CachePaths(Browser b)
    {
        if (!b.Chromium)
        {
            var root = L(@"Mozilla\Firefox\Profiles");
            if (Directory.Exists(root)) foreach (var d in Directory.EnumerateDirectories(root)) foreach (var c in new[] { "cache2", "startupCache", "shader-cache" }) { var p = Path.Combine(d, c); if (Directory.Exists(p)) yield return p; }
            yield break;
        }
        if (!Directory.Exists(b.Data)) yield break;
        foreach (var prof in new[] { b.Data }.Concat(Directory.EnumerateDirectories(b.Data).Where(d => Path.GetFileName(d) is "Default" || Path.GetFileName(d).StartsWith("Profile "))))
            foreach (var c in CacheDirs) { var p = Path.Combine(prof, c); if (Directory.Exists(p)) yield return p; }
    }

    public static List<Browser> Scan(IEnumerable<ProcInfo> procs)
    {
        if (Exemple.Actif) return Exemple.Navigateurs();
        var all = procs.ToLookup(p => p.Name, StringComparer.OrdinalIgnoreCase);
        var res = new List<Browser>();
        foreach (var b in Known())
        {
            if (!Directory.Exists(b.Data)) continue;
            b.Installe = true;
            var mine = all[b.Exe].ToList();
            b.Processus = mine.Count; b.Ouvert = mine.Count > 0; b.Ram = mine.Sum(p => p.PrivateSet); b.Cpu = mine.Sum(p => p.CpuAvg);
            b.Cache = CachePaths(b).Sum(p => DiskScan.Size(p));
            if (b.Chromium)
            {
                try
                {
                    using var j = JsonDocument.Parse(ReadShared(Path.Combine(b.Data, "Local State")));
                    b.AccelerationGpu = Flag(j.RootElement, "hardware_acceleration_mode", "enabled") ?? true;
                    b.ResteEnFond = Flag(j.RootElement, "background_mode", "enabled") ?? true;
                    if (b.Policy.Length > 0 && Reg.Text(b.Policy, "BackgroundModeEnabled") is { } bg) b.ResteEnFond = bg == "1";
                }
                catch { }
                if (b.Policy.Length > 0) b.EconomieMemoire = (Reg.Text(b.Policy, "HighEfficiencyModeEnabled") ?? Reg.Text(b.Policy, "SleepingTabsEnabled")) == "1";
                foreach (var prof in Directory.EnumerateDirectories(b.Data).Where(d => Path.GetFileName(d) is "Default" || Path.GetFileName(d).StartsWith("Profile ")))
                    try { var e = Path.Combine(prof, "Extensions"); if (Directory.Exists(e)) b.Extensions += Directory.EnumerateDirectories(e).Count(d => Path.GetFileName(d).Length == 32); } catch { }
            }
            res.Add(b);
        }
        return res.OrderByDescending(b => b.Ouvert).ThenByDescending(b => b.Ram).ToList();
    }

    static string ReadShared(string p) { using var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var r = new StreamReader(f); return r.ReadToEnd(); }
    static bool? Flag(JsonElement e, string a, string b) => e.TryGetProperty(a, out var x) && x.ValueKind == JsonValueKind.Object && x.TryGetProperty(b, out var y) ? y.ValueKind == JsonValueKind.True : null;

    static string Owner(Browser b) => "nav:" + b.Nom;
    public static bool TurboOn(Browser b) => b.Policy.Length > 0 && Reg.Text(b.Policy, "BackgroundModeEnabled") == "0" && Reg.Text(b.Policy, "NetworkPredictionOptions") == "0";

    /// <summary>Onglets inactifs en veille, pages préchargées, plus rien en cachette une fois fermé.</summary>
    public static void Turbo(Journal j, Browser b, bool on)
    {
        if (b.Policy.Length == 0) throw new InvalidOperationException($"{b.Nom} ne permet pas ces réglages de l'extérieur.");
        if (!Native.IsAdmin) throw new UnauthorizedAccessException("Ce réglage demande les droits administrateur.");
        if (!on) { j.UndoOwner(Owner(b)); return; }
        void W(string n, uint v) => j.WriteReg(Owner(b), b.Policy, n, RegData.Dword(v));
        W("BackgroundModeEnabled", 0); W("NetworkPredictionOptions", 0);
        if (b.Exe == "msedge") { W("StartupBoostEnabled", 0); W("SleepingTabsEnabled", 1); W("SleepingTabsTimeout", 900); }
        else W("HighEfficiencyModeEnabled", 1);
    }
}
