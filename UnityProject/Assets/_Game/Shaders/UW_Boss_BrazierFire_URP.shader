Shader "Zaomeng/Underworld/BossBrazierFire_URP"
{
    Properties
    {
        _CoreColor ("Incandescent Gold-White Coal Heart", Color) = (2.80, 1.85, 0.58, 1.0)
        _MidColor ("Blazing Fiery Amber-Orange Tongue", Color) = (1.95, 0.56, 0.06, 1.0)
        _TipColor ("Deep Crimson-Ember Flame Wisp", Color) = (0.58, 0.09, 0.01, 1.0)
        _ScrollSpeed ("Flame Rise Speed", Float) = 2.35
        _NoiseScale ("Flame Turbulence Scale", Vector) = (4.4, 2.6, 0, 0)
        _WarpStrength ("Domain Warp Curl", Float) = 0.92
        _Cutoff ("Flame Tongue Erosion", Range(0.05, 0.65)) = 0.28
        _Intensity ("Overall Emissive Intensity", Float) = 1.28
        _MaxOpacity ("Max Translucent Flame Opacity", Range(0.20, 0.95)) = 0.78
        _PhaseOffset ("Unique Quad Phase Seed", Float) = 0.85
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent+20"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "BrazierFireMultiTongue"
            // V51 Soft Additive Luminous Hearth Fire strictly bounded inside cauldron mouth (ZERO sharp triangle spikes & ZERO rim clipping!)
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
                float seedVal      : TEXCOORD3;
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

                // Derive distinct per-quad seed from object world orientation + _PhaseOffset (every ribbon gets unique asymmetric tongues even at _Time.y == 0!)
                float3 objRight = TransformObjectToWorldDir(float3(1.0, 0.0, 0.0));
                float seed = _PhaseOffset + dot(objRight, float3(7.3, 13.1, 19.7));
                float t = _Time.y * _ScrollSpeed + seed;
                float swayAmt = pow(saturate(IN.uv.y), 1.25) * 0.075;
                float3 posOS = IN.positionOS.xyz;
                posOS.x += sin(t * 2.5 + IN.uv.y * 5.8 + seed) * swayAmt;
                posOS.z += cos(t * 2.1 + IN.uv.y * 4.7 + seed * 1.3) * swayAmt;

                VertexPositionInputs vp = GetVertexPositionInputs(posOS);
                OUT.positionHCS = vp.positionCS;
                OUT.posWS = vp.positionWS;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = IN.uv;
                OUT.seedVal = seed;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uv = IN.uv;
                float seed = IN.seedVal;
                float t = _Time.y * _ScrollSpeed + seed * 1.9;

                // V52c CRACKLING MULTI-TONGUE HEARTH FIRE (eroded jagged turbulent orange-gold flame tongues — ZERO smooth white egg/cone blob!)
                float2 p = float2(uv.x * _NoiseScale.x + seed * 2.7, uv.y * _NoiseScale.y - t);
                float2 q = float2(fbm3(p), fbm3(p + float2(5.2, 1.3)));
                float flameN = fbm3(p + (q - 0.5) * _WarpStrength * (0.95 + 1.65 * uv.y) - float2(0.0, t * 0.65));
                float lickN  = fbm3(p * 2.45 + float2(3.7 + seed, -t * 1.65));

                // V58 SHARP CRACKLING MULTI-TONGUE HEARTH FIRE (hot white-gold ember heart + crisp eroded licking tongues — ZERO static flat cutout clump!)
                float swayU = (q.x - 0.5) * (0.28 + 0.52 * uv.y) + (flameN - 0.5) * 0.30;
                float uW = uv.x + swayU;
                float wMain = lerp(0.16, 0.045, pow(saturate(uv.y), 0.75));
                float tCenter = exp(-pow((uW - 0.50) / wMain, 2.0)) * (1.0 - smoothstep(0.30, 0.96, uv.y));
                float tLeft   = exp(-pow((uW - 0.27) / (wMain * 0.78), 2.0)) * (1.0 - smoothstep(0.20, 0.74, uv.y));
                float tRight  = exp(-pow((uW - 0.73) / (wMain * 0.76), 2.0)) * (1.0 - smoothstep(0.22, 0.80, uv.y));
                float coalCore = exp(-pow((uv.x - 0.50) / 0.24, 2.0)) * (1.0 - smoothstep(0.05, 0.30, uv.y));
                float hearthEnv = saturate(max(max(tCenter, coalCore * 0.96), max(tLeft * 0.92, tRight * 0.88)));

                float baseFade = smoothstep(0.0, 0.09, uv.y);
                float sideFade = smoothstep(0.06, 0.20, uv.x) * smoothstep(0.06, 0.20, 1.0 - uv.x);

                // Crisp jagged turbulent flame tip separation!
                float turb = saturate(flameN * 0.58 + lickN * 0.66);
                float rawShape = hearthEnv * (0.26 + 1.28 * turb) * baseFade * sideFade;
                float erodeThresh = lerp(_Cutoff * 0.50, _Cutoff + 0.28, pow(saturate(uv.y), 0.82));
                float density = smoothstep(erodeThresh, erodeThresh + 0.16, rawShape);

                float3 V = normalize(GetWorldSpaceViewDir(IN.posWS));
                float3 N = normalize(IN.normalWS);
                float viewSoft = smoothstep(0.10, 0.52, abs(dot(N, V)));

                // Incandescent hot yellow-white coal core fading cleanly into blazing amber -> deep crimson tips!
                float heat = saturate(density * 0.85 + coalCore * (1.0 - uv.y) * 0.68 - uv.y * 0.36);
                half3 col = lerp(_TipColor.rgb, _MidColor.rgb, smoothstep(0.06, 0.42, heat));
                col = lerp(col, _CoreColor.rgb, smoothstep(0.64, 0.92, heat));

                return half4(col * _Intensity, saturate(density * (0.28 + 0.72 * viewSoft) * _MaxOpacity));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
