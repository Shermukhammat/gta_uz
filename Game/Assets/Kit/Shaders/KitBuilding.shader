// Buildings and street props of the city kit.
// _BaseMap: colour, A = where the paint colour (vertex colour) applies.
// _DetailMap: RG = normal, B = smoothness (over 0.75 = glass, 1 = mirror glass of towers), A = height in texels (0.5 = wall plane), used for small sun shadows
// inside window openings and under balconies, so flat walls look deep at any distance and for any sun direction.
// Vertex colour: RGB = paint colour (square root coded), A = ambient occlusion. No tangents needed: walls are upright.
// With _Windows the three lowest bits of R, G and B are no colour: they say which window or sign this is (Blender/kit/windows.py), so that every
// window goes on and off by itself at night. The sheet of the far houses has a picture of these numbers (_KitIds) instead.
Shader "UZ/KitBuilding"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("Colour, A = paint mask", 2D) = "white" {}
        [NoScaleOffset] _DetailMap ("Normal RG, smooth B, height A", 2D) = "gray" {}
        _NormalScale ("Normal strength", Range(0, 2)) = 1
        _ReliefTexels ("Height range in UV", Vector) = (0.03125, 0.03125, 0, 0)
        _Relief ("Small sun shadows", Range(0, 1)) = 1
        _Reflect ("Sky reflection", Range(0, 3)) = 1.4
        _Bright ("Brightness", Range(0.5, 1.5)) = 1
        _Windows ("Corner colours carry window numbers", Float) = 0
        [Toggle(_KIT_FAR)] _Far ("This is the sheet of the far houses", Float) = 0
        [NoScaleOffset] _KitIds ("Far houses: number, share and brightness of the window", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #pragma target 3.5
        #include "KitCommon.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DetailMap); SAMPLER(sampler_DetailMap);
        CBUFFER_START(UnityPerMaterial)
            half _NormalScale; float4 _ReliefTexels; half _Relief; half _Reflect; half _Bright; float4 _DetailMap_TexelSize; half _Windows; half _Far;
        CBUFFER_END
        TEXTURE2D(_KitIds);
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
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma shader_feature_local _KIT_FAR
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes { float4 positionOS : POSITION; half3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 positionWSAndFog : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tint : TEXCOORD3;         // paint colour, ambient occlusion
                half3 ambient : TEXCOORD4;
                float3 sunAt : TEXCOORD6;       // place on the sun map
                half4 window : TEXCOORD7;       // light behind it, a = how much of it shines where there is no glass; far houses: x = number of the house
            #if defined(KIT_VERTEX_SHADOW)
                float4 shadowCoord : TEXCOORD5;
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
                o.uv = v.uv;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                half3 paint = half3(v.color.rgb);
                if (_Windows > 0.5h)
                {
                    float3 c = floor(v.color.rgb * 255.0 + 0.5), low = c - floor(c / 8.0) * 8.0;
                    paint = half3((c - low + 3.5) / 253.0);
                    float id = low.x + low.y * 8.0, house = UzHouse(float2(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m23));
                #if defined(_KIT_FAR)
                    o.window.x = half(low.z > 6.5 ? id : house);
                #else
                    o.window = half4(UzWindow(low.z, id, house) * half(_UzNight.z), low.z > 3.5 ? 1.0h : low.z > 2.5 ? 0.3h : 0.0h);
                #endif
                }
                o.tint = half4(paint * paint, half(v.color.a));
                o.ambient = max(0.0h, SampleSH(o.normalWS));
                o.positionWSAndFog = float4(p, ComputeFogFactor(o.positionCS.z));
                o.sunAt = UzSunAt(p + o.normalWS * 1.6);      // out of the simple house that stands on the map
            #if defined(KIT_VERTEX_SHADOW)
                o.shadowCoord = TransformWorldToShadowCoord(p);
            #endif
                return o;
            }

        #if defined(_KIT_FAR)
            /// Windows of a far house: the picture says for every dot which window it belongs to. Its small copies stand beside it.
            half3 FarWindows(float2 uv, float2 dx, float2 dy, half house, half glass, half3 albedo)
            {
                float2 size = float2(1024.0, 512.0), ex = dx * size, ey = dy * size;
                half lod = half(0.5 * log2(max(max(dot(ex, ex), dot(ey, ey)), 1e-6)));
                float n = floor(clamp(lod + 0.5h, 0.0h, 4.0h)), k = exp2(-n);
                half4 w = LOAD_TEXTURE2D(_KitIds, int2(floor(uv * size * k) + (n > 0.5 ? float2(1024.0, 512.0 * k) : float2(0.0, 0.0))));
                float what = floor(w.r * 255.0 + 0.5), kind = floor(what / 64.0), id = what - kind * 64.0;
                bool sign = what > 254.5;
                half3 light = UzWindow(sign ? 4.0 : kind, id, house);
                half part = lerp(sign ? 1.0h : glass, half(w.g), saturate(lod + 1.0h));
                return light * (sign ? albedo : half3(1, 1, 1) * (w.b * w.b * 0.9h + 0.10h)) * (part * half(_UzNight.z));
            }
        #endif

            half4 Frag(Varyings i) : SV_Target
            {
            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(i.positionCS);
            #endif
                float3 p = i.positionWSAndFog.xyz;
                half4 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 d = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.uv);
                half3 albedo = a.rgb * lerp(half3(1, 1, 1), i.tint.rgb, a.a) * _Bright;

                // Wall frame: t = right seen from outside, b = up along the face.
                half3 n0 = normalize(i.normalWS);
                half3 t = half3(-n0.z, 0.0h, n0.x);
                half tl = dot(t, t);
                t = tl > 0.01h ? t * rsqrt(max(tl, 0.01h)) : half3(-1, 0, 0);
                half3 b = cross(t, n0);
                half2 nxy = (d.rg * 2.0h - 1.0h) * _NormalScale;
                half3 n = normalize(t * nxy.x + b * nxy.y + n0);

                Light sun = GetMainLight();
                half3 l = half3(sun.direction);
                half nl0 = dot(n0, l);
                half lit = saturate(dot(n, l)) * smoothstep(-0.02h, 0.08h, nl0);

                // A wall that looks away from the sun needs no shadows at all.
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                UNITY_BRANCH
                if (lit > 0.0h)
                {
                    // Small sun shadows from the height in the texture: once for the depth of this point, once for things sticking out.
                    float size = _DetailMap_TexelSize.z; half lod = half(0.5 * log2(max(max(dot(dx, dx), dot(dy, dy)) * size * size, 1.0)));
                    half h = d.a * 2.0h - 1.0h;
                    half2 lt = half2(dot(t, l), dot(b, l)) / max(nl0, 0.28h);
                    half t1 = max(-h, 0.0h);
                    half h1 = SAMPLE_TEXTURE2D_LOD(_DetailMap, sampler_DetailMap, i.uv + lt * (t1 * _ReliefTexels.xy), lod).a * 2.0h - 1.0h;
                    half h2 = SAMPLE_TEXTURE2D_LOD(_DetailMap, sampler_DetailMap, i.uv + lt * (0.24h * _ReliefTexels.xy), lod).a * 2.0h - 1.0h;
                    half shade = saturate((h1 - h - 0.55h * t1 - 0.02h) * 18.0h) * saturate(t1 * 20.0h);
                    shade = max(shade, saturate((h2 - h - 0.13h) * 9.0h));
                    lit *= 1.0h - shade * _Relief;
                #if defined(KIT_VERTEX_SHADOW)
                    lit *= KitSunShadow(i.shadowCoord, p);
                #else
                    lit *= KitSunShadow(float4(0, 0, 0, 0), p);
                #endif
                    UNITY_BRANCH
                    if (_UzSunInfo.x > 0.5) lit *= UzHouses(i.sunAt);
                }

                half ao = i.tint.a;
                half3 amb = i.ambient * ao;
                half3 light = sun.color * (lit * lerp(1.0h, ao, 0.35h)) + amb;
                UNITY_BRANCH
                if (_UzNight.x > 0.0)
                {
                    light += UzLamps(p, n) * ao;
                    UNITY_BRANCH
                    if (_UzBeamColor.a > 0.0h) light += UzBeam(p, n);
                }
                half3 color = albedo * light;

                // Glass and other smooth things.
                half smooth = d.b;
                half3 v = half3(normalize(_WorldSpaceCameraPos - p));
                half nv = saturate(dot(n, v));
                half fres = 1.0h - nv; fres *= fres; fres *= fres * (1.0h - nv);
                half glass = smoothstep(0.70h, 0.86h, smooth);
                half coat = saturate((smooth - 0.96h) * 30.0h);
                half f = lerp(0.02h + 0.25h * fres, lerp(0.085h, 0.24h, coat) + 0.75h * fres, glass) * smooth * smooth * _Reflect;
                half3 env = KitSky(reflect(-v, n), p, lerp(5.0h, 0.6h, smooth), i.ambient);
                color = color * (1.0h - saturate(f)) + env * (f * ao);
                color += sun.color * (KitGlint(n, l, v, smooth * 0.93h) * lit * lerp(0.03h, 0.12h, glass) * smooth);

                // Lamps behind the windows, signs.
                UNITY_BRANCH
                if (_UzNight.z > 0.0)
                {
                #if defined(_KIT_FAR)
                    color += FarWindows(i.uv, dx, dy, i.window.x, smoothstep(0.55h, 0.85h, smooth), albedo);
                #else
                    color += (albedo * 0.9h + 0.10h * glass) * i.window.rgb * max(glass, i.window.a);
                #endif
                }

                color = MixFog(color, i.positionWSAndFog.w);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return KitShadowClip(TransformObjectToWorld(v.positionOS.xyz), TransformObjectToWorldNormal(v.normalOS));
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
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 Vert(Attributes v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.positionOS.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
