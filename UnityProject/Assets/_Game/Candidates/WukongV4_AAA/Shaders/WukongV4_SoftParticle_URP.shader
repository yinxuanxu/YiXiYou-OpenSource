Shader "Zaomeng/WukongV4/SoftParticle_URP"
{
    Properties
    {
        _AddMode ("Additive (0=AlphaSmoke, 1=AdditiveGlow)", Float) = 0.0
        _Intensity ("Intensity", Range(0.1, 4.0)) = 1.0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("SrcBlend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("DstBlend", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+55"
            "IgnoreProjector" = "True"
        }
        LOD 100
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend [_SrcBlend] [_DstBlend]

        Pass
        {
            Name "SoftRadialParticle"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _AddMode;
                half _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                half   fogFactor  : TEXCOORD1;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(OUT.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Guaranteed pure circular soft radial gaussian falloff -> 100% ZERO square quad corners!
                float2 d = IN.uv * 2.0 - 1.0;
                float r2 = dot(d, d);
                if (r2 >= 0.96) discard;
                float r = sqrt(r2);
                float edge = smoothstep(0.96, 0.35, r);
                float gauss = exp(-r2 * lerp(3.4, 5.2, _AddMode));
                half radialA = (half)(edge * gauss);
                half alpha = radialA * IN.color.a;
                if (alpha <= 0.005h) discard;
                half3 col = IN.color.rgb * _Intensity;
                col = MixFog(col, IN.fogFactor);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
