// Leaf cards of trees, bushes and hedges, and the far tree cards.
// _BaseMap: leaf colour, A = shape. Vertex colour: RGB = colour change (square root coded), A = ambient occlusion inside the crown.
// Normals point away from the middle of the crown, so a pile of cards is lit like one round tree.
Shader "UZ/KitFoliage"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("Leaves, A = shape", 2D) = "white" {}
        _Cutoff ("Cut", Range(0, 1)) = 0.42
        _Through ("Light through leaves", Range(0, 2)) = 0.55
        _Vary ("Colour difference between trees", Range(0, 0.5)) = 0.16
        _Bright ("Brightness", Range(0.5, 1.5)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #pragma target 3.5
        #include "KitCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            half _Cutoff; half _Through; half _Vary; half _Bright;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On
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
                half3 tint : TEXCOORD2;
                half3 ambient : TEXCOORD3;
                half3 sun : TEXCOORD4;          // light from the front, light through the leaf, ambient occlusion
                half3 normalWS : TEXCOORD6;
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
                half3 n = TransformObjectToWorldNormal(v.normalOS);
                o.normalWS = n;
                float3 foot = float3(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m13, UNITY_MATRIX_M._m23);
                half r = half(frac(sin(dot(foot.xz, float2(12.9898, 78.233))) * 43758.5453)) - 0.5h;
                o.tint = v.color.rgb * v.color.rgb * (1.0h + _Vary * half3(r * 1.6h, r, r * 0.4h)) * _Bright;
                o.ambient = max(0.0h, SampleSH(n)) * v.color.a;
                half3 l = half3(_MainLightPosition.xyz);
                half3 view = half3(normalize(_WorldSpaceCameraPos - p));
                half nl = dot(n, l);
                o.sun.x = saturate(nl * 0.75h + 0.25h) * lerp(0.35h, 1.0h, v.color.a);
                half back = saturate(-dot(view, l) * 0.6h + 0.4h);
                o.sun.y = _Through * back * back * saturate(0.55h - nl * 0.45h) * v.color.a;
                o.sun.z = v.color.a;
                UNITY_BRANCH
                if (_UzSunInfo.x > 0.5) o.sun.xy *= UzHouses(UzSunAt(p));
                UNITY_BRANCH
                if (_UzNight.x > 0.0)
                {
                    half3 up = half3(n.x * 0.5h, saturate(n.y * 0.4h + 0.5h), n.z * 0.5h);
                    o.ambient += UzLamps(p, up) * (0.9h * v.color.a);
                    UNITY_BRANCH
                    if (_UzBeamColor.a > 0.0h) o.ambient += UzBeam(p, n) * v.color.a;
                }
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
                half4 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                float3 p = i.positionWSAndFog.xyz;
                // A leaf card seen from its edge shows long stretched leaves, so it fades out. Trunks, hedges and lawn have
                // normals along their faces and stay as they are.
                float3 g = cross(ddy(p), ddx(p));
                float gl = rsqrt(max(dot(g, g), 1e-24));
                half edge = half(abs(dot(g, normalize(_WorldSpaceCameraPos - p))) * gl);
                half flat_ = half(abs(dot(g, float3(i.normalWS))) * gl);
                a.a *= max(saturate(edge * 4.5h - 0.3h), saturate(flat_ * 8.0h - 6.2h));
                // Sharp but smooth edge for alpha to coverage; plain cut without MSAA.
                half w = max(fwidth(a.a), 0.004h);
                half alpha = saturate((a.a - _Cutoff) / w + 0.5h);
                clip(alpha - 0.35h);
            #if defined(KIT_VERTEX_SHADOW)
                half s = KitSunShadow(i.shadowCoord, p);
            #else
                half s = KitSunShadow(float4(0, 0, 0, 0), p);
            #endif
                half3 albedo = a.rgb * i.tint;
                half3 sun = _MainLightColor.rgb * s;
                half3 color = albedo * (sun * i.sun.x + i.ambient) + albedo * albedo * half3(2.6h, 2.9h, 1.0h) * sun * i.sun.y;
                color = MixFog(color, i.positionWSAndFog.w);
                return half4(color, alpha);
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionCS = KitShadowClip(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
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
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; UNITY_SETUP_INSTANCE_ID(v); o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half4 Frag(Varyings i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
}
