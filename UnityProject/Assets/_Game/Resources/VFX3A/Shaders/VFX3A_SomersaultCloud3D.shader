Shader "Custom/VFX3A/SomersaultCloud3D"
{
    Properties
    {
        [HDR] _CrestColor ("Sunlit Champagne-Ivory Pyroclastic Crest", Color) = (1.30, 1.22, 1.02, 1.0)
        _MidColor ("Warm Antique Gold Cloud Body", Color) = (0.76, 0.66, 0.49, 1.0)
        _ShadowColor ("Deep Velvety Slate-Umber Crevice Shadow", Color) = (0.14, 0.11, 0.10, 1.0)
        _SkyBounceColor ("Cool Storm-Sky Ambient Bounce", Color) = (0.22, 0.30, 0.44, 1.0)
        [HDR] _RimColor ("Incandescent Golden Backscatter Rim", Color) = (1.85, 1.38, 0.68, 1.0)
        [HDR] _GoldCoreColor ("Inner Core Golden SSS Glow", Color) = (2.80, 1.82, 0.62, 1.0)
        _FlowPhase ("Streaming Flow Phase", Float) = 0.0
        _BillowAmp ("3D Pyroclastic Billow Amplitude", Range(0.0, 0.30)) = 0.092
        _SpeedStretch ("Boost Tail Stretch", Range(0.0, 1.8)) = 0.0
        _Opacity ("Master Cloud Opacity", Range(0.0, 1.2)) = 0.95
        _EdgeSoftness ("Gaseous Rim Feather Power", Range(0.4, 3.5)) = 1.40
        _GoldCoreStrength ("Underfoot SSS Glow Strength", Range(0.0, 2.0)) = 0.78
        _SoftDepth ("Soft Scene Depth Fade (m)", Range(0.05, 2.5)) = 0.44
        _IsOuterVeil ("Outer Turbulent Veil Mode (0/1)", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+8"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Back
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "SomersaultCloudPyroclasticV5"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CrestColor;
                half4 _MidColor;
                half4 _ShadowColor;
                half4 _SkyBounceColor;
                half4 _RimColor;
                half4 _GoldCoreColor;
                float _FlowPhase;
                float _BillowAmp;
                float _SpeedStretch;
                float _Opacity;
                float _EdgeSoftness;
                float _GoldCoreStrength;
                float _SoftDepth;
                float _IsOuterVeil;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 posOS      : TEXCOORD2;
                float4 screenPos  : TEXCOORD3;
                float  viewDepth  : TEXCOORD4;
                half4  color      : COLOR;
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float3 Hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3.0 - 2.0 * f);
                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));
                float nx00 = lerp(n000, n100, u.x);
                float nx10 = lerp(n010, n110, u.x);
                float nx01 = lerp(n001, n101, u.x);
                float nx11 = lerp(n011, n111, u.x);
                return lerp(lerp(nx00, nx10, u.y), lerp(nx01, nx11, u.y), u.z);
            }

            // Fast 3D Worley billow dome field (creates crisp pyroclastic cauliflower cumulus crests!)
            float WorleyBillow3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float minD = 1.6;
                [unroll]
                for (int z = -1; z <= 1; z++)
                [unroll]
                for (int y = -1; y <= 1; y++)
                [unroll]
                for (int x = -1; x <= 1; x++)
                {
                    float3 g = float3(x, y, z);
                    float3 o = Hash33(i + g);
                    float3 d = g + o - f;
                    minD = min(minD, dot(d, d));
                }
                return saturate(1.0 - sqrt(minD) * 0.92);
            }

            float CloudFbm3D(float3 p)
            {
                float v = 0.0;
                float a = 0.54;
                v += a * Noise3D(p); p = p * 2.05 + float3(11.3, 7.1, 5.7); a *= 0.50;
                v += a * Noise3D(p); p = p * 2.07 + float3(4.9, 13.7, 9.2); a *= 0.50;
                v += a * Noise3D(p); p = p * 2.09 + float3(8.1, 3.4, 15.1); a *= 0.50;
                v += a * Noise3D(p);
                return v;
            }

            // Pyroclastic Worley + Curl-Warped FBM (baroque folded sunlit cumulus lobes + deep warm-umber crevices!)
            float PyroclasticCloud(float3 p, out float curlMask, out float billowCrest)
            {
                float3 q = float3(
                    Noise3D(p * 0.92 + float3(1.7, 9.2, 4.1)),
                    Noise3D(p * 0.92 + float3(8.3, 2.8, 6.5)),
                    Noise3D(p * 0.92 + float3(3.4, 6.1, 11.7))
                ) - 0.5;
                float3 warped = p + q * 1.25;
                float w1 = WorleyBillow3D(warped * 1.15);
                float w2 = WorleyBillow3D(warped * 2.35 + float3(5.2, 3.1, 7.4));
                billowCrest = saturate(w1 * 0.65 + w2 * 0.35);
                float fbm = CloudFbm3D(warped * 1.15);
                curlMask = saturate(length(q) * 1.95);
                return saturate(billowCrest * 0.58 + fbm * 0.42);
            }

            half3 ACESFilmLocal(half3 x)
            {
                return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 pos = IN.positionOS.xyz;
                float3 nrm = normalize(IN.normalOS);

                float tailMask = IN.color.b;
                pos.z -= tailMask * _SpeedStretch * 0.95;
                pos.x *= 1.0 - tailMask * _SpeedStretch * 0.15;

                float footFootprint = 1.0 - smoothstep(0.08, 0.74, length(pos.xz - float2(0.0, 0.08)));
                float topHold = saturate(IN.color.r * footFootprint);
                float mobileMask = lerp(1.0, 0.18, topHold);

                float3 flowCoord = pos * 2.15 + float3(0.0, -_FlowPhase * 0.24, _FlowPhase * 1.35);
                float b1 = Noise3D(flowCoord) - 0.5;
                float b2 = Noise3D(flowCoord * 2.20 + float3(3.1, 5.7, 2.3) + b1 * 1.4) - 0.5;
                float billow = b1 * 1.35 + b2 * 0.72;

                pos += nrm * (billow * _BillowAmp * mobileMask);
                pos.y += sin(pos.z * 2.6 + _FlowPhase * 2.8) * 0.055 * tailMask;
                pos.x += cos(pos.z * 2.2 + _FlowPhase * 2.1) * 0.048 * tailMask;

                VertexPositionInputs vPos = GetVertexPositionInputs(pos);
                VertexNormalInputs vNrm = GetVertexNormalInputs(nrm);

                OUT.positionCS = vPos.positionCS;
                OUT.positionWS = vPos.positionWS;
                OUT.normalWS = normalize(vNrm.normalWS);
                OUT.posOS = pos;
                OUT.screenPos = ComputeScreenPos(vPos.positionCS);
                OUT.viewDepth = -TransformWorldToView(vPos.positionWS).z;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(GetWorldSpaceViewDir(IN.positionWS));

                float veilFlowMul = _IsOuterVeil > 0.5 ? 1.48 : 1.0;
                float3 sampleP = IN.posOS * (_IsOuterVeil > 0.5 ? 2.45 : 2.10)
                               + float3(0.0, -_FlowPhase * 0.18 * veilFlowMul, _FlowPhase * 1.10 * veilFlowMul);

                float curlMask, billowCrest;
                float pyro = PyroclasticCloud(sampleP, curlMask, billowCrest);
                float fineWisp = Noise3D(sampleP * 3.1 + float3(5.2, 8.3, 1.7));

                // Sculptural pyroclastic normal perturbation for crisp sunlit folds
                float eps = 0.08;
                float dc, db;
                float dx = PyroclasticCloud(sampleP + float3(eps, 0, 0), dc, db) - PyroclasticCloud(sampleP - float3(eps, 0, 0), dc, db);
                float dy = PyroclasticCloud(sampleP + float3(0, eps, 0), dc, db) - PyroclasticCloud(sampleP - float3(0, eps, 0), dc, db);
                float dz = PyroclasticCloud(sampleP + float3(0, 0, eps), dc, db) - PyroclasticCloud(sampleP - float3(0, 0, eps), dc, db);
                float3 rawGrad = float3(dx, dy, dz);
                float3 gradWS = dot(rawGrad, rawGrad) > 1e-6
                    ? normalize(mul((float3x3)UNITY_MATRIX_M, rawGrad))
                    : nWS;
                float3 cloudN = normalize(lerp(nWS, normalize(nWS + gradWS * 0.78), 0.68));

                // High-contrast 3-stop pyroclastic lighting + cool storm-sky ambient bounce + Beer-Powder crevices
                Light mainLight = GetMainLight();
                float3 lDir = dot(mainLight.direction, mainLight.direction) > 1e-4
                    ? normalize(mainLight.direction)
                    : normalize(float3(0.42, 0.84, 0.34));
                half ndotl = dot(cloudN, lDir);
                half wrapDiff = saturate((ndotl + 0.32) / 1.32);

                half crestHeight = IN.color.r;
                half lobeAO = lerp(0.32, 1.0, IN.color.g) * lerp(0.55, 1.15, billowCrest);
                half litT = smoothstep(0.06, 0.90, saturate(wrapDiff * 0.54 + crestHeight * 0.24 + (pyro - 0.42) * 0.56) * lobeAO);

                half3 envSun = mainLight.color * 0.72 + SampleSH(cloudN) * 0.32;
                half3 keyLight = clamp(max(envSun, half3(0.96, 0.91, 0.82)), half3(0.96, 0.91, 0.82), half3(1.38, 1.30, 1.18));

                half3 rampCol = litT < 0.48
                    ? lerp(_ShadowColor.rgb, _MidColor.rgb, litT / 0.48)
                    : lerp(_MidColor.rgb, _CrestColor.rgb, (litT - 0.48) / 0.52);
                half3 skyBounce = _SkyBounceColor.rgb * ((1.0 - litT) * saturate(cloudN.y * 0.5 + 0.5) * 0.34);
                half3 baseCloud = rampCol * keyLight + skyBounce;

                // Macro-normal perimeter feathering (strictly ascending smoothstep — ZERO interior cracks!)
                float3 macroOS = (IN.posOS - float3(0.0, -0.14, -0.22)) / float3(1.06, 0.36, 1.48);
                float3 macroWS = dot(macroOS, macroOS) > 1e-5
                    ? normalize(mul((float3x3)UNITY_MATRIX_M, macroOS))
                    : nWS;
                half viewFacingMacro = saturate(dot(macroWS, vWS));
                half viewFacingMicro = saturate(dot(nWS, vWS));

                half fresnel = pow(1.0 - viewFacingMacro, 2.0) * 0.60 + pow(1.0 - viewFacingMicro, 2.3) * 0.40;
                half backScatter = pow(saturate(dot(-vWS, lDir)), 2.5);
                half rimMask = fresnel * (0.28 + 0.72 * crestHeight) * (0.68 + 0.58 * pyro);
                half3 scatterGlow = _RimColor.rgb * (rimMask * 0.42 + backScatter * fresnel * 0.48);

                // Radial Inner-Core Subsurface Scattering (STRICTLY ascending smoothstep! Backlit through crevices without washing out sunlit folds!)
                float footDist = length(IN.posOS.xz - float2(0.0, 0.08));
                half radialCore = exp(-footDist * 1.85) * (1.0 - smoothstep(0.08, 1.18, footDist));
                half creviceTrans = lerp(1.0, 0.25, billowCrest) * (0.40 + 0.60 * crestHeight);
                half goldenVein = smoothstep(0.48, 0.88, curlMask * 0.62 + fineWisp * 0.38);
                half3 coreSSS = _GoldCoreColor.rgb * ((radialCore * creviceTrans * 0.56 + radialCore * goldenVein * 0.34) * _GoldCoreStrength);

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                float sceneRawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(sceneRawDepth, _ZBufferParams);
                float depthFade = saturate((sceneEyeDepth - IN.viewDepth) / max(_SoftDepth, 0.05));

                half alpha;
                if (_IsOuterVeil > 0.5)
                {
                    half wispDensity = smoothstep(0.28, 0.78, pyro * 0.68 + fineWisp * 0.32);
                    half shellFade = smoothstep(0.05, 0.46, viewFacingMacro) * lerp(1.0, 0.44, viewFacingMacro * viewFacingMacro);
                    alpha = saturate(wispDensity * shellFade * IN.color.a * _Opacity * depthFade);
                }
                else
                {
                    half edgeTurb = (pyro * 0.70 + fineWisp * 0.30 - 0.46) * 0.55;
                    half silhouette = smoothstep(0.09, 0.50, pow(viewFacingMacro, _EdgeSoftness * 0.60) + edgeTurb);
                    half tailErode = lerp(1.0, smoothstep(0.22, 0.76, pyro + 0.16), IN.color.b * 0.86);
                    alpha = saturate(silhouette * tailErode * IN.color.a * _Opacity * depthFade);
                }

                half3 hdrCol = baseCloud + scatterGlow + coreSSS;
                return half4(hdrCol, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
