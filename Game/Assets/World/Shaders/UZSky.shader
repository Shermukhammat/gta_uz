// Late afternoon sky: gradient, sun with glow, soft clouds and the snowy Chimgan range on the north-eastern horizon.
// _Clouds: r = big soft clouds, g = thin high clouds (tileable). _Range: r = outline height, g = snow and rock light, along the horizon.
// The colour at the horizon is the fog colour, so distant ground and houses melt into it.
Shader "UZ/Sky"
{
    Properties
    {
        [NoScaleOffset] _Clouds ("Clouds", 2D) = "black" {}
        [NoScaleOffset] _Range ("Mountains: height, light, rock", 2D) = "black" {}
        [HDR] _Top ("Above", Color) = (0.15, 0.33, 0.64, 1)
        [HDR] _Mid ("Half way", Color) = (0.42, 0.60, 0.82, 1)
        [HDR] _SunSide ("Haze near the sun", Color) = (1.0, 0.90, 0.76, 1)
        [HDR] _CloudLit ("Clouds, sunny side", Color) = (1.15, 1.02, 0.88, 1)
        [HDR] _CloudDark ("Clouds, shade", Color) = (0.62, 0.66, 0.76, 1)
        _CloudCover ("Cloud cover", Range(0, 1)) = 0.45
        _RangeAzimuth ("Mountains: middle (compass) and half width, degrees", Vector) = (52, 62, 0, 0)
        _RangeHeight ("Mountains: height (sine of angle)", Range(0, 0.3)) = 0.095
        _RangeHaze ("Mountains: haze", Range(0, 1)) = 0.13
        _Disc ("Sun disc", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UZWorld.hlsl"
            TEXTURE2D(_Clouds); SAMPLER(sampler_Clouds);
            TEXTURE2D(_Range); SAMPLER(sampler_Range);
            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Mid, _SunSide, _CloudLit, _CloudDark; half _CloudCover; float4 _RangeAzimuth; half _RangeHeight, _RangeHaze, _Disc;
            CBUFFER_END
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o; o.positionCS = TransformObjectToHClip(positionOS.xyz); o.dir = positionOS.xyz; return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                half3 l = half3(_MainLightPosition.xyz);
                half up = saturate(d.y), sd = saturate(dot(half3(d), l));
                half3 haze = unity_FogColor.rgb;
                half3 c = lerp(haze, _Mid.rgb, saturate(1.0h - exp2(-up * 11.0h)));
                c = lerp(c, _Top.rgb, saturate(1.0h - exp2(-up * 2.6h)));
                // warm haze around the sun, strongest low down
                half g2 = sd * sd; half g4 = g2 * g2, glow = g4 * g4 * g4 * g2;
                c = lerp(c, _SunSide.rgb, glow * 0.5h * saturate(d.y * 26.0h));

                // clouds on a flat layer
                if (d.y > 0.02)
                {
                    float2 q = d.xz / (d.y + 0.14);
                    half big = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, q * 0.085 + float2(0.13, 0.37)).r;
                    half thin = smoothstep(0.42h, 0.85h, SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, q * 0.06 + float2(0.6, 0.1)).g);
                    half lit = SAMPLE_TEXTURE2D(_Clouds, sampler_Clouds, q * 0.085 + float2(0.13, 0.37) + l.xz * 0.022).r;
                    half edge = 1.0h - _CloudCover;
                    half k = smoothstep(edge, edge + 0.34h, big), far = saturate((d.y - 0.03) * 9.0h);
                    half shade = saturate(0.55h + (big - lit) * 3.2h);
                    half3 cc = lerp(_CloudDark.rgb, _CloudLit.rgb, shade) + _SunSide.rgb * (glow * 0.5h * (1.0h - k));
                    cc = lerp(haze, cc, 0.35h + 0.65h * saturate(d.y * 5.0h));
                    c = lerp(c, cc, k * 0.86h * far);
                    c = lerp(c, _CloudLit.rgb * 0.96h, thin * 0.16h * far * (1.0h - k));
                }

                // the sun itself
                half disc = smoothstep(0.99975h, 0.99990h, sd), halo = exp2((sd - 1.0h) * 900.0h) * 0.7h + exp2((sd - 1.0h) * 90.0h) * 0.22h;
                c += _SunSide.rgb * (halo + disc * 14.0h * _Disc);

                // mountains
                float az = atan2(d.x, d.z) * 57.29578 - _RangeAzimuth.x; az -= 360.0 * round(az / 360.0);
                float u = az / _RangeAzimuth.y;
                if (abs(u) < 1.0 && d.y < _RangeHeight * 1.05 && d.y > -0.02)
                {
                    float2 q = float2(u * 0.5 + 0.5, saturate(d.y / _RangeHeight));
                    half4 m = SAMPLE_TEXTURE2D_LOD(_Range, sampler_Range, q, 0);
                    half3 rock = lerp(half3(0.13h, 0.17h, 0.25h), half3(0.98h, 0.93h, 0.90h), m.g) * (0.42h + 0.70h * m.b);
                    // the lower half of the mountains melts into the haze over the city
                    half air = saturate(_RangeHaze + (1.0h - _RangeHaze) * exp2(-q.y * 3.5h) * 1.1h);
                    c = lerp(c, lerp(rock, lerp(haze, c, saturate(d.y * 9.0h)), air), m.a * smoothstep(1.0h, 0.86h, abs(half(u))) * smoothstep(0.0h, 0.30h, half(q.y)));
                }
                // below the horizon only haze
                c = lerp(c, haze, saturate(-d.y * 30.0h + 0.0h) + (d.y < 0.0 ? 1.0h : 0.0h) * 0.0h);
                return half4(c, 1.0h);
            }
            ENDHLSL
        }
    }
}
