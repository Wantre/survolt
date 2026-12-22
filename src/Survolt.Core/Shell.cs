using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Survolt.Core;

/// <summary>Lancement discret d'outils Windows.</summary>
public static class Shell
{
    public static (int code, string output) Run(string exe, string args, int timeoutMs = 30000, Encoding? enc = null)
    {
        try
        {
            var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            if (enc != null) psi.StandardOutputEncoding = enc;
            using var p = Process.Start(psi)!;
            var o = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs)) { try { p.Kill(true); } catch { } return (-1, "délai dépassé"); }
            return (p.ExitCode, o.Result + e.Result);
        }
        catch (Exception e) { Log.Write($"{exe} {args} : {e.Message}"); return (-1, e.Message); }
    }

    /// <summary>Petite requête PowerShell renvoyée en JSON. Réservé aux diagnostics rares.</summary>
    public static JsonElement[] Ps(string script, int timeoutMs = 25000)
    {
        var full = "$ErrorActionPreference='SilentlyContinue';[Console]::OutputEncoding=[Text.Encoding]::UTF8;ConvertTo-Json -Compress -Depth 4 -InputObject @(" + script + ")";
        var b64 = Convert.ToBase64String(Encoding.Unicode.GetBytes(full));
        var (_, o) = Run("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + b64, timeoutMs, Encoding.UTF8);
        // ConvertTo-Json -Compress tient sur une ligne ; ce qui suit peut être un message d'erreur de PowerShell
        var ligne = o.Split('\n').Select(l => l.Trim('\uFEFF', '\r', ' ')).FirstOrDefault(l => l.StartsWith('[')); if (ligne == null) return [];
        try { using var d = JsonDocument.Parse(ligne); return d.RootElement.EnumerateArray().Select(e => e.Clone()).ToArray(); }
        catch (Exception e) { Log.Write("PowerShell : " + e.Message); return []; }
    }

    public static string Str(this JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : v.ValueKind == JsonValueKind.Null ? "" : v.ToString() : "";

    public static void Open(string target, string args = "")
    {
        try { Process.Start(new ProcessStartInfo(target, args) { UseShellExecute = true }); }
        catch (Exception e) { Log.Write($"Ouverture de {target} : {e.Message}"); }
    }

    /// <summary>
    /// Ouvre un programme avec les droits normaux même si Survolt est administrateur :
    /// un jeu ou un lien n'a pas à hériter de nos droits.
    /// </summary>
    public static void OpenAsUser(string target)
    {
        if (!Native.IsAdmin) { Open(target); return; }
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{target}\"") { UseShellExecute = false }); }
        catch (Exception e) { Log.Write($"Ouverture de {target} : {e.Message}"); }
    }
}
