Shader "Zaomeng/Underworld/BossBrushBristle_URP"
{
    Properties
    {
        _BaseMap ("Bristle Hair RGBA", 2D) = "white" {}
        _RootInkColor ("Wet Jet-Black Ink Root", Color) = (0.022, 0.018, 0.020, 1.0)
        _TipCrimsonColor ("Saturated Wet Blood-Crimson Tip", Color) = (0.46, 0.042, 0.032, 1.0)
        _SpecColor ("Anisotropic Wet-Ink Crimson Sheen", Color) = (0.48, 0.12, 0.10, 1.0)
        _Cutoff ("Alpha Clip Cutoff", Range(0.05, 0.75)) = 0.24
        _CrimsonStart ("Crimson Saturation Start V", Range(0.10, 0.80)) = 0.36
        _SpecExp ("Kajiya-Kay Sheen Tightness", Range(8.0, 96.0)) = 38.0
        _SpecStrength ("Wet Ink Sheen Strength", Range(0.0, 1.2)) = 0.42
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
        }

        Pass
        {
            Name "BrushBristleForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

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
                half4 _RootInkColor;
                half4 _TipCrimsonColor;
                half4 _SpecColor;
                float _Cutoff;
                float _CrimsonStart;
                float _SpecExp;
                float _SpecStrength;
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
                float3 bitangentWS: TEXCOORD3;
                float  fogFactor  : TEXCOORD4;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs vn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS  = vp.positionCS;
                OUT.posWS       = vp.positionWS;
                OUT.normalWS    = vn.normalWS;
                // Bitangent runs strictly along the bristle strand length (V axis!) for authentic Kajiya-Kay wet-hair highlights!
                OUT.bitangentWS = normalize(cross(vn.normalWS, vn.tangentWS) * IN.tangentOS.w);
                OUT.uv          = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor   = ComputeFogFactor(vp.positionCS.z);
                return OUT;
            }

            half EvalKajiyaSpec(float3 T, float3 H, float expVal)
            {
                float TdotH = dot(T, H);
                float sinTH = sqrt(max(0.0, 1.0 - TdotH * TdotH));
                float dirAtten = smoothstep(-1.0, 0.0, TdotH);
                return dirAtten * pow(sinTH, expVal);
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                float3 N = normalize(IN.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 T = normalize(IN.bitangentWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));

                // Saturated ink-black root -> lush wet oxblood-crimson calligraphic tip (NEVER washed-out silver-grey!)
                float tipMask = smoothstep(_CrimsonStart, 0.92, IN.uv.y);
                float strandLum = saturate(dot(tex.rgb, half3(0.45, 0.35, 0.20)) * 2.2 + 0.38);
                half3 albedo = lerp(_RootInkColor.rgb, _TipCrimsonColor.rgb, tipMask) * (0.62 + 0.58 * strandLum);
                // Keep real texture strand variation while clamping out any grey washout!
                albedo = lerp(albedo, tex.rgb * half3(1.15, 0.72, 0.68), 0.32);

                half3 specTint = lerp(half3(0.14, 0.14, 0.16), _SpecColor.rgb, tipMask);

                // Clamp direct lighting irradiance smoothly so close Rim/Key spots NEVER blow dark ink hair into silver-white!
                half3 totalLight = SampleSH(N) * albedo * 0.85;

                Light mainLt = GetMainLight();
                {
                    half NdotL = saturate(dot(N, mainLt.direction) * 0.65 + 0.35);
                    half3 rad = min(mainLt.color * mainLt.distanceAttenuation, half3(1.8, 1.8, 1.8));
                    float3 H = SafeNormalize(mainLt.direction + V);
                    half spec = EvalKajiyaSpec(T, H, _SpecExp) * _SpecStrength * (0.45 + 0.55 * tipMask);
                    totalLight += (albedo * NdotL + specTint * spec) * rad;
                }

                #ifdef _ADDITIONAL_LIGHTS
                uint cnt = GetAdditionalLightsCount();
                for (uint i = 0u; i < cnt; i++)
                {
                    Light lt = GetAdditionalLight(i, IN.posWS);
                    // Strictly compress extreme near-field spot radiance (prevents JadeRim from turning hair silver!)
                    half3 rawRad = lt.color * lt.distanceAttenuation;
                    half3 rad = rawRad / (1.0 + rawRad * 0.55);
                    half NdotL = saturate(dot(N, lt.direction) * 0.60 + 0.40);
                    float3 H = SafeNormalize(lt.direction + V);
                    half spec = EvalKajiyaSpec(T, H, _SpecExp) * _SpecStrength * (0.35 + 0.65 * tipMask);
                    totalLight += (albedo * NdotL + specTint * spec * 0.75) * rad;
                }
                #endif

                totalLight = MixFog(totalLight, IN.fogFactor);
                return half4(totalLight, 1.0);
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
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _RootInkColor;
                half4 _TipCrimsonColor;
                half4 _SpecColor;
                float _Cutoff;
                float _CrimsonStart;
                float _SpecExp;
                float _SpecStrength;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vertShadow(A IN) { V o; o.pos = TransformObjectToHClip(IN.pos.xyz); o.uv = TRANSFORM_TEX(IN.uv, _BaseMap); return o; }
            half4 fragShadow(V IN) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
