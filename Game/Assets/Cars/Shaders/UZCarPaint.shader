// Everything on a car except the near glass, in one material and one forward pass.
//   _BaseMap  RGB colour, the paint area is white
//   _MaskMap  R paint, G metal, B lamp glow, A smoothness
//   vertex colour  R ambient occlusion, G road dust, B lamp: job * 16 + level 1..14 (Blender/cars/lamps.py), A number of the part (UZCarDent.hlsl)
//   _Number   what stands on the number plate (set by CarLook)
//   _LampsA   head, high, tail, brake     _LampsB  reverse, left, right, daytime      (set by CarRig). Left and right: 1 lit, 0.25 the dark half of the blinking
Shader "UZ/CarPaint"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap ("Colour (paint area white)", 2D) = "white" {}
        [NoScaleOffset] _MaskMap ("R paint, G metal, B lamp, A smoothness", 2D) = "black" {}
        [MainColor] _PaintColor ("Paint", Color) = (0.86, 0.87, 0.86, 1)
        _Reflect ("Reflection strength", Range(0, 3)) = 1.35
        _Horizon ("Horizon highlight", Range(0, 1)) = 0.25
        _Flake ("Metallic look of dark and silver paint", Range(0, 1)) = 0.55
        _DirtColor ("Road dust", Color) = (0.47, 0.42, 0.35, 1)
        _Dirt ("Dust amount", Range(0, 1)) = 0.22
        _Fill ("Sky light (cabin: more than 1, eyes get used to the shade)", Range(0, 4)) = 1
        _LampsA ("Lamps: head, high, tail, brake", Vector) = (0, 0, 0, 0)
        _LampsB ("Lamps: reverse, left, right, daytime", Vector) = (0, 0, 0, 0)
        _LampPower ("Lamp brightness", Range(0, 12)) = 4.5
        _Glow ("Cabin: dials and screens shine in their own colour", Range(0, 3)) = 0
        [HideInInspector] _Cull ("Back faces: 2 not drawn, 0 drawn", Float) = 2
        [HideInInspector] _Back ("Back faces look: 0 black (the driver's view), 1 inner side of the metal (parts are missing)", Float) = 0
        [HideInInspector] _Gone ("Parts that are gone, sum of 2^part; 14 = what is behind them stays hidden", Float) = 16384
        [HideInInspector] _Fold ("Folded bonnet: height, z of the hinge, 1 / length, shorter by", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dead ("Dead lamps: front left, front right, rear left, rear right", Vector) = (0, 0, 0, 0)
        _Number ("Number on the plate, see UZCarPlate.hlsl. x below 0: no plate", Vector) = (-1, 0, 0, 0)
        [HideInInspector] _Char ("Burnt", Float) = 0
        [HideInInspector] _Dent0 ("Dent 0: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push0 ("Dent 0: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent1 ("Dent 1: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push1 ("Dent 1: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent2 ("Dent 2: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push2 ("Dent 2: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent3 ("Dent 3: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push3 ("Dent 3: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent4 ("Dent 4: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push4 ("Dent 4: push", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Dent5 ("Dent 5: place, 1 / radius", Vector) = (0, 0, 0, 0)
        [HideInInspector] _Push5 ("Dent 5: push", Vector) = (0, 0, 0, 0)
    }

    HLSLINCLUDE
    #include "UZCarCommon.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _PaintColor;
        half4 _DirtColor;
        half4 _LampsA;
        half4 _LampsB;
        float4 _Number;
        half _Reflect;
        half _Horizon;
        half _Flake;
        half _Dirt;
        half _LampPower;
        half _Fill;
        half _Glow;
        half _Cull;
        half _Back;
        half4 _Dead;
        float _Gone;
        float4 _Fold;
        float4 _Dent0, _Dent1, _Dent2, _Dent3, _Dent4, _Dent5;
        float4 _Push0, _Push1, _Push2, _Push3, _Push4, _Push5;
        half _Char;
    CBUFFER_END
    #include "UZCarDent.hlsl"
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "IgnoreProjector" = "True" }
        LOD 200

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull] ZWrite On ZTest LEqual

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_MaskMap);
            #include "UZCarPlate.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 positionWS : TEXCOORD1;     // w = fog
                half4  normalWS   : TEXCOORD2;     // w = ambient occlusion
                half4  ambient    : TEXCOORD3;     // w = dust
                half4  lamp       : TEXCOORD4;     // light sent out by the lamp this surface belongs to, w = sun between the houses
                float4 place      : TEXCOORD5;     // where on the car, w = how damaged
            };

            // 1 where code == c
            half Is(half code, half c) { return saturate(1.0h - abs(code - c)); }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float part = CarPart(v.color.a);
                half hurt = CarDent(v.positionOS.xyz, v.normalOS, part);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                half3 n = half3(TransformObjectToWorldNormal(v.normalOS));
                if (_Back > 0.5h)                                       // parts are missing, so backs are drawn too: they step back a little, or a sheet and the back of its lining fight for the same place
                {
                    float3 away = p - _WorldSpaceCameraPos;
                    p += normalize(away) * (dot(away, float3(n)) > 0.0 ? 0.005 : 0.0);
                }
                o.positionCS = TransformWorldToHClip(p);
                o.positionWS = float4(p, ComputeFogFactor(o.positionCS.z));
                o.place = float4(v.positionOS.xyz, hurt);
                o.normalWS = half4(n, v.color.r * (1.0h - 0.35h * hurt));
                o.ambient = half4(SampleSH(n) * _Fill + CarNight(p, n, half(step(1.5h, _Fill))), v.color.g);

                float stored = floor(v.color.b * 255.0 + 0.5);          // job and level of the lamp: 0 none, 1 low beam, 2 high beam, 3 tail + brake, 4 tail, 5 brake, 6 reverse, 7 left, 8 right, 9 both beams, 11 daytime, 12 daytime + turn, 13 tail + brake + turn
                half code = half(floor(stored / 16.0)), gain = half(max(stored - 16.0 * floor(stored / 16.0) - 1.0, 0.0) / 7.0);
                half turn = v.positionOS.x < 0.0 ? _LampsB.y : _LampsB.z, lit = saturate(turn * 2.0h - 1.0h), calm = 1.0h - step(0.1h, turn);      // the turn light of this side; the white or red light of the same lamp waits until it is done
                half white = max(Is(code, 1.0h) * max(_LampsA.x, _LampsA.y * 0.8h), Is(code, 2.0h) * max(_LampsA.y, _LampsA.x * 0.10h));
                white = max(white, Is(code, 9.0h) * max(_LampsA.x * 0.8h, _LampsA.y));
                white = max(white, max(Is(code, 6.0h) * _LampsB.x * 0.8h, (Is(code, 11.0h) + Is(code, 12.0h) * calm) * _LampsB.w * (0.7h - 0.35h * _LampsA.x)));
                half red = (Is(code, 3.0h) + Is(code, 13.0h) * calm) * max(_LampsA.z * 0.11h, _LampsA.w * 0.32h);
                red = max(red, max(Is(code, 4.0h) * _LampsA.z * 0.10h, Is(code, 5.0h) * _LampsA.w * 0.32h));
                half amber = (Is(code, 7.0h) + Is(code, 8.0h) + Is(code, 12.0h) + Is(code, 13.0h)) * lit * 0.55h;
                o.lamp = half4((white * half3(1.0h, 0.93h, 0.80h) + red * half3(1.0h, 0.008h, 0.004h) + amber * half3(1.0h, 0.30h, 0.01h)) * (_LampPower * gain), CarSunlit(p));
                half dead = step(0.5h, code) * (1.0h - Is(code, 10.0h)) * CarDeadLamp(v.positionOS.xyz);
                o.lamp.rgb *= 1.0h - dead; o.ambient.w += 2.0h * dead;

                o.uv = v.uv + float2(CarPlateMark(v.uv), 0.0);
                if (CarGone(part)) o.positionCS = CarNowhere();
                return o;
            }

            half4 Frag(Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                // The inner side of a body panel. For the driver it is dark, so that no sky shines through a gap beside the lining.
                bool back = !IS_FRONT_VFACE(face, true, false);
                if (back && _Back < 0.5h) return half4(MixFog(i.ambient.rgb * 0.03h + 0.002h, i.positionWS.w), 1.0h);

                float2 uv = i.uv, dx = ddx(uv), dy = ddy(uv);
                bool plate = uv.x > 4.0; if (plate) uv.x -= 8.0;
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, uv);
                if (plate) albedo = CarPlate(uv, dx, dy);
                half ao = i.normalWS.w, paint = mask.r, metal = mask.g;
                if (i.ambient.w > 1.5h)                                                       // a lamp that was hit: cracks, and some of its glass is gone
                {
                    i.ambient.w -= 2.0h; half2 glass = CarShatter(i.place.xyz);
                    albedo = lerp(lerp(albedo * 0.75h, half3(0.010h, 0.010h, 0.011h), glass.y), half3(0.42h, 0.44h, 0.46h), glass.x * 0.8h);
                    metal *= 0.3h; mask.a *= 1.0h - 0.8h * glass.y; mask.b = 0.0h;
                }

                // burnt out: black, dull, no lamps
                albedo = lerp(albedo, half3(0.030h, 0.026h, 0.024h) + albedo * 0.05h, _Char);
                paint *= 1.0h - _Char; metal *= 1.0h - _Char; mask.a *= 1.0h - 0.8h * _Char; mask.b *= 1.0h - _Char;

                half3 n = normalize(i.normalWS.xyz);
                half3 v = half3(GetWorldSpaceNormalizeViewDir(i.positionWS.xyz));
                if (back) n = -n;
                half bare = 0.0h;
                if (_Dent0.w > 0.0)
                {
                    // crumpled metal: every triangle is flat and has sharp edges, the paint is scratched off
                    float3 flat_ = mul((float3x3)GetObjectToWorldMatrix(), cross(ddy(i.place.xyz), ddx(i.place.xyz)));
                    half3 f3 = half3(normalize(flat_ + 1e-9)); f3 = dot(f3, v) < 0.0h ? -f3 : f3;
                    half hurt = saturate(half(i.place.w) * 1.7h);
                    n = normalize(lerp(n, f3, hurt * 0.85h));
                    bare = CarScratch(i.place.xyz, half(i.place.w)) * saturate(half(i.place.w) * 2.2h) * (1.0h - _Char) * step(0.2h, paint);
                }
                half nv = saturate(dot(n, v));

                // paint: solid colours stay flat, darker and silver ones get the depth of a metallic base coat
                half lum = dot(_PaintColor.rgb, half3(0.3h, 0.6h, 0.1h));
                half flake = paint * _Flake * saturate(2.4h - 3.2h * lum);
                albedo *= lerp(half3(1, 1, 1), _PaintColor.rgb * (0.86h * lerp(1.0h, 0.45h + 0.85h * nv, flake)), paint);

                albedo = lerp(albedo, half3(0.33h, 0.335h, 0.34h), bare); metal = lerp(metal, 0.7h, bare); mask.a = lerp(mask.a, 0.55h, bare); paint *= 1.0h - bare;
                if (back) { albedo = albedo * 0.35h + 0.015h; ao *= 0.55h; mask.a = 0.3h; mask.b = 0.0h; metal = 0.0h; paint = 0.0h; }

                half dust = saturate(i.ambient.w * _Dirt * 1.6h) * (1.0h - _Char);
                dust *= max(paint, saturate(0.3h + 8.0h * albedo.g));          // tyres and black plastic stay dark, otherwise a tyre has the colour of the road and only the rim is seen
                albedo = lerp(albedo, _DirtColor.rgb, dust);
                half smooth = mask.a * (1.0h - 0.8h * dust);
                // where the surface bends within a pixel or two (panel edges, far away trim) the shine is spread, so nothing sparkles
                half3 bx = ddx(n), by = ddy(n);
                half bend = min(0.5h * (dot(bx, bx) + dot(by, by)), 0.35h), a4 = 1.0h - smooth;
                a4 *= a4;
                smooth = 1.0h - sqrt(sqrt(saturate(a4 * a4 + bend)));
                metal *= 1.0h - dust;

                Light sun = GetMainLight(CarShadowCoord(i.positionWS.xyz), i.positionWS.xyz, half4(1, 1, 1, 1));
                half nl = saturate(dot(n, sun.direction));
                half3 light = sun.color * (sun.shadowAttenuation * i.lamp.w * saturate(ao * 2.4h));     // no sun deep inside the gaps
                half edge = saturate(ao * 2.6h - 0.9h);                                       // thin edges of the gaps must not sparkle

                // body colour
                half3 color = albedo * (1.0h - 0.96h * metal) * (light * nl + i.ambient.rgb * ao);

                // clear coat / plastic / chrome: street reflection with fresnel, sun highlight
                half rough = 1.0h - smooth;
                half f = 1.0h - nv; f = f * f * f * f * f;
                half3 f0 = lerp(half3(0.04h, 0.04h, 0.04h), albedo, metal);
                half3 fres = f0 + (max(smooth.xxx, f0) - f0) * f;
                half3 r = reflect(-v, n);
                half3 env = UzMirror(CarEnvironment(r, rough, i.positionWS.xyz, i.positionCS));
                env *= 1.0h + _Horizon * paint * saturate(1.0h - abs(r.y - 0.08h) * 5.0h);
                half occ = saturate(ao * 1.25h + r.y * 0.25h) * lerp(ao, 1.0h, 0.35h);
                if (_UzNight.y > 0.0) env += UzLampMirror(i.positionWS.xyz, r, rough);
                color += env * fres * (occ * lerp(1.0h, _Reflect, paint));

                half spec = CarSpecular(n, sun.direction, v, max(rough, 0.09h));
                half broad = flake * CarSpecular(n, sun.direction, v, 0.42h) * 1.6h;
                color += light * nl * (edge * (spec * fres + broad * _PaintColor.rgb));

                color += (i.lamp.rgb + albedo * _Glow) * mask.b;
                color = MixFog(color, i.positionWS.w);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - p);
            #else
                float3 l = _LightDirection;
            #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l)));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Vert(float4 positionOS : POSITION, half4 color : COLOR) : SV_POSITION
            {
                float3 n = float3(0, 1, 0); float part = CarPart(color.a);
                CarDent(positionOS.xyz, n, part);
                if (CarGone(part)) return CarNowhere();
                return TransformObjectToHClip(positionOS.xyz);
            }
            half Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o; float part = CarPart(v.color.a);
                CarDent(v.positionOS.xyz, v.normalOS, part);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = half3(TransformObjectToWorldNormal(v.normalOS));
                if (CarGone(part)) o.positionCS = CarNowhere();
                return o;
            }
            half4 Frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
