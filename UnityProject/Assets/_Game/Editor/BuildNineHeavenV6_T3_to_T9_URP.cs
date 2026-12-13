using System;
using System.Collections.Generic;
using System.IO;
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
    /// V18 URP 14 + OptiX Photorealistic Builder for Nine Heavens Tiers 3 to 9 (New T3 -> T9 + J2..J8).
    /// Completely isolated under V6_T3_to_T9_URP/ (NEVER touches locked T1/T2, legacy VNext, baseline Wukong, or Session A/B scripts).
    /// </summary>
    public static partial class BuildNineHeavenV6_T3_to_T9_URP
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";
        const string V6Root = Kit + "/V6_Photoreal_Candidate";
        const string V6Models = V6Root + "/Models";
        const string V6PH = V6Models + "/PolyHaven";
        const string V6Tex = V6Root + "/Textures";
        const string V6PHTex = V6Tex + "/PolyHavenModels";
        const string V2Models = Kit + "/V2_Benchmark_Candidate/Models";
        const string V2Tex = Kit + "/V2_Benchmark_Candidate/Textures";
        const string VNextModels = Kit + "/VNext_Tiers/Models";
        const string VNextTex = Kit + "/VNext_Tiers/Textures";
        const string V18Root = Kit + "/V6_T3_to_T9_URP";
        const string V18Models = V18Root + "/Models";
        const string V18Tex = V18Root + "/Textures";
        const string V18MatsDir = V18Root + "/Materials";
        const string V18AutoMats = V18MatsDir + "/URP_Auto";
        const string ScenePath = V18Root + "/NineHeaven_V6_T3_to_T9_URP.unity";
        const string VolumeProfilePath = V18Root + "/NineHeaven_T3_T9_URP_PostProfile.asset";
        const string OutDir = "../../_experiments/colab/antigravity/v18_t3_to_t9_renders";

        const float FlightRun = 4.32f;
        const float FlightRise = 2.16f;

        public struct V18Assets
        {
            // Certified V6/V7/V10/V11/V12/V16/V17 photorealistic kit
            public GameObject pfStairV7, pfStairCol, pfLandingV7, pfLandingLight, pfWallV6;
            public GameObject pfFlatRailV11, pfFlatRailLOD, pfSlopedRailV11, pfGrandGateV10, pfLionPedestal, pfBannerV6;
            public GameObject pfPineBonsai, pfPineLean, pfPineCave, pfPineJ1, pfPineCascade, pfPineLiterati;
            public GameObject pfCliffRootsV17, pfLeafCarpetV17, pfDryGrassV17;
            // Poly Haven photogrammetry scans
            public GameObject pfRockFace1, pfRockFace2, pfCoastCliff1, pfCoastCliff2, pfBoulder1, pfRockMoss1, pfRockMoss2;
            public GameObject pfFern3D, pfGrass3D, pfShrub3D;
            // Solid closed sculpted cores & vista peaks
            public GameObject pfSolidCliffA, pfSolidCliffB, pfMassifA, pfMassifB, pfKarstPier4K, pfWaterfall, pfHangingVine;
            // Read-only existing T1-T9 hero prefabs
            public GameObject pfGate1, pfPavilion, pfLantern, pfLion, pfCenser;
            public GameObject pfT3MoonScreen, pfT3JadeLantern;
            public GameObject pfT4DragonBrazier, pfT4LavaBank, pfT4LavaSpire;
            public GameObject pfT5SnowPavilion, pfT5IceCurtain, pfT5IceLantern;
            public GameObject pfT6ThunderPillar, pfT6BaguaArray, pfT6ThunderGate, pfT6ThunderStake, pfT6StruckSnag;
            public GameObject pfT7BridgeLantern, pfT7ShroomRock;
            public GameObject pfT8CorridorBay, pfT8CorridorGate, pfT8OctagonHub, pfT8MidTower;
            public GameObject pfT9QueTower, pfT9QueLinkGate, pfT9Huabiao, pfT9LotusLamp;
            // VNext Phase 2 + V18 Blender 5.3 hero sculpts
            public GameObject pfJianmuTreeArch, pfJianmuRootBridge, pfMapleOverhang, pfJadeDragonWall, pfT9DragonRamp;
            public GameObject pfV18IceCrystal, pfV18VolcanicSnag, pfV18HangingLantern;
            // V19 Blender 5.3 Detail-Sheet Hero Sculptures (1:1 资产细节补图!)
            public GameObject pfV19CourtyardBanner, pfV19CraneBaluster, pfV19WindSnowWall, pfV19IcicleCurtain;
            public GameObject pfV19GroundingChannel, pfV19VineLanternPost, pfV19CorridorPlinthDrain, pfV19QueThreshold;
            // V20 Blender 5.3 Photoreal Hero Sculptures (Jianmu Tree/Bridge + Real Waterfall Icicles + Rustic Snow Wall/Banks!)
            public GameObject pfV20HeroJianmuTree, pfV20WovenRootBridge, pfV20RealCliffIcicles, pfV20RusticSnowWall, pfV20SnowDriftBanks;
            // V21 Blender 5.3 True Sculptural Jianmu Banyan, Braided Root Bridge & Tang Carved Stone Lantern!
            public GameObject pfV21HeroJianmuL, pfV21HeroJianmuR, pfV21WovenRootBridge, pfV21TangStoneLantern;
            // V22 Blender 5.3 Living Woodland Ecology Kit (Broadleaf Shrubs, Ferns, Hanging Leafy Vines & Hillside Canopy Trees!)
            public GameObject pfV22LushShrub, pfV22HangingLeafyVine, pfV22HillsideTree, pfV22FernPatch;
            // V24 Local Blender 5.3 300K-Sculpt Hero Landmarks (Standardized PBR paths -> 1s future AI 4K hot-swap!)
            public GameObject pfV24StoneLion, pfV24DragonBrazier, pfV24SnowPavilion, pfV24JianmuHall, pfV24TangLantern, pfV24DragonRamp;
            // V26 Local Blender 5.3 3A Cinema Assets (Unified Snow Rock Cornice + Frozen Waterfall Icicles & Volumetric Cliff Maple!)
            public GameObject pfV26T5CorniceIcicles;
            // V27 Local Blender 5.3 High-Heaven Celestial Vista & Walkable Floating Sanctuary Assets!
            public GameObject pfV27FloatingIsland, pfV27CelestialPalace, pfV27SkyPillar, pfV27CloudBridge;
            // V29 Local Blender 5.3 Bespoke "One-Island One-Vista" Hero Trees (Zero Duplicate Tree Poses!)
            public GameObject pfV29T7PeachTree, pfV29T8StarMaple;
            // V30 Local Blender 5.3 Hard-Edge Architectural Tang-Song Mountain Temple!
            public GameObject pfV30T3MountainTemple;

            // Measured dynamic axis flips (identical to certified V6 builder)
            public float flatRailLen;
            public bool flatRailAlongZ;
            public float stairFlipYaw, landFlipYaw, railFlipYaw, wallFlipYaw, gateFlipYaw;
        }

        public struct V18Mats
        {
            // T3 Jianmu Forest
            public Material t3MossStair, t3MossFloor, t3MossWall, t3MossRail, t3MossCliff, t3FarPeak;
            public Material t3AncientBark, t3JianmuLeaves, t3LushShrubLeaves, t3LushFernMat, t3PhFern, t3PhGrass, t3PhShrub;
            public Material t3TempleTimber, t3DarkRoofTile, t3AgedWood;
            // T4 Flame Beacon
            public Material t4BasaltFloor, t4BasaltStair, t4BasaltWall, t4BasaltCliff, t4BasaltLava, t4FarPeak;
            public Material t4ScorchedWall, t4CharredTimber, t4AshRoof, t4CrimsonMaple, t4CharredBark, t4FlameCore, t4SmokePlume;
            // T5 Frost Peak
            public Material t5SnowFloor, t5SnowStair, t5SnowWall, t5SnowCliff, t5SnowFarPeak;
            public Material t5SnowRoof, t5FrostTimber, t5SnowPineNeedles, t5SnowBark, t5GlacialIce;
            // T6 Thunder Marsh
            public Material t6WetFloor, t6WetStair, t6StormWall, t6StormCliff, t6StormFarPeak;
            public Material t6BronzePillar, t6VerdigrisBronze, t6BaguaDark, t6BaguaInlay, t6GateTimber;
            // T7 Jade Court
            public Material t7CeladonJade, t7JadeFloor, t7JadeStair, t7SunlitCliff, t7FarPeak;
            public Material t7JadeHallWall, t7JadeHallRoof, t7PeachBlossom, t7IncenseSmoke;
            // T8 Vermilion Gallery
            public Material t8WeatheredLacquer, t8TurquoiseTile, t8WetCauseway, t8PlinthStone, t8AntiqueGold, t8FarPeak;
            // T9 Changhe Twin Que
            public Material t9SummitFloor, t9DragonMarble, t9CarvedRail, t9SummitCliff, t9QueWall, t9QueGoldRoof, t9LionStone, t9SunsetCloud;
            // Shared URP Foliage, Lanterns, Atmosphere & Skies
            public Material pineNeedles, pineBark, phFern, phGrass, phShrub, autumnLeaves, dryGrass;
            public Material lanternBronze, warmLanternCore, jadeLanternCore;
            public Material cloudBank, cloudSea, volcanicCloud, stormCloud, waterfall, bannerCloth, rustedIron;
            public Material godRayWarm, t5SnowCapPure, t7SageBannerCloth, t4VolcanicSmokeSprite;
            public Material skyT3Jade, skyT4Volcanic, skyT5Frost, skyT6Storm, skyT9Sunset;
            // V24 300K Hero PBR Materials (URP/Lit w/ 2K Albedo/Normal/AO/MetallicSmoothness)
            public Material v24StoneLion, v24DragonBrazier, v24SnowPavilion, v24JianmuHall, v24TangLantern, v24DragonRamp;
        }

        public struct CamShot
        {
            public int profileIdx;
            public string fileName;
            public Vector3 pos;
            public Vector3 lookAt;
            public float fov;
        }

        // =========================================================================
        // Stage Entrypoints for Rapid 2-3x Per-Stage Polish & Final Full OptiX Bake
        // =========================================================================
        [MenuItem("Tools/忆西游/V18 T3-T9 URP/Run Stage 1 Only (T3 + T4 Fast)")]
        public static void RunStage1Fast() => BuildInternal(buildStage1: true, buildStage2: false, buildStage3: false, bakeOptiX: false, renderMask: 1);

        [MenuItem("Tools/忆西游/V18 T3-T9 URP/Run Stage 2 Only (T5 + T6 Fast)")]
        public static void RunStage2Fast() => BuildInternal(buildStage1: false, buildStage2: true, buildStage3: false, bakeOptiX: false, renderMask: 2);

        [MenuItem("Tools/忆西游/V18 T3-T9 URP/Run Stage 3 Only (T7 + T8 + T9 Fast)")]
        public static void RunStage3Fast() => BuildInternal(buildStage1: false, buildStage2: false, buildStage3: true, bakeOptiX: false, renderMask: 4);

        [MenuItem("Tools/忆西游/V18 T3-T9 URP/Build ALL T3-T9 (Fast Preview)")]
        public static void RunAllFast() => BuildInternal(buildStage1: true, buildStage2: true, buildStage3: true, bakeOptiX: false, renderMask: 7);

        [MenuItem("Tools/忆西游/V18 T3-T9 URP/Build ALL T3-T9 + OptiX GPU GI Bake + Stage 4 Audit")]
        public static void RunAllAndBakeOptiX() => BuildInternal(buildStage1: true, buildStage2: true, buildStage3: true, bakeOptiX: true, renderMask: 7);

        static void BuildInternal(bool buildStage1, bool buildStage2, bool buildStage3, bool bakeOptiX, int renderMask)
        {
            Debug.Log($"[V18_URP] === Starting Nine Heavens V18 URP 14 Build (S1={buildStage1} S2={buildStage2} S3={buildStage3} OptiX={bakeOptiX}) ===");
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + V18MatsDir));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + V18AutoMats));
            ConfigureV18ImportedAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Activate certified URP 14 High-Quality Pipeline (HDR + 4xMSAA + 4096 Soft Shadows + Blue-Noise SSAO + Volumetric Atmosphere)
            SetupNineHeavenURP_V9.EnsureURPPipelineActive();

            var a = LoadAllAssets();
            var m = BuildAllURPMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lightRoot = new GameObject("V18_GlobalLighting_URP");
            var anchorRoot = new GameObject("WorldAnchors_T3_to_T9");

            // Mixed Key Sun (supports BOTH realtime URP shadows AND OptiX GPU Shadowmask GI!)
            var sunGo = new GameObject("V18_KeySunlight_Mixed");
            sunGo.transform.SetParent(lightRoot.transform, false);
            var keySun = sunGo.AddComponent<Light>();
            keySun.type = LightType.Directional;
            keySun.lightmapBakeType = LightmapBakeType.Mixed;
            keySun.shadows = LightShadows.Soft;
            keySun.shadowStrength = 0.68f;
            keySun.shadowResolution = LightShadowResolution.VeryHigh;
            keySun.shadowBias = 0.03f;
            keySun.shadowNormalBias = 0.28f;
            RenderSettings.sun = keySun;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1.15f;

            // Global Alpine Wind Field for LivingFoliage_URP
            var windGo = new GameObject("V18_AlpineWindField");
            windGo.transform.SetParent(lightRoot.transform, false);
            var windField = windGo.AddComponent<NineHeavenWindField>();
            windField.windDirection = new Vector3(0.80f, -0.06f, 0.58f);
            windField.baseWindStrength = 0.78f;
            windField.gustBonusStrength = 1.25f;
            windField.gustFrequency = 0.16f;
            windField.PushShaderGlobals(0f);

            // V25 Full Playable Runtime Skeleton (clones Player + MainCamera + TravelHUD + EventSystem from NineHeaven_Travel.unity!)
            var mainCam = SetupPlayablePlayerAndCamera(scene, new Vector3(0f, 185.25f, -5.5f), windField, out Transform playerTr);

            var globalVol = SetupIsolatedURPVolume(lightRoot.transform);

            var ctrlGo = new GameObject("NineHeavenURPRealmController");
            var ctrl = ctrlGo.AddComponent<NineHeavenURPRealmController>();
            ctrl.playerOrCamera = playerTr != null ? playerTr : mainCam.transform;
            ctrl.keySun = keySun;
            ctrl.globalVolume = globalVol;

            var walkByTier = new Dictionary<string, List<Vector3>>();
            var shots = new List<CamShot>();
            var profiles = new List<NineHeavenURPRealmController.TierURPProfile>();
            var probes = new List<ReflectionProbe>();

            if (buildStage1)
            {
                BuildNewT3_JianmuForest(new Vector3(0f, 185f, 0f), a, m, anchorRoot.transform, walkByTier, shots, profiles, probes);
                BuildT4_FlameBeacon(new Vector3(380f, 305f, 0f), a, m, anchorRoot.transform, walkByTier, shots, profiles, probes);
            }
            if (buildStage2)
            {
                BuildT5_FrostPeak(new Vector3(760f, 415f, 0f), a, m, anchorRoot.transform, walkByTier, shots, profiles, probes);
                BuildT6_ThunderMarsh(new Vector3(1140f, 565f, 0f), a, m, anchorRoot.transform, walkByTier, shots, profiles, probes);
            }
            if (buildStage3)
            {
                BuildNewT7_JadeCourt(new Vector3(1520f, 735f, 0f), a, m, anchorRoot.transform, walkByTier, shots, profiles, probes);
                BuildT8_VermilionGallery(new Vector3(1900f, 840f, 0f), a, m, anchorRoot.transform, walkByTier, shots, profiles, probes);
                BuildT9_ChangheTwinQue(new Vector3(2280f, 925f, 0f), a, m, anchorRoot.transform, walkByTier, shots, profiles, probes);
            }

            ctrl.profiles = profiles.ToArray();

            // Non-destructively upgrade ANY remaining Built-in/Standard prefab material to URP/Lit -> ZERO PINK!
            int upgraded = EnsureAllSceneMaterialsAreNativeURP(scene);
            Debug.Log($"[V18_URP] Auto-upgraded {upgraded} legacy prefab materials to URP/Lit.");

            // Grounding audit across all spawned tier trees
            string absOut = Path.GetFullPath(Path.Combine(Application.dataPath, OutDir));
            Directory.CreateDirectory(absOut);
            var groundSb = new StringBuilder();
            groundSb.AppendLine("=== V18 T3-T9 Tree & Prop Grounding Audit ===");
            int gTotal = 0, gOk = 0, gFloat = 0;
            foreach (var p in profiles)
                if (p.tierRoot) AuditAndSeatTierTrees(p.tierRoot, groundSb, ref gTotal, ref gOk, ref gFloat);
            groundSb.AppendLine($"TOTAL: {gOk}/{gTotal} grounded ({gFloat} floating).");
            File.WriteAllText(Path.Combine(absOut, "v18_tree_grounding_audit.txt"), groundSb.ToString(), Encoding.UTF8);
            Debug.Log($"[V18_URP] Tree Grounding: {gOk}/{gTotal} grounded ({gFloat} floating).");

            if (profiles.Count > 0) ctrl.ApplyProfileImmediate(0);
            if (buildStage1 && buildStage2 && buildStage3)
                EditorSceneManager.SaveScene(scene, ScenePath);

            // Optional full OptiX GPU GI Lightmap + Per-Tier Reflection Probe Bake!
            if (bakeOptiX && buildStage1 && buildStage2 && buildStage3)
            {
                BakeAllTiersOptiXAndProbes(ctrl, profiles, probes);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            // Render verification cameras cleanly with ONLY the target tier active & its exact URP profile applied!
            if (playerTr) playerTr.gameObject.SetActive(false);
            Shader.SetGlobalFloat("_NH_WindTimeOverride", -1f);
            Shader.SetGlobalVector("_NH_PlayerPos", Vector4.zero);
            for (int i = 0; i < profiles.Count; i++)
                if (profiles[i].tierRoot) profiles[i].tierRoot.SetActive(false);

            foreach (var sh in shots)
            {
                var prof = profiles[sh.profileIdx];
                if (prof.tierRoot) prof.tierRoot.SetActive(true);
                ctrl.ApplyProfileImmediate(sh.profileIdx);
                NineHeavenLivingEnvironment simEnv = null;
                if (sh.fileName.StartsWith("CAM_V25_") && prof.tierRoot)
                {
                    simEnv = prof.tierRoot.GetComponent<NineHeavenLivingEnvironment>();
                    if (simEnv) simEnv.SimulateForVisualAudit(3.8f, triggerT6Strike: sh.fileName.Contains("Lightning"));
                }
                RenderCam(mainCam, sh.fileName, absOut, sh.pos, sh.lookAt, sh.fov);
                if (simEnv)
                {
                    simEnv.ClearVisualAuditFreeze();
                    var rtChild = simEnv.transform.Find("LivingEnv_Runtime");
                    if (rtChild) UnityEngine.Object.DestroyImmediate(rtChild.gameObject);
                }
                if (prof.tierRoot) prof.tierRoot.SetActive(false);
            }

            // V23 Live Wind Motion + Wukong Grass-Parting Interaction Proof Frames on New T3 (1m Macro Fern & Grass Camera!)
            if (buildStage1 && profiles.Count > 0 && profiles[0].tierRoot)
            {
                profiles[0].tierRoot.SetActive(true);
                ctrl.ApplyProfileImmediate(0);
                Vector3 t3Org = profiles[0].tierRoot.transform.position;
                Vector3 macroPos = t3Org + new Vector3(0.75f, 1.55f, -6.55f);
                Vector3 macroLook = t3Org + new Vector3(3.45f, 0.35f, -2.15f);
                Shader.SetGlobalVector("_NH_WindDir", new Vector4(0.84f, -0.04f, 0.54f, 1.55f));
                Shader.SetGlobalFloat("_NH_WindStrength", 1.75f);
                Shader.SetGlobalFloat("_NH_GustStrength", 0.88f);
                Shader.SetGlobalVector("_NH_PlayerPos", Vector4.zero);
                Shader.SetGlobalFloat("_NH_WindTimeOverride", 0.05f);
                RenderCam(mainCam, "CAM_T3_Macro_Wind_T0.png", absOut, macroPos, macroLook, 52f);

                Shader.SetGlobalFloat("_NH_WindStrength", 2.15f);
                Shader.SetGlobalFloat("_NH_GustStrength", 0.98f);
                Shader.SetGlobalFloat("_NH_WindTimeOverride", 1.55f);
                RenderCam(mainCam, "CAM_T3_Macro_Wind_T1.png", absOut, macroPos, macroLook, 52f);

                // Simulate Wukong stepping right into the center-right foreground ferns & shrubs (x=+3.25, z=-3.65, radius=1.75m!)
                Shader.SetGlobalFloat("_NH_WindStrength", 1.75f);
                Shader.SetGlobalFloat("_NH_GustStrength", 0.88f);
                Shader.SetGlobalFloat("_NH_WindTimeOverride", 0.05f);
                Shader.SetGlobalVector("_NH_PlayerPos", new Vector4(t3Org.x + 3.25f, t3Org.y + 0.05f, t3Org.z - 3.65f, 1.75f));
                RenderCam(mainCam, "CAM_T3_Macro_PlayerBend.png", absOut, macroPos, macroLook, 52f);

                Shader.SetGlobalFloat("_NH_WindTimeOverride", -1f);
                Shader.SetGlobalVector("_NH_PlayerPos", Vector4.zero);
                profiles[0].tierRoot.SetActive(false);
            }

            for (int i = 0; i < profiles.Count; i++)
                if (profiles[i].tierRoot) profiles[i].tierRoot.SetActive(true);
            if (playerTr) playerTr.gameObject.SetActive(true);
            if (profiles.Count > 0) ctrl.ApplyProfileImmediate(0);

            // Run comprehensive Hard Audit (Shaders + Anchors + Walkability + RTX 4050 Budget)!
            RunStage4HardAudit(scene, anchorRoot.transform, profiles, walkByTier, gOk, gTotal, gFloat, Path.Combine(absOut, "v18_t3_to_t9_hard_audit.txt"));

            if (buildStage1 && buildStage2 && buildStage3)
            {
                // Politely preserve Session C's Wukong V4 AAA Player swapper wiring on Act 3 if installed!
                try
                {
                    foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
                    {
                        var t = asm.GetType("Zaomeng.WukongV4Candidate.Editor.WukongV4CandidateImporterEditor");
                        var mi = t?.GetMethod("ToggleV4InCurrentScene", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                        if (mi != null) { mi.Invoke(null, new object[] { true }); break; }
                    }
                }
                catch (Exception ex) { Debug.LogWarning("[V18_URP] Preserve WukongV4 wiring skipped: " + ex.Message); }

                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("[V18_URP] Saved full URP 14 scene: " + ScenePath);
            }

            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
            Debug.Log("[V18_URP] === DONE! Renders saved to " + absOut + " ===");
        }

        // =========================================================================
        // Isolated URP Volume Setup (NEVER touches T1/T2 locked PostProfile!)
        // =========================================================================
        static Volume SetupIsolatedURPVolume(Transform lightRoot)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null) AssetDatabase.DeleteAsset(VolumeProfilePath);
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.10f);
            bloom.intensity.Override(0.36f);
            bloom.scatter.Override(0.72f);
            bloom.highQualityFiltering.Override(true);
            bloom.clamp.Override(8.0f);

            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(0f);
            wb.tint.Override(0f);

            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.24f);
            ca.contrast.Override(10f);
            ca.saturation.Override(7f);
            ca.colorFilter.Override(Color.white);

            var lgg = profile.Add<LiftGammaGain>(true);
            // Filmic matte lifted shadows (prevents ink-black shadow crushing while preserving rich 3A contrast!)
            lgg.lift.Override(new Vector4(1.000f, 1.000f, 1.002f, 0.012f));
            lgg.gamma.Override(new Vector4(1.000f, 1.000f, 1.000f, 0.010f));
            lgg.gain.Override(new Vector4(1.000f, 1.000f, 1.000f, 0.022f));

            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.02f);
            grain.response.Override(0.80f);

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.16f);
            vig.smoothness.Override(0.50f);

            // V25 FIX: Serialize every VolumeComponent sub-asset cleanly to disk (fixes 525B empty {fileID: 0} PostProfile bug!)
            SetupNineHeavenURP_V9.PersistVolumeProfileSubAssets(profile);

            var volGo = new GameObject("V18_URP_GlobalCinematicVolume");
            volGo.transform.SetParent(lightRoot, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 12f;
            vol.sharedProfile = profile;
            return vol;
        }

        // =========================================================================
        // Configure V18 Imported Assets (Zero-Halo Alpha Coverage + MikkTSpace)
        // =========================================================================
        static void ConfigureV18ImportedAssets()
        {
            if (AssetDatabase.IsValidFolder(V18Tex))
            {
                foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { V18Tex }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (!ti) continue;
                    string lo = Path.GetFileName(path).ToLowerInvariant();
                    bool ch = false;
                    if (lo.Contains("_normal"))
                    {
                        if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ch = true; }
                        if (ti.sRGBTexture) { ti.sRGBTexture = false; ch = true; }
                    }
                    else if (lo.EndsWith(".exr"))
                    {
                        if (ti.sRGBTexture) { ti.sRGBTexture = false; ch = true; }
                        if (ti.maxTextureSize < 4096) { ti.maxTextureSize = 4096; ch = true; }
                        if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; ch = true; }
                    }
                    else if (lo.Contains("_ao") || lo.Contains("_height") || lo.Contains("_metallic_smoothness"))
                    {
                        if (ti.sRGBTexture) { ti.sRGBTexture = false; ch = true; }
                    }
                    else if (lo.Contains("_rgba"))
                    {
                        if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; ch = true; }
                        if (!ti.mipMapsPreserveCoverage) { ti.mipMapsPreserveCoverage = true; ch = true; }
                        if (Mathf.Abs(ti.alphaTestReferenceValue - 0.34f) > 0.01f) { ti.alphaTestReferenceValue = 0.34f; ch = true; }
                        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; ch = true; }
                    }
                    if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; ch = true; }
                    if (ti.anisoLevel < 4) { ti.anisoLevel = 4; ch = true; }
                    if (ch) ti.SaveAndReimport();
                }
            }
            if (AssetDatabase.IsValidFolder(V18Models))
            {
                foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { V18Models }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (!mi) continue;
                    bool ch = false;
                    if (!mi.useFileScale) { mi.useFileScale = true; ch = true; }
                    if (Mathf.Abs(mi.globalScale - 1f) > 0.001f) { mi.globalScale = 1f; ch = true; }
                    if (mi.importTangents != ModelImporterTangents.CalculateMikk) { mi.importTangents = ModelImporterTangents.CalculateMikk; ch = true; }
                    if (!mi.generateSecondaryUV) { mi.generateSecondaryUV = true; ch = true; }
                    if (ch) mi.SaveAndReimport();
                }
            }
        }

        // =========================================================================
        // Load All Certified Photorealistic + Tier 3-9 Hero Assets
        // =========================================================================
        static V18Assets LoadAllAssets()
        {
            var a = new V18Assets();
            a.pfStairV7 = LoadOpt<GameObject>(V6Models + "/T1_AncientChippedStairFlight_V7.fbx");
            a.pfStairCol = LoadOpt<GameObject>(V2Models + "/Stair_26deg_Flight_Col.fbx");
            a.pfLandingV7 = LoadOpt<GameObject>(V6Models + "/T1_AncientFlagstoneLanding_V7.fbx");
            a.pfLandingLight = LoadOpt<GameObject>(V2Models + "/Landing_6x6m.fbx");
            a.pfWallV6 = LoadOpt<GameObject>(V6Models + "/T1_AshlarRetainingWall_V6.fbx");
            a.pfFlatRailV11 = LoadOpt<GameObject>(V6Models + "/T1_10_LotusRail_Flat_V11.fbx");
            a.pfFlatRailLOD = LoadOpt<GameObject>(V2Models + "/OrnateBalustrade_Flat_V5.fbx") ?? LoadOpt<GameObject>(Kit + "/Unified_AG_Candidate/Models/T1_10_LotusRail_LOD.fbx") ?? a.pfFlatRailV11;
            a.pfSlopedRailV11 = LoadOpt<GameObject>(V6Models + "/T1_10_LotusRail_Sloped26deg_V11.fbx");
            a.pfGrandGateV10 = LoadOpt<GameObject>(V6Models + "/T2_GrandCliffGate_V10.fbx");
            a.pfLionPedestal = LoadOpt<GameObject>(V2Models + "/LionPedestal_Tall_V4.fbx");
            a.pfBannerV6 = LoadOpt<GameObject>(V6Models + "/T2_TatteredBanner_V6.fbx");

            a.pfPineBonsai = LoadOpt<GameObject>(V6Models + "/T1_CliffBonsaiPine_V12.fbx");
            a.pfPineLean = LoadOpt<GameObject>(V6Models + "/T1_CliffLeaningPine_V12.fbx");
            a.pfPineCave = LoadOpt<GameObject>(V6Models + "/T1_CaveArchPine_V12.fbx");
            a.pfPineJ1 = LoadOpt<GameObject>(V6Models + "/J1_SweepingCliffPine_V12.fbx");
            a.pfPineCascade = LoadOpt<GameObject>(V6Models + "/V16_CliffCascadePine.fbx");
            a.pfPineLiterati = LoadOpt<GameObject>(V6Models + "/V16_WindSweptSummitPine.fbx");

            a.pfCliffRootsV17 = LoadOpt<GameObject>(V6Models + "/T2_CliffRoots_V17.fbx");
            a.pfLeafCarpetV17 = LoadOpt<GameObject>(V6Models + "/T2_FallenLeafCarpet_V17.fbx");
            a.pfDryGrassV17 = LoadOpt<GameObject>(V6Models + "/T2_DryAutumnGrass_V17.fbx");

            a.pfRockFace1 = LoadOpt<GameObject>(V6PH + "/PH_rock_face_01.fbx");
            a.pfRockFace2 = LoadOpt<GameObject>(V6PH + "/PH_rock_face_02.fbx");
            a.pfCoastCliff1 = LoadOpt<GameObject>(V6PH + "/PH_coastal_cliff_01.fbx");
            a.pfCoastCliff2 = LoadOpt<GameObject>(V6PH + "/PH_coastal_cliff_02.fbx");
            a.pfBoulder1 = LoadOpt<GameObject>(V6PH + "/PH_boulder_01.fbx");
            a.pfRockMoss1 = LoadOpt<GameObject>(V6PH + "/PH_rock_moss_set_01.fbx");
            a.pfRockMoss2 = LoadOpt<GameObject>(V6PH + "/PH_rock_moss_set_02.fbx");
            a.pfFern3D = LoadOpt<GameObject>(V6PH + "/PH_fern_02.fbx");
            a.pfGrass3D = LoadOpt<GameObject>(V6PH + "/PH_grass_medium_01.fbx");
            a.pfShrub3D = LoadOpt<GameObject>(V6PH + "/PH_shrub_02.fbx");

            a.pfSolidCliffA = LoadOpt<GameObject>(V2Models + "/Cliff_SculptedWall_V3_A.fbx");
            a.pfSolidCliffB = LoadOpt<GameObject>(V2Models + "/Cliff_SculptedWall_V3_B.fbx");
            a.pfMassifA = LoadOpt<GameObject>(V2Models + "/BroadMountainMassif_V4_A.fbx");
            a.pfMassifB = LoadOpt<GameObject>(V2Models + "/BroadMountainMassif_V4_B.fbx");
            a.pfKarstPier4K = LoadOpt<GameObject>(Kit + "/Tier2/T2_KarstPier/T2_KarstPier.prefab");
            a.pfWaterfall = LoadOpt<GameObject>(V2Models + "/Waterfall_Ribbon_V4.fbx");
            a.pfHangingVine = LoadOpt<GameObject>(V2Models + "/HangingVine_Moss_V3.fbx");

            a.pfGate1 = LoadOpt<GameObject>(Kit + "/Tier1/T1_03_Gate/T1_03_Gate.prefab");
            a.pfPavilion = LoadOpt<GameObject>(Kit + "/Tier1/T1_04_Pavilion/T1_04_Pavilion.prefab");
            a.pfLantern = LoadOpt<GameObject>(Kit + "/Tier1/T1_08_StoneLantern/T1_08_StoneLantern.prefab");
            a.pfLion = LoadOpt<GameObject>(Kit + "/StoneLion/StoneLion_NineHeaven.prefab");
            a.pfCenser = LoadOpt<GameObject>(Kit + "/Tier3/T3_RitualCenser/T3_RitualCenser.prefab");

            a.pfT3MoonScreen = LoadOpt<GameObject>(Kit + "/Tier3/MoonRework_Candidate/T3_AG_MoonScreen.prefab") ?? LoadOpt<GameObject>(Kit + "/Tier3/T3_MoonScreen/T3_MoonScreen.prefab");
            a.pfT3JadeLantern = LoadOpt<GameObject>(Kit + "/Tier3/MoonRework_Candidate/T3_AG_JadeLantern.prefab");
            a.pfT4DragonBrazier = LoadOpt<GameObject>(Kit + "/Tier4/T4_DragonBrazier/T4_DragonBrazier.prefab");
            a.pfT4LavaBank = LoadOpt<GameObject>(Kit + "/Unified_AG_Candidate/OrganicBatch1/T4_CDX_CooledLavaBank.prefab");
            a.pfT4LavaSpire = LoadOpt<GameObject>(Kit + "/Unified_AG_Candidate/OrganicBatch1/T4_CDX_LavaSpire.prefab");
            a.pfT5SnowPavilion = LoadOpt<GameObject>(Kit + "/Tier5/SnowRework_Candidate/T5_AG_SnowPavilion.prefab");
            a.pfT5IceCurtain = LoadOpt<GameObject>(Kit + "/Unified_AG_Candidate/OrganicBatch1/T5_CDX_IceCurtain.prefab");
            a.pfT5IceLantern = LoadOpt<GameObject>(Kit + "/CodexHardSurfacePack/Prefabs/T5_CDX_IceLantern.prefab");
            a.pfT6ThunderPillar = LoadOpt<GameObject>(Kit + "/Tier6/T6_ThunderPillar/T6_ThunderPillar.prefab");
            a.pfT6BaguaArray = LoadOpt<GameObject>(Kit + "/CodexHardSurfacePack/Prefabs/T6_CDX_BaguaArray.prefab");
            a.pfT6ThunderGate = LoadOpt<GameObject>(Kit + "/CodexHardSurfacePack/Prefabs/T6_CDX_ThunderGate.prefab");
            a.pfT6ThunderStake = LoadOpt<GameObject>(Kit + "/CodexHardSurfacePack/Prefabs/T6_CDX_ThunderStake.prefab");
            a.pfT6StruckSnag = LoadOpt<GameObject>(Kit + "/Unified_AG_Candidate/OrganicBatch3/T6_CDX_StruckSnag.prefab");
            a.pfT7BridgeLantern = LoadOpt<GameObject>(Kit + "/CodexHardSurfacePack/Prefabs/T7_CDX_BridgeStoneLantern.prefab");
            a.pfT7ShroomRock = LoadOpt<GameObject>(Kit + "/Unified_AG_Candidate/OrganicBatch3/T7_CDX_ForestShroomRock.prefab");
            a.pfT8CorridorBay = LoadOpt<GameObject>(Kit + "/Tier8/CorridorRework_Candidate/T8_AG_CorridorBay.prefab");
            a.pfT8CorridorGate = LoadOpt<GameObject>(Kit + "/Tier8/CorridorRework_Candidate/T8_AG_CorridorGate.prefab");
            a.pfT8OctagonHub = LoadOpt<GameObject>(Kit + "/Tier8/CorridorRework_Candidate/T8_AG_OctagonHub.prefab");
            a.pfT8MidTower = LoadOpt<GameObject>(Kit + "/CodexHardSurfacePack/Prefabs/T8_CDX_MidTower.prefab");
            a.pfT9QueTower = LoadOpt<GameObject>(Kit + "/Tier9/QueRework_Candidate/T9_AG_QueTower.prefab");
            a.pfT9QueLinkGate = LoadOpt<GameObject>(Kit + "/Tier9/QueRework_Candidate/T9_AG_QueLinkGate.prefab");
            a.pfT9Huabiao = LoadOpt<GameObject>(Kit + "/Unified_AG_Candidate/OrganicBatch2/T9_CDX_GoldenHuabiao.prefab");
            a.pfT9LotusLamp = LoadOpt<GameObject>(Kit + "/CodexHardSurfacePack/Prefabs/T9_CDX_LotusLamp.prefab");

            a.pfJianmuTreeArch = LoadOpt<GameObject>(VNextModels + "/Jianmu_HeroTreeArch_VNext.fbx");
            a.pfJianmuRootBridge = LoadOpt<GameObject>(VNextModels + "/Jianmu_WovenRootBridge_VNext.fbx");
            a.pfMapleOverhang = LoadOpt<GameObject>(V18Models + "/V26_3A_SculptedCliffMaple.fbx") ?? LoadOpt<GameObject>(VNextModels + "/MapleOverhang_Hero_VNext.fbx");
            a.pfV26T5CorniceIcicles = LoadOpt<GameObject>(V18Models + "/V26_3A_T5_RockCorniceIcicles.fbx");
            a.pfV27FloatingIsland = LoadOpt<GameObject>(V18Models + "/V27_3A_FloatingCelestialIsland.fbx");
            a.pfV27CelestialPalace = LoadOpt<GameObject>(V18Models + "/V27_3A_CelestialPalaceSilhouette.fbx");
            a.pfV27SkyPillar = LoadOpt<GameObject>(V18Models + "/V27_3A_CelestialSkyPillar.fbx");
            a.pfV27CloudBridge = LoadOpt<GameObject>(V18Models + "/V27_3A_CloudSteppingArchBridge.fbx");
            a.pfV29T7PeachTree = LoadOpt<GameObject>(V18Models + "/V29_3A_T7_CelestialPeachTree.fbx");
            a.pfV29T8StarMaple = LoadOpt<GameObject>(V18Models + "/V29_3A_T8_WindSweptStarMaple.fbx");
            a.pfV30T3MountainTemple = LoadOpt<GameObject>(V18Models + "/V30_3A_T3_HardEdgeMountainTemple.fbx");
            a.pfJadeDragonWall = LoadOpt<GameObject>(VNextModels + "/JadeDragonReliefWall_VNext.fbx");
            a.pfT9DragonRamp = LoadOpt<GameObject>(VNextModels + "/T9_ImperialDragonRamp_VNext.fbx");

            a.pfV18IceCrystal = LoadOpt<GameObject>(V18Models + "/V18_T5_IceCrystalCluster.fbx");
            a.pfV18VolcanicSnag = LoadOpt<GameObject>(V18Models + "/V18_T4_VolcanicEmberSnag.fbx");
            a.pfV18HangingLantern = LoadOpt<GameObject>(V18Models + "/V18_T8_HangingJadeLantern.fbx");
            a.pfV19CourtyardBanner = LoadOpt<GameObject>(V18Models + "/V19_T3_CourtyardBanner.fbx");
            a.pfV19CraneBaluster = LoadOpt<GameObject>(V18Models + "/V19_T3_CraneBaluster.fbx");
            a.pfV19WindSnowWall = LoadOpt<GameObject>(V18Models + "/V19_T5_WindSnowWall.fbx");
            a.pfV19IcicleCurtain = LoadOpt<GameObject>(V18Models + "/V19_T5_IcicleCurtain.fbx");
            a.pfV19GroundingChannel = LoadOpt<GameObject>(V18Models + "/V19_T6_GroundingChannel.fbx");
            a.pfV19VineLanternPost = LoadOpt<GameObject>(V18Models + "/V19_T7_VineLanternPost.fbx");
            a.pfV19CorridorPlinthDrain = LoadOpt<GameObject>(V18Models + "/V19_T8_CorridorPlinthDrain.fbx");
            a.pfV19QueThreshold = LoadOpt<GameObject>(V18Models + "/V19_T9_QueThreshold.fbx");
            a.pfV20HeroJianmuTree = LoadOpt<GameObject>(V18Models + "/V20_T3_HeroJianmuTree.fbx");
            a.pfV20WovenRootBridge = LoadOpt<GameObject>(V18Models + "/V20_T3_WovenRootBridge.fbx");
            a.pfV20RealCliffIcicles = LoadOpt<GameObject>(V18Models + "/V20_T5_RealCliffIcicles.fbx");
            a.pfV20RusticSnowWall = LoadOpt<GameObject>(V18Models + "/V20_T5_RusticSnowWall.fbx");
            a.pfV20SnowDriftBanks = LoadOpt<GameObject>(V18Models + "/V20_T5_SnowDriftBanks.fbx");
            a.pfV21HeroJianmuL = LoadOpt<GameObject>(V18Models + "/V21_T3_HeroJianmuTree_L.fbx");
            a.pfV21HeroJianmuR = LoadOpt<GameObject>(V18Models + "/V21_T3_HeroJianmuTree_R.fbx");
            a.pfV21WovenRootBridge = LoadOpt<GameObject>(V18Models + "/V21_T3_WovenRootBridge.fbx");
            a.pfV21TangStoneLantern = LoadOpt<GameObject>(V18Models + "/V21_T3_TangStoneLantern.fbx");
            a.pfV22LushShrub = LoadOpt<GameObject>(V18Models + "/V22_T3_LushForestShrub.fbx");
            a.pfV22HangingLeafyVine = LoadOpt<GameObject>(V18Models + "/V22_T3_HangingLeafyVine.fbx");
            a.pfV22HillsideTree = LoadOpt<GameObject>(V18Models + "/V22_T3_HillsideCanopyTree.fbx");
            a.pfV22FernPatch = LoadOpt<GameObject>(V18Models + "/V22_T3_ForestFernPatch.fbx");
            // V24 300K Sculpted Hero Landmarks (clean standardized paths for future 1-second AI 4K texture swap!)
            a.pfV24StoneLion = LoadOpt<GameObject>(V18Models + "/V24_T9_ImperialStoneLion.fbx");
            a.pfV24DragonBrazier = LoadOpt<GameObject>(V18Models + "/V24_T4_DragonBronzeBrazier.fbx");
            a.pfV24SnowPavilion = LoadOpt<GameObject>(V18Models + "/V24_T5_FrostPeakPavilion.fbx");
            a.pfV24JianmuHall = LoadOpt<GameObject>(V18Models + "/V24_T3_HillsideJianmuHall.fbx");
            a.pfV24TangLantern = LoadOpt<GameObject>(V18Models + "/V24_T3_CarvedTangLantern.fbx");
            a.pfV24DragonRamp = LoadOpt<GameObject>(V18Models + "/V24_T9_ImperialDragonRamp.fbx");

            // Auto-measure native Unity axis orientations for V6/V7/V11 prefabs
            a.flatRailLen = 2.36f;
            a.flatRailAlongZ = a.pfFlatRailV11 ? MeasureIsAlongZ(a.pfFlatRailV11) : true;
            a.stairFlipYaw = (a.pfStairV7 && MeasureBoundsCenterZ(a.pfStairV7) < -0.5f) ? 180f : 0f;
            a.landFlipYaw = (a.pfLandingV7 && MeasureBoundsCenterZ(a.pfLandingV7) < -0.5f) ? 180f : 0f;
            a.railFlipYaw = (a.pfSlopedRailV11 && MeasureBoundsCenterZ(a.pfSlopedRailV11) < -0.5f) ? 180f : 0f;
            a.wallFlipYaw = (a.pfWallV6 && MeasureBoundsCenterZ(a.pfWallV6) > 0.2f) ? 180f : 0f;
            a.gateFlipYaw = 180f;
            return a;
        }

        // =========================================================================
        // 100% Native URP 14 Photorealistic Material Factory (ALL 7 TIERS!)
        // =========================================================================
        static V18Mats BuildAllURPMaterials()
        {
            var shPbr = Shader.Find("Zaomeng/NineHeaven/RealistPBR_URP");
            var shFol = Shader.Find("Zaomeng/NineHeaven/LivingFoliage_URP");
            var shIce = Shader.Find("Zaomeng/NineHeaven/GlacialIce_URP");
            var shFlame = Shader.Find("Zaomeng/NineHeaven/BeaconFlame_URP");
            var shCloud = Shader.Find("Zaomeng/NineHeaven/VolumetricCloudWisp_URP");
            var shSea = Shader.Find("Zaomeng/NineHeaven/SoftCloudSea_URP");
            var shSky = Shader.Find("Zaomeng/NineHeaven/PanoramaSky_URP");
            var shWater = Shader.Find("Zaomeng/NineHeaven/WaterfallCascade_URP");
            var shGodRay = Shader.Find("Zaomeng/NineHeaven/GodRay_URP");
            var shLit = Shader.Find("Universal Render Pipeline/Lit");

            if (!shPbr || !shFol || !shIce || !shFlame || !shSky || !shLit)
                throw new Exception($"[V18_URP] Missing critical URP shader! pbr={shPbr} fol={shFol} ice={shIce} flame={shFlame} sky={shSky} lit={shLit}");

            var skyJadeTex = LoadVNextTex("T_VNext_T7_JadeSky_Panorama.png");
            var skyVolcTex = LoadVNextTex("T_VNext_T4_VolcanicSky_Panorama.png") ?? skyJadeTex;
            var skyFrostTex = LoadVNextTex("T_VNext_T5_FrostSky_Panorama.png") ?? skyJadeTex;
            var skyStormTex = LoadVNextTex("T_V25_T6_StormSky_Clean.png") ?? LoadVNextTex("T_VNext_T6_StormSky_Panorama.png") ?? skyJadeTex;
            var skySunsetTex = LoadVNextTex("T_VNext_T9_SunsetSky_Panorama.png") ?? skyJadeTex;

            var m = new V18Mats();

            // --- T3 JIANMU FOREST (Clean Pale Warm-Grey Ancient Granite Flags + Subtle Crevice Moss ONLY — ZERO Green Ground Wash!) ---
            m.t3MossFloor = MakeURPPbr("M_V18_T3_MossFloor", shPbr, V6Tex + "/T_V7_AncientCrackedFlagstones", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.95f, 0.92f, 0.87f, 1f));
                mat.SetFloat("_Desaturate", 0.46f); mat.SetFloat("_AlbedoLift", 1.24f);
                mat.SetFloat("_TileScale", 0.28f); mat.SetFloat("_BumpScale", 1.50f); mat.SetFloat("_ParallaxStrength", 0.022f);
                mat.SetColor("_CreviceColor", new Color(0.24f, 0.23f, 0.19f, 1f)); mat.SetFloat("_CreviceStrength", 0.44f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.30f, 0.16f, 1f)); mat.SetFloat("_TopAmount", 0.05f); mat.SetFloat("_TopThreshold", 0.72f);
                mat.SetColor("_EdgeLitterColor", new Color(0.42f, 0.28f, 0.14f, 1f)); mat.SetFloat("_EdgeLitterStrength", 0.48f);
                mat.SetFloat("_Wetness", 0.22f); mat.SetFloat("_PuddleScale", 0.20f); mat.SetFloat("_PuddleThresh", 0.72f);
                mat.SetFloat("_PuddleStrength", 0.36f); mat.SetFloat("_PuddleMaskBoost", 0.45f);
            });
            m.t3MossStair = MakeURPPbr("M_V18_T3_MossStair", shPbr, V6Tex + "/T_V6_PH_CastleSlates", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.95f, 0.92f, 0.88f, 1f));
                mat.SetFloat("_Desaturate", 0.48f); mat.SetFloat("_AlbedoLift", 1.26f);
                mat.SetFloat("_TileScale", 0.30f); mat.SetFloat("_BumpScale", 1.48f); mat.SetFloat("_VerticalDarken", 0.20f);
                mat.SetColor("_CreviceColor", new Color(0.24f, 0.23f, 0.19f, 1f)); mat.SetFloat("_CreviceStrength", 0.42f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.30f, 0.16f, 1f)); mat.SetFloat("_TopAmount", 0.06f); mat.SetFloat("_TopThreshold", 0.72f);
                mat.SetFloat("_Wetness", 0.18f); mat.SetFloat("_PuddleThresh", 0.76f); mat.SetFloat("_PuddleStrength", 0.22f);
            });
            m.t3MossWall = MakeURPPbr("M_V18_T3_MossWall", shPbr, V6Tex + "/T_V6_PH_BrickMoss", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.95f, 0.93f, 0.89f, 1f));
                mat.SetFloat("_Desaturate", 0.48f); mat.SetFloat("_AlbedoLift", 1.28f);
                mat.SetFloat("_TileScale", 0.24f); mat.SetFloat("_BumpScale", 1.45f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.36f, 0.14f, 1f)); mat.SetFloat("_TopAmount", 0.28f); mat.SetFloat("_TopThreshold", 0.56f);
                mat.SetFloat("_SHFloor", 0.86f);
            });
            m.t3MossRail = MakeURPPbr("M_V18_T3_MossRail", shPbr, V6Tex + "/T_V11_LotusRail_Official", skyJadeTex, mat =>
            {
                // Sunlit pale weathered mossy limestone balustrade (clear corrupt black Cycles petal AO -> crisp sunlit lotus buds!)
                mat.SetTexture("_OcclusionMap", null);
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetColor("_Color", new Color(0.98f, 0.96f, 0.91f, 1f));
                mat.SetFloat("_Desaturate", 0.34f); mat.SetFloat("_AlbedoLift", 1.34f);
                mat.SetFloat("_BumpScale", 1.25f); mat.SetFloat("_GlossScale", 0.26f);
                mat.SetFloat("_CreviceStrength", 0.24f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.36f, 0.14f, 1f)); mat.SetFloat("_TopAmount", 0.26f); mat.SetFloat("_TopThreshold", 0.56f);
                mat.SetFloat("_SHFloor", 0.88f);
            });
            m.t3MossCliff = MakeURPPbr("M_V18_T3_MossCliff", shPbr, V6Tex + "/T_V6_PH_CliffSide", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.88f, 0.90f, 0.88f, 1f));
                mat.SetFloat("_Desaturate", 0.82f); mat.SetFloat("_AlbedoLift", 1.32f);
                mat.SetFloat("_TileScale", 0.14f); mat.SetFloat("_AntiTileBlend", 0.36f); mat.SetFloat("_BumpScale", 1.50f);
                mat.SetColor("_TopColor", new Color(0.22f, 0.30f, 0.15f, 1f)); mat.SetFloat("_TopAmount", 0.34f); mat.SetFloat("_TopThreshold", 0.56f);
            });
            m.t3FarPeak = MakeURPPbr("M_V18_T3_FarPeak", shPbr, V6Tex + "/T_V6_PH_AerialRocks", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.84f, 0.90f, 0.94f, 1f));
                mat.SetFloat("_Desaturate", 0.78f); mat.SetFloat("_AlbedoLift", 1.38f);
                mat.SetFloat("_TileScale", 0.06f); mat.SetFloat("_AntiTileBlend", 0.38f);
                mat.SetColor("_TopColor", new Color(0.22f, 0.31f, 0.17f, 1f)); mat.SetFloat("_TopAmount", 0.38f); mat.SetFloat("_TopThreshold", 0.54f);
            });
            m.t3AncientBark = MakeURPPbr("M_V18_T3_AncientBark", shPbr, V18Tex + "/T_V21_BanyanBark", skyJadeTex, mat =>
            {
                // Luminous weathered umber-taupe fibrous banyan bark + velvety top moss (calibrated specifically for post-OptiX GPU GI shadow readability!)
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetColor("_Color", new Color(0.84f, 0.76f, 0.66f, 1f));
                mat.SetFloat("_Desaturate", 0.12f); mat.SetFloat("_AlbedoLift", 1.18f);
                mat.SetFloat("_BumpScale", 1.85f); mat.SetFloat("_ParallaxStrength", 0.024f);
                mat.SetFloat("_GlossScale", 0.14f); mat.SetFloat("_Wetness", 0.06f);
                mat.SetColor("_CreviceColor", new Color(0.18f, 0.15f, 0.12f, 1f)); mat.SetFloat("_CreviceStrength", 0.44f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.35f, 0.13f, 1f)); mat.SetFloat("_TopAmount", 0.46f); mat.SetFloat("_TopThreshold", 0.50f);
                mat.SetFloat("_SHFloor", 0.88f);
            });
            // Rich lush deep emerald-olive broadleaf crown with subtle warm golden-green backlit rim (ZERO neon lime-yellow!)
            m.t3JianmuLeaves = MakeFoliageURP("M_V18_T3_JianmuLeaves", shFol, V18Tex + "/T_V21_JianmuBranch", new Color(0.70f, 0.78f, 0.60f, 1f), new Color(0.46f, 0.58f, 0.16f, 1f), 0.24f, 0.14f, 0.32f);
            m.t3JianmuLeaves.SetFloat("_NormalUpBias", 0.36f);
            m.t3JianmuLeaves.SetColor("_NeedleRimColor", new Color(0.72f, 0.78f, 0.48f, 1f));
            m.t3JianmuLeaves.SetFloat("_NeedleRimStrength", 0.14f);
            // Sunlit vibrant woodland understory shrubs, cliff vines & hillside canopy leaves (live wind + Wukong player-bend!)
            m.t3LushShrubLeaves = MakeFoliageURP("M_V22_T3_LushShrubLeaves", shFol, V18Tex + "/T_V21_JianmuBranch", new Color(0.78f, 0.88f, 0.62f, 1f), new Color(0.56f, 0.68f, 0.20f, 1f), 0.32f, 0.10f, 0.30f);
            m.t3LushShrubLeaves.SetFloat("_NormalUpBias", 0.48f);
            m.t3LushShrubLeaves.SetColor("_NeedleRimColor", new Color(0.78f, 0.86f, 0.52f, 1f));
            m.t3LushShrubLeaves.SetFloat("_NeedleRimStrength", 0.18f);
            m.t3LushShrubLeaves.SetFloat("_WindStrength", 0.46f);
            m.t3LushShrubLeaves.SetFloat("_PlayerBendStrength", 0.78f);

            // V23 2K Cycles-baked serrated lacy pinnate woodland fern frond (LIVE WIND + WUKONG PLAYER PARTING + BACKLIT SSS!)
            m.t3LushFernMat = MakeFoliageURP("M_V22_T3_LushFernPatch", shFol, V18Tex + "/T_V23_WoodlandFern", new Color(0.88f, 0.96f, 0.76f, 1f), new Color(0.54f, 0.70f, 0.18f, 1f), 0.34f, 0.08f, 0.32f);
            m.t3LushFernMat.SetFloat("_NormalUpBias", 0.50f);
            m.t3LushFernMat.SetFloat("_WindStrength", 0.58f);
            m.t3LushFernMat.SetFloat("_WindSpeed", 1.65f);
            m.t3LushFernMat.SetFloat("_FlutterAmp", 0.048f);
            m.t3LushFernMat.SetFloat("_PlayerBendStrength", 0.95f);

            // ALL Poly Haven 3D ferns, meadow grass & low shrubs upgraded to LIVE DYNAMIC LivingFoliage_URP (Height-Pinned Root Lock + Travelling Wind Waves + Wukong Player Bend!)
            m.t3PhFern  = MakePHFoliageURP("M_V22_T3_PH_Fern",  shFol, "fern_02",         new Color(0.68f, 0.84f, 0.46f, 1f), 0.55f);
            m.t3PhGrass = MakePHFoliageURP("M_V22_T3_PH_Grass", shFol, "grass_medium_01", new Color(0.72f, 0.86f, 0.48f, 1f), 0.45f);
            m.t3PhShrub = MakePHFoliageURP("M_V22_T3_PH_Shrub", shFol, "shrub_02",        new Color(0.64f, 0.80f, 0.44f, 1f), 1.05f);
            m.t3TempleTimber = MakeURPPbr("M_V18_T3_TempleTimber", shPbr, V2Tex + "/T_PineBark", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.46f, 0.40f, 0.33f, 1f));
                mat.SetFloat("_TileScale", 0.42f); mat.SetFloat("_TopAmount", 0.24f); mat.SetFloat("_GlossScale", 0.24f);
            });
            m.t3DarkRoofTile = MakeURPPbr("M_V18_T3_DarkRoofTile", shPbr, V6Tex + "/T_V6_PH_ClayRoof", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.34f, 0.37f, 0.40f, 1f));
                mat.SetFloat("_Desaturate", 0.60f); mat.SetFloat("_TileScale", 0.55f); mat.SetFloat("_TopAmount", 0.28f);
            });
            m.t3AgedWood = MakeURPPbr("M_V18_T3_AgedWood", shPbr, V2Tex + "/T_PineBark", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.32f, 0.24f, 0.18f, 1f));
                mat.SetFloat("_TileScale", 0.48f); mat.SetFloat("_TopAmount", 0.12f); mat.SetFloat("_GlossScale", 0.22f);
            });

            // --- T4 FLAME BEACON (COLD ASH-CHARCOAL SLATE BASALT -> MAXIMUM COLD-VS-HOT CONTRAST AGAINST FIRE & LAVA! EXACT T4.png!) ---
            m.t4BasaltFloor = MakeURPPbr("M_V18_T4_BasaltFloor", shPbr, V6Tex + "/T_V7_AncientCrackedFlagstones", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.68f, 0.71f, 0.76f, 1f));
                mat.SetFloat("_Desaturate", 0.94f); mat.SetFloat("_AlbedoLift", 1.18f);
                mat.SetFloat("_TileScale", 0.28f); mat.SetFloat("_BumpScale", 1.55f); mat.SetFloat("_ParallaxStrength", 0.022f);
                mat.SetColor("_CreviceColor", new Color(0.18f, 0.19f, 0.21f, 1f)); mat.SetFloat("_CreviceStrength", 0.54f); mat.SetFloat("_CrackStrength", 0.52f);
                mat.SetColor("_EdgeLitterColor", new Color(0.42f, 0.17f, 0.11f, 1f)); mat.SetFloat("_EdgeLitterStrength", 0.34f);
                mat.SetColor("_TopColor", new Color(0.58f, 0.60f, 0.64f, 1f)); mat.SetFloat("_TopAmount", 0.14f); mat.SetFloat("_TopThreshold", 0.66f);
                mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_Wetness", 0.24f); mat.SetFloat("_GlossScale", 0.38f);
            });
            m.t4BasaltStair = MakeURPPbr("M_V18_T4_BasaltStair", shPbr, V6Tex + "/T_V6_PH_CastleSlates", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.70f, 0.73f, 0.78f, 1f));
                mat.SetFloat("_Desaturate", 0.94f); mat.SetFloat("_AlbedoLift", 1.22f);
                mat.SetFloat("_TileScale", 0.30f); mat.SetFloat("_BumpScale", 1.50f); mat.SetFloat("_VerticalDarken", 0.22f);
                mat.SetColor("_CreviceColor", new Color(0.18f, 0.19f, 0.21f, 1f)); mat.SetFloat("_CreviceStrength", 0.52f);
                mat.SetColor("_TopColor", new Color(0.60f, 0.62f, 0.66f, 1f)); mat.SetFloat("_TopAmount", 0.14f); mat.SetFloat("_TopThreshold", 0.64f);
                mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_Wetness", 0.22f);
            });
            m.t4BasaltWall = MakeURPPbr("M_V18_T4_BasaltWall", shPbr, V6Tex + "/T_V7_AncientViaductMasonry", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.66f, 0.69f, 0.74f, 1f));
                mat.SetFloat("_Desaturate", 0.94f); mat.SetFloat("_AlbedoLift", 1.18f);
                mat.SetFloat("_TileScale", 0.26f); mat.SetFloat("_BumpScale", 1.50f);
                mat.SetColor("_CreviceColor", new Color(0.18f, 0.19f, 0.21f, 1f));
                mat.SetColor("_TopColor", new Color(0.56f, 0.59f, 0.63f, 1f)); mat.SetFloat("_TopAmount", 0.14f);
                mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_Wetness", 0.18f);
            });
            m.t4BasaltCliff = MakeURPPbr("M_V18_T4_BasaltCliff", shPbr, V6Tex + "/T_V6_PH_CliffSide", skyStormTex, mat =>
            {
                // Sculpted cool volcanic basalt slate with mineral rim readability (eliminates flat charcoal-black right cliff in T4 Look-Back!)
                mat.SetColor("_Color", new Color(0.68f, 0.72f, 0.78f, 1f));
                mat.SetFloat("_Desaturate", 0.90f); mat.SetFloat("_AlbedoLift", 1.28f);
                mat.SetFloat("_TileScale", 0.14f); mat.SetFloat("_AntiTileBlend", 0.36f); mat.SetFloat("_BumpScale", 1.55f);
                mat.SetFloat("_GlossScale", 0.44f);
                mat.SetColor("_CreviceColor", new Color(0.20f, 0.22f, 0.26f, 1f));
                mat.SetFloat("_CreviceStrength", 0.42f);
                mat.SetColor("_TopColor", new Color(0.56f, 0.60f, 0.66f, 1f)); mat.SetFloat("_TopAmount", 0.18f);
                mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_Wetness", 0.22f);
                mat.SetFloat("_SHFloor", 0.78f);
            });
            m.t4BasaltLava = MakeURPPbr("M_V18_T4_BasaltLava", shPbr, V6Tex + "/T_V6_PH_CliffSide", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.48f, 0.51f, 0.56f, 1f));
                mat.SetFloat("_Desaturate", 0.96f); mat.SetFloat("_AlbedoLift", 1.06f);
                mat.SetFloat("_TileScale", 0.16f); mat.SetFloat("_BumpScale", 1.65f);
                mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.0f); mat.SetFloat("_Wetness", 0.14f);
                // Crisp molten crimson-orange lava veins slicing starkly through COLD CHARCOAL basalt (EXACT T4.png!)
                mat.SetFloat("_EmberStrength", 2.65f);
                mat.SetColor("_EmberCoreColor", new Color(3.6f, 0.56f, 0.04f, 1f));
                mat.SetColor("_EmberEdgeColor", new Color(1.20f, 0.11f, 0.01f, 1f));
                mat.SetFloat("_EmberScale", 0.34f);
                mat.SetFloat("_EmberThresh", 0.65f);
            });
            m.t4FarPeak = MakeURPPbr("M_V18_T4_FarPeak", shPbr, V6Tex + "/T_V6_PH_AerialRocks", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.50f, 0.54f, 0.60f, 1f));
                mat.SetFloat("_Desaturate", 0.94f); mat.SetFloat("_AlbedoLift", 1.12f);
                mat.SetFloat("_TileScale", 0.06f); mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.0f);
            });
            m.t4ScorchedWall = MakeURPPbr("M_V18_T4_ScorchedWall", shPbr, V6Tex + "/T_V6_PeelingTerracotta", skyVolcTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.56f, 0.28f, 0.22f, 1f));
                mat.SetFloat("_Desaturate", 0.25f); mat.SetFloat("_AlbedoLift", 0.86f);
                mat.SetFloat("_TileScale", 0.36f); mat.SetFloat("_BumpScale", 1.55f); mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.08f);
            });
            m.t4CharredTimber = MakeURPPbr("M_V18_T4_CharredTimber", shPbr, V2Tex + "/T_PineBark", skyVolcTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.24f, 0.19f, 0.17f, 1f));
                mat.SetFloat("_Desaturate", 0.45f); mat.SetFloat("_TileScale", 0.45f); mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.0f);
            });
            m.t4AshRoof = MakeURPPbr("M_V18_T4_AshRoof", shPbr, V6Tex + "/T_V6_PH_ClayRoof", skyVolcTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.28f, 0.28f, 0.31f, 1f));
                mat.SetFloat("_Desaturate", 0.75f); mat.SetFloat("_TileScale", 0.55f); mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.12f);
            });
            m.t4CrimsonMaple = MakeFoliageURP("M_V18_T4_CrimsonMaple", shFol, V18Tex + "/T_V18_CrimsonMaple", new Color(0.95f, 0.86f, 0.82f, 1f), new Color(0.55f, 0.14f, 0.06f, 1f), 0.26f, 0.06f, 0.30f);
            m.t4CharredBark = MakeURPPbr("M_V18_T4_CharredBark", shPbr, V2Tex + "/T_PineBark", skyVolcTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.22f, 0.20f, 0.19f, 1f));
                mat.SetFloat("_Desaturate", 0.65f); mat.SetFloat("_TileScale", 0.50f); mat.SetFloat("_BumpScale", 1.75f);
                mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.0f);
                mat.SetFloat("_EmberStrength", 0.65f); mat.SetFloat("_EmberScale", 0.55f); mat.SetFloat("_EmberThresh", 0.84f);
            });
            m.t4FlameCore = SaveMat("M_V18_T4_FlameCore", shFlame, mat =>
            {
                mat.SetFloat("_SmokeMode", 0.0f);
                mat.SetColor("_CoreColor", new Color(3.8f, 1.65f, 0.35f, 1f));
                mat.SetColor("_OuterColor", new Color(1.75f, 0.34f, 0.06f, 1f));
                mat.SetFloat("_Speed", 1.55f); mat.SetFloat("_Opacity", 0.96f);
            });
            m.t4SmokePlume = SaveMat("M_V18_T4_SmokePlume", shFlame, mat =>
            {
                mat.SetFloat("_SmokeMode", 1.0f);
                mat.SetColor("_SmokeColor", new Color(0.18f, 0.16f, 0.17f, 1f));
                mat.SetColor("_OuterColor", new Color(1.35f, 0.36f, 0.08f, 1f));
                mat.SetFloat("_Speed", 0.85f); mat.SetFloat("_Opacity", 0.96f);
            });

            // --- T5 FROST PEAK (Photoreal Alpine Weathered Grey Granite + Matte Powdery Snow + Clear Silver-White Waterfall Glass Ice!) ---
            m.t5SnowFloor = MakeURPPbr("M_V18_T5_SnowFloor", shPbr, V6Tex + "/T_V7_AncientCrackedFlagstones", skyFrostTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.76f, 0.78f, 0.80f, 1f));
                mat.SetFloat("_Desaturate", 0.76f); mat.SetFloat("_AlbedoLift", 1.24f);
                mat.SetFloat("_TileScale", 0.30f); mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.0f);
                mat.SetFloat("_Wetness", 0.32f); mat.SetFloat("_CreviceStrength", 0.42f);
                // Subtle snow dusting in stone mortar while real 3D V20_T5_SnowDriftBanks pile naturally along edges!
                mat.SetFloat("_CenterWearBoost", 0.86f); mat.SetFloat("_PathHalfWidth", 2.9f);
                mat.SetFloat("_SnowStrength", 0.58f); mat.SetFloat("_SnowThresh", 0.66f); mat.SetFloat("_SnowDriftScale", 0.24f);
                mat.SetColor("_SnowColor", new Color(0.93f, 0.95f, 0.98f, 1f));
                mat.SetColor("_SnowShadowColor", new Color(0.70f, 0.77f, 0.86f, 1f));
                mat.SetFloat("_SnowSparkle", 0.10f);
                mat.SetFloat("_SHFloor", 0.86f);
            });
            m.t5SnowStair = MakeURPPbr("M_V18_T5_SnowStair", shPbr, V6Tex + "/T_V6_PH_CastleSlates", skyFrostTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.76f, 0.78f, 0.81f, 1f));
                mat.SetFloat("_Desaturate", 0.74f); mat.SetFloat("_AlbedoLift", 1.24f);
                mat.SetFloat("_TileScale", 0.30f); mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.0f);
                mat.SetFloat("_CenterWearBoost", 0.84f); mat.SetFloat("_CreviceStrength", 0.42f);
                mat.SetFloat("_SnowStrength", 0.56f); mat.SetFloat("_SnowThresh", 0.66f); mat.SetFloat("_SnowDriftScale", 0.24f);
                mat.SetColor("_SnowColor", new Color(0.93f, 0.95f, 0.98f, 1f));
                mat.SetColor("_SnowShadowColor", new Color(0.70f, 0.77f, 0.86f, 1f)); mat.SetFloat("_SnowSparkle", 0.14f);
                mat.SetFloat("_SHFloor", 0.86f);
            });
            m.t5SnowWall = MakeURPPbr("M_V18_T5_SnowWall", shPbr, V6Tex + "/T_V6_PH_BrokenWall", skyFrostTex, mat =>
            {
                // Natural weathered grey-brown alpine fieldstone rubble (EXACT T5.png left wall — ZERO black bricks!)
                mat.SetColor("_Color", new Color(0.84f, 0.83f, 0.81f, 1f));
                mat.SetFloat("_Desaturate", 0.52f); mat.SetFloat("_AlbedoLift", 1.30f);
                mat.SetFloat("_TileScale", 0.32f); mat.SetFloat("_CreviceStrength", 0.34f); mat.SetFloat("_LichenAmount", 0.08f); mat.SetFloat("_TopAmount", 0.0f);
                mat.SetFloat("_SnowStrength", 0.85f); mat.SetFloat("_SnowThresh", 0.58f); mat.SetFloat("_SnowDriftScale", 0.22f);
                mat.SetColor("_SnowColor", new Color(0.93f, 0.95f, 0.98f, 1f));
                mat.SetColor("_SnowShadowColor", new Color(0.70f, 0.77f, 0.86f, 1f)); mat.SetFloat("_SnowSparkle", 0.12f);
                mat.SetFloat("_SHFloor", 0.86f);
            });
            m.t5SnowCliff = MakeURPPbr("M_V18_T5_SnowCliff", shPbr, V6Tex + "/T_V6_PH_CliffSide", skyFrostTex, mat =>
            {
                // Real weathered alpine granite cliffs (soft mid-grey stone + powdery ledge snow — ZERO black charcoal zebra!)
                mat.SetColor("_Color", new Color(0.76f, 0.79f, 0.83f, 1f));
                mat.SetFloat("_Desaturate", 0.74f); mat.SetFloat("_AlbedoLift", 1.32f);
                mat.SetFloat("_TileScale", 0.14f); mat.SetFloat("_AntiTileBlend", 0.34f); mat.SetFloat("_CreviceStrength", 0.30f); mat.SetFloat("_LichenAmount", 0.04f); mat.SetFloat("_TopAmount", 0.0f);
                mat.SetFloat("_SnowStrength", 0.90f); mat.SetFloat("_SnowThresh", 0.54f); mat.SetFloat("_SnowDriftScale", 0.14f);
                mat.SetColor("_SnowColor", new Color(0.93f, 0.95f, 0.98f, 1f));
                mat.SetColor("_SnowShadowColor", new Color(0.68f, 0.76f, 0.86f, 1f)); mat.SetFloat("_SnowSparkle", 0.14f);
                mat.SetFloat("_SHFloor", 0.86f);
            });
            m.t5SnowFarPeak = MakeURPPbr("M_V18_T5_SnowFarPeak", shPbr, V6Tex + "/T_V6_PH_AerialRocks", skyFrostTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.78f, 0.83f, 0.89f, 1f));
                mat.SetFloat("_Desaturate", 0.72f); mat.SetFloat("_AlbedoLift", 1.36f);
                mat.SetFloat("_TileScale", 0.06f); mat.SetFloat("_CreviceStrength", 0.24f); mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.0f);
                mat.SetFloat("_SnowStrength", 0.95f); mat.SetFloat("_SnowThresh", 0.44f); mat.SetFloat("_SnowDriftScale", 0.06f);
                mat.SetColor("_SnowColor", new Color(0.94f, 0.96f, 0.99f, 1f));
                mat.SetColor("_SnowShadowColor", new Color(0.70f, 0.78f, 0.88f, 1f));
                mat.SetFloat("_SHFloor", 0.88f);
            });
            m.t5SnowRoof = MakeURPPbr("M_V18_T5_SnowRoof", shPbr, V6Tex + "/T_V6_PH_ClayRoof", skyFrostTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.32f, 0.36f, 0.42f, 1f));
                mat.SetFloat("_Desaturate", 0.72f); mat.SetFloat("_TileScale", 0.55f); mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.0f);
                mat.SetFloat("_SnowStrength", 1.35f); mat.SetFloat("_SnowThresh", 0.28f); mat.SetFloat("_SnowDriftScale", 0.22f);
                mat.SetColor("_SnowShadowColor", new Color(0.58f, 0.74f, 0.92f, 1f)); mat.SetFloat("_SnowSparkle", 0.42f);
            });
            m.t5FrostTimber = MakeURPPbr("M_V18_T5_FrostTimber", shPbr, V2Tex + "/T_PineBark", skyFrostTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.32f, 0.27f, 0.25f, 1f));
                mat.SetFloat("_TileScale", 0.42f); mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.0f);
                mat.SetFloat("_SnowStrength", 0.62f); mat.SetFloat("_SnowThresh", 0.56f);
            });
            m.t5SnowBark = MakeURPPbr("M_V18_T5_SnowBark", shPbr, V2Tex + "/T_PineBark", skyFrostTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.40f, 0.39f, 0.41f, 1f));
                mat.SetFloat("_TileScale", 0.42f); mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.0f);
                mat.SetFloat("_SnowStrength", 1.05f); mat.SetFloat("_SnowThresh", 0.36f);
            });
            m.t5SnowPineNeedles = MakeFoliageURP("M_V18_T5_SnowPineNeedles", shFol, V6Tex + "/T_V13_MacroPineTuft", new Color(0.92f, 0.96f, 1.00f, 1f), new Color(0.76f, 0.86f, 0.96f, 1f), 0.24f, 0.38f, 0.30f, snowFrost: 0.88f);
            m.t5GlacialIce = SaveMat("M_V18_T5_GlacialIce", shIce, mat =>
            {
                var n = LoadV6Tex("T_V6_PH_CliffSide_normal.png");
                if (n) mat.SetTexture("_BumpMap", n);
                // Clear silver-white frosted mountain waterfall ice (dark cliff rock shows cleanly through thin transparent glass glaze — ZERO baby-blue plastic!)
                mat.SetColor("_IceColor", new Color(0.79f, 0.83f, 0.87f, 1f));
                mat.SetColor("_FrostColor", new Color(0.95f, 0.97f, 0.99f, 1f));
                mat.SetFloat("_TileScale", 0.38f); mat.SetFloat("_BumpScale", 1.15f);
                mat.SetFloat("_Smoothness", 0.92f); mat.SetFloat("_FresnelGlow", 0.24f); mat.SetFloat("_Opacity", 0.60f);
            });
            m.t5SnowCapPure = MakeURPPbr("M_V19_T5_SnowCapPure", shPbr, V6Tex + "/T_V6_PH_CastleSlates", skyFrostTex, mat =>
            {
                // Real matte powdery snow with subtle micro-grain bump & alpine blue-grey shadow contour (NEVER flat blown-out #FFFFFF!)
                mat.SetColor("_Color", new Color(0.86f, 0.89f, 0.94f, 1f));
                mat.SetFloat("_Desaturate", 0.65f); mat.SetFloat("_AlbedoLift", 1.06f);
                mat.SetFloat("_TileScale", 0.42f); mat.SetFloat("_BumpScale", 0.88f);
                mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.0f); mat.SetFloat("_CreviceStrength", 0.14f); mat.SetFloat("_CrackStrength", 0.08f);
                mat.SetFloat("_SnowStrength", 1.25f); mat.SetFloat("_SnowThresh", 0.04f); mat.SetFloat("_SnowDriftScale", 0.24f);
                mat.SetColor("_SnowColor", new Color(0.92f, 0.94f, 0.97f, 1f));
                mat.SetColor("_SnowShadowColor", new Color(0.64f, 0.72f, 0.83f, 1f));
                mat.SetFloat("_SnowSparkle", 0.12f); mat.SetFloat("_SHFloor", 0.84f);
            });

            // --- T6 THUNDER MARSH (Rain-Slick Mirror Puddles + Oxidized Verdigris Bronze!) ---
            m.t6WetFloor = MakeURPPbr("M_V18_T6_WetFloor", shPbr, V6Tex + "/T_V7_AncientCrackedFlagstones", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.66f, 0.65f, 0.62f, 1f));
                mat.SetFloat("_Desaturate", 0.38f); mat.SetFloat("_AlbedoLift", 0.96f);
                mat.SetFloat("_TileScale", 0.30f); mat.SetFloat("_BumpScale", 1.55f); mat.SetFloat("_CreviceStrength", 0.68f);
                mat.SetFloat("_TopAmount", 0.20f); mat.SetFloat("_Wetness", 0.72f);
                mat.SetFloat("_PuddleScale", 0.22f); mat.SetFloat("_PuddleThresh", 0.61f);
                mat.SetFloat("_PuddleStrength", 1.38f); mat.SetFloat("_PuddleMaskBoost", 0.74f);
                mat.SetColor("_SkyReflTint", new Color(0.84f, 0.88f, 0.94f, 1f));
            });
            m.t6WetStair = MakeURPPbr("M_V18_T6_WetStair", shPbr, V6Tex + "/T_V6_PH_CastleSlates", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.68f, 0.67f, 0.63f, 1f));
                mat.SetFloat("_Desaturate", 0.42f); mat.SetFloat("_TileScale", 0.30f); mat.SetFloat("_VerticalDarken", 0.30f);
                mat.SetFloat("_Wetness", 0.68f); mat.SetFloat("_PuddleThresh", 0.66f); mat.SetFloat("_PuddleStrength", 0.85f);
            });
            m.t6StormWall = MakeURPPbr("M_V18_T6_StormWall", shPbr, V6Tex + "/T_V7_AncientViaductMasonry", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.68f, 0.68f, 0.66f, 1f));
                mat.SetFloat("_Desaturate", 0.48f); mat.SetFloat("_TileScale", 0.26f); mat.SetFloat("_LichenAmount", 0.06f); mat.SetFloat("_Wetness", 0.44f);
            });
            m.t6StormCliff = MakeURPPbr("M_V18_T6_StormCliff", shPbr, V6Tex + "/T_V6_PH_CliffSide", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.62f, 0.66f, 0.72f, 1f));
                mat.SetFloat("_Desaturate", 0.80f); mat.SetFloat("_AlbedoLift", 1.12f);
                mat.SetFloat("_TileScale", 0.14f); mat.SetFloat("_AntiTileBlend", 0.34f); mat.SetFloat("_GlossScale", 0.32f);
                mat.SetFloat("_LichenAmount", 0.05f);
                mat.SetColor("_TopColor", new Color(0.20f, 0.26f, 0.15f, 1f)); mat.SetFloat("_TopAmount", 0.32f); mat.SetFloat("_Wetness", 0.12f);
            });
            m.t6StormFarPeak = MakeURPPbr("M_V18_T6_StormFarPeak", shPbr, V6Tex + "/T_V6_PH_AerialRocks", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.56f, 0.62f, 0.68f, 1f));
                mat.SetFloat("_Desaturate", 0.62f); mat.SetFloat("_TileScale", 0.06f); mat.SetFloat("_LichenAmount", 0.04f); mat.SetFloat("_TopAmount", 0.28f);
            });
            m.t6BronzePillar = MakeURPPbr("M_V18_T6_BronzePillar", shPbr, Kit + "/Tier6/T6_ThunderPillar/T6_ThunderPillar", skyStormTex, mat =>
            {
                mat.SetFloat("_UseMeshUV", 1.0f);
                // Weathered carved storm-slate pillar with restrained antique verdigris patina (ZERO painted emerald green!)
                mat.SetColor("_Color", new Color(0.68f, 0.70f, 0.67f, 1f));
                mat.SetFloat("_Desaturate", 0.56f); mat.SetFloat("_AlbedoLift", 1.18f);
                mat.SetFloat("_BumpScale", 1.35f); mat.SetFloat("_GlossScale", 0.62f); mat.SetFloat("_MetalBoost", 0.36f);
                mat.SetFloat("_LichenAmount", 0.0f);
                mat.SetColor("_CreviceColor", new Color(0.20f, 0.27f, 0.24f, 1f)); mat.SetFloat("_CreviceStrength", 0.48f);
                mat.SetColor("_TopColor", new Color(0.32f, 0.39f, 0.34f, 1f)); mat.SetFloat("_TopAmount", 0.20f); mat.SetFloat("_Wetness", 0.48f);
            });
            m.t6VerdigrisBronze = MakeURPPbr("M_V18_T6_VerdigrisBronze", shPbr, V6Tex + "/T_V6_PH_CliffSide", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.46f, 0.56f, 0.50f, 1f));
                mat.SetFloat("_Desaturate", 0.44f); mat.SetFloat("_AlbedoLift", 1.15f);
                mat.SetFloat("_TileScale", 0.42f); mat.SetFloat("_MetalBoost", 0.58f); mat.SetFloat("_GlossScale", 0.72f);
                mat.SetColor("_CreviceColor", new Color(0.18f, 0.30f, 0.26f, 1f)); mat.SetFloat("_CreviceStrength", 0.46f); mat.SetFloat("_Wetness", 0.52f);
            });
            m.t6BaguaDark = MakeURPPbr("M_V18_T6_BaguaDark", shPbr, V6Tex + "/T_V7_AncientCrackedFlagstones", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.32f, 0.34f, 0.38f, 1f));
                mat.SetFloat("_Desaturate", 0.72f); mat.SetFloat("_TileScale", 0.42f);
                mat.SetFloat("_TopAmount", 0.03f); mat.SetFloat("_LichenAmount", 0.04f);
                mat.SetFloat("_Wetness", 0.76f); mat.SetFloat("_PuddleThresh", 0.62f); mat.SetFloat("_PuddleStrength", 1.05f); mat.SetFloat("_PuddleMaskBoost", 0.65f);
            });
            m.t6BaguaInlay = MakeURPPbr("M_V18_T6_BaguaInlay", shPbr, V6Tex + "/T_V6_PH_CastleSlates", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.76f, 0.70f, 0.54f, 1f));
                mat.SetFloat("_Desaturate", 0.20f); mat.SetFloat("_AlbedoLift", 1.15f);
                mat.SetFloat("_TileScale", 0.38f); mat.SetFloat("_TopAmount", 0.02f); mat.SetFloat("_LichenAmount", 0.02f);
                mat.SetFloat("_MetalBoost", 0.52f); mat.SetFloat("_Wetness", 0.70f);
                mat.SetFloat("_PuddleThresh", 0.64f); mat.SetFloat("_PuddleStrength", 0.85f);
            });
            m.t6GateTimber = MakeURPPbr("M_V18_T6_GateTimber", shPbr, V2Tex + "/T_PineBark", skyStormTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.46f, 0.36f, 0.30f, 1f));
                mat.SetFloat("_AlbedoLift", 1.15f); mat.SetFloat("_TileScale", 0.44f); mat.SetFloat("_Wetness", 0.28f); mat.SetFloat("_LichenAmount", 0.0f); mat.SetFloat("_TopAmount", 0.06f);
            });

            // --- NEW T7 JADE COURT (Luminous Pale Cream-Celadon Kunlun Jade + Airy Blush-Ivory Peach Blossoms! Exact T3.png / J6 / J7!) ---
            m.t7CeladonJade = MakeURPPbr("M_V18_T7_CeladonJade", shPbr, V6Tex + "/T_V6_PH_CastleSlates", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.95f, 0.96f, 0.90f, 1f));
                mat.SetFloat("_Desaturate", 0.38f); mat.SetFloat("_AlbedoLift", 1.38f);
                mat.SetFloat("_TileScale", 0.32f); mat.SetFloat("_BumpScale", 0.92f); mat.SetFloat("_GlossScale", 0.68f);
                mat.SetColor("_CreviceColor", new Color(0.48f, 0.53f, 0.46f, 1f)); mat.SetFloat("_CreviceStrength", 0.28f);
                mat.SetFloat("_TopAmount", 0.08f); mat.SetFloat("_LichenAmount", 0.08f); mat.SetFloat("_Wetness", 0.26f);
                mat.SetFloat("_JadeSubsurface", 0.48f); mat.SetColor("_JadeGlowColor", new Color(0.76f, 0.88f, 0.78f, 1f));
                mat.SetFloat("_SHFloor", 0.85f);
            });
            m.t7JadeFloor = MakeURPPbr("M_V18_T7_JadeFloor", shPbr, V6Tex + "/T_V7_AncientCrackedFlagstones", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.96f, 0.95f, 0.90f, 1f));
                mat.SetFloat("_Desaturate", 0.36f); mat.SetFloat("_AlbedoLift", 1.32f);
                mat.SetFloat("_TileScale", 0.30f); mat.SetFloat("_CreviceStrength", 0.32f); mat.SetFloat("_TopAmount", 0.08f);
                mat.SetFloat("_Wetness", 0.28f); mat.SetFloat("_PuddleThresh", 0.68f); mat.SetFloat("_PuddleStrength", 0.48f);
                mat.SetFloat("_JadeSubsurface", 0.24f); mat.SetFloat("_SHFloor", 0.84f);
            });
            m.t7JadeStair = MakeURPPbr("M_V18_T7_JadeStair", shPbr, V6Tex + "/T_V6_PH_CastleSlates", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.94f, 0.95f, 0.89f, 1f));
                mat.SetFloat("_Desaturate", 0.34f); mat.SetFloat("_AlbedoLift", 1.32f);
                mat.SetFloat("_TileScale", 0.30f); mat.SetFloat("_VerticalDarken", 0.14f); mat.SetFloat("_GlossScale", 0.64f);
                mat.SetFloat("_TopAmount", 0.08f); mat.SetFloat("_JadeSubsurface", 0.36f); mat.SetFloat("_SHFloor", 0.84f);
            });
            m.t7SunlitCliff = MakeURPPbr("M_V18_T7_SunlitCliff", shPbr, V6Tex + "/T_V6_PH_CliffSide", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.88f, 0.90f, 0.87f, 1f));
                mat.SetFloat("_Desaturate", 0.78f); mat.SetFloat("_AlbedoLift", 1.32f);
                mat.SetFloat("_TileScale", 0.12f); mat.SetFloat("_AntiTileBlend", 0.36f); mat.SetFloat("_LichenAmount", 0.14f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.34f, 0.16f, 1f)); mat.SetFloat("_TopAmount", 0.42f);
            });
            m.t7FarPeak = MakeURPPbr("M_V18_T7_FarPeak", shPbr, V6Tex + "/T_V6_PH_AerialRocks", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.84f, 0.89f, 0.91f, 1f));
                mat.SetFloat("_Desaturate", 0.72f); mat.SetFloat("_AlbedoLift", 1.36f);
                mat.SetFloat("_TileScale", 0.06f); mat.SetFloat("_LichenAmount", 0.08f); mat.SetFloat("_TopAmount", 0.36f);
            });
            m.t7JadeHallWall = MakeURPPbr("M_V18_T7_JadeHallWall", shPbr, V6Tex + "/T_V6_PH_CastleSlates", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.84f, 0.80f, 0.72f, 1f));
                mat.SetFloat("_Desaturate", 0.24f); mat.SetFloat("_AlbedoLift", 1.18f); mat.SetFloat("_TileScale", 0.34f); mat.SetFloat("_TopAmount", 0.08f);
            });
            m.t7JadeHallRoof = MakeURPPbr("M_V18_T7_JadeHallRoof", shPbr, V6Tex + "/T_V6_PH_ClayRoof", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.46f, 0.54f, 0.50f, 1f));
                mat.SetFloat("_Desaturate", 0.42f); mat.SetFloat("_TileScale", 0.58f); mat.SetFloat("_TopAmount", 0.14f);
            });
            m.t7PeachBlossom = MakeFoliageURP("M_V18_T7_PeachBlossom", shFol, V18Tex + "/T_V19_PeachBlossom", new Color(1.06f, 1.00f, 1.02f, 1f), new Color(0.95f, 0.78f, 0.82f, 1f), 0.58f, 0.02f, 0.24f);
            m.t7PeachBlossom.SetFloat("_NormalUpBias", 0.62f);
            m.t7SageBannerCloth = SaveMat("M_V19_T7_SageBannerCloth", shLit, mat =>
            {
                // Opaque double-sided woven Kunlun celadon-gold imperial silk banner (V19_CourtyardBanner mesh already has tattered geometry; opaque silk avoids alpha-UV disappearance!)
                var weaveTex = LoadV6Tex("T_V6_PH_CastleSlates_albedo.png");
                var weaveNrm = LoadV6Tex("T_V6_PH_CastleSlates_normal.png");
                if (weaveTex) { mat.SetTexture("_BaseMap", weaveTex); mat.SetTextureScale("_BaseMap", new Vector2(3.5f, 4.5f)); }
                if (weaveNrm) { mat.SetTexture("_BumpMap", weaveNrm); mat.SetTextureScale("_BumpMap", new Vector2(3.5f, 4.5f)); mat.SetFloat("_BumpScale", 0.48f); mat.EnableKeyword("_NORMALMAP"); }
                mat.SetColor("_BaseColor", new Color(0.56f, 0.65f, 0.48f, 1f));
                mat.SetFloat("_Metallic", 0.16f); mat.SetFloat("_Smoothness", 0.36f); mat.SetFloat("_Cull", 0f);
                mat.SetFloat("_AlphaClip", 0f);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.Geometry;
            });
            m.t7IncenseSmoke = SaveMat("M_V18_T7_IncenseSmoke", shFlame, mat =>
            {
                mat.SetFloat("_SmokeMode", 1.0f);
                mat.SetColor("_SmokeColor", new Color(0.88f, 0.92f, 0.90f, 1f));
                mat.SetColor("_OuterColor", new Color(0.84f, 0.88f, 0.86f, 1f));
                mat.SetFloat("_Speed", 0.65f); mat.SetFloat("_Opacity", 0.42f);
            });

            // --- T8 VERMILION GALLERY (Sunlit Tang-Song Peeling Cinnabar + Glazed Turquoise Roof + Luminous Sky-Bounce Interior!) ---
            m.t8WeatheredLacquer = MakeURPPbr("M_V18_T8_WeatheredLacquer", shPbr, V6Tex + "/T_V6_PeelingTerracotta", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.82f, 0.34f, 0.25f, 1f));
                mat.SetFloat("_Desaturate", 0.16f); mat.SetFloat("_AlbedoLift", 1.24f);
                mat.SetFloat("_TileScale", 0.38f); mat.SetFloat("_BumpScale", 1.25f); mat.SetFloat("_GlossScale", 0.38f);
                mat.SetColor("_TopColor", new Color(0.56f, 0.46f, 0.38f, 1f)); mat.SetFloat("_TopAmount", 0.14f); mat.SetFloat("_LichenAmount", 0.05f);
                mat.SetFloat("_SHFloor", 0.88f);
            });
            m.t8TurquoiseTile = MakeURPPbr("M_V18_T8_TurquoiseTile", shPbr, V6Tex + "/T_V6_PH_ClayRoof", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.30f, 0.58f, 0.54f, 1f));
                mat.SetFloat("_Desaturate", 0.18f); mat.SetFloat("_AlbedoLift", 1.26f);
                mat.SetFloat("_TileScale", 0.55f); mat.SetFloat("_GlossScale", 0.88f); mat.SetFloat("_MetalBoost", 0.22f);
                mat.SetFloat("_TopAmount", 0.10f); mat.SetFloat("_LichenAmount", 0.04f);
                mat.SetFloat("_SHFloor", 0.86f);
            });
            m.t8WetCauseway = MakeURPPbr("M_V18_T8_WetCauseway", shPbr, V6Tex + "/T_V7_AncientCrackedFlagstones", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.84f, 0.84f, 0.85f, 1f));
                mat.SetFloat("_Desaturate", 0.52f); mat.SetFloat("_AlbedoLift", 1.24f);
                mat.SetFloat("_TileScale", 0.30f); mat.SetFloat("_VerticalDarken", 0.18f);
                mat.SetFloat("_TopAmount", 0.10f); mat.SetFloat("_LichenAmount", 0.06f);
                mat.SetFloat("_Wetness", 0.58f); mat.SetFloat("_PuddleThresh", 0.64f); mat.SetFloat("_PuddleStrength", 0.98f); mat.SetFloat("_PuddleMaskBoost", 0.66f);
                mat.SetFloat("_SHFloor", 0.86f);
            });
            m.t8PlinthStone = MakeURPPbr("M_V18_T8_PlinthStone", shPbr, V6Tex + "/T_V6_PH_CastleSlates", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.90f, 0.89f, 0.86f, 1f));
                mat.SetFloat("_Desaturate", 0.30f); mat.SetFloat("_AlbedoLift", 1.26f); mat.SetFloat("_TileScale", 0.38f); mat.SetFloat("_TopAmount", 0.10f);
                mat.SetFloat("_SHFloor", 0.86f);
            });
            m.t8AntiqueGold = SaveMat("M_V18_T8_AntiqueGold", shLit, mat =>
            {
                mat.SetColor("_BaseColor", new Color(0.68f, 0.54f, 0.28f, 1f));
                mat.SetFloat("_Metallic", 0.52f); mat.SetFloat("_Smoothness", 0.52f);
            });
            m.t8FarPeak = m.t7FarPeak;

            // --- T9 CHANGHE TWIN QUE (NEUTRAL COOL-GREY WEATHERED STONE -> ZERO "护眼模式" YELLOW WASH! ONLY LEFT GRAZING SUN WARMS LIT EDGES!) ---
            m.t9SummitFloor = MakeURPPbr("M_V18_T9_SummitFloor", shPbr, V6Tex + "/T_V7_AncientCrackedFlagstones", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.84f, 0.86f, 0.90f, 1f));
                mat.SetFloat("_Desaturate", 0.56f); mat.SetFloat("_AlbedoLift", 1.18f);
                mat.SetFloat("_TileScale", 0.28f); mat.SetFloat("_BumpScale", 1.45f);
                mat.SetColor("_CreviceColor", new Color(0.24f, 0.25f, 0.28f, 1f)); mat.SetFloat("_CreviceStrength", 0.44f);
                // Clean weathered imperial granite flagstones (ZERO mossy green crevices — exact T9.png!)
                mat.SetFloat("_TopAmount", 0.02f); mat.SetFloat("_LichenAmount", 0.04f);
                mat.SetColor("_EdgeLitterColor", new Color(0.46f, 0.18f, 0.10f, 1f)); mat.SetFloat("_EdgeLitterStrength", 0.32f);
                mat.SetFloat("_Wetness", 0.44f); mat.SetFloat("_PuddleScale", 0.20f); mat.SetFloat("_PuddleThresh", 0.65f);
                mat.SetFloat("_PuddleStrength", 0.95f); mat.SetFloat("_PuddleMaskBoost", 0.62f);
                mat.SetColor("_SkyReflTint", new Color(0.80f, 0.88f, 0.98f, 1f));
                mat.SetFloat("_SHFloor", 0.78f);
            });
            m.t9DragonMarble = MakeURPPbr("M_V18_T9_DragonMarble", shPbr, V6Tex + "/T_V6_PH_CastleSlates", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.87f, 0.88f, 0.91f, 1f));
                mat.SetFloat("_Desaturate", 0.50f); mat.SetFloat("_AlbedoLift", 1.20f);
                mat.SetFloat("_TileScale", 0.32f); mat.SetFloat("_BumpScale", 1.25f); mat.SetFloat("_VerticalDarken", 0.22f); mat.SetFloat("_TopAmount", 0.06f);
                mat.SetFloat("_SHFloor", 0.78f);
            });
            m.t9CarvedRail = MakeURPPbr("M_V18_T9_CarvedRail", shPbr, V6Tex + "/T_V11_LotusRail_Official", skyJadeTex, mat =>
            {
                mat.SetTexture("_OcclusionMap", null);
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetColor("_Color", new Color(0.88f, 0.89f, 0.92f, 1f));
                mat.SetFloat("_Desaturate", 0.42f); mat.SetFloat("_AlbedoLift", 1.22f); mat.SetFloat("_TopAmount", 0.08f);
                mat.SetFloat("_CreviceStrength", 0.24f);
                mat.SetFloat("_SHFloor", 0.82f);
            });
            m.t9SummitCliff = MakeURPPbr("M_V18_T9_SummitCliff", shPbr, V6Tex + "/T_V6_PH_CliffSide", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.76f, 0.79f, 0.84f, 1f));
                mat.SetFloat("_Desaturate", 0.82f); mat.SetFloat("_AlbedoLift", 1.24f);
                mat.SetFloat("_TileScale", 0.10f); mat.SetFloat("_LichenAmount", 0.04f); mat.SetFloat("_TopAmount", 0.12f);
                mat.SetFloat("_SHFloor", 0.78f);
            });
            m.t9QueWall = MakeURPPbr("M_V18_T9_QueWall", shPbr, V6Tex + "/T_V6_PeelingTerracotta", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.68f, 0.30f, 0.24f, 1f));
                mat.SetFloat("_Desaturate", 0.24f); mat.SetFloat("_AlbedoLift", 1.12f); mat.SetFloat("_TileScale", 0.36f); mat.SetFloat("_TopAmount", 0.05f);
                mat.SetFloat("_SHFloor", 0.80f);
            });
            m.t9QueGoldRoof = MakeURPPbr("M_V18_T9_QueGoldRoof", shPbr, V6Tex + "/T_V6_PH_ClayRoof", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.86f, 0.70f, 0.36f, 1f));
                mat.SetFloat("_Desaturate", 0.18f); mat.SetFloat("_AlbedoLift", 1.18f);
                mat.SetFloat("_TileScale", 0.52f); mat.SetFloat("_MetalBoost", 0.62f); mat.SetFloat("_GlossScale", 0.80f); mat.SetFloat("_TopAmount", 0.04f);
                mat.SetFloat("_SHFloor", 0.80f);
            });
            m.t9LionStone = MakeURPPbr("M_V18_T9_LionStone", shPbr, Kit + "/StoneLion/stone_lion", skyJadeTex, mat =>
            {
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetColor("_Color", new Color(0.88f, 0.89f, 0.91f, 1f));
                mat.SetFloat("_Desaturate", 0.42f); mat.SetFloat("_AlbedoLift", 1.18f); mat.SetFloat("_TopAmount", 0.08f);
                mat.SetFloat("_SHFloor", 0.78f);
            });

            // --- SHARED FOLIAGE, LANTERNS, CLOUDS, WATERFALLS & SKIES ---
            m.pineNeedles = MakeFoliageURP("M_V18_PineNeedles", shFol, V6Tex + "/T_V13_MacroPineTuft", new Color(0.84f, 0.86f, 0.82f, 1f), new Color(0.32f, 0.34f, 0.24f, 1f), 0.18f, 0.44f, 0.36f);
            m.pineBark = MakeURPPbr("M_V18_PineBark", shPbr, V2Tex + "/T_PineBark", skyJadeTex, mat =>
            {
                mat.SetColor("_Color", new Color(0.56f, 0.51f, 0.46f, 1f));
                mat.SetFloat("_TileScale", 0.45f); mat.SetFloat("_BumpScale", 1.55f); mat.SetFloat("_TopAmount", 0.22f);
            });
            m.phFern = MakePHFoliageURP("M_V18_PH_Fern", shFol, "fern_02", new Color(0.54f, 0.58f, 0.42f, 1f), 0.55f);
            m.phGrass = MakePHFoliageURP("M_V18_PH_Grass", shFol, "grass_medium_01", new Color(0.58f, 0.58f, 0.44f, 1f), 0.45f);
            m.phShrub = MakePHFoliageURP("M_V18_PH_Shrub", shFol, "shrub_02", new Color(0.50f, 0.54f, 0.40f, 1f), 1.05f);
            m.autumnLeaves = MakeFoliageURP("M_V18_AutumnLeaves", shFol, V6Tex + "/T_V17_AutumnLeaves", new Color(0.88f, 0.76f, 0.64f, 1f), new Color(0.45f, 0.22f, 0.10f, 1f), 0.18f, 0.08f, 0.32f);
            m.dryGrass = MakeFoliageURP("M_V18_DryGrass", shFol, V6Tex + "/T_V13_MacroPineTuft", new Color(0.38f, 0.32f, 0.20f, 1f), new Color(0.34f, 0.28f, 0.16f, 1f), 0.12f, 0.35f, 0.34f);
            m.dryGrass.SetFloat("_HeightWindMask", 1.0f);
            m.dryGrass.SetFloat("_WindHeightScale", 0.55f);
            m.dryGrass.SetFloat("_PlayerBendStrength", 0.95f);

            m.lanternBronze = SaveMat("M_V18_LanternBronze", shLit, mat =>
            {
                mat.SetColor("_BaseColor", new Color(0.20f, 0.17f, 0.14f, 1f));
                mat.SetFloat("_Metallic", 0.78f); mat.SetFloat("_Smoothness", 0.48f);
            });
            m.warmLanternCore = SaveMat("M_V18_WarmLanternCore", shLit, mat =>
            {
                mat.SetColor("_BaseColor", new Color(1.0f, 0.80f, 0.42f, 1f));
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(3.4f, 1.85f, 0.55f, 1f));
            });
            m.jadeLanternCore = SaveMat("M_V18_JadeLanternCore", shLit, mat =>
            {
                mat.SetColor("_BaseColor", new Color(0.74f, 0.90f, 0.80f, 1f));
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.65f, 2.05f, 1.45f, 1f));
            });

            m.cloudBank = SaveMat("M_V18_CloudBank", shCloud, mat =>
            {
                mat.SetTexture("_MainTex", LoadV2Tex("T_V5_CloudBank_Wide_RGBA.png"));
                mat.SetColor("_CloudColor", new Color(0.98f, 0.99f, 1.00f, 1f));
                mat.SetColor("_ShadowColor", new Color(0.66f, 0.73f, 0.82f, 1f));
                mat.SetFloat("_Opacity", 0.88f); mat.SetFloat("_SoftFade", 14.0f);
            });
            m.volcanicCloud = SaveMat("M_V18_VolcanicCloud", shCloud, mat =>
            {
                mat.SetTexture("_MainTex", LoadV2Tex("T_V5_CloudBank_Wide_RGBA.png"));
                mat.SetColor("_CloudColor", new Color(0.46f, 0.38f, 0.36f, 1f));
                mat.SetColor("_ShadowColor", new Color(0.20f, 0.17f, 0.18f, 1f));
                mat.SetFloat("_Opacity", 0.86f); mat.SetFloat("_SoftFade", 14.0f);
            });
            m.stormCloud = SaveMat("M_V18_StormCloud", shCloud, mat =>
            {
                mat.SetTexture("_MainTex", LoadV2Tex("T_V5_CloudBank_Wide_RGBA.png"));
                mat.SetColor("_CloudColor", new Color(0.68f, 0.73f, 0.79f, 1f));
                mat.SetColor("_ShadowColor", new Color(0.36f, 0.41f, 0.48f, 1f));
                mat.SetFloat("_Opacity", 0.88f); mat.SetFloat("_SoftFade", 14.0f);
            });
            m.t9SunsetCloud = SaveMat("M_V18_T9_SunsetCloud", shCloud, mat =>
            {
                mat.SetTexture("_MainTex", LoadV2Tex("T_V5_CloudBank_Wide_RGBA.png"));
                // Natural crisp pale-ivory cloud tops with cool twilight-blue undersides (EXACT T9.png — ZERO yellow filter!)
                mat.SetColor("_CloudColor", new Color(0.96f, 0.95f, 0.94f, 1f));
                mat.SetColor("_ShadowColor", new Color(0.56f, 0.64f, 0.78f, 1f));
                mat.SetFloat("_Opacity", 0.90f); mat.SetFloat("_SoftFade", 14.0f);
            });
            m.cloudSea = SaveMat("M_V18_CloudSea", shSea, mat =>
            {
                mat.SetColor("_CrestColor", new Color(0.94f, 0.96f, 0.98f, 1f));
                mat.SetColor("_ShadowColor", new Color(0.66f, 0.73f, 0.82f, 1f));
                mat.SetFloat("_Scale", 0.015f); mat.SetFloat("_Density", 0.86f); mat.SetFloat("_Opacity", 0.88f);
            });
            m.waterfall = SaveMat("M_V18_Waterfall", shWater, mat =>
            {
                mat.SetColor("_FoamColor", new Color(0.98f, 0.99f, 1.00f, 1f));
                mat.SetColor("_WaterColor", new Color(0.76f, 0.84f, 0.91f, 1f));
                mat.SetFloat("_Speed", 1.55f); mat.SetFloat("_Opacity", 0.96f); mat.SetFloat("_HDRSparkle", 1.45f);
            });
            m.bannerCloth = SaveMat("M_V18_BannerCloth", shLit, mat =>
            {
                var tex = LoadV6Tex("T_V6_TatteredBanner_RGBA.png");
                if (tex) mat.SetTexture("_BaseMap", tex);
                mat.SetColor("_BaseColor", new Color(0.86f, 0.74f, 0.58f, 1f));
                mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", 0.35f); mat.SetFloat("_Cull", 0f);
                mat.EnableKeyword("_ALPHATEST_ON");
            });
            m.rustedIron = SaveMat("M_V18_RustedIron", shLit, mat =>
            {
                mat.SetColor("_BaseColor", new Color(0.22f, 0.19f, 0.17f, 1f));
                mat.SetFloat("_Metallic", 0.82f); mat.SetFloat("_Smoothness", 0.34f);
            });
            if (shGodRay)
            {
                m.godRayWarm = SaveMat("M_V19_GodRayWarm", shGodRay, mat =>
                {
                    mat.SetColor("_Color", new Color(1.06f, 0.96f, 0.78f, 0.22f));
                    mat.SetFloat("_SoftEdge", 1.75f); mat.SetFloat("_DustScale", 2.4f); mat.SetFloat("_Intensity", 1.0f);
                });
            }
            m.t4VolcanicSmokeSprite = SaveMat("M_V19_T4_VolcanicSmokeSprite", Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? shLit, mat =>
            {
                var stex = AssetDatabase.LoadAssetAtPath<Texture2D>(V18Tex + "/T_V19_VolcanicSmoke_RGBA.png");
                if (stex) mat.SetTexture("_BaseMap", stex);
                mat.SetColor("_BaseColor", new Color(0.24f, 0.21f, 0.22f, 0.72f));
                mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f); mat.SetFloat("_Cull", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3060;
            });

            m.skyT3Jade = MakeSkyURP("M_V18_Sky_T3Jade", shSky, "T_VNext_T7_JadeSky_Panorama.png", new Color(0.95f, 0.98f, 1.00f, 1f), new Color(0.80f, 0.86f, 0.92f, 1f), 0.78f, 18f, 0.76f, "T_V24_T3_JadeSky_4K_HDR.exr");
            m.skyT4Volcanic = MakeSkyURP("M_V18_Sky_T4Volcanic", shSky, "T_VNext_T4_VolcanicSky_Panorama.png", new Color(0.92f, 0.90f, 0.94f, 1f), new Color(0.52f, 0.55f, 0.60f, 1f), 1.02f, -62f, 0.90f, "T_V24_T4_VolcanicSky_4K_HDR.exr");
            m.skyT5Frost = MakeSkyURP("M_V18_Sky_T5Frost", shSky, "T_VNext_T5_FrostSky_Panorama.png", new Color(0.94f, 0.97f, 1.02f, 1f), new Color(0.78f, 0.85f, 0.94f, 1f), 0.94f, 12f, 0.48f, "T_V24_T5_FrostSky_4K_HDR.exr");
            m.skyT6Storm = MakeSkyURP("M_V18_Sky_T6Storm", shSky, "T_V25_T6_StormSky_Clean.png", new Color(0.92f, 0.95f, 1.00f, 1f), new Color(0.52f, 0.58f, 0.65f, 1f), 0.96f, -28f, 0.88f);
            // Crisp cool twilight-blue sky behind Twin Que with warm horizon glow ONLY on the far left (EXACT T9.png!)
            m.skyT9Sunset = MakeSkyURP("M_V18_Sky_T9Sunset", shSky, "T_VNext_T9_SunsetSky_Panorama.png", new Color(0.90f, 0.95f, 1.05f, 1f), new Color(0.76f, 0.82f, 0.92f, 1f), 0.98f, -62f, 0.92f, "T_V24_T9_SunsetSky_4K_HDR.exr");

            // V24 300K Sculpted Hero PBR Materials (Stone Lion & Nine-Dragon Ramp upgraded to RealistPBR_URP micro-granite grain + weathered imperial patina -> ZERO smooth clay look!)
            m.v24StoneLion = MakeV24WeatheredStoneURP("M_V24_T9_ImperialStoneLion", shPbr, "V24_T9_ImperialStoneLion", skySunsetTex, new Color(0.82f, 0.81f, 0.79f, 1f), 1.38f, 0.36f, 0.42f, 0.16f, 0.14f);
            m.v24DragonBrazier = MakeV24HeroLitURP("M_V24_T4_DragonBronzeBrazier", shLit, "V24_T4_DragonBronzeBrazier", new Color(0.96f, 0.94f, 0.90f, 1f), 0.85f, 0.64f, 1.30f);
            m.v24SnowPavilion = MakeV24HeroLitURP("M_V24_T5_FrostPeakPavilion", shLit, "V24_T5_FrostPeakPavilion", new Color(0.74f, 0.77f, 0.84f, 1f), 0.08f, 0.26f, 1.25f);
            m.v24JianmuHall = MakeV24HeroLitURP("M_V24_T3_HillsideJianmuHall", shLit, "V24_T3_HillsideJianmuHall", new Color(0.88f, 0.86f, 0.84f, 1f), 0.12f, 0.34f, 1.22f);
            m.v24TangLantern = MakeV24WeatheredStoneURP("M_V24_T3_CarvedTangLantern", shPbr, "V24_T3_CarvedTangLantern", skyJadeTex, new Color(0.86f, 0.86f, 0.82f, 1f), 1.32f, 0.30f, 0.36f, 0.20f, 0.22f);
            m.v24DragonRamp = MakeV24WeatheredStoneURP("M_V24_T9_ImperialDragonRamp", shPbr, "V24_T9_ImperialDragonRamp", skySunsetTex, new Color(0.84f, 0.83f, 0.80f, 1f), 1.42f, 0.34f, 0.38f, 0.12f, 0.10f);

            AssetDatabase.SaveAssets();
            return m;
        }

        // =========================================================================
        // Non-Destructive Universal URP Material Guarantee (ZERO PINK SHADERS!)
        // =========================================================================
        static int EnsureAllSceneMaterialsAreNativeURP(Scene scene)
        {
            var urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (!urpLit) return 0;
            var cache = new Dictionary<Material, Material>();
            int converted = 0;

            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = rend.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var src = mats[i];
                        if (!src || !src.shader) continue;
                        string sn = src.shader.name;
                        if (sn.StartsWith("Universal Render Pipeline/") || sn.EndsWith("_URP")) continue;

                        if (!cache.TryGetValue(src, out var dst))
                        {
                            string safe = string.Join("_", src.name.Split(Path.GetInvalidFileNameChars()));
                            string dstPath = $"{V18AutoMats}/V18URP_{safe}_{Mathf.Abs(src.GetInstanceID()) % 9973}.mat";
                            dst = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
                            if (!dst) { dst = new Material(urpLit); AssetDatabase.CreateAsset(dst, dstPath); }
                            else dst.shader = urpLit;

                            CopyLegacyToURPLit(src, dst);
                            dst.enableInstancing = true;
                            EditorUtility.SetDirty(dst);
                            cache[src] = dst;
                            converted++;
                        }
                        mats[i] = dst;
                        changed = true;
                    }
                    if (changed) rend.sharedMaterials = mats;
                }
            }
            AssetDatabase.SaveAssets();
            return converted;
        }

        static void CopyLegacyToURPLit(Material src, Material dst)
        {
            var mainTex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
            if (mainTex) { dst.SetTexture("_BaseMap", mainTex); dst.SetTexture("_MainTex", mainTex); }
            Color col = src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
            dst.SetColor("_BaseColor", col);
            if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap"))
            {
                dst.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                dst.SetFloat("_BumpScale", src.HasProperty("_BumpScale") ? src.GetFloat("_BumpScale") : 1.0f);
                dst.EnableKeyword("_NORMALMAP");
            }
            if (src.HasProperty("_MetallicGlossMap") && src.GetTexture("_MetallicGlossMap"))
            {
                dst.SetTexture("_MetallicGlossMap", src.GetTexture("_MetallicGlossMap"));
                dst.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (src.HasProperty("_OcclusionMap") && src.GetTexture("_OcclusionMap"))
                dst.SetTexture("_OcclusionMap", src.GetTexture("_OcclusionMap"));
            dst.SetFloat("_Metallic", src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0.0f);
            dst.SetFloat("_Smoothness", src.HasProperty("_Glossiness") ? src.GetFloat("_Glossiness") : 0.35f);
            if (src.IsKeywordEnabled("_EMISSION") && src.HasProperty("_EmissionColor"))
            {
                dst.EnableKeyword("_EMISSION");
                dst.SetColor("_EmissionColor", src.GetColor("_EmissionColor"));
                if (src.HasProperty("_EmissionMap") && src.GetTexture("_EmissionMap"))
                    dst.SetTexture("_EmissionMap", src.GetTexture("_EmissionMap"));
            }
            if (src.IsKeywordEnabled("_ALPHATEST_ON") || src.renderQueue == (int)RenderQueue.AlphaTest)
            {
                dst.SetFloat("_AlphaClip", 1f);
                dst.SetFloat("_Cutoff", src.HasProperty("_Cutoff") ? src.GetFloat("_Cutoff") : 0.35f);
                dst.EnableKeyword("_ALPHATEST_ON");
                dst.SetFloat("_Cull", 0f);
            }
        }

        // =========================================================================
        // OptiX GPU GI Lightmapping + 7 Per-Tier Reflection Probes
        // =========================================================================
        static void BakeAllTiersOptiXAndProbes(NineHeavenURPRealmController ctrl, List<NineHeavenURPRealmController.TierURPProfile> profiles, List<ReflectionProbe> probes)
        {
            Debug.Log("[V18_URP] Starting Full 7-Tier Progressive GPU (OptiX) BakedIndirect GI + AO + 7 Per-Tier Reflection Probe Bake...");
            for (int i = 0; i < profiles.Count; i++)
                if (profiles[i].tierRoot) profiles[i].tierRoot.SetActive(true);

            // Use neutral balanced daylight + BakedIndirect (NOT Shadowmask) so OptiX bakes crisp multi-bounce GI & architectural AO
            // across all 7 biomes without locking T3's sun shadow direction into T4-T9! Each tier's Realtime/Mixed sun casts exact per-tier shadows!
            ctrl.ApplyProfileImmediate(0);
            if (ctrl.keySun)
            {
                ctrl.keySun.lightmapBakeType = LightmapBakeType.Mixed;
                ctrl.keySun.intensity = 1.65f;
                ctrl.keySun.color = new Color(0.98f, 0.96f, 0.93f);
            }
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = new SphericalHarmonicsL2();
            var neutralSH = new SphericalHarmonicsL2();
            neutralSH.AddAmbientLight(new Color(0.40f, 0.42f, 0.45f));
            neutralSH.AddDirectionalLight(Vector3.up, new Color(0.56f, 0.62f, 0.70f), 0.78f);
            neutralSH.AddDirectionalLight(Vector3.down, new Color(0.28f, 0.27f, 0.26f), 0.45f);
            RenderSettings.ambientProbe = neutralSH;

            var ls = new LightingSettings
            {
                name = "V18_T3_T9_OptiX_GPU_GI",
                lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
                bakedGI = true,
                realtimeGI = false,
                mixedBakeMode = MixedLightingMode.IndirectOnly,
                lightmapResolution = 2.2f,
                lightmapMaxSize = 2048,
                lightmapPadding = 4,
                directSampleCount = 12,
                indirectSampleCount = 36,
                environmentSampleCount = 36,
                maxBounces = 2,
                ao = true,
                aoMaxDistance = 2.6f,
                aoExponentIndirect = 1.60f,
                aoExponentDirect = 0.80f,
                denoiserTypeDirect = LightingSettings.DenoiserType.Optix,
                denoiserTypeIndirect = LightingSettings.DenoiserType.Optix,
                denoiserTypeAO = LightingSettings.DenoiserType.Optix,
                compressLightmaps = false,
            };
            string lsPath = V18Root + "/V18_T3_T9_LightingSettings.lighting";
            if (AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath) != null)
                AssetDatabase.DeleteAsset(lsPath);
            AssetDatabase.CreateAsset(ls, lsPath);
            Lightmapping.lightingSettings = ls;

            float t0 = (float)EditorApplication.timeSinceStartup;
            bool ok = Lightmapping.Bake();
            float dt = (float)EditorApplication.timeSinceStartup - t0;
            Debug.Log($"[V18_URP] OptiX GPU Lightmap Bake finished: ok={ok} elapsed={dt:F1}s lightmaps={LightmapSettings.lightmaps.Length}");

            string probeDir = V18Root + "/BakedProbes";
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + probeDir));
            for (int i = 0; i < probes.Count && i < profiles.Count; i++)
            {
                for (int j = 0; j < profiles.Count; j++)
                    if (profiles[j].tierRoot) profiles[j].tierRoot.SetActive(j == i);
                ctrl.ApplyProfileImmediate(i);
                string exr = probeDir + "/" + probes[i].gameObject.name + ".exr";
                Lightmapping.BakeReflectionProbe(probes[i], exr);
            }
            for (int i = 0; i < profiles.Count; i++)
                if (profiles[i].tierRoot) profiles[i].tierRoot.SetActive(true);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        // =========================================================================
        // Stage 4 Hard Automated Audit (Zero Pink + 41 Anchors + Grounding + Walkability + RTX 4050)
        // =========================================================================
        static void RunStage4HardAudit(
            Scene scene, Transform anchorRoot, List<NineHeavenURPRealmController.TierURPProfile> profiles,
            Dictionary<string, List<Vector3>> walkByTier, int gOk, int gTotal, int gFloat, string reportPath)
        {
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            sb.AppendLine("=== Nine Heavens V18 URP 14 Stage 4 Hard Verification Audit ===");

            // 1. Zero Pink / Error / Legacy Shader Hard Check
            int totalRenderers = 0, errorShaders = 0, legacyShaders = 0;
            var badList = new List<string>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    totalRenderers++;
                    foreach (var mt in r.sharedMaterials)
                    {
                        if (!mt || !mt.shader) { errorShaders++; badList.Add($"NULL:{r.name}"); continue; }
                        string sn = mt.shader.name;
                        if (sn.Contains("Error") || !mt.shader.isSupported) { errorShaders++; badList.Add($"ERR:{r.name}:{sn}"); }
                        else if (!sn.StartsWith("Universal Render Pipeline/") && !sn.EndsWith("_URP"))
                        {
                            legacyShaders++; badList.Add($"LEGACY:{r.name}:{sn}");
                        }
                    }
                }
            }
            sb.AppendLine($"[1. SHADERS] Renderers={totalRenderers} | ErrorPink={errorShaders} | LegacyNonURP={legacyShaders} -> {(errorShaders == 0 && legacyShaders == 0 ? "PASS" : "FAIL")}");
            foreach (var b in badList) sb.AppendLine("   ! " + b);

            // 2. WorldAnchor Count & Zone Contract
            var anchors = anchorRoot.GetComponentsInChildren<WorldAnchor>(true);
            sb.AppendLine($"[2. ANCHORS] WorldAnchors={anchors.Length} (expected 41 for full T3-T9) -> {(anchors.Length == 41 ? "PASS (41/41)" : $"PARTIAL ({anchors.Length})")}");

            // 3. Tree Grounding Summary
            sb.AppendLine($"[3. GROUNDING] Trees={gOk}/{gTotal} grounded ({gFloat} floating) -> {(gFloat == 0 ? "PASS" : "WARN")}");

            // 4. Bidirectional Walkability Audit
            int wTotal = 0, wPass = 0;
            foreach (var kv in walkByTier)
            {
                int tTot = 0, tPas = 0;
                var pts = kv.Value;
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    Vector3 pa = pts[i], pb = pts[i + 1];
                    int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(pa, pb) / 2.2f));
                    for (int s = 0; s <= steps; s++)
                    {
                        Vector3 sample = Vector3.Lerp(pa, pb, s / (float)steps);
                        tTot++; wTotal++;
                        bool hit = Physics.Raycast(sample + Vector3.up * 3.5f, Vector3.down, out RaycastHit rh, 8.0f);
                        if (hit && Mathf.Abs(rh.point.y - sample.y) < 1.55f) { tPas++; wPass++; }
                    }
                }
                sb.AppendLine($"   Walkability {kv.Key,-8}: {tPas}/{tTot} PASS");
            }
            sb.AppendLine($"[4. WALKABILITY] Total={wPass}/{wTotal} -> {(wPass == wTotal ? "PASS" : "WARN")}");

            // 5. RTX 4050 6GB Per-Tier Triangle & Mesh Budget
            long maxTierTris = 0;
            foreach (var p in profiles)
            {
                if (!p.tierRoot) continue;
                long tris = 0; int meshes = 0;
                foreach (var mf in p.tierRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh) continue;
                    tris += mf.sharedMesh.triangles.Length / 3;
                    meshes++;
                }
                if (tris > maxTierTris) maxTierTris = tris;
                sb.AppendLine($"   Perf {p.tierId,-22}: meshes={meshes,4} tris={tris,9:N0}");
            }
            sb.AppendLine($"[5. RTX4050 BUDGET] Peak single-tier tris={maxTierTris:N0} (with adjacent culling <= 1.8M target) -> {(maxTierTris < 1200000 ? "PASS" : "CHECK")}");

            // 6. Global Walkway Clear-Width Obstruction Audit (ZERO lanterns, posts, censers, altars or pillars in middle of any path!)
            int obsCount = 0;
            var obsList = new List<string>();
            foreach (var p in profiles)
            {
                if (!p.tierRoot) continue;
                string wkKey = p.tierId.Contains("Z3") ? "NEW_T3" : p.tierId.Contains("Z4") ? "T4" : p.tierId.Contains("Z5") ? "T5" :
                               p.tierId.Contains("Z6") ? "T6" : p.tierId.Contains("Z7") ? "NEW_T7" : p.tierId.Contains("Z8") ? "T8" : "T9";
                if (!walkByTier.TryGetValue(wkKey, out var pts) || pts.Count < 2) continue;
                for (int c = 0; c < p.tierRoot.transform.childCount; c++)
                {
                    var tr = p.tierRoot.transform.GetChild(c);
                    string lo = tr.name.ToLowerInvariant();
                    bool isRail = lo.Contains("rail") && !lo.Contains("trail");
                    if (lo.Contains("shrub") || lo.Contains("fern") || lo.Contains("grass") || lo.Contains("vine")) continue;
                    if (!(lo.Contains("lantern") || lo.Contains("lamp") || lo.Contains("censer") || lo.Contains("banner") || lo.Contains("altar") || lo.Contains("stake") || lo.Contains("baluster") || isRail))
                        continue;
                    if (lo.Contains("glow") || lo.Contains("smoke") || lo.Contains("light") || lo.Contains("ped")) continue;
                    var b = GetBounds(tr.gameObject);
                    float clearRadius = isRail ? 1.10f : 1.85f;
                    for (int i = 0; i < pts.Count - 1; i++)
                    {
                        Vector3 pa = pts[i], pb = pts[i + 1];
                        int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(pa, pb) / 1.5f));
                        for (int s = 0; s <= steps; s++)
                        {
                            Vector3 wp = Vector3.Lerp(pa, pb, s / (float)steps);
                            // Only flag ground-level obstructions (hanging lanterns >= 2.2m above walkway are clear!)
                            if (b.min.y > wp.y + 2.0f || b.max.y < wp.y + 0.25f) continue;
                            float dx = Mathf.Clamp(wp.x, b.min.x, b.max.x) - wp.x;
                            float dz = Mathf.Clamp(wp.z, b.min.z, b.max.z) - wp.z;
                            float hDist = Mathf.Sqrt(dx * dx + dz * dz);
                            if (hDist < clearRadius)
                            {
                                obsCount++;
                                obsList.Add($"{p.tierId}:{tr.name} dist={hDist:F2}m to walkway ({wp:F1})");
                                goto NextProp;
                            }
                        }
                    }
                NextProp:;
                }
            }
            sb.AppendLine($"[6. WALKWAY OBSTRUCTIONS] BlockingProps={obsCount} -> {(obsCount == 0 ? "PASS (0 blocking props)" : "WARN")}");
            foreach (var o in obsList) sb.AppendLine("   ! OBS: " + o);

            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());
        }

        // =========================================================================
        // Shared Photorealistic Geometry, Tree Grounding & Rendering Helpers
        // =========================================================================
        static void AuditAndSeatTierTrees(GameObject tierRoot, StringBuilder sb, ref int total, ref int grounded, ref int floating)
        {
            var tempCols = new List<Collider>();
            foreach (var mf in tierRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || mf.GetComponent<Collider>() != null) continue;
                string nm = mf.transform.name.ToLowerInvariant();
                if (nm.Contains("pine") || nm.Contains("maple") || nm.Contains("peach") || nm.Contains("snag") || nm.Contains("jianmu") || nm.Contains("cloud") || nm.Contains("flame") || nm.Contains("smoke") || nm.Contains("water") || nm.Contains("fern") || nm.Contains("grass") || nm.Contains("shrub") || nm.Contains("leaf") || nm.Contains("vine") || nm.Contains("lantern"))
                    continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                tempCols.Add(mc);
            }
            Physics.SyncTransforms();

            for (int c = 0; c < tierRoot.transform.childCount; c++)
            {
                var tr = tierRoot.transform.GetChild(c);
                string nm = tr.name;
                if (!nm.Contains("_Pin_") && !nm.Contains("_Pine_") && !nm.Contains("_Snag_")) continue;
                total++;
                Vector3 orig = tr.position;
                bool hitOk = false;
                RaycastHit best = default;
                float bestDiff = float.MaxValue;
                foreach (var h in Physics.RaycastAll(orig + Vector3.up * 4.5f, Vector3.down, 18.0f))
                {
                    if (h.collider.transform.IsChildOf(tr) || h.normal.y < 0.15f) continue;
                    float d = Mathf.Abs(h.point.y - orig.y);
                    if (d < bestDiff) { bestDiff = d; best = h; hitOk = true; }
                }
                if (hitOk)
                {
                    tr.position = new Vector3(orig.x, best.point.y - 0.42f, orig.z);
                    grounded++;
                    sb.AppendLine($"[GROUNDED] {nm,-36} y={orig.y:F2}->{tr.position.y:F2} on {best.collider.name}");
                }
                else
                {
                    floating++;
                    sb.AppendLine($"[FLOATING] {nm,-36} pos={orig:F2}");
                }
            }
            foreach (var tc in tempCols) UnityEngine.Object.DestroyImmediate(tc);
            Physics.SyncTransforms();
        }

        static GameObject SpawnLanding(V18Assets a, Transform parent, string name, Vector3 pos, float yawDeg, Vector3 scale, Material mat, float colW = 6.2f, float colD = 6.2f, bool lightweight = false)
        {
            var pf = (lightweight && a.pfLandingLight) ? a.pfLandingLight : a.pfLandingV7;
            float flip = (lightweight && a.pfLandingLight) ? 0f : a.landFlipYaw;
            var go = Spawn(pf, parent, name, pos, yawDeg + flip, scale);
            ApplyAll(go, mat);
            float zSign = flip > 90f ? -1f : 1f;
            EnsureBoxCollider(go,
                new Vector3(0f, -0.5f, zSign * (colD * 0.5f / Mathf.Max(0.1f, scale.z))),
                new Vector3(colW / Mathf.Max(0.1f, scale.x), 1.0f, colD / Mathf.Max(0.1f, scale.z)));
            MarkStaticGI(go, 0.9f);
            return go;
        }

        static Vector3 BuildV7StairRun(
            Transform parent, string prefix, Vector3 startPos, float yawDeg, int flights,
            V18Assets a, Material stairMat, Material railMat, Material wallMat,
            bool rightRail, bool leftRail, List<Vector3> walk, bool addCurbFoliage = false, Material grassMat = null, Material fernMat = null)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 fwd = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            Vector3 p = startPos;
            for (int i = 0; i < flights; i++)
            {
                var st = Spawn(a.pfStairV7, parent, $"{prefix}_F{i}", p, yawDeg + a.stairFlipYaw, Vector3.one);
                ApplyAll(st, stairMat);
                foreach (var c in st.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                MarkStaticGI(st, 0.9f);

                var col = Spawn(a.pfStairCol, parent, $"{prefix}_Col{i}", p, yawDeg, Vector3.one);
                foreach (var mr in col.GetComponentsInChildren<MeshRenderer>()) mr.enabled = false;
                foreach (var mf in col.GetComponentsInChildren<MeshFilter>())
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }

                if (rightRail && a.pfSlopedRailV11)
                {
                    var rr = Spawn(a.pfSlopedRailV11, parent, $"{prefix}_RR{i}", p + right * 2.86f, yawDeg + a.railFlipYaw, Vector3.one);
                    ApplyAll(rr, railMat); MarkStaticGI(rr, 0.7f);
                    PlaceAshlarWall(a, parent, $"{prefix}_WR{i}", p + right * 2.94f + fwd * 2.16f + Vector3.up * 0.16f, yawDeg, 0.62f, wallMat);
                }
                if (leftRail && a.pfSlopedRailV11)
                {
                    var lr = Spawn(a.pfSlopedRailV11, parent, $"{prefix}_RL{i}", p - right * 2.86f, yawDeg + a.railFlipYaw, Vector3.one);
                    ApplyAll(lr, railMat); MarkStaticGI(lr, 0.7f);
                }
                if (addCurbFoliage && a.pfFern3D && a.pfGrass3D)
                {
                    Vector3 fp = p - right * 2.82f + fwd * 1.9f + Vector3.up * 0.95f;
                    var fGo = Spawn(i % 2 == 0 ? a.pfFern3D : a.pfGrass3D, parent, $"{prefix}_CurbF_{i}", fp, yawDeg + 42f, Vector3.one * 0.50f);
                    ApplyAll(fGo, i % 2 == 0 ? fernMat : grassMat);
                }
                walk.Add(p + fwd * (FlightRun * 0.5f) + Vector3.up * (FlightRise * 0.5f));
                p += fwd * FlightRun + Vector3.up * FlightRise;
            }
            walk.Add(p);
            return p;
        }

        static void PlaceAshlarWall(V18Assets a, Transform parent, string name, Vector3 outerTopEdge, float pathYawDeg, float lengthScaleX, Material mat)
        {
            if (!a.pfWallV6) return;
            Vector3 grounded = new Vector3(outerTopEdge.x, outerTopEdge.y - 0.20f, outerTopEdge.z);
            var w = Spawn(a.pfWallV6, parent, name, grounded, pathYawDeg + 90f + a.wallFlipYaw, new Vector3(lengthScaleX, 1f, 1f));
            ApplyAll(w, mat);
            MarkStaticGI(w, 0.6f);
        }

        static void PlaceFlatRailsV11(V18Assets a, Transform parent, string name, Vector3 ptA, Vector3 ptB, Material mat, bool useLOD = false)
        {
            var pf = (useLOD && a.pfFlatRailLOD) ? a.pfFlatRailLOD : a.pfFlatRailV11;
            if (!pf) return;
            bool alongZ = (useLOD && a.pfFlatRailLOD) ? MeasureIsAlongZ(pf) : a.flatRailAlongZ;
            float baseLen = (useLOD && a.pfFlatRailLOD) ? 2.40f : a.flatRailLen;
            Vector3 diff = ptB - ptA; diff.y = 0f;
            float dist = diff.magnitude;
            if (dist < 0.5f) return;
            int count = Mathf.Max(1, Mathf.RoundToInt(dist / baseLen));
            float scaleAlong = (dist / count) / baseLen;
            float dirYaw = Mathf.Atan2(diff.x, diff.z) * Mathf.Rad2Deg;
            float yaw = alongZ ? dirYaw : (dirYaw - 90f);
            Vector3 sc = alongZ ? new Vector3(1f, 1f, scaleAlong) : new Vector3(scaleAlong, 1f, 1f);
            for (int i = 0; i < count; i++)
            {
                var r = Spawn(pf, parent, $"{name}_{i}", Vector3.Lerp(ptA, ptB, (i + 0.5f) / count), yaw, sc);
                ApplyAll(r, mat);
                PlaceOnSurface(r, ptA.y - 0.14f);
                MarkStaticGI(r, 0.7f);
            }
        }

        static GameObject SpawnGrandGateV10(V18Assets a, Transform parent, string name, Vector3 pos, float yawDeg, Vector3 scale, Material wallMat, Material roofMat, Material woodMat, Material stoneMat, Material ironMat)
        {
            var g = Spawn(a.pfGrandGateV10, parent, name, pos, yawDeg + a.gateFlipYaw, scale);
            foreach (var r in g.GetComponentsInChildren<Renderer>())
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    string n = arr[i] ? arr[i].name.ToLowerInvariant() : r.gameObject.name.ToLowerInvariant();
                    if (n.Contains("roof") || n.Contains("tile")) arr[i] = roofMat;
                    else if (n.Contains("terracotta") || n.Contains("red")) arr[i] = wallMat;
                    else if (n.Contains("wood") || n.Contains("timber") || n.Contains("beam")) arr[i] = woodMat;
                    else if (n.Contains("iron")) arr[i] = ironMat;
                    else arr[i] = stoneMat;
                }
                r.sharedMaterials = arr;
            }
            // T2_GrandCliffGate_V10 native doorway floor is at local y=0 (its 4m ashlar skirt extends down to -4m to hug cliff edges!)
            // NEVER call PlaceOnSurface on it; destroy colliders so player walks straight through the open vaulted archway!
            foreach (var c in g.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            MarkStaticGI(g, 0.85f);
            return g;
        }

        static GameObject SpawnSculptedLantern(V18Assets a, Transform parent, string name, Vector3 pos, float scale, Material bronzeMat, Material coreMat, Color lightCol, float lightInt, float lightRange)
        {
            var l = Spawn(a.pfV18HangingLantern, parent, name, pos, 0f, Vector3.one * scale);
            foreach (var r in l.GetComponentsInChildren<Renderer>())
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                    arr[i] = (n.Contains("glow") || n.Contains("core")) ? coreMat : bronzeMat;
                }
                r.sharedMaterials = arr;
            }
            if (lightInt > 0.01f)
                SpawnPointGlow(parent, name + "_GlowPt", pos + Vector3.down * (0.45f * scale), lightCol, lightInt, lightRange);
            return l;
        }

        static void ApplyTreeMats(GameObject go, Material bark, Material leaves)
        {
            if (!go) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                    arr[i] = (n.Contains("leaf") || n.Contains("leaves") || n.Contains("needle") || n.Contains("foliage")) ? leaves : bark;
                }
                r.sharedMaterials = arr;
            }
        }

        static GameObject SpawnPHRock(GameObject pf, Transform parent, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material mat, float lmScale = 0.4f)
        {
            if (!pf) return null;
            var w = new GameObject(name);
            w.transform.SetParent(parent, false);
            w.transform.position = pos;
            w.transform.rotation = Quaternion.Euler(euler);
            w.transform.localScale = scale;
            PrefabUtility.InstantiatePrefab(pf, w.transform);
            ApplyAll(w, mat);
            // V28 Part B Solid Climbable Mountain & Foothold Rock Colliders: ALL near-field rocks, boulders, cliff shoulders & mountain terraces get real MeshColliders (exclude UnderCliff & T4 rear massif backdrop!)
            if (lmScale >= 0.20f && !name.Contains("SnowDriftPillow") && !name.Contains("Planter") && !name.Contains("Vista") && !name.Contains("Distant") && !name.Contains("UnderCliff") && !name.Contains("RearBasaltMassif"))
            {
                foreach (var mf in w.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh || mf.GetComponent<Collider>() != null) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }
            MarkStaticGI(w, lmScale);
            return w;
        }

        static void AlignTopBelow(GameObject go, float targetMaxY)
        {
            if (!go) return;
            var b = GetBounds(go);
            if (b.size.y > 0.01f)
                go.transform.position += Vector3.up * (targetMaxY - b.max.y);
        }

        // V25 Playable Runtime Helpers for T3-T9 (Player Clone + Living Ecology + Intra-Realm Portals + Anti-Fall Cliff Guardrails)
        static Camera SetupPlayablePlayerAndCamera(Scene targetScene, Vector3 spawnPos, NineHeavenWindField windField, out Transform playerTr)
        {
            const string TravelScene = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
            Camera mainCam = null;
            playerTr = null;
            if (File.Exists(Path.Combine(Application.dataPath, "../" + TravelScene)))
            {
                var srcScene = EditorSceneManager.OpenScene(TravelScene, OpenSceneMode.Additive);
                var keepNames = new HashSet<string> { "Player", "MainCamera", "Main Camera", "TravelHUD", "EventSystem" };
                foreach (var go in srcScene.GetRootGameObjects())
                {
                    if (!keepNames.Contains(go.name)) continue;
                    var clone = UnityEngine.Object.Instantiate(go);
                    clone.name = go.name;
                    SceneManager.MoveGameObjectToScene(clone, targetScene);
                    foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (!mb) continue;
                        string tn = mb.GetType().Name;
                        if (tn == "RealmAtmosphere" || tn == "NineHeavenCinematicPostFX")
                            UnityEngine.Object.DestroyImmediate(mb);
                    }
                    if (clone.name == "Player")
                    {
                        clone.transform.position = spawnPos;
                        clone.transform.rotation = Quaternion.identity;
                        playerTr = clone.transform;
                    }
                    var c = clone.GetComponentInChildren<Camera>();
                    if (c && !mainCam) mainCam = c;
                }
                EditorSceneManager.CloseScene(srcScene, true);
            }
            if (!mainCam)
            {
                var camGo = new GameObject("MainCamera");
                camGo.tag = "MainCamera";
                mainCam = camGo.AddComponent<Camera>();
            }
            mainCam.allowHDR = true;
            mainCam.nearClipPlane = 0.25f;
            mainCam.farClipPlane = 1500f;
            var camData = mainCam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.requiresDepthOption = CameraOverrideOption.On;
            camData.requiresColorOption = CameraOverrideOption.On;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camData.renderShadows = true;
            camData.dithering = true;

            if (windField && playerTr) windField.playerTransform = playerTr;
            return mainCam;
        }

        static NineHeavenLivingEnvironment AttachLivingEnv(GameObject tierRoot, NineHeavenLivingEnvironment.RealmEcologyKind kind)
        {
            if (!tierRoot) return null;
            var env = tierRoot.GetComponent<NineHeavenLivingEnvironment>() ?? tierRoot.AddComponent<NineHeavenLivingEnvironment>();
            env.ecologyKind = kind;
            env.tierRoot = tierRoot.transform;
            env.autoInitializeOnStart = true;
            return env;
        }

        static GameObject SpawnRealmPortal(Transform parent, string name, Vector3 pos, string label, Vector3 targetWorldPos, float targetYawDeg, int targetProfileIdx, Color beaconColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var p = go.AddComponent<NineHeavenRealmPortal>();
            p.portalLabel = label;
            p.mode = NineHeavenRealmPortal.PortalMode.TeleportInScene;
            p.targetWorldPosition = targetWorldPos;
            p.targetYawDeg = targetYawDeg;
            p.targetRealmProfileIndex = targetProfileIdx;
            p.triggerRadius = 3.2f;
            p.requireInteractKey = false;
            // Natural warm wayfinding glow so player always intuitively reads the ascension path with zero UI clutter!
            SpawnPointGlow(go.transform, name + "_WayfinderLight", pos + Vector3.up * 2.1f, beaconColor, 14.0f, 13.0f);
            return go;
        }

        static void AddGentleCliffGuardrail(Transform parent, string name, Vector3 ptA, Vector3 ptB, float height = 2.6f)
        {
            Vector3 diff = ptB - ptA;
            float len = new Vector2(diff.x, diff.z).magnitude;
            if (len < 0.5f) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = 2; // Ignore Raycast: blocks CharacterController cliff-falls cleanly while NEVER causing 3rd-person camera snap-in!
            go.transform.position = (ptA + ptB) * 0.5f + Vector3.up * (height * 0.5f - 0.25f);
            go.transform.rotation = Quaternion.LookRotation(new Vector3(diff.x, 0f, diff.z).normalized, Vector3.up);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.40f, height, len + 0.6f);
        }

        static Material MakeV24WeatheredStoneURP(string matName, Shader shPbr, string heroId, Texture2D skyTex, Color tint, float bumpScale, float detailStr, float creviceStr, float lichenAmt, float topMossAmt)
        {
            return SaveMat(matName, shPbr, mat =>
            {
                string pre = $"{V18Tex}/V24_Heroes/{heroId}";
                var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(pre + "_albedo.png");
                var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(pre + "_normal.png");
                var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(pre + "_ao.png");
                var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(pre + "_metallic_smoothness.png");
                if (alb) mat.SetTexture("_MainTex", alb);
                if (nrm) mat.SetTexture("_BumpMap", nrm);
                if (ao) mat.SetTexture("_OcclusionMap", ao);
                if (ms) mat.SetTexture("_MetallicGlossMap", ms);
                if (skyTex) mat.SetTexture("_SkyDomeTex", skyTex);
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetColor("_Color", tint);
                mat.SetFloat("_Desaturate", 0.24f);
                mat.SetFloat("_AlbedoLift", 1.08f);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.SetFloat("_GlossScale", 0.42f);
                mat.SetFloat("_DetailScale", 4.2f);
                mat.SetFloat("_DetailStrength", detailStr);
                mat.SetFloat("_MacroVar", 0.24f);
                mat.SetFloat("_CrackStrength", 0.14f);
                mat.SetFloat("_CrackScale", 1.85f);
                mat.SetFloat("_RunoffStrength", 0.22f);
                mat.SetColor("_CreviceColor", new Color(0.20f, 0.21f, 0.20f, 1f));
                mat.SetFloat("_CreviceStrength", creviceStr);
                mat.SetColor("_LichenColor", new Color(0.76f, 0.78f, 0.72f, 1f));
                mat.SetFloat("_LichenAmount", lichenAmt);
                mat.SetColor("_TopColor", new Color(0.26f, 0.32f, 0.19f, 1f));
                mat.SetFloat("_TopAmount", topMossAmt);
                mat.SetFloat("_TopThreshold", 0.62f);
                mat.SetFloat("_Wetness", 0.12f);
                mat.SetFloat("_SHFloor", 0.80f);
            });
        }

        static Material MakeV24HeroLitURP(string matName, Shader shLit, string heroId, Color tint, float metallic, float smoothness, float bumpScale)
        {
            return SaveMat(matName, shLit, mat =>
            {
                string pre = $"{V18Tex}/V24_Heroes/{heroId}";
                var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(pre + "_albedo.png");
                var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(pre + "_normal.png");
                var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(pre + "_ao.png");
                var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(pre + "_metallic_smoothness.png");
                if (alb) mat.SetTexture("_BaseMap", alb);
                mat.SetColor("_BaseColor", tint);
                if (nrm)
                {
                    mat.SetTexture("_BumpMap", nrm);
                    mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (ms)
                {
                    mat.SetTexture("_MetallicGlossMap", ms);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                if (ao)
                {
                    mat.SetTexture("_OcclusionMap", ao);
                    mat.SetFloat("_OcclusionStrength", 0.92f);
                }
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
            });
        }

        static void SpawnBeaconFireAndSmoke(Transform parent, string name, Vector3 basePos, Material flameMat, Material smokeMat, float scale, Material ashSpriteMat = null)
        {
            // Wide low roaring ember firebed (authentic T4.png proportions — NOT a tall yellow cone!)
            for (int k = 0; k < 3; k++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = $"{name}_Flame_{k}";
                q.transform.SetParent(parent, false);
                q.transform.position = basePos + Vector3.up * (1.28f * scale);
                q.transform.rotation = Quaternion.Euler(0f, k * 60f, 0f);
                q.transform.localScale = new Vector3(3.4f * scale, 2.85f * scale, 1f);
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = flameMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            // Dynamic curling volumetric smoke is driven 100% by NineHeavenLivingEnvironment.CreateBrazierSmokeEmitter (ZERO static blurred smoke quads!)
        }

        static void SpawnGodRayShaft(Transform parent, string name, Vector3 pos, Vector3 euler, Vector2 size, Material rayMat)
        {
            if (!rayMat) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(parent, false);
            q.transform.position = pos;
            q.transform.rotation = Quaternion.Euler(euler);
            q.transform.localScale = new Vector3(size.x, size.y, 1f);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = rayMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        static void SpawnTierClouds(Transform parent, Vector3 center, Material bankMat, Material seaMat, int count, float seaDrop = 20f)
        {
            var qSea = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(qSea.GetComponent<Collider>());
            qSea.name = "TierCloudSeaSheet";
            qSea.transform.SetParent(parent, false);
            qSea.transform.position = center + Vector3.down * seaDrop;
            qSea.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            qSea.transform.localScale = new Vector3(380f, 380f, 1f);
            qSea.GetComponent<MeshRenderer>().sharedMaterial = seaMat;

            var rng = new System.Random(center.GetHashCode() ^ 20261206);
            for (int i = 0; i < count; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = $"TierCloudBank_{i:00}";
                q.transform.SetParent(parent, false);
                float dx = Mathf.Lerp(-90f, 90f, (float)rng.NextDouble());
                float dy = Mathf.Lerp(-16f, 2f, (float)rng.NextDouble());
                float dz = Mathf.Lerp(-25f, 95f, (float)rng.NextDouble());
                float sz = Mathf.Lerp(48f, 96f, (float)rng.NextDouble());
                q.transform.position = center + new Vector3(dx, dy, dz);
                q.transform.rotation = Quaternion.Euler(Mathf.Lerp(24f, 40f, (float)rng.NextDouble()), Mathf.Lerp(-35f, 35f, (float)rng.NextDouble()), 0f);
                q.transform.localScale = new Vector3(sz, sz * 0.56f, 1f);
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = bankMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        static void SpawnVistaKarstPeaks(Transform parent, Vector3 origin, V18Assets a, Material mat, (Vector3 off, Vector3 sc, float yaw, bool useKarst)[] specs)
        {
            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                var pf = sp.useKarst && a.pfKarstPier4K ? a.pfKarstPier4K : (i % 2 == 0 ? a.pfMassifA : a.pfMassifB);
                if (!pf) continue;
                var go = Spawn(pf, parent, $"VistaPeak_{i:00}", origin + sp.off, sp.yaw, sp.sc);
                ApplyAll(go, mat);
                MarkStaticGI(go, 0.15f);
            }
        }

        // =========================================================================
        // V27 HIGH-HEAVEN CELESTIAL VISTA & WALKABLE FLOATING SANCTUARY HELPERS
        // =========================================================================
        static void SpawnCelestialCloudSea(Transform parent, Vector3 center, Material bankMat, Material seaMat, int bankCount, float seaDrop = 24f, float radius = 195f)
        {
            var qSea = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(qSea.GetComponent<Collider>());
            qSea.name = "V27_CelestialCloudSeaFloor";
            qSea.transform.SetParent(parent, false);
            qSea.transform.position = center + Vector3.down * seaDrop;
            qSea.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            qSea.transform.localScale = new Vector3(radius * 3.4f, radius * 3.4f, 1f);
            var seaMr = qSea.GetComponent<MeshRenderer>();
            seaMr.sharedMaterial = seaMat;
            seaMr.shadowCastingMode = ShadowCastingMode.Off;
            seaMr.receiveShadows = false;

            var rng = new System.Random(center.GetHashCode() ^ 27012026);
            for (int i = 0; i < bankCount; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = $"V27_CelestialCloudBank_{i:00}";
                q.transform.SetParent(parent, false);
                float ang = (i / (float)bankCount) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.25f;
                bool outer = (i % 2 == 1);
                float dist = outer ? Mathf.Lerp(radius * 0.56f, radius * 0.96f, (float)rng.NextDouble())
                                   : Mathf.Lerp(radius * 0.26f, radius * 0.54f, (float)rng.NextDouble());
                float dy = outer ? Mathf.Lerp(-seaDrop * 0.72f, -seaDrop * 0.18f, (float)rng.NextDouble())
                                 : Mathf.Lerp(-seaDrop * 0.92f, -seaDrop * 0.42f, (float)rng.NextDouble());
                float sz = outer ? Mathf.Lerp(95f, 155f, (float)rng.NextDouble())
                                 : Mathf.Lerp(56f, 96f, (float)rng.NextDouble());
                Vector3 pos = center + new Vector3(Mathf.Cos(ang) * dist, dy, Mathf.Sin(ang) * dist);
                q.transform.position = pos;
                float faceYaw = Mathf.Atan2(-Mathf.Cos(ang), -Mathf.Sin(ang)) * Mathf.Rad2Deg;
                q.transform.rotation = Quaternion.Euler(Mathf.Lerp(26f, 44f, (float)rng.NextDouble()), faceYaw, 0f);
                q.transform.localScale = new Vector3(sz, sz * 0.52f, 1f);
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = bankMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        static GameObject SpawnCelestialPalaceVista(Transform parent, V18Assets a, string name, Vector3 pos, float yaw, float scale, Material stoneMat, Material wallMat, Material roofMat, Material cliffMat = null, Material cloudBankMat = null)
        {
            if (!a.pfV27CelestialPalace) return null;
            var go = Spawn(a.pfV27CelestialPalace, parent, name, pos, yaw, Vector3.one * scale);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                    arr[i] = n.Contains("cliff") ? (cliffMat ?? stoneMat)
                           : (n.Contains("roof") ? roofMat
                           : (n.Contains("wall") ? wallMat : stoneMat));
                }
                r.sharedMaterials = arr;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (cloudBankMat)
            {
                // Soft billowing cloud collar hugging the jagged underside cliff base so floating citadels emerge organically from clouds!
                for (int k = 0; k < 2; k++)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                    q.name = $"{name}_CloudCollar_{k}";
                    q.transform.SetParent(parent, false);
                    q.transform.position = pos + new Vector3((k == 0 ? -8f : 8f) * scale, -13.5f * scale, (k == 0 ? -12f : 6f) * scale);
                    q.transform.rotation = Quaternion.Euler(22f, yaw + (k == 0 ? 180f : 0f), 0f);
                    q.transform.localScale = new Vector3(68f * scale, 34f * scale, 1f);
                    var mr = q.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = cloudBankMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
            MarkStaticGI(go, 0.12f);
            return go;
        }

        static GameObject SpawnCelestialSkyPillarVista(Transform parent, V18Assets a, string name, Vector3 pos, float yaw, Vector3 scale, Material stoneMat, Material bronzeMat)
        {
            if (!a.pfV27SkyPillar) return null;
            var go = Spawn(a.pfV27SkyPillar, parent, name, pos, yaw, scale);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                    arr[i] = n.Contains("bronze") ? bronzeMat : stoneMat;
                }
                r.sharedMaterials = arr;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            MarkStaticGI(go, 0.12f);
            return go;
        }

        static GameObject SpawnFloatingIslandVista(Transform parent, V18Assets a, string name, Vector3 pos, float yaw, Vector3 scale, Material stoneMat, Material cliffMat)
        {
            if (!a.pfV27FloatingIsland) return null;
            var go = Spawn(a.pfV27FloatingIsland, parent, name, pos, yaw, scale);
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                    arr[i] = n.Contains("cliff") ? cliffMat : stoneMat;
                }
                r.sharedMaterials = arr;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            MarkStaticGI(go, 0.15f);
            return go;
        }

        enum FloatingSanctuaryTheme
        {
            KunlunPeachJade,       // T7: Left overarching twin-trunk immortal peach tree + right-back angled white-jade pavilion + Tang stone lantern + sage banner + mossy roots
            StarObservatoryCrimson // T8: Right dragon-coiled cliff crimson maple + left-back angled vermilion stargazing pavilion + dragon bronze brazier + celestial Huabiao star-pillar
        }

        static Vector3 SpawnWalkableFloatingSanctuary(
            Transform parent, V18Assets a, V18Mats m, string tag,
            Vector3 bridgeStart, float yawDeg,
            Material deckMat, Material railMat, Material islandCliffMat,
            Material pavWallMat, Material pavRoofMat, Material barkMat, Material foliageMat,
            Color lampGlowColor, List<Vector3> walk,
            FloatingSanctuaryTheme theme = FloatingSanctuaryTheme.KunlunPeachJade)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 fwd = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            const float span = 10.0f;
            Vector3 bridgeEnd = bridgeStart + fwd * span;
            Vector3 bridgeMid = Vector3.Lerp(bridgeStart, bridgeEnd, 0.5f) + Vector3.up * 0.88f;
            Vector3 islandCenter = bridgeEnd + fwd * 5.2f;

            // 1. Graceful Arched Carved Jade/Stone Cloud-Stepping Sky Bridge (auto-oriented flush from bridgeStart -> bridgeEnd!)
            if (a.pfV27CloudBridge)
            {
                var brGo = Spawn(a.pfV27CloudBridge, parent, $"{tag}_CloudBridge", bridgeStart, yawDeg, Vector3.one);
                foreach (var c in brGo.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                var b = GetBounds(brGo);
                Vector3 targetMidXZ = Vector3.Lerp(bridgeStart, bridgeEnd, 0.5f);
                if (Vector3.Distance(new Vector3(b.center.x, 0f, b.center.z), new Vector3(targetMidXZ.x, 0f, targetMidXZ.z)) > 2.5f)
                {
                    brGo.transform.rotation = Quaternion.Euler(0f, yawDeg + 180f, 0f);
                    b = GetBounds(brGo);
                }
                brGo.transform.position += new Vector3(targetMidXZ.x - b.center.x, 0f, targetMidXZ.z - b.center.z);
                foreach (var r in brGo.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        arr[i] = n.Contains("rail") ? railMat : deckMat;
                    }
                    r.sharedMaterials = arr;
                }
                MarkStaticGI(brGo, 0.65f);
            }

            // Smooth 2-segment walkable bridge ramp collider + subtle Layer-2 cliff guardrails (zero camera snap!)
            CreateBridgeRampCollider(parent, $"{tag}_BridgeCol_A", bridgeStart, bridgeMid, 3.4f);
            CreateBridgeRampCollider(parent, $"{tag}_BridgeCol_B", bridgeMid, bridgeEnd, 3.4f);
            AddGentleCliffGuardrail(parent, $"{tag}_BridgeGuard_L1", bridgeStart - right * 1.72f, bridgeMid - right * 1.72f, 2.2f);
            AddGentleCliffGuardrail(parent, $"{tag}_BridgeGuard_L2", bridgeMid - right * 1.72f, bridgeEnd - right * 1.72f, 2.2f);
            AddGentleCliffGuardrail(parent, $"{tag}_BridgeGuard_R1", bridgeStart + right * 1.72f, bridgeMid + right * 1.72f, 2.2f);
            AddGentleCliffGuardrail(parent, $"{tag}_BridgeGuard_R2", bridgeMid + right * 1.72f, bridgeEnd + right * 1.72f, 2.2f);

            // 2. Sculpted Floating Celestial Island (distinct island rotation per theme so rock facets never look duplicated!)
            if (a.pfV27FloatingIsland)
            {
                float isleYaw = theme == FloatingSanctuaryTheme.KunlunPeachJade ? yawDeg + 22f : yawDeg - 68f;
                Vector3 isleScale = theme == FloatingSanctuaryTheme.KunlunPeachJade ? new Vector3(1.14f, 1.10f, 1.14f) : new Vector3(1.12f, 1.20f, 1.12f);
                var islGo = Spawn(a.pfV27FloatingIsland, parent, $"{tag}_FloatingIslandMesh", islandCenter, isleYaw, isleScale);
                foreach (var c in islGo.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                var ib = GetBounds(islGo);
                islGo.transform.position += Vector3.up * (islandCenter.y - ib.max.y);
                foreach (var r in islGo.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        arr[i] = n.Contains("cliff") ? islandCliffMat : deckMat;
                    }
                    r.sharedMaterials = arr;
                }
                MarkStaticGI(islGo, 0.70f);
            }
            var deckColGo = new GameObject($"{tag}_FloatingIslandDeckCol");
            deckColGo.transform.SetParent(parent, false);
            deckColGo.transform.position = islandCenter + Vector3.down * 0.4f;
            deckColGo.transform.rotation = rot;
            var bc = deckColGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(11.4f, 0.8f, 11.4f);

            // Anti-fall octagonal rim guardrails around floating island (leave bridge entry mouth 100% open!)
            float rad = 5.45f;
            AddGentleCliffGuardrail(parent, $"{tag}_RimGuard_Back", islandCenter + fwd * rad - right * 3.8f, islandCenter + fwd * rad + right * 3.8f, 2.4f);
            AddGentleCliffGuardrail(parent, $"{tag}_RimGuard_L1", islandCenter - right * rad - fwd * 2.8f, islandCenter - right * rad + fwd * 3.2f, 2.4f);
            AddGentleCliffGuardrail(parent, $"{tag}_RimGuard_R1", islandCenter + right * rad - fwd * 2.8f, islandCenter + right * rad + fwd * 3.2f, 2.4f);
            AddGentleCliffGuardrail(parent, $"{tag}_RimGuard_FL", islandCenter - fwd * rad - right * 4.2f, islandCenter - fwd * rad - right * 1.85f, 2.4f);
            AddGentleCliffGuardrail(parent, $"{tag}_RimGuard_FR", islandCenter - fwd * rad + right * 1.85f, islandCenter - fwd * rad + right * 4.2f, 2.4f);

            // 3. V29 Bespoke "One-Island One-Vista" Sanctuary Dressing (ZERO mirrored/duplicated layouts or trees!)
            void StylePavilion(GameObject pav)
            {
                if (!pav) return;
                foreach (var c in pav.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var r in pav.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        arr[i] = (n.Contains("roof") || n.Contains("tile")) ? pavRoofMat : (n.Contains("stone") || n.Contains("base") ? railMat : pavWallMat);
                    }
                    r.sharedMaterials = arr;
                }
                PlaceOnSurface(pav, islandCenter.y);
                MarkStaticGI(pav, 0.72f);
            }

            if (theme == FloatingSanctuaryTheme.KunlunPeachJade)
            {
                // T7 「昆仑云屿 · 瑶池仙桃玉阁」: Right-back angled jade pavilion + LEFT overarching twin-trunk immortal peach tree + mossy garden boulders + Tang stone lantern + sage banner!
                if (a.pfPavilion)
                    StylePavilion(Spawn(a.pfPavilion, parent, $"{tag}_JadePavilion_R", islandCenter + fwd * 2.25f + right * 1.35f, yawDeg + 158f, Vector3.one * 1.16f));

                GameObject peachPf = a.pfV29T7PeachTree ? a.pfV29T7PeachTree : a.pfMapleOverhang;
                if (peachPf)
                {
                    Vector3 treePos = islandCenter - right * 3.55f + fwd * 1.85f + Vector3.down * 0.20f;
                    var tr = Spawn(peachPf, parent, $"{tag}_KunlunPeachHeroTree", treePos, yawDeg - 160f, Vector3.one * 0.94f);
                    foreach (var c in tr.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    ApplyTreeMats(tr, barkMat, foliageMat);
                    // Natural mossy jade garden rocks & fern tufts cradling the peach tree buttress roots
                    if (a.pfRockMoss1)
                    {
                        var rk = Spawn(a.pfRockMoss1, parent, $"{tag}_PeachRootRock", treePos + right * 0.25f + Vector3.up * 0.12f, yawDeg + 35f, new Vector3(0.55f, 0.36f, 0.52f));
                        foreach (var c in rk.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                        ApplyAll(rk, islandCliffMat); MarkStaticGI(rk, 0.45f);
                    }
                    if (a.pfV22FernPatch)
                    {
                        var fn = Spawn(a.pfV22FernPatch, parent, $"{tag}_PeachRootFerns", treePos + right * 0.85f - fwd * 0.65f + Vector3.up * 0.20f, yawDeg - 25f, Vector3.one * 0.72f);
                        foreach (var c in fn.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                        ApplyAll(fn, m.t3LushFernMat);
                    }
                }

                // Asymmetric Kunlun garden accents: Carved Tang stone lantern at left bridgehead, Vine lantern post at far-right rim, Jade censer on right terrace, fluttering Sage banner back-left!
                GameObject leftLampPf = a.pfV24TangLantern ? a.pfV24TangLantern : a.pfT7BridgeLantern;
                if (leftLampPf)
                {
                    var tl = Spawn(leftLampPf, parent, $"{tag}_TangJadeLantern_L", bridgeEnd - right * 2.25f + fwd * 0.95f, yawDeg + 18f, Vector3.one * 0.82f);
                    foreach (var c in tl.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    if (a.pfV24TangLantern && m.v24TangLantern) ApplyAll(tl, m.v24TangLantern);
                    PlaceOnSurface(tl, islandCenter.y);
                }
                if (a.pfV19VineLanternPost)
                {
                    var vp = Spawn(a.pfV19VineLanternPost, parent, $"{tag}_VineLanternPost_R", islandCenter + right * 4.10f + fwd * 0.15f, yawDeg - 95f, Vector3.one * 0.92f);
                    foreach (var c in vp.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    ApplyAll(vp, railMat);
                    PlaceOnSurface(vp, islandCenter.y);
                }
                if (a.pfCenser)
                {
                    var cen = Spawn(a.pfCenser, parent, $"{tag}_JadeCenser_R", islandCenter + right * 3.15f - fwd * 1.45f, yawDeg + 42f, Vector3.one * 1.06f);
                    foreach (var c in cen.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    PlaceOnSurface(cen, islandCenter.y + 0.02f);
                }
                if (a.pfV19CourtyardBanner)
                {
                    var bn = Spawn(a.pfV19CourtyardBanner, parent, $"{tag}_KunlunSageBanner_BL", islandCenter - right * 3.95f + fwd * 3.85f, yawDeg + 145f, Vector3.one * 0.88f);
                    foreach (var c in bn.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    foreach (var r in bn.GetComponentsInChildren<Renderer>(true))
                    {
                        var arr = r.sharedMaterials;
                        for (int i = 0; i < arr.Length; i++)
                        {
                            string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                            arr[i] = (n.Contains("cloth") || n.Contains("banner") || n.Contains("flag")) ? (m.t7SageBannerCloth ? m.t7SageBannerCloth : m.bannerCloth) : railMat;
                        }
                        r.sharedMaterials = arr;
                    }
                    PlaceOnSurface(bn, islandCenter.y);
                }
                SpawnPointGlow(parent, $"{tag}_SanctuaryGlow", islandCenter + fwd * 1.6f + right * 1.0f + Vector3.up * 3.2f, lampGlowColor, 17.5f, 18f);
            }
            else
            {
                // T8 「天街星阙 · 凌霄观星朱阁」: Left-back angled vermilion stargazing pavilion + RIGHT dragon-coiled cliff crimson maple + Bronze Dragon Brazier front-left + Celestial Huabiao star-pillar back-right!
                if (a.pfPavilion)
                    StylePavilion(Spawn(a.pfPavilion, parent, $"{tag}_StarPavilion_L", islandCenter + fwd * 2.55f - right * 1.45f, yawDeg + 204f, Vector3.one * 1.20f));

                GameObject maplePf = a.pfV29T8StarMaple ? a.pfV29T8StarMaple : a.pfMapleOverhang;
                if (maplePf)
                {
                    Vector3 treePos = islandCenter + right * 3.65f + fwd * 1.35f + Vector3.down * 0.16f;
                    var tr = Spawn(maplePf, parent, $"{tag}_DragonCliffMapleHeroTree", treePos, yawDeg - 155f, Vector3.one * 0.94f);
                    foreach (var c in tr.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    ApplyTreeMats(tr, barkMat, foliageMat);
                    // Sculpted dark cliff-slate outcrop anchoring the dragon-coiled crimson maple roots on the rim
                    if (a.pfBoulder1)
                    {
                        var rk = Spawn(a.pfBoulder1, parent, $"{tag}_MapleCliffAnchorRock", treePos - right * 0.15f + Vector3.up * 0.15f, yawDeg - 40f, new Vector3(0.58f, 0.42f, 0.56f));
                        foreach (var c in rk.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                        ApplyAll(rk, islandCliffMat); MarkStaticGI(rk, 0.45f);
                    }
                }

                // Imperial Stargazing Observatory Landmarks: Celestial Huabiao Pillar (back-right) + Bronze Dragon Brazier (front-left) + staggered Golden Lotus Lamps!
                if (a.pfT9Huabiao)
                {
                    var hb = Spawn(a.pfT9Huabiao, parent, $"{tag}_StarDialHuabiao_BR", islandCenter + right * 3.55f + fwd * 4.05f, yawDeg - 145f, Vector3.one * 0.54f);
                    foreach (var c in hb.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    PlaceOnSurface(hb, islandCenter.y);
                    MarkStaticGI(hb, 0.65f);
                }
                GameObject brazierPf = a.pfV24DragonBrazier ? a.pfV24DragonBrazier : a.pfT4DragonBrazier;
                if (brazierPf)
                {
                    var br = Spawn(brazierPf, parent, $"{tag}_StarDragonBrazier_FL", islandCenter - right * 3.25f - fwd * 1.55f, yawDeg + 48f, Vector3.one * 0.86f);
                    foreach (var c in br.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    if (a.pfV24DragonBrazier && m.v24DragonBrazier) ApplyAll(br, m.v24DragonBrazier);
                    PlaceOnSurface(br, islandCenter.y);
                    SpawnPointGlow(parent, $"{tag}_BrazierWarmGlow", islandCenter - right * 3.25f - fwd * 1.55f + Vector3.up * 1.95f, new Color(1.00f, 0.72f, 0.36f), 11.0f, 11f);
                }
                if (a.pfT9LotusLamp)
                {
                    var l1 = Spawn(a.pfT9LotusLamp, parent, $"{tag}_StarLotusLamp_EntryR", bridgeEnd + right * 2.15f + fwd * 0.70f, yawDeg - 20f, Vector3.one * 1.05f);
                    var l2 = Spawn(a.pfT9LotusLamp, parent, $"{tag}_StarLotusLamp_PavStep", islandCenter + right * 0.95f + fwd * 1.35f, yawDeg + 15f, Vector3.one * 0.96f);
                    foreach (var c in l1.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    foreach (var c in l2.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    PlaceOnSurface(l1, islandCenter.y);
                    PlaceOnSurface(l2, islandCenter.y);
                }
                SpawnPointGlow(parent, $"{tag}_SanctuaryGlow", islandCenter + fwd * 2.0f - right * 1.2f + Vector3.up * 3.3f, lampGlowColor, 18.5f, 19f);
            }

            // 4. Register 3 Explicit Walkable Floating-Island Checkpoints (audited by V25 Capsule Walkability!)
            var wpList = new (string suffix, Vector3 pos)[]
            {
                ("BridgeMid", bridgeMid),
                ("IslandEntry", bridgeEnd + fwd * 1.8f),
                ("IslandOverlook", islandCenter - fwd * 0.8f),
            };
            foreach (var wp in wpList)
            {
                var mGo = new GameObject($"V27_FloatWalkPoint_{tag}_{wp.suffix}");
                mGo.transform.SetParent(parent, false);
                mGo.transform.position = wp.pos;
                walk?.Add(wp.pos);
            }
            return islandCenter;
        }

        static ReflectionProbe AddTierProbe(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var rp = go.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            rp.size = size;
            rp.resolution = 256;
            rp.intensity = 0.90f;
            rp.boxProjection = false;
            return rp;
        }

        static void CreateBridgeRampCollider(Transform parent, string name, Vector3 pa, Vector3 pb, float width)
        {
            Vector3 diff = pb - pa;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = (pa + pb) * 0.5f + Vector3.down * 0.45f;
            go.transform.rotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(width, 0.9f, diff.magnitude + 1.4f);
        }

        static void SpawnPointGlow(Transform parent, string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var lt = go.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = col; lt.intensity = intensity; lt.range = range;
            lt.shadows = LightShadows.None;
        }

        static void PlaceAnchor(Transform parent, string id, string zoneId, Vector3 pos, string note)
        {
            var go = new GameObject("Anchor_" + id);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var wa = go.AddComponent<WorldAnchor>();
            wa.anchorId = id; wa.zoneId = zoneId; wa.note = note;
        }

        static GameObject Spawn(GameObject pf, Transform parent, string name, Vector3 pos, float yaw, Vector3 scale)
        {
            if (!pf) return new GameObject(name + "_Missing");
            var w = new GameObject(name);
            w.transform.SetParent(parent, false);
            w.transform.position = pos;
            w.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            w.transform.localScale = scale;
            PrefabUtility.InstantiatePrefab(pf, w.transform);
            return w;
        }

        static void ApplyAll(GameObject go, Material mat)
        {
            if (!go || !mat) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }
        }

        static void EnsureBoxCollider(GameObject go, Vector3 center, Vector3 size)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            var bc = go.AddComponent<BoxCollider>();
            bc.center = center; bc.size = size;
        }

        static void PlaceOnSurface(GameObject go, float surfaceY)
        {
            var b = GetBounds(go);
            go.transform.position += Vector3.up * (surfaceY - b.min.y);
        }

        static Bounds GetBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static void MarkStaticGI(GameObject go, float lmScale = 0.8f)
        {
            if (!go) return;
            var flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
            foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(tr.gameObject, flags);
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var so = new SerializedObject(mr);
                var p = so.FindProperty("m_ScaleInLightmap");
                if (p != null) { p.floatValue = lmScale; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }

        static Material MakeURPPbr(string name, Shader sh, string fullTexPrefix, Texture2D skyDome, Action<Material> setup)
        {
            return SaveMat(name, sh, mat =>
            {
                var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(fullTexPrefix + "_albedo.png");
                var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(fullTexPrefix + "_normal.png");
                var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(fullTexPrefix + "_ao.png");
                var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(fullTexPrefix + "_metallic_smoothness.png");
                var disp = AssetDatabase.LoadAssetAtPath<Texture2D>(fullTexPrefix + "_disp.png") ?? AssetDatabase.LoadAssetAtPath<Texture2D>(fullTexPrefix + "_height.png");
                if (alb) mat.SetTexture("_MainTex", alb);
                if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
                if (ao) mat.SetTexture("_OcclusionMap", ao);
                if (ms) { mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICGLOSSMAP"); }
                if (disp) mat.SetTexture("_HeightMap", disp);
                if (skyDome) mat.SetTexture("_SkyDomeTex", skyDome);
                // Unlock rich per-tier skylight SH bounce after OptiX bake across ALL T3-T9 materials (T1/T2 keep default 0.10!)
                mat.SetFloat("_SHFloor", 0.74f);
                setup(mat);
            });
        }

        static Material MakeFoliageURP(string name, Shader sh, string fullPrefix, Color tint, Color trans, float transStr, float desat, float cutoff, float snowFrost = 0f)
        {
            return SaveMat(name, sh, mat =>
            {
                var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPrefix + "_RGBA.png");
                var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPrefix + "_normal.png");
                if (alb) mat.SetTexture("_MainTex", alb);
                if (nrm) mat.SetTexture("_BumpMap", nrm);
                mat.SetColor("_Color", tint);
                mat.SetFloat("_Cutoff", cutoff);
                mat.SetFloat("_Desaturate", desat);
                mat.SetFloat("_NormalUpBias", 0.34f);
                mat.SetFloat("_WindStrength", 0.26f); mat.SetFloat("_WindSpeed", 1.35f); mat.SetFloat("_FlutterAmp", 0.032f);
                mat.SetColor("_TranslucencyColor", trans); mat.SetFloat("_TranslucencyStrength", transStr);
                mat.SetFloat("_SnowFrost", snowFrost);
            });
        }

        static Material MakePHFoliageURP(string name, Shader shFol, string modelId, Color tint, float heightScale = 0.60f)
        {
            return SaveMat(name, shFol, mat =>
            {
                var alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{V6PHTex}/{modelId}_diff_2k.jpg");
                var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{V6PHTex}/{modelId}_nor_gl_2k.jpg");
                if (alb) mat.SetTexture("_MainTex", alb);
                if (nrm) mat.SetTexture("_BumpMap", nrm);
                mat.SetColor("_Color", tint);
                mat.SetFloat("_Cutoff", 0.05f); // Poly Haven 3D grass/fern geometry is opaque sculpted blades!
                mat.SetFloat("_Desaturate", 0.12f);
                mat.SetFloat("_NormalUpBias", 0.52f);
                // Height-based root pinning (roots at y<=0 stay 100% anchored while tips roll in travelling alpine wind waves!) + Wukong footsteps grass-parting!
                mat.SetFloat("_HeightWindMask", 1.0f);
                mat.SetFloat("_WindHeightScale", heightScale);
                mat.SetFloat("_WindStrength", 0.64f);
                mat.SetFloat("_WindSpeed", 1.70f);
                mat.SetFloat("_FlutterAmp", 0.052f);
                mat.SetFloat("_PlayerBendStrength", 0.95f);
                mat.SetColor("_TranslucencyColor", new Color(tint.r * 0.72f, tint.g * 0.85f, tint.b * 0.35f, 1f));
                mat.SetFloat("_TranslucencyStrength", 0.24f);
                mat.SetFloat("_SnowFrost", 0f);
            });
        }

        static Material MakeSkyURP(string name, Shader shSky, string texName, Color tint, Color horiz, float exp, float rot, float rawPreserve, string exrName = null)
        {
            return SaveMat(name, shSky, mat =>
            {
                Texture2D hdrSky = !string.IsNullOrEmpty(exrName)
                    ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{V18Tex}/V24_HDRI/{exrName}")
                    : null;
                mat.SetTexture("_SkyTex", hdrSky ?? LoadVNextTex(texName) ?? LoadV2Tex("T_V3_SkyDramatic_Panorama.png"));
                mat.SetColor("_Tint", tint);
                mat.SetColor("_HorizonColor", horiz);
                mat.SetColor("_LowerMistColor", horiz * 0.88f);
                mat.SetFloat("_Exposure", exp);
                mat.SetFloat("_Rotation", rot);
                mat.SetFloat("_RawPreserve", rawPreserve);
            });
        }

        static Material SaveMat(string name, Shader sh, Action<Material> setup)
        {
            string path = V18MatsDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = sh;
            setup(mat);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void RenderCam(Camera cam, string fileName, string outDir, Vector3 pos, Vector3 lookAt, float fov)
        {
            var oldPos = cam.transform.position; var oldRot = cam.transform.rotation; var oldFov = cam.fieldOfView;
            bool oldMsaa = cam.allowMSAA;
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, Vector3.up);
            cam.fieldOfView = fov;
            cam.allowHDR = true;
            cam.allowMSAA = false;
            int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 1;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
            cam.targetTexture = null; RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(tex);
            cam.transform.position = oldPos; cam.transform.rotation = oldRot; cam.fieldOfView = oldFov;
            cam.allowMSAA = oldMsaa;
        }

        static bool MeasureIsAlongZ(GameObject pf)
        {
            var t = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            var b = GetBounds(t); bool az = b.size.z > b.size.x;
            UnityEngine.Object.DestroyImmediate(t); return az;
        }

        static float MeasureBoundsCenterZ(GameObject pf)
        {
            var t = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            var b = GetBounds(t); float cz = b.center.z;
            UnityEngine.Object.DestroyImmediate(t); return cz;
        }

        static Texture2D LoadV6Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/" + n);
        static Texture2D LoadV2Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(V2Tex + "/" + n);
        static Texture2D LoadVNextTex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(VNextTex + "/" + n);
        static T LoadOpt<T>(string p) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(p);
    }
}
