// The glow round a card that is waiting on a player's decision (tts-playground, play-area/engine/focus-aura.lua): a
// bright band hugging the card's edge, a soft halo beyond it that breathes and shimmers (a drifting noise flowing
// outward) and fades all the way out before the quad's edge, and a highlight running round the rim. Drawn on a flat
// quad a little larger than the card, laid just above it. Over the card, a faint wash of the color it shows
// through; round it, light added. _Color is the decider's color (TTS sets it from the object's tint).
// Any rectangle, not only a card: the quad's world size (the object scaled to fit a button, a panel) less _Margin
// on each side is the rectangle ringed, and the glow keeps its width (_Margin, world units) whatever the scale.
Shader "XMage/Decision Aura"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.78, 0.25, 1)
        _Margin ("Glow width (world)", Float) = 0.68
        _Corner ("Card corner radius", Float) = 0.12
        _Reach ("Halo falloff", Float) = 3.4
        _Pulse ("Pulse speed", Float) = 3.0
        _Sweep ("Sweep speed", Float) = 1.8
        _Flow ("Shimmer speed", Float) = 0.7
        _Fill ("Wash over what it rings", Float) = 0.16
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha // premultiplied: light added, the wash over what it rings partly see-through
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Margin;
            float _Corner;
            float _Reach;
            float _Pulse;
            float _Sweep;
            float _Flow;
            float _Fill;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 p : TEXCOORD0;    // position on the quad, world units from its centre
                float4 size : TEXCOORD1; // the quad's half size, the ringed rectangle's half size (world)
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                // The quad's world half size: its local x and y axes' lengths (it lies flat, y along the table).
                float2 half = 0.5 * float2(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21));
                o.p = (v.texcoord.xy * 2 - 1) * half;
                o.size = float4(half, max(half - _Margin, 0.02));
                return o;
            }

            // Signed distance to the card's rounded rectangle (negative inside).
            float card(float2 p, float2 inner)
            {
                float2 q = abs(p) - inner + _Corner;
                return length(max(q, 0)) + min(max(q.x, q.y), 0) - _Corner;
            }

            float hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            // Smooth value noise in [0, 1].
            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                            lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 inner = i.size.zw;
                float d = card(i.p, inner);
                float t = _Time.y;
                float breathe = 0.65 + 0.35 * sin(t * _Pulse);

                // Shimmer: two layers of noise drifting outward from the centre at different speeds.
                float2 outward = normalize(i.p + float2(0.0001, 0.0001));
                float shimmer = noise(i.p * 3.1 - outward * t * _Flow) * 0.6
                              + noise(i.p * 6.3 - outward * t * _Flow * 1.9 + 17.0) * 0.4;
                shimmer = 0.35 + 1.1 * shimmer;

                // A highlight running round the edge.
                float angle = atan2(i.p.y / inner.y, i.p.x / inner.x);
                float sweep = pow(saturate(cos(angle - t * _Sweep)), 10);
                float rim = smoothstep(0.035, 0.0, abs(d)) * (0.5 + 0.9 * sweep);

                if (d < 0)
                {
                    // Over what it rings: a faint wash of the color (what lies there shows through), brighter
                    // toward the edge, shimmering a little.
                    float wash = _Fill * (0.75 + 0.25 * breathe) * (0.75 + 0.25 * shimmer);
                    float inward = exp(d * 9) * 0.35 * (0.75 + 0.35 * breathe);
                    float3 tint = lerp(_Color.rgb, float3(1, 1, 1), saturate(rim * 0.5));
                    return fixed4(tint * (wash + inward + rim), wash);
                }

                // Outside: the glow, gone well before the quad's edge, so no edge shows.
                float room = min(i.size.x - inner.x, i.size.y - inner.y);
                float fade = smoothstep(1, 0, d / room);
                fade *= fade;
                float halo = exp(-d * _Reach) * breathe * shimmer * 0.8;
                float band = exp(-d * 11) * (0.75 + 0.35 * breathe);    // the bright light hugging the edge
                float trail = exp(-d * 5) * sweep * 0.55;
                float light = (halo + band + trail) * fade + rim;

                // Brightest at the edge, washing toward white there so it reads as light rather than paint.
                float3 color = lerp(_Color.rgb, float3(1, 1, 1), saturate(band * 0.45 + rim * 0.5));
                return fixed4(color * light, 0);
            }
            ENDCG
        }
    }
}
