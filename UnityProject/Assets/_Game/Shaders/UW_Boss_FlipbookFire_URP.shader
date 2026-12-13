Shader "Zaomeng/Underworld/BossFlipbookFire_URP"
{
    Properties
    {
        _MainTex ("8x8 64-Frame Fluid Fire Flipbook RGBA", 2D) = "white" {}
        _TintColor ("Flame HDR Tint", Color) = (1.15, 1.0, 0.92, 1.0)
        _CoreBoost ("Hot Inner Core HDR Boost", Color) = (1.45, 1.15, 0.65, 1.0)
        _Cols ("Columns", Float) = 8.0
        _Rows ("Rows", Float) = 8.0
        _FPS ("Animation FPS", Float) = 24.0
        _Intensity ("HDR Emissive Intensity", Float) = 1.45
        _Opacity ("Max Opacity", Range(0.10, 1.00)) = 0.85
        _FrameSeed ("Per-Instance Frame Offset", Float) = 7.0
        _SoftDepthFade ("Soft Depth Fade (m)", Range(0.05, 1.5)) = 0.28
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+22"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "FlipbookFireAdditive"
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _TintColor;
                half4 _CoreBoost;
                float _Cols;
                float _Rows;
                float _FPS;
                float _Intensity;
                float _Opacity;
                float _FrameSeed;
                float _SoftDepthFade;
            CBUFFER_END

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
                float2 uv         : TEXCOORD0;
                float3 posWS      : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float4 screenPos  : TEXCOORD3;
                float  eyeDepth   : TEXCOORD4;
                float  seedVal    : TEXCOORD5;
                float  vAlpha     : TEXCOORD6;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 objR = TransformObjectToWorldDir(float3(1, 0, 0));
                float seed = _FrameSeed + dot(objR, float3(19.3, 37.1, 53.7)) + IN.color.r * 41.0 + IN.color.g * 23.0;
                float t = _Time.y * 2.2 + seed;
                float3 posOS = IN.positionOS.xyz;
                float sway = pow(saturate(IN.uv.y), 1.3) * 0.045;
                posOS.x += sin(t * 2.1 + IN.uv.y * 4.5) * sway;
                posOS.z += cos(t * 1.8 + IN.uv.y * 3.8) * sway;

                VertexPositionInputs vp = GetVertexPositionInputs(posOS);
                OUT.positionCS = vp.positionCS;
                OUT.posWS      = vp.positionWS;
                OUT.normalWS   = TransformObjectToWorldNormal(IN.normalOS);
                OUT.screenPos  = ComputeScreenPos(vp.positionCS);
                OUT.eyeDepth   = -vp.positionVS.z;
                OUT.uv         = IN.uv;
                OUT.seedVal    = abs(seed);
                OUT.vAlpha     = (IN.color.a > 0.001) ? IN.color.a : 1.0;
                return OUT;
            }

            half4 SampleCell(float frameIdx, float2 uv)
            {
                float total = _Cols * _Rows;
                float fi = fmod(floor(frameIdx), total);
                float col = fmod(fi, _Cols);
                float row = floor(fi / _Cols);
                // Top-to-bottom row indexing in standard image space
                float2 cellUV = float2((col + saturate(uv.x)) / _Cols, ((_Rows - 1.0 - row) + saturate(uv.y)) / _Rows);
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, cellUV);
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float frameF = _Time.y * _FPS + IN.seedVal * 11.0;
                float fracF = frac(frameF);
                half4 c0 = SampleCell(frameF, IN.uv);
                half4 c1 = SampleCell(frameF + 1.0, IN.uv);
                half4 smp = lerp(c0, c1, fracF);

                // Soft scene depth intersection fade (safe fallback = 1.0 when planar reflection camera has empty/far depth so fire reflects at 100% HDR brilliance!)
                float2 suv = IN.screenPos.xy / max(0.0001, IN.screenPos.w);
                float rawDepth = SampleSceneDepth(suv);
                float depthFade = 1.0;
                if (rawDepth > 0.0001 && rawDepth < 0.9999)
                {
                    float sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    depthFade = saturate((sceneEye - IN.eyeDepth) / max(0.05, _SoftDepthFade));
                }

                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));
                float3 N = normalize(IN.normalWS);
                float viewSoft = smoothstep(0.08, 0.45, abs(dot(N, V)));

                float lum = dot(smp.rgb, half3(0.30, 0.59, 0.11));
                half3 col = smp.rgb * _TintColor.rgb + _CoreBoost.rgb * pow(saturate(lum), 2.4) * 0.55;
                half alpha = saturate(smp.a * (0.28 + 0.72 * viewSoft) * depthFade * _Opacity * IN.vAlpha);
                return half4(col * _Intensity, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
