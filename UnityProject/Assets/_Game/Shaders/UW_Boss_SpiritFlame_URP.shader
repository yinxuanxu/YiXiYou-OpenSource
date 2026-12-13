Shader "Zaomeng/Underworld/BossSpiritFlame_URP"
{
    Properties
    {
        _CoreColor ("Pale Seafoam Inner Core", Color) = (0.55, 1.08, 1.02, 1.0)
        _MidColor ("Spectral Emerald-Jade Mid Flame", Color) = (0.06, 0.84, 0.76, 1.0)
        _TipColor ("Smoky Deep-Teal Ghost Mist Edge", Color) = (0.015, 0.22, 0.26, 1.0)
        _ScrollSpeed ("Flame Rise Speed", Float) = 1.95
        _NoiseScale ("Flame Turbulence Scale", Vector) = (4.6, 2.8, 0, 0)
        _WarpStrength ("Domain Warp Curl", Float) = 1.05
        _Cutoff ("Flame Tongue Erosion", Range(0.05, 0.65)) = 0.32
        _Intensity ("Overall Emissive Intensity", Float) = 1.02
        _MaxOpacity ("Max Translucent Opacity", Range(0.15, 0.90)) = 0.62
        _PhaseOffset ("Static/Anim Phase Seed", Float) = 1.7
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "SpiritFlameForward"
            // V51 Luminous Additive Spectral Ghost-Fire (ZERO opaque cutout paint blobs — wispy incandescent cyan-white core dissolving into ethereal emerald smoke!)
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 posWS       : TEXCOORD2;
                float4 color       : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _MidColor;
                half4 _TipColor;
                float _ScrollSpeed;
                float4 _NoiseScale;
                float _WarpStrength;
                float _Cutoff;
                float _Intensity;
                float _MaxOpacity;
                float _PhaseOffset;
            CBUFFER_END

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1.0, 0.0));
                float c = hash21(i + float2(0.0, 1.0));
                float d = hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm3(float2 p)
            {
                float s = 0.0;
                float a = 0.54;
                s += a * vnoise(p); p = p * 2.07 + float2(17.1, 31.7); a *= 0.5;
                s += a * vnoise(p); p = p * 2.03 + float2(43.3, 11.9); a *= 0.5;
                s += a * vnoise(p);
                return s / 0.945;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float t = _Time.y * _ScrollSpeed + _PhaseOffset + IN.color.r * 6.2831;
                float swayAmt = pow(saturate(IN.uv.y), 1.30) * 0.055;
                float3 posOS = IN.positionOS.xyz;
                posOS.x += sin(t * 2.4 + IN.uv.y * 5.8 + IN.color.r * 9.0) * swayAmt;
                posOS.z += cos(t * 1.9 + IN.uv.y * 4.9 + IN.color.g * 7.0) * swayAmt;

                VertexPositionInputs vp = GetVertexPositionInputs(posOS);
                OUT.positionHCS = vp.positionCS;
                OUT.posWS = vp.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float seed = IN.color.r * 17.3 + IN.color.g * 9.1 + _PhaseOffset;
                float t = _Time.y * _ScrollSpeed + seed;

                // World-space + UV double-warped smoky curling ghost-fire (breaks up cloned vertical teardrop look into organic wispy tendrils!)
                float2 p = float2(uv.x * _NoiseScale.x + seed, uv.y * _NoiseScale.y - t) + IN.posWS.xz * 0.55;
                float2 q = float2(
                    fbm3(p + float2(0.0, 0.0)),
                    fbm3(p + float2(5.2, 1.3))
                );
                float flameN = fbm3(p + (q - 0.5) * _WarpStrength * (0.65 + 1.45 * uv.y) - float2(0.0, t * 0.45));
                float tendrilN = fbm3(p * 2.25 + float2(2.7, -t * 1.5));

                // V58 SHARP CURLING C01 SPECTRAL GHOST-FIRE TONGUES (high-contrast eroded emerald-cyan wisps with white-cyan inner filament — ZERO dim blurry blobs!)
                float sCurve = (q.x - 0.5) * (0.42 + 0.64 * uv.y) + (tendrilN - 0.5) * 0.32;
                float centerDist = abs((uv.x + sCurve) - 0.5) * 2.0;
                float taperWidth = lerp(0.70, 0.14, pow(saturate(uv.y), 0.76));
                float coreRibbon  = exp(-pow(centerDist / max(0.06, taperWidth * 0.34), 2.0));
                float smokeRibbon = exp(-pow(centerDist / max(0.11, taperWidth * 0.80), 2.0));

                float baseFade = smoothstep(0.0, 0.10, uv.y);
                float topFade  = pow(1.0 - saturate(uv.y), 0.74);
                float edgeFade = smoothstep(0.05, 0.22, uv.x) * smoothstep(0.05, 0.22, 1.0 - uv.x);

                float turb = saturate(flameN * 0.55 + tendrilN * 0.72);
                float rawWisp = smokeRibbon * (0.26 + 1.28 * turb) * baseFade * topFade * edgeFade;
                float erode = lerp(_Cutoff * 0.52, _Cutoff + 0.22, pow(saturate(uv.y), 0.82));
                // Crisp high-contrast curling flame silhouette edges!
                float wispDensity = smoothstep(erode, erode + 0.16, rawWisp);
                float hotFilament = smoothstep(erode + 0.06, erode + 0.22, coreRibbon * (0.30 + 1.22 * flameN) * baseFade * pow(1.0 - saturate(uv.y), 1.08) * edgeFade);

                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));
                float3 N = normalize(IN.normalWS);
                float viewSoft = smoothstep(0.04, 0.36, abs(dot(N, V)));

                float heat = saturate(hotFilament * 1.18 + wispDensity * 0.56 - uv.y * 0.22);
                half3 col = lerp(_TipColor.rgb, _MidColor.rgb, smoothstep(0.05, 0.42, heat));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.62, 0.92, heat));

                float vAlpha = (IN.color.a > 0.001) ? IN.color.a : 1.0;
                float finalAlpha = saturate((wispDensity * 0.50 + hotFilament * 0.72) * (0.30 + 0.70 * viewSoft) * _MaxOpacity * vAlpha);
                return half4(col * _Intensity, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
