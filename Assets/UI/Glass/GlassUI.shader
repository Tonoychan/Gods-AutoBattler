// Frosted glass for uGUI panels (Glass look, 2026-12-27): shows the blurred town behind the panel (_GlassBlurTex,
// written by GlassBlur), darkened a little so white text reads, with the sprite's own white edge and sheen on top.
// The sprite's alpha only shapes the panel: anything above ~5% counts as "inside".
Shader "UI/Glass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Darken ("Darken behind", Range(0, 1)) = 0.6
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; float4 screen : TEXCOORD2; };

            sampler2D _MainTex;
            sampler2D _GlassBlurTex;
            fixed4 _Color;
            float _Darken;
            float4 _ClipRect;

            v2f vert (appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                o.screen = ComputeScreenPos(o.vertex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 s = tex2D(_MainTex, i.uv) * i.color;
                float inside = saturate(tex2D(_MainTex, i.uv).a * 20.0);
                float2 suv = i.screen.xy / i.screen.w;
                fixed3 behind = tex2D(_GlassBlurTex, suv).rgb * _Darken;
                fixed4 c;
                // the project renders in linear colour: a flat 15% white frost reads far brighter than in the design,
                // so the faint fill is squared down while the edge line and sheen (higher alpha) stay crisp
                c.rgb = lerp(behind, s.rgb, saturate(s.a * s.a * 2.0));
                c.a = inside * i.color.a;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
