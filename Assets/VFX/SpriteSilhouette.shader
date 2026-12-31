// Fills a sprite's shape with one color (the SpriteRenderer color), added on top of what is behind it.
// Used for glow outlines / glow overlays on heroes (SpriteGlow). Renders in URP as SRPDefaultUnlit (no LightMode tag).
Shader "Custom/SpriteSilhouette"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Intensity ("Intensity", Float) = 1.15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha One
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
            float _Intensity;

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
                // faint stray pixels around the art (bg residue, frame smoothing) stack up over the 16 glow copies into
                // visible specks: drop alpha under ~10%, keep a soft edge above it
                float a = smoothstep(0.1, 0.3, tex2D(_MainTex, i.uv).a) * i.color.a;
                return fixed4(i.color.rgb * _Intensity, a);
            }
            ENDCG
        }
    }
}
