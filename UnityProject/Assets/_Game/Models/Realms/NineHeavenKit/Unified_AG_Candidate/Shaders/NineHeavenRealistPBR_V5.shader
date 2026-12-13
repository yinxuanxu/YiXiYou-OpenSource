Shader "Zaomeng/NineHeaven/RealistPBR_V5"
{
    Properties
    {
        _Color ("Base Tint", Color) = (0.94, 0.94, 0.93, 1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _MetallicGlossMap ("Metallic(R) Smooth(A)", 2D) = "black" {}
        _OcclusionMap ("Cavity AO (G)", 2D) = "white" {}
        _GeoAOMap ("Optional Mesh UV Geo AO", 2D) = "white" {}
        _GeoAOStrength ("Mesh UV Geo AO Strength", Range(0, 1)) = 0.0
        _SkyDomeTex ("Panoramic Sky Reflection Map", 2D) = "white" {}

        [Header(TriPlanar Anti Tiling and Relief)]
        _UseMeshUV ("Use Mesh UV (0 Triplanar 1 MeshUV)", Range(0, 1)) = 0.0
        _Desaturate ("Color Desaturation (Antique)", Range(0, 1)) = 0.0
        _TileScale ("World Tile Scale (per meter)", Range(0.03, 1.5)) = 0.22
        _AntiTileBlend ("Dual Octave Anti Tiling Mix", Range(0, 0.65)) = 0.28
        _DetailScale ("Micro Detail Scale Mult", Range(1.5, 6.0)) = 3.2
        _DetailStrength ("Micro Detail Strength", Range(0, 0.6)) = 0.24
        _BumpScale ("Normal Relief Strength", Range(0, 2.2)) = 1.32
        _TriBlend ("Tri-Planar Sharpness", Range(1.5, 8.0)) = 4.8
        _GlossScale ("Smoothness Scale", Range(0, 1.5)) = 0.72
        _VerticalDarken ("Riser vs Tread Skylight Split", Range(0, 0.45)) = 0.16

        [Header(Moss Cushions Iron Veins and Fallen Needles)]
        _MacroScale ("Macro Weathering Scale", Range(0.015, 0.35)) = 0.055
        _MacroVar ("Macro Value Variation", Range(0, 0.55)) = 0.26
        _CreviceColor ("Crevice Earth and Moss Color", Color) = (0.17, 0.18, 0.13, 1)
        _CreviceStrength ("Crevice Darkening and Moss", Range(0, 1)) = 0.48
        _TopColor ("Upward Velvety Moss Cushion Color", Color) = (0.24, 0.28, 0.14, 1)
        _TopAmount ("Upward Moss Cushion Strength", Range(0, 1)) = 0.38
        _TopThreshold ("Upward Normal Threshold", Range(0.25, 0.92)) = 0.58
        _IronStreakColor ("Subtle Cliff Mineral Vein Color", Color) = (0.46, 0.32, 0.24, 1)
        _IronStreakStrength ("Cliff Mineral Vein Strength", Range(0, 0.45)) = 0.0
        _EdgeLitterColor ("Fallen Pine Needle Edge Litter", Color) = (0.25, 0.18, 0.11, 1)
        _EdgeLitterStrength ("Path Edge Litter Strength", Range(0, 1)) = 0.0
        _PathHalfWidth ("Path Half Width (meters)", Range(1.0, 6.0)) = 3.1

        [Header(True Mirror Rainwater Puddles and Wet Sheen)]
        _Wetness ("General Dampness Strength", Range(0, 1.2)) = 0.50
        _PuddleScale ("Puddle Patch Scale", Range(0.05, 0.6)) = 0.14
        _PuddleThresh ("Mirror Puddle Threshold", Range(0.30, 0.95)) = 0.62
        _PuddleStrength ("Mirror Sky Puddle Strength", Range(0, 1.5)) = 0.0
        _SkyReflTint ("Sky Reflection Tint", Color) = (0.94, 0.97, 1.00, 1)
        _CenterWearBoost ("Worn Center Path Boost", Range(0, 1)) = 0.0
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
        sampler2D _SkyDomeTex;

        fixed4 _Color;
        half _GeoAOStrength;
        half _UseMeshUV;
        half _Desaturate;
        float _TileScale;
        half _AntiTileBlend;
        float _DetailScale;
        half _DetailStrength;
        half _BumpScale;
        half _TriBlend;
        half _GlossScale;
        half _VerticalDarken;

        float _MacroScale;
        half _MacroVar;
        fixed4 _CreviceColor;
        half _CreviceStrength;
        fixed4 _TopColor;
        half _TopAmount;
        half _TopThreshold;
        fixed4 _IronStreakColor;
        half _IronStreakStrength;
        fixed4 _EdgeLitterColor;
        half _EdgeLitterStrength;
        float _PathHalfWidth;

        half _Wetness;
        float _PuddleScale;
        half _PuddleThresh;
        half _PuddleStrength;
        fixed4 _SkyReflTint;
        half _CenterWearBoost;

        struct Input
        {
            float2 uv_MainTex;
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

        float2 RotUV(float2 uv)
        {
            return float2(uv.x * 0.80 - uv.y * 0.60, uv.x * 0.60 + uv.y * 0.80);
        }

        float3 SampleSkyEquirect(float3 reflDir)
        {
            float3 d = normalize(reflDir);
            float u = atan2(d.x, d.z) / (2.0 * 3.14159265) + 0.5;
            float elev = asin(clamp(d.y, 0.0, 1.0)) / (0.5 * 3.14159265);
            float v = saturate(elev * 1.35 + 0.12);
            float3 raw = tex2D(_SkyDomeTex, float2(u, v)).rgb;
            // Emphasize luminous overcast sky breaks reflected in rainwater puddles!
            float lum = dot(raw, float3(0.3, 0.59, 0.11));
            return lerp(float3(0.55, 0.62, 0.70), float3(1.18, 1.22, 1.26), smoothstep(0.18, 0.88, lum)) * _SkyReflTint.rgb;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 wnRaw = WorldNormalVector(IN, float3(0, 0, 1));
            float wnLenSq = dot(wnRaw, wnRaw);
            float3 wn = (wnLenSq > 1e-5) ? (wnRaw * rsqrt(wnLenSq)) : float3(0, 1, 0);

            // 100% NaN-proof tangent basis guard
            float3 tRaw = WorldNormalVector(IN, float3(1, 0, 0));
            float3 bRaw = WorldNormalVector(IN, float3(0, 1, 0));
            float tLenSq = dot(tRaw, tRaw);
            float bLenSq = dot(bRaw, bRaw);
            bool validTBN = (tLenSq > 1e-4) && (bLenSq > 1e-4);
            float3 tDir = validTBN ? (tRaw * rsqrt(tLenSq)) : normalize(cross(abs(wn.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0), wn));
            float3 bDir = validTBN ? (bRaw * rsqrt(bLenSq)) : cross(wn, tDir);

            float3 blend = pow(abs(wn), _TriBlend);
            blend /= max(blend.x + blend.y + blend.z, 1e-4);

            float2 uvX = IN.worldPos.zy * _TileScale;
            float2 uvY = IN.worldPos.xz * _TileScale;
            float2 uvZ = IN.worldPos.xy * _TileScale;

            float3 alb;
            float cavAO;
            float smoothVal;
            float3 worldPerturbed;

            if (_UseMeshUV > 0.5)
            {
                alb = tex2D(_MainTex, IN.uv_MainTex).rgb;
                cavAO = tex2D(_OcclusionMap, IN.uv_MainTex).g;
                smoothVal = tex2D(_MetallicGlossMap, IN.uv_MainTex).a * _GlossScale;
                float3 tnM = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_MainTex), _BumpScale);
                worldPerturbed = normalize(tDir * tnM.x + bDir * tnM.y + wn * max(0.08, tnM.z));
            }
            else
            {
                alb = tex2D(_MainTex, uvX).rgb * blend.x
                    + tex2D(_MainTex, uvY).rgb * blend.y
                    + tex2D(_MainTex, uvZ).rgb * blend.z;

                // Dual-octave rotated anti-tiling pass (kills repetition across 100m sheer cliffs!)
                if (_AntiTileBlend > 0.01)
                {
                    float2 rX = RotUV(uvX * 0.41) + float2(3.1, 7.4);
                    float2 rY = RotUV(uvY * 0.41) + float2(5.7, 2.3);
                    float2 rZ = RotUV(uvZ * 0.41) + float2(1.9, 8.2);
                    float3 alb2 = tex2D(_MainTex, rX).rgb * blend.x
                                + tex2D(_MainTex, rY).rgb * blend.y
                                + tex2D(_MainTex, rZ).rgb * blend.z;
                    alb = lerp(alb, alb2, _AntiTileBlend);
                }

                // High-frequency crisp granite grain detail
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
            if (_Desaturate > 0.005)
            {
                float gAlb = dot(alb, float3(0.299, 0.587, 0.114));
                alb = lerp(alb, float3(gAlb, gAlb * 0.99, gAlb * 0.97), _Desaturate);
            }
            float geoAO = lerp(1.0, tex2D(_GeoAOMap, IN.uv_GeoAOMap).g, _GeoAOStrength);

            // Macro weathering + vertical riser vs horizontal tread skylight contrast!
            float macro = Fbm2(IN.worldPos.xz * _MacroScale + IN.worldPos.y * 0.045);
            float grime = Fbm2(IN.worldPos.xz * (_MacroScale * 2.5) + float2(11.3, 27.1));
            float3 col = alb * _Color.rgb * lerp(1.0 - _MacroVar, 1.0 + _MacroVar * 0.25, macro);
            col *= lerp(0.84, 1.06, grime);

            // Crisp directional skylight split: horizontal treads/ledges catch bright sky, vertical risers sit grounded!
            float upSkyFactor = saturate(wn.y * 0.8 + 0.2);
            col *= lerp(1.0 - _VerticalDarken, 1.0 + _VerticalDarken * 0.45, upSkyFactor);

            // Optional subtle warm terracotta-iron cliff mineral veins (exact T2.png sheer right cliff character!)
            if (_IronStreakStrength > 0.005)
            {
                float streakN = Fbm2(float2(IN.worldPos.x * 0.08 + IN.worldPos.z * 0.08, IN.worldPos.y * 0.035));
                float streakMask = smoothstep(0.56, 0.80, streakN) * (1.0 - saturate(wn.y * 1.5)) * _IronStreakStrength;
                col = lerp(col, _IronStreakColor.rgb * lerp(0.85, 1.15, macro), streakMask);
            }

            // Pack damp dark soil & moss into joints & cavities
            float creviceMask = saturate((1.0 - cavAO) * 1.85) * _CreviceStrength;
            col = lerp(col, _CreviceColor.rgb * lerp(0.8, 1.15, grime), creviceMask);

            // Upward velvety moss cushions (matching T1.png mossy pedestal & balustrade cushions!)
            float upMask = smoothstep(_TopThreshold, _TopThreshold + 0.22, worldPerturbed.y + (macro - 0.5) * 0.28);
            float mossBlend = saturate(upMask * _TopAmount * smoothstep(0.32, 0.76, grime));

            // Optional path-edge fallen pine needles & damp dark earth (S1/S2 axis-guided + universal patchy litter on J1/T2/T3-T9 plazas!)
            float edgeFactor = 0.0;
            float litterBlend = 0.0;
            float centerWear = 1.0;
            if (_CenterWearBoost > 0.01 || _EdgeLitterStrength > 0.01)
            {
                float inT1Axis = smoothstep(66.0, 58.0, IN.worldPos.z) * smoothstep(-4.0, 1.0, IN.worldPos.z) * smoothstep(6.5, 4.2, abs(IN.worldPos.x));
                float axisEdge = smoothstep(_PathHalfWidth * 0.44, _PathHalfWidth * 0.96, abs(IN.worldPos.x));
                float patchEdge = smoothstep(0.54, 0.80, Fbm2(IN.worldPos.xz * 0.16 + float2(17.3, 4.9)));
                edgeFactor = lerp(patchEdge * 0.72, axisEdge, inT1Axis);
                centerWear = lerp(1.0 - patchEdge * 0.35, 1.0 - axisEdge * 0.82, inT1Axis);
                mossBlend = saturate(mossBlend + edgeFactor * 0.32 * _CenterWearBoost * smoothstep(0.28, 0.72, grime) * saturate(wn.y));
                float litterNoise = Fbm2(IN.worldPos.xz * 0.58 + float2(3.7, 9.1));
                litterBlend = saturate(edgeFactor * _EdgeLitterStrength * smoothstep(0.28, 0.70, litterNoise) * saturate(wn.y * 1.4));
            }
            col = lerp(col, _TopColor.rgb * lerp(0.76, 1.14, macro), mossBlend);
            col = lerp(col, _EdgeLitterColor.rgb * lerp(0.75, 1.15, grime), litterBlend);

            // === TRUE MIRROR RAINWATER PUDDLES + OVERCAST WET-STONE SKY REFLECTION ===
            float puddleNoise = Fbm2(IN.worldPos.xz * _PuddleScale + float2(5.2, 13.8));
            float flatUp = saturate((wn.y - 0.82) * 5.5);

            // General damp glossy stone sheen (subtle — preserves 75% earthy textured stone!)
            float wetMask = smoothstep(0.36, 0.74, puddleNoise + centerWear * 0.14 * _CenterWearBoost)
                          * saturate(worldPerturbed.y * 1.5 - 0.45)
                          * saturate(_Wetness) * (1.0 - mossBlend * 0.9) * (1.0 - litterBlend * 0.9);

            // Crisp irregular rainwater puddles pooling ONLY in shallow worn flagstone pockets (~18-25% coverage, NEVER solid white marble!)
            float puddlePatch = Fbm2(IN.worldPos.xz * (_PuddleScale * 1.35) + float2(13.7, 2.9));
            float puddleField = puddleNoise * 0.62 + puddlePatch * 0.38;
            float puddleMask = smoothstep(_PuddleThresh, _PuddleThresh + 0.09, puddleField + centerWear * 0.12 * _CenterWearBoost)
                             * flatUp * saturate(_PuddleStrength) * (1.0 - mossBlend) * (1.0 - litterBlend) * (1.0 - creviceMask * 0.78);

            // Wet/submerged stone darkens noticeably while reflecting bright sky ONLY at realistic Fresnel grazing angles!
            col *= lerp(1.0, 0.76, wetMask * 0.78);
            col *= lerp(1.0, 0.56, puddleMask);
            smoothVal = lerp(smoothVal, 0.12, saturate(mossBlend + litterBlend));
            smoothVal = lerp(smoothVal, 0.80, saturate(wetMask));
            smoothVal = lerp(smoothVal, 0.96, saturate(puddleMask));

            // Flatten puddle surface normal strictly horizontal like standing water!
            float3 finalWorldN = normalize(lerp(worldPerturbed, wn, saturate(wetMask * 0.45 + puddleMask * 0.95)));
            float3 viewWorld = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float ndotv = saturate(dot(finalWorldN, viewWorld));
            // Realistic water Fresnel (F0 = 0.04, strong grazing reflection in CAM_01/T1 without turning top-down tiles white!)
            float fresnel = 0.04 + 0.96 * pow(1.0 - ndotv, 3.2);

            // Sample actual panoramic overcast sky along physical reflection vector R!
            float3 reflDir = reflect(-viewWorld, finalWorldN);
            float3 skyRefl = SampleSkyEquirect(reflDir);
            float reflWeight = saturate(wetMask * fresnel * 0.24 + puddleMask * lerp(0.14, 0.78, fresnel) * _PuddleStrength);

            float3 tanNormal = validTBN
                ? normalize(float3(
                    dot(finalWorldN, tDir),
                    dot(finalWorldN, bDir),
                    max(0.08, dot(finalWorldN, wn))
                ))
                : float3(0, 0, 1);

            o.Albedo = col;
            o.Normal = tanNormal;
            o.Metallic = 0.0;
            o.Smoothness = saturate(smoothVal);
            o.Occlusion = saturate(cavAO * geoAO);
            o.Emission = skyRefl * reflWeight;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
