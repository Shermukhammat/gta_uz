// Stand-in for the parts of URP's shader library that the shaders of the game use, so that Tools/shade can draw them without Unity.
// Only the names are the same: light, sky and fog are simple formulas. Values that a tool does not set (bench.js) are 0 and mean "as before".
#ifndef SHADE_CORE
#define SHADE_CORE
#define CBUFFER_START(n) cbuffer n {
#define CBUFFER_END };
#define TEXTURE2D(t) Texture2D t
#define TEXTURE2D_ARRAY(t) Texture2DArray t
#define SAMPLER(s) SamplerState s
#define TEXTURE2D_SHADOW(t) Texture2D t
#define SAMPLER_CMP(s) SamplerComparisonState s
#define SAMPLE_TEXTURE2D_SHADOW(t, s, c) t.SampleCmpLevelZero(s, (c).xy, (c).z)
#define LOAD_TEXTURE2D(t, c) t.Load(int3(c, 0))
#define SAMPLE_TEXTURE2D(t, s, uv) t.Sample(s, uv)
#define SAMPLE_TEXTURE2D_LOD(t, s, uv, l) t.SampleLevel(s, uv, l)
#define SAMPLE_TEXTURE2D_BIAS(t, s, uv, b) t.SampleBias(s, uv, b)
#define SAMPLE_TEXTURE2D_GRAD(t, s, uv, dx, dy) t.SampleGrad(s, uv, dx, dy)
#define SAMPLE_TEXTURE2D_ARRAY(t, s, uv, i) t.Sample(s, float3(uv, i))
#define SAMPLE_TEXTURE2D_ARRAY_GRAD(t, s, uv, i, dx, dy) t.SampleGrad(s, float3(uv, i), dx, dy)
#define UNITY_BRANCH [branch]
#define UNITY_LOOP [loop]
#define UNITY_VERTEX_INPUT_INSTANCE_ID
#define UNITY_VERTEX_OUTPUT_STEREO
#define UNITY_SETUP_INSTANCE_ID(v)
#define UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o)
#define FRONT_FACE_TYPE bool
#define FRONT_FACE_SEMANTIC SV_IsFrontFace
#define IS_FRONT_VFACE(v, a, b) ((v) ? (a) : (b))
#define HALF_MIN_SQRT 0.0078125
#define PI 3.14159265
#define UNITY_NEAR_CLIP_VALUE (-1.0)
cbuffer Shade
{
    float4x4 _M;
    float4x4 _VP;
    float4 _Eye;            // place of the camera
    float4 _Sun;            // towards the sun
    float4 _SunColor;
    float4 _Sky;            // light from above
    float4 _Below;          // light from below
    float4 unity_FogColor;
    float4 _TimeOfStub;
    float4 _Equator;        // light from the side, w = 1: used
    float4 _Clip;           // z of the picture = x * distance + y; z = density of the fog, w = strength of the mirrored street + 1 (0 = 1)
    float4 _Mirror;         // colour of the mirrored street, w = 1: used
    float4x4 _ShadowVP;
    float4 _ShadowInfo;     // x = 1: there is a shadow picture, y = its end in metres, z = 1 / its size, w = how dark
    float4 _ScreenParams;
    float4x4 _P;
};
#define UNITY_MATRIX_M _M
#define UNITY_MATRIX_P _P
#define _WorldSpaceCameraPos _Eye.xyz
#define _Time _TimeOfStub
#define _MainLightPosition _Sun
#define _MainLightColor _SunColor
float4x4 GetObjectToWorldMatrix() { return _M; }
float3 TransformObjectToWorld(float3 p) { return mul(_M, float4(p, 1.0)).xyz; }
half GetOddNegativeScale() { return 1.0h; }
float3 TransformObjectToWorldDir(float3 d) { return normalize(mul((float3x3)_M, d)); }
float3 TransformObjectToWorldNormal(float3 n) { return normalize(mul((float3x3)_M, n)); }
float4 TransformWorldToHClip(float3 p) { return mul(_VP, float4(p, 1.0)); }
float4 TransformObjectToHClip(float3 p) { return TransformWorldToHClip(TransformObjectToWorld(p)); }
float3 GetWorldSpaceNormalizeViewDir(float3 p) { return normalize(_Eye.xyz - p); }
float3 GetWorldSpaceViewDir(float3 p) { return _Eye.xyz - p; }
float3 SafeNormalize(float3 v) { return v / sqrt(max(1e-12, dot(v, v))); }
half3 NormalizeNormalPerPixel(half3 n) { return normalize(n); }
float2 GetNormalizedScreenSpaceUV(float4 p) { return p.xy; }
#include "Fog.hlsl"
#endif
