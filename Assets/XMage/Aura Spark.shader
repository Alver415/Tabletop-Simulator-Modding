// The sparks rising from the edge of a card waiting on a decision (Decision Aura): a soft round dot per particle,
// additive, in the particle's color times _Color (the decider's color, from the object's tint).
Shader "XMage/Aura Spark"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.78, 0.25, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv * 2 - 1;
                o.color = v.color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float a = saturate(1 - length(i.uv));
                a *= a;
                fixed4 c = i.color * _Color * a;
                return fixed4(c.rgb * c.a, c.a);
            }
            ENDCG
        }
    }
}
