Shader "Zaomeng/UI3A/InkWashDissolve"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _NoiseTex ("Ink Wash Noise (R=FBM, G=Ridge, A=Radial)", 2D) = "gray" {}
        _PaperTex ("Xuan Paper Fiber", 2D) = "white" {}
        _InkProgress ("Ink Spread Progress", Range(0, 1)) = 1.0
        _EdgeWidth ("Wet Ink Rim Width", Range(0.01, 0.35)) = 0.14
        _EdgeColor ("Wet Ink Rim Color", Color) = (0.78, 0.64, 0.34, 0.92)
        _PaperStrength ("Xuan Paper Grain Strength", Range(0, 1)) = 0.24
        _InkBleedWarp ("Organic Ink Bleed Warp", Range(0, 0.12)) = 0.025
        _RadialBias ("Center-Outward Radial Bias", Range(0, 1)) = 0.58

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "UI3A_InkWashDissolve"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
            TEXTURE2D(_PaperTex); SAMPLER(sampler_PaperTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _NoiseTex_ST;
                float4 _PaperTex_ST;
                half4 _Color;
                half4 _EdgeColor;
                float _InkProgress;
                float _EdgeWidth;
                float _PaperStrength;
                float _InkBleedWarp;
                float _RadialBias;
                float4 _ClipRect;
                half4 _TextureSampleAdd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
                float2 uvNoise    : TEXCOORD1;
                float2 uvPaper    : TEXCOORD2;
                float4 worldPos   : TEXCOORD3;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.worldPos = IN.positionOS;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.uvNoise = TRANSFORM_TEX(IN.uv, _NoiseTex);
                OUT.uvPaper = TRANSFORM_TEX(IN.uv, _PaperTex);
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 noise = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uvNoise);
                float2 warp = (noise.rg - 0.5) * _InkBleedWarp * (1.2 - _InkProgress * 0.6);
                half4 baseTex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv + warp) + _TextureSampleAdd;
                half4 paper = SAMPLE_TEXTURE2D(_PaperTex, sampler_PaperTex, IN.uvPaper * 2.4);

                // Center-outward ink spread distance blended with organic FBM noise
                float2 centered = (IN.uv - 0.5) * 2.0;
                float radialDist = saturate(length(centered * float2(0.88, 1.05)) * 0.72);
                float organicField = lerp(noise.r * 0.72 + noise.g * 0.28, radialDist * 0.65 + noise.r * 0.35, _RadialBias);

                float threshold = lerp(-0.18, 1.18, saturate(_InkProgress));
                float diff = threshold - organicField;

                float inkMask = smoothstep(0.0, 0.14, diff);
                float wetRim = smoothstep(0.0, _EdgeWidth, diff) * (1.0 - smoothstep(_EdgeWidth * 0.42, _EdgeWidth * 1.35, diff));
                wetRim *= saturate(_InkProgress * 3.5) * (1.0 - smoothstep(0.92, 1.0, _InkProgress));

                half3 paperTint = lerp(half3(1.0, 1.0, 1.0), paper.rgb * 1.08, _PaperStrength);
                half3 rgb = baseTex.rgb * IN.color.rgb * paperTint;
                rgb = lerp(rgb, _EdgeColor.rgb, saturate(wetRim * _EdgeColor.a * 0.75));
                half alpha = baseTex.a * IN.color.a * inkMask;

                #ifdef UNITY_UI_CLIP_RECT
                float2 inside = step(_ClipRect.xy, IN.worldPos.xy) * step(IN.worldPos.xy, _ClipRect.zw);
                alpha *= inside.x * inside.y;
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001);
                #endif

                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
