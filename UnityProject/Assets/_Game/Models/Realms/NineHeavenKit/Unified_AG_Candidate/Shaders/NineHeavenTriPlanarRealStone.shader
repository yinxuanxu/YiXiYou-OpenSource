Shader "Zaomeng/NineHeaven/TriPlanarRealStone"
{
    Properties
    {
        _Color ("Base Tint", Color) = (0.90, 0.90, 0.88, 1)
        _MainTex ("Tri-Planar Albedo (RGB)", 2D) = "white" {}
        _BumpMap ("Tri-Planar Normal", 2D) = "bump" {}
        _MetallicGlossMap ("Tri-Planar Metallic(R) Smooth(A)", 2D) = "black" {}
        _OcclusionMap ("Tri-Planar Cavity AO", 2D) = "white" {}
        _GeoAOMap ("Optional Mesh UV Geo AO", 2D) = "white" {}
        _GeoAOStrength ("Mesh UV Geo AO Strength", Range(0, 1)) = 0.0

        _TileScale ("World Tile Scale (per meter)", Range(0.05, 1.5)) = 0.24
        _DetailScale ("Micro Detail Scale Mult", Range(1.5, 6.0)) = 3.2
        _DetailStrength ("Micro Detail Strength", Range(0, 0.6)) = 0.24
        _BumpScale ("Normal Relief Strength", Range(0, 2.2)) = 1.15
        _TriBlend ("Tri-Planar Sharpness", Range(1.5, 8.0)) = 4.5
        _GlossScale ("Smoothness Scale", Range(0, 1.5)) = 0.72

        [Header(World Macro Weathering and Moss)]
        _MacroScale ("Macro Grime Scale", Range(0.02, 0.35)) = 0.065
        _MacroVar ("Macro Variation", Range(0, 0.55)) = 0.28
        _TopColor ("Upward Moss/Lichen Tint", Color) = (0.28, 0.33, 0.21, 1)
        _TopAmount ("Upward Moss Strength", Range(0, 1)) = 0.34
        _TopThreshold ("Upward Normal Threshold", Range(0.25, 0.92)) = 0.60

        [Header(Overcast Wet Stone Horizontal Sheen)]
        _Wetness ("Horizontal Wet Sheen", Range(0, 1)) = 0.38
        _PuddleScale ("Damp Patch Scale", Range(0.05, 0.6)) = 0.14
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 250

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _MetallicGlossMap;
        sampler2D _OcclusionMap;
        sampler2D _GeoAOMap;

        fixed4 _Color;
        half _GeoAOStrength;
        float _TileScale;
        float _DetailScale;
        half _DetailStrength;
        half _BumpScale;
        half _TriBlend;
        half _GlossScale;

        float _MacroScale;
        half _MacroVar;
        fixed4 _TopColor;
        half _TopAmount;
        half _TopThreshold;

        half _Wetness;
        float _PuddleScale;

        struct Input
        {
            float2 uv_GeoAOMap;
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
            float v = 0.55 * ValueNoise(p);
            v += 0.30 * ValueNoise(p * 2.17 + 7.3);
            v += 0.15 * ValueNoise(p * 4.43 + 19.1);
            return v;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 wn = normalize(WorldNormalVector(IN, float3(0, 0, 1)));
            float3 blend = pow(abs(wn), _TriBlend);
            blend /= max(blend.x + blend.y + blend.z, 1e-4);

            // World-space Tri-Planar UVs (meters * TileScale -> 100% immune to stretched mesh UVs!)
            float2 uvX = IN.worldPos.zy * _TileScale;
            float2 uvY = IN.worldPos.xz * _TileScale;
            float2 uvZ = IN.worldPos.xy * _TileScale;

            // Base photorealistic Albedo
            float3 albX = tex2D(_MainTex, uvX).rgb;
            float3 albY = tex2D(_MainTex, uvY).rgb;
            float3 albZ = tex2D(_MainTex, uvZ).rgb;
            float3 alb = albX * blend.x + albY * blend.y + albZ * blend.z;

            // High-frequency micro rock grain overlay (crisp even at 30 cm!)
            float3 detX = tex2D(_MainTex, uvX * _DetailScale).rgb;
            float3 detY = tex2D(_MainTex, uvY * _DetailScale).rgb;
            float3 detZ = tex2D(_MainTex, uvZ * _DetailScale).rgb;
            float3 det = detX * blend.x + detY * blend.y + detZ * blend.z;
            float detLum = dot(det, float3(0.33, 0.34, 0.33));
            alb *= lerp(1.0, (detLum * 1.35 + 0.32), _DetailStrength);

            // Cavity AO + Optional Mesh Geo AO
            float aoX = tex2D(_OcclusionMap, uvX).g;
            float aoY = tex2D(_OcclusionMap, uvY).g;
            float aoZ = tex2D(_OcclusionMap, uvZ).g;
            float cavAO = aoX * blend.x + aoY * blend.y + aoZ * blend.z;
            float geoAO = lerp(1.0, tex2D(_GeoAOMap, IN.uv_GeoAOMap).g, _GeoAOStrength);

            // Smoothness from Tri-Planar MS map
            float smX = tex2D(_MetallicGlossMap, uvX).a;
            float smY = tex2D(_MetallicGlossMap, uvY).a;
            float smZ = tex2D(_MetallicGlossMap, uvZ).a;
            float smoothVal = (smX * blend.x + smY * blend.y + smZ * blend.z) * _GlossScale;

            // Proper Whiteout World-Space Tri-Planar Normal Blending -> Transform to Mesh Tangent Space!
            float3 tnX = UnpackScaleNormal(tex2D(_BumpMap, uvX), _BumpScale);
            float3 tnY = UnpackScaleNormal(tex2D(_BumpMap, uvY), _BumpScale);
            float3 tnZ = UnpackScaleNormal(tex2D(_BumpMap, uvZ), _BumpScale);

            float3 nX = float3(wn.x >= 0 ? tnX.z : -tnX.z, tnX.y, tnX.x);
            float3 nY = float3(tnY.x, wn.y >= 0 ? tnY.z : -tnY.z, tnY.y);
            float3 nZ = float3(tnZ.x, tnZ.y, wn.z >= 0 ? tnZ.z : -tnZ.z);
            float3 worldPerturbed = normalize(nX * blend.x + nY * blend.y + nZ * blend.z + wn * 0.35);

            // World-space macro weathering & grime
            float macro = Fbm2(IN.worldPos.xz * _MacroScale + IN.worldPos.y * 0.045);
            float grime = Fbm2(IN.worldPos.xz * (_MacroScale * 2.4) + float2(11.3, 27.1));
            float3 col = alb * _Color.rgb * lerp(1.0 - _MacroVar, 1.0 + _MacroVar * 0.28, macro);
            col *= lerp(0.84, 1.04, grime);

            // Upward-facing moss / mountain dust accumulation
            float upMask = smoothstep(_TopThreshold, _TopThreshold + 0.25, worldPerturbed.y + (macro - 0.5) * 0.28);
            float mossBlend = saturate(upMask * _TopAmount * smoothstep(0.32, 0.76, grime));
            col = lerp(col, _TopColor.rgb * lerp(0.78, 1.15, macro), mossBlend);

            // Overcast wet-stone sheen on horizontal worn surfaces (matches T1.png & A_还阳洞口 bright stone sheen!)
            float dampNoise = Fbm2(IN.worldPos.xz * _PuddleScale + float2(5.2, 13.8));
            float wetMask = smoothstep(0.32, 0.68, dampNoise) * saturate(worldPerturbed.y * 1.5 - 0.45) * _Wetness * (1.0 - mossBlend);
            col *= lerp(1.0, 0.84, wetMask);
            smoothVal = lerp(smoothVal, 0.14, mossBlend);
            smoothVal = lerp(smoothVal, 0.88, wetMask);
            worldPerturbed = normalize(lerp(worldPerturbed, wn, wetMask * 0.65));

            // Project final world-space perturbed normal cleanly into mesh tangent space (ZERO extra interpolators!)
            float3 tDir = normalize(WorldNormalVector(IN, float3(1, 0, 0)));
            float3 bDir = normalize(WorldNormalVector(IN, float3(0, 1, 0)));
            float3 tanNormal = normalize(float3(
                dot(worldPerturbed, tDir),
                dot(worldPerturbed, bDir),
                max(0.05, dot(worldPerturbed, wn))
            ));

            o.Albedo = col;
            o.Normal = tanNormal;
            o.Metallic = 0.0;
            o.Smoothness = saturate(smoothVal);
            o.Occlusion = saturate(cavAO * geoAO);
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
