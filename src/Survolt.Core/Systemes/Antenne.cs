using System.Text.RegularExpressions;

namespace Survolt.Core;

/// <summary>
/// Un direct ne se rattrape pas : une image en retard est une image perdue pour tout le monde. Survolt reconnaît le programme qui filme
/// ou envoie une vidéo en ce moment, et protège toute la chaîne qui la fabrique : celui qui l'a lancé et ce qu'il fait tourner.
/// </summary>
public sealed partial class Antenne
{
    /// <summary>Outils qui servent aussi bien à convertir un fichier qu'à diffuser : seule leur ligne de commande le dit.</summary>
    static readonly HashSet<string> Outils = new(StringComparer.OrdinalIgnoreCase) { "ffmpeg", "gst-launch-1.0", "obs-ffmpeg-mux", "streamlink", "mediamtx", "nginx", "vlc" };
    /// <summary>Ceux-là lancent tout et n'importe quoi : leurs autres enfants n'ont rien à voir avec le direct.</summary>
    static readonly HashSet<string> Lanceurs = new(StringComparer.OrdinalIgnoreCase) { "explorer", "WindowsTerminal", "Code", "Cursor", "devenv", "services", "svchost", "taskhostw", "wininit", "winlogon", "claude" };
    [GeneratedRegex(@"\b(rtmps?|srt|rtsps?|udp|rtp|whip|icecast)://|(^|\s)-f\s+(flv|rtp|rtsp|gdigrab|dshow)\b|ddagrab|gfxcapture|\s-re\s", RegexOptions.IgnoreCase)] private static partial Regex Signe();
    public static bool EstDirect(string? commande) => commande != null && Signe().IsMatch(commande);

    readonly Dictionary<(int, long), bool> _vus = new();
    /// <summary>Programmes de la chaîne en cours. Vide quand rien n'est diffusé.</summary>
    public HashSet<int> Pids { get; private set; } = [];

    public bool Regarder(IReadOnlyDictionary<int, ProcInfo> procs, Func<int, string?>? commande = null)
    {
        var avant = Pids.Count; HashSet<int>? tout = null; commande ??= Spectres.Commande;
        foreach (var p in procs.Values)
        {
            if (!Outils.Contains(p.Name)) continue; if (!_vus.TryGetValue(p.Key, out var d)) _vus[p.Key] = d = EstDirect(commande(p.Pid)); if (!d) continue;
            tout ??= []; tout.Add(p.Pid); if (procs.TryGetValue(p.Parent, out var q) && q.Created <= p.Created && !Lanceurs.Contains(q.Name)) tout.UnionWith(ProcessTable.Family(procs, q.Pid));
        }
        if (_vus.Count > 60) foreach (var k in _vus.Keys.Where(k => !procs.TryGetValue(k.Item1, out var p) || p.Created != k.Item2).ToList()) _vus.Remove(k);
        Pids = tout ?? []; return avant == 0 && Pids.Count > 0;
    }
}
