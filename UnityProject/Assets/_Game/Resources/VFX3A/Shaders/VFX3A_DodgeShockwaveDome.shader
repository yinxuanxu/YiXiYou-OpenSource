Shader "Custom/VFX3A/DodgeShockwaveDome"
{
    Properties
    {
        _SmokeTex ("Seamless Triplanar Sumi-Ink Flow Texture", 2D) = "white" {}
        _InkSmokeColor ("Deep Painterly Sumi-Ink Charcoal Cloud", Color) = (0.026, 0.024, 0.030, 1.0)
        [HDR] _RimSparkColor ("Velvety Dusty-Gold Mist Cradle Glow", Color) = (2.05, 1.12, 0.34, 1.0)
        [HDR] _CrimsonArcColor ("Calligraphic Upper Crimson Brush Flare", Color) = (3.85, 0.30, 0.06, 1.0)
        _RefractStrength ("Single-Image Air Refraction Strength", Range(0.0, 0.08)) = 0.032
        _ChromaticOffset ("Subtle Edge Chromatic Dispersion", Range(0.0, 0.015)) = 0.0040
        _Expand01 ("Shockwave Expansion Progress (0..1)", Range(0.0, 1.0)) = 0.16
        _Opacity ("Master Shell Opacity", Range(0.0, 1.5)) = 0.96
        _SoftDepth ("Soft Scene Depth Fade (m)", Range(0.05, 1.5)) = 0.42
        _ShellPass ("0=Pre-Hero Refraction Lens (Queue 3013), 1=Post-Hero Front Ink-Fire Veil (Queue 3015, No OpaqueTex)", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            // Default Queue Transparent+13 (3013) BEFORE SpiritAfterimage (3014) so _CameraOpaqueTexture NEVER erases Wukong!
            // Post-Hero front veil instance sets mat.renderQueue = 3015 & _ShellPass = 1.0 (pure alpha, NO SampleSceneColor!).
            "Queue" = "Transparent+13"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Back
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "DodgeCalligraphicSumiDomeV15DepthSoftVelvet"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_SmokeTex); SAMPLER(sampler_SmokeTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _InkSmokeColor;
                half4 _RimSparkColor;
                half4 _CrimsonArcColor;
                float _RefractStrength;
                float _ChromaticOffset;
                float _Expand01;
                float _Opacity;
                float _SoftDepth;
                float _ShellPass;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float3 posOS      : TEXCOORD2;
                float4 screenPos  : TEXCOORD3;
                float  viewDepth  : TEXCOORD4;
            };

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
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

            half4 SampleTriplanarSmoke(float3 dir3, float scale, float scrollY)
            {
                float3 w = pow(abs(dir3), 4.0);
                w /= max(w.x + w.y + w.z, 1e-4);
                half4 sYZ = SAMPLE_TEXTURE2D(_SmokeTex, sampler_SmokeTex, dir3.zy * scale + float2(0.0, -scrollY));
                half4 sXZ = SAMPLE_TEXTURE2D(_SmokeTex, sampler_SmokeTex, dir3.xz * scale + float2(scrollY * 0.5, 0.0));
                half4 sXY = SAMPLE_TEXTURE2D(_SmokeTex, sampler_SmokeTex, dir3.xy * scale + float2(0.0, -scrollY));
                return sYZ * w.x + sXZ * w.y + sXY * w.z;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vPos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs vNrm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = vPos.positionCS;
                OUT.positionWS = vPos.positionWS;
                OUT.normalWS = normalize(vNrm.normalWS);
                OUT.posOS = IN.positionOS.xyz;
                OUT.screenPos = ComputeScreenPos(vPos.positionCS);
                OUT.viewDepth = -TransformWorldToView(vPos.positionWS).z;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                half ndotv = saturate(dot(nWS, vWS));
                half rDom = sqrt(max(0.0, 1.0 - ndotv * ndotv));
                float lifeFade = 1.0 - smoothstep(0.36, 0.80, _Expand01);
                if (lifeFade < 0.005) discard;

                float3 camRight = UNITY_MATRIX_V[0].xyz;
                float3 camUp    = UNITY_MATRIX_V[1].xyz;
                float2 vPlane = float2(dot(nWS, camRight), dot(nWS, camUp));
                float vAz = atan2(vPlane.y, vPlane.x);

                float3 dir3 = normalize(IN.posOS + float3(1e-4, 0, 0));
                half4 smA = SampleTriplanarSmoke(dir3, 1.25, _Expand01 * 0.45);
                half4 smB = SampleTriplanarSmoke(normalize(dir3 + float3(smA.r - 0.5, smA.b - 0.5, 0.0) * 0.38), 2.35, _Expand01 * 0.65);

                float3 swirlP = dir3 * 2.4 + float3(0.0, -_Expand01 * 1.4, 0.0);
                float3 q = float3(
                    Noise3D(swirlP * 1.1 + float3(1.7, 5.2, 3.1)),
                    Noise3D(swirlP * 1.1 + float3(6.4, 2.3, 8.7)),
                    Noise3D(swirlP * 1.1 + float3(3.9, 8.1, 1.4))
                ) - 0.5;
                float3 wp = swirlP + q * 1.45;
                float procB = 0.54 * Noise3D(wp * 1.45) + 0.30 * Noise3D(wp * 3.1 + float3(2.4, 7.1, 4.3)) + 0.16 * Noise3D(wp * 6.2);
                float billow = saturate(procB * 0.50 + smA.r * 0.28 + smB.b * 0.22);
                float fineWisp = saturate(smB.r * 0.50 + Noise3D(wp * 8.2 - float3(0, _Expand01 * 3.4, 0)) * 0.50);

                // V15 FIX: Soft scene depth fade eliminates hard geometric ring where the lower hemisphere intersects floor terrain!
                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                float sceneRawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(sceneRawDepth, _ZBufferParams);
                float depthFade = saturate((sceneEyeDepth - IN.viewDepth) / max(_SoftDepth, 0.05));

                // PASS 0 (Queue 3013 BEFORE SpiritAfterimage): Background Chromatic Refraction Lens ONLY (NEVER erases hero!)
                if (_ShellPass < 0.5)
                {
                    float3 nVS = mul((float3x3)UNITY_MATRIX_V, nWS);
                    // V13: Perturb refraction radius with billow so upper-right un-smoked arc NEVER shows a compass-smooth circle!
                    float rRefr = rDom + (billow - 0.5) * 0.14;
                    float refrEnvelope = smoothstep(0.32, 0.78, rRefr) * (1.0 - smoothstep(0.84, 0.995, rRefr)) * lifeFade * depthFade;
                    // V12 DX11/Vulkan/Metal/GL exact projection + aspect-aware refraction delta via UNITY_MATRIX_P & _ProjectionParams.x!
                    float4 refrCS = mul(UNITY_MATRIX_P, float4(nVS.x, nVS.y, 0.0, 0.0));
                    float2 refrScreen = float2(refrCS.x, refrCS.y * _ProjectionParams.x) / max(abs(UNITY_MATRIX_P[1][1]), 1e-4);
                    float2 refrDir = refrScreen * (_RefractStrength * refrEnvelope * (0.68 + 0.52 * billow));
                    half rCol = SampleSceneColor(saturate(screenUV + refrDir * (1.0 + _ChromaticOffset * 38.0))).r;
                    half gCol = SampleSceneColor(saturate(screenUV + refrDir)).g;
                    half bCol = SampleSceneColor(saturate(screenUV + refrDir * (1.0 - _ChromaticOffset * 38.0))).b;
                    half3 refrBg = half3(rCol, gCol, bCol);
                    half subtleGlass = exp(-pow((rDom - 0.94) / 0.036, 2.0)) * smoothstep(0.35, 0.80, billow) * 0.14 * lifeFade * depthFade;
                    half outAlpha = saturate(max(subtleGlass, smoothstep(0.0, 0.14, refrEnvelope)));
                    half3 outCol = refrBg + half3(0.88, 0.80, 0.70) * subtleGlass;
                    return half4(outCol, outAlpha);
                }

                // PASS 1 (Queue 3015 AFTER SpiritAfterimage): V15 Velvety Silky Sumi-Ink & Dusty-Ochre Mist Veil + Gestural Broken Crimson Slash!
                float rWarp = rDom + (billow - 0.5) * 0.36 + (fineWisp - 0.5) * 0.14;
                half rimBand = smoothstep(0.28, 0.84, rWarp);
                half outerSoft = 1.0 - smoothstep(0.70, 0.99, rWarp);
                float lowerCradle = 1.0 - smoothstep(-0.24, 0.52, vPlane.y + (billow - 0.5) * 0.28);

                // Broad velvety smoky-ash & suspended dusty-ochre mist veil (zero chunky fiery orange blobs -> matches ref_dodge Row 3 Col 3!)
                float sumiCloud  = smoothstep(0.06 + _Expand01 * 0.18, 0.68, billow) * rimBand * outerSoft * (0.22 + 0.90 * lowerCradle);
                float dustyAmber = smoothstep(0.22 + _Expand01 * 0.18, 0.90, billow * 0.58 + fineWisp * 0.42) * rimBand * outerSoft * lowerCradle;

                // Wrapped angle difference via atan2(sin, cos) — ZERO +-PI branch-cut seam!
                // V14: Gestural broken calligraphic ink-slash even at t=0.03 (stronger radial curl wobble + smooth brush-tip taper near head!)
                float dAz = atan2(sin(vAz - 2.22), cos(vAz - 2.22));
                float slashAngleMask = exp(-pow(dAz / 0.52, 2.0)) * smoothstep(-0.85, -0.18, dAz);
                float slashPath = (rDom + (billow - 0.5) * 0.22 + (fineWisp - 0.5) * 0.08) - 0.82;
                float slashFrag = smoothstep(0.34 + _Expand01 * 0.34, 0.76 + _Expand01 * 0.14, fineWisp * 0.62 + billow * 0.38);
                float slashSmokeRibbon = exp(-pow(slashPath / (0.056 + 0.040 * slashAngleMask), 2.0)) * slashAngleMask * smoothstep(0.22, 0.74, billow) * 0.66;
                float razorCrimsonSlash = exp(-pow(slashPath / (0.015 + 0.018 * slashAngleMask), 2.0)) * slashAngleMask * slashFrag;
                float hotInnerCore = exp(-pow(slashPath / (0.005 + 0.006 * slashAngleMask), 2.0)) * exp(-pow(dAz / 0.32, 2.0)) * smoothstep(0.50 + _Expand01 * 0.22, 0.90, fineWisp);

                half3 warmSmokeTint = lerp(_InkSmokeColor.rgb, half3(0.36, 0.24, 0.13), smoothstep(0.20, 0.78, billow * 0.55 + fineWisp * 0.45) * lowerCradle);
                half3 amberEmber = lerp(half3(0.84, 0.46, 0.16), _RimSparkColor.rgb, smoothstep(0.36, 0.90, fineWisp));
                half3 surfCol = lerp(warmSmokeTint, amberEmber, saturate(dustyAmber * 0.56))
                              + _CrimsonArcColor.rgb * (razorCrimsonSlash * 0.98)
                              + half3(4.50, 2.15, 0.48) * (hotInnerCore * 0.86);
                half surfAlpha = saturate((sumiCloud * 0.86 + slashSmokeRibbon * 0.64 + dustyAmber * 0.46 + razorCrimsonSlash * 0.84 + hotInnerCore * 0.66) * lifeFade * depthFade * _Opacity);
                return half4(surfCol, surfAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
