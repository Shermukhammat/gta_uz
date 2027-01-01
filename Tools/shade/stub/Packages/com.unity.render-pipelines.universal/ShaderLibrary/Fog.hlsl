#ifndef SHADE_FOG
#define SHADE_FOG
// exponential squared like the game's; no fog where _Clip is not set
float ComputeFogFactor(float z) { return _Clip.z > 0.0 ? _Clip.z * (z - _Clip.y) / _Clip.x : 0.0; }
half ShadeFog(float f) { return saturate(exp(-f * f)); }
half3 MixFogColor(half3 c, half3 fog, float f) { return lerp(fog, c, ShadeFog(f)); }
half3 MixFog(half3 c, float f) { return MixFogColor(c, unity_FogColor.rgb, f); }
#endif
