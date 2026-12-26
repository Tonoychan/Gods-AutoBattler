// One Kawase blur step (GlassBlur runs it a few times on a quarter-size copy of the town): four diagonal taps
// _Offset texels apart.
Shader "Hidden/GlassBlurPass"
{
    Properties { _MainTex ("Source", 2D) = "white" {} _Offset ("Offset", Float) = 1 }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Offset;
            fixed4 frag (v2f_img i) : SV_Target
            {
                float2 d = _MainTex_TexelSize.xy * (_Offset + 0.5);
                fixed4 c = tex2D(_MainTex, i.uv + float2( d.x,  d.y));
                c += tex2D(_MainTex, i.uv + float2(-d.x,  d.y));
                c += tex2D(_MainTex, i.uv + float2( d.x, -d.y));
                c += tex2D(_MainTex, i.uv + float2(-d.x, -d.y));
                return c * 0.25;
            }
            ENDCG
        }
    }
}
