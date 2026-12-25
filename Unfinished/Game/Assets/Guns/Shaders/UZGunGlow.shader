// Flash, tracers and sparks: added to the picture. One draw call for all of them.
Shader "UZ/GunGlow"
{
    Properties { [NoScaleOffset] _BaseMap ("Shapes", 2D) = "black" {}  _Power ("Brightness", Range(0, 12)) = 5 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half _Power;
            CBUFFER_END
            struct Attributes { float3 position : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 clip : SV_POSITION; half3 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; o.clip = TransformObjectToHClip(v.position); o.color = v.color.rgb * v.color.rgb * (v.color.a * _Power); o.uv = v.uv; return o; }
            half4 Frag(Varyings i) : SV_Target
            {
                half s = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).r;
                return half4(i.color * s + s * s * s * dot(i.color, half3(0.3h, 0.3h, 0.3h)), 0);       // white in the middle
            }
            ENDHLSL
        }
    }
}
