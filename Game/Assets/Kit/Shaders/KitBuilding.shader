// Buildings and street props of the city kit.
// _BaseMap: colour, A = where the paint colour (vertex colour) applies.
// _DetailMap: RG = normal, B = smoothness (over 0.75 = glass, 1 = mirror glass of towers), A = height in texels (0.5 = wall plane), used for small sun shadows
// inside window openings and under balconies, so flat walls look deep at any distance and for any sun direction.
// Vertex colour: RGB = paint colour (square root coded), A = ambient occlusion. No tangents needed: walls are upright.
Shader "UZ/KitBuilding"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("Colour, A = paint mask", 2D) = "white" {}
        [NoScaleOffset] _DetailMap ("Normal RG, smooth B, height A", 2D) = "gray" {}
        _NormalScale ("Normal strength", Range(0, 2)) = 1
        _ReliefTexels ("Height range in UV", Vector) = (0.03125, 0.03125, 0, 0)
        _Relief ("Small sun shadows", Range(0, 1)) = 1
        _Reflect ("Sky reflection", Range(0, 3)) = 1.4
        _Bright ("Brightness", Range(0.5, 1.5)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "KitCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
        CBUFFER_START(UnityPerMaterial)
            half _NormalScale; float4 _ReliefTexels; half _Relief; half _Reflect; half _Bright;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes { float4 positionOS : POSITION; half3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 positionWSAndFog : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tint : TEXCOORD3;         // paint colour, ambient occlusion
                half3 ambient : TEXCOORD4;
            #if defined(KIT_VERTEX_SHADOW)
                float4 shadowCoord : TEXCOORD5;
            #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tint = half4(v.color.rgb * v.color.rgb, v.color.a);
                o.ambient = max(0.0h, SampleSH(o.normalWS));
                o.positionWSAndFog = float4(p, ComputeFogFactor(o.positionCS.z));
            #if defined(KIT_VERTEX_SHADOW)
                o.shadowCoord = TransformWorldToShadowCoord(p);
            #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(i.positionCS);
            #endif
                float3 p = i.positionWSAndFog.xyz;
                half4 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 d = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.uv);
                half3 albedo = a.rgb * lerp(half3(1, 1, 1), i.tint.rgb, a.a) * _Bright;

                // Wall frame: t = right seen from outside, b = up along the face.
                half3 n0 = normalize(i.normalWS);
                half3 t = half3(-n0.z, 0.0h, n0.x);
                half tl = dot(t, t);
                t = tl > 0.01h ? t * rsqrt(max(tl, 0.01h)) : half3(-1, 0, 0);
                half3 b = cross(t, n0);
                half2 nxy = (d.rg * 2.0h - 1.0h) * _NormalScale;
                half3 n = normalize(t * nxy.x + b * nxy.y + n0);

                Light sun = GetMainLight();
                half3 l = half3(sun.direction);
                half nl0 = dot(n0, l);
                half lit = saturate(dot(n, l)) * smoothstep(-0.02h, 0.08h, nl0);

                // Small sun shadows from the height in the texture: once for the depth of this point, once for things sticking out.
                half h = d.a * 2.0h - 1.0h;
                half2 lt = half2(dot(t, l), dot(b, l)) / max(nl0, 0.28h);
                half t1 = max(-h, 0.0h);
                half h1 = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.uv + lt * (t1 * _ReliefTexels.xy)).a * 2.0h - 1.0h;
                half h2 = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.uv + lt * (0.24h * _ReliefTexels.xy)).a * 2.0h - 1.0h;
                half shade = saturate((h1 - h - 0.55h * t1 - 0.02h) * 18.0h) * saturate(t1 * 20.0h);
                shade = max(shade, saturate((h2 - h - 0.13h) * 9.0h));
                lit *= 1.0h - shade * _Relief;

            #if defined(KIT_VERTEX_SHADOW)
                lit *= KitSunShadow(i.shadowCoord, p);
            #else
                lit *= KitSunShadow(float4(0, 0, 0, 0), p);
            #endif

                half ao = i.tint.a;
                half3 amb = i.ambient * ao;
                half3 color = albedo * (sun.color * (lit * lerp(1.0h, ao, 0.35h)) + amb);

                // Glass and other smooth things.
                half smooth = d.b;
                half3 v = half3(normalize(_WorldSpaceCameraPos - p));
                half nv = saturate(dot(n, v));
                half fres = 1.0h - nv; fres *= fres; fres *= fres * (1.0h - nv);
                half glass = smoothstep(0.70h, 0.86h, smooth);
                half coat = saturate((smooth - 0.96h) * 30.0h);
                half f = lerp(0.02h + 0.25h * fres, lerp(0.085h, 0.24h, coat) + 0.75h * fres, glass) * smooth * smooth * _Reflect;
                half3 env = KitSky(reflect(-v, n), p, lerp(5.0h, 0.6h, smooth), i.ambient);
                color = color * (1.0h - saturate(f)) + env * (f * ao);
                color += sun.color * (KitGlint(n, l, v, smooth * 0.93h) * lit * lerp(0.03h, 0.12h, glass) * smooth);

                color = MixFog(color, i.positionWSAndFog.w);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return KitShadowClip(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
            }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.positionOS.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
