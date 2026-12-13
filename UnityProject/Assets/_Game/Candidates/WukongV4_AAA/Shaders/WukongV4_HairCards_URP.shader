Shader "Zaomeng/WukongV4/HairCards_URP"
{
    Properties
    {
        _BaseColor ("Hair Groom Tint", Color) = (0.94, 0.88, 0.78, 1)
        _BaseMap ("4-Col Dark-Dilated Fur Card Albedo (RGB)", 2D) = "white" {}
        _BumpMap ("Cylindrical Strand Normal Map", 2D) = "bump" {}
        _BumpScale ("Strand Normal Strength", Range(0, 1.8)) = 0.48
        _AlphaMap ("4-Col Tapered Strand Alpha (R)", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0.10, 0.85)) = 0.30
        _MipBias ("Alpha Mip Bias", Range(-1.0, 1.0)) = 0.05

        [Header(Layered Root AO and Depth Self Shadowing)]
        _RootShadow ("Root Cavity AO Darkening", Range(0.1, 1.0)) = 0.28
        _LayerDepthShadow ("Inner Volume Layer Darkening", Range(0.2, 1.0)) = 0.44
        _TipGoldBoost ("Antique Gold Tip Warmth", Range(0.0, 0.5)) = 0.16

        [Header(Dual Lobe Kajiya Kay Anisotropic Sheen)]
        _SpecColor1 ("Primary Silk Highlight", Color) = (0.98, 0.86, 0.62, 1)
        _SpecPower1 ("Primary Tightness", Range(16, 256)) = 72.0
        _SpecStrength1 ("Primary Strength", Range(0, 1.0)) = 0.18
        _SpecColor2 ("Secondary Antique Bronze Sheen", Color) = (0.82, 0.58, 0.26, 1)
        _SpecPower2 ("Secondary Broadness", Range(4, 96)) = 18.0
        _SpecStrength2 ("Secondary Strength", Range(0, 1.0)) = 0.24
        _EdgeDarken ("Anti-Halo Edge Darkening", Range(0, 0.8)) = 0.28
        _IndirectScale ("Indirect SH Intensity", Range(0.2, 1.4)) = 0.72
        _AmbientLift ("SH Ambient Floor", Range(0, 0.3)) = 0.065

        [Header(Real Time Wind and Inertial Hair Sway)]
        _WindAmplitude ("Wind Flutter Amplitude (m)", Range(0, 0.03)) = 0.0085
        _WindFrequency ("Wind Flutter Frequency", Range(0.5, 12.0)) = 4.6
        _InertiaScale ("Motion Lag Scale", Range(0, 1.5)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "AlphaTest"
        }
        LOD 300
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _SpecColor1;
            float4 _SpecColor2;
            half _BumpScale;
            half _Cutoff;
            half _MipBias;
            half _RootShadow;
            half _LayerDepthShadow;
            half _TipGoldBoost;
            half _SpecPower1;
            half _SpecStrength1;
            half _SpecPower2;
            half _SpecStrength2;
            half _EdgeDarken;
            half _IndirectScale;
            half _AmbientLift;
            half _WindAmplitude;
            half _WindFrequency;
            half _InertiaScale;
        CBUFFER_END

        // Global dynamic vectors driven every frame by WukongV4TailAndClothRuntime!
        float4 _WukongHairWind;
        float4 _WukongHairLag;
        float _WukongCamFadeEnable;
        float4 _WukongCamFadeParams;
        float4 _WukongHeroFadeAnchor;

        void ApplyWukongCameraDitherFade(float3 posWS, float4 posCS)
        {
            if (_WukongCamFadeEnable < 0.5) return;
            float fadeEnd = max(0.05, _WukongCamFadeParams.x);
            float fadeStart = max(fadeEnd + 0.05, _WukongCamFadeParams.y);
            float3 fadeRef = (_WukongHeroFadeAnchor.w > 0.5) ? _WukongHeroFadeAnchor.xyz : posWS;
            float camDist = length(_WorldSpaceCameraPos - fadeRef);
            if (camDist >= fadeStart) return;
            float fade = smoothstep(fadeEnd, fadeStart, camDist);
            uint2 p = uint2(posCS.xy) & 3u;
            uint b0 = (((p.x ^ p.y) & 1u) << 3u) | ((p.y & 1u) << 2u);
            uint b1 = ((((p.x >> 1u) ^ (p.y >> 1u)) & 1u) << 1u) | ((p.y >> 1u) & 1u);
            float thresh = ((float)(b0 | b1) + 0.5) * 0.0625;
            clip(fade - thresh);
        }

        TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);
        TEXTURE2D(_AlphaMap); SAMPLER(sampler_AlphaMap);

        float3 ApplyHairWindAndLag(float3 posWS, half4 vcol)
        {
            half flex = vcol.a * vcol.r;
            if (flex < 0.001h) return posWS;
            float ph = _Time.y * _WindFrequency + vcol.g * 19.3 + posWS.x * 11.0 + posWS.z * 9.0;
            float wave1 = sin(ph);
            float wave2 = cos(ph * 1.73 + posWS.y * 13.0) * 0.45;
            float3 windDir = length(_WukongHairWind.xyz) > 0.001 ? _WukongHairWind.xyz : float3(0.45, 0.12, -0.65);
            float gust = max(0.35, _WukongHairWind.w > 0.001 ? _WukongHairWind.w : 1.0);
            float3 flutter = (windDir * (0.45 + 0.55 * wave1) + float3(wave2 * 0.35, wave1 * 0.25, wave2 * 0.35)) * (_WindAmplitude * gust);
            float3 inertia = _WukongHairLag.xyz * _InertiaScale;
            return posWS + (flutter + inertia) * (float)flex;
        }

        struct HairAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 tangentOS  : TANGENT;
            float2 uv         : TEXCOORD0;
            half4  color      : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct HairVaryings
        {
            float4 positionCS : SV_POSITION;
            float2 uv         : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            half3 normalWS    : TEXCOORD2;
            half4 tangentWS   : TEXCOORD3;
            half4 vcol        : TEXCOORD4;
            half fogFactor    : TEXCOORD5;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        HairVaryings HairVert(HairAttributes IN)
        {
            HairVaryings OUT;
            UNITY_SETUP_INSTANCE_ID(IN);
            UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
            float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
            posWS = ApplyHairWindAndLag(posWS, IN.color);
            VertexNormalInputs nrmIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
            OUT.positionWS = posWS;
            OUT.positionCS = TransformWorldToHClip(posWS);
            OUT.normalWS = half3(nrmIn.normalWS);
            OUT.tangentWS = half4(nrmIn.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
            OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
            OUT.vcol = IN.color;
            OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
            return OUT;
        }

        half StrandSpecular(half3 T, half3 V, half3 L, half exponent)
        {
            half3 H = normalize(L + V);
            half dotTH = dot(T, H);
            half sinTH = sqrt(max(0.001h, 1.0h - dotTH * dotTH));
            half dirAtten = smoothstep(-1.0h, 0.0h, dotTH);
            return dirAtten * pow(sinTH, exponent);
        }

        half3 EvalHairLight(Light light, half3 albedo, half3 softN, half3 V, half3 T1, half3 T2, half rootTip, half layerDepth, half edgeFactor, half tipSpecMask)
        {
            half3 L = normalize(light.direction);
            half atten = light.distanceAttenuation * lerp(0.12h, 1.0h, light.shadowAttenuation);
            half diff = saturate((dot(softN, L) + 0.36h) / 1.36h) * 0.78h;

            half spec1 = StrandSpecular(T1, V, L, _SpecPower1) * _SpecStrength1 * tipSpecMask;
            half spec2 = StrandSpecular(T2, V, L, _SpecPower2) * _SpecStrength2 * tipSpecMask;
            half litMask = saturate(dot(softN, L) * 0.5h + 0.52h);
            // 始终以发色 albedo 调制边缘背光与各向异性高光，并乘以 edgeFactor，彻底消除暗场景发卡边缘的灰白/银色锯齿镶边！
            half3 anisoSpec = (_SpecColor1.rgb * spec1 * (albedo + 0.22h) + _SpecColor2.rgb * spec2 * (albedo + 0.25h)) * litMask * atten;

            half ndv = saturate(dot(softN, V));
            half backlit = pow(saturate(dot(V, -L)), 3.2h) * rootTip * layerDepth * edgeFactor * 0.16h * atten;
            half hairRim = pow(1.0h - ndv, 3.6h) * rootTip * layerDepth * edgeFactor * (0.15h + 0.85h * atten) * 0.08h;
            half3 warmTint = max(albedo * 1.45h, half3(0.08h, 0.055h, 0.032h));

            return (albedo * (diff * atten) + anisoSpec + warmTint * _SpecColor2.rgb * (backlit + hairRim)) * light.color;
        }

        half3 ShadeHairStrands(HairVaryings IN, half frontSign, half rawAlpha)
        {
            half rootTip = IN.vcol.r;
            half cardId = IN.vcol.g;
            half layerDepth = max(0.24h, IN.vcol.b);

            half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb;
            half rootAO = lerp(_RootShadow, 1.05h, smoothstep(0.0h, 0.56h, rootTip));
            half depthAO = lerp(_LayerDepthShadow, 1.06h, layerDepth);
            half toneVar = lerp(0.88h, 1.12h, cardId);
            half edgeFactor = smoothstep(0.10h, 0.56h, rawAlpha);
            albedo *= lerp(1.0h - _EdgeDarken, 1.0h, edgeFactor) * rootAO * depthAO * toneVar;

            // Rich antique-gold sheen along outer fur tips without straw-blonde washout
            half tipMask = saturate(_TipGoldBoost * 2.8h * pow(rootTip, 1.50h) * layerDepth);
            albedo *= lerp(half3(1.0h, 1.0h, 1.0h), half3(1.42h, 1.16h, 0.76h), tipMask);

            half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
            half3 nWS = normalize(IN.normalWS) * frontSign;
            half3 tWS = normalize(IN.tangentWS.xyz);
            half3 bWS = normalize(cross(nWS, tWS) * IN.tangentWS.w);
            half3 cardN = normalize(TransformTangentToWorld(nTS, half3x3(tWS, bWS, nWS)));
            half3 V = normalize(GetWorldSpaceNormalizeViewDir(IN.positionWS));
            // Blend card normal softly toward view-aligned soft volume normal so stacked cards read as plush fur, NEVER flat faceted paper!
            half3 softN = normalize(lerp(cardN, normalize(nWS + half3(0.0h, 0.35h, 0.0h)), 0.38h));
            half3 strandDir = normalize(bWS);

            half jitter = (cardId - 0.5h) * 0.16h + nTS.x * 0.10h;
            half3 T1 = normalize(strandDir + softN * (0.06h + jitter));
            half3 T2 = normalize(strandDir + softN * (-0.12h + jitter * 1.25h));
            half tipSpecMask = smoothstep(0.16h, 0.72h, rootTip) * (0.35h + 0.65h * layerDepth) * edgeFactor;

            float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
            Light mainLight = GetMainLight(shadowCoord);
            half3 col = EvalHairLight(mainLight, albedo, softN, V, T1, T2, rootTip, layerDepth, edgeFactor, tipSpecMask);

            // 关键夜景修复：接入 URP 实时点光/聚光（地府灯笼、火盆、神通金光），彻底根治暗场头发发黑死成一团而脸部受暖光脱节！
            #ifdef _ADDITIONAL_LIGHTS
            uint addCount = GetAdditionalLightsCount();
            for (uint li = 0u; li < addCount; ++li)
            {
                Light addLight = GetAdditionalLight(li, IN.positionWS);
                col += EvalHairLight(addLight, albedo, softN, V, T1, T2, rootTip, layerDepth, edgeFactor, tipSpecMask);
            }
            #endif

            // 暗场保留暖黑金毛发立体轮廓（绝不发灰也绝不死黑成炭团！）
            half3 sh = max(SampleSH(softN) * _IndirectScale, half3(_AmbientLift * 1.15h, _AmbientLift * 0.96h, _AmbientLift * 0.78h));
            col += albedo * sh;

            // 半透明羽化发尖抑制冷雾漂白，彻底杜绝地府冷雾在胡须/额头外圈糊出灰白亮边！
            half3 fogged = MixFog(col, IN.fogFactor);
            return lerp(col, fogged, saturate(edgeFactor * 0.85h + 0.15h));
        }
        ENDHLSL

        // =========================================================================
        // PASS 1: Solid Inner Fur Core (Depth-Writing + MSAA AlphaToMask, 0 Sorting Bugs!)
        // =========================================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            AlphaToMask On

            HLSLPROGRAM
            #pragma vertex HairVert
            #pragma fragment fragCore
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 fragCore(HairVaryings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                // Distance-adaptive coverage: razor-fine individual strands up close (<1.2m), fuller dense silhouette from afar (2.5m..12m)!
                half camDist = (half)length(_WorldSpaceCameraPos - IN.positionWS);
                half farBoost = smoothstep(1.3h, 7.5h, camDist);
                half rawAlpha = SAMPLE_TEXTURE2D_BIAS(_AlphaMap, sampler_AlphaMap, IN.uv, _MipBias - farBoost * 0.18h).r;
                half coreCut = clamp(_Cutoff + 0.16h - farBoost * 0.09h, 0.14h, 0.75h);
                half aaW = max(fwidth(rawAlpha) * 1.35h, 0.08h);
                half coreAlpha = saturate((rawAlpha - coreCut) / aaW + 0.5h);
                clip(coreAlpha - 0.08h);

                half frontSign = IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                half3 col = ShadeHairStrands(IN, frontSign, rawAlpha);
                return half4(col, coreAlpha);
            }
            ENDHLSL
        }

        // =========================================================================
        // PASS 2: True 256-Level Alpha-Blended Soft Feathered Hair Tips (Cycles-Grade Silky Edge!)
        // Drawn automatically by URP ForwardRenderer via SRPDefaultUnlit right after Pass 1!
        // =========================================================================
        Pass
        {
            Name "HairSoftFringe"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex HairVert
            #pragma fragment fragFringe
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 fragFringe(HairVaryings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                half camDist = (half)length(_WorldSpaceCameraPos - IN.positionWS);
                half farBoost = smoothstep(1.3h, 7.5h, camDist);
                half rawAlpha = SAMPLE_TEXTURE2D_BIAS(_AlphaMap, sampler_AlphaMap, IN.uv, _MipBias + 0.12h - farBoost * 0.16h).r;
                // Render smooth feathered wisps strictly in the translucent edge band (eliminates all jagged MSAA cutout steps!)
                half softAlpha = smoothstep(0.06h, clamp(_Cutoff + 0.24h - farBoost * 0.08h, 0.18h, 0.82h), rawAlpha);
                clip(softAlpha - 0.02h);

                half frontSign = IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                half3 col = ShadeHairStrands(IN, frontSign, rawAlpha);
                return half4(col, softAlpha * lerp(0.92h, 0.98h, farBoost));
            }
            ENDHLSL
        }

        // DepthOnly & DepthNormals strictly write the solid inner core (zero noisy SSAO edge halos, zero fog bleed!)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings DepthVert(Attributes IN)
            {
                Varyings O;
                float3 posWS = ApplyHairWindAndLag(TransformObjectToWorld(IN.positionOS.xyz), IN.color);
                O.positionWS = posWS;
                O.positionCS = TransformWorldToHClip(posWS);
                O.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return O;
            }
            half4 DepthFrag(Varyings IN) : SV_Target
            {
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                half rawAlpha = SAMPLE_TEXTURE2D_BIAS(_AlphaMap, sampler_AlphaMap, IN.uv, _MipBias).r;
                half coreCut = min(0.75h, _Cutoff + 0.16h);
                clip(rawAlpha - coreCut);
                return half4(0, 0, 0, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off
            AlphaToMask On
            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; float3 positionWS : TEXCOORD2; };
            Varyings DNVert(Attributes IN)
            {
                Varyings O;
                float3 posWS = ApplyHairWindAndLag(TransformObjectToWorld(IN.positionOS.xyz), IN.color);
                O.positionWS = posWS;
                O.positionCS = TransformWorldToHClip(posWS);
                O.normalWS = half3(TransformObjectToWorldNormal(IN.normalOS));
                O.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                return O;
            }
            half4 DNFrag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                half rawAlpha = SAMPLE_TEXTURE2D_BIAS(_AlphaMap, sampler_AlphaMap, IN.uv, _MipBias).r;
                half coreCut = min(0.75h, _Cutoff + 0.16h);
                clip(rawAlpha - coreCut);
                half3 nWS = NormalizeNormalPerPixel(IN.normalWS) * IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                return half4(nWS, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
