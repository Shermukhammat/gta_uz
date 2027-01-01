// The glowing heads of all street lamps in one mesh (LampMap.cs, NightBuilder.cs). Every lamp is a square that turns to the camera;
// far away it never gets smaller than two pixels, so the avenues stay chains of light to the horizon. Only drawn at night.
//   POSITION = middle of the lamp, COLOR = colour (root), A = half width in metres / 4, TEXCOORD0 = corner -1..1
Shader "UZ/LampGlow"
{
    Properties
    {
        _Power ("Brightness", Range(0, 20)) = 9
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Glow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UZWorld.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Power;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half2 uv : TEXCOORD0; half4 color : TEXCOORD1; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 c = TransformObjectToWorld(v.positionOS.xyz), d = _WorldSpaceCameraPos - c; float dist = max(length(d), 0.1); d /= dist;
                float close = min(1.0, dist / 6.0);            // beside a lamp its glow does not fill the screen
                float wide = v.color.a * 4.0 * 1.9 * close, least = dist * 3.6 / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y), size = max(wide, least);
                float3 right = normalize(float3(d.z, 0.0, -d.x) + float3(1e-5, 0, 0)), up = cross(d, right);
                // a little in front of its own housing
                float3 p = c + d * (0.45 * close) + (right * v.uv.x + up * v.uv.y) * size;
                o.positionCS = TransformWorldToHClip(p);
                half small = half(wide / size);               // as much light as before on more pixels
                half air = half(saturate(exp2(-dist * 0.0011)));
                o.color = half4(v.color.rgb * v.color.rgb * (half(_UzNight.y) * _Power * air * max(small * small, 0.12h)), half(saturate(1.0 - small)));
                o.uv = half2(v.uv);
                if (_UzNight.y < 0.01) o.positionCS = float4(2, 2, 2, 1);      // by day there is nothing
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half r = saturate(1.0h - dot(i.uv, i.uv)), halo = r * r * r;
                half core = halo * halo; core *= core;
                half k = lerp(halo * 0.03h + core * core * 0.95h, r, i.color.a);
                return half4(i.color.rgb * k, 0.0h);
            }
            ENDHLSL
        }
    }
}
