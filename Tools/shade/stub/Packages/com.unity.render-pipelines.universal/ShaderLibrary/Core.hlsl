// Stand-in for the parts of URP's shader library that the shaders of the game use, so that Tools/shade can draw them without Unity.
// Only the names are the same: light, sky and fog are simple formulas.
#ifndef SHADE_CORE
#define SHADE_CORE
#define CBUFFER_START(n) cbuffer n {
#define CBUFFER_END };
#define TEXTURE2D(t) Texture2D t
#define SAMPLER(s) SamplerState s
#define SAMPLE_TEXTURE2D(t, s, uv) t.Sample(s, uv)
#define SAMPLE_TEXTURE2D_LOD(t, s, uv, l) t.SampleLevel(s, uv, l)
#define SAMPLE_TEXTURE2D_GRAD(t, s, uv, dx, dy) t.SampleGrad(s, uv, dx, dy)
#define UNITY_BRANCH [branch]
#define UNITY_LOOP [loop]
#define FRONT_FACE_TYPE bool
#define FRONT_FACE_SEMANTIC SV_IsFrontFace
#define IS_FRONT_VFACE(v, a, b) ((v) ? (a) : (b))
#define HALF_MIN_SQRT 0.0078125
#define PI 3.14159265
cbuffer Shade
{
    float4x4 _M;
    float4x4 _VP;
    float4 _Eye;            // place of the camera
    float4 _Sun;            // towards the sun
    float4 _SunColor;
    float4 _Sky;            // light from above
    float4 _Ground;         // light from below
    float4 unity_FogColor;
    float4 _TimeOfStub;
};
#define _WorldSpaceCameraPos _Eye.xyz
#define _Time _TimeOfStub
float4x4 GetObjectToWorldMatrix() { return _M; }
float3 TransformObjectToWorld(float3 p) { return mul(_M, float4(p, 1.0)).xyz; }
float3 TransformObjectToWorldDir(float3 d) { return normalize(mul((float3x3)_M, d)); }
float3 TransformObjectToWorldNormal(float3 n) { return normalize(mul((float3x3)_M, n)); }
float4 TransformWorldToHClip(float3 p) { return mul(_VP, float4(p, 1.0)); }
float4 TransformObjectToHClip(float3 p) { return TransformWorldToHClip(TransformObjectToWorld(p)); }
float3 GetWorldSpaceNormalizeViewDir(float3 p) { return normalize(_Eye.xyz - p); }
float3 SafeNormalize(float3 v) { return v / sqrt(max(1e-12, dot(v, v))); }
half3 NormalizeNormalPerPixel(half3 n) { return normalize(n); }
float2 GetNormalizedScreenSpaceUV(float4 p) { return p.xy; }
#endif
