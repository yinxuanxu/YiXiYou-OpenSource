Shader "Zaomeng/NineHeaven/GroundCrackAAA"
{
    // 九重天 V4 写实玄武岩碎裂地缝 + 焦炭坑贴花着色器（零关键字变体）：
    // 复用高精 VFX3A_BasaltCracks + VFX3A_BasaltNormals 真实法线凹凸受光，
    // 告别旧版「256x256 橙色九臂蜘蛛网画线」，呈现《黑神话》《法环》重砸碎石坑质感！
    Properties
    {
        _CrackTex ("Basalt Cracks (Grayscale)", 2D) = "white" {}
        _NormalTex ("Basalt Normals", 2D) = "bump" {}
        _ScorchColor ("Charred Crater Albedo", Color) = (0.05, 0.045, 0.04, 1)
        _StoneColor ("Fractured Rim Stone", Color) = (0.24, 0.22, 0.20, 1)
        _EmberColor ("Deep Fissure Ember Tint", Color) = (1.0, 0.65, 0.22, 1)
        _EmberStrength ("Ember Glow Strength", Float) = 0.55
        _Alpha ("Master Alpha", Float) = 1.0
        _Tile ("Basalt Tile", Float) = 2.4
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Offset -2, -2

        Pass
        {
            Name "GroundCrackAAA"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_CrackTex);  SAMPLER(sampler_CrackTex);
            TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _CrackTex_ST;
                half4  _ScorchColor;
                half4  _StoneColor;
                half4  _EmberColor;
                float  _EmberStrength;
                float  _Alpha;
                float  _Tile;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float r = length(p);
                float ang = atan2(p.y, p.x);

                // 双尺玄武岩碎裂贴图（避免平铺重复，并按极角微微径向牵拉出撞击放射裂纹）
                float2 radialWarp = p * (0.14 * saturate(1.0 - r));
                float2 uvA = IN.uv * _Tile + radialWarp;
                float2 uvB = float2(IN.uv.y, 1.0 - IN.uv.x) * (_Tile * 1.65) - radialWarp * 0.6;

                half cA = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, uvA).r;
                half cB = SAMPLE_TEXTURE2D(_CrackTex, sampler_CrackTex, uvB).r;
                // VFX3A_BasaltCracks 为黑缝白岩（细缝 < 0.25，岩面 0.35..0.95），只提取最锐利的窄岩缝！
                float creviceA = saturate(1.0 - cA);
                float creviceB = saturate(1.0 - cB);
                float thinCrackA = smoothstep(0.70, 0.94, creviceA);
                float thinCrackB = smoothstep(0.74, 0.95, creviceB);
                float deepCrack = max(thinCrackA, thinCrackB * 0.75);

                // 叠加 7 条极细不规则主放射折裂（由玄武岩岩脉牵引出真实石板崩裂感，极细不泛滥！）
                float radialWave = sin(ang * 7.0 + creviceA * 2.8) * 0.5 + 0.5;
                float radialHairline = smoothstep(0.92, 0.992, radialWave) * smoothstep(0.06, 0.22, r) * (1.0 - smoothstep(0.50, 0.88, r));
                float fissure = saturate(max(deepCrack, radialHairline * 0.90));

                // 法线凹凸受光（VFX3A_BasaltNormals 为 sRGB 导入，先 LinearToSRGB 还原再解码）
                half3 nA = LinearToSRGB(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uvA).rgb) * 2.0 - 1.0;
                half3 nB = LinearToSRGB(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uvB).rgb) * 2.0 - 1.0;
                half3 nTS = normalize(half3(nA.xy * 0.85 + nB.xy * 0.35, 1.0));
                half3 nWS = normalize(half3(nTS.x, nTS.z, nTS.y));

                Light mainLight = GetMainLight();
                float ndl = saturate(dot(nWS, mainLight.direction) * 0.65 + 0.35);
                half3 ambient = SampleSH(half3(0, 1, 0));
                half3 litFactor = mainLight.color * ndl * 0.80 + ambient * 0.65;

                // 非圆形噪声侵蚀外边界（彻底杜绝贴花圆盘感或方框感！）
                float edgeNoise = (creviceA * 0.55 + creviceB * 0.45) * 0.32;
                float radialMask = 1.0 - smoothstep(0.38 - edgeNoise * 0.25, 0.92 - edgeNoise, r);
                float centerChar = exp(-r * r * 5.2);

                // 焦炭暗坑 + 受光碎岩断缘 + 深黑色锐利岩缝（绝不泛成一片橙/青水洼！）
                half3 rockCol = lerp(_StoneColor.rgb, _ScorchColor.rgb, saturate(centerChar * 0.72 + fissure * 0.95)) * litFactor;
                // 裂纹两侧翻起碎岩受光微高光
                float lipHighlight = smoothstep(0.42, 0.68, creviceA) * (1.0 - fissure) * ndl;
                rockCol += _StoneColor.rgb * (lipHighlight * 0.55);

                // 仅在坑心最细深缝底透出一丝克制余烬红/青微光（集中坑心，外围保持写实炭黑崩裂岩缝！）
                float emberMask = pow(fissure, 3.6) * exp(-r * r * 10.0);
                rockCol += _EmberColor.rgb * (emberMask * _EmberStrength * 0.48);

                float alpha = saturate((fissure * 0.94 + centerChar * 0.56 + lipHighlight * 0.35) * radialMask) * _Alpha * IN.color.a;
                return half4(rockCol, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
