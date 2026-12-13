using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Realms;
using Zaomeng.Systems;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V38 Flagship 9.5+ AAA Overhaul (Waves 1 through 5):
    /// - Wave 1: 175m 4-Cascade Shadows, Local Light Shadows (8-light limit), Full-Res DepthNormals SSAO,
    ///           Energy-Conserving PBR + Geometric Specular AA + Stone-Seam Puddles, Cohesive SplitToning PostProfiles (prio=90),
    ///           Calibrated Act 3 Per-Tier Exposure & Practical Lantern/Brazier Illumination.
    /// - Wave 2: True URP 14 Physical Water (Act 1 Naihe River + T6/T7 Pools), Micro-Crystalline T5 Snow, T4 Magma Bounce.
    /// - Wave 3: Blender 5.3 Sculpted Replacements (Stratified Cliff Armor, S3 Stalactite Arch, T4 Charred Ironwood,
    ///           T8 DouGong Corbel Buttresses, T2 Timber Brackets, S4 Engraved Jade Altar Ring, Soaring Cranes),
    ///           T1 Lantern Floor Z-Fighting Fix, Stretched Foreground Cliff Material Upgrades, Weathering Decals & T7/T9 Polish.
    /// - Wave 4: Pre-Warmed World-Anchored URP Ambient Particle VFX across ALL 3 Acts & ALL 9 Tiers (including T6!).
    /// - Wave 5: Act 1 Boss 3-Point Dramatic Lighting & Material Calibration, Act 1 LOD/Light Budget Governance,
    ///           and Complete Custom HDR Box-Projected ReflectionProbe + LightProbeGroup Rebake.
    /// </summary>
    public static class V38_MasterAAAOverhaul
    {
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";

        const string PipelinePath = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/URP/NineHeaven_URP_PipelineAsset.asset";
        const string RendererPath = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/URP/NineHeaven_URP_Renderer.asset";
        const string PostAct1Path = "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Underworld_URP_PostProfile.asset";
        const string PostAct2Path = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/URP/NineHeaven_URP_PostProfile.asset";
        const string PostAct3Path = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_T3_T9_URP_PostProfile.asset";

        const string V38Root    = "Assets/_Game/Models/Realms/NineHeavenKit/V38_HeroAAA";
        const string V38Models  = V38Root + "/Models";
        const string V38Mats    = V38Root + "/Materials";
        const string V37Mats    = "Assets/_Game/Models/Realms/NineHeavenKit/V37_Botanical3A/Materials";
        const string V6Mats     = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Materials";
        const string T39Mats    = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/Materials";
        const string DecalMats  = V6Mats + "/Decals";
        const string ProbeDir   = "Assets/_Game/Models/Realms/V36_BakedProbes";
        const string LogDir     = @"./_local_artifacts";

        struct V38Assets
        {
            public GameObject cliffArmor, s3Arch, t4IronwoodR3, t8ViaductPier, t2Bracket, s4AltarRing, crane;
            public GameObject t1SeamlessPlinth, uwSpiderLilyR2, t7CurbCrevice;
            public GameObject t5CliffPier, t2AnchorBracket, t2TempleDoors, t9WarBanner, uwNaiheFoundation;
            public GameObject aaaPalace, aaaT5Pavilion, aaaUwS3Viaduct, aaaUwS3StairWall, aaaT2Aqueduct, aaaT4Ironwood, aaaT7PeachTree, aaaT8DouGongPier, aaaT1GatePlinth;
            public Material vfxSoulMist, vfxGhostWisp, vfxSunMote, vfxFirefly, vfxEmber, vfxSmoke, vfxFlame;
            public Material vfxSnow, vfxRain, vfxSpray, vfxPeachPetal, vfxDuskEmber, vfxCloudWisp;
            public Material waterJadePool, waterStormBasin;
            public Material decalMoss, decalScorch, decalContactShadow, matContactShadowQuad;
            public Material mCraneWhite, mCraneInk, mCharredBark, mEmberCleft;
            public Material mT8Stone, mT8Timber, mT8Gold, mT2Wood, mT2Iron, mT9BannerCloth;
            public Material mS4Basalt, mS4Bronze, mS4JadeRune;
            public Material mLilyStem, mLilyPetalR2, mPeachBlossomAAA, mPalaceWarmWindow;
        }

        [MenuItem("Zaomeng/V38/Run Full Flagship AAA Overhaul (Waves 1-5)")]
        public static void RunFullOverhaul()
        {
            Directory.CreateDirectory(LogDir);
            Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), V38Mats));
            Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), ProbeDir));

            var sb = new StringBuilder();
            sb.AppendLine("=== V38 FLAGSHIP 9.5+ AAA OVERHAUL (WAVES 1-5) ===");

            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                // Wave 1A: Verify ALL upgraded shaders compile cleanly (0 errors!)
                VerifyAllShaders(sb);

                // Wave 1B: Lock URP Pipeline (175m shadows + local shadows + 8 lights) & Full-Res DepthNormals SSAO
                UpgradeURPPipelineAndSSAO(sb);

                // Wave 1C: Cohesive Filmic ACES + SplitToning PostProfiles across all 3 Acts
                UpgradeAllPostProfiles(sb);

                // Wave 1D + Wave 2 + Wave 3 Material Calibration (Cliffs, Snow, T7 Masonry, T2 Plaza, T9 Puddles, Naihe Water, Boss)
                UpgradeCoreMaterials(sb);

                // Configure Blender 5.3 V38 Hero FBX models & build bespoke V38 materials (VFX, Water, Props)
                var assets = LoadAndConfigureV38Assets(sb);
                AssetDatabase.SaveAssets();

                // Execute Per-Act Full Overhaul (Waves 1-5: Geometry, Decals, Water, Lights, Particles, Boss, LODs, HDR Probes!)
                OverhaulAct1(assets, sb);
                OverhaulAct2(assets, sb);
                OverhaulAct3(assets, sb);

                AssetDatabase.SaveAssets();
                sb.AppendLine("V38_OVERHAUL_COMPLETE=PASS");
            }
            catch (Exception ex)
            {
                sb.AppendLine($"V38_OVERHAUL_ERROR: {ex}");
                Debug.LogError(ex);
                File.WriteAllText(Path.Combine(LogDir, "v38_overhaul_log.txt"), sb.ToString());
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            File.WriteAllText(Path.Combine(LogDir, "v38_overhaul_log.txt"), sb.ToString());
            Debug.Log(sb.ToString());
        }

        static void VerifyAllShaders(StringBuilder sb)
        {
            string[] shaders =
            {
                "Zaomeng/NineHeaven/RealistPBR_URP",
                "Zaomeng/NineHeaven/LivingFoliage_URP",
                "Zaomeng/NineHeaven/PanoramaSky_URP",
                "Zaomeng/NineHeaven/SoftCloudSea_URP",
                "Hidden/Zaomeng/NineHeaven/URPAtmosphere",
                "Zaomeng/Underworld/NaiRiver_URP",
                "Zaomeng/Underworld Water",
                "Zaomeng/NineHeaven/PhysicalWater_URP",
                "Zaomeng/NineHeaven/AmbientParticle_URP",
                "Zaomeng/NineHeaven/ContactShadow_URP",
                "Zaomeng/NineHeaven/GlacialIce_URP",
                "Zaomeng/NineHeaven/WaterfallCascade_URP"
            };
            bool anyErr = false;
            sb.AppendLine("[Wave 1A] Shader Compile Verification:");
            foreach (var sn in shaders)
            {
                var sh = Shader.Find(sn);
                if (sh == null) { sb.AppendLine($"  [FAIL] Missing shader: {sn}"); anyErr = true; continue; }
                bool err = ShaderUtil.ShaderHasError(sh);
                var msgs = ShaderUtil.GetShaderMessages(sh);
                sb.AppendLine($"  {sn}: hasError={err}, messages={msgs.Length}");
                foreach (var m in msgs) sb.AppendLine($"    [{m.severity}] L{m.line}: {m.message}");
                if (err) anyErr = true;
            }
            if (anyErr) throw new Exception("V38 shader compile gate failed!");
        }

        static void UpgradeURPPipelineAndSSAO(StringBuilder sb)
        {
            sb.AppendLine("[Wave 1B] Locking URP 14 Pipeline (175m 4-Cascade + Local Shadows + 8 Lights) & Full-Res DepthNormals SSAO:");
            var pipe = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipe == null) throw new Exception("Missing URP Pipeline Asset: " + PipelinePath);

            var soPipe = new SerializedObject(pipe);
            SetPropFloat(soPipe, "m_ShadowDistance", 175f);
            SetPropVec3(soPipe,  "m_Cascade4Split", new Vector3(0.06f, 0.20f, 0.48f));
            SetPropInt(soPipe,   "m_ShadowCascadeCount", 4);
            SetPropFloat(soPipe, "m_ShadowDepthBias", 0.72f);
            SetPropFloat(soPipe, "m_ShadowNormalBias", 0.56f);
            SetPropInt(soPipe,   "m_MainLightShadowmapResolution", 4096);
            SetPropInt(soPipe,   "m_AdditionalLightsPerObjectLimit", 8);
            SetPropBool(soPipe,  "m_AdditionalLightShadowsSupported", true);
            SetPropInt(soPipe,   "m_AdditionalLightsShadowmapResolution", 2048);
            SetPropInt(soPipe,   "m_PrefilteringModeAdditionalLightShadows", 1);
            SetPropInt(soPipe,   "m_PrefilterSSAODepthNormals", 1);
            SetPropBool(soPipe,  "m_RequireDepthTexture", true);
            SetPropBool(soPipe,  "m_RequireOpaqueTexture", true);
            soPipe.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipe);

            // Upgrade NH_URP_SSAO_BlueNoise to Full-Res + DepthNormals + Crisp Architectural Crevice Radius
            var objs = AssetDatabase.LoadAllAssetsAtPath(RendererPath);
            int ssaoCount = 0, atmoCount = 0;
            foreach (var o in objs)
            {
                if (o == null) continue;
                if (o.GetType().Name.Contains("ScreenSpaceAmbientOcclusion") || o.name.Contains("SSAO"))
                {
                    var so = new SerializedObject(o);
                    var st = so.FindProperty("m_Settings");
                    if (st != null)
                    {
                        SetChildBool(st,  "Downsample", false);            // FULL-RES (zero blurry dark halos!)
                        SetChildInt(st,   "Source", 0);                    // DepthNormals (crisp micro-crevices!)
                        SetChildFloat(st, "Radius", 0.45f);
                        SetChildFloat(st, "Intensity", 1.28f);
                        SetChildFloat(st, "DirectLightingStrength", 0.28f);
                        SetChildInt(st,   "Samples", 1);                   // Medium/High BlueNoise (smooth + fast)
                        SetChildInt(st,   "BlurQuality", 0);               // High Bilateral blur
                        SetChildFloat(st, "Falloff", 115f);
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(o);
                    ssaoCount++;
                }
                else if (o is NineHeavenVolumetricAtmosphereFeature feat)
                {
                    feat.settings.aerialMax = 0.28f;
                    feat.settings.sunScatterStrength = 0.42f;
                    feat.settings.heightFogMax = 0.30f;
                    feat.settings.contactShadowStrength = 0.72f;
                    feat.settings.cloudShadowStrength = 0.38f;
                    feat.settings.godRayStrength = 0.32f;
                    EditorUtility.SetDirty(feat);
                    atmoCount++;
                }
            }
            AssetDatabase.SaveAssets();
            sb.AppendLine($"  Locked PipelineAsset shadowDistance={pipe.shadowDistance}, addLights={pipe.maxAdditionalLightsCount}, addShadows={pipe.supportsAdditionalLightShadows}; SSAO={ssaoCount}, Atmo={atmoCount}");
        }

        static T EnsureVolumeComp<T>(VolumeProfile prof) where T : VolumeComponent
        {
            if (!prof.TryGet<T>(out var comp) || comp == null)
            {
                comp = prof.Add<T>(true);
                AssetDatabase.AddObjectToAsset(comp, prof);
            }
            comp.active = true;
            return comp;
        }

        static void ConfigurePostProfile(
            string path, float exposure, float contrast, float saturation,
            float bloomThresh, float bloomInt, float bloomScatter,
            Color splitShadow, Color splitHigh, float splitBalance,
            float vignette, float grain, StringBuilder sb)
        {
            var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (prof == null) { sb.AppendLine($"  [Warn] PostProfile missing: {path}"); return; }

            var tm = EnsureVolumeComp<Tonemapping>(prof);
            tm.mode.Override(TonemappingMode.ACES);

            var bl = EnsureVolumeComp<Bloom>(prof);
            bl.threshold.Override(bloomThresh);
            bl.intensity.Override(bloomInt);
            bl.scatter.Override(bloomScatter);
            bl.clamp.Override(7.0f);
            bl.highQualityFiltering.Override(true);

            var ca = EnsureVolumeComp<ColorAdjustments>(prof);
            ca.postExposure.Override(exposure);
            ca.contrast.Override(contrast);
            ca.saturation.Override(saturation);
            ca.colorFilter.Override(Color.white);

            var st = EnsureVolumeComp<SplitToning>(prof);
            st.shadows.Override(splitShadow);
            st.highlights.Override(splitHigh);
            st.balance.Override(splitBalance);

            var vig = EnsureVolumeComp<Vignette>(prof);
            vig.intensity.Override(vignette);
            vig.smoothness.Override(0.48f);

            var fg = EnsureVolumeComp<FilmGrain>(prof);
            fg.type.Override(FilmGrainLookup.Thin1);
            fg.intensity.Override(grain);

            EditorUtility.SetDirty(prof);
            sb.AppendLine($"  Calibrated PostProfile {Path.GetFileName(path)}: exp={exposure:F2}, bloom={bloomInt:F2}@{bloomThresh:F2}, split=({splitShadow.r:F2},{splitShadow.b:F2})->({splitHigh.r:F2},{splitHigh.b:F2})");
        }

        static void UpgradeAllPostProfiles(StringBuilder sb)
        {
            sb.AppendLine("[Wave 1C] Unifying Cinematic ACES + Oriental SplitToning PostProfiles (V38.2 Chiaroscuro Calibration):");
            // Act 1 Underworld: Deep Subterranean Chiaroscuro Shadows <-> Warm Amber Lantern & Spectral Jade Highlights
            ConfigurePostProfile(PostAct1Path, 0.04f, 20f, 12f, 1.15f, 0.24f, 0.62f,
                new Color(0.82f, 0.93f, 1.00f), new Color(1.00f, 0.90f, 0.78f), -8f, 0.22f, 0.022f, sb);
            // Act 2 NineHeaven T1-T2: Crisp Alpine Azure Shadows <-> Warm Sunlit Huangshan Granite Highlights
            ConfigurePostProfile(PostAct2Path, 0.00f, 18f, 10f, 1.28f, 0.18f, 0.56f,
                new Color(0.88f, 0.94f, 1.00f), new Color(1.00f, 0.95f, 0.88f), 4f, 0.16f, 0.016f, sb);
            // Act 3 NineHeaven T3-T9: Epic Filmic Cool Slate Shadows <-> Gilded Dawn/Sunset Highlights
            ConfigurePostProfile(PostAct3Path, -0.02f, 18f, 10f, 1.26f, 0.20f, 0.58f,
                new Color(0.86f, 0.92f, 1.00f), new Color(1.00f, 0.93f, 0.84f), 6f, 0.16f, 0.016f, sb);
        }

        static void UpgradeCoreMaterials(StringBuilder sb)
        {
            sb.AppendLine("[Wave 1D + Wave 2 + Wave 3] V38.2 Global RealistPBR _SHFloor Clamp + Hero Material Calibration:");

            // 0. GLOBAL REALISTPBR SWEEP: Fix all 64+ legacy _SHFloor=0.48..0.88 materials that flattened shadow contrast across Act 2 & Act 3!
            int sweptUw = 0, sweptOut = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game/Models/Realms" }))
            {
                string mp = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (m == null || m.shader == null || m.shader.name != "Zaomeng/NineHeaven/RealistPBR_URP") continue;
                bool isUw = mp.IndexOf("Underworld", StringComparison.OrdinalIgnoreCase) >= 0;
                bool dirty = false;
                if (isUw)
                {
                    if (m.HasProperty("_SHFloor") && m.GetFloat("_SHFloor") > 0.16f) { m.SetFloat("_SHFloor", 0.14f); dirty = true; }
                    if (m.HasProperty("_GlossScale") && m.GetFloat("_GlossScale") > 0.36f) { m.SetFloat("_GlossScale", 0.30f); dirty = true; }
                    if (m.HasProperty("_DetailStrength") && m.GetFloat("_DetailStrength") < 0.38f) { m.SetFloat("_DetailStrength", 0.42f); dirty = true; }
                    if (m.HasProperty("_BumpScale") && m.GetFloat("_BumpScale") < 1.55f) { m.SetFloat("_BumpScale", 1.70f); dirty = true; }
                    if (dirty) { EditorUtility.SetDirty(m); sweptUw++; }
                }
                else
                {
                    if (m.HasProperty("_SHFloor") && m.GetFloat("_SHFloor") > 0.28f) { m.SetFloat("_SHFloor", 0.24f); dirty = true; }
                    if (m.HasProperty("_AlbedoLift") && m.GetFloat("_AlbedoLift") > 1.08f) { m.SetFloat("_AlbedoLift", 1.04f); dirty = true; }
                    if (m.HasProperty("_DetailStrength") && m.GetFloat("_DetailStrength") < 0.38f) { m.SetFloat("_DetailStrength", 0.42f); dirty = true; }
                    if (m.HasProperty("_BumpScale") && m.GetFloat("_BumpScale") < 1.60f) { m.SetFloat("_BumpScale", 1.72f); dirty = true; }
                    if (m.HasProperty("_AntiTileBlend") && m.GetFloat("_AntiTileBlend") < 0.34f) { m.SetFloat("_AntiTileBlend", 0.38f); dirty = true; }
                    if (dirty) { EditorUtility.SetDirty(m); sweptOut++; }
                }
            }
            sb.AppendLine($"  Global RealistPBR shadow-contrast sweep updated {sweptUw} Underworld + {sweptOut} Outdoor materials.");

            // 1. Act 1 Naihe Physical River Water (V38.4 Glossy Obsidian Mirror Reflection + Subtle Eroded Foam & Far Abyss Dissolve!)
            var naiMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Models/Realms/Underworld_URP_Candidate/Materials/Black_river_native_9258.mat");
            if (naiMat != null)
            {
                var sh = Shader.Find("Zaomeng/Underworld/NaiRiver_URP");
                if (sh) naiMat.shader = sh;
                naiMat.SetColor("_Color", new Color(0.006f, 0.016f, 0.024f, 1f));
                naiMat.SetColor("_ShallowColor", new Color(0.032f, 0.105f, 0.120f, 1f));
                naiMat.SetColor("_MistColor", new Color(0.08f, 0.22f, 0.28f, 1f));
                naiMat.SetColor("_FoamColor", new Color(0.48f, 0.62f, 0.66f, 1f));
                naiMat.SetColor("_LanternTint", new Color(1.00f, 0.56f, 0.20f, 1f));
                naiMat.SetFloat("_DepthFade", 2.2f);
                naiMat.SetFloat("_FoamDepth", 0.68f);
                naiMat.SetFloat("_RefractionStrength", 0.022f);
                naiMat.SetFloat("_RippleStrength", 0.85f);
                naiMat.SetFloat("_FlowSpeed", 0.52f);
                EditorUtility.SetDirty(naiMat);
                sb.AppendLine("  Upgraded Act 1 Naihe River to V38.4 mirror-obsidian reflection + subtle eroded foam & abyss dissolve.");
            }

            // 2. Act 1 Cavern Shale, Basalt & S4 Ghost Gate Weathered Materials
            string uwMats = "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Materials";
            void TuneUWStone(string file, float tile, float bump, float det, float shFloor, float wet)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{uwMats}/{file}");
                if (m == null) return;
                if (m.HasProperty("_TileScale")) m.SetFloat("_TileScale", tile);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bump);
                if (m.HasProperty("_DetailScale")) m.SetFloat("_DetailScale", 4.2f);
                if (m.HasProperty("_DetailStrength")) m.SetFloat("_DetailStrength", det);
                if (m.HasProperty("_SHFloor")) m.SetFloat("_SHFloor", shFloor);
                if (m.HasProperty("_Wetness")) m.SetFloat("_Wetness", wet);
                if (m.HasProperty("_GlossScale")) m.SetFloat("_GlossScale", 0.30f);
                EditorUtility.SetDirty(m);
            }
            TuneUWStone("Cave_damp_shale_native_9B76.mat", 0.24f, 2.05f, 0.46f, 0.14f, 0.34f);
            TuneUWStone("玄武岩_native_75CA.mat",            0.24f, 2.10f, 0.46f, 0.14f, 0.30f);
            TuneUWStone("Chiselled_basalt_native_7B10.mat", 0.38f, 1.95f, 0.44f, 0.15f, 0.36f);
            TuneUWStone("旧青石雕面_native_9BFC.mat",        0.42f, 1.90f, 0.46f, 0.14f, 0.24f);
            // V38.6 FIX P0 (Shots 02-04, 20): Replace uniform brick-wall UV texture on Act 1 natural cave shale with true fractured triplanar granite rock!
            var srcCliffRock = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PhotorealCliffGranite.mat");
            if (srcCliffRock != null)
            {
                foreach (string cf in new[] { "Cave_damp_shale_native_9B76.mat", "玄武岩_native_75CA.mat" })
                {
                    var cm = AssetDatabase.LoadAssetAtPath<Material>($"{uwMats}/{cf}");
                    if (cm == null) continue;
                    foreach (string tp in new[] { "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_HeightMap" })
                        if (srcCliffRock.HasProperty(tp) && cm.HasProperty(tp) && srcCliffRock.GetTexture(tp) != null)
                            cm.SetTexture(tp, srcCliffRock.GetTexture(tp));
                    if (cm.HasProperty("_UseMeshUV")) cm.SetFloat("_UseMeshUV", 0f);
                    if (cm.HasProperty("_AntiTileBlend")) cm.SetFloat("_AntiTileBlend", 0.58f);
                    if (cm.HasProperty("_Color")) cm.SetColor("_Color", new Color(0.32f, 0.38f, 0.42f, 1f));
                    EditorUtility.SetDirty(cm);
                }
                sb.AppendLine("  Swapped Act 1 natural cave walls from uniform brick texture -> seamless triplanar fractured basalt rock.");
            }
            // Darken wet bank boulders (UW_WH_BankRock_*) so they read as dark wet river basalt instead of bright grey stippled mounds!
            var uwBankBasalt = AssetDatabase.LoadAssetAtPath<Material>($"{uwMats}/M_UW_URP_WetCavernBasalt.mat");
            if (uwBankBasalt != null)
            {
                if (uwBankBasalt.HasProperty("_Color")) uwBankBasalt.SetColor("_Color", new Color(0.22f, 0.26f, 0.28f, 1f));
                if (uwBankBasalt.HasProperty("_BaseColor")) uwBankBasalt.SetColor("_BaseColor", new Color(0.22f, 0.26f, 0.28f, 1f));
                if (uwBankBasalt.HasProperty("_SHFloor")) uwBankBasalt.SetFloat("_SHFloor", 0.12f);
                if (uwBankBasalt.HasProperty("_Wetness")) uwBankBasalt.SetFloat("_Wetness", 0.58f);
                if (uwBankBasalt.HasProperty("_GlossScale")) uwBankBasalt.SetFloat("_GlossScale", 0.34f);
                if (uwBankBasalt.HasProperty("_DetailStrength")) uwBankBasalt.SetFloat("_DetailStrength", 0.24f);
                EditorUtility.SetDirty(uwBankBasalt);
            }

            var uwGateWood = AssetDatabase.LoadAssetAtPath<Material>($"{uwMats}/烟熏榆木_native_638A.mat");
            if (uwGateWood != null)
            {
                uwGateWood.SetColor("_Color", new Color(0.36f, 0.24f, 0.20f, 1f)); // Weathered dark charred temple elmwood!
                uwGateWood.SetFloat("_GlossScale", 0.24f);
                uwGateWood.SetFloat("_Wetness", 0.18f);
                uwGateWood.SetFloat("_BumpScale", 1.85f);
                uwGateWood.SetFloat("_DetailStrength", 0.48f);
                uwGateWood.SetFloat("_CreviceStrength", 0.68f);
                uwGateWood.SetFloat("_RunoffStrength", 0.48f);
                uwGateWood.SetFloat("_SHFloor", 0.14f);
                EditorUtility.SetDirty(uwGateWood);
            }
            var uwBronze = AssetDatabase.LoadAssetAtPath<Material>($"{uwMats}/氧化青铜_native_91A8.mat");
            if (uwBronze != null)
            {
                uwBronze.SetColor("_Color", new Color(0.32f, 0.42f, 0.38f, 1f));
                if (uwBronze.HasProperty("_MetalBoost")) uwBronze.SetFloat("_MetalBoost", 0.55f);
                if (uwBronze.HasProperty("_SHFloor")) uwBronze.SetFloat("_SHFloor", 0.14f);
                EditorUtility.SetDirty(uwBronze);
            }

            // 3. Act 1 S4 Dragon Brazier Ember Bed -> Authentic Glowing Molten Charcoal Orange-Red (fixes cyan bowl disc!)
            var emberMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss/Materials/UW_BossTerrace_BrazierEmber_URP.mat");
            if (emberMat != null)
            {
                emberMat.SetColor("_BaseColor", new Color(0.24f, 0.05f, 0.02f, 1f));
                emberMat.EnableKeyword("_EMISSION");
                if (emberMat.HasProperty("_EmissionColor"))
                    emberMat.SetColor("_EmissionColor", new Color(2.40f, 0.48f, 0.05f, 1f));
                EditorUtility.SetDirty(emberMat);
            }
            var cauldronBronze = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss/Materials/UW_Halberd_VerdigrisBronze_URP.mat");
            if (cauldronBronze != null)
            {
                if (cauldronBronze.HasProperty("_BaseColor")) cauldronBronze.SetColor("_BaseColor", new Color(0.24f, 0.27f, 0.25f, 1f)); // Hammered dark antique bronze (kills shiny plastic cyan spear!)
                if (cauldronBronze.HasProperty("_Metallic")) cauldronBronze.SetFloat("_Metallic", 0.82f);
                if (cauldronBronze.HasProperty("_Smoothness")) cauldronBronze.SetFloat("_Smoothness", 0.44f);
                EditorUtility.SetDirty(cauldronBronze);
            }

            // 4. Act 1 Boss Body Armor PBR Material Calibration (V39 Hunyuan3D-2.1 3.3B + 4K PBR maps!)
            foreach (string bp in new[]
            {
                "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss/Models/UW_Boss_SoulWarden.fbx",
                "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss/Textures/UW_Boss_Albedo_4K.png",
                "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss/Textures/UW_Boss_Normal_4K.png",
                "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss/Textures/UW_Boss_CharAAA_MAS_4K.png",
                "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss/Textures/UW_Boss_AO_4K.png",
                "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Models/T2_ChainedBuddhaBoulder_V6.fbx",
                "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Models/T2_GrandCliffGate_V10.fbx",
                "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/Models/V27_3A_CelestialSkyPillar.fbx",
                "Assets/_Game/Models/Realms/NineHeavenKit/Tier3/MoonRework_Candidate/T3_AG_MoonScreen.fbx"
            })
                AssetDatabase.ImportAsset(bp, ImportAssetOptions.ForceUpdate);
            var bossMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss/Materials/UW_Boss_Armor_URP.mat");
            if (bossMat != null)
            {
                if (bossMat.HasProperty("_BaseColor")) bossMat.SetColor("_BaseColor", new Color(0.86f, 0.85f, 0.83f, 1f));
                if (bossMat.HasProperty("_Color")) bossMat.SetColor("_Color", new Color(0.86f, 0.85f, 0.83f, 1f));
                if (bossMat.HasProperty("_BumpScale")) bossMat.SetFloat("_BumpScale", 1.35f);
                if (bossMat.HasProperty("_Smoothness")) bossMat.SetFloat("_Smoothness", 0.52f);
                if (bossMat.HasProperty("_Metallic")) bossMat.SetFloat("_Metallic", 0.62f);
                if (bossMat.HasProperty("_OcclusionStrength")) bossMat.SetFloat("_OcclusionStrength", 0.96f);
                if (bossMat.HasProperty("_MicroWeaveStrength")) bossMat.SetFloat("_MicroWeaveStrength", 0.00f); // Kill burlap-grid stamping across face/robe!
                if (bossMat.HasProperty("_DetailNormalStrength")) bossMat.SetFloat("_DetailNormalStrength", 0.22f);
                if (bossMat.HasProperty("_DetailTile")) bossMat.SetFloat("_DetailTile", 36f);
                if (bossMat.HasProperty("_EdgeWearSpec")) bossMat.SetFloat("_EdgeWearSpec", 0.56f);
                if (bossMat.HasProperty("_SkinSSSStrength")) bossMat.SetFloat("_SkinSSSStrength", 0.38f);
                if (bossMat.HasProperty("_RimStrength")) bossMat.SetFloat("_RimStrength", 0.68f);
                if (bossMat.HasProperty("_RimColor")) bossMat.SetColor("_RimColor", new Color(0.32f, 0.78f, 0.86f, 1f));
                if (bossMat.HasProperty("_EmissionColor")) bossMat.SetColor("_EmissionColor", new Color(0.002f, 0.006f, 0.008f, 1f));
                EditorUtility.SetDirty(bossMat);
                sb.AppendLine("  Calibrated Act 1 Boss 4K PBR armor + enabled CharAAA_URP micro-weave & detail normals.");
            }

            // 5. Act 2 Hero Cliffs & T2 Wet Plaza (kill horizontal concrete banding & dark wood crush!)
            var t1Cliff = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PhotorealCliffGranite.mat");
            if (t1Cliff != null)
            {
                t1Cliff.SetFloat("_TileScale", 0.34f);
                t1Cliff.SetFloat("_AntiTileBlend", 0.52f);
                t1Cliff.SetFloat("_DetailScale", 4.4f);
                t1Cliff.SetFloat("_DetailStrength", 0.50f);
                t1Cliff.SetFloat("_BumpScale", 2.15f);
                t1Cliff.SetFloat("_MacroVar", 0.54f);
                t1Cliff.SetFloat("_CrackScale", 1.45f);
                t1Cliff.SetFloat("_CrackStrength", 0.62f);
                t1Cliff.SetFloat("_RunoffStrength", 0.50f);
                t1Cliff.SetFloat("_TopAmount", 0.44f);
                t1Cliff.SetFloat("_Wetness", 0.14f);
                t1Cliff.SetFloat("_GlossScale", 0.24f);
                t1Cliff.SetFloat("_SHFloor", 0.24f);
                EditorUtility.SetDirty(t1Cliff);
            }
            var t2Wet = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_T2WetPlaza.mat");
            if (t2Wet != null)
            {
                t2Wet.SetFloat("_PuddleStrength", 0.52f);
                t2Wet.SetFloat("_PuddleThresh", 0.72f);
                t2Wet.SetFloat("_PuddleMaskBoost", 0.55f);
                t2Wet.SetColor("_SkyReflTint", new Color(0.72f, 0.80f, 0.88f, 1f));
                t2Wet.SetFloat("_Wetness", 0.26f);
                t2Wet.SetFloat("_SHFloor", 0.25f);
                t2Wet.SetFloat("_DetailStrength", 0.42f);
                EditorUtility.SetDirty(t2Wet);
            }
            var t2Terra = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PeelingTerracotta.mat");
            if (t2Terra != null)
            {
                t2Terra.SetFloat("_MacroVar", 0.48f);
                t2Terra.SetFloat("_RunoffStrength", 0.62f);
                t2Terra.SetFloat("_CreviceStrength", 0.72f);
                t2Terra.SetFloat("_DetailStrength", 0.44f);
                t2Terra.SetFloat("_BumpScale", 1.90f);
                t2Terra.SetFloat("_SHFloor", 0.24f);
                EditorUtility.SetDirty(t2Terra);
            }
            var t2Limestone = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V17_T2LimestoneWall.mat");
            if (t2Limestone != null)
            {
                if (t2Limestone.HasProperty("_Color")) t2Limestone.SetColor("_Color", new Color(0.58f, 0.56f, 0.51f, 1f));
                if (t2Limestone.HasProperty("_BaseColor")) t2Limestone.SetColor("_BaseColor", new Color(0.58f, 0.56f, 0.51f, 1f));
                if (t2Limestone.HasProperty("_SHFloor")) t2Limestone.SetFloat("_SHFloor", 0.22f);
                if (t2Limestone.HasProperty("_CreviceStrength")) t2Limestone.SetFloat("_CreviceStrength", 0.74f);
                EditorUtility.SetDirty(t2Limestone);
            }
            var t2Wood = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_AgedGateWood.mat");
            if (t2Wood != null)
            {
                if (t2Wood.HasProperty("_BaseColor")) t2Wood.SetColor("_BaseColor", new Color(0.50f, 0.35f, 0.25f, 1f));
                if (t2Wood.HasProperty("_Color")) t2Wood.SetColor("_Color", new Color(0.50f, 0.35f, 0.25f, 1f));
                if (t2Wood.HasProperty("_Smoothness")) t2Wood.SetFloat("_Smoothness", 0.36f);
                if (t2Wood.HasProperty("_BumpScale")) t2Wood.SetFloat("_BumpScale", 0.92f);
                EditorUtility.SetDirty(t2Wood);
            }

            // 6. Act 3 T3 Giant Moss Cliff + T4 Warm Volcanic Basalt + T6 Rain-Slicked Storm Cliffs
            var t3Cliff = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T3_MossCliff.mat");
            if (t3Cliff != null)
            {
                t3Cliff.SetFloat("_TileScale", 0.32f);
                t3Cliff.SetFloat("_AntiTileBlend", 0.48f);
                t3Cliff.SetFloat("_DetailScale", 4.4f);
                t3Cliff.SetFloat("_DetailStrength", 0.50f);
                t3Cliff.SetFloat("_BumpScale", 2.15f);
                t3Cliff.SetFloat("_MacroVar", 0.48f);
                t3Cliff.SetFloat("_CrackStrength", 0.60f);
                t3Cliff.SetFloat("_TopAmount", 0.56f);
                t3Cliff.SetFloat("_Wetness", 0.16f);
                t3Cliff.SetFloat("_GlossScale", 0.26f);
                t3Cliff.SetFloat("_SHFloor", 0.24f);
                t3Cliff.SetColor("_Color", new Color(0.72f, 0.76f, 0.70f, 1f));
                EditorUtility.SetDirty(t3Cliff);
            }
            foreach (string t4m in new[] { "M_V18_T4_BasaltLava.mat", "M_V18_T4_BasaltCliff.mat", "M_V18_T4_BasaltFloor.mat", "M_V18_T4_BasaltWall.mat", "M_V18_T4_BasaltStair.mat" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{T39Mats}/{t4m}");
                if (m == null) continue;
                m.SetColor("_Color", new Color(0.40f, 0.35f, 0.32f, 1f)); // Warm volcanic charcoal-basalt (fixes blue-grey clash!)
                m.SetFloat("_Desaturate", 0.42f);
                m.SetFloat("_SHFloor", 0.20f);
                m.SetFloat("_TileScale", Mathf.Max(m.GetFloat("_TileScale"), 0.30f));
                m.SetFloat("_DetailStrength", 0.46f);
                m.SetFloat("_BumpScale", 2.05f);
                if (t4m.Contains("Lava"))
                {
                    m.SetFloat("_EmberStrength", 1.55f);
                    m.SetFloat("_EmberThresh", 0.74f);
                    m.SetColor("_EmberCoreColor", new Color(2.2f, 0.44f, 0.05f, 1f));
                    m.SetColor("_EmberEdgeColor", new Color(1.1f, 0.14f, 0.02f, 1f));
                }
                EditorUtility.SetDirty(m);
            }
            var t6Cliff = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T6_StormCliff.mat");
            if (t6Cliff != null)
            {
                t6Cliff.SetFloat("_TileScale", 0.34f);
                t6Cliff.SetFloat("_AntiTileBlend", 0.48f);
                t6Cliff.SetFloat("_DetailScale", 4.2f);
                t6Cliff.SetFloat("_DetailStrength", 0.52f);
                t6Cliff.SetFloat("_BumpScale", 2.20f);
                t6Cliff.SetFloat("_Wetness", 0.68f);
                t6Cliff.SetFloat("_GlossScale", 0.46f);
                t6Cliff.SetFloat("_SHFloor", 0.22f);
                t6Cliff.SetColor("_Color", new Color(0.46f, 0.52f, 0.60f, 1f));
                EditorUtility.SetDirty(t6Cliff);
            }
            var t6BaguaInlay = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T6_BaguaInlay.mat");
            if (t6BaguaInlay != null)
            {
                t6BaguaInlay.SetColor("_Color", new Color(0.14f, 0.19f, 0.24f, 1f)); // Wet glossy obsidian-bronze storm mirror!
                t6BaguaInlay.SetFloat("_Wetness", 0.88f);
                t6BaguaInlay.SetFloat("_MetalBoost", 0.45f);
                t6BaguaInlay.SetFloat("_PuddleStrength", 1.25f);
                t6BaguaInlay.SetFloat("_PuddleThresh", 0.42f);
                t6BaguaInlay.SetFloat("_PuddleMaskBoost", 0.85f);
                t6BaguaInlay.SetColor("_SkyReflTint", new Color(0.56f, 0.72f, 0.90f, 1f));
                t6BaguaInlay.SetFloat("_SHFloor", 0.20f);
                EditorUtility.SetDirty(t6BaguaInlay);
            }
            var t5Roof = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_SnowRoof.mat");
            if (t5Roof != null)
            {
                t5Roof.SetFloat("_SnowStrength", 0.56f); // Let dark glazed roof tile ribs peek through snow!
                t5Roof.SetFloat("_SnowThresh", 0.66f);
                t5Roof.SetFloat("_SHFloor", 0.22f);
                t5Roof.SetFloat("_BumpScale", 1.95f);
                EditorUtility.SetDirty(t5Roof);
            }

            // 7. Act 3 T5 Alpine Snow Floor, Snow Cliff, & V37/V19 3D Snow Caps (real wind-blown drifted snow + deep azure snow shadows!)
            var t5Floor = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_SnowFloor.mat");
            if (t5Floor != null)
            {
                t5Floor.SetColor("_Color", new Color(0.56f, 0.60f, 0.66f, 1f));
                t5Floor.SetFloat("_SHFloor", 0.24f);
                t5Floor.SetFloat("_SnowStrength", 0.48f);
                t5Floor.SetFloat("_SnowThresh", 0.60f);
                t5Floor.SetColor("_SnowColor", new Color(0.94f, 0.97f, 1.00f, 1f));
                t5Floor.SetColor("_SnowShadowColor", new Color(0.42f, 0.58f, 0.84f, 1f));
                t5Floor.SetFloat("_SnowSparkle", 0.72f);
                t5Floor.SetFloat("_TileScale", 0.38f);
                t5Floor.SetFloat("_BumpScale", 1.95f);
                t5Floor.SetFloat("_CrackStrength", 0.62f);
                t5Floor.SetFloat("_CreviceStrength", 0.72f);
                t5Floor.SetFloat("_DetailStrength", 0.46f);
                EditorUtility.SetDirty(t5Floor);
            }
            var t5Stair = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_SnowStair.mat");
            if (t5Stair != null)
            {
                t5Stair.SetColor("_Color", new Color(0.54f, 0.58f, 0.64f, 1f));
                t5Stair.SetFloat("_SHFloor", 0.24f);
                t5Stair.SetFloat("_SnowStrength", 0.44f);
                t5Stair.SetFloat("_SnowThresh", 0.62f);
                t5Stair.SetColor("_SnowColor", new Color(0.94f, 0.97f, 1.00f, 1f));
                t5Stair.SetColor("_SnowShadowColor", new Color(0.42f, 0.58f, 0.84f, 1f));
                t5Stair.SetFloat("_SnowSparkle", 0.66f);
                EditorUtility.SetDirty(t5Stair);
            }
            var t5RoofSnow = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_SnowRoof.mat");
            if (t5RoofSnow != null)
            {
                t5RoofSnow.SetFloat("_SnowStrength", 0.76f);
                t5RoofSnow.SetFloat("_SnowThresh", 0.54f);
                t5RoofSnow.SetFloat("_SnowSparkle", 0.70f);
                EditorUtility.SetDirty(t5RoofSnow);
            }
            var t5Cliff = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_SnowCliff.mat");
            if (t5Cliff != null)
            {
                t5Cliff.SetFloat("_TileScale", 0.30f);
                t5Cliff.SetFloat("_DetailScale", 4.2f);
                t5Cliff.SetFloat("_DetailStrength", 0.48f);
                t5Cliff.SetFloat("_BumpScale", 2.10f);
                t5Cliff.SetFloat("_SHFloor", 0.22f);
                t5Cliff.SetFloat("_SnowStrength", 0.86f);
                t5Cliff.SetFloat("_SnowThresh", 0.58f);
                t5Cliff.SetColor("_SnowShadowColor", new Color(0.40f, 0.56f, 0.82f, 1f));
                t5Cliff.SetFloat("_GlossScale", 0.24f);
                EditorUtility.SetDirty(t5Cliff);
            }
            foreach (string sp in new[] { V37Mats + "/M_V37_T5_SnowCap3D.mat", T39Mats + "/M_V19_T5_SnowCapPure.mat" })
            {
                var sc = AssetDatabase.LoadAssetAtPath<Material>(sp);
                if (sc == null) continue;
                sc.SetFloat("_SHFloor", 0.22f);
                sc.SetFloat("_SnowStrength", 0.96f);
                sc.SetFloat("_SnowThresh", 0.38f);
                sc.SetColor("_Color", new Color(0.28f, 0.36f, 0.34f, 1f));
                sc.SetColor("_SnowColor", new Color(0.92f, 0.96f, 1.00f, 1f));
                sc.SetColor("_SnowShadowColor", new Color(0.38f, 0.54f, 0.82f, 1f));
                sc.SetFloat("_SnowSparkle", 0.60f);
                sc.SetFloat("_BumpScale", 1.90f);
                sc.SetFloat("_DetailStrength", 0.46f);
                sc.SetFloat("_GlossScale", 0.24f);
                EditorUtility.SetDirty(sc);
            }

            // 8. Act 3 T7 Luminous Warm-Dawn Ivory-Celadon Jade Wall & Floor (V39 restores golden dawn warmth lost in V38.8!)
            var t7Wall = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T7_CeladonJade.mat");
            if (t7Wall != null)
            {
                t7Wall.SetFloat("_SHFloor", 0.28f);
                t7Wall.SetColor("_Color", new Color(0.88f, 0.89f, 0.78f, 1f));
                t7Wall.SetFloat("_BumpScale", 1.85f);
                t7Wall.SetFloat("_DetailScale", 4.0f);
                t7Wall.SetFloat("_DetailStrength", 0.44f);
                t7Wall.SetFloat("_MacroVar", 0.46f);
                t7Wall.SetFloat("_RunoffStrength", 0.54f);
                t7Wall.SetFloat("_CreviceStrength", 0.72f);
                t7Wall.SetFloat("_CrackStrength", 0.52f);
                t7Wall.SetFloat("_TopAmount", 0.32f);
                t7Wall.SetFloat("_GlossScale", 0.34f);
                EditorUtility.SetDirty(t7Wall);
            }
            var t7Floor = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T7_JadeFloor.mat");
            if (t7Floor != null)
            {
                t7Floor.SetFloat("_SHFloor", 0.26f);
                t7Floor.SetColor("_Color", new Color(0.75f, 0.76f, 0.68f, 1f));
                t7Floor.SetFloat("_BumpScale", 1.90f);
                t7Floor.SetFloat("_DetailStrength", 0.46f);
                t7Floor.SetFloat("_MacroVar", 0.48f);
                t7Floor.SetFloat("_CrackStrength", 0.60f);
                t7Floor.SetFloat("_CreviceStrength", 0.72f);
                t7Floor.SetFloat("_PuddleStrength", 0.48f);
                t7Floor.SetFloat("_PuddleThresh", 0.68f);
                t7Floor.SetColor("_SkyReflTint", new Color(0.96f, 0.82f, 0.66f, 1f));
                EditorUtility.SetDirty(t7Floor);
            }
            var t7Stair = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T7_JadeStair.mat");
            if (t7Stair != null)
            {
                t7Stair.SetColor("_Color", new Color(0.72f, 0.74f, 0.66f, 1f));
                t7Stair.SetFloat("_SHFloor", 0.25f);
                EditorUtility.SetDirty(t7Stair);
            }
            var v37MossSoil = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_MossRockSoil_3A.mat");
            if (v37MossSoil != null)
            {
                v37MossSoil.SetColor("_Color", new Color(0.40f, 0.39f, 0.35f, 1f));
                v37MossSoil.SetFloat("_TopAmount", 0.42f);
                v37MossSoil.SetColor("_TopColor", new Color(0.20f, 0.25f, 0.14f, 1f));
                v37MossSoil.SetFloat("_SHFloor", 0.22f);
                EditorUtility.SetDirty(v37MossSoil);
            }
            var v37VineLeaf = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_CliffVineLeaf_3A.mat");
            if (v37VineLeaf != null)
            {
                v37VineLeaf.SetColor("_Color", new Color(0.44f, 0.54f, 0.36f, 1f));
                v37VineLeaf.SetFloat("_Desaturate", 0.38f);
                EditorUtility.SetDirty(v37VineLeaf);
            }
            var v37Peach = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_T7_PeachBlossom_3A.mat");
            if (v37Peach != null)
            {
                v37Peach.SetColor("_Color", new Color(0.94f, 0.70f, 0.79f, 1f));
                v37Peach.SetColor("_TranslucencyColor", new Color(1.00f, 0.58f, 0.72f, 1f));
                v37Peach.SetFloat("_TranslucencyStrength", 0.55f);
                EditorUtility.SetDirty(v37Peach);
            }

            // 9. Act 3 T8 Masonry Plinth & T9 Summit Floor (rich sunset gold puddles, ZERO flat salmon sheen!)
            var t8Plinth = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T8_PlinthStone.mat");
            if (t8Plinth != null)
            {
                t8Plinth.SetFloat("_SHFloor", 0.24f);
                t8Plinth.SetColor("_Color", new Color(0.70f, 0.66f, 0.62f, 1f));
                t8Plinth.SetFloat("_TileScale", 0.42f);
                t8Plinth.SetFloat("_BumpScale", 1.95f);
                t8Plinth.SetFloat("_DetailStrength", 0.46f);
                t8Plinth.SetFloat("_LichenAmount", 0.22f);
                t8Plinth.SetFloat("_Wetness", 0.28f);
                t8Plinth.SetFloat("_GlossScale", 0.30f);
                EditorUtility.SetDirty(t8Plinth);
            }
            var t9Floor = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T9_SummitFloor.mat");
            if (t9Floor != null)
            {
                t9Floor.SetFloat("_SHFloor", 0.22f);
                t9Floor.SetFloat("_BumpScale", 1.90f);
                t9Floor.SetFloat("_DetailStrength", 0.48f);
                t9Floor.SetFloat("_PuddleStrength", 1.08f);       // V38.5 mortar-basin physical rainwater puddles reflecting sky even in shadow!
                t9Floor.SetFloat("_PuddleScale", 0.30f);
                t9Floor.SetFloat("_PuddleThresh", 0.50f);
                t9Floor.SetFloat("_PuddleMaskBoost", 0.78f);
                t9Floor.SetColor("_SkyReflTint", new Color(0.94f, 0.72f, 0.48f, 1f));
                t9Floor.SetFloat("_Wetness", 0.36f);
                t9Floor.SetFloat("_GlossScale", 0.42f);
                EditorUtility.SetDirty(t9Floor);
            }
            // Rain-soak ALL T6 Thunder Marsh courtyard stone materials (glossy dark rain-wet stone, NOT opaque sky-blue mirror paint!)
            foreach (string t6m in new[] { "M_V18_T6_WetFloor.mat", "M_V18_T6_WetStair.mat", "M_V18_T6_StormWall.mat", "M_V18_T6_BaguaDark.mat" })
            {
                var m6 = AssetDatabase.LoadAssetAtPath<Material>($"{T39Mats}/{t6m}");
                if (m6 == null) continue;
                m6.SetFloat("_SHFloor", 0.20f);
                m6.SetFloat("_Wetness", 0.72f);
                m6.SetFloat("_GlossScale", 0.48f);
                m6.SetFloat("_PuddleStrength", 0.54f);
                m6.SetFloat("_PuddleScale", 0.30f);
                m6.SetFloat("_PuddleThresh", 0.62f);
                m6.SetFloat("_PuddleMaskBoost", 0.64f);
                m6.SetColor("_SkyReflTint", new Color(0.42f, 0.56f, 0.72f, 1f));
                m6.SetFloat("_DetailStrength", 0.46f);
                EditorUtility.SetDirty(m6);
            }
            sb.AppendLine("  Calibrated all Act 1/2/3 hero PBR cliff, lava, storm, snow, masonry, foliage & puddle materials.");
        }

        static Material LoadOrCreateMat(string name, Shader sh, Material copyFrom = null)
        {
            string p = $"{V38Mats}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null)
            {
                m = copyFrom != null ? new Material(copyFrom) : new Material(sh);
                AssetDatabase.CreateAsset(m, p);
            }
            else if (copyFrom != null) m.CopyPropertiesFromMaterial(copyFrom);
            if (sh != null && m.shader != sh) m.shader = sh;
            return m;
        }

        static Material MakeVfxMat(string name, Shader sh, Color tint, int shapeMode, float softDepth, float hdr, Texture2D spriteTex = null, float nearFade = 2.8f)
        {
            var m = LoadOrCreateMat(name, sh);
            m.SetColor("_Color", tint);
            m.SetFloat("_ShapeMode", shapeMode);
            m.SetFloat("_SoftDepthFade", softDepth);
            m.SetFloat("_HDRBoost", hdr);
            if (m.HasProperty("_NearCamFade")) m.SetFloat("_NearCamFade", nearFade);
            if (spriteTex != null)
            {
                m.SetTexture("_MainTex", spriteTex);
                m.SetFloat("_UseTex", 1f);
            }
            else if (m.HasProperty("_UseTex"))
            {
                m.SetFloat("_UseTex", 0f);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D LoadAlphaTex(string assetPath)
        {
            var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti != null)
            {
                bool d = false;
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; d = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; d = true; }
                if (d) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        static Material BuildContactShadowDecalMat(Material templateDecal)
        {
            string texPath = V38Root + "/Textures/T_V38_ContactShadow_RGBA.png";
            Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), V38Root + "/Textures"));
            const int S = 128;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float nx = (x / (float)(S - 1)) * 2f - 1f;
                float ny = (y / (float)(S - 1)) * 2f - 1f;
                float r2 = nx * nx + ny * ny;
                float a = Mathf.Clamp01(Mathf.Exp(-r2 * 4.4f) * Mathf.SmoothStep(1.0f, 0.25f, Mathf.Sqrt(r2))) * 0.72f;
                t.SetPixel(x, y, new Color(0.02f, 0.025f, 0.032f, a));
            }
            t.Apply();
            File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), texPath), t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            var loaded = LoadAlphaTex(texPath);
            if (templateDecal == null) return null;
            var m = LoadOrCreateMat("M_V38_ContactShadowDecal", templateDecal.shader, templateDecal);
            if (m.HasProperty("Base_Map")) m.SetTexture("Base_Map", loaded);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", loaded);
            if (m.HasProperty("Normal_Blend")) m.SetFloat("Normal_Blend", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material BuildContactShadowQuadMat()
        {
            var sh = Shader.Find("Zaomeng/NineHeaven/ContactShadow_URP") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var m = LoadOrCreateMat("M_V38_ContactShadowQuad", sh);
            m.SetColor("_Color", new Color(0.012f, 0.015f, 0.022f, 1.0f));
            m.SetFloat("_Intensity", 0.88f);
            m.SetFloat("_Falloff", 4.5f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static V38Assets LoadAndConfigureV38Assets(StringBuilder sb)
        {
            string[] fbxs =
            {
                "V38_Hero_StratifiedCliffArmor.fbx",
                "V38_Hero_S3_StalactiteArchCornice.fbx",
                "V38_Hero_T4_GnarledVolcanicIronwood_R3.fbx",
                "V38_Hero_T8_MonumentalViaductPier.fbx",
                "V38_Hero_T2_TimberCorbelAndBracket.fbx",
                "V38_Hero_T2_BronzeChainAnchorBracket.fbx",
                "V38_Hero_T2_CarvedTempleDoors.fbx",
                "V38_Hero_T5_CliffRetainingPier.fbx",
                "V38_Hero_T9_ImperialWarBanner.fbx",
                "V38_Hero_UW_NaihePierFoundation.fbx",
                "V38_Hero_S4_EngravedJadeAltarRing.fbx",
                "V38_Hero_SoaringMountainCrane.fbx",
                "V38_Hero_T1_SeamlessLanternPlinth.fbx",
                "V38_Hero_UW_BotanicalSpiderLily_R2.fbx",
                "V38_Hero_T7_StoneCurbCreviceCluster.fbx",
                "V38_AAA_ImperialFloatingPalace.fbx",
                "V38_AAA_T5_AlpineSnowPavilion.fbx",
                "V38_AAA_UW_S3_StoneArchViaduct.fbx",
                "V38_AAA_T2_BrokenAqueductAbutment.fbx",
                "V38_AAA_T4_AncientGnarledIronwood.fbx",
                "V38_AAA_T7_VolumetricPeachTree.fbx",
                "V38_AAA_T8_TrueCarvedDouGongPier.fbx",
                "V38_AAA_T1_GatePillarPlinth.fbx",
                "V38_AAA_UW_S3_StairStringerWall.fbx"
            };
            foreach (var f in fbxs)
            {
                var imp = AssetImporter.GetAtPath($"{V38Models}/{f}") as ModelImporter;
                if (imp == null) continue;
                bool dirty = false;
                if (imp.importTangents != ModelImporterTangents.CalculateMikk) { imp.importTangents = ModelImporterTangents.CalculateMikk; dirty = true; }
                if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
                if (imp.addCollider) { imp.addCollider = false; dirty = true; }
                if (dirty) imp.SaveAndReimport();
            }

            string v38Tex = V38Root + "/Textures";
            var texSmoke = LoadAlphaTex($"{v38Tex}/T_V38_SoftCurlSmoke.png");
            var texSnow  = LoadAlphaTex($"{v38Tex}/T_V38_SoftSnowFleck.png");
            var texFlame = LoadAlphaTex($"{v38Tex}/T_V38_NaturalFlameWisp.png");
            var texLily  = LoadAlphaTex($"{v38Tex}/T_V38_SpiderLilyPetal_RGBA.png");
            var texPeach = LoadAlphaTex($"{v38Tex}/T_V38_PeachBlossomBranch_RGBA.png");

            var decalScorch = AssetDatabase.LoadAssetAtPath<Material>($"{DecalMats}/M_V31_Decal_AshScorch.mat");

            var a = new V38Assets
            {
                cliffArmor        = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_StratifiedCliffArmor.fbx"),
                s3Arch            = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_S3_StalactiteArchCornice.fbx"),
                t4IronwoodR3      = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_T4_GnarledVolcanicIronwood_R3.fbx"),
                t8ViaductPier     = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_T8_MonumentalViaductPier.fbx"),
                t2Bracket         = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_T2_TimberCorbelAndBracket.fbx"),
                t2AnchorBracket   = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_T2_BronzeChainAnchorBracket.fbx"),
                t2TempleDoors     = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_T2_CarvedTempleDoors.fbx"),
                t5CliffPier       = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_T5_CliffRetainingPier.fbx"),
                t9WarBanner       = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_T9_ImperialWarBanner.fbx"),
                uwNaiheFoundation = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_UW_NaihePierFoundation.fbx"),
                s4AltarRing       = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_S4_EngravedJadeAltarRing.fbx"),
                crane             = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_SoaringMountainCrane.fbx"),
                t1SeamlessPlinth  = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_T1_SeamlessLanternPlinth.fbx"),
                uwSpiderLilyR2    = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_UW_BotanicalSpiderLily_R2.fbx"),
                t7CurbCrevice     = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_Hero_T7_StoneCurbCreviceCluster.fbx"),
                aaaPalace         = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_AAA_ImperialFloatingPalace.fbx"),
                aaaT5Pavilion     = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_AAA_T5_AlpineSnowPavilion.fbx"),
                aaaUwS3Viaduct    = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_AAA_UW_S3_StoneArchViaduct.fbx"),
                aaaUwS3StairWall  = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_AAA_UW_S3_StairStringerWall.fbx"),
                aaaT2Aqueduct     = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_AAA_T2_BrokenAqueductAbutment.fbx"),
                aaaT4Ironwood     = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_AAA_T4_AncientGnarledIronwood.fbx"),
                aaaT7PeachTree    = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_AAA_T7_VolumetricPeachTree.fbx"),
                aaaT8DouGongPier  = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_AAA_T8_TrueCarvedDouGongPier.fbx"),
                aaaT1GatePlinth   = AssetDatabase.LoadAssetAtPath<GameObject>($"{V38Models}/V38_AAA_T1_GatePillarPlinth.fbx"),
                decalMoss         = AssetDatabase.LoadAssetAtPath<Material>($"{DecalMats}/M_V31_Decal_MossSeam.mat"),
                decalScorch       = decalScorch,
                decalContactShadow = BuildContactShadowDecalMat(decalScorch),
                matContactShadowQuad = BuildContactShadowQuadMat(),
            };

            var shVfx     = Shader.Find("Zaomeng/NineHeaven/AmbientParticle_URP");
            var shWater   = Shader.Find("Zaomeng/NineHeaven/PhysicalWater_URP");
            var shPbr     = Shader.Find("Zaomeng/NineHeaven/RealistPBR_URP");
            var shFoliage = Shader.Find("Zaomeng/NineHeaven/LivingFoliage_URP");
            var shLit     = Shader.Find("Universal Render Pipeline/Lit");

            // Wave 4 Ambient Particle Materials (Painterly Sprite Textures + Strict Near-Camera Lens Fade!)
            a.vfxSoulMist   = MakeVfxMat("M_V38_VFX_SoulMist",     shVfx, new Color(0.20f, 0.50f, 0.56f, 0.30f), 3, 1.5f, 1.10f, texSmoke, 3.2f);
            a.vfxGhostWisp  = MakeVfxMat("M_V38_VFX_GhostWisp",    shVfx, new Color(0.40f, 0.94f, 0.90f, 0.88f), 0, 0.5f, 2.25f, null,     2.6f);
            a.vfxSunMote    = MakeVfxMat("M_V38_VFX_SunMote",      shVfx, new Color(1.00f, 0.93f, 0.76f, 0.65f), 0, 0.6f, 1.48f, null,     2.6f);
            a.vfxFirefly    = MakeVfxMat("M_V38_VFX_Firefly",      shVfx, new Color(0.86f, 1.00f, 0.48f, 0.90f), 0, 0.5f, 2.25f, null,     2.6f);
            a.vfxEmber      = MakeVfxMat("M_V38_VFX_Ember",        shVfx, new Color(1.00f, 0.52f, 0.14f, 0.95f), 4, 0.4f, 3.10f, null,     2.4f);
            a.vfxSmoke      = MakeVfxMat("M_V38_VFX_IncenseSmoke", shVfx, new Color(0.76f, 0.76f, 0.80f, 0.32f), 3, 1.3f, 0.95f, texSmoke, 3.2f);
            a.vfxFlame      = MakeVfxMat("M_V38_VFX_NaturalFlame", shVfx, new Color(1.00f, 0.82f, 0.48f, 0.90f), 0, 0.5f, 2.60f, texFlame, 2.2f);
            a.vfxSnow       = MakeVfxMat("M_V38_VFX_AlpineSnow",   shVfx, new Color(0.97f, 0.99f, 1.00f, 0.94f), 2, 0.5f, 1.65f, texSnow,  2.6f);
            a.vfxRain       = MakeVfxMat("M_V38_VFX_StormRain",    shVfx, new Color(0.84f, 0.90f, 0.98f, 0.70f), 5, 0.4f, 1.25f, null,     2.2f);
            a.vfxSpray      = MakeVfxMat("M_V38_VFX_WaterfallSpray",shVfx,new Color(0.84f, 0.92f, 0.98f, 0.46f), 3, 1.6f, 1.12f, texSmoke, 3.0f);
            a.vfxPeachPetal = MakeVfxMat("M_V38_VFX_PeachPetal",   shVfx, new Color(1.00f, 0.72f, 0.82f, 0.88f), 1, 0.4f, 1.20f, null,     2.8f);
            a.vfxDuskEmber  = MakeVfxMat("M_V38_VFX_DuskGoldEmber",shVfx, new Color(1.00f, 0.72f, 0.26f, 0.90f), 4, 0.4f, 2.65f, null,     2.6f);
            a.vfxCloudWisp  = MakeVfxMat("M_V38_VFX_CloudMist",    shVfx, new Color(0.90f, 0.92f, 0.96f, 0.26f), 3, 2.0f, 1.02f, texSmoke, 4.0f);

            // Physical Water Materials for T7 Jade Pool & T6 Storm Basin (calm emerald mirror on T7 with ZERO grid artifacts!)
            a.waterJadePool = LoadOrCreateMat("M_V38_Water_T7JadePool", shWater);
            a.waterJadePool.SetColor("_DeepColor", new Color(0.014f, 0.165f, 0.145f, 1f));
            a.waterJadePool.SetColor("_ShallowColor", new Color(0.042f, 0.310f, 0.255f, 1f));
            a.waterJadePool.SetColor("_FoamColor", new Color(0.45f, 0.70f, 0.66f, 1f));
            a.waterJadePool.SetFloat("_DepthFade", 0.9f);
            a.waterJadePool.SetFloat("_FoamDepth", 0.0f);
            a.waterJadePool.SetFloat("_RippleStrength", 1.35f);
            if (a.waterJadePool.HasProperty("_RainRippleStrength")) a.waterJadePool.SetFloat("_RainRippleStrength", 0.0f);
            EditorUtility.SetDirty(a.waterJadePool);

            a.waterStormBasin = LoadOrCreateMat("M_V38_Water_T6StormBasin", shWater);
            a.waterStormBasin.SetColor("_DeepColor", new Color(0.008f, 0.022f, 0.042f, 1f));
            a.waterStormBasin.SetColor("_ShallowColor", new Color(0.026f, 0.068f, 0.105f, 1f));
            a.waterStormBasin.SetColor("_FoamColor", new Color(0.55f, 0.68f, 0.82f, 1f));
            a.waterStormBasin.SetFloat("_DepthFade", 0.85f);
            a.waterStormBasin.SetFloat("_FoamDepth", 0.0f);
            a.waterStormBasin.SetFloat("_RippleStrength", 2.85f);
            a.waterStormBasin.SetFloat("_FlowSpeed", 1.45f);
            if (a.waterStormBasin.HasProperty("_RainRippleStrength")) a.waterStormBasin.SetFloat("_RainRippleStrength", 2.40f);
            EditorUtility.SetDirty(a.waterStormBasin);

            // Bespoke V38 Sculpted Hero Materials (ALL TEXTURED 4K PBR — ZERO untextured flat plastic boxes!)
            var srcPineBark = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PineTrunk4K.mat");
            var srcT8Plinth = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T8_PlinthStone.mat");
            var srcT8Lacq   = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T8_WeatheredLacquer.mat");
            var srcT2Wood   = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_AgedGateWood.mat");
            var srcUwStone  = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Models/Realms/Underworld_URP_Candidate/Materials/Chiselled_basalt_native_7B10.mat");
            var srcUwBronze = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss/Materials/UW_Halberd_VerdigrisBronze_URP.mat");

            // Copy from srcT2Wood (RealistPBR_URP with 4K cracked bark) + strictly zero all pale weathering/snow/lichen overlays so zero white smears appear!
            a.mCharredBark = LoadOrCreateMat("M_V38_T4_CharredBark", shPbr, srcT2Wood ?? srcPineBark);
            a.mCharredBark.SetColor("_Color", new Color(0.18f, 0.12f, 0.09f, 1f));
            if (a.mCharredBark.HasProperty("_UseMeshUV")) a.mCharredBark.SetFloat("_UseMeshUV", 0f);
            a.mCharredBark.SetFloat("_TileScale", 1.85f);
            a.mCharredBark.SetFloat("_TopAmount", 0f);
            if (a.mCharredBark.HasProperty("_SnowStrength")) a.mCharredBark.SetFloat("_SnowStrength", 0f);
            if (a.mCharredBark.HasProperty("_RunoffStrength")) a.mCharredBark.SetFloat("_RunoffStrength", 0f);
            if (a.mCharredBark.HasProperty("_Wetness")) a.mCharredBark.SetFloat("_Wetness", 0f);
            a.mCharredBark.SetFloat("_CreviceStrength", 0.65f);
            a.mCharredBark.SetFloat("_CrackStrength", 0.72f);
            a.mCharredBark.SetFloat("_DetailStrength", 0.52f);
            a.mCharredBark.SetFloat("_LichenAmount", 0f);
            a.mCharredBark.SetFloat("_Desaturate", 0.80f);
            a.mCharredBark.SetFloat("_BumpScale", 2.45f);
            a.mCharredBark.SetFloat("_GlossScale", 0.18f);
            a.mCharredBark.SetFloat("_SHFloor", 0.18f);
            EditorUtility.SetDirty(a.mCharredBark);

            a.mEmberCleft = LoadOrCreateMat("M_V38_T4_EmberCleft", shLit);
            a.mEmberCleft.SetColor("_BaseColor", new Color(0.98f, 0.36f, 0.06f, 1f));
            a.mEmberCleft.EnableKeyword("_EMISSION");
            a.mEmberCleft.SetColor("_EmissionColor", new Color(4.2f, 1.25f, 0.16f, 1f));
            EditorUtility.SetDirty(a.mEmberCleft);

            a.mT8Stone  = srcT8Plinth != null ? srcT8Plinth : LoadOrCreateMat("M_V38_T8_ButtressStone", shPbr);
            a.mT8Timber = srcT8Lacq   != null ? srcT8Lacq   : LoadOrCreateMat("M_V38_T8_DouGongTimber", shLit);

            a.mT8Gold = LoadOrCreateMat("M_V38_T8_AgedGoldCap", shLit);
            a.mT8Gold.SetColor("_BaseColor", new Color(0.80f, 0.62f, 0.24f, 1f));
            a.mT8Gold.SetFloat("_Metallic", 0.88f);
            a.mT8Gold.SetFloat("_Smoothness", 0.64f);
            EditorUtility.SetDirty(a.mT8Gold);

            a.mT2Wood = srcT2Wood != null ? srcT2Wood : LoadOrCreateMat("M_V38_T2_CorbelWood", shLit);
            a.mT2Iron = srcUwBronze != null ? srcUwBronze : LoadOrCreateMat("M_V38_T2_ForgedIron", shLit);
            a.mT9BannerCloth = LoadOrCreateMat("M_V38_T9_ImperialBannerCloth", shPbr, srcT8Lacq);
            a.mT9BannerCloth.SetColor("_Color", new Color(0.36f, 0.07f, 0.06f, 1f));
            if (a.mT9BannerCloth.HasProperty("_Cull")) a.mT9BannerCloth.SetFloat("_Cull", 0f);
            if (a.mT9BannerCloth.HasProperty("_SHFloor")) a.mT9BannerCloth.SetFloat("_SHFloor", 0.20f);
            if (a.mT9BannerCloth.HasProperty("_GlossScale")) a.mT9BannerCloth.SetFloat("_GlossScale", 0.18f);
            EditorUtility.SetDirty(a.mT9BannerCloth);

            a.mS4Basalt = LoadOrCreateMat("M_V38_S4_AltarBasalt", shPbr, srcUwStone);
            a.mS4Basalt.SetColor("_Color", new Color(0.36f, 0.40f, 0.42f, 1f));
            a.mS4Basalt.SetFloat("_TileScale", 0.44f);
            a.mS4Basalt.SetFloat("_BumpScale", 1.95f);
            a.mS4Basalt.SetFloat("_Wetness", 0.34f);
            a.mS4Basalt.SetFloat("_SHFloor", 0.14f);
            EditorUtility.SetDirty(a.mS4Basalt);

            a.mS4Bronze = srcUwBronze != null ? srcUwBronze : LoadOrCreateMat("M_V38_S4_AltarBronze", shLit);

            a.mS4JadeRune = LoadOrCreateMat("M_V38_S4_EngravedJadeRune", shLit);
            a.mS4JadeRune.SetColor("_BaseColor", new Color(0.16f, 0.48f, 0.44f, 1f));
            a.mS4JadeRune.EnableKeyword("_EMISSION");
            a.mS4JadeRune.SetColor("_EmissionColor", new Color(0.14f, 0.56f, 0.52f, 1f));
            EditorUtility.SetDirty(a.mS4JadeRune);

            a.mCraneWhite = LoadOrCreateMat("M_V38_CraneWhite", shLit);
            a.mCraneWhite.SetColor("_BaseColor", new Color(0.95f, 0.94f, 0.90f, 1f));
            a.mCraneWhite.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(a.mCraneWhite);

            a.mCraneInk = LoadOrCreateMat("M_V38_CraneInk", shLit);
            a.mCraneInk.SetColor("_BaseColor", new Color(0.12f, 0.13f, 0.16f, 1f));
            a.mCraneInk.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(a.mCraneInk);

            a.mLilyStem = LoadOrCreateMat("M_V38_UW_LilyStem", shLit);
            a.mLilyStem.SetColor("_BaseColor", new Color(0.08f, 0.15f, 0.10f, 1f));
            a.mLilyStem.SetFloat("_Smoothness", 0.28f);
            EditorUtility.SetDirty(a.mLilyStem);

            // R2 Botanical Spider-Lily Petals using alpha-veined 512px RGBA texture + translucent LivingFoliage_URP!
            a.mLilyPetalR2 = LoadOrCreateMat("M_V38_UW_LilyPetal_R2", shFoliage != null ? shFoliage : shLit);
            if (texLily != null && a.mLilyPetalR2.HasProperty("_MainTex")) a.mLilyPetalR2.SetTexture("_MainTex", texLily);
            if (texLily != null && a.mLilyPetalR2.HasProperty("_BaseMap")) a.mLilyPetalR2.SetTexture("_BaseMap", texLily);
            if (a.mLilyPetalR2.HasProperty("_Color")) a.mLilyPetalR2.SetColor("_Color", new Color(1.00f, 0.20f, 0.14f, 1f));
            if (a.mLilyPetalR2.HasProperty("_Cutoff")) a.mLilyPetalR2.SetFloat("_Cutoff", 0.26f);
            if (a.mLilyPetalR2.HasProperty("_TranslucencyColor")) a.mLilyPetalR2.SetColor("_TranslucencyColor", new Color(1.00f, 0.22f, 0.12f, 1f));
            if (a.mLilyPetalR2.HasProperty("_TranslucencyStrength")) a.mLilyPetalR2.SetFloat("_TranslucencyStrength", 0.72f);
            if (a.mLilyPetalR2.HasProperty("_WindAmp")) a.mLilyPetalR2.SetFloat("_WindAmp", 0.04f);
            EditorUtility.SetDirty(a.mLilyPetalR2);

            // V38.6 1024px Painterly Peach Blossom Branch foliage material + Imperial Palace Glowing Warm Lattice Window material!
            a.mPeachBlossomAAA = LoadOrCreateMat("M_V38_T7_PeachBlossom_AAA", shFoliage != null ? shFoliage : shLit);
            if (texPeach != null && a.mPeachBlossomAAA.HasProperty("_MainTex")) a.mPeachBlossomAAA.SetTexture("_MainTex", texPeach);
            if (texPeach != null && a.mPeachBlossomAAA.HasProperty("_BaseMap")) a.mPeachBlossomAAA.SetTexture("_BaseMap", texPeach);
            if (a.mPeachBlossomAAA.HasProperty("_Color")) a.mPeachBlossomAAA.SetColor("_Color", new Color(0.96f, 0.86f, 0.90f, 1f));
            if (a.mPeachBlossomAAA.HasProperty("_Cutoff")) a.mPeachBlossomAAA.SetFloat("_Cutoff", 0.28f);
            if (a.mPeachBlossomAAA.HasProperty("_TranslucencyColor")) a.mPeachBlossomAAA.SetColor("_TranslucencyColor", new Color(1.00f, 0.62f, 0.78f, 1f));
            if (a.mPeachBlossomAAA.HasProperty("_TranslucencyStrength")) a.mPeachBlossomAAA.SetFloat("_TranslucencyStrength", 0.68f);
            if (a.mPeachBlossomAAA.HasProperty("_WindAmp")) a.mPeachBlossomAAA.SetFloat("_WindAmp", 0.05f);
            EditorUtility.SetDirty(a.mPeachBlossomAAA);

            // Moody recessed dark glossy bronze-amber candlelit glass (ZERO flat bright yellow sticker squares!)
            a.mPalaceWarmWindow = LoadOrCreateMat("M_V38_PalaceWarmWindow", shLit);
            a.mPalaceWarmWindow.SetColor("_BaseColor", new Color(0.18f, 0.12f, 0.07f, 1f));
            a.mPalaceWarmWindow.SetFloat("_Smoothness", 0.72f);
            a.mPalaceWarmWindow.EnableKeyword("_EMISSION");
            a.mPalaceWarmWindow.SetColor("_EmissionColor", new Color(0.46f, 0.24f, 0.06f, 1f));
            EditorUtility.SetDirty(a.mPalaceWarmWindow);

            sb.AppendLine("  Configured 20 Blender 5.3 V38/R6 AAA hero FBX models, 1024px blossom texture & glowing palace window mats.");
            return a;
        }

        // =========================================================================
        // ACT 1: UNDERWORLD FULL OVERHAUL (WATER, S3 ARCH, S4 GATE/BOSS, VFX, LODs, PROBES)
        // =========================================================================
        static void OverhaulAct1(V38Assets a, StringBuilder sb)
        {
            sb.AppendLine("\n[ACT 1] Overhauling Underworld_URP_Candidate (Water, S3 Arch, S4 Gate/Boss/Lighting, VFX, LODs & Probes):");
            var scene = EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
            DestroyIfFound("V38_AAA_Act1");
            var root = new GameObject("V38_AAA_Act1");
            SceneManager.MoveGameObjectToScene(root, scene);
            var worldLife = root.AddComponent<V38AmbientWorldLife>();
            var flickers = new List<V38AmbientWorldLife.FlickerLightEntry>();

            // 1. Lock Act 1 Global Volume Priority = 90 + Configure TRUE Dark Subterranean Ambient on UnderworldURPAtmosphereController!
            SetGlobalVolumePriority(90f, sb);
            var uwAtmo = UnityEngine.Object.FindObjectOfType<UnderworldURPAtmosphereController>(true);
            if (uwAtmo != null)
            {
                uwAtmo.ambientSky = new Color(0.11f, 0.17f, 0.22f);      // Replaces daylight (0.62, 0.74, 0.90) that washed out S4!
                uwAtmo.ambientEquator = new Color(0.07f, 0.10f, 0.13f);
                uwAtmo.ambientGround = new Color(0.03f, 0.04f, 0.05f);
                uwAtmo.cavernBgColor = new Color(0.022f, 0.034f, 0.048f);
                uwAtmo.maxActiveLocalLights = 8;
                EditorUtility.SetDirty(uwAtmo);
                uwAtmo.ApplyCavernAtmosphere();
                sb.AppendLine("  Locked Act 1 UnderworldURPAtmosphereController to true dark cavern chiaroscuro ambient.");
            }
            // Clamp overly bright directional CavernSkylight & S4 ambient fill lights so S4 Boss arena stays dramatic!
            foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>(true))
            {
                if (l == null) continue;
                if (l.type == LightType.Directional)
                {
                    l.intensity = Mathf.Min(l.intensity, 0.52f);
                    l.color = new Color(0.46f, 0.64f, 0.76f);
                    EditorUtility.SetDirty(l);
                }
                else if (Vector3.Distance(l.transform.position, new Vector3(-14.5f, -10.5f, -96.5f)) < 14f)
                {
                    if (l.intensity > 9.0f) { l.intensity = 7.5f; EditorUtility.SetDirty(l); }
                }
            }

            // 2. Snap static scene Player cleanly onto Naihe Bridge deck + ground Contact Shadow Decal!
            var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (pGo != null)
            {
                Physics.SyncTransforms();
                if (Physics.Raycast(new Vector3(-10.0f, -72.0f, -189.0f), Vector3.down, out RaycastHit hit, 8.0f, ~0, QueryTriggerInteraction.Ignore))
                {
                    pGo.transform.position = hit.point + Vector3.up * 0.05f;
                    sb.AppendLine($"  Grounded Act 1 Player spawn cleanly to Naihe Bridge @ {pGo.transform.position:F2}");
                }
                PlaceDecal(root.transform, "V38_Decal_UW_PlayerContactShadow", a.decalContactShadow, pGo.transform.position + Vector3.up * 0.08f, new Vector3(1.6f, 1.6f, 1.2f), 0.78f);
                PlaceContactShadowQuad(root.transform, "V38_Quad_UW_PlayerContactShadow", a.matContactShadowQuad, pGo.transform.position + Vector3.up * 0.018f, 1.15f);
            }

            // 2B. Hide stippled underwater V37 fungi, symmetrical stippled river bank boulders (UW_WH_BankRock_*) & legacy neon-paper V30 SpiderLilies!
            foreach (var tr in UnityEngine.Object.FindObjectsOfType<Transform>(true))
            {
                if (tr == null) continue;
                if (tr.name == "V37_UW_NaiheBankFungi_L" || tr.name == "V37_UW_NaiheBankFungi_R"
                    || tr.name.StartsWith("UW_WH_SpiderLily_") || tr.name.StartsWith("UW_WH_BankRock_"))
                    tr.gameObject.SetActive(false);
            }

            // 3. Act 1 S4 Ghost Gate weathered aged lacquer & cauldron pedestal refinement
            int weatheredS4 = 0;
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                if (Vector3.Distance(r.bounds.center, new Vector3(-12.5f, -10.5f, -96.5f)) > 12f) continue;
                string n = r.name.ToLowerInvariant();
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();
                    // Tone down bright plastic orange on Ghost Gate wood to aged weathered temple vermilion-lacquer!
                    if (mn.Contains("wood") || mn.Contains("gate") || mn.Contains("lacquer") || mn.Contains("beam") || mn.Contains("pillar") || mn.Contains("柱") || mn.Contains("木") || mn.Contains("门"))
                    {
                        if (m.HasProperty("_BaseColor"))
                        {
                            Color c = m.GetColor("_BaseColor");
                            if (c.r > 0.52f && c.g > 0.22f && c.b < 0.22f)
                            {
                                m.SetColor("_BaseColor", new Color(c.r * 0.62f, c.g * 0.56f, c.b * 0.62f, 1f));
                                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), 0.26f));
                                EditorUtility.SetDirty(m);
                                weatheredS4++;
                            }
                        }
                        else if (m.HasProperty("_Color"))
                        {
                            Color c = m.GetColor("_Color");
                            if (c.r > 0.52f && c.g > 0.22f && c.b < 0.22f)
                            {
                                m.SetColor("_Color", new Color(c.r * 0.62f, c.g * 0.56f, c.b * 0.62f, 1f));
                                if (m.HasProperty("_GlossScale")) m.SetFloat("_GlossScale", 0.26f);
                                EditorUtility.SetDirty(m);
                                weatheredS4++;
                            }
                        }
                    }
                    // Tone down overly saturated cartoon gold rings on S4 cauldron pedestals into aged verdigris bronze
                    if (mn.Contains("gold") || mn.Contains("bronze") || mn.Contains("cauldron") || mn.Contains("brazier"))
                    {
                        if (m.HasProperty("_BaseColor"))
                        {
                            Color c = m.GetColor("_BaseColor");
                            if (c.r > 0.7f && c.g > 0.55f && c.b < 0.3f)
                            {
                                m.SetColor("_BaseColor", new Color(0.46f, 0.39f, 0.24f, 1f));
                                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.84f);
                                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.54f);
                                EditorUtility.SetDirty(m);
                                weatheredS4++;
                            }
                        }
                    }
                }
            }
            sb.AppendLine($"  Weathered Act 1 S4 Ghost Gate & Cauldron materials (updated={weatheredS4}).");

            // 4. S3 Karma Mirror Arch + S1 Solid Naihe Bridge Underwater Foundation (kills Shot 19 floating sawtooth wall!) + S4 Ceiling Slit Seal!
            var cavBasalt = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Models/Realms/Underworld_URP_Candidate/Materials/Cave_damp_shale_native_9B76.mat");
            var cavChisel = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Models/Realms/Underworld_URP_Candidate/Materials/Chiselled_basalt_native_7B10.mat");
            var cavIce    = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/Materials/M_V18_T5_GlacialIce.mat");
            PlaceHeroMesh(root.transform, a.s3Arch, "V38_UW_S3_StalactiteArchCornice", new Vector3(5.6f, -24.6f, -114.8f), 18f, new Vector3(0.76f, 0.72f, 0.76f),
                slot => slot.ToLowerInvariant().Contains("frost") ? cavIce : cavBasalt);
            // V39 FIX P0 (Shot 02): Surgically strip corrupted 45-deg slanted black basalt stair slabs from Railing_Basalt & mount clean stepped basalt stringer coping!
            CleanAct1S3SlantedStairSlabs(root.transform, cavChisel ?? cavBasalt, sb);
            // V38.8 FIX P0 (Shot 02): Seat Monumental Stone Arch Viaduct FLUSH under Karma Mirror terrace!
            if (a.aaaUwS3Viaduct != null)
            {
                PlaceHeroMesh(root.transform, a.aaaUwS3Viaduct, "V38_AAA_UW_S3_StoneArchViaduct", new Vector3(13.8f, -33.02f, -116.0f), -26f, new Vector3(1.38f, 1.12f, 1.32f),
                    slot => slot.ToLowerInvariant().Contains("cliff") ? cavBasalt : (cavChisel != null ? cavChisel : cavBasalt));
                PlaceHeroMesh(root.transform, a.aaaUwS3Viaduct, "V38_AAA_UW_S3_RightStairButtress", new Vector3(19.6f, -31.85f, -117.6f), -26f, new Vector3(0.92f, 1.12f, 1.05f),
                    slot => slot.ToLowerInvariant().Contains("cliff") ? cavBasalt : (cavChisel != null ? cavChisel : cavBasalt));
            }
            // Keep S3 Karma Mirror 100% unobstructed (viaduct & right stair buttress solidly support terrace & stairs!).
            // Grounded boot contact shadow right under Act 1 Wukong on Naihe Bridge (Shot 01!)
            PlaceContactShadowQuad(root.transform, "V38_Quad_UW_WukongBootShadow", a.matContactShadowQuad, new Vector3(-10.00f, -75.50f, -189.00f), 0.92f);
            // Solid battered stone foundation & cutwater piers grounding Naihe Bridge deep below water (-75.3 .. -82.1)
            PlaceHeroMesh(root.transform, a.uwNaiheFoundation, "V38_UW_S1_NaihePierFoundation", new Vector3(-10.0f, -75.35f, -193.5f), 0f, Vector3.one, _ => cavChisel != null ? cavChisel : cavBasalt);
            // Seal bright cave ceiling slit visible behind S4 Boss in Shot 03!
            PlaceHeroMesh(root.transform, a.cliffArmor, "V38_UW_S4_CeilingSlitSeal", new Vector3(-22.5f, -3.5f, -96.5f), 88f, new Vector3(1.15f, 0.95f, 1.35f), _ => cavBasalt);
            // Stratified cliff armor dressing the S1 Naihe bank flanks
            PlaceHeroMesh(root.transform, a.cliffArmor, "V38_UW_S1_NaiheBankCliff_L", new Vector3(-20.5f, -74.5f, -193.0f), 78f, new Vector3(0.85f, 0.78f, 0.75f), _ => cavBasalt);
            PlaceHeroMesh(root.transform, a.cliffArmor, "V38_UW_S1_NaiheBankCliff_R", new Vector3(  0.8f, -74.5f, -193.0f), -82f, new Vector3(0.85f, 0.78f, 0.75f), _ => cavBasalt);

            // 5. S4 Boss Arena: Sculpted Blender 5.3 Engraved Jade & Verdigris-Bronze Altar Seal Ring + Boss Contact Shadow Decal!
            PlaceHeroMesh(root.transform, a.s4AltarRing, "V38_UW_S4_EngravedJadeAltarRing", new Vector3(-16.6f, -11.96f, -96.5f), 0f, Vector3.one,
                slot => slot.ToLowerInvariant().Contains("bronze") ? a.mS4Bronze : (slot.ToLowerInvariant().Contains("rune") ? a.mS4JadeRune : a.mS4Basalt));
            PlaceDecal(root.transform, "V38_Decal_UW_BossContactShadow", a.decalContactShadow, new Vector3(-16.6f, -11.86f, -96.5f), new Vector3(3.2f, 3.2f, 1.8f), 0.96f);
            PlaceContactShadowQuad(root.transform, "V38_Quad_UW_BossContactShadow", a.matContactShadowQuad, new Vector3(-16.6f, -11.920f, -96.5f), 1.55f);
            // Move any loose boulder clipping into the S4 Ghost Gate foot & engraved altar ring!
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                if (r == null || r.transform.IsChildOf(root.transform)) continue;
                string rn = r.name.ToLowerInvariant();
                if ((rn.Contains("rock") || rn.Contains("boulder") || rn.Contains("stone") || rn.Contains("碎石") || rn.Contains("石块"))
                    && !rn.Contains("floor") && !rn.Contains("altar") && !rn.Contains("gate") && !rn.Contains("wall"))
                {
                    if (Vector3.Distance(r.bounds.center, new Vector3(-13.8f, -11.3f, -97.8f)) < 2.8f && r.bounds.size.magnitude < 4.5f)
                    {
                        r.gameObject.SetActive(false);
                        sb.AppendLine($"  Cleared clipping S4 gate/altar boulder: {r.name}");
                    }
                }
            }

            // 5B. Grounded Botanical Crimson Spider-Lilies strictly on S4 stone pedestals (removed open-water stippled cyan mounds from Shot 01!)
            Func<string, Material> lilyRes = slot => slot.ToLowerInvariant().Contains("petal") ? a.mLilyPetalR2 : a.mLilyStem;
            PlaceHeroMesh(root.transform, a.uwSpiderLilyR2, "V38_UW_S4_GateLily_L",new Vector3(-13.65f, -11.92f, -99.55f),  45f, Vector3.one * 1.10f, lilyRes);
            PlaceHeroMesh(root.transform, a.uwSpiderLilyR2, "V38_UW_S4_GateLily_R",new Vector3(-13.65f, -11.92f, -93.45f), 215f, Vector3.one * 1.05f, lilyRes);

            // 6. S4 Boss Arena Dramatic Chiaroscuro 3-Point Lighting (Warm Fiery Cauldron Bounce + Face Key + Spectral Cyan Rim!)
            var bossKey = AddLocalLight(root.transform, "V38_UW_S4_BossOverheadRimSpot", LightType.Spot, new Vector3(-17.8f, -5.0f, -95.4f),
                new Color(0.46f, 0.88f, 0.98f), 26f, 16f, true, 36f, new Vector3(-16.6f, -10.4f, -96.5f));
            AddLocalLight(root.transform, "V38_UW_S4_BossFaceKeySpot", LightType.Spot, new Vector3(-13.8f, -7.8f, -93.8f),
                new Color(1.00f, 0.72f, 0.44f), 26f, 11f, false, 34f, new Vector3(-16.6f, -10.0f, -96.5f));
            var bossWarmL = AddLocalLight(root.transform, "V38_UW_S4_CauldronBounce_L", LightType.Point, new Vector3(-12.8f, -9.2f, -100.8f),
                new Color(1.00f, 0.48f, 0.12f), 28f, 18f, true);
            var bossWarmR = AddLocalLight(root.transform, "V38_UW_S4_CauldronBounce_R", LightType.Point, new Vector3(-11.8f, -9.6f, -93.2f),
                new Color(0.36f, 0.90f, 0.84f), 9f, 11f, false);
            var naiheWarmL = AddLocalLight(root.transform, "V38_UW_S1_NaiheLanternRefl_L", LightType.Point, new Vector3(-13.5f, -74.0f, -191.0f),
                new Color(1.00f, 0.56f, 0.22f), 22f, 16f, true);
            var naiheWarmR = AddLocalLight(root.transform, "V38_UW_S1_NaiheLanternRefl_R", LightType.Point, new Vector3( -6.5f, -74.0f, -191.0f),
                new Color(0.95f, 0.42f, 0.24f), 14f, 15f, false);
            var s3MirrorLight = AddLocalLight(root.transform, "V38_UW_S3_KarmaMirrorRim", LightType.Point, new Vector3(4.5f, -30.5f, -116.5f),
                new Color(0.34f, 0.92f, 0.90f), 18f, 16f, true);

            flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = bossWarmL, baseIntensity = 13f, amplitude = 0.14f, speed = 4.2f, phase = 0.4f });
            flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = naiheWarmL, baseIntensity = 18f, amplitude = 0.12f, speed = 3.6f, phase = 1.8f });
            flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = s3MirrorLight, baseIntensity = 18f, amplitude = 0.08f, speed = 2.1f, phase = 2.9f });

            // 7. Grounding Screen-Space Weathering Decals at S1 Bridge Ends & S4 Ghost Gate Pillars
            PlaceDecal(root.transform, "V38_Decal_UW_S4_GateBaseL", a.decalMoss,   new Vector3(-12.4f, -11.8f, -99.0f), new Vector3(3.6f, 3.6f, 2.5f));
            PlaceDecal(root.transform, "V38_Decal_UW_S4_GateBaseR", a.decalMoss,   new Vector3(-12.4f, -11.8f, -94.0f), new Vector3(3.6f, 3.6f, 2.5f));
            PlaceDecal(root.transform, "V38_Decal_UW_S4_AltarScorch",a.decalScorch,new Vector3(-16.6f, -11.8f, -96.5f), new Vector3(7.6f, 7.6f, 2.0f));
            PlaceDecal(root.transform, "V38_Decal_UW_S1_BridgeEntry",a.decalMoss,  new Vector3(-10.0f, -75.8f, -187.5f),new Vector3(4.5f, 4.5f, 2.5f));

            // 8. Wave 4 Act 1 World-Anchored Pre-Warmed Painterly Ambient Particle VFX (ZERO giant near-lens stars!)
            CreateAmbientVfx(root.transform, "V38_VFX_UW_S1_NaiheSoulMist", a.vfxSoulMist, new Vector3(-10.0f, -76.5f, -193.0f), new Vector3(22f, 2.0f, 18f),
                rate: 16f, life: 7.5f, sizeMin: 2.0f, sizeMax: 4.2f, velMin: new Vector3(0.55f, 0.06f, -0.10f), velMax: new Vector3(1.15f, 0.22f, 0.12f),
                colA: new Color(0.22f, 0.56f, 0.62f, 0.32f), colB: new Color(0.12f, 0.38f, 0.48f, 0.18f), noiseStr: 0.35f);
            CreateAmbientVfx(root.transform, "V38_VFX_UW_S1_GhostWisps", a.vfxGhostWisp, new Vector3(-10.0f, -73.8f, -190.0f), new Vector3(16f, 4.2f, 22f),
                rate: 12f, life: 5.5f, sizeMin: 0.10f, sizeMax: 0.24f, velMin: new Vector3(-0.25f, 0.12f, -0.25f), velMax: new Vector3(0.25f, 0.42f, 0.25f),
                colA: new Color(0.35f, 0.96f, 0.92f, 0.88f), colB: new Color(1.00f, 0.64f, 0.28f, 0.84f), noiseStr: 0.55f);
            CreateAmbientVfx(root.transform, "V38_VFX_UW_S3_FrostMotes", a.vfxSnow, new Vector3(4.8f, -31.0f, -115.5f), new Vector3(12f, 5.5f, 12f),
                rate: 18f, life: 6.0f, sizeMin: 0.04f, sizeMax: 0.10f, velMin: new Vector3(-0.18f, -0.32f, -0.18f), velMax: new Vector3(0.18f, -0.10f, 0.18f),
                colA: new Color(0.68f, 0.92f, 1.00f, 0.72f), colB: new Color(0.45f, 0.84f, 0.96f, 0.56f), noiseStr: 0.38f);
            CreateAmbientVfx(root.transform, "V38_VFX_UW_S4_BossGhostEmbers", a.vfxGhostWisp, new Vector3(-16.6f, -11.5f, -96.5f), new Vector3(12f, 1.5f, 11f),
                rate: 20f, life: 4.8f, sizeMin: 0.08f, sizeMax: 0.20f, velMin: new Vector3(-0.30f, 0.45f, -0.30f), velMax: new Vector3(0.30f, 1.15f, 0.30f),
                colA: new Color(0.38f, 0.98f, 0.92f, 0.90f), colB: new Color(1.00f, 0.62f, 0.24f, 0.86f), noiseStr: 0.60f);
            CreateAmbientVfx(root.transform, "V38_VFX_UW_S4_CauldronSmoke", a.vfxSmoke, new Vector3(-11.8f, -10.0f, -96.5f), new Vector3(2.5f, 0.8f, 8.0f),
                rate: 12f, life: 5.5f, sizeMin: 0.8f, sizeMax: 1.9f, velMin: new Vector3(-0.12f, 0.45f, -0.12f), velMax: new Vector3(0.12f, 0.95f, 0.12f),
                colA: new Color(0.42f, 0.62f, 0.64f, 0.30f), colB: new Color(0.24f, 0.38f, 0.44f, 0.16f), noiseStr: 0.35f);
            // Seat cauldron flames deeply INSIDE the bowl rim (-9.92f) so ZERO hovering orange puck appears (Shot 03!)
            CreateAmbientVfx(root.transform, "V38_VFX_UW_S4_CauldronFlames", a.vfxFlame, new Vector3(-13.15f, -9.92f, -101.05f), new Vector3(0.45f, 0.25f, 0.45f),
                rate: 18f, life: 1.35f, sizeMin: 0.40f, sizeMax: 0.92f, velMin: new Vector3(-0.06f, 0.65f, -0.06f), velMax: new Vector3(0.06f, 1.35f, 0.06f),
                colA: new Color(1.00f, 0.72f, 0.26f, 0.90f), colB: new Color(0.95f, 0.30f, 0.06f, 0.74f), noiseStr: 0.34f);

            // 9. Wave 5 Act 1 Performance Engineering: Shadow-Light Budget Governance + Static Batching + Aggressive LODGroups (slashes WheelHall 14.6ms -> <9ms!)
            int shadowCulled = 0, lodAdded = 0, lodUpgraded = 0, shadowOffTiny = 0, batchedStatic = 0;
            foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>(true))
            {
                if (l == null || l.type == LightType.Directional) continue;
                bool isHero = l.name.StartsWith("V38_UW_") && (l.name.Contains("Spot") || l.name.Contains("Bounce_L") || l.name.Contains("Refl_L") || l.name.Contains("KarmaMirrorRim"));
                if (!isHero && l.shadows != LightShadows.None) { l.shadows = LightShadows.None; shadowCulled++; }
                if (!isHero && l.range > 16f) l.range = 16f;
            }
            var tinyRoots = new List<GameObject>();
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (mr == null || mr.transform.IsChildOf(root.transform)) continue;
                float maxDim = Mathf.Max(mr.bounds.size.x, Mathf.Max(mr.bounds.size.y, mr.bounds.size.z));
                string n = mr.name;
                string nl = n.ToLowerInvariant();
                bool isHeroStruct = nl.Contains("bridge") || nl.Contains("gate") || nl.Contains("boss") || nl.Contains("player") || nl.Contains("brazier")
                    || nl.Contains("cauldron") || nl.Contains("mirror") || nl.Contains("water") || nl.Contains("river") || nl.Contains("lantern")
                    || nl.Contains("altar") || nl.Contains("stair") || nl.Contains("floor") || nl.Contains("pillar") || nl.Contains("桥") || nl.Contains("门") || nl.Contains("鼎");
                if (mr.transform.root.name == "WheelHallLit" || mr.transform.root.name.Contains("十八狱"))
                {
                    var flags = GameObjectUtility.GetStaticEditorFlags(mr.gameObject);
                    if ((flags & StaticEditorFlags.BatchingStatic) == 0)
                    {
                        GameObjectUtility.SetStaticEditorFlags(mr.gameObject, flags | StaticEditorFlags.BatchingStatic);
                        batchedStatic++;
                    }
                    // Disable shadow casting on tiny < 1.4m non-hero cavern/rafter ornaments (massive 4096 shadow pass speedup!)
                    if (!isHeroStruct && maxDim < 1.40f && mr.shadowCastingMode != ShadowCastingMode.Off)
                    {
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        shadowOffTiny++;
                    }
                    // Upgrade existing or add new aggressive screen-height LODGroups on tiny < 1.25m ceiling/rafter ornaments!
                    if (!isHeroStruct && maxDim < 1.25f)
                    {
                        float cullH = maxDim < 0.85f ? 0.062f : 0.036f;
                        var exLg = mr.GetComponent<LODGroup>();
                        if (exLg != null)
                        {
                            exLg.SetLODs(new[] { new LOD(cullH, exLg.GetComponentsInChildren<Renderer>(false)) });
                            exLg.RecalculateBounds();
                            lodUpgraded++;
                        }
                        else if (mr.GetComponentInParent<LODGroup>() == null)
                        {
                            tinyRoots.Add(mr.gameObject);
                        }
                    }
                }
            }
            foreach (var go in tinyRoots.Take(5000))
            {
                var mr0 = go.GetComponent<MeshRenderer>();
                float md0 = mr0 ? Mathf.Max(mr0.bounds.size.x, Mathf.Max(mr0.bounds.size.y, mr0.bounds.size.z)) : 0.6f;
                var lg = go.AddComponent<LODGroup>();
                var rends = go.GetComponentsInChildren<Renderer>(false);
                lg.SetLODs(new[] { new LOD(md0 < 0.85f ? 0.062f : 0.036f, rends) });
                lg.RecalculateBounds();
                lodAdded++;
            }
            sb.AppendLine($"  Act 1 Perf Governance: shadow-capped {shadowCulled} lights, batchingStatic={batchedStatic}, shadowOffTiny={shadowOffTiny}, lodAdded={lodAdded}, lodUpgraded={lodUpgraded}.");

            worldLife.flickerLights = flickers.ToArray();

            // 10. Rebake & Custom-Bind Act 1 HDR Reflection Probes (512px on Naihe River!)
            ConfigureAct1Atmosphere(true);
            DestroyIfFound("V36_PhysicalLightRig_Act1");
            var probeRig = new GameObject("V36_PhysicalLightRig_Act1");
            SceneManager.MoveGameObjectToScene(probeRig, scene);
            CreateAndBakeProbe(probeRig.transform, "V36_Probe_A1_WheelHallNaihe", new Vector3(-10.0f, -74.5f, -191.0f), new Vector3(52f, 24f, 60f), 512, "V36_A1_WheelHall.exr", sb, 1.35f, 180f, true);
            CreateAndBakeProbe(probeRig.transform, "V36_Probe_A1_S3_KarmaMirror", new Vector3(3.0f, -31.5f, -117.0f), new Vector3(38f, 22f, 38f), 256, "V36_A1_KarmaMirror.exr", sb, 1.30f, 180f, true);
            CreateAndBakeProbe(probeRig.transform, "V36_Probe_A1_S4_BossArena",   new Vector3(-16.6f, -9.8f, -96.5f),  new Vector3(38f, 22f, 34f), 256, "V36_A1_BossArena.exr",   sb, 1.32f, 180f, true);
            AddLightProbeCluster(probeRig.transform, "V36_LightProbes_Act1", new[]
            {
                new Vector3(-10.0f, -74.5f, -189.0f),
                new Vector3(3.0f, -33.5f, -117.0f),
                new Vector3(-16.6f, -11.8f, -96.5f)
            }, 6.0f, 4.2f);
            ConfigureAct1Atmosphere(false);

            // V39: Bake full-scene Unity Occlusion Culling (Umbra PVS) bounded tightly to Act 1 playable S1-S4 corridors!
            BakeSceneOcclusionCulling(root.transform, "Act1_Underworld", new[]
            {
                new Bounds(new Vector3(-10f, -72f, -190f), new Vector3(68f, 32f, 68f)),
                new Bounds(new Vector3(  4f, -31f, -118f), new Vector3(56f, 28f, 52f)),
                new Bounds(new Vector3(-14f, -10f,  -96f), new Vector3(56f, 26f, 48f)),
                new Bounds(new Vector3(  0f, -50f, -152f), new Vector3(56f, 44f, 64f)),
            }, sb);

            EditorSceneManager.SaveScene(scene);
            sb.AppendLine("  Act 1 saved cleanly.");
        }

        // =========================================================================
        // ACT 2: NINE HEAVENS T1-T2 FULL OVERHAUL (LANTERN FIX, CLIFFS, CORBELS, VFX, PROBES)
        // =========================================================================
        static void OverhaulAct2(V38Assets a, StringBuilder sb)
        {
            sb.AppendLine("\n[ACT 2] Overhauling NineHeaven_V6_T1_J1_T2 (T1 Lantern Slit Fix, Cliffs, T2 Brackets, VFX, Cranes & Probes):");
            var scene = EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
            DestroyIfFound("V38_AAA_Act2");
            var root = new GameObject("V38_AAA_Act2");
            SceneManager.MoveGameObjectToScene(root, scene);
            var worldLife = root.AddComponent<V38AmbientWorldLife>();
            var flickers = new List<V38AmbientWorldLife.FlickerLightEntry>();
            var cranes = new List<V38AmbientWorldLife.SoaringCraneEntry>();

            SetGlobalVolumePriority(90f, sb);
            var byId = CollectAnchors();
            var t1Granite = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PhotorealCliffGranite.mat");
            var t1Flagstone = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_FlagstoneFloor.mat");

            // 1. FIX USER LIVE-PLAYTEST BUG (Shot 21): Single-Tier Clean Convex-Beveled Granite Dais aligned at Deck Yaw 32° (ZERO concave black grooves!)
            var t1CarvedGranite = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_CarvedGranite.mat");
            var t1AshlarWall    = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_AshlarWall.mat");
            var t1Lantern = GameObject.Find("V28_T1Summit_Lantern") ?? GameObject.Find("T1_08_StoneLantern");
            if (t1Lantern != null)
            {
                Vector3 lp = t1Lantern.transform.position;
                // Place sleek single-tier convex-beveled granite plinth cleanly ABOVE deck maxY=28.206 aligned parallel with PeakDeck (yaw=32°)!
                // Top surface sits at Y = 28.215 + 0.142 = 28.357 (completely spans original floor cracks with zero dark double lines!).
                PlaceHeroMesh(root.transform, a.t1SeamlessPlinth, "V38_T1_SeamlessLanternPlinth", new Vector3(lp.x - 0.15f, 28.215f, lp.z - 0.10f), 32.0f, Vector3.one,
                    _ => t1Flagstone != null ? t1Flagstone : t1CarvedGranite);
                // Measure exact lantern lowest vertex & seat solidly atop plinth top surface (Y=28.355)!
                float minY = float.MaxValue;
                foreach (var r in t1Lantern.GetComponentsInChildren<Renderer>(true))
                    if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                if (minY < 1e5f && Math.Abs(minY - 28.355f) > 0.004f)
                {
                    t1Lantern.transform.position += Vector3.up * (28.355f - minY);
                    EditorUtility.SetDirty(t1Lantern.transform);
                }
                lp = t1Lantern.transform.position;
                // V38.7b FIX (Shot 21): Shadow-casting inner candle light stops light leaking under opaque stone pedestal + glowing amber oiled-paper cylinder core (zero grey cube!)
                var lanL = AddLocalLight(root.transform, "V38_T1_LanternWarmGlow", LightType.Point, lp + Vector3.up * 1.18f,
                    new Color(1.00f, 0.68f, 0.30f), 5.4f, 4.8f, true);
                flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = lanL, baseIntensity = 5.4f, amplitude = 0.08f, speed = 3.4f, phase = 0.7f });
                var lanCore = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                lanCore.name = "V38_T1_LanternInnerPaperCore";
                lanCore.transform.SetParent(root.transform, false);
                lanCore.transform.position = lp + Vector3.up * 1.10f;
                lanCore.transform.rotation = Quaternion.Euler(0f, 32f, 0f);
                lanCore.transform.localScale = new Vector3(0.32f, 0.17f, 0.32f);
                UnityEngine.Object.DestroyImmediate(lanCore.GetComponent<Collider>());
                var coreMat = LoadOrCreateMat("M_V38_T1_LanternAmberPaper", Shader.Find("Universal Render Pipeline/Lit"));
                coreMat.SetColor("_BaseColor", new Color(1.00f, 0.88f, 0.56f, 1f));
                coreMat.SetFloat("_Smoothness", 0.18f);
                coreMat.EnableKeyword("_EMISSION");
                coreMat.SetColor("_EmissionColor", new Color(1.00f, 0.68f, 0.22f, 1f) * 2.5f);
                EditorUtility.SetDirty(coreMat);
                var coreR = lanCore.GetComponent<Renderer>();
                coreR.sharedMaterial = coreMat;
                coreR.shadowCastingMode = ShadowCastingMode.Off;
                CreateAmbientVfx(root.transform, "V38_VFX_T1_LanternInnerFlame", a.vfxFlame, lp + Vector3.up * 1.04f, new Vector3(0.10f, 0.08f, 0.10f),
                    rate: 10f, life: 0.75f, sizeMin: 0.14f, sizeMax: 0.26f, velMin: new Vector3(-0.02f, 0.18f, -0.02f), velMax: new Vector3(0.02f, 0.36f, 0.02f),
                    colA: new Color(1.00f, 0.84f, 0.38f, 0.92f), colB: new Color(1.00f, 0.50f, 0.12f, 0.76f), noiseStr: 0.12f);
                sb.AppendLine($"  Fixed T1 Stone Lantern floor slits + inner paper core/flame @ {lp:F2}.");
            }
            // Move V37_T1_GateVine_L off Shot 06 foreground camera edge onto the cliff wall!
            var gateVineL = GameObject.Find("V37_T1_GateVine_L");
            if (gateVineL != null)
            {
                gateVineL.transform.position = new Vector3(-5.95f, 13.60f, 44.80f);
                EditorUtility.SetDirty(gateVineL.transform);
                sb.AppendLine("  Repositioned V37_T1_GateVine_L flush onto gate wall (cleared Shot 06 right-edge bar).");
            }
            // Fix diagonal shadow/smoothness striping on CloudPavilion red pillars
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                if (!r.name.Contains("Pavilion")) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m != null && m.HasProperty("_Smoothness"))
                    {
                        m.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), 0.28f));
                        EditorUtility.SetDirty(m);
                    }
                }
            }

            // 2. Keep T1 FirstSkyGate cliff massif 100% seamless + seal under-pillar sky gap beneath left gate pedestal!
            if (byId.TryGetValue("T1_A04_FirstSkyGate", out var aGate))
            {
                Vector3 g = aGate.transform.position;
                // V38.7b FIX P0 (MACRO 4 Shot 22): Compute EXACT left/right pillar base centroids from S3_FirstHeavenGate_4K mesh vertices -> 0.00m concentric plinth wrap + 100% seal sky triangle under left parapet!
                var gateGo = GameObject.Find("S3_FirstHeavenGate_4K");
                Vector3 leftPillar = g + new Vector3(-2.75f, 0f, -1.75f);
                Vector3 rightPillar = g + new Vector3(2.25f, 0f, 1.35f);
                float gateMinY = g.y;
                float gateYaw = 0f;
                if (gateGo != null)
                {
                    Bounds gb = ComputeHierarchyBounds(gateGo);
                    gateMinY = gb.min.y;
                    gateYaw = gateGo.transform.eulerAngles.y;
                    Vector3 spanDir = gateGo.transform.right;
                    spanDir.y = 0f;
                    if (spanDir.sqrMagnitude < 0.01f) spanDir = Vector3.right;
                    spanDir.Normalize();
                    // Check whether X or Z is the wider horizontal span of the gate
                    if (gb.size.z > gb.size.x * 1.25f && Mathf.Abs(spanDir.x) > Mathf.Abs(spanDir.z))
                        spanDir = gateGo.transform.forward;
                    spanDir.y = 0f; spanDir.Normalize();

                    // Enable isReadable on S3_FirstHeavenGate_4K mesh asset once so we get 0.005m exact vertex centroids of BOTH smeared watercolor pillar pedestals!
                    foreach (var mf0 in gateGo.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf0.sharedMesh != null && !mf0.sharedMesh.isReadable)
                        {
                            string mp = AssetDatabase.GetAssetPath(mf0.sharedMesh);
                            if (!string.IsNullOrEmpty(mp) && AssetImporter.GetAtPath(mp) is ModelImporter mi && !mi.isReadable)
                            {
                                mi.isReadable = true;
                                mi.SaveAndReimport();
                            }
                        }
                    }
                    Vector3 lSum = Vector3.zero, rSum = Vector3.zero;
                    int lCnt = 0, rCnt = 0;
                    foreach (var mf in gateGo.GetComponentsInChildren<MeshFilter>(true))
                    {
                        if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                        var verts = mf.sharedMesh.vertices;
                        var l2w = mf.transform.localToWorldMatrix;
                        for (int vi = 0; vi < verts.Length; vi++)
                        {
                            Vector3 wp = l2w.MultiplyPoint3x4(verts[vi]);
                            if (wp.y < gb.min.y + 0.08f || wp.y > gb.min.y + 1.45f) continue;
                            float side = Vector3.Dot(wp - gb.center, spanDir);
                            if (side < -0.5f) { lSum += wp; lCnt++; }
                            else if (side > 0.5f) { rSum += wp; rCnt++; }
                        }
                    }
                    if (lCnt > 8 && rCnt > 8)
                    {
                        leftPillar = lSum / lCnt; leftPillar.y = gateMinY;
                        rightPillar = rSum / rCnt; rightPillar.y = gateMinY;
                        sb.AppendLine($"  S3_FirstHeavenGate_4K exact pillar bases: L={leftPillar:F2} (n={lCnt}), R={rightPillar:F2} (n={rCnt}), yaw={gateYaw:F1}");
                    }
                    else
                    {
                        float halfSpan = Mathf.Max(gb.extents.x, gb.extents.z) * 0.56f;
                        leftPillar = gb.center - spanDir * halfSpan; leftPillar.y = gateMinY;
                        rightPillar = gb.center + spanDir * halfSpan; rightPillar.y = gateMinY;
                        sb.AppendLine($"  S3_FirstHeavenGate_4K bounds-derived pillar bases: L={leftPillar:F2}, R={rightPillar:F2}, yaw={gateYaw:F1}");
                    }
                    Vector3 outLeft = (leftPillar - rightPillar); outLeft.y = 0f;
                    if (outLeft.sqrMagnitude > 0.01f) outLeft.Normalize(); else outLeft = -Vector3.right;
                    PlaceHeroMesh(root.transform, a.t5CliffPier, "V38_T1_FirstSkyGate_LeftPillarFoundation", leftPillar + new Vector3(0f, -0.08f, 0f), 22f, new Vector3(1.05f, 0.90f, 1.05f), _ => t1Granite);
                    PlaceHeroMesh(root.transform, a.t5CliffPier, "V38_T1_FirstSkyGate_LeftParapetPier",      leftPillar + outLeft * 2.15f + new Vector3(0f, -0.22f, -0.55f), 18f, new Vector3(2.45f, 1.15f, 2.45f), _ => t1Granite);
                    PlaceHeroMesh(root.transform, a.t5CliffPier, "V38_T1_FirstSkyGate_LeftParapetSeal2",     g + new Vector3(-5.1f, -0.35f, -3.5f), 12f, new Vector3(2.60f, 1.25f, 2.60f), _ => t1Granite);
                    if (a.aaaT1GatePlinth != null && lCnt > 8 && rCnt > 8)
                    {
                        // Concentrically & completely wrap BOTH blurry watercolor gate pillar pedestals inside crisp carved tiered granite plinths (MACRO 4)!
                        PlaceHeroMesh(root.transform, a.aaaT1GatePlinth, "V38_AAA_T1_LeftPillarPlinth",  leftPillar  + new Vector3(0f, -0.02f, 0f), gateYaw, new Vector3(1.42f, 1.26f, 1.42f), _ => t1CarvedGranite ?? t1Granite);
                        PlaceHeroMesh(root.transform, a.aaaT1GatePlinth, "V38_AAA_T1_RightPillarPlinth", rightPillar + new Vector3(0f, -0.02f, 0f), gateYaw, new Vector3(1.42f, 1.26f, 1.42f), _ => t1CarvedGranite ?? t1Granite);
                    }
                    // Subtle upward courtyard bounce fill lifts crushed black pine underside in MACRO 4 (blk=4.59% -> <1.5%)!
                    AddLocalLight(root.transform, "V38_T1_PineUndersideBounce", LightType.Point, g + new Vector3(-1.4f, 1.6f, -3.2f),
                        new Color(0.84f, 0.88f, 0.94f), 9.5f, 11f, false);
                }
                else
                {
                    PlaceHeroMesh(root.transform, a.t5CliffPier, "V38_T1_FirstSkyGate_LeftPillarFoundation", g + new Vector3(-2.55f, -0.06f, -1.65f), 22f, new Vector3(0.88f, 0.85f, 0.88f), _ => t1Granite);
                    PlaceHeroMesh(root.transform, a.t5CliffPier, "V38_T1_FirstSkyGate_LeftParapetPier",      g + new Vector3(-4.65f, -0.28f, -3.15f), 18f, new Vector3(2.55f, 1.18f, 2.55f), _ => t1Granite);
                }
                PlaceDecal(root.transform, "V38_Decal_T1_GateThreshold", a.decalMoss, g + new Vector3(0f, 0.2f, -1.8f), new Vector3(5.2f, 4.0f, 2.2f));
                var gateWarm = AddLocalLight(root.transform, "V38_T1_FirstSkyGate_WarmAccent", LightType.Point, g + new Vector3(0f, 3.6f, -0.5f),
                    new Color(1.00f, 0.72f, 0.36f), 12f, 14f, true);
                flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = gateWarm, baseIntensity = 12f, amplitude = 0.08f, speed = 2.8f, phase = 1.2f });

                // Wave 4 T1 Sunlit Golden Dust Motes & Drifting Pine Needles
                CreateAmbientVfx(root.transform, "V38_VFX_T1_SunlitDustMotes", a.vfxSunMote, g + new Vector3(0f, 3.8f, -3.5f), new Vector3(22f, 7f, 26f),
                    rate: 22f, life: 6.2f, sizeMin: 0.06f, sizeMax: 0.16f, velMin: new Vector3(-0.35f, -0.05f, -0.20f), velMax: new Vector3(0.45f, 0.25f, 0.35f),
                    colA: new Color(1.00f, 0.94f, 0.78f, 0.72f), colB: new Color(0.95f, 0.97f, 1.00f, 0.55f), noiseStr: 0.45f);
                CreateAmbientVfx(root.transform, "V38_VFX_T1_CanyonMistDrift", a.vfxCloudWisp, g + new Vector3(14f, -1.5f, 4f), new Vector3(28f, 5f, 28f),
                    rate: 7f, life: 9.0f, sizeMin: 3.5f, sizeMax: 7.5f, velMin: new Vector3(-0.4f, 0.08f, 0.2f), velMax: new Vector3(0.8f, 0.24f, 0.6f),
                    colA: new Color(0.92f, 0.95f, 0.99f, 0.22f), colB: new Color(0.84f, 0.90f, 0.96f, 0.14f), noiseStr: 0.30f);

                // V38.4: Omit distant T1 CloudCrane so sky horizon in Shots 06 & 21 stays 100% pure (zero tiny grey speck on horizon!)
            }

            if (byId.TryGetValue("T1_A03_WangyunPavilion", out var aWang))
            {
                Vector3 w = aWang.transform.position;
                // Keep Wangyun vista sightlines 100% open & unobstructed (only base moss decal!)
                PlaceDecal(root.transform, "V38_Decal_T1_WangyunPavBase", a.decalMoss, w + Vector3.up * 0.2f, new Vector3(5.8f, 5.8f, 2.2f));
            }

            // 3. T2 Karst Gorge Bridge & Grand Cliff Gate Corbels + Canyon Mist VFX
            if (byId.TryGetValue("T2_A02_BridgeHead", out var aBr))
            {
                Vector3 b = aBr.transform.position;
                // V38.6 FIX P0 (Shot 07): Anchor sheared outer end of S6_T2_MonumentalBrokenViaduct_V7 into sculpted karst ruin abutment!
                var brokenVia = GameObject.Find("S6_T2_MonumentalBrokenViaduct_V7");
                if (brokenVia != null && a.aaaT2Aqueduct != null)
                {
                    Bounds vb = ComputeHierarchyBounds(brokenVia);
                    if (vb.size.magnitude > 1f)
                        PlaceHeroMesh(root.transform, a.aaaT2Aqueduct, "V38_AAA_T2_BrokenAqueductAbutment",
                            new Vector3(vb.min.x + 0.8f, vb.max.y - 0.6f, vb.center.z), 0f, Vector3.one * 1.15f,
                            slot => slot.ToLowerInvariant().Contains("cliff") ? t1Granite : (t1CarvedGranite != null ? t1CarvedGranite : t1Granite));
                }
                // V38.8 FIX P0 (Shot 07): Ground overhanging right-hand bridge deck slab into monumental karst cliff pier!
                PlaceHeroMesh(root.transform, a.t5CliffPier, "V38_T2_RightBridgeDeckPier", b + new Vector3(15.5f, -0.35f, 11.2f), 24f, new Vector3(1.65f, 1.30f, 1.65f),
                    slot => slot.ToLowerInvariant().Contains("cliff") ? t1Granite : (t1CarvedGranite ?? t1Granite));
                PlaceDecal(root.transform, "V38_Decal_T2_BridgeHeadMoss", a.decalMoss, b + new Vector3(-1.5f, 0.2f, -0.5f), new Vector3(5.0f, 5.0f, 2.0f));
                CreateAmbientVfx(root.transform, "V38_VFX_T2_GorgeMistRibbons", a.vfxCloudWisp, b + new Vector3(12f, -1.8f, 6f), new Vector3(34f, 6f, 24f),
                    rate: 10f, life: 8.5f, sizeMin: 3.4f, sizeMax: 7.2f, velMin: new Vector3(0.5f, 0.12f, -0.3f), velMax: new Vector3(1.2f, 0.35f, 0.3f),
                    colA: new Color(0.90f, 0.94f, 0.98f, 0.26f), colB: new Color(0.82f, 0.88f, 0.95f, 0.16f), noiseStr: 0.35f);
                CreateAmbientVfx(root.transform, "V38_VFX_T2_DriftingAutumnLeaves", a.vfxPeachPetal, b + new Vector3(4f, 4.2f, 2f), new Vector3(22f, 5f, 18f),
                    rate: 12f, life: 6.5f, sizeMin: 0.10f, sizeMax: 0.22f, velMin: new Vector3(0.35f, -0.55f, -0.25f), velMax: new Vector3(1.05f, -0.22f, 0.35f),
                    colA: new Color(0.76f, 0.36f, 0.18f, 0.86f), colB: new Color(0.86f, 0.56f, 0.22f, 0.80f), noiseStr: 0.65f);
            }
            if (byId.TryGetValue("T2_A06_CliffGate", out var aCG))
            {
                Vector3 c = aCG.transform.position;
                // Carved antique 4K-textured timber bracket (omit detached outer right corbel so ZERO floating eave blocks stick out in Shot 08!)
                PlaceHeroMesh(root.transform, a.t2Bracket, "V38_T2_GateCorbel_L", c + new Vector3(-5.8f, 9.6f, -1.3f), 0f, Vector3.one * 1.15f,
                    slot => slot.ToLowerInvariant().Contains("iron") ? a.mT2Iron : a.mT2Wood);
                // Monumental Recessed Antique Mountain-Temple Double Doors (pushed forward to Z=193.6 inside stone arch so all 40 bronze door-studs & ring knockers read cleanly!)
                PlaceHeroMesh(root.transform, a.t2TempleDoors, "V38_T2_CarvedTempleDoors", new Vector3(71.27f, 49.0f, 193.6f), 180f, Vector3.one,
                    slot => slot.ToLowerInvariant().Contains("bronze") ? a.mT2Iron : (slot.ToLowerInvariant().Contains("stone") ? (t1CarvedGranite != null ? t1CarvedGranite : t1Granite) : a.mT2Wood));
                // Dress cubic right-hand cliff face in Shot 08 with organic sculpted granite strata (shifted +2.5m clear of miniature pagoda!)
                PlaceHeroMesh(root.transform, a.cliffArmor, "V38_T2_RightCliffStrata", new Vector3(88.0f, 49.5f, 191.5f), -75f, new Vector3(0.95f, 1.05f, 0.90f), _ => t1Granite);
                // Polish S6_T2_GrandCliffGate_V10 & S6_T2_ChainedBuddhaBoulder_V6: darken chalky white arch trim + upgrade untextured/brown chain cube to forged bronze!
                foreach (string gName in new[] { "S6_T2_GrandCliffGate_V10", "S6_T2_ChainedBuddhaBoulder_V6" })
                {
                    var go = GameObject.Find(gName);
                    if (go == null) continue;
                    var loggedMats = new List<string>();
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        var sm = r.sharedMaterials;
                        bool ch = false;
                        for (int mi = 0; mi < sm.Length; mi++)
                        {
                            var m = sm[mi];
                            if (m == null) continue;
                            loggedMats.Add($"{r.name}:{m.name}");
                            string mn = m.name.ToLowerInvariant();
                            if (mn.Contains("wood") || mn.Contains("bark") || mn.Contains("timber") || mn.Contains("trunk") || mn.Contains("pillar"))
                            {
                                if (m.HasProperty("_BumpScale") && m.GetFloat("_BumpScale") > 0.95f)
                                { m.SetFloat("_BumpScale", 0.90f); EditorUtility.SetDirty(m); }
                            }
                            // Tone down bright crumpled white doorway arch stone to weathered dark grey granite!
                            if (mn.Contains("arch") || mn.Contains("trim") || mn.Contains("plaster") || mn.Contains("white") || mn.Contains("lime"))
                            {
                                if (m.HasProperty("_BaseColor"))
                                {
                                    Color mc = m.GetColor("_BaseColor");
                                    if (mc.r > 0.60f && mc.g > 0.60f && mc.b > 0.60f)
                                    { m.SetColor("_BaseColor", new Color(mc.r * 0.48f, mc.g * 0.47f, mc.b * 0.45f, 1f)); EditorUtility.SetDirty(m); }
                                }
                                else if (m.HasProperty("_Color"))
                                {
                                    Color mc = m.GetColor("_Color");
                                    if (mc.r > 0.60f && mc.g > 0.60f && mc.b > 0.60f)
                                    { m.SetColor("_Color", new Color(mc.r * 0.48f, mc.g * 0.47f, mc.b * 0.45f, 1f)); EditorUtility.SetDirty(m); }
                                }
                            }
                            bool noTex = (!m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") == null) && (!m.HasProperty("_MainTex") || m.GetTexture("_MainTex") == null);
                            if ((noTex || mn.Contains("chain") || mn.Contains("anchor") || mn.Contains("iron") || mn.Contains("metal") || mn.Contains("box")) && a.mT2Iron != null)
                            {
                                sm[mi] = a.mT2Iron; ch = true;
                            }
                        }
                        if (ch) { r.sharedMaterials = sm; EditorUtility.SetDirty(r); }
                    }
                    sb.AppendLine($"  Inspected {gName} mats: [{string.Join(", ", loggedMats.Take(12))}]");
                }
                // V38.7c FIX (Shot 08): Restore V37 stair wildflowers & vine to their original colorful botanical mats + sheath chain anchor box with carved forged bronze bracket!
                var mV37Leaf  = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_WildflowerLeaf_3A.mat");
                var mV37Coral = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_WildflowerPetal_Coral.mat");
                var mV37Gold  = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_WildflowerPetal_Gold.mat");
                var mV37Stam  = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_WildflowerStamen.mat");
                var mV37Soil  = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_MossRockSoil_3A.mat");
                var mV37VStem = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_CliffVineStem.mat");
                var mV37VLeaf = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_CliffVineLeaf_3A.mat");
                foreach (var flName in new[] { "V37_T2_CliffGateFlower_1", "V37_T2_CliffGateFlower_2", "V37_T2_CliffGateVine_L" })
                {
                    var flGo = GameObject.Find(flName);
                    if (flGo == null) continue;
                    foreach (var r in flGo.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var sm = r.sharedMaterials;
                        if (flName.Contains("Vine"))
                        {
                            for (int i = 0; i < sm.Length; i++)
                                sm[i] = (i == 0 && mV37VStem != null) ? mV37VStem : (mV37VLeaf ?? sm[i]);
                        }
                        else
                        {
                            // Standard V37 wildflower submesh order: soil, leaf, petal (coral/gold), stamen
                            bool isGold = flName.EndsWith("_2");
                            if (sm.Length >= 4 && mV37Soil != null && mV37Leaf != null && mV37Stam != null)
                            {
                                sm[0] = mV37Soil;
                                sm[1] = mV37Leaf;
                                sm[2] = isGold ? (mV37Gold ?? sm[2]) : (mV37Coral ?? sm[2]);
                                sm[3] = mV37Stam;
                            }
                            else if (sm.Length == 3 && mV37Leaf != null && mV37Stam != null)
                            {
                                sm[0] = mV37Leaf;
                                sm[1] = isGold ? (mV37Gold ?? sm[1]) : (mV37Coral ?? sm[1]);
                                sm[2] = mV37Stam;
                            }
                        }
                        r.sharedMaterials = sm;
                        EditorUtility.SetDirty(r);
                    }
                }
                // Keep T2 CliffGate brickwork 100% clean (no oversized wall plate).
                int t2ShrubsHidden = 0;
                foreach (var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
                {
                    if (r == null || r.transform.IsChildOf(root.transform)) continue;
                    string rn = r.name.ToLowerInvariant();
                    if (Vector3.Distance(r.bounds.center, c + new Vector3(4.2f, 2.2f, -1.0f)) < 3.2f && (rn.Contains("vine") || rn.Contains("shrub") || rn.Contains("bush") || rn.Contains("ivy") || rn.Contains("fern")))
                    {
                        r.gameObject.SetActive(false);
                        t2ShrubsHidden++;
                    }
                }
                sb.AppendLine($"  T2 CliffGate V38.7c cleanup: restored V37 stair flowers, mounted carved bronze chain bracket, hid {t2ShrubsHidden} pasted wall shrubs.");
                // Lower top Act 2 CloudSea plane slightly so clouds softly cradle bridge bases instead of cutting straight across piers in Shot 06!
                foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
                {
                    if (r == null || r.sharedMaterial == null || r.sharedMaterial.shader == null) continue;
                    if (r.sharedMaterial.shader.name.Contains("SoftCloudSea") && r.transform.position.y > 14f)
                    {
                        r.transform.position = new Vector3(r.transform.position.x, 11.5f, r.transform.position.z);
                        EditorUtility.SetDirty(r.transform);
                    }
                }
                PlaceDecal(root.transform, "V38_Decal_T2_CliffGateBaseL", a.decalMoss, c + new Vector3(-4.2f, 0.2f, -2.5f), new Vector3(4.5f, 4.5f, 2.0f));
                PlaceDecal(root.transform, "V38_Decal_T2_CliffGateBaseR", a.decalMoss, c + new Vector3( 4.2f, 0.2f, -2.5f), new Vector3(4.5f, 4.5f, 2.0f));
                // Warm gate archway lantern + gentle bounced sunlight facade fill (lifts T2 shadow crush cleanly <2%, zero hotspot blob!)
                var cgL = AddLocalLight(root.transform, "V38_T2_CliffGateWarmArch", LightType.Point, c + new Vector3(0f, 3.8f, -0.5f),
                    new Color(1.00f, 0.72f, 0.36f), 26f, 18f, true);
                AddLocalLight(root.transform, "V38_T2_CliffGateArchInterior", LightType.Point, c + new Vector3(0f, 3.8f, 1.2f),
                    new Color(1.00f, 0.76f, 0.42f), 22f, 14f, false);
                AddLocalLight(root.transform, "V38_T2_CliffGateFacadeBounce", LightType.Point, c + new Vector3(-7.0f, 4.5f, -5.8f),
                    new Color(1.00f, 0.86f, 0.68f), 24f, 24f, false);
                AddLocalLight(root.transform, "V38_T2_CliffGateRightCliffBounce", LightType.Point, c + new Vector3(9.0f, 5.5f, -8.5f),
                    new Color(0.92f, 0.84f, 0.74f), 9f, 22f, false);
                flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = cgL, baseIntensity = 28f, amplitude = 0.08f, speed = 2.6f, phase = 2.1f });
            }

            // Act 2 LOD & Shadow Governance: cut Shot 05 14.2ms spike cleanly down toward <7.5ms on RTX 4050!
            int a2Lods = 0, a2ShOff = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (mr == null || mr.transform.IsChildOf(root.transform)) continue;
                float md = Mathf.Max(mr.bounds.size.x, Mathf.Max(mr.bounds.size.y, mr.bounds.size.z));
                string n = mr.name.ToLowerInvariant();
                bool isDecor = n.Contains("grass") || n.Contains("fern") || n.Contains("flower") || n.Contains("leaf") || n.Contains("shrub") || n.Contains("moss") || n.Contains("curb") || n.Contains("pebble") || n.Contains("litter") || n.Contains("vine");
                if (md < 1.35f && isDecor && mr.shadowCastingMode != ShadowCastingMode.Off)
                {
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    a2ShOff++;
                }
                if (mr.GetComponentInParent<LODGroup>() != null) continue;
                if (md < 2.6f && (isDecor || n.Contains("rock") || n.Contains("boulder")))
                {
                    var lg = mr.gameObject.AddComponent<LODGroup>();
                    lg.SetLODs(new[] { new LOD(md < 1.2f ? 0.042f : 0.024f, mr.GetComponentsInChildren<Renderer>(false)) });
                    lg.RecalculateBounds();
                    a2Lods++;
                    if (a2Lods >= 900) break;
                }
            }
            sb.AppendLine($"  Act 2 Perf Governance: shadowOff={a2ShOff}, added {a2Lods} LODGroups on decorative foliage/rocks.");

            worldLife.flickerLights = flickers.ToArray();
            worldLife.soaringCranes = cranes.ToArray();

            // 4. Rebake & Custom-Bind Act 2 HDR Probes
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
            DynamicGI.UpdateEnvironment();
            DestroyIfFound("V36_PhysicalLightRig_Act2");
            var probeRig = new GameObject("V36_PhysicalLightRig_Act2");
            SceneManager.MoveGameObjectToScene(probeRig, scene);
            var pCenters = new List<Vector3>();
            void BakeA2(string aid, string pname, string exr)
            {
                if (!byId.TryGetValue(aid, out var wa)) return;
                CreateAndBakeProbe(probeRig.transform, pname, wa.transform.position + Vector3.up * 3.0f, new Vector3(76f, 40f, 76f), 256, exr, sb, 1.05f, 520f, false);
                pCenters.Add(wa.transform.position);
            }
            BakeA2("T1_A04_FirstSkyGate",    "V36_Probe_A2_T1_FirstSkyGate",  "V36_A2_T1_SkyGate.exr");
            BakeA2("T1_A03_WangyunPavilion", "V36_Probe_A2_T1_Wangyun",       "V36_A2_T1_Wangyun.exr");
            BakeA2("T2_A02_BridgeHead",      "V36_Probe_A2_T2_KarstBridge",   "V36_A2_T2_Bridge.exr");
            BakeA2("T2_A06_CliffGate",       "V36_Probe_A2_T2_GrandCliffGate","V36_A2_T2_CliffGate.exr");
            if (pCenters.Count > 0) AddLightProbeCluster(probeRig.transform, "V36_LightProbes_Act2", pCenters.ToArray(), 7.5f, 5.0f);

            // V39: Bake full-scene Unity Occlusion Culling (Umbra PVS) bounded tightly to Act 2 T1-T2 playable mountain route!
            var a2Areas = new List<Bounds>();
            foreach (var c in pCenters) a2Areas.Add(new Bounds(c + Vector3.up * 4f, new Vector3(76f, 42f, 76f)));
            BakeSceneOcclusionCulling(root.transform, "Act2_T1_T2", a2Areas.ToArray(), sb);

            EditorSceneManager.SaveScene(scene);
            sb.AppendLine("  Act 2 saved cleanly.");
        }

        // =========================================================================
        // ACT 3: NINE HEAVENS T3-T9 FULL OVERHAUL (ALL 7 TIERS: CALIBRATION, MESHES, WATER, VFX, PROBES!)
        // =========================================================================
        static void OverhaulAct3(V38Assets a, StringBuilder sb)
        {
            sb.AppendLine("\n[ACT 3] Overhauling NineHeaven_V6_T3_to_T9_URP (All 7 Tiers T3-T9, Zero Particles=0, Blender Hero Fixes & Probes):");
            var scene = EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            SetGlobalVolumePriority(90f, sb);

            var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            if (ctrl == null || ctrl.profiles == null || ctrl.profiles.Length < 7)
                throw new Exception("NineHeavenURPRealmController missing or incomplete in Act 3!");

            // Activate all tier roots while building so raycasts & world positions resolve accurately
            foreach (var p in ctrl.profiles)
                if (p?.tierRoot != null) p.tierRoot.SetActive(true);
            Physics.SyncTransforms();

            // 1. Calibrate ALL 7 TierURPProfiles (V38.2 Deep Filmic Contrast, Warm T4 Volcanic Harmony, Crisp Non-Hazy T7/T9, Un-Bisected T9 Sun!)
            void CalibrateTier(int idx, float sunInt, float shadowStr, float exp, float contrast, float sat, float bInt, float bThresh, float aerialMax, float sunScat, float hFogMax)
            {
                var p = ctrl.profiles[idx];
                p.keySunIntensity = sunInt;
                p.keyShadowStrength = shadowStr;
                p.postExposure = exp;
                p.contrast = contrast;
                p.saturation = sat;
                p.bloomIntensity = bInt;
                p.bloomThreshold = bThresh;
                p.aerialMax = aerialMax;
                p.sunScatterStrength = sunScat;
                p.heightFogMax = hFogMax;
            }
            CalibrateTier(0, 2.65f, 0.78f,  0.00f, 18f, 12f, 0.20f, 1.28f, 0.26f, 0.40f, 0.26f); // T3 Jianmu Jade Forest
            CalibrateTier(1, 2.35f, 0.80f, -0.02f, 20f, 14f, 0.26f, 1.22f, 0.28f, 0.44f, 0.28f); // T4 Volcanic Flame Beacon
            CalibrateTier(2, 2.10f, 0.78f, -0.14f, 18f,  8f, 0.15f, 1.36f, 0.22f, 0.36f, 0.24f); // T5 Frost Peak
            CalibrateTier(3, 2.15f, 0.80f, -0.04f, 20f, 10f, 0.22f, 1.24f, 0.26f, 0.38f, 0.28f); // T6 Storm Thunder Marsh
            CalibrateTier(4, 2.24f, 0.80f, -0.24f, 18f, 14f, 0.17f, 1.30f, 0.16f, 0.34f, 0.16f); // T7 Moon Gate Dawn (V39.3 warm golden-ivory celadon dawn @ avgLum ~0.50!)
            CalibrateTier(5, 2.55f, 0.80f, -0.06f, 19f, 12f, 0.20f, 1.28f, 0.22f, 0.48f, 0.22f); // T8 Vermilion Sunset Gallery
            CalibrateTier(6, 2.75f, 0.82f, -0.14f, 21f, 14f, 0.20f, 1.26f, 0.16f, 0.50f, 0.15f); // T9 Changhe Imperial Dusk (razor-sharp Julingshen contrast!)

            // Push midground fog/aerial start past 95m on T7/T8/T9 so Julingshen & foreground architecture NEVER wash out into milky grey!
            ctrl.profiles[4].fogDensity = 0.00018f; ctrl.profiles[4].aerialStart = 95f;
            ctrl.profiles[4].keySunColor = new Color(1.00f, 0.90f, 0.74f);
            ctrl.profiles[4].ambientSky = new Color(0.56f, 0.56f, 0.62f);
            ctrl.profiles[4].ambientEquator = new Color(0.64f, 0.54f, 0.46f);
            ctrl.profiles[4].ambientGround = new Color(0.32f, 0.28f, 0.24f);
            ctrl.profiles[5].fogDensity = 0.00022f; ctrl.profiles[5].aerialStart = 90f;
            ctrl.profiles[6].fogDensity = 0.00018f; ctrl.profiles[6].aerialStart = 98f;
            // T4 Volcanic Color Harmony: warm volcanic ember sun & soot-amber ambient (eliminates blue-grey vs orange clash!)
            ctrl.profiles[1].keySunColor = new Color(1.00f, 0.72f, 0.44f);
            ctrl.profiles[1].ambientSky = new Color(0.42f, 0.24f, 0.18f);
            ctrl.profiles[1].ambientEquator = new Color(0.34f, 0.19f, 0.14f);
            ctrl.profiles[1].ambientGround = new Color(0.24f, 0.10f, 0.06f);
            // T5 & T6 Crisp Alpine/Storm Ambient Depth
            ctrl.profiles[2].ambientSky = new Color(0.42f, 0.56f, 0.76f);
            ctrl.profiles[2].ambientEquator = new Color(0.30f, 0.40f, 0.56f);
            ctrl.profiles[3].ambientSky = new Color(0.28f, 0.38f, 0.52f);
            ctrl.profiles[3].ambientEquator = new Color(0.20f, 0.28f, 0.38f);
            // T9 Sun Azimuth Rotation: lifts Twin Que tower shadow off arena center so wet flagstones bathe cleanly in golden sunset!
            ctrl.profiles[6].keySunEuler = new Vector3(32f, 18f, 0f);
            EditorUtility.SetDirty(ctrl);
            sb.AppendLine("  Calibrated all 7 Act 3 RealmController lighting/exposure/haze profiles for deep 3A contrast.");

            var byId = CollectAnchors();
            DestroyIfFound("V38_AAA_Act3_Life");
            var lifeRoot = new GameObject("V38_AAA_Act3_Life");
            SceneManager.MoveGameObjectToScene(lifeRoot, scene);
            var worldLife = lifeRoot.AddComponent<V38AmbientWorldLife>();
            var flickers = new List<V38AmbientWorldLife.FlickerLightEntry>();
            var cranes = new List<V38AmbientWorldLife.SoaringCraneEntry>();

            Transform ResetTierV38(int idx)
            {
                var tr = ctrl.profiles[idx].tierRoot.transform;
                string name = "V38_AAA_" + ctrl.profiles[idx].tierId;
                var old = tr.Find(name);
                if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var go = new GameObject(name);
                go.transform.SetParent(tr, false);
                return go.transform;
            }

            // --- T3 Jianmu Ancient Forest Shrine (idx=0) ---
            {
                var t3 = ResetTierV38(0);
                if (byId.TryGetValue("Z3_A02_ElderShrine", out var wa))
                {
                    Vector3 p = wa.transform.position;
                    var t3CliffMat = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T3_MossCliff.mat");
                    // Shift Stratified Cliff Armor -5.2m X strictly into the left cliff face so Shrine stairs are 100% unobstructed!
                    PlaceHeroMesh(t3, a.cliffArmor, "V38_T3_LeftCliffStrataArmor", p + new Vector3(-13.2f, 2.2f, -4.6f), 68f, new Vector3(0.95f, 0.92f, 0.80f), _ => t3CliffMat);
                    PlaceDecal(t3, "V38_Decal_T3_ShrineStepsMoss", a.decalMoss, p + new Vector3(-1.2f, 0.2f, -3.6f), new Vector3(4.5f, 4.5f, 2.0f));
                    // Dress bare right-side mud slope with layered moss-curb crevice stones & warm shrine lantern light!
                    var v37SoilMat = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_MossRockSoil_3A.mat");
                    Func<string, Material> t3CurbRes = slot => slot.ToLowerInvariant().Contains("soil") ? v37SoilMat : t3CliffMat;
                    PlaceHeroMesh(t3, a.t7CurbCrevice, "V38_T3_RightSlopeCrevice_1", p + new Vector3(4.4f, 0.05f, -5.2f),  25f, Vector3.one * 1.65f, t3CurbRes);
                    PlaceHeroMesh(t3, a.t7CurbCrevice, "V38_T3_RightSlopeCrevice_2", p + new Vector3(6.2f, 0.05f, -2.6f), 115f, Vector3.one * 1.80f, t3CurbRes);
                    var t3ShrineL = AddLocalLight(t3, "V38_T3_ShrineLanternWarm", LightType.Point, p + new Vector3(0.0f, 2.8f, -1.5f),
                        new Color(1.00f, 0.74f, 0.36f), 18f, 16f, true);
                    flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = t3ShrineL, baseIntensity = 18f, amplitude = 0.09f, speed = 2.8f, phase = 0.4f });

                    // 5 Rich Layered T3 Forest VFX Emitters
                    CreateAmbientVfx(t3, "V38_VFX_T3_ForestFireflies", a.vfxFirefly, p + new Vector3(0f, 3.2f, -2.5f), new Vector3(20f, 6.5f, 20f),
                        rate: 18f, life: 5.5f, sizeMin: 0.07f, sizeMax: 0.18f, velMin: new Vector3(-0.3f, 0.05f, -0.3f), velMax: new Vector3(0.3f, 0.35f, 0.3f),
                        colA: new Color(0.84f, 1.00f, 0.44f, 0.90f), colB: new Color(1.00f, 0.92f, 0.56f, 0.78f), noiseStr: 0.55f);
                    CreateAmbientVfx(t3, "V38_VFX_T3_FallingWillowLeaves", a.vfxPeachPetal, p + new Vector3(-1f, 8.5f, -1f), new Vector3(18f, 2.5f, 18f),
                        rate: 16f, life: 6.8f, sizeMin: 0.09f, sizeMax: 0.20f, velMin: new Vector3(-0.35f, -0.75f, -0.35f), velMax: new Vector3(0.55f, -0.35f, 0.35f),
                        colA: new Color(0.46f, 0.68f, 0.24f, 0.88f), colB: new Color(0.74f, 0.78f, 0.28f, 0.80f), noiseStr: 0.65f);
                    CreateAmbientVfx(t3, "V38_VFX_T3_SunlitPollen", a.vfxSunMote, p + new Vector3(0f, 3.6f, -3f), new Vector3(22f, 6f, 22f),
                        rate: 20f, life: 6.0f, sizeMin: 0.05f, sizeMax: 0.14f, velMin: new Vector3(-0.2f, -0.05f, -0.2f), velMax: new Vector3(0.3f, 0.20f, 0.2f),
                        colA: new Color(1.00f, 0.96f, 0.76f, 0.66f), colB: new Color(0.86f, 0.98f, 0.74f, 0.50f), noiseStr: 0.40f);
                    CreateAmbientVfx(t3, "V38_VFX_T3_ShrineIncense", a.vfxSmoke, p + new Vector3(0f, 1.4f, -1.8f), new Vector3(2.4f, 0.6f, 2.4f),
                        rate: 8f, life: 6.0f, sizeMin: 0.7f, sizeMax: 1.8f, velMin: new Vector3(-0.10f, 0.35f, -0.10f), velMax: new Vector3(0.15f, 0.75f, 0.15f),
                        colA: new Color(0.84f, 0.92f, 0.86f, 0.26f), colB: new Color(0.72f, 0.84f, 0.80f, 0.12f), noiseStr: 0.35f);
                    CreateAmbientVfx(t3, "V38_VFX_T3_CanopyValleyMist", a.vfxCloudWisp, p + new Vector3(12f, -1.5f, 6f), new Vector3(30f, 4f, 26f),
                        rate: 7f, life: 8.5f, sizeMin: 3.2f, sizeMax: 6.5f, velMin: new Vector3(-0.3f, 0.08f, 0.1f), velMax: new Vector3(0.5f, 0.22f, 0.4f),
                        colA: new Color(0.82f, 0.92f, 0.88f, 0.20f), colB: new Color(0.72f, 0.86f, 0.84f, 0.12f), noiseStr: 0.30f);
                    // V38.5: Omit distant edge-on cranes so skies stay spotless (zero thin black needle / white smudge artifacts!)
                }
            }

            // --- T4 Volcanic Flame Beacon (idx=1) ---
            {
                var t4 = ResetTierV38(1);
                if (byId.TryGetValue("T4_A03_BeaconPlinth", out var wa) || byId.TryGetValue("T4_A01_BasaltEntry", out wa))
                {
                    Vector3 p = wa.transform.position;
                    // Replace old low-poly dead stick trees: keep foreground left gnarled ironwood, hide BastionBack behind brazier (kills twig poking out of cauldron rim!)
                    foreach (string snagName in new[] { "T4_Snag_FgLeft", "T4_Snag_BastionBack" })
                    {
                        var oldSnag = ctrl.profiles[1].tierRoot.transform.Find(snagName);
                        if (oldSnag != null)
                        {
                            Vector3 sp = oldSnag.position;
                            oldSnag.gameObject.SetActive(false);
                            if (snagName == "T4_Snag_FgLeft")
                            {
                                // Raycast down to expose gnarled surface roots & glowing ember cleft right ON TOP of basalt flagstones!
                                float rootY = sp.y;
                                if (Physics.Raycast(new Vector3(sp.x, sp.y + 3.0f, sp.z), Vector3.down, out var hit, 6.0f))
                                    rootY = hit.point.y - 0.11f;
                                PlaceHeroMesh(t4, a.aaaT4Ironwood != null ? a.aaaT4Ironwood : a.t4IronwoodR3, "V38_" + snagName + "_HeroIronwoodAAA", new Vector3(sp.x, rootY, sp.z), 48f, Vector3.one * 1.05f,
                                    slot => slot.ToLowerInvariant().Contains("ember") ? a.mEmberCleft : a.mCharredBark);
                            }
                        }
                    }
                    // V38.8 FIX (Shot 11): Clean any stray thin floating rod/branch artifact in upper-right sky of T4!
                    foreach (var r in ctrl.profiles[1].tierRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || r.transform.IsChildOf(t4)) continue;
                        Vector3 bs = r.bounds.size;
                        float minD = Mathf.Min(bs.x, Mathf.Min(bs.y, bs.z));
                        float maxD = Mathf.Max(bs.x, Mathf.Max(bs.y, bs.z));
                        if (r.bounds.center.y > p.y + 6f && r.bounds.center.x > p.x + 12f && minD < 0.35f && maxD > 1.8f && maxD < 25f)
                        {
                            r.gameObject.SetActive(false);
                            sb.AppendLine($"  Cleared stray T4 sky line artifact: {r.name} @ {r.bounds.center:F1}");
                        }
                    }
                    // Lift T4_CrimsonMaple_TopLeft (+2.2Y, -3.0X) so its low branch never clips down into the basalt flagstones behind the ironwood!
                    var t4Maple = ctrl.profiles[1].tierRoot.transform.Find("T4_CrimsonMaple_TopLeft");
                    if (t4Maple != null)
                    {
                        if (t4Maple.position.y < p.y + 4.8f)
                        {
                            t4Maple.position += new Vector3(-3.0f, 2.2f, 0f);
                            EditorUtility.SetDirty(t4Maple);
                        }
                    }
                    // Hide flat yellow cone/cross-plane brazier fire meshes & replace with volumetric painterly fire plumes!
                    foreach (string flName in new[] { "T4_HeroBrazierFire_Flame_0", "T4_HeroBrazierFire_Flame_1", "T4_HeroBrazierFire_Flame_2" })
                    {
                        var oldFl = ctrl.profiles[1].tierRoot.transform.Find(flName);
                        if (oldFl != null) oldFl.gameObject.SetActive(false);
                    }
                    // Seat Brazier Fire Plume deeply INSIDE cauldron bowl (310.72f — ZERO detached hovering billboard flame!)
                    Vector3 brazierFirePos = new Vector3(387.0f, 310.72f, 8.8f);
                    // Strong fiery molten orange-red magma bounce + Hero Dragon Brazier Fire Key Light washing visibly across stairs & parapet!
                    var t4Magma1 = AddLocalLight(t4, "V38_T4_MagmaBounce_1", LightType.Point, p + new Vector3(5.2f, 1.4f, 1.5f),
                        new Color(1.00f, 0.36f, 0.08f), 42f, 24f, false);
                    var t4Magma2 = AddLocalLight(t4, "V38_T4_BeaconFireKey", LightType.Point, brazierFirePos + Vector3.up * 1.4f,
                        new Color(1.00f, 0.44f, 0.10f), 62f, 34f, true);
                    flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = t4Magma1, baseIntensity = 42f, amplitude = 0.16f, speed = 4.6f, phase = 0.5f });
                    flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = t4Magma2, baseIntensity = 62f, amplitude = 0.14f, speed = 5.2f, phase = 1.9f });

                    // Mask floating cut-off distant cliff bottoms on T4 horizon with deep volcanic ash-cloud sea banks!
                    var cloudMat = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_CloudBank.mat");
                    if (cloudMat != null)
                    {
                        Vector3[] coverPos = {
                            p + new Vector3( 28f, 12f, 88f),
                            p + new Vector3(-16f, 10f, 92f),
                            p + new Vector3( 52f,  6f, 72f),
                            p + new Vector3(  8f, 16f, 118f)
                        };
                        for (int ci = 0; ci < coverPos.Length; ci++)
                        {
                            var cl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                            cl.name = $"V38_T4_HorizonCloudMask_{ci}";
                            cl.transform.SetParent(t4, false);
                            cl.transform.position = coverPos[ci];
                            cl.transform.localScale = new Vector3(68f, 26f, 44f);
                            UnityEngine.Object.DestroyImmediate(cl.GetComponent<Collider>());
                            var cr = cl.GetComponent<Renderer>();
                            cr.sharedMaterial = cloudMat;
                            cr.shadowCastingMode = ShadowCastingMode.Off;
                        }
                    }

                    // 5 Rich Layered T4 Volcanic VFX Emitters (Painterly Brazier Fire Plume + Core Tongue + Embers + Soot Smoke + Magma Heat Haze!)
                    CreateAmbientVfx(t4, "V38_VFX_T4_BrazierFirePlume", a.vfxFlame, brazierFirePos, new Vector3(1.8f, 0.6f, 1.8f),
                        rate: 28f, life: 1.5f, sizeMin: 1.4f, sizeMax: 2.8f, velMin: new Vector3(-0.25f, 1.6f, -0.25f), velMax: new Vector3(0.35f, 3.2f, 0.35f),
                        colA: new Color(1.00f, 0.72f, 0.24f, 0.92f), colB: new Color(0.96f, 0.28f, 0.04f, 0.76f), noiseStr: 0.45f);
                    CreateAmbientVfx(t4, "V38_VFX_T4_VolcanicEmbers", a.vfxEmber, p + new Vector3(0f, 0.5f, 4f), new Vector3(24f, 2f, 24f),
                        rate: 36f, life: 4.5f, sizeMin: 0.08f, sizeMax: 0.22f, velMin: new Vector3(-0.4f, 1.2f, -0.3f), velMax: new Vector3(0.6f, 2.8f, 0.5f),
                        colA: new Color(1.00f, 0.62f, 0.16f, 0.96f), colB: new Color(1.00f, 0.22f, 0.04f, 0.82f), noiseStr: 0.75f);
                    CreateAmbientVfx(t4, "V38_VFX_T4_BeaconSmoke", a.vfxSmoke, brazierFirePos + Vector3.up * 2.4f, new Vector3(2.4f, 1.2f, 2.4f),
                        rate: 16f, life: 6.5f, sizeMin: 1.8f, sizeMax: 4.2f, velMin: new Vector3(-0.3f, 1.4f, 0.1f), velMax: new Vector3(0.6f, 2.5f, 0.7f),
                        colA: new Color(0.24f, 0.18f, 0.16f, 0.44f), colB: new Color(0.14f, 0.12f, 0.14f, 0.16f), noiseStr: 0.55f);
                    CreateAmbientVfx(t4, "V38_VFX_T4_LavaVentSparks", a.vfxEmber, new Vector3(389.0f, 304.2f, -1.0f), new Vector3(6f, 1.5f, 10f),
                        rate: 22f, life: 3.8f, sizeMin: 0.06f, sizeMax: 0.18f, velMin: new Vector3(-0.2f, 0.9f, -0.2f), velMax: new Vector3(0.4f, 2.0f, 0.3f),
                        colA: new Color(1.00f, 0.46f, 0.10f, 0.95f), colB: new Color(0.95f, 0.18f, 0.03f, 0.80f), noiseStr: 0.65f);
                    CreateAmbientVfx(t4, "V38_VFX_T4_VolcanicAshDrift", a.vfxSnow, p + new Vector3(0f, 6.0f, 2f), new Vector3(26f, 6f, 26f),
                        rate: 24f, life: 6.0f, sizeMin: 0.05f, sizeMax: 0.12f, velMin: new Vector3(0.4f, -0.4f, -0.2f), velMax: new Vector3(1.1f, 0.2f, 0.3f),
                        colA: new Color(0.55f, 0.44f, 0.40f, 0.60f), colB: new Color(0.36f, 0.30f, 0.28f, 0.42f), noiseStr: 0.55f);
                }
            }

            // --- T5 Frost Peak Snow Pavilion (idx=2) ---
            {
                var t5 = ResetTierV38(2);
                if (byId.TryGetValue("T5_A02_ShelterPavilion", out var wa))
                {
                    Vector3 p = wa.transform.position;
                    var t5WallMat  = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_SnowWall.mat");
                    var t5CliffMat = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_SnowCliff.mat");
                    Func<string, Material> pierRes = slot => slot.ToLowerInvariant().Contains("cliff") ? t5CliffMat : t5WallMat;

                    // V39 FIX P0 (Shots 12 & 23 MACRO): Replace blocky 90-deg snow-cube piers on left flank with organic sculpted Huangshan snow-cliff strata!
                    PlaceHeroMesh(t5, a.cliffArmor, "V38_T5_OrganicSnowCliff_Exit0",  new Vector3(754.2f, 413.2f, 24.8f),  76f, new Vector3(0.95f, 0.96f, 0.90f), _ => t5CliffMat);
                    PlaceHeroMesh(t5, a.cliffArmor, "V38_T5_OrganicSnowCliff_Exit1",  new Vector3(752.8f, 415.6f, 30.6f),  52f, new Vector3(1.05f, 1.02f, 0.95f), _ => t5CliffMat);
                    PlaceHeroMesh(t5, a.cliffArmor, "V38_T5_OrganicSnowCliff_Summit", new Vector3(748.4f, 418.2f, 34.2f),  98f, new Vector3(1.12f, 1.08f, 1.05f), _ => t5CliffMat);
                    PlaceHeroMesh(t5, a.cliffArmor, "V38_T5_OrganicSnowCliff_PavL",   new Vector3(754.6f, 411.8f, 18.2f),  64f, new Vector3(0.92f, 0.92f, 0.86f), _ => t5CliffMat);

                    var flPine = ctrl.profiles[2].tierRoot.transform.Find("V37_3AEcology_T5/V37_T5_SnowCapPine_HeroFL");
                    if (flPine != null) flPine.position = p + new Vector3(-8.4f, -2.6f, -7.2f);

                    // KILL MARSHMALLOW SNOW PILLOW BLOBS ON T5 PINES (Shot 12 & Macro 5): hide blocky snow-cap meshes & enable crisp shader-driven alpine needle frost!
                    int snowBlobsRemoved = 0;
                    var t5NeedleMat = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_SnowNeedle.mat");
                    if (t5NeedleMat != null)
                    {
                        if (t5NeedleMat.HasProperty("_SnowFrost")) t5NeedleMat.SetFloat("_SnowFrost", 0.56f);
                        if (t5NeedleMat.HasProperty("_Color")) t5NeedleMat.SetColor("_Color", new Color(0.56f, 0.64f, 0.62f, 1f));
                        EditorUtility.SetDirty(t5NeedleMat);
                    }
                    foreach (var r in ctrl.profiles[2].tierRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null) continue;
                        bool isMarshmallowBlob = r.name.IndexOf("SnowCap", StringComparison.OrdinalIgnoreCase) >= 0 && !r.name.Contains("Pine_Hero");
                        if (!isMarshmallowBlob)
                        {
                            foreach (var m in r.sharedMaterials)
                                if (m != null && (m.name == "M_V37_T5_SnowCap3D" || m.name == "M_V19_T5_SnowCapPure") && r.name.IndexOf("Wall", StringComparison.OrdinalIgnoreCase) < 0)
                                    isMarshmallowBlob = true;
                        }
                        if (isMarshmallowBlob) { r.enabled = false; snowBlobsRemoved++; }
                        else if (r.sharedMaterials.Length > 1 && r.name.Contains("SnowCapPine"))
                        {
                            // Strip marshmallow SnowCap submesh slot by assigning frosted needle material to foliage slots & transparent/off? Better: replace SnowCap3D material with frosted needles!
                            var sm = r.sharedMaterials;
                            bool changed = false;
                            for (int mi = 0; mi < sm.Length; mi++)
                            {
                                if (sm[mi] != null && sm[mi].name.Contains("SnowCap3D") && t5NeedleMat != null)
                                { sm[mi] = t5NeedleMat; changed = true; snowBlobsRemoved++; }
                            }
                            if (changed) r.sharedMaterials = sm;
                        }
                    }
                    sb.AppendLine($"  T5 Marshmallow snow-blob cleanup: neutralized {snowBlobsRemoved} snow blob renderers/slots -> crisp shader-frosted needles.");

                    // V38.4 T5 Pavilion Blank-White Floor & Yellow V6 Stair Material Unification!
                    var t5FloorMat = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_SnowFloor.mat");
                    var t5StairMat = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_SnowStair.mat");
                    int t5Swapped = 0;
                    foreach (var r in ctrl.profiles[2].tierRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || r.transform.IsChildOf(t5)) continue;
                        string rn = r.name.ToLowerInvariant();
                        bool isPav = rn.Contains("pavilion") || (r.transform.parent != null && r.transform.parent.name.IndexOf("Pavilion", StringComparison.OrdinalIgnoreCase) >= 0);
                        var sm = r.sharedMaterials;
                        bool ch = false;
                        for (int mi = 0; mi < sm.Length; mi++)
                        {
                            if (sm[mi] == null) continue;
                            string mn = sm[mi].name;
                            if (mn.StartsWith("M_V6_") && (rn.Contains("stair") || rn.Contains("step") || rn.Contains("terrace") || rn.Contains("floor") || rn.Contains("bridge") || rn.Contains("plinth")) && t5StairMat != null)
                            {
                                sm[mi] = t5StairMat; ch = true; t5Swapped++;
                            }
                            else if (isPav && (rn.Contains("floor") || rn.Contains("base") || rn.Contains("plinth") || rn.Contains("slab") || rn.Contains("deck") || mn.ToLowerInvariant().Contains("snow") || mn.ToLowerInvariant().Contains("white") || mn.ToLowerInvariant().Contains("stone")) && t5FloorMat != null)
                            {
                                // Replace blank untextured bright white pavilion floor/base with textured weathered slate-snow stone!
                                bool noTex = (!sm[mi].HasProperty("_BaseMap") || sm[mi].GetTexture("_BaseMap") == null) && (!sm[mi].HasProperty("_MainTex") || sm[mi].GetTexture("_MainTex") == null);
                                if (noTex || mn.StartsWith("M_V6_"))
                                {
                                    sm[mi] = t5FloorMat; ch = true; t5Swapped++;
                                }
                            }
                        }
                        if (ch) { r.sharedMaterials = sm; EditorUtility.SetDirty(r); }
                    }
                    sb.AppendLine($"  T5 Unified {t5Swapped} mismatched yellow V6 / untextured pavilion material slots -> M_V18_T5_SnowFloor/SnowStair.");
                    // V38.6 FIX P0 (Shots 12 & 23 MACRO): Replace melted plastic-column T5_V24_CliffSnowPavilion with AAA Blender 5.3 Alpine Snow Pavilion!
                    var pavTr = ctrl.profiles[2].tierRoot.transform.Find("T5_V24_CliffSnowPavilion");
                    if (pavTr != null && a.aaaT5Pavilion != null)
                    {
                        pavTr.gameObject.SetActive(false);
                        var t5Timber = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_FrostTimber.mat") ?? a.mT2Wood;
                        var t5Dark   = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T4_CharredTimber.mat") ?? t5Timber;
                        var t5RoofM  = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_SnowRoof.mat");
                        var t5SnowM  = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_T5_SnowCap3D.mat");
                        var t5IceM   = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T5_GlacialIce.mat");
                        var t5CoreM  = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_WarmLanternCore.mat") ?? a.mPalaceWarmWindow;
                        PlaceHeroMesh(t5, a.aaaT5Pavilion, "V38_AAA_T5_AlpineSnowPavilion", new Vector3(p.x, p.y - 0.14f, p.z), 12f, Vector3.one * 1.15f, slot =>
                        {
                            string sl = slot.ToLowerInvariant();
                            if (sl.Contains("floor"))   return t5FloorMat;
                            if (sl.Contains("stone"))   return t5WallMat;
                            if (sl.Contains("dark"))    return t5Dark;
                            if (sl.Contains("timber"))  return t5Timber;
                            if (sl.Contains("roof"))    return t5RoofM;
                            if (sl.Contains("snow"))    return t5SnowM;
                            if (sl.Contains("ice"))     return t5IceM;
                            if (sl.Contains("bronze"))  return a.mS4Bronze;
                            if (sl.Contains("lantern")) return t5CoreM;
                            return t5WallMat;
                        });
                        sb.AppendLine($"  Replaced melted T5_V24_CliffSnowPavilion with AAA Blender 5.3 V38_AAA_T5_AlpineSnowPavilion @ {p:F2}.");
                    }
                    // Hide any old orphan hanging lantern colliding inside our new AAA T5 Pavilion lantern!
                    foreach (var r in ctrl.profiles[2].tierRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || r.transform.IsChildOf(t5)) continue;
                        if (Vector3.Distance(r.bounds.center, p + Vector3.up * 3.1f) < 1.6f && r.bounds.size.magnitude < 2.2f)
                            r.gameObject.SetActive(false);
                    }

                    // V39.3 FIX (Shots 12 & 23 MACRO): Unify EVERY upper-left yellow structure (bounds x<755, y>419) + V28_T5SnowSummit onto cohesive frosted snow-stone!
                    int t5GoldMuted = 0;
                    foreach (var r in ctrl.profiles[2].tierRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || r.transform.IsChildOf(t5)) continue;
                        string fullPath = r.name;
                        Transform pt = r.transform.parent;
                        while (pt != null && pt != ctrl.profiles[2].tierRoot.transform) { fullPath = pt.name + "/" + fullPath; pt = pt.parent; }
                        string fpLow = fullPath.ToLowerInvariant();
                        bool isUpperLeftSummit = (r.bounds.center.x < 755.5f && r.bounds.center.y > 419.0f)
                            || fpLow.Contains("v28_t5snowsummit") || fpLow.Contains("t5_j5_") || fpLow.Contains("t5_exitstairs") || fpLow.Contains("t5_exitgatedeck");
                        if (isUpperLeftSummit && !fpLow.Contains("pine") && !fpLow.Contains("needle") && !fpLow.Contains("tree") && !fpLow.Contains("glow") && !fpLow.Contains("flame") && !fpLow.Contains("vfx") && !fpLow.Contains("cloud") && t5StairMat != null)
                        {
                            var sm = r.sharedMaterials;
                            bool ch = false;
                            for (int mi = 0; mi < sm.Length; mi++)
                            {
                                if (sm[mi] == null) continue;
                                string mn = sm[mi].name.ToLowerInvariant();
                                if (mn.Contains("lantern") && mn.Contains("core")) continue;
                                if (mn.Contains("needle") || mn.Contains("bark") || mn.Contains("pine") || mn.Contains("trunk") || mn.Contains("cloud")) continue;
                                Material targetM = (fpLow.Contains("wall") || fpLow.Contains("rail") || fpLow.Contains("lantern") || fpLow.Contains("brazier") || fpLow.Contains("pav")) && t5WallMat != null ? t5WallMat : t5StairMat;
                                if (sm[mi] != targetM && sm[mi] != t5CliffMat && sm[mi] != t5FloorMat)
                                {
                                    sm[mi] = targetM;
                                    ch = true; t5GoldMuted++;
                                }
                            }
                            if (ch) { r.sharedMaterials = sm; EditorUtility.SetDirty(r); }
                        }
                    }
                    sb.AppendLine($"  T5 Unified {t5GoldMuted} upper-left V28_T5SnowSummit yellow slots -> frosted alpine snow-stone.");

                    // Motivated cozy warm amber lantern light centered directly inside the hanging octagonal lantern (visibly warms rafters & snowy flagstones in MACRO 5!)
                    var pavWarm = AddLocalLight(t5, "V38_T5_PavilionWarmLanternLight", LightType.Point, p + new Vector3(0.0f, 3.35f, 0.0f),
                        new Color(1.00f, 0.68f, 0.28f), 20f, 14f, true);
                    flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = pavWarm, baseIntensity = 20f, amplitude = 0.08f, speed = 3.2f, phase = 0.9f });

                    // V39 Rich Visibly Snowing Alpine Blizzard VFX (unmistakable drifting snowflakes across BOTH sky & dark right cliff!)
                    CreateAmbientVfx(t5, "V38_VFX_T5_AlpineSnowFlurries", a.vfxSnow, p + new Vector3(0f, 8.8f, 0f), new Vector3(30f, 6f, 30f),
                        rate: 240f, life: 5.5f, sizeMin: 0.08f, sizeMax: 0.22f, velMin: new Vector3(1.1f, -2.3f, -0.8f), velMax: new Vector3(2.3f, -1.2f, 0.4f),
                        colA: new Color(0.98f, 0.99f, 1.00f, 0.94f), colB: new Color(0.84f, 0.92f, 1.00f, 0.80f), noiseStr: 0.72f);
                    CreateAmbientVfx(t5, "V38_VFX_T5_MidgroundSnowCurtain", a.vfxSnow, p + new Vector3(-3.5f, 4.5f, -4.5f), new Vector3(16f, 7f, 14f),
                        rate: 145f, life: 4.8f, sizeMin: 0.07f, sizeMax: 0.18f, velMin: new Vector3(1.2f, -1.9f, -0.6f), velMax: new Vector3(2.2f, -1.0f, 0.3f),
                        colA: new Color(0.98f, 0.99f, 1.00f, 0.92f), colB: new Color(0.86f, 0.94f, 1.00f, 0.78f), noiseStr: 0.60f);
                    CreateAmbientVfx(t5, "V38_VFX_T5_FineIceDust", a.vfxSnow, p + new Vector3(0f, 3.2f, 0f), new Vector3(20f, 4f, 20f),
                        rate: 72f, life: 4.8f, sizeMin: 0.04f, sizeMax: 0.11f, velMin: new Vector3(1.6f, -0.7f, -0.5f), velMax: new Vector3(2.8f, 0.1f, 0.3f),
                        colA: new Color(0.94f, 0.98f, 1.00f, 0.84f), colB: new Color(0.76f, 0.88f, 1.00f, 0.64f), noiseStr: 0.55f);
                    CreateAmbientVfx(t5, "V38_VFX_T5_SpindriftMist", a.vfxCloudWisp, p + new Vector3(-2f, 0.8f, -2f), new Vector3(22f, 2.2f, 22f),
                        rate: 12f, life: 6.5f, sizeMin: 2.2f, sizeMax: 4.8f, velMin: new Vector3(1.2f, 0.05f, -0.4f), velMax: new Vector3(2.4f, 0.25f, 0.2f),
                        colA: new Color(0.88f, 0.94f, 1.00f, 0.24f), colB: new Color(0.76f, 0.86f, 0.98f, 0.14f), noiseStr: 0.40f);
                    CreateAmbientVfx(t5, "V38_VFX_T5_PavilionFrostSparkles", a.vfxSnow, p + new Vector3(-0.4f, 2.8f, -0.5f), new Vector3(5.5f, 2.5f, 5.5f),
                        rate: 16f, life: 4.2f, sizeMin: 0.025f, sizeMax: 0.065f, velMin: new Vector3(0.4f, -0.45f, -0.2f), velMax: new Vector3(1.0f, -0.15f, 0.2f),
                        colA: new Color(0.90f, 0.96f, 1.00f, 0.78f), colB: new Color(0.74f, 0.88f, 1.00f, 0.58f), noiseStr: 0.40f);
                    CreateAmbientVfx(t5, "V38_VFX_T5_AlpineAbyssClouds", a.vfxCloudWisp, p + new Vector3(-16f, -3.5f, 10f), new Vector3(32f, 4f, 28f),
                        rate: 8f, life: 8.5f, sizeMin: 3.5f, sizeMax: 7.0f, velMin: new Vector3(0.8f, 0.1f, -0.2f), velMax: new Vector3(1.8f, 0.3f, 0.2f),
                        colA: new Color(0.84f, 0.91f, 0.98f, 0.22f), colB: new Color(0.72f, 0.82f, 0.94f, 0.12f), noiseStr: 0.35f);
                }
            }

            // --- T6 Storm / Thunder Marsh (idx=3) ---
            {
                var t6 = ResetTierV38(3);
                if (byId.TryGetValue("T6_A03_BaguaPlatform", out var wa) || byId.TryGetValue("T6_A01_StormEntry", out wa))
                {
                    Vector3 p = wa.transform.position;
                    var thL = AddLocalLight(t6, "V38_T6_ThunderPillarArc_L", LightType.Point, p + new Vector3(-5.8f, 5.2f, 1.2f),
                        new Color(0.42f, 0.76f, 1.00f), 28f, 18f, true);
                    var thR = AddLocalLight(t6, "V38_T6_ThunderPillarArc_R", LightType.Point, p + new Vector3( 5.8f, 5.2f, 1.2f),
                        new Color(0.42f, 0.76f, 1.00f), 28f, 18f, false);
                    flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = thL, baseIntensity = 28f, amplitude = 0.28f, speed = 8.5f, phase = 0.2f });
                    flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = thR, baseIntensity = 28f, amplitude = 0.28f, speed = 7.9f, phase = 3.1f });

                    var wfLip = ctrl.profiles[3].tierRoot.transform.Find("T6_WaterfallSpillLip");
                    Vector3 sprayPos = wfLip != null ? (wfLip.position + Vector3.down * 4.5f) : (p + new Vector3(-9.5f, -0.4f, 6.0f));
                    var poolPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
                    poolPlane.name = "V38_T6_StormPlungePool";
                    poolPlane.transform.SetParent(t6, false);
                    poolPlane.transform.position = new Vector3(sprayPos.x, p.y - 0.12f, sprayPos.z);
                    poolPlane.transform.localScale = new Vector3(1.1f, 1f, 1.1f);
                    UnityEngine.Object.DestroyImmediate(poolPlane.GetComponent<Collider>());
                    var pr = poolPlane.GetComponent<Renderer>();
                    pr.sharedMaterial = a.waterStormBasin;
                    pr.shadowCastingMode = ShadowCastingMode.Off;

                    // FIX P0 (Shot 13): Cover strictly the 3.65m inner sunken Yin-Yang pool inside T6_BaguaArrayDisc with dark rain-rippled PhysicalWater_URP!
                    var baguaDisc = ctrl.profiles[3].tierRoot.transform.Find("T6_BaguaArrayDisc");
                    Vector3 bPos = baguaDisc != null ? new Vector3(baguaDisc.GetComponentInChildren<Renderer>().bounds.center.x, baguaDisc.GetComponentInChildren<Renderer>().bounds.max.y + 0.022f, baguaDisc.GetComponentInChildren<Renderer>().bounds.center.z)
                                                     : (p + new Vector3(0f, 0.04f, 0f));
                    float bDiam = 3.65f; // Exact inner sunken Yin-Yang pond diameter (leaves stone Bagua ring exposed!)
                    var baguaWater = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    baguaWater.name = "V38_T6_BaguaCenterWaterPool";
                    baguaWater.transform.SetParent(t6, false);
                    baguaWater.transform.position = bPos;
                    baguaWater.transform.localScale = new Vector3(bDiam, 0.012f, bDiam);
                    UnityEngine.Object.DestroyImmediate(baguaWater.GetComponent<Collider>());
                    var bwr = baguaWater.GetComponent<Renderer>();
                    bwr.sharedMaterial = a.waterStormBasin;
                    bwr.shadowCastingMode = ShadowCastingMode.Off;

                    // Anchor bottom-right abrupt T6 stair end into mountain cliff with sculpted retaining pier!
                    var t6WallMat  = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T6_StormWall.mat");
                    var t6CliffMat = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T6_StormCliff.mat");
                    PlaceHeroMesh(t6, a.t5CliffPier, "V38_T6_StairSupportPier", p + new Vector3(4.2f, -1.6f, -7.8f), 15f, new Vector3(0.92f, 0.95f, 0.92f),
                        slot => slot.ToLowerInvariant().Contains("cliff") ? t6CliffMat : t6WallMat);

                    // 5 Rich Layered T6 Storm VFX Emitters (Delicate thin translucent rain threads — ZERO thick bright rain-bar glitch!)
                    CreateAmbientVfx(t6, "V38_VFX_T6_StormRain", a.vfxRain, p + new Vector3(0f, 11f, 0f), new Vector3(28f, 2f, 28f),
                        rate: 280f, life: 1.25f, sizeMin: 0.009f, sizeMax: 0.020f, velMin: new Vector3(-2.4f, -15.5f, -1.2f), velMax: new Vector3(-1.0f, -12.0f, 0.2f),
                        colA: new Color(0.78f, 0.88f, 0.98f, 0.32f), colB: new Color(0.62f, 0.74f, 0.90f, 0.20f), noiseStr: 0.05f, stretched: true, stretchLen: 7.5f, stretchVel: 0.05f);
                    CreateAmbientVfx(t6, "V38_VFX_T6_WaterfallSpray", a.vfxSpray, sprayPos, new Vector3(6.5f, 2.8f, 6.5f),
                        rate: 32f, life: 4.5f, sizeMin: 2.0f, sizeMax: 4.8f, velMin: new Vector3(-0.7f, 0.7f, -0.7f), velMax: new Vector3(0.7f, 2.0f, 0.7f),
                        colA: new Color(0.84f, 0.92f, 0.98f, 0.46f), colB: new Color(0.72f, 0.84f, 0.94f, 0.22f), noiseStr: 0.50f);
                    CreateAmbientVfx(t6, "V38_VFX_T6_ThunderSparks", a.vfxGhostWisp, p + new Vector3(0f, 4.5f, 1.2f), new Vector3(14f, 5f, 8f),
                        rate: 20f, life: 1.8f, sizeMin: 0.09f, sizeMax: 0.22f, velMin: new Vector3(-0.9f, -0.2f, -0.9f), velMax: new Vector3(0.9f, 1.4f, 0.9f),
                        colA: new Color(0.55f, 0.88f, 1.00f, 0.95f), colB: new Color(0.82f, 0.95f, 1.00f, 0.85f), noiseStr: 1.25f);
                    CreateAmbientVfx(t6, "V38_VFX_T6_FloorRainSplashMist", a.vfxSpray, p + new Vector3(0f, 0.5f, 0f), new Vector3(18f, 0.8f, 18f),
                        rate: 14f, life: 4.2f, sizeMin: 1.4f, sizeMax: 3.0f, velMin: new Vector3(-0.6f, 0.15f, -0.4f), velMax: new Vector3(-0.1f, 0.45f, 0.2f),
                        colA: new Color(0.72f, 0.82f, 0.92f, 0.22f), colB: new Color(0.58f, 0.70f, 0.84f, 0.12f), noiseStr: 0.35f);
                    CreateAmbientVfx(t6, "V38_VFX_T6_StormCloudRibbons", a.vfxCloudWisp, p + new Vector3(8f, 2.5f, 12f), new Vector3(34f, 5f, 24f),
                        rate: 10f, life: 7.5f, sizeMin: 3.5f, sizeMax: 7.0f, velMin: new Vector3(-1.8f, 0.05f, -0.5f), velMax: new Vector3(-0.8f, 0.25f, 0.2f),
                        colA: new Color(0.54f, 0.64f, 0.76f, 0.26f), colB: new Color(0.40f, 0.50f, 0.64f, 0.14f), noiseStr: 0.40f);
                }
            }

            // --- T7 Moon Gate & Jade Pool Sanctuary (idx=4) ---
            {
                var t7 = ResetTierV38(4);
                if (byId.TryGetValue("Z7_A02_MoonScreen", out var wa))
                {
                    Vector3 p = wa.transform.position;
                    var t7Eco = ctrl.profiles[4].tierRoot.transform.Find("V37_3AEcology_T7");
                    if (t7Eco != null)
                    {
                        var colL = t7Eco.Find("V37_T7_ForecourtCollar_L");
                        if (colL) { colL.position = p + new Vector3(-7.4f, 0.0f, -7.8f); colL.localScale = Vector3.one * 0.72f; }
                        var fl1 = t7Eco.Find("V37_T7_ForecourtFlower_1");
                        if (fl1) { fl1.position = p + new Vector3(-7.3f, 0.0f, -7.6f); fl1.localScale = Vector3.one * 0.80f; }
                        var fl3 = t7Eco.Find("V37_T7_ForecourtFlower_3");
                        if (fl3) { fl3.position = p + new Vector3(-6.2f, 0.0f, -2.0f); fl3.localScale = Vector3.one * 0.76f; }
                        // FIX P1 (Shot 24): Remove rigid vertical green vine ladder V37_T7_MoonCliffVine_1!
                        var vine1 = t7Eco.Find("V37_T7_MoonCliffVine_1");
                        if (vine1) vine1.gameObject.SetActive(false);
                    }
                    var t7JadeMat = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T7_CeladonJade.mat");
                    var v37SoilMat = AssetDatabase.LoadAssetAtPath<Material>(V37Mats + "/M_V37_MossRockSoil_3A.mat");
                    Func<string, Material> curbRes = slot => slot.ToLowerInvariant().Contains("soil") ? v37SoilMat : t7JadeMat;
                    PlaceHeroMesh(t7, a.t7CurbCrevice, "V38_T7_CurbCrevice_1", p + new Vector3(-7.3f, 0.02f, -7.6f),  35f, Vector3.one * 1.15f, curbRes);
                    PlaceHeroMesh(t7, a.t7CurbCrevice, "V38_T7_CurbCrevice_2", p + new Vector3(-6.2f, 0.02f, -2.0f), 110f, Vector3.one * 1.05f, curbRes);
                    PlaceDecal(t7, "V38_Decal_T7_WallFootL", a.decalMoss, p + new Vector3(-5.2f, 0.15f, -1.2f), new Vector3(4.8f, 3.2f, 2.0f));
                    PlaceDecal(t7, "V38_Decal_T7_WallFootR", a.decalMoss, p + new Vector3( 5.2f, 0.15f, -1.2f), new Vector3(4.8f, 3.2f, 2.0f));
                    PlaceDecal(t7, "V38_Decal_T7_ArchFloor", a.decalMoss, p + new Vector3( 0.0f, 0.15f, -1.0f), new Vector3(4.2f, 3.6f, 2.0f));

                    // Fix pure-white unshaded CloudBridge & any floor-level white cloud polygons visible through Moon Gate archway in Shot 24!
                    var t7CloudBridge = ctrl.profiles[4].tierRoot.transform.Find("T7_JadeFloatingSanctuary_CloudBridge");
                    var t7FloorMat = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T7_JadeFloor.mat");
                    if (t7CloudBridge != null && t7FloorMat != null)
                        foreach (var r in t7CloudBridge.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = t7FloorMat;
                    int t7CloudLowered = 0;
                    foreach (var r in ctrl.profiles[4].tierRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || r.transform.IsChildOf(t7)) continue;
                        string rn = r.name.ToLowerInvariant();
                        if ((rn.Contains("cloud") || rn.Contains("mist") || rn.Contains("sea")) && !rn.Contains("bridge"))
                        {
                            Vector3 bc = r.bounds.center;
                            if (Mathf.Abs(bc.x - p.x) < 22f && bc.z > p.z - 2f && bc.z < p.z + 32f && r.bounds.max.y > p.y - 1.2f && r.bounds.min.y < p.y + 2.5f)
                            {
                                r.transform.position += Vector3.down * 2.4f;
                                EditorUtility.SetDirty(r.transform);
                                t7CloudLowered++;
                            }
                        }
                    }
                    sb.AppendLine($"  T7 Moon Gate arch horizon check: lowered {t7CloudLowered} bright floor-level cloud meshes clear of archway.");

                    var t7L = AddLocalLight(t7, "V38_T7_JadeLanternWarm", LightType.Point, p + new Vector3(5.6f, 2.8f, 8.2f),
                        new Color(1.00f, 0.78f, 0.46f), 16f, 16f, true);
                    flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = t7L, baseIntensity = 18f, amplitude = 0.08f, speed = 2.4f, phase = 1.4f });

                    if (byId.TryGetValue("Z7_A04_NineWellsTerrace", out var aWell))
                    {
                        var jp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        jp.name = "V38_T7_PhysicalJadePool";
                        jp.transform.SetParent(t7, false);
                        jp.transform.position = aWell.transform.position + new Vector3(0f, 0.035f, 0f);
                        jp.transform.localScale = new Vector3(4.2f, 0.025f, 4.2f);
                        UnityEngine.Object.DestroyImmediate(jp.GetComponent<Collider>());
                        var jpr = jp.GetComponent<Renderer>();
                        jpr.sharedMaterial = a.waterJadePool;
                        jpr.shadowCastingMode = ShadowCastingMode.Off;
                        // Carved 16-segment octagonal stone basin rim around the Jade Pool (kills flat disc edge visible through arch!)
                        for (int ri = 0; ri < 16; ri++)
                        {
                            float ang = ri * (Mathf.PI * 2f / 16f);
                            var rim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                            rim.name = $"V39_T7_JadePoolCurb_{ri}";
                            rim.transform.SetParent(t7, false);
                            rim.transform.position = aWell.transform.position + new Vector3(Mathf.Cos(ang) * 2.18f, 0.09f, Mathf.Sin(ang) * 2.18f);
                            rim.transform.rotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
                            rim.transform.localScale = new Vector3(0.32f, 0.20f, 0.92f);
                            UnityEngine.Object.DestroyImmediate(rim.GetComponent<Collider>());
                            rim.GetComponent<Renderer>().sharedMaterial = t7JadeMat ?? t7FloorMat;
                        }
                    }

                    // V39 FIX P0 (Shots 14 & 24 MACRO): Restore ALL 5 architectural material slots on T7_EntryMoonScreen_Z7A02 (dark glazed roof tiles + gilded finials + warm ivory-jade walls!)
                    var t7GlazedRoof = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T3_DarkRoofTile.mat")
                                    ?? AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V32_T3_ShrineRoofTile.mat");
                    var moonGateGo = ctrl.profiles[4].tierRoot.transform.Find("T7_EntryMoonScreen_Z7A02");
                    if (moonGateGo != null)
                    {
                        foreach (var r in moonGateGo.GetComponentsInChildren<MeshRenderer>(true))
                        {
                            var sm = r.sharedMaterials;
                            if (sm.Length >= 5)
                            {
                                sm[0] = t7JadeMat ?? sm[0];                 // M_T3_AG_JadeStone (warm ivory-jade masonry)
                                sm[1] = t7JadeMat ?? sm[1];                 // M_T3_AG_JadeRelief (carved relief panels & plinth)
                                sm[2] = t7GlazedRoof ?? sm[2];              // M_T3_AG_CeladonTile (dark glazed indigo-slate roof tiles!)
                                sm[3] = a.mT8Gold ?? sm[3];                 // M_T3_AG_AgedGold (gilded roof finials & ridge trim!)
                                sm[4] = a.mT2Wood ?? sm[4];                 // M_T3_AG_OrnamentAtlas (dark aged timber!)
                                if (sm.Length >= 6 && a.mPalaceWarmWindow != null) sm[5] = a.mPalaceWarmWindow;
                                r.sharedMaterials = sm;
                                EditorUtility.SetDirty(r);
                                sb.AppendLine($"  T7 Restored 5-slot architectural contrast on Moon Gate ({r.name}: ivory-jade + dark glazed tile roof + aged gold finials).");
                            }
                        }
                    }
                    int t7RoofDiff = 0;
                    if (t7GlazedRoof != null)
                    {
                        foreach (var r in ctrl.profiles[4].tierRoot.GetComponentsInChildren<Renderer>(true))
                        {
                            if (r == null || r.transform.IsChildOf(t7)) continue;
                            string rn = r.name.ToLowerInvariant();
                            if (rn.Contains("roof") || rn.Contains("eave") || rn.Contains("tile") || rn.Contains("canopy") || rn.Contains("cap"))
                            {
                                if (rn.Contains("baluster") || rn.Contains("rail")) continue;
                                var sm = r.sharedMaterials;
                                for (int mi = 0; mi < sm.Length; mi++) sm[mi] = t7GlazedRoof;
                                r.sharedMaterials = sm;
                                EditorUtility.SetDirty(r);
                                t7RoofDiff++;
                            }
                            else if ((rn.Contains("pillar") || rn.Contains("column") || rn.Contains("beam")) && a.mT2Wood != null)
                            {
                                var sm = r.sharedMaterials;
                                for (int mi = 0; mi < sm.Length; mi++) sm[mi] = a.mT2Wood;
                                r.sharedMaterials = sm;
                                EditorUtility.SetDirty(r);
                                t7RoofDiff++;
                            }
                        }
                        sb.AppendLine($"  T7 Material Contrast Pass: assigned glazed indigo-slate roof tiles & dark timber to {t7RoofDiff} roof/column meshes.");
                    }

                    // V38.8 FIX P0 (Shots 14 & 24 MACRO): Idempotently replace ALL legacy paper-card T7 peach trees (even if already hidden!) within 65m!
                    var barkMat = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PineTrunk4K.mat") ?? a.mT2Wood;
                    int peachReplaced = 0;
                    var peachReplacedRoots = new HashSet<Transform>();
                    foreach (var r in ctrl.profiles[4].tierRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || r.transform.IsChildOf(t7)) continue;
                        bool isPeachCard = false;
                        foreach (var m in r.sharedMaterials)
                            if (m != null && (m.name.Contains("PeachBlossom") || m.name.Contains("T7_Peach"))) isPeachCard = true;
                        if (!isPeachCard && !(r.name.Contains("Peach") && !r.name.Contains("Root") && !r.name.Contains("Petal"))) continue;
                        Transform treeRoot = r.transform;
                        while (treeRoot.parent != null && treeRoot.parent != ctrl.profiles[4].tierRoot.transform && !treeRoot.parent.name.StartsWith("V37_3AEcology"))
                            treeRoot = treeRoot.parent;
                        if (peachReplacedRoots.Contains(treeRoot)) continue;
                        Vector3 tp = r.transform.position;
                        if (r.bounds.size.magnitude > 0.1f) tp = new Vector3(r.bounds.center.x, r.bounds.min.y, r.bounds.center.z);
                        if (Vector3.Distance(tp, p) > 65f) continue;
                        peachReplacedRoots.Add(treeRoot);
                        treeRoot.gameObject.SetActive(false);
                        PlaceHeroMesh(t7, a.aaaT7PeachTree, $"V38_AAA_PeachTree_{peachReplaced}", tp + new Vector3(0f, -0.05f, 0f), 195f + peachReplaced * 52f, Vector3.one * 1.15f,
                            slot => slot.ToLowerInvariant().Contains("blossom") ? a.mPeachBlossomAAA : barkMat);
                        peachReplaced++;
                    }
                    sb.AppendLine($"  Replaced {peachReplaced} material/name-matched paper-card T7 peach trees with AAA Volumetric Peach Trees.");

                    // 5 Rich Layered T7 Moon Gate VFX Emitters
                    CreateAmbientVfx(t7, "V38_VFX_T7_FallingPeachPetals", a.vfxPeachPetal, p + new Vector3(-2f, 7.2f, -2f), new Vector3(24f, 3.5f, 22f),
                        rate: 30f, life: 7.2f, sizeMin: 0.08f, sizeMax: 0.19f, velMin: new Vector3(0.4f, -0.68f, -0.25f), velMax: new Vector3(1.1f, -0.28f, 0.35f),
                        colA: new Color(1.00f, 0.72f, 0.84f, 0.90f), colB: new Color(1.00f, 0.86f, 0.90f, 0.76f), noiseStr: 0.72f);
                    CreateAmbientVfx(t7, "V38_VFX_T7_JadeDawnMist", a.vfxCloudWisp, p + new Vector3(0f, 0.8f, 2f), new Vector3(22f, 2.0f, 22f),
                        rate: 8f, life: 8.0f, sizeMin: 2.6f, sizeMax: 5.2f, velMin: new Vector3(0.2f, 0.06f, -0.1f), velMax: new Vector3(0.6f, 0.18f, 0.2f),
                        colA: new Color(0.96f, 0.88f, 0.84f, 0.18f), colB: new Color(0.82f, 0.92f, 0.90f, 0.12f), noiseStr: 0.30f);
                    CreateAmbientVfx(t7, "V38_VFX_T7_GoldenDawnPollen", a.vfxSunMote, p + new Vector3(0f, 3.5f, -3f), new Vector3(20f, 5f, 20f),
                        rate: 20f, life: 5.8f, sizeMin: 0.05f, sizeMax: 0.13f, velMin: new Vector3(0.1f, -0.05f, -0.1f), velMax: new Vector3(0.4f, 0.18f, 0.2f),
                        colA: new Color(1.00f, 0.92f, 0.76f, 0.68f), colB: new Color(1.00f, 0.82f, 0.86f, 0.52f), noiseStr: 0.42f);
                    CreateAmbientVfx(t7, "V38_VFX_T7_CourtIncense", a.vfxSmoke, p + new Vector3(5.6f, 1.8f, 8.2f), new Vector3(1.8f, 0.6f, 1.8f),
                        rate: 7f, life: 5.5f, sizeMin: 0.6f, sizeMax: 1.5f, velMin: new Vector3(-0.08f, 0.32f, -0.08f), velMax: new Vector3(0.12f, 0.72f, 0.12f),
                        colA: new Color(0.94f, 0.90f, 0.86f, 0.24f), colB: new Color(0.86f, 0.88f, 0.90f, 0.12f), noiseStr: 0.35f);
                    CreateAmbientVfx(t7, "V38_VFX_T7_ArchSwirlPetals", a.vfxPeachPetal, p + new Vector3(0f, 3.0f, 0f), new Vector3(8f, 4f, 8f),
                        rate: 12f, life: 5.5f, sizeMin: 0.07f, sizeMax: 0.15f, velMin: new Vector3(0.2f, -0.35f, 0.1f), velMax: new Vector3(0.8f, 0.15f, 0.5f),
                        colA: new Color(1.00f, 0.68f, 0.80f, 0.88f), colB: new Color(1.00f, 0.84f, 0.88f, 0.72f), noiseStr: 0.80f);
                    // V38.5: Omit T7 DawnCrane to keep dawn sky clean.
                }
            }

            // --- T8 Vermilion Star Gallery (idx=5) ---
            {
                var t8 = ResetTierV38(5);
                if (byId.TryGetValue("T8_A02_OctagonHubP03", out var wa) || byId.TryGetValue("T8_A01_GalleryGate", out wa))
                {
                    Vector3 p = wa.transform.position;
                    // FIX P0 (Shot 16): Disable ALL scene-wide DecalProjectors near T8 viaduct AND unify ALL below-deck T8 viaduct wall faces to M_V18_T8_PlinthStone (100% kills brown mud patch!)
                    int t8DecalsFixed = 0, t8WallFixed = 0;
                    foreach (var dp in UnityEngine.Object.FindObjectsOfType<DecalProjector>(true))
                    {
                        if (dp == null || dp.transform.IsChildOf(t8)) continue;
                        if (dp.transform.position.x > 1882f && dp.transform.position.x < 1918f && dp.transform.position.y > 828f && dp.transform.position.y < 855f)
                        {
                            dp.gameObject.SetActive(false);
                            t8DecalsFixed++;
                        }
                    }
                    foreach (var r in ctrl.profiles[5].tierRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || r.transform.IsChildOf(t8)) continue;
                        if (r.bounds.center.x > 1888f && r.bounds.center.x < 1912f && r.bounds.max.y < 842.2f && r.bounds.min.y > 830.0f)
                        {
                            var sm = r.sharedMaterials;
                            bool ch = false;
                            for (int mi = 0; mi < sm.Length; mi++)
                                if (sm[mi] != null && sm[mi] != a.mT8Stone) { sm[mi] = a.mT8Stone; ch = true; t8WallFixed++; }
                            if (ch) { r.sharedMaterials = sm; EditorUtility.SetDirty(r); }
                        }
                    }
                    // Upgrade restored ornate wind-bell HeavenPillars on T8 to carved granite + gilded bronze!
                    UpgradeRingTowerMaterials(ctrl.profiles[5].tierRoot, a.mT8Stone, a.mT8Gold);
                    // V38.6/V38.7 FIX P0 (Shots 15-16): Replace ALL 4 crude red-box distant T8 palaces with solidified AAA Imperial Floating Palaces!
                    var t8RoofTex = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T8_TurquoiseTile.mat");
                    var t8WallTex = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T8_WeatheredLacquer.mat");
                    var t8RockTex = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T4_BasaltCliff.mat") ?? a.mT8Stone;
                    int t8PalReplaced = ReplaceDistantPalacesWithAAA(t8, ctrl.profiles[5].tierRoot, p, a,
                        new[] { "T8_FloatingCitadel_L", "T8_FloatingCitadel_R", "T8_DistantLingxiao_AheadL", "T8_DistantLingxiao_AheadR" },
                        t8RoofTex, t8WallTex, a.mT8Stone, t8RockTex);
                    sb.AppendLine($"  T8 Shot 15-16 AAA overhaul: disabled {t8DecalsFixed} decals, unified {t8WallFixed} under-deck wall mats, replaced {t8PalReplaced} palaces!");
                    // FIX P0 (Shot 16): Deactivate any lone untextured grey inverted spike/cone poking out below T8 viaduct!
                    int rogueCones = 0;
                    foreach (var r in ctrl.profiles[5].tierRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || r.transform.IsChildOf(t8)) continue;
                        if (r.bounds.min.y < 829.2f && Mathf.Abs(r.bounds.center.x - p.x) < 12f && r.bounds.size.x < 5.5f && r.bounds.size.z < 5.5f && !r.name.Contains("UnderWall"))
                        {
                            r.gameObject.SetActive(false);
                            rogueCones++;
                        }
                    }
                    sb.AppendLine($"  T8 Underside cleanup: deactivated {rogueCones} rogue underside cone/spike meshes.");

                    // V38.6 FIX P0 (Shots 15-16): Upgrade all 10 T8 piers to TRUE 3-Tier Carved Chinese DouGong Corbel Bracket Piers!
                    float[] zOffsets = { -28f, -14f, 0f, 14f, 28f };
                    var t8DarkTimber = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T4_CharredTimber.mat") ?? a.mT2Wood;
                    for (int bi = 0; bi < zOffsets.Length; bi++)
                    {
                        float bz = p.z + zOffsets[bi];
                        PlaceHeroMesh(t8, a.aaaT8DouGongPier != null ? a.aaaT8DouGongPier : a.t8ViaductPier, $"V38_AAA_T8_DouGongPier_L_{bi}", new Vector3(1895.65f, 841.65f, bz), 0f, Vector3.one,
                            slot => slot.ToLowerInvariant().Contains("dark") ? t8DarkTimber : (slot.ToLowerInvariant().Contains("timber") ? a.mT8Timber : a.mT8Stone));
                        PlaceHeroMesh(t8, a.aaaT8DouGongPier != null ? a.aaaT8DouGongPier : a.t8ViaductPier, $"V38_AAA_T8_DouGongPier_R_{bi}", new Vector3(1904.35f, 841.65f, bz), 180f, Vector3.one,
                            slot => slot.ToLowerInvariant().Contains("dark") ? t8DarkTimber : (slot.ToLowerInvariant().Contains("timber") ? a.mT8Timber : a.mT8Stone));
                    }
                    // Warm Sunset Rim Wash illuminating the carved stone viaduct piers & recessed corbels in Shot 16!
                    AddLocalLight(t8, "V38_T8_UndersideSunsetWash_0", LightType.Point, new Vector3(1890.5f, 836.5f, p.z - 6f), new Color(1.00f, 0.72f, 0.42f), 20f, 20f, false);
                    AddLocalLight(t8, "V38_T8_UndersideSunsetWash_1", LightType.Point, new Vector3(1890.5f, 836.5f, p.z + 10f), new Color(1.00f, 0.72f, 0.42f), 20f, 20f, false);

                    float[] lZ = { -22f, -11f, 0f, 11f, 22f };
                    for (int li = 0; li < lZ.Length; li++)
                    {
                        bool castSh = (li == 2); // Keep shadow atlas razor-sharp (<=1-2 casters per tier!)
                        var gl = AddLocalLight(t8, $"V38_T8_GalleryLanternPool_{li}", LightType.Point, new Vector3(p.x, p.y + 3.45f, p.z + lZ[li]),
                            new Color(1.00f, 0.66f, 0.26f), 24f, 16f, castSh);
                        flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = gl, baseIntensity = 24f, amplitude = 0.08f, speed = 3.0f + li * 0.3f, phase = li * 1.1f });
                    }
                    // 5 Rich Layered T8 Gallery VFX Emitters
                    CreateAmbientVfx(t8, "V38_VFX_T8_IncenseSmoke", a.vfxSmoke, p + new Vector3(0f, 1.4f, -4f), new Vector3(5f, 0.6f, 26f),
                        rate: 14f, life: 6.2f, sizeMin: 0.7f, sizeMax: 1.8f, velMin: new Vector3(-0.15f, 0.35f, -0.15f), velMax: new Vector3(0.25f, 0.85f, 0.15f),
                        colA: new Color(0.95f, 0.86f, 0.74f, 0.28f), colB: new Color(0.84f, 0.76f, 0.70f, 0.14f), noiseStr: 0.45f);
                    CreateAmbientVfx(t8, "V38_VFX_T8_GoldenGalleryMotes", a.vfxSunMote, p + new Vector3(0f, 2.8f, 0f), new Vector3(10f, 4.5f, 38f),
                        rate: 28f, life: 5.8f, sizeMin: 0.05f, sizeMax: 0.14f, velMin: new Vector3(-0.2f, -0.08f, -0.2f), velMax: new Vector3(0.35f, 0.22f, 0.25f),
                        colA: new Color(1.00f, 0.82f, 0.48f, 0.80f), colB: new Color(1.00f, 0.94f, 0.74f, 0.62f), noiseStr: 0.40f);
                    CreateAmbientVfx(t8, "V38_VFX_T8_LanternSparks", a.vfxDuskEmber, p + new Vector3(0f, 3.2f, 0f), new Vector3(6f, 1.5f, 34f),
                        rate: 16f, life: 4.0f, sizeMin: 0.05f, sizeMax: 0.13f, velMin: new Vector3(-0.15f, 0.2f, -0.15f), velMax: new Vector3(0.25f, 0.6f, 0.15f),
                        colA: new Color(1.00f, 0.74f, 0.26f, 0.88f), colB: new Color(1.00f, 0.48f, 0.14f, 0.72f), noiseStr: 0.45f);
                    CreateAmbientVfx(t8, "V38_VFX_T8_UndersideCloudDrift", a.vfxCloudWisp, p + new Vector3(-12f, -5.5f, -4f), new Vector3(24f, 5f, 40f),
                        rate: 9f, life: 8.0f, sizeMin: 3.0f, sizeMax: 6.2f, velMin: new Vector3(0.5f, 0.08f, -0.2f), velMax: new Vector3(1.2f, 0.25f, 0.2f),
                        colA: new Color(0.96f, 0.76f, 0.58f, 0.22f), colB: new Color(0.78f, 0.60f, 0.62f, 0.12f), noiseStr: 0.35f);
                    CreateAmbientVfx(t8, "V38_VFX_T8_DriftingCrimsonLeaves", a.vfxPeachPetal, p + new Vector3(0f, 5.5f, 0f), new Vector3(16f, 2.5f, 32f),
                        rate: 12f, life: 6.5f, sizeMin: 0.08f, sizeMax: 0.18f, velMin: new Vector3(0.3f, -0.55f, -0.2f), velMax: new Vector3(0.9f, -0.22f, 0.3f),
                        colA: new Color(0.86f, 0.26f, 0.14f, 0.86f), colB: new Color(0.96f, 0.52f, 0.18f, 0.78f), noiseStr: 0.65f);
                }
            }

            // --- T9 Changhe Twin Que Imperial Dusk Final Boss Arena (idx=6) ---
            {
                var t9 = ResetTierV38(6);
                if (byId.TryGetValue("T9_A04_BossArena", out var wa))
                {
                    Vector3 p = wa.transform.position;
                    // Ground Contact Shadow Quads directly under Julingshen's wide-stance left/right boots + center shadow + Heroic Sunset Rim!
                    PlaceDecal(t9, "V38_Decal_T9_JulingshenContactShadow", a.decalContactShadow, p + Vector3.up * 0.10f, new Vector3(3.4f, 3.4f, 1.8f), 0.96f);
                    PlaceContactShadowQuad(t9, "V38_Quad_T9_JulingshenBootL", a.matContactShadowQuad, p + new Vector3(-0.72f, 0.016f, -0.35f), 1.05f);
                    PlaceContactShadowQuad(t9, "V38_Quad_T9_JulingshenBootR", a.matContactShadowQuad, p + new Vector3( 0.72f, 0.016f,  0.35f), 1.05f);
                    PlaceContactShadowQuad(t9, "V38_Quad_T9_JulingshenCenter", a.matContactShadowQuad, p + new Vector3( 0.00f, 0.014f,  0.00f), 1.75f);
                    AddLocalLight(t9, "V38_T9_BossGoldenRimSpot", LightType.Spot, p + new Vector3(4.2f, 6.2f, 5.5f),
                        new Color(1.00f, 0.76f, 0.36f), 42f, 22f, false, 44f, p + Vector3.up * 2.4f);

                    // V38.6 FIX P0 (Shots 17-18): Replace ALL 5 crude red-box/white-triangle distant T9 palaces with AAA Multi-Tier Blender 5.3 Imperial Floating Palaces!
                    var t9RoofTex = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T9_QueGoldRoof.mat");
                    var t9WallTex = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T9_QueWall.mat");
                    var t9PodTex  = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T9_CarvedRail.mat") ?? a.mT8Stone;
                    var t9RockTex = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T9_SummitCliff.mat") ?? a.mT8Stone;
                    int t9PalReplaced = ReplaceDistantPalacesWithAAA(t9, ctrl.profiles[6].tierRoot, p, a,
                        new[] { "T9_FrontSideCitadel_L", "T9_FrontSideCitadel_R", "T9_RearFloatingPalace_L", "T9_RearFloatingPalace_R", "T9_DistantLingxiaoMegaPalace" },
                        t9RoofTex, t9WallTex, t9PodTex, t9RockTex);
                    UpgradeRingTowerMaterials(ctrl.profiles[6].tierRoot, t9PodTex, a.mT8Gold);
                    // V39.3 FIX (Shots 17-18): Position restored sculpted gilded Wind-Bell HeavenPillars cleanly flanking Imperial Palace in open sky, 100% clear of Julingshen's plume & axe!
                    foreach (var tr in ctrl.profiles[6].tierRoot.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr == null) continue;
                        if (tr.name == "T9_FrontHeavenPillar_L")
                        {
                            tr.localPosition = new Vector3(-78f, tr.localPosition.y, tr.localPosition.z);
                            EditorUtility.SetDirty(tr);
                        }
                        else if (tr.name == "T9_FrontHeavenPillar_R")
                        {
                            tr.localPosition = new Vector3(98f, tr.localPosition.y, tr.localPosition.z);
                            EditorUtility.SetDirty(tr);
                        }
                        else if (tr.name == "T9_RearHeavenPillar_R")
                        {
                            tr.localPosition = new Vector3(58f, tr.localPosition.y, tr.localPosition.z);
                            EditorUtility.SetDirty(tr);
                        }
                    }
                    sb.AppendLine($"  T9 Restored gilded Wind-Bell HeavenPillars & framed cleanly clear of Julingshen helmet!");
                    sb.AppendLine($"  T9 Shot 17-18 AAA overhaul: replaced {t9PalReplaced} crude red-box palaces with AAA Imperial Floating Palaces!");

                    // V38.4: Omitted stiff V38_T9_ImperialWarBanner_* slabs per Blind Critic R3 for cleaner architectural framing!

                    var t9L1 = AddLocalLight(t9, "V38_T9_OverlookLampLight_L", LightType.Point, new Vector3(2276.2f, 931.6f, 37.8f),
                        new Color(1.00f, 0.62f, 0.20f), 34f, 18f, true);
                    var t9L2 = AddLocalLight(t9, "V38_T9_OverlookLampLight_R", LightType.Point, new Vector3(2283.8f, 931.6f, 37.8f),
                        new Color(1.00f, 0.62f, 0.20f), 34f, 18f, false);
                    var t9L3 = AddLocalLight(t9, "V38_T9_QueTowerGlow_L", LightType.Point, new Vector3(2273.5f, 932.2f, 18.0f),
                        new Color(1.00f, 0.56f, 0.18f), 26f, 20f, false);
                    var t9L4 = AddLocalLight(t9, "V38_T9_QueTowerGlow_R", LightType.Point, new Vector3(2286.5f, 932.2f, 18.0f),
                        new Color(1.00f, 0.56f, 0.18f), 26f, 20f, false);
                    flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = t9L1, baseIntensity = 34f, amplitude = 0.12f, speed = 3.8f, phase = 0.3f });
                    flickers.Add(new V38AmbientWorldLife.FlickerLightEntry { target = t9L2, baseIntensity = 34f, amplitude = 0.12f, speed = 4.1f, phase = 1.7f });

                    // Enhance ONLY legacy non-V38 distant structures (NEVER overwrite V38_AAA palace warm windows or gold ridges!)
                    int t9PalaceUpdated = 0;
                    foreach (var r in ctrl.profiles[6].tierRoot.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r == null || r.transform.IsChildOf(t9)) continue;
                        float dist = Vector3.Distance(r.bounds.center, p);
                        if (dist < 42f) continue;
                        string rn = r.name.ToLowerInvariant();
                        if (!rn.Contains("palace") && !rn.Contains("hall") && !rn.Contains("tower") && !rn.Contains("que") && !rn.Contains("pagoda") && !rn.Contains("roof") && !rn.Contains("gate")) continue;
                        foreach (var m in r.sharedMaterials)
                        {
                            if (m == null) continue;
                            if (m.HasProperty("_EmissionColor"))
                            {
                                m.EnableKeyword("_EMISSION");
                                m.SetColor("_EmissionColor", new Color(0.20f, 0.11f, 0.04f, 1f));
                                EditorUtility.SetDirty(m);
                                t9PalaceUpdated++;
                            }
                            else if (m.HasProperty("_MetalBoost"))
                            {
                                m.SetFloat("_MetalBoost", 0.38f);
                                m.SetFloat("_SHFloor", 0.24f);
                                EditorUtility.SetDirty(m);
                                t9PalaceUpdated++;
                            }
                        }
                    }
                    sb.AppendLine($"  Enhanced T9 distant imperial palaces sunset rim contrast (mats={t9PalaceUpdated}).");

                    PlaceDecal(t9, "V38_Decal_T9_LampBaseL", a.decalScorch, new Vector3(2276.2f, 929.4f, 37.8f), new Vector3(3.2f, 3.2f, 1.8f));
                    PlaceDecal(t9, "V38_Decal_T9_LampBaseR", a.decalScorch, new Vector3(2283.8f, 929.4f, 37.8f), new Vector3(3.2f, 3.2f, 1.8f));

                    // 5 Rich Layered T9 Imperial Dusk Finale VFX Emitters
                    CreateAmbientVfx(t9, "V38_VFX_T9_ImperialDuskEmbers", a.vfxDuskEmber, p + new Vector3(0f, 1.6f, 0f), new Vector3(28f, 4f, 26f),
                        rate: 32f, life: 5.2f, sizeMin: 0.07f, sizeMax: 0.20f, velMin: new Vector3(0.55f, 0.35f, -0.35f), velMax: new Vector3(1.55f, 1.15f, 0.35f),
                        colA: new Color(1.00f, 0.78f, 0.32f, 0.94f), colB: new Color(1.00f, 0.44f, 0.14f, 0.82f), noiseStr: 0.65f);
                    CreateAmbientVfx(t9, "V38_VFX_T9_LotusLampFlame_L", a.vfxFlame, new Vector3(2276.2f, 930.55f, 37.8f), new Vector3(0.36f, 0.20f, 0.36f),
                        rate: 14f, life: 1.05f, sizeMin: 0.32f, sizeMax: 0.68f, velMin: new Vector3(-0.08f, 0.48f, -0.08f), velMax: new Vector3(0.14f, 0.92f, 0.08f),
                        colA: new Color(1.00f, 0.76f, 0.28f, 0.90f), colB: new Color(0.96f, 0.34f, 0.08f, 0.74f), noiseStr: 0.24f);
                    CreateAmbientVfx(t9, "V38_VFX_T9_LotusLampFlame_R", a.vfxFlame, new Vector3(2283.8f, 930.55f, 37.8f), new Vector3(0.36f, 0.20f, 0.36f),
                        rate: 14f, life: 1.05f, sizeMin: 0.32f, sizeMax: 0.68f, velMin: new Vector3(-0.08f, 0.48f, -0.08f), velMax: new Vector3(0.14f, 0.92f, 0.08f),
                        colA: new Color(1.00f, 0.76f, 0.28f, 0.90f), colB: new Color(0.96f, 0.34f, 0.08f, 0.74f), noiseStr: 0.24f);
                    CreateAmbientVfx(t9, "V38_VFX_T9_SummitCloudWisps", a.vfxCloudWisp, p + new Vector3(0f, 0.4f, 8f), new Vector3(34f, 2.5f, 16f),
                        rate: 9f, life: 7.5f, sizeMin: 2.8f, sizeMax: 5.8f, velMin: new Vector3(0.8f, 0.10f, -0.2f), velMax: new Vector3(1.6f, 0.28f, 0.2f),
                        colA: new Color(1.00f, 0.76f, 0.52f, 0.20f), colB: new Color(0.82f, 0.56f, 0.56f, 0.12f), noiseStr: 0.35f);
                    CreateAmbientVfx(t9, "V38_VFX_T9_GildedDuskMotes", a.vfxSunMote, p + new Vector3(0f, 3.2f, -2f), new Vector3(24f, 5f, 24f),
                        rate: 22f, life: 5.6f, sizeMin: 0.05f, sizeMax: 0.14f, velMin: new Vector3(0.3f, 0.0f, -0.2f), velMax: new Vector3(0.9f, 0.25f, 0.2f),
                        colA: new Color(1.00f, 0.86f, 0.54f, 0.76f), colB: new Color(1.00f, 0.70f, 0.40f, 0.58f), noiseStr: 0.45f);
                    // V38.5: Omit T9 DuskCrane (eliminates white sky smudge in Shots 17-18!)
                }
            }

            // Act 3 LOD & Shadow Governance: expand LODGroup coverage across T3-T9 (>70% target for RTX 4050)!
            int a3Lods = 0, a3ShOff = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (mr == null) continue;
                float md = Mathf.Max(mr.bounds.size.x, Mathf.Max(mr.bounds.size.y, mr.bounds.size.z));
                string n = mr.name.ToLowerInvariant();
                bool isSmallProp = md < 3.2f && !n.Contains("floor") && !n.Contains("stair") && !n.Contains("bridge") && !n.Contains("wall") && !n.Contains("palace") && !n.Contains("pavilion") && !n.Contains("water") && !n.Contains("pool");
                if (md < 1.15f && isSmallProp && mr.shadowCastingMode != ShadowCastingMode.Off)
                {
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    a3ShOff++;
                }
                if (mr.GetComponentInParent<LODGroup>() != null) continue;
                if (isSmallProp)
                {
                    var lg = mr.gameObject.AddComponent<LODGroup>();
                    lg.SetLODs(new[] { new LOD(md < 1.2f ? 0.032f : 0.016f, mr.GetComponentsInChildren<Renderer>(false)) });
                    lg.RecalculateBounds();
                    a3Lods++;
                    if (a3Lods >= 950) break;
                }
            }
            sb.AppendLine($"  Act 3 Perf Governance: shadowOff={a3ShOff}, added {a3Lods} LODGroups across T3-T9 props.");

            worldLife.flickerLights = flickers.ToArray();
            worldLife.soaringCranes = cranes.ToArray();

            // 2. Rebake & Custom-Bind ALL 7 Act 3 Per-Tier HDR Reflection Probes (512px on T6 Wet Storm Court & T9 Puddle Arena!)
            string[][] tierAnchors =
            {
                new[] { "Z3_A02_ElderShrine", "Z3_A01_RootEntry" },
                new[] { "T4_A03_BeaconPlinth", "T4_A01_BasaltEntry" },
                new[] { "T5_A02_ShelterPavilion", "T5_A01_SnowEntry" },
                new[] { "T6_A03_BaguaPlatform", "T6_A01_StormEntry" },
                new[] { "Z7_A02_MoonScreen", "Z7_A01_JadeEntry" },
                new[] { "T8_A02_OctagonHubP03", "T8_A01_GalleryGate" },
                new[] { "T9_A04_BossArena", "T9_A03_TwinQueArena" }
            };
            for (int i = 0; i < ctrl.profiles.Length; i++)
            {
                var prof = ctrl.profiles[i];
                if (prof?.tierRoot == null) continue;
                var oldRig = prof.tierRoot.transform.Find("V36_PhysicalLightRig_" + prof.tierId);
                if (oldRig != null) UnityEngine.Object.DestroyImmediate(oldRig.gameObject);

                for (int j = 0; j < ctrl.profiles.Length; j++)
                    if (ctrl.profiles[j]?.tierRoot != null)
                        ctrl.profiles[j].tierRoot.SetActive(j == i);

                ctrl.ApplyProfileImmediate(i);
                DynamicGI.UpdateEnvironment();

                Vector3 probePos = prof.tierRoot.transform.position + Vector3.up * 3.2f;
                if (i < tierAnchors.Length)
                {
                    foreach (var aid in tierAnchors[i])
                    {
                        if (byId.TryGetValue(aid, out var wa))
                        {
                            probePos = wa.transform.position + Vector3.up * (i == 6 ? 2.6f : 3.2f);
                            break;
                        }
                    }
                }
                var rig = new GameObject("V36_PhysicalLightRig_" + prof.tierId);
                rig.transform.SetParent(prof.tierRoot.transform, false);
                int res = (i == 6 || i == 3) ? 512 : 256;
                Vector3 box = (i == 6) ? new Vector3(135f, 50f, 135f) : new Vector3(96f, 44f, 96f);
                CreateAndBakeProbe(rig.transform, $"V36_Probe_A3_{prof.tierId}", probePos, box, res, $"V36_A3_{prof.tierId}.exr", sb, (i == 6 ? 1.25f : 1.12f), 600f, false);
                AddLightProbeCluster(rig.transform, $"V36_LightProbes_{prof.tierId}", new[] { probePos - Vector3.up * 2.4f }, 8.0f, 5.0f);
            }

            // Restore all tier roots active & bake tight per-tier Unity Occlusion Culling across T3-T9 (avoids voxelizing empty sky between floating tiers!)
            var a3Areas = new List<Bounds>();
            for (int j = 0; j < ctrl.profiles.Length; j++)
            {
                if (ctrl.profiles[j]?.tierRoot != null)
                {
                    ctrl.profiles[j].tierRoot.SetActive(true);
                    Vector3 tc = ctrl.profiles[j].tierRoot.transform.position + Vector3.up * 8f;
                    if (j < tierAnchors.Length)
                    {
                        foreach (var aid in tierAnchors[j])
                            if (byId.TryGetValue(aid, out var waA)) { tc = waA.transform.position + Vector3.up * 5f; break; }
                    }
                    a3Areas.Add(new Bounds(tc, new Vector3(96f, 44f, 96f)));
                }
            }
            BakeSceneOcclusionCulling(lifeRoot.transform, "Act3_T3_to_T9", a3Areas.ToArray(), sb);
            ctrl.ApplyProfileImmediate(0);

            EditorSceneManager.SaveScene(scene);
            sb.AppendLine("  Act 3 saved cleanly.");
        }

        // =========================================================================
        // SHARED CLEAN BUILDER HELPERS
        // =========================================================================
        static void SetGlobalVolumePriority(float prio, StringBuilder sb)
        {
            int cnt = 0;
            foreach (var v in UnityEngine.Object.FindObjectsOfType<Volume>(true))
            {
                if (!v || !v.isGlobal) continue;
                v.priority = prio;
                v.weight = 1f;
                EditorUtility.SetDirty(v);
                cnt++;
            }
            sb.AppendLine($"  Locked Global Volume priority={prio} (count={cnt}).");
        }

        static GameObject PlaceHeroMesh(Transform parent, GameObject fbx, string name, Vector3 pos, float yawDeg, Vector3 scale, Func<string, Material> matRes)
        {
            if (fbx == null) return null;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f) * inst.transform.rotation;
            inst.transform.localScale = Vector3.Scale(inst.transform.localScale, scale);
            inst.isStatic = true;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var sm = r.sharedMaterials;
                var om = new Material[sm.Length];
                for (int i = 0; i < sm.Length; i++)
                    om[i] = matRes(sm[i] != null ? sm[i].name : "") ?? sm[i];
                r.sharedMaterials = om;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
            return inst;
        }

        static void AddSoaringCranePair(Transform parent, V38Assets a, string prefix, Vector3 center, float radius, float angSpeed, List<V38AmbientWorldLife.SoaringCraneEntry> list)
        {
            if (a.crane == null) return;
            for (int k = 0; k < 2; k++)
            {
                var cGo = PlaceHeroMesh(parent, a.crane, $"{prefix}_{k}", center + new Vector3(radius * (k == 0 ? 1f : -0.8f), k * 2.4f, k * 4.5f),
                    k * 180f, Vector3.one * (1.35f - k * 0.18f),
                    slot => slot.ToLowerInvariant().Contains("ink") ? a.mCraneInk : a.mCraneWhite);
                if (cGo != null)
                {
                    cGo.isStatic = false;
                    foreach (var r in cGo.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
                    list.Add(new V38AmbientWorldLife.SoaringCraneEntry
                    {
                        crane = cGo.transform,
                        orbitCenter = center + Vector3.up * (k * 2.8f),
                        orbitRadius = radius + k * 5.5f,
                        angularSpeed = angSpeed * (k == 0 ? 1f : 0.88f),
                        verticalBob = 1.6f,
                        phase = k * 2.4f
                    });
                }
            }
        }

        static Light AddLocalLight(Transform parent, string name, LightType type, Vector3 pos, Color col, float intensity, float range, bool castShadows, float spotAngle = 60f, Vector3? lookAt = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            if (lookAt.HasValue) go.transform.LookAt(lookAt.Value);
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = spotAngle;
            l.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
            l.shadowStrength = 0.78f;
            l.shadowBias = 0.05f;
            l.shadowNormalBias = 0.35f;
            return l;
        }

        static void PlaceDecal(Transform parent, string name, Material mat, Vector3 pos, Vector3 size, float fadeFactor = 0.72f)
        {
            if (mat == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            var dp = go.AddComponent<DecalProjector>();
            dp.material = mat;
            dp.size = size;
            dp.fadeFactor = fadeFactor;
            dp.drawDistance = 85f;
        }

        static void PlaceContactShadowQuad(Transform parent, string name, Material mat, Vector3 pos, float radiusXZ)
        {
            if (mat == null) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(radiusXZ * 2f, radiusXZ * 2f, 1f);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static int UpgradeDistantPalaceMaterials(GameObject tierRoot, Vector3 arenaCenter, Material roofMat, Material wallMat)
        {
            if (tierRoot == null || (roofMat == null && wallMat == null)) return 0;
            int updated = 0;
            foreach (var r in tierRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (Vector3.Distance(r.bounds.center, arenaCenter) < 34f) continue;
                string path = r.name.ToLowerInvariant();
                Transform pt = r.transform.parent;
                while (pt != null && pt != tierRoot.transform) { path = pt.name.ToLowerInvariant() + "/" + path; pt = pt.parent; }
                if (!path.Contains("palace") && !path.Contains("citadel") && !path.Contains("lingxiao")) continue;
                if (path.Contains("cloud") || path.Contains("collar") || path.Contains("rock") || path.Contains("cliff") || path.Contains("isle")) continue;

                var sm = r.sharedMaterials;
                bool ch = false;
                for (int i = 0; i < sm.Length; i++)
                {
                    var m = sm[i];
                    if (m == null) continue;
                    string mn = m.name.ToLowerInvariant();
                    Color c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.gray);
                    bool isWhiteOrGreyRoof = path.Contains("roof") || path.Contains("eave") || path.Contains("cap") || mn.Contains("roof") || (c.r > 0.62f && c.g > 0.62f && c.b > 0.62f);
                    bool isPlainRedWall = path.Contains("wall") || path.Contains("body") || path.Contains("hall") || path.Contains("tower") || (c.r > 0.40f && c.r > c.g * 1.45f && c.r > c.b * 1.45f);
                    if (isWhiteOrGreyRoof && roofMat != null && m != roofMat) { sm[i] = roofMat; ch = true; updated++; }
                    else if (isPlainRedWall && wallMat != null && m != wallMat) { sm[i] = wallMat; ch = true; updated++; }
                }
                if (ch) { r.sharedMaterials = sm; EditorUtility.SetDirty(r); }
            }
            return updated;
        }

        static Bounds ComputeHierarchyBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            bool init = false;
            Bounds b = default;
            foreach (var r in rs)
            {
                if (r == null || r.name.IndexOf("Cloud", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static int ReplaceDistantPalacesWithAAA(
            Transform parent, GameObject tierRoot, Vector3 arenaCenter, V38Assets a,
            string[] palaceNames, Material roofMat, Material wallMat, Material podiumMat, Material rockMat)
        {
            if (tierRoot == null || a.aaaPalace == null) return 0;
            int count = 0;
            var darkTimber = AssetDatabase.LoadAssetAtPath<Material>(T39Mats + "/M_V18_T4_CharredTimber.mat") ?? a.mT2Wood;
            foreach (string pn in palaceNames)
            {
                var tr = tierRoot.transform.Find(pn);
                if (tr == null) continue;
                Bounds b = ComputeHierarchyBounds(tr.gameObject);
                if (b.size.magnitude < 1f) continue;
                // Disable old primitive box/white-triangle renderers while keeping any separate CloudCollar sibling objects intact!
                foreach (var r in tr.GetComponentsInChildren<Renderer>(true))
                {
                    if (r != null && r.name.IndexOf("Cloud", StringComparison.OrdinalIgnoreCase) < 0)
                        r.enabled = false;
                }
                Vector3 toArena = arenaCenter - b.center;
                toArena.y = 0f;
                float yaw = toArena.sqrMagnitude > 1f ? Mathf.Atan2(toArena.x, toArena.z) * Mathf.Rad2Deg : 0f;
                float sc = Mathf.Clamp(Mathf.Max(b.size.x, b.size.z) / 24.5f, 0.85f, 3.10f);
                float baseY = b.min.y + b.size.y * 0.42f;
                PlaceHeroMesh(parent, a.aaaPalace, "V38_AAA_" + pn, new Vector3(b.center.x, baseY, b.center.z), yaw, Vector3.one * sc, slot =>
                {
                    string sl = slot.ToLowerInvariant();
                    if (sl.Contains("window")) return a.mPalaceWarmWindow;
                    if (sl.Contains("gold"))   return a.mT8Gold;
                    if (sl.Contains("roof"))   return roofMat ?? a.mT8Timber;
                    if (sl.Contains("wall"))   return wallMat ?? a.mT8Timber;
                    if (sl.Contains("timber")) return darkTimber;
                    if (sl.Contains("podium") || sl.Contains("stone")) return podiumMat ?? a.mT8Stone;
                    if (sl.Contains("rock"))   return rockMat ?? a.mT8Stone;
                    return a.mT8Stone;
                });
                count++;
            }
            return count;
        }

        static void UpgradeRingTowerMaterials(GameObject tierRoot, Material stoneMat, Material goldMat)
        {
            if (tierRoot == null) return;
            // V39 FIX (Shots 15, 17, 18): Re-enable freshly sculpted V27_3A_CelestialSkyPillar (fluted imperial granite + smooth gilded-bronze wind-bell halo rings)!
            foreach (var r in tierRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                Transform pt = r.transform;
                string pPath = "";
                while (pt != null && pt != tierRoot.transform) { pPath = pt.name.ToLowerInvariant() + "/" + pPath; pt = pt.parent; }
                if (pPath.Contains("heavenpillar") || pPath.Contains("ringtower") || pPath.Contains("celestialpillar"))
                {
                    r.enabled = true;
                    var sm = r.sharedMaterials;
                    for (int i = 0; i < sm.Length; i++)
                    {
                        string mn = sm[i] != null ? sm[i].name.ToLowerInvariant() : "";
                        bool isMetal = (i == 1) || mn.Contains("bronze") || mn.Contains("gold") || mn.Contains("ring") || mn.Contains("bell");
                        sm[i] = isMetal ? (goldMat ?? sm[i]) : (stoneMat ?? sm[i]);
                    }
                    r.sharedMaterials = sm;
                    EditorUtility.SetDirty(r);
                }
            }
        }

        static void CleanAct1S3SlantedStairSlabs(Transform parent, Material stoneMat, StringBuilder sb)
        {
            // Surgically inspect & strip corrupted 45-deg slanted dark stair slabs inside Railing_Basalt (熔火玄铁基座) in S3 corridor
            // while logging all renderers intersecting the Shot 02 right-stair volume for 100% transparency!
            Bounds s3Box = new Bounds(new Vector3(5.0f, -31.2f, -118.2f), new Vector3(11.0f, 5.5f, 6.2f));
            int strippedTotal = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
            {
                if (mr == null || mr.transform.IsChildOf(parent)) continue;
                if (mr.bounds.Intersects(s3Box) && mr.name != "石阶")
                    sb.AppendLine($"  [V39 S3 StairCheck] {mr.name} bounds={mr.bounds.center:F1}/{mr.bounds.size:F1}");

                if (!mr.name.Contains("熔火玄铁基座") && !mr.name.Contains("寒渊覆霜断石桩") && !mr.name.Contains("阶下天然断岩")) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Mesh src = mf.sharedMesh;
                if (!src.isReadable) continue;

                var verts = src.vertices;
                var l2w = mr.transform.localToWorldMatrix;
                int subCnt = src.subMeshCount;
                bool modified = false;
                var newSubs = new List<int[]>();
                int removedTris = 0;
                for (int si = 0; si < subCnt; si++)
                {
                    var tris = src.GetTriangles(si);
                    var kept = new List<int>(tris.Length);
                    for (int ti = 0; ti < tris.Length; ti += 3)
                    {
                        Vector3 a = l2w.MultiplyPoint3x4(verts[tris[ti]]);
                        Vector3 b = l2w.MultiplyPoint3x4(verts[tris[ti + 1]]);
                        Vector3 c = l2w.MultiplyPoint3x4(verts[tris[ti + 2]]);
                        Vector3 ctr = (a + b + c) / 3f;
                        // Target slanted 45-deg black stair slabs poking through Flight 11 front face (X in [0.5, 9.8], Y in [-33.6, -29.5], Z in [-118.6, -115.5])
                        bool inS3Flight11Front = (ctr.x >= 0.5f && ctr.x <= 9.8f && ctr.y >= -33.6f && ctr.y <= -29.5f && ctr.z >= -118.6f && ctr.z <= -115.5f);
                        if (inS3Flight11Front)
                        {
                            removedTris++;
                            modified = true;
                            continue;
                        }
                        kept.Add(tris[ti]); kept.Add(tris[ti + 1]); kept.Add(tris[ti + 2]);
                    }
                    newSubs.Add(kept.ToArray());
                }
                if (modified)
                {
                    var clone = UnityEngine.Object.Instantiate(src);
                    clone.name = src.name + "_V39Clean";
                    clone.subMeshCount = subCnt;
                    for (int si = 0; si < subCnt; si++) clone.SetTriangles(newSubs[si], si);
                    clone.RecalculateBounds();
                    string assetPath = $"{V38Models}/V39_UW_{mr.name}_Clean.asset";
                    AssetDatabase.DeleteAsset(assetPath);
                    AssetDatabase.CreateAsset(clone, assetPath);
                    mf.sharedMesh = clone;
                    EditorUtility.SetDirty(mf);
                    strippedTotal += removedTris;
                    sb.AppendLine($"  [V39 S3 Clean] Stripped {removedTris} slanted black stair-base tris from {mr.name} -> {assetPath}");
                }
            }
            // Add clean horizontal beveled basalt curb blocks stepping neatly along the front side of Flight 11 stairs (Z=-117.05)
            for (int i = 0; i < 11; i++)
            {
                float sx = 7.67f - i * 0.667f;
                float syTop = -31.83f + i * 0.167f;
                float h = (syTop - (-32.65f));
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = $"V39_UW_S3_CleanStairCurb_{i}";
                block.transform.SetParent(parent, false);
                block.transform.position = new Vector3(sx, -32.65f + h * 0.5f, -117.02f);
                block.transform.localScale = new Vector3(0.70f, h, 0.28f);
                UnityEngine.Object.DestroyImmediate(block.GetComponent<Collider>());
                var r = block.GetComponent<Renderer>();
                r.sharedMaterial = stoneMat;
                block.isStatic = true;
            }
            sb.AppendLine($"  [V39 S3 Clean] Total stripped slanted tris={strippedTotal}; mounted 11 clean stepped basalt curb blocks along Z=-117.02.");
        }

        static void BakeSceneOcclusionCulling(Transform parent, string label, Bounds[] viewAreas, StringBuilder sb)
        {
            int occluders = 0, occludees = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (mr == null || !mr.enabled) continue;
                string nl = mr.name.ToLowerInvariant();
                if (nl.Contains("water") || nl.Contains("river") || nl.Contains("cloud") || nl.Contains("mist") || nl.Contains("fog")
                    || nl.Contains("vfx") || nl.Contains("flame") || nl.Contains("ray") || nl.Contains("quad") || nl.Contains("decal")
                    || nl.Contains("player") || nl.Contains("wukong") || nl.Contains("boss") || nl.Contains("crane"))
                    continue;
                bool isOpaque = true;
                foreach (var m in mr.sharedMaterials)
                {
                    if (m == null) continue;
                    if (m.renderQueue >= 2500) { isOpaque = false; break; }
                    if (m.shader != null && (m.shader.name.Contains("Particle") || m.shader.name.Contains("Water") || m.shader.name.Contains("Cloud") || m.shader.name.Contains("Foliage") || m.shader.name.Contains("Transparent")))
                    { isOpaque = false; break; }
                }
                if (!isOpaque) continue;

                var flags = GameObjectUtility.GetStaticEditorFlags(mr.gameObject);
                float mag = mr.bounds.size.magnitude;
                if (mag >= 2.2f)
                {
                    flags |= StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
                    occluders++;
                }
                else
                {
                    flags |= StaticEditorFlags.OccludeeStatic;
                    occludees++;
                }
                GameObjectUtility.SetStaticEditorFlags(mr.gameObject, flags);
            }
            // Place tight OcclusionArea view volumes (m_IsViewVolume=true!) so Umbra bakes real PVS culling cleanly inside playable arenas!
            if (parent != null && viewAreas != null)
            {
                for (int i = 0; i < viewAreas.Length; i++)
                {
                    var oaGo = new GameObject($"V39_OcclusionArea_{label}_{i}");
                    oaGo.transform.SetParent(parent, false);
                    oaGo.transform.position = viewAreas[i].center;
                    var oa = oaGo.AddComponent<OcclusionArea>();
                    oa.center = Vector3.zero;
                    oa.size = viewAreas[i].size;
                    var oaSo = new SerializedObject(oa);
                    var propVv = oaSo.FindProperty("m_IsViewVolume");
                    if (propVv != null) propVv.boolValue = true;
                    oaSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            StaticOcclusionCulling.Clear();
            StaticOcclusionCulling.smallestOccluder = 4.0f;
            StaticOcclusionCulling.smallestHole = 0.25f;
            StaticOcclusionCulling.backfaceThreshold = 100f;
            bool ok = StaticOcclusionCulling.Compute();
            sb.AppendLine($"  [V39 Occlusion {label}] StaticOcclusionCulling.Compute()={ok} | areas={viewAreas?.Length ?? 0} | umbraDataSize={StaticOcclusionCulling.umbraDataSize} bytes | occluders={occluders} | occludees={occludees}");
        }

        static ParticleSystem CreateAmbientVfx(
            Transform parent, string name, Material mat, Vector3 pos, Vector3 boxSize,
            float rate, float life, float sizeMin, float sizeMax, Vector3 velMin, Vector3 velMax,
            Color colA, Color colB, float noiseStr, bool stretched = false, float stretchLen = 6.5f, float stretchVel = 0.06f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = Mathf.Max(4f, life);
            main.loop = true;
            main.prewarm = true; // Instant living particles on frame 0 in both standalone EXE & editor captures!
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.75f, life * 1.15f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Clamp((int)(rate * life * 1.6f), 24, 1400);

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = rate;

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = boxSize;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(velMin.x, velMax.x);
            vel.y = new ParticleSystem.MinMaxCurve(velMin.y, velMax.y);
            vel.z = new ParticleSystem.MinMaxCurve(velMin.z, velMax.z);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.16f), new GradientAlphaKey(1f, 0.76f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = new ParticleSystem.MinMaxGradient(grad);

            if (noiseStr > 0.01f)
            {
                var n = ps.noise;
                n.enabled = true;
                n.strength = noiseStr;
                n.frequency = 0.35f;
                n.scrollSpeed = 0.25f;
                n.quality = ParticleSystemNoiseQuality.Medium;
            }

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = mat;
            psr.renderMode = stretched ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (stretched) { psr.lengthScale = stretchLen; psr.velocityScale = stretchVel; }
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play(true);
            return ps;
        }

        static ReflectionProbe CreateAndBakeProbe(Transform parent, string name, Vector3 pos, Vector3 box, int res, string exr, StringBuilder sb, float intensity, float farClip, bool sub)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var rp = go.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            rp.clearFlags = sub ? ReflectionProbeClearFlags.SolidColor : ReflectionProbeClearFlags.Skybox;
            rp.backgroundColor = new Color(0.032f, 0.046f, 0.062f, 1f);
            rp.boxProjection = true;
            rp.size = box;
            rp.resolution = res;
            rp.hdr = true;
            rp.intensity = intensity;
            rp.blendDistance = 8.0f;
            rp.nearClipPlane = 0.25f;
            rp.farClipPlane = farClip;
            rp.importance = 50;
            rp.cullingMask = ~0;

            string ap = $"{ProbeDir}/{exr}";
            bool ok = Lightmapping.BakeReflectionProbe(rp, ap);
            AssetDatabase.ImportAsset(ap, ImportAssetOptions.ForceSynchronousImport);
            var tex = AssetDatabase.LoadAssetAtPath<Texture>(ap);
            rp.mode = ReflectionProbeMode.Custom;
            if (tex != null) rp.customBakedTexture = tex;
            EditorUtility.SetDirty(rp);
            sb.AppendLine($"  Rebaked Custom HDR Probe {name} ({res}px, ok={ok}, bound={rp.customBakedTexture != null})");
            return rp;
        }

        static void AddLightProbeCluster(Transform parent, string name, Vector3[] centers, float radiusXZ, float heightY)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lpg = go.AddComponent<LightProbeGroup>();
            var pts = new List<Vector3>();
            foreach (var c in centers)
                for (int ix = -1; ix <= 1; ix++)
                for (int iz = -1; iz <= 1; iz++)
                {
                    pts.Add(c + new Vector3(ix * radiusXZ, 0.8f, iz * radiusXZ));
                    pts.Add(c + new Vector3(ix * radiusXZ, heightY, iz * radiusXZ));
                }
            lpg.probePositions = pts.ToArray();
        }

        static void ConfigureAct1Atmosphere(bool enable)
        {
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = enable;
            if (enable)
            {
                var uw = UnityEngine.Object.FindObjectOfType<UnderworldURPAtmosphereController>(true);
                if (uw != null) uw.ApplyCavernAtmosphere();
                NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideContactShadow = 0.62f;
                NineHeavenVolumetricAtmosphereFeature.OverrideCloudShadow = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideGodRay = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideCavernAir = 0.42f;
                NineHeavenVolumetricAtmosphereFeature.OverrideCavernAirColor = new Color(0.036f, 0.082f, 0.105f, 1f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.022f, 0.034f, 0.048f);
                RenderSettings.fogDensity = 0.014f;
            }
        }

        static Dictionary<string, WorldAnchor> CollectAnchors()
        {
            var d = new Dictionary<string, WorldAnchor>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true))
                if (a != null && !string.IsNullOrEmpty(a.anchorId)) d[a.anchorId] = a;
            return d;
        }

        static void DestroyIfFound(string name)
        {
            var go = GameObject.Find(name);
            if (go != null) UnityEngine.Object.DestroyImmediate(go);
        }

        static void SetPropFloat(SerializedObject so, string p, float v) { var sp = so.FindProperty(p); if (sp != null) sp.floatValue = v; }
        static void SetPropInt(SerializedObject so, string p, int v) { var sp = so.FindProperty(p); if (sp != null) sp.intValue = v; }
        static void SetPropBool(SerializedObject so, string p, bool v) { var sp = so.FindProperty(p); if (sp != null) sp.boolValue = v; }
        static void SetPropVec3(SerializedObject so, string p, Vector3 v) { var sp = so.FindProperty(p); if (sp != null) sp.vector3Value = v; }
        static void SetChildFloat(SerializedProperty p, string c, float v) { var sp = p.FindPropertyRelative(c); if (sp != null) sp.floatValue = v; }
        static void SetChildInt(SerializedProperty p, string c, int v) { var sp = p.FindPropertyRelative(c); if (sp != null) sp.intValue = v; }
        static void SetChildBool(SerializedProperty p, string c, bool v) { var sp = p.FindPropertyRelative(c); if (sp != null) sp.boolValue = v; }
    }
}
