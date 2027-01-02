// The air round a fast plane: mist over the wings and the cone near the speed of sound (_Kind 0 and 3), trails of the wing tips (1) and the wind that flies past (2).
// Nothing but white with soft edges, lit by sky and sun.
Shader "UZ/Air"
{
    Properties { _Much("How much of it", Float) = 0  _Kind("0 mist, 1 trail, 2 wind, 3 cone", Float) = 0  _Travel("Metres flown", Float) = 0 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+12" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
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

            CBUFFER_START(UnityPerMaterial)
                float _Much, _Kind, _Travel;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float3 place : TEXCOORD1; float3 normal : TEXCOORD2; float3 view : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz;
                // The wind comes from the front and starts there again when it is past. uv.y = where the middle of the line is, so both ends jump together.
                if (_Kind > 1.5 && _Kind < 2.5) { float z = frac(v.uv.y - _Travel); p.z += z * 120.0 - 50.0; v.color.a *= saturate(z * 6.0) * saturate((1.0 - z) * 3.0); }
                float3 ws = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(ws);
                o.place = p; o.uv = v.uv; o.normal = v.normalOS;
                o.view = TransformWorldToObject(GetCameraPositionWS()) - p;            // in the space of the round shape: how thick it is there, also when it is pressed flat
                half3 light = SampleSH(half3(0, 1, 0)) + _MainLightColor.rgb * 0.55h;
                o.color = half4(MixFog(v.color.rgb * min(light, 1.5h), ComputeFogFactor(o.positionCS.z)), v.color.a);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half a = i.color.a;
                if (_Kind > 0.5 && _Kind < 2.5) { if (_Kind < 1.5) a *= half(saturate(sin(i.uv.y * 3.14159))); return half4(i.color.rgb, a * half(_Much)); }
                // Thick where one looks through the middle, nothing at the rim; torn into threads that run back with the wind.
                half rim = half(abs(dot(normalize(i.normal), normalize(i.view))));
                float3 p = i.place; float t = _Travel;
                if (_Kind > 2.5) { float w = atan2(p.y, p.x), g = 0.5 + 0.5 * sin(w * 17.0 + sin(w * 5.0 + t) * 2.0) * sin(w * 7.0 - t * 2.0); return half4(i.color.rgb, a * half((1.0 - 0.65 * rim) * (0.45 + 0.55 * g) * _Much)); }
                float n = sin(p.x * 5.1 + sin(p.z * 1.7 + t * 3.0) * 1.3) * sin(p.z * 2.3 + t * 7.0 + p.x * 1.9) + 0.6 * sin(p.x * 13.0 + p.y * 9.0 + t * 5.0) * sin(p.z * 4.1 + t * 11.0);
                a *= rim * rim * half(saturate(0.72 + 0.3 * n));
                return half4(i.color.rgb, a * half(_Much));
            }
            ENDHLSL
        }
    }
}
