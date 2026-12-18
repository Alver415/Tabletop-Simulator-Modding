// An arrow between two things on the table (tts-playground, play-area/engine/arrow-objects.lua), drawn whole on the
// GPU from the object's transform: the object lies at the arrow's start, its z axis toward the end; its scale is
// (line width, arc height, length) in world units. A ribbon mesh runs t = 0..1 along a parabola (y = 4t(1-t)),
// turned to face the camera in the vertex shader, wide enough for the head. The fragment shader draws the shaft
// (solid, dashed or dotted, the dashes flowing toward the end), the head (filled, an outline, or two lines) and
// a soft sheen running along it; it fades in from the start. Alpha-blended: the table shows through.
// _Color is the arrow's color and opacity (TTS sets it from the object's tint). One material per variant
// (_Style, _Period, _Head) is a looping effect of the bundle (XMageArrow.cs).
Shader "XMage/Arrow"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 0.85)
        _Style ("Style: 0 solid, 1 dashed, 2 dotted", Float) = 0
        _Period ("Dash period (line widths)", Float) = 5
        _Head ("Head: 0 filled, 1 outline, 2 lines", Float) = 0
        _HeadWidth ("Head width (line widths)", Float) = 4
        _HeadLength ("Head length (line widths)", Float) = 5
        _Flow ("Dash flow (units per second)", Float) = 0.6
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Style;
            float _Period;
            float _Head;
            float _HeadWidth;
            float _HeadLength;
            float _Flow;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 data : TEXCOORD0; // t along the arrow, signed offset across it (world), line width, arc length
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                float t = v.texcoord.x;
                float side = v.texcoord.y * 2 - 1;
                float width = length(unity_ObjectToWorld._m00_m10_m20);
                float rise = length(unity_ObjectToWorld._m01_m11_m21);
                float chord = length(unity_ObjectToWorld._m02_m12_m22);
                float3 centre = mul(unity_ObjectToWorld, float4(0, 4 * t * (1 - t), t, 1)).xyz;
                float3 tangent = mul((float3x3)unity_ObjectToWorld, float3(0, 4 - 8 * t, 1));
                float3 view = normalize(_WorldSpaceCameraPos - centre);
                float3 across = cross(tangent, view);
                across = length(across) > 1e-5 ? normalize(across) : float3(1, 0, 0);
                float ribbonHalf = width * 0.5 * max(_HeadWidth, 1);
                float3 world = centre + across * side * ribbonHalf;
                o.pos = mul(UNITY_MATRIX_VP, float4(world, 1));
                o.data = float4(t, side * ribbonHalf, width, sqrt(chord * chord + 5.333 * rise * rise));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = i.data.x;
                float lateral = abs(i.data.y);
                float width = i.data.z;
                float arcLength = i.data.w;
                float along = t * arcLength;
                float toTip = (1 - t) * arcLength;
                float aa = width * 0.12 + 0.004;
                float halfWidth = width * 0.5;

                float headLength = min(width * _HeadLength, arcLength * 0.4);
                float headHalf = width * _HeadWidth * 0.5;
                // The shaft runs to the head's base; with a two-line head, on to the tip.
                float shaftEnd = _Head > 1.5 ? 0 : headLength * 0.9;

                float shaft = 0;
                if (toTip > shaftEnd)
                {
                    float band = smoothstep(halfWidth + aa, halfWidth - aa, lateral);
                    if (_Style < 0.5)
                    {
                        shaft = band;
                    }
                    else
                    {
                        float period = width * _Period;
                        float u = frac((along - _Time.y * _Flow) / period);
                        if (_Style < 1.5)
                        {
                            shaft = band * smoothstep(0.0, 0.05, u) * smoothstep(0.6, 0.55, u);
                        }
                        else
                        {
                            float dotRadius = width * 0.62;
                            shaft = smoothstep(dotRadius + aa, dotRadius - aa, length(float2((u - 0.5) * period, lateral)));
                        }
                    }
                }

                float head = 0;
                if (toTip < headLength)
                {
                    float allowed = headHalf * toTip / headLength;
                    float stroke = width * 0.4;
                    if (_Head < 0.5)
                    {
                        head = smoothstep(allowed + aa, allowed - aa, lateral);
                    }
                    else
                    {
                        float sides = smoothstep(stroke + aa, stroke - aa, abs(lateral - allowed));
                        float base = _Head < 1.5
                            ? smoothstep(stroke + aa, stroke - aa, abs(toTip - headLength)) * step(lateral, headHalf)
                            : 0;
                        head = max(sides, base);
                    }
                }

                float coverage = max(shaft, head);
                // Fading in from where it starts, so it grows out of the object rather than out of its middle.
                coverage *= smoothstep(0, min(0.5, arcLength * 0.12), along);
                // A soft sheen running toward the end.
                float sheen = pow(saturate(1 - abs(frac(along * 0.12 - _Time.y * 0.45) - 0.5) * 4), 3) * 0.3;
                fixed4 color = _Color;
                color.rgb = saturate(color.rgb + sheen);
                color.a *= coverage;
                return color;
            }
            ENDCG
        }
    }
}
