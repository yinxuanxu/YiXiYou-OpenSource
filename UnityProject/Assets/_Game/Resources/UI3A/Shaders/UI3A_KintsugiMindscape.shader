Shader "Zaomeng/UI3A/KintsugiMindscape"
{
    Properties
    {
        [PerRendererData] _MainTex ("Mindscape Painting", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _Unlock0 ("Shard 0 Reveal (BL Root)", Range(0, 1)) = 0.0
        _Unlock1 ("Shard 1 Reveal (TL Upper)", Range(0, 1)) = 0.0
        _Unlock2 ("Shard 2 Reveal (BR Lower)", Range(0, 1)) = 0.0
        _Unlock3 ("Shard 3 Reveal (TR Apex)", Range(0, 1)) = 0.0
        _SelectedQuad ("Selected Quadrant (0..3)", Float) = 0.0
        _FullAwakened ("Full 4/4 Awakened (0..1)", Range(0, 1)) = 0.0
        _PulseBoost ("Unlock Molten Surge (0..1)", Range(0, 1)) = 0.0

        _GoldCoreColor ("Kintsugi Molten Core", Color) = (1.00, 0.90, 0.60, 1)
        _GoldHaloColor ("Kintsugi Amber Halo", Color) = (0.86, 0.52, 0.16, 1)
        _StoneInkTint ("Unawakened Stone Ink Tint", Color) = (0.84, 0.89, 0.96, 1)
        _EdgeFeather ("Outer Brush Feather", Range(0.02, 0.25)) = 0.11

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "UI3A_KintsugiMindscape"

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float _Unlock0;
                float _Unlock1;
                float _Unlock2;
                float _Unlock3;
                float _SelectedQuad;
                float _FullAwakened;
                float _PulseBoost;
                half4 _GoldCoreColor;
                half4 _GoldHaloColor;
                half4 _StoneInkTint;
                float _EdgeFeather;
                float4 _ClipRect;
                half4 _TextureSampleAdd;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color       : COLOR;
                float2 uv         : TEXCOORD0;
                float4 worldPos   : TEXCOORD1;
            };

            Varyings Vert(Attributes IN)
            {
                Varyings OUT;
                OUT.worldPos = IN.positionOS;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.color = IN.color * _Color;
                return OUT;
            }

            // Lightweight procedural hash & smooth value noise for ink-bleed edges and drifting embers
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
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float InkFbm(float2 p)
            {
                float v = 0.0;
                v += 0.62 * ValueNoise(p);
                v += 0.38 * ValueNoise(p * 2.13 + float2(4.7, 9.2));
                return v;
            }

            half4 Frag(Varyings IN) : SV_Target
            {
                half4 baseTex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) + _TextureSampleAdd;
                half3 srcRgb = baseTex.rgb;

                // Flip v to top-down [0..1] so quadrant layout matches 1:1 artwork orientation:
                // Shard 0 (BL Root), Shard 1 (TL Upper), Shard 2 (BR Lower), Shard 3 (TR Apex)
                float u = IN.uv.x;
                float v = 1.0 - IN.uv.y;
                float t = _Time.y;

                // 3 organic curved ink-fissure channels dividing the painting into 4 Kintsugi realms
                float cA = (u - 0.49) * 0.92 + (v - 0.50) * 0.36
                         + 0.044 * sin(v * 9.2 + 0.6) + 0.015 * sin(v * 24.0 + u * 11.0);
                float cB = (v - 0.52) * 0.94 - (u - 0.50) * 0.34
                         + 0.040 * sin(u * 8.4 + 1.3) + 0.014 * cos(u * 22.0 - v * 13.0);
                // Subtle third diagonal kintsugi offshoot crack curving through upper-right Apex shard
                float cC = (u - 0.68) * 0.72 + (v - 0.30) * 0.69
                         + 0.026 * sin((u - v) * 14.0 + 0.8);
                float branchRegion = smoothstep(0.0, 0.06, cA) * smoothstep(0.0, 0.06, -cB);

                // Quadrant masks: 0=BL, 1=TL, 2=BR, 3=TR
                float leftSide  = step(cA, 0.0);
                float rightSide = 1.0 - leftSide;
                float topSide   = step(cB, 0.0);
                float botSide   = 1.0 - topSide;

                float m0 = leftSide  * botSide;
                float m1 = leftSide  * topSide;
                float m2 = rightSide * botSide;
                float m3 = rightSide * topSide;

                float rawUnlock = m0 * _Unlock0 + m1 * _Unlock1 + m2 * _Unlock2 + m3 * _Unlock3;

                // Organic ink-bleed color reveal wave expanding from crack intersection when _Unlock0..3 animates 0 -> 1
                float radialDist = length(float2((u - 0.50) * 1.15, v - 0.51));
                float inkNoise = InkFbm(float2(u * 7.5, v * 5.2));
                float waveEdge = radialDist * 0.85 + (inkNoise - 0.5) * 0.22;
                float revealWave = smoothstep(waveEdge - 0.14, waveEdge + 0.08, rawUnlock * 1.18 - 0.04);
                // Ensure exact 0 and 1 endpoints cleanly lock to fully stone-ink or fully vivid color
                float revealMask = lerp(revealWave, rawUnlock, step(0.995, rawUnlock) + step(rawUnlock, 0.005));
                revealMask = saturate(revealMask);

                // Molten gold leading rim right along the active 0->1 ink-dissolve transition front
                float activeFront = saturate(sin(rawUnlock * 3.14159265)) * exp(-pow((waveEdge - (rawUnlock * 1.18 - 0.04)) / 0.055, 2.0));

                // Selected quadrant mask (for subtle warm breathing highlight)
                float qIdx = floor(_SelectedQuad + 0.5);
                float selMask = m0 * step(abs(qIdx - 0.0), 0.25)
                              + m1 * step(abs(qIdx - 1.0), 0.25)
                              + m2 * step(abs(qIdx - 2.0), 0.25)
                              + m3 * step(abs(qIdx - 3.0), 0.25);

                // 1. Stone-rubbing monochrome ink (unawakened state)
                half luma = dot(srcRgb, half3(0.299h, 0.587h, 0.114h));
                float grain = 0.94 + 0.06 * sin(u * 185.0 + v * 91.0) * cos(v * 143.0 - u * 67.0);
                half stoneLuma = saturate(pow(max(luma, 0.0001h), 1.18h) * 0.52h * (half)grain);
                half3 stoneRgb = stoneLuma * _StoneInkTint.rgb;

                // 2. Awakened full-color Song ink & ember warmth
                half3 vivid = saturate(lerp(half3(luma, luma, luma), srcRgb, 1.32h));
                half3 awakenedRgb = saturate(vivid * half3(1.14h, 1.05h, 0.92h));

                // Full 4/4 awakened diagonal gold-foil sweep + gently drifting dark-gold embers
                if (_FullAwakened > 0.01)
                {
                    float sweepPos = frac(t * 0.16) * 2.1 - 0.55;
                    float diag = u * 0.72 + v * 0.52;
                    float sweep = exp(-pow((diag - sweepPos) / 0.13, 2.0)) * 0.18 * _FullAwakened;
                    awakenedRgb = saturate(awakenedRgb + (half)sweep * half3(1.0h, 0.85h, 0.50h));

                    // Soft procedural floating golden embers rising slowly across awakened canvas
                    float2 emberUv = float2(u * 11.0 + sin(v * 5.0 + t * 0.7) * 0.22, v * 7.0 + t * 0.48);
                    float2 cellId = floor(emberUv);
                    float2 cellF  = frac(emberUv) - 0.5;
                    float rnd = Hash21(cellId);
                    float spark = step(0.84, rnd);
                    float2 jitter = float2(Hash21(cellId + 7.1) - 0.5, Hash21(cellId + 19.3) - 0.5) * 0.52;
                    float dSpark = length(cellF - jitter);
                    float flicker = 0.55 + 0.45 * sin(t * (3.2 + rnd * 4.5) + rnd * 18.0);
                    float ember = spark * smoothstep(0.16, 0.02, dSpark) * flicker * 0.55 * _FullAwakened;
                    awakenedRgb = saturate(awakenedRgb + (half)ember * _GoldCoreColor.rgb);
                }

                // Per-shard stone-to-vivid blend + active molten reveal front
                half3 outRgb = lerp(stoneRgb, awakenedRgb, (half)revealMask);
                outRgb = saturate(outRgb + (half)(activeFront * 0.85) * _GoldCoreColor.rgb);

                // Subtle warm breathing highlight on currently selected quadrant
                float selBreath = 0.82 + 0.18 * sin(t * 2.8);
                half3 selTint = lerp(half3(0.16h, 0.11h, 0.04h), half3(0.07h, 0.05h, 0.02h), (half)revealMask);
                outRgb = saturate(outRgb + (half)(selMask * selBreath) * selTint * (0.45h + 0.55h * luma));

                // 3. Kintsugi Molten-Gold Fracture Veins (金缮熔金裂脉 + 高频金砂流光)
                float dA = abs(cA);
                float dB = abs(cB);
                float dC = abs(cC);

                float litA = lerp(max(_Unlock0, _Unlock2), max(_Unlock1, _Unlock3), topSide);
                float litB = lerp(max(_Unlock2, _Unlock3), max(_Unlock0, _Unlock1), leftSide);
                float litC = _Unlock3 * branchRegion;

                float litMaskA = smoothstep(0.04, 0.45, litA);
                float litMaskB = smoothstep(0.04, 0.45, litB);
                float litMaskC = smoothstep(0.08, 0.55, litC);

                // Hand-repaired organic lacquer width variation
                float wVarA = 1.0 + 0.35 * sin(v * 34.0 + 0.5);
                float wVarB = 1.0 + 0.35 * cos(u * 31.0 + 1.1);
                float wVarC = 1.0 + 0.30 * sin((u + v) * 28.0);

                float coreA = exp(-pow(dA / (0.0036 * wVarA), 2.0));
                float haloA = exp(-pow(dA / (0.0165 * wVarA), 2.0));
                float coreB = exp(-pow(dB / (0.0036 * wVarB), 2.0));
                float haloB = exp(-pow(dB / (0.0165 * wVarB), 2.0));
                float coreC = exp(-pow(dC / (0.0028 * wVarC), 2.0)) * branchRegion;
                float haloC = exp(-pow(dC / (0.0120 * wVarC), 2.0)) * branchRegion;

                // Dark lacquer groove along cracks for tactile recessed relief
                float groove = saturate(exp(-pow(dA / 0.0085, 2.0)) + exp(-pow(dB / 0.0085, 2.0)) + exp(-pow(dC / 0.0065, 2.0)) * branchRegion * 0.75);
                outRgb *= (1.0h - (half)(groove * 0.55));

                // Animated flowing gold-dust shimmer running through lit Kintsugi seams
                float flowA = 0.78 + 0.22 * sin(v * 26.0 - t * 3.4) + 0.14 * sin(v * 72.0 + t * 5.2);
                float flowB = 0.78 + 0.22 * sin(u * 24.0 - t * 3.1) + 0.14 * cos(u * 68.0 - t * 4.8);
                float flowC = 0.80 + 0.20 * sin((u + v) * 32.0 - t * 4.0);
                float surgeMul = 1.0 + _PulseBoost * 0.85;

                float goldCoreI = saturate(coreA * litMaskA * flowA + coreB * litMaskB * flowB + coreC * litMaskC * flowC * 0.85) * surgeMul;
                float goldHaloI = saturate(haloA * litMaskA + haloB * litMaskB + haloC * litMaskC * 0.80) * surgeMul;
                float unlitCrackI = saturate(coreA * (1.0 - litMaskA) + coreB * (1.0 - litMaskB) + coreC * (1.0 - litMaskC) * 0.65);

                half haloGain = lerp(0.54h, 0.72h, (half)_FullAwakened);
                half coreGain = lerp(0.98h, 1.18h, (half)_FullAwakened);
                half3 ashLine = half3(0.38h, 0.42h, 0.46h);

                outRgb = saturate(
                    outRgb
                    + (half)goldHaloI * _GoldHaloColor.rgb * haloGain
                    + (half)goldCoreI * _GoldCoreColor.rgb * coreGain
                    + (half)unlitCrackI * ashLine * 0.38h
                );

                // 4. Soft organic brushstroke perimeter feathering (zero rectangular hard edges)
                float ex = min(u, 1.0 - u);
                float ey = min(v, 1.0 - v);
                float edgeNoise = 0.014 * sin(u * 27.0) * cos(v * 23.0);
                float fx = smoothstep(0.0, 1.0, saturate((ex + edgeNoise - 0.024) / max(0.02, _EdgeFeather)));
                float fy = smoothstep(0.0, 1.0, saturate((ey + edgeNoise - 0.024) / max(0.02, _EdgeFeather * 1.08)));
                float2 ecc = float2((u - 0.5) / 0.50, (v - 0.5) / 0.50);
                float ell = saturate(1.0 - pow(max(0.0001, dot(ecc, ecc)), 1.8));
                half alpha = saturate(baseTex.a * IN.color.a * (half)(fx * fy * (0.35 + 0.65 * pow(max(0.0001, ell), 0.45))));

                #ifdef UNITY_UI_CLIP_RECT
                float2 inside = step(_ClipRect.xy, IN.worldPos.xy) * step(IN.worldPos.xy, _ClipRect.zw);
                alpha *= (half)(inside.x * inside.y);
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001h);
                #endif

                return half4(outRgb * IN.color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
