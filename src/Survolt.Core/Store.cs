using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survolt.Core;

/// <summary>Dossier de données : à côté de l'exe pour la version portable, dans le profil quand Survolt est installé.</summary>
public static class Store
{
    static readonly JsonSerializerOptions Opt = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
    static readonly ConcurrentDictionary<string, object> Locks = new();
    static string? _dir;

    public static string Dir
    {
        get
        {
            if (_dir != null) return _dir;
            var exe = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
            var local = Path.Combine(exe, "Survolt-donnees");
            try
            {
                if (File.Exists(Path.Combine(exe, Installation.FicheNom))) throw new IOException("version installée");
                Directory.CreateDirectory(local);
                var probe = Path.Combine(local, ".ecriture");
                File.WriteAllText(probe, ""); File.Delete(probe);
                _dir = local;
            }
            catch
            {
                _dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Survolt");
                Directory.CreateDirectory(_dir);
            }
            return _dir;
        }
        set { Directory.CreateDirectory(value); _dir = value; }
    }

    public static string PathOf(string name) => Path.Combine(Dir, name);

    public static T Load<T>(string name) where T : new()
    {
        lock (Locks.GetOrAdd(name, _ => new()))
        {
            foreach (var p in new[] { PathOf(name), PathOf(name) + ".bak" })
            {
                try { if (File.Exists(p) && JsonSerializer.Deserialize<T>(File.ReadAllText(p), Opt) is { } v) return v; }
                catch (Exception e) { Log.Write($"Lecture de {p} impossible : {e.Message}"); }
            }
            return new T();
        }
    }

    /// <summary>Écriture atomique : l'ancien fichier reste en .bak si on coupe au mauvais moment.</summary>
    public static void Save<T>(string name, T value)
    {
        lock (Locks.GetOrAdd(name, _ => new()))
        {
            var p = PathOf(name); var tmp = p + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(value, Opt));
            if (File.Exists(p)) File.Replace(tmp, p, p + ".bak", true); else File.Move(tmp, p);
        }
    }
}

public static class Log
{
    static readonly object L = new();
    public static void Write(string s)
    {
        try
        {
            lock (L)
            {
                var p = Store.PathOf("survolt.log");
                if (File.Exists(p) && new FileInfo(p).Length > 1_000_000) File.Move(p, p + ".1", true);
                File.AppendAllText(p, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {s}{Environment.NewLine}");
            }
        }
        catch { /* le journal ne doit jamais faire tomber l'appli */ }
    }
}

public static class Fmt
{
    static readonly System.Globalization.CultureInfo Fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
    public static string Bytes(double b)
    {
        string[] u = ["o", "Ko", "Mo", "Go", "To"]; int i = 0;
        while (Math.Abs(b) >= 1024 && i < u.Length - 1) { b /= 1024; i++; }
        return b.ToString(i == 0 || b >= 100 ? "0" : "0.#", Fr) + " " + u[i];
    }
    public static string N(double v, string f = "0.#") => v.ToString(f, Fr);
    public static string Duration(TimeSpan t) =>
        t.TotalMinutes < 1 ? $"{(int)t.TotalSeconds} s" :
        t.TotalHours < 1 ? $"{(int)t.TotalMinutes} min" :
        t.TotalDays < 1 ? $"{(int)t.TotalHours} h {t.Minutes:00}" : $"{(int)t.TotalDays} j {t.Hours} h";
    public static string Plural(int n, string one, string many) => n + " " + (n < 2 ? one : many);
}
