// Everything on a car except the near glass, in one material and one forward pass.
//   _BaseMap  RGB colour, the paint area is white
//   _MaskMap  R paint, G metal, B lamp glow, A smoothness
//   vertex colour  R ambient occlusion, G road dust, B lamp code (code * 16 + 8, see carlib.LAMP), A unused
//   _LampsA   head, high, tail, brake     _LampsB  reverse, left, right      (set by CarRig)
Shader "UZ/CarPaint"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("Colour (paint area white)", 2D) = "white" {}
        [NoScaleOffset] _MaskMap ("R paint, G metal, B lamp, A smoothness", 2D) = "black" {}
        [MainColor] _PaintColor ("Paint", Color) = (0.86, 0.87, 0.86, 1)
        _Reflect ("Reflection strength", Range(0, 3)) = 1.35
        _Horizon ("Horizon highlight", Range(0, 1)) = 0.25
        _Flake ("Metallic look of dark and silver paint", Range(0, 1)) = 0.55
        _DirtColor ("Road dust", Color) = (0.47, 0.42, 0.35, 1)
        _Dirt ("Dust amount", Range(0, 1)) = 0.22
        _Fill ("Sky light (cabin: more than 1, eyes get used to the shade)", Range(0, 4)) = 1
        _LampsA ("Lamps: head, high, tail, brake", Vector) = (0, 0, 0, 0)
        _LampsB ("Lamps: reverse, left, right", Vector) = (0, 0, 0, 0)
        _LampPower ("Lamp brightness", Range(0, 12)) = 4.5
        _Glow ("Cabin: dials and screens shine in their own colour", Range(0, 3)) = 0
        [HideInInspector] _Cull ("Back faces: 2 not drawn, 0 drawn dark (the driver's view)", Float) = 2
        _Plate ("Number plate", Float) = 0
        _PlateCells ("Plate cell: u, v, columns, rows", Vector) = (0, 0, 1, 1)
        [HideInInspector] _Char ("Burnt", Float) = 0
        [HideInInspector] _Dent0 ("Dent 0: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push0 ("Dent 0: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent1 ("Dent 1: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push1 ("Dent 1: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent2 ("Dent 2: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push2 ("Dent 2: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent3 ("Dent 3: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push3 ("Dent 3: push", Vector) = (0, 0, 0, 0)
    }

    HLSLINCLUDE
    #include "UZCarCommon.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _PaintColor;
        half4 _DirtColor;
        half4 _LampsA;
        half4 _LampsB;
        float4 _PlateCells;
        half _Reflect;
        half _Horizon;
        half _Flake;
        half _Dirt;
        half _LampPower;
        half _Fill;
        half _Glow;
        half _Cull;
        float _Plate;
        float4 _Dent0, _Dent1, _Dent2, _Dent3;
        float4 _Push0, _Push1, _Push2, _Push3;
        half _Char;
    CBUFFER_END
    #include "UZCarDent.hlsl"
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "IgnoreProjector" = "True" }
        LOD 200

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull] ZWrite On ZTest LEqual

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MaskMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 positionWS : TEXCOORD1;     // w = fog
                half4  normalWS   : TEXCOORD2;     // w = ambient occlusion
                half4  ambient    : TEXCOORD3;     // w = dust
                half3  lamp       : TEXCOORD4;     // light sent out by the lamp this surface belongs to
            };

            // 1 where code == c
            half Is(half code, half c) { return saturate(1.0h - abs(code - c)); }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                half scuff = CarDent(v.positionOS.xyz, v.normalOS);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                half3 n = half3(TransformObjectToWorldNormal(v.normalOS));
                o.positionCS = TransformWorldToHClip(p);
                o.positionWS = float4(p, ComputeFogFactor(o.positionCS.z));
                o.normalWS = half4(n, v.color.r * (1.0h - 0.6h * scuff));
                o.ambient = half4(SampleSH(n) * _Fill, v.color.g);

                half code = floor(v.color.b * 255.0h / 16.0h);          // 0 none, 1 head, 2 high, 3 tail + brake ...
                half white = max(Is(code, 1.0h) * max(_LampsA.x, _LampsA.y * 0.8h), Is(code, 2.0h) * max(_LampsA.y, _LampsA.x * 0.10h));
                white = max(white, Is(code, 9.0h) * max(_LampsA.x * 0.8h, _LampsA.y));
                white = max(white, Is(code, 6.0h) * _LampsB.x * 0.8h);
                half red = Is(code, 3.0h) * max(_LampsA.z * 0.09h, _LampsA.w * 0.32h);
                red = max(red, max(Is(code, 4.0h) * _LampsA.z * 0.10h, Is(code, 5.0h) * _LampsA.w * 0.32h));
                half amber = max(Is(code, 7.0h) * _LampsB.y, Is(code, 8.0h) * _LampsB.z) * 0.55h;
                o.lamp = (white * half3(1.0h, 0.93h, 0.80h) + red * half3(1.0h, 0.008h, 0.004h) + amber * half3(1.0h, 0.30h, 0.01h)) * _LampPower;

                float cell = floor(fmod(abs(_Plate) + 0.5, max(1.0, _PlateCells.z * _PlateCells.w)));
                float col = fmod(cell, max(1.0, _PlateCells.z)), row = floor(cell / max(1.0, _PlateCells.z));
                o.uv = v.uv + Is(code, 10.0h) * float2(col * _PlateCells.x, -row * _PlateCells.y);
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // The inner side of a body panel, only seen by the driver: dark, so that no sky shines through a gap beside the lining.
                if (!IS_FRONT_VFACE(face, true, false)) return half4(MixFog(i.ambient.rgb * 0.03h + 0.002h, i.positionWS.w), 1.0h);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, i.uv);
                half ao = i.normalWS.w, paint = mask.r, metal = mask.g;

                // burnt out: black, dull, no lamps
                albedo = lerp(albedo, half3(0.030h, 0.026h, 0.024h) + albedo * 0.05h, _Char);
                paint *= 1.0h - _Char; metal *= 1.0h - _Char; mask.a *= 1.0h - 0.8h * _Char; mask.b *= 1.0h - _Char;

                half3 n = normalize(i.normalWS.xyz);
                half3 v = half3(GetWorldSpaceNormalizeViewDir(i.positionWS.xyz));
                half nv = saturate(dot(n, v));

                // paint: solid colours stay flat, darker and silver ones get the depth of a metallic base coat
                half lum = dot(_PaintColor.rgb, half3(0.3h, 0.6h, 0.1h));
                half flake = paint * _Flake * saturate(2.4h - 3.2h * lum);
                albedo *= lerp(half3(1, 1, 1), _PaintColor.rgb * (0.86h * lerp(1.0h, 0.45h + 0.85h * nv, flake)), paint);

                half dust = saturate(i.ambient.w * _Dirt * 1.6h) * (1.0h - _Char);
                dust *= max(paint, saturate(0.3h + 8.0h * albedo.g));          // tyres and black plastic stay dark, otherwise a tyre has the colour of the road and only the rim is seen
                albedo = lerp(albedo, _DirtColor.rgb, dust);
                half smooth = mask.a * (1.0h - 0.8h * dust);
                // where the surface bends within a pixel or two (panel edges, far away trim) the shine is spread, so nothing sparkles
                half3 bx = ddx(n), by = ddy(n);
                half bend = min(0.5h * (dot(bx, bx) + dot(by, by)), 0.35h), a4 = 1.0h - smooth;
                a4 *= a4;
                smooth = 1.0h - sqrt(sqrt(saturate(a4 * a4 + bend)));
                metal *= 1.0h - dust;

                Light sun = GetMainLight(CarShadowCoord(i.positionWS.xyz), i.positionWS.xyz, half4(1, 1, 1, 1));
                half nl = saturate(dot(n, sun.direction));
                half3 light = sun.color * (sun.shadowAttenuation * saturate(ao * 2.4h));     // no sun deep inside the gaps
                half edge = saturate(ao * 2.6h - 0.9h);                                       // thin edges of the gaps must not sparkle

                // body colour
                half3 color = albedo * (1.0h - 0.96h * metal) * (light * nl + i.ambient.rgb * ao);

                // clear coat / plastic / chrome: street reflection with fresnel, sun highlight
                half rough = 1.0h - smooth;
                half f = 1.0h - nv; f = f * f * f * f * f;
                half3 f0 = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metal);
                half3 fres = f0 + (max(smooth.xxx, f0) - f0) * f;
                half3 r = reflect(-v, n);
                half3 env = CarEnvironment(r, rough, i.positionWS.xyz, i.positionCS);
                env *= 1.0h + _Horizon * paint * saturate(1.0h - abs(r.y - 0.08h) * 5.0h);
                half occ = saturate(ao * 1.25h + r.y * 0.25h) * lerp(ao, 1.0h, 0.35h);
                color += env * fres * (occ * lerp(1.0h, _Reflect, paint));

                half spec = CarSpecular(n, sun.direction, v, max(rough, 0.09h));
                half broad = flake * CarSpecular(n, sun.direction, v, 0.42h) * 1.6h;
                color += light * nl * (edge * (spec * fres + broad * _PaintColor.rgb));

                color += (i.lamp + albedo * _Glow) * mask.b;
                color = MixFog(color, i.positionWS.w);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - p);
            #else
                float3 l = _LightDirection;
            #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l)));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { float3 n = float3(0, 1, 0); CarDent(positionOS.xyz, n); return TransformObjectToHClip(positionOS.xyz); }
            half Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; CarDent(v.positionOS.xyz, v.normalOS); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = half3(TransformObjectToWorldNormal(v.normalOS)); return o; }
            half4 Frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
