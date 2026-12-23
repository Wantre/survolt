using System.Runtime.InteropServices;

namespace Survolt.Core;

/// <summary>
/// Arbitre : vérifie que Mirage ne vole pas d'images au jeu. Si le jeu ralentit pendant que Mirage travaille, il coupe Mirage quelques secondes
/// pour voir. Si le jeu remonte aussitôt, c'était bien lui : on passe à la version légère, puis on renonce. Sinon, la scène était juste plus lourde.
/// </summary>
public sealed class Arbitre
{
    public enum Avis { Continuer, Couper, Alleger, Renoncer } double _avant, _pendant, _somme, _debut; int _n; bool _essai, _sur; public int Finesse { get; private set; } = 1; public bool EnEssai => _essai;
    public void Partir(double fpsAvant, double t) { if (!_essai) _avant = fpsAvant; _debut = t; _somme = _n = 0; }
    /// <summary>Mirage tourne : « fps » est ce que le jeu donne en ce moment.</summary>
    public Avis Pendant(double fps, double t)
    {
        if (_sur || t - _debut < 3 || fps < 1) return Avis.Continuer; _somme += fps; _n++; if (_n < 6) return Avis.Continuer; _pendant = _somme / _n; _somme = _n = 0; if (_pendant >= _avant * .9) { _sur = true; return Avis.Continuer; } _essai = true; _debut = t; return Avis.Couper;
    }
    /// <summary>Mirage est coupé le temps de comparer.</summary>
    public Avis Sans(double fps, double t)
    {
        if (!_essai || t - _debut < 2 || fps < 1) return Avis.Couper; _somme += fps; _n++; if (_n < 4) return Avis.Couper; double seul = _somme / _n; _essai = false; _avant = seul; if (seul < _pendant * 1.1) { _sur = true; return Avis.Continuer; } if (Finesse == 1) { Finesse = 2; return Avis.Alleger; } Perte = 1 - _pendant / seul; return Avis.Renoncer;
    }
    public double Perte { get; private set; }
}

/// <summary>Allume Mirage quand un jeu en a besoin, l'éteint dès qu'il ne sert plus. Un seul Mirage à la fois.</summary>
public sealed class PiloteMirage(Engine e) : IDisposable
{
    Mirage? _m; int _pid, _bloque, _jeu; double _attente; Arbitre _arbitre = new(); readonly object _l = new();
    public Mirage? Courant => _m is { Actif: true } m ? m : null; public string Etat { get; private set; } = "Prêt"; public MesureMirage Mesure => Courant?.Mesure ?? default;

    /// <summary>Compléter les images ne sert que si le jeu en donne moins que l'écran n'en montre. Sous vingt-quatre, elles sont trop éloignées pour deviner la suite.</summary>
    public static bool Utile(double fps, int hz) => fps >= 24 && fps < hz * .9;

    public void Battre(bool actif, AutoPlan plan, double t)
    {
        lock (_l)
        {
            int pid = plan.Game == null ? 0 : e.PidImage; if (pid == 0) _bloque = 0; if (!actif || pid == 0 || pid != _pid && _m != null) { Eteindre(); Etat = actif ? "Prêt" : "Coupé"; if (!actif || pid == 0) { _jeu = 0; return; } } if (pid != _jeu) { _jeu = pid; _arbitre = new(); }
            if (_m is { } m)
            {
                if (m.Actif)
                {
                    var x = m.Mesure; Etat = x.Montrees > 1 ? $"{x.Vraies:0} → {x.Montrees:0}" : "Démarre"; if (_arbitre.Pendant(x.Vraies, t) == Arbitre.Avis.Couper) { Eteindre(); Etat = "Compare"; } return;
                }
                bool taille = m.Erreur == "taille"; var err = m.Erreur; Eteindre(); if (!taille) { _bloque = pid; Etat = "Impossible ici"; e.Say($"Mirage ne peut pas suivre {plan.Game!.Nom}" + (err == null ? "" : $" : {err}"), ""); return; } _attente = t + 1;
            }
            if (_bloque == pid || t < _attente || plan.ForegroundPid != plan.GamePid || !e.GameFps.Valid) return;
            if (_arbitre.EnEssai) switch (_arbitre.Sans(e.GameFps.Average, t))
            {
                case Arbitre.Avis.Couper: return;
                case Arbitre.Avis.Alleger: e.Say("Mirage prenait trop à la carte graphique : version légère", ""); break;
                case Arbitre.Avis.Renoncer: _bloque = pid; Etat = "Trop lourd ici"; e.Say($"Mirage s'efface : il coûtait {_arbitre.Perte * 100:0} % des images de {plan.Game!.Nom}. Baisse un réglage graphique du jeu pour lui faire de la place.", ""); return;
            }
            if (!Utile(e.GameFps.Average, DisplayInfo.Hz)) { Etat = e.GameFps.Average < 24 ? "Trop peu d'images" : "Inutile ici"; return; }
            var h = Mirage.FenetreDe(new HashSet<int> { pid }); if (h == 0) h = Mirage.FenetreDe(ProcessTable.Family(e.Procs.Current, plan.GamePid)); if ((Mirage.Empechement(h) ?? (Hdr.Actif ? "Mirage ne sait pas encore gérer le HDR. Coupe-le dans Windows pour l'utiliser." : null)) is { } raison) { _bloque = pid; Etat = "Impossible ici"; e.Say("Mirage : " + char.ToLower(raison[0]) + raison[1..], ""); return; }
            bool premier = _arbitre.Finesse == 1 && _pid != pid; _pid = pid; _m = new(h, finesse: _arbitre.Finesse); _arbitre.Partir(e.GameFps.Average, t); if (premier) e.Say($"Mirage complète les {e.GameFps.Average:0} images de {plan.Game!.Nom} jusqu'à {DisplayInfo.Hz}", "");
        }
    }
    void Eteindre() { _m?.Dispose(); _m = null; _pid = 0; }
    public void Dispose() { lock (_l) Eteindre(); }
}

/// <summary>Un écran est-il en HDR ? Lu dans la configuration d'affichage de Windows.</summary>
public static unsafe class Hdr
{
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f, out uint c, out uint m); [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f, ref uint c, byte* p, ref uint m, byte* i, IntPtr t); [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(byte* h);
    public static bool Actif
    {
        get
        {
            try
            {
                if (GetDisplayConfigBufferSizes(2, out uint n, out uint k) != 0) return false; var c = new byte[n * 72]; var i = new byte[k * 64]; fixed (byte* p = c, q = i)
                {
                    if (QueryDisplayConfig(2, ref n, p, ref k, q, 0) != 0) return false; byte* b = stackalloc byte[36]; for (int x = 0; x < n; x++)
                    {
                        byte* cible = p + x * 72 + 20; void Tete(uint type, uint taille) { new Span<byte>(b, 36).Clear(); *(uint*)b = type; *(uint*)(b + 4) = taille; *(long*)(b + 8) = *(long*)cible; *(uint*)(b + 16) = *(uint*)(cible + 8); }
                        Tete(15, 36); if (DisplayConfigGetDeviceInfo(b) == 0) { if (*(uint*)(b + 32) == 2) return true; continue; } Tete(9, 32); if (DisplayConfigGetDeviceInfo(b) == 0 && (*(uint*)(b + 20) & 2) != 0) return true;
                    }
                }
            }
            catch (EntryPointNotFoundException) { } return false;
        }
    }
}
