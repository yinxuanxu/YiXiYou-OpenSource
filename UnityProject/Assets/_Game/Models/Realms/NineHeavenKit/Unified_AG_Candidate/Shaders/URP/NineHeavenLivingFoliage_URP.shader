Shader "Zaomeng/NineHeaven/LivingFoliage_URP"
{
    Properties
    {
        _Color ("Foliage Tint", Color) = (0.86, 0.87, 0.85, 1)
        _MainTex ("Albedo + Alpha Cutout", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _Cutoff ("Alpha Cutoff", Range(0.05, 0.85)) = 0.36
        _Desaturate ("Alpine Desaturation", Range(0, 0.85)) = 0.42
        _Smoothness ("Smoothness", Range(0, 0.6)) = 0.24
        _NormalUpBias ("Soft Upward Normal Bias", Range(0, 1)) = 0.22
        _NeedleRimColor ("Alpine Cuticle Silver Sheen", Color) = (0.74, 0.78, 0.76, 1)
        _NeedleRimStrength ("Cuticle Sheen Strength", Range(0, 0.6)) = 0.16

        [Header(Layered Alpine Gust Wind and Hit Shake)]
        _WindStrength ("Local Wind Strength", Range(0, 2.0)) = 0.26
        _WindSpeed ("Wind Speed", Range(0.2, 4.0)) = 1.40
        _FlutterAmp ("Needle Tip Flutter", Range(0, 0.15)) = 0.032
        _HeightWindMask ("Height-Based Root Pin (0=VColor, 1=HeightY)", Range(0, 1)) = 0.0
        _WindHeightScale ("Grass/Fern Height Scale (m)", Range(0.1, 3.0)) = 0.65
        _PlayerBendStrength ("Player Grass-Parting Bend", Range(0, 1.5)) = 0.0

        [Header(Shadowed Sunlit Scattering)]
        _TranslucencyColor ("Backlight Glow Color", Color) = (0.34, 0.36, 0.26, 1)
        _TranslucencyStrength ("Translucency Strength", Range(0, 0.8)) = 0.18
        _SnowFrost ("Alpine Snow Frost Coverage", Range(0, 1)) = 0.0

        [Header(Per Tree Hit Shake Driven by MaterialPropertyBlock)]
        _HitShakeAmp ("Hit Shake Amplitude", Float) = 0.0
        _HitShakeDir ("Hit Shake Direction", Vector) = (1, 0, 0, 0)
        _HitShakeTime ("Hit Shake Elapsed", Float) = 0.0

        [Header(V37 Physical Waxy Cuticle Specular and Botanical Variation)]
        _LeafSpecStrength ("Waxy Cuticle Specular Strength", Range(0, 1.2)) = 0.42
        _LeafSpecPower ("Waxy Cuticle Gloss Exponent", Range(8, 96)) = 34.0
        _BotanicalHueVar ("Botanical Multi Tone Hue Variation", Range(0, 0.8)) = 0.28
        _RootContactAO ("Grass Root Contact Darkening", Range(0, 0.85)) = 0.52
        _BounceGIStrength ("Sun Ground Bounce Indirect GI", Range(0, 0.4)) = 0.14
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
            "RenderType" = "TransparentCutout"
            "IgnoreProjector" = "True"
        }
        Cull Off
        ZWrite On
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float4 _MainTex_ST;
            float4 _TranslucencyColor;
            float4 _NeedleRimColor;
            float4 _HitShakeDir;
            half _Cutoff;
            half _Desaturate;
            half _Smoothness;
            half _NormalUpBias;
            half _NeedleRimStrength;
            float _WindStrength;
            float _WindSpeed;
            float _FlutterAmp;
            half _HeightWindMask;
            float _WindHeightScale;
            half _PlayerBendStrength;
            half _TranslucencyStrength;
            half _SnowFrost;
            float _HitShakeAmp;
            float _HitShakeTime;
            half _LeafSpecStrength;
            half _LeafSpecPower;
            half _BotanicalHueVar;
            half _RootContactAO;
            half _BounceGIStrength;
        CBUFFER_END

        float _NH_WindStrength;
        float _NH_GustStrength;
        float4 _NH_WindDir;
        float4 _NH_PlayerPos;       // xyz = player world position, w = grass-parting radius (<=0 disables)
        float _NH_WindTimeOverride; // >0 overrides _Time.y for deterministic multi-frame wind verification

        float3 ApplyFoliageWindOS(float3 posOS, float4 vColor)
        {
            float globalMult = (_NH_WindStrength > 0.001) ? _NH_WindStrength : 0.85;
            float gust = saturate(_NH_GustStrength);
            float3 wDir = (dot(_NH_WindDir.xyz, _NH_WindDir.xyz) > 0.001) ? normalize(_NH_WindDir.xyz) : float3(0.82, -0.05, 0.56);
            float wStr = _WindStrength * globalMult;
            float3 wPos = TransformObjectToWorld(posOS);
            float baseTime = (_NH_WindTimeOverride > 0.0001) ? _NH_WindTimeOverride : _Time.y;
            float t = baseTime * _WindSpeed;

            // Optional quadratic height-based root pinning for 3D grass/fern meshes without custom vertex-color masks (100% opt-in; T1/T2 default 0!)
            float hNorm = saturate(posOS.y / max(0.08, _WindHeightScale));
            float hBend = hNorm * hNorm;
            float wPrimary = lerp(vColor.r, hBend, _HeightWindMask);
            float wBranch  = lerp(vColor.g, hBend * 0.95, _HeightWindMask);
            float wTip     = lerp(vColor.b, saturate(hNorm * 1.15), _HeightWindMask);

            // Travelling world-space alpine wind gust wave sweeping across cliffs & meadow grass
            float gustWave = 0.55 + 0.45 * sin(dot(wPos.xz, wDir.xz) * 0.22 - t * 1.35);
            float microWave = sin(dot(wPos.xz, wDir.xz) * 0.85 - t * 2.85 + wPos.x * 0.41);
            float phase = wPos.x * 0.27 + wPos.z * 0.31 + wPos.y * 0.14;
            float trunkSway = (sin(t * 0.92 + phase * 0.38) * 0.14 + gust * gustWave * 0.26 + microWave * 0.07 * _HeightWindMask) * wPrimary * wStr;
            float branchSway = sin(t * 2.05 + phase * 0.95) * (0.08 + gust * 0.10) * wBranch * wStr;
            float flutter = sin(t * 5.6 + wPos.x * 4.2 + wPos.z * 3.7) * _FlutterAmp * (1.0 + gust * 1.25) * wTip * wStr;

            // Convert world wind push cleanly into object space with TRUE inverse-scale normalization
            // (TransformWorldToObjectDir normalizes! Must use raw GetWorldToObjectMatrix() so 100x cm FBXes never stretch 100x!)
            float3 windDirOSRaw = mul((float3x3)GetWorldToObjectMatrix(), wDir);
            float osPerMeter = max(0.0001, length(windDirOSRaw));
            float3 windDirOS = windDirOSRaw / osPerMeter;
            float3 sideOS = normalize(cross(float3(0, 1, 0), windDirOS) + float3(0, 0, 1e-5));
            float3 windPushOS = (windDirOS * (trunkSway + branchSway * 0.75) + sideOS * (branchSway * 0.65 + flutter)) * osPerMeter;
            posOS += windPushOS;
            // Arc-length preserving downward droop as grass/fronds bend heavily in a strong gust
            posOS.y += (abs(flutter) * 0.24 * (1.0 - _HeightWindMask) - abs(trunkSway) * lerp(0.12, 0.34, _HeightWindMask)) * osPerMeter;

            // Real-time Wukong player grass-parting / trample interaction (opt-in via _PlayerBendStrength > 0!)
            if (_PlayerBendStrength > 0.001 && _NH_PlayerPos.w > 0.05)
            {
                float3 toVert = wPos - _NH_PlayerPos.xyz;
                float horizDist = length(toVert.xz);
                float vertMask = saturate(1.0 - abs(toVert.y - 0.55) / 1.55);
                float pushFalloff = saturate(1.0 - horizDist / max(0.2, _NH_PlayerPos.w));
                float stemFlex = saturate(max(wPrimary, max(wBranch, wTip * 0.85)));
                float bendFactor = pow(pushFalloff, 1.25) * vertMask * stemFlex * _PlayerBendStrength;
                if (bendFactor > 0.001)
                {
                    float3 pushDirWS = (horizDist > 0.001) ? float3(toVert.x / horizDist, 0.0, toVert.z / horizDist) : float3(1, 0, 0);
                    float3 pushDirOS = mul((float3x3)GetWorldToObjectMatrix(), pushDirWS);
                    posOS += pushDirOS * (bendFactor * 0.92);
                    posOS.y -= bendFactor * 0.48 * osPerMeter;
                }
            }

            // V25 Critically-damped heavy ancient-timber hit response: tight, fast-settling high-frequency needle micro-shudder ONLY
            // (ZERO rubber-spring back-and-forth bouncing! Decays cleanly in <= 0.36s!)
            if (_HitShakeAmp > 0.001 && _HitShakeTime >= 0.0 && _HitShakeTime < 0.48)
            {
                float impulse = (_HitShakeTime / 0.055) * exp(1.0 - _HitShakeTime / 0.055); // Single critically-damped jolt (0 bounces!)
                float needleDecay = exp(-_HitShakeTime * 11.5);
                float microShudder = sin(_HitShakeTime * 54.0 + phase * 3.1) * needleDecay * 0.45;
                float3 hitDirOS = normalize(TransformWorldToObjectDir(_HitShakeDir.xyz) + float3(1e-5, 0, 0));
                // Trunk/branches barely move (heavy ancient wood); outer needle tips give a crisp high-frequency tremor!
                float tipWeight = saturate(wTip * 0.85 + wBranch * 0.20);
                posOS += hitDirOS * (_HitShakeAmp * (impulse * 0.085 + microShudder * 0.055) * tipWeight);
                posOS.y -= _HitShakeAmp * needleDecay * abs(cos(_HitShakeTime * 48.0 + phase)) * wTip * 0.045;
            }
            return posOS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float2 fogAndRoot : TEXCOORD4;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    float4 shadowCoord : TEXCOORD6;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posOS = ApplyFoliageWindOS(IN.positionOS.xyz, IN.color);
                float3 nrmOS = normalize(lerp(IN.normalOS, float3(0, 1, 0), _NormalUpBias * 0.45));
                VertexPositionInputs posIn = GetVertexPositionInputs(posOS);
                VertexNormalInputs nrmIn = GetVertexNormalInputs(nrmOS, IN.tangentOS);

                OUT.positionCS = posIn.positionCS;
                OUT.positionWS = posIn.positionWS;
                OUT.normalWS = nrmIn.normalWS;
                real sign = IN.tangentOS.w * GetOddNegativeScale();
                OUT.tangentWS = float4(nrmIn.tangentWS.xyz, sign);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                float hRoot = saturate(IN.positionOS.y / max(0.08, _WindHeightScale));
                OUT.fogAndRoot = float2(ComputeFogFactor(posIn.positionCS.z), hRoot);

                OUTPUT_LIGHTMAP_UV(IN.staticLightmapUV, unity_LightmapST, OUT.staticLightmapUV);
                OUTPUT_SH(OUT.normalWS, OUT.vertexSH);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    OUT.shadowCoord = GetShadowCoord(posIn);
                #endif
                return OUT;
            }

            half4 Frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                // Hardware trilinear sampling (eliminates -0.75 mip-bias L1 cache thrashing & distant shimmer at native 1.0!)
                half4 texSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                clip(texSample.a - _Cutoff);

                // Keep authentic living Huangshan pine olive-green vitality (ZERO dead charcoal wire, ZERO neon green!)
                float3 rawRgb = texSample.rgb * _Color.rgb;
                float lum = dot(rawRgb, float3(0.299, 0.587, 0.114));
                float3 desatRgb = lerp(rawRgb, float3(lum, lum, lum), _Desaturate);

                // Natural sunlit needle-tip lift & balanced living alpine conifer interior depth (exact concept art V=0.25..0.36, H=54..60deg, S=0.18..0.24!)
                float needleLum = dot(texSample.rgb, float3(0.299, 0.587, 0.114));
                float clusterContrast = lerp(0.76, 1.18, smoothstep(0.12, 0.58, needleLum));
                float3 finalAlb = desatRgb * clusterContrast;

                float frostMask = 0.0;
                if (_SnowFrost > 0.001)
                {
                    float upSnow = saturate(IN.normalWS.y * 0.92 + 0.14);
                    float drift = 0.65 + 0.35 * sin(IN.positionWS.x * 1.6 + IN.positionWS.z * 1.3);
                    float fineBreak = 0.68 + 0.32 * sin(IN.positionWS.x * 6.4 - IN.positionWS.z * 5.2 + IN.uv.x * 12.0);
                    frostMask = smoothstep(0.38, 0.82, upSnow * drift * fineBreak * lerp(0.45, 1.18, IN.uv.y)) * _SnowFrost * 0.78;
                    float3 snowCol = lerp(float3(0.56, 0.68, 0.86), float3(0.92, 0.96, 1.00), saturate(IN.normalWS.y * 0.65 + 0.35));
                    finalAlb = lerp(finalAlb, snowCol, frostMask);
                }

                float3 nRaw = IN.normalWS;
                float nLenSq = dot(nRaw, nRaw);
                float3 nWS = (nLenSq > 1e-5) ? (nRaw * rsqrt(nLenSq)) : float3(0, 1, 0);
                nWS = IS_FRONT_VFACE(facing, nWS, -nWS);
                float3 tRaw = IN.tangentWS.xyz;
                float tLenSq = dot(tRaw, tRaw);
                if (tLenSq > 1e-4)
                {
                    float3 tWS = tRaw * rsqrt(tLenSq);
                    float3 bWS = normalize(cross(nWS, tWS) * IN.tangentWS.w);
                    // Real 3D needle-ridge tangent normal relief (standard hardware mipmap for fast L1 cache hit!)
                    float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), 1.38);
                    nWS = normalize(tWS * nTS.x + bWS * nTS.y + nWS * max(0.20, nTS.z));
                }

                // Balanced weathered Huangshan pine volume + V37 Botanical Multi-Tone Hue & Age Variation
                float topCrownMask = saturate(nWS.y * 0.60 + 0.40);
                float canopySculpt = lerp(0.66, 1.18, smoothstep(0.05, 0.92, topCrownMask));
                nWS = normalize(lerp(nWS, float3(0, 1, 0), _NormalUpBias * 0.25));
                float wMacro = 0.5 + 0.5 * sin(IN.positionWS.x * 0.72 + IN.positionWS.z * 0.63) * cos(IN.positionWS.y * 0.85 + 0.4);
                float wFine  = 0.5 + 0.5 * sin(IN.positionWS.x * 2.35 - IN.positionWS.z * 1.95 + IN.positionWS.y * 1.45);
                float canopyVar = lerp(0.84, 1.12, wMacro * 0.65 + wFine * 0.35);
                float innerAO = lerp(0.68, 1.12, saturate(IN.uv.y * 0.60 + topCrownMask * 0.45));

                // Subtle living botanical variation: warm young sunlit shoots vs cool deep interior vs dry amber flecks
                if (_BotanicalHueVar > 0.001 && frostMask < 0.75)
                {
                    float3 youngShootTint = float3(1.14, 1.07, 0.82);
                    float3 deepShadeTint  = float3(0.84, 0.94, 0.98);
                    float3 dryFleckTint   = float3(1.18, 0.98, 0.76);
                    float3 botTint = lerp(deepShadeTint, youngShootTint, smoothstep(0.22, 0.82, wMacro * 0.6 + topCrownMask * 0.4));
                    botTint = lerp(botTint, dryFleckTint, smoothstep(0.76, 0.96, wFine) * 0.55);
                    finalAlb *= lerp(float3(1, 1, 1), botTint, _BotanicalHueVar * (1.0 - frostMask * 0.75));
                }
                finalAlb *= canopySculpt * innerAO * canopyVar;

                float3 viewWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float4 shadowCoord = float4(0, 0, 0, 0);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    shadowCoord = IN.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                #endif

                // REAL SHADOW-ATTENUATED TRANSLUCENCY + V38 ENERGY-CONSERVING WAXY SPECULAR & SUN CHROMA!
                Light mainLight = GetMainLight(shadowCoord);
                float lightVis = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float3 sunChroma = mainLight.color / max(1.0, max(mainLight.color.r, max(mainLight.color.g, mainLight.color.b)));
                float backDot = pow(saturate(dot(viewWS, -mainLight.direction)), 2.2);
                float ndotv = saturate(abs(dot(nWS, viewWS)));
                float rim = pow(1.0 - ndotv, 2.1);
                float fres = 0.04 + 0.96 * pow(1.0 - ndotv, 4.0);
                // V38.2 Vivid Warm Sunlit Foliage Subsurface Translucency (backlit pine silhouettes glow emerald-gold!)
                float3 translucency = _TranslucencyColor.rgb * _TranslucencyStrength * (0.16 + 0.52 * rim + 1.45 * backDot) * sunChroma * lightVis;
                float3 cuticleSheen = _NeedleRimColor.rgb * (_NeedleRimStrength * rim * topCrownMask * lightVis);

                // Physical waxy leaf/needle specular highlight (IOR ~1.45 sunlight micro-glint + subtle sky-dew grazing reflection)
                float3 halfVec = normalize(viewWS + mainLight.direction);
                float ndoth = saturate(dot(nWS, halfVec));
                float specLobe = pow(ndoth, max(8.0, _LeafSpecPower));
                float3 waxySpec = sunChroma * (specLobe * _LeafSpecStrength * (0.35 + 0.65 * fres) * lightVis * lerp(0.55, 1.25, topCrownMask) * (1.0 - frostMask * 0.55));
                if (frostMask > 0.25)
                {
                    float glint = pow(ndoth, 64.0) * smoothstep(0.72, 0.96, wFine) * frostMask * lightVis;
                    waxySpec += sunChroma * (glint * 0.85);
                }

                float ndotl = saturate(dot(nWS, mainLight.direction));
                float wrapDiffuse = saturate((dot(nWS, mainLight.direction) + 0.35) / 1.35);
                float3 bakedGI = SAMPLE_GI(IN.staticLightmapUV, IN.vertexSH, nWS);
                float occ = lerp(0.76, 1.0, topCrownMask);
                // Grass/Fern ground-root contact darkening (anchors blades physically into earth & stone cracks!)
                if (_HeightWindMask > 0.1 && _RootContactAO > 0.001)
                {
                    occ *= lerp(1.0 - _RootContactAO, 1.0, smoothstep(0.02, 0.44, IN.fogAndRoot.y));
                }
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 ssUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(ssUV);
                    occ *= aoFactor.indirectAmbientOcclusion;
                    lightVis *= aoFactor.directAmbientOcclusion;
                #endif

                float3 skyDewSpec = bakedGI * (fres * _LeafSpecStrength * 0.24 * topCrownMask * occ);
                float3 groundBounce = sunChroma * (_BounceGIStrength * saturate(-nWS.y * 0.55 + 0.45) * occ);

                float3 directLit = finalAlb * mainLight.color * (lerp(ndotl, wrapDiffuse, 0.35) * lightVis);
                float3 indirectLit = finalAlb * (bakedGI + groundBounce) * occ;
                float3 finalCol = directLit + indirectLit + translucency + waxySpec + skyDewSpec + cuticleSheen * 0.18;
                float fogFactor = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogAndRoot.x);
                finalCol = MixFog(finalCol, fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posOS = ApplyFoliageWindOS(IN.positionOS.xyz, IN.color);
                float3 positionWS = TransformObjectToWorld(posOS);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                return OUT;
            }
            half4 ShadowFrag(Varyings IN) : SV_TARGET
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).a;
                clip(a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posOS = ApplyFoliageWindOS(IN.positionOS.xyz, IN.color);
                OUT.positionCS = TransformObjectToHClip(posOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                return OUT;
            }
            half4 DepthFrag(Varyings IN) : SV_TARGET
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).a;
                clip(a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Varyings DNVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posOS = ApplyFoliageWindOS(IN.positionOS.xyz, IN.color);
                float3 nrmOS = normalize(lerp(IN.normalOS, float3(0, 1, 0), _NormalUpBias * 0.45));
                OUT.positionWS = TransformObjectToWorld(posOS);
                OUT.positionCS = TransformWorldToHClip(OUT.positionWS);
                OUT.normalWS = TransformObjectToWorldNormal(nrmOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                return OUT;
            }
            half4 DNFrag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_TARGET
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv).a;
                clip(a - _Cutoff);

                float3 nWS = normalize(IN.normalWS);
                nWS = IS_FRONT_VFACE(facing, nWS, -nWS);
                nWS = normalize(lerp(nWS, float3(0, 1, 0), 0.55));
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(nWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                    return half4(packedNormalWS, 0.0);
                #else
                    return half4(nWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
