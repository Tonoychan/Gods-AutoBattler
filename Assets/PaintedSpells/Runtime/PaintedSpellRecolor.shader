// Painted Spells — sprite shader with live recolouring. Works in URP (2D and Universal renderers) and in the
// Built-in pipeline: one SubShader for each. Driven by the PaintedSpell component; you can also put it on any sprite.
//   _Hue         hue rotation in degrees (-180..180): the bright cores stay near white, so the glow survives
//   _Saturation  0 = grey, 1 = as painted, 2 = more vivid
//   _Brightness  multiplies the colour (glow strength)
//   _Tint        colour multiplied in; _TintAmount 0..1 blends from the hue-shifted colour to fully tinted
//   blend:       Normal (alpha) or Additive — two materials in Runtime/, picked by PaintedSpell.additive
Shader "PaintedSpells/Recolor"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Hue ("Hue Shift (degrees)", Range(-180, 180)) = 0
        _Saturation ("Saturation", Range(0, 2)) = 1
        _Brightness ("Brightness", Range(0, 3)) = 1
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _TintAmount ("Tint Amount", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }
    // URP (Universal and 2D renderers): the same unlit pass, tagged for the pipeline
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "True" "PreviewType" = "Plane" }
        Cull Off ZWrite Off Lighting Off
        Blend [_SrcBlend] [_DstBlend]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Hue, _Saturation, _Brightness, _TintAmount, _DstBlend;
            fixed4 _Tint;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; return o; }

            // hue rotation about the grey axis (keeps luminance roughly, cheap)
            float3 hue(float3 c, float deg)
            {
                float a = radians(deg), s = sin(a), k = cos(a);
                float3 w = float3(0.57735, 0.57735, 0.57735);
                return c * k + cross(w, c) * s + w * dot(w, c) * (1 - k);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                float3 rgb = hue(c.rgb, _Hue);
                float l = dot(rgb, float3(0.299, 0.587, 0.114));
                rgb = lerp(l.xxx, rgb, _Saturation);
                rgb = lerp(rgb, l * _Tint.rgb * 1.6, _TintAmount);
                rgb = max(rgb * _Brightness, 0);
                // additive (DstBlend = One): premultiply so the alpha still shapes the light
                if (_DstBlend == 1) rgb *= c.a;
                return fixed4(rgb, c.a);
            }
            ENDCG
        }
    }
    // Built-in render pipeline
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "True" "PreviewType" = "Plane" }
        Cull Off ZWrite Off Lighting Off
        Blend [_SrcBlend] [_DstBlend]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Hue, _Saturation, _Brightness, _TintAmount, _DstBlend;
            fixed4 _Tint;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.color = v.color; return o; }

            // hue rotation about the grey axis (keeps luminance roughly, cheap)
            float3 hue(float3 c, float deg)
            {
                float a = radians(deg), s = sin(a), k = cos(a);
                float3 w = float3(0.57735, 0.57735, 0.57735);
                return c * k + cross(w, c) * s + w * dot(w, c) * (1 - k);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                float3 rgb = hue(c.rgb, _Hue);
                float l = dot(rgb, float3(0.299, 0.587, 0.114));
                rgb = lerp(l.xxx, rgb, _Saturation);
                rgb = lerp(rgb, l * _Tint.rgb * 1.6, _TintAmount);
                rgb = max(rgb * _Brightness, 0);
                // additive (DstBlend = One): premultiply so the alpha still shapes the light
                if (_DstBlend == 1) rgb *= c.a;
                return fixed4(rgb, c.a);
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
