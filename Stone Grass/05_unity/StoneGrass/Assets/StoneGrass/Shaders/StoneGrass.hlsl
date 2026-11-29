// Shared HLSL for StoneGrass/Basic and StoneGrass/Instanced (URP).
// Reproduces the three.js look of the prototype: MeshBasicMaterial (unlit) and MeshLambertMaterial with the SAME lights:
//   HemisphereLight(sky white, ground 0x6a7a55, intensity 1.55) + DirectionalLight(white, intensity 1.5, from (-6, 14, -4) in three
//   space = (-6, 14, +4) in gameplay/Unity space), non-legacy units of three r170: out = albedo * (hemi + sun * NdotL) / PI.
// The project runs in Gamma colour space (like the web build), so the shader does the linear maths itself: every colour that
// is an sRGB value (hex colours, textures) is decoded to linear, multiplied, lit, and encoded back to sRGB at the end.
#ifndef STONEGRASS_HLSL
#define STONEGRASS_HLSL
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

CBUFFER_START(UnityPerMaterial)
    half4 _Color;      // sRGB value (hex colour)
    half _Lit;         // 1 = MeshLambertMaterial, 0 = MeshBasicMaterial
    half _VCMode;      // 0 = no vertex colour, 1 = linear (GLB COLOR_0), 2 = sRGB (particle start colour, with alpha)
    half _UseTex;
    half _UseCols;     // Instanced only: colour stored in the last matrix row
    float _Base;       // Instanced only (float: half cannot hold an index up to 18432): first instance of the drawn range
CBUFFER_END

static const float3 SG_SUN_DIR = float3(-0.37929, 0.88502, 0.25286); // normalize(-6, 14, 4)
static const float3 SG_GROUND = float3(0.4157, 0.4784, 0.3333);      // 0x6a7a55 as sRGB 0..1 (decoded below)

half3 SG_Shade(half3 albedoLin, float3 nrmWS)
{
    float3 n = normalize(nrmWS);
    float3 ground = SRGBToLinear(SG_GROUND);
    float3 hemi = lerp(ground, float3(1, 1, 1), 0.5 * n.y + 0.5) * 1.55;
    float sun = max(dot(n, SG_SUN_DIR), 0.0) * 1.5;
    return albedoLin * (hemi + sun) * (1.0 / PI);
}

half4 SG_Frag(float4 vcol, float2 uv, float3 nrmWS)
{
    half3 albedo = SRGBToLinear(_Color.rgb); half a = _Color.a;
    if (_UseTex > 0.5) { half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv); albedo *= SRGBToLinear(t.rgb); a *= t.a; }
    if (_VCMode > 1.5) { albedo *= SRGBToLinear(vcol.rgb); a *= vcol.a; }
    else if (_VCMode > 0.5) albedo *= vcol.rgb;
    if (_Lit > 0.5) albedo = SG_Shade(albedo, nrmWS);
    return half4(LinearToSRGB(saturate(albedo)), a);
}
#endif
