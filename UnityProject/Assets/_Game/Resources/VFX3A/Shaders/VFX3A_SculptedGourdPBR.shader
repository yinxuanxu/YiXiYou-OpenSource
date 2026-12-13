Shader "Custom/VFX3A/SculptedGourdPBR"
{
    Properties
    {
        _NoiseTex ("Patina & Micro-Scratch Noise", 2D) = "gray" {}
        _LacquerColor ("Aged Oxblood Lacquer", Color) = (0.21, 0.042, 0.032, 1.0)
        _BronzeColor ("Oxidized Antique Bronze", Color) = (0.26, 0.21, 0.15, 1.0)
        _CordColor ("Weathered Hemp Cord", Color) = (0.16, 0.14, 0.11, 1.0)
        [HDR] _RimColor ("Subtle Bronze Rim Sheen", Color) = (0.55, 0.44, 0.28, 1.0)
        _Smoothness ("Lacquer Satin Smoothness", Range(0.1, 0.85)) = 0.44
        _SpiritPulse ("Mouth Faint Warmth", Range(0.0, 1.0)) = 0.25
        _Fade ("Materialize Alpha", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags { "Queue"="Geometry+5" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Cull Back
        ZWrite On

        Pass
        {
            Name "AntiqueGourdLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float2 uv         : TEXCOORD2;
                float4 color      : COLOR;
            };

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _LacquerColor;
                half4 _BronzeColor;
                half4 _CordColor;
                half4 _RimColor;
                float _Smoothness;
                float _SpiritPulse;
                float _Fade;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS = normalize(nrm.normalWS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                // Vertex color encodes part type: R=1 bronze collar/stopper, G=1 hemp cord, B=0 oxblood lacquer
                half isBronze = saturate(IN.color.r);
                half isCord   = saturate(IN.color.g);

                // Subtle aged patina and micro-scratch variation
                half4 patina = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv * 4.5);
                half scratch = smoothstep(0.65, 0.92, patina.g) * 0.14;

                // Waist engraved bronze band fallback via UV.y as well as vertex color
                half waistBand = smoothstep(0.45, 0.48, IN.uv.y) * (1.0 - smoothstep(0.55, 0.58, IN.uv.y));
                half lipBand = smoothstep(0.90, 0.94, IN.uv.y);
                half bronzeMask = saturate(max(isBronze, max(waistBand, lipBand)));

                half3 lacquer = _LacquerColor.rgb * (0.78 + 0.36 * patina.r) + half3(0.06, 0.04, 0.03) * scratch;
                half3 bronze = _BronzeColor.rgb * (0.72 + 0.42 * patina.r);
                half3 albedo = lerp(lacquer, bronze, bronzeMask);
                albedo = lerp(albedo, _CordColor.rgb * (0.8 + 0.35 * patina.g), isCord);

                // Grounded overcast Zhangjiajie lighting (NO bright plastic neon!)
                float3 nWS = normalize(IN.normalWS);
                float3 vWS = normalize(GetWorldSpaceViewDir(IN.positionWS));
                Light mainLight = GetMainLight();

                half ndotl = saturate(dot(nWS, mainLight.direction));
                half3 ambient = SampleSH(nWS) * 0.78;
                half3 diffuse = albedo * (mainLight.color * ndotl * 0.82 + ambient);

                // Satin lacquer / tarnished bronze specular
                float3 hVec = normalize(mainLight.direction + vWS);
                half smoothVal = lerp(_Smoothness, 0.34, bronzeMask);
                smoothVal = lerp(smoothVal, 0.12, isCord);
                half specPow = lerp(12.0, 72.0, smoothVal);
                half spec = pow(saturate(dot(nWS, hVec)), specPow) * lerp(0.18, 0.42, bronzeMask) * (1.0 - isCord * 0.85);
                half3 specCol = lerp(half3(0.32, 0.28, 0.25), _BronzeColor.rgb * 1.4, bronzeMask) * mainLight.color * spec;

                // Whisper-subtle overcast rim & faint warmth right inside the uncorked mouth
                half fres = pow(1.0 - saturate(dot(nWS, vWS)), 3.6);
                half3 rim = _RimColor.rgb * fres * 0.24 * (1.0 - isCord * 0.7);
                half mouthWarm = smoothstep(0.91, 0.99, IN.uv.y) * _SpiritPulse * 0.32;
                half3 mouthGlow = half3(0.55, 0.42, 0.22) * mouthWarm;

                half3 col = (diffuse + specCol + rim + mouthGlow) * saturate(_Fade);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVert
            #pragma fragment DepthOnlyFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LacquerColor;
                half4 _BronzeColor;
                half4 _CordColor;
                half4 _RimColor;
                float _Smoothness;
                float _SpiritPulse;
                float _Fade;
            CBUFFER_END

            struct DepthAttributes { float4 positionOS : POSITION; };
            struct DepthVaryings   { float4 positionCS : SV_POSITION; };

            DepthVaryings DepthOnlyVert(DepthAttributes IN)
            {
                DepthVaryings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }

            half DepthOnlyFrag(DepthVaryings IN) : SV_Target
            {
                return IN.positionCS.z;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
