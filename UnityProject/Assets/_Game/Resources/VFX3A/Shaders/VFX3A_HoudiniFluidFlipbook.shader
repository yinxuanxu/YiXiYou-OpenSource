Shader "Custom/VFX3A/HoudiniFluidFlipbook"
{
    Properties
    {
        _MainTex ("Fluid Flipbook RGBA (or 6-Way Pass A: +X,-X,+Y,Alpha)", 2D) = "white" {}
        _NormalTex ("Optional Flipbook Normal", 2D) = "bump" {}
        _LightMapB ("Optional 6-Way Pass B (-Y,+Z,-Z,Heat)", 2D) = "white" {}
        _UseNormal ("Use Flipbook Normal (0/1)", Float) = 0.0
        _Use6Way ("Use True 6-Way Directional Lightmap (0/1)", Float) = 0.0
        _Mode ("Mode (0=RealFire, 1=LitSmoke)", Float) = 0.0
        _Cols ("Columns", Float) = 15.0
        _Rows ("Rows", Float) = 4.0
        _FPS ("Playback FPS", Float) = 24.0
        _PhaseOffset ("Random Phase", Float) = 0.0
        _TintColor ("Tint / Smoke Albedo", Color) = (0.36, 0.35, 0.34, 1.0)
        _FireBounceColor ("Warm Bounce / Rim Light", Color) = (1.0, 0.42, 0.12, 0.0)
        _HeatEmissionColor ("6-Way Internal Heat Glow (RGB, A=Strength)", Color) = (2.4, 0.86, 0.22, 0.0)
        _BackScatterGain ("6-Way Backlit Silver-Lining Gain", Range(0.2, 3.0)) = 1.55
        _EmissionGain ("HDR Fire Gain", Range(0.2, 5.0)) = 2.1
        _Opacity ("Global Opacity", Range(0.0, 2.0)) = 0.92
        _SoftDepth ("Soft Particle Depth", Range(0.05, 2.5)) = 0.55
        _WindDir ("Wind Sway Vector (XYZ)", Vector) = (0.28, 0.0, 0.08, 0.0)
        _WindStrength ("Wind Sway Strength", Range(0.0, 1.5)) = 0.25
        _Fade ("Global Fade", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Name "HoudiniFluidPass"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  viewDepth  : TEXCOORD2;
                float4 color      : COLOR;
                float3 worldPos   : TEXCOORD3;
            };

            TEXTURE2D(_MainTex);   SAMPLER(sampler_MainTex);
            TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
            TEXTURE2D(_LightMapB); SAMPLER(sampler_LightMapB);

            CBUFFER_START(UnityPerMaterial)
                float _UseNormal;
                float _Use6Way;
                float _Mode;
                float _Cols;
                float _Rows;
                float _FPS;
                float _PhaseOffset;
                half4 _TintColor;
                half4 _FireBounceColor;
                half4 _HeatEmissionColor;
                float _BackScatterGain;
                float _EmissionGain;
                float _Opacity;
                float _SoftDepth;
                float4 _WindDir;
                float _WindStrength;
                float _Fade;
            CBUFFER_END

            float2 ComputeFlipbookUV(float2 uv, float frameIdx, float cols, float rows)
            {
                float total = max(1.0, cols * rows);
                float f = fmod(abs(frameIdx), total);
                float col = floor(fmod(f, cols));
                float row = floor(f / cols);
                float u = (col + uv.x) / cols;
                float v = ((rows - 1.0 - row) + uv.y) / rows;
                return float2(u, v);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 worldPos = TransformObjectToWorld(IN.positionOS.xyz);

                float heightMask = pow(saturate(IN.uv.y), 1.35);
                float gust = 0.72 + 0.28 * sin(_Time.y * 4.3 + _PhaseOffset * 11.7 + worldPos.x * 1.4);
                worldPos += _WindDir.xyz * (_WindStrength * heightMask * gust);

                OUT.worldPos = worldPos;
                OUT.positionCS = TransformWorldToHClip(worldPos);
                OUT.uv = IN.uv;
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.viewDepth = -TransformWorldToView(worldPos).z;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float cols = max(1.0, _Cols);
                float rows = max(1.0, _Rows);
                float total = cols * rows;
                float rawFrame = _Time.y * _FPS + _PhaseOffset * total;
                float f0 = floor(rawFrame);
                float f1 = f0 + 1.0;
                float fracF = frac(rawFrame);

                float2 uv0 = ComputeFlipbookUV(IN.uv, f0, cols, rows);
                float2 uv1 = ComputeFlipbookUV(IN.uv, f1, cols, rows);

                half4 s0 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv0);
                half4 s1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv1);
                half4 tex = lerp(s0, s1, fracF);

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                float sceneRawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(sceneRawDepth, _ZBufferParams);
                float depthFade = saturate((sceneEyeDepth - IN.viewDepth) / max(_SoftDepth, 0.05));

                half3 finalCol;
                half finalAlpha;

                if (_Use6Way > 0.5)
                {
                    // True 3A 6-Way Real-Time Directional Volumetric Lightmap (Black Myth / God of War pipeline)
                    half4 b0 = SAMPLE_TEXTURE2D(_LightMapB, sampler_LightMapB, uv0);
                    half4 b1 = SAMPLE_TEXTURE2D(_LightMapB, sampler_LightMapB, uv1);
                    half4 lmB = lerp(b0, b1, fracF);

                    Light mainLight = GetMainLight();
                    // Transform world light direction (from surface toward sun) into billboard view space
                    // View space in Unity: +X right, +Y up, -Z forward away from camera (+Z toward camera)
                    half3 lView = normalize(mul((float3x3)UNITY_MATRIX_V, mainLight.direction));

                    half wPosX = max(0.0, lView.x);   // Right (+X)
                    half wNegX = max(0.0, -lView.x);  // Left (-X)
                    half wPosY = max(0.0, lView.y);   // Top (+Y)
                    half wNegY = max(0.0, -lView.y);  // Bottom (-Y)
                    half wFront = max(0.0, lView.z);  // Front (sun behind camera)
                    half wBack  = max(0.0, -lView.z); // Backlit silver-lining rim (sun behind cloud!)

                    half directScatter =
                        tex.r * wPosX +
                        tex.g * wNegX +
                        tex.b * wPosY +
                        lmB.r * wNegY +
                        lmB.g * wFront +
                        lmB.b * wBack * _BackScatterGain;

                    // Multi-scatter ambient skylight weighted by top/bottom transmittance
                    half3 skySH = SampleSH(half3(0.0, 1.0, 0.0));
                    half3 groundSH = SampleSH(half3(0.0, -1.0, 0.0));
                    half3 ambientVol = skySH * (0.35 + 0.65 * tex.b) + groundSH * (0.20 + 0.45 * lmB.r);

                    // Warm firelight underside bounce + internal blackbody heat glow (for EmberFire)
                    half bottomBounce = pow(saturate(1.0 - IN.uv.y), 1.65) * _FireBounceColor.a * (0.35 + 0.65 * lmB.r);
                    half3 heatGlow = _HeatEmissionColor.rgb * (lmB.a * _HeatEmissionColor.a);

                    half3 litVol = _TintColor.rgb * (mainLight.color * directScatter * 1.15 + ambientVol * 0.58)
                                 + _FireBounceColor.rgb * bottomBounce
                                 + heatGlow;

                    finalCol = litVol * IN.color.rgb;
                    finalAlpha = saturate(tex.a * _Opacity * depthFade * IN.color.a * _Fade);
                }
                else if (_Mode < 0.5)
                {
                    half fireLum = max(tex.r, max(tex.g, tex.b));
                    half hotMask = smoothstep(0.35, 0.92, fireLum);
                    half3 fireCol = tex.rgb * lerp(half3(1.15, 0.72, 0.35), half3(1.25, 1.05, 0.85), hotMask);
                    finalCol = fireCol * _EmissionGain * IN.color.rgb;
                    half topSoft = smoothstep(1.0, 0.82, IN.uv.y);
                    finalAlpha = saturate(tex.a * _Opacity * depthFade * topSoft * IN.color.a * _Fade);
                }
                else
                {
                    Light mainLight = GetMainLight();
                    half lightTerm = 0.65;

                    if (_UseNormal > 0.5)
                    {
                        half3 n0 = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv0).rgb * 2.0 - 1.0;
                        half3 n1 = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv1).rgb * 2.0 - 1.0;
                        half3 nS = normalize(lerp(n0, n1, fracF));
                        half3 lView = normalize(mul((float3x3)UNITY_MATRIX_V, mainLight.direction));
                        lightTerm = saturate(dot(nS, lView) * 0.55 + 0.52);
                    }
                    else
                    {
                        lightTerm = saturate(0.42 + tex.r * 0.85);
                    }

                    half3 envLight = mainLight.color * lightTerm * 0.72 + SampleSH(half3(0, 1, 0)) * 0.65;
                    half bottomBounce = pow(saturate(1.0 - IN.uv.y), 1.8) * _FireBounceColor.a;
                    half3 litSmoke = _TintColor.rgb * envLight + _FireBounceColor.rgb * bottomBounce * 0.85;

                    finalCol = litSmoke * IN.color.rgb;
                    finalAlpha = saturate(tex.a * _Opacity * depthFade * IN.color.a * _Fade);
                }

                return half4(finalCol, finalAlpha);
            }
            ENDHLSL
        }
    }
}
