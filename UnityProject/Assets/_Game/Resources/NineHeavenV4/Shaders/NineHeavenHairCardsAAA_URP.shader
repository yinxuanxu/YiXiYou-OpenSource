Shader "Zaomeng/NineHeaven/HairCardsAAA_URP"
{
    // 九重天 V4 第四夜终极 3A 双 Pass 256 级柔边发卡着色器（对标悟空 V4 HairCards_URP 架构）
    // Pass 1 (UniversalForward): ZWrite On + AlphaToMask 实心发核（零透明排序错乱，完整阴影与双瓣 Kajiya-Kay 丝绸各向异性高光）
    // Pass 2 (SRPDefaultUnlit):  ZWrite Off + SrcAlpha OneMinusSrcAlpha 256 级柔边发梢与毛囊羽化（4x MSAA 零硬锯齿！）
    // Pass 3/4/5: DepthOnly / DepthNormals / ShadowCaster 同步风场与死亡 3D 烧蚀！
    Properties
    {
        _BaseColor ("Hair Tint", Color) = (1, 1, 1, 1)
        _BaseMap ("Hair Strip Albedo (RGB) + Soft Alpha (A)", 2D) = "white" {}
        _BumpMap ("Cylindrical Strand Normal Map", 2D) = "bump" {}
        _BumpScale ("Strand Normal Strength", Range(0, 1.8)) = 0.72
        _MetallicGlossMap ("Metallic(R) AO(G) Smoothness(A)", 2D) = "white" {}
        _Cutoff ("Core Alpha Cutoff", Range(0.10, 0.80)) = 0.28
        _MipBias ("Alpha Mip Bias", Range(-1.0, 1.0)) = 0.0

        [Header(Root Cavity AO and Anti Halo Polish)]
        _RootShadow ("Root Cavity AO", Range(0.2, 1.0)) = 0.46
        _LayerDepthShadow ("Inner Layer Depth AO", Range(0.25, 1.0)) = 0.52
        _EdgeDarken ("Anti-Halo Edge Darkening", Range(0, 0.7)) = 0.26
        _IndirectScale ("Indirect SH Intensity", Range(0.2, 1.5)) = 0.78
        _AmbientLift ("SH Ambient Floor", Range(0, 0.3)) = 0.065

        [Header(Dual Lobe Kajiya Kay Anisotropic Hair Sheen)]
        _SpecColor1 ("Primary Silk Highlight", Color) = (1.0, 0.94, 0.86, 1)
        _SpecPower1 ("Primary Tightness", Range(16, 256)) = 84.0
        _SpecStrength1 ("Primary Strength", Range(0, 1.0)) = 0.24
        _SpecColor2 ("Secondary Warm Sheen", Color) = (0.76, 0.64, 0.52, 1)
        _SpecPower2 ("Secondary Broadness", Range(4, 96)) = 22.0
        _SpecStrength2 ("Secondary Strength", Range(0, 1.0)) = 0.26

        [Header(Root Locked Alpine Wind and Inertia)]
        _HairFlutterAmp ("Hair/Plume Wind Flutter (m)", Range(0, 0.08)) = 0.014
        _WindFreq ("Wind Ripple Frequency", Range(0.5, 6.0)) = 1.85
        _CharMoveVel ("Character Velocity WS", Vector) = (0, 0, 0, 0)
        _WindTimeOverride ("Unscaled Time Fallback", Float) = 0.0

        [Header(Death Dissolve Compatibility)]
        _DeathDissolve ("Death Dissolve Progress", Range(0, 1)) = 0.0
        [HDR] _DeathEdgeColor ("Death Burn Edge Color", Color) = (4.8, 1.45, 0.22, 1)
        _DeathNoiseScale ("Death 3D Noise Scale", Range(2, 24)) = 8.5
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
            float4 _CharMoveVel;
            float4 _DeathEdgeColor;
            half _BumpScale;
            half _Cutoff;
            half _MipBias;
            half _RootShadow;
            half _LayerDepthShadow;
            half _EdgeDarken;
            half _IndirectScale;
            half _AmbientLift;
            half _SpecPower1;
            half _SpecStrength1;
            half _SpecPower2;
            half _SpecStrength2;
            float _HairFlutterAmp;
            float _WindFreq;
            float _WindTimeOverride;
            float _DeathDissolve;
            float _DeathNoiseScale;
        CBUFFER_END

        float4 _NH_WindDir;
        float  _NH_WindStrength;

        TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);

        float Hash31H(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        float ValueNoise3DH(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            float n000 = Hash31H(i + float3(0,0,0));
            float n100 = Hash31H(i + float3(1,0,0));
            float n010 = Hash31H(i + float3(0,1,0));
            float n110 = Hash31H(i + float3(1,1,0));
            float n001 = Hash31H(i + float3(0,0,1));
            float n101 = Hash31H(i + float3(1,0,1));
            float n011 = Hash31H(i + float3(0,1,1));
            float n111 = Hash31H(i + float3(1,1,1));
            float nx00 = lerp(n000, n100, f.x);
            float nx10 = lerp(n010, n110, f.x);
            float nx01 = lerp(n001, n101, f.x);
            float nx11 = lerp(n011, n111, f.x);
            return lerp(lerp(nx00, nx10, f.y), lerp(nx01, nx11, f.y), f.z);
        }

        float3 ApplyHairWindWS(float3 posWS, half4 vcol)
        {
            // vcol.g = 0.000 at hair/beard/plume roots (UV.y <= 0.24), smoothly ramping to tips!
            float hairW = (float)vcol.g;
            if (hairW < 0.001) return posWS;
            float t = (_WindTimeOverride > 0.0001) ? _WindTimeOverride : _Time.y;
            float3 wDir = (dot(_NH_WindDir.xyz, _NH_WindDir.xyz) > 0.001) ? normalize(_NH_WindDir.xyz) : float3(0.65, 0.08, -0.75);
            float wStr = (_NH_WindStrength > 0.0001) ? _NH_WindStrength : 0.42;
            float phase = t * _WindFreq * 2.1 + (float)vcol.b * 6.28318 + posWS.x * 3.1 + posWS.y * 2.4;
            float flutter = sin(phase) * 0.65 + cos(phase * 1.77 + posWS.z * 3.8) * 0.35;
            float3 wOff = (wDir * (0.45 + 0.55 * flutter) + float3(0, flutter * 0.22, 0)) * (_HairFlutterAmp * wStr);
            float3 lag = -_CharMoveVel.xyz * 0.025;
            return posWS + (wOff + lag) * hairW;
        }

        float EvalHairDissolve(float3 restPos, out float edgeBand)
        {
            edgeBand = 0.0;
            if (_DeathDissolve <= 0.001) return 1.0;
            float n = ValueNoise3DH(restPos * _DeathNoiseScale) * 0.72 + ValueNoise3DH(restPos * _DeathNoiseScale * 2.15) * 0.28;
            float hBias = saturate(restPos.y) * 0.32;
            float field = saturate(n * 0.72 + hBias);
            float thresh = _DeathDissolve * 1.15 - 0.08;
            float d = field - thresh;
            edgeBand = smoothstep(0.11, 0.0, abs(d)) * step(0.0, d);
            return d;
        }

        struct HairAttributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 tangentOS  : TANGENT;
            float2 uv         : TEXCOORD0;
            float3 restPos    : TEXCOORD2;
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
            float3 restPos    : TEXCOORD5;
            half fogFactor    : TEXCOORD6;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        HairVaryings HairVert(HairAttributes IN)
        {
            HairVaryings OUT;
            UNITY_SETUP_INSTANCE_ID(IN);
            UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
            float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
            posWS = ApplyHairWindWS(posWS, IN.color);
            VertexNormalInputs nrmIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
            OUT.positionWS = posWS;
            OUT.positionCS = TransformWorldToHClip(posWS);
            OUT.normalWS = half3(nrmIn.normalWS);
            OUT.tangentWS = half4(nrmIn.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
            OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
            OUT.vcol = IN.color;
            OUT.restPos = (dot(IN.restPos, IN.restPos) > 1e-6) ? IN.restPos : IN.positionOS.xyz;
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

        half3 ShadeHairStrands(HairVaryings IN, half frontSign, half3 baseRgb, half rawAlpha, half edgeBurn)
        {
            half rootTip = saturate((half)IN.uv.y);
            half4 mg = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
            half texAO = lerp(0.55h, 1.0h, mg.g);
            half texSmooth = mg.a;

            half3 albedo = baseRgb * _BaseColor.rgb;
            half rootAO = lerp(_RootShadow, 1.04h, smoothstep(0.0h, 0.48h, rootTip));
            half layerVal = (IN.vcol.r > 0.02h) ? IN.vcol.r : 1.0h;
            half depthAO = lerp(_LayerDepthShadow, 1.05h, layerVal);
            half edgeFactor = smoothstep(0.08h, 0.52h, rawAlpha);
            half cardTone = lerp(0.88h, 1.12h, IN.vcol.b);
            albedo *= lerp(1.0h - _EdgeDarken, 1.0h, edgeFactor) * rootAO * depthAO * texAO * cardTone;

            half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
            half3 nWS = normalize(IN.normalWS) * frontSign;
            half3 tWS = normalize(IN.tangentWS.xyz);
            half3 bWS = normalize(cross(nWS, tWS) * IN.tangentWS.w);
            half3 cardN = normalize(TransformTangentToWorld(nTS, half3x3(tWS, bWS, nWS)));
            half3 V = normalize(GetWorldSpaceNormalizeViewDir(IN.positionWS));
            // Blend card normal softly toward volume normal so layered hair/beard/plume reads plush, NEVER faceted paper!
            half3 softN = normalize(lerp(cardN, normalize(nWS + half3(0.0h, 0.28h, 0.0h)), 0.34h));
            half3 strandDir = normalize(bWS);

            float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
            Light mainLight = GetMainLight(shadowCoord);
            half3 L = normalize(mainLight.direction);
            half atten = mainLight.distanceAttenuation * lerp(0.14h, 1.0h, mainLight.shadowAttenuation);
            half diff = saturate((dot(softN, L) + 0.36h) / 1.36h) * 0.78h;

            half jitter = (IN.vcol.b - 0.5h) * 0.14h + nTS.x * 0.10h;
            half3 T1 = normalize(strandDir + softN * (0.05h + jitter));
            half3 T2 = normalize(strandDir + softN * (-0.11h + jitter * 1.2h));
            half specMask = smoothstep(0.12h, 0.65h, rootTip) * (0.45h + 0.55h * texSmooth) * edgeFactor;
            half spec1 = StrandSpecular(T1, V, L, _SpecPower1) * _SpecStrength1 * specMask;
            half spec2 = StrandSpecular(T2, V, L, _SpecPower2) * _SpecStrength2 * specMask;
            half litMask = saturate(dot(softN, L) * 0.5h + 0.55h);
            half3 anisoSpec = (_SpecColor1.rgb * spec1 * (albedo + 0.22h) + _SpecColor2.rgb * spec2 * (albedo + 0.24h)) * litMask * atten;

            half ndv = saturate(dot(softN, V));
            half backlit = pow(saturate(dot(V, -L)), 3.2h) * rootTip * layerVal * edgeFactor * 0.16h * atten;
            half hairRim = pow(1.0h - ndv, 3.6h) * rootTip * layerVal * edgeFactor * (0.18h + 0.82h * atten) * 0.09h;

            half3 sh = max(SampleSH(softN) * _IndirectScale, half3(_AmbientLift, _AmbientLift, _AmbientLift));
            half3 col = albedo * (sh + mainLight.color * diff * atten)
                      + (anisoSpec + _SpecColor2.rgb * backlit + _SpecColor1.rgb * hairRim) * mainLight.color;

            #ifdef _ADDITIONAL_LIGHTS
            uint count = GetAdditionalLightsCount();
            for (uint i = 0u; i < count; ++i)
            {
                Light al = GetAdditionalLight(i, IN.positionWS);
                half aAtt = al.distanceAttenuation * al.shadowAttenuation;
                half aDiff = saturate((dot(softN, normalize(al.direction)) + 0.32h) / 1.32h) * 0.65h;
                col += albedo * al.color * (aDiff * aAtt);
            }
            #endif

            col += _DeathEdgeColor.rgb * edgeBurn;
            return MixFog(col, IN.fogFactor);
        }
        ENDHLSL

        // =========================================================================
        // PASS 1: Solid Inner Hair Core (ZWrite On + MSAA AlphaToMask, Zero Sorting Bugs!)
        // =========================================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            AlphaToMask On

            HLSLPROGRAM
            #pragma target 3.5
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
                float edgeBurn;
                clip(EvalHairDissolve(IN.restPos, edgeBurn));

                half camDist = (half)length(_WorldSpaceCameraPos - IN.positionWS);
                half farBoost = smoothstep(1.4h, 8.0h, camDist);
                half4 tex = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, IN.uv, _MipBias - farBoost * 0.16h);
                half rawAlpha = tex.a;
                half coreCut = clamp(_Cutoff + 0.16h - farBoost * 0.08h, 0.16h, 0.72h);
                half aaW = max(fwidth(rawAlpha) * 1.30h, 0.08h);
                half coreAlpha = saturate((rawAlpha - coreCut) / aaW + 0.5h);
                clip(coreAlpha - 0.08h);

                half frontSign = IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                half3 col = ShadeHairStrands(IN, frontSign, tex.rgb, rawAlpha, (half)edgeBurn);
                return half4(col, coreAlpha);
            }
            ENDHLSL
        }

        // =========================================================================
        // PASS 2: True 256-Level Alpha-Blended Soft Feathered Hair Tips & Follicles!
        // Rendered automatically by URP ForwardRenderer right after Pass 1 via SRPDefaultUnlit!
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
            #pragma target 3.5
            #pragma vertex HairVert
            #pragma fragment fragFringe
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            half4 fragFringe(HairVaryings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                float edgeBurn;
                clip(EvalHairDissolve(IN.restPos, edgeBurn));

                half camDist = (half)length(_WorldSpaceCameraPos - IN.positionWS);
                half farBoost = smoothstep(1.4h, 8.0h, camDist);
                half4 tex = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, IN.uv, _MipBias + 0.10h - farBoost * 0.14h);
                half rawAlpha = tex.a;
                half softAlpha = smoothstep(0.05h, clamp(_Cutoff + 0.24h - farBoost * 0.08h, 0.20h, 0.80h), rawAlpha);
                clip(softAlpha - 0.02h);

                half frontSign = IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                half3 col = ShadeHairStrands(IN, frontSign, tex.rgb, rawAlpha, (half)edgeBurn);
                return half4(col, softAlpha * lerp(0.90h, 0.98h, farBoost));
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float3 restPos : TEXCOORD2; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 restPos : TEXCOORD1; };
            float3 _LightDirection;

            Varyings ShadowVert(Attributes IN)
            {
                Varyings O;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = ApplyHairWindWS(TransformObjectToWorld(IN.positionOS.xyz), IN.color);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                O.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                O.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                O.restPos = (dot(IN.restPos, IN.restPos) > 1e-6) ? IN.restPos : IN.positionOS.xyz;
                return O;
            }
            half4 ShadowFrag(Varyings IN) : SV_Target
            {
                float eb; clip(EvalHairDissolve(IN.restPos, eb));
                half a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a;
                clip(a - min(0.72h, _Cutoff + 0.14h));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull Off
            AlphaToMask On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float3 restPos : TEXCOORD2; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 restPos : TEXCOORD1; };
            Varyings DepthVert(Attributes IN)
            {
                Varyings O;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = ApplyHairWindWS(TransformObjectToWorld(IN.positionOS.xyz), IN.color);
                O.positionCS = TransformWorldToHClip(posWS);
                O.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                O.restPos = (dot(IN.restPos, IN.restPos) > 1e-6) ? IN.restPos : IN.positionOS.xyz;
                return O;
            }
            half4 DepthFrag(Varyings IN) : SV_Target
            {
                float eb; clip(EvalHairDissolve(IN.restPos, eb));
                half a = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, IN.uv, _MipBias).a;
                clip(a - min(0.72h, _Cutoff + 0.16h));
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
            AlphaToMask On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float3 restPos : TEXCOORD2; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; float3 restPos : TEXCOORD2; };
            Varyings DNVert(Attributes IN)
            {
                Varyings O;
                UNITY_SETUP_INSTANCE_ID(IN);
                float3 posWS = ApplyHairWindWS(TransformObjectToWorld(IN.positionOS.xyz), IN.color);
                O.positionCS = TransformWorldToHClip(posWS);
                O.normalWS = half3(TransformObjectToWorldNormal(IN.normalOS));
                O.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                O.restPos = (dot(IN.restPos, IN.restPos) > 1e-6) ? IN.restPos : IN.positionOS.xyz;
                return O;
            }
            half4 DNFrag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float eb; clip(EvalHairDissolve(IN.restPos, eb));
                half a = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, IN.uv, _MipBias).a;
                clip(a - min(0.72h, _Cutoff + 0.16h));
                half3 nWS = NormalizeNormalPerPixel(IN.normalWS) * IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                return half4(nWS, 1.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Zaomeng/NineHeaven/CharAAA_URP"
}
