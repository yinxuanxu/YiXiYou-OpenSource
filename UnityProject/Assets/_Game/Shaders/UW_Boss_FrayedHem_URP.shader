Shader "Zaomeng/Underworld/BossFrayedHem_URP"
{
    Properties
    {
        _BaseMap ("Frayed Hem RGBA", 2D) = "white" {}
        _TopColor ("Upper Robe Matched Charcoal", Color) = (0.042, 0.046, 0.046, 1.0)
        _BottomWetColor ("Bottom Damp Mud Grime", Color) = (0.016, 0.019, 0.020, 1.0)
        _Cutoff ("Alpha Clip Cutoff", Range(0.10, 0.80)) = 0.36
        _AmbientScale ("Matched CharAAA Ambient", Range(0.05, 1.0)) = 0.34
        _RimColor ("Subtle Cool Rim", Color) = (0.12, 0.19, 0.19, 1.0)
        _RimStrength ("Rim Strength", Range(0.0, 1.0)) = 0.14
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
            Name "FrayedHemForward"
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
                half4 _TopColor;
                half4 _BottomWetColor;
                float _Cutoff;
                float _AmbientScale;
                half4 _RimColor;
                float _RimStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 posWS      : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vp.positionCS;
                OUT.posWS      = vp.positionWS;
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv         = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogFactor  = ComputeFogFactor(vp.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                clip(tex.a - _Cutoff);

                float3 N = normalize(IN.normalWS) * (isFrontFace ? 1.0 : -1.0);
                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));

                // V=1 upper attachment -> V=0 bottom frayed tip (gets DARKER & DAMPER near wet basalt floor -> ZERO bright grey lower band!)
                float vGrad = saturate(IN.uv.y);
                float weaveVar = 0.72 + 0.52 * saturate(dot(tex.rgb, half3(0.33, 0.34, 0.33)) * 12.0);
                half3 albedo = lerp(_BottomWetColor.rgb, _TopColor.rgb, smoothstep(0.08, 0.85, vGrad)) * weaveVar;
                // Natural crevice darkening along upper robe transition + heavy moisture soak at ragged bottom tips
                float dampAO = lerp(0.55, 0.92, smoothstep(0.05, 0.78, vGrad));
                half3 lit = SampleSH(N) * albedo * _AmbientScale * dampAO;

                Light mainLt = GetMainLight(TransformWorldToShadowCoord(IN.posWS));
                half NdotL = saturate(dot(N, mainLt.direction));
                lit += albedo * mainLt.color * (mainLt.distanceAttenuation * mainLt.shadowAttenuation * NdotL) * dampAO;

                #ifdef _ADDITIONAL_LIGHTS
                uint cnt = GetAdditionalLightsCount();
                for (uint i = 0u; i < cnt; i++)
                {
                    Light addLt = GetAdditionalLight(i, IN.posWS);
                    // Soft radiance compression matches CharAAA_URP so local floor lights never blow hem into flat orange/grey!
                    half3 rawR = addLt.color * addLt.distanceAttenuation;
                    half3 rad = rawR / (1.0 + rawR * 0.65);
                    half nl = saturate(dot(N, addLt.direction));
                    lit += albedo * rad * nl * dampAO;
                }
                #endif

                half fres = pow(1.0 - saturate(dot(N, V)), 3.2);
                lit += _RimColor.rgb * fres * _RimStrength * smoothstep(0.10, 0.85, vGrad);
                lit = MixFog(lit, IN.fogFactor);
                return half4(lit, 1.0);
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
            #pragma vertex vertS
            #pragma fragment fragS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _TopColor;
                half4 _BottomWetColor;
                float _Cutoff;
                float _AmbientScale;
                half4 _RimColor;
                float _RimStrength;
            CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vertS(A IN) { V o; o.pos = TransformObjectToHClip(IN.pos.xyz); o.uv = TRANSFORM_TEX(IN.uv, _BaseMap); return o; }
            half4 fragS(V IN) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
    FallBack Off
}
