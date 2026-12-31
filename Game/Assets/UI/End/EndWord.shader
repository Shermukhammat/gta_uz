// The big word at the end of a life or of a chase. Its letters are windows: behind them the sun of the logo goes down over the city, or the two
// lamps of a police car turn. Picture (Tools/ui/endwords.py): red = window, green = frame, blue = what stands in front, alpha = hills and tiles, or
// lit windows. The numbers come from EndWord.cs.
Shader "UZ/EndWord"
{
    Properties
    {
        [PerRendererData] _MainTex ("Word", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Sun ("Sun: x, y, radius, night", Vector) = (0.68, 0.5, 0.05, 0)
        _Red ("Red lamp: x, y, light, radius", Vector) = (0.09, 0.75, 0, 0.08)
        _Blue ("Blue lamp: x, y, light, is on", Vector) = (0.28, 0.75, 0, 0)
        _Shape ("Width / height, ground", Vector) = (5.4, 0.25, 0, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _Sun, _Red, _Blue, _Shape;

            struct appdata { float4 pos : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            v2f vert(appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.pos); o.color = v.color * _Color; o.uv = v.uv;
                return o;
            }

            // colours of the logo, linear
            #define CREAM  half3(1.0, 0.9047, 0.7157)
            half3 Ramp(half y, half3 a, half3 b, half3 c, half3 d, half3 e, half4 s)
            {
                half3 r = lerp(a, b, saturate(y / s.x));
                r = lerp(r, c, saturate((y - s.x) / (s.y - s.x)));
                r = lerp(r, d, saturate((y - s.y) / (s.z - s.y)));
                return lerp(r, e, saturate((y - s.z) / (s.w - s.z)));
            }

            half3 Sunset(float2 uv, half y, half4 m)
            {
                half night = _Sun.w;
                half3 day = Ramp(y, half3(1.0, 0.584, 0.068), half3(1.0, 0.205, 0.027), half3(0.871, 0.042, 0.188), half3(0.195, 0.036, 0.509), half3(0.011, 0.078, 0.552), half4(0.22, 0.48, 0.78, 1.0));
                half3 dark = lerp(lerp(half3(0.352, 0.023, 0.188), half3(0.069, 0.014, 0.195), saturate(y / 0.35)), half3(0.012, 0.004, 0.060), saturate((y - 0.35) / 0.65));
                half3 c = lerp(day, dark, night);
                float d = length(float2((uv.x - _Sun.x) * _Shape.x, uv.y - _Sun.y)) / (_Sun.z * _Shape.x);
                c = lerp(c, half3(1.0, 0.631, 0.162), exp(-max(d - 1.0, 0.0) * 1.15) * (1.0 - 0.85 * night) * 0.8);
                float soft = max(fwidth(d), 0.01);
                c = lerp(c, half3(1.0, 0.871, 0.434), saturate((1.0 - d) / soft + 0.5));
                c = lerp(c, lerp(half3(0.540, 0.028, 0.202), half3(0.042, 0.009, 0.133), night), m.a * 0.9);
                c = lerp(c, lerp(half3(0.023, 0.006, 0.080), half3(0.006, 0.002, 0.019), night), m.b);
                return lerp(c, lerp(half3(0.010, 0.651, 0.558), half3(0.005, 0.069, 0.125), night), m.a * m.b);      // the tiles of the domes
            }

            half3 Lamp(half3 c, float2 uv, float2 at, half light, half3 colour, half3 core)
            {
                float d = length(float2((uv.x - at.x) * _Shape.x, uv.y - at.y)) / (_Red.w * _Shape.x);
                c = lerp(c, colour * 0.16, saturate((1.0 - d) / 0.05));
                c += colour * (light * exp(-max(d - 0.2, 0.0) * 0.62) * 0.85);
                half k = saturate((d - 0.12) / 0.5); k = 1.0 - k * k * (3.0 - 2.0 * k);
                return lerp(c, core, k * light);
            }

            half3 Night(float2 uv, half y, half4 m)
            {
                half3 c = lerp(lerp(half3(0.144, 0.028, 0.323), half3(0.028, 0.010, 0.156), saturate(y / 0.4)), half3(0.006, 0.003, 0.030), saturate((y - 0.4) / 0.6));
                c = Lamp(c, uv, _Red.xy, _Red.z, half3(1.0, 0.018, 0.040), half3(1.0, 0.631, 0.552));
                c = Lamp(c, uv, _Blue.xy, _Blue.z, half3(0.014, 0.105, 1.0), half3(0.624, 0.776, 1.0));
                c = lerp(c, half3(0.004, 0.002, 0.014), m.b);
                return lerp(c, half3(1.0, 0.624, 0.171), m.a * m.b);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half4 m = tex2D(_MainTex, i.uv);
                half y = saturate((i.uv.y - _Shape.y) / (1.0 - _Shape.y));
                half3 c = _Blue.w > 0.5 ? Night(i.uv, y, m) : Sunset(i.uv, y, m);
                c = lerp(c, CREAM, m.g);
                return fixed4(saturate(c) * i.color.rgb, max(m.r, m.g) * i.color.a);
            }
            ENDCG
        }
    }
}
