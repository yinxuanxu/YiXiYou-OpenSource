Shader "Zaomeng/VFX3A/DistortionShockwave"
{
    Properties
    {
        _NoiseTex ("Curl Noise Atlas (BA=CurlXY)", 2D) = "gray" {}
        [HDR] _RimColor ("HDR Fresnel Rim Color", Color) = (2.8, 1.8, 0.75, 1)
        _DistortStrength ("Screen Refraction Strength", Range(0, 0.12)) = 0.042
        _FresnelPower ("Fresnel Power", Range(0.5, 8.0)) = 2.6
        _ScrollSpeed ("Noise Scroll XY", Vector) = (0.35, -0.55, 0, 0)
        _Opacity ("Master Opacity", Range(0, 1)) = 1.0
        _SoftFade ("Depth Soft Fade (m)", Range(0.05, 4.0)) = 0.65
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+20"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "DistortionShockwave"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _NoiseTex_ST;
                half4 _RimColor;
                float _DistortStrength;
                float _FresnelPower;
                float4 _ScrollSpeed;
                float _Opacity;
                float _SoftFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                float4 screenPos : TEXCOORD3;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _NoiseTex);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(pos.positionWS);
                OUT.screenPos = ComputeScreenPos(pos.positionCS);
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);

                // Depth Soft Fade (zero harsh clipping against stairs/walls)
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfEyeZ = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                float depthFade = saturate((sceneEyeZ - surfEyeZ) / max(0.05, _SoftFade));

                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(IN.viewDirWS);
                float ndotv = abs(dot(nWS, vWS));
                float fresnel = pow(saturate(1.0 - ndotv), _FresnelPower);

                // Dual-scrolling curl distortion from NoiseFlow BA channels
                float2 uvA = IN.uv * 1.6 + _ScrollSpeed.xy * _Time.y;
                float2 uvB = IN.uv * 2.7 - _ScrollSpeed.yx * (_Time.y * 0.72);
                half4 nA = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvA);
                half4 nB = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, uvB);
                float2 curl = ((nA.ba - 0.5) + (nB.ba - 0.5) * 0.65);

                float mask = saturate(IN.color.a * _Opacity * depthFade);
                float2 refrUV = clamp(screenUV + curl * _DistortStrength * (0.35 + fresnel * 1.4) * mask, 0.002, 0.998);
                half3 refractedScene = SampleSceneColor(refrUV);

                // Subtle HDR Fresnel shock rim layered over real refracted scene
                half3 rimGlow = _RimColor.rgb * (fresnel * (0.55 + nA.r * 0.85)) * IN.color.rgb;
                half3 finalRgb = refractedScene + rimGlow * mask;
                half finalAlpha = saturate(mask * (0.72 + fresnel * 0.28));
                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
