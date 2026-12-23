namespace Survolt.Core;

/// <summary>À quel point la session est fatiguée, de 0 (PC qui vient de démarrer) à 100, et pourquoi.</summary>
public sealed record Usure(int Note, List<(string quoi, int points, string detail)> Raisons)
{
    public string Mot => Note < 12 ? "Comme neuf" : Note < 32 ? "En forme" : Note < 55 ? "Fatigué" : "À bout";

    static double Part(double v, double bas, double haut) => Math.Clamp((v - bas) / (haut - bas), 0, 1);
    public static Usure Calculer(EtatMemoire m, int motsPerdus, int poigneesBureau, TimeSpan allume)
    {
        var l = new List<(string, int, string)>(); void A(string q, double p, string d) { int n = (int)Math.Round(p); if (n > 0) l.Add((q, n, d)); }
        A("Mémoire promise", 32 * Part(m.PartEngagee, 65, 97), $"{Fmt.N(m.PartEngagee, "0")} % de la limite de Windows"); A("Fuites", 24 * Part(m.Poignees, 220_000, 1_000_000), $"{m.Poignees:N0} poignées ouvertes");
        A("Noyau de Windows", 12 * Part(m.Totale == 0 ? 0 : 100.0 * (m.NoyauFixe + m.NoyauPagine) / m.Totale, 4, 14), $"{Fmt.Bytes(m.NoyauFixe + m.NoyauPagine)} occupés");
        A("Dictionnaire de l'explorateur", motsPerdus > 0 ? 26 : 0, $"{motsPerdus} propriétés illisibles"); A("Bureau", 8 * Part(poigneesBureau, 4500, 12_000), $"{poigneesBureau:N0} poignées dans l'explorateur"); A("Temps allumé", 6 * Part(allume.TotalDays, 2, 12), Fmt.Duration(allume));
        return new(Math.Min(100, l.Sum(x => x.Item2)), l.OrderByDescending(x => x.Item2).ToList());
    }
}
