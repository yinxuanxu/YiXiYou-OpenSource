Shader "Zaomeng/Underworld/BossAnisoHair_URP"
{
    Properties
    {
        _BaseMap ("Cycles Hair Atlas Albedo", 2D) = "white" {}
        _AlphaMap ("Cycles Hair Atlas Alpha", 2D) = "white" {}
        _BumpMap ("Cycles Hair Strand Normal", 2D) = "bump" {}
        _RootTipMap ("RootTip (R=V, G=ID, B=AO)", 2D) = "white" {}
        _RootColor ("Deep Charcoal Hair Root", Color) = (0.045, 0.048, 0.048, 1.0)
        _TipColor ("Weathered Iron-Ash Tip", Color) = (0.145, 0.155, 0.150, 1.0)
        _SilverColor ("Sparse Aged Silver Strand", Color) = (0.34, 0.36, 0.35, 1.0)
        _SpecColor1 ("Primary Kajiya Specular", Color) = (0.38, 0.42, 0.40, 1.0)
        _SpecColor2 ("Secondary Warm Hair Glint", Color) = (0.28, 0.24, 0.20, 1.0)
        _Cutoff ("Core Alpha Cutoff", Range(0.15, 0.75)) = 0.42
        _SoftEdgeOpacity ("Feathered Tip Opacity", Range(0.1, 1.0)) = 0.82
        _SpecExp1 ("Primary Specular Tightness", Range(8.0, 96.0)) = 42.0
        _SpecExp2 ("Secondary Specular Tightness", Range(4.0, 48.0)) = 14.0
        _SpecStrength ("Aniso Sheen Strength", Range(0.0, 1.5)) = 0.55
        _BumpScale ("Strand Normal Scale", Float) = 1.35
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
        TEXTURE2D(_AlphaMap);   SAMPLER(sampler_AlphaMap);
        TEXTURE2D(_BumpMap);    SAMPLER(sampler_BumpMap);
        TEXTURE2D(_RootTipMap); SAMPLER(sampler_RootTipMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _RootColor;
            half4 _TipColor;
            half4 _SilverColor;
            half4 _SpecColor1;
            half4 _SpecColor2;
            float _Cutoff;
            float _SoftEdgeOpacity;
            float _SpecExp1;
            float _SpecExp2;
            float _SpecStrength;
            float _BumpScale;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float4 tangentOS  : TANGENT;
            float2 uv         : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS  : SV_POSITION;
            float2 uv          : TEXCOORD0;
            float3 posWS       : TEXCOORD1;
            float3 normalWS    : TEXCOORD2;
            float3 tangentWS   : TEXCOORD3;
            float3 bitangentWS : TEXCOORD4;
            float  fogFactor   : TEXCOORD5;
        };

        Varyings vertHair(Attributes IN)
        {
            Varyings OUT;
            VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
            VertexNormalInputs vn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
            OUT.positionCS  = vp.positionCS;
            OUT.posWS       = vp.positionWS;
            OUT.normalWS    = vn.normalWS;
            OUT.tangentWS   = vn.tangentWS;
            OUT.bitangentWS = normalize(cross(vn.normalWS, vn.tangentWS) * IN.tangentOS.w);
            OUT.uv          = TRANSFORM_TEX(IN.uv, _BaseMap);
            OUT.fogFactor   = ComputeFogFactor(vp.positionCS.z);
            return OUT;
        }

        half KajiyaSpec(float3 T, float3 N, float3 V, float3 L, float shift, float expVal)
        {
            float3 Ts = normalize(T + N * shift);
            float3 H = SafeNormalize(L + V);
            float TdotH = dot(Ts, H);
            float sinTH = sqrt(max(0.0, 1.0 - TdotH * TdotH));
            float dirAtten = smoothstep(-1.0, 0.0, TdotH);
            return dirAtten * pow(sinTH, expVal);
        }

        half3 ShadeHair(Varyings IN, bool isFrontFace, out half alphaOut)
        {
            half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
            half  alpha   = SAMPLE_TEXTURE2D(_AlphaMap, sampler_AlphaMap, IN.uv).r;
            half4 rtMap   = SAMPLE_TEXTURE2D(_RootTipMap, sampler_RootTipMap, IN.uv);
            half3 nTS     = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);

            alphaOut = alpha;

            float3 N0 = normalize(IN.normalWS) * (isFrontFace ? 1.0 : -1.0);
            float3 T0 = normalize(IN.tangentWS);
            float3 B0 = normalize(IN.bitangentWS);
            float3 N  = normalize(T0 * nTS.x + B0 * nTS.y + N0 * nTS.z);
            float3 V  = normalize(GetWorldSpaceViewDir(IN.posWS));

            // Blend root-to-tip charcoal with sparse silver aged Tang strands + Cycles strand AO!
            half rootTip = saturate(rtMap.r);
            half strandID = saturate(rtMap.g);
            half strandAO = lerp(0.42, 1.0, saturate(rtMap.b));
            half isSilver = smoothstep(0.76, 0.92, strandID);

            half3 gradCol = lerp(_RootColor.rgb, _TipColor.rgb, rootTip);
            gradCol = lerp(gradCol, _SilverColor.rgb, isSilver * 0.58);
            // V72 Pure cool-charcoal hair luminance modulation (MATHEMATICALLY ZERO orange-brown Cycles bake bleed!)
            half texLum = dot(baseTex.rgb, half3(0.299, 0.587, 0.114));
            half3 albedo = gradCol * lerp(0.72, 1.18, texLum) * strandAO;

            half3 total = SampleSH(N) * albedo * 0.65;

            Light mainLt = GetMainLight(TransformWorldToShadowCoord(IN.posWS));
            {
                half atten = mainLt.distanceAttenuation * mainLt.shadowAttenuation;
                half3 rad = min(mainLt.color * atten, half3(2.2, 2.2, 2.2));
                half wrapDiff = saturate((dot(N, mainLt.direction) + 0.45) / 1.45);
                half s1 = KajiyaSpec(B0, N, V, mainLt.direction, -0.10 + (strandID - 0.5) * 0.14, _SpecExp1);
                half s2 = KajiyaSpec(B0, N, V, mainLt.direction,  0.14 + (strandID - 0.5) * 0.18, _SpecExp2);
                half3 spec = (_SpecColor1.rgb * s1 + _SpecColor2.rgb * s2 * 0.6) * _SpecStrength * strandAO;
                total += (albedo * wrapDiff + spec) * rad;
            }

            #ifdef _ADDITIONAL_LIGHTS
            uint cnt = GetAdditionalLightsCount();
            for (uint i = 0u; i < cnt; i++)
            {
                Light lt = GetAdditionalLight(i, IN.posWS, half4(1, 1, 1, 1));
                half3 rawRad = lt.color * lt.distanceAttenuation * lt.shadowAttenuation;
                half3 rad = rawRad / (1.0 + rawRad * 0.45);
                half wrapDiff = saturate((dot(N, lt.direction) + 0.45) / 1.45);
                half s1 = KajiyaSpec(B0, N, V, lt.direction, -0.08 + (strandID - 0.5) * 0.14, _SpecExp1);
                half s2 = KajiyaSpec(B0, N, V, lt.direction,  0.14 + (strandID - 0.5) * 0.18, _SpecExp2);
                half3 spec = (_SpecColor1.rgb * s1 + _SpecColor2.rgb * s2 * 0.5) * _SpecStrength * strandAO;
                total += (albedo * wrapDiff + spec) * rad;
            }
            #endif

            total = MixFog(total, IN.fogFactor);
            return total;
        }
        ENDHLSL

        // Pass 1: Crisp opaque alpha-tested hair core (writes Z-depth cleanly -> zero sorting glitches!)
        Pass
        {
            Name "HairCoreCutout"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vertHair
            #pragma fragment fragCore
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            half4 fragCore(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                half a;
                half3 col = ShadeHair(IN, isFrontFace, a);
                clip(a - _Cutoff);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // Pass 2: Soft alpha-blended wispy hair tips & feathered fringe edges (no Z-write, reads depth from Pass 1!)
        Pass
        {
            Name "HairSoftFringe"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vertHair
            #pragma fragment fragFringe
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            half4 fragFringe(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                half a;
                half3 col = ShadeHair(IN, isFrontFace, a);
                clip(a - 0.04);
                half softA = saturate(a * _SoftEdgeOpacity);
                return half4(col, softA);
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
            #pragma vertex vertSh
            #pragma fragment fragSh
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vertSh(A IN) { V o; o.pos = TransformObjectToHClip(IN.pos.xyz); o.uv = TRANSFORM_TEX(IN.uv, _BaseMap); return o; }
            half4 fragSh(V IN) : SV_Target { clip(SAMPLE_TEXTURE2D(_AlphaMap, sampler_AlphaMap, IN.uv).r - _Cutoff); return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
