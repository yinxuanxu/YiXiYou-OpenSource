Shader "Zaomeng/NineHeaven/GodRay_URP"
{
    Properties
    {
        [HDR] _Color ("Sunbeam Tint", Color) = (1.05, 0.96, 0.78, 0.24)
        _SoftEdge ("Edge Feather", Range(0.5, 4.0)) = 1.8
        _DustScale ("Drifting Dust Scale", Range(0.5, 8.0)) = 2.6
        _Intensity ("Beam Strength", Range(0.0, 2.5)) = 1.0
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
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "GodRayURP"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                half _SoftEdge;
                float _DustScale;
                half _Intensity;
            CBUFFER_END

            float  _NH_TOD_Active;
            float  _NH_TOD_NightAmount;
            float4 _NH_TOD_SunCol;
            float4 _NH_TOD_MoonCol;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 posWS      : TEXCOORD0;
                float3 normWS     : TEXCOORD1;
                float2 uv         : TEXCOORD2;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vp = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vp.positionCS;
                OUT.posWS = vp.positionWS;
                OUT.normWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                return OUT;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                float3 V = normalize(GetCameraPositionWS() - IN.posWS);
                float facing = pow(saturate(abs(dot(normalize(IN.normWS), V))), 1.15);
                // Smooth tapered shaft: soft feathering across X and along Y (brighter near canopy/clouds, dissolving gracefully toward ground)
                float halfW = lerp(0.50, 0.28, IN.uv.y);
                float xFade = pow(saturate(1.0 - abs(IN.uv.x - 0.5) / max(0.05, halfW)), _SoftEdge);
                float yFade = smoothstep(0.0, 0.34, IN.uv.y) * smoothstep(1.0, 0.68, IN.uv.y);
                float streak = 0.62 + 0.38 * Noise(float2(IN.uv.x * 5.2, IN.uv.y * 1.4 - _Time.y * 0.04) * _DustScale);
                float dust = 0.78 + 0.22 * Noise(IN.uv * 11.0 + float2(_Time.y * 0.03, -_Time.y * 0.05));
                float a = _Color.a * _Intensity * facing * xFade * yFade * streak * dust;
                float3 beamCol = _Color.rgb;
                float todW = saturate(_NH_TOD_Active);
                if (todW > 0.001)
                {
                    float nAmt = saturate(_NH_TOD_NightAmount);
                    float3 todBeam = lerp(_NH_TOD_SunCol.rgb * 0.85, _NH_TOD_MoonCol.rgb * 0.65, nAmt);
                    beamCol = lerp(beamCol, todBeam, todW);
                    a *= lerp(1.0, lerp(1.0, 0.18, nAmt), todW);
                }
                return half4(beamCol * a, a);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
