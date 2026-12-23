namespace Survolt.Core;

/// <summary>
/// Tempo : l'horloge de Mirage. Windows ne livre les images d'un jeu qu'aux tours d'écran, donc un peu trop tôt ou un peu trop tard.
/// Tempo fait passer une droite au milieu des dernières arrivées : il en sort la vraie cadence du jeu et l'heure exacte de chaque image.
/// </summary>
public sealed class Tempo
{
    readonly List<(double n, double t)> _l = []; double _rang; int _ecarts;
    /// <summary>Durée d'une image du jeu, en dix-millionièmes de seconde.</summary>
    public double Pas { get; private set; } = 166_667;
    /// <summary>Heure redressée de la dernière image.</summary>
    public double Heure { get; private set; } public bool Pret => _l.Count >= 3;

    /// <summary>Une vraie image est arrivée. « nombre » : combien le jeu en a fait depuis la dernière reçue, celle-ci comprise.</summary>
    public void Recevoir(double quand, int nombre = 1)
    {
        if (_l.Count > 0) { double e = quand - _l[^1].t; if (e < 0 || e > 3_500_000) _l.Clear(); else if (Pret && nombre == 1 && e > Pas * 1.75) nombre = (int)Math.Round(e / Pas); } _rang += Math.Max(1, nombre); _l.Add((_rang, quand)); Garder(20); if (_l.Count < 2) { Heure = quand; return; }
        double prevu = Pret ? Heure + Pas * Math.Max(1, nombre) : quand; Droite(); if (Pret && Math.Abs(quand - prevu) > Pas * .45) _ecarts++; else _ecarts = Math.Max(0, _ecarts - 1);
        // La cadence a changé pour de bon : on oublie l'ancienne
        if (_ecarts >= 3) { Garder(4); Droite(); _ecarts = 0; }
    }
    void Garder(int n) { while (_l.Count > n) _l.RemoveAt(0); }
    void Droite() { double mn = _l.Average(x => x.n), mt = _l.Average(x => x.t), a = 0, b = 0; foreach (var (n, t) in _l) { a += (n - mn) * (t - mt); b += (n - mn) * (n - mn); } if (b > 0 && a > 0) Pas = Math.Clamp(a / b, 20_000, 1_000_000); Heure = mt + (_rang - mn) * Pas; }
    public void Oublier() { _l.Clear(); _ecarts = 0; Heure = 0; }
}
