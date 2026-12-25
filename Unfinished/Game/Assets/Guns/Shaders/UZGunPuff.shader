// Dust and smoke of shots. Lit by the sky and the sun. One draw call for all puffs.
Shader "UZ/GunPuff"
{
    Properties { [NoScaleOffset] _BaseMap ("Puff", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Attributes { float4 position : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 clip : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 w = TransformObjectToWorld(v.position.xyz), to = GetCameraPositionWS() - w; float far = length(to);
                o.clip = TransformWorldToHClip(w);
                float4 closer = TransformWorldToHClip(w + to / max(far, 0.001) * min(0.25, far * 0.3));       // no hard line where a puff meets the wall
                o.clip.z = closer.z / closer.w * o.clip.w;
                half3 light = half3(SampleSH(half3(0, 1, 0))) + _MainLightColor.rgb * 0.42h;
                o.color = half4(MixFog(v.color.rgb * min(light, 1.7h), ComputeFogFactor(o.clip.z)), v.color.a * half(saturate(far * 1.6 - 0.35)));      // clear right in front of the eyes
                o.uv = v.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv); return half4(i.color.rgb * t.rgb, i.color.a * t.a); }
            ENDHLSL
        }
    }
}
