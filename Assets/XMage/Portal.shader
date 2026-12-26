// A hole with a swirling, glowing edge per particle, in the particle's color. Its inside is dark and hides what is under it, so a
// card can fall in or come out (XMageEffects.cs).
Shader "XMage/Portal"
{
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -1, -1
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
                float r = length(i.uv), angle = atan2(i.uv.y, i.uv.x);
                // Arms that wind inwards, turning.
                float swirl = angle + log(max(r, 0.02)) * 2.6 - _Time.y * 4.5;
                float2 around = float2(cos(swirl), sin(swirl));
                float cloud = noise(around * 2.2 + r * 3) * 0.6 + noise(around * 5 - r * 6) * 0.4;
                float edge = 0.84 + (cloud - 0.5) * 0.14;
                float inside = smoothstep(edge, edge - 0.05, r);
                float rim = exp(-abs(r - edge + 0.03) * 16);
                float arms = smoothstep(0.45, 0.85, cloud) * smoothstep(0.05, 0.75, r) * inside;
                float3 glow = i.color.rgb * (rim * 1.5 + arms * 0.75) + rim * rim * 0.5;
                float3 dark = i.color.rgb * 0.05;
                float shown = saturate(1.05 - r) * 20;
                return fixed4((dark * inside + glow * saturate(shown)) * i.color.a, inside * i.color.a);
            }
            ENDCG
        }
    }
}
