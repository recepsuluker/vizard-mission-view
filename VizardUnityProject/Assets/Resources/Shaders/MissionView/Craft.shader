// Copyright (c) 2026 Recep Suluker, ISC License
// Metal, foil, glass and paint of the spacecraft. Mirrors a simple world of dark space, the lit planet and the Sun:
// the real scene has nothing near the spacecraft that Unity's reflections could show.
Shader "MissionView/Craft"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Picture", 2D) = "white" {}
        _BumpMap ("Relief", 2D) = "bump" {}
        _BumpScale ("Relief strength", Float) = 1
        _Metallic ("Metal", Range(0, 1)) = 0
        _Glossiness ("Smoothness", Range(0, 1)) = 0.5
        _EmissionMap ("Set by Vizard", 2D) = "black" {}
        _EmissionColor ("Shadow brightness", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex, _BumpMap;
        fixed4 _Color, _EmissionColor;
        half _BumpScale, _Metallic, _Glossiness;
        // Direction to the planet with the cosine of its angular radius, and the color of its lit side
        float4 _MissionPlanet, _MissionShine;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_BumpMap;
            float3 worldRefl;
            float3 worldNormal;
            float3 viewDir;
            INTERNAL_DATA
        };

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 color = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            o.Albedo = color.rgb;
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_BumpMap), _BumpScale);
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness * color.a;
            float3 mirror = WorldReflectionVector(IN, o.Normal);
            float3 facing = WorldNormalVector(IN, o.Normal);
            float blur = lerp(0.55, 0.04, _Glossiness);
            float planet = smoothstep(_MissionPlanet.w - blur, _MissionPlanet.w + blur, dot(mirror, _MissionPlanet.xyz));
            float3 world = float3(0.09, 0.1, 0.12) + planet * _MissionShine.rgb;
            float edge = pow(1 - saturate(dot(normalize(IN.viewDir), o.Normal)), 5);
            float3 tint = lerp(0.04 + 0.5 * edge, color.rgb, _Metallic);
            float3 bounce = saturate(dot(facing, _MissionPlanet.xyz) * 0.5 + 0.5) * _MissionShine.rgb * 0.45 + 0.05;
            o.Emission = world * tint * (0.35 + 0.65 * _Glossiness) + color.rgb * (1 - _Metallic) * bounce
                         + _EmissionColor.rgb * color.rgb;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
