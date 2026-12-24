// Flames, sparks and the flash of an explosion: light is added to the picture. One draw call for all.
Shader "UZ/CarFire"
{
    Properties { [NoScaleOffset] _BaseMap("Puff (alpha)", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+12" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                float4 closer = TransformWorldToHClip(ws + normalize(GetCameraPositionWS() - ws) * 0.6);     // no hard line at the road
                o.positionCS.z = closer.z / closer.w * o.positionCS.w;
                o.color = v.color; o.uv = v.uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * i.color.a;
                half3 c = i.color.rgb * (a * 1.7h) + half3(1.0h, 0.75h, 0.35h) * (a * a * a * 1.2h);         // the thick middle is the hottest
                return half4(c, a * 0.45h);
            }
            ENDHLSL
        }
    }
}
