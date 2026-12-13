Shader "Zaomeng/Underworld/BossWetFloorPlanar_URP"
{
    Properties
    {
        _BaseMap ("Basalt Flagstones Albedo", 2D) = "white" {}
        _BaseColor ("Base Tint", Color) = (0.76, 0.80, 0.82, 1.0)
        _BumpMap ("Flagstones Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Float) = 1.65
        _MetallicGlossMap ("MAS (R=Met, G=AO, A=Smooth/Puddle)", 2D) = "white" {}
        _PuddleMin ("Puddle Smoothness Start", Range(0.3, 0.85)) = 0.56
        _PuddleMax ("Puddle Smoothness Full", Range(0.5, 0.99)) = 0.86
        _ReflectionDistort ("Puddle Normal Ripple", Float) = 0.022
        _ReflectionStrength ("Planar Mirror Strength", Float) = 1.25
        _GrazingBoost ("Fresnel Grazing Reflect", Float) = 0.48
        _SpecularScale ("Direct Light Specular Scale", Float) = 1.15
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }

        Pass
        {
            Name "WetFloorPlanarForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_UW_WetFloorPlanarTex); SAMPLER(sampler_UW_WetFloorPlanarTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _BumpScale;
                float _PuddleMin;
                float _PuddleMax;
                float _ReflectionDistort;
                float _ReflectionStrength;
                float _GrazingBoost;
                float _SpecularScale;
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
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 posWS      : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                float4 screenPos  : TEXCOORD4;
                float  fogFactor  : TEXCOORD5;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = vp.positionCS;
                OUT.posWS      = vp.positionWS;
                OUT.normalWS   = vn.normalWS;
                OUT.tangentWS  = float4(vn.tangentWS, IN.tangentOS.w);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.screenPos  = ComputeScreenPos(vp.positionCS);
                OUT.fogFactor  = ComputeFogFactor(vp.positionCS.z);
                return OUT;
            }

            half3 EvalWetLight(Light lt, half3 N, half3 V, half3 albedo, half roughness, half specScale)
            {
                half atten = lt.distanceAttenuation * lt.shadowAttenuation;
                half3 rad = lt.color * atten;
                half NdotL = saturate(dot(N, lt.direction));
                half3 H = SafeNormalize(lt.direction + V);
                half NdotH = saturate(dot(N, H));
                half LdotH = saturate(dot(lt.direction, H));

                // GGX specular for crisp liquid-water glints on rain-slicked basalt!
                half a = max(0.035, roughness * roughness);
                half a2 = a * a;
                half d = NdotH * NdotH * (a2 - 1.0) + 1.0;
                half D = a2 / max(0.0001, PI * d * d);
                half F0 = 0.04;
                half F = F0 + (1.0 - F0) * pow(1.0 - LdotH, 5.0);
                half spec = D * F * 0.25 * specScale;

                return (albedo * (1.0 / PI) + spec) * rad * NdotL;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half4 mas     = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half3 nTS     = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);

                float3 N0 = normalize(IN.normalWS);
                float3 T  = normalize(IN.tangentWS.xyz);
                float3 B  = normalize(cross(N0, T) * IN.tangentWS.w);
                float3 N  = normalize(T * nTS.x + B * nTS.y + N0 * nTS.z);

                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));
                half NdotV = saturate(dot(N, V));

                half puddleMask = smoothstep(_PuddleMin, _PuddleMax, mas.a);
                // Inside standing rain puddles, water surface flattens calmly while retaining subtle wind-stone micro-ripple
                float3 Nwater = normalize(lerp(N, N0, puddleMask * 0.84));
                half smoothness = lerp(mas.a * 0.55, 0.96, puddleMask);
                half roughness = saturate(1.0 - smoothness);
                half ao = saturate(mas.g);
                half3 albedo = baseTex.rgb * _BaseColor.rgb * lerp(1.0, 0.42, puddleMask);

                // Direct URP lighting (Main + Additional Lights with crisp GGX specular glints)
                half3 direct = half3(0, 0, 0);
                Light mainLt = GetMainLight(TransformWorldToShadowCoord(IN.posWS));
                direct += EvalWetLight(mainLt, Nwater, V, albedo, roughness, _SpecularScale);

                #ifdef _ADDITIONAL_LIGHTS
                uint addCount = GetAdditionalLightsCount();
                for (uint i = 0u; i < addCount; i++)
                {
                    Light addLt = GetAdditionalLight(i, IN.posWS, half4(1, 1, 1, 1));
                    direct += EvalWetLight(addLt, Nwater, V, albedo, roughness, _SpecularScale);
                }
                #endif

                // Ambient SH + Real-Time Planar Water Reflection (reflects blazing brazier, ajar Ghost Gate mist crack, boots & flaming chains!)
                half3 amb = SampleSH(Nwater) * albedo * ao * 0.85;

                float2 suv = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                // V65 TRUE ANISOTROPIC STRETCHED VERTICAL PUDDLE REFLECTIONS (breaks golden fire & misty hall into shimmering C01 rain-slicked cobble streaks!)
                float2 ripple = nTS.xy * _ReflectionDistort * lerp(2.2, 0.55, puddleMask);
                float2 ruv = saturate(suv + ripple);
                half3 reflC  = SAMPLE_TEXTURE2D(_UW_WetFloorPlanarTex, sampler_UW_WetFloorPlanarTex, ruv).rgb;
                half3 reflV1 = SAMPLE_TEXTURE2D(_UW_WetFloorPlanarTex, sampler_UW_WetFloorPlanarTex, saturate(ruv + float2(ripple.x * 0.4,  0.016))).rgb;
                half3 reflV2 = SAMPLE_TEXTURE2D(_UW_WetFloorPlanarTex, sampler_UW_WetFloorPlanarTex, saturate(ruv + float2(-ripple.x * 0.4, -0.014))).rgb;
                half3 reflV3 = SAMPLE_TEXTURE2D(_UW_WetFloorPlanarTex, sampler_UW_WetFloorPlanarTex, saturate(ruv + float2(0.0,  0.032))).rgb;
                half3 planarRefl = lerp((reflC * 0.35 + reflV1 * 0.25 + reflV2 * 0.22 + reflV3 * 0.18), (reflC * 0.55 + reflV1 * 0.25 + reflV2 * 0.20), puddleMask);

                half fresnel = pow(1.0 - saturate(dot(Nwater, V)), 3.6);
                // Crisp damp dark basalt slabs contrasted sharply against broken shimmering rain-puddle pools catching golden fire & misty hall!
                half reflMask = saturate(puddleMask * (0.58 + 0.42 * fresnel) + (1.0 - puddleMask) * fresnel * _GrazingBoost * 0.26 * mas.a);
                half3 color = amb + direct + planarRefl * reflMask * _ReflectionStrength * (0.42 + 0.58 * ao);

                color = MixFog(color, IN.fogFactor);
                return half4(color, 1.0);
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
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
