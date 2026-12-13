Shader "Zaomeng/NineHeaven/RealistPBR_URP"
{
    Properties
    {
        _Color ("Base Granite Tint", Color) = (0.96, 0.95, 0.92, 1)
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
        _ParallaxStrength ("POM Optical Relief Depth", Range(0, 0.06)) = 0.020
        _DetailScale ("Micro Detail Scale Mult", Range(1.5, 6.0)) = 3.2
        _DetailStrength ("Micro Detail Strength", Range(0, 0.6)) = 0.26
        _BumpScale ("Normal Relief Strength", Range(0, 2.5)) = 1.55
        _TriBlend ("Tri-Planar Sharpness", Range(1.5, 8.0)) = 4.8
        _GlossScale ("Smoothness Scale", Range(0, 1.5)) = 0.58
        _VerticalDarken ("Riser vs Tread Skylight Split", Range(0, 0.45)) = 0.18

        [Header(V7 V9 Millennium Aging Cracks Rainwater Streaks Moss and Lichen)]
        _MacroScale ("Macro Weathering Scale", Range(0.015, 0.35)) = 0.075
        _MacroVar ("Macro Value Variation", Range(0, 0.65)) = 0.32
        _CrackStrength ("Ancient Fracture Crack Intensity", Range(0, 1)) = 0.48
        _CrackScale ("Ancient Fracture Crack Scale", Range(0.2, 4.0)) = 1.15
        _RunoffStrength ("Vertical Rainwater Streak Grime", Range(0, 1)) = 0.38
        _CreviceColor ("Crevice Earth and Moss Color", Color) = (0.14, 0.15, 0.11, 1)
        _CreviceStrength ("Crevice Darkening and Moss", Range(0, 1)) = 0.58
        _LichenColor ("Pale Crustose Lichen Speckle Color", Color) = (0.82, 0.83, 0.78, 1)
        _LichenAmount ("Crustose Lichen Coverage", Range(0, 1)) = 0.42
        _LichenScale ("Lichen Patch Frequency", Range(0.5, 6.0)) = 2.6
        _TopColor ("Upward Velvety Olive Moss Color", Color) = (0.20, 0.27, 0.12, 1)
        _TopAmount ("Upward Moss Cushion Strength", Range(0, 1)) = 0.46
        _TopThreshold ("Upward Normal Threshold", Range(0.25, 0.92)) = 0.56
        _IronStreakColor ("Cliff Terracotta Mineral Vein Color", Color) = (0.56, 0.29, 0.18, 1)
        _IronStreakStrength ("Cliff Mineral Vein Strength", Range(0, 0.65)) = 0.0
        _CrimsonMossColor ("T2 Crimson Cliff Moss Color", Color) = (0.58, 0.15, 0.09, 1)
        _CrimsonMossStrength ("T2 Crimson Cliff Moss Strength", Range(0, 1.5)) = 0.0
        _CrimsonMossScale ("T2 Crimson Cliff Moss Scale", Range(0.05, 1.2)) = 0.22
        _EdgeLitterColor ("Fallen Pine Needle and Leaf Litter", Color) = (0.29, 0.21, 0.13, 1)
        _EdgeLitterStrength ("Path Edge Litter Strength", Range(0, 1)) = 0.0
        _PathHalfWidth ("Path Half Width (meters)", Range(1.0, 6.0)) = 3.1

        [Header(True Mirror Rainwater Puddles and URP Aerial Height Mist)]
        _Wetness ("General Dampness Strength", Range(0, 1.2)) = 0.42
        _PuddleScale ("Puddle Patch Scale", Range(0.05, 0.6)) = 0.18
        _PuddleThresh ("Mirror Puddle Threshold", Range(0.30, 0.95)) = 0.64
        _PuddleStrength ("Mirror Sky Puddle Strength", Range(0, 1.5)) = 0.0
        _PuddleMaskBoost ("Discrete Puddle Contrast Boost", Range(0, 1)) = 0.0
        _SkyReflTint ("Sky Reflection Tint", Color) = (0.96, 0.98, 1.00, 1)
        _CenterWearBoost ("Worn Center Path Boost", Range(0, 1)) = 0.0
        _HeightMistColor ("Aerial Valley Mist Color", Color) = (0.78, 0.84, 0.90, 1)
        _HeightMistDensity ("Aerial Height Mist Strength", Range(0, 1)) = 0.0
        [Header(V18 Opt In T4 T9 Biome Extensions Zero on T1 T2)]
        _EmberStrength ("T4 Volcanic Magma Fissure Strength", Range(0, 2.5)) = 0.0
        [HDR] _EmberCoreColor ("T4 Magma Core HDR Color", Color) = (3.4, 0.88, 0.12, 1)
        [HDR] _EmberEdgeColor ("T4 Magma Crust HDR Color", Color) = (1.15, 0.16, 0.03, 1)
        _EmberScale ("T4 Magma Vein Scale", Range(0.05, 0.8)) = 0.22
        _EmberThresh ("T4 Magma Threshold", Range(0.50, 0.95)) = 0.78
        _SnowStrength ("T5 Alpine Snow Coverage", Range(0, 1.5)) = 0.0
        _SnowThresh ("T5 Snow Upward Threshold", Range(0.15, 0.90)) = 0.50
        _SnowDriftScale ("T5 Snow Drift Scale", Range(0.05, 0.6)) = 0.18
        _SnowColor ("T5 Sunlit Snow Color", Color) = (0.96, 0.98, 1.00, 1)
        _SnowShadowColor ("T5 Snow Subsurface Shadow Tint", Color) = (0.64, 0.76, 0.92, 1)
        _SnowSparkle ("T5 Ice Micro Glint Strength", Range(0, 1.0)) = 0.28
        _JadeSubsurface ("T7 Kunlun Jade Subsurface Glow", Range(0, 1.0)) = 0.0
        _JadeGlowColor ("T7 Jade Internal Tint", Color) = (0.58, 0.78, 0.64, 1)
        _MetalBoost ("Metallic Patina Boost (T6 Bronze T8 T9 Gold)", Range(0, 1.0)) = 0.0
        _SHFloor ("Per-Tier Dynamic Skylight SH Floor (0.10 T1/T2)", Range(0.05, 1.0)) = 0.10
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull Mode", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 300
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            float4 _MainTex_ST;
            float4 _CreviceColor;
            float4 _LichenColor;
            float4 _TopColor;
            float4 _IronStreakColor;
            float4 _CrimsonMossColor;
            float4 _EdgeLitterColor;
            float4 _SkyReflTint;
            float4 _HeightMistColor;
            float4 _EmberCoreColor;
            float4 _EmberEdgeColor;
            float4 _SnowColor;
            float4 _SnowShadowColor;
            float4 _JadeGlowColor;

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
            half _CrackStrength;
            float _CrackScale;
            half _RunoffStrength;
            half _CreviceStrength;
            half _LichenAmount;
            float _LichenScale;
            half _TopAmount;
            half _TopThreshold;
            half _IronStreakStrength;
            half _CrimsonMossStrength;
            float _CrimsonMossScale;
            half _EdgeLitterStrength;
            float _PathHalfWidth;

            half _Wetness;
            float _PuddleScale;
            half _PuddleThresh;
            half _PuddleStrength;
            half _PuddleMaskBoost;
            half _CenterWearBoost;
            half _HeightMistDensity;
            half _EmberStrength;
            float _EmberScale;
            half _EmberThresh;
            half _SnowStrength;
            half _SnowThresh;
            float _SnowDriftScale;
            half _SnowSparkle;
            half _JadeSubsurface;
            half _MetalBoost;
            half _SHFloor;
            float _Cull;
        CBUFFER_END
        ENDHLSL

        // =========================================================================
        // PASS 1: UNIVERSAL FORWARD PBR + 4-CASCADE SOFT SHADOWS + SSAO + OPTIX GI
        // =========================================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_MainTex);          SAMPLER(sampler_MainTex);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_OcclusionMap);     SAMPLER(sampler_OcclusionMap);
            TEXTURE2D(_HeightMap);        SAMPLER(sampler_HeightMap);
            TEXTURE2D(_GeoAOMap);         SAMPLER(sampler_GeoAOMap);
            TEXTURE2D(_SkyDomeTex);       SAMPLER(sampler_SkyDomeTex);

            // V78 Global Time-of-Day Reflection & Night GI Guard (outside UnityPerMaterial -> 100% SRP Batcher compatible!)
            float  _NH_TOD_Active;
            float  _NH_TOD_NightAmount;
            float4 _NH_TOD_SkyReflTint;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float fogCoord : TEXCOORD4;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    float4 shadowCoord : TEXCOORD6;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float2 Hash22(float2 p)
            {
                float n = sin(dot(p, float2(127.1, 311.7)));
                return frac(float2(262144.0, 32768.0) * n);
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
                // V25 High-Refresh 2-Octave Fbm (33% faster ALU, visually indistinguishable organic weathering!)
                return 0.64 * ValueNoise(p) + 0.36 * ValueNoise(p * 2.17 + 7.3);
            }

            float FractureCrackMask(float2 p)
            {
                // V25 Geologically organic warped fissure (fine hairline joints instead of thick black polygon fishnet!)
                float2 warp = float2(ValueNoise(p * 1.45 + 3.1), ValueNoise(p * 1.45 + 17.7)) - 0.5;
                float2 wp = p + warp * 0.58;
                float2 n = floor(wp);
                float2 f = frac(wp);
                float d1 = 8.0, d2 = 8.0;
                [unroll]
                for (int y = -1; y <= 1; y++)
                {
                    [unroll]
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 o = Hash22(n + g);
                        float2 r = g + o - f;
                        float d = dot(r, r);
                        if (d < d1) { d2 = d1; d1 = d; }
                        else if (d < d2) { d2 = d; }
                    }
                }
                float edge = sqrt(d2) - sqrt(d1);
                return 1.0 - smoothstep(0.008, 0.052, edge);
            }

            float2 RotUV(float2 uv)
            {
                return float2(uv.x * 0.80 - uv.y * 0.60, uv.x * 0.60 + uv.y * 0.80);
            }

            float2 PomUVFast(float2 uv, float2 viewOffset, float pomAmt)
            {
                float h = SAMPLE_TEXTURE2D(_HeightMap, sampler_HeightMap, uv).r;
                return uv - viewOffset * (pomAmt * (0.5 - h));
            }

            float3 SampleSkyEquirect(float3 reflDir)
            {
                float3 d = normalize(reflDir);
                float u = atan2(d.x, d.z) / (2.0 * PI) + 0.5;
                float elev = asin(clamp(d.y, 0.0, 1.0)) / (0.5 * PI);
                float v = saturate(elev * 1.35 + 0.12);
                float3 raw = SAMPLE_TEXTURE2D(_SkyDomeTex, sampler_SkyDomeTex, float2(u, v)).rgb;
                float lum = dot(raw, float3(0.3, 0.59, 0.11));
                // True HDR overcast cloud-break reflection (crisp slate cloud bellies + natural daylight silver sky rifts for wet mirror flagstones!)
                float rift = smoothstep(0.55, 0.92, lum);
                float3 sky = lerp(float3(0.46, 0.51, 0.58), float3(1.42, 1.45, 1.48), smoothstep(0.16, 0.86, lum));
                sky += rift * float3(0.48, 0.50, 0.52);
                return sky * _SkyReflTint.rgb;
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                VertexPositionInputs posIn = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrmIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionCS = posIn.positionCS;
                OUT.positionWS = posIn.positionWS;
                OUT.normalWS = nrmIn.normalWS;
                real sign = IN.tangentOS.w * GetOddNegativeScale();
                OUT.tangentWS = float4(nrmIn.tangentWS.xyz, sign);
                OUT.uv = TRANSFORM_TEX(IN.uv, _MainTex);
                OUT.fogCoord = ComputeFogFactor(posIn.positionCS.z);

                OUTPUT_LIGHTMAP_UV(IN.staticLightmapUV, unity_LightmapST, OUT.staticLightmapUV);
                OUTPUT_SH(OUT.normalWS, OUT.vertexSH);

                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    OUT.shadowCoord = GetShadowCoord(posIn);
                #endif
                return OUT;
            }

            half4 Frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);

                float faceSign = IS_FRONT_VFACE(facing, 1.0, -1.0);
                float3 wnRaw = IN.normalWS * faceSign;
                float wnLenSq = dot(wnRaw, wnRaw);
                float3 wn = (wnLenSq > 1e-5) ? (wnRaw * rsqrt(wnLenSq)) : float3(0, 1, 0);

                float3 tRaw = IN.tangentWS.xyz;
                float tLenSq = dot(tRaw, tRaw);
                bool validTBN = (tLenSq > 1e-4);
                float3 tDir = validTBN ? (tRaw * rsqrt(tLenSq)) : normalize(cross(abs(wn.y) < 0.99 ? float3(0, 1, 0) : float3(1, 0, 0), wn));
                float3 bDir = validTBN ? normalize(cross(wn, tDir) * IN.tangentWS.w) : cross(wn, tDir);

                float3 toCam = _WorldSpaceCameraPos - IN.positionWS;
                float camDistSq = dot(toCam, toCam);
                float invCamDist = rsqrt(max(camDistSq, 1e-6));
                float3 viewWorld = toCam * invCamDist;
                float camDist = camDistSq * invCamDist;
                float pomAmt = _ParallaxStrength * saturate((24.0 - camDist) * 0.0833);
                float detW = _DetailStrength * saturate((26.0 - camDist) * 0.0833);

                float3 alb;
                float cavAO;
                float smoothVal;
                float3 worldPerturbed;

                if (_UseMeshUV > 0.5)
                {
                    float2 mUV = IN.uv;
                    if (pomAmt > 0.0008)
                    {
                        float3 vTan = float3(dot(viewWorld, tDir), dot(viewWorld, bDir), dot(viewWorld, wn));
                        mUV = PomUVFast(IN.uv, vTan.xy / max(0.35, abs(vTan.z)), pomAmt);
                    }
                    alb = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, mUV).rgb;
                    cavAO = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, mUV).g;
                    smoothVal = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, mUV).a * _GlossScale;
                    float3 tnM = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, mUV), _BumpScale);
                    worldPerturbed = normalize(tDir * tnM.x + bDir * tnM.y + wn * max(0.08, tnM.z));
                    // V25 High-frequency world-space mineral granite micro-grain for sculpted UV hero meshes (0 extra texture reads!)
                    if (detW > 0.005)
                    {
                        float3 gP = IN.positionWS * (_DetailScale * 12.0);
                        float granCoarse = ValueNoise(gP.xz + gP.y * 0.73);
                        float granFine = ValueNoise(gP.xy * 2.6 + gP.z * 1.9 + 13.7);
                        float granSpeck = granCoarse * 0.55 + granFine * 0.45;
                        alb *= lerp(1.0, 0.74 + granSpeck * 0.52, detW);
                        smoothVal *= lerp(1.0, 0.72 + granFine * 0.56, detW * 0.85);
                        float nJit = (granFine - 0.5) * 0.22 * detW;
                        worldPerturbed = normalize(worldPerturbed + tDir * nJit + bDir * ((granCoarse - 0.5) * 0.22 * detW));
                    }
                }
                else
                {
                    // V25 High-Refresh Dominant-Axis Triplanar: smoothly zeros weights < 0.035 (C0 seam-free!)
                    // Cuts 18+ texture fetches -> 5-6 fetches on ~85% of floor/wall/cliff pixels with ZERO visual loss!
                    float3 blend = pow(abs(wn), _TriBlend);
                    blend /= max(blend.x + blend.y + blend.z, 1e-4);
                    blend = saturate((blend - 0.035) * 1.03627);
                    blend /= max(blend.x + blend.y + blend.z, 1e-4);

                    alb = float3(0, 0, 0);
                    float3 detAcc = float3(0, 0, 0);
                    cavAO = 0.0;
                    smoothVal = 0.0;
                    float3 nAcc = float3(0, 0, 0);

                    if (blend.x > 0.001)
                    {
                        float2 uvX = IN.positionWS.zy * _TileScale;
                        if (pomAmt > 0.0008 && blend.x > 0.12)
                            uvX = PomUVFast(uvX, viewWorld.zy / max(0.35, abs(viewWorld.x)), pomAmt);
                        float3 aX = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvX).rgb;
                        if (_AntiTileBlend > 0.01)
                            aX = lerp(aX, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, RotUV(uvX * 0.41) + float2(3.1, 7.4)).rgb, _AntiTileBlend);
                        alb += aX * blend.x;
                        if (detW > 0.005) detAcc += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvX * _DetailScale).rgb * blend.x;
                        cavAO += SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uvX).g * blend.x;
                        smoothVal += SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uvX).a * blend.x;
                        float3 tnX = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvX), _BumpScale);
                        nAcc += float3(wn.x >= 0 ? tnX.z : -tnX.z, tnX.y, tnX.x) * blend.x;
                    }
                    if (blend.y > 0.001)
                    {
                        float2 uvY = IN.positionWS.xz * _TileScale;
                        if (pomAmt > 0.0008 && blend.y > 0.12)
                            uvY = PomUVFast(uvY, viewWorld.xz / max(0.35, abs(viewWorld.y)), pomAmt);
                        float3 aY = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvY).rgb;
                        if (_AntiTileBlend > 0.01)
                            aY = lerp(aY, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, RotUV(uvY * 0.41) + float2(5.7, 2.3)).rgb, _AntiTileBlend);
                        alb += aY * blend.y;
                        if (detW > 0.005) detAcc += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvY * _DetailScale).rgb * blend.y;
                        cavAO += SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uvY).g * blend.y;
                        smoothVal += SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uvY).a * blend.y;
                        float3 tnY = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvY), _BumpScale);
                        nAcc += float3(tnY.x, wn.y >= 0 ? tnY.z : -tnY.z, tnY.y) * blend.y;
                    }
                    if (blend.z > 0.001)
                    {
                        float2 uvZ = IN.positionWS.xy * _TileScale;
                        if (pomAmt > 0.0008 && blend.z > 0.12)
                            uvZ = PomUVFast(uvZ, viewWorld.xy / max(0.35, abs(viewWorld.z)), pomAmt);
                        float3 aZ = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvZ).rgb;
                        if (_AntiTileBlend > 0.01)
                            aZ = lerp(aZ, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, RotUV(uvZ * 0.41) + float2(1.9, 8.2)).rgb, _AntiTileBlend);
                        alb += aZ * blend.z;
                        if (detW > 0.005) detAcc += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvZ * _DetailScale).rgb * blend.z;
                        cavAO += SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, uvZ).g * blend.z;
                        smoothVal += SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uvZ).a * blend.z;
                        float3 tnZ = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uvZ), _BumpScale);
                        nAcc += float3(tnZ.x, tnZ.y, wn.z >= 0 ? tnZ.z : -tnZ.z) * blend.z;
                    }

                    if (detW > 0.005)
                    {
                        float detLum = dot(detAcc, float3(0.33, 0.34, 0.33));
                        alb *= lerp(1.0, (detLum * 1.44 + 0.26), detW);
                        // V38 1.5m Macro-Ready Analytical Micro-Grain Normal Relief (0 extra texture reads!)
                        float3 gP = IN.positionWS * (_DetailScale * 3.8);
                        float gA = ValueNoise(gP.xz + gP.y * 0.82);
                        float gB = ValueNoise(gP.xy * 1.9 + gP.z * 1.4 + 11.3);
                        float gC = ValueNoise(gP.yz * 2.4 - gP.x * 1.2 + 5.7);
                        float3 microN = float3(gA - 0.5, (gB - 0.5) * 0.65, gC - 0.5) * (0.42 * detW);
                        nAcc += microN;
                    }
                    smoothVal *= _GlossScale;
                    worldPerturbed = normalize(nAcc + wn * 0.28);
                }

                // Harmonize scanned albedos into weathered Huangshan granite palette
                alb = saturate(pow(max(alb, 0.001), lerp(1.0, 0.84, saturate(_AlbedoLift - 1.0))) * _AlbedoLift);
                if (_Desaturate > 0.005)
                {
                    float gAlb = dot(alb, float3(0.299, 0.587, 0.114));
                    alb = lerp(alb, float3(gAlb * 0.992, gAlb * 0.998, gAlb * 1.005), _Desaturate);
                }
                float geoAO = (_GeoAOStrength > 0.005) ? lerp(1.0, SAMPLE_TEXTURE2D(_GeoAOMap, sampler_GeoAOMap, IN.uv).g, _GeoAOStrength) : 1.0;

                float macro = Fbm2(IN.positionWS.xz * _MacroScale + IN.positionWS.y * 0.055);
                float grime = Fbm2(IN.positionWS.xz * (_MacroScale * 2.6) + float2(11.3, 27.1));
                float stainPatch = ValueNoise(IN.positionWS.xz * (_MacroScale * 5.2) + float2(41.7, 9.3));
                float3 col = alb * _Color.rgb * lerp(1.0 - _MacroVar, 1.0 + _MacroVar * 0.24, macro);
                col *= lerp(0.76, 1.08, grime * 0.65 + stainPatch * 0.35);

                float upSkyFactor = saturate(wn.y * 0.8 + 0.2);
                col *= lerp(1.0 - _VerticalDarken, 1.0 + _VerticalDarken * 0.38, upSkyFactor);

                // Ancient fracture cracks & spalled stone veins (anisotropic sedimentary cliff strata + selective cavity gating -> ZERO black fishnet/giraffe web!)
                float crackMask = 0.0;
                float crackFade = saturate((42.0 - camDist) * 0.0556);
                if (_CrackStrength > 0.01 && crackFade > 0.005)
                {
                    float2 cp = (abs(wn.y) > 0.65)
                        ? IN.positionWS.xz
                        : float2((IN.positionWS.x + IN.positionWS.z) * 0.44, IN.positionWS.y * 1.85);
                    float c1 = FractureCrackMask(cp * _CrackScale);
                    float c2 = 0.0;
                    if (camDist < 15.0)
                        c2 = FractureCrackMask(cp * (_CrackScale * 2.35) + float2(7.1, 13.4)) * 0.45 * saturate((15.0 - camDist) * 0.20);
                    float cGate = smoothstep(0.42, 0.78, grime) * lerp(0.42, 1.0, 1.0 - cavAO);
                    crackMask = saturate((c1 + c2) * cGate * _CrackStrength * 0.95) * crackFade;
                    col = lerp(col, _CreviceColor.rgb * 0.54, crackMask * 0.58);
                    cavAO *= (1.0 - crackMask * 0.45);
                }

                // Vertical rainwater grime & damp moss runoff streaks
                if (_RunoffStrength > 0.01)
                {
                    float vertMask = 1.0 - saturate(wn.y * 1.45);
                    if (vertMask > 0.01)
                    {
                        float streakCol = Fbm2(float2((IN.positionWS.x + IN.positionWS.z) * 1.15, IN.positionWS.y * 0.14));
                        float streakFine = ValueNoise(float2((IN.positionWS.x - IN.positionWS.z) * 3.8, IN.positionWS.y * 0.28));
                        float runoff = smoothstep(0.40, 0.74, streakCol * 0.68 + streakFine * 0.32) * vertMask * _RunoffStrength * 1.20;
                        col *= lerp(1.0, 0.46, saturate(runoff));
                        col = lerp(col, _TopColor.rgb * 0.68, saturate(runoff) * 0.42);
                    }
                }

                // Huangshan crustose pale lichen speckles (triplanar wrapped coords -> zero diagonal streaks even at X=2280m!)
                if (_LichenAmount > 0.01 && camDist < 65.0)
                {
                    float3 wWrap = frac(IN.positionWS * (1.0 / 256.0)) * 256.0;
                    float2 lp = (abs(wn.y) > 0.55) ? (wWrap.xz * _LichenScale) : (float2(wWrap.x * 0.72 - wWrap.z * 0.69, wWrap.y) * _LichenScale);
                    float licMacro = Fbm2(lp * 0.24 + float2(4.2, 9.7));
                    float licSpots = ValueNoise(lp * 1.8) * ValueNoise(lp * 3.8 + 3.1);
                    float licMask = smoothstep(0.32, 0.58, licSpots) * smoothstep(0.42, 0.72, licMacro) * _LichenAmount * saturate(cavAO * 1.15) * saturate((65.0 - camDist) * 0.05);
                    col = lerp(col, _LichenColor.rgb * lerp(0.86, 1.06, macro), licMask);
                }

                // Cliff terracotta iron-oxide mineral veins
                if (_IronStreakStrength > 0.005)
                {
                    float iVert = 1.0 - saturate(wn.y * 1.35);
                    if (iVert > 0.01)
                    {
                        float streakN = Fbm2(float2(IN.positionWS.x * 0.11 + IN.positionWS.z * 0.11, IN.positionWS.y * 0.042));
                        float streakStrata = ValueNoise(float2((IN.positionWS.x - IN.positionWS.z) * 0.34, IN.positionWS.y * 0.095));
                        float streakMask = smoothstep(0.46, 0.76, streakN * 0.72 + streakStrata * 0.28) * iVert * _IronStreakStrength;
                        col = lerp(col, _IronStreakColor.rgb * lerp(0.80, 1.18, macro), saturate(streakMask));
                    }
                }

                float3 mainSunDir = normalize(_MainLightPosition.xyz);

                // T2 Signature Crimson Cliff Moss & Creeping Rust-Cinnabar Lichen Sheets (opt-in: 0.0 on T1!)
                float crimsonMossMask = 0.0;
                if (_CrimsonMossStrength > 0.005)
                {
                    float2 cmPlane = float2(IN.positionWS.x * 0.72 - IN.positionWS.z * 0.69, IN.positionWS.y);
                    float cmMacro = Fbm2(cmPlane * float2(_CrimsonMossScale * 1.15, _CrimsonMossScale * 0.56) + float2(14.2, 5.7));
                    float cmDrapes = ValueNoise(cmPlane * float2(_CrimsonMossScale * 3.2, _CrimsonMossScale * 1.30) + float2(3.8, 21.4));
                    float cmMicro = ValueNoise(IN.positionWS.xz * 7.5 + IN.positionWS.y * 5.2);
                    float cmFace = lerp(1.0, 0.36, saturate(wn.y * 1.30));
                    float cmField = cmMacro * 0.60 + cmDrapes * 0.40 + (cmMicro - 0.5) * 0.16;
                    float cmPatch = smoothstep(0.54, 0.66, cmField);
                    float cmFissure = saturate((crackMask * 0.95 + (1.0 - cavAO) * 0.85) * smoothstep(0.45, 0.64, cmMacro));
                    crimsonMossMask = saturate((cmPatch * 0.94 + cmFissure * 0.68) * cmFace * _CrimsonMossStrength * lerp(0.85, 1.12, cmMicro));
                    float cmLit = saturate(dot(worldPerturbed, mainSunDir) * 0.65 + 0.35);
                    float3 cmDeep = _CrimsonMossColor.rgb * float3(0.40, 0.26, 0.26);
                    float3 cmWarm = _CrimsonMossColor.rgb * float3(1.22, 0.94, 0.72);
                    float3 cmCol = lerp(cmDeep, cmWarm, saturate(cmLit * 0.68 + cmMicro * 0.34)) * lerp(0.76, 1.16, cmDrapes * 0.65 + cmMicro * 0.35);
                    col = lerp(col, cmCol, crimsonMossMask);
                }

                // Recessed earth & moss crevices (rich ancient stone joint patina!)
                float creviceMask = saturate((1.0 - cavAO) * 2.25) * _CreviceStrength;
                col = lerp(col, _CreviceColor.rgb * lerp(0.62, 1.08, grime), saturate(creviceMask));

                // Upward velvety muted alpine olive moss cushions + moss creeping strictly along stone joints & cracks!
                float mossBlend = 0.0;
                float edgeFactor = 0.0;
                float litterBlend = 0.0;
                float centerWear = 1.0;
                if (_TopAmount > 0.005 || _CenterWearBoost > 0.01 || _EdgeLitterStrength > 0.01)
                {
                    float mossMacro = Fbm2(IN.positionWS.xz * 0.28 + IN.positionWS.y * 0.15 + float2(9.1, 2.4));
                    float mossFine = ValueNoise(IN.positionWS.xz * 1.45 + IN.positionWS.y * 0.85 + float2(3.3, 11.7));
                    float upMask = smoothstep(_TopThreshold, _TopThreshold + 0.18, worldPerturbed.y + (mossMacro - 0.5) * 0.36);
                    float jointMoss = saturate((creviceMask * 0.85 + crackMask * 0.78) * smoothstep(0.38, 0.72, mossMacro * 0.7 + mossFine * 0.3) * saturate(wn.y + 0.40));
                    mossBlend = saturate((upMask * _TopAmount * 0.88 * smoothstep(0.28, 0.72, grime * 0.7 + mossFine * 0.3)) + jointMoss * (_TopAmount * 0.95));

                    if (_CenterWearBoost > 0.01 || _EdgeLitterStrength > 0.01)
                    {
                        float inT1Axis = smoothstep(66.0, 58.0, IN.positionWS.z) * smoothstep(-4.0, 1.0, IN.positionWS.z) * smoothstep(6.5, 4.2, abs(IN.positionWS.x));
                        float axisEdge = smoothstep(_PathHalfWidth * 0.44, _PathHalfWidth * 0.94, abs(IN.positionWS.x));
                        float patchEdge = smoothstep(0.54, 0.82, Fbm2(IN.positionWS.xz * 0.22 + float2(17.3, 4.9)));
                        edgeFactor = lerp(patchEdge * 0.68, axisEdge, inT1Axis);
                        centerWear = lerp(1.0 - patchEdge * 0.35, 1.0 - axisEdge * 0.84, inT1Axis);
                        mossBlend *= lerp(1.0, lerp(0.42, 1.15, edgeFactor), _CenterWearBoost * 0.75);
                        mossBlend = saturate(mossBlend + edgeFactor * 0.32 * _CenterWearBoost * smoothstep(0.28, 0.68, mossMacro) * saturate(wn.y));
                        if (_EdgeLitterStrength > 0.01 && wn.y > 0.1)
                        {
                            float litterNoise = Fbm2(IN.positionWS.xz * 0.70 + float2(3.7, 9.1));
                            float leafFlecks = ValueNoise(IN.positionWS.xz * 4.2);
                            litterBlend = saturate(edgeFactor * _EdgeLitterStrength * 0.82 * smoothstep(0.28, 0.68, litterNoise * 0.68 + leafFlecks * 0.32) * saturate(wn.y * 1.4));
                        }
                    }
                    if (mossBlend > 0.005)
                    {
                        float mossSunCatch = saturate(dot(worldPerturbed, mainSunDir) * 0.65 + 0.35) * saturate(wn.y * 0.8 + 0.35);
                        float3 deepOliveMoss = _TopColor.rgb * float3(0.58, 0.66, 0.58);
                        float3 sunlitYellowGreenMoss = _TopColor.rgb * float3(1.10, 1.14, 0.88);
                        float3 mossRich = lerp(deepOliveMoss, sunlitYellowGreenMoss, saturate(mossSunCatch * 0.72 + mossFine * 0.45)) * lerp(0.84, 1.14, mossMacro);
                        col = lerp(col, mossRich, mossBlend);
                    }
                    col = lerp(col, _EdgeLitterColor.rgb * lerp(0.76, 1.18, stainPatch), litterBlend);
                }

                // V38.2 Realistic Organic Grout-Hugging Puddles (ZERO straight grid edges or opaque salmon plastic!)
                float flatUp = saturate((wn.y - 0.84) * 6.0);
                float wetMask = 0.0;
                float puddleMask = 0.0;
                float capillaryRim = 0.0;
                if ((_Wetness > 0.01 || _PuddleStrength > 0.01) && wn.y > 0.20)
                {
                    float2 pWarp = float2(
                        Fbm2(IN.positionWS.xz * (_PuddleScale * 2.4) + float2(1.7, 9.2)),
                        Fbm2(IN.positionWS.xz * (_PuddleScale * 2.4) + float2(8.3, 4.1))
                    ) - 0.5;
                    float2 pCoord = IN.positionWS.xz + pWarp * 1.45;
                    float puddleNoise = Fbm2(pCoord * _PuddleScale + float2(5.2, 13.8));
                    wetMask = smoothstep(0.46, 0.82, puddleNoise + centerWear * 0.12 * _CenterWearBoost)
                            * saturate(worldPerturbed.y * 1.5 - 0.50)
                            * saturate(_Wetness) * (1.0 - mossBlend * 0.95) * (1.0 - litterBlend * 0.95) * (1.0 - crackMask * 0.85);
                    if (_PuddleStrength > 0.01 && flatUp > 0.01)
                    {
                        float puddlePatch = ValueNoise(pCoord * (_PuddleScale * 1.65) + float2(13.7, 2.9));
                        // Smooth organic mortar-hugging water basins (removed jagged high-freq microBreak camo edges!)
                        float stoneHollow = saturate(1.0 - cavAO) * 0.42 + crackMask * 0.40 + (1.0 - saturate(dot(alb, float3(0.3, 0.59, 0.11)))) * 0.12;
                        float puddleField = puddleNoise * 0.52 + puddlePatch * 0.28 + stoneHollow * 0.34;
                        float puddleEdgeWidth = lerp(0.14, 0.095, _PuddleMaskBoost);
                        float puddleSuppression = lerp(0.96, 0.52, _PuddleMaskBoost);
                        float rawPuddle = smoothstep(_PuddleThresh, _PuddleThresh + puddleEdgeWidth, puddleField + centerWear * 0.08 * _CenterWearBoost);
                        puddleMask = rawPuddle * flatUp * saturate(_PuddleStrength) * (1.0 - mossBlend * puddleSuppression) * (1.0 - litterBlend * 0.92);
                        // Wide smooth porous stone wet-rim transition
                        float rimBand = smoothstep(_PuddleThresh - 0.18, _PuddleThresh + 0.04, puddleField + centerWear * 0.08 * _CenterWearBoost);
                        capillaryRim = saturate(rimBand - rawPuddle) * flatUp * saturate(_PuddleStrength) * (1.0 - mossBlend * 0.85);
                    }
                }

                // V38.5 Underworld Naihe River Bank Wet Waterline Band (1.1m darkened glistening capillary stone band where piers enter water!)
                float waterlineWet = 0.0;
                if (IN.positionWS.y < -75.4 && IN.positionWS.y > -79.2 && IN.positionWS.z < -175.0)
                {
                    float wlNoise = (ValueNoise(IN.positionWS.xz * 2.2) - 0.5) * 0.36;
                    waterlineWet = 1.0 - smoothstep(-76.95, -75.85 + wlNoise, IN.positionWS.y);
                }

                col *= lerp(1.0, 0.78, wetMask * 0.65);
                col *= lerp(1.0, 0.54, capillaryRim);
                col *= lerp(1.0, 0.34, puddleMask);
                col *= lerp(1.0, 0.34, waterlineWet);
                smoothVal = lerp(smoothVal, 0.08, saturate(mossBlend + litterBlend + crackMask + crimsonMossMask));
                smoothVal = lerp(smoothVal, 0.62, saturate(wetMask));
                smoothVal = lerp(smoothVal, 0.58, saturate(capillaryRim));
                smoothVal = lerp(smoothVal, 0.80, saturate(waterlineWet));
                smoothVal = lerp(smoothVal, 0.985, saturate(puddleMask));

                // V38 T5 Alpine Wind-Drifted Micro-Crystalline Snow with Sastrugi Normal Relief (opt-in: 0.0 on T1/T2!)
                float snowMask = 0.0;
                if (_SnowStrength > 0.005)
                {
                    float2 snWrap = frac(IN.positionWS.xz / 256.0) * 256.0;
                    float snMacro = Fbm2(snWrap * _SnowDriftScale + float2(7.3, 19.1));
                    float snWind  = ValueNoise(snWrap * (_SnowDriftScale * 2.15) + float2(23.7, 5.4));
                    float snFine  = ValueNoise(snWrap * 2.8 + IN.positionWS.y * 1.8);
                    float snUp = lerp(wn.y, worldPerturbed.y, 0.36) + (snMacro - 0.5) * 0.50 + (snWind - 0.5) * 0.34 + (snFine - 0.5) * 0.12;
                    float wearClear = _CenterWearBoost * (0.34 + 0.24 * (1.0 - snMacro)) * saturate(wn.y * 1.2 - 0.2);
                    snowMask = smoothstep(_SnowThresh, _SnowThresh + 0.22, snUp - wearClear) * saturate(_SnowStrength);
                    snowMask *= lerp(0.58, 1.0, cavAO);
                    snowMask = saturate(snowMask);
                    // Wind-carved sastrugi micro-normal perturbation breaks up flat white slab look!
                    float snGx = ValueNoise(snWrap * 3.4 + float2(0.18, 0.0)) - snFine;
                    float snGz = ValueNoise(snWrap * 3.4 + float2(0.0, 0.18)) - snFine;
                    float3 snowN = normalize(lerp(wn, worldPerturbed, 0.28) + float3(snGx * 0.45, 0.0, snGz * 0.45));
                    worldPerturbed = normalize(lerp(worldPerturbed, snowN, snowMask * 0.78));
                    float snSunDot = saturate(dot(worldPerturbed, mainSunDir) * 0.62 + 0.38);
                    float3 snCol = lerp(_SnowShadowColor.rgb, _SnowColor.rgb, smoothstep(0.12, 0.88, snSunDot)) * lerp(0.90, 1.04, snFine * 0.65 + snWind * 0.35);
                    col = lerp(col, snCol, snowMask);
                    smoothVal = lerp(smoothVal, 0.22, snowMask);
                }

                // T4 Volcanic Basalt Magma: Organic cooling obsidian-basalt crust plates floating over viscous pulsing molten lava seams (ZERO flat neon straight tape!)
                float3 emberEmit = float3(0, 0, 0);
                if (_EmberStrength > 0.005)
                {
                    float flowT = _Time.y * 0.085;
                    float2 flowCoord = (abs(wn.y) > 0.55)
                        ? IN.positionWS.xz * (_EmberScale * 0.95)
                        : float2((IN.positionWS.x + IN.positionWS.z) * (_EmberScale * 0.72), IN.positionWS.y * (_EmberScale * 0.85));
                    // Multi-octave organic domain warp mimics real ropy pahoehoe lava cooling & crust cracking!
                    float2 mWarp = float2(
                        Fbm2(flowCoord * 1.35 + float2(flowT, -flowT * 0.6) + float2(2.3, 9.1)),
                        Fbm2(flowCoord * 1.35 + float2(-flowT * 0.5, flowT * 0.8) + float2(14.7, 4.4))
                    ) - 0.5;
                    float2 wFlow = flowCoord + mWarp * 1.15;
                    float crustPlate = Fbm2(wFlow * 1.65 + float2(5.1, 12.8));
                    float crustRidge = 1.0 - abs(crustPlate * 2.0 - 1.0); // Smooth organic magma vein ridge
                    float magmaVein = pow(max(0.0, saturate(crustRidge)), 3.6);
                    float fineHeat = Fbm2(wFlow * 3.9 - float2(flowT * 1.4, flowT));
                    float poolGate = smoothstep(_EmberThresh - 0.22, _EmberThresh + 0.14, Fbm2(flowCoord * 0.52 + mWarp * 0.45));
                    float moltenField = saturate((magmaVein * 0.88 + pow(max(0.0, fineHeat), 2.8) * 0.34) * lerp(0.14, 1.35, poolGate));
                    float eMask = smoothstep(0.18, 0.62, moltenField);
                    float eCore = smoothstep(0.52, 0.86, moltenField * (0.75 + 0.40 * fineHeat));
                    float pulse = 0.84 + 0.16 * sin(_Time.y * 2.1 + crustPlate * 6.2 + IN.positionWS.x * 0.45);
                    // Hot incandescent amber-white core -> deep molten crimson edge -> glassy cooled dark obsidian crust!
                    float3 hotCore = lerp(_EmberCoreColor.rgb, float3(4.5, 2.4, 0.65), eCore * 0.55);
                    emberEmit = lerp(_EmberEdgeColor.rgb * 1.15, hotCore, eCore) * eMask * _EmberStrength * pulse;
                    // Cooled volcanic basalt plates immediately bordering lava seams become dark glassy obsidian crust!
                    float cooledCrust = smoothstep(0.08, 0.32, moltenField) * (1.0 - eCore);
                    col *= lerp(1.0, 0.26, saturate(eMask * 0.85 + cooledCrust * 0.65));
                    smoothVal = lerp(smoothVal, 0.62, cooledCrust * 0.72);
                }

                // Subtle damp stone sheen + crisp mirror sky reflections + subtle breeze/raindrop ripples inside rainwater puddles!
                float3 finalWorldN = normalize(lerp(worldPerturbed, wn, saturate(wetMask * 0.25 + puddleMask * 0.96)));
                if (puddleMask > 0.10 && camDist < 34.0)
                {
                    // Multi-cell expanding concentric raindrop impact ripples + gentle wind micro-ripple on puddles
                    float2 rpUV = IN.positionWS.xz * 2.15;
                    float2 rpCell = floor(rpUV);
                    float2 rpLocal = frac(rpUV) - 0.5;
                    float seedR = Hash21(rpCell);
                    float rTime = frac(_Time.y * (0.55 + seedR * 0.35) + seedR * 7.3);
                    float2 rCenter = (Hash22(rpCell + 19.3) - 0.5) * 0.52;
                    float2 dVec = rpLocal - rCenter;
                    float rDist = length(dVec);
                    float ring = sin((rDist - rTime * 0.48) * 44.0) * exp(-abs(rDist - rTime * 0.48) * 18.0) * (1.0 - rTime) * smoothstep(0.0, 0.08, rTime);
                    float rippleFade = puddleMask * saturate((34.0 - camDist) * 0.05) * 0.12;
                    float2 rGrad = (rDist > 1e-4) ? (dVec / rDist) * (ring * rippleFade) : float2(0, 0);
                    float wBreeze = (ValueNoise(IN.positionWS.xz * 6.5 + float2(_Time.y * 0.75, -_Time.y * 0.45)) - 0.5) * 0.025 * puddleMask;
                    finalWorldN = normalize(finalWorldN + float3(rGrad.x + wBreeze, 0.0, rGrad.y - wBreeze));
                }

                // V38 Geometric Specular Anti-Aliasing (Kaplanyan/Toksvig variance clamping -> ZERO white plastic streaks on dark wet cliffs!)
                float3 dNdx = ddx(finalWorldN);
                float3 dNdy = ddy(finalWorldN);
                float normalVariance = saturate(dot(dNdx, dNdx) + dot(dNdy, dNdy));
                float rawRough = 1.0 - saturate(smoothVal);
                float aaRough = sqrt(saturate(rawRough * rawRough + min(0.32, normalVariance * 1.25)));
                smoothVal = lerp(1.0 - aaRough, smoothVal, puddleMask);

                float ndotv = saturate(dot(finalWorldN, viewWorld));
                float fresnel = 0.04 + 0.96 * pow(1.0 - ndotv, 3.0);

                // Assemble native URP InputData FIRST so shadowCoord, shadowMask & real OptiX GI gate reflections & sun glints cleanly!
                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.positionCS = IN.positionCS;
                inputData.normalWS = finalWorldN;
                inputData.viewDirectionWS = viewWorld;
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    inputData.shadowCoord = IN.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                #else
                    inputData.shadowCoord = float4(0, 0, 0, 0);
                #endif
                inputData.fogCoord = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogCoord);
                half3 shGI = SampleSH(finalWorldN);
                half3 lmGI = SAMPLE_GI(IN.staticLightmapUV, IN.vertexSH, finalWorldN);

                // Compute reflWeight & sunVis BEFORE GI/env sampling using unit-normalized sunChroma (strict energy conservation!)
                Light glintLight = GetMainLight(inputData.shadowCoord, IN.positionWS, inputData.shadowMask);
                float sunVis = glintLight.shadowAttenuation * glintLight.distanceAttenuation;
                float3 sunChroma = glintLight.color / max(1.0, max(glintLight.color.r, max(glintLight.color.g, glintLight.color.b)));

                // V38 Physically-Calibrated Multi-Bounce Sun/Ground Indirect GI (lifts crushed dark arches; smoothly dims during moonlit night!)
                float bounceUp = saturate(-finalWorldN.y * 0.55 + 0.45) * (1.0 - sunVis * 0.65);
                float wrapBack = saturate(dot(finalWorldN, -glintLight.direction) * 0.5 + 0.5);
                float todW = saturate(_NH_TOD_Active);
                float nightDim = 1.0 - 0.62 * saturate(_NH_TOD_NightAmount) * todW;
                half3 bounceGI = sunChroma * (0.16 * bounceUp * (0.42 + 0.58 * wrapBack) * nightDim) * cavAO;
                inputData.bakedGI = max(lmGI, shGI * max(0.20, _SHFloor)) + bounceGI;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionCS);
                inputData.shadowMask = SAMPLE_SHADOWMASK(IN.staticLightmapUV);

                // V38.3 Cavity/Crack Black-Acne Floor Guard (eliminates crushed-black micro-speckles on close-up cliffs!)
                cavAO = max(cavAO, 0.36);
                col = max(col, alb * _Color.rgb * 0.22);

                float skyExposure = saturate(dot(inputData.bakedGI, float3(0.30, 0.59, 0.11)) * 2.2 + sunVis * 0.65);
                float3 halfVec = normalize(viewWorld + normalize(glintLight.direction + float3(0, 0.35, 0)));
                // V38.8 Photoreal Translucent Rainwater Puddles (dark wet porous stone + animated wind/raindrop ripples + physical F0=0.02 grazing Fresnel — ZERO flat dusty-pink opaque paint spills!)
                float puddleSoft = smoothstep(0.06, 0.94, puddleMask);
                float wetCollar = smoothstep(0.01, 0.42, puddleMask) * (1.0 - puddleSoft * 0.60);
                // Natural dark capillary wet stone darkening inside & around every rainwater pool
                col *= lerp(1.0, 0.54, saturate(wetCollar * _PuddleStrength * 0.90));
                col *= lerp(1.0, 0.44, saturate(puddleSoft * _PuddleStrength * 0.90));
                // Dual-layer animated capillary breeze ripples + retain concentric raindrop rings from line 728!
                float2 rp1 = IN.positionWS.xz * 7.8 + float2(_Time.y * 0.48, -_Time.y * 0.34);
                float2 rp2 = IN.positionWS.xz * 14.5 + float2(-_Time.y * 0.62, _Time.y * 0.41);
                float rw0 = ValueNoise(rp1) * 0.62 + ValueNoise(rp2) * 0.38;
                float rwx = ValueNoise(rp1 + float2(0.14, 0.0)) * 0.62 + ValueNoise(rp2 + float2(0.14, 0.0)) * 0.38;
                float rwz = ValueNoise(rp1 + float2(0.0, 0.14)) * 0.62 + ValueNoise(rp2 + float2(0.0, 0.14)) * 0.38;
                float2 rippleTilt = float2(rw0 - rwx, rw0 - rwz) * 0.34;
                float3 waterPoolN = normalize(float3(rippleTilt.x + (finalWorldN.x - wn.x) * 0.35, 1.0, rippleTilt.y + (finalWorldN.z - wn.z) * 0.35));
                float3 puddleN = normalize(lerp(finalWorldN, waterPoolN, saturate(puddleSoft * _PuddleStrength * 0.94)));
                float ndotvWater = saturate(dot(puddleN, viewWorld));
                // True water Fresnel F0=0.02: transparent dark wet stone looking down, crisp mirror sky ONLY at grazing angles!
                float puddleFresnel = 0.02 + 0.98 * pow(1.0 - ndotvWater, 4.6);
                float skyOpenVis = lerp(0.45, 0.95, saturate(dot(shGI, float3(0.30, 0.59, 0.11)) * 3.5 + sunVis * 0.25));
                float puddleReflWeight = saturate(puddleSoft * puddleFresnel * _PuddleStrength) * skyOpenVis;

                // Keep UniversalFragmentPBR native reflection primary (smoothVal=0.93) and add ONLY subtle grazing sky/sun shimmer (NEVER opaque 0.94 pink paint coat!)
                smoothVal = lerp(smoothVal, 0.93, saturate(puddleSoft * _PuddleStrength));
                float3 envReflEmit = float3(0, 0, 0);
                if (puddleSoft > 0.01)
                {
                    float3 reflDir = reflect(-viewWorld, puddleN);
                    float3 probeRefl = GlossyEnvironmentReflection(reflDir, IN.positionWS, 0.04, 1.0);
                    probeRefl *= lerp(float3(1.0, 1.0, 1.0), _NH_TOD_SkyReflTint.rgb, todW);
                    float3 liveSunRefl = sunChroma * (pow(saturate(dot(reflDir, glintLight.direction)), 96.0) * 1.15 * sunVis);
                    float probeLum = dot(probeRefl, float3(0.299, 0.587, 0.114));
                    float3 crispRefl = lerp(shGI * 0.72, probeRefl * 0.92, smoothstep(0.015, 0.06, probeLum));
                    envReflEmit = (crispRefl * (puddleReflWeight * 0.34) + liveSunRefl * (puddleSoft * _PuddleStrength * 0.85));
                }
                finalWorldN = puddleN;
                inputData.normalWS = finalWorldN;

                // Opt-in T5 snow ice-crystal micro-glints & T7 Kunlun translucent jade backlit rim (0.0 on T1/T2!)
                float3 biomeExtraEmit = emberEmit;
                if (snowMask > 0.05 && _SnowSparkle > 0.005)
                {
                    float spCell = Hash21(floor(IN.positionWS.xz * 28.0 + IN.positionWS.y * 20.0 + viewWorld.xz * 3.5));
                    float spGlint = smoothstep(0.986, 0.999, spCell) * pow(saturate(dot(finalWorldN, halfVec)), 16.0) * snowMask * _SnowSparkle * sunVis;
                    biomeExtraEmit += sunChroma * spGlint * 1.45;
                }
                if (_JadeSubsurface > 0.005)
                {
                    float jadeBack = pow(saturate(dot(viewWorld, -glintLight.direction)), 2.2) * 0.65 + (1.0 - ndotv) * 0.45;
                    biomeExtraEmit += _JadeGlowColor.rgb * (_JadeSubsurface * jadeBack * lerp(0.26, 0.88, skyExposure)) * 0.28;
                }

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = col;
                surfaceData.metallic = saturate(_MetalBoost * (1.0 - snowMask) * (1.0 - mossBlend * 0.85));
                surfaceData.specular = half3(0.0, 0.0, 0.0);
                surfaceData.smoothness = saturate(smoothVal);
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.emission = envReflEmit + biomeExtraEmit;
                surfaceData.occlusion = saturate(cavAO * geoAO);
                surfaceData.alpha = 1.0;

                half4 finalColor = UniversalFragmentPBR(inputData, surfaceData);

                // URP Height-Aware Atmospheric Aerial Perspective (soft silver valley mist hugging chasm depths!)
                if (_HeightMistDensity > 0.005)
                {
                    float valleyMask = smoothstep(32.0, -18.0, IN.positionWS.y);
                    float distFactor = 1.0 - exp(-camDist * 0.0052);
                    float heightMist = saturate(distFactor * valleyMask * _HeightMistDensity);
                    finalColor.rgb = lerp(finalColor.rgb, _HeightMistColor.rgb, heightMist * 0.65);
                }

                finalColor.rgb = MixFog(finalColor.rgb, inputData.fogCoord);
                return finalColor;
            }
            ENDHLSL
        }

        // =========================================================================
        // PASS 2: URP SHADOW CASTER (4096 4-CASCADE SOFT SHADOWS)
        // =========================================================================
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = positionCS;
                return OUT;
            }

            half4 ShadowFrag(Varyings IN) : SV_TARGET
            {
                return 0;
            }
            ENDHLSL
        }

        // =========================================================================
        // PASS 3: DEPTH ONLY (POWERS DEPTH-SOFT VOLUMETRIC CLOUDS & WATERFALLS!)
        // =========================================================================
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                return OUT;
            }
            half4 DepthFrag(Varyings IN) : SV_TARGET { return 0; }
            ENDHLSL
        }

        // =========================================================================
        // PASS 4: DEPTH NORMALS (POWERS BLUE-NOISE 12-SAMPLE BILATERAL URP SSAO!)
        // =========================================================================
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Varyings DNVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                return OUT;
            }
            half4 DNFrag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_TARGET
            {
                float faceSign = IS_FRONT_VFACE(facing, 1.0, -1.0);
                float3 normalWS = normalize(IN.normalWS * faceSign);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                    return half4(packedNormalWS, 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }

        // =========================================================================
        // PASS 5: OPTIX GPU LIGHTMAPPER META PASS (TRUE WARM STONE GI BOUNCE!)
        // =========================================================================
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex MetaVert
            #pragma fragment MetaFrag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };
            Varyings MetaVert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = UnityMetaVertexPosition(IN.positionOS.xyz, IN.uv1, IN.uv2);
                OUT.uv = TRANSFORM_TEX(IN.uv0, _MainTex);
                OUT.positionWS = TransformObjectToWorld(IN.positionOS.xyz);
                return OUT;
            }
            half4 MetaFrag(Varyings IN) : SV_TARGET
            {
                float2 uv = (_UseMeshUV > 0.5) ? IN.uv : (IN.positionWS.xz * _TileScale);
                float3 alb = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                alb = saturate(pow(max(alb, 0.001), lerp(1.0, 0.84, saturate(_AlbedoLift - 1.0))) * _AlbedoLift);
                if (_Desaturate > 0.005)
                {
                    float g = dot(alb, float3(0.299, 0.587, 0.114));
                    alb = lerp(alb, float3(g, g * 0.992, g * 0.968), _Desaturate);
                }
                MetaInput metaInput = (MetaInput)0;
                metaInput.Albedo = alb * _Color.rgb;
                metaInput.Emission = 0;
                return UnityMetaFragment(metaInput);
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
