// Sprite shader with a white hit flash (_Flash 0..1), used for blocks, monsters and the cannon.
// Monsters (_Live 1) also breathe: the body bends instead of scaling. The feet stay planted, the belly swells
// on each breath and the head sways a touch, more the higher up the body. It is done per pixel (sprites are
// plain quads): the quad grows a little so the swell has room, and each pixel looks up where it came from.
Shader "MT/SpriteFlash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Flash ("Flash", Range(0,1)) = 0
        _Live ("Living", Float) = 0 _Breathe ("Breathe", Float) = 0 _Sway ("Sway", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Flash, _Live, _Breathe, _Sway;
            struct a { float4 v : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 p : SV_POSITION; fixed4 c : COLOR; float2 uv : TEXCOORD0; };
            static const float GROW = 1.06;
            v2f vert(a i)
            {
                float g = lerp(1, GROW, _Live);
                i.v.xy *= g;                                  // pivot is the centre
                v2f o; o.p = UnityObjectToClipPos(i.v); o.c = i.c;
                o.uv = lerp(i.uv, (i.uv - 0.5) * g + 0.5, _Live);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;
                if (_Live > 0.5)
                {
                    float vs = uv.y / (1 + 0.45 * _Breathe);          // the top rises a touch on the in-breath
                    float belly = exp(-pow((vs - 0.4) / 0.24, 2));    // the swell is widest at the belly
                    float us = 0.5 + (uv.x - 0.5 - _Sway * vs * vs) / (1 + _Breathe * belly);
                    uv = float2(us, vs);
                    if (any(uv < 0) || any(uv > 1)) return 0;
                }
                fixed4 t = tex2D(_MainTex, uv) * i.c;
                t.rgb = lerp(t.rgb, 1, _Flash * 0.75);
                t.rgb *= t.a; return t;
            }
            ENDCG
        }
    }
}
