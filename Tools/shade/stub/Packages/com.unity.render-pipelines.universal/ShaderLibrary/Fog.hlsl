#ifndef SHADE_FOG
#define SHADE_FOG
float ComputeFogFactor(float z) { return 1.0; }
half3 MixFog(half3 c, float f) { return c; }
half3 MixFogColor(half3 c, half3 fog, float f) { return c; }
#endif
