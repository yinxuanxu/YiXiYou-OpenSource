using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.VFX3A
{
    /// <summary>
    /// 《忆西游》写实 3A URP 特效总成（严格对齐终版 v2 写实 3A 目标效果图，彻底摒弃页游光圈与卡通贴片）：
    /// 1. [T] 铜头铁臂：角色玄石裂纹熔金 URP 材质覆写 + 击中点高密度物理弹跳铁火星 + 贴地浅灰石灰尘浪与飞石 + 极克制透明热浪折射；
    /// 2. [H] 安身法：贴地焦炭白炽余烬裂环 Decal + 24 簇低矮随风 Houdini 真流体薄焰 + 10 簇法线受光灰黑暗烟 + 飘升细火星 + 实时暖橙点光；
    /// 3. [Z] 定身法：锁定敌怪胸前的半透明狂草熔金丝缕「定」字印 + 3 股缠身细金缚丝 + 局部透明空气折射 + 悬空静止碎石微尘 + 敌甲暖金反光；
    /// 4. [Y] 宣花聚灵葫芦：沉稳古器比例旧朱漆暗铜精雕葫芦（含悬空铜塞与垂落麻绳）+ 80 帧 Houdini 顺风紊流灰白檀香细烟 + 极克制暗金微尘；
    /// 5. [C] 落云震地：透明空气冲击折射波 + 10 簇 Houdini 体积尘浪喷涌 + 物理弹跳碎石。
    /// </summary>
    public static class Vfx3AEffectsRuntime
    {
        static Shader shRockSolid;
        static Shader shScorchRing;
        static Shader shFluidFlipbook;
        static Shader shCalligraphy;
        static Shader shGourdPbr;
        static Shader shDistortion;
        static Shader shFlowDissolve;
        static Shader shSomersaultCloud3D;
        static Shader shSomersaultCloud6Way;
        static Shader shCloudTendrilSilk;
        static Shader shSpiritAfterimage;
        static Shader shDodgeShockwaveDome;
        static Shader shStaffSpinVortex;
        static Shader shRuyiStaffGlow;
        static Shader shRuyiFlameShell;

        static Texture2D texFluidFlame;      // 16x4 Houdini real fire
        static Texture2D texGroundFlame;     // 15x4 Houdini low ground fire
        static Texture2D texWispySmoke;      // 8x8 Houdini wispy smoke
        static Texture2D texWispySmokeN;     // 8x8 Houdini smoke normal map
        static Texture2D texIncenseSmoke;    // 20x4 Houdini sandalwood incense
        static Texture2D texDustShockwave;   // 16x4 Houdini rising dust/smoke
        static Texture2D texVolCloud;        // 8x8 Houdini volumetric dust
        static Texture2D texBasaltNormals;   // Cellular basalt fracture normals
        static Texture2D texBasaltCracks;    // Ridged crack seams
        static Texture2D texImmobilizeDing;  // Authentic wild-cursive molten-gold "定"
        static Texture2D texScorchRing;      // Top-down charred charcoal + molten fissure ring
        static Texture2D texNoise;           // Seamless curl/FBM noise

        // 真实 6-Way 六向实时受光体积光影贴图对（Blender 5.3 Cycles OptiX 烘焙：Pass A=+X/-X/+Y/Alpha，Pass B=-Y/+Z/-Z/Heat）
        static Texture2D tex6WayCloudA, tex6WayCloudB;
        static Texture2D tex6WaySomersaultA, tex6WaySomersaultB;
        static Texture2D tex6WayDustA, tex6WayDustB;
        static Texture2D tex6WayIncenseA, tex6WayIncenseB;
        static Texture2D tex6WayFireA, tex6WayFireB;
        static Texture2D texCloudRibbon;
        static Texture2D texCloudStreakGlow;
        static Texture2D texLuminousCumulus;
        static Texture2D texCurlCumulusAtlas;
        static Texture2D texPillarCraterDecal;
        static Mesh[] cachedAtlasSubQuads4x4;
        static Mesh[] cachedAtlasSubQuads2x2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            shRockSolid = null;
            shScorchRing = null;
            shFluidFlipbook = null;
            shCalligraphy = null;
            shGourdPbr = null;
            shDistortion = null;
            shFlowDissolve = null;
            shSomersaultCloud3D = null;
            shSomersaultCloud6Way = null;
            shCloudTendrilSilk = null;
            shSpiritAfterimage = null;
            shDodgeShockwaveDome = null;
            shStaffSpinVortex = null;
            shRuyiStaffGlow = null;
            shRuyiFlameShell = null;

            texFluidFlame = null;
            texGroundFlame = null;
            texWispySmoke = null;
            texWispySmokeN = null;
            texIncenseSmoke = null;
            texDustShockwave = null;
            texVolCloud = null;
            texBasaltNormals = null;
            texBasaltCracks = null;
            texImmobilizeDing = null;
            texScorchRing = null;
            texNoise = null;
            tex6WayCloudA = tex6WayCloudB = null;
            tex6WaySomersaultA = tex6WaySomersaultB = null;
            tex6WayDustA = tex6WayDustB = null;
            tex6WayIncenseA = tex6WayIncenseB = null;
            tex6WayFireA = tex6WayFireB = null;
            texCloudRibbon = null;
            texCloudStreakGlow = null;
            texLuminousCumulus = null;
            texCurlCumulusAtlas = null;
            texPillarCraterDecal = null;
            cachedAtlasSubQuads4x4 = null;
            cachedAtlasSubQuads2x2 = null;
        }

        static void EnsureAssets()
        {
            if (shRockSolid == null)
                shRockSolid = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_RockSolidOverlay") ?? Shader.Find("Custom/VFX3A/RockSolidOverlay");
            if (shScorchRing == null)
                shScorchRing = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_ScorchGroundRing") ?? Shader.Find("Custom/VFX3A/ScorchGroundRing");
            if (shFluidFlipbook == null)
                shFluidFlipbook = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_HoudiniFluidFlipbook") ?? Shader.Find("Custom/VFX3A/HoudiniFluidFlipbook");
            if (shCalligraphy == null)
                shCalligraphy = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_CalligraphySeal") ?? Shader.Find("Custom/VFX3A/CalligraphySeal");
            if (shGourdPbr == null)
                shGourdPbr = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_SculptedGourdPBR") ?? Shader.Find("Custom/VFX3A/SculptedGourdPBR");
            if (shDistortion == null)
                shDistortion = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_DistortionShockwave") ?? Shader.Find("Zaomeng/VFX3A/DistortionShockwave");
            if (shFlowDissolve == null)
                shFlowDissolve = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_FlowDissolveMesh") ?? Shader.Find("Zaomeng/VFX3A/FlowDissolveMesh");
            if (shSomersaultCloud3D == null)
                shSomersaultCloud3D = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_SomersaultCloud3D") ?? Shader.Find("Custom/VFX3A/SomersaultCloud3D");
            if (shSomersaultCloud6Way == null)
                shSomersaultCloud6Way = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_SomersaultCloud6Way") ?? Shader.Find("Custom/VFX3A/SomersaultCloud6Way");
            if (shCloudTendrilSilk == null)
                shCloudTendrilSilk = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_CloudTendrilSilk") ?? Shader.Find("Custom/VFX3A/CloudTendrilSilk");
            if (shSpiritAfterimage == null)
                shSpiritAfterimage = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_SpiritAfterimage") ?? Shader.Find("Custom/VFX3A/SpiritAfterimage");
            if (shDodgeShockwaveDome == null)
                shDodgeShockwaveDome = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_DodgeShockwaveDome") ?? Shader.Find("Custom/VFX3A/DodgeShockwaveDome");
            if (shStaffSpinVortex == null)
                shStaffSpinVortex = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_StaffSpinVortex") ?? Shader.Find("Custom/VFX3A/StaffSpinVortex");
            if (shRuyiStaffGlow == null)
                shRuyiStaffGlow = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_RuyiStaffGlow") ?? Shader.Find("Custom/VFX3A/RuyiStaffGlow");
            if (shRuyiFlameShell == null)
                shRuyiFlameShell = Resources.Load<Shader>("VFX3A/Shaders/VFX3A_RuyiFlameShell") ?? Shader.Find("Custom/VFX3A/RuyiFlameShell");

            if (texFluidFlame == null) texFluidFlame = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_FluidFlame_16x4");
            if (texGroundFlame == null) texGroundFlame = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_GroundFlame_15x4");
            if (texWispySmoke == null) texWispySmoke = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_WispySmoke_8x8");
            if (texWispySmokeN == null) texWispySmokeN = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_WispySmoke_8x8_N");
            if (texIncenseSmoke == null) texIncenseSmoke = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_IncenseSmoke_20x4");
            if (texDustShockwave == null) texDustShockwave = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_DustShockwave_16x4");
            if (texVolCloud == null) texVolCloud = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_VolCloud_8x8");
            if (texBasaltNormals == null) texBasaltNormals = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_BasaltNormals");
            if (texBasaltCracks == null) texBasaltCracks = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_BasaltCracks");
            if (texImmobilizeDing == null) texImmobilizeDing = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_Immobilize_Ding");
            if (texScorchRing == null) texScorchRing = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_ScorchRing_Decal");
            if (texNoise == null) texNoise = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_NoiseFlow_Tile");

            if (tex6WayCloudA == null) tex6WayCloudA = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_6Way_VolCloud_8x8_A");
            if (tex6WayCloudB == null) tex6WayCloudB = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_6Way_VolCloud_8x8_B");
            if (tex6WaySomersaultA == null) tex6WaySomersaultA = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_6Way_SomersaultCloud_4x4_A");
            if (tex6WaySomersaultB == null) tex6WaySomersaultB = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_6Way_SomersaultCloud_4x4_B");
            if (tex6WayDustA == null) tex6WayDustA = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_6Way_ImpactDust_8x8_A");
            if (tex6WayDustB == null) tex6WayDustB = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_6Way_ImpactDust_8x8_B");
            if (tex6WayIncenseA == null) tex6WayIncenseA = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_6Way_IncenseSmoke_8x8_A");
            if (tex6WayIncenseB == null) tex6WayIncenseB = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_6Way_IncenseSmoke_8x8_B");
            if (tex6WayFireA == null) tex6WayFireA = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_6Way_EmberFire_8x8_A");
            if (tex6WayFireB == null) tex6WayFireB = Resources.Load<Texture2D>("VFX3A/Textures/VFX3A_6Way_EmberFire_8x8_B");
        }

        static bool TryConfigure6WayMaterial(Material mat, Texture2D texA, Texture2D texB, Color albedo, Color fireBounce,
            Color heatGlow, float fps, float opacity, float phaseOffset, float backScatter = 1.55f)
        {
            if (mat == null || texA == null || texB == null) return false;
            mat.SetTexture("_MainTex", texA);
            mat.SetTexture("_LightMapB", texB);
            mat.SetFloat("_Use6Way", 1f);
            mat.SetFloat("_Mode", 1f);
            mat.SetFloat("_Cols", 8f);
            mat.SetFloat("_Rows", 8f);
            mat.SetFloat("_FPS", fps);
            mat.SetFloat("_PhaseOffset", phaseOffset);
            mat.SetColor("_TintColor", albedo);
            mat.SetColor("_FireBounceColor", fireBounce);
            mat.SetColor("_HeatEmissionColor", heatGlow);
            mat.SetFloat("_BackScatterGain", backScatter);
            mat.SetFloat("_Opacity", opacity);
            return true;
        }

        public static bool IsReady()
        {
            EnsureAssets();
            return shFluidFlipbook != null && shScorchRing != null;
        }

        /// <summary>供 IronBodyAbility 调用：创建 URP 写实玄石裂纹熔金角色覆写材质（零拓扑改动）。</summary>
        public static Material CreateRockSolidMaterial(Vector3 initialImpactPos)
        {
            EnsureAssets();
            if (shRockSolid == null) return null;
            var mat = new Material(shRockSolid);
            if (texBasaltNormals != null) mat.SetTexture("_BasaltNormalTex", texBasaltNormals);
            if (texBasaltCracks != null) mat.SetTexture("_CrackTex", texBasaltCracks);
            mat.SetVector("_ImpactWorldPos", new Vector4(initialImpactPos.x, initialImpactPos.y, initialImpactPos.z, 0f));
            mat.SetFloat("_ImpactGlow", 0.75f);
            mat.SetFloat("_Fade", 1f);
            return mat;
        }

        /// <summary>供 Afterimage 调用：创建黑神话 V5「聚形散气」金烟虚影残像材质（双指数菲涅尔 + 轮廓侵蚀黑体余烬溶解）。</summary>
        public static Material CreateSpiritAfterimageMaterial(Color tint)
        {
            EnsureAssets();
            if (shSpiritAfterimage == null) return null;
            var mat = new Material(shSpiritAfterimage);
            Color hdrRim = new Color(
                Mathf.Clamp(tint.r * 4.10f, 1.60f, 4.60f),
                Mathf.Clamp(tint.g * 3.15f, 1.05f, 3.40f),
                Mathf.Clamp(tint.b * 2.10f, 0.45f, 2.20f),
                1f);
            mat.SetColor("_RimTightColor", hdrRim);
            mat.SetColor("_RimSoftColor", new Color(1.60f, 0.92f, 0.28f, 1f));
            mat.SetColor("_CoreSmokeColor", new Color(0.30f, 0.19f, 0.09f, 1f));
            mat.SetColor("_BurnCoreColor", new Color(3.95f, 2.35f, 0.68f, 1f));
            mat.SetColor("_BurnOuterColor", new Color(0.44f, 0.22f, 0.08f, 1f));
            mat.SetFloat("_Dissolve01", 0f);
            mat.SetFloat("_Opacity", Mathf.Clamp(tint.a * 1.45f, 0.78f, 0.96f));
            return mat;
        }

        /// <summary>供 StaffFocusStanceSystem 调用：创建黑神话 V12 破风切气薄纱风轮材质（双层严锁 28 rad/s + 独立相位与队列分离）。</summary>
        public static Material CreateStaffSpinVortexMaterial(bool outerLayer, float phaseOffset = 0f, int queueOverride = -1)
        {
            EnsureAssets();
            if (shStaffSpinVortex == null) return null;
            var mat = new Material(shStaffSpinVortex);
            mat.SetColor("_AirMistColor", outerLayer ? new Color(0.86f, 0.90f, 0.95f, 1f) : new Color(0.93f, 0.96f, 0.99f, 1f));
            mat.SetColor("_ShearCrestColor", new Color(1.68f, 1.72f, 1.78f, 1f));
            mat.SetColor("_StaffGhostColor", new Color(0.92f, 0.74f, 0.42f, 1f));
            mat.SetColor("_AirShadowColor", new Color(0.16f, 0.22f, 0.30f, 1f));
            mat.SetFloat("_SpinSpeed", 29.32f);
            mat.SetFloat("_PhaseOffset", phaseOffset);
            mat.SetFloat("_Opacity", outerLayer ? 0.30f : 0.44f);
            mat.SetFloat("_RefractStrength", outerLayer ? 0.0f : 0.012f);
            mat.SetFloat("_SoftDepth", 0.36f);
            mat.SetFloat("_LayerMode", outerLayer ? 1f : 0f);
            // V12 FIX: Distinct RenderQueue per disc (3012 inner refraction -> 3013 outer -> 3014 mid pure alpha — ZERO overwrite!)
            mat.renderQueue = queueOverride > 0 ? queueOverride : (outerLayer ? 3013 : 3012);
            return mat;
        }

        /// <summary>供 WukongActionPerformanceDirector 立棍势调用：创建 V5 黑体火脉雕塑神兵材质（保留 60%+ 锻铁古金质感）。</summary>
        public static Material CreateRuyiStaffGlowMaterial()
        {
            EnsureAssets();
            if (shRuyiStaffGlow == null) return null;
            var mat = new Material(shRuyiStaffGlow);
            mat.SetColor("_ShaftColor", new Color(0.068f, 0.052f, 0.048f, 1f));
            mat.SetColor("_GoldCapColor", new Color(0.50f, 0.35f, 0.14f, 1f));
            mat.SetColor("_FireCrimson", new Color(2.15f, 0.24f, 0.018f, 1f));
            mat.SetColor("_FireMolten", new Color(3.70f, 1.15f, 0.07f, 1f));
            mat.SetColor("_FireCore", new Color(5.40f, 4.10f, 1.55f, 1f));
            mat.SetFloat("_EnergyPulse", 1.18f);
            mat.SetFloat("_FlowSpeed", 2.05f);
            return mat;
        }

        /// <summary>供 WukongActionPerformanceDirector 立棍势调用：创建 V8 ACES 饱和熔金赤焰 360° 贴棒流体火鞘材质。</summary>
        public static Material CreateRuyiFlameShellMaterial()
        {
            EnsureAssets();
            if (shRuyiFlameShell == null) return null;
            var mat = new Material(shRuyiFlameShell);
            if (texNoise != null) mat.SetTexture("_MainTex", texNoise);
            mat.SetColor("_FlameOuter", new Color(2.25f, 0.14f, 0.006f, 1f));
            mat.SetColor("_FlameMid", new Color(3.15f, 0.72f, 0.022f, 1f));
            mat.SetColor("_FlameCore", new Color(4.85f, 3.15f, 0.92f, 1f));
            mat.SetColor("_SmokeRootColor", new Color(0.060f, 0.028f, 0.022f, 1f));
            mat.SetFloat("_ScrollSpeed", 3.20f);
            mat.SetFloat("_Opacity", 0.92f);
            return mat;
        }

        /// <summary>供 WukongActionPerformanceDirector 立棍势调用：在非倾斜地面节点挂接居中熔岩龟裂冲击坑 Decal（1.15m 紧致半径，绝非 4.3m 空心安身圈！）。</summary>
        public static GameObject CreatePillarBaseScorchDecal(Transform groundParent, out Material decalMat)
        {
            EnsureAssets();
            decalMat = null;
            if (shScorchRing == null || groundParent == null) return null;
            decalMat = new Material(shScorchRing);
            decalMat.SetTexture("_MainTex", GetOrBuildPillarCraterDecalTexture());
            if (texNoise != null) decalMat.SetTexture("_NoiseTex", texNoise);
            decalMat.SetFloat("_Reveal", 1f);
            decalMat.SetFloat("_EmberGain", 1.18f);
            decalMat.SetFloat("_SootStrength", 0.90f);
            decalMat.SetFloat("_Fade", 0.95f);
            var decalGo = CreateMeshChild(groundParent, "PillarBaseScorchDecal", Vfx3AMeshFactory.GetFlatDisc(), decalMat);
            decalGo.transform.localPosition = new Vector3(0f, 0.025f, 0f);
            decalGo.transform.localRotation = Quaternion.identity;
            decalGo.transform.localScale = Vector3.one * 1.15f;
            return decalGo;
        }

        /// <summary>HLSL-equivalent smoothstep(edge0, edge1, x) returning [0, 1] (unlike Unity Mathf.SmoothStep(from, to, t)).</summary>
        static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(edge1 - edge0, 1e-5f));
            return t * t * (3f - 2f * t);
        }

        static Texture2D GetOrBuildPillarCraterDecalTexture()
        {
            if (texPillarCraterDecal != null) return texPillarCraterDecal;
            const int sz = 256;
            texPillarCraterDecal = new Texture2D(sz, sz, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "VFX3A_PillarMoltenCraterDecal",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 0.98f)
                    {
                        px[y * sz + x] = Color.clear;
                        continue;
                    }
                    float az = Mathf.Atan2(dy, dx);
                    float nA = Mathf.PerlinNoise(dx * 4.2f + 5.1f, dy * 4.2f + 8.3f);
                    float nB = Mathf.PerlinNoise(dx * 9.5f + 12.7f, dy * 9.5f + 3.4f);
                    float warp = (nA * 0.65f + nB * 0.35f) * 2.8f;

                    // 居中白炽灼心 + 12 道不规则放射状分支玄岩熔岩地裂纹（对齐 ref_pili 第 1 格立棍插地灼坑！）
                    float coreHot = Mathf.Exp(-r * r * 16.0f);
                    float crk1 = 1f - SmoothStep01(0.0f, 0.14f, Mathf.Abs(Mathf.Sin(az * 5.0f + warp * 1.35f)));
                    float crk2 = 1f - SmoothStep01(0.0f, 0.11f, Mathf.Abs(Mathf.Sin(az * 8.0f - warp * 1.15f + 1.4f)));
                    float crkEnv = Mathf.Exp(-r * r * 2.4f) * (1f - SmoothStep01(0.74f, 0.96f, r));
                    float ember = Mathf.Clamp01((coreHot * 0.98f + (crk1 * 0.88f + crk2 * 0.64f) * crkEnv * (0.45f + 0.55f * nA)));

                    // 紧致炭黑焦尘底晕（边缘 100% 柔和归零，零硬圆框）
                    float soot = (1f - SmoothStep01(0.28f, 0.94f, r + (nA - 0.5f) * 0.24f)) * (0.58f + 0.42f * nB);
                    float alpha = Mathf.Clamp01(Mathf.Max(soot * 0.92f, ember));
                    px[y * sz + x] = new Color(ember, ember * 0.90f, ember * 0.72f, alpha);
                }
            }
            texPillarCraterDecal.SetPixels(px);
            texPillarCraterDecal.Apply(false, true);
            return texPillarCraterDecal;
        }

        /// <summary>供 Afterimage 完美闪避调用：生成黑神话 V6「聚形散气」3D 半透明丝绒墨烟折射穹顶 + 散逸金雾 + 多尺度焦外余烬。</summary>
        public static void SpawnSpiritDodgeAuraBurst(Vector3 worldPos)
        {
            EnsureAssets();
            Shader smokeSh = RuntimeMaterials.PreferredSmokeParticleShader;
            Shader addSh = RuntimeMaterials.PreferredAdditiveParticleShader;
            Texture2D sparkTex = GetOrBuildCloudStreakTexture();

            var root = new GameObject("VFX3A_SpiritDodgeAura");
            root.transform.position = worldPos + Vector3.up * 0.92f;
            var anim = root.AddComponent<Vfx3AParryAnim>();
            anim.totalDuration = 0.92f;
            anim.startDomeScale = 1.25f;
            anim.maxDomeScale = 2.85f;
            anim.domeDuration = 0.68f;

            // 1. V11 双通道真全向球壳水墨冲击穹顶（完全杜绝 _CameraOpaqueTexture 抹除猴哥残影 + 补齐完整上下半球托底！）
            //    Pass 0 (Queue 3013 BEFORE SpiritAfterimage 3014): 仅做背景折射棱镜，绝不擦除残影！
            //    Pass 1 (Queue 3015 AFTER SpiritAfterimage 3014): 纯 Alpha 前景下半圆水墨暖琥珀烟云 + 上弧绯红墨芒，真正包覆残影！
            if (shDodgeShockwaveDome != null)
            {
                Mesh fullSphere = Vfx3AMeshFactory.GetShockwaveSphere();
                var refrMat = new Material(shDodgeShockwaveDome);
                if (texNoise != null) refrMat.SetTexture("_SmokeTex", texNoise);
                else if (texWispySmoke != null) refrMat.SetTexture("_SmokeTex", texWispySmoke);
                refrMat.SetFloat("_RefractStrength", 0.032f);
                refrMat.SetFloat("_ChromaticOffset", 0.0040f);
                refrMat.SetFloat("_Expand01", 0.14f);
                refrMat.SetFloat("_Opacity", 0.96f);
                refrMat.SetFloat("_SoftDepth", 0.42f);
                refrMat.SetFloat("_ShellPass", 0f);
                refrMat.renderQueue = 3013;
                anim.domeTf = CreateMeshChild(root.transform, "Dodge3DRefractionSpherePre", fullSphere, refrMat).transform;
                anim.domeTf.localScale = Vector3.one * anim.startDomeScale;
                anim.domeMat = refrMat;

                var frontMat = new Material(shDodgeShockwaveDome);
                if (texNoise != null) frontMat.SetTexture("_SmokeTex", texNoise);
                else if (texWispySmoke != null) frontMat.SetTexture("_SmokeTex", texWispySmoke);
                frontMat.SetColor("_InkSmokeColor", new Color(0.026f, 0.024f, 0.030f, 1f));
                frontMat.SetColor("_RimSparkColor", new Color(2.05f, 1.12f, 0.34f, 1f));
                frontMat.SetColor("_CrimsonArcColor", new Color(3.85f, 0.30f, 0.06f, 1f));
                frontMat.SetFloat("_Expand01", 0.14f);
                frontMat.SetFloat("_Opacity", 0.96f);
                frontMat.SetFloat("_SoftDepth", 0.42f);
                frontMat.SetFloat("_ShellPass", 1f);
                frontMat.renderQueue = 3015;
                anim.domeFrontTf = CreateMeshChild(root.transform, "Dodge3DInkFireSpherePost", fullSphere, frontMat).transform;
                anim.domeFrontTf.localScale = Vector3.one * (anim.startDomeScale * 1.015f);
                anim.domeFrontMat = frontMat;
            }

            // 2. 轻盈飘升的金色魂气细雾（复用 8x8 真实流体细烟，柔和逸散不糊底）
            var smokeGo = new GameObject("DodgeEtherealVapor");
            smokeGo.transform.SetParent(root.transform, false);
            var sp = smokeGo.AddComponent<ParticleSystem>();
            sp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = sp.main;
            sm.loop = false;
            sm.playOnAwake = false;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.82f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.35f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.58f, 1.15f);
            sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sm.gravityModifier = -0.18f;
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.96f, 0.72f, 0.30f, 0.36f),
                new Color(0.24f, 0.18f, 0.12f, 0.28f));
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var sem = sp.emission; sem.enabled = false;
            var ssh = sp.shape; ssh.shapeType = ParticleSystemShapeType.Sphere; ssh.radius = 0.42f;
            var snoise = sp.noise; snoise.enabled = true; snoise.strength = 0.48f; snoise.frequency = 1.25f;
            var scol = sp.colorOverLifetime; scol.enabled = true;
            var sgrad = new Gradient();
            sgrad.SetKeys(
                new[] { new GradientColorKey(new Color(1.00f, 0.82f, 0.42f), 0f), new GradientColorKey(new Color(0.22f, 0.16f, 0.12f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.46f, 0.18f), new GradientAlphaKey(0f, 1f) });
            scol.color = sgrad;
            // V13 FIX (Bug #3): Properly slice 20x4 Houdini incense flipbook (or 2x2 curl atlas fallback) so particles NEVER render an 80-cell wallpaper grid!
            bool usingIncenseSheet = texIncenseSmoke != null;
            var stsa = sp.textureSheetAnimation;
            stsa.enabled = true;
            stsa.numTilesX = usingIncenseSheet ? 20 : 2;
            stsa.numTilesY = usingIncenseSheet ? 4 : 2;
            stsa.animation = ParticleSystemAnimationType.WholeSheet;
            stsa.startFrame = new ParticleSystem.MinMaxCurve(0f, usingIncenseSheet ? 0.30f : 0.99f);
            stsa.frameOverTime = usingIncenseSheet
                ? new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.99f))
                : new ParticleSystem.MinMaxCurve(0f, 0f);
            var spr = smokeGo.GetComponent<ParticleSystemRenderer>();
            var smokeMat = new Material(smokeSh) { mainTexture = usingIncenseSheet ? texIncenseSmoke : GetOrBuildCurlCumulusAtlas() };
            Vfx.ApplyColor(smokeMat, Color.white);
            // V13 FIX (Bug #4): Render Queue 3016 strictly AFTER Dodge3DRefractionSpherePre (3013) & Dodge3DInkFireSpherePost (3015) — ZERO OpaqueTexture erasure!
            smokeMat.renderQueue = 3016;
            spr.sharedMaterial = smokeMat;
            spr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            anim.extraMats.Add(smokeMat);
            sp.Emit(12);

            // 3. V6 多尺度焦外飘散星屑与黑体冷却余烬（Billboard + Curl Noise 湍流曲线飘升，彻底淘汰生硬火柴棍直线！）
            var embGo = new GameObject("DodgeBokehEmbers");
            embGo.transform.SetParent(root.transform, false);
            var ep = embGo.AddComponent<ParticleSystem>();
            ep.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var em = ep.main;
            em.loop = false;
            em.playOnAwake = false;
            em.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            em.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 2.15f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.088f);
            em.gravityModifier = -0.32f;
            em.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.96f, 0.78f, 0.96f),
                new Color(1.00f, 0.56f, 0.14f, 0.86f));
            em.simulationSpace = ParticleSystemSimulationSpace.World;
            var eem = ep.emission; eem.enabled = false;
            var esh = ep.shape; esh.shapeType = ParticleSystemShapeType.Sphere; esh.radius = 0.55f;
            var enoise = ep.noise;
            enoise.enabled = true;
            enoise.strength = 0.85f;
            enoise.frequency = 1.65f;
            enoise.scrollSpeed = 0.95f;
            var ecol = ep.colorOverLifetime; ecol.enabled = true;
            var egrad = new Gradient();
            egrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.96f, 0.78f), 0.00f),
                    new GradientColorKey(new Color(1.00f, 0.54f, 0.12f), 0.52f),
                    new GradientColorKey(new Color(0.68f, 0.14f, 0.03f), 1.00f)
                },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.14f), new GradientAlphaKey(0f, 1f) });
            ecol.color = egrad;
            var epr = embGo.GetComponent<ParticleSystemRenderer>();
            epr.renderMode = ParticleSystemRenderMode.Stretch;
            epr.lengthScale = 2.4f;
            epr.velocityScale = 0.055f;
            var embMat = new Material(addSh) { mainTexture = sparkTex };
            Vfx.ApplyColor(embMat, Color.white);
            // V13 FIX (Bug #4): Queue 3017 strictly AFTER refraction pass (3013) & front ink dome (3015) so embers NEVER get erased!
            embMat.renderQueue = 3017;
            epr.sharedMaterial = embMat;
            epr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            anim.extraMats.Add(embMat);
            ep.Emit(52);
        }

        static GameObject CreateMeshChild(Transform parent, string name, Mesh mesh, Material mat, bool castShadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = castShadows;
            return go;
        }

        static Material CreateSoftParticleMat(bool additive)
        {
            Shader sh = additive
                ? (Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Sprites/Default"))
                : (Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Zaomeng/SoftSmokeParticle") ?? Shader.Find("Sprites/Default"));
            var m = new Material(sh);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f); // Transparent
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f); // 2=Additive, 0=Alpha
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.renderQueue = 3015;
            return m;
        }

        // =========================================================================
        // 1. [T] 铜头铁臂 · 完美弹反（玄石碎石尘浪 + 物理弹跳铁火星 + 透明热浪微折射）
        // =========================================================================
        public static GameObject SpawnParry3A(Vector3 impactPt, Vector3 groundPt)
        {
            if (!IsReady()) return null;

            var root = new GameObject("VFX3A_IronBodyParry");
            root.transform.position = impactPt;
            var anim = root.AddComponent<Vfx3AParryAnim>();

            // A. 纯透明局部空气热浪微折射（_RimColor 设为 0，绝不出现发光荧光大圆环！）
            if (shDistortion != null)
            {
                var domeMat = new Material(shDistortion);
                if (texNoise != null) domeMat.SetTexture("_NoiseTex", texNoise);
                domeMat.SetColor("_RimColor", new Color(0f, 0f, 0f, 0f));
                domeMat.SetFloat("_DistortStrength", 0.026f);
                domeMat.SetFloat("_FresnelPower", 2.8f);
                anim.domeTf = CreateMeshChild(root.transform, "AirHeatRefraction", Vfx3AMeshFactory.GetShockwaveDome(), domeMat).transform;
                anim.domeMat = domeMat;
                anim.maxDomeScale = 3.2f;
            }

            // B. 击中点高密度物理弹跳细铁火星（140 颗带重力与地面反弹，白炽金 -> 深橙灰烬）
            var sparkGo = new GameObject("MetallicSlagSparks");
            sparkGo.transform.SetParent(root.transform, false);
            var sp = sparkGo.AddComponent<ParticleSystem>();
            var sm = sp.main;
            sm.loop = false;
            sm.playOnAwake = false;
            sm.duration = 0.75f;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.68f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(4.2f, 11.8f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.055f);
            sm.gravityModifier = 1.95f;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var sem = sp.emission; sem.enabled = false;
            var ssh = sp.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 58f;
            ssh.radius = 0.08f;
            var sdamp = sp.limitVelocityOverLifetime;
            sdamp.enabled = true;
            sdamp.dampen = 0.14f;
            var scoll = sp.collision;
            scoll.enabled = true;
            scoll.type = ParticleSystemCollisionType.World;
            scoll.bounce = 0.42f;
            scoll.dampen = 0.35f;
            scoll.lifetimeLoss = 0.2f;
            var scol = sp.colorOverLifetime;
            scol.enabled = true;
            var sgrad = new Gradient();
            sgrad.SetKeys(
                new[] { new GradientColorKey(new Color(1.0f, 0.96f, 0.78f), 0f), new GradientColorKey(new Color(1.0f, 0.54f, 0.12f), 0.45f), new GradientColorKey(new Color(0.55f, 0.14f, 0.03f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.92f, 0.55f), new GradientAlphaKey(0f, 1f) });
            scol.color = sgrad;
            var spr = sparkGo.GetComponent<ParticleSystemRenderer>();
            spr.renderMode = ParticleSystemRenderMode.Stretch;
            spr.lengthScale = 4.6f;
            spr.velocityScale = 0.038f;
            var sparkMat = CreateSoftParticleMat(true);
            spr.sharedMaterial = sparkMat;
            spr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            anim.extraMats.Add(sparkMat);
            sp.Emit(145);

            // C. 脚下贴地浅灰石灰尘浪（8 簇 Houdini 法线受光体积尘云，低矮扩散绝不挡人）
            Texture2D dustTex = texWispySmoke != null ? texWispySmoke : texVolCloud;
            if (dustTex != null)
            {
                anim.dustLocalY = groundPt.y - impactPt.y + 0.02f;
                anim.dustTransforms = new Transform[8];
                anim.dustMats = new Material[8];
                for (int i = 0; i < 8; i++)
                {
                    var dMat = new Material(shFluidFlipbook);
                    dMat.SetTexture("_MainTex", dustTex);
                    if (texWispySmokeN != null && dustTex == texWispySmoke)
                    {
                        dMat.SetTexture("_NormalTex", texWispySmokeN);
                        dMat.SetFloat("_UseNormal", 1f);
                    }
                    dMat.SetFloat("_Mode", 1f); // Lit Smoke/Dust
                    dMat.SetFloat("_Cols", 8f);
                    dMat.SetFloat("_Rows", 8f);
                    dMat.SetFloat("_FPS", 26f);
                    dMat.SetFloat("_PhaseOffset", i * 0.13f);
                    dMat.SetColor("_TintColor", new Color(0.68f, 0.65f, 0.60f, 1f));
                    dMat.SetColor("_FireBounceColor", new Color(0.85f, 0.45f, 0.14f, 0.18f));
                    dMat.SetFloat("_Opacity", 0.52f);
                    dMat.SetFloat("_WindStrength", 0.08f);

                    var dGo = CreateMeshChild(root.transform, $"LimestoneDust_{i}", Vfx3AMeshFactory.GetUprightQuad(), dMat);
                    dGo.transform.position = groundPt + Vector3.up * 0.02f;
                    dGo.AddComponent<Vfx3ABillboardY>();
                    anim.dustTransforms[i] = dGo.transform;
                    anim.dustMats[i] = dMat;
                }
            }

            // D. 脚边崩飞的细小暗色玄石碎渣（物理重力弹跳）
            var chipGo = new GameObject("StoneChips");
            chipGo.transform.SetParent(root.transform, false);
            chipGo.transform.position = groundPt + Vector3.up * 0.12f;
            var cp = chipGo.AddComponent<ParticleSystem>();
            var cm = cp.main;
            cm.loop = false;
            cm.playOnAwake = false;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            cm.gravityModifier = 2.2f;
            cm.startColor = new Color(0.18f, 0.17f, 0.16f, 0.92f);
            cm.simulationSpace = ParticleSystemSimulationSpace.World;
            var cem = cp.emission; cem.enabled = false;
            var csh = cp.shape; csh.shapeType = ParticleSystemShapeType.Hemisphere; csh.radius = 0.42f;
            var ccoll = cp.collision; ccoll.enabled = true; ccoll.type = ParticleSystemCollisionType.World; ccoll.bounce = 0.35f;
            var cpr = chipGo.GetComponent<ParticleSystemRenderer>();
            var chipMat = CreateSoftParticleMat(false);
            cpr.sharedMaterial = chipMat;
            anim.extraMats.Add(chipMat);
            cp.Emit(24);

            // E. 接触点克制暖橙反光（仅照亮肩甲与近处石栏，0.24s 利落衰减）
            var lGo = new GameObject("ParryContactLight");
            lGo.transform.SetParent(root.transform, false);
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.62f, 0.24f);
            lt.range = 4.6f;
            lt.intensity = 4.2f;
            anim.flashLight = lt;

            return root;
        }

        // =========================================================================
        // 2. [H] 安身法 · 燃灰禁域（贴地焦炭裂环 + 低矮随风真烟火 + 暖橙环境光）
        // =========================================================================
        public static GameObject SpawnSafeCircle3A(Vector3 groundPos, float radius, float duration)
        {
            if (!IsReady()) return null;

            var root = new GameObject("VFX3A_SafeCircleSanctuary");
            root.transform.position = groundPos;
            var anim = root.AddComponent<Vfx3ASafeCircleAnim>();
            anim.duration = duration;

            // A. 贴地焦炭白炽余烬裂环（真实压暗石砖并透出灼热熔岩缝，彻底替代几何符盘！）
            var scorchMat = new Material(shScorchRing);
            if (texScorchRing != null) scorchMat.SetTexture("_MainTex", texScorchRing);
            if (texNoise != null) scorchMat.SetTexture("_NoiseTex", texNoise);
            scorchMat.SetFloat("_Reveal", 0f);
            scorchMat.SetFloat("_Fade", 1f);
            var scorchGo = CreateMeshChild(root.transform, "ScorchGroundRing", Vfx3AMeshFactory.GetFlatDisc(), scorchMat);
            scorchGo.transform.localPosition = Vector3.up * 0.04f;
            // Decal 环半径在 UV 中约占 0.78，略微放大对齐真实 gameplay 半径
            scorchGo.transform.localScale = Vector3.one * (radius * 1.26f);
            anim.scorchMat = scorchMat;

            // B. 24 簇低矮不规则 Houdini 真流体薄焰（逐点贴合石阶，随山风向右偏折）
            Vector3 windDir = new Vector3(0.32f, 0.04f, 0.08f);
            Texture2D fireTexA = texGroundFlame != null ? texGroundFlame : texFluidFlame;
            Texture2D fireTexB = texFluidFlame != null ? texFluidFlame : texGroundFlame;
            if (fireTexA != null)
            {
                const int flameCount = 24;
                anim.flameMats = new Material[flameCount];
                for (int i = 0; i < flameCount; i++)
                {
                    float ang = (Mathf.PI * 2f * i) / flameCount + Random.Range(-0.07f, 0.07f);
                    float rJitter = radius * Random.Range(0.95f, 1.03f);
                    Vector3 sample = groundPos + new Vector3(Mathf.Cos(ang) * rJitter, 0f, Mathf.Sin(ang) * rJitter);
                    if (Physics.Raycast(sample + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 6.0f, ~0, QueryTriggerInteraction.Ignore))
                        sample = hit.point - Vector3.up * 0.03f;

                    bool useB = (i % 3 == 0) && fireTexB != null;
                    var fMat = new Material(shFluidFlipbook);
                    fMat.SetTexture("_MainTex", useB ? fireTexB : fireTexA);
                    fMat.SetFloat("_Mode", 0f); // Real Houdini Fire
                    fMat.SetFloat("_Cols", useB ? 16f : 15f);
                    fMat.SetFloat("_Rows", 4f);
                    fMat.SetFloat("_FPS", Random.Range(22f, 30f));
                    fMat.SetFloat("_PhaseOffset", Random.value);
                    fMat.SetFloat("_EmissionGain", Random.Range(1.85f, 2.35f));
                    fMat.SetFloat("_Opacity", 0.92f);
                    fMat.SetFloat("_SoftDepth", 0.35f);
                    fMat.SetVector("_WindDir", new Vector4(windDir.x, windDir.y, windDir.z, 0f));
                    fMat.SetFloat("_WindStrength", Random.Range(0.22f, 0.38f));
                    fMat.SetFloat("_Fade", 0f);

                    var fGo = CreateMeshChild(root.transform, $"HoudiniFire_{i}", Vfx3AMeshFactory.GetUprightQuad(), fMat);
                    fGo.transform.position = sample;
                    // 低矮错落（膝盖高度为主），绝不做成齐腰卡通墙！
                    float wScale = Random.Range(0.72f, 1.18f);
                    float hScale = Random.Range(0.52f, 1.02f);
                    fGo.transform.localScale = new Vector3(wScale, hScale, wScale);
                    fGo.AddComponent<Vfx3ABillboardY>();
                    anim.flameMats[i] = fMat;
                }
            }

            // C. 10 簇灰黑体积浓烟（Houdini 法线受光烟卷，底部承接火圈暖橙反光，迎风飘散）
            Texture2D smokeTex = texWispySmoke != null ? texWispySmoke : texDustShockwave;
            if (smokeTex != null)
            {
                const int smokeCount = 10;
                anim.smokeMats = new Material[smokeCount];
                bool isWispy = smokeTex == texWispySmoke;
                for (int i = 0; i < smokeCount; i++)
                {
                    float ang = (Mathf.PI * 2f * i) / smokeCount + Random.Range(-0.15f, 0.15f);
                    Vector3 sample = groundPos + new Vector3(Mathf.Cos(ang) * radius, 0.18f, Mathf.Sin(ang) * radius);
                    if (Physics.Raycast(sample + Vector3.up * 2.2f, Vector3.down, out RaycastHit hit, 5.5f, ~0, QueryTriggerInteraction.Ignore))
                        sample = hit.point + Vector3.up * 0.16f;

                    var sMat = new Material(shFluidFlipbook);
                    if (!TryConfigure6WayMaterial(sMat, tex6WayFireA, tex6WayFireB,
                        new Color(0.16f, 0.14f, 0.13f, 1f), new Color(1.0f, 0.44f, 0.12f, 0.56f),
                        new Color(2.2f, 0.78f, 0.18f, 0.62f), Random.Range(15f, 21f), 0.66f, Random.value, 1.45f))
                    {
                        sMat.SetTexture("_MainTex", smokeTex);
                        if (isWispy && texWispySmokeN != null)
                        {
                            sMat.SetTexture("_NormalTex", texWispySmokeN);
                            sMat.SetFloat("_UseNormal", 1f);
                        }
                        sMat.SetFloat("_Mode", 1f); // Lit Volumetric Dark Smoke
                        sMat.SetFloat("_Cols", isWispy ? 8f : 16f);
                        sMat.SetFloat("_Rows", isWispy ? 8f : 4f);
                        sMat.SetFloat("_FPS", Random.Range(14f, 20f));
                        sMat.SetFloat("_PhaseOffset", Random.value);
                        sMat.SetColor("_TintColor", new Color(0.14f, 0.13f, 0.13f, 1f)); // Charcoal smoke
                        sMat.SetColor("_FireBounceColor", new Color(1.0f, 0.42f, 0.12f, 0.48f));
                        sMat.SetFloat("_Opacity", 0.56f);
                    }
                    sMat.SetVector("_WindDir", new Vector4(windDir.x * 1.4f, 0.12f, windDir.z * 1.4f, 0f));
                    sMat.SetFloat("_WindStrength", 0.42f);
                    sMat.SetFloat("_Fade", 0f);

                    var sGo = CreateMeshChild(root.transform, $"CharcoalSmoke_{i}", Vfx3AMeshFactory.GetUprightQuad(), sMat);
                    sGo.transform.position = sample;
                    float sz = Random.Range(1.25f, 1.85f);
                    sGo.transform.localScale = new Vector3(sz, sz * 1.15f, sz);
                    sGo.AddComponent<Vfx3ABillboardY>();
                    anim.smokeMats[i] = sMat;
                }
            }

            // D. 随风飘升的细碎灼热火星与炭灰（连续粒子流）
            var emberGo = new GameObject("WindDriftingEmbers");
            emberGo.transform.SetParent(root.transform, false);
            emberGo.transform.localPosition = Vector3.up * 0.08f;
            var ep = emberGo.AddComponent<ParticleSystem>();
            var emMain = ep.main;
            emMain.loop = true;
            emMain.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.3f);
            emMain.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
            emMain.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.048f);
            emMain.gravityModifier = -0.18f;
            emMain.simulationSpace = ParticleSystemSimulationSpace.World;
            var emRate = ep.emission; emRate.rateOverTime = 42f;
            var emSh = ep.shape;
            emSh.shapeType = ParticleSystemShapeType.Donut;
            emSh.radius = radius;
            emSh.donutRadius = 0.18f;
            emSh.rotation = new Vector3(90f, 0f, 0f);
            var emVel = ep.velocityOverLifetime;
            emVel.enabled = true;
            emVel.space = ParticleSystemSimulationSpace.World;
            emVel.x = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            emVel.y = new ParticleSystem.MinMaxCurve(0.45f, 1.1f);
            emVel.z = new ParticleSystem.MinMaxCurve(0.05f, 0.28f);
            var emNoise = ep.noise;
            emNoise.enabled = true;
            emNoise.strength = 0.45f;
            emNoise.frequency = 1.4f;
            var emCol = ep.colorOverLifetime;
            emCol.enabled = true;
            var egrad = new Gradient();
            egrad.SetKeys(
                new[] { new GradientColorKey(new Color(1.0f, 0.85f, 0.35f), 0f), new GradientColorKey(new Color(1.0f, 0.38f, 0.08f), 0.6f), new GradientColorKey(new Color(0.25f, 0.08f, 0.04f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.15f), new GradientAlphaKey(0f, 1f) });
            emCol.color = egrad;
            var epr = emberGo.GetComponent<ParticleSystemRenderer>();
            var emberMat = CreateSoftParticleMat(true);
            epr.sharedMaterial = emberMat;
            anim.extraMats.Add(emberMat);
            anim.emberPs = ep;

            // E. 低位实时暖橙篝火点光（真实打亮悟空靴甲、袍摆、猴尾与石砖边缘）
            var lGo = new GameObject("SanctuaryHearthLight");
            lGo.transform.SetParent(root.transform, false);
            lGo.transform.localPosition = Vector3.up * 0.68f;
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.48f, 0.14f);
            lt.range = radius * 2.9f;
            lt.intensity = 3.2f;
            anim.hearthLight = lt;

            return root;
        }

        // =========================================================================
        // 3. [Z] 定身法 · 佛道封禁（半透明熔金狂草「定」+ 缠身细金缚丝 + 静止碎石）
        // =========================================================================
        public static GameObject SpawnImmobilizeSeal3A(Vector3 pos, float size)
        {
            if (!IsReady() || shCalligraphy == null) return null;

            var root = new GameObject("VFX3A_ImmobilizeSeal");
            root.transform.position = pos;
            var anim = root.AddComponent<Vfx3AImmobilizeAnim>();

            // A. 半透明熔金丝缕狂草「定」字印（永远轻贴在敌人胸前朝向镜头，透出背后敌甲纹理！）
            var sealMat = new Material(shCalligraphy);
            if (texImmobilizeDing != null) sealMat.SetTexture("_MainTex", texImmobilizeDing);
            if (texNoise != null) sealMat.SetTexture("_NoiseTex", texNoise);
            sealMat.SetFloat("_Translucency", 0.78f);
            sealMat.SetFloat("_Dissolve", 0.95f);
            sealMat.SetFloat("_Fade", 1f);
            var sealGo = CreateMeshChild(root.transform, "CalligraphyDingSeal", Vfx3AMeshFactory.GetCenteredQuad(), sealMat);
            float sealScale = Mathf.Clamp(size * 0.72f, 0.95f, 1.95f);
            sealGo.transform.localScale = Vector3.one * sealScale;
            var bb = sealGo.AddComponent<Vfx3ACameraFrontOffset>();
            bb.forwardOffset = Mathf.Clamp(size * 0.28f, 0.36f, 0.72f);
            anim.sealMat = sealMat;
            anim.sealTf = sealGo.transform;
            anim.baseSealScale = sealScale;

            // B. 缠绕敌人躯干四肢的 3 股极细熔金缚丝（彻底替代几何圆柱牢笼！）
            if (shFlowDissolve != null)
            {
                var threadMat = new Material(shFlowDissolve);
                if (texNoise != null) threadMat.SetTexture("_NoiseTex", texNoise);
                threadMat.SetColor("_MainColor", new Color(3.0f, 1.9f, 0.55f, 1f));
                threadMat.SetColor("_EdgeColor", new Color(4.8f, 3.2f, 1.1f, 1f));
                threadMat.SetVector("_ScrollSpeed", new Vector4(0.32f, 0.08f, -0.22f, 0.14f));
                threadMat.SetFloat("_Dissolve", 0.95f);
                var threadGo = CreateMeshChild(root.transform, "GoldenRestraintThreads", Vfx3AMeshFactory.GetBindingSpiralMesh(), threadMat);
                threadGo.transform.localScale = Vector3.one * Mathf.Clamp(size * 0.58f, 0.85f, 1.65f);
                anim.threadTf = threadGo.transform;
                anim.threadMat = threadMat;
            }

            // C. 局部透明玻璃感空气微折射（无外圈发光色）
            if (shDistortion != null)
            {
                var distMat = new Material(shDistortion);
                if (texNoise != null) distMat.SetTexture("_NoiseTex", texNoise);
                distMat.SetColor("_RimColor", new Color(0f, 0f, 0f, 0f));
                distMat.SetFloat("_DistortStrength", 0.032f);
                var distGo = CreateMeshChild(root.transform, "StasisRefraction", Vfx3AMeshFactory.GetShockwaveDome(), distMat);
                distGo.transform.localPosition = Vector3.down * 0.45f;
                anim.pulseTf = distGo.transform;
                anim.pulseMat = distMat;
            }

            // D. 悬空凝滞的暗色碎石与细微金尘（几乎零速度定格在三维空间中）
            var dustGo = new GameObject("FrozenStasisMotes");
            dustGo.transform.SetParent(root.transform, false);
            var dp = dustGo.AddComponent<ParticleSystem>();
            var dm = dp.main;
            dm.loop = true;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.016f, 0.045f);
            dm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.95f, 0.72f, 0.28f, 0.82f), new Color(0.16f, 0.15f, 0.14f, 0.88f));
            var dem = dp.emission; dem.rateOverTime = 14f;
            var dsh = dp.shape; dsh.shapeType = ParticleSystemShapeType.Sphere; dsh.radius = Mathf.Clamp(size * 0.48f, 0.65f, 1.35f);
            var dpr = dustGo.GetComponent<ParticleSystemRenderer>();
            var dustMat = CreateSoftParticleMat(false);
            dpr.sharedMaterial = dustMat;
            anim.extraMats.Add(dustMat);
            dp.Emit(24);

            // E. 照亮敌人玄铜铠甲的暖金局部点光
            var lGo = new GameObject("ImmobilizeArmorGlint");
            lGo.transform.SetParent(root.transform, false);
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.72f, 0.28f);
            lt.range = 3.8f;
            lt.intensity = 2.6f;
            anim.armorLight = lt;

            return root;
        }

        // =========================================================================
        // 4. [Y] 宣花聚灵葫芦（古器比例旧漆暗铜葫芦 + 悬空铜塞垂绳 + 80帧檀香细烟）
        // =========================================================================
        public static GameObject SpawnTalismanGourd3A(Transform player)
        {
            if (!IsReady() || shGourdPbr == null) return null;

            Vector3 origin = player != null ? player.position : Vector3.zero;
            var root = new GameObject("VFX3A_TalismanGourd");
            root.transform.position = origin + Vector3.up * 1.65f;
            var anim = root.AddComponent<Vfx3AGourdAnim>();
            anim.followTarget = player;

            // A. 优先热插拔会话 A 精雕 3D 高模宣花聚灵葫芦（Resources/NineHeavenV4/Props/Talisman_XuanhuaGourd），缺失时优雅回退程序化旧漆暗铜古器
            var assembly = new GameObject("AntiqueGourdAssembly");
            assembly.transform.SetParent(root.transform, false);
            assembly.transform.localRotation = Quaternion.Euler(14f, -20f, 18f);
            anim.gourdTf = assembly.transform;

            var externalGourdPrefab = Resources.Load<GameObject>("NineHeavenV4/Props/Talisman_XuanhuaGourd");
            if (externalGourdPrefab != null)
            {
                var inst = Object.Instantiate(externalGourdPrefab, assembly.transform);
                inst.name = "HighPoly_XuanhuaGourd";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                // 自适应归一化至约 0.44m 沉稳古器高度（防止外部模型单位偏差过大或过小）
                var rends = inst.GetComponentsInChildren<Renderer>(true);
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int r = 1; r < rends.Length; r++) b.Encapsulate(rends[r].bounds);
                    float maxDim = Mathf.Max(0.05f, Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)));
                    float normScale = Mathf.Clamp(0.46f / maxDim, 0.05f, 4.0f);
                    inst.transform.localScale = Vector3.one * normScale;
                }
            }
            else
            {
                var gourdMat = new Material(shGourdPbr);
                if (texNoise != null) gourdMat.SetTexture("_NoiseTex", texNoise);
                gourdMat.SetFloat("_Fade", 0f);
                anim.gourdMat = gourdMat;
                assembly.transform.localScale = Vector3.one * 0.38f;

                CreateMeshChild(assembly.transform, "GourdBody", Vfx3AMeshFactory.GetSculptedDaoistGourd(), gourdMat, castShadows: true);

                var stopperGo = CreateMeshChild(assembly.transform, "UncorkedStopper", Vfx3AMeshFactory.GetGourdStopper(), gourdMat, castShadows: true);
                stopperGo.transform.localPosition = new Vector3(0f, 0.78f, 0f);
                anim.stopperTf = stopperGo.transform;

                var cordGo = CreateMeshChild(assembly.transform, "BraidedHempCord", Vfx3AMeshFactory.GetGourdBraidedCord(), gourdMat, castShadows: true);
                cordGo.transform.localRotation = Quaternion.Euler(-14f, 0f, -18f);
            }

            // B. 4 缕 80 帧 Houdini 真实摄影级顺风紊流檀香细烟（灰白山雾色，随风漂散，零塑料彩带！）
            Texture2D incenseTex = texIncenseSmoke != null ? texIncenseSmoke : texWispySmoke;
            if (incenseTex != null)
            {
                bool isIncense = incenseTex == texIncenseSmoke;
                anim.incenseMats = new Material[4];
                for (int i = 0; i < 4; i++)
                {
                    var sm = new Material(shFluidFlipbook);
                    if (!TryConfigure6WayMaterial(sm, tex6WayIncenseA, tex6WayIncenseB,
                        new Color(0.80f, 0.81f, 0.78f, 1f), new Color(0.82f, 0.68f, 0.38f, 0.18f),
                        new Color(0f, 0f, 0f, 0f), 18f + i * 2.2f, 0.60f - i * 0.06f, i * 0.25f, 1.65f))
                    {
                        sm.SetTexture("_MainTex", incenseTex);
                        sm.SetFloat("_Mode", 1f); // Lit Volumetric Incense Smoke
                        sm.SetFloat("_Cols", isIncense ? 20f : 8f);
                        sm.SetFloat("_Rows", isIncense ? 4f : 8f);
                        sm.SetFloat("_FPS", 20f + i * 2.5f);
                        sm.SetFloat("_PhaseOffset", i * 0.25f);
                        sm.SetColor("_TintColor", new Color(0.76f, 0.77f, 0.74f, 1f)); // 阴天山雾檀香灰白
                        sm.SetColor("_FireBounceColor", new Color(0.72f, 0.62f, 0.36f, 0.14f));
                        sm.SetFloat("_Opacity", 0.54f - i * 0.06f);
                    }
                    sm.SetVector("_WindDir", new Vector4(0.52f, 0.22f, 0.12f, 0f));
                    sm.SetFloat("_WindStrength", 0.45f + i * 0.14f);
                    sm.SetFloat("_Fade", 0f);

                    var sGo = CreateMeshChild(root.transform, $"SandalwoodIncense_{i}", Vfx3AMeshFactory.GetUprightQuad(), sm);
                    sGo.transform.localPosition = new Vector3(-0.04f + i * 0.08f, 0.24f + i * 0.06f, 0f);
                    float w = 0.55f + i * 0.18f;
                    float h = 0.85f + i * 0.22f;
                    sGo.transform.localScale = new Vector3(w, h, w);
                    sGo.AddComponent<Vfx3ABillboardY>();
                    anim.incenseMats[i] = sm;
                }
            }

            // C. 极克制稀疏暗金微光灵尘（20 粒微尘，绝不刺眼）
            var moteGo = new GameObject("RestrainedSpiritMotes");
            moteGo.transform.SetParent(root.transform, false);
            var mp = moteGo.AddComponent<ParticleSystem>();
            var mm = mp.main;
            mm.loop = true;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.028f);
            mm.startColor = new Color(0.88f, 0.72f, 0.38f, 0.65f);
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            var mem = mp.emission; mem.rateOverTime = 12f;
            var msh = mp.shape; msh.shapeType = ParticleSystemShapeType.Sphere; msh.radius = 0.38f;
            var mnoise = mp.noise; mnoise.enabled = true; mnoise.strength = 0.22f; mnoise.frequency = 1.2f;
            var mpr = moteGo.GetComponent<ParticleSystemRenderer>();
            var moteMat = CreateSoftParticleMat(true);
            mpr.sharedMaterial = moteMat;
            anim.extraMats.Add(moteMat);

            // D. 极微弱古铜边缘反光（克制融入阴天场景）
            var lGo = new GameObject("GourdSubtleRimLight");
            lGo.transform.SetParent(root.transform, false);
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(0.85f, 0.68f, 0.38f);
            lt.range = 3.2f;
            lt.intensity = 1.15f;
            anim.spiritLight = lt;

            return root;
        }

        // =========================================================================
        // 5. [C] 落云震地 · 透明冲击折射 + 10 簇 Houdini 体积尘浪
        // =========================================================================
        public static GameObject SpawnCloudSlam3A(Vector3 groundPos)
        {
            if (!IsReady()) return null;

            var root = new GameObject("VFX3A_CloudSlam");
            root.transform.position = groundPos;
            var anim = root.AddComponent<Vfx3AParryAnim>();
            anim.maxDomeScale = 6.2f;
            anim.maxRingScale = 4.6f;
            anim.totalDuration = 1.65f;

            if (shDistortion != null)
            {
                var domeMat = new Material(shDistortion);
                if (texNoise != null) domeMat.SetTexture("_NoiseTex", texNoise);
                domeMat.SetColor("_RimColor", new Color(0f, 0f, 0f, 0f)); // 纯透明气压折射波
                domeMat.SetFloat("_DistortStrength", 0.042f);
                anim.domeTf = CreateMeshChild(root.transform, "SlamAirRefraction", Vfx3AMeshFactory.GetShockwaveDome(), domeMat).transform;
                anim.domeMat = domeMat;
            }

            Texture2D dustTex = texWispySmoke != null ? texWispySmoke : texVolCloud;
            if ((tex6WayDustA != null && tex6WayDustB != null) || dustTex != null)
            {
                anim.dustTransforms = new Transform[10];
                anim.dustMats = new Material[10];
                for (int i = 0; i < 10; i++)
                {
                    var cMat = new Material(shFluidFlipbook);
                    if (!TryConfigure6WayMaterial(cMat, tex6WayDustA, tex6WayDustB,
                        new Color(0.68f, 0.65f, 0.60f, 1f), new Color(0.88f, 0.46f, 0.16f, 0.28f),
                        new Color(0f, 0f, 0f, 0f), 26f, 0.78f, i * 0.1f, 1.45f))
                    {
                        cMat.SetTexture("_MainTex", dustTex);
                        if (texWispySmokeN != null && dustTex == texWispySmoke)
                        {
                            cMat.SetTexture("_NormalTex", texWispySmokeN);
                            cMat.SetFloat("_UseNormal", 1f);
                        }
                        cMat.SetFloat("_Mode", 1f);
                        cMat.SetFloat("_Cols", 8f);
                        cMat.SetFloat("_Rows", 8f);
                        cMat.SetFloat("_FPS", 22f);
                        cMat.SetFloat("_PhaseOffset", i * 0.1f);
                        cMat.SetColor("_TintColor", new Color(0.62f, 0.60f, 0.56f, 1f));
                        cMat.SetColor("_FireBounceColor", new Color(0.82f, 0.42f, 0.14f, 0.22f));
                        cMat.SetFloat("_Opacity", 0.66f);
                    }
                    var cGo = CreateMeshChild(root.transform, $"SlamDust_{i}", Vfx3AMeshFactory.GetUprightQuad(), cMat);
                    cGo.AddComponent<Vfx3ABillboardY>();
                    anim.dustTransforms[i] = cGo.transform;
                    anim.dustMats[i] = cMat;
                }
            }

            // 贴地焦尘裂环与重力弹跳 3D 碎石块
            if (shScorchRing != null && texScorchRing != null)
            {
                var scMat = new Material(shScorchRing);
                scMat.SetTexture("_MainTex", texScorchRing);
                if (texNoise != null) scMat.SetTexture("_NoiseTex", texNoise);
                scMat.SetFloat("_Reveal", 1f);
                scMat.SetFloat("_EmberGain", 0.42f);
                scMat.SetFloat("_SootStrength", 0.85f);
                scMat.SetFloat("_Fade", 0.85f);
                var scGo = CreateMeshChild(root.transform, "SlamScorchMark", Vfx3AMeshFactory.GetFlatDisc(), scMat);
                scGo.transform.localPosition = Vector3.up * 0.04f;
                scGo.transform.localScale = Vector3.one * 3.8f;
                anim.extraMats.Add(scMat);
            }

            var rockGo = new GameObject("SlamStoneDebris");
            rockGo.transform.SetParent(root.transform, false);
            rockGo.transform.localPosition = Vector3.up * 0.14f;
            var rp = rockGo.AddComponent<ParticleSystem>();
            var rm = rp.main;
            rm.loop = false;
            rm.playOnAwake = false;
            rm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            rm.startSpeed = new ParticleSystem.MinMaxCurve(3.4f, 8.6f);
            rm.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.11f);
            rm.gravityModifier = 2.4f;
            rm.startColor = new Color(0.22f, 0.20f, 0.18f, 0.96f);
            rm.simulationSpace = ParticleSystemSimulationSpace.World;
            var rem = rp.emission; rem.enabled = false;
            var rsh = rp.shape; rsh.shapeType = ParticleSystemShapeType.Hemisphere; rsh.radius = 0.85f;
            var rcoll = rp.collision; rcoll.enabled = true; rcoll.type = ParticleSystemCollisionType.World; rcoll.bounce = 0.36f;
            var rpr = rockGo.GetComponent<ParticleSystemRenderer>();
            var rockMat = CreateSoftParticleMat(false);
            rpr.sharedMaterial = rockMat;
            anim.extraMats.Add(rockMat);
            rp.Emit(38);

            return root;
        }

        // =========================================================================
        // 6. [C] 筋斗云唤云爆发 & 黑神话 V4 暗金暖玉翻涌卷云（双壳卷云涡流 + 16 簇差异化卷云 + 足踝熔金灵丝 + 暖金云河）
        // =========================================================================
        static float Hash2D(int ix, int iy, int salt)
        {
            uint h = (uint)(ix * 374761393 + iy * 668265263 + salt * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0x00FFFFFFu) / 16777216f;
        }

        static float SampleWorleyBillow2D(float x, float y)
        {
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;
            float minD2 = 8f;
            for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                float px = ox + 0.12f + 0.76f * Hash2D(ix + ox, iy + oy, 17);
                float py = oy + 0.12f + 0.76f * Hash2D(ix + ox, iy + oy, 53);
                float dx = px - fx;
                float dy = py - fy;
                float d2 = dx * dx + dy * dy;
                if (d2 < minD2) minD2 = d2;
            }
            return 1f - Mathf.Clamp01(Mathf.Sqrt(minD2));
        }

        static Texture2D GetOrBuildCurlCumulusAtlas()
        {
            if (texCurlCumulusAtlas != null) return texCurlCumulusAtlas;
            const int atlasSz = 512;
            const int cell = 256;
            texCurlCumulusAtlas = new Texture2D(atlasSz, atlasSz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[atlasSz * atlasSz];
            float half = (cell - 1) * 0.5f;

            // V5.1 火山碎屑型 Worley + Curl FBM 卷云图集（4 独立涡旋象限，对齐黑神话 KF_END4 暖香槟玉白脊 + 深暖褐缝 + 雷云冷蓝反光！）
            float[] seedX = { 3.7f, 14.2f, 27.9f, 41.3f };
            float[] seedY = { 7.1f, 19.6f, 5.4f, 31.8f };
            float[] swirlSigns = { 1.0f, -1.0f, 0.85f, -0.92f };
            var heightBuf = new float[cell * cell];
            var alphaBuf = new float[cell * cell];

            for (int cy = 0; cy < 2; cy++)
            for (int cx = 0; cx < 2; cx++)
            {
                int idx = cy * 2 + cx;
                float sx = seedX[idx];
                float sy = seedY[idx];
                float swSign = swirlSigns[idx];

                for (int y = 0; y < cell; y++)
                {
                    float v = (y - half) / half;
                    for (int x = 0; x < cell; x++)
                    {
                        float u = (x - half) / half;
                        float r0 = Mathf.Sqrt(u * u + v * v);
                        float swirlAng = swSign * (1.35f * Mathf.Exp(-r0 * 1.40f));
                        float ca = Mathf.Cos(swirlAng), sa = Mathf.Sin(swirlAng);
                        float ru = u * ca - v * sa;
                        float rv = u * sa + v * ca;

                        float w1x = Mathf.PerlinNoise(ru * 2.2f + sx, rv * 2.2f + sy) - 0.5f;
                        float w1y = Mathf.PerlinNoise(ru * 2.2f + sx + 8.3f, rv * 2.2f + sy + 4.7f) - 0.5f;
                        float qu = ru + w1x * 0.48f;
                        float qv = rv + w1y * 0.46f;
                        float w2x = Mathf.PerlinNoise(qu * 4.2f + sx + 2.1f, qv * 4.2f + sy + 9.4f) - 0.5f;
                        float w2y = Mathf.PerlinNoise(qu * 4.2f + sx + 11.6f, qv * 4.2f + sy + 1.8f) - 0.5f;
                        float su = qu + w2x * 0.24f;
                        float sv = qv + w2y * 0.22f;

                        float r = Mathf.Sqrt(su * su * 0.90f + sv * sv * 1.08f);
                        float f1 = Mathf.PerlinNoise(su * 2.8f + sx + 5.1f, sv * 2.8f + sy + 2.6f);
                        float f2 = Mathf.PerlinNoise(su * 5.8f + sx + 12.7f, sv * 5.8f + sy + 8.9f);
                        float f3 = Mathf.PerlinNoise(su * 11.4f + sx + 3.2f, sv * 11.4f + sy + 15.1f);
                        float fbm = f1 * 0.50f + f2 * 0.32f + f3 * 0.18f;

                        // 两级 Worley 菜花积云穹顶（塑造真实的厚重立面隆起与深暗褶皱！）
                        float wBig = SampleWorleyBillow2D(su * 2.15f + sx * 0.35f, sv * 2.15f + sy * 0.35f);
                        float wMed = SampleWorleyBillow2D(su * 4.60f + sx * 0.72f, sv * 4.60f + sy * 0.72f);
                        float billow = Mathf.Clamp01(wBig * 0.54f + wMed * 0.28f + fbm * 0.36f);

                        float radial = 1f - SmoothStep01(0.10f, 0.90f, r);
                        float rawAlpha = radial * Mathf.Lerp(0.32f, 1.56f, billow);
                        float alpha = SmoothStep01(0.12f, 0.86f, rawAlpha);
                        float boxFade = (1f - SmoothStep01(0.70f, 0.96f, Mathf.Abs(u)))
                                      * (1f - SmoothStep01(0.70f, 0.96f, Mathf.Abs(v)));
                        alpha *= boxFade;

                        heightBuf[y * cell + x] = billow * radial;
                        alphaBuf[y * cell + x] = alpha;
                    }
                }

                // 第二遍：根据高度场梯度计算方向性法线受光，彻底告别扁平噪点纸片！
                for (int y = 0; y < cell; y++)
                {
                    float v = (y - half) / half;
                    int y0 = y > 0 ? y - 1 : 0;
                    int y1 = y < cell - 1 ? y + 1 : cell - 1;
                    for (int x = 0; x < cell; x++)
                    {
                        float u = (x - half) / half;
                        int x0 = x > 0 ? x - 1 : 0;
                        int x1 = x < cell - 1 ? x + 1 : cell - 1;

                        float h = heightBuf[y * cell + x];
                        float gx = (heightBuf[y * cell + x1] - heightBuf[y * cell + x0]) * 18.0f;
                        float gy = (heightBuf[y1 * cell + x] - heightBuf[y0 * cell + x]) * 18.0f;
                        float dirShade = Mathf.Clamp01(0.46f + (gy * 0.72f - gx * 0.42f) + v * 0.26f - u * 0.08f + (h - 0.35f) * 0.62f);
                        float lit = SmoothStep01(0.08f, 0.92f, dirShade);

                        Color creviceCol = new Color(0.20f, 0.15f, 0.12f, 1f);
                        Color skyBounceCol = new Color(0.30f, 0.37f, 0.48f, 1f);
                        Color midCol = new Color(0.84f, 0.72f, 0.54f, 1f);
                        Color topCol = new Color(1.00f, 0.96f, 0.85f, 1f);

                        float bounceW = Mathf.Clamp01((1f - lit) * Mathf.Clamp01(-v * 0.55f + 0.38f));
                        Color baseDark = Color.Lerp(creviceCol, skyBounceCol, bounceW * 0.58f);
                        Color c = lit < 0.52f
                            ? Color.Lerp(baseDark, midCol, lit / 0.52f)
                            : Color.Lerp(midCol, topCol, (lit - 0.52f) / 0.48f);
                        c.a = alphaBuf[y * cell + x];
                        px[(cy * cell + y) * atlasSz + (cx * cell + x)] = c;
                    }
                }
            }
            texCurlCumulusAtlas.SetPixels(px);
            texCurlCumulusAtlas.Apply(false, true);
            return texCurlCumulusAtlas;
        }

        static Mesh CreateAtlasSubQuad4x4(int cellIndex)
        {
            int idx = ((cellIndex % 16) + 16) % 16;
            if (cachedAtlasSubQuads4x4 == null)
                cachedAtlasSubQuads4x4 = new Mesh[16];
            if (cachedAtlasSubQuads4x4[idx] != null)
                return cachedAtlasSubQuads4x4[idx];

            int c = idx % 4;
            int r = 3 - ((idx / 4) % 4);
            float u0 = c * 0.25f + 0.006f;
            float u1 = u0 + 0.238f;
            float v0 = r * 0.25f + 0.006f;
            float v1 = v0 + 0.238f;
            var m = new Mesh { name = $"VFX3A_Cloud6WaySubQuad_{idx}" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            m.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
            m.uv = new[]
            {
                new Vector2(u0, v0),
                new Vector2(u1, v0),
                new Vector2(u1, v1),
                new Vector2(u0, v1)
            };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateTangents();
            m.RecalculateBounds();
            cachedAtlasSubQuads4x4[idx] = m;
            return m;
        }

        static Material Create6WayCloudMaterial(float opacity, float goldSssStrength)
        {
            if (shSomersaultCloud6Way == null || tex6WaySomersaultA == null || tex6WaySomersaultB == null)
                return null;
            var m = new Material(shSomersaultCloud6Way);
            m.SetTexture("_MainTex", tex6WaySomersaultA);
            m.SetTexture("_LightMapB", tex6WaySomersaultB);
            m.SetColor("_CrestColor", new Color(0.92f, 0.94f, 0.96f, 1f));
            m.SetColor("_MidColor", new Color(0.86f, 0.89f, 0.93f, 1f));
            m.SetColor("_ShadowColor", new Color(0.57f, 0.62f, 0.68f, 1f));
            m.SetColor("_SkyBounceColor", new Color(0.28f, 0.31f, 0.35f, 1f));
            m.SetColor("_GoldSSSColor", new Color(0.92f, 0.96f, 1f, 1f));
            m.SetFloat("_ScatterExtinction", 2.40f);
            m.SetFloat("_GoldSSSStrength", goldSssStrength * 0.31f);
            m.SetFloat("_BackScatterGain", 0.67f);
            m.SetFloat("_FootCoreRadius", 0.78f);
            m.SetFloat("_Opacity", opacity);
            m.SetFloat("_SoftDepth", 0.68f);
            return m;
        }

        static Mesh CreateAtlasSubQuad(int quadrant)
        {
            int q = ((quadrant % 4) + 4) % 4;
            if (cachedAtlasSubQuads2x2 == null)
                cachedAtlasSubQuads2x2 = new Mesh[4];
            if (cachedAtlasSubQuads2x2[q] != null)
                return cachedAtlasSubQuads2x2[q];

            float u0 = (q % 2) * 0.5f + 0.01f;
            float u1 = u0 + 0.48f;
            float v0 = (q / 2) * 0.5f + 0.01f;
            float v1 = v0 + 0.48f;
            var m = new Mesh { name = $"VFX3A_CloudSubQuad_{q}" };
            m.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            m.normals = new[] { -Vector3.forward, -Vector3.forward, -Vector3.forward, -Vector3.forward };
            m.uv = new[]
            {
                new Vector2(u0, v0),
                new Vector2(u1, v0),
                new Vector2(u1, v1),
                new Vector2(u0, v1)
            };
            m.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateTangents();
            m.RecalculateBounds();
            cachedAtlasSubQuads2x2[q] = m;
            return m;
        }

        public static Texture2D GetOrBuildLuminousCumulusTexture() => GetOrBuildLuminousCumulusTex();

        static Texture2D GetOrBuildLuminousCumulusTex()
        {
            if (texLuminousCumulus != null) return texLuminousCumulus;
            const int sz = 256;
            texLuminousCumulus = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                float v = (y - half) / half;
                for (int x = 0; x < sz; x++)
                {
                    float u = (x - half) / half;
                    float wx = Mathf.PerlinNoise(u * 2.1f + 4.3f, v * 2.1f + 7.9f) - 0.5f;
                    float wy = Mathf.PerlinNoise(u * 2.1f + 11.7f, v * 2.1f + 2.4f) - 0.5f;
                    float su = u + wx * 0.42f;
                    float sv = v + wy * 0.40f;
                    float r = Mathf.Sqrt(su * su * 0.90f + sv * sv * 1.12f);

                    float f1 = Mathf.PerlinNoise(su * 2.8f + 6.1f, sv * 2.8f + 3.2f);
                    float f2 = Mathf.PerlinNoise(su * 5.6f + 13.4f, sv * 5.6f + 9.7f);
                    float f3 = Mathf.PerlinNoise(su * 11.2f + 2.5f, sv * 11.2f + 16.3f);
                    float fbm = f1 * 0.52f + f2 * 0.30f + f3 * 0.18f;

                    float radial = 1f - SmoothStep01(0.16f, 0.93f, r);
                    float rawAlpha = radial * Mathf.Lerp(0.48f, 1.48f, fbm);
                    float alpha = SmoothStep01(0.08f, 0.85f, rawAlpha);
                    float boxFade = (1f - SmoothStep01(0.75f, 0.97f, Mathf.Abs(u)))
                                  * (1f - SmoothStep01(0.75f, 0.97f, Mathf.Abs(v)));
                    alpha *= boxFade;

                    float topLight = Mathf.Clamp01((v * 0.5f + 0.5f) * 0.58f + fbm * 0.48f - 0.06f);
                    Color c = Color.Lerp(new Color(0.56f, 0.50f, 0.44f, 1f), new Color(1.00f, 0.96f, 0.86f, 1f), topLight);
                    c.a = alpha;
                    px[y * sz + x] = c;
                }
            }
            texLuminousCumulus.SetPixels(px);
            texLuminousCumulus.Apply(false, true);
            return texLuminousCumulus;
        }

        static Texture2D GetOrBuildCloudRibbonTexture()
        {
            if (texCloudRibbon != null) return texCloudRibbon;
            const int w = 512;
            const int h = 128;
            texCloudRibbon = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y / (float)(h - 1)) * 2f - 1f;
                float absV = Mathf.Abs(v);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    float ang = u * Mathf.PI * 2f;
                    // 双次周期 Domain-Warp 卷云河纹理（丝绒般翻卷气旋 + 暖香槟玉白顶脊 + 烟褐阴影下腹）
                    float warpA = Mathf.PerlinNoise(Mathf.Cos(ang) * 1.35f + 8.4f, Mathf.Sin(ang) * 1.35f + 3.6f + v * 1.1f) - 0.5f;
                    float vw = v + warpA * 0.42f;
                    float absVw = Mathf.Abs(vw);

                    float nx1 = Mathf.Cos(ang) * 1.95f + 4.3f;
                    float ny1 = Mathf.Sin(ang) * 1.95f + 7.1f;
                    float nx2 = Mathf.Cos(ang * 2f) * 3.15f + 13.7f;
                    float ny2 = Mathf.Sin(ang * 2f) * 3.15f + 2.9f;
                    float nx3 = Mathf.Cos(ang * 4f) * 3.60f + 19.1f;
                    float ny3 = Mathf.Sin(ang * 4f) * 3.60f + 11.4f;

                    float nLow = Mathf.PerlinNoise(nx1 + absVw * 1.25f, ny1 + vw * 1.75f);
                    float nMid = Mathf.PerlinNoise(nx2 + vw * 3.1f, ny2 + absVw * 2.4f);
                    float nHi = Mathf.PerlinNoise(nx3 + vw * 5.0f, ny3 + absVw * 4.1f);
                    float billow = Mathf.Clamp01(nLow * 0.48f + nMid * 0.34f + nHi * 0.18f);

                    float edgeLimit = Mathf.Lerp(0.40f, 0.94f, billow);
                    float across = 1f - SmoothStep01(edgeLimit * 0.16f, edgeLimit, absVw);
                    float core = 1f - SmoothStep01(0.0f, 0.52f, absVw);
                    float edgeGuard = 1f - SmoothStep01(0.84f, 1.0f, absV);
                    float alpha = Mathf.Clamp01((across * Mathf.Lerp(0.45f, 1.32f, billow) + core * 0.26f) * edgeGuard);
                    alpha = SmoothStep01(0.07f, 0.88f, alpha);

                    float topLight = Mathf.Clamp01((v + 1f) * 0.5f * 0.46f + billow * 0.58f - 0.04f);
                    Color c = Color.Lerp(new Color(0.50f, 0.54f, 0.59f, 1f), new Color(0.96f, 0.97f, 1f, 1f), topLight);
                    c.a = alpha;
                    px[y * w + x] = c;
                }
            }
            texCloudRibbon.SetPixels(px);
            texCloudRibbon.Apply(false, true);
            return texCloudRibbon;
        }

        public static Texture2D GetOrBuildCloudStreakTexture()
        {
            if (texCloudStreakGlow != null) return texCloudStreakGlow;
            const int w = 64;
            const int h = 64;
            texCloudStreakGlow = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[w * h];
            float half = (w - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - half) / half;
                    float r2 = dx * dx + dy * dy;
                    // 解析双高斯 HDR 火星辉光核（白炽核心 + 柔和琥珀外晕，彻底杜绝方块/菱形像素点！）
                    float core = Mathf.Exp(-r2 * 11.5f);
                    float halo = Mathf.Exp(-r2 * 2.4f) * 0.42f;
                    float edgeGuard = 1f - SmoothStep01(0.75f, 1.0f, Mathf.Sqrt(r2));
                    float a = Mathf.Clamp01((core + halo) * edgeGuard);
                    float hot = Mathf.Clamp01(core * 1.4f);
                    px[y * w + x] = new Color(1f, Mathf.Lerp(0.82f, 0.99f, hot), Mathf.Lerp(0.42f, 0.90f, hot), a);
                }
            }
            texCloudStreakGlow.SetPixels(px);
            texCloudStreakGlow.Apply(false, true);
            return texCloudStreakGlow;
        }

        public static GameObject SpawnCloudSummonBurst3A(Vector3 footPos)
        {
            if (!IsReady()) return null;

            var root = new GameObject("VFX3A_CloudSummonBurst");
            root.transform.position = footPos;
            var anim = root.AddComponent<Vfx3AParryAnim>();
            anim.maxDomeScale = 4.0f;
            anim.maxRingScale = 3.4f;
            anim.dustLocalY = 0.04f;
            anim.totalDuration = 1.10f;

            if (shDistortion != null)
            {
                var domeMat = new Material(shDistortion);
                if (texNoise != null) domeMat.SetTexture("_NoiseTex", texNoise);
                domeMat.SetColor("_RimColor", new Color(0f, 0f, 0f, 0f));
                domeMat.SetFloat("_DistortStrength", 0.024f);
                // V15 FIX: Queue 3005 strictly BEFORE SummonLuminousCloudBurst (3010), CloudNimbusRig (3007..3014) & Sparks (3014) — ZERO OpaqueTexture erasure!
                domeMat.renderQueue = 3005;
                anim.domeTf = CreateMeshChild(root.transform, "CloudAirPulse", Vfx3AMeshFactory.GetShockwaveDome(), domeMat).transform;
                anim.domeMat = domeMat;
            }

            // 对齐 KF_END3 唤云瞬间：炸开暖香槟玉白翻涌卷云 + 迸射熔金仙火！
            Shader smokeSh = RuntimeMaterials.PreferredSmokeParticleShader;
            Shader addSh = RuntimeMaterials.PreferredAdditiveParticleShader;
            Texture2D curlAtlas = GetOrBuildCurlCumulusAtlas();

            var burstGo = new GameObject("SummonLuminousCloudBurst");
            burstGo.transform.SetParent(root.transform, false);
            var bp = burstGo.AddComponent<ParticleSystem>();
            bp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var bm = bp.main;
            bm.loop = false;
            bm.playOnAwake = false;
            bm.duration = 0.90f;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            bm.startSpeed = new ParticleSystem.MinMaxCurve(2.4f, 5.8f);
            bm.startSize = new ParticleSystem.MinMaxCurve(0.95f, 1.75f);
            bm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            bm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.96f, 0.85f, 0.90f),
                new Color(0.88f, 0.78f, 0.60f, 0.76f));
            bm.simulationSpace = ParticleSystemSimulationSpace.World;
            var bem = bp.emission; bem.enabled = false;
            var bsh = bp.shape;
            bsh.shapeType = ParticleSystemShapeType.Circle;
            bsh.radius = 0.48f;
            bsh.arc = 360f;
            var bdamp = bp.limitVelocityOverLifetime;
            bdamp.enabled = true;
            bdamp.dampen = 0.25f;
            var bsize = bp.sizeOverLifetime;
            bsize.enabled = true;
            bsize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.45f), new Keyframe(0.32f, 1.18f), new Keyframe(1f, 1.72f)));
            var bcol = bp.colorOverLifetime;
            bcol.enabled = true;
            var bgrad = new Gradient();
            bgrad.SetKeys(
                new[] { new GradientColorKey(new Color(1.00f, 0.96f, 0.84f), 0f), new GradientColorKey(new Color(0.84f, 0.74f, 0.58f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.88f, 0.14f), new GradientAlphaKey(0.45f, 0.58f), new GradientAlphaKey(0f, 1f) });
            bcol.color = bgrad;
            var btsa = bp.textureSheetAnimation;
            btsa.enabled = true;
            btsa.numTilesX = 2;
            btsa.numTilesY = 2;
            btsa.animation = ParticleSystemAnimationType.WholeSheet;
            btsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            btsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0f);
            var bpr = burstGo.GetComponent<ParticleSystemRenderer>();
            var burstMat = new Material(smokeSh) { mainTexture = curlAtlas };
            Vfx.ApplyColor(burstMat, Color.white);
            burstMat.renderQueue = 3010;
            bpr.sharedMaterial = burstMat;
            bpr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            anim.extraMats.Add(burstMat);
            bp.Emit(26);

            var moteGo = new GameObject("SummonGoldSpiritSparks");
            moteGo.transform.SetParent(root.transform, false);
            var mp = moteGo.AddComponent<ParticleSystem>();
            mp.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var mm = mp.main;
            mm.loop = false;
            mm.playOnAwake = false;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(0.48f, 1.05f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 5.2f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.090f);
            mm.gravityModifier = -0.22f;
            mm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.92f, 0.58f, 0.95f),
                new Color(1.00f, 0.72f, 0.26f, 0.78f));
            mm.simulationSpace = ParticleSystemSimulationSpace.World;
            var mem = mp.emission; mem.enabled = false;
            var msh = mp.shape; msh.shapeType = ParticleSystemShapeType.Sphere; msh.radius = 0.62f;
            var mcol = mp.colorOverLifetime; mcol.enabled = true;
            var mgrad = new Gradient();
            mgrad.SetKeys(
                new[] { new GradientColorKey(new Color(1.0f, 0.96f, 0.74f), 0f), new GradientColorKey(new Color(1.0f, 0.68f, 0.22f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.16f), new GradientAlphaKey(0f, 1f) });
            mcol.color = mgrad;
            var mpr = moteGo.GetComponent<ParticleSystemRenderer>();
            var moteMat = new Material(addSh) { mainTexture = GetOrBuildCloudStreakTexture() };
            Vfx.ApplyColor(moteMat, Color.white);
            moteMat.renderQueue = 3014;
            mpr.sharedMaterial = moteMat;
            mpr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            anim.extraMats.Add(moteMat);
            mp.Emit(38);

            return root;
        }

        // World-space wisps detach from the feet. Only the incoming cloud converges.
        public enum NimbusMotion { Gather, Release, Catch, Land }
        public static void SpawnNimbusMist(Vector3 origin, NimbusMotion motion)
        {
            if (!IsReady()) return;
            bool land = motion == NimbusMotion.Land;
            bool gather = motion == NimbusMotion.Gather;
            bool cushion = motion == NimbusMotion.Catch;
            var root = new GameObject("NimbusMist");
            root.transform.position = origin;
            var lifetime = root.AddComponent<Vfx3AParryAnim>();
            lifetime.totalDuration = land ? 1.18f : 0.76f;
            var child = new GameObject("RollingVapor");
            child.transform.SetParent(root.transform, false);
            var ps = child.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission; emission.enabled = false;
            var shape = ps.shape; shape.enabled = false;
            var atlas = ps.textureSheetAnimation;
            atlas.enabled = true;
            atlas.numTilesX = atlas.numTilesY = 2;
            atlas.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            atlas.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f,0.58f,1f,1.65f));
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new [] {new GradientColorKey(Color.white,0f), new GradientColorKey(Color.white,1f)},
                new [] {new GradientAlphaKey(0f,0f),new GradientAlphaKey(0.82f,0.14f),
                        new GradientAlphaKey(0.44f,0.55f),new GradientAlphaKey(0f,1f)});
            fade.color = grad;
            var mat = new Material(RuntimeMaterials.PreferredSmokeParticleShader) { mainTexture = GetOrBuildCurlCumulusAtlas(), renderQueue = 3010 };
            Vfx.ApplyColor(mat,Color.white);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lifetime.extraMats.Add(mat);
            int count = land ? 44 : cushion ? 22 : 26;
            for (int i=0; i<count; i++)
            {
                float angle = i * 2.399963f;
                float u = Mathf.Repeat(i * 0.381966f + 0.23f, 1f);
                float v = Mathf.Repeat(i * 0.754878f + 0.5f, 1f);
                Vector3 radial = new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle));
                float radius = gather ? 0.65f + u : 0.12f + u * 0.58f;
                float duration = land ? 0.78f + v * 0.32f : 0.42f + v * 0.26f;
                float speed = gather ? -radius/duration : (land ? 3.6f : cushion ? 1.8f : 0.9f) * (0.6f + v);
                var puff = new ParticleSystem.EmitParams {
                    position = origin + radial * radius + Vector3.up * (land ? 0.13f : -0.16f + 0.18f*v),
                    velocity = radial * speed + Vector3.up * (land ? 0.15f + 0.45f*u : 0.22f*u),
                    startSize = (land ? 1.32f : 0.86f) * (0.66f + u*0.64f),
                    startLifetime = duration, rotation = angle * Mathf.Rad2Deg,
                    startColor = Color.Lerp(new Color(0.79f,0.84f,0.89f,0.52f),new Color(0.94f,0.96f,0.98f,0.72f),v)
                };
                ps.Emit(puff,1);
            }
        }

        public static GameObject CreateCloudNimbus3A(Transform parent)
        {
            if (!IsReady()) return null;

            var root = new GameObject("VFX3A_CloudNimbusRig");
            root.transform.SetParent(parent, false);
            var rig = root.AddComponent<Vfx3ACloudNimbusRig>();
            rig.useFullCameraBillboardPuffs = true;

            Shader smokeSh = RuntimeMaterials.PreferredSmokeParticleShader;
            Shader addSh = RuntimeMaterials.PreferredAdditiveParticleShader;
            Texture2D curlAtlas = GetOrBuildCurlCumulusAtlas();
            Texture2D ribbonTex = GetOrBuildCloudRibbonTexture();
            Texture2D streakTex = GetOrBuildCloudStreakTexture();

            bool use6WayCloud = shSomersaultCloud6Way != null && tex6WaySomersaultA != null && tex6WaySomersaultB != null;

            // 1. 仅在缺少 6-Way 积云图集时回退老双壳 3D 体积网格（6-Way 启用后彻底跳过，避免硬边内壳穿透松软积云！）
            if (!use6WayCloud && shSomersaultCloud3D != null)
            {
                Mesh nimbusMesh = Vfx3AMeshFactory.GetSculptedNimbusCloudMesh();

                var coreMat = new Material(shSomersaultCloud3D);
                coreMat.SetColor("_CrestColor", new Color(1.125f, 1.160f, 1.206f, 1f));
                coreMat.SetColor("_MidColor", new Color(0.718f, 0.740f, 0.770f, 1f));
                coreMat.SetColor("_ShadowColor", new Color(0.55f, 0.60f, 0.66f, 1f));
                coreMat.SetColor("_SkyBounceColor", new Color(0.28f, 0.36f, 0.48f, 1f));
                coreMat.SetColor("_RimColor", new Color(1.339f, 1.380f, 1.435f, 1f));
                coreMat.SetColor("_GoldCoreColor", new Color(1.765f, 1.820f, 1.893f, 1f));
                coreMat.SetFloat("_BillowAmp", 0.092f);
                coreMat.SetFloat("_Opacity", 0.94f);
                coreMat.SetFloat("_EdgeSoftness", 1.40f);
                coreMat.SetFloat("_GoldCoreStrength", 0f);
                coreMat.SetFloat("_SoftDepth", 0.44f);
                coreMat.SetFloat("_IsOuterVeil", 0f);
                coreMat.renderQueue = 3008;

                var coreGo = CreateMeshChild(root.transform, "SculptedNimbusCore", nimbusMesh, coreMat);
                coreGo.transform.localPosition = new Vector3(0f, -0.05f, -0.04f);
                rig.sculptedCoreTf = coreGo.transform;
                rig.sculptedCoreMat = coreMat;

                var veilMat = new Material(shSomersaultCloud3D);
                veilMat.SetColor("_CrestColor", new Color(1.067f, 1.100f, 1.144f, 1f));
                veilMat.SetColor("_MidColor", new Color(0.757f, 0.780f, 0.811f, 1f));
                veilMat.SetColor("_ShadowColor", new Color(0.62f, 0.67f, 0.72f, 1f));
                veilMat.SetColor("_SkyBounceColor", new Color(0.32f, 0.40f, 0.52f, 1f));
                veilMat.SetColor("_RimColor", new Color(1.203f, 1.240f, 1.290f, 1f));
                veilMat.SetColor("_GoldCoreColor", new Color(1.436f, 1.480f, 1.539f, 1f));
                veilMat.SetFloat("_BillowAmp", 0.128f);
                veilMat.SetFloat("_Opacity", 0.44f);
                veilMat.SetFloat("_EdgeSoftness", 1.55f);
                veilMat.SetFloat("_GoldCoreStrength", 0f);
                veilMat.SetFloat("_SoftDepth", 0.48f);
                veilMat.SetFloat("_IsOuterVeil", 1f);
                veilMat.renderQueue = 3010;

                var veilGo = CreateMeshChild(root.transform, "SculptedNimbusVeil", nimbusMesh, veilMat);
                veilGo.transform.localPosition = new Vector3(0f, -0.06f, -0.08f);
                veilGo.transform.localScale = new Vector3(1.26f, 1.20f, 1.32f);
                rig.sculptedVeilTf = veilGo.transform;
                rig.sculptedVeilMat = veilMat;
            }

            // 2. 16 簇差异化卷云涡流积云立体包覆（V14: 前首过渡平滑无细颈卡腰，底部错落起伏零规则扇贝边！）
            Vector3[] offsets =
            {
                // 前首与双肩暖玉翻卷云簇（0..5：饱满抱合、底侧无孤立悬叶）
                new Vector3( 0.04f, -0.13f,  0.66f),
                new Vector3(-0.44f, -0.11f,  0.40f),
                new Vector3( 0.38f, -0.13f,  0.34f),
                new Vector3(-0.78f, -0.20f,  0.06f),
                new Vector3( 0.66f, -0.13f,  0.02f),
                new Vector3( 0.00f, -0.16f,  0.22f),
                // 双翼卷云与中腹承托气团（6..11：含足踝轻雾柔和承接与自然滚卷层次）
                new Vector3(-0.66f, -0.22f, -0.38f),
                new Vector3( 0.56f, -0.16f, -0.40f),
                new Vector3(-0.32f, -0.25f, -0.12f),
                new Vector3( 0.32f, -0.18f, -0.14f),
                new Vector3( 0.02f, -0.23f, -0.16f),
                new Vector3(-0.18f, -0.12f, -0.58f),
                // 顺势融入云河的非规则风切翻卷云尾（12..15：高低错落旋涡、彻底消除水平叠瓦！）
                new Vector3( 0.28f, -0.24f, -0.82f),
                new Vector3(-0.34f, -0.10f, -1.08f),
                new Vector3( 0.18f, -0.26f, -1.38f),
                new Vector3(-0.12f, -0.12f, -1.72f),
                Vfx3ACloudNimbusRig.LeftBoot, Vfx3ACloudNimbusRig.RightBoot
            };
            float[] scales =
            {
                1.14f, 1.10f, 1.04f, 1.08f, 0.98f, 1.24f,
                1.08f, 0.96f, 1.14f, 1.06f, 1.22f, 1.18f,
                1.12f, 0.96f, 1.06f, 0.90f, 0.74f, 0.74f
            };

            Mesh[] subQuads = use6WayCloud
                ? null
                : new[] { CreateAtlasSubQuad(0), CreateAtlasSubQuad(1), CreateAtlasSubQuad(2), CreateAtlasSubQuad(3) };
            rig.puffMats = new Material[offsets.Length];
            rig.puffTransforms = new Transform[offsets.Length];
            rig.puffBasePositions = offsets;
            rig.puffBaseScales = new Vector3[offsets.Length];

            for (int i = 0; i < offsets.Length; i++)
            {
                Material m;
                Mesh puffMesh;
                if (use6WayCloud)
                {
                    const float sssStr = 0f;
                    // V13: Softer, velocity-sheared feathery dispersion on trailing puffs (11..15) so wake never looks like stamped balls!
                    float op = (i == 8 || i == 9 || i == 10) ? 0.86f : (i <= 5 ? 0.88f : (i >= 11 ? 0.56f : 0.72f));
                    bool support = i == 5 || i == 10 || i == 11;
                    m = Create6WayCloudMaterial(support ? 1.16f : op * 0.73f, sssStr);
                    // Keep the skirts translucent. Reduce interior highlights between lobes.
                    m.SetColor("_CrestColor", new Color(1.16f, 1.17f, 1.18f, 1f));
                    m.SetFloat("_BackScatterGain", support ? 0.38f : 0.18f);
                    m.renderQueue = support ? 3000 : 3001;
                    puffMesh = CreateAtlasSubQuad4x4(i % 16);
                }
                else
                {
                    m = new Material(smokeSh) { mainTexture = curlAtlas };
                    Color puffTint = (i == 8 || i == 9 || i == 10)
                        ? new Color(0.601f, 0.620f, 0.645f, 0.66f)
                        : (i <= 5 ? new Color(0.931f, 0.960f, 0.998f, 0.72f)
                                  : new Color(0.825f, 0.850f, 0.884f, 0.62f));
                    Vfx.ApplyColor(m, puffTint);
                    puffMesh = subQuads[i % 4];
                }
                m.renderQueue = i >= 16 ? 3012 : 3011;
                if (i >= 16 && use6WayCloud)
                {
                    // Contact vapor needs a much shorter depth fade than the outer cloud.
                    m.SetFloat("_SoftDepth", 0.065f);
                    m.SetFloat("_Opacity", 0.92f);
                    m.SetFloat("_GoldSSSStrength", 0f);
                    m.SetColor("_CrestColor", new Color(1.06f, 1.08f, 1.10f, 1f));
                    m.SetColor("_MidColor", new Color(0.81f, 0.85f, 0.89f, 1f));
                }

                var go = CreateMeshChild(root.transform, $"VolCloudPuff_{i}", puffMesh, m);
                go.transform.localPosition = offsets[i];
                // V15: Varied rolling cumulus aspect ratios on trailing wake (i >= 11) instead of uniform 1.38/0.64 pancake shingling!
                Vector3 baseSc;
                if (i >= 11)
                {
                    float xAsp = 1.18f + (i % 3) * 0.08f;
                    float yAsp = 0.74f + ((i + 1) % 3) * 0.07f;
                    baseSc = new Vector3(scales[i] * xAsp, scales[i] * yAsp, scales[i] * (xAsp + 0.06f));
                }
                else
                {
                    baseSc = new Vector3(scales[i] * 1.12f, scales[i] * 0.86f, scales[i] * 1.12f);
                }
                go.transform.localScale = baseSc;
                rig.puffMats[i] = m;
                rig.puffTransforms[i] = go.transform;
                rig.puffBaseScales[i] = baseSc;
            }

            // 4. 灰白双层云尾 TrailRenderer（奔涌翻卷、自然消融，复刻 KF_END4 长空云河！）
            var coreTrailGo = new GameObject("CloudWakeCoreRibbon");
            coreTrailGo.transform.SetParent(root.transform, false);
            coreTrailGo.transform.localPosition = new Vector3(0f, -0.14f, -0.62f);
            var coreTr = coreTrailGo.AddComponent<TrailRenderer>();
            coreTr.time = 0.82f;
            coreTr.minVertexDistance = 0.20f;
            coreTr.numCornerVertices = 4;
            coreTr.numCapVertices = 4;
            coreTr.alignment = LineAlignment.View;
            coreTr.textureMode = LineTextureMode.Tile;
            coreTr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            coreTr.receiveShadows = false;
            coreTr.widthCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.56f),
                new Keyframe(0.14f, 1.18f),
                new Keyframe(0.48f, 1.02f),
                new Keyframe(0.82f, 0.52f),
                new Keyframe(1.00f, 0.14f));
            var coreGrad = new Gradient();
            coreGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.96f, 0.97f, 1f), 0.00f),
                    new GradientColorKey(new Color(0.78f, 0.82f, 0.87f), 0.48f),
                    new GradientColorKey(new Color(0.55f, 0.60f, 0.68f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.64f, 0.08f),
                    new GradientAlphaKey(0.46f, 0.46f),
                    new GradientAlphaKey(0.18f, 0.78f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            coreTr.colorGradient = coreGrad;
            var coreTrMat = new Material(smokeSh) { mainTexture = ribbonTex };
            coreTrMat.mainTextureScale = new Vector2(0.46f, 1f);
            Vfx.ApplyColor(coreTrMat, Color.white);
            coreTrMat.renderQueue = 3008;
            coreTr.sharedMaterial = coreTrMat;
            rig.coreRibbon = coreTr;
            rig.coreRibbonMat = coreTrMat;

            var mistTrailGo = new GameObject("CloudWakeMistRibbon");
            mistTrailGo.transform.SetParent(root.transform, false);
            mistTrailGo.transform.localPosition = new Vector3(0f, -0.20f, -0.78f);
            var mistTr = mistTrailGo.AddComponent<TrailRenderer>();
            mistTr.time = 1.02f;
            mistTr.minVertexDistance = 0.26f;
            mistTr.numCornerVertices = 3;
            mistTr.numCapVertices = 3;
            mistTr.alignment = LineAlignment.View;
            mistTr.textureMode = LineTextureMode.Tile;
            mistTr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mistTr.receiveShadows = false;
            mistTr.widthCurve = new AnimationCurve(
                new Keyframe(0.00f, 0.88f),
                new Keyframe(0.20f, 1.76f),
                new Keyframe(0.58f, 1.48f),
                new Keyframe(1.00f, 0.34f));
            var mistGrad = new Gradient();
            mistGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.91f, 0.93f, 0.97f), 0.00f),
                    new GradientColorKey(new Color(0.54f, 0.59f, 0.65f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.32f, 0.14f),
                    new GradientAlphaKey(0.20f, 0.56f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            mistTr.colorGradient = mistGrad;
            var mistTrMat = new Material(smokeSh) { mainTexture = ribbonTex };
            mistTrMat.mainTextureScale = new Vector2(0.28f, 1f);
            Vfx.ApplyColor(mistTrMat, Color.white);
            mistTrMat.renderQueue = 3007;
            mistTr.sharedMaterial = mistTrMat;
            rig.mistRibbon = mistTr;
            rig.mistRibbonMat = mistTrMat;

            // 5. 高速破风空气微折射波（V13 FIX Bug #2: Queue 3005 严格先于全部云带 3007/3008、粒子尾迹 3009、云簇 3011 与金丝 3013，绝不擦除云首！）
            if (shDistortion != null)
            {
                var wakeMat = new Material(shDistortion);
                if (texNoise != null) wakeMat.SetTexture("_NoiseTex", texNoise);
                wakeMat.SetColor("_RimColor", new Color(0f, 0f, 0f, 0f));
                wakeMat.SetFloat("_DistortStrength", 0.018f);
                wakeMat.SetFloat("_Opacity", 0f);
                wakeMat.renderQueue = 3005;
                var wakeGo = CreateMeshChild(root.transform, "BoostAirRefraction", Vfx3AMeshFactory.GetShockwaveDome(), wakeMat);
                wakeGo.transform.localPosition = new Vector3(0f, 0.72f, 0.68f);
                wakeGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                wakeGo.transform.localScale = new Vector3(1.18f, 1.42f, 1.18f);
                rig.boostRefractionMat = wakeMat;
            }

            // 6. 高密度 2x2 卷云涡流长河尾迹粒子（奔涌翻卷、自然消散，彻底匹配 KF_END4 厚重流云质感！）
            var trailGo = new GameObject("HoudiniCloudTrail");
            trailGo.transform.SetParent(root.transform, false);
            trailGo.transform.localPosition = new Vector3(0f, -0.16f, -0.66f);
            var ps = trailGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var pm = ps.main;
            pm.loop = true;
            pm.playOnAwake = true;
            pm.simulationSpace = ParticleSystemSimulationSpace.World;
            pm.maxParticles = 240;
            pm.startLifetime = new ParticleSystem.MinMaxCurve(0.48f, 0.83f);
            pm.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.85f);
            pm.startSize = new ParticleSystem.MinMaxCurve(0.57f, 1.14f);
            pm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            pm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.82f, 0.88f, 0.96f, 0.58f),
                new Color(0.94f, 0.96f, 1f, 0.48f));

            var pem = ps.emission;
            pem.rateOverTime = 5.5f;
            pem.rateOverDistance = 6.2f;

            var psh = ps.shape;
            psh.shapeType = ParticleSystemShapeType.Box;
            psh.scale = new Vector3(1.22f, 0.22f, 0.62f);

            var pvel = ps.velocityOverLifetime;
            pvel.enabled = true;
            pvel.space = ParticleSystemSimulationSpace.World;
            pvel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            pvel.y = new ParticleSystem.MinMaxCurve(0.08f, 0.30f);
            pvel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var prot = ps.rotationOverLifetime;
            prot.enabled = true;
            prot.z = new ParticleSystem.MinMaxCurve(-0.75f, 0.75f);

            var pnoise = ps.noise;
            pnoise.enabled = true;
            pnoise.strength = 0.68f;
            pnoise.frequency = 0.72f;
            pnoise.scrollSpeed = 0.45f;

            var psize = ps.sizeOverLifetime;
            psize.enabled = true;
            psize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0.00f, 0.78f),
                new Keyframe(0.24f, 1.38f),
                new Keyframe(0.68f, 0.92f),
                new Keyframe(1.00f, 0.36f)));

            var pcol = ps.colorOverLifetime;
            pcol.enabled = true;
            var plumeGrad = new Gradient();
            plumeGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(0.99f, 0.99f, 1f), 0.00f),
                    new GradientColorKey(new Color(0.85f, 0.88f, 0.92f), 0.50f),
                    new GradientColorKey(new Color(0.62f, 0.66f, 0.72f), 1.00f)
                },
                new[]
                {
                    new GradientAlphaKey(0.00f, 0.00f),
                    new GradientAlphaKey(0.84f, 0.12f),
                    new GradientAlphaKey(0.52f, 0.54f),
                    new GradientAlphaKey(0.18f, 0.84f),
                    new GradientAlphaKey(0.00f, 1.00f)
                });
            pcol.color = plumeGrad;

            var ptsa = ps.textureSheetAnimation;
            ptsa.enabled = true;
            ptsa.numTilesX = use6WayCloud ? 4 : 2;
            ptsa.numTilesY = use6WayCloud ? 4 : 2;
            ptsa.animation = ParticleSystemAnimationType.WholeSheet;
            ptsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.99f);
            ptsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0f);

            var pr = trailGo.GetComponent<ParticleSystemRenderer>();
            Material trailMat = use6WayCloud
                ? Create6WayCloudMaterial(0.88f, 0f)
                : new Material(smokeSh) { mainTexture = curlAtlas };
            if (use6WayCloud)
            {
                // V12 FIX: Explicitly enable Tangent vertex stream on World-space ParticleSystemRenderer so 6-way roll-aware TBN works per particle!
                pr.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
                {
                    ParticleSystemVertexStream.Position,
                    ParticleSystemVertexStream.Normal,
                    ParticleSystemVertexStream.Tangent,
                    ParticleSystemVertexStream.Color,
                    ParticleSystemVertexStream.UV
                });
            }
            else
            {
                Vfx.ApplyColor(trailMat, Color.white);
            }
            // V14 FIX: Explicitly assign Queue 3009 on BOTH active 6-way and fallback smoke paths so trail ALWAYS draws AFTER BoostAirRefraction (3005)!
            trailMat.renderQueue = 3009;
            pr.sharedMaterial = trailMat;
            pr.sortingOrder = 1;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play(true);
            rig.trailPs = ps;
            rig.trailMat = trailMat;

            // A local layer rolls through the cloud even at zero world speed.
            // Share the wake atlas and material, but keep the wake itself in world space.
            var eddies = UnityEngine.Object.Instantiate(ps, root.transform, false);
            eddies.name = "NimbusRollingMist";
            eddies.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            eddies.transform.localPosition = new Vector3(0f,-0.32f,0.38f);
            var local = eddies.main;
            local.simulationSpace = ParticleSystemSimulationSpace.Local;
            local.maxParticles = 56;
            local.startLifetime = new ParticleSystem.MinMaxCurve(0.86f,1.38f);
            local.startSpeed = 0f;
            local.startSize = new ParticleSystem.MinMaxCurve(0.53f,1.04f);
            local.startColor = new Color(1f,1f,1f,0.74f);
            var area = eddies.shape;
            area.scale = new Vector3(1.42f,0.24f,0.72f);
            var emit = eddies.emission;
            emit.rateOverDistance = 0f;
            emit.rateOverTime = 26f;
            var flow = eddies.velocityOverLifetime;
            flow.space = ParticleSystemSimulationSpace.Local;
            flow.x = new ParticleSystem.MinMaxCurve(-0.23f,0.23f);
            flow.y = new ParticleSystem.MinMaxCurve(0.04f,0.17f);
            flow.z = new ParticleSystem.MinMaxCurve(-1.35f,-0.78f);
            var gust = eddies.noise;
            gust.strength = 0.29f;
            gust.frequency = 1.2f;
            gust.scrollSpeed = 0.65f;
            eddies.GetComponent<ParticleSystemRenderer>().sortingOrder = 2;
            rig.rollingMist = eddies;
            eddies.Play();

            return root;
        }

        // =========================================================================
        // 7. 金箍棒实战命中 3A 化（重力弹跳细铁火星 + 贴地扬尘，彻底淘汰纸片方块）
        // =========================================================================
        public static GameObject SpawnStaffImpact3A(Vector3 hitPos, Vector3 dir, int tier = 0)
        {
            if (!IsReady()) return null;

            var root = new GameObject("VFX3A_StaffImpact");
            root.transform.position = hitPos;
            var anim = root.AddComponent<Vfx3AParryAnim>();
            anim.totalDuration = tier >= 2 ? 0.95f : (tier == 1 ? 0.72f : 0.55f);
            anim.maxDomeScale = tier >= 2 ? 2.6f : 1.4f;
            anim.maxRingScale = tier >= 2 ? 1.8f : 0.9f;
            anim.dustLocalY = -0.55f;

            // 高速重力弹跳铁火星（轻击 28 颗 / 重击 68 颗 / 蓄力劈棍 120 颗）
            int sparkCount = tier >= 2 ? 120 : (tier == 1 ? 68 : 28);
            var sparkGo = new GameObject("StaffImpactSparks");
            sparkGo.transform.SetParent(root.transform, false);
            if (dir.sqrMagnitude > 0.01f) sparkGo.transform.rotation = Quaternion.LookRotation(-dir.normalized, Vector3.up);
            var sp = sparkGo.AddComponent<ParticleSystem>();
            var sm = sp.main;
            sm.loop = false;
            sm.playOnAwake = false;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, tier >= 1 ? 0.48f : 0.32f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(3.4f, tier >= 2 ? 10.5f : (tier == 1 ? 8.2f : 6.0f));
            sm.startSize = new ParticleSystem.MinMaxCurve(0.018f, tier >= 2 ? 0.048f : 0.036f);
            sm.gravityModifier = 1.8f;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var sem = sp.emission; sem.enabled = false;
            var ssh = sp.shape; ssh.shapeType = ParticleSystemShapeType.Cone; ssh.angle = 52f; ssh.radius = 0.06f;
            var scoll = sp.collision; scoll.enabled = true; scoll.type = ParticleSystemCollisionType.World; scoll.bounce = 0.38f;
            var scol = sp.colorOverLifetime; scol.enabled = true;
            var sgrad = new Gradient();
            sgrad.SetKeys(
                new[] { new GradientColorKey(new Color(1.0f, 0.95f, 0.74f), 0f), new GradientColorKey(new Color(0.98f, 0.46f, 0.10f), 0.55f), new GradientColorKey(new Color(0.32f, 0.09f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            scol.color = sgrad;
            var spr = sparkGo.GetComponent<ParticleSystemRenderer>();
            spr.renderMode = ParticleSystemRenderMode.Stretch;
            spr.lengthScale = tier >= 1 ? 4.2f : 3.2f;
            spr.velocityScale = 0.032f;
            var sparkMat = CreateSoftParticleMat(true);
            spr.sharedMaterial = sparkMat;
            anim.extraMats.Add(sparkMat);
            sp.Emit(sparkCount);

            // 重击/蓄力劈棍叠加贴地微尘与瞬时透明空气折射
            if (tier >= 1)
            {
                if (shDistortion != null)
                {
                    var dMat = new Material(shDistortion);
                    if (texNoise != null) dMat.SetTexture("_NoiseTex", texNoise);
                    dMat.SetColor("_RimColor", new Color(0f, 0f, 0f, 0f));
                    dMat.SetFloat("_DistortStrength", tier >= 2 ? 0.028f : 0.016f);
                    anim.domeTf = CreateMeshChild(root.transform, "ImpactRefraction", Vfx3AMeshFactory.GetShockwaveDome(), dMat).transform;
                    anim.domeMat = dMat;
                }

                Texture2D dustTex = texWispySmoke != null ? texWispySmoke : texVolCloud;
                if (dustTex != null)
                {
                    int dustCnt = tier >= 2 ? 6 : 3;
                    anim.dustTransforms = new Transform[dustCnt];
                    anim.dustMats = new Material[dustCnt];
                    for (int i = 0; i < dustCnt; i++)
                    {
                        var dm = new Material(shFluidFlipbook);
                        dm.SetTexture("_MainTex", dustTex);
                        if (texWispySmokeN != null && dustTex == texWispySmoke)
                        {
                            dm.SetTexture("_NormalTex", texWispySmokeN);
                            dm.SetFloat("_UseNormal", 1f);
                        }
                        dm.SetFloat("_Mode", 1f);
                        dm.SetFloat("_Cols", 8f);
                        dm.SetFloat("_Rows", 8f);
                        dm.SetFloat("_FPS", 28f);
                        dm.SetFloat("_PhaseOffset", Random.value);
                        dm.SetColor("_TintColor", new Color(0.58f, 0.55f, 0.50f, 1f));
                        dm.SetColor("_FireBounceColor", new Color(0.92f, 0.54f, 0.16f, tier >= 2 ? 0.30f : 0.14f));
                        dm.SetFloat("_Opacity", tier >= 2 ? 0.56f : 0.42f);
                        var dGo = CreateMeshChild(root.transform, $"ImpactDust_{i}", Vfx3AMeshFactory.GetUprightQuad(), dm);
                        dGo.AddComponent<Vfx3ABillboardY>();
                        anim.dustTransforms[i] = dGo.transform;
                        anim.dustMats[i] = dm;
                    }
                }
            }

            return root;
        }

        // =========================================================================
        // 8. 星官云台（土地庙）3A 焚香升烟与温润星火仪式（80 帧 Houdini 真檀香细烟）
        // =========================================================================
        public static GameObject SpawnShrineIncense3A(Vector3 worldPos, bool firstIgnite)
        {
            if (!IsReady()) return null;

            var root = new GameObject("VFX3A_ShrineIncense");
            root.transform.position = worldPos + Vector3.up * 0.72f;
            var anim = root.AddComponent<Vfx3AShrineIncenseAnim>();
            anim.lifeDuration = firstIgnite ? 5.6f : 3.4f;

            // A. 3 缕 80 帧 Houdini 檀香袅袅青烟（与宣花葫芦同款真流体，绝无塑料光圈）
            Texture2D incenseTex = texIncenseSmoke != null ? texIncenseSmoke : texWispySmoke;
            if (incenseTex != null && shFluidFlipbook != null)
            {
                bool isIncense = incenseTex == texIncenseSmoke;
                anim.smokeMats = new Material[3];
                for (int i = 0; i < 3; i++)
                {
                    var sm = new Material(shFluidFlipbook);
                    if (!TryConfigure6WayMaterial(sm, tex6WayIncenseA, tex6WayIncenseB,
                        new Color(0.86f, 0.84f, 0.78f, 1f), new Color(0.96f, 0.74f, 0.34f, firstIgnite ? 0.42f : 0.24f),
                        new Color(0f, 0f, 0f, 0f), 16f + i * 2f, firstIgnite ? 0.68f : 0.52f, i * 0.31f, 1.65f))
                    {
                        sm.SetTexture("_MainTex", incenseTex);
                        sm.SetFloat("_Mode", 1f);
                        sm.SetFloat("_Cols", isIncense ? 20f : 8f);
                        sm.SetFloat("_Rows", isIncense ? 4f : 8f);
                        sm.SetFloat("_FPS", 18f + i * 2f);
                        sm.SetFloat("_PhaseOffset", i * 0.31f);
                        sm.SetColor("_TintColor", new Color(0.84f, 0.82f, 0.76f, 1f));
                        sm.SetColor("_FireBounceColor", new Color(0.95f, 0.72f, 0.32f, firstIgnite ? 0.38f : 0.22f));
                        sm.SetFloat("_Opacity", firstIgnite ? 0.62f : 0.46f);
                    }
                    sm.SetVector("_WindDir", new Vector4(0.18f, 0.65f, 0.08f, 0f));
                    sm.SetFloat("_WindStrength", 0.32f + i * 0.10f);
                    sm.SetFloat("_Fade", 0f);

                    var sGo = CreateMeshChild(root.transform, $"ShrineIncensePlume_{i}", Vfx3AMeshFactory.GetUprightQuad(), sm);
                    sGo.transform.localPosition = new Vector3((i - 1) * 0.16f, 0.75f + i * 0.25f, 0f);
                    float w = (firstIgnite ? 1.05f : 0.78f) + i * 0.24f;
                    float h = (firstIgnite ? 2.15f : 1.55f) + i * 0.32f;
                    sGo.transform.localScale = new Vector3(w, h, w);
                    sGo.AddComponent<Vfx3ABillboardY>();
                    anim.smokeMats[i] = sm;
                }
            }

            // B. 极克制上升余烬香火微光（模拟焚香一点星火）
            var emberGo = new GameObject("ShrineIncenseEmbers");
            emberGo.transform.SetParent(root.transform, false);
            var ep = emberGo.AddComponent<ParticleSystem>();
            var em = ep.main;
            em.loop = false;
            em.duration = 2.0f;
            em.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            em.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.85f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.048f);
            em.gravityModifier = -0.14f;
            em.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.82f, 0.40f, 0.92f), new Color(0.95f, 0.48f, 0.14f, 0.86f));
            var eEm = ep.emission; eEm.rateOverTime = 0f;
            var eSh = ep.shape; eSh.shapeType = ParticleSystemShapeType.Cone; eSh.angle = 22f; eSh.radius = 0.22f;
            var epr = emberGo.GetComponent<ParticleSystemRenderer>();
            var emberMat = CreateSoftParticleMat(true);
            epr.sharedMaterial = emberMat;
            anim.extraMats.Add(emberMat);
            ep.Emit(firstIgnite ? 36 : 18);

            // C. 温润炉火局部点光
            var lGo = new GameObject("ShrineIncenseWarmLight");
            lGo.transform.SetParent(root.transform, false);
            lGo.transform.localPosition = Vector3.up * 0.35f;
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.74f, 0.34f);
            lt.range = firstIgnite ? 6.8f : 4.6f;
            lt.intensity = 0f;
            anim.warmLight = lt;
            anim.peakLightIntensity = firstIgnite ? 3.8f : 2.1f;

            return root;
        }

        // =========================================================================
        // 9. [Y] 雷泽紫金铃 & 混元珍珠伞 3D 古器实体热插拔召唤（Blender 5.3 精雕 FBX）
        // =========================================================================
        public static GameObject SpawnTalismanThunderBell3A(Transform player)
        {
            if (!IsReady()) return null;
            var prefab = Resources.Load<GameObject>("VFX3A/Props/Talisman_PurpleGoldBell");
            Vector3 origin = player != null ? player.position : Vector3.zero;

            var root = new GameObject("VFX3A_TalismanPurpleGoldBell");
            root.transform.position = origin + Vector3.up * 1.65f;
            var anim = root.AddComponent<Vfx3AFloatingTalismanAnim>();
            anim.followTarget = player;
            anim.lifeDuration = 2.85f;
            anim.ringShakeMode = true;
            anim.shoulderOffset = new Vector3(0.68f, 1.72f, 0.42f);

            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab, root.transform);
                inst.name = "Sculpted_PurpleGoldBell";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one * 0.72f;
                anim.modelTf = inst.transform;
            }

            var lGo = new GameObject("BellThunderLight");
            lGo.transform.SetParent(root.transform, false);
            var lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(0.72f, 0.52f, 1.0f);
            lt.range = 7.5f;
            lt.intensity = 4.2f;
            anim.glowLight = lt;
            anim.peakLightIntensity = 4.2f;

            SpawnCloudSlam3A(origin);
            return root;
        }

        public static GameObject AttachTalismanUmbrella3A(Transform parentWard)
        {
            if (!IsReady() || parentWard == null) return null;
            var prefab = Resources.Load<GameObject>("VFX3A/Props/Talisman_PearlUmbrella");
            if (prefab == null) return null;

            var holder = new GameObject("VFX3A_SculptedPearlUmbrella");
            holder.transform.SetParent(parentWard, false);
            holder.transform.localPosition = new Vector3(0.12f, 1.18f, -0.08f);
            var inst = Object.Instantiate(prefab, holder.transform);
            inst.name = "Sculpted_PearlUmbrella";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.Euler(10f, 0f, -8f);
            inst.transform.localScale = Vector3.one * 0.05f;
            var spin = holder.AddComponent<Vfx3AUmbrellaSpinAnim>();
            spin.umbrellaTf = inst.transform;
            return holder;
        }
    }
}
