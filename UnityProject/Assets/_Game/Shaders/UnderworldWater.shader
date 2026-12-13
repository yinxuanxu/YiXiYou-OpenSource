Shader "Zaomeng/Underworld Water"
{
    Properties
    {
        _Color ("Deep river tint", Color) = (0.012, 0.030, 0.040, 1)
        _ShallowColor ("Shallow jade tint", Color) = (0.055, 0.16, 0.18, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        ZWrite On
        Blend Off
        Pass
        {
            Name "UnderworldWaterURPFallback"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _ShallowColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; float fogFactor : TEXCOORD1; };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vp.positionCS;
                OUT.posWS = vp.positionWS;
                OUT.fogFactor = ComputeFogFactor(vp.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.posWS.xz;
                float a = sin(p.x * 2.4 + p.y * 1.9 - _Time.y * 0.85);
                float b = cos(p.x * 1.6 - p.y * 3.1 + _Time.y * 1.15);
                float3 N = normalize(float3(0.18 * a, 1.0, 0.18 * b));
                float3 V = normalize(GetCameraPositionWS() - IN.posWS);
                float fres = 0.04 + 0.96 * pow(1.0 - saturate(dot(N, V)), 4.0);
                float3 refl = GlossyEnvironmentReflection(reflect(-V, N), IN.posWS, 0.08, 1.0);
                float3 col = lerp(_Color.rgb, max(refl, _ShallowColor.rgb * 0.7), fres);
                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
