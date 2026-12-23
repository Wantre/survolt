using System.Diagnostics;
using System.Text.Json;

namespace Survolt.Tests;

public static class Pose
{
    static string Neuf(string n) { var d = Path.Combine(Path.GetTempPath(), $"survolt-{n}-{Environment.ProcessId}"); if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d); return d; }
    static string Annonce(string tag, string url, string digest, long taille = 10, bool avant = false, string nom = "Survolt.exe") => JsonSerializer.Serialize(new { tag_name = tag, draft = false, prerelease = avant, body = "notes", assets = new[] { new { name = nom, size = taille, digest, browser_download_url = url } } });
    [Test("Mises à jour : seule notre page est écoutée, et jamais sans empreinte")]
    public static void Annonces()
    {
        const string bon = "https://github.com/Wantre/survolt/releases/download/v3.1.0/Survolt.exe"; var sha = "sha256:" + new string('a', 64); var p = MisesAJour.Lire(Annonce("v3.1.0", bon, sha)); T.Vrai(p != null && p.V == new Version(3, 1, 0) && p.Sha == new string('a', 64) && p.Taille == 10, $"{p}"); T.Egal(new Version(3, 1, 0), MisesAJour.Lire(Annonce("v3.1", bon, sha))!.V);
        T.Vrai(MisesAJour.Lire(Annonce("v3.1.0", "https://github.com/autre/survolt/releases/download/v3.1.0/Survolt.exe", sha)) == null, "autre dépôt"); T.Vrai(MisesAJour.Lire(Annonce("v3.1.0", "https://exemple.test/Survolt.exe", sha)) == null, "autre site"); T.Vrai(MisesAJour.Lire(Annonce("v3.1.0", bon, "")) == null, "sans empreinte"); T.Vrai(MisesAJour.Lire(Annonce("v3.1.0", bon, "sha256:abc")) == null, "empreinte coupée");
        T.Vrai(MisesAJour.Lire(Annonce("v3.1.0", bon, sha, 10, true)) == null, "essai"); T.Vrai(MisesAJour.Lire(Annonce("v3.1.0", bon, sha, 10, false, "autre.zip")) == null, "autre fichier"); T.Vrai(MisesAJour.Lire(Annonce("bientot", bon, sha)) == null, "sans numéro");
    }
    [Test("Mises à jour : attend une pause, jamais pendant un jeu ou un direct")]
    public static void Pauses()
    {
        T.Vrai(MisesAJour.Moment(false, false, false, false, 30), "réduit, pause"); T.Vrai(!MisesAJour.Moment(true, false, false, false, 999), "jeu"); T.Vrai(!MisesAJour.Moment(false, true, false, false, 999), "direct"); T.Vrai(!MisesAJour.Moment(false, false, true, false, 999), "travail"); T.Vrai(!MisesAJour.Moment(false, false, false, true, 60), "fenêtre ouverte"); T.Vrai(MisesAJour.Moment(false, false, false, true, 400), "absent");
        T.Egal("3.0", Installation.Dire(new(3, 0, 0))); T.Egal("3.0.1", Installation.Dire(new(3, 0, 1)));
    }
    [Test("Mises à jour : l'échange garde l'ancienne version, le retour la rend")]
    public static void Echange()
    {
        var d = Neuf("echange"); try
        {
            string F(string n) => Path.Combine(d, n); File.WriteAllText(F("Survolt.exe"), "v1"); File.WriteAllText(F("Survolt.neuf.exe"), "v2"); Installation.Echanger(d); T.Egal("v2", File.ReadAllText(F("Survolt.exe"))); T.Egal("v1", File.ReadAllText(F("Survolt.ancien.exe"))); Installation.Revenir(d); T.Egal("v1", File.ReadAllText(F("Survolt.exe"))); T.Vrai(!File.Exists(F("Survolt.ancien.exe")), "ancien");
            File.WriteAllText(F("Survolt.neuf.exe"), "v3"); File.WriteAllText(F("Survolt.ancien.exe"), "v0"); using (File.Open(F("Survolt.ancien.exe"), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) Installation.Echanger(d); T.Egal("v3", File.ReadAllText(F("Survolt.exe"))); T.Vrai(Installation.Balayer(d) && !File.Exists(F("Survolt.ancien.exe")), "balayage");
            File.Delete(F("Survolt.exe")); File.WriteAllText(F("Survolt.exe"), "v3"); try { Installation.Echanger(d); T.Vrai(false, "sans nouvelle version"); } catch (FileNotFoundException) { } T.Egal("v3", File.ReadAllText(F("Survolt.exe")), "rien perdu");
        } finally { Directory.Delete(d, true); }
    }
    [Test("Installation : les choix passent entiers à l'installation en administrateur")]
    public static void Passage()
    {
        var c = new Choix(Genre.Commun, false, true, true, false, false, true) { Donnees = @"C:\Un dossier\Survolt", Ecran = @"D:\Bureau à moi" }; var r = Choix.Lire(c.Arguments()); T.Egal(c with { Parent = Environment.ProcessId }, r); T.Egal(Genre.Perso, Choix.Lire(["--perso", "--options="]).Genre); T.Vrai(!Choix.Lire(["--options="]).Demarrage && Choix.Lire([]) is { Ronde: true, Examen: true, AFond: false }, "options"); T.Vrai(Choix.Lire(["--compte=n'importe quoi"]).Compte.StartsWith("S-1-"), "compte refusé");
        var x = new System.Xml.XmlDocument(); x.LoadXml(Installation.Xml(@"C:\Program Files\R&D\Survolt.exe", "S-1-5-21-1", true).Replace("<?xml version=\"1.0\" encoding=\"UTF-16\"?>", "").Trim()); T.Egal(@"C:\Program Files\R&D\Survolt.exe", x.GetElementsByTagName("Command")[0]!.InnerText);
    }
    [Test("Installation : les copies portables sont reprises, avec tout ce qui permet d'annuler")]
    public static void Reprise()
    {
        var d = Neuf("reprise"); try
        {
            string A = Path.Combine(d, "a"), B = Path.Combine(d, "b"), V = Path.Combine(d, "v"); foreach (var x in new[] { A, B }) Directory.CreateDirectory(x); Directory.CreateDirectory(Path.Combine(B, "affiches")); File.WriteAllText(Path.Combine(B, "affiches", "x.jpg"), "img");
            Change C(string nom, string? old, string neuf, int jour) => new() { Owner = "o", Kind = "reg", Target = @"HKCU\Software\X", Name = nom, Old = old, OldKind = "DWord", New = neuf, When = new(2026, 1, jour) }; void J(string x, params Change[] l) => File.WriteAllText(Path.Combine(x, "journal.json"), JsonSerializer.Serialize(l.ToList()));
            File.WriteAllText(Path.Combine(A, "reglages.json"), "{\"MiniCoin\":\"vieux\"}"); File.SetLastWriteTime(Path.Combine(A, "reglages.json"), DateTime.Now.AddDays(-3)); J(A, C("n", "1", "2", 1), C("seul", "7", "8", 2)); File.WriteAllText(Path.Combine(B, "reglages.json"), "{\"MiniCoin\":\"recent\"}"); J(B, C("n", "2", "3", 5));
            int n = Installation.Reprendre([A, B, Path.Combine(d, "absent")], V); T.Vrai(n > 0, "rien repris"); T.Vrai(File.ReadAllText(Path.Combine(V, "reglages.json")).Contains("recent"), "la plus récente"); T.Vrai(File.Exists(Path.Combine(V, "affiches", "x.jpg")), "sous-dossier"); T.Vrai(!File.Exists(Path.Combine(V, "journal.json")), "journal copié tel quel");
            var j = JsonSerializer.Deserialize<List<Change>>(File.ReadAllText(Path.Combine(V, "import-journal.json")))!; T.Egal(2, j.Count); var u = j.Single(c => c.Name == "n"); T.Egal("1", u.Old, "origine la plus ancienne"); T.Egal("3", u.New, "valeur actuelle");
            File.WriteAllText(Path.Combine(V, "reglages.json"), "{\"MiniCoin\":\"en place\"}"); Installation.Reprendre([A, B], V); T.Vrai(File.ReadAllText(Path.Combine(V, "reglages.json")).Contains("en place"), "réglages en place écrasés");
        } finally { Directory.Delete(d, true); }
    }
    [Test("Installation : pose, remplace, puis retire tout, dans un dossier d'essai", Reel = true)]
    public static string Tour()
    {
        var d = Neuf("pose"); var avant = Store.Dir; Installation.Labo = d; try
        {
            var src = Path.Combine(d, "source", "Survolt.exe"); Directory.CreateDirectory(Path.GetDirectoryName(src)!); File.Copy(Path.Combine(Environment.SystemDirectory, "where.exe"), src); var c = new Choix(Genre.Perso) { Donnees = Path.Combine(d, "donnees"), Ecran = Path.Combine(d, "DesktopDirectory") }; Directory.CreateDirectory(c.Ecran);
            var dits = new List<string>(); var exe = Installation.Poser(c, src, dits.Add); T.Vrai(File.Exists(exe) && Installation.Trouver() is { g: Genre.Perso }, "exe"); T.Vrai(File.Exists(Path.Combine(c.Ecran, "Survolt.lnk")) && File.Exists(Path.Combine(d, "Programs", "Survolt.lnk")), "raccourcis"); const string k = @"HKCU\Software\Survolt-essai\Software\Microsoft\Windows\CurrentVersion"; T.Vrai(Reg.Text(k + @"\Uninstall\Survolt", "UninstallString")!.Contains("--desinstaller"), "liste des applications"); T.Vrai(Reg.Text(k + @"\Run", "Survolt")!.EndsWith("--reduit"), "démarrage");
            T.Vrai(File.ReadAllText(Path.Combine(c.Donnees, "systemes.json")).Contains("ronde"), "ronde"); Installation.Poser(c with { Demarrage = false, Bureau = false }, src); T.Vrai(Reg.Text(k + @"\Run", "Survolt") == null && !File.Exists(Path.Combine(c.Ecran, "Survolt.lnk")), "second passage"); T.Vrai(Installation.Balayer(Path.GetDirectoryName(exe)!), "ancien");
            Installation.Retirer(Genre.Perso); T.Vrai(!Directory.Exists(Path.GetDirectoryName(exe)) && !File.Exists(Path.Combine(d, "Programs", "Survolt.lnk")) && Reg.Text(k + @"\Uninstall\Survolt", "DisplayName") == null, "retiré"); T.Vrai(File.Exists(Path.Combine(c.Donnees, "reglages.json")), "données gardées"); return string.Join(", ", dits);
        } finally { Installation.Labo = null; Store.Dir = avant; Reg.DeleteTree(@"HKCU\Software\Survolt-essai"); Directory.Delete(d, true); }
    }
}
