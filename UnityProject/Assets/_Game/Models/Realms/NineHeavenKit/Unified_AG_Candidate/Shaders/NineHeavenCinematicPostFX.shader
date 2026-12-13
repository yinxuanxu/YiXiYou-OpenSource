Shader "Hidden/Zaomeng/NineHeaven/CinematicPostFX"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always

        // Pass 0: Soft-threshold HDR Bloom Prefilter
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragPrefilter
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BloomThreshold;

            float4 FragPrefilter(v2f_img i) : SV_Target
            {
                // 4-tap box downsample to prevent fireflies
                float2 d = _MainTex_TexelSize.xy * 0.5;
                float3 c = tex2D(_MainTex, i.uv + float2(-d.x, -d.y)).rgb
                         + tex2D(_MainTex, i.uv + float2( d.x, -d.y)).rgb
                         + tex2D(_MainTex, i.uv + float2(-d.x,  d.y)).rgb
                         + tex2D(_MainTex, i.uv + float2( d.x,  d.y)).rgb;
                c *= 0.25;
                float br = max(c.r, max(c.g, c.b));
                float knee = _BloomThreshold * 0.45 + 1e-4;
                float soft = clamp(br - _BloomThreshold + knee, 0.0, 2.0 * knee);
                soft = (soft * soft) / (4.0 * knee + 1e-4);
                float contrib = max(soft, br - _BloomThreshold) / max(br, 1e-4);
                return float4(max(0.0, c * contrib), 1.0);
            }
            ENDCG
        }

        // Pass 1: Separable Gaussian Blur (Horizontal / Vertical controlled by _BlurDir)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragBlur
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float2 _BlurDir;

            float4 FragBlur(v2f_img i) : SV_Target
            {
                float2 stepUV = _BlurDir * _MainTex_TexelSize.xy;
                float3 c = tex2D(_MainTex, i.uv).rgb * 0.227027;
                c += tex2D(_MainTex, i.uv + stepUV * 1.384615).rgb * 0.316216;
                c += tex2D(_MainTex, i.uv - stepUV * 1.384615).rgb * 0.316216;
                c += tex2D(_MainTex, i.uv + stepUV * 3.230769).rgb * 0.070270;
                c += tex2D(_MainTex, i.uv - stepUV * 3.230769).rgb * 0.070270;
                return float4(c, 1.0);
            }
            ENDCG
        }

        // Pass 2: Composite (SSAO Contact Shadows + Aerial Perspective + Bloom + ACES Filmic + Grading + Vignette)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragComposite
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            sampler2D _BloomTex;
            sampler2D _SSAOTex;
            sampler2D _CameraDepthTexture;

            float4 _AerialColor;
            float4 _AerialWarmColor;
            float _AerialStart;
            float _AerialRange;
            float _AerialMax;
            float4 _CamWorldPos;
            float4 _CamForward;
            float4 _CamRightScaled;
            float4 _CamUpScaled;
            float _HeightFogEnabled;
            float4 _HeightFogColor;
            float _HeightFogBase;
            float _HeightFogFalloff;
            float _HeightFogDensity;
            float _HeightFogMax;
            float _BloomIntensity;
            float _SSAOIntensity;
            float _PostExposure;
            float _Contrast;
            float _Saturation;
            float _Vignette;

            float3 ACESFilm(float3 x)
            {
                float a = 2.51;
                float b = 0.03;
                float c = 2.43;
                float d = 0.59;
                float e = 0.14;
                return saturate((x * (a * x + b)) / (x * (c * x + d) + e));
            }

            float4 FragComposite(v2f_img i) : SV_Target
            {
                float3 col = tex2D(_MainTex, i.uv).rgb;

                // Depth-based layered aerial perspective mist & foreground SSAO contact shadows
                float rawDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.uv);
                float depth01 = Linear01Depth(rawDepth);
                if (depth01 < 0.996)
                {
                    float eyeDist = LinearEyeDepth(rawDepth);
                    // Grounded warm-umber foreground SSAO contact shadows BEFORE aerial mist (NO cold blue-grey mud!)
                    float ssaoRaw = tex2D(_SSAOTex, i.uv).r;
                    float ssaoFade = 1.0 - saturate((eyeDist - 45.0) / 45.0);
                    float aoFactor = lerp(1.0, ssaoRaw, _SSAOIntensity * ssaoFade);
                    col *= lerp(float3(0.36, 0.32, 0.27), float3(1.0, 1.0, 1.0), aoFactor);

                    // Foreground warm-earthy mountain presence vs distant cool silver-slate mist separation!
                    float foreWarm = 1.0 - saturate((eyeDist - 18.0) / 38.0);
                    col *= lerp(float3(1.0, 1.0, 1.0), float3(1.03, 0.99, 0.93), foreWarm * 0.65);

                    float distT = saturate((eyeDist - _AerialStart) / max(1.0, _AerialRange));
                    // Exponential-like smooth falloff for multi-layer mountain separation
                    float mist = (1.0 - exp(-distT * 2.15)) * _AerialMax;
                    float3 mistCol = lerp(_AerialColor.rgb, _AerialWarmColor.rgb, saturate(i.uv.y * 0.75) * distT);
                    col = lerp(col, mistCol, mist);

                    // True World-Space Exponential Valley Height Fog (wraps chasm bases & piers seamlessly in luminous valley mist!)
                    if (_HeightFogEnabled > 0.5)
                    {
                        float2 uvNorm = i.uv;
                        #if UNITY_UV_STARTS_AT_TOP
                        if (_MainTex_TexelSize.y < 0) uvNorm.y = 1.0 - uvNorm.y;
                        #endif
                        float2 ndc = uvNorm * 2.0 - 1.0;
                        float3 rayDir = _CamForward.xyz + _CamRightScaled.xyz * ndc.x + _CamUpScaled.xyz * ndc.y;
                        float3 worldPos = _CamWorldPos.xyz + rayDir * eyeDist;
                        float aboveBase = max(0.0, worldPos.y - _HeightFogBase);
                        float hWeight = exp(-aboveBase * _HeightFogFalloff);
                        float dWeight = 1.0 - exp(-max(0.0, eyeDist - 12.0) * _HeightFogDensity);
                        float vFog = saturate(hWeight * dWeight) * _HeightFogMax;
                        col = lerp(col, _HeightFogColor.rgb, vFog);
                    }
                }

                // Add silky HDR Bloom (in Linear HDR space)
                float3 bloom = tex2D(_BloomTex, i.uv).rgb;
                col += bloom * _BloomIntensity;

                // Exposure + ACES Filmic Tone Mapping (in Linear space -> Linear [0..1])
                col = max(0.0, col * _PostExposure);
                col = ACESFilm(col);

                // Convert to perceptual sRGB space BEFORE contrast/saturation/vignette so shadows NEVER crush to dead black!
                float3 srgb = pow(max(col, 1e-5), 1.0 / 2.2);
                float luma = dot(srgb, float3(0.2126, 0.7152, 0.0722));
                srgb = lerp(luma.xxx, srgb, _Saturation);
                srgb = saturate((srgb - 0.5) * _Contrast + 0.5);

                // Gentle photographic edge vignette
                float2 centered = i.uv * 2.0 - 1.0;
                float vig = 1.0 - dot(centered, centered) * _Vignette;
                srgb *= saturate(vig);

                // Convert back to Linear for Unity's sRGB render target write
                float3 outLinear = pow(max(srgb, 0.0), 2.2);
                return float4(outLinear, 1.0);
            }
            ENDCG
        }

        // Pass 3: Half-Res DepthNormals Screen-Space Ambient Occlusion (SSAO)
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragSSAO
            #include "UnityCG.cginc"

            sampler2D _CameraDepthNormalsTexture;
            float4 _CameraDepthNormalsTexture_TexelSize;
            float4x4 _InvProjMatrix;
            float _SSAORadius;
            float _SSAOBias;
            float _SSAOPower;

            float3 GetViewPos(float2 uv, float eyeDepth)
            {
                float4 clipPos = float4(uv * 2.0 - 1.0, 1.0, 1.0);
                float4 viewRay = mul(_InvProjMatrix, clipPos);
                viewRay.xyz /= max(abs(viewRay.w), 1e-5);
                return viewRay.xyz * (eyeDepth / max(abs(viewRay.z), 1e-5));
            }

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float4 FragSSAO(v2f_img i) : SV_Target
            {
                float centerDepth01;
                float3 centerNormal;
                DecodeDepthNormal(tex2D(_CameraDepthNormalsTexture, i.uv), centerDepth01, centerNormal);
                if (centerDepth01 >= 0.995)
                    return float4(1.0, 1.0, 1.0, 1.0);

                float centerEye = centerDepth01 * _ProjectionParams.z;
                if (centerEye > 110.0)
                    return float4(1.0, 1.0, 1.0, 1.0);

                float3 centerPos = GetViewPos(i.uv, centerEye);
                centerNormal = normalize(centerNormal);

                // Screen-space projected sample radius clamped cleanly
                float2 screenRadius = float2(_SSAORadius / max(centerEye, 0.6), _SSAORadius / max(centerEye, 0.6));
                screenRadius.x *= _ScreenParams.y / max(_ScreenParams.x, 1.0);
                screenRadius = clamp(screenRadius, float2(0.002, 0.002), float2(0.055, 0.055));

                float angleOffset = Hash12(i.uv * _ScreenParams.xy) * 6.2831853;
                float occ = 0.0;
                const int SAMPLES = 12;

                for (int k = 0; k < SAMPLES; k++)
                {
                    float fracK = (k + 0.5) / (float)SAMPLES;
                    float ang = angleOffset + k * 2.3999632; // Golden angle spiral
                    float2 dir = float2(cos(ang), sin(ang));
                    float2 sampleUV = i.uv + dir * (screenRadius * sqrt(fracK));
                    if (sampleUV.x < 0.0 || sampleUV.x > 1.0 || sampleUV.y < 0.0 || sampleUV.y > 1.0)
                        continue;

                    float sDepth01;
                    float3 sNormal;
                    DecodeDepthNormal(tex2D(_CameraDepthNormalsTexture, sampleUV), sDepth01, sNormal);
                    if (sDepth01 >= 0.994) continue;
                    float sEye = sDepth01 * _ProjectionParams.z;
                    float3 sPos = GetViewPos(sampleUV, sEye);

                    float3 diff = sPos - centerPos;
                    float dist = length(diff);
                    if (dist < 1e-4 || dist > _SSAORadius * 1.25) continue;
                    float3 v = diff / dist;

                    float ndotv = max(0.0, dot(centerNormal, v) - _SSAOBias);
                    float rangeFalloff = saturate(1.0 - (dist / (_SSAORadius * 1.25)));
                    rangeFalloff *= rangeFalloff;
                    occ += ndotv * rangeFalloff;
                }

                float ao = clamp(1.0 - (occ / (float)SAMPLES) * _SSAOPower, 0.38, 1.0);
                return float4(ao, centerDepth01, 0.0, 1.0);
            }
            ENDCG
        }

        // Pass 4: Depth-Aware Bilateral Blur for SSAO
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment FragSSAOBlur
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float2 _BlurDir;

            float4 FragSSAOBlur(v2f_img i) : SV_Target
            {
                float2 centerData = tex2D(_MainTex, i.uv).rg;
                float centerAO = centerData.r;
                float centerD = centerData.g;

                float2 stepUV = _BlurDir * _MainTex_TexelSize.xy;
                float sumAO = centerAO * 0.25;
                float sumW = 0.25;

                static const float offsets[4] = { -2.0, -1.0, 1.0, 2.0 };
                static const float weights[4] = { 0.125, 0.25, 0.25, 0.125 };

                for (int k = 0; k < 4; k++)
                {
                    float2 d = tex2D(_MainTex, i.uv + stepUV * offsets[k]).rg;
                    float depthDiff = abs(d.g - centerD) * _ProjectionParams.z;
                    float edgeW = exp(-depthDiff * 1.4);
                    float w = weights[k] * edgeW;
                    sumAO += d.r * w;
                    sumW += w;
                }
                return float4(sumAO / max(sumW, 1e-4), centerD, 0.0, 1.0);
            }
            ENDCG
        }
    }
}
