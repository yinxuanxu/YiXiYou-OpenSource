Shader "Zaomeng/WukongV4/InkGoldTrail_URP"
{
    Properties
    {
        [HDR] _EdgeGoldColor ("Light Air-Shear Leading Edge", Color) = (0.86, 0.90, 0.94, 1.0)
        [HDR] _HeavyGoldColor ("Heavy Air-Shockwave Leading Edge", Color) = (0.96, 0.91, 0.80, 1.0)
        _StreakColor ("Turbulent Air-Mist Shear Tint", Color) = (0.64, 0.68, 0.72, 1.0)
        _InkCoreColor ("Subtle Air-Vacuum Shadow Core", Color) = (0.14, 0.16, 0.18, 1.0)
        _InkOpacity ("Air-Wake Density", Range(0.0, 1.0)) = 0.34
        _GoldRimWidth ("Leading Pressure Edge Width", Range(0.02, 0.25)) = 0.042
        _NoiseScale ("Air Turbulence Scale", Range(1.0, 20.0)) = 8.5
        _FlowSpeed ("Wind Shear Flow Speed", Range(0.0, 8.0)) = 4.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent+50"
            "IgnoreProjector" = "True"
        }
        LOD 200
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "AirShearRibbon"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _EdgeGoldColor;
                float4 _HeavyGoldColor;
                float4 _StreakColor;
                float4 _InkCoreColor;
                half _InkOpacity;
                half _GoldRimWidth;
                half _NoiseScale;
                half _FlowSpeed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0; // x = 0(head)..1(tail), y = 0(inner shaft)..1(outer tip)
                half4  color      : COLOR;     // r = heavy01, g = speed01, b = rimBoost, a = gateAlpha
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
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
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

            float FbmWind(float2 p)
            {
                float v = 0.0;
                v += 0.55 * ValueNoise(p);
                v += 0.30 * ValueNoise(p * 2.13 + float2(3.1, 1.7));
                v += 0.15 * ValueNoise(p * 4.37 + float2(7.4, 5.2));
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
                float u = saturate(IN.uv.x); // 0 = leading edge, 1 = tail dissolve
                float v = saturate(IN.uv.y); // 0 = inner grip, 1 = outer staff tip
                half heavy01 = IN.color.r;
                half speed01 = saturate(IN.color.g);
                half gateAlpha = saturate(IN.color.a);
                if (gateAlpha <= 0.005h) discard;

                // V51 Photorealistic Black Myth: Wukong Air-Cutting Wind-Shear (`破空劲风`):
                // - ZERO neon gold glow or anime glitter on normal swings!
                // - Translucent compressed pale-silver air-shear blade + feathery turbulent airflow wisps!
                float2 airUV = float2(u * _NoiseScale * 0.35 - _Time.y * _FlowSpeed * 0.32, v * _NoiseScale * 1.35);
                float airNoise = FbmWind(airUV);
                float shearStreaks = FbmWind(float2(u * 2.2 - _Time.y * _FlowSpeed * 0.45, v * 16.0 + airNoise * 1.8));

                // Fast natural wind taper: razor-thin clean entry, rapid feathery dissipation
                float headSoft = smoothstep(0.0, 0.06, u);
                float tailHardCut = smoothstep(1.0, 0.42, u);
                float tailEnv = pow(saturate(1.0 - u), lerp(2.05, 1.45, heavy01)) * tailHardCut;

                float vPinch = lerp(0.24, 0.88, pow(u, 1.05));
                float innerFeather = smoothstep(vPinch, min(0.95, vPinch + 0.36), v);
                float outerSoft = 1.0 - smoothstep(0.96, 1.0, v);

                // Feathery wind-wake wisps (translucent air disturbance, NOT solid painted ribbon!)
                float windBody = smoothstep(0.30 + u * 0.34, 0.84, airNoise * 0.50 + shearStreaks * 0.50 + (1.0 - u) * 0.16);
                float wakeMask = innerFeather * outerSoft * tailEnv * headSoft * windBody;

                // Ultra-thin compressed-air leading pressure wave along the staff tip path
                float rimW = _GoldRimWidth * lerp(0.85, 1.25, heavy01) * lerp(1.0, 0.35, u);
                float rimStart = saturate(1.0 - rimW);
                float rimMask = smoothstep(rimStart, 0.962, v) * outerSoft * pow(saturate(1.0 - u), 1.35) * tailHardCut * headSoft * (0.55 + 0.45 * shearStreaks);

                // Streamlined pale mist air filaments (2–3 crisp wind threads slicing the air!)
                float windWisp = smoothstep(0.55, 0.94, v) * outerSoft * smoothstep(0.54, 0.88, shearStreaks) * tailEnv * headSoft;

                // Realistic non-glowing compressed-air palette: cool silver-mist on light attacks,
                // subtly denser warm-ash shockwave on heavy/charged slams (ZERO neon yellow/gold!)
                half3 leadAir = lerp(_EdgeGoldColor.rgb, _HeavyGoldColor.rgb, heavy01);
                half3 wakeShadow = _InkCoreColor.rgb;
                half3 mistStreak = _StreakColor.rgb;

                half3 col = lerp(wakeShadow, mistStreak, saturate((half)(windWisp * 0.78 + shearStreaks * 0.35)));
                col = lerp(col, leadAir, saturate((half)(rimMask * 0.88 + windWisp * 0.32)));

                // Restrained photorealistic translucency: reads as sliced air, NEVER obscures the 3D scene!
                float alphaWake = saturate(wakeMask * _InkOpacity * lerp(0.68, 1.05, heavy01));
                float alphaWisp = windWisp * lerp(0.24, 0.38, heavy01);
                float alphaRim  = rimMask * lerp(0.42, 0.64, heavy01);
                half finalAlpha = saturate((half)max(max(alphaWake, alphaWisp), alphaRim)) * gateAlpha * lerp(0.60h, 1.0h, speed01);
                if (finalAlpha <= 0.008h) discard;
                return half4(col, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
