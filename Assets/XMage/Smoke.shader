// A soft ragged puff per particle, in the particle's color: smoke, dust, corruption (XMageEffects.cs).
Shader "XMage/Smoke"
{
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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
            v2f vert(appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv * 2 - 1; o.color = v.color; return o; }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float cloud = noise(i.uv * 2.3 + 7) * 0.6 + noise(i.uv * 5.1 + 3) * 0.4;
                float a = smoothstep(0.15, 0.75, (1 - length(i.uv)) * (0.55 + cloud));
                return fixed4(i.color.rgb * (0.75 + 0.4 * cloud), i.color.a * a);
            }
            ENDCG
        }
    }
}
