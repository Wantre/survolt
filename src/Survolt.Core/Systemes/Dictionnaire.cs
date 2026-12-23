using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>
/// Windows décrit chaque fichier par des propriétés : taille, date, place libre d'un disque. Leur dictionnaire vit dans une mémoire
/// partagée par tous les programmes. S'il est abîmé, l'explorateur ne sait plus afficher la place des disques ni trier les téléchargements,
/// et rien ne l'annonce. Normalement, seul un redémarrage le refait.
/// </summary>
public static class Dictionnaire
{
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct PK { public Guid g; public uint p; }
    [DllImport("propsys.dll", CharSet = CharSet.Unicode)] static extern int PSGetPropertyKeyFromName(string n, out PK k);
    public static readonly string[] Temoins =
    [
        "System.Size", "System.FreeSpace", "System.Capacity", "System.PercentFull", "System.DateModified", "System.DateCreated", "System.DateAccessed", "System.ItemNameDisplay", "System.ItemTypeText", "System.ItemDate", "System.ItemFolderPathDisplay",
        "System.FileExtension", "System.FileAttributes", "System.FileName", "System.FileOwner", "System.Kind", "System.KindText", "System.Title", "System.Author", "System.Keywords", "System.Comment", "System.Rating", "System.Volume.FileSystem", "System.Computer.DecoratedFreeSpace",
        "System.Music.Artist", "System.Music.AlbumTitle", "System.Media.Duration", "System.Image.Dimensions", "System.Image.HorizontalSize", "System.Photo.DateTaken", "System.Video.FrameHeight", "System.Link.TargetParsingPath", "System.ItemPathDisplay", "System.ParsingName",
    ];
    /// <summary>Mots perdus parmi les plus utiles. Zéro sur un Windows en bon état.</summary>
    public static int Perdus() { int n = 0; foreach (var t in Temoins) try { if (PSGetPropertyKeyFromName(t, out _) != 0) n++; } catch (DllNotFoundException) { return 0; } return n; }

    /// <summary>L'écriture ordinaire du dossier, celle que Windows donne à tout le monde.</summary>
    public static string Ordinaire => Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
    /// <summary>
    /// La mémoire partagée porte le nom du dossier où Windows range le dictionnaire, lettres majuscules et minuscules comprises.
    /// Écrit autrement, le même dossier donne un nom neuf : Windows ne retrouve pas l'exemplaire abîmé et en bâtit un propre, tout de suite.
    /// </summary>
    public static IEnumerable<string> Ecritures() { var o = Ordinaire; yield return o; for (int i = 0; i < o.Length && i < 9; i++) if (char.IsLetter(o[i])) yield return o[..i] + (char.IsUpper(o[i]) ? char.ToLowerInvariant(o[i]) : char.ToUpperInvariant(o[i])) + o[(i + 1)..]; }

    /// <summary>Le même contrôle depuis un programme neuf, avec l'écriture voulue. -1 si le contrôle n'a pas pu se faire.</summary>
    public static int PerdusAvec(string ecriture)
    {
        try
        {
            var i = new ProcessStartInfo(Environment.ProcessPath!, "--dictionnaire") { UseShellExecute = false, CreateNoWindow = true }; i.Environment["ProgramData"] = ecriture;
            using var p = Process.Start(i)!; if (!p.WaitForExit(20000)) { p.Kill(); return -1; } return p.ExitCode is >= 0 and <= 99 ? p.ExitCode : -1;
        }
        catch (Exception e) { Log.Write("Dictionnaire : " + e.Message); return -1; }
    }
    /// <summary>La première écriture qui donne un dictionnaire sain : l'ordinaire si elle convient, sinon un détour. Null si rien ne marche.</summary>
    public static string? Sain() { foreach (var e in Ecritures()) if (PerdusAvec(e) == 0) return e; return null; }

    /// <summary>Variables de cette session seulement : Windows les oublie au redémarrage, en même temps que l'exemplaire abîmé.</summary>
    internal static string Session = @"HKCU\Volatile Environment"; internal static bool Presente => Reg.ValueNames(Session).Length > 0;
    /// <summary>
    /// Donne l'écriture saine à tout ce que Windows lance lui-même. Un dossier ouvert depuis un navigateur passe par un explorateur que Windows démarre à part :
    /// sans cela il tombe sur l'exemplaire abîmé, la fenêtre ne s'ouvre pas et le programme reste bloqué. Vrai si quelque chose a changé.
    /// </summary>
    public static bool Repandre(string? ecriture)
    {
        var v = ecriture == null || ecriture == Ordinaire ? null : ecriture; if (Reg.Text(Session, "ProgramData") == v) return false;
        // Une clé créée par nous survivrait au redémarrage : sans celle de Windows, on s'abstient
        if (v != null && !Presente) return false; try { Reg.Write(Session, "ProgramData", v == null ? null : RegData.Sz(v)); Log.Write(v == null ? "Dictionnaire : retour à l'écriture ordinaire" : "Dictionnaire : écriture saine donnée à Windows"); return true; } catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException) { Log.Write("Dictionnaire : " + e.Message); return false; }
    }
    /// <summary>Contrôle l'exemplaire que Windows donne à tout le monde et le contourne s'il est abîmé, sans rien fermer. Vrai si une réparation vient d'avoir lieu.</summary>
    public static bool Soigner()
    {
        if (Environment.GetEnvironmentVariable("ProgramData") == Ordinaire && Perdus() == 0) { Repandre(null); return false; }
        RecreerDossier(); return Sain() is { } s && Repandre(s) && s != Ordinaire;
    }

    /// <summary>
    /// Mots perdus pour l'explorateur ouvert en ce moment, qui n'a pas forcément le même dictionnaire que nous.
    /// S'il refuse d'être lu, c'est qu'un Survolt en administrateur l'a déjà refait à neuf : on ne crie pas au loup.
    /// </summary>
    public static int PerdusBureau()
    {
        int ici = Perdus(); var lui = Fenetres.Variable(Mue.PidBureau, "ProgramData"); var moi = Environment.GetEnvironmentVariable("ProgramData"); if (lui == null) return 0; if (lui == moi) return ici; int n = PerdusAvec(lui); return n < 0 ? ici : n;
    }

    /// <summary>Le dossier de ce cache a parfois été effacé par un nettoyage trop large. Sans lui, Windows ne peut plus garder de dictionnaire sain.</summary>
    public static string Dossier => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Microsoft", "Windows", "Caches");
    public static bool DossierAbsent => !Directory.Exists(Dossier);
    public static bool RecreerDossier() { if (!DossierAbsent) return true; try { Directory.CreateDirectory(Dossier); Log.Write("Dossier recréé : " + Dossier); return true; } catch (Exception e) when (e is UnauthorizedAccessException or IOException) { return false; } }
}
