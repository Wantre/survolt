using System.Diagnostics;
using System.Globalization;

namespace Survolt.Core;

/// <summary>Petits travaux que Survolt confie à une seconde copie de lui-même : une mesure ne doit pas partager le processus de celui qui la lit.</summary>
public static class Auxiliaires
{
    /// <summary>Renvoie le code de sortie si la ligne de commande demande un de ces travaux, sinon rien.</summary>
    public static int? Lancer(string[] a) => a switch
    {
        ["--charge", var s, ..] => Faire(() => Bench.Hog(int.Parse(s))),
        ["--veille-ecran", var d, var m, var p, ..] => Cadence.Veiller(d, m, int.Parse(p)),
        ["--dictionnaire", ..] => Math.Min(99, Dictionnaire.Perdus()),
        ["--faux-jeu", var s, ..] => Faire(() => Dessiner(int.Parse(s), 1920, 1080, 1, true)),
        ["--faux-rendu", var s, ..] => Faire(() => Dessiner(int.Parse(s), 2560, 1440, 3, false)),
        _ => null,
    };
    static int Faire(Action a) { try { a(); return 0; } catch (Exception e) { Log.Write("Travail annexe : " + e.Message); return 1; } }

    /// <summary>Dessine la petite scène sans rien montrer, aussi vite que la carte graphique le permet. Le faux jeu annonce ses images par seconde.</summary>
    static void Dessiner(int secondes, int l, int h, int serie, bool dire)
    {
        using var g = new Graphique(); using var j = new PetitJeu(g, l, h); using var coin = g.Creer(2, 2, Graphique.BGRA); using var r = new Graphique.Relecture(g, 2, 2, Graphique.BGRA, 4); var o = new byte[16];
        var c = Stopwatch.StartNew(); double tour = 0; int n = 0; using var sortie = dire ? new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true } : null;
        while (c.Elapsed.TotalSeconds < secondes)
        {
            for (int i = 0; i < serie; i++) j.Dessiner(c.Elapsed.TotalSeconds, 0, 0, 0, true, 3);
            g.CopierZone(coin.Tex, j.Image.Tex, 0, 0, 2, 2); r.Demander(coin); r.Prendre(o, true); n++;
            if (c.Elapsed.TotalSeconds - tour >= .25) { sortie?.WriteLine((n / (c.Elapsed.TotalSeconds - tour)).ToString("0.0", CultureInfo.InvariantCulture)); tour = c.Elapsed.TotalSeconds; n = 0; }
        }
    }
    public static Process Copie(string arguments, bool ecouter = false) => Process.Start(new ProcessStartInfo(Environment.ProcessPath!, arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = ecouter })!;
}
