// Toon (cel) look for the code-drawn skill effects: the soft glow texture is cut into hard bands instead of a smooth
// fade: a thin dark rim, a solid colour body and a near-white core. Fading out erodes the shape from the edge inwards
// (the cutoff rises as the alpha drops) instead of turning see-through, like hand-drawn cartoon effects.
// Same inputs as Custom/AdditiveSprite (texture alpha = shape, vertex colour = colour + fade), so it swaps in place.
// No LightMode tag: renders as SRPDefaultUnlit in URP (2D and Forward).
Shader "Custom/ToonSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Cut ("Outer cutoff", Range(0, 1)) = 0.12
        _Rim ("Rim width", Range(0, 0.5)) = 0.08
        _Core ("Core from", Range(0, 1)) = 0.6
        _RimDark ("Rim darkness", Range(0, 1)) = 0.45
        _Erode ("Fade erosion", Range(0, 1)) = 0.75
        _Opacity ("Opacity", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Cut, _Rim, _Core, _RimDark, _Erode, _Opacity;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float shape = tex2D(_MainTex, i.uv).a;
                // fading out raises the cutoff: the shape shrinks to its core instead of going see-through
                float cut = _Cut + (1 - i.color.a) * _Erode;
                clip(shape - cut);
                fixed3 body = i.color.rgb;
                fixed3 c = shape < cut + _Rim ? body * (1 - _RimDark)              // thin dark outline
                         : shape > max(_Core, cut + _Rim * 2) ? lerp(body, 1, 0.75) // bright core
                         : body;                                                   // solid colour band
                return fixed4(c, saturate(i.color.a * 4) * _Opacity);              // near-opaque until the very end (soft glows: see-through)
            }
            ENDCG
        }
    }
}
