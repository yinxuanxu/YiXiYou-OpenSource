Shader "Zaomeng/NineHeaven/RealistPBR_V6"
{
    Properties
    {
        _Color ("Base Granite Tint", Color) = (0.94, 0.94, 0.92, 1)
        _MainTex ("Albedo (RGB)", 2D) = "white" {}
        _BumpMap ("Normal Map", 2D) = "bump" {}
        _MetallicGlossMap ("Metallic(R) Smooth(A)", 2D) = "black" {}
        _OcclusionMap ("Cavity AO (G)", 2D) = "white" {}
        _HeightMap ("Displacement / Height Map (R)", 2D) = "gray" {}
        _GeoAOMap ("Optional Mesh UV Geo AO", 2D) = "white" {}
        _GeoAOStrength ("Mesh UV Geo AO Strength", Range(0, 1)) = 0.0
        _SkyDomeTex ("Panoramic Sky Reflection Map", 2D) = "white" {}

        [Header(TriPlanar POM Depth and Photogrammetry Harmonization)]
        _UseMeshUV ("Use Mesh UV (0 Triplanar 1 MeshUV)", Range(0, 1)) = 0.0
        _Desaturate ("Color Desaturation (Harmonize Scans)", Range(0, 1)) = 0.0
        _AlbedoLift ("Scanned Albedo Value Lift", Range(0.5, 1.8)) = 1.0
        _TileScale ("World Tile Scale (per meter)", Range(0.03, 1.5)) = 0.22
        _AntiTileBlend ("Dual Octave Anti Tiling Mix", Range(0, 0.65)) = 0.24
        _ParallaxStrength ("POM Optical Relief Depth", Range(0, 0.06)) = 0.018
        _DetailScale ("Micro Detail Scale Mult", Range(1.5, 6.0)) = 3.2
        _DetailStrength ("Micro Detail Strength", Range(0, 0.6)) = 0.22
        _BumpScale ("Normal Relief Strength", Range(0, 2.4)) = 1.45
        _TriBlend ("Tri-Planar Sharpness", Range(1.5, 8.0)) = 4.8
        _GlossScale ("Smoothness Scale", Range(0, 1.5)) = 0.68
        _VerticalDarken ("Riser vs Tread Skylight Split", Range(0, 0.45)) = 0.18

        [Header(Huangshan Crustose Lichen Moss Veins and Fallen Litter)]
        _MacroScale ("Macro Weathering Scale", Range(0.015, 0.35)) = 0.065
        _MacroVar ("Macro Value Variation", Range(0, 0.55)) = 0.24
        _CreviceColor ("Crevice Earth and Moss Color", Color) = (0.14, 0.16, 0.11, 1)
        _CreviceStrength ("Crevice Darkening and Moss", Range(0, 1)) = 0.54
        _LichenColor ("Pale Crustose Lichen Speckle Color", Color) = (0.76, 0.78, 0.72, 1)
        _LichenAmount ("Crustose Lichen Coverage", Range(0, 1)) = 0.32
        _LichenScale ("Lichen Patch Frequency", Range(0.5, 6.0)) = 2.4
        _TopColor ("Upward Velvety Olive Moss Color", Color) = (0.21, 0.27, 0.12, 1)
        _TopAmount ("Upward Moss Cushion Strength", Range(0, 1)) = 0.42
        _TopThreshold ("Upward Normal Threshold", Range(0.25, 0.92)) = 0.56
        _IronStreakColor ("Cliff Terracotta Mineral Vein Color", Color) = (0.48, 0.29, 0.21, 1)
        _IronStreakStrength ("Cliff Mineral Vein Strength", Range(0, 0.55)) = 0.0
        _EdgeLitterColor ("Fallen Pine Needle and Leaf Litter", Color) = (0.26, 0.19, 0.12, 1)
        _EdgeLitterStrength ("Path Edge Litter Strength", Range(0, 1)) = 0.0
        _PathHalfWidth ("Path Half Width (meters)", Range(1.0, 6.0)) = 3.1

        [Header(True Mirror Rainwater Puddles and Reflection Probe Sheen)]
        _Wetness ("General Dampness Strength", Range(0, 1.2)) = 0.48
        _PuddleScale ("Puddle Patch Scale", Range(0.05, 0.6)) = 0.15
        _PuddleThresh ("Mirror Puddle Threshold", Range(0.30, 0.95)) = 0.65
        _PuddleStrength ("Mirror Sky Puddle Strength", Range(0, 1.5)) = 0.0
        _SkyReflTint ("Sky Reflection Tint", Color) = (0.94, 0.97, 1.00, 1)
        _CenterWearBoost ("Worn Center Path Boost", Range(0, 1)) = 0.0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        Cull [_Cull]

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5

        sampler2D _MainTex;
        sampler2D _BumpMap;
        sampler2D _MetallicGlossMap;
        sampler2D _OcclusionMap;
        sampler2D _HeightMap;
        sampler2D _GeoAOMap;
        sampler2D _SkyDomeTex;

        fixed4 _Color;
        half _GeoAOStrength;
        half _UseMeshUV;
        half _Desaturate;
        half _AlbedoLift;
        float _TileScale;
        half _AntiTileBlend;
        half _ParallaxStrength;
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
        fixed4 _LichenColor;
        half _LichenAmount;
        float _LichenScale;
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

        float2 RotUV(float2 uv)
        {
            return float2(uv.x * 0.80 - uv.y * 0.60, uv.x * 0.60 + uv.y * 0.80);
        }

        // 4-step iterative Parallax Occlusion Mapping for crisp optical mortar/crack depth!
        float2 PomUV(float2 uv, float2 viewOffset)
        {
            if (_ParallaxStrength <= 0.0005) return uv;
            float2 curUV = uv;
            float2 stepUV = viewOffset * (_ParallaxStrength * 0.25);
            [unroll]
            for (int k = 0; k < 4; k++)
            {
                float h = tex2D(_HeightMap, curUV).r;
                curUV -= stepUV * (0.5 - h);
            }
            return curUV;
        }

        float3 SampleSkyEquirect(float3 reflDir)
        {
            float3 d = normalize(reflDir);
            float u = atan2(d.x, d.z) / (2.0 * 3.14159265) + 0.5;
            float elev = asin(clamp(d.y, 0.0, 1.0)) / (0.5 * 3.14159265);
            float v = saturate(elev * 1.35 + 0.12);
            float3 raw = tex2D(_SkyDomeTex, float2(u, v)).rgb;
            float lum = dot(raw, float3(0.3, 0.59, 0.11));
            return lerp(float3(0.55, 0.62, 0.70), float3(1.16, 1.20, 1.24), smoothstep(0.18, 0.88, lum)) * _SkyReflTint.rgb;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 wnRaw = WorldNormalVector(IN, float3(0, 0, 1));
            float wnLenSq = dot(wnRaw, wnRaw);
            float3 wn = (wnLenSq > 1e-5) ? (wnRaw * rsqrt(wnLenSq)) : float3(0, 1, 0);

            float3 tRaw = WorldNormalVector(IN, float3(1, 0, 0));
            float3 bRaw = WorldNormalVector(IN, float3(0, 1, 0));
            float tLenSq = dot(tRaw, tRaw);
            float bLenSq = dot(bRaw, bRaw);
            bool validTBN = (tLenSq > 1e-4) && (bLenSq > 1e-4);
            float3 tDir = validTBN ? (tRaw * rsqrt(tLenSq)) : normalize(cross(abs(wn.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0), wn));
            float3 bDir = validTBN ? (bRaw * rsqrt(bLenSq)) : cross(wn, tDir);

            float3 viewWorld = normalize(_WorldSpaceCameraPos - IN.worldPos);
            float3 blend = pow(abs(wn), _TriBlend);
            blend /= max(blend.x + blend.y + blend.z, 1e-4);

            float2 uvX = PomUV(IN.worldPos.zy * _TileScale, viewWorld.zy / max(0.35, abs(viewWorld.x)));
            float2 uvY = PomUV(IN.worldPos.xz * _TileScale, viewWorld.xz / max(0.35, abs(viewWorld.y)));
            float2 uvZ = PomUV(IN.worldPos.xy * _TileScale, viewWorld.xy / max(0.35, abs(viewWorld.z)));

            float3 alb;
            float cavAO;
            float smoothVal;
            float3 worldPerturbed;

            if (_UseMeshUV > 0.5)
            {
                float3 vTan = normalize(IN.viewDir);
                float2 mUV = PomUV(IN.uv_MainTex, vTan.xy / max(0.35, abs(vTan.z)));
                alb = tex2D(_MainTex, mUV).rgb;
                cavAO = tex2D(_OcclusionMap, mUV).g;
                smoothVal = tex2D(_MetallicGlossMap, mUV).a * _GlossScale;
                float3 tnM = UnpackScaleNormal(tex2D(_BumpMap, mUV), _BumpScale);
                worldPerturbed = normalize(tDir * tnM.x + bDir * tnM.y + wn * max(0.08, tnM.z));
            }
            else
            {
                alb = tex2D(_MainTex, uvX).rgb * blend.x
                    + tex2D(_MainTex, uvY).rgb * blend.y
                    + tex2D(_MainTex, uvZ).rgb * blend.z;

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

            // Harmonize real-world photogrammetry rock scans into ONE unified Huangshan pale granite palette!
            alb = saturate(pow(max(alb, 0.001), lerp(1.0, 0.82, saturate(_AlbedoLift - 1.0))) * _AlbedoLift);
            if (_Desaturate > 0.005)
            {
                float gAlb = dot(alb, float3(0.299, 0.587, 0.114));
                alb = lerp(alb, float3(gAlb, gAlb * 0.995, gAlb * 0.975), _Desaturate);
            }
            float geoAO = lerp(1.0, tex2D(_GeoAOMap, IN.uv_GeoAOMap).g, _GeoAOStrength);

            float macro = Fbm2(IN.worldPos.xz * _MacroScale + IN.worldPos.y * 0.045);
            float grime = Fbm2(IN.worldPos.xz * (_MacroScale * 2.5) + float2(11.3, 27.1));
            float3 col = alb * _Color.rgb * lerp(1.0 - _MacroVar, 1.0 + _MacroVar * 0.25, macro);
            col *= lerp(0.84, 1.06, grime);

            // Crisp directional skylight split: horizontal treads/ledges catch bright sky, vertical risers sit grounded!
            float upSkyFactor = saturate(wn.y * 0.8 + 0.2);
            col *= lerp(1.0 - _VerticalDarken, 1.0 + _VerticalDarken * 0.42, upSkyFactor);

            // Pale Huangshan crustose lichen speckles (地衣斑点 — authentic T1.png / T2.png granite weathering!)
            if (_LichenAmount > 0.01)
            {
                float2 lp = IN.worldPos.xz * _LichenScale + IN.worldPos.y * (_LichenScale * 0.72);
                float licMacro = Fbm2(lp * 0.25 + float2(4.2, 9.7));
                float licSpots = ValueNoise(lp * 2.2) * ValueNoise(lp * 4.7 + 3.1);
                float licMask = smoothstep(0.32, 0.56, licSpots) * smoothstep(0.42, 0.72, licMacro) * _LichenAmount * saturate(cavAO * 1.15);
                col = lerp(col, _LichenColor.rgb * lerp(0.90, 1.08, macro), licMask);
            }

            // Terracotta-iron vertical cliff mineral veins (T2.png sheer right cliff face!)
            if (_IronStreakStrength > 0.005)
            {
                float streakN = Fbm2(float2(IN.worldPos.x * 0.11 + IN.worldPos.z * 0.11, IN.worldPos.y * 0.042));
                float streakMask = smoothstep(0.54, 0.78, streakN) * (1.0 - saturate(wn.y * 1.4)) * _IronStreakStrength;
                col = lerp(col, _IronStreakColor.rgb * lerp(0.82, 1.15, macro), streakMask);
            }

            // Pack damp dark soil & moss into joints & cavities
            float creviceMask = saturate((1.0 - cavAO) * 1.90) * _CreviceStrength;
            col = lerp(col, _CreviceColor.rgb * lerp(0.78, 1.14, grime), creviceMask);

            // Upward velvety olive mountain moss cushions!
            float upMask = smoothstep(_TopThreshold, _TopThreshold + 0.22, worldPerturbed.y + (macro - 0.5) * 0.28);
            float mossBlend = saturate(upMask * _TopAmount * smoothstep(0.30, 0.75, grime));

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
                mossBlend = saturate(mossBlend + edgeFactor * 0.16 * _CenterWearBoost * smoothstep(0.32, 0.76, grime) * saturate(wn.y));
                float litterNoise = Fbm2(IN.worldPos.xz * 0.58 + float2(3.7, 9.1));
                litterBlend = saturate(edgeFactor * _EdgeLitterStrength * smoothstep(0.30, 0.72, litterNoise) * saturate(wn.y * 1.4));
            }
            col = lerp(col, _TopColor.rgb * lerp(0.80, 1.15, macro), mossBlend);
            col = lerp(col, _EdgeLitterColor.rgb * lerp(0.78, 1.15, grime), litterBlend);

            // === TRUE MIRROR RAINWATER PUDDLES (HYBRID REFLECTION PROBE + SKY DOME!) ===
            float puddleNoise = Fbm2(IN.worldPos.xz * _PuddleScale + float2(5.2, 13.8));
            float flatUp = saturate((wn.y - 0.80) * 5.0);

            float wetMask = smoothstep(0.42, 0.78, puddleNoise + centerWear * 0.14 * _CenterWearBoost)
                          * saturate(worldPerturbed.y * 1.5 - 0.45)
                          * saturate(_Wetness) * (1.0 - mossBlend * 0.9) * (1.0 - litterBlend * 0.9);

            float puddlePatch = Fbm2(IN.worldPos.xz * (_PuddleScale * 1.35) + float2(13.7, 2.9));
            float puddleField = puddleNoise * 0.62 + puddlePatch * 0.38;
            float puddleMask = smoothstep(_PuddleThresh, _PuddleThresh + 0.09, puddleField + centerWear * 0.12 * _CenterWearBoost)
                             * flatUp * saturate(_PuddleStrength) * (1.0 - mossBlend) * (1.0 - litterBlend) * (1.0 - creviceMask * 0.78);

            col *= lerp(1.0, 0.86, wetMask * 0.65);
            col *= lerp(1.0, 0.66, puddleMask);
            smoothVal = lerp(smoothVal, 0.12, saturate(mossBlend + litterBlend));
            smoothVal = lerp(smoothVal, 0.72, saturate(wetMask));
            smoothVal = lerp(smoothVal, 0.96, saturate(puddleMask));

            float3 finalWorldN = normalize(lerp(worldPerturbed, wn, saturate(wetMask * 0.40 + puddleMask * 0.96)));
            float ndotv = saturate(dot(finalWorldN, viewWorld));
            float fresnel = 0.04 + 0.96 * pow(1.0 - ndotv, 3.0);

            float3 reflDir = reflect(-viewWorld, finalWorldN);
            float3 skyRefl = SampleSkyEquirect(reflDir);
            float4 probeRaw = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, reflDir, lerp(4.0, 0.2, puddleMask));
            float3 probeRefl = DecodeHDR(probeRaw, unity_SpecCube0_HDR);
            float3 hybridRefl = lerp(skyRefl, probeRefl, 0.24);
            float reflWeight = saturate(wetMask * fresnel * 0.24 + puddleMask * lerp(0.18, 0.80, fresnel) * _PuddleStrength);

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
            o.Emission = hybridRefl * reflWeight;
            o.Alpha = 1.0;
        }
        ENDCG
    }
    FallBack "Standard"
}
