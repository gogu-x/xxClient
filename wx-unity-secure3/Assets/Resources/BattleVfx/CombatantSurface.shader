Shader "XiuXian/Battle/CombatantSurface"
{
    Properties
    {
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal map", 2D) = "bump" {}
        _MawGlow ("Maw markings", 2D) = "black" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _BattlePalette ("Battle palette", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Standard addshadow
        #include "UnityStandardUtils.cginc"
        #include "CombatantPalette.cginc"
        sampler2D _MainTex, _BumpMap, _MawGlow;
        half4 _Color;
        half _BattlePalette;
        struct Input { float2 uv_MainTex; float3 viewDir; };

        void surf(Input i, inout SurfaceOutputStandard o)
        {
            half4 diffuse = tex2D(_MainTex, i.uv_MainTex);
            o.Albedo = CombatantAlbedo(diffuse.rgb, _BattlePalette) * _Color.rgb;
            o.Normal = UnpackScaleNormal(tex2D(_BumpMap, i.uv_MainTex), .68h);
            o.Smoothness = .24h;
            if (_BattlePalette > 1.5h)
            {
                half rim = 1.0h - saturate(dot(normalize(i.viewDir), o.Normal));
                half3 amber = MawGlow(tex2D(_MawGlow, i.uv_MainTex).rgb);
                o.Emission = (amber + half3(.25h, .105h, .032h) * rim * rim * rim) * _Color.rgb;
            }
            o.Alpha = diffuse.a * _Color.a;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
