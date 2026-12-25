// Box cars of the LifeTest scene: paint colour and lamps like UZ/CarPaint. Not used in the game.
Shader "UZ/Dev/BoxCar"
{
    Properties { _PaintColor ("Paint", Color) = (1,1,1,1) _LampsA ("head high tail brake", Vector) = (0,0,0,0) _LampsB ("reverse left right", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _PaintColor, _LampsA, _LampsB;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 c : SV_POSITION; float3 o : TEXCOORD0; float3 w : TEXCOORD1; half3 n : TEXCOORD2; half f : TEXCOORD3; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.p.xyz); o.c = TransformWorldToHClip(o.w); o.o = i.p.xyz; o.n = TransformObjectToWorldNormal(i.n); o.f = ComputeFogFactor(o.c.z); return o; }
            half4 frag(V i) : SV_Target
            {
                Light l = GetMainLight(TransformWorldToShadowCoord(i.w));
                half3 col = _PaintColor.rgb * (l.color * saturate(dot(i.n, l.direction)) * l.shadowAttenuation + SampleSH(i.n));
                float3 p = i.o; float s = abs(p.x);
                if (p.z > 0.495 && s > 0.28 && p.y > -0.1 && p.y < 0.3) col = lerp(half3(0.5,0.5,0.5), half3(2,1.9,1.6), _LampsA.x);
                if (p.z < -0.495 && s > 0.3 && p.y > -0.05 && p.y < 0.35) col = half3(0.25,0.01,0.01) + half3(2.2,0.05,0.03) * _LampsA.w + half3(0.6,0.02,0.01) * _LampsA.z;
                half t = p.x < 0 ? _LampsB.y : _LampsB.z;
                if (abs(p.z) > 0.47 && s > 0.42 && p.y > -0.1 && p.y < 0.35) col = lerp(half3(0.5,0.25,0.05), half3(2.5,1.1,0.05), t);
                return half4(MixFog(col, i.f), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Simple Lit/ShadowCaster"
    }
}
