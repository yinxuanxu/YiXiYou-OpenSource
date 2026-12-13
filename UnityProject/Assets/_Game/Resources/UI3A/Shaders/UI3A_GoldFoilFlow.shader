Shader "Zaomeng/UI3A/GoldFoilFlow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Base Gold Tint", Color) = (0.94, 0.78, 0.38, 1)
        _GoldTex ("Hammered Gold Foil Grain", 2D) = "white" {}
        _ShimmerColor ("Flow Highlight Color", Color) = (1.0, 0.94, 0.68, 1)
        _FlowSpeed ("Shimmer Flow Speed", Float) = 0.55
        _FlowWidth ("Shimmer Band Width", Range(0.04, 0.5)) = 0.18
        _FlowIntensity ("Shimmer Intensity", Range(0, 2.5)) = 0.85
        _ChargeLevel ("Charge Tier Level (0..1)", Range(0, 1)) = 0.0
        _PulseSpeed ("Breath Pulse Speed", Float) = 3.2
        _PulseStrength ("Breath Pulse Strength", Range(0, 0.6)) = 0.14
        _FoilStrength ("Gold Foil Grain Strength", Range(0, 1)) = 0.42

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
            Name "UI3A_GoldFoilFlow"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_GoldTex); SAMPLER(sampler_GoldTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _GoldTex_ST;
                half4 _Color;
                half4 _ShimmerColor;
                float _FlowSpeed;
                float _FlowWidth;
                float _FlowIntensity;
                float _ChargeLevel;
                float _PulseSpeed;
                float _PulseStrength;
                float _FoilStrength;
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
                float2 uvGold     : TEXCOORD1;
                float4 worldPos   : TEXCOORD2;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.worldPos = IN.positionOS;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.uvGold = TRANSFORM_TEX(IN.uv, _GoldTex);
                OUT.color = IN.color * _Color;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 baseTex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) + _TextureSampleAdd;
                half4 goldGrain = SAMPLE_TEXTURE2D(_GoldTex, sampler_GoldTex, IN.uvGold * 2.0);

                // Diagonal flowing specular band across engraved gold surfaces
                float t = _Time.y;
                float speedMul = 1.0 + _ChargeLevel * 1.45;
                float sweepPos = frac(t * _FlowSpeed * speedMul * 0.35) * 2.2 - 0.6;
                float diag = IN.uv.x * 0.82 + IN.uv.y * 0.32;
                float band = exp(-pow((diag - sweepPos) / max(0.02, _FlowWidth), 2.0));

                // Breathing charge pulse
                float pulse = 0.5 + 0.5 * sin(t * _PulseSpeed * (1.0 + _ChargeLevel * 1.2));
                float pulseGain = 1.0 + pulse * _PulseStrength * (0.45 + _ChargeLevel * 1.35);

                half3 foil = lerp(half3(1.0, 1.0, 1.0), goldGrain.rgb * 1.22, _FoilStrength);
                half3 rgb = baseTex.rgb * IN.color.rgb * foil * pulseGain;
                rgb += _ShimmerColor.rgb * band * _FlowIntensity * (0.55 + _ChargeLevel * 0.95) * (0.65 + 0.35 * goldGrain.r);

                half alpha = baseTex.a * IN.color.a;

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
