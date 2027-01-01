// Shared by UZ/CarPaint and UZ/CarGlass.
#ifndef UZ_CAR_COMMON_INCLUDED
#define UZ_CAR_COMMON_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Assets/World/Shaders/UZLight.hlsl"

// Reflection of the street: one cube map sample on phones, the probe atlas on the clustered (PC) renderer.
half3 CarEnvironment(half3 r, half roughness, float3 positionWS, float4 positionCS)
{
#if USE_CLUSTER_LIGHT_LOOP
    return CalculateIrradianceFromReflectionProbes(r, positionWS, roughness, GetNormalizedScreenSpaceUV(positionCS));
#else
    half mip = PerceptualRoughnessToMipmapLevel(roughness);
    half4 e = half4(SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, r, mip));
    return DecodeHDREnvironment(e, unity_SpecCube0_HDR);
#endif
}

// Sun highlight, same maths as URP's DirectBRDFSpecular (cheap Cook-Torrance), clamped for half precision.
half CarSpecular(half3 n, half3 l, half3 v, half perceptualRoughness)
{
    float3 h = SafeNormalize(float3(l) + float3(v));
    float nh = saturate(dot(float3(n), h));
    half lh = half(saturate(dot(float3(l), h)));
    half r = max(perceptualRoughness * perceptualRoughness, HALF_MIN_SQRT);
    float r2 = r * r;
    float d = nh * nh * (r2 - 1.0) + 1.00001;
    half s = half(r2 / ((d * d) * max(0.1h, lh * lh) * (r * 4.0h + 2.0h)));
    return min(s, 60.0h);
}

/// By night a car stands in the light of street lamps and of the player's headlights. inside = the cabin, which gets little of it.
half3 CarNight(float3 p, half3 n, half inside)
{
    half3 c = 0.0h;
    if (_UzNight.x > 0.0)
    {
        c = UzLamps(p, n) * (1.0h - 0.75h * inside);
        if (_UzBeamColor.a > 0.0h) c += UzBeam(p, n) * (1.0h - 0.7h * inside);
    }
    return c;
}

/// The shade of the houses beyond the sharp shadows near the player.
half CarSunlit(float3 p)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    return UzSunlit(p, GetMainLightShadowFade(p));
#else
    return UzSunlit(p, 1.0h);
#endif
}

float4 CarShadowCoord(float3 positionWS)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE) || defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    return TransformWorldToShadowCoord(positionWS);
#else
    return float4(0, 0, 0, 0);
#endif
}
#endif
