Shader "Zaomeng/NineHeaven/SlashAAA"
{
    // 九重天 V4 电影级写实武器刀风着色器（零关键字变体）：
    // 《只狼》《黑神话：悟空》真实兵器劈空美学：
    //   1) 外缘极锐利、细薄的金属切风新月弧（紧贴刀尖收尖，绝无起刀矩形硬边、绝非粗笨霓虹管）；
    //   2) 内幅高度通透轻盈（仅 15%~35% 柔和气流动态模糊 + 2~3 道修长墨/风细流线，绝不糊成厚重扫帚/水波斑马纹）；
    //   3) 沿挥击切线方向顺滑拉丝，无横向波浪抖动；尾端随年龄渐细消散为飞白气丝。
    Properties
    {
        _FlowTex ("Aero Flow RGBA (R=Mist G=SleekStreaks B=SoftCurl A=FadeNoise)", 2D) = "white" {}
        _Mode ("Mode 0=AirShearWake 1=RazorGlint 2=AirRefract", Float) = 0
        _DarkCoreColor ("Subtle Ink / Air Shadow Color", Color) = (0.06, 0.06, 0.065, 1)
        _MistColor ("Translucent Air-Motion Mist", Color) = (0.82, 0.80, 0.76, 1)
        _GlintColor ("Razor Blade-Edge Glint", Color) = (1.0, 0.84, 0.52, 1)
        _Intensity ("Intensity", Float) = 1.0
        _AlphaGain ("Alpha Gain", Float) = 0.55
        _DistortStrength ("Refract Strength", Float) = 0.014
        _WarpStrength ("Longitudinal Flow Warp", Float) = 0.06
        _ArcTile ("World Arc Tile Scale", Float) = 0.35
        _ScrollSpeed ("Scroll Speed (u, v)", Vector) = (-1.6, 0.0, 0, 0)
        _SrcBlend ("Src Blend", Float) = 5
        _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            Name "NineHeavenSlashAAA"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            TEXTURE2D(_FlowTex); SAMPLER(sampler_FlowTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _FlowTex_ST;
                float  _Mode;
                half4  _DarkCoreColor;
                half4  _MistColor;
                half4  _GlintColor;
                float  _Intensity;
                float  _AlphaGain;
                float  _DistortStrength;
                float  _WarpStrength;
                float  _ArcTile;
                float4 _ScrollSpeed;
                float  _SrcBlend;
                float  _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0; // x = 0(leading blade)..1(tail), y = 0(inner)..1(outer razor tip)
                float2 uv2        : TEXCOORD1; // x = normalized blade speed, y = cumulative arc meters
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float2 uv2        : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float3 posWS      : TEXCOORD3;
                float4 screenPos  : TEXCOORD4;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                float3 ws = TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionCS = TransformWorldToHClip(ws);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                OUT.uv2 = IN.uv2;
                OUT.normalWS = TransformObjectToWorldNormal(IN.normalOS);
                OUT.posWS = ws;
                OUT.screenPos = ComputeScreenPos(OUT.positionCS);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float u = saturate(IN.uv.x);
                float v = saturate(IN.uv.y);
                float speed01 = saturate(IN.uv2.x);
                float arcU = IN.uv2.y * _ArcTile;

                // 掠射角柔化
                float3 nWS = normalize(IN.normalWS + float3(0, 1e-4, 0));
                float3 viewDir = normalize(_WorldSpaceCameraPos - IN.posWS);
                float grazingFade = lerp(0.38, 1.0, pow(saturate(abs(dot(nWS, viewDir))), 0.42));

                // 仅沿运动方向 U 顺滑拉伸（严格禁止 V 向波浪扭曲，彻底告别水波斑马纹！）
                float tAnim = _Time.y * 0.35;
                float flowU = arcU * 0.85 + u * 0.90 + _ScrollSpeed.x * tAnim * 0.25;
                half4 fA = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, float2(flowU, v));
                float uWarp = (fA.b - 0.5) * _WarpStrength * (0.3 + 0.9 * u);
                half4 fB = SAMPLE_TEXTURE2D(_FlowTex, sampler_FlowTex, float2(flowU * 1.65 + uWarp, v));

                float softMist = saturate(fA.r * 0.65 + fB.r * 0.35);
                float sleekLine = saturate(fA.g * 0.62 + fB.g * 0.38);
                float tailNoise = saturate(fA.a * 0.60 + fB.a * 0.40);

                // 新月形贴刃轮廓：
                // - 起刀前沿(u->0)内缘自然收束贴近刃尖，彻底杜绝「平头方框起刀边」！
                // - 尾端(u->1)内缘同样向刃尖收尖，形成修长锋利的新月刀风。
                float headPinch = 1.0 - smoothstep(0.0, 0.14, u);
                float tailPinch = smoothstep(0.28, 1.0, u);
                float innerStart = saturate(0.18 + headPinch * 0.52 + tailPinch * 0.58);
                float innerFade = smoothstep(innerStart, min(innerStart + 0.36, 0.93), v);
                float outerFade = 1.0 - smoothstep(0.945, 0.996, v);
                float crescentMask = innerFade * outerFade;

                float leadAttach = smoothstep(0.0, 0.032 + (1.0 - v) * 0.08, u);
                float tailFade = pow(saturate(1.0 - u), 1.35);
                float masterFade = IN.color.a * grazingFade * (0.40 + 0.60 * speed01);

                if (_Mode < 0.5)
                {
                    // ============================================================
                    // LAYER 0: 通透空气动势虚影 + 极细腻水墨切风丝（Alpha Blend）
                    // ============================================================
                    // 内幅保持通透（不遮死背景和人物），仅靠几道极顺滑的速度流线与微弱暗墨边体现重量感
                    float dissolveCut = smoothstep(0.18, 0.96, u) * 0.68;
                    float wispMask = smoothstep(dissolveCut - 0.25, dissolveCut + 0.28, softMist * 0.55 + sleekLine * 0.45);

                    // 外 35% 稍实、内 65% 极轻薄透明
                    float radialWeight = lerp(0.22, 1.0, pow(saturate((v - innerStart) / max(1.0 - innerStart, 0.15)), 1.65));
                    float alpha = crescentMask * wispMask * leadAttach * tailFade * radialWeight * _AlphaGain * masterFade;

                    Light mainLight = GetMainLight();
                    float ndl = abs(dot(nWS, mainLight.direction)) * 0.5 + 0.5;
                    half3 sceneLight = mainLight.color * ndl * 0.72 + SampleSH(half3(0, 1, 0)) * 0.85;

                    // 极清透的暗墨中衬 + 受光柔白气丝
                    float lightFilament = smoothstep(0.45, 0.88, sleekLine) * smoothstep(0.50, 0.92, v);
                    half3 darkAir = _DarkCoreColor.rgb;
                    half3 litAir = _MistColor.rgb * sceneLight;
                    half3 col = lerp(darkAir, litAir, saturate(0.28 + lightFilament * 0.62 + softMist * 0.15));
                    return half4(col * _Intensity, saturate(alpha));
                }
                else if (_Mode < 1.5)
                {
                    // ============================================================
                    // LAYER 1: 纸薄锐利钢锋切风刃芒（Additive, 极窄收尖新月高光）
                    // ============================================================
                    // 紧贴外锋(v=0.90..0.96)的纸薄金属闪锋，随弧尾干净衰减收尖（绝非粗白霓虹管，也非糊雾扫帚！）
                    float razorCore = exp(-pow((v - 0.925) * 26.0, 2.0));
                    float razorSoft = exp(-pow((v - 0.88) * 9.5, 2.0)) * 0.28;

                    // 前 45% 锐利明亮，后段被长丝柔顺打断并自然收细
                    float frontArc = pow(saturate(1.0 - u * 1.45), 1.65);
                    float fineBreak = lerp(1.0, smoothstep(0.20, 0.82, sleekLine * 0.75 + tailNoise * 0.25), smoothstep(0.08, 0.65, u));

                    // 2~3 条极细的高速空气折射银丝
                    float innerFilaments = smoothstep(0.55, 0.90, v) * (1.0 - smoothstep(0.92, 0.98, v))
                                         * pow(smoothstep(0.58, 0.95, sleekLine), 2.2) * pow(saturate(1.0 - u * 1.25), 1.8) * 0.42;

                    float energy = ((razorCore + razorSoft) * frontArc * fineBreak + innerFilaments) * leadAttach * outerFade * masterFade * _AlphaGain;
                    half3 glintCol = lerp(_GlintColor.rgb * IN.color.rgb, half3(1.0, 0.985, 0.95), saturate(razorCore * 0.78 * frontArc));
                    return half4(glintCol * (energy * _Intensity), 0);
                }
                else
                {
                    // ============================================================
                    // LAYER 2: 轻度气压折射
                    // ============================================================
                    float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-4);
                    float mask = crescentMask * leadAttach * tailFade * (0.4 + 0.6 * softMist) * masterFade;
                    float2 offset = float2(fA.b - 0.5, fB.r - 0.5) * _DistortStrength * mask;
                    half3 scene = SampleSceneColor(clamp(screenUV + offset, 0.002, 0.998));
                    return half4(scene, saturate(mask * 0.75));
                }
            }
            ENDHLSL
        }
    }
    FallBack Off
}
