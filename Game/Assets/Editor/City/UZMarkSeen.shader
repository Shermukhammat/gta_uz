// Editor only: used by CitySight to find out which chunks can be seen. Pass 0 fills the depth, pass 1 counts the visible
// pixels of every chunk in a buffer. The chunk number is in uv.x.
Shader "Hidden/UZ/MarkSeen"
{
    SubShader
    {
        Cull Off
        HLSLINCLUDE
        #pragma target 5.0
        #include "UnityCG.cginc"
        float4x4 _VP; uint _Row;
        struct V { float4 pos : SV_POSITION; nointerpolation float id : TEXCOORD0; };
        V Vert(float4 p : POSITION, float2 uv : TEXCOORD0) { V o; o.pos = mul(_VP, float4(p.xyz, 1)); o.id = uv.x; return o; }
        ENDHLSL
        Pass
        {
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            float4 Frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            ZWrite Off ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            RWStructuredBuffer<uint> _Marks : register(u1);
            [earlydepthstencil]
            float4 Frag(V i) : SV_Target { if (i.id >= 0) InterlockedAdd(_Marks[_Row + (uint)(i.id + 0.5)], 1); return 0; }
            ENDHLSL
        }
    }
}
