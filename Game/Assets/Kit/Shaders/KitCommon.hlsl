// Shared parts of the city kit shaders: sun, ambient light, sky reflection, shadow pass helpers.
#ifndef UZ_KIT_COMMON
#define UZ_KIT_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Assets/World/Shaders/UZLight.hlsl"

/// Shadow map position: per vertex with one cascade, per pixel with more.
#if defined(_MAIN_LIGHT_SHADOWS) && !defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    #define KIT_VERTEX_SHADOW 1
#endif

half KitSunShadow(float4 shadowCoord, float3 positionWS)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    #if !defined(KIT_VERTEX_SHADOW)
        shadowCoord = TransformWorldToShadowCoord(positionWS);
    #endif
    half s = MainLightRealtimeShadow(shadowCoord);
    return lerp(s, 1.0h, GetMainLightShadowFade(positionWS));
#else
    return 1.0h;
#endif
}

/// Sky seen in glass. Low rays meet the houses across the street instead of the sky.
half3 KitSky(half3 r, float3 positionWS, half lod, half3 ambient)
{
    half4 e = SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, r, lod);
    half3 sky = UzMirror(DecodeHDREnvironment(e, unity_SpecCube0_HDR));
    half open = saturate(((half)positionWS.y + r.y * 34.0h - 5.0h) * 0.09h);
    return lerp(ambient * 0.42h, sky, open);
}

/// Sun glint on smooth surfaces (short form of GGX, as in URP).
half KitGlint(half3 n, half3 l, half3 v, half smoothness)
{
    float3 h = SafeNormalize(float3(l) + float3(v));
    float nh = saturate(dot(float3(n), h)); half lh = half(saturate(dot(float3(l), h)));
    float rough = max(1.0 - smoothness, 0.045); rough *= rough; float r2 = rough * rough;
    float d = nh * nh * (r2 - 1.0) + 1.00001;
    return half(min(r2 / ((d * d) * max(0.1, lh * lh) * (rough * 4.0 + 2.0)), 60.0));
}

float3 _LightDirection;
float4 KitShadowClip(float3 positionWS, float3 normalWS)
{
    float4 p = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
#if UNITY_REVERSED_Z
    p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
#else
    p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
#endif
    return p;
}
#endif
