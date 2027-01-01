// Draws the houses and trees around the player as the sun sees them (SunMap.cs). Only depth; the meshes already stand in the city.
Shader "UZ/SunMap"
{
    Properties
    {
        _BaseMap ("Leaves", 2D) = "white" {}
        _Cutoff ("Holes between the leaves", Range(0, 1)) = 0.42
    }
    HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        float4x4 _UzMapVP;
    ENDHLSL
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Houses"
            ColorMask 0 ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 v : POSITION) : SV_POSITION { return mul(_UzMapVP, float4(v.xyz, 1.0)); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Trees"
            ColorMask 0 ZWrite On ZTest LEqual Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _Cutoff;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = mul(_UzMapVP, float4(v.positionOS.xyz, 1.0)); o.uv = v.uv; return o; }
            half4 Frag(Varyings i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
}
