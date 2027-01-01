// All guns: worn metal, wood and grips from one atlas in one material.
//   _BaseMap   RGB colour, A smoothness        _ShapeMap  RG normal, B metal, A ambient occlusion
Shader "UZ/Gun"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("Colour, smoothness", 2D) = "grey" {}
        [NoScaleOffset] _ShapeMap ("Normal xy, metal, occlusion", 2D) = "bump" {}
        _Reflect ("Reflection strength", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/World/Shaders/UZLight.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_ShapeMap);
            CBUFFER_START(UnityPerMaterial)
                half _Reflect;
            CBUFFER_END

            struct Attributes { float4 position : POSITION; half3 normal : NORMAL; half4 tangent : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half4 normal : TEXCOORD2;       // w = fog
                half4 tangent : TEXCOORD3;      // w = side of the bitangent
                half3 ambient : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v.position.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                half3 n = half3(TransformObjectToWorldNormal(v.normal));
                o.normal = half4(n, ComputeFogFactor(o.clip.z));
                o.tangent = half4(half3(TransformObjectToWorldDir(v.tangent.xyz)), v.tangent.w * GetOddNegativeScale());
                o.ambient = half3(SampleSH(n));
                if (_UzNight.x > 0.0) o.ambient += UzLamps(o.world, n);
                return o;
            }

            half3 Street(half3 r, half rough, float3 world, float4 clip)
            {
            #if USE_CLUSTER_LIGHT_LOOP
                return CalculateIrradianceFromReflectionProbes(r, world, rough, GetNormalizedScreenSpaceUV(clip));
            #else
                half4 e = half4(SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, r, PerceptualRoughnessToMipmapLevel(rough)));
                return DecodeHDREnvironment(e, unity_SpecCube0_HDR);
            #endif
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 s = SAMPLE_TEXTURE2D(_ShapeMap, sampler_BaseMap, i.uv);
                half2 b = s.xy * 2.0h - 1.0h;
                half3 up = normalize(i.normal.xyz), side = normalize(i.tangent.xyz);
                half3 n = normalize(side * b.x + cross(up, side) * (i.tangent.w * b.y) + up * sqrt(saturate(1.0h - dot(b, b))));
                half3 v = half3(GetWorldSpaceNormalizeViewDir(i.world));
                half metal = s.b, ao = s.a, rough = max(1.0h - c.a, 0.12h);

            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
            #else
                Light sun = GetMainLight();
            #endif
                half nl = saturate(dot(n, sun.direction));
                half3 light = sun.color * (sun.shadowAttenuation * nl);
                half3 color = c.rgb * (1.0h - 0.96h * metal) * (light + i.ambient * ao);

                half3 f0 = lerp(half3(0.04h, 0.04h, 0.04h), c.rgb, metal);
                half f = 1.0h - saturate(dot(n, v)); f = f * f * f * f * f;
                half3 fres = f0 + (max(c.aaa, f0) - f0) * f;
                half3 m = reflect(-v, n), env = UzMirror(Street(m, rough, i.world, i.clip));
                if (_UzNight.y > 0.0) env += UzLampMirror(i.world, m, rough);
                color += env * fres * (ao * _Reflect);

                float3 h = SafeNormalize(float3(sun.direction) + float3(v));
                float nh = saturate(dot(float3(n), h)); half lh = half(saturate(dot(float3(sun.direction), h)));
                half r = max(rough * rough, 0.01h); float d = nh * nh * (r * r - 1.0) + 1.00001;
                color += light * f0 * min(half(r * r / (d * d * max(0.1h, lh * lh) * (r * 4.0h + 2.0h))), 24.0h);
                return half4(MixFog(color, i.normal.w), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Reflect;
            CBUFFER_END
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 position : POSITION; float3 normal : NORMAL; };
            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 w = TransformObjectToWorld(v.position.xyz);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w, TransformObjectToWorldNormal(v.normal), _LightDirection)));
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
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Reflect;
            CBUFFER_END
            float4 Vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half Frag(float4 clip : SV_POSITION) : SV_Target { return clip.z; }
            ENDHLSL
        }
    }
    Fallback Off
}
