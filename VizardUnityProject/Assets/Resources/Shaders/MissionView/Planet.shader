// Copyright (c) 2026 Recep Suluker, ISC License
// Earth by day and by night: sunlight, sea glint, city lights, clouds and the haze of the air.
// Takes the Sun direction from the Mission View, so it does not depend on Unity's lights.
Shader "MissionView/Planet"
{
    Properties
    {
        _MainTex ("Day", 2D) = "white" {}
        _BumpMap ("Relief", 2D) = "bump" {}
        _LayerTex ("Water, city lights, clouds", 2D) = "black" {}
        _AirColor ("Air", Color) = (0.36, 0.62, 1, 1)
        _Clouds ("Clouds", Range(0, 1)) = 0.85
        _CloudTurn ("Cloud longitude", Float) = 0
        _Sun ("Direction of the Sun", Vector) = (1, 0, 0, 1)
        _Night ("Light on the night side", Float) = 0.03
        fInnerRadius ("Set by Vizard", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex, _BumpMap, _LayerTex;
            float4 _MainTex_ST, _AirColor, _Sun;
            float _Clouds, _CloudTurn, _Night;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 tangent : TEXCOORD2;
                float3 toEye : TEXCOORD3;
            };

            v2f vert (appdata_tan v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.tangent = float4(UnityObjectToWorldDir(v.tangent.xyz), v.tangent.w * unity_WorldTransformParams.w);
                o.toEye = _WorldSpaceCameraPos - mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 up = normalize(i.normal);
                float3 eye = normalize(i.toEye);
                float3 sun = _Sun.xyz;
                float3 along = normalize(i.tangent.xyz), across = cross(up, along) * i.tangent.w;
                float3 bump = UnpackNormal(tex2D(_BumpMap, i.uv));

                float3 layers = tex2D(_LayerTex, i.uv).rgb;
                float2 cloudPlace = i.uv + float2(_CloudTurn, 0);
                // The clouds throw their shadow away from the Sun
                float2 shift = float2(dot(along, sun), dot(across, sun)) * 0.0012;
                float cloud = tex2D(_LayerTex, cloudPlace).b * _Clouds;
                float cloudShadow = tex2D(_LayerTex, cloudPlace + shift).b * _Clouds;
                float water = layers.r;

                float3 ground = normalize(bump.x * along + bump.y * across + bump.z * up);
                ground = normalize(lerp(ground, up, water));
                float height = dot(up, sun);                      // Sine of the Sun's elevation
                float direct = saturate(dot(ground, sun) * 1.15) * smoothstep(-0.06, 0.12, height);
                float day = smoothstep(-0.12, 0.25, height);

                float3 color = tex2D(_MainTex, i.uv).rgb;
                float gray = dot(color, float3(0.3, 0.59, 0.11));
                color = max(0, lerp(gray.xxx, color, 1.2));      // The photograph is flat: a little more color
                color = lerp(color, color * float3(0.5, 0.72, 0.98) + float3(0, 0.012, 0.03), water);
                float3 lit = color * (direct * (1 - 0.45 * cloudShadow) + _Night);

                float3 middle = normalize(sun + eye);
                float shine = saturate(dot(up, middle));
                float glint = water * (0.5 * pow(shine, 260) + 0.12 * pow(shine, 26)) * smoothstep(0, 0.2, height);
                lit += glint * float3(1, 0.93, 0.8) * _Sun.w;

                float3 white = float3(0.97, 0.98, 1) * (saturate(height * 1.25 + 0.05) * day + _Night);
                lit = lerp(lit, white, cloud);

                // Low sunlight is red
                float dusk = saturate(1 - abs(height - 0.03) / 0.16);
                lit = lerp(lit, lit * float3(1.25, 0.72, 0.48), dusk * 0.6);

                float3 lamps = layers.g * float3(1, 0.74, 0.4) * (1 - day) * (1 - 0.75 * cloud) * 1.35;
                lit += lamps;

                // Air: thicker towards the edge of the disc
                float edge = 1 - saturate(dot(up, eye));
                float air = 0.09 + 0.75 * pow(edge, 3.2);
                float3 sky = lerp(float3(1, 0.5, 0.26), _AirColor.rgb, smoothstep(-0.05, 0.28, height));
                lit = lerp(lit, sky, air * smoothstep(-0.16, 0.35, height) * _AirColor.a);
                return fixed4(lit * _Sun.w, 1);
            }
            ENDCG
        }
    }
    Fallback "VertexLit"
}
