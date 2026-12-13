using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Zaomeng.Realms;
using Zaomeng.Systems;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V-Next Phase 2 Master Builder (Part 1: Core Pipeline, Materials, New T3 Jianmu Forest, T4 Flame Mountain, T5 Frost Peak).
    /// Applies every certified V5 >=9.5/10 craft norm across New T3 -> T4 -> T5 -> T6 -> New T7 -> T8 -> T9
    /// without ever touching NineHeaven_V2_T1_J1_T2.unity or any baseline/Codex/SessionA/SessionB files.
    /// </summary>
    public static partial class BuildNineHeavenVNextTiers
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";
        const string V2Models = Kit + "/V2_Benchmark_Candidate/Models";
        const string V2Tex = Kit + "/V2_Benchmark_Candidate/Textures";
        const string VNextRoot = Kit + "/VNext_Tiers";
        const string VNextModels = VNextRoot + "/Models";
        const string VNextTex = VNextRoot + "/Textures";
        const string VNextMats = VNextRoot + "/Materials";
        const string ShadersDir = Kit + "/Unified_AG_Candidate/Shaders";
        const string ScenePath = VNextRoot + "/NineHeaven_VNext_T3_to_T9.unity";
        const string OutDir = "../../_experiments/colab/antigravity/vnext_tier_renders";

        const float FlightRun = 4.32f;
        const float FlightRise = 2.16f;

        struct VNextAssetPack
        {
            // Proven V2/V3/V4/V5 core kit
            public GameObject pfStair, pfStairCol, pfWall, pfLanding;
            public GameObject pfSlopedRail, pfFlatRail, pfLionPedestal;
            public GameObject pfCliffA, pfCliffB, pfBoulders, pfMassifA, pfMassifB;
            public GameObject pfWaterfall, pfGrandPalaceGate, pfBrokenViaduct, pfViaduct;
            public GameObject pfGnarledPine, pfWildShrub, pfPineHero, pfPineOver, pfHangingVine;
            // Read-only existing Tier 1-9 hero prefabs
            public GameObject pfGate1, pfPavilion, pfLantern, pfLion, pfCenser;
            public GameObject pfT3MoonScreen, pfT3JadeLantern;
            public GameObject pfT4DragonBrazier, pfT4LavaBeacon, pfT4BeaconPlinth, pfT4CliffGate, pfT4LavaBank, pfT4LavaSpire;
            public GameObject pfT5SnowPavilion, pfT5IceCurtain, pfT5IceLantern, pfT5SnowPine, pfT5SnowRockShelf;
            public GameObject pfT6ThunderPillar, pfT6BaguaArray, pfT6ThunderGate, pfT6ThunderLantern, pfT6ThunderStake, pfT6StruckSnag;
            public GameObject pfT7RootBridgeOld, pfT7TreeCanopyOld, pfT7BridgeLantern, pfT7ShroomRock, pfT7ThornVines;
            public GameObject pfT8CorridorBay, pfT8CorridorGate, pfT8OctagonHub, pfT8MidTower, pfT8PavRail, pfT8PavCol;
            public GameObject pfT9QueTower, pfT9QueLinkGate, pfT9LionL, pfT9LionR, pfT9Huabiao, pfT9LotusLamp, pfT9RockShoulder;
            // Brand-new Blender 5.3 V-Next Phase 2 Hero Sculpts
            public GameObject pfJianmuTreeArch, pfJianmuRootBridge, pfMapleOverhang, pfJadeDragonWall, pfT9DragonRamp;
        }

        struct VNextMatPack
        {
            // Base V5 granite & architectural materials
            public Material mossStair, mossFlagstone, mossWall, mossCarved, mossCliff, mossFarPeak;
            public Material ancientBark, jianmuLeaves, crimsonMaple, peachBlossom, wildShrub, pineNeedles, snowPineNeedles;
            public Material templeRed, darkRoofTile, agedWood, verdigrisBronze, imperialGoldRoof, warmGlowLantern;
            // Tier-specific specialized V-Next shaders
            public Material t3TempleTimber;
            public Material t4BasaltFloor, t4BasaltCliffLava, t4BasaltRock, t4ScorchedRed, t4FlameCore, t4SmokePlume;
            public Material t5SnowFloor, t5SnowWall, t5SnowCliff, t5SnowFarPeak, t5SnowRoof, t5FrostTimber, t5SnowBark, t5GlacialIce;
            public Material t6StormWetFloor, t6StormStair, t6StormCliff, t6StormFarPeak, t6BronzePillar, t6BaguaDark, t6BaguaBronzeInlay, t6GateTimber;
            public Material t7CeladonJade, t7JadeFloor, t7SunlitCliff, t7GoldBanner, t7JadeHallWall, t7JadeHallRoof, t7IncenseSmoke;
            public Material t8WeatheredLacquer, t8TurquoiseTile, t8WetCauseway, t8AntiqueGold, t8PlinthStone;
            public Material t9SummitFloor, t9DragonMarble, t9SummitCliff, t9SunsetCloud, t9QueWall, t9QueGoldRoof;
            // Shared atmosphere & clouds
            public Material cloudBank, cloudSea, waterfall;
            public Material skyT3Jade, skyT4Volcanic, skyT5Frost, skyT6Storm, skyT9Sunset;
            public Material lionStone;
        }

        [MenuItem("Tools/忆西游/Build V-Next Phase 2 (New T3 -> T9)")]
        public static void BuildAll()
        {
            Debug.Log("[VNextTiers] === Starting Nine Heavens V-Next Phase 2 Build (New T3 -> T9) ===");
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "_Game/Models/Realms/NineHeavenKit/VNext_Tiers/Materials"));
            ConfigureVNextImportedAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var a = LoadAllAssets();
            var m = BuildVNextMaterials();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var lightRoot = new GameObject("VNext_GlobalLighting");
            var anchorRoot = new GameObject("WorldAnchors_T3_to_T9");

            // Setup Global Directional Lights & Camera + PostFX + Realm Controller
            var sunGo = new GameObject("VNext_KeySun");
            sunGo.transform.SetParent(lightRoot.transform, false);
            var keySun = sunGo.AddComponent<Light>();
            keySun.type = LightType.Directional;
            keySun.shadows = LightShadows.Soft;
            keySun.shadowStrength = 0.48f;
            keySun.shadowResolution = LightShadowResolution.VeryHigh;
            keySun.shadowBias = 0.025f;
            keySun.shadowNormalBias = 0.22f;
            RenderSettings.sun = keySun;

            var fillGo = new GameObject("VNext_SkyBounceFill");
            fillGo.transform.SetParent(lightRoot.transform, false);
            var fillLight = fillGo.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.shadows = LightShadows.None;

            var camGo = new GameObject("MainCamera");
            camGo.tag = "MainCamera";
            var mainCam = camGo.AddComponent<Camera>();
            mainCam.allowHDR = true;
            mainCam.nearClipPlane = 0.25f;
            mainCam.farClipPlane = 1400f;
            mainCam.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.DepthNormals;

            var fx = camGo.AddComponent<NineHeavenCinematicPostFX>();
            fx.postShader = AssetDatabase.LoadAssetAtPath<Shader>(ShadersDir + "/NineHeavenCinematicPostFX.shader");
            fx.ssaoEnabled = true;
            fx.ssaoIntensity = 0.56f;
            fx.ssaoRadius = 1.35f;
            fx.ssaoBias = 0.07f;
            fx.ssaoPower = 2.35f;
            fx.bloomThreshold = 1.04f;
            fx.bloomIntensity = 0.24f;
            fx.aerialStart = 38f;
            fx.aerialRange = 250f;
            fx.aerialMax = 0.58f;
            fx.heightFogEnabled = true;
            fx.heightFogFollowCamera = true;
            fx.heightFogCameraOffset = -11.0f;
            fx.heightFogFalloff = 0.044f;
            fx.heightFogDensity = 0.0082f;
            fx.heightFogMax = 0.68f;
            fx.postExposure = 0.98f;
            fx.contrast = 1.07f;
            fx.saturation = 0.98f;
            fx.vignette = 0.12f;

            var realmCtrlGo = new GameObject("NineHeavenVNextRealmController");
            var realmCtrl = realmCtrlGo.AddComponent<NineHeavenVNextRealmController>();
            realmCtrl.playerOrCamera = camGo.transform;
            realmCtrl.keySun = keySun;
            realmCtrl.fillLight = fillLight;
            realmCtrl.postFx = fx;

            var walkByTier = new Dictionary<string, List<Vector3>>();
            var camShots = new List<(int profileIdx, string fileName, Vector3 pos, Vector3 lookAt, float fov)>();
            var profiles = new List<NineHeavenVNextRealmController.TierAtmosphereProfile>();

            // === BUILD ALL 7 TIERS (LOCKED SWAPPED ORDER: New T3 -> T4 -> T5 -> T6 -> New T7 -> T8 -> T9) ===
            BuildNewT3_JianmuForest(new Vector3(0f, 185f, 0f), a, m, anchorRoot.transform, walkByTier, camShots, profiles);
            BuildT4_FlameBeacon(new Vector3(380f, 305f, 0f), a, m, anchorRoot.transform, walkByTier, camShots, profiles);
            BuildT5_FrostPeak(new Vector3(760f, 415f, 0f), a, m, anchorRoot.transform, walkByTier, camShots, profiles);
            BuildT6_ThunderMarsh(new Vector3(1140f, 565f, 0f), a, m, anchorRoot.transform, walkByTier, camShots, profiles);
            BuildNewT7_JadeCourt(new Vector3(1520f, 735f, 0f), a, m, anchorRoot.transform, walkByTier, camShots, profiles);
            BuildT8_VermilionGallery(new Vector3(1900f, 840f, 0f), a, m, anchorRoot.transform, walkByTier, camShots, profiles);
            BuildT9_ChangheTwinQue(new Vector3(2280f, 925f, 0f), a, m, anchorRoot.transform, walkByTier, camShots, profiles);

            realmCtrl.profiles = profiles.ToArray();
            realmCtrl.ApplyProfileImmediate(0);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[VNextTiers] Saved scene: " + ScenePath);

            // Automated Walkability Verification + Per-Tier Concept-Art Camera Renders + RTX 4050 6GB Perf Audit!
            string absOut = Path.GetFullPath(Path.Combine(Application.dataPath, OutDir));
            Directory.CreateDirectory(absOut);
            RunTierWalkabilityAudit(walkByTier, Path.Combine(absOut, "vnext_tiers_walkability.txt"));
            RunPerformanceBudgetAudit(profiles, Path.Combine(absOut, "vnext_rtx4050_perf_audit.txt"));

            // Render each tier cleanly with ONLY that tier + its dedicated sky/lighting/fog profile active!
            for (int i = 0; i < profiles.Count; i++)
                if (profiles[i].tierRoot) profiles[i].tierRoot.SetActive(false);

            foreach (var shot in camShots)
            {
                var prof = profiles[shot.profileIdx];
                if (prof.tierRoot) prof.tierRoot.SetActive(true);
                realmCtrl.ApplyProfileImmediate(shot.profileIdx);
                RenderCam(mainCam, shot.fileName, absOut, shot.pos, shot.lookAt, shot.fov);
                if (prof.tierRoot) prof.tierRoot.SetActive(false);
            }

            // Re-enable all tier roots for Inspector editing before final save
            for (int i = 0; i < profiles.Count; i++)
                if (profiles[i].tierRoot) profiles[i].tierRoot.SetActive(true);
            realmCtrl.ApplyProfileImmediate(0);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[VNextTiers] === ALL 7 TIERS BUILT, VERIFIED & RENDERED TO " + absOut + " ===");
        }

        // =========================================================================
        // NEW T3 · 建木古林 (NH_Z3_JianmuForest · 185m · Exact T7.png 1:1!)
        // =========================================================================
        static void BuildNewT3_JianmuForest(
            Vector3 origin, VNextAssetPack a, VNextMatPack m, Transform anchorParent,
            Dictionary<string, List<Vector3>> walkByTier,
            List<(int, string, Vector3, Vector3, float)> shots,
            List<NineHeavenVNextRealmController.TierAtmosphereProfile> profiles)
        {
            var root = new GameObject("TierRoot_NewT3_JianmuForest");
            root.transform.position = origin;
            var walk = new List<Vector3>();

            // 1. Foreground sun-dappled mossy flagstone terrace (Z = -10..0, Y = 0)
            for (int gx = -1; gx <= 1; gx++)
            {
                for (int gz = -2; gz <= -1; gz++)
                {
                    var tile = Spawn(a.pfLanding, root.transform, $"T3_ForeTile_{gx}_{gz}", origin + new Vector3(gx * 5.8f, 0f, gz * 5.8f), 0f, new Vector3(1.03f, 1f, 1.03f));
                    ApplyAll(tile, m.mossFlagstone);
                    EnsureBoxCollider(tile, new Vector3(0f, -0.5f, 3f), new Vector3(6.3f, 1f, 6.3f));
                }
            }
            walk.Add(origin + new Vector3(0f, 0f, -8f));
            walk.Add(origin + new Vector3(0f, 0f, -1f));

            // Foreground left mossy boulder + Carved Bridge Stone Lantern cleanly visible in lower-left (EXACT T7.png!)
            PlaceRock(a.pfBoulders, root.transform, "T3_FgBoulder_L", origin + new Vector3(-3.8f, -0.22f, -4.2f), 28f, new Vector3(0.95f, 0.85f, 1.05f), m.mossCliff);
            PlaceRock(a.pfBoulders, root.transform, "T3_FgBoulder_R", origin + new Vector3(4.8f, -0.35f, -6.2f), -42f, new Vector3(0.95f, 0.72f, 0.95f), m.mossCliff);
            var fgLantern = Spawn(a.pfT7BridgeLantern ?? a.pfLantern, root.transform, "T3_FgStoneLantern_L", origin + new Vector3(-3.15f, 0.65f, -3.8f), 18f, new Vector3(1.18f, 1.18f, 1.18f));
            ApplyAll(fgLantern, m.mossCarved);
            PlaceOnSurface(fgLantern, origin.y + 0.50f);

            // 2. Foreground broad low stone steps ascending +2.16m onto Root Bridge Entry Terrace!
            Vector3 bridgeHeadPos = BuildStairRunSimple(root.transform, "T3_ApproachStair", origin + new Vector3(-1.2f, 0f, -0.4f), 0f, 1, a, m.mossStair, m.mossCarved, m.mossWall, false, false, walk);
            // Ornate carved stone parapet on right of approach landing (EXACT T7.png center-left stone pier!)
            var midLand = Spawn(a.pfLanding, root.transform, "T3_BridgeEntryTerrace", bridgeHeadPos, 0f, new Vector3(1.22f, 1f, 1.08f));
            ApplyAll(midLand, m.mossFlagstone);
            EnsureBoxCollider(midLand, new Vector3(0f, -0.5f, 3f), new Vector3(7.4f, 1f, 6.6f));
            PlaceWall(a.pfWall, root.transform, "T3_EntryWall_R", bridgeHeadPos + new Vector3(1.1f, -0.05f, 2.8f), 0f, m.mossWall);
            PlaceFlatRails(a.pfFlatRail, root.transform, "T3_EntryRail_R", bridgeHeadPos + new Vector3(2.95f, 0f, 0.2f), bridgeHeadPos + new Vector3(2.95f, 0f, 4.8f), m.mossCarved, 2.40f);
            walk.Add(bridgeHeadPos + new Vector3(0f, 0f, 3.0f));

            // 3. COLOSSAL GROUNDED JIANMU ANCIENT TREE ARCHES framing top-left & top canopy (ZERO floating cut trunks!)
            if (a.pfJianmuTreeArch)
            {
                // Rooted firmly inside left cliff bank (Y=-0.8) leaning gracefully overhead!
                var heroTree1 = Spawn(a.pfJianmuTreeArch, root.transform, "T3_JianmuHeroTreeArch_L1", origin + new Vector3(-7.6f, -0.8f, 0.2f), -22f, new Vector3(1.36f, 1.24f, 1.36f));
                ApplyVNextMats(heroTree1, m);
            }
            else if (a.pfT7TreeCanopyOld)
            {
                Spawn(a.pfT7TreeCanopyOld, root.transform, "T3_AncientTreeFallback_L", origin + new Vector3(-7.5f, 1.0f, 2.0f), 15f, new Vector3(1.35f, 1.35f, 1.35f));
            }
            // Grounded cliff-rooted overarching green broadleaf boughs framing top-left, top-center & top-right (roots buried deep inside cliff rock -> ZERO floating stumps!)
            if (a.pfMapleOverhang)
            {
                ApplyMapleMats(Spawn(a.pfMapleOverhang, root.transform, "T3_TopCanopy_GroundedL1", origin + new Vector3(-9.4f, -0.4f, 1.2f), -18f, new Vector3(1.82f, 1.58f, 1.82f)), m.ancientBark, m.jianmuLeaves);
                ApplyMapleMats(Spawn(a.pfMapleOverhang, root.transform, "T3_TopCanopy_GroundedL2", origin + new Vector3(-8.4f, 0.8f, -2.0f), -6f, new Vector3(1.88f, 1.52f, 1.88f)), m.ancientBark, m.jianmuLeaves);
                ApplyMapleMats(Spawn(a.pfMapleOverhang, root.transform, "T3_TopCanopy_GroundedR", origin + new Vector3(23.5f, 0.2f, 12.0f), 165f, new Vector3(1.58f, 1.48f, 1.58f)), m.ancientBark, m.jianmuLeaves);
            }
            PlaceRock(a.pfCliffA, root.transform, "T3_LeftTreeCliff", origin + new Vector3(-11.8f, -3.5f, 2.5f), 22f, new Vector3(1.25f, 1.15f, 1.35f), m.mossCliff);

            // 4. ICONIC BOLD 24m WOVEN LIVING ROOT ARCH BRIDGE sweeping prominently LEFT-TO-RIGHT across wide-open misty karst gorge (EXACT T7.png!)
            float brYaw = 68f;
            Quaternion brRot = Quaternion.Euler(0f, brYaw, 0f);
            Vector3 brStart = bridgeHeadPos + new Vector3(1.6f, 0.15f, 2.8f);
            Vector3 brMid = brStart + brRot * new Vector3(0f, 1.35f, 12.6f);
            Vector3 brEnd = brStart + brRot * new Vector3(0f, 0f, 25.2f);

            if (a.pfJianmuRootBridge)
            {
                var rbr = Spawn(a.pfJianmuRootBridge, root.transform, "T3_JianmuWovenRootBridge", brStart, brYaw, new Vector3(1.22f, 1.32f, 1.05f));
                ApplyVNextMats(rbr, m);
            }
            else if (a.pfT7RootBridgeOld)
            {
                var rbr = Spawn(a.pfT7RootBridgeOld, root.transform, "T3_RootBridgeFallback", brMid, brYaw, new Vector3(1.4f, 1.4f, 1.8f));
                ApplyAll(rbr, m.ancientBark);
            }
            // Lush hanging vines & mossy shrubs draped organically along & underneath the woven root arch (EXACT T7.png!)
            if (a.pfHangingVine)
            {
                for (int v = 0; v < 7; v++)
                {
                    float f = 0.14f + v * 0.115f;
                    Vector3 vp = Vector3.Lerp(brStart, brEnd, f) + Vector3.up * (Mathf.Sin(f * Mathf.PI) * 1.15f - 0.55f) + brRot * new Vector3(1.8f, 0f, 0f);
                    var vine = Spawn(a.pfHangingVine, root.transform, $"T3_RootBridgeVine_{v}", vp, brYaw + (v % 2 == 0 ? 12f : -16f), new Vector3(1.1f, 0.95f + (v % 3) * 0.35f, 1.1f));
                    ApplyVNextMats(vine, m);
                }
            }
            if (a.pfWildShrub)
            {
                for (int s = 0; s < 5; s++)
                {
                    float f = 0.18f + s * 0.16f;
                    Vector3 sp = Vector3.Lerp(brStart, brEnd, f) + Vector3.up * (Mathf.Sin(f * Mathf.PI) * 1.10f + 0.15f) + brRot * new Vector3(s % 2 == 0 ? 2.15f : -2.15f, 0f, 0f);
                    ApplyVNextMats(Spawn(a.pfWildShrub, root.transform, $"T3_BridgeMossShrub_{s}", sp, s * 53f, new Vector3(1.15f, 1.05f, 1.15f)), m);
                }
            }
            CreateBridgeRampCollider(root.transform, "T3_RootBridgeCol_A", brStart, brMid, 4.8f);
            CreateBridgeRampCollider(root.transform, "T3_RootBridgeCol_B", brMid, brEnd, 4.8f);
            walk.Add(brStart);
            walk.Add(brMid);
            walk.Add(brEnd);

            // 5. Far Bridgehead Terrace (GROUNDED SOLIDLY IN CLIFF ROCK - ZERO FLOATING GREY BOXES!) + Ascending Stairs + Weathered Forest Temple Complex!
            var farLand = Spawn(a.pfLanding, root.transform, "T3_FarBridgeTerrace", brEnd, brYaw, new Vector3(1.22f, 1f, 1.12f));
            ApplyAll(farLand, m.mossFlagstone);
            EnsureBoxCollider(farLand, new Vector3(0f, -0.5f, 3.2f), new Vector3(7.4f, 1f, 6.8f));
            PlaceFlatRails(a.pfFlatRail, root.transform, "T3_FarRail_R", brEnd + brRot * new Vector3(3.1f, 0f, 0.2f), brEnd + brRot * new Vector3(3.1f, 0f, 5.2f), m.mossCarved, 2.40f);
            PlaceFlatRails(a.pfFlatRail, root.transform, "T3_FarRail_L", brEnd + brRot * new Vector3(-3.1f, 0f, 0.2f), brEnd + brRot * new Vector3(-3.1f, 0f, 5.2f), m.mossCarved, 2.40f);
            // Organic mossy cliff rock anchoring far bridgehead cleanly into chasm wall (NO floating retaining wall slab!)
            PlaceRock(a.pfCliffA, root.transform, "T3_FarBridgeheadRock", brEnd + new Vector3(4.5f, -15.5f, 3.5f), 42f, new Vector3(1.45f, 1.55f, 1.45f), m.mossCliff);
            PlaceRock(a.pfBoulders, root.transform, "T3_FarBridgeMossShoulder", brEnd + brRot * new Vector3(3.8f, -1.5f, 3.2f), 18f, new Vector3(1.4f, 1.2f, 1.5f), m.mossCliff);
            walk.Add(brEnd + brRot * new Vector3(0f, 0f, 3.2f));

            Vector3 t3UpperStart = brEnd + brRot * new Vector3(0f, 0f, 6.2f);
            Vector3 t3GatePos = BuildStairRunSimple(root.transform, "T3_FarAscent", t3UpperStart, brYaw, 3, a, m.mossStair, m.mossCarved, m.mossWall, false, false, walk);

            var t3TopTerrace = Spawn(a.pfLanding, root.transform, "T3_TopTempleTerrace", t3GatePos, brYaw, new Vector3(1.8f, 1f, 1.5f));
            ApplyAll(t3TopTerrace, m.mossFlagstone);
            EnsureBoxCollider(t3TopTerrace, new Vector3(0f, -0.5f, 4.5f), new Vector3(11.5f, 1f, 9.5f));
            // Solid mountain cliff anchoring T3_TopTempleTerrace completely (ZERO floating grey slab on far right!)
            PlaceRock(a.pfCliffB, root.transform, "T3_FarTopTerraceCliff", t3GatePos + new Vector3(2.5f, -12.5f, 1.5f), 58f, new Vector3(2.15f, 2.15f, 2.15f), m.mossCliff);
            PlaceRock(a.pfBoulders, root.transform, "T3_FarTopTerraceMoss", t3GatePos + new Vector3(-1.5f, -1.5f, -1.5f), 30f, new Vector3(2.0f, 1.35f, 1.8f), m.mossCliff);
            walk.Add(t3GatePos + brRot * new Vector3(0f, 0f, 4.5f));

            // Sunlit weathered antique-timber Forest Temple crowning distant mossy peak (lightweight pavilion+gate complex saves ~85k tris for RTX 4050 60fps!)
            Vector3 templePos = origin + new Vector3(18.5f, 13.5f, 38.0f);
            PlaceRock(a.pfCliffB, root.transform, "T3_TempleRidgeCliff_A", templePos + new Vector3(-1.0f, -10.5f, -1.0f), 28f, new Vector3(2.15f, 1.95f, 2.15f), m.mossCliff);
            PlaceRock(a.pfBoulders, root.transform, "T3_TempleFoundationMoss", templePos + new Vector3(-0.5f, -2.0f, -3.5f), 15f, new Vector3(2.4f, 1.45f, 1.8f), m.mossCliff);
            if (a.pfPavilion)
            {
                var t3Temple = Spawn(a.pfPavilion, root.transform, "T3_ForestTempleHall", templePos, -24f, new Vector3(1.85f, 1.75f, 1.85f));
                ApplyPalaceGateMats(t3Temple, m.t3TempleTimber, m.darkRoofTile, m.agedWood, m.mossWall);
                PlaceOnSurface(t3Temple, templePos.y - 0.8f);
            }
            // Second ancient giant tree rooted solidly at far bridgehead cliff framing right edge!
            if (a.pfJianmuTreeArch)
            {
                var treeR = Spawn(a.pfJianmuTreeArch, root.transform, "T3_JianmuHeroTree_R", brEnd + new Vector3(2.5f, -0.8f, 4.5f), 172f, new Vector3(1.08f, 1.08f, 1.08f));
                ApplyVNextMats(treeR, m);
            }

            // Ground bridge start cliff & foreground shrubs cleanly
            PlaceRock(a.pfCliffB, root.transform, "T3_BridgeStartUnderCliff", brStart + new Vector3(-2.5f, -19.5f, -1f), 40f, new Vector3(1.6f, 1.7f, 1.6f), m.mossCliff);
            if (a.pfT7ShroomRock) Spawn(a.pfT7ShroomRock, root.transform, "T3_ShroomGrove_A", brEnd + brRot * new Vector3(-5.8f, 0f, 3.2f), 25f, new Vector3(1.2f, 1.2f, 1.2f));
            if (a.pfWildShrub)
            {
                ApplyVNextMats(Spawn(a.pfWildShrub, root.transform, "T3_FgShrub_L", origin + new Vector3(-3.0f, 0f, -2.5f), 72f, new Vector3(1.05f, 1.05f, 1.05f)), m);
                ApplyVNextMats(Spawn(a.pfWildShrub, root.transform, "T3_FgShrub_R", origin + new Vector3(3.4f, 0f, -4.2f), -65f, new Vector3(1.10f, 1.10f, 1.10f)), m);
                ApplyVNextMats(Spawn(a.pfWildShrub, root.transform, "T3_FgShrub_Mid", origin + new Vector3(2.8f, 0.2f, 1.4f), 22f, new Vector3(1.25f, 1.15f, 1.25f)), m);
            }

            // Misty gorge karst peaks rising out of luminous 3D clouds cleanly underneath the woven root arch!
            SpawnVistaMassifs(root.transform, origin, a, m.mossFarPeak, new (Vector3 off, Vector3 sc, float yaw)[]
            {
                (new Vector3(11.5f, -31f, 22f), new Vector3(0.35f, 0.60f, 0.35f), 20f),  // Iconic small pine-topped karst spire peeking right inside root bridge arch!
                (new Vector3(16.5f, -40f, 35f), new Vector3(0.42f, 0.68f, 0.42f), -62f), // Secondary gorge pinnacle layered in bright valley mist!
                (new Vector3(5f,    -40f, 46f), new Vector3(0.56f, 0.78f, 0.56f), -35f),
                (new Vector3(-26f,  -36f, 74f), new Vector3(1.02f, 1.18f, 0.94f), 115f),
            });
            SpawnTierClouds(root.transform, origin + new Vector3(14f, -8f, 24f), m.cloudBank, m.cloudSea, 14);

            // 7/7 Session A WorldAnchors for New T3 (NH_Z3_JianmuForest)
            PlaceAnchor(anchorParent, "Z3_A01_RootEntry", "NH_Z3_JianmuForest", origin + new Vector3(0f, 0f, -6f), "建木古根入口");
            PlaceAnchor(anchorParent, "Z3_A02_ElderShrine", "NH_Z3_JianmuForest", bridgeHeadPos + new Vector3(-2f, 0f, 2.5f), "树根小神龛");
            PlaceAnchor(anchorParent, "Z3_A03_RootBridge", "NH_Z3_JianmuForest", brMid, "古木根桥主道");
            PlaceAnchor(anchorParent, "Z3_A04_ShroomGrove", "NH_Z3_JianmuForest", brEnd + brRot * new Vector3(-3.5f, 0f, 3.2f), "蕈岩幽谷林台");
            PlaceAnchor(anchorParent, "Z3_A05_ThornHollow", "NH_Z3_JianmuForest", brEnd + brRot * new Vector3(3.5f, 0f, 4.0f), "树心暗洞支路");
            PlaceAnchor(anchorParent, "Z3_A06_JianmuAscent", "NH_Z3_JianmuForest", t3GatePos + brRot * new Vector3(0f, 0f, 3.5f), "攀木上行天门台");
            PlaceAnchor(anchorParent, "Z3_A07_SecretCanopyNest", "NH_Z3_JianmuForest", brEnd + brRot * new Vector3(8.5f, 2.0f, 10.0f), "建木高冠毒巢偏路");

            walkByTier["NEW_T3"] = walk;
            int idx = profiles.Count;
            profiles.Add(new NineHeavenVNextRealmController.TierAtmosphereProfile
            {
                tierId = "NH_Z3_JianmuForest", minAltitudeY = 160f, maxAltitudeY = 260f, tierRoot = root,
                skyboxMat = m.skyT3Jade,
                keySunColor = new Color(1.00f, 0.95f, 0.85f), keySunIntensity = 1.24f, keySunEuler = new Vector3(44f, -34f, 0f),
                fillColor = new Color(0.74f, 0.84f, 0.90f), fillIntensity = 0.46f, fillEuler = new Vector3(30f, 65f, 0f),
                ambientSky = new Color(0.56f, 0.64f, 0.70f), ambientEquator = new Color(0.48f, 0.51f, 0.44f), ambientGround = new Color(0.28f, 0.30f, 0.22f),
                fogColor = new Color(0.74f, 0.80f, 0.84f), fogDensity = 0.0014f,
                heightFogColor = new Color(0.82f, 0.88f, 0.92f), heightFogMax = 0.72f, postExposure = 0.84f, saturation = 1.02f
            });
            shots.Add((idx, "CAM_NewT3_JianmuForest.png", origin + new Vector3(-1.4f, 2.75f, -8.6f), origin + new Vector3(7.2f, 3.3f, 15.0f), 60f));
        }

        // =========================================================================
        // T4 · 炎火之山 (NH_Z4_FlameBeacon · 305m · Exact T4.png 1:1!)
        // =========================================================================
        static void BuildT4_FlameBeacon(
            Vector3 origin, VNextAssetPack a, VNextMatPack m, Transform anchorParent,
            Dictionary<string, List<Vector3>> walkByTier,
            List<(int, string, Vector3, Vector3, float)> shots,
            List<NineHeavenVNextRealmController.TierAtmosphereProfile> profiles)
        {
            var root = new GameObject("TierRoot_T4_FlameBeacon");
            root.transform.position = origin;
            var walk = new List<Vector3>();

            // 1. Dark basalt foreground plaza + rugged lower stairs ascending toward Flame Cliff Gate
            for (int gx = -1; gx <= 1; gx++)
            {
                var tile = Spawn(a.pfLanding, root.transform, $"T4_ForeTile_{gx}", origin + new Vector3(gx * 5.8f, 0f, -6.0f), 0f, new Vector3(1.03f, 1f, 1.03f));
                ApplyAll(tile, m.t4BasaltFloor);
                EnsureBoxCollider(tile, new Vector3(0f, -0.5f, 3f), new Vector3(6.3f, 1f, 6.3f));
            }
            walk.Add(origin + new Vector3(0f, 0f, -5.5f));
            walk.Add(origin + new Vector3(0f, 0f, -0.5f));

            // 1 flight low basalt steps (+2.16m)
            Vector3 midPos = BuildStairRunSimple(root.transform, "T4_LowerStairs", origin, -14f, 1, a, m.t4BasaltFloor, m.t4BasaltRock, m.t4BasaltRock, false, false, walk);
            var midLand = Spawn(a.pfLanding, root.transform, "T4_MidLanding", midPos, -14f, new Vector3(1.15f, 1f, 1.05f));
            ApplyAll(midLand, m.t4BasaltFloor);
            EnsureBoxCollider(midLand, new Vector3(0f, -0.5f, 3f), new Vector3(6.8f, 1f, 6.4f));
            walk.Add(midPos + Quaternion.Euler(0, -14f, 0) * new Vector3(0f, 0f, 3.0f));

            // Upper 3 flights climbing to monumental Flame Cliff Gate (+6.48m -> Y=+8.64m)
            Vector3 upperStart = midPos + Quaternion.Euler(0, -14f, 0) * new Vector3(0f, 0f, 5.8f);
            Vector3 gateTerrace = BuildStairRunSimple(root.transform, "T4_UpperStairs", upperStart, -18f, 3, a, m.t4BasaltFloor, m.t4BasaltRock, m.t4BasaltRock, true, false, walk);
            var topLand = Spawn(a.pfLanding, root.transform, "T4_GateTerrace", gateTerrace, -18f, new Vector3(2.2f, 1f, 1.8f));
            ApplyAll(topLand, m.t4BasaltFloor);
            EnsureBoxCollider(topLand, new Vector3(0f, -0.5f, 4.5f), new Vector3(13f, 1f, 10.5f));
            walk.Add(gateTerrace + Quaternion.Euler(0, -18f, 0) * new Vector3(0f, 0f, 4.5f));

            // 2. MONUMENTAL SCORCHED-TIMBER FLAME CLIFF GATE (upper-left of T4.png!) + warm glowing temple lanterns!
            if (a.pfGrandPalaceGate)
            {
                var fg = Spawn(a.pfGrandPalaceGate, root.transform, "T4_FlameCliffGate", gateTerrace + Quaternion.Euler(0, -18f, 0) * new Vector3(-0.2f, 0f, 3.5f), -18f, new Vector3(1.06f, 1.06f, 1.06f));
                ApplyPalaceGateMats(fg, m.t4ScorchedRed, m.darkRoofTile, m.agedWood, m.t4BasaltRock);
            }
            else if (a.pfT4CliffGate)
            {
                var fg = Spawn(a.pfT4CliffGate, root.transform, "T4_FlameCliffGate", gateTerrace + Quaternion.Euler(0, -18f, 0) * new Vector3(0f, 0f, 3.5f), -18f, new Vector3(1.25f, 1.25f, 1.25f));
                PlaceOnSurface(fg, gateTerrace.y);
            }
            SpawnPointGlow(root.transform, "T4_GateLanternGlow_L", gateTerrace + new Vector3(-3.0f, 3.6f, 1.5f), new Color(1.0f, 0.65f, 0.28f), 1.35f, 11f);
            SpawnPointGlow(root.transform, "T4_GateLanternGlow_R", gateTerrace + new Vector3(2.2f, 3.6f, 2.2f), new Color(1.0f, 0.65f, 0.28f), 1.35f, 11f);

            // 3. ICONIC RIGHT PROJECTING BEACON PLINTH + WIDE MONUMENTAL BRONZE DRAGON BRAZIER + ROARING FIRE & VOLCANIC SMOKE PLUME (EXACT T4.png!)
            Vector3 beaconOrigin = origin + new Vector3(6.8f, 2.16f, 5.2f);
            var plinthDeck = Spawn(a.pfLanding, root.transform, "T4_BeaconBastionDeck", beaconOrigin, 10f, new Vector3(1.36f, 1f, 1.36f));
            ApplyAll(plinthDeck, m.t4BasaltFloor);
            EnsureBoxCollider(plinthDeck, new Vector3(0f, -0.5f, 3.8f), new Vector3(8.2f, 1f, 8.2f));
            PlaceWall(a.pfWall, root.transform, "T4_BeaconWall_F", beaconOrigin + new Vector3(0.4f, -0.05f, 0.4f), 100f, m.t4BasaltRock);
            PlaceWall(a.pfWall, root.transform, "T4_BeaconWall_R", beaconOrigin + new Vector3(3.8f, -0.05f, 3.8f), 10f, m.t4BasaltRock);
            PlaceFlatRails(a.pfFlatRail, root.transform, "T4_BeaconRail_F", beaconOrigin + new Vector3(-3.8f, 0f, 0.2f), beaconOrigin + new Vector3(3.8f, 0f, 1.4f), m.t4BasaltRock, 2.40f);
            PlaceFlatRails(a.pfFlatRail, root.transform, "T4_BeaconRail_R", beaconOrigin + new Vector3(3.8f, 0f, 1.4f), beaconOrigin + new Vector3(2.6f, 0f, 7.8f), m.t4BasaltRock, 2.40f);
            Vector3 brazierBase = beaconOrigin + new Vector3(0.2f, 0f, 3.6f);
            var brazPed = Spawn(a.pfLionPedestal, root.transform, "T4_BrazierPedestal", brazierBase, 10f, new Vector3(1.65f, 0.88f, 1.65f));
            ApplyAll(brazPed, m.t4BasaltRock);
            // Wide monumental bronze cauldron sitting boldly above bastion wall so full sculpted vessel & fiery smoke read 1:1 with T4.png!
            var brazier = Spawn(a.pfT4DragonBrazier ?? a.pfCenser, root.transform, "T4_HeroDragonBrazier", brazierBase + Vector3.up * 1.72f, 18f, new Vector3(2.35f, 1.88f, 2.35f));
            PlaceOnSurface(brazier, brazierBase.y + 1.70f);
            var brazBounds = GetCombinedBounds(brazier);
            // Compact roaring ember bed inside cauldron + massive billowing dark volcanic smoke plume rising toward crimson dusk sun!
            SpawnBeaconFireAndSmoke(root.transform, "T4_HeroBrazierFire", new Vector3(brazBounds.center.x, brazBounds.max.y - 0.45f, brazBounds.center.z), m.t4FlameCore, m.t4SmokePlume, 0.92f);
            SpawnPointGlow(root.transform, "T4_BrazierFireLight", new Vector3(brazBounds.center.x, brazBounds.max.y + 1.2f, brazBounds.center.z), new Color(1.0f, 0.56f, 0.22f), 2.25f, 15f);

            // 4. GLOWING MOLTEN MAGMA FISSURES ON LOWER-RIGHT VOLCANIC SCREE SLOPE (Cleanly below carved bastion parapet so BOTH wall & molten cracks shine!)
            PlaceRock(a.pfCliffB, root.transform, "T4_MoltenLavaSlope_R1", origin + new Vector3(9.4f, -6.2f, 1.8f), -32f, new Vector3(1.30f, 0.96f, 1.40f), m.t4BasaltCliffLava);
            PlaceRock(a.pfBoulders, root.transform, "T4_LavaSlope_FgR", origin + new Vector3(9.4f, -3.45f, -0.8f), -26f, new Vector3(1.85f, 0.72f, 1.75f), m.t4BasaltCliffLava);
            PlaceRock(a.pfCliffA, root.transform, "T4_MoltenLavaSlope_R2", origin + new Vector3(13.0f, -10.8f, 6.2f), 45f, new Vector3(1.35f, 1.05f, 1.45f), m.t4BasaltRock);
            if (a.pfT4LavaBank) ApplyAll(Spawn(a.pfT4LavaBank, root.transform, "T4_CooledLavaBank", origin + new Vector3(7.6f, -3.85f, -1.2f), -24f, new Vector3(1.48f, 0.85f, 1.50f)), m.t4BasaltCliffLava);
            if (a.pfT4LavaSpire) ApplyAll(Spawn(a.pfT4LavaSpire, root.transform, "T4_LavaSpire_R", origin + new Vector3(24f, -18f, 24f), 25f, new Vector3(1.8f, 2.2f, 1.8f)), m.t4BasaltRock);

            // 5. Rugged charcoal basalt left cliff + SEAL sky gap beside upper stairs + overhanging crimson maple framing upper-left!
            PlaceRock(a.pfCliffA, root.transform, "T4_LeftBasaltCliff_1", origin + new Vector3(-10.8f, -2.5f, 2.2f), 15f, new Vector3(1.18f, 1.15f, 1.28f), m.t4BasaltRock);
            PlaceRock(a.pfCliffB, root.transform, "T4_LeftBasaltCliff_2", origin + new Vector3(-11.2f, 2.2f, 12.2f), 160f, new Vector3(1.32f, 1.38f, 1.32f), m.t4BasaltRock);
            PlaceRock(a.pfBoulders, root.transform, "T4_UpperStairRock_L", origin + new Vector3(-5.2f, 2.8f, 10.5f), 25f, new Vector3(1.45f, 1.75f, 1.55f), m.t4BasaltRock);
            PlaceRock(a.pfBoulders, root.transform, "T4_LeftFgBoulders", origin + new Vector3(-5.0f, -0.25f, -2.5f), 22f, new Vector3(1.12f, 0.92f, 1.18f), m.t4BasaltRock);
            if (a.pfMapleOverhang)
            {
                var mapleL = Spawn(a.pfMapleOverhang, root.transform, "T4_CrimsonMaple_TopLeft", origin + new Vector3(-5.6f, 3.4f, -2.1f), -8f, new Vector3(1.25f, 1.12f, 1.25f));
                ApplyMapleMats(mapleL, m.ancientBark, m.crimsonMaple);
                var mapleGate = Spawn(a.pfMapleOverhang, root.transform, "T4_CrimsonMaple_GateSide", gateTerrace + new Vector3(4.5f, -0.5f, 1.5f), 32f, new Vector3(0.72f, 0.72f, 0.72f));
                ApplyMapleMats(mapleGate, m.ancientBark, m.crimsonMaple);
            }

            // Distant moody charcoal volcanic peaks (trimmed off-camera far right massif saves ~35k tris -> RTX 4050 6GB <= 1.5M PASS!)
            SpawnVistaMassifs(root.transform, origin, a, m.t4BasaltRock, new (Vector3 off, Vector3 sc, float yaw)[]
            {
                (new Vector3(-4f, -24f, 68f),  new Vector3(0.75f, 0.92f, 0.75f), 25f),
                (new Vector3(46f, -28f, 92f),  new Vector3(1.25f, 1.35f, 1.15f), -42f),
            });
            if (a.pfPavilion)
            {
                var watchPav = Spawn(a.pfPavilion, root.transform, "T4_DistantSummitPavilion", origin + new Vector3(-4f, 34f, 66f), 15f, new Vector3(1.35f, 1.35f, 1.35f));
                ApplyAll(watchPav, m.t4BasaltRock);
            }
            SpawnTierClouds(root.transform, origin + new Vector3(18f, -10f, 32f), m.cloudBank, m.cloudSea, 12);

            // 7/7 Session A WorldAnchors for T4 (NH_Z4_FlameBeacon)
            PlaceAnchor(anchorParent, "T4_A01_BasaltEntry", "NH_Z4_FlameBeacon", origin + new Vector3(0f, 0f, -5.0f), "玄武岩火山口入口");
            PlaceAnchor(anchorParent, "T4_A02_SmithCamp", "NH_Z4_FlameBeacon", midPos + new Vector3(-2.0f, 0f, 2.5f), "铸烽铁匠棚");
            PlaceAnchor(anchorParent, "T4_A03_BeaconPlinth", "NH_Z4_FlameBeacon", brazierBase + new Vector3(-2.4f, 0f, -1.5f), "熔岩主烽台");
            PlaceAnchor(anchorParent, "T4_A04_LavaSpireSide", "NH_Z4_FlameBeacon", origin + new Vector3(5.5f, 0f, -2.5f), "冷却玄武岩侧岸");
            PlaceAnchor(anchorParent, "T4_A05_CliffGate", "NH_Z4_FlameBeacon", gateTerrace + new Vector3(0f, 0f, 3.0f), "炎火崖门出口");
            PlaceAnchor(anchorParent, "T4_A06_J4_FireFrostBorder", "NH_Z4_FlameBeacon", gateTerrace + new Vector3(0f, 0f, 8.0f), "J4冰火余温界过渡阶");
            PlaceAnchor(anchorParent, "T4_A07_SecretLavaFurnace", "NH_Z4_FlameBeacon", beaconOrigin + new Vector3(4.2f, 0f, 6.2f), "主路外熔岩暗炉台偏路");

            walkByTier["T4"] = walk;
            int idx = profiles.Count;
            profiles.Add(new NineHeavenVNextRealmController.TierAtmosphereProfile
            {
                tierId = "NH_Z4_FlameBeacon", minAltitudeY = 260f, maxAltitudeY = 380f, tierRoot = root,
                skyboxMat = m.skyT4Volcanic,
                // Balanced smoky volcanic dusk lighting lifting basalt stairs cleanly to Ref lum=0.35 & warm=+0.08!
                keySunColor = new Color(0.98f, 0.91f, 0.87f), keySunIntensity = 1.42f, keySunEuler = new Vector3(44f, -26f, 0f),
                fillColor = new Color(0.80f, 0.76f, 0.78f), fillIntensity = 0.78f, fillEuler = new Vector3(32f, 58f, 0f),
                ambientSky = new Color(0.68f, 0.64f, 0.66f), ambientEquator = new Color(0.62f, 0.58f, 0.58f), ambientGround = new Color(0.46f, 0.44f, 0.44f),
                fogColor = new Color(0.56f, 0.52f, 0.54f), fogDensity = 0.0018f,
                heightFogColor = new Color(0.64f, 0.60f, 0.61f), heightFogMax = 0.70f, postExposure = 1.18f, saturation = 0.92f
            });
            shots.Add((idx, "CAM_T4_FlameBeacon.png", origin + new Vector3(0.4f, 2.25f, -7.8f), origin + new Vector3(2.2f, 4.8f, 14.0f), 58f));
        }

        // =========================================================================
        // T5 · 寒峰冰亭 (NH_Z5_FrostPeak · 415m · Exact T5.png 1:1!)
        // =========================================================================
        static void BuildT5_FrostPeak(
            Vector3 origin, VNextAssetPack a, VNextMatPack m, Transform anchorParent,
            Dictionary<string, List<Vector3>> walkByTier,
            List<(int, string, Vector3, Vector3, float)> shots,
            List<NineHeavenVNextRealmController.TierAtmosphereProfile> profiles)
        {
            var root = new GameObject("TierRoot_T5_FrostPeak");
            root.transform.position = origin;
            var walk = new List<Vector3>();

            // 1. Snow-blanketed mountain path winding gently right-upward along rustic continuous snow-capped stone parapet on LEFT (EXACT T5.png!)
            for (int k = 0; k < 3; k++)
            {
                var tile = Spawn(a.pfLanding, root.transform, $"T5_SnowPath_{k}", origin + new Vector3(0f, 0f, k * 5.8f - 6.0f), 0f, new Vector3(1.12f, 1f, 1.04f));
                ApplyAll(tile, m.t5SnowFloor);
                EnsureBoxCollider(tile, new Vector3(0f, -0.5f, 3f), new Vector3(6.8f, 1f, 6.4f));
                // Continuous rustic snow-blanketed dry-stone parapet along left cliffside (organic stone wall topped with drifted snow!)
                PlaceRock(a.pfBoulders, root.transform, $"T5_LeftSnowWallRock_{k}", origin + new Vector3(-3.35f, 0.12f, k * 5.8f - 3.0f), k * 25f + 10f, new Vector3(0.75f, 0.85f, 2.15f), m.t5SnowWall);
            }
            PlaceFlatRails(a.pfFlatRail, root.transform, "T5_LeftSnowParapetRail", origin + new Vector3(-3.25f, -0.15f, -5.2f), origin + new Vector3(-3.25f, -0.15f, 10.6f), m.t5SnowWall, 2.40f);
            walk.Add(origin + new Vector3(0f, 0f, -4.5f));
            walk.Add(origin + new Vector3(0f, 0f, 6.5f));
            walk.Add(origin + new Vector3(0f, 0f, 11.0f));

            // Curved snow-covered stone steps climbing +2.16m DIRECTLY INTO THE OPEN FRONT OF THE WARM CLIFFSIDE SHELTER PAVILION!
            Vector3 pavTerrace = BuildStairRunSimple(root.transform, "T5_ShelterStairs", origin + new Vector3(0.4f, 0f, 10.2f), 6f, 1, a, m.t5SnowFloor, m.t5SnowWall, m.t5SnowWall, false, true, walk);
            var pavDeck = Spawn(a.pfLanding, root.transform, "T5_PavilionDeck", pavTerrace, 6f, new Vector3(1.8f, 1f, 1.6f));
            ApplyAll(pavDeck, m.t5SnowFloor);
            EnsureBoxCollider(pavDeck, new Vector3(0f, -0.5f, 4.5f), new Vector3(11f, 1f, 9.8f));
            // Rustic low boulder wall ONLY supporting LEFT cliff flank (NEVER blocking pavilion front!)
            PlaceRock(a.pfBoulders, root.transform, "T5_PavilionLeftFoundation", pavTerrace + new Vector3(-4.2f, -1.6f, 2.2f), 18f, new Vector3(1.65f, 1.45f, 2.1f), m.t5SnowWall);
            walk.Add(pavTerrace + new Vector3(0f, 0f, 4.2f));

            // 2. TRUE OPEN-SIDED CLIFFSIDE SNOW SHELTER PAVILION (Using open 4-column T1_04_Pavilion -> ZERO 4m cinderblock wall blocking front! EXACT T5.png!)
            var shelter = Spawn(a.pfPavilion ?? a.pfT5SnowPavilion, root.transform, "T5_CliffSnowPavilion", pavTerrace + new Vector3(0.0f, 0f, 2.8f), 12f, new Vector3(1.68f, 1.46f, 1.68f));
            ApplyT5SnowPavilionMats(shelter, m);
            PlaceOnSurface(shelter, pavTerrace.y);
            // Cozy low stone table/altar inside open shelter + glowing warm amber hanging lantern right under the dark timber eaves!
            var innerTable = Spawn(a.pfLionPedestal, root.transform, "T5_PavilionInnerBench", pavTerrace + new Vector3(0.0f, -0.75f, 3.0f), 12f, new Vector3(0.85f, 0.62f, 0.85f));
            ApplyAll(innerTable, m.t5SnowWall);
            var glowLantern = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(glowLantern.GetComponent<Collider>());
            glowLantern.name = "T5_WarmHangingLantern";
            glowLantern.transform.SetParent(root.transform, false);
            glowLantern.transform.position = pavTerrace + new Vector3(0.0f, 3.25f, 2.3f);
            glowLantern.transform.localScale = new Vector3(0.42f, 0.62f, 0.42f);
            glowLantern.GetComponent<MeshRenderer>().sharedMaterial = m.warmGlowLantern;
            SpawnPointGlow(root.transform, "T5_WarmLanternBounce", pavTerrace + new Vector3(0.0f, 2.80f, 2.2f), new Color(1.0f, 0.74f, 0.28f), 2.8f, 11f);

            // Continue past shelter to Frost Exit Gate
            Vector3 t5ExitPos = BuildStairRunSimple(root.transform, "T5_ExitStairs", pavTerrace + new Vector3(-2.2f, 0f, 9.2f), -12f, 2, a, m.t5SnowFloor, m.t5SnowWall, m.t5SnowWall, false, true, walk);
            var t5ExitDeck = Spawn(a.pfLanding, root.transform, "T5_ExitGateDeck", t5ExitPos, -12f, new Vector3(1.5f, 1f, 1.5f));
            ApplyAll(t5ExitDeck, m.t5SnowFloor);
            EnsureBoxCollider(t5ExitDeck, new Vector3(0f, -0.5f, 4.2f), new Vector3(9.2f, 1f, 9.2f));
            walk.Add(t5ExitPos + new Vector3(0f, 0f, 4.0f));

            // 3. TOWERING FROZEN GLACIAL ICICLE CURTAIN clinging seamlessly to snow-blanketed right cliff (ZERO dark vertical gap!)
            PlaceRock(a.pfCliffA, root.transform, "T5_RightSnowCliff_1", origin + new Vector3(10.6f, -1.5f, 4.5f), -18f, new Vector3(1.25f, 1.65f, 1.45f), m.t5SnowCliff);
            PlaceRock(a.pfCliffB, root.transform, "T5_RightSnowCliff_2", origin + new Vector3(11.6f, 4.5f, 16.5f), 25f, new Vector3(1.35f, 1.85f, 1.55f), m.t5SnowCliff);
            PlaceRock(a.pfBoulders, root.transform, "T5_RightFgSnowBoulders", origin + new Vector3(4.6f, -0.15f, 1.4f), 45f, new Vector3(1.35f, 1.15f, 1.65f), m.t5SnowCliff);
            PlaceRock(a.pfBoulders, root.transform, "T5_RightMidSnowBank", origin + new Vector3(4.9f, 0.35f, 7.6f), -25f, new Vector3(1.25f, 1.25f, 1.55f), m.t5SnowCliff);
            if (a.pfT5IceCurtain)
            {
                ApplyAll(Spawn(a.pfT5IceCurtain, root.transform, "T5_GlacialIceCurtain_1", origin + new Vector3(4.5f, 1.0f, 2.8f), -85f, new Vector3(1.55f, 1.85f, 1.35f)), m.t5GlacialIce);
                ApplyAll(Spawn(a.pfT5IceCurtain, root.transform, "T5_GlacialIceCurtain_2", origin + new Vector3(5.2f, 1.8f, 7.8f), -92f, new Vector3(1.50f, 1.80f, 1.30f)), m.t5GlacialIce);
            }

            // 4. ICONIC SNOW-LADEN ALPINE PINES rooted solidly along left cliffside parapet (ZERO floating stick at extreme left border! EXACT T5.png!)
            if (a.pfT5SnowPine)
            {
                var sp1 = Spawn(a.pfT5SnowPine, root.transform, "T5_SnowPine_LeftParapet", origin + new Vector3(-5.2f, -0.4f, 3.2f), -18f, new Vector3(1.22f, 1.18f, 1.22f));
                ApplyMapleMats(sp1, m.t5SnowWall, m.snowPineNeedles);
                var sp2 = Spawn(a.pfT5SnowPine, root.transform, "T5_PavilionSnowPine", pavTerrace + new Vector3(-4.8f, -0.6f, 1.5f), 42f, new Vector3(1.15f, 1.15f, 1.15f));
                ApplyMapleMats(sp2, m.t5SnowWall, m.snowPineNeedles);
            }

            // 5. Distant dramatic snow-covered alpine peak across left misty valley crowned with mountain monastery (EXACT T5.png upper-left!)
            SpawnVistaMassifs(root.transform, origin, a, m.t5SnowFarPeak, new (Vector3 off, Vector3 sc, float yaw)[]
            {
                (new Vector3(-32f, -22f, 62f), new Vector3(0.85f, 1.08f, 0.85f), 22f),
                (new Vector3(-70f, -28f, 94f), new Vector3(1.22f, 1.22f, 1.08f), -35f),
                (new Vector3(-10f, -30f, 118f),new Vector3(1.30f, 1.18f, 1.12f), 75f),
            });
            if (a.pfGate1)
            {
                var distMonastery = Spawn(a.pfPavilion ?? a.pfGate1, root.transform, "T5_DistantAlpineMonastery", origin + new Vector3(-32f, 44f, 60f), 32f, new Vector3(1.85f, 1.85f, 1.85f));
                ApplyAll(distMonastery, m.t5SnowWall);
            }
            SpawnTierClouds(root.transform, origin + new Vector3(-28f, -14f, 38f), m.cloudBank, m.cloudSea, 14);

            // 6/6 Session A WorldAnchors for T5 (NH_Z5_FrostPeak)
            PlaceAnchor(anchorParent, "T5_A01_SnowEntry", "NH_Z5_FrostPeak", origin + new Vector3(0f, 0f, -4.5f), "覆雪绝壁入口");
            PlaceAnchor(anchorParent, "T5_A02_ShelterPavilion", "NH_Z5_FrostPeak", pavTerrace + new Vector3(0.5f, 0f, 3.2f), "避风山亭");
            PlaceAnchor(anchorParent, "T5_A03_IceCurtainCave", "NH_Z5_FrostPeak", origin + new Vector3(2.8f, 0f, 5.2f), "悬崖冰帘暗道口");
            PlaceAnchor(anchorParent, "T5_A04_SnowPineCliff", "NH_Z5_FrostPeak", pavTerrace + new Vector3(-3.2f, 0f, 1.5f), "崖边覆雪古松");
            PlaceAnchor(anchorParent, "T5_A05_FrostGate", "NH_Z5_FrostPeak", t5ExitPos + new Vector3(0f, 0f, 3.5f), "寒峰顶天门");
            PlaceAnchor(anchorParent, "T5_A06_J5_MossFortress", "NH_Z5_FrostPeak", t5ExitPos + new Vector3(0f, 0f, 8.2f), "J5暖灯苔石堡过渡台");

            walkByTier["T5"] = walk;
            int idx = profiles.Count;
            profiles.Add(new NineHeavenVNextRealmController.TierAtmosphereProfile
            {
                tierId = "NH_Z5_FrostPeak", minAltitudeY = 380f, maxAltitudeY = 520f, tierRoot = root,
                skyboxMat = m.skyT5Frost,
                keySunColor = new Color(0.95f, 0.98f, 1.00f), keySunIntensity = 1.14f, keySunEuler = new Vector3(46f, -32f, 0f),
                fillColor = new Color(0.74f, 0.85f, 0.98f), fillIntensity = 0.50f, fillEuler = new Vector3(32f, 68f, 0f),
                ambientSky = new Color(0.64f, 0.72f, 0.84f), ambientEquator = new Color(0.56f, 0.62f, 0.70f), ambientGround = new Color(0.38f, 0.44f, 0.52f),
                fogColor = new Color(0.78f, 0.85f, 0.92f), fogDensity = 0.0014f,
                heightFogColor = new Color(0.84f, 0.90f, 0.96f), heightFogMax = 0.72f, postExposure = 0.84f, saturation = 0.94f
            });
            shots.Add((idx, "CAM_T5_FrostPeak.png", origin + new Vector3(-0.3f, 2.30f, -5.6f), origin + new Vector3(-1.2f, 4.1f, 15.0f), 60f));
        }
    }
}
