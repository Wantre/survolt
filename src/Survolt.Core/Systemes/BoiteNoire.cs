using System.Text.RegularExpressions;

namespace Survolt.Core;

/// <summary>Ligne brute d'un journal de Windows, réduite à ce qui compte.</summary>
public sealed record Trace(DateTime Quand, string Genre, string Qui = "", long Code = 0);
/// <summary>Une panne racontée : quand, combien de fois, pourquoi, et quoi faire.</summary>
public sealed record Incident(DateTime Debut, DateTime Fin, int Fois, Gravite Gravite, string Genre, string Titre, string Pourquoi, string? Faire);

/// <summary>
/// Boîte noire : Windows note tout ce qui casse, dans des journaux que personne ne sait lire. Elle les rassemble, recolle ce qui s'est passé
/// au même moment et le raconte en une phrase.
/// </summary>
public static partial class BoiteNoire
{
    [GeneratedRegex(@"(?:disque|disk|Harddisk)\s*(\d+)", RegexOptions.IgnoreCase)] private static partial Regex Numero();

    /// <summary>Codes d'écran bleu les plus courants : la pièce probable, et le geste utile.</summary>
    static (string cause, string faire) Bleu(long code) => code switch
    {
        0x116 or 0x117 or 0x119 or 0x141 or 0x10E => ("La carte graphique n'a plus répondu.", "Enlève tout overclock de la carte, puis réinstalle son pilote proprement."),
        0x124 or 0x9C => ("Le processeur a signalé une erreur électrique ou une surchauffe.", "Remets les réglages d'usine du BIOS et vérifie le refroidissement et l'alimentation."),
        0x1A or 0x50 or 0x4E or 0x12B or 0x109 => ("Des données se sont abîmées en mémoire.", "Teste la mémoire. Si elle a des erreurs, coupe XMP dans le BIOS ou change la barrette."),
        0xD1 or 0xA or 0x3B or 0x7E or 0x1E or 0x139 or 0xC4 or 0xC2 or 0x13A => ("Un pilote a fait une erreur.", "Mets à jour les pilotes installés récemment, surtout réseau, son et clavier ou souris."),
        0x133 or 0x101 => ("Un pilote a bloqué le processeur trop longtemps.", "Mets à jour le pilote du disque et celui de la carte réseau."),
        0x9F or 0xA0 => ("Un appareil ne s'est pas réveillé après une veille.", "Mets à jour le pilote de la carte réseau et du Bluetooth."),
        0x7A or 0x77 or 0x154 or 0xED or 0x7B => ("Windows n'a pas pu lire son disque.", "Copie tes fichiers importants ailleurs, puis vérifie le disque."),
        0xEF or 0xC000021A => ("Une pièce essentielle de Windows s'est arrêtée.", "Répare les fichiers de Windows depuis la section Réparations."),
        _ => ("Windows s'est arrêté pour se protéger.", "Si ça recommence, note ce que tu faisais juste avant."),
    };

    public static List<Trace> Relever(int jours = 30)
    {
        var l = new List<Trace>(); void Lire(string quoi, Action a) { try { a(); } catch (Exception e) { Log.Write($"Boîte noire, {quoi} : {e.Message}"); } }
        static string S(IList<System.Diagnostics.Eventing.Reader.EventProperty> p, int i) => p.Count > i ? p[i].Value?.ToString() ?? "" : ""; static long N(string s) => long.TryParse(s, out var v) ? v : 0;
        Lire("arrêts", () => { foreach (var e in Health.Events("System", "Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41", jours, texte: false)) { long c = N(S(e.props, 0)); l.Add(new(e.when, c != 0 ? "bleu" : "arret", "", c)); } });
        Lire("carte graphique", () => { foreach (var e in Health.Events("System", "(Provider[@Name='Display'] and EventID=4101) or (Provider[@Name='nvlddmkm'] and (EventID=153 or EventID=13 or EventID=14)) or (Provider[@Name='amdkmdag' or @Name='amdwddmg'] and EventID=4101)", jours, texte: false)) l.Add(new(e.when, Relance(e.props) ? "carte" : "alerte")); });
        Lire("matériel", () => { foreach (var e in Health.Events("System", "Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2 or Level=3)", jours, texte: false)) l.Add(new(e.when, "materiel")); });
        Lire("disques", () => { foreach (var e in Health.Events("System", "Provider[@Name='disk'] and (EventID=7 or EventID=51 or EventID=153 or EventID=154)", jours, 3000, false)) l.Add(new(e.when, "disque", Numero().Match(S(e.props, 0)).Groups[1].Value)); });
        Lire("écritures", () => { foreach (var e in Health.Events("System", "(Provider[@Name='Ntfs' or @Name='Microsoft-Windows-Ntfs'] and (EventID=50 or EventID=140)) or (Provider[@Name='Application Popup'] and EventID=26 and Level=2)", jours, texte: false)) l.Add(new(e.when, "ecriture")); });
        Lire("applis", () => { foreach (var e in Health.Events("Application", "Provider[@Name='Application Error'] and EventID=1000", jours, texte: false)) l.Add(new(e.when, "plantage", S(e.props, 0))); foreach (var e in Health.Events("Application", "Provider[@Name='Application Hang'] and EventID=1002", jours, texte: false)) l.Add(new(e.when, "fige", S(e.props, 0))); });
        return l;
    }

    /// <summary>Le pilote NVIDIA range dans le même événement une vraie remise à zéro (« TDR ») et une simple erreur rattrapée sans que rien ne se voie.</summary>
    internal static bool Relance(IEnumerable<System.Diagnostics.Eventing.Reader.EventProperty> p) { var s = string.Join(" ", p.Select(x => x.Value?.ToString())); return !s.Contains("Error occurred", StringComparison.OrdinalIgnoreCase) || s.Contains("TDR", StringComparison.OrdinalIgnoreCase); }
    static string Nom(string exe) => AppList.NiceName(Path.GetFileNameWithoutExtension(exe), "");
    /// <summary>Recolle les lignes du même genre séparées de moins de trois heures, puis explique chaque paquet.</summary>
    public static List<Incident> Raconter(IEnumerable<Trace> traces)
    {
        var tout = traces.OrderBy(t => t.Quand).ToList(); var o = new List<Incident>();
        foreach (var g in tout.GroupBy(t => (t.Genre, t.Qui, t.Code)))
        {
            var l = g.ToList(); for (int i = 0; i < l.Count;) { int j = i; while (j + 1 < l.Count && (l[j + 1].Quand - l[j].Quand).TotalHours < 3) j++; o.Add(Expliquer(g.Key.Genre, g.Key.Qui, g.Key.Code, l[i].Quand, l[j].Quand, j - i + 1, tout)); i = j + 1; }
        }
        // Une appli qui plante une seule fois n'apprend rien, sauf au moment d'une autre panne : elle y est déjà citée
        return o.Where(i => i.Genre is not ("plantage" or "fige") || i.Fois > 1).OrderByDescending(i => i.Fin).ToList();
    }
    static Incident Expliquer(string genre, string qui, long code, DateTime a, DateTime b, int n, List<Trace> tout)
    {
        string fois = n == 1 ? "" : $" {n} fois"; switch (genre)
        {
            case "bleu": { var (c, f) = Bleu(code); return new(a, b, n, Gravite.Grave, genre, $"Écran bleu{fois}", $"{c} Code 0x{code:X}.", f); }
            case "arret": return new(a, b, n, n > 1 ? Gravite.Attention : Gravite.Info, genre, $"Le PC s'est coupé net{fois}", "Windows n'a rien vu venir : coupure de courant, bouton maintenu ou alimentation fatiguée.", n > 1 ? "Si tu n'as rien fait pour ça, essaie une autre prise, puis fais contrôler l'alimentation." : null);
            case "carte":
                {
                    var avec = tout.Where(t => t.Genre is "plantage" or "fige" && t.Quand > a.AddMinutes(-3) && t.Quand < b.AddMinutes(3)).Select(t => Nom(t.Qui)).Distinct().Take(3).ToList();
                    return new(a, b, n, n > 3 ? Gravite.Grave : Gravite.Attention, genre, $"La carte graphique a décroché{fois}", "Son pilote ne répondait plus et Windows l'a relancé : écran noir une seconde, ou jeu fermé." + (avec.Count > 0 ? $" Au même moment, {string.Join(", ", avec)} s'est arrêté." : ""), "Enlève tout overclock de la carte. Si ça continue, réinstalle le pilote avec l'option « Nouvelle installation ».");
                }
            case "alerte":
                {
                    var avec = tout.Where(t => t.Genre is "plantage" or "fige" && t.Quand > a.AddMinutes(-3) && t.Quand < b.AddMinutes(3)).Select(t => Nom(t.Qui)).Distinct().Take(3).ToList();
                    return new(a, b, n, avec.Count > 0 || n > 20 ? Gravite.Attention : Gravite.Info, genre, $"Le pilote graphique a rattrapé une erreur{fois}", "Un programme lui a donné un travail qui a échoué. Rien ne s'est éteint à l'écran." + (avec.Count > 0 ? $" Au même moment, {string.Join(", ", avec)} s'est arrêté." : ""), n > 5 ? "Si un jeu ou un rendu se ferme tout seul à ces heures-là, mets son programme et le pilote à jour." : null);
                }
            case "materiel": return new(a, b, n, Gravite.Grave, genre, $"Erreur matérielle{fois}", "Le processeur ou la mémoire s'est trompé, et Windows a rattrapé l'erreur.", "Remets les réglages d'usine du BIOS (garde seulement XMP), puis teste la mémoire.");
            case "disque": return new(a, b, n, n > 5 ? Gravite.Attention : Gravite.Info, genre, qui.Length > 0 ? $"Le disque n° {qui} n'a pas répondu{fois}" : $"Un disque n'a pas répondu{fois}", "Pendant une erreur de disque, l'explorateur et les jeux peuvent se figer plusieurs secondes. C'est souvent un disque USB mal branché.", "Change de câble ou de port USB. Si c'est un disque interne, copie son contenu ailleurs.");
            case "ecriture": return new(a, b, n, Gravite.Grave, genre, $"Des fichiers n'ont pas pu être écrits{fois}", "Un disque a disparu pendant que Windows écrivait dessus. Les fichiers copiés à ce moment-là sont peut-être incomplets.", "Vérifie les fichiers copiés à cette heure-là, et éjecte toujours un disque USB avant de le débrancher.");
            case "fige": return new(a, b, n, Gravite.Info, genre, $"{Nom(qui)} s'est figé{fois}", "L'appli ne répondait plus et a été fermée.", null);
            default: return new(a, b, n, n > 4 ? Gravite.Attention : Gravite.Info, genre, $"{Nom(qui)} a planté{fois}", "L'appli s'est arrêtée toute seule.", "Mets-la à jour ou réinstalle-la. Pour un jeu Steam, vérifie l'intégrité des fichiers.");
        }
    }
    public static List<Incident> Lire(int jours = 30) => Exemple.Actif ? Exemple.Incidents() : Raconter(Relever(jours));
    /// <summary>Jours écoulés depuis la dernière vraie panne. Les applis qui plantent seules ne comptent pas.</summary>
    public static double Tranquille(IEnumerable<Incident> l, DateTime maintenant, int jours = 30) { var p = l.Where(i => i.Genre is not ("plantage" or "fige" or "alerte")).Select(i => i.Fin).DefaultIfEmpty(maintenant.AddDays(-jours)).Max(); return Math.Max(0, (maintenant - p).TotalDays); }
}
