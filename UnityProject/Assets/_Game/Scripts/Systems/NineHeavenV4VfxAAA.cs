using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 九重天 V4 3A 级分层战斗特效库（NineHeavenV4VfxAAA）。
    /// 旧版重砸 = 1 张裂纹贴花 + 十几个纯色八面体 + 几张朝向固定的烟片；本库改为 3A 常规的「多层合成」：
    ///   ① 瞬间白热闪光 + 动态点光源（照亮角色与地面）
    ///   ② 贴地冲击环 + 屏幕热浪扭曲环（_CameraOpaqueTexture 折射）
    ///   ③ 贴地径向翻涌尘浪（Houdini 8x8 体积烟序列帧 + 序列帧法线受光 + 阻尼 + 湍流噪声）
    ///   ④ 竖直升腾尘柱（Houdini 16x4 尘爆序列帧，竖直公告板）
    ///   ⑤ 不规则多面体碎岩（4 种程序化岩块随机，重力 + 地面碰撞弹跳 + 3D 翻滚 + 尘尾拖迹）
    ///   ⑥ 细碎砂砾（大量小碎石，速度分布更散）
    ///   ⑦ 高温火星（速度拉伸公告板，HDR 叠加，落地反弹）
    ///   ⑧ 坑心灼光 + 滞留尘霾
    /// 所有材质均基于零关键字自定义着色器 Zaomeng/NineHeaven/VfxParticleAAA（放在 Resources 中，构建时必定包含）。
    /// </summary>
    public static class NineHeavenV4VfxAAA
    {
        const string ShaderName = "Zaomeng/NineHeaven/VfxParticleAAA";
        const string SlashShaderName = "Zaomeng/NineHeaven/SlashAAA";
        const string GroundCrackShaderName = "Zaomeng/NineHeaven/GroundCrackAAA";
        const string TexRoot = "VFX3A/Textures/";
        const string Night4VfxRoot = "NineHeavenV4/VFX3A/";

        static Shader vfxShader, slashShader, groundCrackShader;
        static Material smokeMat, dustColumnMat, hazeMat, glowMat, sparkMat, ringMat, distortMat, craterGlowMat, dustTrailMat, bladeMistMat;
        static Material sixWayFireMat, sixWayCloudMat, lightningMat;
        static Material groundFlameMat, fluidFlameMat, pyroBlackSmokeMat, stormDustMat, lightningPlasmaMat;
        static Material rockMat, rockDarkMat, bronzeMat;
        static Texture2D glowTex, sparkTex, ringTex, streakTex, edgeTex, aeroFlowTex, boltBeamTex;
        static Mesh[] rockMeshes;
        static ParticleSystem footDustPool;

        static readonly List<ParticleSystemVertexStream> FlipbookStreams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.UV2,
            ParticleSystemVertexStream.AnimBlend,
        };

        public static Shader VfxShader
        {
            get
            {
                if (vfxShader == null) vfxShader = Shader.Find(ShaderName);
                return vfxShader;
            }
        }

        public static Shader SlashShader
        {
            get
            {
                if (slashShader == null) slashShader = Shader.Find(SlashShaderName);
                return slashShader;
            }
        }

        public static Shader GroundCrackShader
        {
            get
            {
                if (groundCrackShader == null) groundCrackShader = Shader.Find(GroundCrackShaderName);
                return groundCrackShader;
            }
        }

        public static bool Available => VfxShader != null;
        public static bool SlashAvailable => SlashShader != null;
        public static bool GroundCrackAvailable => GroundCrackShader != null;

        // =====================================================================
        // 材质 / 贴图 / 网格资源
        // =====================================================================
        public static Material CreateVfxMaterial(int mode, Texture mainTex, float intensity = 1f, string name = "VfxAAA")
        {
            var m = new Material(VfxShader) { name = name };
            m.SetFloat("_Mode", mode);
            if (mainTex != null) m.SetTexture("_MainTex", mainTex);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_AlphaGain", 1f);
            m.SetFloat("_AlphaPower", 1f);
            m.SetFloat("_SoftFade", 0.35f);
            if (mode == 1 || mode == 4 || mode == 5)
            {
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.renderQueue = mode == 5 ? 3014 : 3012;
            }
            else
            {
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.renderQueue = mode == 2 ? 3020 : 3000;
            }
            return m;
        }

        public static Texture2D GlowTex { get { EnsureTextures(); return glowTex; } }
        public static Texture2D SparkTex { get { EnsureTextures(); return sparkTex; } }
        public static Texture2D StreakTex { get { EnsureTextures(); return streakTex; } }
        public static Texture2D EdgeTex { get { EnsureTextures(); return edgeTex; } }
        public static Texture2D AeroFlowTex { get { EnsureTextures(); return aeroFlowTex; } }
        public static Texture2D NoiseTex => Resources.Load<Texture2D>(TexRoot + "VFX3A_NoiseFlow_Tile");
        public static Material BladeMistMat { get { EnsureMaterials(); return bladeMistMat; } }

        /// <summary>为不同武器创建 3 层写实物理刀风材质：气切墨雾(AlphaBlend) + 克制断裂钢锋刃芒(Additive) + 气压折射。</summary>
        public static Material[] CreateSlashMaterials(string charId)
        {
            EnsureTextures();
            Shader sh = SlashShader;
            if (sh == null) return null;

            Color darkCore, mistCol, glintCol;
            float alphaGain, glintInt, arcTile;
            if (charId == "01_Julingshen")
            {
                // 巨灵神宣花重斧：清透沉稳暗墨风压 + 淡沙金气丝 + 纸薄古铜炽金锐锋（亮云海/暗殿双背景清晰锐利！）
                darkCore  = new Color(0.05f, 0.044f, 0.038f, 1f);
                mistCol   = new Color(0.86f, 0.78f, 0.64f, 1f);
                glintCol  = new Color(1.00f, 0.78f, 0.36f, 1f);
                alphaGain = 0.56f;
                glintInt  = 1.65f;
                arcTile   = 0.28f;
            }
            else if (charId == "02_StoneConstruct")
            {
                // 古道石傀青石长刀：极清透青岩气切 + 细薄冷玉刃锋
                darkCore  = new Color(0.035f, 0.062f, 0.078f, 1f);
                mistCol   = new Color(0.68f, 0.82f, 0.86f, 1f);
                glintCol  = new Color(0.56f, 0.92f, 1.00f, 1f);
                alphaGain = 0.48f;
                glintInt  = 1.56f;
                arcTile   = 0.32f;
            }
            else
            {
                // 巡阶天兵/暗铁鬼卒长戟：极利落冷银钢锋切风（暗墨底气切保证亮天空清晰可读！）
                darkCore  = new Color(0.045f, 0.052f, 0.068f, 1f);
                mistCol   = new Color(0.82f, 0.86f, 0.90f, 1f);
                glintCol  = new Color(0.95f, 0.95f, 0.90f, 1f);
                alphaGain = 0.44f;
                glintInt  = 1.64f;
                arcTile   = 0.36f;
            }

            var body = new Material(sh) { name = $"Mat_SlashAirShear_{charId}" };
            body.SetTexture("_FlowTex", aeroFlowTex);
            body.SetFloat("_Mode", 0f);
            body.SetColor("_DarkCoreColor", darkCore);
            body.SetColor("_MistColor", mistCol);
            body.SetColor("_GlintColor", glintCol);
            body.SetFloat("_Intensity", 1.0f);
            body.SetFloat("_AlphaGain", alphaGain);
            body.SetFloat("_WarpStrength", 0.05f);
            body.SetFloat("_ArcTile", arcTile);
            body.SetVector("_ScrollSpeed", new Vector4(-1.6f, 0f, 0f, 0f));
            body.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            body.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            body.renderQueue = 3005;

            var glint = new Material(sh) { name = $"Mat_SlashGlint_{charId}" };
            glint.SetTexture("_FlowTex", aeroFlowTex);
            glint.SetFloat("_Mode", 1f);
            glint.SetColor("_GlintColor", glintCol);
            glint.SetFloat("_Intensity", glintInt);
            glint.SetFloat("_AlphaGain", 0.92f);
            glint.SetFloat("_WarpStrength", 0.04f);
            glint.SetFloat("_ArcTile", arcTile);
            glint.SetVector("_ScrollSpeed", new Vector4(-2.2f, 0f, 0f, 0f));
            glint.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            glint.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            glint.renderQueue = 3012;

            var refract = new Material(sh) { name = $"Mat_SlashRefract_{charId}" };
            refract.SetTexture("_FlowTex", aeroFlowTex);
            refract.SetFloat("_Mode", 2f);
            refract.SetFloat("_DistortStrength", 0.012f);
            refract.SetFloat("_WarpStrength", 0.05f);
            refract.SetFloat("_ArcTile", arcTile);
            refract.SetVector("_ScrollSpeed", new Vector4(-1.4f, 0f, 0f, 0f));
            refract.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            refract.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            refract.renderQueue = 3018;

            return new[] { body, glint, refract };
        }

        /// <summary>创建真实法线受光玄武岩碎裂 + 焦炭坑地面贴花材质。</summary>
        public static Material CreateGroundCrackMaterial(Color emberTint, float emberStrength = 0.52f)
        {
            Shader sh = GroundCrackShader;
            if (sh == null) return null;
            var mat = new Material(sh) { name = "Mat_GroundCrackAAA" };
            var crack = Resources.Load<Texture2D>(TexRoot + "VFX3A_BasaltCracks");
            var norm  = Resources.Load<Texture2D>(TexRoot + "VFX3A_BasaltNormals");
            if (crack != null) mat.SetTexture("_CrackTex", crack);
            if (norm  != null) mat.SetTexture("_NormalTex", norm);
            mat.SetColor("_ScorchColor", new Color(0.04f, 0.036f, 0.034f, 1f));
            mat.SetColor("_StoneColor",  new Color(0.28f, 0.26f, 0.24f, 1f));
            mat.SetColor("_EmberColor",  emberTint);
            mat.SetFloat("_EmberStrength", emberStrength);
            mat.SetFloat("_Alpha", 0.96f);
            mat.SetFloat("_Tile", 2.2f);
            return mat;
        }

        static void EnsureTextures()
        {
            if (glowTex == null)
            {
                // 克制软辉光（仅用于极细坑心余晖，绝不做巨型黄色光球）
                glowTex = BuildTex(128, 128, (u, v) =>
                {
                    float r = Mathf.Sqrt(u * u + v * v);
                    float core = Mathf.Exp(-r * r * 36f);
                    float halo = Mathf.Exp(-r * 5.2f) * (1f - Mathf.SmoothStep(0.65f, 0.95f, r));
                    float a = Mathf.Clamp01(core * 0.75f + halo * 0.32f);
                    return new Color(1f, 1f, 1f, a);
                }, "VfxAAA_Glow");
            }
            if (sparkTex == null)
            {
                // 火星：极锐利针尖白热核（绝不糊成粗短卡通虚线！）
                sparkTex = BuildTex(64, 64, (u, v) =>
                {
                    float r = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01(Mathf.Exp(-r * r * 22f) * (1f - Mathf.SmoothStep(0.42f, 0.80f, r)));
                    return new Color(1f, 1f, 1f, a);
                }, "VfxAAA_Spark");
            }
            if (ringTex == null)
            {
                // 冲击尘浪环：强径向风丝 + 不规则破碎尘雾带，彻底杜绝干净几何圆圈！
                ringTex = BuildTex(256, 256, (u, v) =>
                {
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    float cA = Mathf.Cos(ang), sA = Mathf.Sin(ang);
                    float nLarge = ValueNoise(cA * 2.8f + 5.1f, sA * 2.8f + 3.7f);
                    float nRadial = ValueNoise(cA * 9.5f + r * 2.2f, sA * 9.5f + r * 2.2f + 11f);
                    float nFine = ValueNoise(u * 14f + 7f, v * 14f + 3f);
                    float rWarped = r + (nLarge - 0.5f) * 0.16f + (nRadial - 0.5f) * 0.08f;
                    float band = Mathf.SmoothStep(0.38f, 0.74f, rWarped) * (1f - Mathf.SmoothStep(0.74f, 0.96f, rWarped));
                    float wisps = Mathf.SmoothStep(0.28f, 0.82f, nRadial * 0.58f + nFine * 0.42f);
                    float a = Mathf.Clamp01(band * wisps * 0.95f);
                    return new Color(1f, 1f, 1f, a);
                }, "VfxAAA_Ring");
            }
            if (aeroFlowTex == null)
            {
                // 512x256 线性无接缝流体气切四通道贴图（U 向严格周期无缝，V 向钳位）：
                // R = 域扭曲流体 FBM 气雾密度 | G = 极细高频空气剪切速度丝 | B = 中频涡流卷曲 | A = 尾段撕裂噪波
                int W = 512, H = 256;
                aeroFlowTex = new Texture2D(W, H, TextureFormat.RGBA32, true, true)
                {
                    name = "VfxAAA_AeroFlow512",
                    wrapModeU = TextureWrapMode.Repeat,
                    wrapModeV = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                var px = new Color[W * H];
                for (int y = 0; y < H; y++)
                {
                    float v = y / (float)(H - 1);
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (float)W;
                        // 域扭曲偏移（沿挥击方向 U 拉伸出真实高速流体剪切纹）
                        float wx = TileFbmU(u, v, 4, 5f, 11.3f) - 0.5f;
                        float wy = TileFbmU(u, v, 4, 6f, 27.9f) - 0.5f;
                        float uW = u + wx * 0.14f;
                        float vW = v + wy * 0.12f;

                        // R: 柔和顺滑气雾密度（无高频块状噪点）
                        float fbm = TileFbmU(u + wx * 0.06f, v, 3, 5f, 3.1f) * 0.68f
                                  + TileFbmU(u + wx * 0.04f, v, 6, 10f, 19.7f) * 0.32f;

                        // G: 极顺滑修长切风丝（低频沿 U 拉得很长、V 适中平滑，彻底告别波浪斑马纹！）
                        float st1 = TileValueNoiseU(u * 2f, v * 16f, 2, 41.2f);
                        float st2 = TileValueNoiseU(u * 4f, v * 34f, 4, 73.5f);
                        float st3 = TileValueNoiseU(u * 8f, v * 64f, 8, 109.1f);
                        float streaks = Mathf.Clamp01(st1 * 0.50f + st2 * 0.35f + st3 * 0.15f);

                        // B: 平缓气流偏置
                        float curl = TileFbmU(u, v, 3, 5f, 59.4f);

                        // A: 柔顺尾端淡散噪波
                        float brk = TileValueNoiseU(u * 6f, v * 12f, 6, 137.8f) * 0.65f
                                  + TileValueNoiseU(u * 12f, v * 24f, 12, 211.3f) * 0.35f;

                        px[y * W + x] = new Color(Mathf.Clamp01(fbm), streaks, Mathf.Clamp01(curl), Mathf.Clamp01(brk));
                    }
                }
                aeroFlowTex.SetPixels(px);
                aeroFlowTex.Apply(true, false);
            }
            if (streakTex == null)
            {
                // 刀光主体：U = 由新到旧（0 = 刃口当前位置），V = 刃根(0) → 刃尖(1)
                // 细密动态速度线 + 刃尖高亮 + 尾段噪声碎散（避免「一整条塑料带」）
                streakTex = BuildTex01(256, 64, (u, v) =>
                {
                    float profile = Mathf.SmoothStep(0.0f, 0.42f, v) * (1f - Mathf.SmoothStep(0.965f, 1f, v));
                    float tipHot = Mathf.Exp(-Mathf.Pow((v - 0.9f) * 9f, 2f));
                    float lines = 0f;
                    lines += ValueNoise(v * 46f, u * 3.2f) * 0.55f;
                    lines += ValueNoise(v * 120f + 7f, u * 6f) * 0.45f;
                    lines = Mathf.Lerp(0.55f, 1.25f, lines);
                    float breakN = ValueNoise(u * 9f + 3f, v * 14f) * 0.65f + ValueNoise(u * 23f, v * 31f + 9f) * 0.35f;
                    float breakup = Mathf.SmoothStep(u * 1.05f - 0.18f, u * 1.05f + 0.12f, breakN);
                    float a = Mathf.Clamp01((profile * 0.85f * lines + tipHot * 0.7f) * breakup);
                    float w = Mathf.Lerp(0.82f, 1f, tipHot);
                    return new Color(w, w, w, a);
                }, "VfxAAA_SlashStreak", wrapClamp: true);
            }
            if (edgeTex == null)
            {
                // 刃口白热线：横向高斯（V），纵向随年龄轻微断续
                edgeTex = BuildTex01(128, 32, (u, v) =>
                {
                    float g = Mathf.Exp(-Mathf.Pow((v - 0.72f) * 5.5f, 2f));
                    float flicker = Mathf.Lerp(0.7f, 1f, ValueNoise(u * 18f, 2f));
                    return new Color(1f, 1f, 1f, Mathf.Clamp01(g * flicker));
                }, "VfxAAA_SlashEdge", wrapClamp: true);
            }
        }

        static void EnsureMaterials()
        {
            if (smokeMat != null && glowMat != null && rockMat != null && groundFlameMat != null && lightningPlasmaMat != null) return;
            EnsureTextures();
            var smokeTex = Resources.Load<Texture2D>(TexRoot + "VFX3A_WispySmoke_8x8");
            var smokeN = Resources.Load<Texture2D>(TexRoot + "VFX3A_WispySmoke_8x8_N");
            var sixDustA = Resources.Load<Texture2D>(TexRoot + "VFX3A_6Way_ImpactDust_8x8_A");
            var sixDustB = Resources.Load<Texture2D>(TexRoot + "VFX3A_6Way_ImpactDust_8x8_B");
            var sixFireA = Resources.Load<Texture2D>(TexRoot + "VFX3A_6Way_EmberFire_8x8_A");
            var sixFireB = Resources.Load<Texture2D>(TexRoot + "VFX3A_6Way_EmberFire_8x8_B");
            var sixCloudA = Resources.Load<Texture2D>(TexRoot + "VFX3A_6Way_VolCloud_8x8_A");
            var sixCloudB = Resources.Load<Texture2D>(TexRoot + "VFX3A_6Way_VolCloud_8x8_B");
            var columnTex = Resources.Load<Texture2D>(TexRoot + "VFX3A_DustShockwave_16x4");
            var noise = NoiseTex;

            if (sixDustA != null && sixDustB != null)
            {
                // Phase 3 升级：真实 6-Way Lightmap 体积光照尘浪（响应九重天主光方向与底部暖光反弹！）
                smokeMat = CreateVfxMaterial(3, sixDustA, 0.85f, "VfxAAA_GroundDust_6Way");
                smokeMat.SetTexture("_NormalTex", sixDustB);
                smokeMat.SetColor("_TintColor", new Color(0.54f, 0.51f, 0.47f, 1f));
                smokeMat.SetColor("_BounceColor", new Color(0.92f, 0.66f, 0.36f, 0.14f));
                smokeMat.SetFloat("_AlphaGain", 1.15f);
                smokeMat.SetFloat("_AlphaPower", 0.96f);
                smokeMat.SetFloat("_SoftFade", 0.55f);
            }
            else
            {
                smokeMat = CreateVfxMaterial(0, smokeTex, 1f, "VfxAAA_GroundDust");
                if (smokeN != null) { smokeMat.SetTexture("_NormalTex", smokeN); smokeMat.SetFloat("_UseNormal", 1f); }
                smokeMat.SetColor("_TintColor", new Color(0.50f, 0.48f, 0.45f, 1f));
                smokeMat.SetFloat("_AlphaGain", 1.55f);
                smokeMat.SetFloat("_AlphaPower", 0.92f);
                smokeMat.SetFloat("_SoftFade", 0.55f);
            }

            if (sixFireA != null && sixFireB != null)
            {
                sixWayFireMat = CreateVfxMaterial(3, sixFireA, 1.35f, "VfxAAA_BifangFire_6Way");
                sixWayFireMat.SetTexture("_NormalTex", sixFireB);
                sixWayFireMat.SetColor("_TintColor", new Color(0.11f, 0.09f, 0.085f, 1f));
                sixWayFireMat.SetColor("_BounceColor", new Color(1.0f, 0.36f, 0.06f, 0.52f));
                sixWayFireMat.SetFloat("_AlphaGain", 0.88f);
                sixWayFireMat.SetFloat("_AlphaPower", 1.02f);
                sixWayFireMat.SetFloat("_SoftFade", 0.45f);
            }
            else
            {
                sixWayFireMat = CreateVfxMaterial(1, smokeTex ?? glowTex, 1.8f, "VfxAAA_BifangFire_Fallback");
            }

            // 第四夜重铸 · 数学零方边 8x8 体积黑体业火 + 零方边翻滚焦烟 + 蓝白等离子电弧噪声（优先加载 NineHeavenV4/VFX3A/！）
            var volFireTex  = Resources.Load<Texture2D>(Night4VfxRoot + "VFX3A_VolumetricInferno_8x8") ?? Resources.Load<Texture2D>(TexRoot + "VFX3A_VolumetricInferno_8x8");
            var volSmokeTex = Resources.Load<Texture2D>(Night4VfxRoot + "VFX3A_VolumetricPyroSmoke_8x8") ?? Resources.Load<Texture2D>(TexRoot + "VFX3A_VolumetricPyroSmoke_8x8");
            var plasmaNoise = Resources.Load<Texture2D>(Night4VfxRoot + "VFX3A_PlasmaArc_Noise") ?? Resources.Load<Texture2D>(TexRoot + "VFX3A_PlasmaArc_Noise");
            var groundFlameTex = volFireTex ?? Resources.Load<Texture2D>(TexRoot + "VFX3A_GroundFlame_15x4");
            var fluidFlameTex  = volFireTex ?? Resources.Load<Texture2D>(TexRoot + "VFX3A_FluidFlame_16x4");
            groundFlameMat = CreateVfxMaterial(4, groundFlameTex ?? smokeTex ?? glowTex, 0.84f, "VfxAAA_VolumetricInfernoTongues");
            if (noise != null) groundFlameMat.SetTexture("_NoiseTex", noise);
            groundFlameMat.SetFloat("_DistortStrength", 0.008f);
            groundFlameMat.SetFloat("_AlphaGain", 0.92f);
            groundFlameMat.SetFloat("_AlphaPower", 1.05f);
            groundFlameMat.SetFloat("_SoftFade", 0.42f);

            fluidFlameMat = CreateVfxMaterial(4, fluidFlameTex ?? groundFlameTex ?? smokeTex, 0.78f, "VfxAAA_VolumetricInfernoColumn");
            if (noise != null) fluidFlameMat.SetTexture("_NoiseTex", noise);
            fluidFlameMat.SetFloat("_DistortStrength", 0.010f);
            fluidFlameMat.SetFloat("_AlphaGain", 0.86f);
            fluidFlameMat.SetFloat("_AlphaPower", 1.08f);
            fluidFlameMat.SetFloat("_SoftFade", 0.48f);

            // 数学零方边深焦炭上升黑烟冠（底部吃进业火炽橙反弹光，绝无任何方形边框！）
            if (volSmokeTex != null)
            {
                pyroBlackSmokeMat = CreateVfxMaterial(0, volSmokeTex, 1.0f, "VfxAAA_PyroBlackSmoke");
                pyroBlackSmokeMat.SetFloat("_UseNormal", 0f);
                pyroBlackSmokeMat.SetColor("_TintColor", new Color(0.045f, 0.042f, 0.046f, 1f));
                pyroBlackSmokeMat.SetColor("_BounceColor", new Color(1.15f, 0.34f, 0.04f, 0.26f));
                pyroBlackSmokeMat.SetFloat("_AlphaGain", 0.92f);
                pyroBlackSmokeMat.SetFloat("_AlphaPower", 1.12f);
                pyroBlackSmokeMat.SetFloat("_SoftFade", 0.55f);
            }
            else
            {
                pyroBlackSmokeMat = new Material(smokeMat) { name = "VfxAAA_PyroBlackSmoke" };
                pyroBlackSmokeMat.SetColor("_TintColor", new Color(0.036f, 0.032f, 0.034f, 1f));
                pyroBlackSmokeMat.SetColor("_BounceColor", new Color(1.0f, 0.30f, 0.04f, 0.28f));
                pyroBlackSmokeMat.SetFloat("_Intensity", 0.85f);
                pyroBlackSmokeMat.SetFloat("_AlphaGain", 0.94f);
                pyroBlackSmokeMat.SetFloat("_AlphaPower", 1.22f);
                pyroBlackSmokeMat.SetFloat("_SoftFade", 0.55f);
            }

            if (sixCloudA != null && sixCloudB != null)
            {
                sixWayCloudMat = CreateVfxMaterial(3, sixCloudA, 0.95f, "VfxAAA_KuiStorm_6Way");
                sixWayCloudMat.SetTexture("_NormalTex", sixCloudB);
                sixWayCloudMat.SetColor("_TintColor", new Color(0.14f, 0.16f, 0.22f, 1f));
                sixWayCloudMat.SetColor("_BounceColor", new Color(0.42f, 0.52f, 1.0f, 0.36f));
                sixWayCloudMat.SetFloat("_AlphaGain", 0.80f);
                sixWayCloudMat.SetFloat("_AlphaPower", 1.08f);
                sixWayCloudMat.SetFloat("_SoftFade", 0.48f);
            }
            else
            {
                sixWayCloudMat = new Material(smokeMat) { name = "VfxAAA_KuiStorm_Fallback" };
            }

            // 湿冷玄青雷暴尘浪（紧贴地面爆开的冷暗石雾，吃进蓝紫电光反弹，绝无卡通亮紫棉球！）
            stormDustMat = new Material(smokeMat) { name = "VfxAAA_KuiStormDust" };
            stormDustMat.SetColor("_TintColor", new Color(0.14f, 0.16f, 0.22f, 1f));
            stormDustMat.SetColor("_BounceColor", new Color(0.46f, 0.62f, 1.0f, 0.44f));
            stormDustMat.SetFloat("_Intensity", 1.05f);
            stormDustMat.SetFloat("_AlphaGain", 1.08f);
            stormDustMat.SetFloat("_AlphaPower", 1.02f);
            stormDustMat.SetFloat("_SoftFade", 0.40f);

            // 第四夜重铸 · 宽核高亮 HDR 蓝白等离子电弧材质（_Mode 5 + 专属电离湍流噪声，近景绝不断成 1px 虚线！）
            lightningPlasmaMat = CreateVfxMaterial(5, edgeTex, 2.25f, "VfxAAA_FractalLightningPlasma");
            if (plasmaNoise != null) lightningPlasmaMat.SetTexture("_NoiseTex", plasmaNoise);
            else if (noise != null) lightningPlasmaMat.SetTexture("_NoiseTex", noise);
            lightningPlasmaMat.SetFloat("_AlphaGain", 1.0f);
            lightningPlasmaMat.SetFloat("_SoftFade", 0f);
            lightningMat = lightningPlasmaMat;

            hazeMat = new Material(smokeMat) { name = "VfxAAA_Haze" };
            hazeMat.SetFloat("_AlphaGain", 0.72f);
            hazeMat.SetFloat("_SoftFade", 0.9f);

            bladeMistMat = new Material(smokeMat) { name = "VfxAAA_BladeMist" };
            bladeMistMat.SetColor("_TintColor", new Color(0.62f, 0.60f, 0.57f, 1f));
            bladeMistMat.SetFloat("_AlphaGain", 0.95f);
            bladeMistMat.SetFloat("_AlphaPower", 0.95f);
            bladeMistMat.SetFloat("_SoftFade", 0.25f);

            dustColumnMat = CreateVfxMaterial(0, columnTex, 1f, "VfxAAA_DustColumn");
            dustColumnMat.SetColor("_TintColor", new Color(0.54f, 0.52f, 0.49f, 1f));
            dustColumnMat.SetFloat("_AlphaGain", 0.82f);
            dustColumnMat.SetFloat("_SoftFade", 0.45f);

            dustTrailMat = CreateVfxMaterial(0, glowTex, 1f, "VfxAAA_DustTrail");
            dustTrailMat.SetColor("_TintColor", new Color(0.5f, 0.47f, 0.42f, 1f));
            dustTrailMat.SetFloat("_SoftFade", 0f);

            glowMat = CreateVfxMaterial(1, glowTex, 1.45f, "VfxAAA_Flash");
            glowMat.SetFloat("_SoftFade", 0.35f);
            sparkMat = CreateVfxMaterial(1, sparkTex, 4.2f, "VfxAAA_Spark");
            sparkMat.SetFloat("_SoftFade", 0f);
            ringMat = CreateVfxMaterial(0, ringTex, 1f, "VfxAAA_ShockRing");
            ringMat.SetColor("_TintColor", new Color(0.58f, 0.55f, 0.50f, 1f));
            ringMat.SetFloat("_AlphaGain", 0.62f);
            ringMat.SetFloat("_SoftFade", 0.2f);
            craterGlowMat = CreateVfxMaterial(1, glowTex, 0.65f, "VfxAAA_CraterGlow");
            craterGlowMat.SetFloat("_SoftFade", 0.2f);

            distortMat = CreateVfxMaterial(2, ringTex, 1f, "VfxAAA_HeatDistort");
            if (noise != null) distortMat.SetTexture("_NoiseTex", noise);
            distortMat.SetFloat("_DistortStrength", 0.06f);
            distortMat.SetFloat("_SoftFade", 0.3f);

            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            rockMat = new Material(lit) { name = "VfxAAA_Rock" };
            SetLitColor(rockMat, new Color(0.40f, 0.37f, 0.33f), 0.0f, 0.16f);
            rockDarkMat = new Material(lit) { name = "VfxAAA_RockDark" };
            SetLitColor(rockDarkMat, new Color(0.22f, 0.205f, 0.19f), 0.0f, 0.10f);
            bronzeMat = new Material(lit) { name = "VfxAAA_Bronze" };
            SetLitColor(bronzeMat, new Color(0.62f, 0.46f, 0.22f), 0.85f, 0.58f);
            if (bronzeMat.HasProperty("_EmissionColor"))
            {
                bronzeMat.SetColor("_EmissionColor", new Color(0.35f, 0.12f, 0.02f));
                bronzeMat.EnableKeyword("_EMISSION");
            }
        }

        static void SetLitColor(Material m, Color c, float metallic, float smooth)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        }

        static void EnsureRockMeshes()
        {
            if (rockMeshes != null && rockMeshes.Length > 0 && rockMeshes[0] != null) return;
            rockMeshes = new Mesh[4];
            for (int i = 0; i < rockMeshes.Length; i++)
                rockMeshes[i] = BuildRockMesh(1337 + i * 71, i);
        }

        /// <summary>锐利扁平/楔形花岗岩碎石片（非球形二十面体！彻底告别浮在空中的多边形圆球感）。</summary>
        static Mesh BuildRockMesh(int seed, int variant)
        {
            var rng = new System.Random(seed);
            // 4 种不同锐利断面形态：扁石板片 / 三棱楔块 / 尖锐岩屑 / 断角方岩
            Vector3[] basePts;
            int[] f;
            if (variant % 2 == 0)
            {
                // 扁平尖锐页岩碎片（7 顶 10 面，棱角极锋利）
                basePts = new[]
                {
                    new Vector3( 0.00f,  0.14f,  0.00f),
                    new Vector3( 0.58f,  0.04f,  0.12f),
                    new Vector3( 0.16f,  0.08f,  0.46f),
                    new Vector3(-0.48f,  0.05f,  0.22f),
                    new Vector3(-0.36f, -0.02f, -0.34f),
                    new Vector3( 0.32f,  0.02f, -0.38f),
                    new Vector3(-0.04f, -0.16f,  0.04f),
                };
                f = new[]
                {
                    0,2,1, 0,3,2, 0,4,3, 0,5,4, 0,1,5,
                    6,1,2, 6,2,3, 6,3,4, 6,4,5, 6,5,1,
                };
            }
            else
            {
                // 尖楔形崩裂碎石块（6 顶 8 面，硬切面无球感）
                basePts = new[]
                {
                    new Vector3( 0.06f,  0.34f, -0.05f),
                    new Vector3( 0.44f, -0.04f,  0.18f),
                    new Vector3(-0.14f,  0.06f,  0.48f),
                    new Vector3(-0.42f, -0.08f, -0.12f),
                    new Vector3( 0.12f,  0.04f, -0.44f),
                    new Vector3(-0.05f, -0.26f,  0.06f),
                };
                f = new[]
                {
                    0,2,1, 0,3,2, 0,4,3, 0,1,4,
                    5,1,2, 5,2,3, 5,3,4, 5,4,1,
                };
            }

            Vector3 stretch = new Vector3(
                0.85f + (float)rng.NextDouble() * 0.55f,
                0.42f + (float)rng.NextDouble() * 0.32f,
                0.75f + (float)rng.NextDouble() * 0.50f);
            var pts = new Vector3[basePts.Length];
            for (int i = 0; i < basePts.Length; i++)
            {
                Vector3 jitter = new Vector3(
                    ((float)rng.NextDouble() - 0.5f) * 0.14f,
                    ((float)rng.NextDouble() - 0.5f) * 0.08f,
                    ((float)rng.NextDouble() - 0.5f) * 0.14f);
                pts[i] = Vector3.Scale(basePts[i] + jitter, stretch);
            }

            var verts = new Vector3[f.Length];
            var tris = new int[f.Length];
            for (int i = 0; i < f.Length; i++) { verts[i] = pts[f[i]]; tris[i] = i; }
            var mesh = new Mesh { name = $"VfxAAA_Rock_{variant}" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // =====================================================================
        // 对外接口
        // =====================================================================

        /// <summary>重砸/落地/冲锋撞击的分层 3A 冲击特效。preview=true 时不自动销毁，供编辑器 Simulate 截图。</summary>
        public static GameObject SpawnGroundImpact(Vector3 pos, float radius, float power01, Color accent, bool preview = false, uint seed = 0)
        {
            if (!Available) return null;
            EnsureMaterials();
            EnsureRockMeshes();

            radius = Mathf.Max(0.6f, radius);
            power01 = Mathf.Clamp01(power01);
            float S = Mathf.Clamp(radius / 3f, 0.45f, 1.9f);
            uint baseSeed = seed != 0 ? seed : (uint)Random.Range(1, int.MaxValue);
            Color hot = Color.Lerp(accent, Color.white, 0.55f);
            Color deep = new Color(accent.r * 0.55f + 0.25f, accent.g * 0.35f + 0.05f, accent.b * 0.25f, 1f);

            var root = new GameObject("AAA_ImpactVfx");
            root.SetActive(false);
            root.transform.position = pos;

            // 地面碰撞平面（碎岩/砂砾/火星落地反弹）
            var plane = new GameObject("GroundPlane").transform;
            plane.SetParent(root.transform, false);
            plane.localPosition = new Vector3(0f, 0.02f, 0f);

            // ① 瞬态砸石迸裂微星闪（取代突兀的巨型圆形黄光球！仅用贴地锐利高速迸星 + 极小柔边接触微闪，0.09s 干净收束）
            {
                var ps = NewPS(root, "Flash", sparkMat, ParticleSystemRenderMode.Stretch, baseSeed + 1, 0.25f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(7.5f * Mathf.Sqrt(S), 16.5f * Mathf.Sqrt(S));
                main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.036f);
                main.startColor = Color.Lerp(new Color(1.0f, 0.92f, 0.74f, 1f), hot, 0.45f);
                main.gravityModifier = 0.6f;
                Burst(ps, Mathf.RoundToInt(14 + 12 * power01));
                Cone(ps, 76f, radius * 0.06f);
                ps.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                Fade(ps, new[] { (0f, 1f), (0.45f, 0.8f), (1f, 0f) }, Color.white, accent);
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.velocityScale = 0.036f;
                pr.lengthScale = 1.6f;
            }

            // ② 贴地冲击环 + 扭曲环
            {
                var ps = NewPS(root, "ShockRing", ringMat, ParticleSystemRenderMode.HorizontalBillboard, baseSeed + 2, 0.6f);
                var main = ps.main;
                main.startLifetime = 0.36f;
                main.startSpeed = 0f;
                main.startSize = radius * 2.35f;
                main.startColor = new Color(0.84f, 0.80f, 0.74f, 0.42f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                Burst(ps, 1);
                ps.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.18f, 0f, 4.0f), new Keyframe(1f, 1f, 0.2f, 0f)));
                Fade(ps, new[] { (0f, 0.65f), (0.35f, 0.32f), (1f, 0f) }, Color.white, Color.white);

                var dps = NewPS(root, "HeatDistortRing", distortMat, ParticleSystemRenderMode.HorizontalBillboard, baseSeed + 3, 0.6f);
                var dm = dps.main;
                dm.startLifetime = 0.38f;
                dm.startSpeed = 0f;
                dm.startSize = radius * 2.4f;
                Burst(dps, 1);
                dps.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                SizeCurve(dps, new AnimationCurve(new Keyframe(0f, 0.15f, 0f, 4f), new Keyframe(1f, 1f, 0.2f, 0f)));
                Fade(dps, new[] { (0f, 1f), (1f, 0f) }, Color.white, Color.white);
            }

            // ③ 贴地径向翻涌尘浪（贴地 0.2~1.0m 扩散、1.1s 快速散淡，绝不糊成厚墙遮挡 Boss 招式可读性！）
            {
                int count = Mathf.RoundToInt(10 + 7 * power01);
                var ps = NewPS(root, "AAA_DustPlume", smokeMat, ParticleSystemRenderMode.Billboard, baseSeed + 4, 2.2f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.45f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(2.8f * S, 6.2f * S);
                main.startSize = new ParticleSystem.MinMaxCurve(0.68f * S, 1.25f * S);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.90f, 0.88f, 0.84f, 1f), new Color(0.72f, 0.69f, 0.64f, 1f));
                main.maxParticles = 48;
                Burst(ps, count);
                var sh = ps.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = radius * 0.26f;
                sh.radiusThickness = 0.25f;
                sh.arc = 360f;
                sh.rotation = new Vector3(90f, 0f, 0f);
                ps.transform.localPosition = new Vector3(0f, 0.22f * S, 0f);
                VelocityY(ps, 0.06f * S, 0.34f * S);
                var lv = ps.limitVelocityOverLifetime;
                lv.enabled = true;
                lv.limit = 0.28f * S;
                lv.dampen = 0.20f;
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.42f, 0f, 3.0f), new Keyframe(0.38f, 0.98f), new Keyframe(1f, 1.42f)));
                var rol = ps.rotationOverLifetime;
                rol.enabled = true;
                rol.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
                Fade(ps, new[] { (0f, 0f), (0.08f, 0.78f), (0.42f, 0.42f), (0.78f, 0.14f), (1f, 0f) }, Color.white, new Color(0.88f, 0.86f, 0.82f));
                Noise(ps, 0.32f * S, 0.4f);
                Flipbook(ps, 8, 8);
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.SetActiveVertexStreams(FlipbookStreams);
                pr.sortingFudge = 2f;
                var mat = new Material(smokeMat);
                mat.SetColor("_BounceColor", new Color(accent.r, accent.g, accent.b, 0.10f * power01));
                pr.sharedMaterial = mat;
            }

            // ④ 紧凑瞬态尘喷（快速升腾并迅速清透，绝不立成 4 米灰墙挡住 Boss 上半身！）
            {
                int count = Mathf.RoundToInt(2 + 1 * power01);
                var ps = NewPS(root, "DustColumn", dustColumnMat, ParticleSystemRenderMode.VerticalBillboard, baseSeed + 5, 1.4f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 0.98f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.55f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.15f * S, 1.75f * S);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.90f, 0.86f, 1f), new Color(0.78f, 0.75f, 0.70f, 1f));
                Burst(ps, count);
                var sh = ps.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = radius * 0.22f;
                sh.rotation = new Vector3(90f, 0f, 0f);
                ps.transform.localPosition = new Vector3(0f, 0.45f * S, 0f);
                VelocityY(ps, 0.35f * S, 0.85f * S);
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 2.4f), new Keyframe(1f, 1.25f)));
                Fade(ps, new[] { (0f, 0f), (0.10f, 0.52f), (0.55f, 0.22f), (1f, 0f) }, Color.white, Color.white);
                Flipbook(ps, 16, 4);
                ps.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);
            }

            // ⑤ 第四夜强化 · 破山裂地斩深色暗玄武岩碎石崩裂飞溅（深焦岩色+写实尺寸，杜绝亮灰纸片三角块穿插画面！）
            {
                int count = Mathf.RoundToInt(14 + 14 * power01);
                var ps = NewPS(root, "AAA_DebrisShard", rockDarkMat, ParticleSystemRenderMode.Mesh, baseSeed + 6, 3f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3.8f * Mathf.Sqrt(S), 8.2f * Mathf.Sqrt(S));
                main.startSize = new ParticleSystem.MinMaxCurve(0.032f * S, 0.095f * S);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = 2.4f;
                Burst(ps, count);
                Cone(ps, 62f, radius * 0.24f);
                var rol = ps.rotationOverLifetime;
                rol.enabled = true;
                rol.separateAxes = true;
                rol.x = new ParticleSystem.MinMaxCurve(-9f, 9f);
                rol.y = new ParticleSystem.MinMaxCurve(-9f, 9f);
                rol.z = new ParticleSystem.MinMaxCurve(-9f, 9f);
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.82f, 1f), new Keyframe(1f, 0f)));
                Collide(ps, plane, 0.3f, 0.5f);
                var tr = ps.trails;
                tr.enabled = true;
                tr.ratio = 0.7f;
                tr.lifetime = new ParticleSystem.MinMaxCurve(0.22f);
                tr.minVertexDistance = 0.05f;
                tr.dieWithParticles = true;
                tr.sizeAffectsWidth = true;
                tr.inheritParticleColor = false;
                tr.widthOverTrail = new ParticleSystem.MinMaxCurve(1.2f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
                tr.colorOverTrail = new ParticleSystem.MinMaxGradient(MakeGradient(new Color(0.7f, 0.66f, 0.6f), new Color(0.7f, 0.66f, 0.6f), new[] { (0f, 0.55f), (1f, 0f) }));
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.SetMeshes(rockMeshes);
                pr.alignment = ParticleSystemRenderSpace.World;
                pr.enableGPUInstancing = false;
                pr.trailMaterial = dustTrailMat;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }

            // ⑥ 砂砾
            {
                int count = Mathf.RoundToInt(24 + 30 * power01);
                var ps = NewPS(root, "Gravel", rockDarkMat, ParticleSystemRenderMode.Mesh, baseSeed + 7, 2f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f * Mathf.Sqrt(S), 9f * Mathf.Sqrt(S));
                main.startSize = new ParticleSystem.MinMaxCurve(0.022f * S, 0.07f * S);
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.gravityModifier = 2.6f;
                main.maxParticles = 96;
                Burst(ps, count);
                Cone(ps, 55f, radius * 0.22f);
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
                Collide(ps, plane, 0.25f, 0.6f);
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.SetMeshes(rockMeshes);
                pr.alignment = ParticleSystemRenderSpace.World;
                pr.enableGPUInstancing = false;
            }

            // ⑦ 细锐高温火星（针尖微星，绝不散射成一圈粗短卡通虚线！）
            {
                int count = Mathf.RoundToInt(10 + 16 * power01);
                var ps = NewPS(root, "Embers", sparkMat, ParticleSystemRenderMode.Stretch, baseSeed + 8, 1.2f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.58f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(4.2f * Mathf.Sqrt(S), 10.5f * Mathf.Sqrt(S));
                main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.032f);
                main.startColor = Color.Lerp(new Color(1.0f, 0.86f, 0.58f, 1f), hot, 0.42f);
                main.gravityModifier = 1.3f;
                main.maxParticles = 64;
                Burst(ps, count);
                Cone(ps, 68f, radius * 0.18f);
                Fade(ps, new[] { (0f, 1f), (0.55f, 0.72f), (1f, 0f) }, Color.white, deep);
                Collide(ps, plane, 0.45f, 0.35f);
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.velocityScale = 0.022f;
                pr.lengthScale = 1.05f;
            }

            // ⑧ 极克制坑心微辉 + 贴地轻薄散尘（绝不形成大圆光盘或厚重棕雾墙！）
            {
                var ps = NewPS(root, "CraterGlow", craterGlowMat, ParticleSystemRenderMode.HorizontalBillboard, baseSeed + 9, 0.7f);
                var main = ps.main;
                main.startLifetime = 0.52f;
                main.startSpeed = 0f;
                main.startSize = radius * 0.52f;
                main.startColor = Color.Lerp(accent, hot, 0.15f);
                Burst(ps, 1);
                ps.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                Fade(ps, new[] { (0f, 0.65f), (0.35f, 0.25f), (1f, 0f) }, Color.white, deep);

                var hz = NewPS(root, "LingeringHaze", hazeMat, ParticleSystemRenderMode.Billboard, baseSeed + 10, 2.6f);
                var hm = hz.main;
                hm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.1f);
                hm.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
                hm.startSize = new ParticleSystem.MinMaxCurve(1.7f * S, 2.5f * S);
                hm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                Burst(hz, 2);
                var sh = hz.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = radius * 0.35f;
                sh.rotation = new Vector3(90f, 0f, 0f);
                hz.transform.localPosition = new Vector3(0f, 0.32f * S, 0f);
                Fade(hz, new[] { (0f, 0f), (0.18f, 0.20f), (0.65f, 0.10f), (1f, 0f) }, Color.white, Color.white);
                Flipbook(hz, 8, 8);
                hz.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);
            }

            // 动态点光源：克制柔和地照亮碎石与尘浪（绝不过曝洗白角色护甲！）
            var lgo = new GameObject("ImpactLight");
            lgo.transform.SetParent(root.transform, false);
            lgo.transform.localPosition = new Vector3(0f, 0.75f * S, 0f);
            var lt = lgo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = Color.Lerp(new Color(0.95f, 0.90f, 0.82f), accent, 0.38f);
            lt.range = radius * 3.0f;
            lt.intensity = 0f;
            lt.shadows = LightShadows.None;
            var fader = lgo.AddComponent<NineHeavenV4ImpactLightFader>();
            fader.peak = Mathf.Lerp(2.0f, 3.8f, power01);
            fader.duration = 0.38f;

            root.SetActive(true);
            if (!preview)
            {
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(false);
                root.AddComponent<NineHeavenV4VfxAutoDestroy>().life = 4.8f;
            }
            return root;
        }

        /// <summary>
        /// 第 4 项重铸 · 毕方 3A 业火风暴（6 层 Houdini 流体烈焰物理合成，彻底告别单薄橙红棉雾团！）：
        ///   ① 地面焦黑熔岩裂纹贴花（将火焰物理锚定在青石地面）
        ///   ② Houdini GroundFlame 15x4 贴地舔舐火舌环（物理黑体白热芯→熔金舌→绛红梢，清晰透出毕方展翅剪影！）
        ///   ③ Houdini FluidFlame 16x4 螺旋升腾烈焰涡柱
        ///   ④ 6-Way 深焦炭黑烟冠（暗烟衬白热核心，拉开电影级明暗体积层次！）
        ///   ⑤ 螺旋升腾锐利火星 + 3D 翻滚焦黑灰烬碎屑
        ///   ⑥ 地面热浪折射波 + 暖橙动态火光
        /// </summary>
        public static GameObject SpawnBifangInfernoStorm(Vector3 pos, float radius, bool preview = false, uint seed = 0)
        {
            if (!Available) return null;
            EnsureMaterials();
            EnsureRockMeshes();
            radius = Mathf.Max(1.2f, radius);
            float S = Mathf.Clamp(radius / 3.0f, 0.55f, 1.85f);
            uint baseSeed = seed != 0 ? seed : (uint)Random.Range(1, int.MaxValue);

            var root = new GameObject("AAA_BifangInferno6Way");
            root.SetActive(false);
            root.transform.position = pos;

            // ① 贴地焦炭熔岩裂纹（高亮炙热岩浆缝锚定地面，绝不悬空！）
            if (GroundCrackAvailable)
            {
                var decal = SpawnGroundCrackQuad(root, "Inferno_GroundScorch", radius * 1.62f, new Color(1.0f, 0.42f, 0.05f, 1f), emberStrength: 1.95f, fadeIn: 0.10f, hold: 1.15f, fadeOut: 0.85f);
                if (decal != null) decal.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            }

            // ② 数学零方边 8x8 贴地舔舐火舌环（VerticalBillboard 立体环绕燃烧，耀白金核 → 炽橙火舌 → 绛红焰梢，保持毕方威严剪影清晰！）
            {
                var ps = NewPS(root, "Inferno_HoudiniGroundFlames", groundFlameMat, ParticleSystemRenderMode.VerticalBillboard, baseSeed + 11, 1.40f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.12f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.24f * S, 0.82f * S);
                main.startSize = new ParticleSystem.MinMaxCurve(1.05f * S, 1.88f * S);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.95f, 0.86f, 0.94f), new Color(1.0f, 0.78f, 0.55f, 0.88f));
                main.maxParticles = 68;
                var em = ps.emission;
                em.rateOverTime = 30f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.0f, 20), new ParticleSystem.Burst(0.16f, 12) });
                var sh = ps.shape;
                sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = radius * 0.62f; sh.radiusThickness = 0.45f; sh.rotation = new Vector3(90f, 0f, 0f);
                ps.transform.localPosition = new Vector3(0f, 0.42f * S, 0f);
                var vel = ps.velocityOverLifetime;
                vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.y = new ParticleSystem.MinMaxCurve(0.75f * S, 1.55f * S);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(0.85f, 1.55f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.48f, 0f, 2.8f), new Keyframe(0.28f, 1.05f), new Keyframe(0.75f, 1.18f), new Keyframe(1f, 0.62f)));
                Fade(ps, new[] { (0f, 0f), (0.10f, 0.94f), (0.64f, 0.74f), (1f, 0f) }, new Color(1.0f, 0.96f, 0.88f), new Color(0.88f, 0.22f, 0.05f));
                Noise(ps, 0.34f * S, 1.35f);
                Flipbook(ps, 8, 8);
                ps.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);
            }

            // ③ 3D 立体螺旋升腾业火主柱（围绕毕方螺旋腾空，彻底消除扁平贴地火焰感，同时绝不糊住毕方双翼与头喙！）
            {
                var ps = NewPS(root, "Inferno_FluidFlameVortex", fluidFlameMat, ParticleSystemRenderMode.Billboard, baseSeed + 14, 1.25f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.62f, 1.08f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.40f * S, 1.15f * S);
                main.startSize = new ParticleSystem.MinMaxCurve(1.12f * S, 2.05f * S);
                main.startRotation = new ParticleSystem.MinMaxCurve(-0.30f, 0.30f);
                main.startColor = new Color(1.0f, 0.90f, 0.72f, 0.82f);
                main.maxParticles = 54;
                var em = ps.emission;
                em.rateOverTime = 24f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.0f, 14), new ParticleSystem.Burst(0.14f, 9) });
                var sh = ps.shape;
                sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = radius * 0.46f; sh.radiusThickness = 0.42f; sh.rotation = new Vector3(90f, 0f, 0f);
                ps.transform.localPosition = new Vector3(0f, 0.58f * S, 0f);
                var vel = ps.velocityOverLifetime;
                vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.y = new ParticleSystem.MinMaxCurve(1.85f * S, 3.45f * S);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(1.55f, 2.35f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.46f, 0f, 2.6f), new Keyframe(0.36f, 1.08f), new Keyframe(1f, 0.66f)));
                Fade(ps, new[] { (0f, 0f), (0.12f, 0.82f), (0.62f, 0.48f), (1f, 0f) }, new Color(1.0f, 0.96f, 0.84f), new Color(0.80f, 0.20f, 0.04f));
                Noise(ps, 0.48f * S, 1.15f);
                Flipbook(ps, 8, 8);
                ps.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);
            }

            // ④ 数学零方边上升黑灰烟卷冠（深火山灰衬托白热火芯，底部吃进火光暖橙反弹，绝无方形边界！）
            {
                var ps = NewPS(root, "Inferno_BlackPyroSmoke", pyroBlackSmokeMat, ParticleSystemRenderMode.Billboard, baseSeed + 15, 1.65f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.65f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f * S, 1.35f * S);
                main.startSize = new ParticleSystem.MinMaxCurve(1.18f * S, 2.15f * S);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(1f, 1f, 1f, 0.82f);
                main.maxParticles = 56;
                var em = ps.emission;
                em.rateOverTime = 20f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.06f, 14) });
                var sh = ps.shape;
                sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = radius * 0.56f; sh.radiusThickness = 0.50f; sh.rotation = new Vector3(90f, 0f, 0f);
                ps.transform.localPosition = new Vector3(0f, 1.55f * S, 0f);
                var vel = ps.velocityOverLifetime;
                vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.y = new ParticleSystem.MinMaxCurve(1.65f * S, 3.10f * S);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 2.2f), new Keyframe(0.45f, 1.08f), new Keyframe(1f, 1.78f)));
                Fade(ps, new[] { (0f, 0f), (0.14f, 0.82f), (0.62f, 0.48f), (1f, 0f) }, Color.white, new Color(0.45f, 0.42f, 0.42f));
                Noise(ps, 0.56f * S, 0.95f);
                Flipbook(ps, 8, 8);
                ps.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);
            }

            // ⑤ 螺旋升腾细锐火星 + 3D 翻滚焦黑灰烬碎屑
            {
                var ps = NewPS(root, "Inferno_Embers", sparkMat, ParticleSystemRenderMode.Stretch, baseSeed + 13, 1.55f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f * S, 5.2f * S);
                main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.038f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.92f, 0.58f, 1f), new Color(1.0f, 0.48f, 0.12f, 1f));
                main.gravityModifier = -0.25f;
                main.maxParticles = 140;
                var em = ps.emission;
                em.rateOverTime = 46f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.0f, 36) });
                Cone(ps, 46f, radius * 0.48f);
                var vel = ps.velocityOverLifetime;
                vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.y = new ParticleSystem.MinMaxCurve(1.4f * S, 3.2f * S);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                Noise(ps, 0.95f * S, 1.35f);
                Fade(ps, new[] { (0f, 1f), (0.62f, 0.82f), (1f, 0f) }, new Color(1.0f, 0.96f, 0.72f), new Color(1.0f, 0.24f, 0.04f));
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.velocityScale = 0.036f; pr.lengthScale = 1.65f;

                var ash = NewPS(root, "Inferno_CharAsh", rockDarkMat, ParticleSystemRenderMode.Mesh, baseSeed + 16, 1.45f);
                var am = ash.main;
                am.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.45f);
                am.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * S, 2.4f * S);
                am.startSize = new ParticleSystem.MinMaxCurve(0.014f * S, 0.036f * S);
                am.startRotation3D = true;
                am.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                am.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                am.gravityModifier = -0.10f;
                am.maxParticles = 48;
                var aem = ash.emission;
                aem.rateOverTime = 18f;
                aem.SetBursts(new[] { new ParticleSystem.Burst(0.06f, 14) });
                Cone(ash, 52f, radius * 0.52f);
                Noise(ash, 0.75f * S, 1.15f);
                SizeCurve(ash, new AnimationCurve(new Keyframe(0f, 0.95f), new Keyframe(0.72f, 0.75f), new Keyframe(1f, 0f)));
                var apr = ash.GetComponent<ParticleSystemRenderer>();
                apr.SetMeshes(rockMeshes); apr.alignment = ParticleSystemRenderSpace.World; apr.enableGPUInstancing = false;
            }

            // ⑥ 热浪扭曲气旋环 + 动态火光点光源
            {
                var dps = NewPS(root, "Inferno_HeatWave", distortMat, ParticleSystemRenderMode.HorizontalBillboard, baseSeed + 12, 0.85f);
                var dm = dps.main;
                dm.startLifetime = 0.58f; dm.startSpeed = 0f; dm.startSize = radius * 2.55f;
                Burst(dps, 1);
                dps.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                SizeCurve(dps, new AnimationCurve(new Keyframe(0f, 0.22f, 0f, 3.2f), new Keyframe(1f, 1.08f)));
                Fade(dps, new[] { (0f, 0.92f), (1f, 0f) }, Color.white, Color.white);
            }

            var lgo = new GameObject("InfernoLight");
            lgo.transform.SetParent(root.transform, false);
            lgo.transform.localPosition = new Vector3(0f, 1.35f * S, 0f);
            var lt = lgo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.48f, 0.14f);
            lt.range = radius * 3.8f;
            lt.intensity = 0f;
            lt.shadows = LightShadows.None;
            var fader = lgo.AddComponent<NineHeavenV4ImpactLightFader>();
            fader.peak = 8.4f; fader.duration = 1.15f; fader.flickerAmp = 0.24f;

            root.SetActive(true);
            if (!preview)
            {
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(false);
                root.AddComponent<NineHeavenV4VfxAutoDestroy>().life = 3.0f;
            }
            return root;
        }

        /// <summary>
        /// 第 4 项重铸 · 夔影 3A 四级递归分形紫金天雷（彻底告别 14 段直筷子与卡通紫雾球！）：
        ///   ① 64 段递归中点位移分形主干（白炽电离针芯 + 紫青等离子鞘）+ 并行双生回击电弧
        ///   ② 9 支急角向下分形主叉 + 16 支发丝级电离毛细微枝 + 8 道贴地焦裂爬行电蛇
        ///   ③ 高频三重再击电弧闪烁（主击 → 次击再闪 → 地表残雷爬行）
        ///   ④ 落点焦裂感电玄武岩地面贴花 + 炽白瞬间击穿核 + 冷电光冲击环
        ///   ⑤ 贴地暗玄青湿石尘浪冲击环 + 飞溅崩裂碎岩 + 72 道高压迸射雷花
        /// </summary>
        public static GameObject SpawnKuiThunderStrike(Vector3 pos, float radius, bool preview = false, uint seed = 0)
        {
            if (!Available) return null;
            EnsureMaterials();
            EnsureRockMeshes();
            radius = Mathf.Max(1.4f, radius);
            float S = Mathf.Clamp(radius / 3.0f, 0.6f, 1.85f);
            uint baseSeed = seed != 0 ? seed : (uint)Random.Range(1, int.MaxValue);
            var rng = new System.Random((int)(baseSeed & 0x7FFFFFFF));

            var root = new GameObject("AAA_KuiThunder6Way");
            root.SetActive(false);
            root.transform.position = pos;

            // ①② 4 级递归分形树状天雷（64 段主干 + 双生并行弧 + 9 主叉 + 16 细微枝 + 8 贴地电蛇）
            var boltLines = new List<LineRenderer>();
            var boltBaseW = new List<float>();
            var boltIsGround = new List<bool>();
            Vector3 impactPt = pos + Vector3.up * 0.05f;
            Vector3 skyTop = pos + new Vector3((float)(rng.NextDouble() - 0.5) * 1.1f, 11.2f * S, (float)(rng.NextDouble() - 0.5) * 1.1f);

            // Tier 0: 3A 黑神话高频电离蓝白等离子主电弧 + 亮云海防发淡深玄青电离对比鞘！
            Vector3[] mainPts = BuildFractalBolt(skyTop, impactPt, subdivisions: 6, initialDisp: 1.55f * S, persistence: 0.54f, rng: rng);
            Vector3[] softMainSheath = SmoothBoltCorners(mainPts, 0.24f);
            {
                if (boltBeamTex == null)
                {
                    boltBeamTex = BuildTex01(16, 64, (u, v) =>
                    {
                        float d = Mathf.Abs(v * 2f - 1f);
                        float core = Mathf.Pow(Mathf.Clamp01(1f - d), 1.85f);
                        return new Color(1f, 1f, 1f, core);
                    }, "VFX3A_SkyBoltBeam", true);
                }
                var kuiDarkSheathMat = CreateUrpAlphaEnergyMat(boltBeamTex, new Color(0.06f, 0.09f, 0.20f, 0.52f), "Mat_KuiThunderDarkSheath");
                var sgo = new GameObject("Bolt_MainBrightSkyContrast");
                sgo.transform.SetParent(root.transform, false);
                var slr = sgo.AddComponent<LineRenderer>();
                slr.useWorldSpace = true; slr.positionCount = softMainSheath.Length; slr.SetPositions(softMainSheath);
                slr.startWidth = 1.05f * S; slr.endWidth = 0.52f * S;
                slr.numCornerVertices = 4; slr.numCapVertices = 3;
                slr.sharedMaterial = kuiDarkSheathMat;
                slr.startColor = new Color(0.08f, 0.12f, 0.28f, 0.52f); slr.endColor = new Color(0.05f, 0.08f, 0.22f, 0.44f);
                boltLines.Add(slr); boltBaseW.Add(1.05f * S); boltIsGround.Add(false);
            }
            AddBolt(root, "Bolt_MainPlasma", softMainSheath, 0.82f * S, 0.40f * S,
                new Color(0.28f, 0.66f, 1.0f, 0.68f), new Color(0.48f, 0.40f, 1.0f, 0.60f), false, boltLines, boltBaseW, boltIsGround);
            AddBolt(root, "Bolt_MainCore", mainPts, 0.22f * S, 0.11f * S,
                new Color(0.96f, 0.99f, 1.0f, 1.0f), new Color(0.88f, 0.97f, 1.0f, 1.0f), false, boltLines, boltBaseW, boltIsGround);

            // Tier 1: 双生并行高压回击等离子电弧
            Vector3 twinTop = skyTop + new Vector3((float)(rng.NextDouble() - 0.5) * 1.6f * S, 0f, (float)(rng.NextDouble() - 0.5) * 1.6f * S);
            Vector3 twinEnd = impactPt + new Vector3((float)(rng.NextDouble() - 0.5) * 0.45f * S, 0.05f, (float)(rng.NextDouble() - 0.5) * 0.45f * S);
            Vector3[] twinPts = BuildFractalBolt(twinTop, twinEnd, subdivisions: 5, initialDisp: 1.25f * S, persistence: 0.56f, rng: rng);
            AddBolt(root, "Bolt_TwinLeader", twinPts, 0.16f * S, 0.07f * S,
                new Color(0.86f, 0.96f, 1.0f, 0.96f), new Color(0.46f, 0.68f, 1.0f, 0.84f), false, boltLines, boltBaseW, boltIsGround);

            // Tier 2 + Tier 3A: 9 支细锐分形主叉 + 18 支发丝级毛细微枝
            var branchEndpoints = new List<Vector3[]>();
            for (int b = 0; b < 9; b++)
            {
                int startIdx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(7, mainPts.Length - 12, b / 8f)) + rng.Next(-2, 3), 5, mainPts.Length - 8);
                Vector3 bStart = mainPts[startIdx];
                float remainH = Mathf.Max(0.8f, bStart.y - pos.y);
                float ang = (b / 9f) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.55f;
                float outDist = Mathf.Lerp(0.45f, 1.45f, (float)rng.NextDouble()) * remainH * 0.42f;
                float dropH = remainH * Mathf.Lerp(0.48f, 0.92f, (float)rng.NextDouble());
                Vector3 bEnd = new Vector3(
                    bStart.x + Mathf.Cos(ang) * outDist,
                    Mathf.Max(pos.y + 0.08f, bStart.y - dropH),
                    bStart.z + Mathf.Sin(ang) * outDist);
                Vector3[] fPts = BuildFractalBolt(bStart, bEnd, subdivisions: 5, initialDisp: 0.48f * S, persistence: 0.55f, rng: rng);
                branchEndpoints.Add(fPts);
                AddBolt(root, $"Bolt_Branch_{b}", fPts, 0.12f * S, 0.045f * S,
                    new Color(0.90f, 0.97f, 1.0f, 0.96f), new Color(0.38f, 0.62f, 1.0f, 0.72f), false, boltLines, boltBaseW, boltIsGround);

                for (int tw = 0; tw < 2; tw++)
                {
                    int tIdx = Mathf.Clamp(rng.Next(6, fPts.Length - 6), 3, fPts.Length - 4);
                    Vector3 tStart = fPts[tIdx];
                    float tAng = ang + (float)(rng.NextDouble() - 0.5) * 1.15f;
                    float tLen = Mathf.Lerp(0.55f, 1.45f, (float)rng.NextDouble()) * S;
                    Vector3 tEnd = tStart + new Vector3(Mathf.Cos(tAng) * tLen * 0.65f, -tLen * 0.78f, Mathf.Sin(tAng) * tLen * 0.65f);
                    tEnd.y = Mathf.Max(pos.y + 0.08f, tEnd.y);
                    Vector3[] twPts = BuildFractalBolt(tStart, tEnd, subdivisions: 4, initialDisp: 0.24f * S, persistence: 0.56f, rng: rng);
                    AddBolt(root, $"Bolt_Twig_{b}_{tw}", twPts, 0.068f * S, 0.022f * S,
                        new Color(0.84f, 0.95f, 1.0f, 0.88f), new Color(0.42f, 0.58f, 1.0f, 0.54f), false, boltLines, boltBaseW, boltIsGround);
                }
            }

            // Tier 3B: 10 道贴地爬行细锐电蛇
            for (int g = 0; g < 10; g++)
            {
                float gAng = (g / 10f) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.36f;
                float gDist = radius * Mathf.Lerp(0.52f, 1.12f, (float)rng.NextDouble());
                Vector3 gEnd = pos + new Vector3(Mathf.Cos(gAng) * gDist, 0.085f, Mathf.Sin(gAng) * gDist);
                Vector3[] gPts = BuildFractalBolt(impactPt + Vector3.up * 0.04f, gEnd, subdivisions: 4, initialDisp: 0.34f * S, persistence: 0.56f, rng: rng, clampAboveGround: true, floorY: pos.y + 0.085f);
                AddBolt(root, $"Bolt_GroundCrawl_{g}", gPts, 0.11f * S, 0.036f * S,
                    new Color(0.94f, 0.99f, 1.0f, 0.98f), new Color(0.38f, 0.64f, 1.0f, 0.76f), true, boltLines, boltBaseW, boltIsGround);
            }

            var boltAnim = root.AddComponent<NineHeavenV4LightningBoltFader>();
            boltAnim.lines = boltLines.ToArray();
            boltAnim.baseWidths = boltBaseW.ToArray();
            boltAnim.isGroundCrawler = boltIsGround.ToArray();
            boltAnim.duration = 0.46f;

            // ③ 炸地焦黑灼坑（高亮电离感电裂隙）+ 炽烈蓝白瞬间击穿核（彻底移除旧版扁平紫圆环！）
            if (GroundCrackAvailable)
            {
                var decal = SpawnGroundCrackQuad(root, "Thunder_GroundCrack", radius * 1.60f, new Color(0.32f, 0.72f, 1.0f, 1f), emberStrength: 2.25f, fadeIn: 0.015f, hold: 0.92f, fadeOut: 0.82f);
                if (decal != null) decal.transform.localPosition = new Vector3(0f, 0.028f, 0f);
            }

            {
                var fl = NewPS(root, "Thunder_ImpactFlash", glowMat, ParticleSystemRenderMode.Billboard, baseSeed + 20, 0.26f);
                var fm = fl.main;
                fm.startLifetime = 0.16f; fm.startSpeed = 0f; fm.startSize = 3.25f * S;
                fm.startColor = new Color(0.84f, 0.96f, 1.0f, 1f);
                Burst(fl, 1);
                fl.transform.localPosition = new Vector3(0f, 0.32f * S, 0f);
                SizeCurve(fl, new AnimationCurve(new Keyframe(0f, 1.38f), new Keyframe(0.32f, 0.90f), new Keyframe(1f, 0.18f)));
                Fade(fl, new[] { (0f, 1f), (0.36f, 0.76f), (1f, 0f) }, Color.white, new Color(0.28f, 0.68f, 1.0f));
            }

            // ④ 低矮暗玄青湿石尘浪冲击环（彻底根除卡通大紫雾球！紧贴地面高速爆散！）
            {
                var ps = NewPS(root, "Thunder_StormDustRing", stormDustMat, ParticleSystemRenderMode.Billboard, baseSeed + 21, 1.15f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.48f, 0.88f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(3.6f * S, 7.2f * S);
                main.startSize = new ParticleSystem.MinMaxCurve(0.68f * S, 1.38f * S);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(1f, 1f, 1f, 0.84f);
                main.maxParticles = 40;
                Burst(ps, 24);
                var sh = ps.shape;
                sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle;
                sh.radius = radius * 0.24f; sh.radiusThickness = 0.35f; sh.rotation = new Vector3(90f, 0f, 0f);
                ps.transform.localPosition = new Vector3(0f, 0.18f * S, 0f);
                VelocityY(ps, 0.06f * S, 0.32f * S);
                var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 0.72f * S; lv.dampen = 0.26f;
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 2.6f), new Keyframe(0.45f, 1.08f), new Keyframe(1f, 1.58f)));
                Fade(ps, new[] { (0f, 0f), (0.10f, 0.66f), (0.55f, 0.30f), (1f, 0f) }, Color.white, new Color(0.55f, 0.60f, 0.72f));
                Flipbook(ps, 8, 8);
                ps.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);
            }

            // ⑤ 崩裂飞溅玄武岩碎石（36块）+ 140 道高亮蓝白高压电花粒子
            {
                var rk = NewPS(root, "Thunder_StoneShards", rockDarkMat, ParticleSystemRenderMode.Mesh, baseSeed + 23, 1.4f);
                var rkm = rk.main;
                rkm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
                rkm.startSpeed = new ParticleSystem.MinMaxCurve(4.4f * S, 10.5f * S);
                rkm.startSize = new ParticleSystem.MinMaxCurve(0.075f * S, 0.20f * S);
                rkm.startRotation3D = true;
                rkm.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                rkm.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                rkm.gravityModifier = 1.65f;
                Burst(rk, 36);
                Cone(rk, 58f, radius * 0.25f);
                rk.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                var rkr = rk.GetComponent<ParticleSystemRenderer>();
                rkr.SetMeshes(rockMeshes); rkr.alignment = ParticleSystemRenderSpace.World; rkr.enableGPUInstancing = false;

                var ps = NewPS(root, "Thunder_Sparks", sparkMat, ParticleSystemRenderMode.Stretch, baseSeed + 22, 0.98f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.58f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(7.5f * S, 18.5f * S);
                main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.044f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.88f, 0.97f, 1.0f, 1f), new Color(0.42f, 0.72f, 1.0f, 1f));
                main.gravityModifier = 0.85f;
                main.maxParticles = 180;
                var em = ps.emission;
                em.SetBursts(new[] { new ParticleSystem.Burst(0.0f, 96), new ParticleSystem.Burst(0.12f, 44) });
                Cone(ps, 78f, radius * 0.26f);
                ps.transform.localPosition = new Vector3(0f, 0.10f, 0f);
                Noise(ps, 0.95f, 2.4f);
                Fade(ps, new[] { (0f, 1f), (0.48f, 0.86f), (1f, 0f) }, new Color(0.95f, 0.99f, 1.0f), new Color(0.26f, 0.56f, 1.0f));
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.velocityScale = 0.042f; pr.lengthScale = 2.25f;
            }

            // ⑥ 落雷瞬间高能冷蓝闪光点光源（照亮周围角色护甲与焦坑碎石！）
            var lgo = new GameObject("ThunderLight");
            lgo.transform.SetParent(root.transform, false);
            lgo.transform.localPosition = new Vector3(0f, 2.4f * S, 0f);
            var lt = lgo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(0.54f, 0.80f, 1.0f);
            lt.range = radius * 5.8f;
            lt.intensity = 0f;
            lt.shadows = LightShadows.None;
            var fader = lgo.AddComponent<NineHeavenV4ImpactLightFader>();
            fader.peak = 12.5f; fader.duration = 0.36f; fader.flickerAmp = 0.18f;

            root.SetActive(true);
            if (!preview)
            {
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(false);
                root.AddComponent<NineHeavenV4VfxAutoDestroy>().life = 2.2f;
            }
            return root;
        }

        static GameObject SpawnGroundCrackQuad(GameObject parent, string name, float diameter, Color emberTint, float emberStrength, float fadeIn, float hold, float fadeOut)
        {
            var mat = CreateGroundCrackMaterial(emberTint, emberStrength);
            if (mat == null) return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent.transform, false);
            go.transform.localRotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = new Vector3(diameter, diameter, 1f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            var df = go.AddComponent<NineHeavenV4GroundDecalFader>();
            df.mat = mat;
            df.baseAlpha = 0.94f;
            df.baseEmber = emberStrength;
            df.fadeIn = fadeIn;
            df.hold = hold;
            df.fadeOut = fadeOut;
            return go;
        }

        /// <summary>真正递归中点位移分形闪电生成器（6 层递归 = 64 段高频锐利自然折角，零直棍感！）。</summary>
        static Vector3[] BuildFractalBolt(Vector3 start, Vector3 end, int subdivisions, float initialDisp, float persistence, System.Random rng, bool clampAboveGround = false, float floorY = 0.04f)
        {
            var cur = new List<Vector3>(1 << (subdivisions + 1)) { start, end };
            float disp = initialDisp;
            for (int iter = 0; iter < subdivisions; iter++)
            {
                var next = new List<Vector3>(cur.Count * 2);
                for (int i = 0; i < cur.Count - 1; i++)
                {
                    Vector3 a = cur[i];
                    Vector3 b = cur[i + 1];
                    next.Add(a);
                    Vector3 seg = b - a;
                    float segLen = seg.magnitude;
                    Vector3 dir = segLen > 1e-4f ? (seg / segLen) : Vector3.down;
                    Vector3 refUp = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.92f ? Vector3.right : Vector3.up;
                    Vector3 sideA = Vector3.Cross(dir, refUp).normalized;
                    Vector3 sideB = Vector3.Cross(dir, sideA).normalized;

                    Vector3 mid = (a + b) * 0.5f;
                    float jA = ((float)rng.NextDouble() * 2f - 1f) * disp;
                    float jB = ((float)rng.NextDouble() * 2f - 1f) * disp * (clampAboveGround ? 0.25f : 1.0f);
                    // 偶尔叠加锐利偏折拐点（真实空气击穿的梯级先导特征！）
                    if (iter <= 2 && rng.NextDouble() < 0.35) jA *= 1.45f;
                    mid += sideA * jA + sideB * jB;
                    if (clampAboveGround)
                        mid.y = Mathf.Clamp(mid.y, floorY, floorY + 0.26f);
                    next.Add(mid);
                }
                next.Add(cur[cur.Count - 1]);
                cur = next;
                disp *= persistence;
            }
            return cur.ToArray();
        }

        static void AddBolt(
            GameObject parent, string name, Vector3[] pts, float wStart, float wEnd, Color cStart, Color cEnd,
            bool isGround, List<LineRenderer> lines, List<float> baseWidths, List<bool> isGroundList)
        {
            var lr = CreateBoltRenderer(parent, name, pts, wStart, wEnd, cStart, cEnd);
            lines.Add(lr);
            baseWidths.Add(1f);
            isGroundList.Add(isGround);
        }

        static Texture2D GetOrCreateBoltBeamTex()
        {
            if (boltBeamTex == null)
            {
                boltBeamTex = BuildTex01(16, 64, (u, v) =>
                {
                    float d = Mathf.Abs(v * 2f - 1f);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - d), 1.65f);
                    return new Color(1f, 1f, 1f, core);
                }, "VFX3A_SkyBoltBeam", true);
            }
            return boltBeamTex;
        }

        static Material kuiPlasmaBoltMat;
        static LineRenderer CreateBoltRenderer(GameObject parent, string name, Vector3[] pts, float wStart, float wEnd, Color cStart, Color cEnd)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = pts.Length;
            lr.SetPositions(pts);
            lr.startWidth = wStart;
            lr.endWidth = wEnd;
            lr.startColor = cStart;
            lr.endColor = cEnd;
            lr.textureMode = LineTextureMode.Stretch;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 5;
            if (kuiPlasmaBoltMat == null)
                kuiPlasmaBoltMat = CreateUrpAdditiveEnergyMat(GetOrCreateBoltBeamTex(), new Color(2.4f, 3.2f, 5.2f, 1f), "Mat_KuiPlasmaBolt3A");
            lr.sharedMaterial = kuiPlasmaBoltMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        static Vector3[] SmoothBoltCorners(Vector3[] pts, float cut = 0.24f)
        {
            if (pts == null || pts.Length < 3) return pts;
            var res = new List<Vector3>(pts.Length * 2);
            res.Add(pts[0]);
            for (int i = 1; i < pts.Length - 1; i++)
            {
                res.Add(Vector3.Lerp(pts[i], pts[i - 1], cut));
                res.Add(Vector3.Lerp(pts[i], pts[i + 1], cut));
            }
            res.Add(pts[pts.Length - 1]);
            return res.ToArray();
        }

        /// <summary>编辑器离线截图：把整组特效推进到 t 秒的状态（含点光源、天雷三重再击电弧与地面焦裂贴花）。</summary>
        public static void PreviewSimulate(GameObject root, float t)
        {
            if (root == null) return;
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                ps.Simulate(t, false, true, false);
            foreach (var f in root.GetComponentsInChildren<NineHeavenV4ImpactLightFader>(true))
                f.Evaluate(t);
            foreach (var b in root.GetComponentsInChildren<NineHeavenV4LightningBoltFader>(true))
                b.Evaluate(t);
            foreach (var d in root.GetComponentsInChildren<NineHeavenV4GroundDecalFader>(true))
                d.Evaluate(t);
        }

        /// <summary>巨灵神断斧 / 金属撞击：青铜碎片 + 高能火星 + 闪光。</summary>
        public static GameObject SpawnMetalBurst(Vector3 pos, Color accent, bool preview = false)
        {
            if (!Available) return null;
            EnsureMaterials();
            EnsureRockMeshes();
            Color hot = Color.Lerp(accent, Color.white, 0.5f);
            var root = new GameObject("AAA_MetalBurstVfx");
            root.SetActive(false);
            root.transform.position = pos;

            var flash = NewPS(root, "Flash", glowMat, ParticleSystemRenderMode.Billboard, 0, 0.3f);
            var fm = flash.main;
            fm.startLifetime = 0.12f; fm.startSpeed = 0f; fm.startSize = 1.6f; fm.startColor = hot;
            Burst(flash, 1);
            Fade(flash, new[] { (0f, 1f), (1f, 0f) }, Color.white, Color.white);

            var sparks = NewPS(root, "Sparks", sparkMat, ParticleSystemRenderMode.Stretch, 0, 1f);
            var sm = sparks.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(5f, 14f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            sm.startColor = hot;
            sm.gravityModifier = 1.2f;
            Burst(sparks, 46);
            var ssh = sparks.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Sphere; ssh.radius = 0.08f;
            Fade(sparks, new[] { (0f, 1f), (1f, 0f) }, Color.white, new Color(1f, 0.35f, 0.08f));
            var spr = sparks.GetComponent<ParticleSystemRenderer>();
            spr.velocityScale = 0.03f; spr.lengthScale = 1.3f;

            var shards = NewPS(root, "BronzeShards", bronzeMat, ParticleSystemRenderMode.Mesh, 0, 2f);
            var shm = shards.main;
            shm.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
            shm.startSpeed = new ParticleSystem.MinMaxCurve(3f, 8f);
            shm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            shm.startRotation3D = true;
            shm.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            shm.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            shm.gravityModifier = 2f;
            Burst(shards, 12);
            var bsh = shards.shape; bsh.enabled = true; bsh.shapeType = ParticleSystemShapeType.Sphere; bsh.radius = 0.12f;
            var brol = shards.rotationOverLifetime; brol.enabled = true; brol.separateAxes = true;
            brol.x = new ParticleSystem.MinMaxCurve(-12f, 12f); brol.y = new ParticleSystem.MinMaxCurve(-12f, 12f); brol.z = new ParticleSystem.MinMaxCurve(-12f, 12f);
            SizeCurve(shards, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));
            var bpr = shards.GetComponent<ParticleSystemRenderer>();
            bpr.SetMeshes(rockMeshes); bpr.alignment = ParticleSystemRenderSpace.World; bpr.enableGPUInstancing = false;

            root.SetActive(true);
            if (!preview)
            {
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(false);
                root.AddComponent<NineHeavenV4VfxAutoDestroy>().life = 2.5f;
            }
            return root;
        }

        /// <summary>第 3 项 · 按妖怪/天将流派返回死亡烧蚀色板（确保 Shader 烧边与升腾粒子 100% 统一）。</summary>
        public static void ResolveDeathPalette(string charId, out Color hdrEdgeGlow, out Color emberColor, out Color smokeTint, out bool isStone)
        {
            isStone = false;
            if (charId == "02_StoneConstruct")
            {
                // 古道石傀：昆仑青玉符光崩解 + 玄武岩碎石落尘
                hdrEdgeGlow = new Color(0.32f, 2.05f, 2.25f, 1f);
                emberColor  = new Color(0.40f, 0.96f, 1.00f, 1f);
                smokeTint   = new Color(0.28f, 0.31f, 0.32f, 1f);
                isStone     = true;
            }
            else if (charId == "07_Bifang")
            {
                // 业火毕方：焚羽余烬 + 朱雀炽红金芯
                hdrEdgeGlow = new Color(3.15f, 0.80f, 0.14f, 1f);
                emberColor  = new Color(1.00f, 0.46f, 0.12f, 1f);
                smokeTint   = new Color(0.11f, 0.08f, 0.07f, 1f);
            }
            else if (charId == "08_Kui")
            {
                // 夔影雷兽：紫金天雷散形 + 雷暴墨雾
                hdrEdgeGlow = new Color(1.65f, 0.68f, 2.85f, 1f);
                emberColor  = new Color(0.76f, 0.54f, 1.00f, 1f);
                smokeTint   = new Color(0.11f, 0.12f, 0.19f, 1f);
            }
            else if (charId == "01_Julingshen" || charId == "03_CelestialGuard")
            {
                // 巨灵神 / 巡阶天兵：金墨化灵（玄墨升烟 + 鎏金灵屑）
                hdrEdgeGlow = new Color(2.65f, 1.32f, 0.24f, 1f);
                emberColor  = new Color(1.00f, 0.78f, 0.28f, 1f);
                smokeTint   = new Color(0.09f, 0.085f, 0.08f, 1f);
            }
            else
            {
                // 土蝼 / 钦原及其他妖邪：暗铜妖雾散形
                hdrEdgeGlow = new Color(2.25f, 1.12f, 0.28f, 1f);
                emberColor  = new Color(0.95f, 0.72f, 0.30f, 1f);
                smokeTint   = new Color(0.13f, 0.11f, 0.095f, 1f);
            }
        }

        /// <summary>
        /// 第 3 项 · 3A 级独立世界空间死亡消散粒子（与 NineHeavenCharAAA_URP._DeathDissolve 同步）：
        /// 挂于世界根节点，敌怪 Destroy 后仍继续向空中袅袅升腾消散 2.5s+，彻底告别“半截尸体突然闪没”！
        /// </summary>
        public static GameObject SpawnDeathDissolveVfx(Bounds worldBounds, string charId, float dissolveDuration, bool preview = false, int seed = 0)
        {
            if (!Available) return null;
            EnsureMaterials();
            EnsureRockMeshes();
            ResolveDeathPalette(charId, out _, out Color emberCol, out Color smokeTint, out bool isStone);

            float dur = Mathf.Clamp(dissolveDuration, 0.75f, 3.5f);
            Vector3 sz = worldBounds.size;
            float span = Mathf.Clamp(Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z)), 0.9f, 4.6f);
            float S = Mathf.Clamp(span / 1.9f, 0.65f, 2.35f);
            Vector3 boxScale = new Vector3(
                Mathf.Clamp(sz.x * 0.78f, 0.55f, 3.2f),
                Mathf.Clamp(sz.y * 0.62f, 0.32f, 1.6f),
                Mathf.Clamp(sz.z * 0.78f, 0.55f, 3.2f));
            Vector3 origin = new Vector3(worldBounds.center.x, worldBounds.min.y + boxScale.y * 0.52f, worldBounds.center.z);

            var root = new GameObject($"AAA_DeathDissolveVfx_{charId}");
            root.SetActive(false);
            root.transform.position = origin;
            uint baseSeed = seed > 0 ? (uint)seed : (uint)Random.Range(1000, 999999);
            Color hotCol = Color.Lerp(emberCol, Color.white, 0.48f);

            // 1. 玄墨/石尘升腾灵烟（6-Way 翻涌卷烟，层次清晰但不糊屏挡视野！）
            {
                var mat = new Material(smokeMat) { name = $"VfxAAA_DeathSmoke_{charId}" };
                mat.SetColor("_TintColor", isStone ? new Color(0.24f, 0.28f, 0.30f, 1f) : new Color(0.045f, 0.040f, 0.038f, 1f));
                mat.SetColor("_BounceColor", new Color(emberCol.r, emberCol.g, emberCol.b, 0.62f));
                mat.SetFloat("_AlphaGain", isStone ? 0.98f : 0.94f);
                mat.SetFloat("_AlphaPower", 0.92f);
                mat.SetFloat("_SoftFade", 0.45f);

                var ps = NewPS(root, "Death_InkAshSmoke", mat, ParticleSystemRenderMode.Billboard, baseSeed + 1, dur * 0.96f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(dur * 0.72f, dur * 1.22f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.14f * S, 0.48f * S);
                main.startSize = new ParticleSystem.MinMaxCurve(0.58f * S, 1.18f * S);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = new Color(1f, 1f, 1f, 0.78f);
                main.maxParticles = 80;
                var em = ps.emission;
                em.rateOverTime = Mathf.RoundToInt(22f * Mathf.Sqrt(S));
                em.SetBursts(new[] { new ParticleSystem.Burst(0.05f, (short)Mathf.RoundToInt(9f * S)) });
                var sh = ps.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = boxScale;
                VelocityY(ps, isStone ? 0.42f * S : 0.78f * S, isStone ? 1.05f * S : 1.95f * S);
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.7f, 0.7f);
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.48f, 0f, 1.8f), new Keyframe(0.38f, 1.08f), new Keyframe(1f, 1.95f)));
                Fade(ps, new[] { (0f, 0f), (0.16f, 0.76f), (0.62f, 0.42f), (1f, 0f) }, Color.white, new Color(0.68f, 0.68f, 0.68f));
                Noise(ps, 0.52f * S, 0.85f);
                Flipbook(ps, 8, 8);
                ps.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);
            }

            // 2. 螺旋升腾灵蕴金屑 / 青玉符火 / 凤火余烬（锐利细芒，随热流卷曲扶摇而上！）
            {
                var ps = NewPS(root, "Death_SpiritEmbers", sparkMat, ParticleSystemRenderMode.Stretch, baseSeed + 2, dur * 0.96f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.65f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f * S, 0.85f * S);
                main.startSize = new ParticleSystem.MinMaxCurve(0.022f * Mathf.Sqrt(S), 0.058f * Mathf.Sqrt(S));
                main.startColor = new ParticleSystem.MinMaxGradient(hotCol, emberCol);
                main.gravityModifier = -0.14f;
                main.maxParticles = 240;
                var em = ps.emission;
                em.rateOverTime = Mathf.RoundToInt(65f * S);
                em.SetBursts(new[] { new ParticleSystem.Burst(0.06f, (short)Mathf.RoundToInt(22f * S)) });
                var sh = ps.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = boxScale;
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;
                vel.x = new ParticleSystem.MinMaxCurve(-0.22f * S, 0.22f * S);
                vel.y = new ParticleSystem.MinMaxCurve(0.75f * S, 2.25f * S);
                vel.z = new ParticleSystem.MinMaxCurve(-0.22f * S, 0.22f * S);
                vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.orbitalY = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
                vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.25f, 1.05f), new Keyframe(1f, 0.08f)));
                Fade(ps, new[] { (0f, 0.1f), (0.14f, 1f), (0.68f, 0.72f), (1f, 0f) }, hotCol, emberCol * 0.45f);
                Noise(ps, 0.78f * S, 1.35f);
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.velocityScale = 0.048f;
                pr.lengthScale = 1.65f;
            }

            // 3. 实体焦黑灰烬碎屑（随热烟翻滚上升的黑炭灰片，让消散自带黑神话式物理厚重感！）
            {
                var ps = NewPS(root, "Death_CharFlakes", rockDarkMat, ParticleSystemRenderMode.Mesh, baseSeed + 3, dur * 0.90f);
                var main = ps.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.55f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f * S, 0.55f * S);
                main.startSize = new ParticleSystem.MinMaxCurve(0.018f * Mathf.Sqrt(S), 0.048f * Mathf.Sqrt(S));
                main.startRotation3D = true;
                main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                main.gravityModifier = isStone ? 0.65f : -0.08f;
                main.maxParticles = 96;
                var em = ps.emission;
                em.rateOverTime = Mathf.RoundToInt((isStone ? 32f : 26f) * S);
                var sh = ps.shape;
                sh.enabled = true;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = boxScale * 0.92f;
                if (!isStone) VelocityY(ps, 0.45f * S, 1.35f * S);
                var rot = ps.rotationOverLifetime;
                rot.enabled = true;
                rot.x = new ParticleSystem.MinMaxCurve(-3.5f, 3.5f);
                rot.y = new ParticleSystem.MinMaxCurve(-3.5f, 3.5f);
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.9f), new Keyframe(0.7f, 0.72f), new Keyframe(1f, 0f)));
                Noise(ps, 0.55f * S, 1.1f);
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                pr.SetMeshes(rockMeshes);
                pr.alignment = ParticleSystemRenderSpace.World;
                pr.enableGPUInstancing = false;
            }

            // 4. 克制化灵地面余晖点光（抬高高度防地面硬镜面光斑，并在消散至 78% 时彻底自然熄灭！）
            {
                var lgo = new GameObject("Death_SoulLight");
                lgo.transform.SetParent(root.transform, false);
                lgo.transform.localPosition = new Vector3(0f, 1.15f * S, 0f);
                var lt = lgo.AddComponent<Light>();
                lt.type = LightType.Point;
                lt.color = emberCol;
                lt.range = 4.6f * S;
                lt.intensity = 1.25f * Mathf.Sqrt(S);
                lt.shadows = LightShadows.None;
                var lf = lgo.AddComponent<NineHeavenV4ImpactLightFader>();
                lf.peak = lt.intensity;
                lf.duration = dur * 0.58f;
            }

            root.SetActive(true);
            if (!preview)
            {
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true)) ps.Play(false);
                root.AddComponent<NineHeavenV4VfxAutoDestroy>().life = dur + 2.8f;
            }
            return root;
        }

        /// <summary>Boss 踏地尘：常驻对象池 + Emit，零 GC 零实例化。</summary>
        public static void EmitFootDust(Vector3 pos, float scale)
        {
            if (!Application.isPlaying || !Available) return;
            EnsureMaterials();
            if (footDustPool == null)
            {
                var go = new GameObject("AAA_FootDustPool");
                Object.DontDestroyOnLoad(go);
                go.SetActive(false);
                var ps = NewPS(go, "FootDust", hazeMat, ParticleSystemRenderMode.Billboard, 0, 1f);
                var main = ps.main;
                main.loop = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.maxParticles = 128;
                var em = ps.emission; em.enabled = false;
                VelocityY(ps, 0.15f, 0.45f);
                var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 0.2f; lv.dampen = 0.2f;
                SizeCurve(ps, new AnimationCurve(new Keyframe(0f, 0.5f, 0f, 2f), new Keyframe(1f, 1.5f)));
                Fade(ps, new[] { (0f, 0f), (0.1f, 0.6f), (1f, 0f) }, Color.white, Color.white);
                Flipbook(ps, 8, 8);
                ps.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);
                go.SetActive(true);
                ps.Play();
                footDustPool = ps;
            }
            var ep = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < 3; i++)
            {
                Vector2 rnd = Random.insideUnitCircle * 0.25f * scale;
                ep.position = pos + new Vector3(rnd.x, 0.1f, rnd.y);
                ep.velocity = new Vector3(rnd.x * 3f, 0.2f, rnd.y * 3f);
                ep.startSize = Random.Range(0.55f, 0.9f) * scale;
                ep.startColor = new Color(0.95f, 0.92f, 0.88f, 0.75f);
                footDustPool.Emit(ep, 1);
            }
        }

        // =====================================================================
        // 巨灵神终局 Boss 专属黑神话级 3A 战斗特效集群（6 大招牌神技 VFX）
        // =====================================================================
        static Mesh cachedCrescentMesh;
        static Mesh cachedHaloMesh;
        static Mesh cachedPhantomAxeMesh;
        static Mesh cachedQuadMesh;

        static Mesh BuildQuadMesh()
        {
            if (cachedQuadMesh != null) return cachedQuadMesh;
            var m = new Mesh { name = "VFX3A_UnitQuad" };
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) };
            m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals(); m.RecalculateBounds();
            cachedQuadMesh = m;
            return m;
        }

        static Mesh[] cachedBasaltVariants = new Mesh[3];
        static Mesh cachedTempleBellMesh;
        static Mesh cachedThinGoldRingMesh;
        static Mesh cachedRealAxeMesh;
        static Material cachedRealAxeMat;
        static Shader cachedBossEnergyShader;

        static Shader BossEnergyShader => cachedBossEnergyShader != null
            ? cachedBossEnergyShader
            : (cachedBossEnergyShader = Shader.Find("Zaomeng/NineHeaven/BossEnergy3A_URP") ?? VfxShader);

        static Texture2D LoadVfx3ATex(string name)
        {
            return Resources.Load<Texture2D>(Night4VfxRoot + name)
                ?? Resources.Load<Texture2D>(TexRoot + name);
        }

        static Material CreateBossEnergyMat(int mode, Texture mainTex, Color coreCol, Color midCol, Color edgeCol,
            Vector4 scroll, float distortAmp, float fresnelPow, float alphaGain, float erode, bool additive, string name)
        {
            var m = new Material(BossEnergyShader) { name = name };
            if (m.HasProperty("_Mode")) m.SetFloat("_Mode", mode);
            if (m.HasProperty("_MainTex") && mainTex != null) m.SetTexture("_MainTex", mainTex);
            var noise = LoadVfx3ATex("VFX3A_PlasmaArc_Noise") ?? NoiseTex;
            if (m.HasProperty("_NoiseTex") && noise != null) m.SetTexture("_NoiseTex", noise);
            if (m.HasProperty("_CoreColor")) m.SetColor("_CoreColor", coreCol);
            if (m.HasProperty("_MidColor")) m.SetColor("_MidColor", midCol);
            if (m.HasProperty("_EdgeColor")) m.SetColor("_EdgeColor", edgeCol);
            if (m.HasProperty("_ScrollSpeed")) m.SetVector("_ScrollSpeed", scroll);
            if (m.HasProperty("_DistortAmp")) m.SetFloat("_DistortAmp", distortAmp);
            if (m.HasProperty("_FresnelPower")) m.SetFloat("_FresnelPower", fresnelPow);
            if (m.HasProperty("_AlphaGain")) m.SetFloat("_AlphaGain", alphaGain);
            if (m.HasProperty("_Erode")) m.SetFloat("_Erode", erode);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.renderQueue = additive ? 3016 : 3014;
            return m;
        }

        static Material CreateBasaltCragMat()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? VfxShader) { name = "Mat_EarthShatterBasalt3A" };
            var nrm = LoadVfx3ATex("VFX3A_BasaltCrag_normal");
            var em  = LoadVfx3ATex("VFX3A_BasaltCrag_emission");
            // 黑神话重山玄武岩主调：纯正哑光风化玄灰岩面 + 仅裂隙深处透出克制暗琥珀余温（绝不使用带大面积亮红熔岩斑块的反光贴图！）
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.24f, 0.225f, 0.205f, 1f));
            if (nrm != null && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", nrm); m.SetFloat("_BumpScale", 1.55f); m.EnableKeyword("_NORMALMAP"); }
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.06f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.22f);
            if (em != null && m.HasProperty("_EmissionMap"))
            {
                m.SetTexture("_EmissionMap", em);
                m.SetColor("_EmissionColor", new Color(0.32f, 0.11f, 0.025f, 1f));
                m.EnableKeyword("_EMISSION");
            }
            return m;
        }

        static Mesh GetOrBuildBasaltSpireMesh() => GetOrBuildBasaltSpireMeshVariant(0);

        static Mesh GetOrBuildBasaltSpireMeshVariant(int variant)
        {
            int vi = ((variant % 3) + 3) % 3;
            if (cachedBasaltVariants[vi] != null) return cachedBasaltVariants[vi];
            // 3 套截然不同的崩裂玄武岩断层巨岩（0=斜劈巨石板 / 1=双峰崩裂锋岩 / 2=断头阶梯玄武岩柱，彻底根除复制粘贴尖锥感！）
            var vList = new List<Vector3>(360);
            var uvList = new List<Vector2>(360);
            var tList = new List<int>(720);
            int sides = vi == 0 ? 9 : (vi == 1 ? 11 : 8);
            float[] hs = vi == 2
                ? new[] { 0.0f, 0.22f, 0.48f, 0.72f, 0.90f, 0.96f }
                : new[] { 0.0f, 0.16f, 0.38f, 0.62f, 0.84f, 1.0f };
            float[] rads = vi == 0
                ? new[] { 0.62f, 0.56f, 0.44f, 0.32f, 0.18f, 0.04f }
                : (vi == 1
                    ? new[] { 0.52f, 0.49f, 0.36f, 0.28f, 0.16f, 0.02f }
                    : new[] { 0.68f, 0.60f, 0.54f, 0.44f, 0.34f, 0.18f });
            float[] tws = vi == 0
                ? new[] { 0.0f, 0.22f, -0.14f, 0.16f, -0.08f, 0.0f }
                : (vi == 1
                    ? new[] { 0.12f, -0.18f, 0.26f, -0.15f, 0.10f, 0.0f }
                    : new[] { -0.10f, 0.08f, -0.12f, 0.06f, -0.04f, 0.0f });
            float aspectX = vi == 0 ? 1.38f : (vi == 1 ? 0.88f : 1.15f);
            float aspectZ = vi == 0 ? 0.76f : (vi == 1 ? 1.24f : 0.92f);
            float leanX   = vi == 0 ? 0.22f : (vi == 1 ? -0.18f : 0.08f);
            var rng = new System.Random(409 + vi * 173);
            var rings = new Vector3[hs.Length][];
            for (int r = 0; r < hs.Length; r++)
            {
                rings[r] = new Vector3[sides];
                float shearX = hs[r] * leanX;
                for (int s = 0; s < sides; s++)
                {
                    float ang = s * Mathf.PI * 2f / sides + tws[r];
                    float ridge = (s % 3 == 0) ? 1.24f : ((s % 2 == 0) ? 0.96f : 0.72f);
                    float j = (r == hs.Length - 1) ? 0.65f : (ridge * (0.78f + (float)rng.NextDouble() * 0.42f));
                    float rad = rads[r] * j;
                    float yOff = (r == hs.Length - 1) ? (((s % 2 == 0) ? 0.04f : -0.06f) * (vi == 2 ? 1.2f : 0.6f)) : 0f;
                    rings[r][s] = new Vector3(Mathf.Cos(ang) * rad * aspectX + shearX, hs[r] + yOff, Mathf.Sin(ang) * rad * aspectZ);
                }
            }
            void AddTri(Vector3 a, Vector2 ua, Vector3 b, Vector2 ub, Vector3 c, Vector2 uc)
            {
                int k = vList.Count;
                vList.Add(a); vList.Add(b); vList.Add(c);
                uvList.Add(ua); uvList.Add(ub); uvList.Add(uc);
                tList.Add(k); tList.Add(k + 1); tList.Add(k + 2);
            }
            for (int r = 0; r < hs.Length - 1; r++)
            {
                float v0 = hs[r], v1 = hs[r + 1];
                for (int s = 0; s < sides; s++)
                {
                    int ns = (s + 1) % sides;
                    float u0 = s / (float)sides, u1 = (s + 1) / (float)sides;
                    Vector3 a = rings[r][s], b = rings[r][ns], c = rings[r + 1][ns], d = rings[r + 1][s];
                    AddTri(a, new Vector2(u0, v0), c, new Vector2(u1, v1), b, new Vector2(u1, v0));
                    AddTri(a, new Vector2(u0, v0), d, new Vector2(u0, v1), c, new Vector2(u1, v1));
                }
            }
            // Fractured oblique top cap (so blunt stepped monoliths are watertight broken basalt!)
            Vector3 topCenter = Vector3.zero;
            for (int s = 0; s < sides; s++) topCenter += rings[hs.Length - 1][s];
            topCenter /= sides;
            topCenter.y += (vi == 2 ? 0.02f : 0.09f);
            for (int s = 0; s < sides; s++)
            {
                int ns = (s + 1) % sides;
                AddTri(rings[hs.Length - 1][s], new Vector2(0.4f, 0.95f), topCenter, new Vector2(0.5f, 1.0f), rings[hs.Length - 1][ns], new Vector2(0.6f, 0.95f));
            }
            var m = new Mesh { name = $"VFX3A_BasaltMonolithVar{vi}" };
            m.SetVertices(vList); m.SetUVs(0, uvList); m.SetTriangles(tList, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            cachedBasaltVariants[vi] = m;
            return m;
        }

        static Mesh GetOrBuildTempleBellDomeMesh()
        {
            if (cachedTempleBellMesh != null) return cachedTempleBellMesh;
            // 精雕古制佛道大钟穹顶（40径向 x 24高度环：莲瓣外撇钟口 -> 宽厚钟肩 -> 圆隆半球钟冠，绝无尖锥！）
            const int segU = 40, segV = 24;
            var verts = new Vector3[(segU + 1) * (segV + 1)];
            var uvs   = new Vector2[(segU + 1) * (segV + 1)];
            var tris  = new int[segU * segV * 6];
            for (int iv = 0; iv <= segV; iv++)
            {
                float tv = iv / (float)segV; // 0 = base flared lotus rim, 1 = broad hemispherical dome crown
                float rad, y;
                if (tv <= 0.72f)
                {
                    float u = tv / 0.72f;
                    // Authentic ancient Chinese temple bell body: wide flared lotus lip -> gentle waist -> broad shoulder
                    float flare = Mathf.Pow(1f - u, 2.8f) * 0.24f;
                    rad = (1.06f - 0.20f * u + flare) * 1.88f;
                    y = -1.70f + u * 2.95f;
                }
                else
                {
                    float d = (tv - 0.72f) / 0.28f;
                    float crownAng = d * (Mathf.PI * 0.492f);
                    // Broad rounded hemispherical bell crown (classic 金钟罩 silhouette!)
                    rad = Mathf.Max(0.03f, 1.62f * Mathf.Cos(crownAng));
                    y = 1.25f + 1.05f * Mathf.Sin(crownAng);
                }
                for (int iu = 0; iu <= segU; iu++)
                {
                    float tu = iu / (float)segU;
                    float ang = tu * Mathf.PI * 2f;
                    // Subtle 8-petal lotus bell-lip wave at bottom rim
                    float petal = Mathf.Sin(ang * 8f) * 0.07f * Mathf.Pow(1f - tv, 3.2f);
                    int idx = iv * (segU + 1) + iu;
                    verts[idx] = new Vector3(Mathf.Cos(ang) * rad, y + petal, Mathf.Sin(ang) * rad);
                    uvs[idx]   = new Vector2(tu, tv);
                }
            }
            int ti = 0;
            for (int iv = 0; iv < segV; iv++)
            {
                for (int iu = 0; iu < segU; iu++)
                {
                    int a = iv * (segU + 1) + iu;
                    int b = a + 1;
                    int c = a + (segU + 1);
                    int d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }
            var m = new Mesh { name = "VFX3A_GoldenTempleBellDome" };
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            cachedTempleBellMesh = m;
            return m;
        }

        static Mesh GetOrBuildThinGoldRingMesh()
        {
            if (cachedThinGoldRingMesh != null) return cachedThinGoldRingMesh;
            var vList = new List<Vector3>(384);
            var nList = new List<Vector3>(384);
            var tList = new List<int>(768);
            const int maj = 40, min = 8;
            float R = 1.0f, rTube = 0.036f;
            for (int i = 0; i < maj; i++)
            {
                float a0 = i * Mathf.PI * 2f / maj;
                Vector3 c0 = new Vector3(Mathf.Cos(a0) * R, 0f, Mathf.Sin(a0) * R);
                Vector3 rad = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                for (int j = 0; j < min; j++)
                {
                    float b0 = j * Mathf.PI * 2f / min;
                    Vector3 n = rad * Mathf.Cos(b0) + Vector3.up * Mathf.Sin(b0);
                    vList.Add(c0 + n * rTube);
                    nList.Add(n);
                }
            }
            for (int i = 0; i < maj; i++)
            {
                int ni = (i + 1) % maj;
                for (int j = 0; j < min; j++)
                {
                    int nj = (j + 1) % min;
                    int a = i * min + j, b = ni * min + j, c = ni * min + nj, d = i * min + nj;
                    tList.Add(a); tList.Add(b); tList.Add(c);
                    tList.Add(a); tList.Add(c); tList.Add(d);
                }
            }
            var m = new Mesh { name = "VFX3A_ThinGoldEnergyRing" };
            m.SetVertices(vList); m.SetNormals(nList); m.SetTriangles(tList, 0);
            m.RecalculateBounds();
            cachedThinGoldRingMesh = m;
            return m;
        }

        static Mesh FindRealXuanhuaAxeMesh(Transform host)
        {
            if (host != null)
            {
                foreach (var mf in host.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf != null && mf.sharedMesh != null && mf.name.IndexOf("XuanhuaAxe", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        cachedRealAxeMesh = mf.sharedMesh;
                        var mr = mf.GetComponent<MeshRenderer>();
                        if (mr != null && mr.sharedMaterial != null) cachedRealAxeMat = mr.sharedMaterial;
                        return cachedRealAxeMesh;
                    }
                }
            }
            return cachedRealAxeMesh;
        }

        static Material FindRealXuanhuaAxeMaterial(Transform host)
        {
            if (cachedRealAxeMat == null) FindRealXuanhuaAxeMesh(host);
            return cachedRealAxeMat ?? Resources.Load<Material>("NineHeavenV4/Materials/W01_XuanhuaAxe_PBR");
        }

        static Mesh GetOrBuildCrescentMesh()
        {
            if (cachedCrescentMesh != null) return cachedCrescentMesh;
            // 黑神话风 3D 弧卷水墨罡风刃（带立体上翘弧脊与后掠风裙，任何平视视角均呈灵动弯月挥砍弧线，彻底杜绝直尺光剑条感！）
            const int segs = 32;
            var verts = new Vector3[(segs + 1) * 3];
            var uvs   = new Vector2[(segs + 1) * 3];
            var cols  = new Color[(segs + 1) * 3];
            var tris  = new int[segs * 24];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float ang = Mathf.Lerp(-82f, 82f, t) * Mathf.Deg2Rad;
                float env = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI));
                float rOuter = 2.15f;
                float rMid   = 2.15f - 0.42f * Mathf.Pow(env, 0.62f);
                float rInner = 2.15f - 1.38f * Mathf.Pow(env, 0.70f);
                float sx = Mathf.Sin(ang), cz = Mathf.Cos(ang);
                // 立体上拱中脊 + 翼尖自然回卷 + 拖尾下压风幕，令平视视角也清晰呈现弯月气旋体积！
                float tipLift = (1f - env) * 0.22f;
                float crestY  = 0.42f * env;
                verts[i * 3]     = new Vector3(sx * rOuter,  0.10f * env + tipLift, cz * rOuter - 1.05f);
                verts[i * 3 + 1] = new Vector3(sx * rMid,    crestY + tipLift * 0.5f, cz * rMid   - 1.05f);
                verts[i * 3 + 2] = new Vector3(sx * rInner, -0.22f * env,           cz * rInner - 1.05f);
                uvs[i * 3]       = new Vector2(t, 0.92f);
                uvs[i * 3 + 1]   = new Vector2(t, 0.54f);
                uvs[i * 3 + 2]   = new Vector2(t, 0.06f);
                cols[i * 3]      = new Color(1.0f, 0.92f, 0.68f, env);
                cols[i * 3 + 1]  = new Color(1.0f, 0.56f, 0.14f, env * 0.88f);
                cols[i * 3 + 2]  = new Color(0.65f, 0.18f, 0.04f, env * 0.12f);
            }
            int ti = 0;
            for (int i = 0; i < segs; i++)
            {
                int a0 = i * 3, b0 = a0 + 1, c0 = a0 + 2;
                int a1 = a0 + 3, b1 = a0 + 4, c1 = a0 + 5;
                // Band 1 (outer->mid) double-sided
                tris[ti++] = a0; tris[ti++] = a1; tris[ti++] = b0;
                tris[ti++] = b0; tris[ti++] = a1; tris[ti++] = b1;
                tris[ti++] = a0; tris[ti++] = b0; tris[ti++] = a1;
                tris[ti++] = b0; tris[ti++] = b1; tris[ti++] = a1;
                // Band 2 (mid->inner) double-sided
                tris[ti++] = b0; tris[ti++] = b1; tris[ti++] = c0;
                tris[ti++] = c0; tris[ti++] = b1; tris[ti++] = c1;
                tris[ti++] = b0; tris[ti++] = c0; tris[ti++] = b1;
                tris[ti++] = c0; tris[ti++] = c1; tris[ti++] = b1;
            }
            var m = new Mesh { name = "VFX3A_GoldenCrescentBlade" };
            m.vertices = verts; m.uv = uvs; m.colors = cols; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds();
            cachedCrescentMesh = m;
            return m;
        }

        static Mesh GetOrBuildCelestialHaloMesh()
        {
            if (cachedHaloMesh != null) return cachedHaloMesh;
            // 精雕金轮神环：外环（32段圆环）+ 12道辐射烈焰神芒尖刺（类黑神话金身法相背轮！）
            var vList = new List<Vector3>(512);
            var nList = new List<Vector3>(512);
            var tList = new List<int>(1024);
            const int maj = 36, min = 8;
            float R = 1.42f, rTube = 0.055f;
            for (int i = 0; i < maj; i++)
            {
                float a0 = i * Mathf.PI * 2f / maj;
                Vector3 c0 = new Vector3(Mathf.Cos(a0) * R, Mathf.Sin(a0) * R, 0f);
                Vector3 rad = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
                for (int j = 0; j < min; j++)
                {
                    float b0 = j * Mathf.PI * 2f / min;
                    Vector3 n = rad * Mathf.Cos(b0) + Vector3.forward * Mathf.Sin(b0);
                    vList.Add(c0 + n * rTube);
                    nList.Add(n);
                }
            }
            for (int i = 0; i < maj; i++)
            {
                int ni = (i + 1) % maj;
                for (int j = 0; j < min; j++)
                {
                    int nj = (j + 1) % min;
                    int a = i * min + j, b = ni * min + j, c = ni * min + nj, d = i * min + nj;
                    tList.Add(a); tList.Add(b); tList.Add(c);
                    tList.Add(a); tList.Add(c); tList.Add(d);
                }
            }
            // 12 道径向金芒神刺
            for (int s = 0; s < 12; s++)
            {
                float ang = s * Mathf.PI * 2f / 12f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f);
                Vector3 tan = new Vector3(-dir.y, dir.x, 0f);
                float len = (s % 2 == 0) ? 0.44f : 0.28f;
                int baseIdx = vList.Count;
                Vector3 pBase = dir * (R + 0.03f);
                vList.Add(pBase - tan * 0.06f); nList.Add(Vector3.back);
                vList.Add(pBase + tan * 0.06f); nList.Add(Vector3.back);
                vList.Add(pBase + Vector3.forward * 0.03f); nList.Add(Vector3.forward);
                vList.Add(pBase - Vector3.forward * 0.03f); nList.Add(Vector3.back);
                vList.Add(dir * (R + len)); nList.Add(dir);
                int tip = baseIdx + 4;
                tList.Add(baseIdx); tList.Add(baseIdx + 2); tList.Add(tip);
                tList.Add(baseIdx + 2); tList.Add(baseIdx + 1); tList.Add(tip);
                tList.Add(baseIdx + 1); tList.Add(baseIdx + 3); tList.Add(tip);
                tList.Add(baseIdx + 3); tList.Add(baseIdx); tList.Add(tip);
            }
            var m = new Mesh { name = "VFX3A_CelestialHaloRing" };
            m.SetVertices(vList); m.SetNormals(nList); m.SetTriangles(tList, 0);
            m.RecalculateBounds();
            cachedHaloMesh = m;
            return m;
        }

        static Mesh GetOrBuildPhantomAxeMesh()
        {
            if (cachedPhantomAxeMesh != null) return cachedPhantomAxeMesh;
            // 精雕金光幻化宣花板斧轮廓（长柄+双翼月牙巨刃+顶枪尖）
            var vList = new List<Vector3>(128);
            var tList = new List<int>(256);
            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int k = vList.Count;
                vList.Add(a); vList.Add(b); vList.Add(c); vList.Add(d);
                tList.Add(k); tList.Add(k + 1); tList.Add(k + 2);
                tList.Add(k); tList.Add(k + 2); tList.Add(k + 3);
                tList.Add(k); tList.Add(k + 2); tList.Add(k + 1);
                tList.Add(k); tList.Add(k + 3); tList.Add(k + 2);
            }
            // Shaft
            AddQuad(new Vector3(-0.04f, -0.85f, 0f), new Vector3(0.04f, -0.85f, 0f), new Vector3(0.04f, 0.92f, 0f), new Vector3(-0.04f, 0.92f, 0f));
            AddQuad(new Vector3(0f, -0.85f, -0.04f), new Vector3(0f, -0.85f, 0.04f), new Vector3(0f, 0.92f, 0.04f), new Vector3(0f, 0.92f, -0.04f));
            // Spear finial
            AddQuad(new Vector3(-0.08f, 0.85f, 0f), new Vector3(0.08f, 0.85f, 0f), new Vector3(0f, 1.28f, 0f), new Vector3(0f, 1.28f, 0f));
            // Crescent main axe blade (left side) + rear phoenix spike (right side)
            const int bSeg = 8;
            for (int i = 0; i < bSeg; i++)
            {
                float a0 = Mathf.Lerp(-55f, 55f, i / (float)bSeg) * Mathf.Deg2Rad;
                float a1 = Mathf.Lerp(-55f, 55f, (i + 1) / (float)bSeg) * Mathf.Deg2Rad;
                Vector3 p0i = new Vector3(-0.08f, 0.45f + Mathf.Sin(a0) * 0.24f, 0f);
                Vector3 p1i = new Vector3(-0.08f, 0.45f + Mathf.Sin(a1) * 0.24f, 0f);
                Vector3 p0o = new Vector3(-0.66f * Mathf.Cos(a0), 0.45f + Mathf.Sin(a0) * 0.56f, 0f);
                Vector3 p1o = new Vector3(-0.66f * Mathf.Cos(a1), 0.45f + Mathf.Sin(a1) * 0.56f, 0f);
                AddQuad(p0i, p1i, p1o, p0o);
            }
            AddQuad(new Vector3(0.06f, 0.56f, 0f), new Vector3(0.06f, 0.34f, 0f), new Vector3(0.42f, 0.42f, 0f), new Vector3(0.46f, 0.50f, 0f));

            var m = new Mesh { name = "VFX3A_PhantomXuanhuaAxe" };
            m.SetVertices(vList); m.SetTriangles(tList, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            cachedPhantomAxeMesh = m;
            return m;
        }

        static Material CreateUrpAlphaEnergyMat(Texture tex, Color tintColor, string name)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? VfxShader;
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseMap") && tex != null) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tintColor);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tintColor);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f); // AlphaBlend
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3013;
            return m;
        }

        static Material CreateUrpAdditiveEnergyMat(Texture tex, Color hdrColor, string name)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? VfxShader;
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseMap") && tex != null) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", hdrColor);
            if (m.HasProperty("_Color")) m.SetColor("_Color", hdrColor);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f); // Additive
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_BLENDMODE_ADD");
            m.renderQueue = 3015;
            return m;
        }

        /// <summary>1) 巨灵神 3A「罡风裂云金月斧波」：暗墨气旋尾幕 + 熔金飞白锋丝 + 平滑脱刃淡入淡出 + 随行动态火光照明！</summary>
        public static GameObject SpawnGoldenCrescentWave(
            Vector3 origin, Vector3 dir, GameObject owner, float speed = 20f, float damage = 22f, float scale = 1.0f, bool preview = false, float rollDeg = -18f)
        {
            if (!Available) return null;
            EnsureMaterials();
            var root = new GameObject("AAA_Julingshen_GoldenCrescentWave");
            root.transform.position = origin;
            Vector3 d = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            root.transform.rotation = Quaternion.LookRotation(d, Vector3.up) * Quaternion.Euler(0f, 0f, rollDeg);
            root.transform.localScale = Vector3.one * Mathf.Clamp(scale, 0.6f, 2.2f);

            var fireSlashTex = LoadVfx3ATex("VFX3A_FireArcSlash_1K") ?? EdgeTex;
            // 1) 主暗墨裂风弧幕（AlphaBlend 柔边烟墨风裙，先立住空气破风体积感，避免生硬黑带）
            var wakeGo = new GameObject("CrescentInkWindWake");
            wakeGo.transform.SetParent(root.transform, false);
            wakeGo.transform.localPosition = new Vector3(0f, -0.02f, -0.20f);
            wakeGo.transform.localScale = new Vector3(1.16f, 1.25f, 1.38f);
            wakeGo.AddComponent<MeshFilter>().sharedMesh = GetOrBuildCrescentMesh();
            var wmr = wakeGo.AddComponent<MeshRenderer>();
            wmr.sharedMaterial = CreateBossEnergyMat(0, fireSlashTex,
                new Color(0.68f, 0.28f, 0.06f, 1f),
                new Color(0.20f, 0.09f, 0.035f, 1f),
                new Color(0.04f, 0.032f, 0.028f, 1f),
                new Vector4(-0.42f, -2.1f, -0.35f, -1.55f), 0.26f, 2.0f, 0.78f, 0.22f, additive: false, "Mat_CrescentInkWake3A");
            wmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 2) 古锻金琥珀书法罡风弧刃（宽润流金锋芒 -> 暖琥珀拉丝，非细红铁丝也非惨白光剑！）
            var mf = root.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrBuildCrescentMesh();
            var mr = root.AddComponent<MeshRenderer>();
            mr.sharedMaterial = CreateBossEnergyMat(0, fireSlashTex,
                new Color(2.95f, 1.88f, 0.68f, 1f),
                new Color(1.75f, 0.62f, 0.09f, 1f),
                new Color(0.36f, 0.09f, 0.015f, 1f),
                new Vector4(0.32f, -1.85f, 0.45f, -1.35f), 0.20f, 2.0f, 1.05f, 0.16f, additive: true, "Mat_CrescentCurlFlame3A");
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 3) 随刃飞掠的动态暖烬点光源（真正照亮沿途石板与悟空衣甲，彻底融进场景光影！）
            var lgo = new GameObject("WaveEmberLight");
            lgo.transform.SetParent(root.transform, false);
            lgo.transform.localPosition = new Vector3(0f, 0.35f, 0.25f);
            var wlt = lgo.AddComponent<Light>();
            wlt.type = LightType.Point;
            wlt.color = new Color(1.0f, 0.58f, 0.20f, 1f);
            wlt.intensity = 4.6f;
            wlt.range = 9.0f;
            wlt.shadows = LightShadows.None;

            // 4) 连续破风暖雾气流（取代零散浮空红火贴片，形成连贯丝滑的黑神话罡风雾浪！）
            var firePs = NewPS(root, "WaveVolumetricFire", bladeMistMat, ParticleSystemRenderMode.Billboard, 810, 1.6f);
            Flipbook(firePs, 8, 8);
            var fm = firePs.main;
            fm.loop = true; fm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.54f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.3f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.38f);
            fm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            fm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.72f, 0.42f, 0.34f), new Color(0.55f, 0.42f, 0.32f, 0.24f));
            var fem = firePs.emission; fem.rateOverTime = 42f;
            var fsh = firePs.shape; fsh.enabled = true; fsh.shapeType = ParticleSystemShapeType.Box; fsh.scale = new Vector3(3.2f, 0.20f, 0.40f);
            SizeCurve(firePs, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 2.4f), new Keyframe(0.45f, 1.0f), new Keyframe(1f, 1.48f)));
            Fade(firePs, new[] { (0f, 0f), (0.18f, 0.34f), (0.65f, 0.16f), (1f, 0f) }, new Color(1.0f, 0.82f, 0.52f), new Color(0.42f, 0.36f, 0.32f));
            Noise(firePs, 0.35f, 1.2f);
            firePs.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            // 5) 暗焦墨烟气浪（柔和裹挟刀气尾部，建立深沉大气透视）
            var smokePs = NewPS(root, "WaveInkSmoke", pyroBlackSmokeMat, ParticleSystemRenderMode.Billboard, 812, 1.6f);
            Flipbook(smokePs, 8, 8);
            var skm = smokePs.main;
            skm.loop = true; skm.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.72f);
            skm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
            skm.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.45f);
            skm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            skm.startColor = new Color(0.14f, 0.11f, 0.10f, 0.56f);
            var skem = smokePs.emission; skem.rateOverTime = 24f;
            var sksh = smokePs.shape; sksh.enabled = true; sksh.shapeType = ParticleSystemShapeType.Box; sksh.scale = new Vector3(3.3f, 0.24f, 0.55f);
            SizeCurve(smokePs, new AnimationCurve(new Keyframe(0f, 0.55f, 0f, 2.0f), new Keyframe(0.5f, 1.05f), new Keyframe(1f, 1.55f)));
            Fade(smokePs, new[] { (0f, 0f), (0.18f, 0.52f), (0.68f, 0.24f), (1f, 0f) }, Color.white, new Color(0.4f, 0.38f, 0.38f));
            Noise(smokePs, 0.40f, 1.1f);
            smokePs.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            var sparks = NewPS(root, "WaveSparks", sparkMat, ParticleSystemRenderMode.Stretch, 811, 1.4f);
            var sm = sparks.main;
            sm.loop = true; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.44f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.4f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.86f, 0.42f, 0.95f), new Color(1.0f, 0.38f, 0.06f, 0.85f));
            var sem = sparks.emission; sem.rateOverTime = 72f;
            var ssh = sparks.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Box; ssh.scale = new Vector3(3.5f, 0.28f, 0.55f);
            Fade(sparks, new[] { (0f, 0f), (0.15f, 0.95f), (0.70f, 0.55f), (1f, 0f) }, new Color(1.0f, 0.92f, 0.62f), new Color(0.95f, 0.25f, 0.04f));
            var spr = sparks.GetComponent<ParticleSystemRenderer>();
            spr.velocityScale = 0.045f; spr.lengthScale = 1.6f;

            var mover = root.AddComponent<NineHeavenV4CrescentWaveMover>();
            mover.Initialize(d, owner, speed, damage, 1.75f * scale, 1.75f, rollDeg);
            if (preview)
            {
                mover.EvaluateAt(0.32f, movePosition: false);
            }
            else
            {
                firePs.Play(); smokePs.Play(); sparks.Play();
            }
            return root;
        }

        /// <summary>2) 巨灵神 3A「裂地震岳三踏」：暗哑风化玄武岩柱 + 先兆地裂预警 + 贴地翻涌尘浪 + 平滑破土与沉降冷却！</summary>
        public static GameObject SpawnEarthShatterPillarLine(
            Vector3 origin, Vector3 dir, int count = 5, float spacing = 2.65f, GameObject owner = null, float damage = 24f, bool preview = false)
        {
            if (!Available) return null;
            EnsureMaterials();
            EnsureRockMeshes();
            var root = new GameObject("AAA_Julingshen_EarthShatterLine");
            root.transform.position = origin;
            Vector3 d = dir.sqrMagnitude > 1e-4f ? new Vector3(dir.x, 0f, dir.z).normalized : Vector3.forward;

            int n = Mathf.Clamp(count, 3, 8);
            var pillars = new Transform[n];
            var fissures = new Transform[n];
            var targetPos = new Vector3[n];
            var targetSc = new Vector3[n];
            var delays = new float[n];

            // 暗哑玄武岩 + 柔边焦黑深烬地裂（克制暗红余温，自然融进石台地面！）
            var spireMat = CreateBasaltCragMat();
            var fissureTex = LoadVfx3ATex("VFX3A_DharmaMandala_1K") ?? GlowTex;
            var fissureMat = CreateBossEnergyMat(3, fissureTex,
                new Color(1.95f, 0.88f, 0.24f, 1f),
                new Color(1.05f, 0.26f, 0.035f, 1f),
                new Color(0.24f, 0.04f, 0.01f, 1f),
                new Vector4(0f, 0f, 0.12f, -0.14f), 0.12f, 2.0f, 0.86f, 0.12f, additive: false, "Mat_CragShatteredFissure3A");

            for (int i = 0; i < n; i++)
            {
                float frac = i / (float)Mathf.Max(1, n - 1);
                Mesh spireMesh = GetOrBuildBasaltSpireMeshVariant(i);
                Mesh subMesh   = GetOrBuildBasaltSpireMeshVariant(i + 1);
                Vector3 pPos = origin + d * (1.8f + i * spacing) + Vector3.Cross(Vector3.up, d) * ((i % 2 == 0 ? 1f : -1f) * 0.24f);
                var pGo = new GameObject($"StoneCrag_{i}");
                pGo.transform.SetParent(root.transform, true);
                pGo.transform.position = pPos - Vector3.up * 0.18f;
                pGo.transform.rotation = Quaternion.LookRotation(d, Vector3.up) * Quaternion.Euler(Mathf.Lerp(10f, 20f, frac), i * 67f + 15f, (i % 2 == 0 ? -9f : 11f));
                Vector3 sc = new Vector3(Mathf.Lerp(1.05f, 1.75f, frac), Mathf.Lerp(1.65f, 3.20f, frac), Mathf.Lerp(0.95f, 1.60f, frac));
                pGo.transform.localScale = sc;

                pGo.AddComponent<MeshFilter>().sharedMesh = spireMesh;
                pGo.AddComponent<MeshRenderer>().sharedMaterial = spireMat;

                for (int sub = 0; sub < 2; sub++)
                {
                    var subGo = new GameObject($"SubShard_{sub}");
                    subGo.transform.SetParent(pGo.transform, false);
                    float side = sub == 0 ? -1f : 1f;
                    subGo.transform.localPosition = new Vector3(side * 0.42f, -0.02f, sub == 0 ? -0.18f : 0.22f);
                    subGo.transform.localRotation = Quaternion.Euler(26f + sub * 10f, side * (48f + i * 25f), side * -28f);
                    subGo.transform.localScale = new Vector3(0.60f, 0.40f + sub * 0.14f, 0.54f);
                    subGo.AddComponent<MeshFilter>().sharedMesh = subMesh;
                    subGo.AddComponent<MeshRenderer>().sharedMaterial = spireMat;
                }

                // 柔边焦黑地裂（由 Eruptor 提前 0.13s 先兆裂开、尾段冷却淡出！）
                var glow = new GameObject($"CragShatteredFissure_{i}");
                glow.transform.SetParent(root.transform, true);
                glow.transform.position = pPos + Vector3.up * 0.045f;
                glow.transform.rotation = Quaternion.Euler(90f, i * 83f, 0f);
                glow.transform.localScale = Vector3.one * Mathf.Lerp(2.8f, 4.4f, frac);
                glow.AddComponent<MeshFilter>().sharedMesh = BuildQuadMesh();
                var gmr = glow.AddComponent<MeshRenderer>();
                gmr.sharedMaterial = fissureMat;
                gmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                pillars[i] = pGo.transform;
                fissures[i] = glow.transform;
                targetPos[i] = pPos - Vector3.up * 0.14f;
                targetSc[i] = sc;
                delays[i] = i * 0.11f;
            }

            Vector3 lineMid = origin + d * (1.8f + spacing * (n * 0.48f));
            // 贴地翻涌的灰褐破土石尘（接住石柱底部与石板缝，彻底消除干硬搁置感！）
            var cragDust = NewPS(root, "CragGroundDust", smokeMat, ParticleSystemRenderMode.Billboard, 816, 1.8f);
            Flipbook(cragDust, 8, 8);
            cragDust.transform.position = lineMid + Vector3.up * 0.32f;
            cragDust.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            var cdm = cragDust.main;
            cdm.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            cdm.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.4f);
            cdm.startSize = new ParticleSystem.MinMaxCurve(1.45f, 2.55f);
            cdm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            cdm.startColor = new Color(0.58f, 0.54f, 0.49f, 0.64f);
            var cdsh = cragDust.shape; cdsh.enabled = true; cdsh.shapeType = ParticleSystemShapeType.Box; cdsh.scale = new Vector3(1.9f, 0.35f, spacing * n);
            Burst(cragDust, 24);
            SizeCurve(cragDust, new AnimationCurve(new Keyframe(0f, 0.48f, 0f, 2.4f), new Keyframe(0.45f, 1.05f), new Keyframe(1f, 1.55f)));
            Fade(cragDust, new[] { (0f, 0f), (0.14f, 0.62f), (0.62f, 0.28f), (1f, 0f) }, Color.white, new Color(0.75f, 0.72f, 0.68f));
            Noise(cragDust, 0.35f, 0.9f);
            cragDust.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            // 深焦黑烟 + 克制裂缝低矮余烬火舌（严格带 Fade + SizeCurve + FlipbookStreams）
            var cragSmoke = NewPS(root, "CragVolumetricSmoke", pyroBlackSmokeMat, ParticleSystemRenderMode.Billboard, 817, 1.8f);
            Flipbook(cragSmoke, 8, 8);
            cragSmoke.transform.position = lineMid + Vector3.up * 0.55f;
            cragSmoke.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            var csm = cragSmoke.main;
            csm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
            csm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            csm.startSize = new ParticleSystem.MinMaxCurve(1.35f, 2.45f);
            csm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            csm.startColor = new Color(0.18f, 0.15f, 0.13f, 0.58f);
            var cssh = cragSmoke.shape; cssh.enabled = true; cssh.shapeType = ParticleSystemShapeType.Box; cssh.scale = new Vector3(1.8f, 0.45f, spacing * n);
            Burst(cragSmoke, 20);
            SizeCurve(cragSmoke, new AnimationCurve(new Keyframe(0f, 0.5f, 0f, 2.2f), new Keyframe(0.45f, 1.05f), new Keyframe(1f, 1.6f)));
            Fade(cragSmoke, new[] { (0f, 0f), (0.16f, 0.55f), (0.65f, 0.24f), (1f, 0f) }, Color.white, new Color(0.45f, 0.42f, 0.40f));
            cragSmoke.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            var cragFire = NewPS(root, "CragLavaTongues", groundFlameMat, ParticleSystemRenderMode.Billboard, 818, 1.4f);
            Flipbook(cragFire, 8, 8);
            cragFire.transform.position = lineMid + Vector3.up * 0.35f;
            cragFire.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            var cfm = cragFire.main;
            cfm.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
            cfm.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 2.2f);
            cfm.startSize = new ParticleSystem.MinMaxCurve(0.62f, 1.18f);
            cfm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.64f, 0.18f, 0.65f), new Color(0.85f, 0.22f, 0.03f, 0.50f));
            var cfsh = cragFire.shape; cfsh.enabled = true; cfsh.shapeType = ParticleSystemShapeType.Box; cfsh.scale = new Vector3(1.5f, 0.35f, spacing * n);
            Burst(cragFire, 18);
            SizeCurve(cragFire, new AnimationCurve(new Keyframe(0f, 0.42f, 0f, 2.8f), new Keyframe(0.32f, 1.0f), new Keyframe(1f, 0.28f)));
            Fade(cragFire, new[] { (0f, 0f), (0.14f, 0.62f), (0.60f, 0.24f), (1f, 0f) }, new Color(1.0f, 0.78f, 0.34f), new Color(0.50f, 0.10f, 0.02f));
            cragFire.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            var sparks = NewPS(root, "CragSparks", sparkMat, ParticleSystemRenderMode.Stretch, 819, 1.4f);
            sparks.transform.position = lineMid + Vector3.up * 0.55f;
            sparks.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
            var sm = sparks.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(2.6f, 6.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.080f);
            sm.startColor = new Color(1.0f, 0.66f, 0.18f, 0.95f);
            var ssh = sparks.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Box; ssh.scale = new Vector3(2.0f, 0.8f, spacing * n);
            Burst(sparks, 52);
            Fade(sparks, new[] { (0f, 0f), (0.12f, 0.95f), (0.72f, 0.55f), (1f, 0f) }, new Color(1.0f, 0.88f, 0.48f), new Color(0.85f, 0.22f, 0.03f));
            var cspr = sparks.GetComponent<ParticleSystemRenderer>();
            cspr.velocityScale = 0.042f; cspr.lengthScale = 1.5f;

            var eruptor = root.AddComponent<NineHeavenV4StonePillarEruptor>();
            eruptor.Initialize(pillars, targetPos, targetSc, delays, owner, damage, fissures);
            if (preview)
            {
                eruptor.EvaluateVisualAt(0.62f);
            }
            else
            {
                cragDust.Play(); cragSmoke.Play(); cragFire.Play(); sparks.Play();
            }
            return root;
        }

        /// <summary>3) 巨灵神 3A「回旋飞斧·金风倒卷」：30k 暗钢熔金真宣花神斧 + Curl-Noise 炽焰旋风弧刃 + 8x8 真流体火龙卷！</summary>
        public static GameObject SpawnBoomerangAxe(
            Vector3 origin, Vector3 dir, Transform ownerTr, GameObject ownerGo,
            float maxRange = 13.5f, float duration = 1.65f, float damage = 26f, System.Action onCaught = null, bool preview = false)
        {
            if (!Available) return null;
            EnsureMaterials();
            var root = new GameObject("AAA_Julingshen_BoomerangAxe");
            root.transform.position = origin;

            var spin = new GameObject("SpinPivot");
            spin.transform.SetParent(root.transform, false);
            spin.transform.localRotation = Quaternion.identity;

            Mesh realAxe = FindRealXuanhuaAxeMesh(ownerTr);
            bool useReal = realAxe != null;
            var axeGo = new GameObject("FlyingXuanhuaAxe");
            axeGo.transform.SetParent(spin.transform, false);
            if (useReal)
            {
                axeGo.transform.localScale = Vector3.one * 1.04f;
                axeGo.transform.localPosition = new Vector3(0f, 0.14f, -1.72f);
                axeGo.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            else
            {
                axeGo.transform.localScale = Vector3.one * 1.85f;
                axeGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            axeGo.AddComponent<MeshFilter>().sharedMesh = useReal ? realAxe : GetOrBuildPhantomAxeMesh();
            var amr = axeGo.AddComponent<MeshRenderer>();
            // 优先直接复用巨灵神真宣花神斧暗钢熔金材质，仅点亮刻槽与锋线，保留冷钢浮雕！
            var realMat = FindRealXuanhuaAxeMaterial(ownerTr);
            if (realMat != null)
            {
                var instM = new Material(realMat);
                if (instM.HasProperty("_EmissionMapColor")) instM.SetColor("_EmissionMapColor", new Color(3.2f, 1.05f, 0.16f, 1f));
                amr.sharedMaterial = instM;
            }
            else
            {
                amr.sharedMaterial = CreateBossEnergyMat(2, null,
                    new Color(3.6f, 2.2f, 0.8f, 1f), new Color(2.2f, 0.72f, 0.08f, 1f), new Color(0.55f, 0.12f, 0.02f, 1f),
                    new Vector4(0f, -1.2f, 0.3f, -0.8f), 0.14f, 2.2f, 1.0f, 0.10f, additive: false, "Mat_BoomerangSpectralAxe");
            }

            // 3 层连贯古铜金琥珀高速破风动态模糊弧刃 + 2 层暗墨风压底鞘（保证亮白天云海下高速旋风清晰锐利！）
            var fireSlashTex = LoadVfx3ATex("VFX3A_FireArcSlash_1K") ?? EdgeTex;
            var vortexInkMat = CreateBossEnergyMat(0, fireSlashTex,
                new Color(0.55f, 0.24f, 0.06f, 1f),
                new Color(0.18f, 0.08f, 0.035f, 1f),
                new Color(0.038f, 0.032f, 0.028f, 1f),
                new Vector4(-1.2f, -2.2f, -0.7f, -1.5f), 0.24f, 2.0f, 0.66f, 0.24f, additive: false, "Mat_BoomerangInkWindSheath3A");
            for (int k = 0; k < 2; k++)
            {
                var inkArc = new GameObject($"SpinInkWindSheath_{k}");
                inkArc.transform.SetParent(root.transform, false);
                inkArc.transform.localPosition = new Vector3(0f, -0.05f + k * 0.06f, 0f);
                inkArc.transform.localRotation = Quaternion.Euler((k - 0.5f) * 4.0f, k * 180f + 42f, 0f);
                inkArc.transform.localScale = new Vector3(1.48f + k * 0.12f, 0.72f, 1.48f + k * 0.12f);
                inkArc.AddComponent<MeshFilter>().sharedMesh = GetOrBuildCrescentMesh();
                var iam = inkArc.AddComponent<MeshRenderer>();
                iam.sharedMaterial = vortexInkMat;
                iam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var vortexMat = CreateBossEnergyMat(0, fireSlashTex,
                new Color(2.65f, 1.62f, 0.50f, 1f),
                new Color(1.42f, 0.48f, 0.06f, 1f),
                new Color(0.24f, 0.06f, 0.012f, 1f),
                new Vector4(1.4f, -2.6f, 0.9f, -1.8f), 0.24f, 2.2f, 0.62f, 0.24f, additive: true, "Mat_BoomerangWindShear3A");
            for (int k = 0; k < 3; k++)
            {
                var arc = new GameObject($"SpinWindShear_{k}");
                arc.transform.SetParent(root.transform, false);
                arc.transform.localPosition = new Vector3(0f, -0.04f + k * 0.05f, 0f);
                arc.transform.localRotation = Quaternion.Euler((k - 1) * 5.0f, k * 120f + 18f, 0f);
                arc.transform.localScale = new Vector3(1.38f + k * 0.14f, 0.65f, 1.38f + k * 0.14f);
                arc.AddComponent<MeshFilter>().sharedMesh = GetOrBuildCrescentMesh();
                var am = arc.AddComponent<MeshRenderer>();
                am.sharedMaterial = vortexMat;
                am.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 斧刃随行暖光（真实点亮斧脊与地面石砖）
            var blgo = new GameObject("BoomerangEmberLight");
            blgo.transform.SetParent(root.transform, false);
            blgo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            var blt = blgo.AddComponent<Light>();
            blt.type = LightType.Point;
            blt.color = new Color(1.0f, 0.60f, 0.22f, 1f);
            blt.intensity = 3.8f;
            blt.range = 8.0f;
            blt.shadows = LightShadows.None;

            // 丝滑环形热浪风雾 + 暗焦气流烟 + 密织火星漩涡（彻底取代离散孤立红火贴片！）
            var fireVortex = NewPS(root, "BoomVolumetricFire", bladeMistMat, ParticleSystemRenderMode.Billboard, 820, 2.0f);
            Flipbook(fireVortex, 8, 8);
            var fvm = fireVortex.main;
            fvm.loop = true; fvm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.54f);
            fvm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.35f);
            fvm.startSize = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
            fvm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            fvm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.72f, 0.40f, 0.32f), new Color(0.55f, 0.40f, 0.30f, 0.22f));
            var fvem = fireVortex.emission; fvem.rateOverTime = 42f;
            var fvsh = fireVortex.shape; fvsh.enabled = true; fvsh.shapeType = ParticleSystemShapeType.Circle; fvsh.radius = 1.56f; fvsh.radiusThickness = 0.22f; fvsh.rotation = new Vector3(90f, 0f, 0f);
            SizeCurve(fireVortex, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 2.4f), new Keyframe(0.45f, 1.0f), new Keyframe(1f, 1.48f)));
            Fade(fireVortex, new[] { (0f, 0f), (0.18f, 0.32f), (0.65f, 0.14f), (1f, 0f) }, new Color(1.0f, 0.82f, 0.50f), new Color(0.45f, 0.38f, 0.34f));
            Noise(fireVortex, 0.35f, 1.2f);
            fireVortex.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            var smokeVortex = NewPS(root, "BoomPyroSmoke", pyroBlackSmokeMat, ParticleSystemRenderMode.Billboard, 821, 2.0f);
            Flipbook(smokeVortex, 8, 8);
            var svm = smokeVortex.main;
            svm.loop = true; svm.startLifetime = new ParticleSystem.MinMaxCurve(0.36f, 0.68f);
            svm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.4f);
            svm.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1.55f);
            svm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            svm.startColor = new Color(0.16f, 0.13f, 0.11f, 0.48f);
            var svem = smokeVortex.emission; svem.rateOverTime = 24f;
            var svsh = smokeVortex.shape; svsh.enabled = true; svsh.shapeType = ParticleSystemShapeType.Circle; svsh.radius = 1.72f; svsh.radiusThickness = 0.28f; svsh.rotation = new Vector3(90f, 0f, 0f);
            SizeCurve(smokeVortex, new AnimationCurve(new Keyframe(0f, 0.55f, 0f, 2.0f), new Keyframe(0.5f, 1.05f), new Keyframe(1f, 1.55f)));
            Fade(smokeVortex, new[] { (0f, 0f), (0.18f, 0.46f), (0.68f, 0.18f), (1f, 0f) }, Color.white, new Color(0.45f, 0.42f, 0.40f));
            smokeVortex.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            var sparks = NewPS(root, "BoomSparks", sparkMat, ParticleSystemRenderMode.Stretch, 822, 2.0f);
            var sm = sparks.main;
            sm.loop = true; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.46f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.4f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.080f);
            sm.startColor = new Color(1.0f, 0.78f, 0.28f, 0.95f);
            var sem = sparks.emission; sem.rateOverTime = 78f;
            var ssh = sparks.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Circle; ssh.radius = 1.65f; ssh.radiusThickness = 0.22f; ssh.rotation = new Vector3(90f, 0f, 0f);
            Fade(sparks, new[] { (0f, 0f), (0.14f, 0.95f), (0.72f, 0.50f), (1f, 0f) }, new Color(1.0f, 0.92f, 0.58f), new Color(0.90f, 0.24f, 0.04f));
            var bspr = sparks.GetComponent<ParticleSystemRenderer>();
            bspr.velocityScale = 0.042f; bspr.lengthScale = 1.55f;

            if (!preview)
            {
                var mover = root.AddComponent<NineHeavenV4BoomerangAxeMover>();
                mover.Initialize(ownerTr, ownerGo, spin.transform, origin, dir, maxRange, duration, damage, onCaught);
                fireVortex.Play(); smokeVortex.Play(); sparks.Play();
            }
            return root;
        }

        /// <summary>4) 巨灵神 3A 三阶段「天坠陨星劈」：1K 玄武岩熔裂陨坑 + 6 道细锐白金等离子天雷 + 8x8 火山爆焰与尘浪！</summary>
        public static GameObject SpawnSkyFallMeteorImpact(Vector3 center, float radius = 6.8f, bool preview = false, int seed = 707)
        {
            if (!Available) return null;
            EnsureMaterials();
            EnsureRockMeshes();
            var root = new GameObject("AAA_Julingshen_SkyFallMeteor");
            root.transform.position = center;

            var slam = SpawnGroundImpact(center, radius * 0.78f, 0.65f, new Color(0.95f, 0.56f, 0.16f), preview, (uint)seed);
            if (slam != null) slam.transform.SetParent(root.transform, true);

            // 1) 8 块低矮写实暗哑玄武岩崩裂环石（围护陨坑外沿，平滑破土+回缩，绝不竖成荧光巨石墙挡住人物！）
            var rockM = CreateBasaltCragMat();
            var rng = new System.Random(seed);
            for (int c = 0; c < 8; c++)
            {
                float ang = c * Mathf.PI * 2f / 8f + (float)rng.NextDouble() * 0.34f;
                float rDist = radius * (0.42f + (float)rng.NextDouble() * 0.16f);
                var cr = new GameObject($"CraterFang_{c}");
                cr.transform.SetParent(root.transform, false);
                cr.transform.localPosition = new Vector3(Mathf.Cos(ang) * rDist, -0.14f, Mathf.Sin(ang) * rDist);
                cr.transform.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)), Vector3.up) * Quaternion.Euler(28f + (float)rng.NextDouble() * 18f, c * 49f, (c % 2 == 0 ? -12f : 14f));
                float h = 0.72f + (float)rng.NextDouble() * 0.85f;
                cr.transform.localScale = new Vector3(0.75f + (float)rng.NextDouble() * 0.45f, h, 0.68f + (float)rng.NextDouble() * 0.36f);
                cr.AddComponent<MeshFilter>().sharedMesh = GetOrBuildBasaltSpireMeshVariant(c);
                cr.AddComponent<MeshRenderer>().sharedMaterial = rockM;
            }

            // 2) 真黑神话 13 枝细密分形树枝天雷（苍白银金等离子芯 + 柔和暖琥珀外晕，绝无偏绿发黄贴纸感！）
            if (boltBeamTex == null)
            {
                boltBeamTex = BuildTex01(16, 64, (u, v) =>
                {
                    float d = Mathf.Abs(v * 2f - 1f);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - d), 1.85f);
                    return new Color(1f, 1f, 1f, core);
                }, "VFX3A_SkyBoltBeam", true);
            }
            var coreBoltMat = CreateUrpAdditiveEnergyMat(boltBeamTex, new Color(4.6f, 4.45f, 4.15f, 1f), "Mat_SkyThunderCore3A");
            var haloBoltMat = CreateUrpAdditiveEnergyMat(boltBeamTex, new Color(1.65f, 1.02f, 0.42f, 0.48f), "Mat_SkyThunderHalo3A");
            var inkBoltMat  = CreateUrpAlphaEnergyMat(boltBeamTex, new Color(0.08f, 0.07f, 0.12f, 0.48f), "Mat_SkyThunderBrightSkySheath3A");
            var allLines = new List<LineRenderer>(18);
            var allWidths = new List<float>(18);
            var allGround = new List<bool>(18);

            Vector3[] mainPts = BuildFractalBolt(new Vector3(0.15f, 14.5f, 0.1f), Vector3.zero, subdivisions: 6, initialDisp: 1.55f, persistence: 0.52f, rng: rng);
            LineRenderer MakeBoltLR(string nm, Vector3[] pts, float wStart, float wEnd, Material mat, Color c0, Color c1)
            {
                var bgo = new GameObject(nm);
                bgo.transform.SetParent(root.transform, false);
                var lr = bgo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.positionCount = pts.Length;
                lr.SetPositions(pts);
                lr.startWidth = wStart; lr.endWidth = wEnd;
                lr.numCornerVertices = 4; lr.numCapVertices = 3;
                lr.sharedMaterial = mat;
                lr.startColor = c0; lr.endColor = c1;
                allLines.Add(lr); allWidths.Add(wStart); allGround.Add(false);
                return lr;
            }
            MakeBoltLR("SkyThunder_PrimaryInkSheath", mainPts, 0.64f, 0.30f, inkBoltMat, new Color(0.08f, 0.07f, 0.14f, 0.50f), new Color(0.14f, 0.08f, 0.05f, 0.42f));
            MakeBoltLR("SkyThunder_PrimaryCore", mainPts, 0.13f, 0.065f, coreBoltMat, new Color(0.98f, 0.99f, 1.0f, 1f), new Color(1.0f, 0.95f, 0.86f, 1f));
            MakeBoltLR("SkyThunder_PrimaryHalo", mainPts, 0.44f, 0.22f, haloBoltMat, new Color(1.0f, 0.78f, 0.42f, 0.48f), new Color(1.0f, 0.58f, 0.20f, 0.54f));
            for (int s = 0; s < 2; s++)
            {
                float a = s * 2.8f + 0.7f;
                Vector3 top = new Vector3(Mathf.Cos(a) * 2.4f, 14.2f, Mathf.Sin(a) * 2.4f);
                Vector3 bot = new Vector3(Mathf.Cos(a) * 0.75f, 0.05f, Mathf.Sin(a) * 0.75f);
                var sp = BuildFractalBolt(top, bot, subdivisions: 5, initialDisp: 1.15f, persistence: 0.54f, rng: rng);
                MakeBoltLR($"SkyThunder_SecondaryInk_{s}", sp, 0.34f, 0.16f, inkBoltMat, new Color(0.08f, 0.07f, 0.14f, 0.40f), new Color(0.14f, 0.08f, 0.05f, 0.34f));
                MakeBoltLR($"SkyThunder_Secondary_{s}", sp, 0.082f, 0.038f, coreBoltMat, new Color(0.96f, 0.97f, 1.0f, 0.95f), new Color(1.0f, 0.86f, 0.62f, 0.88f));
                MakeBoltLR($"SkyThunder_SecondaryHalo_{s}", sp, 0.24f, 0.12f, haloBoltMat, new Color(1.0f, 0.74f, 0.36f, 0.36f), new Color(1.0f, 0.52f, 0.18f, 0.40f));
            }
            for (int br = 0; br < 10; br++)
            {
                int idx = Mathf.Clamp(6 + br * 5, 4, mainPts.Length - 8);
                Vector3 start = mainPts[idx];
                float ba = br * 2.15f + (float)rng.NextDouble() * 0.6f;
                float bLen = 1.6f + (float)rng.NextDouble() * 2.6f;
                Vector3 end = start + new Vector3(Mathf.Cos(ba) * bLen, -(1.2f + (float)rng.NextDouble() * 2.2f), Mathf.Sin(ba) * bLen);
                end.y = Mathf.Max(0.15f, end.y);
                var bp = BuildFractalBolt(start, end, subdivisions: 4, initialDisp: 0.52f, persistence: 0.55f, rng: rng);
                MakeBoltLR($"SkyThunder_Fork_{br}", bp, 0.048f, 0.010f, coreBoltMat, new Color(0.96f, 0.98f, 1.0f, 0.90f), new Color(1.0f, 0.76f, 0.44f, 0.28f));
            }
            if (!preview)
            {
                var fader = root.AddComponent<NineHeavenV4LightningBoltFader>();
                fader.lines = allLines.ToArray(); fader.baseWidths = allWidths.ToArray(); fader.isGroundCrawler = allGround.ToArray(); fader.duration = 0.58f;
            }

            // 3) 柔边焦黑爆裂地裂（80% 焦炭暗石 + 仅裂心深红余烬，自然羽化进石板，绝无亮黄蜘蛛网！）
            var fissureTex = LoadVfx3ATex("VFX3A_DharmaMandala_1K") ?? GlowTex;
            var craterSeal = new GameObject("MeteorShatteredCrater");
            craterSeal.transform.SetParent(root.transform, false);
            craterSeal.transform.localPosition = new Vector3(0f, 0.055f, 0f);
            craterSeal.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            craterSeal.transform.localScale = Vector3.one * (radius * 1.55f);
            craterSeal.AddComponent<MeshFilter>().sharedMesh = BuildQuadMesh();
            var csmr = craterSeal.AddComponent<MeshRenderer>();
            csmr.sharedMaterial = CreateBossEnergyMat(3, fissureTex,
                new Color(1.85f, 0.82f, 0.22f, 1f), new Color(0.95f, 0.22f, 0.03f, 1f), new Color(0.22f, 0.035f, 0.008f, 1f),
                new Vector4(0f, 0f, 0.14f, -0.16f), 0.12f, 2.0f, 0.84f, 0.10f, additive: false, "Mat_MeteorShatteredCrater3A");
            csmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 4) 天雷落地瞬间动态强光（真实把天雷闪光照在巨灵神古铜甲、悟空与石地上！）
            var mlgo = new GameObject("MeteorThunderLight");
            mlgo.transform.SetParent(root.transform, false);
            mlgo.transform.localPosition = new Vector3(0f, 2.15f, 0f);
            var mlt = mlgo.AddComponent<Light>();
            mlt.type = LightType.Point;
            mlt.color = new Color(1.0f, 0.84f, 0.58f, 1f);
            mlt.intensity = 9.0f;
            mlt.range = 15f;
            mlt.shadows = LightShadows.None;

            // 5) 紧贴陨坑底部的瞬态低矮爆焰 + 贴地翻涌火山黑烟尘浪（彻底根除遮蔽巨灵神与悟空的 4 米实心橙色火墙！）
            var burstFire = NewPS(root, "MeteorVolumetricFireball", groundFlameMat, ParticleSystemRenderMode.Billboard, (uint)seed + 11, 1.0f);
            Flipbook(burstFire, 8, 8);
            burstFire.transform.localPosition = new Vector3(0f, 0.34f, 0f);
            var bfm = burstFire.main;
            bfm.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.50f);
            bfm.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.4f);
            bfm.startSize = new ParticleSystem.MinMaxCurve(0.62f, 1.25f);
            bfm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            bfm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.72f, 0.26f, 0.58f), new Color(0.88f, 0.24f, 0.03f, 0.45f));
            var bfsh = burstFire.shape; bfsh.enabled = true; bfsh.shapeType = ParticleSystemShapeType.Circle; bfsh.radius = 1.45f; bfsh.rotation = new Vector3(90f, 0f, 0f);
            Burst(burstFire, 14);
            SizeCurve(burstFire, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 3.0f), new Keyframe(0.30f, 1.0f), new Keyframe(1f, 0.22f)));
            Fade(burstFire, new[] { (0f, 0f), (0.12f, 0.58f), (0.55f, 0.22f), (1f, 0f) }, new Color(1.0f, 0.82f, 0.38f), new Color(0.48f, 0.08f, 0.015f));
            Noise(burstFire, 0.35f, 1.2f);
            burstFire.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            var blastSmoke = NewPS(root, "MeteorPyroBlastRing", pyroBlackSmokeMat, ParticleSystemRenderMode.Billboard, (uint)seed + 17, 1.8f);
            Flipbook(blastSmoke, 8, 8);
            blastSmoke.transform.localPosition = new Vector3(0f, 0.28f, 0f);
            var bsm = blastSmoke.main;
            bsm.startLifetime = new ParticleSystem.MinMaxCurve(0.70f, 1.35f);
            bsm.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.6f);
            bsm.startSize = new ParticleSystem.MinMaxCurve(1.25f, 2.25f);
            bsm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            bsm.startColor = new Color(0.16f, 0.14f, 0.13f, 0.52f);
            var bssh = blastSmoke.shape; bssh.enabled = true; bssh.shapeType = ParticleSystemShapeType.Circle; bssh.radius = 2.0f; bssh.rotation = new Vector3(90f, 0f, 0f);
            Burst(blastSmoke, 20);
            SizeCurve(blastSmoke, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 2.4f), new Keyframe(0.45f, 1.05f), new Keyframe(1f, 1.65f)));
            Fade(blastSmoke, new[] { (0f, 0f), (0.14f, 0.50f), (0.62f, 0.22f), (1f, 0f) }, Color.white, new Color(0.42f, 0.40f, 0.40f));
            Noise(blastSmoke, 0.42f, 0.9f);
            blastSmoke.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            var ad = root.AddComponent<NineHeavenV4VfxAutoDestroy>();
            ad.life = 2.8f;
            ad.fadeInSec = 0.15f;
            ad.fadeOutSec = 0.65f;
            ad.riseFromGround = true;
            ad.lightPeakIntensity = 9.0f;
            ad.lightFlashDecaySec = 0.36f;
            if (preview)
            {
                ad.EvaluateLifecycle(0.32f);
            }
            else
            {
                burstFire.Play(); blastSmoke.Play();
            }
            return root;
        }

        /// <summary>5) 巨灵神 3A「金钟铁壁格挡反击」：暗铜厚重佛道古钟穹顶 + 破土缓升消隐 + 柔边焦裂地印 + 沉稳暖铜内光！</summary>
        public static GameObject SpawnIronGuardAura(Transform host, float duration = 1.65f, bool preview = false)
        {
            if (!Available) return null;
            EnsureMaterials();
            var root = new GameObject("AAA_Julingshen_IronGuardAura");
            if (host != null)
            {
                root.transform.SetParent(host, false);
                root.transform.localPosition = new Vector3(0f, 2.05f, 0.20f);
            }

            // 1) 厚重暗铜古韵「金钟罩」穹顶（深沉古铜主体 + 克制金篆边缘，绝无发光荧光黄灯罩感！）
            var bellReliefTex = LoadVfx3ATex("VFX3A_RuneBarrier_1K") ?? GlowTex;
            var bellGo = new GameObject("GoldenTempleBellDome");
            bellGo.transform.SetParent(root.transform, false);
            bellGo.AddComponent<MeshFilter>().sharedMesh = GetOrBuildTempleBellDomeMesh();
            var bdmr = bellGo.AddComponent<MeshRenderer>();
            var bellMat = CreateBossEnergyMat(1, bellReliefTex,
                new Color(1.55f, 0.96f, 0.32f, 1f),
                new Color(0.76f, 0.32f, 0.06f, 1f),
                new Color(0.16f, 0.06f, 0.015f, 1f),
                new Vector4(0f, 0f, 0.08f, -0.10f), 0.04f, 2.5f, 0.72f, 0.10f, additive: false, "Mat_IronGuardCastBronzeBell3A");
            bdmr.sharedMaterial = bellMat;
            bdmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 厚实暗青铜蒲牢钟钮（端正立于钟冠之顶，绝不下垂穿入钟体！）
            var crownMat = CreateBossEnergyMat(2, null,
                new Color(2.15f, 1.45f, 0.48f, 1f), new Color(1.15f, 0.46f, 0.08f, 1f), new Color(0.26f, 0.09f, 0.02f, 1f),
                new Vector4(0f, -0.35f, 0.12f, -0.25f), 0.06f, 2.2f, 0.95f, 0.10f, additive: false, "Mat_TempleBellCrownBronze");
            var crownLoop = new GameObject("TempleBellCrownLoop");
            crownLoop.transform.SetParent(root.transform, false);
            crownLoop.transform.localPosition = new Vector3(0f, 2.36f, 0f);
            crownLoop.transform.localRotation = Quaternion.identity;
            crownLoop.transform.localScale = new Vector3(0.42f, 0.28f, 0.42f);
            crownLoop.AddComponent<MeshFilter>().sharedMesh = GetOrBuildThinGoldRingMesh();
            var clmr = crownLoop.AddComponent<MeshRenderer>();
            clmr.sharedMaterial = crownMat;
            clmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 2) 钟口重压微裂柔边焦石地印（克制暗金余温，自然沉贴石台）
            var fissureTex = LoadVfx3ATex("VFX3A_DharmaMandala_1K") ?? GlowTex;
            var baseSeal = new GameObject("GoldenBellImpactCracks");
            baseSeal.transform.SetParent(root.transform, false);
            baseSeal.transform.localPosition = new Vector3(0f, -1.72f, 0f);
            baseSeal.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            baseSeal.transform.localScale = Vector3.one * 5.2f;
            baseSeal.AddComponent<MeshFilter>().sharedMesh = BuildQuadMesh();
            var bmr = baseSeal.AddComponent<MeshRenderer>();
            bmr.sharedMaterial = CreateBossEnergyMat(3, fissureTex,
                new Color(1.75f, 0.95f, 0.28f, 1f),
                new Color(0.88f, 0.28f, 0.04f, 1f),
                new Color(0.20f, 0.05f, 0.01f, 1f),
                new Vector4(0f, 0f, 0.08f, -0.08f), 0.08f, 2.0f, 0.78f, 0.10f, additive: false, "Mat_IronGuardCrackRing3A");
            bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 3) 钟腔内柔和暖古铜点光（将金钟光影反照在石板与角色甲胄上）
            var igl = new GameObject("BellSanctuaryLight");
            igl.transform.SetParent(root.transform, false);
            igl.transform.localPosition = new Vector3(0f, -0.35f, 0f);
            var iglt = igl.AddComponent<Light>();
            iglt.type = LightType.Point;
            iglt.color = new Color(1.0f, 0.68f, 0.24f, 1f);
            iglt.intensity = 3.2f;
            iglt.range = 8.0f;
            iglt.shadows = LightShadows.None;

            // 4) 轻渺升腾金香烟缕 + 细锐金尘火星（完整 Fade + SizeCurve + FlipbookStreams）
            var mistPs = NewPS(root, "WardGoldenMist", groundFlameMat, ParticleSystemRenderMode.Billboard, 832, duration);
            Flipbook(mistPs, 8, 8);
            mistPs.transform.localPosition = new Vector3(0f, -1.55f, 0f);
            var mm = mistPs.main;
            mm.loop = true; mm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.95f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            mm.startColor = new Color(1.0f, 0.70f, 0.22f, 0.34f);
            var mem = mistPs.emission; mem.rateOverTime = 18f;
            var msh = mistPs.shape; msh.enabled = true; msh.shapeType = ParticleSystemShapeType.Circle; msh.radius = 1.95f; msh.radiusThickness = 0.18f; msh.rotation = new Vector3(90f, 0f, 0f);
            VelocityY(mistPs, 1.1f, 2.2f);
            SizeCurve(mistPs, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 2.2f), new Keyframe(0.45f, 1.0f), new Keyframe(1f, 0.55f)));
            Fade(mistPs, new[] { (0f, 0f), (0.20f, 0.34f), (0.68f, 0.16f), (1f, 0f) }, new Color(1.0f, 0.80f, 0.36f), new Color(0.65f, 0.24f, 0.04f));
            mistPs.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            var sparks = NewPS(root, "WardSparks", sparkMat, ParticleSystemRenderMode.Stretch, 833, duration);
            sparks.transform.localPosition = new Vector3(0f, -1.60f, 0f);
            var sm = sparks.main;
            sm.loop = true; sm.startLifetime = new ParticleSystem.MinMaxCurve(0.48f, 0.88f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.028f, 0.068f);
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.88f, 0.44f, 0.92f), new Color(1.0f, 0.48f, 0.08f, 0.80f));
            var sem = sparks.emission; sem.rateOverTime = 56f;
            var ssh = sparks.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Circle; ssh.radius = 2.05f; ssh.radiusThickness = 0.14f; ssh.rotation = new Vector3(90f, 0f, 0f);
            VelocityY(sparks, 1.8f, 3.4f);
            Fade(sparks, new[] { (0f, 0f), (0.16f, 0.92f), (0.72f, 0.45f), (1f, 0f) }, new Color(1.0f, 0.94f, 0.62f), new Color(0.95f, 0.36f, 0.06f));
            var wspr = sparks.GetComponent<ParticleSystemRenderer>();
            wspr.velocityScale = 0.036f; wspr.lengthScale = 1.45f;

            var ad = root.AddComponent<NineHeavenV4VfxAutoDestroy>();
            ad.life = duration;
            ad.fadeInSec = 0.26f;
            ad.fadeOutSec = 0.42f;
            ad.riseFromGround = true;
            ad.riseDepth = 0.72f;
            ad.scalePopIn = true;
            ad.lightPeakIntensity = 3.2f;
            ad.lightFlashDecaySec = 1.6f;
            if (preview)
            {
                ad.EvaluateLifecycle(0.65f);
            }
            else
            {
                mistPs.Play(); sparks.Play();
            }
            return root;
        }

        /// <summary>6) 巨灵神 3A 三阶段「巨灵法相·暗铜日轮神环 + 0.55s 威仪展环 + 四象真宣花斧」背环组件！</summary>
        public static NineHeavenV4CelestialHaloDriver SpawnJulingshenPhase3HaloRig(Transform attachHost, bool preview = false)
        {
            if (!Available || attachHost == null) return null;
            EnsureMaterials();
            var root = new GameObject("AAA_Julingshen_Phase3HaloRig");
            root.transform.SetParent(attachHost, false);
            root.transform.localPosition = new Vector3(0f, 3.35f, -0.78f);
            root.transform.localRotation = Quaternion.identity;

            // 厚重暗铜玄铁金属高光 + 克制熔金炽刃 Fresnel（与巨灵神唐代暗铜甲 100% 统一质感！）
            var spectralMat = CreateBossEnergyMat(2, null,
                new Color(2.55f, 1.62f, 0.52f, 1f),
                new Color(1.38f, 0.46f, 0.06f, 1f),
                new Color(0.36f, 0.09f, 0.015f, 1f),
                new Vector4(0f, -0.5f, 0.18f, -0.42f), 0.10f, 2.2f, 1.0f, 0.10f, additive: false, "Mat_Phase3_SpectralBronzeGold3A");

            // 1) 双重精雕立体暗铜日轮神环
            var ringGo = new GameObject("CelestialHaloRing");
            ringGo.transform.SetParent(root.transform, false);
            ringGo.AddComponent<MeshFilter>().sharedMesh = GetOrBuildCelestialHaloMesh();
            var rmr = ringGo.AddComponent<MeshRenderer>();
            rmr.sharedMaterial = spectralMat;
            rmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var innerRingGo = new GameObject("CelestialHaloInnerRing");
            innerRingGo.transform.SetParent(ringGo.transform, false);
            innerRingGo.transform.localScale = new Vector3(0.68f, 0.68f, 0.68f);
            innerRingGo.transform.localRotation = Quaternion.Euler(0f, 0f, 15f);
            innerRingGo.AddComponent<MeshFilter>().sharedMesh = GetOrBuildCelestialHaloMesh();
            var irmr = innerRingGo.AddComponent<MeshRenderer>();
            irmr.sharedMaterial = spectralMat;
            irmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var outerThin = new GameObject("CelestialHaloOuterRim");
            outerThin.transform.SetParent(ringGo.transform, false);
            outerThin.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            outerThin.transform.localScale = Vector3.one * 1.66f;
            outerThin.AddComponent<MeshFilter>().sharedMesh = GetOrBuildThinGoldRingMesh();
            var omr = outerThin.AddComponent<MeshRenderer>();
            omr.sharedMaterial = spectralMat;
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 日轮背缘柔和暖金背光（勾勒巨灵神头盔红缨与肩甲金边，绝不盖脸！）
            var hltGo = new GameObject("HaloRimBacklight");
            hltGo.transform.SetParent(root.transform, false);
            hltGo.transform.localPosition = new Vector3(0f, 0.2f, -0.35f);
            var hlt = hltGo.AddComponent<Light>();
            hlt.type = LightType.Point;
            hlt.color = new Color(1.0f, 0.62f, 0.22f, 1f);
            hlt.intensity = 2.8f;
            hlt.range = 8.5f;
            hlt.shadows = LightShadows.None;

            // 严格退至日轮后缘的细薄热浪余烬与焦烟（radiusThickness=0.08, z=-0.26, 小尺寸柔和淡入淡出，绝不漫过巨灵神胸甲与面部！）
            var haloSmoke = NewPS(root, "HaloSolarSmoke", pyroBlackSmokeMat, ParticleSystemRenderMode.Billboard, 939, 2.0f);
            Flipbook(haloSmoke, 8, 8);
            haloSmoke.transform.localPosition = new Vector3(0f, 0f, -0.28f);
            var hkm = haloSmoke.main;
            hkm.loop = true; hkm.simulationSpace = ParticleSystemSimulationSpace.Local;
            hkm.startLifetime = new ParticleSystem.MinMaxCurve(0.50f, 0.88f);
            hkm.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.45f);
            hkm.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            hkm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            hkm.startColor = new Color(0.12f, 0.09f, 0.08f, 0.36f);
            var hkem = haloSmoke.emission; hkem.rateOverTime = 16f;
            var hksh = haloSmoke.shape; hksh.enabled = true; hksh.shapeType = ParticleSystemShapeType.Circle; hksh.radius = 1.56f; hksh.radiusThickness = 0.08f;
            SizeCurve(haloSmoke, new AnimationCurve(new Keyframe(0f, 0.5f, 0f, 2.0f), new Keyframe(0.5f, 1.0f), new Keyframe(1f, 1.45f)));
            Fade(haloSmoke, new[] { (0f, 0f), (0.20f, 0.34f), (0.70f, 0.14f), (1f, 0f) }, Color.white, new Color(0.4f, 0.38f, 0.38f));
            haloSmoke.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            var haloFlame = NewPS(root, "HaloSolarFlames", groundFlameMat, ParticleSystemRenderMode.Billboard, 940, 2.0f);
            Flipbook(haloFlame, 8, 8);
            haloFlame.transform.localPosition = new Vector3(0f, 0f, -0.24f);
            var hfm = haloFlame.main;
            hfm.loop = true; hfm.simulationSpace = ParticleSystemSimulationSpace.Local;
            hfm.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.70f);
            hfm.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.52f);
            hfm.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.62f);
            hfm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            hfm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.66f, 0.18f, 0.44f), new Color(0.88f, 0.22f, 0.025f, 0.36f));
            var hfem = haloFlame.emission; hfem.rateOverTime = 24f;
            var hfsh = haloFlame.shape; hfsh.enabled = true; hfsh.shapeType = ParticleSystemShapeType.Circle; hfsh.radius = 1.50f; hfsh.radiusThickness = 0.08f;
            SizeCurve(haloFlame, new AnimationCurve(new Keyframe(0f, 0.45f, 0f, 2.4f), new Keyframe(0.38f, 1.0f), new Keyframe(1f, 0.28f)));
            Fade(haloFlame, new[] { (0f, 0f), (0.18f, 0.42f), (0.66f, 0.18f), (1f, 0f) }, new Color(1.0f, 0.80f, 0.36f), new Color(0.52f, 0.10f, 0.02f));
            haloFlame.GetComponent<ParticleSystemRenderer>().SetActiveVertexStreams(FlipbookStreams);

            var haloSparks = NewPS(root, "HaloEmberRing", sparkMat, ParticleSystemRenderMode.Billboard, 941, 2.0f);
            haloSparks.transform.localPosition = new Vector3(0f, 0f, -0.20f);
            var hsm = haloSparks.main;
            hsm.loop = true; hsm.simulationSpace = ParticleSystemSimulationSpace.Local;
            hsm.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.82f);
            hsm.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.65f);
            hsm.startSize = new ParticleSystem.MinMaxCurve(0.055f, 0.14f);
            hsm.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.84f, 0.36f, 0.90f), new Color(1.0f, 0.38f, 0.06f, 0.78f));
            var hsem = haloSparks.emission; hsem.rateOverTime = 42f;
            var hssh = haloSparks.shape; hssh.enabled = true; hssh.shapeType = ParticleSystemShapeType.Circle; hssh.radius = 1.92f; hssh.radiusThickness = 0.14f;
            Fade(haloSparks, new[] { (0f, 0f), (0.18f, 0.88f), (0.72f, 0.42f), (1f, 0f) }, new Color(1.0f, 0.92f, 0.56f), new Color(0.88f, 0.24f, 0.04f));
            if (!preview) { haloSmoke.Play(); haloFlame.Play(); haloSparks.Play(); }

            // 2) 四象悬空真 30k 暗钢熔金宣花神斧（直接复用真实 30k 宣花神斧 PBR 材质+刻槽炽焰，立体金属锋芒清晰无比！）
            Mesh realAxeMesh = FindRealXuanhuaAxeMesh(attachHost);
            bool usingRealAxe = realAxeMesh != null;
            Mesh phantomMesh = usingRealAxe ? realAxeMesh : GetOrBuildPhantomAxeMesh();
            Material axeShowMat = spectralMat;
            var realAxePbr = FindRealXuanhuaAxeMaterial(attachHost);
            if (usingRealAxe && realAxePbr != null)
            {
                axeShowMat = new Material(realAxePbr);
                if (axeShowMat.HasProperty("_EmissionMapColor"))
                    axeShowMat.SetColor("_EmissionMapColor", new Color(3.8f, 1.30f, 0.22f, 1f));
            }

            var axes = new Transform[4];
            var offsets = new Vector3[4]
            {
                new Vector3(-2.35f,  0.55f, 0.12f),
                new Vector3(-1.42f,  1.68f, 0.04f),
                new Vector3( 1.42f,  1.68f, 0.04f),
                new Vector3( 2.35f,  0.55f, 0.12f),
            };
            for (int i = 0; i < 4; i++)
            {
                var ax = new GameObject($"PhantomAxe_{i}");
                ax.transform.SetParent(root.transform, false);
                ax.transform.localPosition = offsets[i];
                ax.transform.localRotation = Quaternion.Euler(0f, 0f, -(i - 1.5f) * 28f);

                var meshHolder = new GameObject("AxeMesh");
                meshHolder.transform.SetParent(ax.transform, false);
                if (usingRealAxe)
                {
                    meshHolder.transform.localScale = Vector3.one * 0.64f;
                    meshHolder.transform.localRotation = Quaternion.Euler(-90f, (i < 2 ? 0f : 180f), 0f);
                    meshHolder.transform.localPosition = new Vector3(0f, -1.12f, 0f);
                }
                else
                {
                    meshHolder.transform.localScale = Vector3.one * 1.02f;
                }
                meshHolder.AddComponent<MeshFilter>().sharedMesh = phantomMesh;
                var pmr = meshHolder.AddComponent<MeshRenderer>();
                pmr.sharedMaterial = axeShowMat;
                pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                axes[i] = ax.transform;
            }

            var drv = root.AddComponent<NineHeavenV4CelestialHaloDriver>();
            drv.Initialize(ringGo.transform, axes, offsets);
            if (preview) drv.EvaluatePreview(1.0f);
            return drv;
        }

        // =====================================================================
        // 粒子系统构建辅助
        // =====================================================================
        static ParticleSystem NewPS(GameObject parent, string name, Material mat, ParticleSystemRenderMode mode, uint seed, float duration)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = Mathf.Max(0.05f, duration);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startSpeed = 0f;
            main.maxParticles = 64;
            if (seed != 0)
            {
                ps.useAutoRandomSeed = false;
                ps.randomSeed = seed;
            }
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            var sh = ps.shape;
            sh.enabled = false;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = mode;
            pr.sharedMaterial = mat;
            pr.maxParticleSize = 6f;
            pr.minParticleSize = 0f;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            return ps;
        }

        static void Burst(ParticleSystem ps, int count)
        {
            var em = ps.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 1, 1000)) });
        }

        static void Cone(ParticleSystem ps, float angle, float radius)
        {
            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = angle;
            sh.radius = Mathf.Max(0.01f, radius);
            sh.rotation = new Vector3(-90f, 0f, 0f);
        }

        static void VelocityY(ParticleSystem ps, float min, float max)
        {
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(min, max);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        }

        static void SizeCurve(ParticleSystem ps, AnimationCurve c)
        {
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, c);
        }

        static void Fade(ParticleSystem ps, (float t, float a)[] alphaKeys, Color from, Color to)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(MakeGradient(from, to, alphaKeys));
        }

        static Gradient MakeGradient(Color from, Color to, (float t, float a)[] alphaKeys)
        {
            var g = new Gradient();
            var ak = new GradientAlphaKey[alphaKeys.Length];
            for (int i = 0; i < alphaKeys.Length; i++) ak[i] = new GradientAlphaKey(alphaKeys[i].a, alphaKeys[i].t);
            g.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) }, ak);
            return g;
        }

        static void Noise(ParticleSystem ps, float strength, float freq)
        {
            var nz = ps.noise;
            nz.enabled = true;
            nz.strength = strength;
            nz.frequency = freq;
            nz.scrollSpeed = 0.3f;
            nz.damping = true;
            nz.quality = ParticleSystemNoiseQuality.Medium;
        }

        static void Flipbook(ParticleSystem ps, int x, int y)
        {
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.mode = ParticleSystemAnimationMode.Grid;
            tsa.numTilesX = x;
            tsa.numTilesY = y;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            tsa.cycleCount = 1;
        }

        static void Collide(ParticleSystem ps, Transform plane, float bounce, float dampen)
        {
            var co = ps.collision;
            co.enabled = true;
            co.type = ParticleSystemCollisionType.Planes;
            co.SetPlane(0, plane);
            co.bounce = new ParticleSystem.MinMaxCurve(bounce * 0.8f, bounce * 1.2f);
            co.dampen = new ParticleSystem.MinMaxCurve(dampen);
            co.lifetimeLoss = 0f;
            co.radiusScale = 0.6f;
        }

        // =====================================================================
        // 程序化贴图 / 噪声
        // =====================================================================
        static Texture2D BuildTex(int w, int h, System.Func<float, float, Color> fn, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x / (float)(w - 1)) * 2f - 1f;
                    float v = (y / (float)(h - 1)) * 2f - 1f;
                    px[y * w + x] = fn(u, v);
                }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        static Texture2D BuildTex01(int w, int h, System.Func<float, float, Color> fn, string name, bool wrapClamp)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = wrapClamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = fn(x / (float)(w - 1), y / (float)(h - 1));
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        public static float ValueNoise(float x, float y)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float a = Hash(xi, yi), b = Hash(xi + 1, yi), c = Hash(xi, yi + 1), d = Hash(xi + 1, yi + 1);
            float ux = xf * xf * (3f - 2f * xf), uy = yf * yf * (3f - 2f * yf);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        static float TileValueNoiseU(float x, float y, int periodX, float seedOff)
        {
            int p = Mathf.Max(1, periodX);
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            int x0 = ((xi % p) + p) % p;
            int x1 = (x0 + 1) % p;
            int ys = yi + Mathf.FloorToInt(seedOff * 17f);
            float a = Hash(x0, ys), b = Hash(x1, ys), c = Hash(x0, ys + 1), d = Hash(x1, ys + 1);
            float ux = xf * xf * (3f - 2f * xf), uy = yf * yf * (3f - 2f * yf);
            return Mathf.Lerp(Mathf.Lerp(a, b, ux), Mathf.Lerp(c, d, ux), uy);
        }

        static float TileFbmU(float u, float v, int baseFreqU, float baseFreqV, float seed)
        {
            float sum = 0f, amp = 0.54f, norm = 0f;
            int fu = Mathf.Max(1, baseFreqU);
            float fv = baseFreqV;
            for (int o = 0; o < 3; o++)
            {
                sum += amp * TileValueNoiseU(u * fu, v * fv, fu, seed + o * 13.7f);
                norm += amp;
                fu *= 2;
                fv *= 2f;
                amp *= 0.5f;
            }
            return sum / Mathf.Max(norm, 1e-4f);
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
