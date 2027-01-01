// People: one atlas, up to three cloth tints from vertex colours (r = top, g = trousers, b = hair), soft light for skin.
// One texture read, one shadow read. Works with the SRP Batcher.
Shader "UZ/Person"
{
    Properties
    {
        [MainTexture] _BaseMap ("Atlas", 2D) = "white" {}
        _Tint0 ("Top (linear)", Vector) = (1,1,1,1)
        _Tint1 ("Trousers (linear)", Vector) = (1,1,1,1)
        _Tint2 ("Hair (linear)", Vector) = (1,1,1,1)
        [Toggle(_CUTOUT)] _Cutout ("Cut out hair", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    CBUFFER_START(UnityPerMaterial)
    half4 _Tint0, _Tint1, _Tint2;
    float4 _BaseMap_ST;
    half _Cutout, _Cull;
    CBUFFER_END
    void CutHair(float2 uv)
    {
    #ifdef _CUTOUT
        clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - 0.42);
    #endif
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _CUTOUT
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/World/Shaders/UZLight.hlsl"

            struct Attributes { float4 position : POSITION; half3 normal : NORMAL; float2 uv : TEXCOORD0; half4 mask : COLOR; };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tint : TEXCOORD1;         // w = sun between the houses, beyond the sharp shadows near the player
                half3 normal : TEXCOORD2;
                float3 world : TEXCOORD3;
                half4 ambientFog : TEXCOORD4;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.world = TransformObjectToWorld(i.position.xyz);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.uv = i.uv;
                o.tint.rgb = lerp(1, _Tint0.rgb, i.mask.r) * lerp(1, _Tint1.rgb, i.mask.g) * lerp(1, _Tint2.rgb, i.mask.b);
            #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                o.tint.w = UzSunlit(o.world, GetMainLightShadowFade(o.world));
            #else
                o.tint.w = UzSunlit(o.world, 1);
            #endif
                o.ambientFog = half4(SampleSH(o.normal), ComputeFogFactor(o.clip.z));
                if (_UzNight.x > 0)
                {
                    o.ambientFog.rgb += UzLamps(o.world, o.normal);
                    if (_UzBeamColor.a > 0) o.ambientFog.rgb += UzBeam(o.world, o.normal);
                }
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
            #ifdef _CUTOUT
                clip(t.a - 0.42);
            #endif
                half3 albedo = t.rgb * i.tint.rgb;
                half3 n = normalize(i.normal) * (front ? 1 : -1);
                half3 v = SafeNormalize(GetWorldSpaceViewDir(i.world));
                Light l = GetMainLight(TransformWorldToShadowCoord(i.world));
                l.shadowAttenuation *= i.tint.w;
                half d = saturate((dot(n, l.direction) + 0.18) * 0.848);        // slightly wrapped: skin and cloth are never hard
                half3 light = l.color * (d * l.shadowAttenuation);
                half rim = 1 - saturate(dot(n, v));
                rim *= rim; rim *= rim;
                half gloss = pow(saturate(dot(n, normalize(l.direction + v))), 24) * 0.10 * l.shadowAttenuation;
                half3 c = albedo * (light + i.ambientFog.rgb) + rim * 0.10 * i.ambientFog.rgb + gloss * l.color * d;
                return half4(MixFog(c, i.ambientFog.w), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 position : POSITION; half3 normal : NORMAL; };
            float4 vert(Attributes i) : SV_POSITION
            {
                float3 w = TransformObjectToWorld(i.position.xyz);
                float4 c = TransformWorldToHClip(ApplyShadowBias(w, TransformObjectToWorldNormal(i.normal), _LightDirection));
                return ApplyShadowClamping(c);
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local_fragment _CUTOUT
            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes i) { Varyings o; o.clip = TransformObjectToHClip(i.position.xyz); o.uv = i.uv; return o; }
            half4 frag(Varyings i) : SV_Target { CutHair(i.uv); return i.clip.z; }
            ENDHLSL
        }
    }
}
