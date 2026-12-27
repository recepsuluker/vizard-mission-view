// Copyright (c) 2026 Recep Suluker, ISC License
// The Sun of a recording that has no Sun: a disc of the true size with a glow, always facing the camera.
Shader "MissionView/Sun"
{
    Properties
    {
        _Size ("Width of the square against the disc", Float) = 40
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-60" "IgnoreProjector" = "True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcColor
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Size;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 place : TEXCOORD0;
            };

            v2f vert (float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.place = uv * 2 - 1;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float distance = length(i.place);
                float disc = 1 - smoothstep(0.9 / _Size, 1.3 / _Size, distance);
                float fade = saturate(1 - distance);
                float glow = 0.75 * exp(-distance * 26) + 0.22 * exp(-distance * 6);
                return fixed4(saturate(disc + glow * fade * float3(1, 0.88, 0.68)), 1);
            }
            ENDCG
        }
    }
}
