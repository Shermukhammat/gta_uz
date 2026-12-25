// Traffic lamps of the LifeTest scene: vertex colour r / g / b = red / yellow / green lamp, like UZ/SignalLamp.
Shader "UZ/Dev/SignalLamp"
{
    Properties { _Signal ("red yellow green", Vector) = (1,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Signal;
            CBUFFER_END
            struct A { float4 p : POSITION; half4 k : COLOR; };
            struct V { float4 c : SV_POSITION; half4 k : COLOR; };
            V vert(A i) { V o; o.c = TransformObjectToHClip(i.p.xyz); o.k = i.k; return o; }
            half4 frag(V i) : SV_Target
            {
                half on = dot(i.k.rgb, _Signal.rgb);
                half3 c = i.k.r * half3(2.4,0.1,0.06) + i.k.g * half3(2.2,1.5,0.1) + i.k.b * half3(0.1,2.0,0.6);
                return half4(c * lerp(0.07, 1, on), 1);
            }
            ENDHLSL
        }
    }
}
