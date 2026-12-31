#ifndef SHADE_LIGHTING
#define SHADE_LIGHTING
struct Light { half3 direction; half3 color; half distanceAttenuation; half shadowAttenuation; };
Light GetMainLight() { Light l; l.direction = _Sun.xyz; l.color = _SunColor.rgb; l.distanceAttenuation = 1.0; l.shadowAttenuation = 1.0; return l; }
Light GetMainLight(float4 shadowCoord) { return GetMainLight(); }
Light GetMainLight(float4 shadowCoord, float3 p, half4 mask) { return GetMainLight(); }
float4 TransformWorldToShadowCoord(float3 p) { return float4(p, 1.0); }
half3 SampleSH(half3 n) { return lerp(_Ground.rgb, _Sky.rgb, n.y * 0.5 + 0.5); }
// a street: grey road, a row of houses at the horizon, bright sky
half4 ShadeStreet(float3 r, float lod)
{
    float soft = 0.02 + 0.09 * lod, houses = 0.14 + 0.08 * sin(atan2(r.x, r.z) * 7.0) * sin(atan2(r.x, r.z) * 3.0 + 1.0);
    float3 sky = lerp(float3(0.95, 0.97, 1.0), float3(0.34, 0.52, 0.85), saturate(r.y * 1.4)), road = float3(0.27, 0.26, 0.25), wall = float3(0.42, 0.38, 0.33);
    float3 c = lerp(road, wall, smoothstep(-soft, soft, r.y)); c = lerp(c, sky * 1.15, smoothstep(houses - soft, houses + soft, r.y));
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
