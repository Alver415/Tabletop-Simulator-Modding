// A thin bright ring with a soft inner wake per particle, additive, in the particle's color: a shockwave (XMageEffects.cs).
Shader "XMage/Ring"
{
    Properties { _Width ("Width", Float) = 0.05 _Wake ("Wake", Float) = 0.3 _Strength ("Strength", Float) = 1 }
    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Width, _Wake, _Strength;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv * 2 - 1; o.color = v.color; return o; }
            fixed4 frag(v2f i) : SV_Target
            {
                float r = length(i.uv), rim = 1 - _Width * 2;
                float line_ = saturate(1 - abs(r - rim) / _Width);
                float wake = r < rim ? saturate(1 - (rim - r) / _Wake) : 0;
                float a = (line_ * line_ + wake * wake * 0.35) * _Strength;
                // Its middle burns white where it is strong.
                float white = saturate(_Strength - 1) * pow(line_, 4) * 0.5;
                return fixed4((i.color.rgb * a + white) * i.color.a, a);
            }
            ENDCG
        }
    }
}
