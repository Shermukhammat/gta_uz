// Lenses of traffic lights. Vertex colour r / g / b says which lamp a lens is; _Signal.xyz switches red / yellow / green on.
// uv runs 0..1 over each lens. TrafficLightHead sets _Signal with a property block, so lamps are drawn instanced.
Shader "UZ/SignalLamp"
{
    Properties
    {
        [PerRendererData] _Signal ("Red, yellow, green", Vector) = (1, 0, 0, 0)
        [HDR] _Red ("Red", Color) = (1, 0.06, 0.03, 1)
        [HDR] _Yellow ("Yellow", Color) = (1, 0.55, 0.03, 1)
        [HDR] _Green ("Green", Color) = (0.02, 1, 0.10, 1)
        _Power ("Brightness", Range(1, 8)) = 3.2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Red, _Yellow, _Green; half _Power;
            CBUFFER_END
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Signal)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes { float4 positionOS : POSITION; half3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uvFog : TEXCOORD0; half3 lens : TEXCOORD1; half3 glow : TEXCOORD2; half3 dull : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.uvFog = float3(v.uv, ComputeFogFactor(o.positionCS.z));
                o.lens = _Red.rgb * v.color.r + _Yellow.rgb * v.color.g + _Green.rgb * v.color.b;
                half on = (half)dot(UNITY_ACCESS_INSTANCED_PROP(Props, _Signal).xyz, v.color.rgb);
                // LED lamps are brightest from the front.
                half3 n = TransformObjectToWorldNormal(v.normalOS);
                half face = saturate(dot(n, half3(normalize(_WorldSpaceCameraPos - p))));
                o.glow = o.lens * (on * _Power * (0.25h + 0.75h * face));
                o.dull = (o.lens * 0.10h + 0.015h) * (max(0.0h, SampleSH(n)) + _MainLightColor.rgb * saturate(dot(n, half3(_MainLightPosition.xyz))));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half2 q = half2(i.uvFog.xy) * 2.0h - 1.0h;
                half r2 = dot(q, q);
                half2 g = abs(frac(half2(i.uvFog.xy) * 9.0h) - 0.5h);
                half led = lerp(1.0h, saturate(1.5h - 3.0h * dot(g, g) * 2.0h), saturate(0.6h - fwidth(i.uvFog.x) * 9.0h));
                half3 c = i.glow * (led * (1.15h - 0.45h * r2)) + i.dull * (1.3h - 0.7h * r2);
                return half4(MixFog(c, i.uvFog.z), 1.0h);
            }
            ENDHLSL
        }
    }
}
