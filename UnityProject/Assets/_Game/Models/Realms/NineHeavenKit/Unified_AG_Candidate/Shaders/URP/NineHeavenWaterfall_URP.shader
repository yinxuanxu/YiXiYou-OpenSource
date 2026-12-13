Shader "Zaomeng/NineHeaven/WaterfallCascade_URP"
{
    Properties
    {
        _FoamColor ("Bright Water Foam Color", Color) = (0.98, 0.99, 1.00, 1)
        _WaterColor ("Mist Cascade Tint", Color) = (0.76, 0.84, 0.91, 1)
        _Speed ("Flow Speed", Range(0.2, 4.0)) = 1.45
        _Opacity ("Overall Opacity", Range(0, 1.2)) = 0.94
        _HDRSparkle ("HDR Sunlit Foam Sparkle", Range(1.0, 2.0)) = 1.28
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+2"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "WaterfallCascade"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _FoamColor;
                float4 _WaterColor;
                float _Speed;
                float _Opacity;
                float _HDRSparkle;
            CBUFFER_END

            float  _NH_TOD_Active;
            float  _NH_TOD_NightAmount;
            float4 _NH_TOD_SkyReflTint;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float fogCoord : TEXCOORD3;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posIn = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = posIn.positionCS;
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(posIn.positionCS);
                OUT.positionWS = posIn.positionWS;
                OUT.fogCoord = ComputeFogFactor(posIn.positionCS.z);
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float t = _Time.y * _Speed;
                float n1 = Noise(float2(IN.uv.x * 14.0, IN.uv.y * 4.2 + t));
                float n2 = Noise(float2(IN.uv.x * 32.0 + 3.7, IN.uv.y * 9.5 + t * 1.65));
                float n3 = Noise(float2(IN.uv.x * 68.0 + 11.2, IN.uv.y * 16.0 + t * 2.35));
                float streak = saturate(n1 * 0.45 + n2 * 0.35 + n3 * 0.32);

                float edgeWarp = (n1 - 0.5) * 0.16 + (n2 - 0.5) * 0.08;
                float edgeX = smoothstep(0.0, 0.34, IN.uv.x + edgeWarp) * smoothstep(1.0, 0.66, IN.uv.x + edgeWarp);
                float topFade = smoothstep(1.0, 0.84, IN.uv.y + (n1 - 0.5) * 0.08);
                float botMist = smoothstep(0.0, 0.28, IN.uv.y);
                float splashGlow = smoothstep(0.32, 0.08, IN.uv.y) * smoothstep(0.0, 0.14, IN.uv.y) * 0.38;
                float foam = smoothstep(0.28, 0.82, streak + splashGlow);

                // Gentle rock intersection fade using URP depth buffer (keeps cliff-hugging waterfalls vivid & bright!)
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                float rawD = SampleSceneDepth(screenUV);
                float sceneZ = LinearEyeDepth(rawD, _ZBufferParams);
                float partZ = IN.screenPos.w;
                float depthSoft = max(0.68, saturate((sceneZ - partZ) / 0.55));

                // HDR sunlit water crests trigger delicate cinematic URP Bloom sparkle; adapts seamlessly to golden sunset & silver moonlit night!
                float3 col = lerp(_WaterColor.rgb * 0.86, _FoamColor.rgb * _HDRSparkle, foam * 0.90 + 0.06);
                float todW = saturate(_NH_TOD_Active);
                if (todW > 0.001)
                {
                    float3 todWaterTint = _NH_TOD_SkyReflTint.rgb * lerp(1.0, 0.42, saturate(_NH_TOD_NightAmount));
                    col *= lerp(float3(1.0, 1.0, 1.0), todWaterTint, todW);
                }
                float alpha = saturate((0.28 + 0.95 * pow(streak, 1.25) + splashGlow) * edgeX * topFade * botMist * depthSoft * _Opacity);
                col = MixFog(col, InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogCoord));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
