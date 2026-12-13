Shader "Zaomeng/UI3A/FrostedPaperPanel"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Panel Ink Tint", Color) = (0.032, 0.044, 0.050, 0.84)
        _PaperTex ("Xuan Paper Fiber", 2D) = "white" {}
        _NoiseTex ("Ink Cloud Noise", 2D) = "gray" {}
        _PaperScale ("Paper Tile Scale", Float) = 3.0
        _PaperStrength ("Paper Fiber Visibility", Range(0, 1)) = 0.16
        _EdgeSoftnessX ("Horizontal Feather", Range(0.01, 0.45)) = 0.16
        _EdgeSoftnessY ("Vertical Feather", Range(0.01, 0.45)) = 0.18
        _BorderColor ("Gold Hairline Border", Color) = (0.78, 0.66, 0.40, 0.36)
        _BorderWidth ("Top/Bottom Hairline Width", Range(0.0, 0.06)) = 0.016
        _DustStrength ("Subtle Gold Dust Shimmer", Range(0, 0.4)) = 0.08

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
            Name "UI3A_FrostedPaperPanel"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_PaperTex); SAMPLER(sampler_PaperTex);
            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _PaperTex_ST;
                float4 _NoiseTex_ST;
                half4 _Color;
                half4 _BorderColor;
                float _PaperScale;
                float _PaperStrength;
                float _EdgeSoftnessX;
                float _EdgeSoftnessY;
                float _BorderWidth;
                float _DustStrength;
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
                float4 worldPos   : TEXCOORD1;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.worldPos = IN.positionOS;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 baseTex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) + _TextureSampleAdd;
                half4 paper = SAMPLE_TEXTURE2D(_PaperTex, sampler_PaperTex, IN.uv * _PaperScale);
                half4 cloud = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 1.4 + float2(_Time.y * 0.012, 0.0));

                // Organic soft feathered edge so the panel melts gently into the 3D Nine Heavens world
                float fx = smoothstep(0.0, max(0.005, _EdgeSoftnessX), IN.uv.x) * smoothstep(0.0, max(0.005, _EdgeSoftnessX), 1.0 - IN.uv.x);
                float fy = smoothstep(0.0, max(0.005, _EdgeSoftnessY), IN.uv.y) * smoothstep(0.0, max(0.005, _EdgeSoftnessY), 1.0 - IN.uv.y);
                float edgeMask = saturate(fx * fy * (0.86 + 0.24 * cloud.r));

                // Top & bottom subtle faded gold hairline
                float centerFadeX = smoothstep(0.04, 0.28, IN.uv.x) * smoothstep(0.04, 0.28, 1.0 - IN.uv.x);
                float topLine = smoothstep(_BorderWidth, 0.0, abs(IN.uv.y - (1.0 - _BorderWidth * 1.6)));
                float botLine = smoothstep(_BorderWidth, 0.0, abs(IN.uv.y - (_BorderWidth * 1.6)));
                float borderMask = saturate((topLine + botLine) * centerFadeX) * step(0.001, _BorderWidth);

                // Subtle gold-flake dust
                float dust = smoothstep(0.76, 0.96, cloud.b) * _DustStrength * (0.7 + 0.3 * sin(_Time.y * 2.1 + IN.uv.x * 12.0));

                half3 paperMod = lerp(half3(1.0, 1.0, 1.0), paper.rgb * 1.15, _PaperStrength);
                half3 rgb = baseTex.rgb * IN.color.rgb * paperMod;
                rgb += _BorderColor.rgb * dust;
                rgb = lerp(rgb, _BorderColor.rgb, saturate(borderMask * _BorderColor.a));

                half alpha = baseTex.a * IN.color.a * max(edgeMask, borderMask * _BorderColor.a * 0.85);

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
