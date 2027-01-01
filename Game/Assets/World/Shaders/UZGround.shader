// All ground of the city in one material: asphalt, pavements, kerbs, grass, soil and the paint and stains on top.
// Vertex data (see GV in GroundBuilder.cs):
//   COLOR      rgb colour change (0.5 = none), a = ambient occlusion (decals: brightness, 0.5 = none)
//   TEXCOORD0  texture position; decals: x = position across the lanes, y = strength of the tyre tracks under them
//   TEXCOORD1  layer, 1 = decal / 2 = high above the ground / 3 = both, tyre tracks (decals: opacity), layer under a decal   (all / 255)
//   TEXCOORD2  x = position across the lanes; decals: place on the decal sheet
// _World is a map of the whole city from above: r = sun not blocked by buildings, g = by trees, b = open sky, a = tone.
Shader "UZ/Ground"
{
    Properties
    {
        [NoScaleOffset] _Ground ("Layers, A = smoothness", 2DArray) = "" {}
        [NoScaleOffset] _World ("City map: sun, trees, sky, tone", 2D) = "white" {}
        _WorldRect ("City map: x0, z0, 1/width, 1/depth", Vector) = (-1024, -1024, 0.00048828125, 0.00048828125)
        _Tracks ("Dark tyre tracks", Range(0, 0.6)) = 0.26
        _Gloss ("Shine", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "UZWorld.hlsl"
        TEXTURE2D_ARRAY(_Ground); SAMPLER(sampler_Ground);
        TEXTURE2D(_World); SAMPLER(sampler_World);
        CBUFFER_START(UnityPerMaterial)
            float4 _WorldRect; half _Tracks; half _Gloss;
        CBUFFER_END
        float _UzPaintEnd;                                  // set by CityWorld: from here on the ground has no paint
        struct Attributes
        {
            float4 positionOS : POSITION; half4 normalOS : NORMAL; half4 color : COLOR;
            float2 uv : TEXCOORD0; half4 info : TEXCOORD1; float2 uv2 : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            // 1 / size of a texture tile, per layer (GroundBuilder.Tile)
            static const float InvTile[12] = { 0.2, 0.25, 0.4166667, 0.3333333, 0.25, 0.25, 0.2083333, 1.0, 0.3333333, 1.0, 0.25, 0.0625 };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                float4 lane : TEXCOORD2;                    // decal uv, position across the lanes, tyre tracks
                nointerpolation half4 kind : TEXCOORD3;     // layer, decal, grass or soil, high above the ground
                float4 positionWSAndFog : TEXCOORD4;
                half3 normalWS : TEXCOORD5;
                half4 ambient : TEXCOORD6;                  // rgb, a = decal opacity
                float3 sunAt : TEXCOORD8;                   // place on the sun map
            #if defined(UZ_VERTEX_SHADOW)
                float4 shadowCoord : TEXCOORD7;
            #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                float4 info = floor(v.info * 255.0 + 0.5);
                bool decal = info.y == 1.0 || info.y == 3.0; half high = info.y > 1.5 ? 1.0h : 0.0h;
                float3 toCam = _WorldSpaceCameraPos - p;
                float dist = length(toCam);
                if (decal)
                {
                    // Depth only: pull paint a little towards the camera so it never flickers in the asphalt.
                    float4 near = TransformWorldToHClip(p + toCam * min(0.0035, 1.2 / max(dist, 1.0)));
                    o.positionCS.z = near.z / near.w * o.positionCS.w;
                    o.uv = p.xz * InvTile[(int)info.w];
                    o.lane = float4(v.uv2, v.uv);
                    o.kind = half4(info.w, 1, 0, high);
                    float end = max(_UzPaintEnd, 90.0);
                    o.ambient.a = v.info.z * saturate((end - dist) / (end * 0.45));
                    o.color = half4(v.color.rgb * 2.0h, v.color.a * 2.0h);
                }
                else
                {
                    o.uv = v.uv;
                    o.lane = float4(0, 0, v.uv2.x, v.info.z);
                    o.kind = half4(info.x, 0, info.x == 4.0 || info.x == 5.0 || info.x >= 10.0 ? 1 : 0, high);
                    o.color = half4(v.color.rgb * 2.0h, v.color.a);
                }
                o.normalWS = TransformObjectToWorldNormal(v.normalOS.xyz);
                // Hanging cables get thinner from 40 m on and are gone at 90 m, so they never flicker.
                if (!decal && info.w == 1.0) { p -= o.normalWS * (0.018 * saturate((dist - 40.0) / 50.0)); o.positionCS = TransformWorldToHClip(p); }
                o.ambient.rgb = max(0.0h, SampleSH(o.normalWS));
                o.positionWSAndFog = float4(p, ComputeFogFactor(o.positionCS.z));
                o.sunAt = UzSunAt(p);
            #if defined(UZ_VERTEX_SHADOW)
                o.shadowCoord = TransformWorldToShadowCoord(p);
            #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.positionWSAndFog.xyz;
                half4 a = SAMPLE_TEXTURE2D_ARRAY(_Ground, sampler_Ground, i.uv, i.kind.x);
                half4 w = SAMPLE_TEXTURE2D(_World, sampler_World, (p.xz - _WorldRect.xy) * _WorldRect.zw);
                w.rgb = max(w.rgb, i.kind.w);                 // the overpass stands above the shadows of the map
                half3 albedo = a.rgb * i.color.rgb * lerp(0.80h + 0.40h * w.a, 0.66h + 0.68h * w.a, i.kind.z);
                albedo *= 1.0h + i.kind.z * (w.a - 0.5h) * half3(-0.42h, 0.10h, -0.30h);
                half smooth = a.a;
                half ao = w.b;

                // Two dark tyre tracks and a faint oil line in every lane.
                half x = abs(frac(i.lane.z) - 0.5h);
                half tr = x - 0.225h; half track = saturate(1.0h - tr * tr * 90.0h), oil = saturate(1.0h - x * x * 60.0h);
                half wear = i.lane.w * (track * track + 0.55h * oil * oil);
                albedo *= 1.0h - _Tracks * wear;
                smooth += 0.10h * wear;

                float2 dx = ddx(i.lane.xy), dy = ddy(i.lane.xy);
                UNITY_BRANCH
                if (i.kind.y > 0.5h)
                {
                    half4 d = SAMPLE_TEXTURE2D_ARRAY_GRAD(_Ground, sampler_Ground, i.lane.xy, 7, dx, dy);
                    half k = d.a * i.ambient.a;
                    albedo = lerp(albedo, d.rgb * i.color.a, k);
                    smooth = lerp(smooth, 0.36h, k);
                }
                else ao *= i.color.a;

                half fade;
            #if defined(UZ_VERTEX_SHADOW)
                half s = UzShadow(i.shadowCoord, p, fade);
            #else
                half s = UzShadow(float4(0, 0, 0, 0), p, fade);
            #endif
                UNITY_BRANCH
                if (_UzSunInfo.x > 0.5)
                {
                    half trees = 1.0h;
                    UNITY_BRANCH
                    if (fade > 0.01h) trees = UzTrees(i.sunAt);
                    s = min(lerp(s, trees, fade), UzHouses(i.sunAt));
                }
                else s = min(lerp(s, w.g, fade), w.r);        // the afternoon that the map was made for

                half3 n = normalize(i.normalWS);
                half3 l = half3(_MainLightPosition.xyz);
                half3 sun = _MainLightColor.rgb * s;
                half nl = saturate(dot(n, l));
                half3 light = sun * nl + i.ambient.rgb * ao;
                UNITY_BRANCH
                if (_UzNight.x > 0.0)
                {
                    light += UzLamps(p, n);
                    UNITY_BRANCH
                    if (_UzBeamColor.a > 0.0h) light += UzBeam(p, n);
                }
                half3 color = albedo * light;

                // Low sun on asphalt: a soft streak towards the sun, and the sky at flat angles.
                float3 v = normalize(_WorldSpaceCameraPos - p);
                half3 h = half3(normalize(float3(l) + v));
                half nh = saturate(dot(n, h)), lh = saturate(dot(l, h));
                // 32 bits: with 16 this divides by nothing in the middle of the streak on smooth ground.
                float rough = max(1.0 - smooth, 0.08); rough *= rough; float r2 = rough * rough;
                float dn = nh * nh * (r2 - 1.0) + 1.0001;
                half spec = half(min(r2 / (dn * dn * max(0.1, lh * lh) * (rough * 4.0 + 2.0)), 12.0));
                half nv = saturate(dot(n, half3(v))), fr = 1.0h - nv; fr *= fr; fr *= fr;
                color += sun * (nl * spec * 0.045h * _Gloss) + i.ambient.rgb * (fr * smooth * 0.55h * _Gloss * ao);

                color = MixFog(color, i.positionWSAndFog.w);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float3 _LightDirection;
            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 p = TransformObjectToWorld(v.positionOS.xyz), n = TransformObjectToWorldNormal(v.normalOS.xyz);
                float4 cs = TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return cs;
            }
            half4 Frag() : SV_Target { return 0; }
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
            float4 Vert(Attributes v) : SV_POSITION { return TransformObjectToHClip(v.positionOS.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
