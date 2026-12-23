// Mirage 3 : tisse les images qui manquent entre deux vraies.
//
// La version d'avant devinait la suite du mouvement. À trente images par seconde, quand la tête tourne vite, deviner veut dire inventer un bord que le
// jeu n'a pas encore dessiné et des endroits qu'il n'a jamais montrés : d'où des reflets, des nuages et des bords déchirés. Celle-ci a toujours une vraie
// image avant et une vraie image après. Presque tout ce qu'elle montre existe dans l'une des deux.
//
// Tout se passe dans « l'espace commun » : le regard de la dernière image. L'ancienne y est ramenée par la rotation exacte de la tête, si bien qu'il ne
// reste à chercher que de petits mouvements : ceux des gens, et ceux que donne la marche. Compiler avec design\mirage.bat.

cbuffer Reglages : register(b0)
{
    float2 Taille;      // image entière, en points
    float2 Niveau;      // image à ce niveau
    float  Echelle;     // points de l'image entière par point de ce niveau
    float  Lien;        // force avec laquelle un carré suit ses voisins, ou écart entre voisins
    float  Premier;     // 1 au niveau le plus grossier ; pour ce qui est posé sur l'écran : vitesse à laquelle une preuve rapide compte
    float  Temps;       // instant montré : 0 à l'ancienne image, 1 à la nouvelle
    float4 M0, M1, M2;  // rotation du regard de la nouvelle image vers celui de l'ancienne ; M0.w : distance focale en points ; M1.w : sens de la recherche
    float4 P0, P1, P2;  // la même, telle qu'on la prévoyait avant de chercher
    float4 D0, D1, D2;  // rotation du regard montré vers celui de la nouvelle image ; D0.w : 1 si une image encore plus récente existe ; D1.w : bords qui manquent
    float4 N0, N1, N2;  // rotation de la nouvelle image vers la plus récente
};
SamplerState Doux : register(s0);
#define FOYER M0.w
#define SENS M1.w       // 0 : un carré de la nouvelle image cherche d'où il vient ; 1 : un carré de l'ancienne cherche où il va
// Un voile rouge, un éclair, l'œil qui s'habitue au noir : toute l'image change de couleur entre les deux. Ce qui rend l'ancienne pareille à la nouvelle :
#define GAIN float3(P0.w, P1.w, P2.w)
#define DECALAGE float3(N0.w, N1.w, N2.w)
#define VOILE any(GAIN != 1 || DECALAGE != 0)
#define GAINL M2.w      // la même chose pour la seule clarté
#define DECALL D2.w
#define PAS 4           // un vecteur tous les 4 points du niveau, sur une fenêtre de 8

float3 Teindre(float3 a) { return a * GAIN + DECALAGE; }
float3 Deteindre(float3 b) { return (b - DECALAGE) / max(GAIN, .25); }
float2 Tourner(float2 x, float3 a, float3 b, float3 c) { float3 v = float3(x - Taille * .5, FOYER), d = float3(dot(a, v), dot(b, v), dot(c, v)); return Taille * .5 + d.xy * (FOYER / max(d.z, FOYER * .15)); }
float2 Retourner(float2 x, float3 a, float3 b, float3 c) { float3 v = float3(x - Taille * .5, FOYER), d = v.x * a + v.y * b + v.z * c; return Taille * .5 + d.xy * (FOYER / max(d.z, FOYER * .15)); }
float2 VersAncienne(float2 x) { return Tourner(x, M0.xyz, M1.xyz, M2.xyz); }
float2 DeAncienne(float2 x) { return Retourner(x, M0.xyz, M1.xyz, M2.xyz); }
bool Dedans(float2 x) { return all(x >= 0) && all(x <= Taille); }

// ---------------- pyramide de luminosité
Texture2D<float4> Image : register(t0);
Texture2D<float>  Fine  : register(t0);
RWTexture2D<float> Sortie : register(u0);
RWTexture2D<unorm float4> Petite : register(u0);
[numthreads(8, 8, 1)] void Lumiere(uint3 i : SV_DispatchThreadID) { float3 c = Image.SampleLevel(Doux, (i.xy + .5) / Niveau, 0).rgb; Sortie[i.xy] = dot(c, float3(.299, .587, .114)); }
[numthreads(8, 8, 1)] void Moitie(uint3 i : SV_DispatchThreadID)  { Sortie[i.xy] = Fine.SampleLevel(Doux, (i.xy + .5) / Niveau, 0); }
[numthreads(8, 8, 1)] void Reduire(uint3 i : SV_DispatchThreadID) { Petite[i.xy] = Image.SampleLevel(Doux, (i.xy * 2 + 1.0) / Taille, 0); }

// Le relief : chaque point comparé à ce qui l'entoure, et ramené à la même force partout. Une cave et un ciel ont alors autant de détail l'un que
// l'autre, et une lampe, un éclair ou un voile rouge ne trompent plus la recherche. En dessous d'un pas et demi de couleur, ce n'est que du bruit.
static const float2 AUTOUR[12] = { float2(2.5, 1), float2(-1, 2.5), float2(-2.5, -1), float2(1, -2.5), float2(6, -2.5), float2(2.5, 6), float2(-6, 2.5), float2(-2.5, -6), float2(5, 4), float2(-4, 5), float2(-5, -4), float2(4, -5) };
[numthreads(8, 8, 1)] void Relief(uint3 i : SV_DispatchThreadID)
{
    float c = Fine.Load(int3(i.xy, 0)), v[12], m = c, e = 0; int k; [unroll] for (k = 0; k < 12; k++) { v[k] = Fine.SampleLevel(Doux, (i.xy + .5 + AUTOUR[k]) / Niveau, 0); m += v[k]; } m /= 13; [unroll] for (k = 0; k < 12; k++) e += abs(v[k] - m);
    Sortie[i.xy] = clamp((c - m) / (e / 12 + .006), -2.5, 2.5);
}

// ---------------- recherche du mouvement, du plus grossier au plus fin, une fois la rotation de la tête retirée
Texture2D<float>  Avant    : register(t0);  // relief de l'ancienne image
Texture2D<float>  Apres    : register(t1);  // relief de la nouvelle
Texture2D<float4> Grossier : register(t2);  // champ du niveau d'avant : xy mouvement en points de l'image entière, z erreur, w erreur sans bouger
Texture2D<float4> Passe    : register(t3);  // champ de la paire précédente
RWTexture2D<float4> Champ  : register(u0);

static float3 RA, RB, RC; static float2 JX, JY; // rotation utilisée, et façon dont elle étire l'image autour de ce carré
void Placer(float2 c, float4 a, float4 b, float4 d) { RA = a.xyz; RB = b.xyz; RC = d.xyz; float2 x = c * Echelle, o = Tourner(x, RA, RB, RC); JX = (Tourner(x + float2(8, 0), RA, RB, RC) - o) / 8; JY = (Tourner(x + float2(0, 8), RA, RB, RC) - o) / 8; }
/// Où tombe, dans l'ancienne image, l'endroit x de l'espace commun, en points de ce niveau
float2 Source(float2 x) { return Tourner(x * Echelle, RA, RB, RC) / Echelle; }
float Ecart(float2 c, float2 v)
{
    float s = 0; float2 a0 = Source(c - v * (1 - SENS)), b0 = c + v * SENS; [unroll] for (int y = 0; y < 4; y++) [unroll] for (int x = 0; x < 4; x++)
    {
        float2 o = float2(x, y) * 2 - 3, b = b0 + o, a = a0 + JX * o.x + JY * o.y, bord = step(0, a) * step(a, Niveau) * step(0, b) * step(b, Niveau);
        // Un point venu de hors de l'écran ne prouve rien : il compte comme une erreur moyenne
        s += bord.x * bord.y > 0 ? abs(Avant.SampleLevel(Doux, a / Niveau, 0) - Apres.SampleLevel(Doux, b / Niveau, 0)) : .5;
    }
    return s / 16;
}
/// Le mouvement d'une chose posée sur l'écran : dans l'espace commun, elle tourne à l'envers de la tête
float2 Pose(float2 c) { return SENS < .5 ? c - Retourner(c * Echelle, RA, RB, RC) / Echelle : Source(c) - c; }
void Essayer(float2 c, float2 v, float2 prevu, inout float2 mieux, inout float cout) { float e = Ecart(c, v) + Lien * length(v - prevu); if (e < cout) { cout = e; mieux = v; } }

[numthreads(8, 8, 1)] void Chercher(uint3 i : SV_DispatchThreadID)
{
    float2 c = i.xy * PAS + PAS * .5, uv = c / Niveau, m = 0, prevu = 0; int k; Placer(c, P0, P1, P2); float2 pose = Pose(c); float cout = Ecart(c, 0);
    if (Premier > .5)
    {
        // Du centre vers les bords : à égalité, le plus proche du décor gagne
        Essayer(c, Passe.SampleLevel(Doux, uv, 0).xy / Echelle, prevu, m, cout);
        [loop] for (int y = -9; y <= 9; y++) [loop] for (int x = -9; x <= 9; x++) Essayer(c, float2(x, y) * 1.5, prevu, m, cout);
        // La rotation prévue peut être fausse, si la tête vient de partir : on cherche aussi autour de « rien n'a bougé »
        [branch] if (dot(pose, pose) > 9) [loop] for (int y2 = -5; y2 <= 5; y2++) [loop] for (int x2 = -5; x2 <= 5; x2++) Essayer(c, pose + float2(x2, y2) * 1.5, prevu, m, cout);
    }
    else
    {
        float2 g; Grossier.GetDimensions(g.x, g.y); prevu = Grossier.SampleLevel(Doux, uv, 0).xy / Echelle; cout += Lien * length(prevu); Essayer(c, prevu, prevu, m, cout); Essayer(c, pose, prevu, m, cout);
        float2 v[9]; float ecart = 0; [unroll] for (k = 0; k < 9; k++) { v[k] = Grossier.SampleLevel(Doux, uv + float2(k % 3 - 1, k / 3 - 1) / g, 0).xy / Echelle; ecart = max(ecart, length(v[k] - prevu)); }
        // Là où tout le monde est d'accord et où l'image confirme, il n'y a rien de plus à chercher : c'est le cas de presque tout le décor
        [branch] if (ecart > .4 || cout > .2) { [unroll] for (k = 0; k < 9; k++) if (k != 4) Essayer(c, v[k], prevu, m, cout); Essayer(c, Passe.SampleLevel(Doux, uv, 0).xy / Echelle, prevu, m, cout); }
    }
    [loop] for (float pas = cout > .2 ? 1.5 : .75; pas > .3; pas *= .5) { float2 o = m; [unroll] for (k = 0; k < 9; k++) if (k != 4) Essayer(c, o + float2(k % 3 - 1, k / 3 - 1) * pas, prevu, m, cout); }
    Champ[i.xy] = float4(m * Echelle, Ecart(c, m), Ecart(c, 0));
}

// Accord avec les voisins : un carré isolé qui part ailleurs s'est trompé
[numthreads(8, 8, 1)] void Accorder(uint3 i : SV_DispatchThreadID)
{
    int2 t; Grossier.GetDimensions(t.x, t.y); float2 c = i.xy * PAS + PAS * .5, m = 0, v[9]; float mieux = 1e9; int k; Placer(c, P0, P1, P2);
    [unroll] for (k = 0; k < 9; k++) v[k] = Grossier.Load(int3(clamp((int2)i.xy + int2(k % 3 - 1, k / 3 - 1), 0, t - 1), 0)).xy;
    float large = 0; [unroll] for (k = 0; k < 9; k++) large = max(large, length(v[k] - v[4])); m = v[4];
    [branch] if (large > .5) [unroll] for (k = 0; k < 9; k++) { float d = 0; [unroll] for (int j = 0; j < 9; j++) d += length(v[k] - v[j]); float e = Ecart(c, v[k] / Echelle) + d * .0034; if (e < mieux) { mieux = e; m = v[k]; } }
    [branch] if (Premier > .5) { Champ[i.xy] = float4(m, 0, 0); return; }
    // Dernier demi-point : la précision qui évite les tremblements
    float2 q = m / Echelle; float cq = Ecart(c, q), dx1 = Ecart(c, q + float2(.25, 0)), dx0 = Ecart(c, q - float2(.25, 0)), dy1 = Ecart(c, q + float2(0, .25)), dy0 = Ecart(c, q - float2(0, .25)); float2 h = float2(dx0 + dx1, dy0 + dy1) - 2 * cq, s = float2(dx0 - dx1, dy0 - dy1);
    float2 fin = q + .125 * clamp(h > 1e-5 ? s / max(h, 1e-5) : 0, -1, 1); float cf = Ecart(c, fin); if (cf < cq) { q = fin; cq = cf; }
    Champ[i.xy] = float4(q * Echelle, cq, Ecart(c, 0));
}

float Detail(Texture2D<float> t, float2 c)
{
    float a = t.SampleLevel(Doux, (c + float2(-2, -2)) / Niveau, 0), b = t.SampleLevel(Doux, (c + float2(2, -2)) / Niveau, 0), d = t.SampleLevel(Doux, (c + float2(-2, 2)) / Niveau, 0), e = t.SampleLevel(Doux, (c + float2(2, 2)) / Niveau, 0);
    return min(abs(a - b) + abs(d - e), abs(a - d) + abs(b - e)) + .25 * (abs(a - e) + abs(b - d));
}
// Résumé pour le processeur, qui en déduit la rotation exacte de la tête : dans chaque groupe de 4 x 4, le carré le plus contrasté. L'arme et les compteurs ne
// disent rien de la tête : ceux que l'on connaît déjà sont laissés de côté.
Texture2D<float4> Connus : register(t4);
Texture2D<float4> VueA : register(t5);
Texture2D<float4> VueB : register(t6);
float3 Tache(Texture2D<float4> t, float2 x) { float3 s = 0; [unroll] for (int k = 0; k < 4; k++) s += t.SampleLevel(Doux, (x + float2(k & 1, k >> 1) * 6 - 3) / Taille, 0).rgb; return s / 4; }
// Sortie : xy mouvement, z contraste, w erreur
[numthreads(8, 8, 1)] void Extraire(uint3 i : SV_DispatchThreadID)
{
    uint2 large; Champ.GetDimensions(large.x, large.y); if (i.y >= large.y / 3) return; int2 ou = 0, t; Grossier.GetDimensions(t.x, t.y); float4 m = 0; float mieux = -1; [unroll] for (int k = 0; k < 16; k++) { int2 q = min((int2)i.xy * 4 + int2(k & 3, k >> 2), t - 1); float p = Connus.SampleLevel(Doux, (q * PAS + PAS * .5) / Niveau, 0).x > .3 ? 0 : Detail(Apres, q * PAS + PAS * .5); if (p > mieux) { mieux = p; float4 v = Grossier.Load(int3(q, 0)); m = float4(v.xy, p, v.z); ou = q; } } Champ[i.xy] = m;
    // Et la couleur de ce carré dans chaque image, rangée en dessous : le processeur y voit si toute l'image a changé de teinte
    float2 x = (ou * PAS + PAS * .5) * Echelle, a = Tourner(x - m.xy, P0.xyz, P1.xyz, P2.xyz); bool vu = Dedans(a); Champ[i.xy + uint2(0, large.y / 3)] = float4(Tache(VueA, a), vu); Champ[i.xy + uint2(0, large.y / 3 * 2)] = float4(Tache(VueB, x), vu);
}

// ---------------- le champ remis dans l'espace commun définitif, avec la confiance qu'il mérite
// Sortie : xy mouvement propre, z confiance, w luminosité
Texture2D<float> Clair : register(t4);
[numthreads(8, 8, 1)] void Redresser(uint3 i : SV_DispatchThreadID)
{
    int2 t; Grossier.GetDimensions(t.x, t.y); float2 c = i.xy * PAS + PAS * .5, x = c * Echelle, v; float e;
    if (SENS < .5) { float4 g = Grossier.Load(int3(i.xy, 0)); v = x - DeAncienne(Tourner(x - g.xy, P0.xyz, P1.xyz, P2.xyz)); }
    else { float2 z = Retourner(VersAncienne(x), P0.xyz, P1.xyz, P2.xyz); float4 g = Grossier.Load(int3(clamp((int2)(z / (Echelle * PAS)), 0, t - 1), 0)); v = z + g.xy - x; }
    Placer(c, M0, M1, M2); e = Ecart(c, v / Echelle); float e0 = Ecart(c, 0), d = SENS < .5 ? Detail(Apres, c) : Detail(Avant, Source(c)), l = Clair.SampleLevel(Doux, (SENS < .5 ? c : Source(c)) / Niveau, 0), sur = smoothstep(.12, .6, d) * smoothstep(.7, .3, e);
    // Le décor explique ce carré aussi bien : il est au décor, au point près
    if (e0 <= e + .02 + .02 * step(dot(v, v), 1)) { v = 0; e = e0; sur = smoothstep(.12, .6, d) * smoothstep(.7, .3, e0); }
    // Cet endroit n'existe que dans une des deux images. Ce que l'on croit y reconnaître n'est qu'une ressemblance, un poteau pour un autre : seuls les voisins
    // peuvent dire comment il bouge
    float2 la = SENS < .5 ? VersAncienne(x) : x; if (!Dedans(la)) { v = 0; sur = 0; }
    Champ[i.xy] = float4(v, max(sur, .002), l);
}
// Un mur uni ne montre pas son mouvement, sauf par ses arêtes. Les endroits sûrs le disent donc aux autres, de proche en proche, tant que la couleur reste la même
[numthreads(8, 8, 1)] void Etaler(uint3 i : SV_DispatchThreadID)
{
    int2 t; Grossier.GetDimensions(t.x, t.y); float4 m = Grossier.Load(int3(i.xy, 0)); float2 s = m.xy * m.z; float n = m.z; [unroll] for (int k = 0; k < 9; k++) if (k != 4) { int2 q = (int2)i.xy + int2(k % 3 - 1, k / 3 - 1) * (int)Lien; if (all(q >= 0) && all(q < t)) { float4 v = Grossier.Load(int3(q, 0)); float w = v.z * .6 * exp(-24 * abs(v.w - m.w)); s += v.xy * w; n += w; } }
    Champ[i.xy] = float4(lerp(s / n, m.xy, m.z), max(m.z, min(.8, n * .5)), m.w);
}
// Aller et retour : un carré qui ne revient pas à son point de départ n'est visible que dans une des deux images. Quelque chose le cachait dans l'autre.
// Sortie : xy mouvement, z erreur, w 1 ou 2 s'il n'existe que d'un côté, 3 si toute la région est perdue
Texture2D<float4> Autre : register(t3);
Texture2D<float> ClairB : register(t5); // Clair : la même, pour l'ancienne image
[numthreads(8, 8, 1)] void Croiser(uint3 i : SV_DispatchThreadID)
{
    int2 t; Grossier.GetDimensions(t.x, t.y); float2 c = i.xy * PAS + PAS * .5, x = c * Echelle; float4 v = Grossier.Load(int3(i.xy, 0)); float2 y = x + (SENS < .5 ? -v.xy : v.xy), g = y / (Echelle * PAS) - .5; int2 b = (int2)floor(g); float loin = 1e6; [unroll] for (int k = 0; k < 4; k++) loin = min(loin, length(Autre.Load(int3(clamp(b + int2(k & 1, k >> 1), 0, t - 1), 0)).xy - v.xy));
    Placer(c, M0, M1, M2); bool dehors = !Dedans(VersAncienne(SENS < .5 ? y : x)) || SENS > .5 && !Dedans(y); float e = Ecart(c, v.xy / Echelle);
    // Deux surfaces unies se ressemblent toujours par le relief : seule leur clarté dit que ce ne sont pas les mêmes
    if (!dehors) { float2 a = Source(c - v.xy / Echelle * (1 - SENS)), q = c + v.xy / Echelle * SENS; e = max(e, saturate(abs(Clair.SampleLevel(Doux, a / Niveau, 0) * GAINL + DECALL - ClairB.SampleLevel(Doux, q / Niveau, 0)) * 10)); }
    Champ[i.xy] = float4(v.xy, e, loin > 1.5 + .12 * length(v.xy) ? 2 : dehors ? 1 : 0);
}
// Quand rien ne concorde dans un sens ni dans l'autre sur toute une région (une feuille qui frôle la caméra, un éclair), chaque carré choisirait au hasard et
// l'image partirait en lambeaux. On y renonce franchement : la région suit la tête, et montre la vraie image la plus proche
[numthreads(8, 8, 1)] void Calmer(uint3 i : SV_DispatchThreadID)
{
    int2 t; Grossier.GetDimensions(t.x, t.y); float4 m = Grossier.Load(int3(i.xy, 0)); float2 s = 0; [unroll] for (int k = 0; k < 25; k++) { int2 q = clamp((int2)i.xy + int2(k % 5 - 2, k / 5 - 2) * 2, 0, t - 1); float4 a = Grossier.Load(int3(q, 0)), b = Autre.Load(int3(q, 0)); s += float2(a.w > 1.5 && a.z > .3, b.w > 1.5 && b.z > .3); }
    Champ[i.xy] = all(s > 10.5) ? float4(0, 0, 1, 3) : m;
}

// ---------------- ce qui est posé sur l'écran : compteurs, viseur, arme, personnage que la caméra suit
// Sortie : x plus de .5 si le point est posé là, yz son petit mouvement à l'écran. Un ennemi que l'on suit du regard reste lui aussi au milieu de l'écran : le croire posé là
// le mettrait en pièces. Deux preuves seulement comptent. La rapide : un bord net qui ne bouge pas d'un cheveu pendant que le décor défile de dix degrés. La lente, pour ce qui balance
// un peu : tenir en place quand la tête tourne beaucoup à gauche ET beaucoup à droite. En attendant, x compte la première, yz la seconde de chaque côté
static const float LENT = .5;
Texture2D<float4> PetitA : register(t0);    // ancienne image, réduite de moitié
Texture2D<float4> PetitB : register(t1);    // nouvelle
Texture2D<float4> ChampB : register(t2);    // mouvement vu de la nouvelle image
Texture2D<float4> ChampA : register(t3);    // et vu de l'ancienne
Texture2D<float4> PoseA  : register(t4);    // ce qui était posé dans l'ancienne
static const float2 CROIX[5] = { float2(0, 0), float2(2.6, 1), float2(-1, 2.6), float2(-2.6, -1), float2(1, -2.6) };
float Compare(Texture2D<float4> p, float2 x, Texture2D<float4> q, float2 y) { float s = 0; [unroll] for (int k = 0; k < 5; k++) { float3 d = abs(p.SampleLevel(Doux, (x + CROIX[k]) / Taille, 0).rgb - q.SampleLevel(Doux, (y + CROIX[k]) / Taille, 0).rgb); s += d.r + d.g + d.b; } return s / 15; }
/// La même chose, mais un écart égal partout compte peu : une lampe qui tourne, un voile rouge ou un éclair changent la couleur d'un mur, pas le mur
float Dessin(Texture2D<float4> p, float2 x, Texture2D<float4> q, float2 y) { float3 d[5], m = 0; int k; [unroll] for (k = 0; k < 5; k++) { d[k] = p.SampleLevel(Doux, (x + CROIX[k]) / Taille, 0).rgb - Teindre(q.SampleLevel(Doux, (y + CROIX[k]) / Taille, 0).rgb); m += d[k]; } m /= 5; float3 s = 0; [unroll] for (k = 0; k < 5; k++) s += abs(d[k] - m); return dot(s / 5 + .3 * abs(m), 1.0 / 3); }
/// Écart de couleur en un seul point : la seule mesure juste pour un trait de viseur, bien plus fin que tout ce qui l'entoure
float Point(Texture2D<float4> p, float2 x, Texture2D<float4> q, float2 y) { float3 d = abs(p.SampleLevel(Doux, x / Taille, 0).rgb - q.SampleLevel(Doux, y / Taille, 0).rgb); return (d.r + d.g + d.b) / 3; }
/// De combien un trait fin se détache de ce qui l'entoure, des deux côtés à la fois
float Trait(Texture2D<float4> p, float2 x) { float2 a = float2(7, 0), b = a.yx; return max(min(Point(p, x, p, x + a), Point(p, x, p, x - a)), min(Point(p, x, p, x + b), Point(p, x, p, x - b))); }
/// Un trait de la même couleur est déjà connu tout près : un chiffre qui change n'a pas à tout reprouver
static const int2 PRES[12] = { int2(3, 0), int2(-3, 0), int2(0, 3), int2(0, -3), int2(2, 2), int2(-2, 2), int2(2, -2), int2(-2, -2), int2(6, 0), int2(-6, 0), int2(0, 6), int2(0, -6) };
bool Connu(int2 i) { float n = 0; float3 c = PetitB.Load(int3(i, 0)).rgb; [unroll] for (int k = 0; k < 12; k++) { int3 q = int3(max(i + PRES[k], 0), 0); float3 d = abs(PetitA.Load(q).rgb - c); n += PoseA.Load(q).x > .5 && d.r + d.g + d.b < .4; } return n > 1.5; }
[numthreads(8, 8, 1)] void Poser(uint3 i : SV_DispatchThreadID)
{
    float2 x = i.xy * 2 + 1.0; float4 avant = PoseA.Load(int3(i.xy, 0)); float2 virage = x - VersAncienne(x); float tourne = length(virage), pas = tourne / Taille.x; bool pose = avant.x > .5; float fixe = pose ? avant.x : 0, vite = pose ? 0 : avant.x; float2 lent = pose ? 0 : avant.yz; float4 perdu = float4(.25, LENT * .8, LENT * .8, 0); if (any(x >= Taille + 1) || tourne < 1.5 || VOILE) { Champ[i.xy] = float4(avant.xyz, 0); return; } // pendant un éclair, on ne juge pas : on garde ce que l'on savait
    int2 t; ChampB.GetDimensions(t.x, t.y); float2 g = x / (Echelle * PAS) - .5; int2 b = (int2)floor(g); float cw = 1, rien = Compare(PetitB, x, PetitA, x), cs = rien; float2 u = 0, propre = 0, v[4]; int k; [unroll] for (k = 0; k < 4; k++)
    {
        v[k] = ChampB.Load(int3(clamp(b + int2(k & 1, k >> 1), 0, t - 1), 0)).xy; float2 a = VersAncienne(x - v[k]), e = x - a;
        // Une arme que l'on porte bouge un peu : bien moins que le décor
        [branch] if (length(e) < .22 * tourne && dot(e, e) > .01) { float c = Dedans(a) ? Compare(PetitB, x, PetitA, a) : .08; if (c < cs - .004) { cs = c; u = e; } }
    }
    // Un trait fin, comme un viseur : le décor défile tout autour, mais lui reste exactement là
    float seul = Point(PetitB, x, PetitA, x), ta = 0, tb = 0; perdu.w = seul < .004; [branch] if (seul < .25 || fixe > .5) { ta = Trait(PetitA, x); tb = Trait(PetitB, x); } bool fin = min(ta, tb) > .06 && seul < .35 * min(ta, tb);
    [branch] if (fin || fixe > .5 && max(ta, tb) > .05)
    {
        float2 z = DeAncienne(x), y; float p = 1, r = Dedans(z) ? Point(PetitA, x, PetitB, z) : 0; z += ChampA.Load(int3(clamp((int2)(z / (Echelle * PAS)), 0, t - 1), 0)).xy; if (length(x - z) > 3) r = min(r, Dedans(z) ? Point(PetitA, x, PetitB, z) : 0); y = VersAncienne(x); if (Dedans(y)) p = Point(PetitB, x, PetitA, y); [unroll] for (k = 0; k < 4; k++) { y = VersAncienne(x - v[k]); if (length(x - y) > 3 && Dedans(y)) p = min(p, Point(PetitB, x, PetitA, y)); }
        if (fin && max(p, r) > seul + .04) { vite += Connu(i.xy) ? .3 : Premier * min(6 * pas * (min(ta, tb) > .2 ? 2 : 1), .15); Champ[i.xy] = pose ? float4(min(2, fixe + .26), 0, 0, 0) : vite > .5 ? float4(.8, 0, 0, 0) : float4(vite, lent, 0); return; } if (pose && p > min(seul - .02, .07)) { if (!fin) fixe -= .06; Champ[i.xy] = fixe > .5 ? float4(fixe, 0, 0, 0) : perdu; return; }
    }
    // Il se confond un instant avec le décor, mais il tient toujours en place bien mieux que ce qui l'entoure : on ne l'oublie que lentement
    if (pose && seul < .4 * cs) { fixe -= .12; Champ[i.xy] = fixe > .5 ? float4(fixe, 0, 0, 0) : perdu; return; }
    // Rien ne tient en place ici, et rien n'y tenait avant : c'est le monde, inutile d'aller plus loin
    if (cs >= .022 && !pose) { Champ[i.xy] = float4(max(0, vite - .26), max(0, lent - 4 * pas), seul < .004); return; }
    [unroll] for (k = 0; k < 4; k++) { float2 a = VersAncienne(x - v[k]), e = x - a; if (length(e) >= .22 * tourne) { float c = Dedans(a) ? Compare(PetitB, x, PetitA, a) : .08; if (c < cw) { cw = c; propre = v[k]; } } }
    { float2 a = VersAncienne(x); if (Dedans(a)) cw = min(cw, Compare(PetitB, x, PetitA, a)); else cw = min(cw, .08); }
    // La preuve, dans les deux sens du temps : si ce point suivait le monde, celui qui était ici avant serait parti ailleurs. Sans ce démenti, un sol sombre
    // « ne bouge pas » lui non plus et resterait collé à l'écran
    float2 z = DeAncienne(x); int2 q = clamp((int2)(z / (Echelle * PAS)), 0, t - 1); z += ChampA.Load(int3(q, 0)).xy; float part = cw; if (Dedans(z)) part = max(part, Compare(PetitA, x, PetitB, z));
    bool preuve = part > cs + .012, pareil = cs < .022 && preuve, monde = cw < cs - .008;
    if (!pose)
    {
        float relief = 0; [unroll] for (k = 1; k < 5; k++) relief = max(relief, Point(PetitB, x, PetitB, x + CROIX[k])); if (relief > .05 && rien < .04 * relief + .002 && part > max(4 * rien, .02)) vite += Connu(i.xy) ? .3 : Premier * min(4 * pas * (relief > .2 ? 4 : 1), .13); else if (monde || relief > .05 && rien > .12 * relief) vite = max(0, vite - .26);
        if (monde) lent = max(0, lent - 4 * pas); else if (pareil && length(propre) < .5 * tourne && abs(virage.x) > abs(virage.y)) { if (virage.x > 0) lent.x = min(1, lent.x + pas); else lent.y = min(1, lent.y + pas); }
        Champ[i.xy] = vite > .5 ? float4(.8, 0, 0, 1) : all(lent > LENT) ? float4(.8, u, 1) : float4(vite, lent, seul < .004 && !monde); return;
    }
    float moins = pareil ? -.2 : monde ? .5 : !preuve ? (rien < .005 ? 0 : .03) : cs > .06 ? .2 : 0; fixe = min(fixe - moins, 2);
    // Un compteur est là depuis longtemps : il faut plusieurs démentis pour l'oublier, et plusieurs preuves pour en croire un nouveau
    Champ[i.xy] = fixe > .5 ? float4(fixe, u, 1) : moins > .5 ? 0 : perdu;
}
/// Un point isolé rejoint ses voisins de même couleur
[numthreads(8, 8, 1)] void Voter(uint3 i : SV_DispatchThreadID)
{
    int2 t; Grossier.GetDimensions(t.x, t.y); float4 un = 0; [unroll] for (int j = 0; j < 9; j++) un = max(un, Grossier.GatherRed(Doux, (i.xy + float2(j % 3 - 1, j / 3 - 1) * 2 + 1) / t)); float4 m = Grossier.Load(int3(i.xy, 0)); [branch] if (all(un <= .5)) { Champ[i.xy] = float4(m.xyz, 0); return; }
    float3 c = PetitB.Load(int3(i.xy, 0)).rgb; float s = 0, n = 0, pris = 0, bouge = 0; int k; [unroll] for (k = 0; k < 25; k++) { int2 q = clamp((int2)i.xy + int2(k % 5 - 2, k / 5 - 2), 0, t - 1); float3 d = abs(PetitB.Load(int3(q, 0)).rgb - c); float e = d.r + d.g + d.b, w = 1 / (1 + 30 * e); float4 a = Grossier.Load(int3(q, 0)); s += (a.x > .5) * w; n += w; if (e < .04) { if (a.x > .5) pris++; else if (a.w < .5) bouge++; } } s /= n;
    // w : le même masque, élargi d'un cheveu, pour que le monde ne traîne pas un reste de compteur derrière lui
    float fort = 0, large = 0, colle = 0; [unroll] for (k = 0; k < 25; k++) { int2 e = int2(k % 5 - 2, k / 5 - 2); float a = Grossier.Load(int3(clamp((int2)i.xy + e, 0, t - 1), 0)).x; fort = max(fort, a); large += a > .5; colle += a > .6 && all(abs(e) < 2); } 
    // Un trait fin qui vient de finir sa preuve attend au seuil que le reste du trait ait fini la sienne : renvoyé au départ, un viseur n'y arriverait jamais
    // Le milieu uni d'une arme ou d'une barre de vie ne prouve rien tout seul : il suit son bord, de proche en proche, tant que rien n'y bouge
    bool oui = s > .5 || m.w > .5 && pris > 1.5 && bouge < 3.5; Champ[i.xy] = float4(oui ? float3(max(m.x, .51), m.x > .5 ? m.yz : 0) : m.x > 1.2 || m.x <= .5 ? m.xyz : float3(m.w < .5 ? .49 : .25, LENT * .8, LENT * .8), oui || fort > 1.2 || large > 3.5 ? 1 : 0);
}

// ---------------- à chaque tour d'écran : où en est chaque carré à l'instant voulu ?
// Les carrés des deux images sont lancés là où ils devraient être. Deux listes : le plus mobile et le plus calme, pour garder à la fois le passant et le mur derrière lui
RWTexture2D<uint> Vif   : register(u0);
RWTexture2D<uint> Calme : register(u1);
[numthreads(8, 8, 1)] void Vider(uint3 i : SV_DispatchThreadID) { Vif[i.xy] = 0xFFFFFFFF; Calme[i.xy] = 0xFFFFFFFF; }
void Lancer(int2 i, float4 v, uint cote, int2 t)
{
    float2 x = (i + .5) + (cote == 0 ? -(1 - Temps) : Temps) * v.xy / (Echelle * PAS) - .5; int2 b = (int2)floor(x); uint rang = (uint)clamp(8 * log2(1 + length(v.xy)), 0, 63), faux = v.w > 2.5 ? 3 : v.w > .5 ? 1 : v.z > .55 ? 2 : 0, id = (uint)i.x | (uint)i.y << 10 | cote << 20;
    [unroll] for (int k = 0; k < 4; k++) { int2 q = b + int2(k & 1, k >> 1); if (all(q >= 0) && all(q < t)) { InterlockedMin(Vif[q], faux << 27 | (63 - rang) << 21 | id); InterlockedMin(Calme[q], faux << 27 | rang << 21 | id); } }
}
[numthreads(8, 8, 1)] void Semer(uint3 i : SV_DispatchThreadID) { int2 t; ChampB.GetDimensions(t.x, t.y); if (any((int2)i.xy >= t)) return; Lancer(i.xy, ChampB.Load(int3(i.xy, 0)), 0, t); Lancer(i.xy, ChampA.Load(int3(i.xy, 0)), 1, t); }

/// D'un point de l'écran à l'espace commun. Si la tête a tourné plus loin que ce que le jeu a dessiné, le bord s'étire en douceur au lieu de montrer un reflet.
float2 VersNouvelle(float2 x) { return Tourner(x, D0.xyz, D1.xyz, D2.xyz); }
float2 VersRecente(float2 x) { return Tourner(x, N0.xyz, N1.xyz, N2.xyz); }
float2 DeRecente(float2 x) { return Retourner(x, N0.xyz, N1.xyz, N2.xyz); }
float Tendre(float reste, float d, float large) { float k = d * min(4, large * .5 / d); float f = saturate((k - reste) / k); return d * f * f; }
float2 Espace(float2 y)
{
    float2 z = VersNouvelle(y), p, h = Taille; float d; bool r = D0.w > .5; int bords = (int)D1.w; if (bords == 0) return z; // 1 : droite, 2 : gauche, 4 : bas, 8 : haut
    [branch] if (bords & 1) { p = float2(h.x, y.y); d = VersNouvelle(p).x - max(h.x, max(DeAncienne(p).x, r ? DeRecente(p).x : 0)); if (d > .01) z.x -= Tendre(h.x - y.x, d, h.x); }
    [branch] if (bords & 2) { p = float2(0, y.y); d = min(0, min(DeAncienne(p).x, r ? DeRecente(p).x : 0)) - VersNouvelle(p).x; if (d > .01) z.x += Tendre(y.x, d, h.x); }
    [branch] if (bords & 4) { p = float2(y.x, h.y); d = VersNouvelle(p).y - max(h.y, max(DeAncienne(p).y, r ? DeRecente(p).y : 0)); if (d > .01) z.y -= Tendre(h.y - y.y, d, h.y); }
    [branch] if (bords & 8) { p = float2(y.x, 0); d = min(0, min(DeAncienne(p).y, r ? DeRecente(p).y : 0)) - VersNouvelle(p).y; if (d > .01) z.y += Tendre(y.y, d, h.y); } return z;
}

// Le choix : pour chaque point montré, le mouvement qui met d'accord les deux vraies images
// Sortie : xy mouvement, z part de la nouvelle image (2 : posé sur l'écran ; 3 : pris dans l'image la plus récente), w désaccord
Texture2D<uint>   Vifs   : register(t4);
Texture2D<uint>   Calmes : register(t5);
Texture2D<float4> PosesB : register(t6);
Texture2D<float4> PosesA : register(t7);
static const float2 ROSE[8] = { float2(1, 0), float2(-1, 0), float2(0, -1), float2(0, 1), float2(.7, .7), float2(-.7, .7), float2(.7, -.7), float2(-.7, -.7) };
bool Couvert(Texture2D<float4> t, float2 x) { return t.SampleLevel(Doux, x / Taille, 0).w > .3; }
float4 Lire(uint k, int2 q, out float cote) { cote = -1; if (k == 0xFFFFFFFF) return float4(ChampB.Load(int3(q, 0)).xyz, 0); int2 i = int2(k & 1023, k >> 10 & 1023); cote = k >> 20 & 1; return cote < .5 ? ChampB.Load(int3(i, 0)) : ChampA.Load(int3(i, 0)); }
/// Accord des deux vraies images si ce point suit ce mouvement, et part de la nouvelle à montrer
float Noter(float2 z, float4 v, float cote, bool uni, out float w)
{
    float2 pb = z + (1 - Temps) * v.xy, pa = VersAncienne(z - Temps * v.xy); bool ob = Dedans(pb) && !Couvert(PosesB, pb), oa = Dedans(pa) && !Couvert(PosesA, pa); float c; w = .5;
    if (oa && ob) { [branch] if (uni) c = v.z * .1; else c = Dessin(PetitB, pb, PetitA, pa); if (v.w > 2.5) { c = .06; w = Temps < .5 ? 0 : 1; } else if (v.w > .5 && c > .034) { c = .034; w = cote < .5 ? 1 : 0; } } else if (ob) { c = .04; w = 1; } else if (oa) { c = .042; w = 0; } else { c = .3; w = 1; } return c;
}
[numthreads(8, 8, 1)] void Choisir(uint3 i : SV_DispatchThreadID)
{
    float2 y = i.xy * 2 + 1.0; if (any(y >= Taille + 1)) return; float4 ici = PosesB.Load(int3(i.xy, 0)); if (ici.x > .5) { Champ[i.xy] = float4(ici.yz, 2, 0); return; }
    float2 z = Espace(y); int2 t; ChampB.GetDimensions(t.x, t.y); float2 g = z / (Echelle * PAS) - .5; int2 b = (int2)floor(g); float2 f = g - b; float4 v[8]; float cote[8], cout = 1e9; int k, mieux = 0;  float part = 1;
    bool uni = true; [unroll] for (k = 0; k < 8; k++) { int2 q = clamp(b + int2(k & 1, k >> 1 & 1), 0, t - 1); v[k] = Lire(k < 4 ? Calmes.Load(int3(q, 0)) : Vifs.Load(int3(q, 0)), q, cote[k]); float2 e = v[k].xy - v[0].xy; uni = uni && dot(e, e) < 9 && v[k].w < .5 && v[k].z < .5; }
    [loop] for (k = 0; k < (uni ? 1 : 8); k++)
    {
        // Déjà interrogé sous un autre numéro ?
        bool deja = false; [branch] if (k > 0) { float2 e = v[k].xy - v[mieux].xy, h = v[k].xy - v[k > 3 ? k - 4 : k - 1].xy; deja = min(dot(e, e), dot(h, h)) < .6 && v[k].w < .5; } if (deja) continue;
        float w, c = Noter(z, v[k], cote[k], uni, w) + .0004 * k; if (c < cout) { cout = c; mieux = k; part = w; } if (cout < .014) break; // les deux images sont d'accord : inutile d'interroger les autres
    }
    // Le mouvement change en douceur d'un carré à l'autre, sauf au bord d'un objet
    float2 r = v[mieux].xy, s = 0; float n = 0, seuil = 2 + .08 * length(r); [unroll] for (k = 0; k < 4; k++) { float2 p = v[k].xy, o = v[k + 4].xy; if (dot(o - r, o - r) < dot(p - r, p - r)) p = o; float w = (k & 1 ? f.x : 1 - f.x) * (k >> 1 ? f.y : 1 - f.y) * (length(p - r) < seuil) + 1e-4 * (p.x == r.x && p.y == r.y); s += p * w; n += w; } if (n > 0) r = s / n;
    [branch] if (cout > .25 && D0.w > .5) { float2 x = VersRecente(z); if (Dedans(x) && !Couvert(PosesB, x)) { part = 3; cout = 0; } }
    // Ni l'une ni l'autre ne connaît cet endroit : on prolonge ce qui l'entoure plutôt que d'y coller un morceau de compteur
    // (le milieu uni d'une arme, que rien ne trahit, tient lui aussi en place à l'écran : il reste avec elle)
    [branch] if (cout > .25 && Compare(PetitB, y, PetitA, y) < .025) { r = 0; part = 2; cout = 0; }
    [branch] if (cout > .25) { float2 p = z + (1 - Temps) * r, o = 0; bool vu = false; [loop] for (k = 0; k < 40 && !vu; k++) { float2 e = ROSE[k & 7] * (6 << (k >> 3)); if (Dedans(p + e) && !Couvert(PosesB, p + e)) { vu = true; o = e; } } if (vu) { r = p + o - z; part = 4; } }
    Champ[i.xy] = float4(r, part, cout);
}

// Un point isolé, qui ne bouge comme aucun de ses voisins, s'est trompé : il prend l'avis du plus soutenu. C'est ce qui garde les lisières propres
[numthreads(8, 8, 1)] void Trier(uint3 i : SV_DispatchThreadID)
{
    int2 t; Grossier.GetDimensions(t.x, t.y); float4 v[9]; int k, moi = 0; [unroll] for (k = 0; k < 9; k++) { v[k] = Grossier.Load(int3(clamp((int2)i.xy + int2(k % 3 - 1, k / 3 - 1), 0, t - 1), 0)); } [unroll] for (k = 0; k < 9; k++) { float2 e = v[k].xy - v[4].xy; if (k != 4 && dot(e, e) < 2.3 && v[k].z == v[4].z) moi++; }
    [branch] if (moi > 3 || v[4].z == 2) { Champ[i.xy] = v[4]; return; }
    int mieux = moi + 1, r = 4; [unroll] for (k = 0; k < 9; k++) if (k != 4 && v[k].z != 2) { int s = 0; [unroll] for (int j = 0; j < 9; j++) { float2 e = v[j].xy - v[k].xy; if (j != k && dot(e, e) < 2.3 && v[j].z == v[k].z) s++; } if (s > mieux) { mieux = s; r = k; } } Champ[i.xy] = v[r];
}

// ---------------- peinture
Texture2D<float4> ImageA : register(t0);
Texture2D<float4> ImageB : register(t1);
Texture2D<float4> Choix  : register(t2);
Texture2D<float4> ImageN : register(t3);
float4 Plein(uint i : SV_VertexID) : SV_Position { return float4(i == 2 ? 3 : -1, i == 1 ? 3 : -1, 0, 1); }

/// Lecture nette entre les points. Sans elle, l'image deviendrait floue une fois sur trois et semblerait vibrer.
float3 Net(Texture2D<float4> t, float2 x)
{
    float2 p = clamp(x, .5, Taille - .5) - .5, b = floor(p), f = p - b; if (dot(f, f) < 1e-4) return t.Load(int3(b, 0)).rgb; float2 w0 = f * (-.5 + f * (1 - .5 * f)), w1 = 1 + f * f * (-2.5 + 1.5 * f), w2 = f * (.5 + f * (2 - 1.5 * f)), w3 = f * f * (-.5 + .5 * f), w12 = w1 + w2, t0 = (b - .5) / Taille, t3 = (b + 2.5) / Taille, t12 = (b + .5 + w2 / w12) / Taille;
    float3 s = t.SampleLevel(Doux, float2(t12.x, t0.y), 0).rgb * (w12.x * w0.y) + t.SampleLevel(Doux, float2(t0.x, t12.y), 0).rgb * (w0.x * w12.y) + t.SampleLevel(Doux, t12, 0).rgb * (w12.x * w12.y) + t.SampleLevel(Doux, float2(t3.x, t12.y), 0).rgb * (w3.x * w12.y) + t.SampleLevel(Doux, float2(t12.x, t3.y), 0).rgb * (w12.x * w3.y);
    return saturate(s / (w12.x * w0.y + w0.x * w12.y + w12.x * w12.y + w3.x * w12.y + w12.x * w3.y));
}
/// Part de la nouvelle image. D'accord : on passe de l'une à l'autre en douceur. Pas d'accord : on prend la plus proche, sans mélange, pour ne jamais voir double
float Part(float4 c) { if (c.z < .4 || c.z > .6) return saturate(c.z); float s = lerp(.32, .05, smoothstep(.02, .07, c.w)); return smoothstep(.5 - s, .5 + s, Temps); }
float3 Couleur(float2 y, float2 z, float4 c, float w)
{
    [branch] if (c.z > 3.5) { float3 e = Net(ImageB, z + c.xy); return VOILE ? saturate(lerp(Deteindre(e), e, Temps)) : e; } [branch] if (c.z > 2.5) return Net(ImageN, VersRecente(z)); float2 pa, pb; if (c.z > 1.5) { pb = y + (1 - Temps) * c.xy; pa = y - Temps * c.xy; w = saturate(Temps); } else { pb = z + (1 - Temps) * c.xy; pa = VersAncienne(z - Temps * c.xy); }
    float3 a = 0, b = 0; [branch] if (w > .004) b = Net(ImageB, pb); [branch] if (w < .996) a = Net(ImageA, pa); [branch] if (VOILE && c.z < 1.5) { a = saturate(lerp(a, Teindre(a), Temps)); b = saturate(lerp(Deteindre(b), b, Temps)); } return w > .996 ? b : w < .004 ? a : lerp(a, b, w);
}
float4 Peindre(float4 pos : SV_Position) : SV_Target
{
    float2 y = pos.xy, g = y * .5 - .5, z = Espace(y); int2 t, b = (int2)floor(g); float2 f = g - b; Choix.GetDimensions(t.x, t.y); float4 c[4]; float p[4]; int k, haut = 0; [unroll] for (k = 0; k < 4; k++) { c[k] = Choix.Load(int3(clamp(b + int2(k & 1, k >> 1), 0, t - 1), 0)); p[k] = (k & 1 ? f.x : 1 - f.x) * (k >> 1 ? f.y : 1 - f.y); if (p[k] > p[haut]) haut = k; }
    // Presque partout, les quatre voisins sont d'accord
    bool uni = true; float2 m = 0; float w = 0; [unroll] for (k = 0; k < 4; k++) { float2 e = c[k].xy - c[haut].xy; uni = uni && dot(e, e) < 1 && (c[k].z < 1.5 ? 0 : c[k].z) == (c[haut].z < 1.5 ? 0 : c[haut].z); m += c[k].xy * p[k]; w += Part(c[k]) * p[k]; }
    [branch] if (uni) return float4(Couleur(y, z, float4(m, c[haut].zw), w), 1);
    // Au bord d'un objet, deux mouvements se partagent le point : chacun donne sa couleur, et la lisière reste lisse au lieu de se déchirer
    float2 q = 0; float wa = 0, wb = 0; int autre = haut; float fort = 0; [unroll] for (k = 0; k < 4; k++) { float2 e = c[k].xy - c[haut].xy; bool meme = dot(e, e) < 1 && (c[k].z < 1.5 ? 0 : c[k].z) == (c[haut].z < 1.5 ? 0 : c[haut].z); q += meme ? float2(p[k], 0) : float2(0, p[k]); wa += meme ? Part(c[k]) * p[k] : 0; if (!meme && p[k] > fort) { fort = p[k]; autre = k; } }
    float3 s = Couleur(y, z, c[haut], wa / q.x); [branch] if (q.y > .03) s = lerp(s, Couleur(y, z, c[autre], Part(c[autre])), q.y); return float4(s, 1);
}

// Copie simple, pour les vraies images
float4 Copier(float4 pos : SV_Position) : SV_Target { return float4(ImageA.Load(int3(pos.xy, 0)).rgb, 1); }
