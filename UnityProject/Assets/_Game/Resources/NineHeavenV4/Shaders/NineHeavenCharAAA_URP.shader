Shader "Zaomeng/NineHeaven/CharAAA_URP"
{
    // 九重天 V4 Phase 1 · 电影级角色次时代着色器（完全向下兼容 NineHeavenWindField 风场参数）
    // 核心 3A 渲染升级（对标《黑神话：悟空》《只狼》）：
    //   1) 预积分双层皮肤次表面散射（Pre-Integrated Skin SSS + 背光暖红透射 + 柔化人脸硬阴影交界线）
    //   2) 双瓣高光（皮肤微油膜高光 + 丝绸/羽衣 Charlie 各向异性织锦光泽 + 青铜浮雕棱角曲率提亮）
    //   3) 程序化近景微法线（皮肤毛孔 / 唐宋斜纹织锦 / 锻造青铜微粒，拉近至 30cm 依旧刀锋锐利）
    //   4) 深度凹缝古铜包浆压暗 + 高级天光轮廓分离（Rim Separation）
    Properties
    {
        [MainTexture] _BaseMap ("Albedo 4K", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal Map 4K", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1.0
        _OcclusionMap ("Occlusion", 2D) = "white" {}
        _OcclusionStrength ("Occlusion Strength", Range(0, 1)) = 0.88
        _MetallicGlossMap ("Metallic(R) AO(G) SSS(B) Smoothness(A)", 2D) = "black" {}
        _UseMetallicMap ("Use MetallicGloss Map", Float) = 1.0
        _Metallic ("Metallic", Range(0, 1)) = 0.10
        _Smoothness ("Smoothness", Range(0, 1)) = 0.30
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        [NoScaleOffset] _EmissionMap ("Emission Map", 2D) = "black" {}
        [HDR] _EmissionMapColor ("Emission Map Tint", Color) = (0, 0, 0, 1)
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.0

        [Header(AAA Film Grade Skin Silk and Metal)]
        _SkinSSSStrength ("Skin SSS Strength", Range(0, 1.5)) = 0.85
        _SkinSSSColor ("Skin Subsurface Tint", Color) = (0.86, 0.28, 0.16, 1)
        _BacklitSSS ("Ear/Nose Backlit SSS", Range(0, 1.0)) = 0.25
        _MicroPoreStrength ("8K Skin Micro-Pore Detail", Range(0, 0.8)) = 0.0
        _MicroWeaveStrength ("8K Fabric Micro-Weave Detail", Range(0, 0.8)) = 0.0
        _HeadMaterialMode ("Head Multi-Material Mode (0=Body, 1=4K Head)", Float) = 0.0
        _SkinPeachFuzz ("Skin Vellus Peach-Fuzz Velvet", Range(0, 1.5)) = 0.55
        _HairAnisoStrength ("Anisotropic Kajiya-Kay Hair Sheen", Range(0, 1.5)) = 0.72
        _EyeCatchlightBoost ("Wet Cornea Pinpoint Catchlight", Range(0, 2.5)) = 1.45
        _DetailNormalStrength ("Micro Detail Normal Strength", Range(0, 1.0)) = 0.32
        _DetailTile ("Micro Detail Tile", Float) = 42.0
        _EdgeWearSpec ("Metallic Ridge Spec Boost", Range(0, 0.6)) = 0.24
        _RimStrength ("Cinematic Silhouette Rim", Range(0, 0.5)) = 0.16

        [Header(Alpine Wind Cloth and Hair Motion)]
        _ClothWindAmp ("Cloth Wind Amplitude (m)", Range(0, 0.08)) = 0.016
        _HairFlutterAmp ("Hair/Feather Flutter (m)", Range(0, 0.06)) = 0.008
        _WindFreq ("Wind Ripple Frequency", Range(0.5, 4.0)) = 1.35
        _ClothSheen ("Silk/Feather Rim Sheen", Range(0, 0.8)) = 0.16

        [Header(Per Character Runtime Inertia)]
        _CharMoveVel ("Character Velocity WS", Vector) = (0, 0, 0, 0)
        _WindTimeOverride ("Unscaled Time Fallback", Float) = 0.0

        [Header(Phase 3 RealTime Boss Battle Damage)]
        _BattleDamage ("Battle Damage (0=Pristine, 1=Shattered)", Range(0, 1)) = 0.0
        [HDR] _BattleDamageGlow ("Battle Damage Molten Crack Glow", Color) = (1.85, 0.46, 0.08, 1)

        [Header(Item 3 Real 3D Death Dissolve)]
        _DeathDissolve ("Death Dissolve (0=Alive, 1=Vanished)", Range(0, 1)) = 0.0
        [HDR] _DeathDissolveColor ("Death Dissolve Burn Edge Glow", Color) = (2.6, 1.32, 0.26, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
        }
        Cull Off
        ZWrite On
        LOD 250

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _BaseColor;
            float4 _EmissionColor;
            float4 _EmissionMapColor;
            float4 _SkinSSSColor;
            float4 _CharMoveVel;
            float _BumpScale;
            float _OcclusionStrength;
            float _UseMetallicMap;
            float _Metallic;
            float _Smoothness;
            float _Cutoff;
            float _SkinSSSStrength;
            float _BacklitSSS;
            float _MicroPoreStrength;
            float _MicroWeaveStrength;
            float _HeadMaterialMode;
            float _SkinPeachFuzz;
            float _HairAnisoStrength;
            float _EyeCatchlightBoost;
            float _DetailNormalStrength;
            float _DetailTile;
            float _EdgeWearSpec;
            float _RimStrength;
            float _ClothWindAmp;
            float _HairFlutterAmp;
            float _WindFreq;
            float _ClothSheen;
            float _WindTimeOverride;
            float _BattleDamage;
            float4 _BattleDamageGlow;
            float _DeathDissolve;
            float4 _DeathDissolveColor;
        CBUFFER_END

        float _NH_WindStrength;
        float _NH_GustStrength;
        float4 _NH_WindDir;

        float3 ApplyCharClothWindWS(float3 posWS, float4 vColor)
        {
            float clothW = vColor.r;
            float hairW = vColor.g;
            if (clothW + hairW < 0.002)
                return posWS;

            float phaseSeed = vColor.b * 6.283185;
            float t = (_WindTimeOverride > 0.0001) ? _WindTimeOverride : _Time.y;
            // 硬上限钳制全局山风强度，避免狂风把角色布料/发尾拉成高频抽搐
            float gStr = clamp((_NH_WindStrength > 0.001) ? _NH_WindStrength : 0.70, 0.0, 1.05);
            float gust = saturate(_NH_GustStrength) * 0.55;
            float3 wDir = (dot(_NH_WindDir.xyz, _NH_WindDir.xyz) > 0.001)
                ? normalize(_NH_WindDir.xyz)
                : normalize(float3(0.82, -0.06, 0.56));
            float3 sideDir = normalize(cross(float3(0, 1, 0), wDir) + float3(0, 0, 1e-4));

            float freq = clamp(_WindFreq, 0.5, 2.2);
            float spatial = posWS.x * 1.45 + posWS.z * 1.55 + posWS.y * 2.1 + phaseSeed;
            // 舒缓低频仙侠丝绸缓波（彻底告别电动牙刷式 8~11 rad/s 高频抖动！）
            float primaryWave = sin(t * (freq * 0.78) - spatial);
            float secondaryWave = sin(t * (freq * 1.18) - spatial * 1.25 + 1.3);
            float gustPush = (0.45 + 0.55 * gust) * gStr;

            float3 clothDisp = wDir * ((0.30 + 0.55 * primaryWave) * gustPush * _ClothWindAmp * clothW)
                             + sideDir * (secondaryWave * (0.45 + 0.45 * gust) * _ClothWindAmp * 0.55 * clothW);
            clothDisp.y += abs(secondaryWave) * _ClothWindAmp * 0.14 * clothW;

            float flutterA = sin(t * (freq * 1.08) - spatial * 1.45);
            float flutterB = cos(t * (freq * 1.48) + spatial * 1.15);
            float3 hairDisp = wDir * ((0.35 + 0.50 * flutterA) * gustPush * _HairFlutterAmp * hairW)
                            + sideDir * (flutterB * _HairFlutterAmp * 0.65 * hairW)
                            + float3(0, flutterA * _HairFlutterAmp * 0.20 * hairW, 0);

            float3 vel = _CharMoveVel.xyz;
            float speed = length(vel);
            float3 dragDisp = float3(0, 0, 0);
            if (speed > 0.08)
            {
                float3 dragDir = -vel / speed;
                float dragK = saturate(speed / 6.5);
                dragDisp = dragDir * (dragK * (_ClothWindAmp * 1.10 * clothW + _HairFlutterAmp * 1.00 * hairW));
                dragDisp.y += dragK * 0.008 * (clothW + hairW);
            }

            float3 totalDisp = clothDisp + hairDisp + dragDisp;
            float dispLen = length(totalDisp);
            if (dispLen > 0.032)
                totalDisp *= (0.032 / dispLen);

            return posWS + totalDisp;
        }

        // 全 Pass 共享 3D 无周期哈希与噪声（供 ForwardLit 战损/消散 及 ShadowCaster/DepthOnly/DepthNormals 同步裁切，杜绝残影！）
        float3 Hash33(float3 p3)
        {
            p3 = frac(p3 * float3(0.1031, 0.1030, 0.0973));
            p3 += dot(p3, p3.yxz + 33.33);
            return frac((p3.xxy + p3.yxx) * p3.zyx);
        }

        float Noise3D(float3 p)
        {
            float3 i = floor(p);
            float3 f = frac(p);
            float3 u = f * f * (3.0 - 2.0 * f);
            float n000 = Hash33(i + float3(0, 0, 0)).x;
            float n100 = Hash33(i + float3(1, 0, 0)).x;
            float n010 = Hash33(i + float3(0, 1, 0)).x;
            float n110 = Hash33(i + float3(1, 1, 0)).x;
            float n001 = Hash33(i + float3(0, 0, 1)).x;
            float n101 = Hash33(i + float3(1, 0, 1)).x;
            float n011 = Hash33(i + float3(0, 1, 1)).x;
            float n111 = Hash33(i + float3(1, 1, 1)).x;
            float nx00 = lerp(n000, n100, u.x);
            float nx10 = lerp(n010, n110, u.x);
            float nx01 = lerp(n001, n101, u.x);
            float nx11 = lerp(n011, n111, u.x);
            return lerp(lerp(nx00, nx10, u.y), lerp(nx01, nx11, u.y), u.z);
        }

        float Fbm3D(float3 p)
        {
            float v = 0.0;
            float a = 0.52;
            v += a * Noise3D(p); p = p * 2.03 + float3(13.7, 7.1, 19.3); a *= 0.5;
            v += a * Noise3D(p); p = p * 2.07 + float3(5.3, 17.9, 11.1); a *= 0.5;
            v += a * Noise3D(p);
            return v;
        }

        float3 ResolveRestPos3D(float3 restUv2, float3 posOS)
        {
            return (dot(restUv2, restUv2) > 1e-6) ? restUv2 : (posOS * 0.45 + float3(0.0, 0.50, 0.0));
        }

        // 严格拉伸至全动态范围 [0..1] 的 3D 预蒙皮空间死亡烧蚀场：由四肢/下摆/外缘卷曲向躯干核心化烟蒸发，0%→100% 均匀细腻！
        float EvalDeathDissolveField(float3 p3)
        {
            float3 warp = float3(
                Noise3D(p3 * 5.2 + float3(1.9, 4.3, 7.1)),
                Noise3D(p3 * 5.2 + float3(8.4, 2.1, 3.6)),
                Noise3D(p3 * 5.2 + float3(3.7, 9.2, 5.4))
            ) - 0.5;
            float3 pw = p3 * 6.5 + warp * 1.18;
            float nMacro = saturate((Fbm3D(pw) - 0.24) * 2.20);
            float nFine  = Noise3D(p3 * 22.0 + warp * 1.8);
            float yNorm  = saturate(p3.y);
            float radialFromCore = saturate(length(float3(p3.x * 1.20, (yNorm - 0.52) * 0.80, p3.z * 1.20)) * 1.30);
            float raw = yNorm * 0.28 + (1.0 - radialFromCore) * 0.24 + nMacro * 0.56 + nFine * 0.16;
            return saturate((raw - 0.16) / 0.84);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);          SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);          SAMPLER(sampler_BumpMap);
            TEXTURE2D(_OcclusionMap);     SAMPLER(sampler_OcclusionMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);
            TEXTURE2D(_EmissionMap);      SAMPLER(sampler_EmissionMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                float3 restPos : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float4 vColor : TEXCOORD4;
                float fogCoord : TEXCOORD5;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 6);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    float4 shadowCoord : TEXCOORD7;
                #endif
                float3 restPos : TEXCOORD8;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            // 单遍极速 3D Voronoi F2-F1（27 次迭代零寄存器溢出，100% 兼容 DX11/Vulkan SM3.5，输出自然多边形青铜碎裂网络）
            float VoronoiCrack3D(float3 x, out float cellSeed)
            {
                float3 n = floor(x);
                float3 f = frac(x);
                float d1 = 8.0;
                float d2 = 8.0;
                cellSeed = 0.5;

                for (int k = -1; k <= 1; k++)
                {
                    for (int j = -1; j <= 1; j++)
                    {
                        for (int i = -1; i <= 1; i++)
                        {
                            float3 g = float3((float)i, (float)j, (float)k);
                            float3 o = Hash33(n + g) * 0.84 + 0.08;
                            float3 r = g + o - f;
                            float d = dot(r, r);
                            if (d < d1)
                            {
                                d2 = d1;
                                d1 = d;
                                cellSeed = o.y;
                            }
                            else if (d < d2)
                            {
                                d2 = d;
                            }
                        }
                    }
                }
                return sqrt(max(d2, 1e-6)) - sqrt(max(d1, 1e-6));
            }

            // 极轻量零贴图近景微观程序化法线（区分皮肤微毛孔 / 织锦斜纹 / 锻铜微粒）
            float2 EvalProceduralDetailGrad(float2 uv, float skinM, float metalM)
            {
                float2 p = uv * _DetailTile * 6.283185;
                // 皮肤微细毛孔（各向同性点状微凹）
                float2 pore = float2(
                    sin(p.x * 1.7 + sin(p.y * 1.3)) * cos(p.y * 1.9),
                    cos(p.x * 1.5 - cos(p.y * 1.8)) * sin(p.x * 1.4)
                ) * 0.45;
                // 唐宋丝绸/布衣斜纹经纬
                float2 weave = float2(
                    sin(p.x * 2.2 + p.y * 1.1) * 0.55 + sin(p.x * 4.4) * 0.25,
                    cos(p.y * 2.2 - p.x * 1.1) * 0.55 + cos(p.y * 4.4) * 0.25
                ) * 0.65;
                // 锻打古铜/精钢微拉丝颗粒
                float2 grain = float2(
                    sin(p.x * 2.9 + sin(p.y * 0.6) * 2.0),
                    cos(p.y * 1.1 + cos(p.x * 2.3)) * 0.6
                ) * 0.50;

                float clothM = saturate(1.0 - skinM - metalM);
                return pore * skinM + grain * metalM + weave * clothM;
            }

            Varyings Vert(Attributes IN)
            {
                Varyings OUT = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyCharClothWindWS(posWS, IN.color);
                VertexNormalInputs nrmIn = GetVertexNormalInputs(IN.normalOS, IN.tangentOS);

                OUT.positionWS = posWS;
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = nrmIn.normalWS;
                real sign = IN.tangentOS.w * GetOddNegativeScale();
                OUT.tangentWS = float4(nrmIn.tangentWS.xyz, sign);
                OUT.vColor = IN.color;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.fogCoord = ComputeFogFactor(OUT.positionCS.z);
                OUT.restPos = ResolveRestPos3D(IN.restPos, IN.positionOS.xyz);

                OUTPUT_LIGHTMAP_UV(IN.staticLightmapUV, unity_LightmapST, OUT.staticLightmapUV);
                OUTPUT_SH(OUT.normalWS, OUT.vertexSH);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    VertexPositionInputs tmpPos = (VertexPositionInputs)0;
                    tmpPos.positionWS = posWS;
                    tmpPos.positionCS = OUT.positionCS;
                    OUT.shadowCoord = GetShadowCoord(tmpPos);
                #endif
                return OUT;
            }

            half4 Frag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv);
                if (_Cutoff > 0.001)
                    clip(baseSample.a - _Cutoff);

                // 第 3 项 · 真 3D 预蒙皮噪点死亡烧蚀裁切（0=存活, 1=彻底化灰消散，阴影与深度 Pass 1:1 同步裁切！）
                float deathRemain = 1.0;
                if (_DeathDissolve > 0.001)
                {
                    float cut = _DeathDissolve * 1.08 - 0.04;
                    deathRemain = EvalDeathDissolveField(IN.restPos) - cut;
                    clip(deathRemain);
                }

                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                // 物理能量守恒软压顶：防止白丝袍在高光/去阴影后在 HDR Bloom 下过曝洗白，完整保留 4K 丝绸折痕！
                half peakC = max(albedo.r, max(albedo.g, albedo.b));
                if (peakC > 0.56h)
                {
                    half compressed = 0.56h + (peakC - 0.56h) / (1.0h + (peakC - 0.56h) * 2.8h);
                    albedo *= (compressed / max(peakC, 1e-4h));
                }
                half occSample = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_OcclusionMap, IN.uv).g;
                half occlusion = lerp(1.0h, occSample, (half)_OcclusionStrength);

                float3 nRaw = IN.normalWS;
                float nLenSq = dot(nRaw, nRaw);
                float3 geomN = (nLenSq > 1e-5) ? (nRaw * rsqrt(nLenSq)) : float3(0, 1, 0);
                geomN = IS_FRONT_VFACE(facing, geomN, -geomN);

                float softMask = saturate(IN.vColor.r + IN.vColor.g);
                half dynMetallic;
                half dynSmoothness;
                float skinMask;

                if (_UseMetallicMap > 0.5)
                {
                    half4 mg = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, IN.uv);
                    dynMetallic = (half)saturate(mg.r * (1.0 - softMask * 0.72));
                    dynSmoothness = (half)saturate(mg.a - softMask * 0.06);
                    skinMask = mg.b * (1.0 - softMask) * step(_Cutoff, 0.01);
                    occlusion = min(occlusion, lerp(1.0h, mg.g, (half)_OcclusionStrength));
                }
                else
                {
                    float luma = dot(albedo, half3(0.299h, 0.587h, 0.114h));
                    float maxC = max(albedo.r, max(albedo.g, albedo.b));
                    float minC = min(albedo.r, min(albedo.g, albedo.b));
                    float sat = (maxC - minC) / max(maxC, 0.001);
                    skinMask = saturate((albedo.r - albedo.b - 0.07) * 7.0)
                             * saturate((albedo.r - albedo.g + 0.02) * 8.0)
                             * saturate((luma - 0.22) * 3.5)
                             * (1.0 - saturate((sat - 0.52) * 4.0))
                             * (1.0 - softMask)
                             * step(_Cutoff, 0.01);
                    dynMetallic = (half)saturate(_Metallic * (1.0 - skinMask));
                    dynSmoothness = (half)saturate(_Smoothness - softMask * 0.12);
                }

                // 距离衰减近景微法线（仅在 6m 内近距离特写清晰显现，远景平滑消隐零闪烁！）
                float camDist = length(_WorldSpaceCameraPos - IN.positionWS);
                float detailFade = (1.0 - smoothstep(1.8, 6.5, camDist)) * _DetailNormalStrength;

                float3 nWS = geomN;
                float3 tWS_out = float3(1, 0, 0);
                float3 bWS_out = float3(0, 1, 0);
                float microRelief = 0.0;
                float poreMod = 0.5;
                float hairJitter = 0.0;

                // Head 4K 多材质精准分区：眼珠湿润角膜(mg.a > 0.84) / 发髻胡须眉发(hairMask) / 活肤(skinMask) / 古金属冠簪(dynMetallic)
                float headMode = step(0.5, _HeadMaterialMode);
                float eyeMask = headMode * smoothstep(0.84, 0.91, (float)dynSmoothness) * (1.0 - smoothstep(0.15, 0.35, (float)dynMetallic)) * (1.0 - smoothstep(0.20, 0.45, skinMask));
                float hairMask = headMode * saturate(1.0 - skinMask * 1.15 - (float)dynMetallic * 1.35 - eyeMask * 1.25);

                float3 tRaw = IN.tangentWS.xyz;
                float tLenSq = dot(tRaw, tRaw);
                if (tLenSq > 1e-4)
                {
                    float3 tWS = tRaw * rsqrt(tLenSq);
                    float3 bWS = normalize(cross(geomN, tWS) * IN.tangentWS.w);
                    tWS_out = tWS;
                    bWS_out = bWS;
                    float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, IN.uv), _BumpScale);
                    if (detailFade > 0.005)
                    {
                        float2 dGrad = EvalProceduralDetailGrad(IN.uv, skinMask, (float)dynMetallic);
                        nTS.xy += dGrad * (detailFade * 0.38);
                    }
                    // 修复版双倍频视距自适应皮肤真实毛孔与肌理（中频 320x 对话视距清晰破瓷 + 高频 760x 超近景细孔，远景零闪烁！）
                    if (_MicroPoreStrength > 0.005 && skinMask > 0.08)
                    {
                        float2 pUV1 = IN.uv * 320.0;
                        float pDeriv1 = max(length(ddx(pUV1)), length(ddy(pUV1)));
                        float pFade1 = saturate(1.0 - smoothstep(1.25, 3.20, pDeriv1));
                        float p1a = sin(pUV1.x + sin(pUV1.y * 0.79) * 1.4) * cos(pUV1.y + cos(pUV1.x * 0.83) * 1.4);
                        float p1b = sin(pUV1.x * 1.73 - pUV1.y * 1.29) * cos(pUV1.x * 1.17 + pUV1.y * 1.61);

                        float2 pUV2 = IN.uv * 760.0;
                        float pDeriv2 = max(length(ddx(pUV2)), length(ddy(pUV2)));
                        float pFade2 = saturate(1.0 - smoothstep(1.10, 2.80, pDeriv2));
                        float p2 = sin(pUV2.x * 1.31 + sin(pUV2.y * 1.11)) * cos(pUV2.y * 1.37 - cos(pUV2.x * 0.93));

                        float combX = (p1a * 0.65 + p1b * 0.45) * pFade1 + p2 * 0.55 * pFade2;
                        float combY = (p1a * 0.55 - p1b * 0.50) * pFade1 - p2 * 0.48 * pFade2;
                        float pAmt = _MicroPoreStrength * skinMask;
                        nTS.xy += float2(combX, combY) * (0.34 * pAmt);
                        poreMod = saturate(0.5 + (p1a * pFade1 * 0.32 + p2 * pFade2 * 0.25));
                        // 毛孔微凹处略增粗糙度并压深极轻微肌理微阴影，彻底消灭塑料均质釉面！
                        dynSmoothness = (half)saturate((float)dynSmoothness - (0.5 - poreMod) * 0.14 * pAmt);
                        albedo *= (half)(1.0 - saturate(0.45 - poreMod) * 0.075 * pAmt);
                    }
                    // 修复版双倍频唐宋麻布/丝绸/粗革经纬织纹（中频 240x 实机清晰可见布纹 + 高频 620x 细丝！）
                    float clothWeaveM = saturate(1.0 - (float)dynMetallic * 1.4 - skinMask * 1.2) * (1.0 - headMode);
                    if (_MicroWeaveStrength > 0.005 && clothWeaveM > 0.08)
                    {
                        float2 wUV1 = IN.uv * 240.0;
                        float wDeriv1 = max(length(ddx(wUV1)), length(ddy(wUV1)));
                        float wFade1 = saturate(1.0 - smoothstep(1.20, 3.20, wDeriv1));
                        float wx1 = sin(wUV1.x);
                        float wy1 = sin(wUV1.y);

                        float2 wUV2 = IN.uv * 620.0;
                        float wDeriv2 = max(length(ddx(wUV2)), length(ddy(wUV2)));
                        float wFade2 = saturate(1.0 - smoothstep(1.10, 2.80, wDeriv2));
                        float wx2 = sin(wUV2.x + wUV2.y * 0.5);
                        float wy2 = cos(wUV2.y - wUV2.x * 0.5);

                        float wAmt = _MicroWeaveStrength * clothWeaveM;
                        nTS.xy += float2((wx1 * wy1 * 0.30 * wFade1 + wx2 * 0.18 * wFade2), ((wx1 - wy1) * 0.22 * wFade1 + wy2 * 0.16 * wFade2)) * wAmt;
                        dynSmoothness = (half)saturate((float)dynSmoothness - (wx1 * wy1 * wFade1) * 0.06 * wAmt);
                        albedo *= (half)(1.0 + (wx1 * wy1 * wFade1) * 0.032 * wAmt);
                    }
                    // 发丝各向异性微扰（平滑丝绸缕丝感，杜绝亮白碎噪点）
                    if (hairMask > 0.08)
                    {
                        hairJitter = (sin(IN.uv.x * 260.0 + IN.uv.y * 80.0) * 0.6 + cos(IN.uv.x * 140.0 - IN.uv.y * 220.0) * 0.4) * 0.10;
                    }
                    nTS = normalize(nTS);
                    microRelief = saturate(length(nTS.xy) * 1.45);
                    nWS = normalize(tWS * nTS.x + bWS * nTS.y + geomN * max(0.24, nTS.z));
                }

                // 凹缝微微增糙、青铜雕花凸棱略提光泽
                float ridgeBoost = saturate((occlusion - 0.55) * 2.2) * (float)dynMetallic * _EdgeWearSpec;
                dynSmoothness = (half)saturate((float)dynSmoothness - microRelief * 0.05 + ridgeBoost * 0.35);

                // 第四夜 · 几何高光抗锯齿（Kaplanyan/Toksvig Normal Variance Roughness，对齐悟空 V4 SkinArmor_URP，彻底消除 4K 法线颗粒噪点！）
                float3 dNdxAA = ddx(nWS);
                float3 dNdyAA = ddy(nWS);
                float normalVarAA = saturate(dot(dNdxAA, dNdxAA) + dot(dNdyAA, dNdyAA));
                float rawRoughAA = 1.0 - (float)dynSmoothness;
                float aaRough = sqrt(saturate(rawRoughAA * rawRoughAA + normalVarAA * 0.34));
                dynSmoothness = (half)saturate(1.0 - aaRough);

                // 第 2 项重写 · 3A 预蒙皮 3D 空间物理战损着色器（_BattleDamage 0..1）：
                // 1) 三重掩码严防串色：vColor.a 骨骼权重硬屏蔽头/脸/颈/手/发片 + 皮肤通道保护 + 红绸排除 + 金属甲片门槛；
                // 2) 非对称重击震心 + 单遍 3D 域扭曲 Voronoi 青铜碎裂 + 细枝发丝裂（零 UV 接缝、零蒙皮漂移、零橘色交叉贴纸！）；
                // 3) 四层真实物理表现：深哑光炭黑烟熏焦斑 + 剥漆亮铜刮痕崩边 + 分支外表面梯度真 3D 凹裂法线 + 深嵌黑体暗红熔芯。
                half3 battleCrackEmissive = half3(0, 0, 0);
                float crackRelief = 0.0;
                float crackBumpMask = 0.0;
                if (_BattleDamage > 0.005)
                {
                    float dmg = saturate(_BattleDamage);
                    float3 p3 = IN.restPos;

                    // 严格生物/材质分层保护：
                    // 头/脸/颈/下巴/双手/手指/发片羽片已由骨骼权重烘焙为 vColor.a = 0.00，再用收紧阈值杜绝手腕/领口过渡渗漏！
                    float boneArmorZone = saturate(IN.vColor.a);
                    float strictTorsoLimb = smoothstep(0.55, 0.92, boneArmorZone);
                    float skinSafe = 1.0 - smoothstep(0.18, 0.42, skinMask);
                    float clothSafe = 1.0 - smoothstep(0.10, 0.35, softMask);
                    float cardSafe = step(_Cutoff, 0.01);
                    float redSilkMask = smoothstep(0.11, 0.22, (float)albedo.r - max((float)albedo.g, (float)albedo.b))
                                      * (1.0 - smoothstep(0.18, 0.36, (float)dynMetallic));
                    float metalPlateMask = smoothstep(0.08, 0.26, (float)dynMetallic) * (1.0 - redSilkMask);

                    float sootZone = strictTorsoLimb * skinSafe * cardSafe * (1.0 - redSilkMask * 0.72);
                    float armorCrackMask = strictTorsoLimb * metalPlateMask * skinSafe * clothSafe * cardSafe;

                    // 将 Fbm3D 拉伸至全动态范围 [0..1]
                    float fbmMacro  = saturate((Fbm3D(p3 * 6.8  + float3(2.3, 1.1, 4.7)) - 0.24) * 2.15);
                    float fbmDetail = saturate((Fbm3D(p3 * 19.5 + float3(9.1, 3.4, 2.6)) - 0.24) * 2.15);

                    // 非对称重击受创震心（主胸甲偏左、右兽首肩甲、左肩与战裙上沿；熔热余烬严格收束在胸肩主创核！）
                    float3 dChest    = (p3 - float3(-0.04, 0.58, 0.0)) * float3(4.4, 4.8, 2.8);
                    float3 dPauldron = (p3 - float3( 0.16, 0.67, 0.0)) * float3(4.8, 5.2, 3.2);
                    float3 dPauldL   = (p3 - float3(-0.17, 0.63, 0.0)) * float3(5.2, 5.4, 3.4);
                    float3 dAbdomen  = (p3 - float3( 0.05, 0.43, 0.0)) * float3(4.5, 4.8, 3.0);
                    float hitChest    = exp(-dot(dChest, dChest));
                    float hitPauldron = exp(-dot(dPauldron, dPauldron));
                    float hitPauldL   = exp(-dot(dPauldL, dPauldL));
                    float hitAbdomen  = exp(-dot(dAbdomen, dAbdomen));

                    float impactRaw = max(max(hitChest, hitPauldron * 0.94), max(hitPauldL * 0.78, hitAbdomen * 0.72));
                    float torsoHotCore = max(hitChest, hitPauldron * 0.90);
                    float epicenter = saturate(impactRaw * 0.80 + fbmMacro * 0.44 - 0.14);
                    float localDmg  = saturate(dmg * (0.42 + 0.86 * epicenter));

                    // Layer A: 爆炸烟熏炭黑焦斑与火药灰烬（围绕受创震心与雕花凹缝，哑光焦黑与亮铜形成真实 3A 战损反差）
                    float creviceBias = 1.0 - saturate((float)occlusion * 0.74);
                    float scorchField = fbmMacro * 0.48 + fbmDetail * 0.24 + impactRaw * 0.52 + creviceBias * 0.24;
                    float scorch = smoothstep(0.82 - dmg * 0.54, 1.10 - dmg * 0.40, scorchField) * smoothstep(0.10, 0.45, dmg) * sootZone;
                    half3 sootCol = half3(0.030h, 0.025h, 0.022h);
                    albedo = lerp(albedo, albedo * half3(0.16h, 0.14h, 0.12h) + sootCol * 0.20h, (half)(scorch * 0.86));
                    dynSmoothness = (half)saturate((float)dynSmoothness * (1.0 - scorch * 0.82));
                    dynMetallic   = (half)saturate((float)dynMetallic * (1.0 - scorch * 0.78));

                    // Layer B & C: 锐利细碎 3D 域扭曲 Voronoi 青铜碎甲裂缝 + 细枝发丝崩裂（彻底告别宽粗熔岩沟！）
                    float3 pMacro = p3 * 9.8;
                    float3 macroWarp = float3(
                        Fbm3D(pMacro * 0.58 + float3(1.7, 9.2, 3.4)),
                        Fbm3D(pMacro * 0.58 + float3(8.3, 2.8, 5.1)),
                        Fbm3D(pMacro * 0.58 + float3(4.1, 6.5, 9.7))
                    ) - 0.5;
                    float3 microJagged = float3(
                        Noise3D(pMacro * 4.2 + float3(2.1, 0.4, 7.3)),
                        Noise3D(pMacro * 4.2 + float3(6.8, 3.9, 1.2)),
                        Noise3D(pMacro * 4.2 + float3(0.9, 8.1, 4.6))
                    ) - 0.5;

                    float cellSeedA = 0.5;
                    float dEdgeA = VoronoiCrack3D(pMacro + macroWarp * 0.78 + microJagged * 0.30, cellSeedA);

                    // 极细 3D 山脊崩裂枝纹（只在胸肩重创震心附近炸开锐利细枝）
                    float nSub1 = Noise3D(p3 * 25.0 + macroWarp * 1.5 + float3(3.1, 7.2, 1.9));
                    float nSub2 = Noise3D(p3 * 40.0 + microJagged * 1.8 + float3(8.4, 2.5, 6.3));
                    float dEdgeB = abs((nSub1 * 0.65 + nSub2 * 0.35) - 0.5) * 2.0;

                    // 裂纹按局部战损程度由震心蔓延（裙甲/腿甲保持轻度物理裂痕与烟熏，重心集中在胸甲与双肩！）
                    float upperWeight = lerp(0.76, 1.0, smoothstep(0.42, 0.56, p3.y));
                    float crackGateA = smoothstep(0.28, 0.70, localDmg * upperWeight + (cellSeedA - 0.5) * 0.20) * armorCrackMask;
                    float crackGateB = smoothstep(0.56, 0.90, localDmg) * smoothstep(0.14, 0.02, dEdgeA) * armorCrackMask;

                    // 收窄至真实厚青铜甲刀锋级裂口宽度（彻底消除卡通熔岩怪厚橙沟！）
                    float widthA = lerp(0.018, 0.052, saturate(localDmg * 1.08));
                    float widthB = lerp(0.014, 0.036, saturate(localDmg));

                    // 物理凹陷裂口槽（深黑焦裂空腔）
                    float cavityA = (1.0 - smoothstep(widthA * 0.25, widthA, dEdgeA)) * crackGateA;
                    float cavityB = (1.0 - smoothstep(widthB * 0.25, widthB, dEdgeB)) * crackGateB * 0.82;
                    float crackCavity = saturate(max(cavityA, cavityB));

                    // 紧贴裂口外围的热回火暗铜焦黑边
                    float heatHalo = (1.0 - smoothstep(widthA * 0.85, widthA * 3.4, dEdgeA)) * crackGateA * (1.0 - crackCavity);

                    // 碎裂外缘剥漆亮铜崩边 + 受创高棱刀痕刮擦（表层古铜包浆崩落，露出冷冽高反光裸铜与精钢刮痕！）
                    float chipFlake = smoothstep(0.26, 0.70, fbmDetail);
                    float chipBandA = smoothstep(widthA * 0.85, widthA * 1.35, dEdgeA) * (1.0 - smoothstep(widthA * 1.65, widthA * 3.4, dEdgeA)) * crackGateA;
                    float chipEdge  = saturate(chipBandA) * (0.48 + 0.52 * chipFlake);
                    float gougeMark = smoothstep(0.64, 0.88, fbmDetail * 0.72 + impactRaw * 0.42) * smoothstep(0.18, 0.62, localDmg) * armorCrackMask * 0.58;
                    float totalChip = saturate(chipEdge + gougeMark * (1.0 - crackCavity));

                    // 应用热回火暗边 -> 剥漆亮铜崩边 -> 深黑碎裂凹槽
                    albedo = lerp(albedo, albedo * half3(0.26h, 0.21h, 0.17h), (half)(heatHalo * 0.78));
                    half3 rawBronzeCol = half3(0.86h, 0.74h, 0.48h);
                    albedo = lerp(albedo, max(albedo * 1.45h, rawBronzeCol), (half)(totalChip * 0.72));
                    dynMetallic   = (half)saturate((float)dynMetallic + totalChip * 0.38);
                    dynSmoothness = (half)saturate((float)dynSmoothness + totalChip * 0.26);

                    albedo = lerp(albedo, half3(0.010h, 0.008h, 0.007h), (half)(crackCavity * 0.97));
                    dynMetallic   = (half)saturate((float)dynMetallic * (1.0 - crackCavity * 0.96));
                    dynSmoothness = (half)saturate((float)dynSmoothness * (1.0 - crackCavity * 0.90));
                    occlusion     = (half)saturate((float)occlusion * (1.0 - crackCavity * 0.88));

                    crackRelief = -crackCavity * 1.30 + chipEdge * 0.42 - scorch * 0.10;
                    crackBumpMask = 0.62 * saturate(armorCrackMask + sootZone * 0.25);

                    // Layer D: 黑神话式极克制深嵌裂底暗红余烬：
                    // 严格收束在胸甲与兽首肩甲主创震心（p3.y > 0.45 且接近主震心），裙甲/腿甲/腕部保持纯物理焦黑崩裂、绝不全身发光成熔岩怪！
                    float torsoEmberZone = smoothstep(0.44, 0.54, p3.y) * smoothstep(0.24, 0.72, torsoHotCore + fbmMacro * 0.28) * smoothstep(0.80, 0.98, boneArmorZone);
                    float emberGate = smoothstep(0.56, 0.92, dmg) * torsoEmberZone * armorCrackMask;
                    float coreA = (1.0 - smoothstep(widthA * 0.03, widthA * 0.34, dEdgeA)) * crackGateA;
                    float coreB = (1.0 - smoothstep(widthB * 0.03, widthB * 0.30, dEdgeB)) * crackGateB * 0.55;
                    float emberCore = saturate(max(coreA, coreB)) * emberGate;

                    float tPulse = (_WindTimeOverride > 0.0001) ? _WindTimeOverride : _Time.y;
                    float coalBreath = 0.68 + 0.32 * sin(tPulse * 2.4 + cellSeedA * 6.2831 + fbmMacro * 4.5);
                    float hotPocket = smoothstep(0.32, 0.84, fbmDetail * 0.52 + torsoHotCore * 0.68) * coalBreath;

                    // 克制暗锻炉色温：深暗绛红炭壁 -> 沉郁熔铜橙芯 -> 极稀疏金红裂核（整体亮度减半，高级克制！）
                    half3 deepCrimson = half3(0.44h, 0.040h, 0.006h);
                    half3 moltenAmber = (half3)_BattleDamageGlow.rgb * half3(0.68h, 0.46h, 0.28h);
                    half3 hotNode     = half3(1.85h, 0.62h, 0.12h);
                    half3 emberRamp   = lerp(deepCrimson, moltenAmber, (half)saturate(emberCore * 1.40 * hotPocket));
                    emberRamp         = lerp(emberRamp, hotNode, (half)(pow(max(emberCore, 0.0), 2.6) * pow(max(hotPocket, 0.0), 1.8) * 0.55));

                    float innerGlow = crackCavity * emberGate * 0.18 * coalBreath;
                    battleCrackEmissive = deepCrimson * (half)innerGlow + emberRamp * (half)(emberCore * (0.48 + 0.58 * hotPocket));
                }

                // 真实 3D 表面梯度凹裂法线微扰（严格位于分支外，100% 符合 DX11/SPIR-V 梯度规范，零 X4014 报错！）
                float dHdx = ddx(crackRelief);
                float dHdy = ddy(crackRelief);
                float3 dPdx = ddx(IN.positionWS);
                float3 dPdy = ddy(IN.positionWS);
                if (crackBumpMask > 0.001)
                {
                    float3 r1 = cross(dPdy, nWS);
                    float3 r2 = cross(nWS, dPdx);
                    float det = dot(dPdx, r1);
                    if (abs(det) > 1e-8)
                    {
                        float3 surfGrad = sign(det) * (dHdx * r1 + dHdy * r2);
                        nWS = normalize(abs(det) * nWS - surfGrad * crackBumpMask);
                    }
                }

                float3 viewWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                float4 shadowCoord = float4(0, 0, 0, 0);
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    shadowCoord = IN.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                #endif

                // 第 3 项 · 死亡烧蚀双层焦炭灰化边缘 + 炽烈化灵焰线（紧贴裁切边缘，告别硬下沉与塑料感！）
                half3 deathDissolveEmissive = half3(0, 0, 0);
                if (_DeathDissolve > 0.001)
                {
                    float ashFade = smoothstep(0.0, 0.12, _DeathDissolve);
                    float ashNoise = Noise3D(IN.restPos * 38.0 + float3(0.0, _DeathDissolve * 5.0, 0.0));
                    float charBand = (1.0 - smoothstep(0.015, 0.22, deathRemain)) * ashFade;
                    float ashFlake = saturate(charBand * (0.72 + 0.42 * ashNoise));

                    albedo = lerp(albedo, half3(0.022h, 0.019h, 0.017h), (half)(ashFlake * 0.94));
                    dynMetallic   = (half)saturate((float)dynMetallic * (1.0 - ashFlake * 0.95));
                    dynSmoothness = (half)saturate((float)dynSmoothness * (1.0 - ashFlake * 0.88));
                    occlusion     = (half)saturate((float)occlusion * (1.0 - ashFlake * 0.65));

                    float edgeWarm = (1.0 - smoothstep(0.010, 0.095, deathRemain)) * (0.62 + 0.56 * ashNoise) * ashFade;
                    float edgeHot  = (1.0 - smoothstep(0.002, 0.028, deathRemain)) * (0.76 + 0.48 * ashNoise) * ashFade;
                    half3 burnCol  = (half3)_DeathDissolveColor.rgb;
                    half3 whiteHot = lerp(burnCol, half3(3.2h, 2.75h, 2.15h), 0.50h);
                    deathDissolveEmissive = burnCol * (half)(edgeWarm * 0.90) + whiteHot * (half)(edgeHot * 1.55);
                }

                // ====== 对标悟空 V4 电影级多材质自定义 BRDF（彻底终结 UniversalFragmentPBR 塑料陶瓷釉光！） ======
                float clothFactor = saturate(1.0 - (float)dynMetallic * 1.4 - skinMask * 1.2) * (1.0 - headMode);
                float rawRough = saturate(1.0 - (float)dynSmoothness);
                // 分材质物理粗糙度下限：活肤保哑光丝绒底(>=0.52)、布衣粗革严防塑料反光(>=0.68)、发丝严防陶土高光(>=0.72)、眼角膜保持水润(0.04)
                float matRoughFloor = lerp(0.20, 0.66, clothFactor);
                matRoughFloor = lerp(matRoughFloor, 0.52, skinMask);
                matRoughFloor = lerp(matRoughFloor, 0.72, hairMask);
                matRoughFloor = lerp(matRoughFloor, 0.04, eyeMask);
                float rough = (eyeMask > 0.45) ? lerp(rawRough, 0.04, eyeMask) : max(rawRough, matRoughFloor);

                float ndotv = saturate(dot(nWS, viewWS));
                float lumaAlb = dot(albedo, half3(0.299h, 0.587h, 0.114h));
                float antiBlowout = saturate(1.15 - lumaAlb * 0.85);
                half3 F0 = lerp(half3(0.028h, 0.028h, 0.028h), albedo, dynMetallic);
                F0 = lerp(F0, half3(0.036h, 0.036h, 0.036h), (half)eyeMask);

                // 发丝各向异性切线（沿垂直/发流偏移，模拟真实 Kajiya-Kay 丝质发带光泽，彻底取代陶土圆斑！）
                float3 hairFlowT = normalize(lerp(bWS_out, float3(0, 1, 0), 0.55) - nWS * dot(lerp(bWS_out, float3(0, 1, 0), 0.55), nWS) + 1e-4);
                float3 hairT1 = normalize(hairFlowT + nWS * (0.14 + hairJitter));
                float3 hairT2 = normalize(hairFlowT + nWS * (-0.22 + hairJitter * 1.3));
                half3 warmSssTint = lerp(_SkinSSSColor.rgb, half3(0.90h, 0.32h, 0.18h), 0.55h);
                float sssActive = saturate(skinMask * _SkinSSSStrength);

                Light mainLight = GetMainLight(shadowCoord);
                half3 directSum = half3(0, 0, 0);

                // 通用电影级单灯求值宏（兼容主光与多点光源，零额外纹理采样，100% 物理能量守恒）
                #define EVAL_CHAR_FILM_LIGHT(LT, IS_MAIN) \
                { \
                    float3 L = normalize(LT.direction); \
                    float3 H = normalize(L + viewWS); \
                    float softSh = lerp(LT.shadowAttenuation, lerp(0.10, 1.0, LT.shadowAttenuation), sssActive * 0.48); \
                    float atten = LT.distanceAttenuation * softSh; \
                    float ndl = dot(nWS, L); \
                    float gndl = dot(geomN, L); \
                    float ndh = saturate(dot(nWS, H)); \
                    float vdh = saturate(dot(viewWS, H)); \
                    float wrap = sssActive * 0.34 + clothFactor * 0.08; \
                    float diffNdl = saturate((lerp(ndl, gndl, sssActive * 0.25) + wrap) / (1.0 + wrap)); \
                    float termBand = smoothstep(-0.26, 0.12, gndl) * (1.0 - smoothstep(0.06, 0.48, saturate(gndl) * LT.shadowAttenuation)); \
                    half3 sssTerm = warmSssTint * (half)(termBand * sssActive * 0.26 * LT.distanceAttenuation * (float)occlusion); \
                    float backWrap = pow(saturate(dot(viewWS, -L)), 2.4) * 0.76 + saturate(dot(-geomN, L)) * 0.24; \
                    float backlit = backWrap * _BacklitSSS * sssActive * (0.28 + 0.72 * pow(1.0 - ndotv, 1.5)); \
                    sssTerm += warmSssTint * (half)(backlit * 0.56 * LT.distanceAttenuation * (float)occlusion); \
                    half3 F = F0 + (1.0h - F0) * (half)pow(1.0 - vdh, 5.0); \
                    float aGGX = max(0.045, rough * rough); \
                    float a2 = aGGX * aGGX; \
                    float dDen = (ndh * a2 - ndh) * ndh + 1.0; \
                    float D_ggx = a2 / max(3.14159 * dDen * dDen, 1e-4); \
                    float specVis = 0.25 / max(ndotv * saturate(ndl) + 0.24, 0.06); \
                    float specAO = lerp(0.36, 1.0, (float)occlusion); \
                    float broadScale = lerp(1.0, 0.46, skinMask) * lerp(1.0, 0.30, clothFactor) * (1.0 - hairMask * 0.85); \
                    half3 spec = F * (half)(D_ggx * specVis * saturate(ndl) * specAO * broadScale); \
                    if (skinMask > 0.05) \
                    { \
                        float tightR = max(0.22, rough * 0.52); \
                        float aT = tightR * tightR; float aT2 = aT * aT; \
                        float dT = (ndh * aT2 - ndh) * ndh + 1.0; \
                        float D_t = aT2 / max(3.14159 * dT * dT, 1e-4); \
                        float oilMod = saturate(((float)dynSmoothness - 0.18) * 2.6) * (0.55 + 0.90 * poreMod); \
                        spec += F * (half)(D_t * specVis * saturate(ndl) * specAO * oilMod * 0.16 * skinMask); \
                    } \
                    if (hairMask > 0.05 && _HairAnisoStrength > 0.01) \
                    { \
                        float t1H = dot(hairT1, H); float sin1 = sqrt(max(1e-4, 1.0 - t1H * t1H)); \
                        float t2H = dot(hairT2, H); float sin2 = sqrt(max(1e-4, 1.0 - t2H * t2H)); \
                        float kk1 = smoothstep(-0.6, 0.1, t1H) * pow(sin1, 46.0) * 0.075; \
                        float kk2 = smoothstep(-0.6, 0.1, t2H) * pow(sin2, 18.0) * 0.085; \
                        half3 hairSpecCol = (half3(0.84h, 0.80h, 0.76h) * (half)kk1 + (albedo * 1.30h + half3(0.10h, 0.07h, 0.05h)) * (half)kk2); \
                        spec += hairSpecCol * (half)(saturate(ndl + 0.22) * specAO * hairMask * _HairAnisoStrength); \
                    } \
                    if (eyeMask > 0.05) \
                    { \
                        float eyeCatch1 = pow(ndh, 440.0) * 1.85 * _EyeCatchlightBoost * eyeMask; \
                        float3 skyFillD = normalize(float3(-L.x * 0.55, 0.68, -L.z * 0.55)); \
                        float eyeCatch2 = pow(saturate(dot(nWS, normalize(skyFillD + viewWS))), 150.0) * 0.42 * _EyeCatchlightBoost * eyeMask; \
                        float tearGlint = smoothstep(-0.18, -0.45, nWS.y) * pow(1.0 - ndotv, 2.2) * 0.36 * eyeMask; \
                        spec += half3(1.0h, 0.98h, 0.95h) * (half)(eyeCatch1 + tearGlint) + half3(0.82h, 0.90h, 1.0h) * (half)(eyeCatch2 * (IS_MAIN ? 1.0 : 0.0)); \
                    } \
                    half3 peachFuzz = half3(0, 0, 0); \
                    if (skinMask > 0.05 && _SkinPeachFuzz > 0.01) \
                    { \
                        float fuzz = pow(1.0 - ndotv, 3.0) * saturate(ndl * 0.45 + 0.55) * skinMask * _SkinPeachFuzz; \
                        peachFuzz = lerp(albedo, half3(0.98h, 0.84h, 0.72h), 0.45h) * (half)(fuzz * 0.13 * (float)occlusion * atten); \
                    } \
                    half3 sheen = half3(0, 0, 0); \
                    if (_ClothSheen > 0.01 && clothFactor > 0.05) \
                    { \
                        float sin2h = max(0.001, 1.0 - ndh * ndh); \
                        float charlie = pow(sin2h, 0.55) * pow(1.0 - ndotv, 1.75) * saturate(ndl + 0.22); \
                        sheen = albedo * (half)(charlie * _ClothSheen * 0.24 * clothFactor * antiBlowout * (float)occlusion * atten); \
                    } \
                    half3 kd = (1.0h - F) * (1.0h - dynMetallic); \
                    float directAO = lerp(0.58, 1.0, (float)occlusion); \
                    half3 diff = kd * albedo * ((half)(diffNdl * atten * 0.74) + sssTerm) * (half)directAO; \
                    directSum += (diff + spec * (half)(LT.distanceAttenuation * LT.shadowAttenuation) + peachFuzz + sheen) * (half3)LT.color; \
                }

                EVAL_CHAR_FILM_LIGHT(mainLight, true)

                #ifdef _ADDITIONAL_LIGHTS
                uint addCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < addCount; ++li)
                {
                    Light addL = GetAdditionalLight(li, IN.positionWS);
                    EVAL_CHAR_FILM_LIGHT(addL, false)
                }
                #endif
                #undef EVAL_CHAR_FILM_LIGHT

                // 沉稳黑神话暗奇幻天光 SH + 强阻尼哑光皮肤/布料/发丝 IBL（彻底根除天空盒白雾陶瓷釉面！）
                half3 shGI = max(SAMPLE_GI(IN.staticLightmapUV, IN.vertexSH, nWS) * 0.76h, half3(0.068h, 0.064h, 0.062h));
                half3 envRefl = GlossyEnvironmentReflection(reflect(-viewWS, nWS), (half)rough, 1.0h);
                half3 fresEnv = F0 + (max(half3(1.0h - (half)rough, 1.0h - (half)rough, 1.0h - (half)rough), F0) - F0) * (half)pow(1.0 - ndotv, 4.8);
                float matteDamp = saturate(1.0 - rough * 0.85);
                float iblWeight = (0.09 * matteDamp * (1.0 - eyeMask) * (1.0 - hairMask * 0.65) + 0.34 * eyeMask + 1.05 * (float)dynMetallic) * ((float)occlusion * (float)occlusion);
                half3 indirectCol = albedo * (1.0h - dynMetallic) * shGI * occlusion + envRefl * fresEnv * (half)iblWeight;

                // 极克制暖金轮廓分离（仅在受光面微弱显形，绝不洗白暗部皮肤！）
                float lightVis = mainLight.shadowAttenuation * mainLight.distanceAttenuation;
                float skyMask = saturate(nWS.y * 0.5 + 0.5);
                float tightRim = pow(1.0 - ndotv, 4.6);
                half3 rimTint = lerp(albedo, half3(0.92h, 0.86h, 0.74h), 0.30h);
                half3 figureRim = rimTint * (half)(tightRim * _RimStrength * 0.24 * (float)occlusion * skyMask * antiBlowout * (0.25 + 0.75 * lightVis) * (1.0 - _Cutoff));

                // 薄丝/盔缨双面背光透射
                half3 silkBounce = half3(0, 0, 0);
                if (_Cutoff > 0.05)
                {
                    float backLit = saturate(dot(-nWS, mainLight.direction)) * 0.65 + 0.35;
                    silkBounce = albedo * (half3)(mainLight.color * (0.24 + 0.28 * backLit * lightVis) + 0.14);
                }

                half3 emMap = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, IN.uv).rgb * (half3)_EmissionMapColor.rgb;
                half3 finalRGB = directSum + indirectCol + _EmissionColor.rgb + emMap + figureRim + silkBounce + battleCrackEmissive + deathDissolveEmissive;
                float fogFactor = InitializeInputDataFog(float4(IN.positionWS, 1.0), IN.fogCoord);
                finalRGB = MixFog(finalRGB, fogFactor);
                return half4(finalRGB, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 restPos : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 restPos : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Varyings ShadowVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyCharClothWindWS(posWS, IN.color);
                float3 normalWS = TransformObjectToWorldNormal(IN.normalOS);
                float4 posCS = TransformWorldToHClip(ApplyShadowBias(posWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    posCS.z = min(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    posCS.z = max(posCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                OUT.positionCS = posCS;
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.restPos = ResolveRestPos3D(IN.restPos, IN.positionOS.xyz);
                return OUT;
            }
            half4 ShadowFrag(Varyings IN) : SV_TARGET
            {
                if (_Cutoff > 0.001)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);
                if (_DeathDissolve > 0.001)
                    clip(EvalDeathDissolveField(IN.restPos) - (_DeathDissolve * 1.08 - 0.04));
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 restPos : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 restPos : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Varyings DepthVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyCharClothWindWS(posWS, IN.color);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.restPos = ResolveRestPos3D(IN.restPos, IN.positionOS.xyz);
                return OUT;
            }
            half4 DepthFrag(Varyings IN) : SV_TARGET
            {
                if (_Cutoff > 0.001)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);
                if (_DeathDissolve > 0.001)
                    clip(EvalDeathDissolveField(IN.restPos) - (_DeathDissolve * 1.08 - 0.04));
                return 0;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormVert
            #pragma fragment DepthNormFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                float3 restPos    : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float2 uv         : TEXCOORD1;
                float3 restPos    : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Varyings DepthNormVert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                posWS = ApplyCharClothWindWS(posWS, IN.color);
                OUT.positionCS = TransformWorldToHClip(posWS);
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.uv = TRANSFORM_TEX(IN.uv, _BaseMap);
                OUT.restPos = ResolveRestPos3D(IN.restPos, IN.positionOS.xyz);
                return OUT;
            }
            half4 DepthNormFrag(Varyings IN, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_TARGET
            {
                if (_Cutoff > 0.001)
                    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, IN.uv).a - _Cutoff);
                if (_DeathDissolve > 0.001)
                    clip(EvalDeathDissolveField(IN.restPos) - (_DeathDissolve * 1.08 - 0.04));
                float3 n = normalize(IN.normalWS);
                n = IS_FRONT_VFACE(facing, n, -n);
                return half4(NormalizeNormalPerPixel(n), 0.0h);
            }
            ENDHLSL
        }
    }
    FallBack "Zaomeng/NineHeaven/CharClothWind_URP"
}
