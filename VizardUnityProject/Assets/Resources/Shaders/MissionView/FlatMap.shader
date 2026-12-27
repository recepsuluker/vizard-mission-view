// Copyright (c) 2026 Recep Suluker, ISC License
// The dark map of the ground view, drawn from the water channel of the Earth layers.
Shader "MissionView/FlatMap"
{
    Properties
    {
        _MainTex ("Earth layers", 2D) = "black" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Sea ("Sea", Color) = (0.035, 0.075, 0.14, 1)
        _Land ("Land", Color) = (0.125, 0.235, 0.34, 1)
        _Coast ("Coast", Color) = (0.27, 0.45, 0.6, 1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _ClipRect;
            fixed4 _Color, _Sea, _Land, _Coast;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 place : TEXCOORD1;
                fixed4 color : COLOR;
            };

            v2f vert (appdata_full v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                o.place = v.vertex;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float water = tex2D(_MainTex, i.uv).r;
                float soft = max(fwidth(water), 0.08);
                float land = 1 - smoothstep(0.5 - soft, 0.5 + soft, water);
                float coast = 1 - saturate(abs(water - 0.5) / (soft * 0.9));
                fixed4 color = lerp(_Sea, _Land, land);
                color = lerp(color, _Coast, coast * 0.55);
                color.a = i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(i.place.xy, _ClipRect);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
