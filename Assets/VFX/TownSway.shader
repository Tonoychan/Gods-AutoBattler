// A sprite shader for Town buildings whose cloth moves: up to 4 rectangles of the texture (banners, flags) ripple.
// Axis 0 = a banner hanging from its top edge (sways sideways, more toward the bottom);
// axis 1 = a flag fixed at its left edge (ripples up and down, more toward the free end).
// Each rectangle's outer 20% fades the ripple out so the wall around it barely moves.
// No LightMode tag, so it renders as SRPDefaultUnlit in URP (2D and Forward), like Custom/AdditiveSprite.
Shader "Custom/TownSway"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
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
            // per renderer (MaterialPropertyBlock): rect = (uMin, vMin, uMax, vMax); param = (amplitude in uv, waves across, speed, axis)
            float4 _SwayRect[4];
            float4 _SwayParam[4];
            float _SwayCount;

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
                float2 uv = i.uv;
                for (int k = 0; k < 4; k++)
                {
                    if (k >= (int)_SwayCount) break;
                    float4 r = _SwayRect[k];
                    float4 p = _SwayParam[k];
                    if (uv.x < r.x || uv.x > r.z || uv.y < r.y || uv.y > r.w) continue;
                    float w = r.z - r.x, h = r.w - r.y;
                    float t = _Time.y * p.z + k * 1.7;
                    if (p.w < 0.5)
                    {
                        // banner: pinned at the top, sideways ripple growing toward the bottom
                        float hang = saturate((r.w - uv.y) / h);
                        float fade = smoothstep(0, 0.2 * w, uv.x - r.x) * smoothstep(0, 0.2 * w, r.z - uv.x);
                        uv.x += sin(t + hang * p.y * 6.2832) * p.x * hang * fade;
                    }
                    else
                    {
                        // flag: pinned at the left, up-and-down ripple growing toward the free end
                        float along = saturate((uv.x - r.x) / w);
                        float fade = smoothstep(0, 0.2 * h, uv.y - r.y) * smoothstep(0, 0.2 * h, r.w - uv.y);
                        uv.y += sin(t - along * p.y * 6.2832) * p.x * along * fade;
                    }
                }
                return tex2D(_MainTex, uv) * i.color;
            }
            ENDCG
        }
    }
}
