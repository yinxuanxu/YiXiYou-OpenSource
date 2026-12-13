Shader "Zaomeng/NineHeaven/CharClothWind_URP"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 0.90
        _OcclusionMap ("Occlusion", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0, 1)) = 0.85
        _MetallicGlossMap ("Metallic(R) AO(G) SSS(B) Smoothness(A)", 2D) = "black" {}
        _UseMetallicMap ("Use MetallicGloss Map", Float) = 0.0
        _Metallic ("Metallic", Range(0, 1)) = 0.10
        _Smoothness ("Smoothness", Range(0, 1)) = 0.30
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.0

        [Header(Alpine Wind Cloth and Hair Motion)]
        _ClothWindAmp ("Cloth Wind Amplitude (m)", Range(0, 0.15)) = 0.042
        _HairFlutterAmp ("Hair/Feather Flutter (m)", Range(0, 0.10)) = 0.026
        _WindFreq ("Wind Ripple Frequency", Range(0.5, 8.0)) = 2.6
        _ClothSheen ("Silk/Feather Rim Sheen", Range(0, 0.6)) = 0.14

        [Header(Per Character Runtime Inertia)]
        _CharMoveVel ("Character Velocity WS", Vector) = (0, 0, 0, 0)
        _WindTimeOverride ("Unscaled Time Fallback", Float) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }
        Cull Off
        ZWrite On
        LOD 200

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _EmissionColor;
            float4 _CharMoveVel;
            float _BumpScale;
            float _OcclusionStrength;
            float _UseMetallicMap;
            float _Metallic;
            float _Smoothness;
            float _Cutoff;
            float _ClothWindAmp;
            float _HairFlutterAmp;
            float _WindFreq;
            float _ClothSheen;
            float _WindTimeOverride;
        CBUFFER_END

        // Driven globally by NineHeavenWindField.cs (_NH_WindDir, _NH_WindStrength, _NH_GustStrength)
        float _NH_WindStrength;
        float _NH_GustStrength;
        float4 _NH_WindDir;

        float3 ApplyCharClothWindWS(float3 posWS, float4 vColor)
        {
            float clothW = vColor.r;
            float hairW = vColor.g;
            if (clothW + hairW < 0.002)
                return posWS;

            float phaseSeed = vColor.b * 6.283185;
            float t = (_WindTimeOverride > 0.0001) ? _WindTimeOverride : _Time.y;
            float gStr = (_NH_WindStrength > 0.001) ? _NH_WindStrength : 0.95;
            float gust = saturate(_NH_GustStrength);
            float3 wDir = (dot(_NH_WindDir.xyz, _NH_WindDir.xyz) > 0.001)
                ? normalize(_NH_WindDir.xyz)
                : normalize(float3(0.82, -0.06, 0.56));
            float3 sideDir = normalize(cross(float3(0, 1, 0), wDir) + float3(0, 0, 1e-4));

            // Travelling alpine cloth ripple (medium freq) + crisp hair/feather flutter (higher freq)
            float spatial = posWS.x * 2.1 + posWS.z * 2.3 + posWS.y * 3.2 + phaseSeed;
            float primaryWave = sin(t * _WindFreq * 1.15 - spatial);
            float secondaryWave = sin(t * _WindFreq * 2.35 - spatial * 1.65 + 1.3);
            float gustPush = (0.35 + 0.65 * gust) * gStr;

            // Cloth / Robe / Sleeve / Tasset sway
            float3 clothDisp = wDir * ((0.38 + 0.62 * primaryWave) * gustPush * _ClothWindAmp * clothW)
                             + sideDir * (secondaryWave * (0.45 + 0.55 * gust) * _ClothWindAmp * 0.72 * clothW);
            clothDisp.y += abs(secondaryWave) * _ClothWindAmp * 0.22 * clothW;

            // Hair / Plume / Wingtip Feather / Tail Tuft flutter
            float flutterA = sin(t * (_WindFreq * 3.1) - spatial * 2.4);
            float flutterB = cos(t * (_WindFreq * 4.4) + spatial * 1.9);
            float3 hairDisp = wDir * ((0.45 + 0.55 * flutterA) * gustPush * _HairFlutterAmp * hairW)
                            + sideDir * (flutterB * _HairFlutterAmp * 0.85 * hairW)
                            + float3(0, flutterA * _HairFlutterAmp * 0.35 * hairW, 0);

            // Real aerodynamic trailing drag opposite to character movement velocity
            float3 vel = _CharMoveVel.xyz;
            float speed = length(vel);
            float3 dragDisp = float3(0, 0, 0);
            if (speed > 0.05)
            {
                float3 dragDir = -vel / speed;
                float dragK = saturate(speed / 6.0);
                dragDisp = dragDir * (dragK * (_ClothWindAmp * 1.45 * clothW + _HairFlutterAmp * 1.35 * hairW));
                dragDisp.y += dragK * 0.015 * (clothW + hairW);
            }

            return posWS + clothDisp + hairDisp + dragDisp;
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

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_OcclusionMap);     SAMPLER(sampler_OcclusionMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);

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
                float4 vColor : TEXCOORD4;
                float fogCoord : TEXCOORD5;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 6);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    float4 shadowCoord : TEXCOORD7;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyCharClothWindWS(posWS, IN.color);
                VertexNormalInputs nrmIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = nrmIn.normalWS;
                real sign = IN.tangentOS.w * GetOddNegativeScale();
                OUT.tangentWS = float4(nrmIn.tangentWS.xyz, sign);
                OUT.vColor = IN.color;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);

                OUTPUT_LIGHTMAP_UV(IN.staticLightmapUV, unity_LightmapST, OUT.staticLightmapUV);
                OUTPUT_SH(OUT.normalWS, OUT.vertexSH);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    VertexPositionInputs tmpPos = (VertexPositionInputs)0;
                    tmpPos.positionWS = posWS;
                    tmpPos.positionCS = OUT.positionCS;
                    OUT.shadowCoord = GetShadowCoord(tmpPos);
                #endif
                return OUT;
            }

            half4 Frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                if (_Cutoff > 0.001)
                    clip(baseSample.a - _Cutoff);

                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half occSample = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, IN.uv).g;
                half occlusion = lerp(1.0h, occSample, (half)_OcclusionStrength);

                float3 nRaw = IN.normalWS;
                float nLenSq = dot(nRaw, nRaw);
                float3 nWS = (nLenSq > 1e-5) ? (nRaw * rsqrt(nLenSq)) : float3(0, 1, 0);
                nWS = IS_FRONT_VFACE(facing, nWS, -nWS);

                float3 tRaw = IN.tangentWS.xyz;
                float tLenSq = dot(tRaw, tRaw);
                float microRelief = 0.0;
                if (tLenSq > 1e-4)
                {
                    float3 tWS = tRaw * rsqrt(tLenSq);
                    float3 bWS = normalize(cross(nWS, tWS) * IN.tangentWS.w);
                    float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                    microRelief = saturate(length(nTS.xy) * 1.4);
                    nWS = normalize(tWS * nTS.x + bWS * nTS.y + nWS * max(0.20, nTS.z));
                }

                float3 viewWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float4 shadowCoord = float4(0, 0, 0, 0);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    shadowCoord = IN.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                #endif

                // AAA True 2K Per-Pixel PBR Material Separation:
                // When _UseMetallicMap > 0.5, sample baked 2K Metallic(R), AO(G), Skin/Jade SSS(B), True 1-Roughness Smoothness(A)!
                float softMask = saturate(IN.vColor.r + IN.vColor.g);
                half dynMetallic;
                half dynSmoothness;
                float skinMask;

                if (_UseMetallicMap > 0.5)
                {
                    half4 mg = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                    dynMetallic = (half)saturate(mg.r * (1.0 - softMask * 0.70));
                    dynSmoothness = (half)saturate(mg.a - microRelief * 0.06 - softMask * 0.08);
                    skinMask = mg.b * (1.0 - softMask) * step(_Cutoff, 0.01);
                }
                else
                {
                    float luma = dot(albedo, half3(0.299h, 0.587h, 0.114h));
                    float maxC = max(albedo.r, max(albedo.g, albedo.b));
                    float minC = min(albedo.r, min(albedo.g, albedo.b));
                    float sat = (maxC - minC) / max(maxC, 0.001);
                    skinMask = saturate((albedo.r - albedo.b - 0.07) * 7.0)
                             * saturate((albedo.r - albedo.g + 0.02) * 8.0)
                             * saturate((luma - 0.22) * 3.5)
                             * (1.0 - saturate((sat - 0.52) * 4.0))
                             * (1.0 - softMask)
                             * step(_Cutoff, 0.01);
                    float metalCrest = saturate((occlusion - 0.45) * 1.9) * (1.0 - softMask * 0.85) * (1.0 - skinMask);
                    dynMetallic = (half)saturate(_Metallic * lerp(0.35, 1.35, metalCrest) * (1.0 - skinMask));
                    dynSmoothness = (half)saturate(
                        _Smoothness * lerp(0.55, 1.38, metalCrest)
                        - microRelief * 0.10
                        - softMask * 0.14
                        + skinMask * 0.06
                    );
                }

                // 2) Tang-Song silk grazing sheen + warm dual-lobe skin subsurface wrap + subtle silhouette rim + thin-cloth backlit transmission
                float ndotv = saturate(abs(dot(nWS, viewWS)));
                float rim = pow(1.0 - ndotv, 3.0);
                Light mainLight = GetMainLight(shadowCoord);
                float lightVis = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float ndotl = dot(nWS, mainLight.direction);

                half3 sheen = albedo * (half)(_ClothSheen * rim * softMask * lightVis * 0.85);
                // Subtle warm peach subsurface scatter right across the shadow terminator on faces/skin (removes dead wax look!)
                float terminator = exp(-pow((ndotl + 0.08) * 2.8, 2.0));
                half3 skinSSS = half3(0.42h, 0.17h, 0.11h) * albedo * (half)(skinMask * terminator * (0.28 + 0.55 * lightVis));
                // Clean figure-ground Tang-Song rim separation (only upper/exposed silhouettes, never flat glow)
                float skyMask = saturate(nWS.y * 0.5 + 0.5);
                half3 figureRim = lerp(albedo, half3(0.88h, 0.86h, 0.80h), 0.35h) * (half)(rim * 0.11 * occlusion * skyMask * (1.0 - _Cutoff));

                half3 silkBounce = half3(0, 0, 0);
                if (_Cutoff > 0.05)
                {
                    // Thin double-sided silk / horsehair plume / crane feather: backlit subsurface transmission + soft ambient wrap
                    float backLit = saturate(dot(-nWS, mainLight.direction)) * 0.65 + 0.35;
                    silkBounce = albedo * (half3)(mainLight.color * (0.28 + 0.32 * backLit * lightVis) + 0.16);
                }

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.positionCS = IN.positionCS;
                inputData.normalWS = nWS;
                inputData.viewDirectionWS = viewWS;
                inputData.shadowCoord = shadowCoord;
                inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogCoord);
                inputData.bakedGI = SAMPLE_GI(IN.staticLightmapUV, IN.vertexSH, nWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = dynMetallic;
                surfaceData.smoothness = dynSmoothness;
                surfaceData.emission = _EmissionColor.rgb + sheen + skinSSS + figureRim + silkBounce;
                surfaceData.occlusion = occlusion;
                surfaceData.alpha = 1.0h;

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = MixFog(col.rgb, inputData.fogCoord);
                return col;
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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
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
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyCharClothWindWS(posWS, IN.color);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = posCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }
            half4 ShadowFrag(Varyings IN) : SV_TARGET
            {
                if (_Cutoff > 0.001)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);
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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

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
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyCharClothWindWS(posWS, IN.color);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return OUT;
            }
            half4 DepthFrag(Varyings IN) : SV_TARGET
            {
                if (_Cutoff > 0.001)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
