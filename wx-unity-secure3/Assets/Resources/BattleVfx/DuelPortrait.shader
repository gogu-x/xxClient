Shader "XiuXian/DuelPortrait"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Portrait ("Portrait", 2D) = "white" {}
        _Crop ("Center and span", Vector) = (.5,.5,1,1)
        _Rim ("Faction", Color) = (.4,.8,.7,1)
        _Health ("Health fraction", Range(0,1)) = 1
        _Selected ("Selected", Float) = 0
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer tint", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off Lighting Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment frag
            #include "UnitySprites.cginc"
            sampler2D _Portrait;
            float4 _Crop;
            fixed4 _Rim;
            float _Health, _Selected;
            fixed4 frag(v2f IN) : SV_Target
            {
                float2 p = IN.texcoord * 2 - 1;
                float radius = length(p);
                float aa = max(fwidth(radius), .002);
                float alpha = 1 - smoothstep(.99-aa, .99+aa, radius);
                fixed4 face = tex2D(_Portrait, _Crop.xy + p * .5 * _Crop.zw);
                fixed3 field = lerp(_Rim.rgb * .20, _Rim.rgb * .66, saturate(.7 + p.y * .4 - radius * .36));
                fixed3 color = lerp(field, face.rgb, face.a);
                fixed3 ink = fixed3(.085,.105,.10);
                fixed3 gold = fixed3(.91,.79,.53);
                color = lerp(color, ink, smoothstep(.79-aa,.79+aa,radius));
                // Clockwise from twelve. Leave a small visible sliver at positive critical HP.
                float angle = frac(atan2(p.x, p.y) * .15915494 + 1);
                float fill = _Health <= 0 ? 0 : _Health >= 1 ? 1 :
                    1 - smoothstep(max(_Health,.012)-aa*.16, max(_Health,.012)+aa*.16, angle);
                fixed3 track = lerp(ink, _Rim.rgb, fill);
                color = lerp(color, track, smoothstep(.825-aa,.825+aa,radius));
                color = lerp(color, lerp(ink,gold,_Selected), smoothstep(.94-aa,.94+aa,radius));
                return fixed4(color * IN.color.rgb, alpha * IN.color.a);
            }
            ENDCG
        }
    }
}
