Shader "Zaomeng/NineHeaven/RealistPBR_V3"
{
    Properties
    {
        _Color ("Base Tint", Color) = (0.94, 0.90, 0.85, 1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _MetallicGlossMap ("Metallic(R) Smooth(A)", 2D) = "black" {}
        _OcclusionMap ("Cavity AO (G)", 2D) = "white" {}
        _GeoAOMap ("Optional Mesh UV Geo AO", 2D) = "white" {}
        _GeoAOStrength ("Mesh UV Geo AO Strength", Range(0, 1)) = 0.0

        [Header(Mapping Mode)]
        _UseMeshUV ("0=World TriPlanar, 1=Mesh UV Aligned", Range(0, 1)) = 0.0
        _UVScale ("Mesh UV Tiling", Float) = 1.0
        _TileScale ("World Tile Scale (per meter)", Range(0.04, 1.5)) = 0.22
        _DetailScale ("Micro Detail Scale Mult", Range(1.5, 6.0)) = 3.2
        _DetailStrength ("Micro Detail Strength", Range(0, 0.6)) = 0.22
        _BumpScale ("Normal Relief Strength", Range(0, 2.2)) = 1.25
        _TriBlend ("Tri-Planar Sharpness", Range(1.5, 8.0)) = 4.5
        _GlossScale ("Smoothness Scale", Range(0, 1.5)) = 0.78

        [Header(Concept Palette Weathering and Crevice Moss)]
        _MacroScale ("Macro Weathering Scale", Range(0.02, 0.35)) = 0.065
        _MacroVar ("Macro Value Variation", Range(0, 0.55)) = 0.28
        _CreviceColor ("Crevice Earth and Moss Color", Color) = (0.16, 0.14, 0.10, 1)
        _CreviceStrength ("Crevice Darkening and Moss", Range(0, 1)) = 0.45
        _TopColor ("Upward Olive Moss Tint", Color) = (0.24, 0.25, 0.15, 1)
        _TopAmount ("Upward Moss Strength", Range(0, 1)) = 0.30
        _TopThreshold ("Upward Normal Threshold", Range(0.25, 0.92)) = 0.62

        [Header(Direct Overcast Sky Fresnel Wet Stone Sheen)]
        _Wetness ("Horizontal Wet Sheen Strength", Range(0, 1.2)) = 0.55
        _PuddleScale ("Damp Patch Scale", Range(0.05, 0.6)) = 0.12
        _SkyReflColor ("Wet Sky Reflection Tint", Color) = (0.86, 0.90, 0.95, 1)
        _WetSpecBoost ("Direct Sky Fresnel Sheen Boost", Range(0, 1.5)) = 0.42
        _CenterWearBoost ("Worn Center Path Wetness Boost", Range(0, 1)) = 0.0
        _PathHalfWidth ("Path Half Width (meters)", Range(1.0, 6.0)) = 3.2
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
        half _UseMeshUV;
        float _UVScale;
        float _TileScale;
        float _DetailScale;
        half _DetailStrength;
        half _BumpScale;
        half _TriBlend;
        half _GlossScale;

        float _MacroScale;
        half _MacroVar;
        fixed4 _CreviceColor;
        half _CreviceStrength;
        fixed4 _TopColor;
        half _TopAmount;
        half _TopThreshold;

        half _Wetness;
        float _PuddleScale;
        fixed4 _SkyReflColor;
        half _WetSpecBoost;
        half _CenterWearBoost;
        float _PathHalfWidth;

        struct Input
        {
            float2 uv_MainTex;
            float2 uv_GeoAOMap;
            float3 worldPos;
            float3 worldNormal;
            float3 viewDir;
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
            float3 wnRaw = WorldNormalVector(IN, float3(0, 0, 1));
            float wnLenSq = dot(wnRaw, wnRaw);
            float3 wn = (wnLenSq > 1e-5) ? (wnRaw * rsqrt(wnLenSq)) : float3(0, 1, 0);

            // 100% NaN-proof tangent basis guard (prevents ANY pitch-black faces on bevels/cores with zero tangents!)
            float3 tRaw = WorldNormalVector(IN, float3(1, 0, 0));
            float3 bRaw = WorldNormalVector(IN, float3(0, 1, 0));
            float tLenSq = dot(tRaw, tRaw);
            float bLenSq = dot(bRaw, bRaw);
            bool validTBN = (tLenSq > 1e-4) && (bLenSq > 1e-4);
            float3 tDir = validTBN ? (tRaw * rsqrt(tLenSq)) : normalize(cross(abs(wn.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0), wn));
            float3 bDir = validTBN ? (bRaw * rsqrt(bLenSq)) : cross(wn, tDir);

            float3 alb;
            float cavAO;
            float smoothVal;
            float3 worldPerturbed;

            if (_UseMeshUV > 0.5)
            {
                // Mesh-UV Aligned Mode (Monolithic Stair Slabs & Flagstone Paving - ZERO brick seams slicing across steps!)
                float2 uv = IN.uv_MainTex * _UVScale;
                alb = tex2D(_MainTex, uv).rgb;
                float3 det = tex2D(_MainTex, uv * _DetailScale).rgb;
                float detLum = dot(det, float3(0.33, 0.34, 0.33));
                alb *= lerp(1.0, (detLum * 1.32 + 0.34), _DetailStrength);

                cavAO = tex2D(_OcclusionMap, uv).g;
                smoothVal = tex2D(_MetallicGlossMap, uv).a * _GlossScale;
                float3 tn = UnpackScaleNormal(tex2D(_BumpMap, uv), _BumpScale);
                worldPerturbed = normalize(tDir * tn.x + bDir * tn.y + wn * tn.z);
            }
            else
            {
                // World-Space Tri-Planar Mode (Cliffs, Caves, Karst Spires, Walls - 100% immune to stretched UVs!)
                float3 blend = pow(abs(wn), _TriBlend);
                blend /= max(blend.x + blend.y + blend.z, 1e-4);

                float2 uvX = IN.worldPos.zy * _TileScale;
                float2 uvY = IN.worldPos.xz * _TileScale;
                float2 uvZ = IN.worldPos.xy * _TileScale;

                alb = tex2D(_MainTex, uvX).rgb * blend.x
                    + tex2D(_MainTex, uvY).rgb * blend.y
                    + tex2D(_MainTex, uvZ).rgb * blend.z;

                float3 det = tex2D(_MainTex, uvX * _DetailScale).rgb * blend.x
                           + tex2D(_MainTex, uvY * _DetailScale).rgb * blend.y
                           + tex2D(_MainTex, uvZ * _DetailScale).rgb * blend.z;
                float detLum = dot(det, float3(0.33, 0.34, 0.33));
                alb *= lerp(1.0, (detLum * 1.32 + 0.34), _DetailStrength);

                cavAO = tex2D(_OcclusionMap, uvX).g * blend.x
                      + tex2D(_OcclusionMap, uvY).g * blend.y
                      + tex2D(_OcclusionMap, uvZ).g * blend.z;

                smoothVal = (tex2D(_MetallicGlossMap, uvX).a * blend.x
                           + tex2D(_MetallicGlossMap, uvY).a * blend.y
                           + tex2D(_MetallicGlossMap, uvZ).a * blend.z) * _GlossScale;

                float3 tnX = UnpackScaleNormal(tex2D(_BumpMap, uvX), _BumpScale);
                float3 tnY = UnpackScaleNormal(tex2D(_BumpMap, uvY), _BumpScale);
                float3 tnZ = UnpackScaleNormal(tex2D(_BumpMap, uvZ), _BumpScale);
                float3 nX = float3(wn.x >= 0 ? tnX.z : -tnX.z, tnX.y, tnX.x);
                float3 nY = float3(tnY.x, wn.y >= 0 ? tnY.z : -tnY.z, tnY.y);
                float3 nZ = float3(tnZ.x, tnZ.y, wn.z >= 0 ? tnZ.z : -tnZ.z);
                worldPerturbed = normalize(nX * blend.x + nY * blend.y + nZ * blend.z + wn * 0.35);
            }

            float geoAO = lerp(1.0, tex2D(_GeoAOMap, IN.uv_GeoAOMap).g, _GeoAOStrength);

            // World-space macro weathering & grime (breaks tiling completely across 100m!)
            float macro = Fbm2(IN.worldPos.xz * _MacroScale + IN.worldPos.y * 0.045);
            float grime = Fbm2(IN.worldPos.xz * (_MacroScale * 2.5) + float2(11.3, 27.1));
            float3 col = alb * _Color.rgb * lerp(1.0 - _MacroVar, 1.0 + _MacroVar * 0.25, macro);
            col *= lerp(0.84, 1.05, grime);

            // Pack warm earthy dirt & dark moss organically into stone joints and cavities
            float creviceMask = saturate((1.0 - cavAO) * 1.85) * _CreviceStrength;
            col = lerp(col, _CreviceColor.rgb * lerp(0.8, 1.15, grime), creviceMask);

            // Upward-facing warm olive mountain moss & dust accumulation
            float upMask = smoothstep(_TopThreshold, _TopThreshold + 0.24, worldPerturbed.y + (macro - 0.5) * 0.26);
            float mossBlend = saturate(upMask * _TopAmount * smoothstep(0.34, 0.78, grime));
            // Optional path-edge dirt/moss thickening vs worn center path (on S1 floor & S2 stairs!)
            float edgeFactor = 0.0;
            if (_CenterWearBoost > 0.01)
            {
                float distFromAxis = abs(IN.worldPos.x);
                edgeFactor = smoothstep(_PathHalfWidth * 0.42, _PathHalfWidth * 0.96, distFromAxis) * _CenterWearBoost;
                mossBlend = saturate(mossBlend + edgeFactor * 0.45 * smoothstep(0.28, 0.72, grime) * saturate(wn.y));
            }
            col = lerp(col, _TopColor.rgb * lerp(0.75, 1.12, macro), mossBlend);

            // Damp worn stone & direct overcast sky Fresnel sheen (recreates A_还阳洞口 & T1.png luminous silver-wet treads!)
            float dampNoise = Fbm2(IN.worldPos.xz * _PuddleScale + float2(5.2, 13.8));
            float centerWear = (_CenterWearBoost > 0.01) ? (1.0 - edgeFactor * 0.85) : 1.0;
            float wetMask = smoothstep(0.26, 0.68, dampNoise + centerWear * 0.16 * _CenterWearBoost)
                          * saturate(worldPerturbed.y * 1.55 - 0.48)
                          * saturate(_Wetness) * (1.0 - mossBlend * 0.9) * (1.0 - creviceMask * 0.8);

            // Wet stone darkens slightly in albedo while gaining crisp mirror-like sky reflection at grazing angles!
            col *= lerp(1.0, 0.78, wetMask * 0.85);
            smoothVal = lerp(smoothVal, 0.12, mossBlend);
            smoothVal = lerp(smoothVal, 0.90, saturate(wetMask));
            worldPerturbed = normalize(lerp(worldPerturbed, wn, wetMask * 0.72));

            // Physical grazing Schlick Fresnel overcast sky sheen on horizontal wet stone!
            float3 viewWorld = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float ndotv = saturate(dot(worldPerturbed, viewWorld));
            float fresnel = 0.08 + 0.92 * pow(1.0 - ndotv, 2.8);
            // Sky sheen concentrates where damp worn treads face the open sky
            float skySheen = wetMask * fresnel * _WetSpecBoost * saturate(worldPerturbed.y * 1.2);

            // Project final world-space perturbed normal cleanly into mesh tangent space (safe fallback if TBN invalid!)
            float3 tanNormal = validTBN
                ? normalize(float3(
                    dot(worldPerturbed, tDir),
                    dot(worldPerturbed, bDir),
                    max(0.08, dot(worldPerturbed, wn))
                ))
                : float3(0, 0, 1);

            o.Albedo = col;
            o.Normal = tanNormal;
            o.Metallic = 0.0;
            o.Smoothness = saturate(smoothVal);
            o.Occlusion = saturate(cavAO * geoAO);
            o.Emission = _SkyReflColor.rgb * skySheen;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
