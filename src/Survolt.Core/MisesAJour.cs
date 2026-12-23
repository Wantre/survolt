using System.Net.Http;
using System.Text.Json;

namespace Survolt.Core;

public enum PhaseMaj { Repos, Cherche, AJour, Telecharge, Prete, Ratee }

/// <summary>
/// Suit les versions publiées sur GitHub. Télécharge sans bruit, vérifie la taille et l'empreinte annoncées, essaie la nouvelle version à part,
/// puis attend un moment où tu ne fais rien d'important pour la mettre en place. L'ancienne reste sous la main tant que la nouvelle n'a pas démarré.
/// </summary>
public sealed class MisesAJour(Engine e) : IDisposable
{
    public const string Depot = "Wantre/survolt", Site = "https://wantre.github.io/survolt/"; const string Fichier = "mises-a-jour.json"; internal static string Api = $"https://api.github.com/repos/{Depot}/releases/latest", Racine = $"https://github.com/{Depot}/releases/download/";
    public sealed class Carnet { public DateTime? Vue { get; set; } public DateTime? Faite { get; set; } public string? Depuis { get; set; } public List<string> Ecartees { get; set; } = []; }
    public sealed record Parution(Version V, string Url, long Taille, string Sha, string Notes);
    readonly Carnet _c = Store.Load<Carnet>(Fichier); readonly CancellationTokenSource _fin = new(); int _occupe; double _prochain = -1;
    public Carnet Suivi => _c; public PhaseMaj Phase { get; private set; } public Parution? Trouvee { get; private set; } public double Avance { get; private set; } public string? Souci { get; private set; }
    /// <summary>La nouvelle version est là, vérifiée et essayée.</summary>
    public bool Prete => Phase == PhaseMaj.Prete;
    static string Neuf => Path.Combine(Installation.Ici, Installation.Neuf);

    /// <summary>Lit l'annonce de GitHub. Rien n'est accepté sans empreinte, ni depuis une autre adresse que notre page des versions.</summary>
    public static Parution? Lire(string json)
    {
        using var d = JsonDocument.Parse(json); var r = d.RootElement; if (r.TryGetProperty("draft", out var b) && b.GetBoolean() || r.TryGetProperty("prerelease", out var q) && q.GetBoolean()) return null; if (!Version.TryParse(r.GetProperty("tag_name").GetString()?.TrimStart('v', 'V'), out var v)) return null; v = new(v.Major, v.Minor, Math.Max(0, v.Build));
        foreach (var a in r.GetProperty("assets").EnumerateArray()) if (a.GetProperty("name").GetString() == Installation.Exe) { var url = a.GetProperty("browser_download_url").GetString() ?? ""; var sha = a.TryGetProperty("digest", out var g) ? g.GetString() ?? "" : ""; if (!url.StartsWith(Racine, StringComparison.Ordinal) || !sha.StartsWith("sha256:", StringComparison.Ordinal) || sha.Length != 71) return null; return new(v, url, a.GetProperty("size").GetInt64(), sha[7..].ToLowerInvariant(), r.TryGetProperty("body", out var n) ? n.GetString() ?? "" : ""); } return null;
    }
    /// <summary>Un moment où remplacer Survolt ne se verra pas.</summary>
    public static bool Moment(bool jeu, bool direct, bool travail, bool visible, double inactif) => !jeu && !direct && !travail && (visible ? inactif > 300 : inactif > 20);

    static HttpClient Client() { var h = new HttpClient { Timeout = TimeSpan.FromMinutes(15) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Survolt"); h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json"); return h; }
    public void Battre(double t, bool libre)
    {
        if (_prochain < 0) _prochain = t + 45; if (!e.Settings.MisesAJour || t < _prochain || !libre || Prete) return; _prochain = t + 6 * 3600; _ = Chercher(false);
    }
    /// <summary>Regarde s'il y a plus récent, puis télécharge. Un refus du réseau n'est pas une panne : on réessaie plus tard.</summary>
    public async Task Chercher(bool demande)
    {
        if (Exemple.Actif || Interlocked.Exchange(ref _occupe, 1) == 1) return; try
        {
            Souci = null; Phase = PhaseMaj.Cherche; using var h = Client(); var p = Lire(await h.GetStringAsync(Api, _fin.Token)); _c.Vue = DateTime.Now; Store.Save(Fichier, _c); if (p == null || p.V <= Installation.Actuelle || !demande && _c.Ecartees.Contains(p.V.ToString())) { Phase = PhaseMaj.AJour; return; }
            Trouvee = p; if (!Inscriptible()) { Phase = PhaseMaj.Ratee; Souci = "Elle s'installera dès que Survolt aura les droits administrateur."; return; }
            Phase = PhaseMaj.Telecharge; Avance = 0; if (!(File.Exists(Neuf) && Conforme(Neuf, p))) await Telecharger(h, p); if (!Conforme(Neuf, p)) { File.Delete(Neuf); throw new InvalidDataException("Le fichier reçu ne correspond pas à celui qui a été publié. Il est effacé."); }
            if (!Essayer(Neuf)) { File.Delete(Neuf); Ecarter(p.V); throw new InvalidDataException($"La version {Installation.Dire(p.V)} ne démarre pas sur ce PC. Tu gardes celle-ci."); }
            Phase = PhaseMaj.Prete; e.Say($"Survolt {Installation.Dire(p.V)} est prêt, il se met en place dès que tu fais une pause", "\uE777");
        }
        catch (OperationCanceledException) when (_fin.IsCancellationRequested) { }
        catch (Exception x) { Phase = PhaseMaj.Ratee; Souci = x is HttpRequestException or TaskCanceledException ? "GitHub ne répond pas pour l'instant." : x.Message; Log.Write("Mise à jour : " + x.Message); }
        finally { Interlocked.Exchange(ref _occupe, 0); }
    }
    static bool Inscriptible() { try { var f = Path.Combine(Installation.Ici, ".ecriture"); File.WriteAllText(f, ""); File.Delete(f); return true; } catch { return false; } }
    async Task Telecharger(HttpClient h, Parution p)
    {
        using var r = await h.GetAsync(p.Url, HttpCompletionOption.ResponseHeadersRead, _fin.Token); r.EnsureSuccessStatusCode(); await using var s = await r.Content.ReadAsStreamAsync(_fin.Token); await using var f = new FileStream(Neuf, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 17, true); var b = new byte[1 << 17]; long n = 0; int k;
        while ((k = await s.ReadAsync(b, _fin.Token)) > 0) { n += k; if (n > p.Taille) throw new InvalidDataException("Le fichier reçu est plus gros que prévu."); await f.WriteAsync(b.AsMemory(0, k), _fin.Token); Avance = n / (double)p.Taille; }
    }
    public static bool Conforme(string f, Parution p) => new FileInfo(f).Length == p.Taille && Installation.Empreinte(f) == p.Sha && Installation.VersionDe(f) == p.V;
    /// <summary>La nouvelle version démarre à part, sans rien toucher, et doit répondre qu'elle va bien.</summary>
    static bool Essayer(string f) { try { using var q = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f, "--verifier") { UseShellExecute = false, CreateNoWindow = true })!; if (!q.WaitForExit(60000)) { q.Kill(); return false; } return q.ExitCode == 0; } catch (Exception x) { Log.Write("Essai de la nouvelle version : " + x.Message); return false; } }
    public void Ecarter(Version v) { if (!_c.Ecartees.Contains(v.ToString())) _c.Ecartees.Add(v.ToString()); Store.Save(Fichier, _c); }
    public void Noter(string depuis) { _c.Faite = DateTime.Now; _c.Depuis = depuis; Store.Save(Fichier, _c); Installation.Rafraichir(); }
    public void Dispose() => _fin.Cancel();
}
