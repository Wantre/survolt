using System.Diagnostics;

namespace Survolt.Core;

/// <summary>Chaque système prouve ce qu'il fait par une mesure, coupé puis allumé. Un écart trop petit est annoncé comme tel.</summary>
public static class Preuves
{
    public static readonly HashSet<string> Possibles = ["aiguillage", "reserve", "boussole", "metronome", "tremplin", "maree", "mirage", "echo"];
    public static async Task<string> Prouver(Systemes s, Engine e, string id, IProgress<double>? p = null)
    {
        if (Exemple.Actif) return Exemple.Preuve(id); var r = await Task.Run(() => id switch { "metronome" => Metronome(e, p), "tremplin" => Tremplin(p), "aiguillage" => Aiguillage(p), "reserve" => s.Reserve.Prouver(e.Games.All), "boussole" => Boussole.Resumer(Boussole.Mesurer(p)), "maree" => Maree(s, e), "mirage" => Mirage(), "echo" => Echo(s), _ => "" }); if (r != "") s.NoterPreuve(id, r); return r;
    }

    /// <summary>Sans, avec, avec, sans : ce que le PC fait de lui-même pendant la mesure s'annule.</summary>
    static string Metronome(Engine e, IProgress<double>? p)
    {
        var cibles = e.Plan.Lanes.Where(x => x.Value == Lane.Sourdine).ToDictionary(); if (cibles.Count < 3) return "Rien à mesurer : aucun programme de fond ne réveille le PC en ce moment."; bool[] ordre = [false, true, true, false, false, true, true, false]; var sans = new List<double>(); var avec = new List<double>(); bool avant = e.Suspended; e.Suspended = true; try
        {
            for (int i = 0; i < ordre.Length; i++) { e.Governor.Apply(ordre[i] ? cibles : new Dictionary<int, Lane>(), e.Procs.Current); Thread.Sleep(900); var t = new ProcessTable(); t.Refresh(); Thread.Sleep(1600); var q = t.Refresh(); (ordre[i] ? avec : sans).Add(q.Values.Where(x => cibles.ContainsKey(x.Pid)).Sum(x => x.Reveils)); p?.Report((i + 1.0) / ordre.Length); }
        }
        finally { e.Suspended = avant; }
        double a = sans.Order().ElementAt(sans.Count / 2), b = avec.Order().ElementAt(avec.Count / 2), bruit = (sans.Max() - sans.Min() + avec.Max() - avec.Min()) / 4; return a - b > bruit && a > b * 1.05 ? $"{a:N0} réveils par seconde sans, {b:N0} avec : {(1 - b / a) * 100:0} % de moins pour {cibles.Count} programmes." : $"Pas d'écart net cette fois : {a:N0} réveils par seconde sans, {b:N0} avec.";
    }
    /// <summary>Un petit jeu et un gros rendu se partagent la carte graphique : d'abord à égalité, puis le rendu passe après.</summary>
    static string Aiguillage(IProgress<double>? p)
    {
        bool[] ordre = [false, true, true, false, false, true, true, false]; const double pose = .7, fenetre = 1.3; int duree = (int)((pose + fenetre) * ordre.Length) + 5; var l = new[] { new List<double>(), new List<double>() }; var lus = new List<(double t, double v)>(); var c = Stopwatch.StartNew();
        using var jeu = Auxiliaires.Copie($"--faux-jeu {duree}", true); using var rendu = Auxiliaires.Copie($"--faux-rendu {duree}"); try
        {
            jeu.OutputDataReceived += (_, e) => { if (double.TryParse(e.Data, System.Globalization.CultureInfo.InvariantCulture, out var v)) lock (lus) lus.Add((c.Elapsed.TotalSeconds, v)); }; jeu.BeginOutputReadLine(); Thread.Sleep(2500);
            for (int i = 0; i < ordre.Length; i++) { if (!Governor.FileGraphique(rendu, ordre[i] ? 0 : 2)) return "Windows refuse de ranger la file de la carte graphique sur ce PC."; Thread.Sleep((int)(pose * 1000)); double t = c.Elapsed.TotalSeconds + .25; Thread.Sleep((int)(fenetre * 1000)); lock (lus) l[ordre[i] ? 1 : 0].AddRange(lus.Where(x => x.t > t).Select(x => x.v)); p?.Report((i + 1.0) / ordre.Length); }
        }
        finally { foreach (var x in new[] { jeu, rendu }) try { x.Kill(); } catch { } }
        if (l[0].Count < 6 || l[1].Count < 6) return "Pas assez d'images pour conclure."; double a = Stats.Median(l[0]), b = Stats.Median(l[1]); return b > a * 1.08 ? $"Un petit jeu à côté d'un gros rendu : {a:0} images par seconde sans, {b:0} avec, soit {(b / a - 1) * 100:0} % de plus." : $"Pas d'écart net cette fois : {a:0} images par seconde sans, {b:0} avec.";
    }
    /// <summary>Même petit calcul, PC saturé : lancé comme d'habitude, puis placé devant.</summary>
    static string Tremplin(IProgress<double>? p)
    {
        var moi = Environment.ProcessPath!; var charges = Enumerable.Range(0, 2).Select(_ => Process.Start(new ProcessStartInfo(moi, "--charge 14") { UseShellExecute = false, CreateNoWindow = true })!).ToList(); try
        {
            Thread.Sleep(900); var l = new[] { new List<double>(), new List<double>() }; for (int i = 0; i < 10; i++) { bool devant = i % 4 is 1 or 2; var c = Stopwatch.StartNew(); using var q = Process.Start(new ProcessStartInfo(moi, "--dictionnaire") { UseShellExecute = false, CreateNoWindow = true })!; if (devant) try { q.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { } q.WaitForExit(9000); l[devant ? 1 : 0].Add(c.Elapsed.TotalMilliseconds); p?.Report((i + 1) / 10.0); }
            double a = l[0].Order().ElementAt(l[0].Count / 2), b = l[1].Order().ElementAt(l[1].Count / 2); return a > b * 1.08 ? $"PC saturé, un programme s'ouvre en {b:N0} ms au lieu de {a:N0} : {Fmt.N(a / b, "0.0")} fois plus vite." : $"Pas d'écart net cette fois : {a:N0} ms sans, {b:N0} ms avec.";
        }
        finally { foreach (var c in charges) { try { c.Kill(); } catch { } c.Dispose(); } }
    }
    static string Maree(Systemes s, Engine e)
    {
        long avant = Memoire.Lire().Disponible; var (o, n) = s.Maree.Descendre(e.Procs.Current, s.Garder(), s.Session, Systemes.Maintenant, 60); Thread.Sleep(400); long apres = Memoire.Lire().Disponible; s.Compter("maree", o); return n == 0 ? "Rien à rendre : tout ce qui est ouvert travaille." : $"{Fmt.Bytes(o)} rendus par {Fmt.Plural(n, "programme endormi", "programmes endormis")} : {Fmt.Bytes(avant)} disponibles, puis {Fmt.Bytes(apres)}.";
    }
    static string Mirage() { using var d = new Demonstration(); var (a, b, v, m) = d.Noter(); return $"À chaque instant, l'écran montre la bonne image à {a:0} %, contre {b:0} % sans Mirage. En 1080p : {Fmt.N(v, "0.00")} ms de carte graphique par vraie image, {Fmt.N(m, "0.00")} ms par image ajoutée."; }
    static string Echo(Systemes s)
    {
        if (s.Echo is not { } x) return "Allume Écho pour le mesurer."; var f = Path.Combine(Survolt.Core.Echo.Telechargements, $"survolt-essai-{Environment.TickCount64}.txt"); var vu = new ManualResetEventSlim(); void V(string c) { if (c.Equals(f, StringComparison.OrdinalIgnoreCase)) vu.Set(); } x.Arrive += V; var t = Stopwatch.StartNew(); try { File.WriteAllText(f, "essai"); return vu.Wait(6000) ? $"Fichier annoncé {t.ElapsedMilliseconds} ms après sa création." : "L'annonce n'est pas partie."; } finally { x.Arrive -= V; try { File.Delete(f); } catch { } }
    }
}
