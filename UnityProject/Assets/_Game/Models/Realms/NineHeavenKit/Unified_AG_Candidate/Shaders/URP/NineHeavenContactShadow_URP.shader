Shader "Zaomeng/NineHeaven/ContactShadow_URP"
{
    Properties
    {
        _Color ("Shadow Tint", Color) = (0.012, 0.015, 0.022, 1.0)
        _Intensity ("Shadow Opacity", Range(0.0, 1.0)) = 0.86
        _Falloff ("Radial Falloff Power", Range(1.5, 10.0)) = 4.6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-5" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "ContactShadowQuad"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _Falloff;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings   { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float2 d = IN.uv * 2.0 - 1.0;
                float r2 = dot(d, d);
                float edge = smoothstep(1.0, 0.18, sqrt(r2));
                float a = saturate(exp(-r2 * _Falloff) * edge * _Intensity);
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
