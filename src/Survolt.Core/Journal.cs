using System.Globalization;
using Microsoft.Win32;

namespace Survolt.Core;

/// <summary>Une valeur de registre lue telle quelle, sous forme de texte.</summary>
public sealed record RegData(RegistryValueKind Kind, string Text)
{
    public static RegData Dword(uint v) => new(RegistryValueKind.DWord, v.ToString(CultureInfo.InvariantCulture));
    public static RegData Sz(string v) => new(RegistryValueKind.String, v);

    internal static RegData From(object v, RegistryValueKind k) => new(k, k switch
    {
        RegistryValueKind.DWord => unchecked((uint)(int)v).ToString(CultureInfo.InvariantCulture),
        RegistryValueKind.QWord => unchecked((ulong)(long)v).ToString(CultureInfo.InvariantCulture),
        RegistryValueKind.MultiString => string.Join("\n", (string[])v),
        RegistryValueKind.Binary or RegistryValueKind.None => Convert.ToHexString((byte[])v),
        _ => (string)v,
    });
    internal object ToObject() => Kind switch
    {
        RegistryValueKind.DWord => unchecked((int)uint.Parse(Text, CultureInfo.InvariantCulture)),
        RegistryValueKind.QWord => unchecked((long)ulong.Parse(Text, CultureInfo.InvariantCulture)),
        RegistryValueKind.MultiString => Text.Length == 0 ? Array.Empty<string>() : Text.Split('\n'),
        RegistryValueKind.Binary or RegistryValueKind.None => Convert.FromHexString(Text),
        _ => Text,
    };
}

/// <summary>Accès registre 64 bits, chemins du type HKCU\Software\…</summary>
public static class Reg
{
    static (RegistryKey root, string sub) Split(string path)
    {
        int i = path.IndexOf('\\'); var hive = path[..i]; var sub = path[(i + 1)..];
        var h = hive switch
        {
            "HKCU" => RegistryHive.CurrentUser,
            "HKLM" => RegistryHive.LocalMachine,
            "HKCR" => RegistryHive.ClassesRoot,
            _ => throw new ArgumentException("Ruche inconnue : " + hive),
        };
        return (RegistryKey.OpenBaseKey(h, RegistryView.Registry64), sub);
    }

    public static RegData? Read(string path, string name)
    {
        try
        {
            var (root, sub) = Split(path);
            using (root) using (var k = root.OpenSubKey(sub))
            {
                var v = k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                return v == null ? null : RegData.From(v, k!.GetValueKind(name));
            }
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return null; }
    }
    public static string? Text(string path, string name) => Read(path, name)?.Text;

    public static void Write(string path, string name, RegData? value)
    {
        var (root, sub) = Split(path);
        using (root)
        {
            if (value == null) { using var k = root.OpenSubKey(sub, true); k?.DeleteValue(name, false); }
            else { using var k = root.CreateSubKey(sub, true); k.SetValue(name, value.ToObject(), value.Kind); }
        }
    }

    public static string[] ValueNames(string path) { var (r, s) = Split(path); using (r) using (var k = Try(r, s)) return k?.GetValueNames() ?? []; }
    public static string[] SubKeys(string path) { var (r, s) = Split(path); using (r) using (var k = Try(r, s)) return k?.GetSubKeyNames() ?? []; }
    static RegistryKey? Try(RegistryKey r, string s) { try { return r.OpenSubKey(s); } catch { return null; } }
    public static void DeleteTree(string path) { var (r, s) = Split(path); using (r) r.DeleteSubKeyTree(s, false); }
}

/// <summary>Une modification faite par Survolt, avec de quoi revenir en arrière.</summary>
public sealed class Change
{
    public string Owner { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Target { get; set; } = "";
    public string Name { get; set; } = "";
    public string? OldKind { get; set; }
    public string? Old { get; set; }
    public string? New { get; set; }
    public DateTime When { get; set; }
}

public enum UndoResult { Restored, ChangedElsewhere, Failed }

/// <summary>
/// Registre de tout ce que Survolt a modifié. La valeur d'origine est écrite sur le disque
/// AVANT la modification : même un plantage au pire moment ne peut pas la perdre.
/// </summary>
public sealed class Journal
{
    readonly string _file;
    readonly object _l = new();
    readonly List<Change> _items;
    readonly Dictionary<string, (Func<Change, string?> read, Action<Change> restore)> _handlers = new();

    public Journal(string file = "journal.json")
    {
        _file = file; _items = Store.Load<List<Change>>(file); Reprendre("import-" + file);
        Register("reg",
            c => Reg.Read(c.Target, c.Name)?.Text,
            c => Reg.Write(c.Target, c.Name, c.Old == null ? null : new RegData(Enum.Parse<RegistryValueKind>(c.OldKind!), c.Old)));
    }

    /// <summary>
    /// Une autre copie de Survolt a modifié ce PC ? Son journal, déposé à côté du nôtre, est repris une fois :
    /// « Remettre le PC comme avant » rend alors tout, quelle que soit la copie qui l'a changé. L'origine déjà connue gagne.
    /// </summary>
    void Reprendre(string autre)
    {
        var f = Store.PathOf(autre); if (!File.Exists(f)) return; int n = 0; var l = Store.Load<List<Change>>(autre);
        if (l.Count == 0 && new FileInfo(f).Length > 4) return; // illisible : on le garde plutôt que de perdre des valeurs d'origine
        foreach (var c in l) if (!_items.Any(x => x.Kind == c.Kind && x.Target == c.Target && x.Name == c.Name)) { _items.Add(c); n++; }
        Store.Save(_file, _items); File.Delete(f); if (File.Exists(f + ".bak")) File.Delete(f + ".bak"); Log.Write($"Journal d'une autre copie repris : {n} valeurs ajoutées");
    }

    public void Register(string kind, Func<Change, string?> read, Action<Change> restore) => _handlers[kind] = (read, restore);

    public IReadOnlyList<Change> Items { get { lock (_l) return _items.ToList(); } }
    public bool Owns(string owner) { lock (_l) return _items.Any(c => c.Owner == owner); }

    public void WriteReg(string owner, string path, string name, RegData? value)
    {
        var old = Reg.Read(path, name);
        if (old == value) return;
        Record(new Change { Owner = owner, Kind = "reg", Target = path, Name = name, OldKind = old?.Kind.ToString(), Old = old?.Text, New = value?.Text });
        try { Reg.Write(path, name, value); }
        catch { Forget(owner, "reg", path, name, old?.Text); throw; }
    }

    public void Record(Change c)
    {
        lock (_l)
        {
            var prev = _items.FirstOrDefault(x => x.Kind == c.Kind && x.Target == c.Target && x.Name == c.Name);
            // Deuxième passage sur la même valeur : on garde l'origine, pas notre propre réglage
            if (prev != null)
            {
                prev.New = c.New; prev.Owner = c.Owner;
                // On est revenu tout seul à la valeur d'origine : plus rien à annuler
                if (string.Equals(prev.Old, prev.New, StringComparison.OrdinalIgnoreCase)) _items.Remove(prev);
            }
            else { c.When = DateTime.Now; _items.Add(c); }
            Store.Save(_file, _items);
        }
    }

    void Forget(string owner, string kind, string target, string name, string? old)
    {
        lock (_l)
        {
            _items.RemoveAll(x => x.Owner == owner && x.Kind == kind && x.Target == target && x.Name == name && x.Old == old);
            Store.Save(_file, _items);
        }
    }

    public UndoResult Undo(Change c)
    {
        try
        {
            var h = _handlers[c.Kind];
            bool ours = string.Equals(h.read(c), c.New, StringComparison.OrdinalIgnoreCase);
            // Modifiée depuis par quelqu'un d'autre : on respecte ce choix
            if (ours) h.restore(c);
            lock (_l) { _items.Remove(c); Store.Save(_file, _items); }
            return ours ? UndoResult.Restored : UndoResult.ChangedElsewhere;
        }
        catch (Exception e) { Log.Write($"Annulation de {c.Target}\\{c.Name} impossible : {e.Message}"); return UndoResult.Failed; }
    }

    public List<UndoResult> UndoOwner(string owner)
    {
        List<Change> l; lock (_l) l = _items.Where(c => c.Owner == owner).Reverse().ToList();
        return l.Select(Undo).ToList();
    }
}
