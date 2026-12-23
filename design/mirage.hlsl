// Mirage 2 : anticipe l'image que le jeu n'a pas encore dessinée.
//
// La première version attendait l'image suivante pour inventer celle du milieu : un retard d'une image, et deux images mélangées dès que
// le mouvement était mal compris, ce qui faisait clignoter les personnages. Celle-ci ne mélange jamais et n'attend rien. Chaque point affiché
// vient d'une seule vraie image, la dernière, déplacée là où elle devrait être à l'instant où l'écran s'allume.
//
// Trois couches sont séparées point par point : le monde, qui suit la caméra ; ce qui bouge tout seul, comme un personnage ; et ce qui est
// posé sur l'écran, comme une arme, un viseur ou un compteur, qui ne doit pas trembler. Compiler avec design\mirage.bat.

cbuffer Reglages : register(b0)
{
    float2 Taille;      // image entière, en points
    float2 Niveau;      // image à ce niveau
    float  Echelle;     // points de l'image entière par point de ce niveau
    float  Lien;        // force avec laquelle un carré suit ses voisins
    float  Premier;     // 1 au niveau le plus grossier
    float  Avance;      // part d'une image à anticiper pour ce qui bouge tout seul
    float4 CamA, CamB;  // mouvement de la caméra entre les deux dernières images : glissement x y, courbure, zoom ; rotation, puis points d'image par point de découpe
    float4 PreA, PreB;  // mouvement de la caméra depuis la dernière image, prévu pour l'instant affiché
    float4 AncA, AncB;  // mouvement de la caméra de la paire d'avant
};
SamplerState Doux : register(s0);
#define GROS CamB.y      // 1 : la découpe a la finesse de l'image ; 2 : la moitié, quatre fois moins de travail
#define PAS 4           // un vecteur tous les 4 points du niveau, sur une fenêtre de 8

/// Déplacement que donne un mouvement de caméra à l'endroit x : le glissement s'étire vers les bords, comme sur un vrai objectif.
float2 Camera(float2 x, float4 a, float4 b)
{
    float2 p = x - Taille * .5; return float2(a.x * (1 + a.z * p.x * p.x) + a.y * a.z * p.x * p.y + a.w * p.x - b.x * p.y, a.y * (1 + a.z * p.y * p.y) + a.x * a.z * p.x * p.y + a.w * p.y + b.x * p.x);
}

// ---------------- pyramide de luminosité
Texture2D<float4> Image : register(t0);
Texture2D<float>  Fine  : register(t0);
RWTexture2D<float> Sortie : register(u0);
[numthreads(8, 8, 1)] void Lumiere(uint3 i : SV_DispatchThreadID) { float3 c = Image.SampleLevel(Doux, (i.xy + .5) / Niveau, 0).rgb; Sortie[i.xy] = dot(c, float3(.299, .587, .114)); }
[numthreads(8, 8, 1)] void Moitie(uint3 i : SV_DispatchThreadID)  { Sortie[i.xy] = Fine.SampleLevel(Doux, (i.xy + .5) / Niveau, 0); }

// ---------------- recherche du mouvement, du plus grossier au plus fin
Texture2D<float>  Avant    : register(t0);  // luminosité de l'image précédente
Texture2D<float>  Apres    : register(t1);  // luminosité de la dernière image
Texture2D<float4> Grossier : register(t2);  // champ du niveau d'avant : xy mouvement en points de l'image entière, z erreur, w erreur sans bouger
Texture2D<float4> Passe    : register(t3);  // champ de la paire précédente
RWTexture2D<float4> Champ  : register(u0);

float Ecart(float2 c, float2 v)
{
    float s = 0; [unroll] for (int y = 0; y < 4; y++) [unroll] for (int x = 0; x < 4; x++)
    {
        float2 b = c + float2(x, y) * 2 - 3, a = b - v, bord = step(0, a) * step(a, Niveau);
        // Un point venu de hors de l'écran ne prouve rien : il compte comme une erreur moyenne
        s += bord.x * bord.y > 0 ? abs(Avant.SampleLevel(Doux, a / Niveau, 0) - Apres.SampleLevel(Doux, b / Niveau, 0)) : .06;
    }
    return s / 16;
}
void Essayer(float2 c, float2 v, float2 prevu, inout float2 mieux, inout float cout) { float e = Ecart(c, v) + Lien * length(v - prevu); if (e < cout) { cout = e; mieux = v; } }

[numthreads(8, 8, 1)] void Chercher(uint3 i : SV_DispatchThreadID)
{
    float2 c = i.xy * PAS + PAS * .5, uv = c / Niveau, m = 0, camera = Camera(c * Echelle, PreA, PreB) / Echelle, prevu = camera; float cout = Ecart(c, 0) + Lien * length(prevu); int k;
    if (Premier > .5)
    {
        // Du centre vers les bords, autour du mouvement attendu : à égalité, le plus proche de la prévision gagne
        Essayer(c, camera, prevu, m, cout); Essayer(c, Passe.SampleLevel(Doux, uv, 0).xy / Echelle, prevu, m, cout);
        [loop] for (int y = -9; y <= 9; y++) [loop] for (int x = -9; x <= 9; x++) Essayer(c, float2(x, y) * 1.5, prevu, m, cout);
    }
    else
    {
        float2 g; Grossier.GetDimensions(g.x, g.y); prevu = Grossier.SampleLevel(Doux, uv, 0).xy / Echelle; cout = Ecart(c, 0) + Lien * length(prevu); Essayer(c, prevu, prevu, m, cout); Essayer(c, camera, prevu, m, cout);
        [unroll] for (k = 0; k < 9; k++) if (k != 4) Essayer(c, Grossier.SampleLevel(Doux, uv + float2(k % 3 - 1, k / 3 - 1) / g, 0).xy / Echelle, prevu, m, cout);
        Essayer(c, Passe.SampleLevel(Doux, uv, 0).xy / Echelle, prevu, m, cout);
    }
    [unroll] for (float pas = 1.5; pas > .3; pas *= .5) { float2 o = m; [unroll] for (k = 0; k < 9; k++) if (k != 4) Essayer(c, o + float2(k % 3 - 1, k / 3 - 1) * pas, prevu, m, cout); }
    Champ[i.xy] = float4(m * Echelle, Ecart(c, m), Ecart(c, 0));
}

// Accord avec les voisins : un carré isolé qui part ailleurs s'est trompé
[numthreads(8, 8, 1)] void Accorder(uint3 i : SV_DispatchThreadID)
{
    int2 t; Grossier.GetDimensions(t.x, t.y); float2 c = i.xy * PAS + PAS * .5, m = 0, v[9]; float mieux = 1e9; int k;
    [unroll] for (k = 0; k < 9; k++) v[k] = Grossier.Load(int3(clamp((int2)i.xy + int2(k % 3 - 1, k / 3 - 1), 0, t - 1), 0)).xy;
    [unroll] for (k = 0; k < 9; k++) { float d = 0; [unroll] for (int j = 0; j < 9; j++) d += length(v[k] - v[j]); float e = Ecart(c, v[k] / Echelle) + d * .00042; if (e < mieux) { mieux = e; m = v[k]; } }
    // Dernier demi-point : la précision qui évite les tremblements
    float2 q = m / Echelle; float cq = Ecart(c, q), dx1 = Ecart(c, q + float2(.25, 0)), dx0 = Ecart(c, q - float2(.25, 0)), dy1 = Ecart(c, q + float2(0, .25)), dy0 = Ecart(c, q - float2(0, .25)); float2 h = float2(dx0 + dx1, dy0 + dy1) - 2 * cq, s = float2(dx0 - dx1, dy0 - dy1);
    float2 fin = q + .125 * clamp(h > 1e-5 ? s / max(h, 1e-5) : 0, -1, 1) ; float cf = Ecart(c, fin); if (cf < cq) { q = fin; cq = cf; }
    Champ[i.xy] = float4(q * Echelle, cq, Ecart(c, 0));
}

// Résumé pour le processeur, qui en déduit le mouvement de la caméra : dans chaque groupe de 4 x 4, le carré le plus contrasté.
// Sortie : xy mouvement, z contraste, w erreur
[numthreads(8, 8, 1)] void Extraire(uint3 i : SV_DispatchThreadID)
{
    int2 t; Grossier.GetDimensions(t.x, t.y); float4 m = 0; float mieux = -1; [unroll] for (int k = 0; k < 16; k++)
    {
        int2 q = min((int2)i.xy * 4 + int2(k & 3, k >> 2), t - 1); float2 c = q * PAS + PAS * .5; float a = Apres.SampleLevel(Doux, (c + float2(-2, -2)) / Niveau, 0), b = Apres.SampleLevel(Doux, (c + float2(2, -2)) / Niveau, 0), d = Apres.SampleLevel(Doux, (c + float2(-2, 2)) / Niveau, 0), e = Apres.SampleLevel(Doux, (c + float2(2, 2)) / Niveau, 0);
        float p = min(abs(a - b) + abs(d - e), abs(a - d) + abs(b - e)) + .25 * (abs(a - e) + abs(b - d)); if (p > mieux) { mieux = p; float4 v = Grossier.Load(int3(q, 0)); m = float4(v.xy, p, v.z); }
    }
    Champ[i.xy] = m;
}

// ---------------- compréhension : qu'est-ce qui suit la caméra, qu'est-ce qui bouge tout seul ?
// Sortie : xy mouvement, z force de l'écart à la caméra (0 : fait partie du monde), w confiance dans l'anticipation
[numthreads(8, 8, 1)] void Semer(uint3 i : SV_DispatchThreadID)
{
    float2 c = i.xy * PAS + PAS * .5, x = c * Echelle, g = Camera(x, CamA, CamB); float4 v = Grossier.Load(int3(i.xy, 0)); float eg = Ecart(c, g / Echelle);
    // Si la caméra explique ce carré aussi bien, c'est le décor : il prend le mouvement exact de la caméra et ne tremble plus
    if (eg <= v.z + .0035) { Champ[i.xy] = float4(g, 0, 1); return; }
    // Un mouvement déjà vu à l'image d'avant est fiable ; un mouvement tout neuf ou qui change est anticipé à moitié
    float2 d = v.xy - g, a = x - v.xy, da = Passe.SampleLevel(Doux, a / Taille, 0).xy - Camera(a, AncA, AncB); float ecart = length(d - da) / (length(d) + 2);
    float bruit = smoothstep(.10, .05, v.z); Champ[i.xy] = float4(v.xy, bruit * length(d), lerp(1, .35, smoothstep(.3, 1, ecart)) * lerp(.4, 1, bruit));
}
// Le mouvement propre le plus fort s'étend à ses voisins : un personnage va recouvrir les points devant lui
[numthreads(8, 8, 1)] void Etendre(uint3 i : SV_DispatchThreadID)
{
    int2 t; Grossier.GetDimensions(t.x, t.y); float4 m = Grossier.Load(int3(i.xy, 0)); [unroll] for (int k = 0; k < 9; k++) if (k != 4) { float4 v = Grossier.Load(int3(clamp((int2)i.xy + int2(k % 3 - 1, k / 3 - 1), 0, t - 1), 0)); if (v.z > m.z) m = v; } Champ[i.xy] = m;
}

// ---------------- découpe : chaque point de la dernière image reçoit son propre mouvement
// Sortie : xy mouvement, z 1 si le point est posé sur l'écran, w confiance
Texture2D<float4> Vraie0 : register(t0);    // image précédente
Texture2D<float4> Vraie1 : register(t1);    // dernière image
Texture2D<float4> Tuiles : register(t2);    // champ compris
Texture2D<float4> Ancienne : register(t3);  // découpe d'avant
Texture2D<float>  Lum0 : register(t4);
Texture2D<float>  Lum1 : register(t5);

[numthreads(8, 8, 1)] void Decouper(uint3 i : SV_DispatchThreadID)
{
    if (any(i.xy * GROS >= Taille)) return; float2 x = (i.xy + .5) * GROS; float3 c = Vraie1.SampleLevel(Doux, x / Taille, 0).rgb; float l = Lum1.SampleLevel(Doux, x / Taille, 0); int2 t; Tuiles.GetDimensions(t.x, t.y); float2 g = x / (Echelle * PAS) - .5; int2 b = (int2)floor(g); float2 f = g - b;
    float4 v[4]; [unroll] for (int k = 0; k < 4; k++) v[k] = Tuiles.Load(int3(clamp(b + int2(k & 1, k >> 1), 0, t - 1), 0)); float4 moy = lerp(lerp(v[0], v[1], f.x), lerp(v[2], v[3], f.x), f.y); float2 cam = Camera(x, CamA, CamB); float fixe = Ancienne.Load(int3(i.xy, 0)).z, m = length(cam);
    float cout[7]; float2 q[7] = { moy.xy, v[0].xy, v[1].xy, v[2].xy, v[3].xy, cam, float2(0, 0) }; float w[6] = { moy.w, v[0].w, v[1].w, v[2].w, v[3].w, 1 }; float prix[7] = { 0, .004, .004, .004, .004, moy.z > 1 ? .005 : 0, 9 }; int mieux = 5; float bas = 1e9;
    // Loin de tout ce qui bouge, une seule question : le décor ou l'écran ?
    bool propre = max(max(v[0].z, v[1].z), max(v[2].z, v[3].z)) > 0; [unroll] for (k = 0; k < 7; k++) { cout[k] = 1; [branch] if (k >= 5 || propre) { float2 a = (x - q[k]) / Taille; float3 d = abs(c - Vraie0.SampleLevel(Doux, a, 0).rgb); bool dehors = any(a < 0) || any(a > 1); cout[k] = dehors ? .08 : (d.r + d.g + d.b) / 6 + .5 * abs(l - Lum0.SampleLevel(Doux, a, 0)); float e = min(cout[k], .045) + prix[k]; if (e < bas) { bas = e; mieux = k; } } }
    // Ne pas bouger n'est jamais un mouvement parmi d'autres : un point de personnage qui s'y tromperait resterait en arrière, seul. C'est une couche à part.
    // Un endroit que l'on n'avait jamais vu, ou qui vient d'entrer par le bord, ne ressemble à rien d'avant : c'est du décor
    float2 source = x - cam; bool entre = any(source < 0) || any(source > Taille), inconnu = bas > .04; if (inconnu || entre) mieux = 5;
    if (m > 1.5)
    {
        // S'il était caché derrière l'arme ou le compteur juste avant, il faut une ressemblance parfaite pour le croire immobile lui aussi
        bool frais = fixe <= .5 && Ancienne.Load(int3(clamp(source, 0, Taille - 1) / GROS, 0)).z > .5, pose = fixe > .5, pareil = cout[6] < (frais ? .008 : .02) && (pose || cout[5] > cout[6] + .012); float bouge = length(q[mieux]);
        // Posé sur l'écran : il ne bouge pas du tout alors que la caméra tourne. S'il bouge un peu, comme une arme que l'on porte ou quelqu'un que l'on suit du
        // regard, il faut le voir durer
        bool net = pareil && (pose ? cout[6] <= min(cout[mieux], .045) + .004 : !entre && (inconnu || bouge < .3 + .03 * m)), presque = pareil && !entre && bouge < .25 + .15 * m;
        // Un chiffre qui change : rien ne l'explique, mais il a exactement la couleur de ce qui est posé là
        [branch] if (!net && inconnu) { [loop] for (uint n = 0; n < 49; n++) { int2 o = (int2(n % 7, n / 7) - 3) * 4; float2 p = clamp(x + o, .5, Taille - .5); if (Ancienne.Load(int3(p / GROS, 0)).z > .5) { float3 e = abs(Vraie1.SampleLevel(Doux, p / Taille, 0).rgb - c); if (max(e.r, max(e.g, e.b)) < .03) { net = true; fixe = max(fixe, .4); break; } } } }
        fixe = net ? lerp(fixe, 1, .4) : presque ? lerp(fixe, 1, .1) : lerp(fixe, 0, cout[6] > bas + .015 ? .6 : .03);
    }
    Champ[i.xy] = float4(fixe > .5 ? 0 : q[mieux], fixe, w[mieux]);
}

// Vote entre voisins de même couleur : un point isolé qui part avec le mauvais groupe revient avec le sien. Lien : écart entre voisins
Texture2D<float4> Brute : register(t0);
[numthreads(8, 8, 1)] void Lisser(uint3 i : SV_DispatchThreadID)
{
    if (any(i.xy * GROS >= Taille)) return; int2 m = (int2)((Taille - 1) / GROS); float4 v[9]; float p[9]; int3 q[9]; int k, j, pas = (int)Lien; bool uni = true;
    // Le grand tour n'est utile qu'autour de ce qui bouge tout seul
    [branch] if (pas > 3) { int2 t; Tuiles.GetDimensions(t.x, t.y); if (Tuiles.Load(int3(clamp((int2)(i.xy * GROS / (Echelle * PAS)), 0, t - 1), 0)).z <= 1) { Champ[i.xy] = Brute.Load(int3(i.xy, 0)); return; } }
    [unroll] for (k = 0; k < 9; k++) { q[k] = int3(clamp((int2)i.xy + int2(k % 3 - 1, k / 3 - 1) * pas, 0, m), 0); v[k] = Brute.Load(q[k]); }
    // Presque partout, tout le monde est d'accord : rien à compter
    [unroll] for (k = 0; k < 9; k++) { float2 e = v[k].xy - v[4].xy; uni = uni && dot(e, e) < 1.5 && (v[k].z > .5) == (v[4].z > .5); } [branch] if (uni) { Champ[i.xy] = v[4]; return; }
    float3 c = Vraie1.SampleLevel(Doux, (i.xy + .5) * GROS / Taille, 0).rgb; [unroll] for (k = 0; k < 9; k++) { float3 d = abs(Vraie1.SampleLevel(Doux, (q[k].xy + .5) * GROS / Taille, 0).rgb - c); p[k] = 1 / (1 + 14 * (d.r + d.g + d.b)); }
    float mieux = -1; int b = 4; [unroll] for (k = 0; k < 9; k++) { float voix = k == 4 ? .6 : 0; [unroll] for (j = 0; j < 9; j++) { float2 e = v[k].xy - v[j].xy; voix += dot(e, e) < 1.5 && (v[k].z > .5) == (v[j].z > .5) ? p[j] : 0; } if (voix > mieux) { mieux = voix; b = k; } }
    // Au dernier passage, le liseré autour de l'arme et des compteurs est repéré (confiance négative) : c'est un mélange, il ne doit pas voyager
    float z = (v[4].z > .5) == (v[b].z > .5) ? v[4].z : v[b].z, bord = 0; [unroll] for (k = 0; k < 9; k++) bord += v[k].z > .5; Champ[i.xy] = float4(v[b].xy, z, pas == 1 && z <= .5 && bord > 1 ? -1 : v[b].w);
}

// ---------------- peinture de l'instant voulu
Texture2D<float4> Derniere : register(t0);
Texture2D<float4> Decoupe  : register(t1);
Texture2D<float4> Etendue  : register(t2);
float4 Plein(uint i : SV_VertexID) : SV_Position { return float4(i == 2 ? 3 : -1, i == 1 ? 3 : -1, 0, 1); }

/// Où va, à l'instant affiché, un point qui avait le mouvement v : là où va le décor, plus ce qu'il fait de lui-même.
float2 Deplacer(float2 y, float2 v, float w) { return Camera(y, PreA, PreB) + (v - Camera(y, CamA, CamB)) * (Avance * w); }
bool Proche(float2 a, float2 b) { return length(a - b) < .8 + .14 * length(b); }
float2 Miroir(float2 x) { return Taille - abs(Taille - abs(x)); }
float4 Lire(float2 x) { float4 q = Decoupe.Load(int3(clamp(Miroir(x), 0, Taille - 1) / GROS, 0)); if (q.w < 0) q.z = 1; return q; }

/// Quel point de la dernière image atterrit ici ? On part d'un mouvement supposé et on corrige avec celui du point trouvé. « rate » : à combien de points
/// du but il tombe. Une jambe qui pivote a un mouvement différent en chaque point : seul l'endroit où l'on tombe compte, pas la ressemblance des mouvements.
void Suivre(float2 y, float4 q, inout float2 mieux, inout float4 qui, inout float rate)
{
    [unroll] for (int k = 0; k < 3; k++) { float2 x = y - Deplacer(y, q.xy, q.w); float4 n = Lire(x); if (n.z > .5) return; float r = length(y - x - Deplacer(y, n.xy, n.w)); if (r < rate) { rate = r; mieux = x; qui = n; } if (r < .3) return; q = n; }
}
/// Premier temps : d'où vient chaque point affiché. Sortie : xy chemin jusqu'à sa source, z 1 s'il est posé sur l'écran.
float4 Viser(float4 pos : SV_Position) : SV_Target
{
    float2 y = pos.xy; float4 ici = Lire(y); if (ici.z > .5) return float4(0, 0, 1, 0);
    float2 g = Camera(y, CamA, CamB), fond = Camera(y, PreA, PreB), x = y - fond, xd = x; float4 q = ici, d = 0; float rate = 1e6, rd = 1e6; Suivre(y, ici, x, q, rate);
    // Quelque chose qui bouge tout seul arrive-t-il ici ? Il passe devant
    int2 t; Etendue.GetDimensions(t.x, t.y); float4 devant = Etendue.Load(int3(clamp((int2)(y / (Echelle * PAS)), 0, t - 1), 0));
    [branch] if (devant.z > 1)
    {
        Suivre(y, devant, xd, d, rd); float propre = length(d.xy - g), deja = length(q.xy - g); if (rd < 1 && propre > 1 && (rate > 1 || propre > deja + .5)) return float4(xd - y, 0, 0);
        if (rd < rate) { rate = rd; x = xd; q = d; }
        // Rien ne tombe juste : on repart du mouvement de points un peu plus loin
        [branch] if (rate > 1) { [unroll] for (int s = 0; s < 4; s++) { float4 n = Lire(y - fond + float2(s == 0 ? 7 : s == 1 ? -7 : 0, s == 2 ? 7 : s == 3 ? -7 : 0)); if (n.z < .5) Suivre(y, n, x, q, rate); } }
    }
    // Tomber à côté est permis dans la limite d'un tiers du chemin fait par ce qui bouge : mieux vaut un membre un peu étiré qu'un trou
    if (rate < max(1, .35 * length(q.xy - g) * Avance)) return float4(x - y, 0, 0);
    // Un endroit découvert, que cachait un personnage ou l'arme : on y reflète le décor qui commence juste à côté
    float2 xb = y - fond; float4 b = Lire(xb); if (b.z < .5 && Proche(b.xy, g)) return float4(-fond, 0, 0);
    float2 sens = b.z > .5 ? fond : g - b.xy; float n = length(sens); if (n > .3)
    {
        sens /= n; float pas = max(1, ((b.z > .5 ? n : n * max(Avance, .3)) + 2) / 10); [loop] for (int k = 1; k <= 11; k++) { float2 h = xb + sens * pas * k; float4 v = Lire(h); if (v.z < .5 && Proche(v.xy, g)) { float2 r = h + sens * (pas * k + 1); v = Lire(r); return float4((v.z < .5 && Proche(v.xy, g) ? r : h + sens) - y, 0, 0); } }
    }
    return float4(q.z > .5 ? 0 : x - y, 0, 0);
}

/// Lecture nette entre les points. Au-delà du bord, l'image se reflète : bien moins visible qu'une traînée. Sans la netteté, l'image deviendrait floue une fois sur trois et semblerait vibrer.
float3 Net(float2 x)
{
    x = Miroir(x); float2 p = clamp(x, .5, Taille - .5) - .5, b = floor(p), f = p - b; if (dot(f, f) < 1e-4) return Derniere.Load(int3(b, 0)).rgb; float2 w0 = f * (-.5 + f * (1 - .5 * f)), w1 = 1 + f * f * (-2.5 + 1.5 * f), w2 = f * (.5 + f * (2 - 1.5 * f)), w3 = f * f * (-.5 + .5 * f), w12 = w1 + w2, t0 = (b - .5) / Taille, t3 = (b + 2.5) / Taille, t12 = (b + .5 + w2 / w12) / Taille;
    float3 s = Derniere.SampleLevel(Doux, float2(t12.x, t0.y), 0).rgb * (w12.x * w0.y) + Derniere.SampleLevel(Doux, float2(t0.x, t12.y), 0).rgb * (w0.x * w12.y) + Derniere.SampleLevel(Doux, t12, 0).rgb * (w12.x * w12.y) + Derniere.SampleLevel(Doux, float2(t3.x, t12.y), 0).rgb * (w3.x * w12.y) + Derniere.SampleLevel(Doux, float2(t12.x, t3.y), 0).rgb * (w12.x * w3.y);
    return saturate(s / (w12.x * w0.y + w0.x * w12.y + w12.x * w12.y + w3.x * w12.y + w12.x * w3.y));
}

/// Deuxième temps : le point est lu là où il a été trouvé, sauf si presque aucun de ses voisins ne vient du même endroit. Il s'est alors trompé et suit
/// la majorité : un point isolé ne peut plus apparaître sur un visage ou sur une jambe.
Texture2D<float4> Chemins : register(t1);
float4 Peindre(float4 pos : SV_Position) : SV_Target
{
    int2 p = (int2)pos.xy, m = (int2)Taille - 1; float4 c[9]; int k; [unroll] for (k = 0; k < 9; k++) { c[k] = Chemins.Load(int3(clamp(p + int2(k % 3 - 1, k / 3 - 1), 0, m), 0)); } float4 a = c[4]; if (a.z > .5) return float4(Derniere.Load(int3(p, 0)).rgb, 1);
    int accord = 0; [unroll] for (k = 0; k < 9; k++) { float2 e = c[k].xy - a.xy; accord += k != 4 && dot(e, e) < 2.5 && c[k].z < .5; }
    [branch] if (accord < 4) { int mieux = accord; [unroll] for (k = 0; k < 9; k++) if (k != 4 && c[k].z < .5) { int voix = 0; [unroll] for (int j = 0; j < 9; j++) { float2 e = c[k].xy - c[j].xy; voix += j != k && dot(e, e) < 2.5 && c[j].z < .5; } if (voix > mieux) { mieux = voix; a = c[k]; } } }
    return float4(Net(pos.xy + a.xy), 1);
}

// Copie simple, pour les vraies images
float4 Copier(float4 pos : SV_Position) : SV_Target { return float4(Derniere.Load(int3(pos.xy, 0)).rgb, 1); }
