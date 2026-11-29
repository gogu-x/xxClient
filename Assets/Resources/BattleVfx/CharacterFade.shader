Shader "XiuXian/Battle/CharacterFade"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha cutoff", Range(0,1)) = .05
        _MawGlow ("Maw markings", 2D) = "black" {}
        [HideInInspector] _BattlePalette ("Battle palette", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "CombatantPalette.cginc"
            sampler2D _MainTex, _MawGlow;
            half _BattlePalette;
            float4 _MainTex_ST, _Color;
            half _Cutoff;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 light : TEXCOORD1; float4 screen : TEXCOORD2; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                float3 normal = UnityObjectToWorldNormal(v.normal);
                o.light = ShadeSH9(float4(normal, 1)) + _LightColor0.rgb * saturate(dot(normal, normalize(_WorldSpaceLightPos0.xyz)));
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                // 固定的 4x4 网点退场，保留深度写入，避免多层透明角色排序穿帮。
                float2 p = floor(i.screen.xy / i.screen.w * _ScreenParams.xy);
                float2 a = fmod(p, 2), b = fmod(floor(p / 2), 2);
                float low = fmod(2 * a.x + 3 * a.y, 4);
                float high = fmod(2 * b.x + 3 * b.y, 4);
                clip(_Color.a - (low * 4 + high + .5) / 16);
                fixed4 tex = tex2D(_MainTex, i.uv);
                clip(tex.a - _Cutoff);
                half3 color = CombatantAlbedo(tex.rgb, _BattlePalette) * i.light;
                if (_BattlePalette > 1.5h) color += MawGlow(tex2D(_MawGlow, i.uv).rgb);
                return fixed4(color * _Color.rgb, 1);
            }
            ENDCG
        }
    }
}
