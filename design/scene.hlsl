// Eclaire la planete : une vraie sphere, tournee et lue dans la carte, avec atmosphere, nuit et lever de soleil.
// fxc /T ps_3_0 /E main /O3 /Fo ..\src\Survolt.App\Assets\scene.ps scene.hlsl
sampler2D fond  : register(s0);
sampler2D carte : register(s1);
float4 Vue     : register(c0);   // centre x, centre y, rayon (en hauteurs d'ecran), largeur / hauteur
float4 Tour    : register(c1);   // longitude, latitude vue, decalage des nuages, hauteur en pixels
float4 Soleil  : register(c2);   // direction x y z, puissance
float4 Ombre   : register(c3);
float4 Milieu  : register(c4);
float4 Clair   : register(c5);
float4 Bord    : register(c6);   // couleur de l'atmosphere, a = etendue du halo
float4 Villes  : register(c7);

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float2 p = float2((uv.x * Vue.w - Vue.x), Vue.y - uv.y);
    float r = length(p) / Vue.z;
    float2 dir = p / (Vue.z * max(r, .0001));
    float3 S = Soleil.xyz;
    float puls = Soleil.w;

    // --- la sphere
    float z = sqrt(saturate(1 - r * r));
    float3 n = float3(p / Vue.z, z);
    float ca = cos(Tour.y), sa = sin(Tour.y);
    float3 m = float3(n.x, n.y * ca - n.z * sa, n.y * sa + n.z * ca);
    float2 g = float2(atan2(m.x, m.z) / 6.2831853 + Tour.x, .5 - asin(clamp(m.y, -1, 1)) / 3.1415927);
    float3 t = tex2Dlod(carte, float4(frac(g.x), g.y, 0, 0)).rgb;
    float nu = tex2Dlod(carte, float4(frac(g.x + Tour.z), g.y, 0, 0)).g;
    // l'ombre des nuages tombe a l'oppose du soleil
    float om = tex2Dlod(carte, float4(frac(g.x + Tour.z + S.x * .004), g.y - S.y * .004, 0, 0)).g;
    float relief = tex2Dlod(carte, float4(frac(g.x + S.x * .0012), g.y - S.y * .0012, 0, 0)).r;

    float d = dot(n, S);
    float jour = smoothstep(-.10, .42, d);
    float sol = t.r * (1 + (t.r - relief) * 2.4);
    float l = lerp(sol * (1 - om * .55), .97, nu * .93);
    float eau = saturate(1 - t.r * 6);
    float reflet = pow(saturate(dot(reflect(-S, n), float3(0, 0, 1))), 26) * eau * (1 - nu) * .5;
    l = saturate(l * (jour * 1.12) + reflet * jour);

    float3 c = lerp(Ombre.rgb, Milieu.rgb, saturate(l * 2.3));
    c = lerp(c, Clair.rgb, saturate(l * 1.75 - .62));
    // la nuit, les villes
    float nuit = 1 - smoothstep(-.16, .10, d);
    c += Villes.rgb * t.b * (1 - nu * .8) * nuit * Villes.a;
    // voile d'atmosphere sur le bord eclaire
    float f = pow(1 - z, 2.6);
    float bj = saturate(d * 1.25 + .34);
    c += Bord.rgb * f * bj * 1.05 * puls;
    c = lerp(c, Clair.rgb, saturate(pow(1 - z, 9) * bj * 1.1 * puls));

    // --- au-dela du bord : fine ligne vive puis halo
    float e = max(r - 1, 0);
    float lum = saturate(dot(dir, S.xy) * .8 + .28 + S.z * .3);
    float halo = (exp(-e * 95) * .95 + exp(-e * 17 / Bord.a) * .36 + exp(-e * 4.6 / Bord.a) * .13) * lum * lum;
    // la ou le soleil affleure
    float2 so = p / Vue.z - normalize(S.xy + .0001) * 1.0;
    float pres = saturate(.55 - S.z) * puls;
    float eclat = exp(-dot(so, so) * 26) * .55 + exp(-dot(so, so) * 340) * 1.1;
    float3 air = (Bord.rgb * halo + lerp(Bord.rgb, Clair.rgb, .6) * eclat * pres * .8) * puls;

    float a = saturate((1 - r) * Vue.z * Tour.w + .5);
    float3 o = lerp(air, c + Clair.rgb * eclat * pres * .35, a);
    // une pincee de bruit : aucun degrade ne fait de marches
    float b = frac(sin(dot(uv, float2(12.9898, 78.233))) * 43758.5453) - .5;
    o = saturate(o + b * .011 * saturate(dot(o, 1) * 12));
    return float4(o, max(a, 0));
}
