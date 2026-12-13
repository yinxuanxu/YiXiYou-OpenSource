Shader "Zaomeng/Underworld/BossOralCavity_URP"
{
    Properties
    {
        _BaseMap ("Mouth Atlas Albedo", 2D) = "white" {}
        _BumpMap ("Mouth Normal Map", 2D) = "bump" {}
        _MetallicGlossMap ("Mouth MAS", 2D) = "white" {}
        _CavityColor ("Pitch-Dark Throat Color", Color) = (0.015, 0.004, 0.005, 1.0)
        _GumTint ("Wet Dark-Crimson Gum Tint", Color) = (0.48, 0.11, 0.10, 1.0)
        _ToothTint ("Aged Bone-Ivory Tooth Tint", Color) = (0.86, 0.80, 0.68, 1.0)
        _WetSpec ("Wet Saliva Specular Strength", Range(0.0, 1.5)) = 0.72
        _BumpScale ("Normal Scale", Float) = 1.25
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
            Name "OralCavityForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _CavityColor;
                half4 _GumTint;
                half4 _ToothTint;
                float _WetSpec;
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
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 posWS      : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 tangentWS  : TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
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
                OUT.fogFactor  = ComputeFogFactor(vp.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // UV.y zones: 0.00..0.34 = deep pitch-dark throat, 0.34..0.67 = wet dark crimson gums/tongue, 0.67..1.00 = aged bone teeth!
                half4 baseTex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                half4 mas     = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                half3 nTS     = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);

                float3 N0 = normalize(IN.normalWS);
                float3 T  = normalize(IN.tangentWS.xyz);
                float3 B  = normalize(cross(N0, T) * IN.tangentWS.w);
                float3 N  = normalize(T * nTS.x + B * nTS.y + N0 * nTS.z);
                float3 V  = normalize(GetWorldSpaceViewDir(IN.posWS));

                float isTooth = smoothstep(0.64, 0.70, IN.uv.y);
                float isGum   = smoothstep(0.30, 0.37, IN.uv.y) * (1.0 - isTooth);
                float isCav   = 1.0 - saturate(isTooth + isGum);

                // Strictly warm organic oral color — NEVER picks up cyan/teal sky ambient inside mouth!
                half3 albedo = baseTex.rgb * (isTooth * _ToothTint.rgb * 1.45 + isGum * _GumTint.rgb * 1.35 + isCav * _CavityColor.rgb);
                half ao = saturate(mas.g) * lerp(0.18, 1.0, isTooth * 0.85 + isGum * 0.45);
                half specExp = lerp(24.0, 96.0, isTooth * 0.65 + isGum * 0.55);

                // Warm recessed oral ambient (zero SampleSH cyan bleed!)
                half3 warmAmb = half3(0.06, 0.025, 0.022) * albedo * ao;
                half3 total = warmAmb;

                Light mainLt = GetMainLight(TransformWorldToShadowCoord(IN.posWS));
                {
                    half3 rad = min(mainLt.color * mainLt.distanceAttenuation * mainLt.shadowAttenuation, half3(1.8, 1.8, 1.8));
                    // Neutralize cyan shift inside mouth so gums stay blood-crimson and teeth stay aged-ivory!
                    half lumL = dot(rad, half3(0.3, 0.6, 0.1));
                    half3 warmRad = lerp(rad, half3(lumL * 1.08, lumL * 0.94, lumL * 0.86), 0.72);
                    half ndl = saturate(dot(N, mainLt.direction));
                    float3 H = SafeNormalize(mainLt.direction + V);
                    half spec = pow(saturate(dot(N, H)), specExp) * _WetSpec * (1.0 - isCav);
                    total += (albedo * ndl * ao + half3(0.85, 0.76, 0.72) * spec * 0.35) * warmRad;
                }

                #ifdef _ADDITIONAL_LIGHTS
                uint cnt = GetAdditionalLightsCount();
                for (uint i = 0u; i < cnt; i++)
                {
                    Light lt = GetAdditionalLight(i, IN.posWS, half4(1, 1, 1, 1));
                    half3 rawRad = lt.color * lt.distanceAttenuation * lt.shadowAttenuation;
                    half3 rad = rawRad / (1.0 + rawRad * 0.55);
                    half lumL = dot(rad, half3(0.3, 0.6, 0.1));
                    half3 warmRad = lerp(rad, half3(lumL * 1.10, lumL * 0.92, lumL * 0.84), 0.78);
                    half ndl = saturate(dot(N, lt.direction));
                    float3 H = SafeNormalize(lt.direction + V);
                    half spec = pow(saturate(dot(N, H)), specExp) * _WetSpec * (1.0 - isCav);
                    total += (albedo * ndl * ao + half3(0.90, 0.82, 0.76) * spec * 0.28) * warmRad;
                }
                #endif

                // Throat cavity stays deep brooding wet shadow
                total = lerp(total, _CavityColor.rgb, isCav * 0.88);
                total = MixFog(total, IN.fogFactor);
                return half4(total, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
