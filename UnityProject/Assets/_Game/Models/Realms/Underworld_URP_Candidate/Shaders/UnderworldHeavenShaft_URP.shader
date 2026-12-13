Shader "Zaomeng/Underworld/HeavenShaft_URP"
{
    Properties
    {
        _Color("Shaft Tint", Color) = (1.0, 0.92, 0.74, 0.38)
        _Veil("Gate Veil", Float) = 0
        _Power("Strength", Range(0, 3)) = 1.55
        _EdgePower("Center Focus", Range(0.2, 4)) = 0.85
        _NoiseScale("Noise Scale", Float) = 0.85
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "HeavenShaftURP"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Veil;
                float _Power;
                float _EdgePower;
                float _NoiseScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 normWS     : TEXCOORD1;
                float3 posOS      : TEXCOORD2;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vp.positionCS;
                OUT.posWS = vp.positionWS;
                OUT.normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.posOS = IN.positionOS.xyz;
                return OUT;
            }

            float hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x),
                            lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), f.x), f.y);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                if (_Veil > 0.5)
                {
                    float r = length(IN.posOS.xy * 2.0);
                    float fade = 1.0 - smoothstep(0.08, 0.98, r);
                    float dust = noise2(IN.posOS.xy * 6.0 + _Time.y * 0.025);
                    float a = fade * _Color.a * (0.72 + 0.28 * dust);
                    return half4(_Color.rgb * a, a);
                }
                float3 vd = normalize(GetCameraPositionWS() - IN.posWS);
                float facing = pow(saturate(abs(dot(normalize(IN.normWS), vd))), _EdgePower);
                float h = max(abs(IN.posOS.y), abs(IN.posOS.z));
                float h01 = saturate(h / 9.6);
                float vFade = smoothstep(0.0, 0.24, h01) * smoothstep(1.0, 0.58, h01);
                float halfW = lerp(3.1, 1.55, h01);
                float xFade = smoothstep(0.95, 0.10, abs(IN.posOS.x) / max(halfW, 0.2));
                float n = noise2(float2(IN.posOS.x * 1.4, h * 0.28) * _NoiseScale + float2(0.0, -_Time.y * 0.08)) * 0.62
                        + noise2(float2(IN.posOS.x * 3.8, h * 0.72) * _NoiseScale + float2(_Time.y * 0.04, _Time.y * 0.05)) * 0.38;
                float a = _Color.a * _Power * facing * vFade * xFade * (0.45 + 0.75 * n);
                return half4(_Color.rgb * a, a);
            }
            ENDHLSL
        }
    }
}
