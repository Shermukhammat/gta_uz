// Casts a shadow but draws nothing: the player's head in first person.
Shader "UZ/PersonShadow"
{
    Properties { _BaseMap ("Atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            CBUFFER_END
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
    }
}
