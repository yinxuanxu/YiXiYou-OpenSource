Shader "Zaomeng/VFX3A/FlipbookFluid"
{
    Properties
    {
        _MainTex ("8x8 Fluid Flipbook RGBA", 2D) = "white" {}
        _Mode ("Mode (0=FireEmber, 1=InkCloud)", Range(0, 1)) = 0
        _FPS ("Playback FPS", Range(4, 48)) = 26
        _TimeOffset ("Phase Offset", Float) = 0
        [HDR] _CoreColor ("HDR Hot Core / Lit Crest", Color) = (4.8, 3.1, 1.3, 1)
        [HDR] _MidColor ("Mid Ember / Cloud Body", Color) = (2.1, 0.52, 0.12, 1)
        _SmokeColor ("Dark Smoke / Cloud Shadow", Color) = (0.08, 0.07, 0.07, 1)
        _Opacity ("Master Opacity", Range(0, 1.5)) = 0.95
        _SoftFade ("Depth Soft Fade (m)", Range(0.05, 5.0)) = 0.75
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+12"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "FlipbookFluid"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float _FPS;
                float _TimeOffset;
                half4 _CoreColor;
                half4 _MidColor;
                half4 _SmokeColor;
                float _Opacity;
                float _SoftFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                half4 color : COLOR;
            };

            float2 FrameUV(float2 uv, float frameIdx)
            {
                float idx = fmod(floor(frameIdx), 64.0);
                float col = fmod(idx, 8.0);
                float row = floor(idx / 8.0);
                // Flip row so row 0 is top of PNG atlas
                return float2((col + uv.x) / 8.0, (7.0 - row + uv.y) / 8.0);
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = pos.positionCS;
                OUT.uv = IN.uv;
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

                // Smooth GPU frame-blending between frame N and N+1 (silky 60fps fluid)
                float rawFrame = max(0.0, _Time.y * _FPS + _TimeOffset);
                float f0 = floor(rawFrame);
                float f1 = f0 + 1.0;
                float blend = frac(rawFrame);

                half4 s0 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, FrameUV(IN.uv, f0));
                half4 s1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, FrameUV(IN.uv, f1));
                half4 s = lerp(s0, s1, blend);

                half3 rgb;
                if (_Mode < 0.5)
                {
                    // Fire / Ember ramp: charcoal smoke -> vermilion ember -> incandescent white-gold core
                    half3 smokeToMid = lerp(_SmokeColor.rgb, _MidColor.rgb, saturate(s.g * 1.25));
                    rgb = lerp(smokeToMid, _CoreColor.rgb, saturate(s.r * 1.15));
                }
                else
                {
                    // Volumetric 6-way style directional ink-cloud shading
                    Light mainLight = GetMainLight();
                    float sunTop = saturate(mainLight.direction.y * 0.5 + 0.55);
                    float litMask = saturate(s.r * sunTop + s.g * 0.42);
                    rgb = lerp(_SmokeColor.rgb, lerp(_MidColor.rgb, _CoreColor.rgb, litMask), saturate(0.35 + litMask * 0.75));
                }

                rgb *= IN.color.rgb;
                half alpha = saturate(s.a * IN.color.a * _Opacity * depthFade);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
