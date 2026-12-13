Shader "Zaomeng/NineHeaven/VfxParticleAAA"
{
    // 九重天 V4 3A 战斗特效统一着色器（零关键字变体，运行时创建材质也不会被构建裁剪）：
    // _Mode 0 = 受光体积烟尘（Houdini 序列帧 + 序列帧法线 + 主光/环境光自阴影 + 底部暖色反弹光）
    // _Mode 1 = HDR 叠加辉光（刀光/火星/闪光/冲击环，配合 Bloom）
    // _Mode 2 = 屏幕空间热浪扭曲（_CameraOpaqueTexture 折射，冲击波/刀风残影）
    // 粒子请启用 Custom Vertex Streams: Position, Color, UV(xy), UV2(zw), AnimBlend → 序列帧逐粒子平滑插帧。
    Properties
    {
        _MainTex ("Main / Flipbook (RGBA)", 2D) = "white" {}
        _NormalTex ("Flipbook Normal", 2D) = "bump" {}
        _NoiseTex ("Distortion Noise", 2D) = "gray" {}
        _Mode ("Mode 0=LitSmoke 1=Additive 2=Distort 3=SixWayLightmap 4=BlackbodyFlame 5=PlasmaLightning", Float) = 0
        _UseNormal ("Use Normal (0/1)", Float) = 0
        _Intensity ("HDR Intensity", Float) = 1
        _TintColor ("Smoke Albedo Tint", Color) = (0.5, 0.47, 0.43, 1)
        _BounceColor ("Warm Underside Bounce (A=strength)", Color) = (1.0, 0.55, 0.22, 0.0)
        _AlphaGain ("Alpha Gain", Float) = 1
        _AlphaPower ("Alpha Contrast Power", Float) = 1
        _SoftFade ("Soft Particle Fade (m, 0=off)", Float) = 0.4
        _DistortStrength ("Distort Strength", Float) = 0.03
        _ScrollSpeed ("Noise Scroll XY", Vector) = (0.3, -0.6, 0, 0)
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            Name "VfxParticleAAA"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_MainTex);   SAMPLER(sampler_MainTex);
            TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
            TEXTURE2D(_NoiseTex);  SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Mode;
                float _UseNormal;
                float _Intensity;
                half4 _TintColor;
                half4 _BounceColor;
                float _AlphaGain;
                float _AlphaPower;
                float _SoftFade;
                float _DistortStrength;
                float4 _ScrollSpeed;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float4 uv         : TEXCOORD0; // xy = frame A, zw = frame B (particles)
                float  animBlend  : TEXCOORD1; // particles AnimBlend stream (meshes = 0)
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float4 uv         : TEXCOORD0;
                float  animBlend  : TEXCOORD1;
                float4 screenPos  : TEXCOORD2;
                float  eyeDepth   : TEXCOORD3;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 ws = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(ws);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                OUT.animBlend = saturate(IN.animBlend);
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                OUT.eyeDepth = -TransformWorldToView(ws).z;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 uvA = IN.uv.xy;
                float2 uvB = IN.uv.zw;
                // 网格（无 UV2 流）时 zw = 0：退化为单帧采样
                bool hasB = (abs(uvB.x) + abs(uvB.y)) > 1e-5;
                float blend = hasB ? IN.animBlend : 0.0;
                if (!hasB) uvB = uvA;

                float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                float softMask = 1.0;
                if (_SoftFade > 0.001)
                {
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    softMask = saturate((sceneEye - IN.eyeDepth) / _SoftFade);
                }

                half4 tA = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvA);
                half4 tB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uvB);
                half4 tex = lerp(tA, tB, blend);

                if (_Mode < 0.5)
                {
                    // ---- 受光体积烟尘 ----
                    Light mainLight = GetMainLight();
                    half lightTerm;
                    if (_UseNormal > 0.5)
                    {
                        // VFX3A 法线/噪声贴图以 sRGB 普通纹理导入（线性色彩空间下会被线性化），先还原为原始编码值再解码
                        half3 nA = LinearToSRGB(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uvA).rgb) * 2.0 - 1.0;
                        half3 nB = LinearToSRGB(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uvB).rgb) * 2.0 - 1.0;
                        half3 nV = normalize(lerp(nA, nB, blend) + half3(0, 0, 0.35));
                        half3 lV = normalize(mul((float3x3)UNITY_MATRIX_V, mainLight.direction));
                        // 半兰伯特 + 体积透光（背光边缘透出暖亮轮廓）
                        half ndl = dot(nV, lV);
                        lightTerm = saturate(ndl * 0.5 + 0.5);
                        lightTerm = lightTerm * lightTerm * 0.85 + 0.15;
                    }
                    else
                    {
                        lightTerm = saturate(0.35 + tex.r * 0.75);
                    }
                    half3 ambient = SampleSH(half3(0, 1, 0));
                    half3 lit = _TintColor.rgb * (mainLight.color * lightTerm * 0.85 + ambient * 0.75);
                    // 冲击瞬间烟团背光面被火光/灵光照亮的暖色反弹
                    lit += _BounceColor.rgb * _BounceColor.a * (1.0 - lightTerm);
                    half a = pow(saturate(tex.a), max(_AlphaPower, 0.05)) * _AlphaGain * IN.color.a * softMask;
                    return half4(lit * IN.color.rgb, saturate(a));
                }
                else if (_Mode < 1.5)
                {
                    // ---- HDR 叠加辉光（Blend One One）----
                    half a = pow(saturate(tex.a), max(_AlphaPower, 0.05)) * _AlphaGain;
                    half3 c = tex.rgb * IN.color.rgb * (a * IN.color.a * _Intensity * softMask);
                    return half4(c, 0);
                }
                else if (_Mode < 2.5)
                {
                    // ---- 屏幕热浪扭曲 ----
                    float2 n1 = LinearToSRGB(SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv.xy * 1.7 + _ScrollSpeed.xy * _Time.y).rgb).rg - 0.5;
                    float2 n2 = LinearToSRGB(SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, IN.uv.xy * 3.1 - _ScrollSpeed.yx * _Time.y * 0.7).rgb).rg - 0.5;
                    half mask = saturate(tex.a * IN.color.a * softMask);
                    float2 off = (n1 + n2 * 0.6) * _DistortStrength * mask;
                    half3 scene = SampleSceneColor(clamp(screenUV + off, 0.002, 0.998));
                    return half4(scene, mask);
                }
                else if (_Mode < 3.5)
                {
                    // ---- Phase 3 · 真实 6-Way Lightmap 体积受光烟火/尘浪（零关键字！_MainTex=6Way_A, _NormalTex=6Way_B）----
                    half4 bA = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uvA);
                    half4 bB = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uvB);
                    half4 sixB = lerp(bA, bB, blend);
                    // VFX3A 6-Way 贴图以 sRGB 导入：还原编码通道用于精确六向光照积分
                    half3 mapPos = LinearToSRGB(tex.rgb);  // R=+Right, G=+Top, B=+BackTrans
                    half3 mapNeg = LinearToSRGB(sixB.rgb); // R=-Left,  G=-Bot, B=+Front

                    Light mainLight = GetMainLight();
                    half3 lV = normalize(mul((float3x3)UNITY_MATRIX_V, mainLight.direction));
                    half hLit = lV.x >= 0 ? mapPos.r * lV.x : mapNeg.r * (-lV.x);
                    half vLit = lV.y >= 0 ? mapPos.g * lV.y : mapNeg.g * (-lV.y);
                    half zLit = lV.z >= 0 ? mapNeg.b * lV.z : mapPos.b * (-lV.z);
                    half sixLight = saturate(hLit + vLit + zLit);
                    half rimTrans = saturate(mapPos.b * 0.45 + 0.15);

                    half3 ambient = SampleSH(half3(0, 1, 0));
                    half3 litCol = _TintColor.rgb * (mainLight.color * (sixLight * 0.92 + rimTrans * 0.22) + ambient * 0.68);
                    // 内部高温火心 / 雷心自发光通道（由 _BounceColor 与 sixB.a 驱动，绝不糊白！）
                    half heatCore = saturate(sixB.a * _BounceColor.a);
                    litCol += _BounceColor.rgb * (heatCore * _Intensity);
                    half a = pow(saturate(tex.a), max(_AlphaPower, 0.05)) * _AlphaGain * IN.color.a * softMask;
                    return half4(litCol * IN.color.rgb, saturate(a));
                }
                else if (_Mode < 4.5)
                {
                    // ---- 第四夜重铸 · 真 3D 体积黑体业火（格内严格钳位 + 局部径向软遮罩 + 耀白金核 → 炽橙翻卷火舌 → 绛红焰梢，数学零方边！）----
                    float2 cellMinA = floor(uvA * 8.0) * 0.125 + 0.002;
                    float2 cellMaxA = cellMinA + 0.121;
                    float2 cellMinB = floor(uvB * 8.0) * 0.125 + 0.002;
                    float2 cellMaxB = cellMinB + 0.121;
                    float2 localA = frac(uvA * 8.0);
                    float2 localB = frac(uvB * 8.0);
                    float2 tileRadA = (localA - 0.5) * 2.0;
                    float2 tileRadB = (localB - 0.5) * 2.0;
                    half tileMaskA = (half)(1.0 - smoothstep(0.68, 0.96, length(tileRadA)));
                    half tileMaskB = (half)(1.0 - smoothstep(0.68, 0.96, length(tileRadB)));
                    half tileMask  = lerp(tileMaskA, tileMaskB, (half)blend);

                    float2 warpN = LinearToSRGB(SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, localA * 2.4 + float2(0.0, -_Time.y * 1.45)).rgb).rg - 0.5;
                    float2 warpedA = clamp(uvA + warpN * (_DistortStrength * 0.65), cellMinA, cellMaxA);
                    float2 warpedB = clamp(uvB + warpN * (_DistortStrength * 0.65), cellMinB, cellMaxB);
                    half4 ftA = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, warpedA);
                    half4 ftB = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, warpedB);
                    half4 fTex = lerp(ftA, ftB, blend);
                    // 严格取原始与扰动 alpha 交集并乘以格内径向零边界遮罩，100% 杜绝越格与方形边缘！
                    half safeAlpha = min(tex.a, fTex.a * 1.15h) * tileMask;
                    half lum = dot(fTex.rgb, half3(0.42h, 0.46h, 0.12h));
                    half temp = saturate(pow(max(lum, 0.0001h), 0.86h) * 1.22h);
                    half3 cEdge = half3(0.78h, 0.055h, 0.006h);
                    half3 cMid  = half3(2.45h, 0.48h,  0.028h);
                    half3 cGold = half3(3.95h, 1.72h,  0.18h);
                    half3 cCore = half3(5.65h, 4.35h,  2.10h);
                    half3 fireCol = lerp(cEdge, cMid,  saturate(temp * 2.8h));
                    fireCol       = lerp(fireCol, cGold, saturate((temp - 0.32h) * 2.7h));
                    fireCol       = lerp(fireCol, cCore, saturate((temp - 0.68h) * 3.4h));

                    half a = pow(saturate(safeAlpha), max(_AlphaPower, 0.05)) * _AlphaGain * IN.color.a * softMask;
                    half3 outCol = fireCol * IN.color.rgb * (a * _Intensity);
                    return half4(outCol, 0);
                }
                else
                {
                    // ---- 第四夜重铸 · 真体积宽核 HDR 蓝白等离子天雷（柔性蓝电外晕 + 炽白针芯 + 高频电离湍流，彻底告别 1px 折线！）----
                    float u = IN.uv.x;
                    float v = IN.uv.y;
                    float t = _Time.y;
                    half3 pNoise = LinearToSRGB(SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2(u * 4.2 - t * 9.0, v * 1.8 + t * 2.4)).rgb);
                    float turb = (pNoise.r - 0.5) * 0.24 + (pNoise.g - 0.5) * 0.14;
                    float jitter = sin(u * 36.0 + t * 28.0) * 0.055 + cos(u * 78.0 - t * 44.0) * 0.028 + turb * 0.48;
                    float d = abs((v - 0.5) * 2.0 + jitter);
                    float pinch = 0.82 + 0.28 * pNoise.g + 0.15 * sin(u * 21.0 - t * 38.0);
                    float dScaled = d / max(pinch, 0.62);

                    // 宽厚柔和连续等离子高斯剖面：内白热、中电青、外冷紫辉光柔和羽化至 0，绝无硬丝带边！
                    float coreFilament = exp(-dScaled * dScaled * 6.8);
                    float midPlasma    = exp(-dScaled * dScaled * 2.3) * (0.76 + 0.38 * pNoise.g);
                    float outerCorona  = exp(-dScaled * 1.65) * (1.0 - smoothstep(0.62, 0.98, d));

                    float endTaper = smoothstep(0.0, 0.025, u) * smoothstep(1.0, 0.93, u);
                    float arcSurge = 0.82 + 0.28 * sin(u * 29.0 - t * 54.0) + 0.18 * pNoise.b;

                    half3 whiteCore   = half3(7.6h, 8.6h, 10.2h);
                    half3 cyanPlasma  = lerp(half3(0.24h, 1.58h, 5.85h), IN.color.rgb * 3.2h, 0.30h);
                    half3 violetIon   = half3(0.54h, 0.28h, 3.25h) * IN.color.rgb;

                    half3 plasmaCol = whiteCore  * (half)coreFilament
                                    + cyanPlasma * (half)(midPlasma * 1.35)
                                    + violetIon  * (half)(outerCorona * 0.88);
                    half alphaMul = (half)(IN.color.a * endTaper * arcSurge * _Intensity * _AlphaGain);
                    return half4(plasmaCol * alphaMul, 0);
                }
            }
            ENDHLSL
        }
    }
    FallBack Off
}
