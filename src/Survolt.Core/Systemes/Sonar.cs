using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Survolt.Core;

/// <summary>Allers-retours vers un point du réseau. NaN : pas de réponse.</summary>
public sealed class Sonde
{
    readonly Queue<double> _l = new(); public const int Taille = 90; public void Noter(double ms) { lock (_l) { _l.Enqueue(ms); while (_l.Count > Taille) _l.Dequeue(); } }
    public void Vider() { lock (_l) _l.Clear(); }
    public double[] Copie() { lock (_l) return _l.ToArray(); }
}

/// <summary>Résumé d'une sonde : temps habituel, pire passage, irrégularité et part des réponses perdues.</summary>
public readonly record struct Liaison(int N, double Ms, double Pire, double Gigue, double Perte)
{
    public static Liaison Lire(IReadOnlyList<double> l)
    {
        var bons = l.Where(double.IsFinite).ToList(); if (l.Count == 0) return default; if (bons.Count == 0) return new(l.Count, 0, 0, 0, 100);
        double g = 0; for (int i = 1; i < bons.Count; i++) g += Math.Abs(bons[i] - bons[i - 1]); return new(l.Count, Stats.Median(bons), Stats.Percentile(bons, 95), bons.Count > 1 ? g / (bons.Count - 1) : 0, 100.0 * (l.Count - bons.Count) / l.Count);
    }
    public bool Muette => N > 0 && Perte >= 100;
}

public enum Fautif { Personne, Maison, Encombrement, Operateur, Coupure }

/// <summary>
/// Sonar : quand un jeu en ligne saccade, tout le monde accuse son PC. Le sonar interroge en même temps la box et Internet, et compare :
/// si la box répond mal, le problème est chez toi ; si elle répond bien et pas Internet, il est plus loin.
/// Il n'interroge Internet que pendant une partie ou à la demande.
/// </summary>
public sealed class Sonar
{
    public const string Loin = "1.1.1.1"; public Sonde Box { get; } = new(); public Sonde Internet { get; } = new(); public string? Passerelle { get; private set; } public bool SansFil { get; private set; }
    double _prochain, _relu = double.MinValue, _dit = double.MinValue; int _vol; double _debit;

    static async Task<double> Sonner(string ip) { try { using var p = new Ping(); var r = await p.SendPingAsync(ip, 900); return r.Status == IPStatus.Success ? Math.Max(r.RoundtripTime, .5) : double.NaN; } catch (Exception e) when (e is PingException or SocketException or InvalidOperationException) { return double.NaN; } }
    void Reperer()
    {
        var n = Dns.MainInterface(); var g = n?.GetIPProperties().GatewayAddresses.Select(x => x.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any))?.ToString();
        if (g != Passerelle) Box.Vider(); Passerelle = g; SansFil = n?.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
    }

    /// <summary>Un coup de sonar par seconde pendant une partie, sinon rien.</summary>
    public void Battre(double t, Sample s, bool jeu)
    {
        _debit = Math.Max(s.NetDown, s.NetUp * 4); if (!jeu || t < _prochain || _vol > 0) return; _prochain = t + .9; bool relire = t - _relu > 60; if (relire) _relu = t;
        Interlocked.Increment(ref _vol); Task.Run(async () => { try { if (relire) Reperer(); var a = Passerelle is { } g ? Sonner(g) : Task.FromResult(double.NaN); var b = Sonner(Loin); if (Passerelle != null) Box.Noter(await a); Internet.Noter(await b); } finally { Interlocked.Decrement(ref _vol); } });
    }
    /// <summary>Mesure demandée par l'utilisateur ou le diagnostic.</summary>
    public async Task<(Liaison box, Liaison net)> Mesurer(int coups = 14)
    {
        Reperer(); var a = new List<double>(); var b = new List<double>(); for (int i = 0; i < coups; i++) { var x = Passerelle is { } g ? Sonner(g) : null; var y = Sonner(Loin); if (x != null) a.Add(await x); b.Add(await y); await Task.Delay(110); }
        // Le premier passage réveille la liaison : il ne compte pas
        return (Liaison.Lire(a.Skip(1).ToList()), Liaison.Lire(b.Skip(1).ToList()));
    }

    public static Fautif Juger(Liaison box, Liaison net, double debit = 0)
    {
        if (net.N < 5) return Fautif.Personne; bool boxSure = box.N >= 5 && !box.Muette; if (net.Muette) return Fautif.Coupure;
        if (boxSure && (box.Perte > 2.5 || box.Pire > 25 || box.Gigue > 9)) return Fautif.Maison;
        bool mal = net.Perte > 2.5 || net.Pire > net.Ms * 2 + 30 || net.Gigue > 15 || net.Ms > 90; return !mal ? Fautif.Personne : debit > 3e6 ? Fautif.Encombrement : Fautif.Operateur;
    }
    public static (string titre, string conseil) Dire(Fautif f, bool sansFil) => f switch
    {
        Fautif.Maison => ("Le problème est entre ton PC et ta box", sansFil ? "C'est le Wi-Fi. Un câble réseau règle presque toujours ça." : "Change le câble réseau ou de prise sur la box, puis redémarre la box."),
        Fautif.Encombrement => ("Ta connexion est encombrée", "Un téléchargement ou un envoi prend toute la place. Mets-le en pause pendant que tu joues."),
        Fautif.Operateur => ("Le problème vient d'Internet, pas de ton PC", "Ta box répond bien. Attends un moment, ou essaie un autre serveur dans le jeu."),
        Fautif.Coupure => ("Internet ne répond plus", "Ta box ou ton fournisseur a coupé. Ton PC n'y est pour rien."),
        _ => ("Ta connexion est régulière", "Rien ne bloque de ce côté."),
    };
    /// <summary>Phrase à annoncer pendant une partie quand la liaison se dégrade vraiment. Une fois par quart d'heure au plus.</summary>
    public string? Alerter(double t)
    {
        if (t - _dit < 900) return null; var net = Liaison.Lire(Internet.Copie().TakeLast(20).ToList()); if (net.N < 20) return null; var f = Juger(Liaison.Lire(Box.Copie().TakeLast(20).ToList()), net, _debit); if (f == Fautif.Personne) return null; _dit = t; var (a, b) = Dire(f, SansFil); return $"Sonar : {char.ToLower(a[0])}{a[1..]}. {b}";
    }
}
