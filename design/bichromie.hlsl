// Passe une image en deux tons (ombre, lumiere) sans perdre ses details. Force 0 rend l'image d'origine.
sampler2D src : register(s0);
float4 Ombre : register(c0);
float4 Clair : register(c1);
float4 Reglage : register(c2);   // x = force, y = eclat
float4 main(float2 uv : TEXCOORD) : COLOR
{
    float4 c = tex2D(src, uv);
    float l = dot(c.rgb, float3(.30, .59, .11));
    float3 m = lerp(Ombre.rgb, Clair.rgb, smoothstep(0, 1, l));
    float3 vif = Clair.rgb * (1 - l) * l * .7;
    float3 d = lerp(m + vif * float3(1, .25, .28), 1, saturate(l * 2.2 - 1.45));
    return float4(lerp(c.rgb, d, Reglage.x) * Reglage.y, c.a);
}
