Shader "Hidden/Zaomeng/NineHeaven/URPAtmosphere"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "NineHeavenURPAtmosphere"

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            float4 _AerialColor;
            float4 _AerialWarmColor;
            float _AerialStart;
            float _AerialRange;
            float _AerialMax;

            float4 _HeightFogColor;
            float _HeightFogBaseY;
            float _HeightFogFalloff;
            float _HeightFogDensity;
            float _HeightFogMax;
            float _SunScatterStrength;

            // V36 Physical Lighting & Atmosphere Extensions
            float _ContactShadowStrength;
            float _CloudShadowStrength;
            float _GodRayStrength;
            float _CavernAirStrength;
            float4 _CavernAirColor;
            float4 _NH_CamForward;

            struct Attributes
            {
                uint vertexID : SV_VertexID;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = GetFullScreenTriangleVertexPosition(IN.vertexID);
                OUT.uv = GetFullScreenTriangleTexCoord(IN.vertexID);
                return OUT;
            }

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float MistNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x),
                            lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }

            float MistFbm(float2 p)
            {
                return 0.58 * MistNoise(p) + 0.28 * MistNoise(p * 2.13 + 5.7) + 0.14 * MistNoise(p * 4.41 + 13.2);
            }

            bool IsSkyDepth(float rawDepth)
            {
                #if UNITY_REVERSED_Z
                    return rawDepth <= 0.00001;
                #else
                    return rawDepth >= 0.99999;
                #endif
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                half4 src = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float3 col = src.rgb;

                float rawDepth = SampleSceneDepth(uv);
                bool isSky = IsSkyDepth(rawDepth);
                Light mainLight = GetMainLight();
                float3 sunDir = normalize(mainLight.direction);
                float3 sunChroma = mainLight.color / max(1.0, max(mainLight.color.r, max(mainLight.color.g, mainLight.color.b)));
                float ign = frac(52.9829189 * frac(dot(IN.positionCS.xy, float2(0.06711056, 0.00583715))));

                float3 rayDir;
                float dist = 500.0;
                float3 posWS = _WorldSpaceCameraPos;

                if (!isSky)
                {
                    posWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                    float3 camToPt = posWS - _WorldSpaceCameraPos;
                    dist = length(camToPt);
                    rayDir = camToPt / max(dist, 1e-4);

                    // --- 1. Raymarched Screen-Space Micro Contact Shadows (SSCS) ---
                    // Grounds grass roots, stone steps, railings, and characters with tight sub-meter occlusion!
                    if (_ContactShadowStrength > 0.001 && dist > 0.35 && dist < 34.0)
                    {
                        float distFade = (1.0 - smoothstep(18.0, 34.0, dist)) * smoothstep(0.35, 1.0, dist);
                        float occ = 0.0;
                        float stepScale = lerp(0.045, 0.085, saturate(dist / 24.0));
                        [loop]
                        for (int s = 1; s <= 6; s++)
                        {
                            float stepDist = (s - 0.35 + ign * 0.65) * stepScale;
                            float3 probeWS = posWS + sunDir * stepDist;
                            float4 probeClip = mul(UNITY_MATRIX_VP, float4(probeWS, 1.0));
                            if (probeClip.w <= 0.05) break;
                            float3 probeNDC = ComputeNormalizedDeviceCoordinatesWithZ(probeWS, UNITY_MATRIX_VP);
                            if (probeNDC.x < 0.003 || probeNDC.x > 0.997 || probeNDC.y < 0.003 || probeNDC.y > 0.997) break;

                            float tapRaw = SampleSceneDepth(probeNDC.xy);
                            if (!IsSkyDepth(tapRaw))
                            {
                                float tapEye = LinearEyeDepth(tapRaw, _ZBufferParams);
                                float rayEye = LinearEyeDepth(probeNDC.z, _ZBufferParams);
                                float dz = rayEye - tapEye;
                                float thicknessMask = smoothstep(0.016, 0.048, dz) * (1.0 - smoothstep(0.18, 0.36, dz));
                                occ = max(occ, thicknessMask);
                            }
                        }
                        float srcLum = dot(col, float3(0.299, 0.587, 0.114));
                        float litWeight = smoothstep(0.03, 0.22, srcLum);
                        col *= lerp(1.0, 0.58, occ * _ContactShadowStrength * distFade * litWeight);
                    }

                    // --- 2. World-Space Drifting Cloud Shadows (Coupled to Volumetric Sky Cloud Drift) ---
                    if (_CloudShadowStrength > 0.001 && dist < 380.0)
                    {
                        float2 cloudProj = posWS.xz + sunDir.xz * ((380.0 - posWS.y) / max(sunDir.y, 0.28));
                        float cDrift = _Time.y * 0.018;
                        float cMacro = MistFbm(cloudProj * 0.0085 + float2(cDrift, -cDrift * 0.58));
                        float cDetail = MistNoise(cloudProj * 0.021 + float2(cDrift * 1.4, cDrift * 0.6));
                        float cloudPatch = smoothstep(0.45, 0.77, cMacro * 0.78 + cDetail * 0.22);
                        float srcLum = dot(col, float3(0.299, 0.587, 0.114));
                        float litGate = smoothstep(0.08, 0.34, srcLum);
                        float nearSoft = smoothstep(2.0, 12.0, dist);
                        float shadowAmt = cloudPatch * _CloudShadowStrength * litGate * nearSoft;
                        col *= lerp(float3(1.0, 1.0, 1.0), float3(0.72, 0.77, 0.86), shadowAmt);
                    }

                    // --- 3. Multi-Ridge Rayleigh + Mie Aerial Perspective & 3D Billowing Valley Height Mist ---
                    if (_AerialMax > 0.001 || _HeightFogMax > 0.001)
                    {
                        float aerialT = saturate((dist - _AerialStart) / max(_AerialRange, 1.0));
                        aerialT = aerialT * aerialT * (3.0 - 2.0 * aerialT) * _AerialMax;

                        float sunRaw = saturate(dot(rayDir, sunDir));
                        float sunBroad = pow(saturate(dot(rayDir, sunDir) * 0.5 + 0.5), 2.5);
                        float sunAlign = pow(sunRaw, 4.0) * 0.78 + sunBroad * 0.36;
                        float3 aerialCol = lerp(_AerialColor.rgb, _AerialWarmColor.rgb, saturate(sunAlign * _SunScatterStrength));

                        float mistCurl = MistFbm(posWS.xz * 0.022 + float2(posWS.y * 0.016 + _Time.y * 0.012, -posWS.y * 0.012));
                        float relPtH = (posWS.y - _HeightFogBaseY) + (mistCurl - 0.5) * 10.5;
                        float hIntegral = exp(-max(0.0, relPtH) * _HeightFogFalloff);
                        float valleyWeight = saturate(smoothstep(16.0, -18.0, relPtH) * 0.85 + hIntegral * 0.36);
                        float distMist = 1.0 - exp(-max(0.0, dist - 32.0) * _HeightFogDensity);
                        float heightFogAmt = saturate(distMist * valleyWeight * _HeightFogMax * lerp(0.76, 1.20, mistCurl));

                        float shaftMask = smoothstep(58.0, 185.0, dist) * sunAlign * 0.14;
                        col = lerp(col, aerialCol, aerialT);
                        col = lerp(col, _HeightFogColor.rgb * lerp(float3(0.94, 0.98, 1.03), float3(1.02, 1.00, 0.96), sunBroad), heightFogAmt);
                        col += _AerialWarmColor.rgb * (shaftMask * _SunScatterStrength * 0.65);
                    }

                    // --- 4. Subterranean Humid Cavern Volumetric Air (Act 1 Underworld Only!) ---
                    if (_CavernAirStrength > 0.001)
                    {
                        float swirl = MistFbm(posWS.xz * 0.07 + float2(_Time.y * 0.025, posWS.y * 0.06));
                        float depthBand = (1.0 - exp(-max(0.0, dist - 7.0) * 0.026)) * saturate(_CavernAirStrength);
                        float3 airGlow = _CavernAirColor.rgb * lerp(0.72, 1.28, swirl);
                        col = lerp(col, airGlow, depthBand * 0.32);
                        // Soft local rim bloom in humid cavern air around luminous braziers/mirror
                        float hiMask = smoothstep(0.65, 1.85, dot(src.rgb, float3(0.299, 0.587, 0.114)));
                        col += airGlow * (hiMask * 0.08 * _CavernAirStrength);
                    }
                }
                else
                {
                    float3 farWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                    rayDir = normalize(farWS - _WorldSpaceCameraPos);
                }

                // --- 5. True Depth-Occluded Volumetric Crepuscular Sun Shafts (God Rays) ---
                if (_GodRayStrength > 0.001)
                {
                    float camSunDot = dot(normalize(_NH_CamForward.xyz), sunDir);
                    if (camSunDot > 0.05)
                    {
                        float3 sunFarWS = _WorldSpaceCameraPos + sunDir * 550.0;
                        float4 sunClip = mul(UNITY_MATRIX_VP, float4(sunFarWS, 1.0));
                        if (sunClip.w > 0.1)
                        {
                            float2 sunUV = ComputeNormalizedDeviceCoordinatesWithZ(sunFarWS, UNITY_MATRIX_VP).xy;
                            float2 toSun = sunUV - uv;
                            float uvLen = length(toSun);
                            float2 traceVec = (uvLen > 1e-4) ? (toSun / uvLen) * min(uvLen, 0.42) : float2(0.0, 0.0);

                            float shaftAccum = 0.0;
                            float weight = 1.0;
                            const int RAY_STEPS = 14;
                            [loop]
                            for (int r = 0; r < RAY_STEPS; r++)
                            {
                                float tFrac = (r + ign) / RAY_STEPS;
                                float2 tapUV = uv + traceVec * tFrac;
                                if (tapUV.x >= 0.002 && tapUV.x <= 0.998 && tapUV.y >= 0.002 && tapUV.y <= 0.998)
                                {
                                    float tapRaw = SampleSceneDepth(tapUV);
                                    float openVal;
                                    if (IsSkyDepth(tapRaw))
                                    {
                                        openVal = 1.0;
                                    }
                                    else
                                    {
                                        float tapEye = LinearEyeDepth(tapRaw, _ZBufferParams);
                                        openVal = smoothstep(105.0, 225.0, tapEye) * 0.38;
                                    }
                                    shaftAccum += openVal * weight;
                                }
                                weight *= 0.90;
                            }
                            shaftAccum /= 7.6;

                            float viewSunAlign = saturate(dot(rayDir, sunDir));
                            float miePhase = pow(viewSunAlign, 3.0) * 0.56 + pow(viewSunAlign, 12.0) * 0.42;
                            float facingFade = smoothstep(0.08, 0.48, camSunDot);
                            // Physically-grounded air distance accumulation: NEVER washes out foreground lanterns/trees (0..12m)!
                            // Strongest across mid/far silhouetted ridges, pavilions & arches (14m..48m+); very subtle on open sky.
                            float distAccum = isSky ? 0.08 : smoothstep(10.0, 44.0, dist);
                            float3 rayTint = lerp(_AerialWarmColor.rgb, sunChroma, 0.55);
                            col += rayTint * (shaftAccum * miePhase * facingFade * distAccum * _GodRayStrength * 0.24);
                        }
                    }
                }

                return half4(max(col, 0.0), src.a);
            }
            ENDHLSL
        }
    }
}
