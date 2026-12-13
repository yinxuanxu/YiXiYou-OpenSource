Shader "Zaomeng/WukongV4/BlackGoldFur_URP"
{
    Properties
    {
        _BaseColor ("Fur Tint", Color) = (1, 1, 1, 1)
        _BaseMap ("Black-Gold Fur Albedo (RGB)", 2D) = "white" {}
        _BumpMap ("Strand Normal Map", 2D) = "bump" {}
        _BumpScale ("Strand Normal Strength", Range(0, 2.0)) = 1.0
        _AlphaMap ("Unused (Opaque Fur)", 2D) = "white" {}
        _UseAlphaClip ("Legacy Flag (Opaque=0)", Range(0, 1)) = 0.0
        _Cutoff ("Legacy Cutoff", Range(0.05, 0.9)) = 0.34

        [Header(Kajiya Kay Dual Lobe Anisotropic Sheen)]
        _SpecColor1 ("Primary Highlight Color", Color) = (1.0, 0.92, 0.72, 1)
        _SpecPower1 ("Primary Tightness", Range(16, 256)) = 88.0
        _SpecStrength1 ("Primary Strength", Range(0, 1.5)) = 0.12
        _Shift1 ("Primary Tangent Shift", Range(-0.5, 0.5)) = 0.08

        _SpecColor2 ("Secondary Antique Gold Sheen", Color) = (0.78, 0.54, 0.22, 1)
        _SpecPower2 ("Secondary Broadness", Range(4, 96)) = 24.0
        _SpecStrength2 ("Secondary Strength", Range(0, 1.5)) = 0.16
        _Shift2 ("Secondary Tangent Shift", Range(-0.5, 0.5)) = -0.14

        _RimGold ("Backlit Fur Rim Gold", Range(0, 0.8)) = 0.05
        _AmbientLift ("SH Ambient Floor", Range(0, 0.5)) = 0.04
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 300
        Cull [_Cull]
        ZWrite On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _SpecColor1;
            float4 _SpecColor2;
            half _BumpScale;
            half _UseAlphaClip;
            half _Cutoff;
            half _SpecPower1;
            half _SpecStrength1;
            half _Shift1;
            half _SpecPower2;
            half _SpecStrength2;
            half _Shift2;
            half _RimGold;
            half _AmbientLift;
        CBUFFER_END

        TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);
        TEXTURE2D(_AlphaMap); SAMPLER(sampler_AlphaMap);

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
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS    : TEXCOORD2;
                half4 tangentWS   : TEXCOORD3;
                half fogFactor    : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                VertexPositionInputs posIn = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = posIn.positionCS;
                OUT.positionWS = posIn.positionWS;
                OUT.normalWS = half3(nrmIn.normalWS);
                OUT.tangentWS = half4(nrmIn.tangentWS, IN.tangentOS.w * GetOddNegativeScale());
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor = ComputeFogFactor(posIn.positionCS.z);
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

            half4 frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).rgb * _BaseColor.rgb;
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);

                half3 nWS = normalize(IN.normalWS) * IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                half3 tWS = normalize(IN.tangentWS.xyz);
                half3 bWS = normalize(cross(nWS, tWS) * IN.tangentWS.w);
                half3 N = normalize(TransformTangentToWorld(nTS, half3x3(tWS, bWS, nWS)));
                half3 V = normalize(GetWorldSpaceNormalizeViewDir(IN.positionWS));
                half3 strandDir = normalize(bWS);

                half jitter = (nTS.x * 0.16h);
                half3 T1 = normalize(strandDir + N * (_Shift1 + jitter));
                half3 T2 = normalize(strandDir + N * (_Shift2 + jitter * 1.4h));
                half ndv = saturate(dot(N, V));

                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 L = normalize(mainLight.direction);
                half atten = mainLight.distanceAttenuation * mainLight.shadowAttenuation;

                half diff = saturate((dot(N, L) + 0.22h) / 1.22h) * 0.76h;
                half spec1 = StrandSpecular(T1, V, L, _SpecPower1) * _SpecStrength1;
                half spec2 = StrandSpecular(T2, V, L, _SpecPower2) * _SpecStrength2;
                half litMask = saturate(dot(N, L) + 0.18h);
                half3 anisoSpec = (_SpecColor1.rgb * spec1 * (albedo + 0.20h) + _SpecColor2.rgb * spec2 * (albedo + 0.22h)) * litMask * atten;
                half rim = pow(1.0h - ndv, 3.8h) * _RimGold * atten * saturate(dot(N, L) + 0.25h);

                half3 sh = max(SampleSH(N) * 0.62h, half3(_AmbientLift * 1.2h, _AmbientLift, _AmbientLift * 0.82h));
                half3 col = albedo * (sh + mainLight.color * diff * atten)
                          + anisoSpec * mainLight.color
                          + albedo * _SpecColor2.rgb * rim;

                // 接入地府灯笼/火盆等 URP 点光源，确保发冠与猴尾在暗场景也能自然泛出黑金丝泽，绝不死黑成团！
                #ifdef _ADDITIONAL_LIGHTS
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; ++li)
                {
                    Light addL = GetAdditionalLight(li, IN.positionWS);
                    half3 aL = normalize(addL.direction);
                    half aAtten = addL.distanceAttenuation * addL.shadowAttenuation;
                    half aDiff = saturate((dot(N, aL) + 0.25h) / 1.25h) * 0.78h;
                    half aSpec1 = StrandSpecular(T1, V, aL, _SpecPower1) * _SpecStrength1;
                    half aSpec2 = StrandSpecular(T2, V, aL, _SpecPower2) * _SpecStrength2;
                    half aLit = saturate(dot(N, aL) + 0.20h);
                    col += (albedo * aDiff + (_SpecColor1.rgb * aSpec1 + _SpecColor2.rgb * aSpec2) * (albedo + 0.22h) * aLit) * aAtten * addL.color;
                }
                #endif

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0h);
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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings ShadowVert(Attributes IN)
            {
                Varyings O;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 nrmWS = TransformObjectToWorldNormal(IN.normalOS);
                O.positionCS = TransformWorldToHClip(ApplyShadowBias(posWS, nrmWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    O.positionCS.z = min(O.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    O.positionCS.z = max(O.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return O;
            }
            half4 ShadowFrag(Varyings IN) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings DepthVert(Attributes IN) { Varyings O; float3 posWS = TransformObjectToWorld(IN.positionOS.xyz); O.positionWS = posWS; O.positionCS = TransformWorldToHClip(posWS); return O; }
            half4 DepthFrag(Varyings IN) : SV_Target { ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };
            Varyings DNVert(Attributes IN)
            {
                Varyings O;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                O.positionWS = posWS;
                O.positionCS = TransformWorldToHClip(posWS);
                O.normalWS = half3(TransformObjectToWorldNormal(IN.normalOS));
                return O;
            }
            half4 DNFrag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                ApplyWukongCameraDitherFade(IN.positionWS, IN.positionCS);
                half3 nWS = NormalizeNormalPerPixel(IN.normalWS) * IS_FRONT_VFACE(facing, 1.0h, -1.0h);
                return half4(nWS, 0.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
