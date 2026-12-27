// Copyright (c) 2026 Recep Suluker, ISC License
// The glow of the air around the edge of a planet, drawn on the inside of a sphere around it.
Shader "MissionView/Air"
{
    Properties
    {
        _AirColor ("Air", Color) = (0.3, 0.58, 1, 1)
        _Center ("Center and radius", Vector) = (0, 0, 0, 1)
        _Sun ("Direction of the Sun", Vector) = (1, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }
        Cull Front
        ZWrite Off
        Blend One OneMinusSrcColor
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _AirColor, _Center, _Sun;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 ray : TEXCOORD0;
            };

            v2f vert (float4 vertex : POSITION)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.ray = mul(unity_ObjectToWorld, vertex).xyz - _WorldSpaceCameraPos;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 ray = normalize(i.ray);
                float3 toCenter = (_Center.xyz - _WorldSpaceCameraPos) / _Center.w; // In planet radii
                float ahead = max(dot(toCenter, ray), 0);
                float3 closest = ray * ahead - toCenter;          // Lowest point of the line of sight
                float radius = length(closest);
                float height = max(radius - 1, 0);
                float light = dot(closest / radius, _Sun.xyz);
                float glow = 0.95 * exp(-height / 0.0055) + 0.5 * exp(-height / 0.021);
                glow *= saturate(1 - height / 0.1);               // Ends inside the sphere
                float3 color = lerp(float3(1, 0.42, 0.18), _AirColor.rgb, smoothstep(-0.12, 0.2, light));
                color = lerp(color, float3(0.85, 0.94, 1), exp(-height / 0.004) * 0.45);
                return fixed4(saturate(color * glow * smoothstep(-0.28, 0.3, light) * _Sun.w * _AirColor.a), 1);
            }
            ENDCG
        }
    }
}
