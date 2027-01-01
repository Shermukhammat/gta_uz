// The light of other cars' headlights on the road: one flat piece in front of every car, all in one mesh (CarLights.cs). It multiplies what is already
// there, so the road, its lines and its cracks get brighter as if the light fell on them. Only drawn at night.
//   POSITION = place in the city, y = height of the car; the road is found on the lamp map      TEXCOORD0 = metres to the right and ahead of the lamps
//   TEXCOORD1 = direction of the car (x, z), half the distance of its lamps, brightness
Shader "UZ/LightPool"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Pool"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor One, Zero One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UZWorld.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 info : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 world : TEXCOORD0; float2 uv : TEXCOORD1; nointerpolation float4 info : TEXCOORD2; half3 there : TEXCOORD3; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz;
                // The road ahead goes up and down: its height stands in the lamp map. On a bridge the piece stays level with the car.
                float road = SAMPLE_TEXTURE2D_LOD(_UzLampMap, sampler_UzLampMap, (p.xz - _UzLampRect.xy) * _UzLampRect.zw, 0).a * 16.0 - 8.0;
                if (abs(road - p.y) > 2.5) road = p.y;
                o.world = float3(p.x, road + 0.22, p.z); o.positionCS = TransformWorldToHClip(o.world); o.uv = v.uv; o.info = v.info;
                half3 up = half3(0, 1, 0);
                o.there = max(half3(SampleSH(up)) + UzLamps(o.world, up) + half3(_MainLightColor.rgb) * (0.6h * saturate(half(_MainLightPosition.y))), 0.004h);      // light on the road without this car
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // the piece floats a little above the road: go on along the ray down to it
                float3 eye = _WorldSpaceCameraPos, d = i.world - eye; float over = max(eye.y - i.world.y, 0.02);
                float2 on = d.xz * min(0.22 / over, 3.0);
                float x = i.uv.x + dot(on, float2(i.info.y, -i.info.x)), z = i.uv.y + dot(on, i.info.xy);
                half3 light = half3(1.0h, 0.92h, 0.78h) * (half(i.info.w) * 0.45h * UzHeadlights(x, z, -0.6h, i.info.z, 34.0, 0.0h));
                return half4(light / i.there, 1.0h);
            }
            ENDHLSL
        }
    }
}
