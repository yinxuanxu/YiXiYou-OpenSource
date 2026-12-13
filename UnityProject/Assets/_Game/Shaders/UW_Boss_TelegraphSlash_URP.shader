Shader "Zaomeng/Underworld/BossTelegraphSlash_URP"
{
    Properties
    {
        _InkColor ("Dark Calligraphic Ink Core", Color) = (0.04, 0.02, 0.02, 1.0)
        _CrimsonColor ("Lethal Cinnabar-Crimson Edge", Color) = (2.40, 0.24, 0.12, 1.0)
        _GoldSparkColor ("Molten Verdict Spark Rim", Color) = (3.10, 1.15, 0.36, 1.0)
        _Opacity ("Overall Arc Opacity", Range(0.0, 1.0)) = 0.86
        _ScrollSpeed ("Ink Flow Speed", Float) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
        }

        Pass
        {
            Name "TelegraphSlashForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _InkColor;
                half4 _CrimsonColor;
                half4 _GoldSparkColor;
                float _Opacity;
                float _ScrollSpeed;
            CBUFFER_END

            struct Attributes { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }
            float vnoise(float2 p)
            {
                float2 i = floor(p); float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
                            lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x), u.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.pos = TransformObjectToHClip(IN.pos.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // V71 PAINTERLY BLACK-MYTH SUMI-E WET-INK + SMOLDERING CINNABAR VERDICT SWEEP (wide broken dry-brush strokes — NEVER a flat thin neon red laser bar!)
                float2 uv = IN.uv;
                float t = _Time.y * _ScrollSpeed;
                float n1 = vnoise(float2(uv.x * 5.5 - t, uv.y * 14.0));
                float n2 = vnoise(float2(uv.x * 13.0 - t * 1.3, uv.y * 28.0 + n1 * 1.9));
                float n3 = vnoise(float2(uv.x * 26.0 - t * 2.0, uv.y * 52.0 + n2 * 1.4));
                float brushStreaks = saturate(n1 * 0.45 + n2 * 0.55 + n3 * 0.25);

                // Tapered calligraphic dry-brush tail & soft feathered leading tip
                float tailFade = smoothstep(0.0, 0.42, uv.x) * (1.0 - smoothstep(0.84, 1.0, uv.x));
                float widthEnv = smoothstep(0.04, 0.36, uv.y) * (1.0 - smoothstep(0.76, 1.0, uv.y));
                float dryCut   = smoothstep(0.24 + (1.0 - uv.x) * 0.42, 0.76, brushStreaks);

                // Lush smoky black ink core + smoldering dark oxblood-crimson outer wake + tiny molten ember flecks!
                float outerWake = smoothstep(0.46, 0.86, uv.y) * smoothstep(0.20, 0.90, uv.x);
                float emberMask = smoothstep(0.76, 0.94, n3) * smoothstep(0.35, 0.92, uv.x) * smoothstep(0.55, 0.92, uv.y);

                half3 col = lerp(_InkColor.rgb, _CrimsonColor.rgb, saturate(outerWake * (0.48 + 0.52 * n2)));
                col = lerp(col, _GoldSparkColor.rgb, saturate(emberMask * 0.92));

                float alpha = saturate(tailFade * widthEnv * (0.28 + 0.72 * dryCut) * _Opacity);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
