// Canal and pond water: two small wave maps, sky colour from the reflection probe, sun glints. Opaque and cheap.
Shader "UZ/Water"
{
    Properties
    {
        [NoScaleOffset] _Waves ("Waves (rg = slope)", 2D) = "gray" {}
        _Deep ("Colour", Color) = (0.10, 0.17, 0.13, 1)
        _Shore ("Colour from above", Color) = (0.24, 0.28, 0.20, 1)
        _Flow ("Flow (uv per second)", Vector) = (0.004, -0.045, -0.006, -0.028)
        _Strength ("Wave strength", Range(0, 1)) = 0.28
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+20" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #include "UZWorld.hlsl"
            TEXTURE2D(_Waves); SAMPLER(sampler_Waves);
            CBUFFER_START(UnityPerMaterial)
                half4 _Deep, _Shore; float4 _Flow; half _Strength;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float4 positionWSAndFog : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.uv = float4(v.uv * 1.9 + frac(_Time.y * _Flow.xy), v.uv * 0.83 + float2(0.37, 0.11) + frac(_Time.y * _Flow.zw));
                o.positionWSAndFog = float4(p, ComputeFogFactor(o.positionCS.z));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWSAndFog.xyz;
                half2 w = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, i.uv.xy).rg + SAMPLE_TEXTURE2D(_Waves, sampler_Waves, i.uv.zw).rg - 1.0h;
                float3 toCam = _WorldSpaceCameraPos - p; float dist = length(toCam);
                half3 v = half3(toCam / dist);
                half3 n = normalize(half3(w.x, 1.0h / max(_Strength * saturate(1.4h - half(dist) * 0.008h), 0.02h), w.y));
                half nv = saturate(dot(n, v)), fr = 1.0h - nv; half f2 = fr * fr; half f = 0.03h + 0.85h * f2 * f2 * fr;
                half3 r = reflect(-v, n); r.y = abs(r.y);
                half3 sky = UzMirror(DecodeHDREnvironment(SAMPLE_TEXTURECUBE_LOD(unity_SpecCube0, samplerunity_SpecCube0, r, 1.5h), unity_SpecCube0_HDR));
                if (_UzNight.y > 0.0) sky += UzLampMirror(p, r, 0.16h);
                half3 l = half3(_MainLightPosition.xyz); half fade;
                half s = UzShadow(float4(0, 0, 0, 0), p, fade); s = lerp(s, 1.0h, fade);
                half3 body = lerp(_Deep.rgb, _Shore.rgb, nv * nv) * (_MainLightColor.rgb * (0.55h * s) + max(0.0h, SampleSH(half3(0, 1, 0))));
                half nh = saturate(dot(n, normalize(l + v)));
                half3 c = lerp(body, sky, f) + _MainLightColor.rgb * (pow(nh, 260.0h) * 5.0h * s);
                return half4(MixFog(c, i.positionWSAndFog.w), 1.0h);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UZWorld.hlsl"
            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
