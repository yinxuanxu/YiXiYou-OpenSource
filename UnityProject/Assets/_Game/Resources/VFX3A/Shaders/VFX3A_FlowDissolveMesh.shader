Shader "Zaomeng/VFX3A/FlowDissolveMesh"
{
    Properties
    {
        _MainTex ("Pattern / Rune Mask RGBA", 2D) = "white" {}
        _NoiseTex ("NoiseFlow Atlas (R=FBM, G=Voronoi)", 2D) = "gray" {}
        [HDR] _MainColor ("HDR Main Color", Color) = (3.2, 2.0, 0.75, 1)
        [HDR] _EdgeColor ("HDR Dissolve Burn Edge", Color) = (5.0, 2.8, 0.95, 1)
        _ScrollSpeed ("Main UV Scroll XY + Noise Scroll ZW", Vector) = (0.0, -0.45, 0.18, -0.65)
        _Dissolve ("Dissolve Erosion", Range(0, 1.15)) = 0.08
        _EdgeWidth ("Burn Edge Width", Range(0.01, 0.35)) = 0.12
        _FresnelPower ("Fresnel Rim Power", Range(0.5, 6.0)) = 2.0
        _FresnelStrength ("Fresnel Rim Boost", Range(0, 3.0)) = 1.1
        _VoronoiMix ("Voronoi Crack Mix", Range(0, 1)) = 0.35
        _Opacity ("Master Opacity", Range(0, 1.5)) = 1.0
        _SoftFade ("Depth Soft Fade (m)", Range(0.05, 4.0)) = 0.55
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+15"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        Blend SrcAlpha One
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "FlowDissolveMesh"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                half4 _MainColor;
                half4 _EdgeColor;
                float4 _ScrollSpeed;
                float _Dissolve;
                float _EdgeWidth;
                float _FresnelPower;
                float _FresnelStrength;
                float _VoronoiMix;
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
                float2 uvMain : TEXCOORD0;
                float2 uvNoise : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 viewDirWS : TEXCOORD3;
                float4 screenPos : TEXCOORD4;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.uvMain = TRANSFORM_TEX(IN.uv, _MainTex) + _ScrollSpeed.xy * _Time.y;
                OUT.uvNoise = TRANSFORM_TEX(IN.uv, _NoiseTex) + _ScrollSpeed.zw * _Time.y;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.viewDirWS = GetWorldSpaceNormalizeViewDir(pos.positionWS);
                OUT.screenPos = ComputeScreenPos(pos.positionCS);
                OUT.color = IN.color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 screenUV = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneEyeZ = LinearEyeDepth(rawDepth, _ZBufferParams);
                float surfEyeZ = LinearEyeDepth(IN.positionCS.z, _ZBufferParams);
                float depthFade = saturate((sceneEyeZ - surfEyeZ) / max(0.05, _SoftFade));

                half4 noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uvNoise);
                float2 warpedUV = IN.uvMain + (noise.ba - 0.5) * 0.06;
                half4 mainSample = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, warpedUV);

                float nVal = lerp(noise.r, noise.g, _VoronoiMix);
                float alphaMask = mainSample.a * IN.color.a;
                float dissolveDiff = (nVal * 0.72 + alphaMask * 0.45) - _Dissolve;
                float bodyCut = smoothstep(0.0, 0.08, dissolveDiff);
                float edgeGlow = smoothstep(0.0, _EdgeWidth, dissolveDiff) * (1.0 - smoothstep(_EdgeWidth * 0.45, _EdgeWidth * 1.4, dissolveDiff));

                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(IN.viewDirWS);
                float fresnel = pow(saturate(1.0 - abs(dot(nWS, vWS))), _FresnelPower) * _FresnelStrength;

                half3 col = _MainColor.rgb * mainSample.rgb * IN.color.rgb * (0.75 + fresnel);
                col += _EdgeColor.rgb * edgeGlow * 1.6;
                half finalAlpha = saturate(alphaMask * bodyCut * _Opacity * depthFade);
                return half4(col * finalAlpha, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
