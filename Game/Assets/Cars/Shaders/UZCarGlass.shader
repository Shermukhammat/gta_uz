// Car windows close to the camera (LOD0): dark tint, strong reflection at flat angles. Far cars use opaque glass in UZ/CarPaint.
Shader "UZ/CarGlass"
{
    Properties
    {
        _Tint ("Tint, alpha = darkness", Color) = (0.012, 0.018, 0.020, 0.62)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.97
        _Reflect ("Reflection strength", Range(0, 3)) = 1.5
        [HideInInspector] _Char ("Burnt", Float) = 0
        [HideInInspector] _Dent0 ("Dent 0: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push0 ("Dent 0: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent1 ("Dent 1: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push1 ("Dent 1: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent2 ("Dent 2: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push2 ("Dent 2: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent3 ("Dent 3: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push3 ("Dent 3: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent4 ("Dent 4: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push4 ("Dent 4: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent5 ("Dent 5: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push5 ("Dent 5: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Gone ("Windows that are gone, sum of 2^part", Float) = 16384
        [HideInInspector] _Fold ("Not used by glass", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dead ("Not used by glass", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Crack ("Cracks of the windscreen: where they start, how far they go", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Cull ("2 = from outside only, 0 = the driver sees the cracks too", Float) = 2
        [HideInInspector] _Back ("1 = the back is glass too (window of an opened lid)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "UZCarCommon.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Smoothness;
                half _Reflect;
                half _Char;
                half _Cull;
                half _Back;
                half4 _Dead;
                float _Gone;
                float4 _Fold;
                float4 _Crack;
                float4 _Dent0, _Dent1, _Dent2, _Dent3, _Dent4, _Dent5;
                float4 _Push0, _Push1, _Push2, _Push3, _Push4, _Push5;
            CBUFFER_END
            #include "UZCarDent.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionWS : TEXCOORD0;     // w = fog
                half3  normalWS   : TEXCOORD1;
                half3  ambient    : TEXCOORD2;
                float4 place      : TEXCOORD3;     // where on the car, w = 1 on the windscreen
            };

            float Hash(float k) { return frac(sin(k * 12.9898) * 43.7585); }

            // A spider's web in the windscreen: fine spokes from the place of the hit, pieces of rings between them, crushed glass in the middle.
            half Cracks(float3 at)
            {
                float3 r = at - _Crack.xyz; float2 q = float2(r.x, (r.y - r.z) * 0.72); float d = length(q) + 1e-4;
                float a = atan2(q.y, q.x) * (19.0 / 6.28319) + 9.5, k = floor(a), h = Hash(k + 1.0), wide = d * (6.28319 / 19.0), px = fwidth(d) + 1e-5;
                float spoke = abs(a - k - 0.3 - 0.4 * h - 0.10 * sin(d * 19.0 + k * 1.7) - 0.04 * sin(d * 53.0 + k * 3.1)) * wide, far = _Crack.w * (0.35 + 0.75 * h);
                float s = (1.0 - smoothstep(px * 0.1, px * 0.8 + 0.0007, spoke)) * step(d, far) * (1.0 - 0.6 * d / far);
                float ring = log2(d * 40.0 + 1.0) * 3.0 + h, part = floor(ring), rd = abs(ring - part - 0.5) * (d + 0.025) * 0.231;
                float c = (1.0 - smoothstep(px * 0.1, px * 0.8 + 0.0006, rd)) * step(0.3, Hash(k * 7.0 + part)) * step(d, _Crack.w * 0.6) * (1.0 - 0.8 * d / _Crack.w);
                float frost = smoothstep(0.11, 0.02, d) * (0.45 + 0.4 * Hash(floor(at.x * 130.0) + 31.0 * floor(at.y * 130.0))) + 0.16 * saturate(1.0 - d / (0.5 * _Crack.w));
                return half(saturate(max(max(s, c), frost)));
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float part = CarPart(v.color.a);
                CarDent(v.positionOS.xyz, v.normalOS, part);
                o.place = float4(v.positionOS.xyz, step(abs(part - 9.0), 0.5));
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.positionWS = float4(p, ComputeFogFactor(o.positionCS.z));
                o.normalWS = half3(TransformObjectToWorldNormal(v.normalOS));
                o.ambient = SampleSH(o.normalWS) + CarNight(p, o.normalWS, 0.0h);
                if (CarGone(part)) o.positionCS = CarNowhere();
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                half crack = 0.0h;
                if (_Crack.w > 0.0) crack = Cracks(i.place.xyz) * half(step(0.5, i.place.w));
                half side = IS_FRONT_VFACE(face, 1.0h, -1.0h);
                if (side < 0.0h && _Back < 0.5h) { half3 white = (i.ambient + 0.25h) * 0.75h * crack; return half4(white, crack * 0.85h); }      // seen by the driver: only the cracks
                half3 n = normalize(i.normalWS) * side, v = half3(GetWorldSpaceNormalizeViewDir(i.positionWS.xyz));
                half nv = saturate(dot(n, v)), f = 1.0h - nv; f = f * f * f * f * f;
                half fres = 0.045h + 0.955h * f;
                Light sun = GetMainLight();
                half3 r = reflect(-v, n), env = UzMirror(CarEnvironment(r, 1.0h - _Smoothness, i.positionWS.xyz, i.positionCS));
                if (_UzNight.y > 0.0) env += UzLampMirror(i.positionWS.xyz, r, 0.0h);
                half3 shine = env * (fres * _Reflect) + sun.color * (CarSpecular(n, sun.direction, v, 0.10h) * fres * saturate(dot(n, sun.direction)));
                half a = saturate(_Tint.a + (1.0h - _Tint.a) * fres);
                half3 color = _Tint.rgb * _Tint.a * (i.ambient + sun.color * 0.3h) + shine;
                color = lerp(color, (i.ambient + sun.color * 0.35h) * 0.8h, crack * 0.75h); a = lerp(a, 0.95h, crack);
                color = MixFogColor(color, unity_FogColor.rgb * a, i.positionWS.w);
                a = lerp(a, 0.93h, _Char); color *= 1.0h - 0.9h * _Char;                 // soot
                return half4(color, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
