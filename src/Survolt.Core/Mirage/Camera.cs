using System.Numerics; using V = System.Numerics.Vector<float>;

namespace Survolt.Core;

/// <summary>
/// Rotation exacte d'un regard à un autre. Une approximation suffisait à cent images par seconde ; à trente, la tête tourne de dix degrés entre deux
/// images et l'erreur atteignait quinze points au bord de l'écran.
/// </summary>
public readonly record struct Pivot(double A, double B, double C, double D, double E, double F, double G, double H, double I)
{
    public static readonly Pivot Neutre = new(1, 0, 0, 0, 1, 0, 0, 0, 1); public Pivot Inverse => new(A, D, G, B, E, H, C, F, I);
    public static Pivot operator *(Pivot p, Pivot q) => new(p.A * q.A + p.B * q.D + p.C * q.G, p.A * q.B + p.B * q.E + p.C * q.H, p.A * q.C + p.B * q.F + p.C * q.I, p.D * q.A + p.E * q.D + p.F * q.G, p.D * q.B + p.E * q.E + p.F * q.H, p.D * q.C + p.E * q.F + p.F * q.I, p.G * q.A + p.H * q.D + p.I * q.G, p.G * q.B + p.H * q.E + p.I * q.H, p.G * q.C + p.H * q.F + p.I * q.I);
    /// <summary>Où va ce point, compté depuis le centre de l'image, pour cette distance focale.</summary>
    public (double x, double y) Vers(double x, double y, double foyer) { double z = Math.Max(G * x + H * y + I * foyer, foyer * .15), k = foyer / z; return (k * (A * x + B * y + C * foyer), k * (D * x + E * y + F * foyer)); }
    /// <summary>Petite rotation autour de l'axe donné, en radians.</summary>
    public static Pivot Autour(double x, double y, double z)
    {
        double a = Math.Sqrt(x * x + y * y + z * z); if (a < 1e-12) return Neutre; double s = Math.Sin(a) / a, k = (1 - Math.Cos(a)) / (a * a); return new(1 - k * (y * y + z * z), k * x * y - s * z, k * x * z + s * y, k * x * y + s * z, 1 - k * (x * x + z * z), k * y * z - s * x, k * x * z - s * y, k * y * z + s * x, 1 - k * (x * x + y * y));
    }
    public (double x, double y, double z) Axe { get { double x = (H - F) * .5, y = (C - G) * .5, z = (D - B) * .5, s = Math.Sqrt(x * x + y * y + z * z); if (s < 1e-9) return (x, y, z); double k = Math.Atan2(s, (A + E + I - 1) * .5) / s; return (x * k, y * k, z * k); } }

    /// <summary>D'un joueur debout qui regarde à la hauteur « h0 » au même joueur tourné de « lacet » vers la droite et regardant à la hauteur « h1 ».</summary>
    public static Pivot Debout(double h0, double lacet, double h1)
    {
        double c = Math.Cos(lacet), s = Math.Sin(lacet), c0 = Math.Cos(h0), s0 = Math.Sin(h0), c1 = Math.Cos(h1), s1 = Math.Sin(h1);
        return new Pivot(1, 0, 0, 0, c1, s1, 0, -s1, c1) * new Pivot(c, 0, -s, 0, 1, 0, s, 0, c) * new Pivot(1, 0, 0, 0, c0, -s0, 0, s0, c0);
    }
    /// <summary>L'inverse : de combien la tête a tourné, et à quelle hauteur elle regarde, si l'on sait d'où elle est partie.</summary>
    public (double lacet, double hauteur) Lire(double h0) { double c = Math.Cos(h0), s = Math.Sin(h0); return (Math.Atan2(-(B * s + C * c), A), Math.Atan2(H * -c + I * s, E * c - F * s)); }
    /// <summary>Quand la tête tourne, l'image penche d'autant plus que l'on regarde haut ou bas : la hauteur du regard se lit donc dans la rotation elle-même.</summary>
    public (double h0, double h1) Hauteurs { get { double s = C < 0 ? 1 : -1; return (Math.Atan2(-B * s, -C * s), Math.Atan2(D * s, G * s)); } }
}

/// <summary>Retrouve la rotation de la tête entre deux images, malgré les passants, la marche et l'arme.</summary>
public static class Camera
{
    /// <summary>X, Y : endroit dans la nouvelle image ; U, V : le même endroit dans l'ancienne. Tout est compté depuis le centre.</summary>
    public readonly record struct Point(double X, double Y, double U, double V, double Poids);
    /// <summary>Distance focale, en points, d'un objectif de champ donné en degrés.</summary>
    public static double DeChamp(double degres, int largeur) => largeur * .5 / Math.Tan(degres * Math.PI / 360);

    /// <summary>
    /// La rotation qui explique le plus de points à la fois. Les personnages et l'arme ne sont pas d'accord avec le décor : à chaque tour, ceux qui
    /// s'écartent comptent un peu moins. « Part » dit combien de points suivent vraiment la tête.
    /// </summary>
    public static (Pivot m, double part) Trouver(ReadOnlySpan<Point> l, double foyer, Pivot depart)
    {
        double total = 0; foreach (var p in l) total += p.Poids; if (l.Length < 12 || total < 3) return (depart, 0);
        // Trois points de départ : la prévision, l'immobilité et le mouvement du centre de l'image, là où une rotation déplace tout de la même façon. Le plus suivi l'emporte
        var us = new List<double>(l.Length); var vs = new List<double>(l.Length); foreach (var p in l) if (p.Poids > 0 && Math.Abs(p.X) < foyer * .4 && Math.Abs(p.Y) < foyer * .25) { var (u, v) = depart.Vers(p.X, p.Y, foyer); us.Add(p.U - u); vs.Add(p.V - v); } us.Sort(); vs.Sort(); var milieu = us.Count < 6 ? depart : Pivot.Autour(-vs[vs.Count / 2] / foyer, us[us.Count / 2] / foyer, 0) * depart; var mieux = depart; double note = -1;
        // Un point sur trois suffit pour les départager ; tous servent ensuite à être exact
        var peu = new Point[(l.Length + 2) / 3]; for (int i = 0; i < peu.Length; i++) peu[i] = l[i * 3]; foreach (var c in new[] { depart, Pivot.Neutre, milieu }) { var (m, suivi, _) = Ajuster(peu, foyer, c, 6); if (suivi > note * 1.03) { note = suivi; mieux = m; } } var fin = Ajuster(l, foyer, mieux, 4); return (fin.m, fin.suivi / total);
    }
    /// <summary>Quelques tours de moindres carrés. « Reste » : ce qui n'est pas expliqué, pour comparer deux distances focales. « Jeu » : écart, en points, à partir duquel un endroit est tenu pour mal expliqué.</summary>
    public static (Pivot m, double suivi, double reste) Ajuster(ReadOnlySpan<Point> l, double foyer, Pivot m, int tours, double jeu = 2)
    {
        Span<double> a = stackalloc double[20]; double suivi = 0, reste = 0, zoom = 0, total = 0; foreach (var p in l) total += p.Poids; for (int tour = 0; tour < tours; tour++)
        {
            a.Clear(); suivi = reste = 0; int r = tours - tour; double tol = (r > 4 ? 2.5 : r > 2 ? 1.1 : .6) * jeu; foreach (var p in l)
            {
                var (u, v) = m.Vers(p.X, p.Y, foyer); double x = u / foyer, y = v / foyer; u *= 1 + zoom; v *= 1 + zoom; double du = p.U - u, dv = p.V - v, e = du * du + dv * dv, w = e / (tol * tol); if (w < 1) suivi += p.Poids; reste += p.Poids * e / (e + jeu * jeu); w = p.Poids / ((1 + w) * (1 + w));
                Ligne(a, w, 1 + x * x, x * y, u * 1e-3, -v * 1e-3, du); Ligne(a, w, x * y, 1 + y * y, v * 1e-3, u * 1e-3, dv);
            }
            // La marche agrandit l'image : on la laisse s'expliquer à part, pour qu'elle ne fausse pas la rotation
            a[0] += 1e-6; a[6] += 1e-6; a[12] += total * .002; a[18] += total * .002; if (!Resoudre(a, out var s0, out var s1, out var s2, out var s3)) break; m = Pivot.Autour(-s1 / foyer, s0 / foyer, s3 * 1e-3) * m; zoom += s2 * 1e-3;
        }
        return (m, suivi, reste);
    }
    /// <summary>
    /// Sépare la rotation de la marche. Quand on avance, chaque chose glisse le long d'une ligne qui part de l'endroit vers lequel on marche, d'autant plus vite
    /// qu'elle est proche. Seul l'écart à cette ligne accuse la rotation. « Marche » : direction du pas, reprise d'une image à l'autre. Un pas de côté ressemble à
    /// une petite rotation : la rotation attendue dit de quel côté chercher, avec le poids « foi », puis l'image a le dernier mot, sauf quand
    /// la main est immobile : là, on sait que la tête l'est aussi. « Hauteur » : inclinaison du
    /// regard, car on marche presque toujours à plat.
    /// </summary>
    public static (Pivot m, double part, double cout, double elan) Separer(ReadOnlySpan<Point> l, double foyer, Pivot depart, Pivot attendu, double foi, double hauteur, ref (double x, double y, double z) marche)
    {
        int n = l.Length / V.Count * V.Count; if (n < 24) return (depart, 0, 1, 0); double total = 0; var q = new float[5][]; for (int k = 0; k < 5; k++) q[k] = new float[n]; for (int i = 0; i < n; i++) { total += l[i].Poids; q[0][i] = (float)(l[i].X / foyer); q[1][i] = (float)(l[i].Y / foyer); q[2][i] = (float)l[i].U; q[3][i] = (float)l[i].V; q[4][i] = (float)l[i].Poids; } if (total < 3) return (depart, 0, 1, 0);
        var (rx, ry, _) = attendu.Axe; double flou = (foi > .1 ? 1.2 : 3) + (foi > .1 ? .10 : .3) * Math.Sqrt(rx * rx + ry * ry) * foyer; double fin = .006 + (foi > .1 ? .25 * Math.Exp(-(rx * rx + ry * ry) * 2e4) : 0); (double x, double y, double z) haut = (0, -Math.Cos(hauteur), Math.Sin(hauteur));
        // Plusieurs départs : le pas d'avant, puis huit directions autour de soi, à plat. Les trois meilleurs vont au bout
        var pistes = new List<Piste>(20); foreach (var d in Pivot_(depart, attendu, foyer)) for (int a = -1; a < 8; a++) { if (a < 0 && marche == default) continue; double b = a * Math.PI / 4; var p = new Piste { M = d, T = a < 0 ? marche : Unite((Math.Sin(b), Math.Cos(b) * Math.Sin(hauteur), Math.Cos(b) * Math.Cos(hauteur))) }; Avancer(ref p, 24, .06, 1); Avancer(ref p, 10, .03, 1); Avancer(ref p, 5, .01, 1); Avancer(ref p, 2, 0, 1, false); pistes.Add(p); }
        pistes.Sort((x, y) => x.Cout.CompareTo(y.Cout)); Piste mieux = default; mieux.Cout = 1e18; for (int k = 0; k < Math.Min(3, pistes.Count); k++) { var p = pistes[k]; Avancer(ref p, 4, .005, 1); Avancer(ref p, 2.5, 0, .3); for (int i = 0; i < 4; i++) Avancer(ref p, 1.7, 0, fin); Avancer(ref p, 2, 0, fin, false); if (p.Cout < mieux.Cout) mieux = p; }
        marche = mieux.T; double elan = 0; { var m = mieux.M.Inverse; var t = mieux.T; foreach (var p in l) { var (x, y) = m.Vers(p.U, p.V, foyer); double gx = foyer * t.x - p.X * t.z, gy = foyer * t.y - p.Y * t.z, g = Math.Sqrt(gx * gx + gy * gy) + 1e-9, dx = x - p.X, dy = y - p.Y, e = (dy * gx - dx * gy) / g; if (e * e < 2.2 && (dx * gx + dy * gy) / g > 1.2) elan += p.Poids; } }
        return (mieux.M, mieux.Suivi / total, mieux.Cout / total, elan / total);

        // Un pas vers la meilleure explication : rotation et direction corrigées ensemble. « bouger » à faux : on ne fait que noter
        void Avancer(ref Piste p, double tol, double large, double tenue, bool bouger = true)
        {
            var inv = p.M.Inverse; var (zx, zy, _) = (inv * attendu).Axe; double pa = zy * foyer, pb = -zx * foyer, pd = (pa * pa + pb * pb) / (flou * flou), poids = foi * total * tenue; var t = p.T; double pente = t.x * haut.x + t.y * haut.y + t.z * haut.z, pp = pente * pente / .08;
            var u = Unite(Math.Abs(t.y) < .8 ? (-t.z, 0, t.x) : (0, t.z, -t.y)); var v = (x: t.y * u.z - t.z * u.y, y: t.z * u.x - t.x * u.z, z: t.x * u.y - t.y * u.x); V un = V.One, fo = new((float)foyer), fi = new((float)(1 / foyer)), tx = new((float)t.x), ty = new((float)t.y), tz = new((float)t.z), jeu = new((float)large), quatre = new(4), seuil = new(2.2f), tol2 = new((float)(tol * tol));
            V i0 = new((float)inv.A), i1 = new((float)inv.B), i2 = new((float)inv.C), i3 = new((float)inv.D), i4 = new((float)inv.E), i5 = new((float)inv.F), i6 = new((float)inv.G), i7 = new((float)inv.H), i8 = new((float)inv.I); Span<V> s = stackalloc V[20]; s.Clear(); V cout = V.Zero, suivi = V.Zero; Span<V> h = stackalloc V[5];
            for (int i = 0; i < n; i += V.Count)
            {
                V x = new(q[0], i), y = new(q[1], i), a = new V(q[2], i) * fi, b = new V(q[3], i) * fi, w = new(q[4], i), z = V.One / Vector.Max(i6 * a + i7 * b + i8, new V(.15f)), du = ((i0 * a + i1 * b + i2) * z - x) * fo, dv = ((i3 * a + i4 * b + i5) * z - y) * fo, gx = tx - x * tz, gy = ty - y * tz, g = Vector.SquareRoot(gx * gx + gy * gy + new V(1e-8f)); gx /= g; gy /= g; V e = dv * gx - du * gy, le = du * gx + dv * gy, l2 = le * le;
                // Une chose ne peut pas glisser à l'envers de la marche : dans ce cas, tout l'écart compte
                var envers = Vector.LessThan(le, V.Zero); V e2 = e * e + Vector.ConditionalSelect(envers, l2, V.Zero), j = jeu * l2, k = un + e2 / (tol2 + j); suivi += Vector.ConditionalSelect(Vector.LessThan(e2, seuil), w, V.Zero); cout += w * e2 / (e2 + quatre + j); if (!bouger) continue; w /= k * k; V a0 = un + x * x, a1 = x * y, b1 = un + y * y;
                V Tourne((double x, double y, double z) d) => (gx * (new V((float)d.y) - y * new V((float)d.z)) - gy * (new V((float)d.x) - x * new V((float)d.z))) / g; V su = Tourne(u), sv = Tourne(v); h[0] = a1 * gx - a0 * gy; h[1] = b1 * gx - a1 * gy; h[2] = y * gy + x * gx; h[3] = le * su; h[4] = le * sv; Ajouter(s, h, w, e); w = Vector.ConditionalSelect(envers, w, V.Zero); h[0] = a0 * gx + a1 * gy; h[1] = a1 * gx + b1 * gy; h[2] = x * gy - y * gx; h[3] = -e * su; h[4] = -e * sv; Ajouter(s, h, w, le);
            }
            p.Suivi = Vector.Sum(suivi); p.Cout = Vector.Sum(cout) + poids * pd / (pd + 2) + total * .04 * pp / (pp + 1); if (!bouger) return; Span<double> A = stackalloc double[30]; int o = 0; for (int r = 0; r < 5; r++) for (int c = r; c < 5; c++) { double z = Vector.Sum(s[o++]); A[r * 6 + c] = z; A[c * 6 + r] = z; } for (int r = 0; r < 5; r++) A[r * 6 + 5] = Vector.Sum(s[o++]);
            double pw = poids / (flou * flou) / ((1 + pd * .5) * (1 + pd * .5)), pu = u.x * haut.x + u.y * haut.y + u.z * haut.z, pv = v.x * haut.x + v.y * haut.y + v.z * haut.z, ph = total * .5 / ((1 + pp) * (1 + pp)) * tol; A[0] += pw + 1e-3; A[7] += pw + 1e-3; A[5] += pw * pa; A[11] += pw * pb; A[14] += 1e-2; A[21] += ph * pu * pu + total * .02 + A[21] * .02; A[22] += ph * pu * pv; A[27] += ph * pu * pv; A[28] += ph * pv * pv + total * .02 + A[28] * .02; A[23] -= ph * pu * pente; A[29] -= ph * pv * pente; if (!Resoudre(A)) return;
            double da = A[23], db = A[29], dn = Math.Sqrt(da * da + db * db), f = dn > .4 ? .4 / dn : 1; p.M = p.M * Pivot.Autour(-A[11] / foyer, A[5] / foyer, A[17] / foyer); p.T = Unite((t.x + (u.x * da + v.x * db) * f, t.y + (u.y * da + v.y * db) * f, t.z + (u.z * da + v.z * db) * f));
        }
    }
    /// <summary>
    /// De quelle couleur un voile a teint l'image entière entre les deux : dégâts, éclair, fondu, œil qui s'habitue au noir. « avant » et « apres » : la couleur des
    /// mêmes endroits dans les deux images. Rend le gain et le décalage qui font passer de l'une à l'autre, ou (1, 0) si rien n'explique mieux que « rien n'a changé ».
    /// </summary>
    public static (double gain, double decalage) Teinter(ReadOnlySpan<double> avant, ReadOnlySpan<double> apres, ReadOnlySpan<double> poids)
    {
        double g = 1, o = 0, total = 0, rien = 0, mieux = 0; for (int i = 0; i < poids.Length; i++) { total += poids[i]; rien += poids[i] * Math.Min(Math.Abs(apres[i] - avant[i]), .2); } if (total < 3 || rien < .008 * total) return (1, 0);
        for (int tour = 0; tour < 8; tour++)
        {
            double tol = tour == 0 ? 10 : tour < 3 ? .08 : .03, s = 0, x = 0, y = 0, xx = 0, xy = 0; for (int i = 0; i < poids.Length; i++) { double e = (apres[i] - g * avant[i] - o) / tol, w = poids[i] / ((1 + e * e) * (1 + e * e)); s += w; x += w * avant[i]; y += w * apres[i]; xx += w * avant[i] * avant[i]; xy += w * avant[i] * apres[i]; }
            // Sans contraste pour en juger, un simple décalage l'emporte sur un gain
            double vx = xx - x * x / s + total * .0004, vxy = xy - x * y / s + total * .0004; g = Math.Clamp(vxy / vx, .1, 4); o = (y - g * x) / s;
        }
        for (int i = 0; i < poids.Length; i++) mieux += poids[i] * Math.Min(Math.Abs(apres[i] - g * avant[i] - o), .2); return mieux < rien * .6 ? (g, o) : (1, 0);
    }
    struct Piste { public Pivot M; public (double x, double y, double z) T; public double Cout, Suivi; }
    static Pivot[] Pivot_(Pivot a, Pivot b, double foyer) { var (x, y, z) = (a * b.Inverse).Axe; return Math.Sqrt(x * x + y * y + z * z) * foyer < 4 ? [a] : [a, b]; }
    static void Ajouter(Span<V> s, Span<V> h, V w, V e) { int o = 0; for (int r = 0; r < 5; r++) { V wr = w * h[r]; for (int c = r; c < 5; c++) s[o++] += wr * h[c]; } for (int r = 0; r < 5; r++) s[o++] += w * h[r] * e; }
    static bool Resoudre(Span<double> a) { for (int i = 0; i < 5; i++) { int p = i; for (int r = i + 1; r < 5; r++) if (Math.Abs(a[r * 6 + i]) > Math.Abs(a[p * 6 + i])) p = r; if (Math.Abs(a[p * 6 + i]) < 1e-9) return false; if (p != i) for (int c = 0; c < 6; c++) (a[i * 6 + c], a[p * 6 + c]) = (a[p * 6 + c], a[i * 6 + c]); for (int r = 0; r < 5; r++) if (r != i) { double k = a[r * 6 + i] / a[i * 6 + i]; if (k != 0) for (int c = i; c < 6; c++) a[r * 6 + c] -= k * a[i * 6 + c]; } } for (int i = 0; i < 5; i++) a[i * 6 + 5] /= a[i * 6 + i]; return true; }
    static (double x, double y, double z) Unite((double x, double y, double z) v) { double n = Math.Sqrt(v.x * v.x + v.y * v.y + v.z * v.z); return n < 1e-9 ? (0, 0, 1) : (v.x / n, v.y / n, v.z / n); }
    static void Ligne(Span<double> a, double w, double p, double q, double r, double s, double b)
    {
        double wp = w * p, wq = w * q, wr = w * r, ws = w * s; a[0] += wp * p; a[1] += wp * q; a[2] += wp * r; a[3] += wp * s; a[4] += wp * b; a[6] += wq * q; a[7] += wq * r; a[8] += wq * s; a[9] += wq * b; a[12] += wr * r; a[13] += wr * s; a[14] += wr * b; a[18] += ws * s; a[19] += ws * b;
    }
    static bool Resoudre(Span<double> a, out double x0, out double x1, out double x2, out double x3)
    {
        a[5] = a[1]; a[10] = a[2]; a[11] = a[7]; a[15] = a[3]; a[16] = a[8]; a[17] = a[13]; x0 = x1 = x2 = x3 = 0; for (int i = 0; i < 4; i++) { int p = i; for (int r = i + 1; r < 4; r++) if (Math.Abs(a[r * 5 + i]) > Math.Abs(a[p * 5 + i])) p = r; if (Math.Abs(a[p * 5 + i]) < 1e-12) return false; if (p != i) for (int k = 0; k < 5; k++) (a[i * 5 + k], a[p * 5 + k]) = (a[p * 5 + k], a[i * 5 + k]); for (int r = 0; r < 4; r++) if (r != i) { double f = a[r * 5 + i] / a[i * 5 + i]; for (int k = i; k < 5; k++) a[r * 5 + k] -= f * a[i * 5 + k]; } }
        x0 = a[4] / a[0]; x1 = a[9] / a[6]; x2 = a[14] / a[12]; x3 = a[19] / a[18]; return double.IsFinite(x0 + x1 + x2 + x3);
    }
}

/// <summary>
/// L'objectif du jeu : grand angle ou zoom ? Quand la tête tourne, les bords de l'image s'étirent d'autant plus que le champ est large. Chaque virage donne une note
/// à vingt objectifs possibles, et les notes s'ajoutent : un seul virage peut tromper, surtout en marchant, pas cinquante. Mais viser ou courir change le champ en
/// pleine partie : une seconde mémoire, très courte, veille à côté et l'emporte quand les derniers virages disent tous franchement autre chose.
/// </summary>
public sealed class Objectif(int largeur)
{
    const int N = 20; const double Premier = .2, Rapport = 1.12; readonly double[] _notes = new double[N], _court = new double[N], _u = new double[1024], _v = new double[1024]; readonly Camera.Point[] _p = new Camera.Point[256]; double _vues, _breves, _avant = 1, _penche; int _tour, _doute;
    static double De(double k) => Premier * Math.Pow(Rapport, k); double Rang(double foyer) => Math.Clamp(Math.Log(foyer / largeur / Premier) / Math.Log(Rapport), 0, N - 1.001);
    /// <summary>Rend l'objectif le plus vraisemblable après cette image, ou celui que l'on avait si rien ne prouve mieux.</summary>
    public double Voir(ReadOnlySpan<Camera.Point> l, double foyer)
    {
        // Le haut de l'image seulement : le sol est tout près, et la marche l'étire lui aussi. Au centre, un virage déplace tout de la même façon quel que soit l'objectif :
        // c'est de là que l'on part
        int n = 0, m = 0, saut = Math.Max(1, l.Length / 240); double total = 0; for (int i = 0; i < l.Length; i++) { var p = l[i]; if (m < _u.Length && Math.Abs(p.X) < largeur * .28 && Math.Abs(p.Y) < largeur * .16 && p.Poids > .1) { _u[m] = p.U - p.X; _v[m++] = p.V - p.Y; } if (i % saut == 0 && p.Y < 0 && n < _p.Length) { _p[n++] = p; total += p.Poids; } }
        if (m < 12 || total < 8) return foyer; Array.Sort(_u, 0, m); Array.Sort(_v, 0, m); double du = _u[m / 2], dv = _v[m / 2], force = Math.Sqrt(du * du + dv * dv) / largeur; if (force is < .01 or > .14) return foyer;
        // Un petit virage n'étire presque rien : il compte peu
        double w = Math.Clamp(force / .04, .1, 1); w *= w; double Note(double f, double jeu) => Camera.Ajuster(_p.AsSpan(0, n), f, Pivot.Autour(-dv / f, du / f, 0), 5, jeu).reste / total;
        if (_doute > 0 || _vues < 6 || ++_tour % 5 == 0)
        {
            if (_doute > 0) _doute--; double long_ = 1 - .02 * w, court = 1 - .25 * w; _vues = _vues * long_ + w; _breves = _breves * court + w; int mieux = 0, vif = 0; for (int k = 0; k < N; k++) { double x = Note(De(k) * largeur, Math.Clamp(force * largeur * .12, 2, 14)) * w; _notes[k] = _notes[k] * long_ + x; _court[k] = _court[k] * court + x; if (_notes[k] < _notes[mieux]) mieux = k; if (_court[k] < _court[vif]) vif = k; }
            if (Math.Abs(vif - mieux) > 1 && _breves > 2.6 && _court[vif] < .7 * _court[mieux]) { _court.CopyTo(_notes, 0); _vues = _breves; mieux = vif; }
            // Loin du compte, on saute d'un coup, mais seulement si l'autre objectif explique franchement mieux ce que l'on a vu
            double r = Rang(foyer); int a = (int)r; if (Math.Abs(mieux - r) > 1) { if (_vues > 1.2 && _notes[mieux] < .8 * (_notes[a] + (_notes[a + 1] - _notes[a]) * (r - a))) { _doute = 0; _penche = 0; return De(mieux) * largeur; } return foyer; }
        }
        // Tout près, on glisse, si plusieurs images que la rotation explique presque à elle seule penchent du même côté. Une image claire qui ne l'est soudain plus : le joueur
        // vient peut-être de viser, on y regarde de près pendant quelques images
        double juste = Note(foyer, 2); if (juste > .6 && _avant < .4) _doute = 10; _avant = juste; if (juste > .5) return foyer; double moins = Note(foyer / 1.05, 2), plus = Note(foyer * 1.05, 2);
        _penche = _penche * .9 + (moins < juste * .96 && moins < plus ? -w : plus < juste * .96 ? w : 0); return Math.Abs(_penche) < 2.5 ? foyer : foyer * (1 + .012 * Math.Sign(_penche));
    }
}
