Shader "Zaomeng/WukongV4/ShockwaveCloudRing_URP"
{
    Properties
    {
        _RingMode ("Mode (0=CloudRing, 1=HollowImpactRing)", Float) = 0.0
        [HDR] _GoldColor ("Primary Gold Glow (HDR)", Color) = (2.15, 1.35, 0.32, 1.0)
        _CloudColor ("Cloud / Mist Tint", Color) = (0.98, 0.94, 0.82, 1.0)
        _InkColor ("Ink Smoke Rim Tint", Color) = (0.05, 0.045, 0.04, 1.0)
        _GlobalFade ("Global Fade", Range(0.0, 1.0)) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+60"
            "IgnoreProjector" = "True"
        }
        LOD 200
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "ShockwaveCloudRing"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _RingMode;
                float4 _GoldColor;
                float4 _CloudColor;
                float4 _InkColor;
                half _GlobalFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0; // x = angle [0..1], y = radial [0=inner edge .. 1=outer edge]
                half4  color      : COLOR;     // r = modeOverride (0=Cloud, 1=Impact), a = runtimeFade
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                half   fogFactor  : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.5);
                return frac(p.x * p.y);
            }

            float Noise2(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                v += 0.55 * Noise2(p);
                v += 0.30 * Noise2(p * 2.1 + float2(2.3, 1.7));
                v += 0.15 * Noise2(p * 4.3 + float2(5.1, 3.9));
                return v;
            }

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
                float ang = IN.uv.x * 6.2831853;
                float r = saturate(IN.uv.y); // 0 = inner annulus rim, 1 = outer annulus rim
                half fade = saturate(IN.color.a) * _GlobalFade;
                if (fade <= 0.005h) discard;

                float2 polar = float2(cos(ang), sin(ang));
                float swirl = Fbm(polar * 3.4 + float2(_Time.y * 1.1, r * 2.6));
                float fine  = Fbm(polar * 7.8 - float2(_Time.y * 2.0, r * 4.4));

                float mode = max(_RingMode, (float)IN.color.r);

                if (mode < 0.5)
                {
                    // MODE 0 (V20): Crisp Backlit Ivory-White Swirling Auspicious Cloud Ring (高辨识度卷云筋斗云气环!)
                    float spiralAng = ang + r * 3.2 - _Time.y * 3.5;
                    float lobeCurl = 0.5 + 0.5 * sin(spiralAng * 4.0 + swirl * 3.2);
                    float rw = saturate(r + (swirl - 0.5) * 0.24 + (lobeCurl - 0.5) * 0.14);
                    float innerSoft = smoothstep(0.08, 0.40, rw);
                    float outerSoft = 1.0 - smoothstep(0.58, 0.96, rw);
                    float cloudBand = innerSoft * outerSoft;
                    float wisp = smoothstep(0.20, 0.76, swirl * 0.45 + fine * 0.35 + lobeCurl * 0.35);
                    float rimHi = smoothstep(0.48, 0.80, rw) * outerSoft * smoothstep(0.45, 0.84, lobeCurl * 0.6 + fine * 0.4);

                    half3 pureCloud = half3(1.0h, 0.99h, 0.96h);
                    half3 softGold = half3(1.0h, 0.86h, 0.52h);
                    half3 col = lerp(pureCloud, softGold, (half)(rimHi * 0.45));
                    half alpha = saturate((half)(max(cloudBand * wisp * 0.90, rimHi * 0.85))) * fade;
                    if (alpha <= 0.008h) discard;
                    return half4(col, alpha);
                }
                else
                {
                    // MODE 1 (V20): Pure Organic Billowing Stone-Dust & Charcoal Blast Cloud (ZERO 24-petal sunflower pattern!)
                    float chaosA = Fbm(polar * 3.6 + float2(r * 2.2, -_Time.y * 2.4));
                    float chaosB = Fbm(polar * 6.4 - float2(r * 3.5, _Time.y * 1.8));
                    float rw = saturate(r + (chaosA - 0.5) * 0.30 + (chaosB - 0.5) * 0.18);

                    float innerSoft = smoothstep(0.06, 0.44, rw);
                    float outerSoft = 1.0 - smoothstep(0.52, 0.96, rw);
                    float dustBillow = innerSoft * outerSoft * smoothstep(0.26, 0.78, chaosA * 0.55 + chaosB * 0.45);
                    // Subtle warm stone-crater dust core + soft dark charcoal blast shadow (NO neon yellow cartoon petals!)
                    float warmCrest = smoothstep(0.28, 0.54, rw) * (1.0 - smoothstep(0.58, 0.82, rw)) * smoothstep(0.52, 0.88, chaosB);

                    half3 stoneDust = lerp(half3(0.16h, 0.15h, 0.13h), half3(0.56h, 0.52h, 0.45h), (half)(0.35 + 0.65 * chaosA));
                    half3 subtleEmber = half3(0.95h, 0.62h, 0.24h);
                    half3 col = lerp(stoneDust, subtleEmber, (half)(warmCrest * 0.52));
                    half alpha = saturate((half)(dustBillow * 0.74)) * fade;
                    if (alpha <= 0.008h) discard;
                    return half4(col, alpha);
                }
            }
            ENDHLSL
        }
    }
    FallBack Off
}
