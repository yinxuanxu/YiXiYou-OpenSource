Shader "Zaomeng/TitleLiveBackdrop"
{
    Properties
    {
        _MainTex ("Backdrop Texture", 2D) = "white" {}
        _UnscaledTime ("Unscaled Time", Float) = 0
        _WindBoost ("Wind Boost", Range(0.5, 4.0)) = 1.0
        _FireMode ("Fire Mode (0=Storm, 1=Fire)", Range(0, 1)) = 0.0
        _Lightning ("Lightning Flash", Range(0, 1)) = 0.0
        _Zoom ("Camera Zoom", Range(1.0, 2.0)) = 1.0
        _ZoomCenter ("Zoom Center (UV)", Vector) = (0.525, 0.835, 0, 0)
        _IsVideo ("Is Video Source (0=Art, 1=Video)", Range(0, 1)) = 0.0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Blend Off
        Cull Off
        Lighting Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _UnscaledTime;
            float _WindBoost;
            float _FireMode;
            float _Lightning;
            float _Zoom;
            float4 _ZoomCenter;
            float _IsVideo;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            float FlyingBird(float2 uv, float t, float delay, float2 origin, float size)
            {
                float flight = frac(t / 19.0 + delay);
                float2 center = origin + float2(flight * 0.23, flight * 0.05 + sin(flight * 6.28) * 0.012);
                float2 p = (uv - center) * float2(1.78, 1.0) / size;
                float wingX = abs(p.x);
                float flap = sin(t * 10.5 + delay * 24.0);
                float wingY = wingX * (0.12 + flap * 0.55) - wingX * wingX * 0.29;
                float wing = (1.0 - smoothstep(0.08, 0.21, abs(p.y - wingY)))
                           * (1.0 - smoothstep(0.62, 1.0, wingX));
                return wing * smoothstep(0.0, 0.14, flight) * (1.0 - smoothstep(0.83, 1.0, flight));
            }

            float PaintedBirdMask(float2 pixel, float2 center, float2 radius)
            {
                return 1.0 - smoothstep(0.8, 1.0, length((pixel - center) / radius));
            }

            fixed4 sampleArt(float2 p)
            {
                fixed4 c = tex2D(_MainTex, p);
                // OnGUI 下 Graphics.DrawTexture 以 sRGBWrite=false 直写屏幕：
                // 切到 Linear 色彩空间后 tex2D 会把 sRGB 原画解码成线性值（导致整张首页发黑变暗且披风/松枝阈值错乱），
                // 这里转回 sRGB 空间再做全部遮罩与调色，保证 Linear 与 Gamma 下首页观感 100% 一致。
                #ifndef UNITY_COLORSPACE_GAMMA
                    c.rgb = LinearToGammaSpace(max(c.rgb, 0.0));
                #endif
                return c;
            }

            // 平滑连续风动：不再做硬抠图+单线补底，彻底杜绝披风与尾巴后方留印/白边/缺口
            float4 frag(v2f i) : SV_Target
            {
                // 相机推近：围绕远方天宫焦点缩放
                float2 uv = (i.uv - _ZoomCenter.xy) / max(_Zoom, 1.0) + _ZoomCenter.xy;
                float t = _UnscaledTime;
                float wind = _WindBoost;
                float birds = 0.0;
                float paintedBirds = 0.0;
                float clothLight = 0.0;

                // 若底图是静图原画（非循环视频），执行实时呼吸 + 连续流场披风/尾巴风吹微动
                if (_IsVideo < 0.5)
                {
                    fixed4 probe = sampleArt(uv);
                    float2 pixel = float2(uv.x, 1.0 - uv.y) * float2(1376.0, 768.0);
                    float windMul = min(wind, 1.75);

                    // 1) 红披风：Y 向给足宽平台（杜绝上下变宽变窄），从右侧肩部锚点向左方尾梢传播行波
                    float capeRight = lerp(354.0, 342.0, smoothstep(396.0, 412.0, pixel.y));
                    float capeAnchor = 1.0 - smoothstep(235.0, capeRight, pixel.x); // 肩部=0，越往左尾梢越自由
                    float capeLeftFade = smoothstep(160.0, 200.0, pixel.x);
                    float capeYEnv = smoothstep(315.0, 355.0, pixel.y) * (1.0 - smoothstep(465.0, 505.0, pixel.y));
                    float capeEnv = capeAnchor * capeLeftFade * capeYEnv;
                    // 从肩部(+X)向尾梢(-X)传播的低频自然风浪
                    float capeWave = 4.2 * sin(t * 1.95 + pixel.x * 0.018)
                                   + 1.2 * sin(t * 3.15 + pixel.x * 0.032);
                    float dyCape = capeWave * capeEnv * windMul;
                    uv.y += dyCape / 768.0;

                    // 绸面褶皱随波浪微微明暗起伏（仅作用于红披风本身）
                    float isRedCape = smoothstep(0.05, 0.16, probe.r - max(probe.g, probe.b)) * capeEnv;
                    clothLight = cos(t * 1.95 + pixel.x * 0.018) * isRedCape * 0.04;

                    // 2) 猴尾：保宽刚性摆动——X 向在尾巴宽度内为 1.0 常数平台（∂dx/∂x = 0，彻底杜绝变粗变细），
                    //    仅沿 Y 向从尾根（锚定=0）向尾梢平滑增大摆幅，且用低频单向风摆。
                    float tailXEnv = smoothstep(262.0, 290.0, pixel.x) * (1.0 - smoothstep(358.0, 386.0, pixel.x));
                    float tailRootToTip = smoothstep(506.0, 568.0, pixel.y) * (1.0 - smoothstep(596.0, 622.0, pixel.y));
                    float tailWave = 3.2 * sin(t * 1.65 - pixel.y * 0.014);
                    float dxTail = tailWave * tailXEnv * tailRootToTip * windMul;
                    uv.x -= dxTail / 1376.0;

                    // 3) 身体自然呼吸微起伏（极轻柔整体胸肩起伏，不挤压形体）
                    float2 bodyD = (uv - float2(0.30, 0.47)) / float2(0.085, 0.18);
                    float bodyMask = saturate(1.0 - dot(bodyD, bodyD)) * smoothstep(0.26, 0.46, uv.y) * (1.0 - smoothstep(0.33, 0.37, uv.x));
                    float breath = sin(t * 0.90) * 0.0011;
                    uv.y += breath * bodyMask;

                    // 4) 左侧松枝：去掉按像素亮暗裁切的 foliage（那是导致树叶/草原地收缩膨胀的元凶！），
                    //    改用大尺度低频风拂，以左侧画外树干为固定支点，整片松枝轻柔同步起伏。
                    float branchPivot = smoothstep(0.0, 0.13, uv.x) * (1.0 - smoothstep(0.15, 0.22, uv.x));
                    float branchTop = smoothstep(0.36, 0.52, uv.y); // 仅作用于上方悬伸松枝，不动下方岩石与草地
                    float branchWave = sin(t * 1.25 + uv.y * 3.2);
                    uv.y += 0.0032 * branchWave * branchPivot * branchTop * (1.0 - capeEnv) * min(wind, 1.4);

                    // 定位原画山谷中的静止鸟，用上下相邻的山雾补齐局部。
                    float2 valley = (float2(uv.x, 1.0 - uv.y) * float2(1376, 768) - float2(640, 473)) / 1.03;
                    paintedBirds = saturate(
                        PaintedBirdMask(valley, float2(16, 59), float2(8, 4)) +
                        PaintedBirdMask(valley, float2(40, 49), float2(15, 10)) +
                        PaintedBirdMask(valley, float2(47, 74), float2(7, 4)) +
                        PaintedBirdMask(valley, float2(71, 29), float2(6, 4)) +
                        PaintedBirdMask(valley, float2(92, 36), float2(14, 8)) +
                        PaintedBirdMask(valley, float2(95, 69), float2(12, 8)) +
                        PaintedBirdMask(valley, float2(148, 71), float2(13, 7)) +
                        PaintedBirdMask(valley, float2(190, 77), float2(14, 10)) +
                        PaintedBirdMask(valley, float2(209, 47), float2(15, 11)));
                    birds = FlyingBird(uv, t, 0.03, float2(0.46, 0.29), 0.009)
                          + FlyingBird(uv, t, 0.13, float2(0.45, 0.26), 0.0065)
                          + FlyingBird(uv, t, 0.21, float2(0.44, 0.32), 0.0055)
                          + FlyingBird(uv, t, 0.27, float2(0.43, 0.25), 0.007)
                          + FlyingBird(uv, t, 0.34, float2(0.42, 0.30), 0.005);
                }

                fixed4 col = sampleArt(clamp(uv, 0.001, 0.999));
                col.rgb *= (1.0 + clothLight);
                if (_IsVideo < 0.5)
                {
                    // 移除原画自带的副标题，正式文案由首页菜单绘制。
                    float2 pixel = float2(uv.x, 1.0 - uv.y) * float2(1376.0, 768.0);
                    // 背面只留金箍横带，双卷纹区域取上方发丝补齐。
                    float crest = smoothstep(400.0, 403.0, pixel.x)
                        * (1.0 - smoothstep(417.5, 420.0, pixel.x))
                        * smoothstep(291.0, 293.0, pixel.y)
                        * (1.0 - smoothstep(300.0, 301.5, pixel.y));
                    if (crest > 0.0)
                        col.rgb = lerp(col.rgb, sampleArt(uv + float2(0, 10.0 / 768.0)).rgb, crest);
                    float subtitleMask = smoothstep(947.0, 959.0, pixel.x)
                        * (1.0 - smoothstep(1272.0, 1284.0, pixel.x))
                        * smoothstep(224.0, 234.0, pixel.y)
                        * (1.0 - smoothstep(272.0, 284.0, pixel.y));
                    if (subtitleMask > 0.0)
                    {
                        float3 above = sampleArt(float2(uv.x, 1.0 - 224.0 / 768.0)).rgb;
                        float3 below = sampleArt(float2(uv.x, 1.0 - 284.0 / 768.0)).rgb;
                        col.rgb = lerp(col.rgb, lerp(above, below, saturate((pixel.y - 224.0) / 60.0)), subtitleMask);
                    }

                    // 原画的六行菜单都落在这一列。沿同一高度取两侧雾色，保留山谷的明暗变化。
                    float menuMask = smoothstep(1028.0, 1047.0, pixel.x)
                        * (1.0 - smoothstep(1197.0, 1220.0, pixel.x))
                        * smoothstep(351.0, 367.0, pixel.y)
                        * (1.0 - smoothstep(670.0, 690.0, pixel.y));
                    if (menuMask > 0.0)
                    {
                        float3 leftMist = sampleArt(float2(1028.0 / 1376.0, uv.y)).rgb;
                        float3 rightMist = sampleArt(float2(1220.0 / 1376.0, uv.y)).rgb;
                        col.rgb = lerp(col.rgb, lerp(leftMist, rightMist, saturate((pixel.x - 1028.0) / 192.0)), menuMask);
                    }
                }
                if (paintedBirds > 0.0)
                {
                    float2 offset = float2(0.0, 0.017);
                    col.rgb = lerp(col.rgb, (sampleArt(uv - offset).rgb
                                          + sampleArt(uv + offset).rgb) * 0.5, paintedBirds);
                }
                col.rgb = lerp(col.rgb, float3(0.91, 0.93, 0.92), saturate(birds) * 0.86);

                // 大闹天庭氛围层：天宫位于 Unity UV (0.525, 0.835)
                float2 palaceUV = float2(0.525, 0.835);
                float dPalace = length((i.uv - palaceUV) * float2(1.0, 1.45));

                // C1 墨云压天：压暗天际雷云，天宫处泛冷金威光
                float skyBand = smoothstep(0.42, 0.98, i.uv.y);
                float stormDark = skyBand * 0.34 + saturate(1.0 - dPalace * 1.8) * 0.18;
                float3 stormTint = col.rgb * (1.0 - stormDark * 0.62);
                float palaceHalo = saturate(1.0 - dPalace * 3.1);
                stormTint += float3(0.95, 0.78, 0.44) * palaceHalo * (0.14 + 0.04 * sin(t * 1.8));

                // C2 墨与火：远方天宫燃起金红焰光
                float firePulse = 0.86 + 0.14 * sin(t * 3.2) + 0.08 * sin(t * 7.5);
                float3 fireTint = col.rgb * (1.0 - skyBand * 0.24);
                float fireGlow = saturate(1.0 - dPalace * 2.2) * firePulse;
                fireTint = lerp(fireTint, fireTint * float3(1.15, 0.82, 0.65) + float3(0.58, 0.18, 0.04), fireGlow * 0.52);

                col.rgb = lerp(stormTint, fireTint, _FireMode);

                // 惊雷瞬时泛光
                if (_Lightning > 0.001)
                {
                    float boltGlow = saturate(1.0 - dPalace * 1.35) * _Lightning;
                    col.rgb += float3(1.0, 0.92, 0.72) * boltGlow * 0.55;
                    float drop = saturate((0.969 - i.uv.y) / 0.132);
                    float zigzag = abs(frac(drop * 3.5) - 0.5);
                    float boltX = 0.587 - 0.031 * drop + 0.019 * zigzag;
                    float core = 1.0 - smoothstep(0.00045, 0.00165, abs(i.uv.x - boltX));
                    float reach = smoothstep(0.0, 0.10, drop) * (1.0 - smoothstep(0.68, 1.0, drop));
                    col.rgb += float3(0.85, 0.90, 1.0) * core * reach * smoothstep(0.50, 0.88, _Lightning);
                }

                // 边缘轻微暗角聚焦
                float2 vig = i.uv - 0.5;
                col.rgb *= 1.0 - dot(vig, vig) * 0.22;

                return fixed4(col.rgb, 1.0);
            }
            ENDCG
        }
    }
}
