Shader "Zaomeng/Underworld/BossDoorwayDepthHall_URP"
{
    Properties
    {
        _DeepVoidColor ("Deep Inner Crypt Color", Color) = (0.015, 0.032, 0.036, 1.0)
        _MistGlowColor ("Luminous Temple Hall Mist", Color) = (0.14, 0.28, 0.29, 1.0)
        _FloorMistColor ("Low Ground Mist Glow", Color) = (0.24, 0.44, 0.44, 1.0)
        _ScrollSpeed ("Mist Drift Speed", Float) = 0.08
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry+5"
        }

        Pass
        {
            Name "DoorwayDepthHallForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepVoidColor;
                half4 _MistGlowColor;
                half4 _FloorMistColor;
                float _ScrollSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
                    lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x),
                    u.y
                );
            }

            float fbm(float2 p)
            {
                float v = 0.0; float a = 0.52;
                v += a * vnoise(p); p = p * 2.05 + float2(11.3, 27.1); a *= 0.5;
                v += a * vnoise(p); p = p * 2.02 + float2(39.7, 15.2); a *= 0.5;
                v += a * vnoise(p);
                return v / 0.91;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float t = _Time.y * _ScrollSpeed;

                // V67 DEEP CAVERN-DARK RECESSED UNDERWORLD TEMPLE CORRIDOR (soft misty threshold fading into dark vaulted abyss — ZERO razor-sharp neon cyan rectangle!)
                float n1 = fbm(float2(uv.x * 3.6 + t * 0.35, uv.y * 2.8 - t * 0.25));
                float n2 = fbm(float2(uv.x * 7.2 - t * 0.28 + n1 * 0.9, uv.y * 5.6 + n1 * 0.7));
                float mist = smoothstep(0.24, 0.86, n1 * 0.56 + n2 * 0.44);

                // Heavy edge vignette along both bronze door jamb edges so recessed hall feels deep & shadowed, NEVER a flat glowing sticker!
                float edgeDark = smoothstep(0.0, 0.26, uv.x) * smoothstep(1.0, 0.74, uv.x);
                float col1 = smoothstep(0.05, 0.14, abs(uv.x - 0.32));
                float col2 = smoothstep(0.05, 0.14, abs(uv.x - 0.68));
                float archTop = 1.0 - smoothstep(0.42, 0.78, uv.y);
                float depthSilhouette = lerp(0.46, 1.0, col1 * col2) * edgeDark;

                // Whisper-soft low ground mist hugging the inner threshold fading quickly into dark crypt vault aloft (1:1 C01 Bottom-Left!)
                float lowGlow = exp(-pow((uv.y - 0.12) / 0.24, 2.0));
                float midGlow = exp(-pow((uv.y - 0.32) / 0.32, 2.0)) * archTop;
                float centerBeam = exp(-pow((uv.x - 0.50) / 0.34, 2.0));

                half3 col = _DeepVoidColor.rgb;
                col = lerp(col, _MistGlowColor.rgb, saturate(midGlow * (0.28 + 0.68 * mist) * depthSilhouette));
                col += _FloorMistColor.rgb * lowGlow * centerBeam * edgeDark * (0.34 + 0.60 * mist);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
