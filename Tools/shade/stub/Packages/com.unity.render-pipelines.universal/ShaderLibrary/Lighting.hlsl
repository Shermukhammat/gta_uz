#ifndef SHADE_LIGHTING
#define SHADE_LIGHTING
SAMPLER_CMP(sampler_LinearClampCompare);
struct Light { half3 direction; half3 color; half distanceAttenuation; half shadowAttenuation; };
Light GetMainLight() { Light l; l.direction = _Sun.xyz; l.color = _SunColor.rgb; l.distanceAttenuation = 1.0; l.shadowAttenuation = 1.0; return l; }
// one picture of shadows around the camera (city.js), four soft samples like on a phone
#if defined(_MAIN_LIGHT_SHADOWS)
Texture2D _ShadowMap; SamplerState sampler_ShadowMap;
float4 TransformWorldToShadowCoord(float3 p) { return mul(_ShadowVP, float4(p, 1.0)); }
half MainLightRealtimeShadow(float4 c)
{
    if (_ShadowInfo.x < 0.5 || any(c.xyz < 0.0) || any(c.xyz > 1.0)) return 1.0h;
    float s = 0.0, e = _ShadowInfo.z;
    for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) s += _ShadowMap.SampleLevel(sampler_ShadowMap, c.xy + float2(x, y) * e, 0).r > c.z - 0.0006 ? 1.0 : 0.0;
    return half(1.0 - (1.0 - s / 9.0) * _ShadowInfo.w);
}
#else
float4 TransformWorldToShadowCoord(float3 p) { return float4(p, 1.0); }
half MainLightRealtimeShadow(float4 c) { return 1.0h; }
#endif
half GetMainLightShadowFade(float3 p) { float d = length(p - _Eye.xyz), e = max(_ShadowInfo.y, 0.01); return half(saturate((d * d / (e * e) - 0.8) * 5.0)); }
Light GetMainLight(float4 shadowCoord) { Light l = GetMainLight(); l.shadowAttenuation = MainLightRealtimeShadow(shadowCoord); return l; }
Light GetMainLight(float4 shadowCoord, float3 p, half4 mask) { Light l = GetMainLight(); l.shadowAttenuation = lerp(MainLightRealtimeShadow(shadowCoord), 1.0h, GetMainLightShadowFade(p)); return l; }
half3 SampleSH(half3 n)
{
    if (_Equator.w < 0.5) return lerp(_Below.rgb, _Sky.rgb, n.y * 0.5 + 0.5);
    float u = n.y; return _Equator.rgb * (1.0 - u * u) + (u > 0.0 ? _Sky.rgb : _Below.rgb) * u * u;
}
// a street: grey road, a row of houses at the horizon, bright sky
half4 ShadeStreet(float3 r, float lod)
{
    float soft = 0.02 + 0.09 * lod, houses = 0.14 + 0.08 * sin(atan2(r.x, r.z) * 7.0) * sin(atan2(r.x, r.z) * 3.0 + 1.0);
    float3 sky = lerp(float3(0.95, 0.97, 1.0), float3(0.34, 0.52, 0.85), saturate(r.y * 1.4)), road = float3(0.27, 0.26, 0.25), wall = float3(0.42, 0.38, 0.33);
    float3 c = lerp(road, wall, smoothstep(-soft, soft, r.y)); c = lerp(c, sky * 1.15, smoothstep(houses - soft, houses + soft, r.y));
    if (_Mirror.w > 0.5) c *= _Mirror.rgb;
    return half4(c, 1.0);
}
#define unity_SpecCube0 0
#define samplerunity_SpecCube0 0
#define unity_SpecCube0_HDR float4(1, 1, 0, 0)
#define TEXTURECUBE(t) TextureCube t
#define SAMPLE_TEXTURECUBE_LOD(t, s, r, l) ShadeStreet(r, l)
half3 DecodeHDREnvironment(half4 e, half4 d) { return e.rgb; }
half PerceptualRoughnessToMipmapLevel(half r) { return r * (1.7 - 0.7 * r) * 6.0; }
half3 CalculateIrradianceFromReflectionProbes(half3 r, float3 p, half rough, float2 uv) { return ShadeStreet(r, PerceptualRoughnessToMipmapLevel(rough)).rgb; }
float3 ApplyShadowBias(float3 p, float3 n, float3 l) { return p; }
float4 ApplyShadowClamping(float4 p) { return p; }
#endif
