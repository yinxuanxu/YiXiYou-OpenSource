Shader "Zaomeng/InkCloudTransition"
{
    Properties
    {
        _Progress ("Transition Progress (0..1 cover, 1..2 reveal)", Range(0, 2)) = 0
        _UnscaledTime ("Unscaled Time", Float) = 0
        _FireMode ("Fire Mode (0=GoldInk, 1=FireGold)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        Lighting Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Progress;
            float _UnscaledTime;
            float _FireMode;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += amp * noise(p);
                    p *= 2.03;
                    amp *= 0.5;
                }
                return v;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (_Progress <= 0.001 || _Progress >= 1.999) return fixed4(0, 0, 0, 0);

                float2 uv = i.uv;
                float2 centered = (uv - 0.5) * float2(1.6, 1.0);
                float dist = length(centered);
                float n = fbm(uv * 5.2 + float2(0.0, _UnscaledTime * 0.25));

                float alpha = 0.0;
                float edge = 0.0;

                if (_Progress <= 1.0)
                {
                    // 阶段 1：浓墨从多处晕开并铺满画面
                    float field = n * 0.72 + (1.0 - saturate(dist * 0.85)) * 0.28;
                    float thresh = lerp(1.12, -0.15, _Progress);
                    alpha = smoothstep(thresh, thresh + 0.14, field);
                    edge = smoothstep(thresh - 0.05, thresh + 0.04, field) * (1.0 - alpha);
                }
                else
                {
                    // 阶段 2：破云入关——墨云从画面中心撕开，显出九重天实机画面
                    float rProg = _Progress - 1.0;
                    float hole = dist * 0.85 + (n - 0.5) * 0.38;
                    float cut = lerp(-0.18, 1.15, rProg);
                    alpha = smoothstep(cut, cut + 0.16, hole);
                    edge = smoothstep(cut - 0.04, cut + 0.06, hole) * (1.0 - alpha);
                }

                // 墨色基底
                float3 inkCol = float3(0.05, 0.05, 0.06);
                float3 goldCol = lerp(float3(1.0, 0.82, 0.42), float3(1.0, 0.52, 0.20), _FireMode);

                // 墨化筋斗云高速升空流光（在墨幕较厚时显现）
                float rushWindow = smoothstep(0.45, 0.95, _Progress) * (1.0 - smoothstep(1.05, 1.65, _Progress));
                if (rushWindow > 0.01)
                {
                    float colIdx = floor(uv.x * 58.0);
                    float colRand = hash21(float2(colIdx, 7.13));
                    float speed = 1.8 + colRand * 2.6;
                    float streakY = frac(uv.y * 1.4 + _UnscaledTime * speed + colRand * 6.0);
                    float streakMask = smoothstep(0.0, 0.35, streakY) * (1.0 - smoothstep(0.35, 0.85, streakY));
                    float colWidth = 1.0 - abs(frac(uv.x * 58.0) - 0.5) * 2.0;
                    float lineSharp = pow(saturate(colWidth), 3.0) * step(0.58, colRand);
                    float streak = streakMask * lineSharp * rushWindow;
                    inkCol += goldCol * streak * 0.95;

                    // 中心升空云光
                    float centerGlow = saturate(1.0 - dist * 1.35) * rushWindow * 0.25;
                    inkCol += goldCol * centerGlow;
                }

                float3 finalRgb = inkCol + goldCol * edge * 0.9;
                float finalAlpha = saturate(alpha + edge * 0.85);
                return fixed4(finalRgb, finalAlpha);
            }
            ENDCG
        }
    }
}
