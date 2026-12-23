// Petit jeu de démonstration : une cour, des piliers, trois personnages qui marchent, une arme et un compteur fixes à l'écran.
// Il se dessine à n'importe quel instant et sous n'importe quel angle : c'est ce qui permet de comparer Mirage à la vérité, image par image.

cbuffer Vue : register(b0)
{
    float2 Taille; float Temps; float Lacet;
    float Tangage; float3 Oeil;
    float Focale;       // en largeurs d'écran
    float Finesse;      // points calculés par côté de pixel
    float Arme;         // 1 : arme et compteurs affichés
    float Libre;
};
float4 Plein(uint i : SV_VertexID) : SV_Position { return float4(i == 2 ? 3 : -1, i == 1 ? 3 : -1, 0, 1); }

float Has(float2 p) { uint2 q = asuint((int2)p); uint n = q.x * 374761393u + q.y * 668265263u; n = (n ^ (n >> 13)) * 1274126177u; return ((n ^ (n >> 16)) & 0xffff) / 65535.0; }
float Bruit(float2 p) { float2 i = floor(p), f = p - i; f = f * f * (3 - 2 * f); return lerp(lerp(Has(i), Has(i + float2(1, 0)), f.x), lerp(Has(i + float2(0, 1)), Has(i + 1), f.x), f.y); }
float Grain(float2 p) { return .5 * Bruit(p) + .3 * Bruit(p * 2.7 + 9) + .2 * Bruit(p * 6.1 + 31); }

struct Touche { float d; float3 n; int quoi; float f; };   // quoi : 0 rien, 1 sol, 2 et plus boîtes, 100 et plus membres
static const int NB = 9;
static const float3 BA[NB] = { float3(-14, 0, 17), float3(-15, 0, -14), float3(14, 0, -14), float3(-14, 0, -14), float3(-6.4, 0, 8), float3(4.6, 0, 6), float3(-.4, 0, 12), float3(1.6, 0, 9), float3(-4, 0, 4.6) };
static const float3 BB[NB] = { float3(14, 6, 18), float3(-14, 5, 18), float3(15, 5, 18), float3(14, 5, -13), float3(-5.4, 4, 9), float3(5.6, 4, 7), float3(.6, 4, 13), float3(3.2, 1.1, 10.4), float3(-2.9, .9, 5.6) };
static const float4 BC[NB] = { float4(.62, .36, .27, .8), float4(.45, .50, .56, .7), float4(.56, .50, .38, .7), float4(.50, .42, .48, .7), float4(.70, .66, .58, 1.2), float4(.70, .66, .58, 1.2), float4(.70, .66, .58, 1.2), float4(.30, .52, .34, 1.1), float4(.62, .45, .22, 1.5) };

void Boite(float3 o, float3 v, int k, inout Touche t)
{
    float3 i = 1 / v, x = (BA[k] - o) * i, y = (BB[k] - o) * i, m = min(x, y), M = max(x, y); float e = max(m.x, max(m.y, m.z)), s = min(M.x, min(M.y, M.z));
    if (e <= s && e >= .02 && e < t.d) { t.d = e; t.quoi = 2 + k; t.f = 0; t.n = m.x == e ? float3(-sign(v.x), 0, 0) : m.y == e ? float3(0, -sign(v.y), 0) : float3(0, 0, -sign(v.z)); }
}
void Capsule(float3 o, float3 v, float3 a, float3 b, float r, int quoi, inout Touche t)
{
    float3 ba = b - a, oa = o - a; float bb = dot(ba, ba), bv = dot(ba, v), bo = dot(ba, oa), vo = dot(v, oa), oo = dot(oa, oa), A = bb - bv * bv, B = bb * vo - bo * bv, C = bb * oo - bo * bo - r * r * bb, h = B * B - A * C, d = 1e9;
    if (h >= 0)
    {
        d = (-B - sqrt(h)) / A; float y = bo + d * bv; if (!(y > 0 && y < bb)) { float3 oc = y <= 0 ? oa : o - b; B = dot(v, oc); C = dot(oc, oc) - r * r; h = B * B - C; d = h > 0 ? -B - sqrt(h) : 1e9; }
        if (d >= .02 && d < t.d) { float3 k = o + v * d - a; float f = saturate(dot(k, ba) / bb); t.d = d; t.n = (k - ba * f) / r; t.quoi = quoi; t.f = f; }
    }
}
// Un membre d'un personnage qui marche : le bassin, la tête, puis deux jambes et deux bras en deux morceaux
void Membre(int k, float3 p, float2 cap, float pas, out float3 a, out float3 b, out float r)
{
    float3 f = float3(cap.x, 0, cap.y), l = float3(-cap.y, 0, cap.x); float i = (k & 1) ? 1 : -1, q = sin(pas) * i; p.y += abs(cos(pas)) * .05;
    if (k == 0) { a = p + float3(0, 1.0, 0); b = p + float3(0, 1.42, 0); r = .23; } else if (k == 1) { a = p + float3(0, 1.74, 0); b = p + float3(0, 1.80, 0); r = .15; }
    else if (k < 6) { float3 h = p + l * .11 * i + float3(0, .95, 0), g = h + f * q * .26 - float3(0, .44, 0), e = g - f * (q > 0 ? 0 : -q * .30) - float3(0, .42, 0) + f * q * .1; if (k < 4) { a = h; b = g; r = .10; } else { a = g; b = e; r = .085; } }
    else { float3 e = p + l * .30 * i + float3(0, 1.45, 0), c = e - f * q * .22 - float3(0, .30, 0), m = c - f * (q * .16 - .14) - float3(0, .22, 0); if (k < 8) { a = e; b = c; r = .075; } else { a = c; b = m; r = .06; } }
}
float3 Monde(float3 o, float3 v)
{
    float3 soleil = normalize(float3(.5, .75, -.35)); Touche t; t.d = 90; t.n = 0; t.quoi = 0; t.f = 0; if (v.y < 0 && -o.y / v.y < t.d) { t.d = -o.y / v.y; t.n = float3(0, 1, 0); t.quoi = 1; }
    [loop] for (int k = 0; k < NB; k++) Boite(o, v, k, t);
    float s = Temps, w = s * 1.6; float3 P[3] = { float3(-5 + 3.2 * s, 0, 7.4), float3(4.1 - 2.1 * s, 0, 6.4), float3(1.2 * sin(w), 0, 10.6) }; float C[3] = { 1, -1, cos(w) > 0 ? 1 : -1 }, Q[3] = { s * 8.4, s * 6.6 + 1, s * 7 + 2 };
    [loop] for (int n = 0; n < 3; n++) { float3 c = P[n] + float3(0, 1, 0) - o; float q = dot(c, v); if (q > 0 && dot(c, c) - q * q < 1.45) [loop] for (int m = 0; m < 10; m++) { float3 a, b; float r; Membre(m, P[n], float2(C[n], 0), Q[n], a, b, r); Capsule(o, v, a, b, r, 100 + n * 10 + m, t); } }
    if (t.quoi == 0) { float h = saturate(v.y * 1.6); float2 q = v.xz / max(.08, v.y + .12); float n = smoothstep(.45, .85, Grain(q * 1.3 + 40)); return lerp(lerp(float3(.72, .80, .88), float3(.24, .44, .74), h), 1, n * .75); }
    float3 p = o + v * t.d, teinte; float2 uv;
    if (t.quoi == 1) { float2 j = abs(frac(p.xz * .5) - .5); teinte = float3(.46, .44, .41) * (.5 + .75 * Grain(p.xz * 3)) * lerp(.55, 1, smoothstep(.5, .47, max(j.x, j.y))) * (.8 + .4 * Has(floor(p.xz * .5) + 3)); }
    else if (t.quoi < 100) { float4 b = BC[t.quoi - 2]; uv = abs(t.n.x) > .5 ? p.zy : abs(t.n.y) > .5 ? p.xz : p.xy; float2 q = uv * b.w; q.x += .5 * floor(q.y * 2); float2 j = abs(frac(q * float2(1, 2)) - .5); teinte = b.rgb * (.55 + .6 * Grain(uv * 5)) * lerp(.45, 1, smoothstep(.5, .45, max(j.x, j.y))) * (.8 + .4 * Has(floor(q * float2(1, 2)) + 17)); }
    else { static const float3 HAUT[3] = { float3(.80, .16, .14), float3(.12, .42, .85), float3(.92, .80, .18) }, BAS[3] = { float3(.16, .18, .30), float3(.22, .20, .18), float3(.30, .16, .14) }; int n = (t.quoi - 100) / 10, m = (t.quoi - 100) % 10; teinte = m == 1 || m > 7 ? float3(.95, .72, .55) : m == 0 || m > 5 ? HAUT[n] : BAS[n]; float g = n * 3 + m * 2; teinte *= .6 + .7 * Grain(float2(atan2(t.n.z, t.n.x) * 1.6 + g, t.f * 4 + g * 3) * 2.2); }
    float3 x = p + t.n * .01; Touche z; z.d = 40; z.n = 0; z.quoi = 0; z.f = 0; [loop] for (int u = 4; u < NB; u++) Boite(x, soleil, u, z);
    float l = saturate(dot(t.n, soleil)) * (z.quoi ? .12 : 1); return lerp(teinte * (.42 + .30 * (t.n.y * .5 + .5) + 1.05 * l * float3(1, .93, .80)), float3(.70, .78, .86), saturate((t.d - 12) / 90));
}
float Segments(float2 p, int n) { static const uint S[10] = { 0x77, 0x24, 0x5D, 0x6D, 0x2E, 0x6B, 0x7B, 0x25, 0x7F, 0x6F }; uint m = S[n]; float r = 0; float2 q = p; if (q.x < 0 || q.x > 1 || q.y < 0 || q.y > 2) return 0;
    #define SEG(b, x0, y0, x1, y1) if (m & (1u << b)) r = max(r, step(x0, q.x) * step(q.x, x1) * step(y0, q.y) * step(q.y, y1));
    SEG(0, .1, 0, .9, .22) SEG(1, 0, .1, .22, .95) SEG(2, .78, .1, 1, .95) SEG(3, .1, .89, .9, 1.11) SEG(4, 0, 1.05, .22, 1.9) SEG(5, .78, 1.05, 1, 1.9) SEG(6, .1, 1.78, .9, 2) return r; }
float4 Ecran(float2 p, float3 fond)
{
    float2 u = p / Taille.y, c = u - Taille / Taille.y * .5; float3 r = fond; float larg = Taille.x / Taille.y;
    // Arme : un bloc sombre, un canon et une main, posés en bas à droite
    float2 a = u - float2(larg * .64, 1.0); float2 w = float2(a.x * .86 + a.y * .5, a.y * .86 - a.x * .5); float2 g = u * 34;
    if (w.x > -.01 && w.x < .17 && w.y > -.27 && w.y < .3) r = float3(.17, .19, .22) * (.65 + .7 * Grain(g)) + (abs(w.x - .03) < .006 ? .25 : 0); if (w.x > .045 && w.x < .095 && w.y > -.40 && w.y < -.26) r = float3(.10, .11, .12) * (.8 + .5 * Grain(g * 1.4)); if (length((w - float2(.16, -.02)) * float2(1, .62)) < .075) r = float3(.80, .58, .44) * (.75 + .4 * Grain(g * .7));
    // Compteurs et viseur
    float2 h = (u - float2(.05, .90)) / .024; int n = (int)(100 - fmod(Temps * 7, 60)); r = lerp(r, float3(1, .95, .7), max(Segments(h, n / 10 % 10), Segments(h - float2(1.4, 0), n % 10))); if (u.x > .05 && u.x < .34 && u.y > .955 && u.y < .972) r = u.x < .05 + .29 * n / 100 ? float3(.95, .28, .22) : float3(.12, .12, .14);
    float2 d = abs(c); if (d.x < .0016 && d.y > .006 && d.y < .02 || d.y < .0016 && d.x > .006 && d.x < .02) r = float3(.3, 1, .45); if (length(u - float2(larg - .12, .12)) < .085) { float2 q = (u - float2(larg - .12, .12)) * 40; r = lerp(float3(.08, .12, .16), float3(.25, .5, .45), step(.55, Grain(q))); } return float4(r, 1);
}
float4 Jeu(float4 pos : SV_Position) : SV_Target
{
    float cl = cos(Lacet), sl = sin(Lacet), ct = cos(Tangage), st = sin(Tangage); float3 s = 0; int n = (int)Finesse;
    [loop] for (int j = 0; j < n; j++) [loop] for (int i = 0; i < n; i++)
    {
        float2 p = floor(pos.xy) + (float2(i, j) + .5) / n, q = (p - Taille * .5) / (Taille.x * Focale); float3 v = normalize(float3(q.x, -q.y, 1)); v = float3(v.x, v.y * ct + v.z * st, v.z * ct - v.y * st); v = float3(v.x * cl + v.z * sl, v.y, v.z * cl - v.x * sl);
        float3 c = saturate(Monde(Oeil, v)); if (Arme > .5) c = Ecran(p, c).rgb; s += c * c;
    }
    return float4(sqrt(s / (n * n)), 1);
}
