// Tyre smoke and dust. Lit by the sky and a bit of sun, so it fits the time of day. One draw call for all puffs.
Shader "UZ/CarSmoke"
{
    Properties { [NoScaleOffset] _BaseMap("Puff (alpha)", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                // Depth is taken 60 cm closer to the camera, so a puff does not end in a hard line where it meets the road.
                float4 closer = TransformWorldToHClip(ws + normalize(GetCameraPositionWS() - ws) * 0.6);
                o.positionCS.z = closer.z / closer.w * o.positionCS.w;
                half3 light = SampleSH(half3(0, 1, 0)) + _MainLightColor.rgb * 0.45h;
                o.color = half4(MixFog(v.color.rgb * min(light, 1.6h), ComputeFogFactor(o.positionCS.z)), v.color.a);
                o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                return half4(i.color.rgb * t.rgb, i.color.a * t.a);
            }
            ENDHLSL
        }
    }
}
