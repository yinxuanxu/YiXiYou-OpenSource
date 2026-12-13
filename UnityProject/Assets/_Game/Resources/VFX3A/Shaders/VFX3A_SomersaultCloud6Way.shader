Shader "Custom/VFX3A/SomersaultCloud6Way"
{
    Properties
    {
        _MainTex ("6-Way Pass A (+X, -X, +Y, Alpha)", 2D) = "white" {}
        _LightMapB ("6-Way Pass B (-Y, +Z, -Z, Thickness)", 2D) = "white" {}
        [HDR] _CrestColor ("Sunlit Champagne-Ivory Cumulus Crest", Color) = (1.32, 1.24, 1.06, 1.0)
        _MidColor ("Warm Antique Ochre-Taupe Cloud Body", Color) = (0.72, 0.64, 0.54, 1.0)
        _ShadowColor ("Deep Velvety Slate-Indigo Crevice Shadow", Color) = (0.14, 0.14, 0.19, 1.0)
        _SkyBounceColor ("Cool Storm-Sky Underside Bounce", Color) = (0.20, 0.28, 0.42, 1.0)
        [HDR] _GoldSSSColor ("Causal Sunlit-Core Golden Forward-SSS", Color) = (2.25, 1.42, 0.44, 1.0)
        _ScatterExtinction ("SSS Thickness Extinction", Range(0.8, 5.0)) = 2.40
        _GoldSSSStrength ("Backlit Golden SSS Strength", Range(0.0, 2.0)) = 0.34
        _BackScatterGain ("Backlit Silver-Lining Gain", Range(0.2, 2.5)) = 1.25
        _FootCorePosWS ("Rider Underfoot Golden Mie Core World Pos", Vector) = (0, -999, 0, 1)
        _FootCoreRadius ("Underfoot Golden Mie Scatter Radius (m)", Range(0.2, 8.0)) = 3.1
        _FootCoreIntensity ("Underfoot Golden Mie Scatter Gain", Range(0.0, 2.5)) = 0.78
        _Opacity ("Master Cloud Opacity", Range(0.0, 1.5)) = 0.94
        _SoftDepth ("Soft Scene Depth Fade (m)", Range(0.05, 2.5)) = 0.52
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+9"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        ZTest LEqual

        Pass
        {
            Name "SomersaultCloud6WayV15SeamlessProwMie"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex);   SAMPLER(sampler_MainTex);
            TEXTURE2D(_LightMapB); SAMPLER(sampler_LightMapB);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _CrestColor;
                half4 _MidColor;
                half4 _ShadowColor;
                half4 _SkyBounceColor;
                half4 _GoldSSSColor;
                float _ScatterExtinction;
                float _GoldSSSStrength;
                float _BackScatterGain;
                float4 _FootCorePosWS;
                float _FootCoreRadius;
                float _FootCoreIntensity;
                float _Opacity;
                float _SoftDepth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                float  viewDepth  : TEXCOORD2;
                float3 posWS      : TEXCOORD3;
                float3 tangentWS  : TEXCOORD4;
                float3 bitanWS    : TEXCOORD5;
                float3 normalWS   : TEXCOORD6;
                half4  color      : COLOR;
            };

            half Eval6WayL2(half4 lmA, half4 lmB, half3 lLocal, half backGain)
            {
                half3 lSq = lLocal * lLocal;
                half wPosX  = lLocal.x > 0.0 ? lSq.x : 0.0;
                half wNegX  = lLocal.x < 0.0 ? lSq.x : 0.0;
                half wPosY  = lLocal.y > 0.0 ? lSq.y : 0.0;
                half wNegY  = lLocal.y < 0.0 ? lSq.y : 0.0;
                half wFront = lLocal.z > 0.0 ? lSq.z : 0.0;
                half wBack  = lLocal.z < 0.0 ? lSq.z : 0.0;
                return lmA.r * wPosX + lmA.g * wNegX + lmA.b * wPosY
                     + lmB.r * wNegY + lmB.g * wFront + lmB.b * wBack * backGain;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs vPos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs vNrm = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);
                OUT.positionCS = vPos.positionCS;
                OUT.posWS = vPos.positionWS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.screenPos = ComputeScreenPos(vPos.positionCS);
                OUT.viewDepth = -TransformWorldToView(vPos.positionWS).z;
                OUT.tangentWS = vNrm.tangentWS;
                OUT.bitanWS   = vNrm.bitangentWS;
                OUT.normalWS  = vNrm.normalWS;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half4 lmA = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                half4 lmB = SAMPLE_TEXTURE2D(_LightMapB, sampler_LightMapB, IN.uv);

                half alphaRaw = lmA.a;
                if (alphaRaw < 0.004) discard;

                Light mainLight = GetMainLight();
                float3 lDirWS = dot(mainLight.direction, mainLight.direction) > 1e-4
                    ? normalize(mainLight.direction)
                    : normalize(float3(0.45, 0.80, 0.38));
                float3 vWS = normalize(GetWorldSpaceViewDir(IN.posWS));

                // FIX #4 (V12): Roll-aware local basis! Uses authored TBN if valid (e.g. ParticleSystemVertexStream.Tangent or billboard subquad),
                // otherwise falls back to camera view basis UNITY_MATRIX_V (NEVER identity world axes for World-space particles!)
                float tLen2 = dot(IN.tangentWS, IN.tangentWS);
                float bLen2 = dot(IN.bitanWS, IN.bitanWS);
                float nLen2 = dot(IN.normalWS, IN.normalWS);
                float3 tW, bW, nW;
                if (tLen2 > 0.01 && bLen2 > 0.01 && nLen2 > 0.01)
                {
                    tW = normalize(IN.tangentWS);
                    bW = normalize(IN.bitanWS);
                    nW = normalize(IN.normalWS);
                }
                else
                {
                    tW = normalize(UNITY_MATRIX_V[0].xyz);
                    bW = normalize(UNITY_MATRIX_V[1].xyz);
                    nW = normalize(UNITY_MATRIX_V[2].xyz);
                }

                half3 lLocal = normalize(half3(dot(lDirWS, tW), dot(lDirWS, bW), dot(lDirWS, nW)));
                half direct = Eval6WayL2(lmA, lmB, lLocal, _BackScatterGain);

                half litT = pow(smoothstep(0.08, 0.90, saturate(direct * 1.05)), 1.32);
                half3 rampCol = litT < 0.52
                    ? lerp(_ShadowColor.rgb, _MidColor.rgb, litT / 0.52)
                    : lerp(_MidColor.rgb, _CrestColor.rgb, (litT - 0.52) / 0.48);

                half3 keyTint = clamp(mainLight.color * 0.84 + SampleSH(half3(0.0, 1.0, 0.0)) * 0.20, half3(0.46, 0.50, 0.62), half3(1.24, 1.18, 1.06));
                half3 cloudCol = rampCol * keyTint;

                // Roll-aware cool storm-sky underside bounce projected onto local -Y world down vector
                half3 downLocal = normalize(half3(dot(float3(0, -1, 0), tW), dot(float3(0, -1, 0), bW), dot(float3(0, -1, 0), nW)));
                half underside = Eval6WayL2(lmA, lmB, downLocal, 1.0);
                half skyBounceMask = (1.0 - litT) * (0.28 + 0.72 * underside);
                cloudCol += _SkyBounceColor.rgb * (skyBounceMask * 0.46);

                // 1. Directional sun backlit forward-SSS
                half thickness = lmB.a;
                half backlitPhase = 0.18 + 0.82 * pow(saturate(dot(-vWS, lDirWS)), 2.2);
                half sssBody = exp(-thickness * _ScatterExtinction) * smoothstep(0.18, 0.82, alphaRaw) * (0.35 + 0.65 * lmB.b);
                cloudCol += _GoldSSSColor.rgb * (sssBody * backlitPhase * _GoldSSSStrength);

                // 2. Roll-aware localized Rider Underfoot Golden Mie Core scatter (projects footDir into puff's exact rotated tangent frame!)
                float3 toFoot = _FootCorePosWS.xyz - IN.posWS;
                float footDist = length(toFoot);
                float3 footDirWS = toFoot / max(footDist, 1e-4);
                half3 footLocal = normalize(half3(dot(footDirWS, tW), dot(footDirWS, bW), dot(footDirWS, nW)));
                half footDirLit = Eval6WayL2(lmA, lmB, footLocal, 1.15);
                half footFalloff = exp(-pow(footDist / max(_FootCoreRadius, 0.2), 2.0) * 1.25);
                half footMie = footFalloff * exp(-thickness * (_ScatterExtinction * 0.55)) * smoothstep(0.10, 0.78, alphaRaw) * (0.35 + 0.65 * footDirLit);
                cloudCol += _GoldSSSColor.rgb * (footMie * _FootCoreIntensity);

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                float sceneRawDepth = SampleSceneDepth(screenUV);
                float sceneEyeDepth = LinearEyeDepth(sceneRawDepth, _ZBufferParams);
                float depthFade = saturate((sceneEyeDepth - IN.viewDepth) / max(_SoftDepth, 0.05));

                half finalAlpha = saturate(smoothstep(0.02, 0.94, alphaRaw) * _Opacity * depthFade * IN.color.a);
                return half4(cloudCol * IN.color.rgb, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
