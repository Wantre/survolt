namespace Survolt.Core;

/// <summary>
/// Tempo : l'horloge de Mirage. Windows livre les images d'un jeu aux tours d'écran, et un jeu qui peine les livre à intervalles très inégaux. Tempo retrouve
/// l'instant que chacune montre vraiment. Dans un jeu limité par le processeur, ce n'est pas l'heure où elle arrive : c'est celle où la précédente était prête.
/// </summary>
public sealed class Tempo
{
    readonly List<double> _l = []; readonly double[] _note = [.5, .5, .5]; readonly double[] _vx = new double[3], _vy = new double[3]; double _px, _py; int _preuves;
    /// <summary>Durée moyenne d'une image du jeu, en dix-millionièmes de seconde.</summary>
    public double Pas { get; private set; } = 166_667;
    /// <summary>Instant du jeu que montre la dernière image.</summary>
    public double Heure { get; private set; } public bool Pret => _l.Count >= 5;
    /// <summary>Combien d'images d'avance le jeu garde en réserve : 0, 1 ou 2.</summary>
    public int Reserve { get; private set; } = 1;

    /// <summary>Une vraie image est arrivée. « nombre » : combien le jeu en a fait depuis la dernière reçue, celle-ci comprise.</summary>
    public void Recevoir(double quand, int nombre = 1)
    {
        nombre = Math.Max(1, nombre); if (_l.Count > 0) { double e = quand - _l[^1]; if (e <= 0 || e > 4_000_000) Oublier(); else for (int i = 1; i < nombre; i++) _l.Add(quand - e * (nombre - i) / nombre); } _l.Add(quand); while (_l.Count > 24) _l.RemoveAt(0); int n = _l.Count; if (n < 2) { Heure = quand - Reserve * Pas; return; }
        int k = Math.Min(12, n - 1); Pas = Math.Clamp((_l[^1] - _l[^(k + 1)]) / k, 20_000, 2_000_000); double brut = n > Reserve ? _l[^(1 + Reserve)] : quand - Reserve * Pas, attendu = Heure + Pas * nombre, d = brut - attendu;
        // Les tours d'écran arrondissent l'heure d'arrivée : un petit écart ne veut rien dire, un grand est un vrai changement d'allure
        double flou = 28_000; Heure = n < 4 ? brut : Math.Max(Heure + Pas * .25 * nombre, attendu + Math.Sign(d) * Math.Max(0, Math.Abs(d) - flou) + Math.Clamp(d, -flou, flou) * .15);
    }
    /// <summary>
    /// Ce que la tête a tourné entre les deux dernières images. Le bon calage est celui pour lequel l'image a suivi la main, ou, sans souris, celui pour lequel la
    /// tête tourne à une allure régulière. « main » : rotation demandée par la souris entre deux instants, comptés dans ce calage-ci.
    /// Renvoie de combien toutes les heures doivent être décalées : zéro, sauf si le calage vient de changer.
    /// </summary>
    public double Juger(double x, double y, Func<double, double, (double x, double y)>? main = null)
    {
        double f = x * x + y * y; int n = _l.Count; if (n > 5)
        {
            bool vu = false; for (int m = 0; m < 3; m++)
            {
                double b = _l[^(1 + m)], a = _l[^(2 + m)], dt = Math.Max(.05, (b - a) / Pas), vx = x / dt, vy = y / dt, e = -1; if (main != null) { double s = (m - Reserve) * Pas; var (hx, hy) = main(a + s, b + s); double h = hx * hx + hy * hy; if (f + h > 60) e = ((hx - x) * (hx - x) + (hy - y) * (hy - y)) / (f + h); }
                else if (f > 20 && _px * _px + _py * _py > 20) e = ((vx - _vx[m]) * (vx - _vx[m]) + (vy - _vy[m]) * (vy - _vy[m])) / (vx * vx + vy * vy + _vx[m] * _vx[m] + _vy[m] * _vy[m]); if (e >= 0) { _note[m] += (Math.Min(e, 1) - _note[m]) * .05; vu = true; } _vx[m] = vx; _vy[m] = vy;
            }
            if (vu) _preuves++;
        }
        _px = x; _py = y; int mieux = Reserve; for (int m = 0; m < 3; m++) if (_note[m] < _note[mieux]) mieux = m; if (mieux == Reserve || _preuves < 24 || _note[mieux] > _note[Reserve] * .7 || _note[Reserve] - _note[mieux] < .008) return 0; double saut = (Reserve - mieux) * Pas; Reserve = mieux; _preuves = 0; Heure += saut; return saut;
    }
    public void Oublier() { _l.Clear(); Heure = 0; _px = _py = 0; }
}
