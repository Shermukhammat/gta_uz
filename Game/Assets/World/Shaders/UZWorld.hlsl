// Shared parts of the city ground, water and sky shaders.
#ifndef UZ_WORLD_INCLUDED
#define UZ_WORLD_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Assets/World/Shaders/UZLight.hlsl"

/// One cascade: shadow position per vertex, more: per pixel.
#if defined(_MAIN_LIGHT_SHADOWS) && !defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    #define UZ_VERTEX_SHADOW 1
#endif

/// Realtime sun shadow near the player. fade = 1 where the realtime shadow ends.
half UzShadow(float4 coord, float3 positionWS, out half fade)
{
#if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
    #if !defined(UZ_VERTEX_SHADOW)
        coord = TransformWorldToShadowCoord(positionWS);
    #endif
    fade = GetMainLightShadowFade(positionWS);
    return MainLightRealtimeShadow(coord);
#else
    fade = 1.0h;
    return 1.0h;
#endif
}
#endif
