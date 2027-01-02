// The screens of a cockpit and the signs on the glass before the pilot: what ScreenInk draws shines by itself. Alpha 1 = a screen, less = light on glass.
Shader "UZ/Screen"
{
    Properties { _Light("How bright", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Light;
            CBUFFER_END
            float4 _UzNight;

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; };

            Varyings Vert(Attributes v)
            {
                Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                half3 c = v.color.rgb * v.color.rgb * half(_Light * lerp(1.15, 0.5, saturate(_UzNight.x)));      // the pilot turns them down at night
                o.color = half4(c * v.color.a, v.color.a); return o;
            }

            half4 Frag(Varyings i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
}
