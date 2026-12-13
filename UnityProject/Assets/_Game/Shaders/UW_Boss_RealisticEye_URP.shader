Shader "Zaomeng/Underworld/BossRealisticEye_URP"
{
    Properties
    {
        _BaseMap ("Eye Iris+Sclera Texture", 2D) = "white" {}
        _ScleraTint ("Shadowed Moist Sclera Tint", Color) = (0.72, 0.69, 0.64, 1.0)
        _IrisTint ("Deep Amber-Espresso Iris Tint", Color) = (1.15, 0.92, 0.68, 1.0)
        _IrisRadius ("Iris UV Radius", Range(0.18, 0.36)) = 0.275
        _ParallaxDepth ("Corneal Refraction Depth", Range(0.0, 0.08)) = 0.032
        _UpperLidShadow ("Brooding Upper Eyelid Shadow", Range(0.0, 1.0)) = 0.76
        _CornerAO ("Inner/Outer Eye Corner AO", Range(0.0, 1.0)) = 0.82
        _CorneaSpec ("Wet Cornea Clearcoat Strength", Range(0.0, 3.0)) = 1.85
        _CatchlightBoost ("Living Key Catchlight", Range(0.0, 2.5)) = 1.15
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
            Name "RealisticEyeForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _ScleraTint;
                half4 _IrisTint;
                float _IrisRadius;
                float _ParallaxDepth;
                float _UpperLidShadow;
                float _CornerAO;
                float _CorneaSpec;
                float _CatchlightBoost;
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
                float3 tangentWS  : TEXCOORD3;
                float3 bitangentWS: TEXCOORD4;
                float  fogFactor  : TEXCOORD5;
            };

            Varyings vert(Attributes IN)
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

            half4 frag(Varyings IN) : SV_Target
            {
                float3 N = normalize(IN.normalWS);
                float3 T = normalize(IN.tangentWS);
                float3 B = normalize(IN.bitangentWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));

                // Corneal refractive parallax on recessed iris plane (true 3D living eye depth!)
                float2 centered = IN.uv - float2(0.5, 0.5);
                float r = length(centered);
                float irisMask = 1.0 - smoothstep(_IrisRadius - 0.025, _IrisRadius + 0.015, r);

                float3 viewTS = float3(dot(V, T), dot(V, B), max(0.25, dot(V, N)));
                float2 uvRefr = IN.uv - (viewTS.xy / viewTS.z) * _ParallaxDepth * irisMask;

                half3 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uvRefr).rgb;
                half3 albedo = lerp(texCol * _ScleraTint.rgb, texCol * _IrisTint.rgb, irisMask);

                // Heavy brooding upper-eyelid shadow + deep canthus corner AO (eliminates bright white corner specks!)
                float lidAO = 1.0 - _UpperLidShadow * smoothstep(0.02, 0.36, centered.y);
                float cornerAO = 1.0 - _CornerAO * smoothstep(0.26, 0.48, r);
                albedo *= lidAO * cornerAO;

                // Subtle caustics brightening on opposite side of iris from key light
                half3 total = SampleSH(N) * albedo * 0.45;
                half3 specAcc = half3(0, 0, 0);

                Light mainLt = GetMainLight();
                {
                    half3 rad = min(mainLt.color * mainLt.distanceAttenuation, half3(2.2, 2.2, 2.2));
                    half ndl = saturate(dot(N, mainLt.direction) * 0.7 + 0.3);
                    float3 H = SafeNormalize(mainLt.direction + V);
                    // Razor-sharp wet clearcoat corneal glint (exp=420) + softer moist sclera sheen (exp=64)
                    half sSharp = pow(saturate(dot(N, H)), 420.0) * _CorneaSpec;
                    half sBroad = pow(saturate(dot(N, H)), 64.0) * 0.14;
                    total += albedo * ndl * rad;
                    specAcc += (sSharp + sBroad) * rad;
                }

                #ifdef _ADDITIONAL_LIGHTS
                uint cnt = GetAdditionalLightsCount();
                for (uint i = 0u; i < cnt; i++)
                {
                    Light lt = GetAdditionalLight(i, IN.posWS);
                    half3 rawRad = lt.color * lt.distanceAttenuation;
                    half3 rad = rawRad / (1.0 + rawRad * 0.40);
                    half ndl = saturate(dot(N, lt.direction) * 0.7 + 0.3);
                    float3 H = SafeNormalize(lt.direction + V);
                    half sSharp = pow(saturate(dot(N, H)), 380.0) * _CorneaSpec;
                    half sBroad = pow(saturate(dot(N, H)), 56.0) * 0.10;
                    total += albedo * ndl * rad;
                    specAcc += (sSharp + sBroad) * rad;
                }
                #endif

                // Subtle razor-crisp upper-right corneal key-light catchlight strictly inside iris border (0.00 zombie center dot!)
                float2 cPos = centered - float2(0.085, 0.065);
                float catchPt = exp(-dot(cPos, cPos) / 0.00028) * (1.0 - smoothstep(0.0, 0.06, length(cPos)));
                specAcc += half3(0.95, 0.98, 0.96) * catchPt * _CatchlightBoost * cornerAO;

                half3 finalCol = total + specAcc * lidAO;
                finalCol = MixFog(finalCol, IN.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
