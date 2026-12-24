// Car windows close to the camera (LOD0): dark tint, strong reflection at flat angles. Far cars use opaque glass in UZ/CarPaint.
Shader "UZ/CarGlass"
{
    Properties
    {
        _Tint ("Tint, alpha = darkness", Color) = (0.012, 0.018, 0.020, 0.62)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.97
        _Reflect ("Reflection strength", Range(0, 3)) = 1.5
        [HideInInspector] _Char ("Burnt", Float) = 0
        [HideInInspector] _Dent0 ("Dent 0: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push0 ("Dent 0: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent1 ("Dent 1: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push1 ("Dent 1: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent2 ("Dent 2: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push2 ("Dent 2: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent3 ("Dent 3: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push3 ("Dent 3: push", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "UZCarCommon.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Smoothness;
                half _Reflect;
        float4 _Dent0, _Dent1, _Dent2, _Dent3;
        float4 _Push0, _Push1, _Push2, _Push3;
        half _Char;
    CBUFFER_END
            #include "UZCarDent.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 positionWS : TEXCOORD0;     // w = fog
                half3  normalWS   : TEXCOORD1;
                half3  ambient    : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                CarDent(v.positionOS.xyz, v.normalOS);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.positionWS = float4(p, ComputeFogFactor(o.positionCS.z));
                o.normalWS = half3(TransformObjectToWorldNormal(v.normalOS));
                o.ambient = SampleSH(o.normalWS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS), v = half3(GetWorldSpaceNormalizeViewDir(i.positionWS.xyz));
                half nv = saturate(dot(n, v)), f = 1.0h - nv; f = f * f * f * f * f;
                half fres = 0.045h + 0.955h * f;
                Light sun = GetMainLight();
                half3 env = CarEnvironment(reflect(-v, n), 1.0h - _Smoothness, i.positionWS.xyz, i.positionCS);
                half3 shine = env * (fres * _Reflect) + sun.color * (CarSpecular(n, sun.direction, v, 0.10h) * fres * saturate(dot(n, sun.direction)));
                half a = saturate(_Tint.a + (1.0h - _Tint.a) * fres);
                half3 color = _Tint.rgb * _Tint.a * (i.ambient + sun.color * 0.3h) + shine;
                color = MixFogColor(color, unity_FogColor.rgb * a, i.positionWS.w);
                a = lerp(a, 0.93h, _Char); color *= 1.0h - 0.9h * _Char;                 // soot
                return half4(color, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
