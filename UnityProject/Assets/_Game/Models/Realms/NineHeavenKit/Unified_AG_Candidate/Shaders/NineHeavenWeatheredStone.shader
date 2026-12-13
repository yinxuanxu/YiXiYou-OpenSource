Shader "Zaomeng/NineHeaven/WeatheredStone"
{
    Properties
    {
        _Color ("Base Tint", Color) = (0.86, 0.85, 0.82, 1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Range(0, 2.0)) = 1.0
        _MetallicGlossMap ("Metallic (R) Smoothness (A)", 2D) = "black" {}
        _OcclusionMap ("Occlusion (G)", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0, 1)) = 0.85
        _GlossMapScale ("Smoothness Scale", Range(0, 1.5)) = 0.65

        [Header(World Space Macro Breakup)]
        _MacroScale ("Macro Noise Scale", Range(0.02, 0.5)) = 0.085
        _MacroVariation ("Macro Darkening/Variation", Range(0, 0.55)) = 0.24

        [Header(Upward Moss or Dust Overlay)]
        _TopColor ("Top Moss/Dust/Snow Color", Color) = (0.31, 0.36, 0.24, 1)
        _TopAmount ("Top Overlay Amount", Range(0, 1)) = 0.35
        _TopThreshold ("Top Normal Threshold", Range(0.2, 0.95)) = 0.62
        _TopSmoothness ("Top Overlay Smoothness", Range(0, 0.6)) = 0.14

        [Header(Damp Stone and Rain Puddles)]
        _Wetness ("Surface Dampness / Puddles", Range(0, 1)) = 0.22
        _PuddleScale ("Puddle Scale", Range(0.05, 0.8)) = 0.16
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _MetallicGlossMap;
        sampler2D _OcclusionMap;

        fixed4 _Color;
        half _BumpScale;
        half _OcclusionStrength;
        half _GlossMapScale;

        half _MacroScale;
        half _MacroVariation;

        fixed4 _TopColor;
        half _TopAmount;
        half _TopThreshold;
        half _TopSmoothness;

        half _Wetness;
        half _PuddleScale;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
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

        float Fbm2(float2 p)
        {
            float v = 0.0;
            v += 0.55 * ValueNoise(p);
            v += 0.30 * ValueNoise(p * 2.13 + 7.3);
            v += 0.15 * ValueNoise(p * 4.41 + 19.7);
            return v;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            fixed4 alb = tex2D(_MainTex, IN.uv_MainTex) * _Color;
            fixed4 mg = tex2D(_MetallicGlossMap, IN.uv_MainTex);
            half occ = lerp(1.0, tex2D(_OcclusionMap, IN.uv_MainTex).g, _OcclusionStrength);
            half3 nrm = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_MainTex), _BumpScale);

            // World-space multi-octave macro variation to break ALL repetitive stone tiling
            float macro = Fbm2(IN.worldPos.xz * _MacroScale + IN.worldPos.y * 0.04);
            float grime = Fbm2(IN.worldPos.xz * (_MacroScale * 2.7) + float2(13.1, 29.4));
            float macroFactor = lerp(1.0 - _MacroVariation, 1.0 + _MacroVariation * 0.35, macro);
            float3 col = alb.rgb * macroFactor * lerp(0.86, 1.05, grime);

            // Upward-facing moss/dust/snow blending using world-space normal
            float3 wNorm = WorldNormalVector(IN, nrm);
            float upMask = smoothstep(_TopThreshold, _TopThreshold + 0.24, wNorm.y + (macro - 0.5) * 0.32);
            float topBlend = saturate(upMask * _TopAmount * smoothstep(0.28, 0.72, grime));
            col = lerp(col, _TopColor.rgb * lerp(0.82, 1.12, macro), topBlend);

            // Subtle rainwater dampness / puddle sheen on upward stone surfaces
            float puddleNoise = Fbm2(IN.worldPos.xz * _PuddleScale + float2(4.7, 11.2));
            float puddleMask = smoothstep(0.56, 0.78, puddleNoise) * saturate(wNorm.y * 1.4 - 0.4) * _Wetness;
            col *= lerp(1.0, 0.74, puddleMask);

            half smoothVal = saturate(mg.a * _GlossMapScale);
            smoothVal = lerp(smoothVal, _TopSmoothness, topBlend);
            smoothVal = lerp(smoothVal, 0.88, puddleMask);

            // Flattened normals slightly inside rainwater puddles
            nrm = normalize(lerp(nrm, half3(0, 0, 1), puddleMask * 0.75));

            o.Albedo = col;
            o.Normal = nrm;
            o.Metallic = mg.r * (1.0 - topBlend);
            o.Smoothness = smoothVal;
            o.Occlusion = occ;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
