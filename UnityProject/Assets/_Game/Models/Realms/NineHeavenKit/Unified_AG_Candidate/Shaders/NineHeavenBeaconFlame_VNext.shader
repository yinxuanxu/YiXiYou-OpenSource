Shader "Zaomeng/NineHeaven/BeaconFlame_VNext"
{
    Properties
    {
        _CoreColor ("Flame Core HDR Color", Color) = (3.4, 1.85, 0.35, 1)
        _OuterColor ("Flame Tip HDR Color", Color) = (1.6, 0.35, 0.05, 1)
        _SmokeColor ("Dark Volcanic Smoke Color", Color) = (0.14, 0.12, 0.11, 1)
        _Speed ("Rise Speed", Range(0.2, 4.0)) = 1.6
        _SmokeMode ("0 Flame Core 1 Smoke Plume", Range(0, 1)) = 0.0
        _Opacity ("Overall Opacity", Range(0, 1.5)) = 0.92
    }

    SubShader
    {
        Tags { "Queue"="Transparent+8" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _CoreColor;
            float4 _OuterColor;
            float4 _SmokeColor;
            float _Speed;
            float _SmokeMode;
            float _Opacity;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                    lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x),
                    f.y
                );
            }

            float Fbm(float2 p)
            {
                return 0.52 * Noise(p) + 0.30 * Noise(p * 2.1 + 4.3) + 0.18 * Noise(p * 4.3 + 11.7);
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 uv = i.uv;

                if (_SmokeMode > 0.5)
                {
                    // Billowing turbulent volcanic ash & incense smoke drifting gently right-upward (EXACT T4.png!)
                    float driftX = uv.y * 0.22 + sin(uv.y * 3.5 - t * 0.6) * 0.07 * uv.y;
                    float sx = abs((uv.x - 0.42) - driftX) * 2.1;
                    float n1 = Fbm(float2((uv.x - driftX) * 4.2, uv.y * 3.6 - t * 0.45));
                    float n2 = Fbm(float2((uv.x - driftX) * 8.4 + 3.1, uv.y * 7.2 - t * 0.85));
                    float billow = n1 * 0.68 + n2 * 0.32;
                    float widthCurve = lerp(0.55, 1.05, pow(uv.y, 0.65));
                    float shape = smoothstep(widthCurve, widthCurve * 0.12, sx + (billow - 0.5) * 0.48)
                                * smoothstep(0.0, 0.16, uv.y) * smoothstep(1.0, 0.18, uv.y);
                    float alpha = saturate(shape * smoothstep(0.22, 0.74, billow) * _Opacity);
                    // Warm amber fire under-lighting at smoke base fading to dusty volcanic ash-grey above
                    float baseLit = smoothstep(0.34, 0.02, uv.y) * 0.70;
                    float3 ashLit = lerp(_SmokeColor.rgb, _SmokeColor.rgb * 1.9 + float3(0.12, 0.10, 0.10), n2);
                    float3 col = lerp(ashLit, _OuterColor.rgb * 0.55, baseLit);
                    return fixed4(col, alpha);
                }
                else
                {
                    // Roaring wide jagged beacon flame bed inside bronze dragon cauldron (ZERO smooth cartoon cone!)
                    float warpX = (Fbm(float2(uv.x * 6.5, uv.y * 5.0 - t * 1.6)) - 0.5) * 0.34;
                    float dx = abs((uv.x - 0.5) + warpX * (0.35 + uv.y * 0.95)) * 2.0;
                    float n1 = Fbm(float2(uv.x * 7.5, uv.y * 5.8 - t * 1.8));
                    float n2 = Fbm(float2(uv.x * 14.0 + 4.2, uv.y * 10.5 - t * 2.7));
                    float tongues = n1 * 0.62 + n2 * 0.38;
                    // Wide broad ember base breaking into ragged licking flame tips above y=0.35
                    float widthEnv = lerp(0.95, 0.18, pow(uv.y, 0.82));
                    float heightCut = smoothstep(0.0, 0.10, uv.y) * smoothstep(0.98, 0.18, uv.y + (0.55 - tongues) * 0.72);
                    float mask = smoothstep(widthEnv, widthEnv * 0.10, dx + (0.48 - tongues) * 0.52) * heightCut;
                    float core = smoothstep(0.52, 0.08, uv.y + dx * 0.55) * smoothstep(0.28, 0.72, tongues);
                    float3 col = lerp(_OuterColor.rgb * 0.85, _CoreColor.rgb, saturate(core * 1.25));
                    float alpha = saturate(mask * (0.42 + 0.85 * tongues) * _Opacity);
                    return fixed4(col, alpha);
                }
            }
            ENDCG
        }
    }
}
