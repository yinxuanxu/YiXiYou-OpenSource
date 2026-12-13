Shader "Custom/VFX3A/RockSolidOverlay"
{
    Properties
    {
        _BasaltNormalTex ("Basalt Cellular Normals", 2D) = "bump" {}
        _CrackTex ("Ridged Crack Mask", 2D) = "black" {}
        _StoneColor ("Basalt Stone Color", Color) = (0.11, 0.105, 0.10, 1.0)
        _BronzeTint ("Hammered Bronze Rim", Color) = (0.30, 0.25, 0.18, 1.0)
        [HDR] _CrackColor ("Molten Gold Seam", Color) = (4.8, 2.1, 0.32, 1.0)
        _TriplanarScale ("Rock Scale", Float) = 2.6
        _CrackSharpness ("Crack Sharpness", Range(2.0, 14.0)) = 7.8
        _CrackIntensity ("Crack Intensity", Range(0.0, 3.0)) = 1.35
        _ImpactWorldPos ("Impact World Pos", Vector) = (0, 0, 0, 0)
        _ImpactGlow ("Impact Glow", Range(0.0, 3.0)) = 1.0
        _Fade ("Effect Strength", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Cull Back
        ZWrite On

        Pass
        {
            Name "RockSolidLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            TEXTURE2D(_BasaltNormalTex); SAMPLER(sampler_BasaltNormalTex);
            TEXTURE2D(_CrackTex);        SAMPLER(sampler_CrackTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _StoneColor;
                half4 _BronzeTint;
                half4 _CrackColor;
                float _TriplanarScale;
                float _CrackSharpness;
                float _CrackIntensity;
                float4 _ImpactWorldPos;
                float _ImpactGlow;
                float _Fade;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = normalize(nrm.normalWS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(GetWorldSpaceViewDir(IN.positionWS));

                // World-space triplanar weights so zero UV seams on any SkinnedMeshRenderer
                float3 w = pow(abs(nWS), 4.0);
                w /= max(dot(w, float3(1.0, 1.0, 1.0)), 1e-4);

                float3 p = IN.positionWS * _TriplanarScale;
                float2 uvX = p.zy;
                float2 uvY = p.xz;
                float2 uvZ = p.xy;

                half3 bnX = SAMPLE_TEXTURE2D(_BasaltNormalTex, sampler_BasaltNormalTex, uvX).rgb * 2.0 - 1.0;
                half3 bnY = SAMPLE_TEXTURE2D(_BasaltNormalTex, sampler_BasaltNormalTex, uvY).rgb * 2.0 - 1.0;
                half3 bnZ = SAMPLE_TEXTURE2D(_BasaltNormalTex, sampler_BasaltNormalTex, uvZ).rgb * 2.0 - 1.0;
                half3 rockN = normalize(nWS + (bnX * w.x + bnY * w.y + bnZ * w.z) * 0.55);

                half cX = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, uvX * 0.82).r;
                half cY = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, uvY * 0.82).r;
                half cZ = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, uvZ * 0.82).r;
                half ridge = cX * w.x + cY * w.y + cZ * w.z;

                // Secondary angular cellular fracture from normal slope
                half cellEdge = saturate(length(bnX.xy * w.x + bnY.xy * w.y + bnZ.xy * w.z));
                half crackSignal = saturate(max(1.0 - ridge, cellEdge * 0.85));
                half crackLine = pow(crackSignal, _CrackSharpness);

                // Subtle basalt surface variation
                half rockVar = saturate(0.75 + 0.45 * ridge);
                half3 albedo = _StoneColor.rgb * rockVar;

                // Directional overcast sunlight + ambient hemisphere SH
                Light mainLight = GetMainLight();
                half ndotl = saturate(dot(rockN, mainLight.direction));
                half3 ambient = SampleSH(rockN) * 0.72;
                half3 diffuse = albedo * (mainLight.color * ndotl * 0.85 + ambient);

                // Hammered dark bronze micro-specular & grazing edge
                half3 hVec = normalize(mainLight.direction + vWS);
                half spec = pow(saturate(dot(rockN, hVec)), 28.0) * 0.35;
                half fres = pow(1.0 - saturate(dot(rockN, vWS)), 3.2);
                half3 metalHighlight = _BronzeTint.rgb * (spec + fres * 0.28);

                // Localized hot glow near parry contact point
                float distToImpact = distance(IN.positionWS, _ImpactWorldPos.xyz);
                half impactMask = saturate(1.0 - distToImpact * 0.95) * _ImpactGlow;
                half pulse = 0.86 + 0.14 * sin(_Time.y * 8.0 + IN.positionWS.y * 5.0);

                // Restrained molten-gold internal crack veins (never neon full-body)
                half3 molten = _CrackColor.rgb * crackLine * (_CrackIntensity * (0.65 + impactMask * 1.15) * pulse * _Fade);
                // Faint warm bronze scatter right near contact point
                half3 impactBounce = half3(0.45, 0.22, 0.06) * impactMask * (0.35 + 0.65 * fres) * _Fade;

                half3 finalCol = diffuse + metalHighlight + molten + impactBounce;
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVert
            #pragma fragment DepthOnlyFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _StoneColor;
                half4 _BronzeTint;
                half4 _CrackColor;
                float _TriplanarScale;
                float _CrackSharpness;
                float _CrackIntensity;
                float4 _ImpactWorldPos;
                float _ImpactGlow;
                float _Fade;
            CBUFFER_END

            struct DepthAttributes { float4 positionOS : POSITION; };
            struct DepthVaryings   { float4 positionCS : SV_POSITION; };

            DepthVaryings DepthOnlyVert(DepthAttributes IN)
            {
                DepthVaryings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half DepthOnlyFrag(DepthVaryings IN) : SV_Target
            {
                return IN.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
