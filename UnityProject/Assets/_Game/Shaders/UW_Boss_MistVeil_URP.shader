Shader "Zaomeng/Underworld/BossMistVeil_URP"
{
    Properties
    {
        _MistColor ("Misty Underworld Slate-Teal", Color) = (0.14, 0.25, 0.24, 1.0)
        _HighlightColor ("Backlit Temple Fog Glow", Color) = (0.24, 0.40, 0.38, 1.0)
        _Opacity ("Peak Mist Opacity", Range(0.05, 0.90)) = 0.56
        _ScrollSpeed ("Drift Speed", Float) = 0.08
        _SoftDepthFade ("Soft Depth Intersection Fade (m)", Range(0.05, 3.0)) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-40"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "GhostGateMistVeil"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float4 screenPos   : TEXCOORD1;
                float  eyeDepth    : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _MistColor;
                half4 _HighlightColor;
                float _Opacity;
                float _ScrollSpeed;
                float _SoftDepthFade;
            CBUFFER_END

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
                float v = 0.0;
                float a = 0.52;
                v += a * vnoise(p); p = p * 2.04 + float2(13.7, 29.1); a *= 0.5;
                v += a * vnoise(p); p = p * 2.02 + float2(41.3, 17.5); a *= 0.5;
                v += a * vnoise(p);
                return v / 0.91;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionHCS = vp.positionCS;
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(vp.positionCS);
                OUT.eyeDepth = -vp.positionVS.z;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float t = _Time.y * _ScrollSpeed;
                // V58 MULTI-OCTAVE CURL-WARPED BILLOWING TEMPLE FOG (asymmetric drifting cloud tendrils — ZERO ruler-straight vertical beam!)
                float2 warp1 = float2(
                    fbm(float2(uv.x * 2.4 + t * 0.65, uv.y * 1.9 - t * 0.32)) - 0.5,
                    fbm(float2(uv.x * 2.8 - t * 0.45, uv.y * 2.7 + t * 0.24)) - 0.5
                );
                float2 wuv = uv + warp1 * float2(0.38, 0.18);
                float2 warp2 = float2(
                    fbm(float2(wuv.x * 4.8 - t * 0.8, wuv.y * 3.9 + t * 0.4)) - 0.5,
                    fbm(float2(wuv.x * 5.2 + t * 0.5, wuv.y * 4.6 - t * 0.3)) - 0.5
                );
                float2 wuv2 = wuv + warp2 * float2(0.16, 0.10);

                float n1 = fbm(float2(wuv2.x * 3.1 + t * 0.85, wuv2.y * 2.3 - t * 0.40));
                float n2 = fbm(float2(wuv2.x * 6.4 - t * 0.65, wuv2.y * 5.0 + n1 * 1.8));
                float n3 = vnoise(float2(wuv2.x * 11.5 + t * 0.9, wuv2.y * 9.0 - t * 0.7));
                float billow = smoothstep(0.28, 0.82, saturate(n1 * 0.46 + n2 * 0.38 + n3 * 0.26));

                // V58 TRUE SOFT-PARTICLE DEPTH INTERSECTION FADE (MATHEMATICALLY 0.00 RAZOR-SHARP FLOOR CUTOFF LINE!)
                float2 suv = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawSceneDepth = SampleSceneDepth(suv);
                float sceneEyeDepth = LinearEyeDepth(rawSceneDepth, _ZBufferParams);
                float depthFade = saturate((sceneEyeDepth - IN.eyeDepth) / max(0.05, _SoftDepthFade));

                // Wide organic lower-spilling mist silhouette (wider billowing spill near bottom floor, slender drifting curl aloft!)
                float xSpread = lerp(1.25, 2.35, smoothstep(0.0, 0.85, uv.y));
                float2 c = float2((wuv.x - 0.50) * xSpread, (wuv.y - 0.38) * 1.32);
                float halo = exp(-dot(c, c) * 1.65);

                // Strictly zero alpha well inside ALL four quad borders even under maximum warp (ZERO straight quad boundary!)
                float floorFade = smoothstep(0.02, 0.26, uv.y);
                float topFade   = 1.0 - smoothstep(0.62, 0.96, uv.y);
                float sideMask  = smoothstep(0.06, 0.38, uv.x) * smoothstep(0.06, 0.38, 1.0 - uv.x);
                float warpSide  = smoothstep(0.04, 0.36, wuv.x) * smoothstep(0.04, 0.36, 1.0 - wuv.x);

                float alpha = saturate(halo * (0.18 + 1.05 * billow) * floorFade * topFade * sideMask * warpSide * depthFade * _Opacity);
                half3 col = lerp(_MistColor.rgb, _HighlightColor.rgb, saturate(billow * 0.68 + halo * 0.38));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
