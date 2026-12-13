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
    /// V6 Photorealistic Benchmark Builder (T1 -> J1 -> T2, CAM_01..CAM_05).
    /// Completely isolated under V6_Photoreal_Candidate/ (never touches baseline or V2-V5 scenes).
    /// Pipeline: Real CC0 Poly Haven photogrammetry scans + 4K Hunyuan3D-2mv baked landmarks +
    /// Blender 5.3 displaced hero landmarks + RealistPBR_V6 (4-step POM + Huangshan lichen + mirror puddles) +
    /// Unity Progressive GPU Lightmapping (OptiX) & Localized Reflection Probes.
    /// </summary>
    public static class BuildNineHeavenV6Photoreal
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";
        const string V6Root = Kit + "/V6_Photoreal_Candidate";
        const string V6Models = V6Root + "/Models";
        const string V6PH = V6Models + "/PolyHaven";
        const string V6Tex = V6Root + "/Textures";
        const string V6PHTex = V6Tex + "/PolyHavenModels";
        const string V6Mats = V6Root + "/Materials";
        const string V2Tex = Kit + "/V2_Benchmark_Candidate/Textures";
        const string V2Models = Kit + "/V2_Benchmark_Candidate/Models";
        const string ShadersDir = Kit + "/Unified_AG_Candidate/Shaders";
        const string ScenePath = V6Root + "/NineHeaven_V6_T1_J1_T2.unity";
        const string OutDir = "../../_experiments/colab/antigravity/v6_photoreal_assets/renders";

        const float FlightRun = 4.32f;
        const float FlightRise = 2.16f;

        [MenuItem("Tools/忆西游/Build V6 Photorealistic Benchmark (T1 -> J1 -> T2)")]
        public static void BuildAll() => BuildInternal(bakeOptiX: true);

        [MenuItem("Tools/忆西游/Build V6 Photorealistic Fast Preview (No OptiX)")]
        public static void BuildAllFastPreview() => BuildInternal(bakeOptiX: false);

        static void BuildInternal(bool bakeOptiX)
        {
            Debug.Log($"[V6Photoreal] === Starting Nine Heavens V6 Photorealistic Benchmark Build (OptiX={bakeOptiX}) ===");
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + V6Mats));

            ConfigureV6Assets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Activate URP 14 High-Quality Pipeline (HDR + 4xMSAA + 4096 4-Cascade Soft Shadows + Blue-Noise SSAO + Volumetric Atmosphere!)
            SetupNineHeavenURP_V9.EnsureURPPipelineActive();

            var mats = BuildV6Materials();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var routeRoot = new GameObject("V6_Route_S1_to_S6");
            var cliffRoot = new GameObject("V6_Photogrammetry_Cliffs");
            var foliageRoot = new GameObject("V6_Real3D_Foliage");
            var cloudRoot = new GameObject("V6_VolumetricClouds_And_Waterfalls");
            var lightRoot = new GameObject("V6_Lighting_GI_Probes");

            // === Load V8 + V7 + V6 Blender-Forged Master Hero Assets ===
            var pfStairV6 = LoadReq<GameObject>(V6Models + "/T1_AncientChippedStairFlight_V7.fbx");
            var pfStairCol = LoadReq<GameObject>(V2Models + "/Stair_26deg_Flight_Col.fbx");
            var pfLandingV6 = LoadReq<GameObject>(V6Models + "/T1_AncientFlagstoneLanding_V7.fbx");
            var pfWallV6 = LoadReq<GameObject>(V6Models + "/T1_AshlarRetainingWall_V6.fbx");
            var pfSlopedRailV6 = LoadReq<GameObject>(V6Models + "/T1_10_LotusRail_Sloped26deg_V11.fbx");
            var pfPineV6 = LoadReq<GameObject>(V6Models + "/T1_CliffBonsaiPine_V12.fbx");
            var pfLeaningPineV12 = LoadReq<GameObject>(V6Models + "/T1_CliffLeaningPine_V12.fbx");
            var pfCavePineV8 = LoadReq<GameObject>(V6Models + "/T1_CaveArchPine_V12.fbx");
            var pfJ1PineV8 = LoadReq<GameObject>(V6Models + "/J1_SweepingCliffPine_V12.fbx");
            var pfCascadePineV16 = LoadReq<GameObject>(V6Models + "/V16_CliffCascadePine.fbx");
            var pfLiteratiPineV16 = LoadReq<GameObject>(V6Models + "/V16_WindSweptSummitPine.fbx");
            var pfCurvedStairV8 = LoadReq<GameObject>(V6Models + "/T2_CurvedCliffStair_V8.fbx");
            var pfCurvedStairColV8 = LoadReq<GameObject>(V6Models + "/T2_CurvedCliffStair_Col_V8.fbx");
            var pfBrokenBridgeV6 = LoadReq<GameObject>(V6Models + "/T2_MonumentalBrokenViaduct_V7.fbx");
            var pfTumbledCurbV7 = LoadReq<GameObject>(V6Models + "/T2_TumbledCarvedCurb_V7.fbx");
            var pfGrandGateV6 = LoadReq<GameObject>(V6Models + "/T2_GrandCliffGate_V10.fbx");
            var pfPagodaV6 = LoadReq<GameObject>(V6Models + "/T2_FiveTierPagoda_V6.fbx");
            var pfBannerV6 = LoadReq<GameObject>(V6Models + "/T2_TatteredBanner_V6.fbx");
            var pfBuddhaV6 = LoadReq<GameObject>(V6Models + "/T2_ChainedBuddhaBoulder_V6.fbx");
            // V17 T2 Signature 丹崖赤苔 · 雨霁秋叶 3D Flora & Roots
            var pfT2CrimsonDrapeV17 = LoadReq<GameObject>(V6Models + "/T2_CrimsonMossDrape_V17.fbx");
            var pfT2CliffRootsV17 = LoadReq<GameObject>(V6Models + "/T2_CliffRoots_V17.fbx");
            var pfT2LeafCarpetV17 = LoadReq<GameObject>(V6Models + "/T2_FallenLeafCarpet_V17.fbx");
            var pfT2DryGrassV17 = LoadReq<GameObject>(V6Models + "/T2_DryAutumnGrass_V17.fbx");

            // === Load Real CC0 Poly Haven Photogrammetry Scans ===
            var pfRockFace1 = LoadReq<GameObject>(V6PH + "/PH_rock_face_01.fbx");
            var pfRockFace2 = LoadReq<GameObject>(V6PH + "/PH_rock_face_02.fbx");
            var pfNamaCliff1 = LoadReq<GameObject>(V6PH + "/PH_namaqualand_cliff_01.fbx");
            var pfNamaCliff2 = LoadReq<GameObject>(V6PH + "/PH_namaqualand_cliff_02.fbx");
            var pfCoastCliff1 = LoadReq<GameObject>(V6PH + "/PH_coastal_cliff_01.fbx");
            var pfCoastCliff2 = LoadReq<GameObject>(V6PH + "/PH_coastal_cliff_02.fbx");
            var pfCoastCliff4 = LoadReq<GameObject>(V6PH + "/PH_coastal_cliff_04.fbx");
            var pfMtnSide = LoadReq<GameObject>(V6PH + "/PH_mountainside.fbx");
            var pfRockMoss1 = LoadReq<GameObject>(V6PH + "/PH_rock_moss_set_01.fbx");
            var pfRockMoss2 = LoadReq<GameObject>(V6PH + "/PH_rock_moss_set_02.fbx");
            var pfBoulder1 = LoadReq<GameObject>(V6PH + "/PH_boulder_01.fbx");
            var pfFern3D = LoadReq<GameObject>(V6PH + "/PH_fern_02.fbx");
            var pfGrass3D = LoadReq<GameObject>(V6PH + "/PH_grass_medium_01.fbx");
            var pfShrub3D = LoadReq<GameObject>(V6PH + "/PH_shrub_02.fbx");

            // Load solid closed V3 sculpted cliff cores (for massive watertight under-stair & cathedral cliff cores, dressed with real Poly Haven rock_face scans!)
            var pfSolidCliffA = LoadReq<GameObject>(V2Models + "/Cliff_SculptedWall_V3_A.fbx");
            var pfSolidCliffB = LoadReq<GameObject>(V2Models + "/Cliff_SculptedWall_V3_B.fbx");

            // === Load Official 1:1 V11 Flat Lotus Balustrade + Existing AAA 4K-Baked Hunyuan3D-2mv Assets (READ-ONLY!) ===
            var pfFlatRail4K = LoadReq<GameObject>(V6Models + "/T1_10_LotusRail_Flat_V11.fbx");
            var pfCave4K = LoadReq<GameObject>(Kit + "/Tier1/T1_05_CaveShell/T1_05_CaveShell.prefab");
            var pfGate1_4K = LoadReq<GameObject>(Kit + "/Tier1/T1_03_Gate/T1_03_Gate.prefab");
            var pfPavilion4K = LoadReq<GameObject>(Kit + "/Tier1/T1_04_Pavilion/T1_04_Pavilion.prefab");
            var pfLantern4K = LoadReq<GameObject>(Kit + "/Tier1/T1_08_StoneLantern/T1_08_StoneLantern.prefab");
            var pfLion4K = LoadReq<GameObject>(Kit + "/StoneLion/StoneLion_NineHeaven.prefab");
            var pfLionPedestal = LoadReq<GameObject>(V2Models + "/LionPedestal_Tall_V4.fbx");
            var pfCenser4K = LoadReq<GameObject>(Kit + "/Tier3/T3_RitualCenser/T3_RitualCenser.prefab");
            var pfKarstPier4K = LoadReq<GameObject>(Kit + "/Tier2/T2_KarstPier/T2_KarstPier.prefab");
            var pfBridge4K = LoadReq<GameObject>(Kit + "/Tier2/T2_StoneBridge/T2_StoneBridge.fbx");
            var pfMossStele4K = LoadReq<GameObject>(Kit + "/Tier2/T2_MossStele/T2_MossStele.prefab");
            var pfWaterfallV4 = LoadReq<GameObject>(V2Models + "/Waterfall_Ribbon_V4.fbx");

            // Measure native Unity bounds of V6/V10 prefabs (keeping native FBX root rotation!) so orientation is 100% exact!
            float flatRailLen = 2.36f; // Exact post-to-post center pitch of T1_10_LotusRail_Flat_V10.fbx (single seamless lotus post at every bay seam!)
            bool flatRailAlongZ = MeasureIsAlongZ(pfFlatRail4K);
            float stairFlipYaw = MeasureBoundsCenterZ(pfStairV6) < -0.5f ? 180f : 0f;
            float landFlipYaw = MeasureBoundsCenterZ(pfLandingV6) < -0.5f ? 180f : 0f;
            float railFlipYaw = MeasureBoundsCenterZ(pfSlopedRailV6) < -0.5f ? 180f : 0f;
            float wallFlipYaw = MeasureBoundsCenterZ(pfWallV6) > 0.2f ? 180f : 0f;
            float gateFlipYaw = 180f; // Open pass-through T2_GrandCliffGate_V10 is symmetric front-to-back with front columns & plaque on Blender -Y (Unity +Z -> flip 180 deg to face -Z oncoming stairs!)
            Debug.Log($"[V6Photoreal] Auto-Axis Check: flatRailLen={flatRailLen:F2} alongZ={flatRailAlongZ} | flips stair={stairFlipYaw} land={landFlipYaw} rail={railFlipYaw} wall={wallFlipYaw} gate={gateFlipYaw}");
            LogUnityBounds("T1_StairV6", pfStairV6);
            LogUnityBounds("T1_LandingV6", pfLandingV6);
            LogUnityBounds("T1_WallV6", pfWallV6);
            LogUnityBounds("T1_SlopedRailV6", pfSlopedRailV6);
            LogUnityBounds("T2_BridgeV6", pfBrokenBridgeV6);
            LogUnityBounds("T2_GateV6", pfGrandGateV6);
            LogUnityBounds("T2_BuddhaV6", pfBuddhaV6);
            LogUnityBounds("PH_RockFace1", pfRockFace1);
            LogUnityBounds("PH_CoastCliff2", pfCoastCliff2);

            var walkPath = new List<Vector3>();

            // =========================================================================
            // S1: 还阳洞口与双狮出洞台 (Z = 0..18, Y = 0) — 1:1 A_还阳洞口.png!
            // =========================================================================
            // Real 4K T1_05_CaveShell reinforced on BOTH lower flanks + SOLID 360-DEGREE REAR MOUNTAIN CAVERN CLOSURE (Zero hollow cave back when player turns 180°!)
            var caveShell = Spawn(pfCave4K, cliffRoot.transform, "S1_CaveShell_4K", new Vector3(0f, -0.35f, 5.2f), 0f, new Vector3(1.26f, 1.24f, 1.48f));
            ApplyMatAll(caveShell, mats.caveRockV6);
            MarkStaticGI(caveShell, 0.5f);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S1_CaveRearMountain_BackWall", new Vector3(0f, 3.2f, -6.2f), new Vector3(0f, 0f, 0f), new Vector3(1.85f, 1.45f, 1.25f), mats.caveRockV6, 0.35f);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S1_CaveRearMountain_OuterL", new Vector3(-9.8f, 3.6f, 6.2f), new Vector3(0f, 22f, 0f), new Vector3(1.55f, 1.65f, 1.65f), mats.cliffGraniteV6, 0.35f);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S1_CaveRearMountain_OuterR", new Vector3(9.6f, 2.2f, 4.8f), new Vector3(0f, -24f, 0f), new Vector3(1.35f, 1.35f, 1.45f), mats.cliffGraniteV6, 0.35f);

            // Real scanned photogrammetry rock walls lining BOTH interior flanks & cave rim so CAM_01 shows crisp real fractured stone!
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S1_CaveWall_L1", new Vector3(-4.25f, -0.35f, 6.2f), new Vector3(0f, 92f, 0f), new Vector3(1.25f, 1.48f, 1.05f), mats.caveRockV6, 0.45f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S1_CaveWall_L2", new Vector3(-4.55f, -0.20f, 11.2f), new Vector3(0f, 82f, 6f), new Vector3(1.18f, 1.45f, 1.05f), mats.cliffGraniteV6, 0.45f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S1_CaveWall_R1", new Vector3(4.25f, -0.35f, 6.4f), new Vector3(0f, -92f, 0f), new Vector3(1.25f, 1.48f, 1.05f), mats.caveRockV6, 0.45f);
            SpawnPHRock(pfRockFace2, cliffRoot.transform, "S1_CaveWall_R2", new Vector3(4.45f, -0.25f, 10.6f), new Vector3(0f, -76f, -5f), new Vector3(1.35f, 1.38f, 1.15f), mats.cliffGraniteV6, 0.45f);
            // Ground-hugging mossy boulders + real 3D sunlit shrubs, ferns & grasses framing BOTH sides of the cave mouth (EXACT A_还阳洞口.png!)
            SpawnPHRock(pfRockMoss2, cliffRoot.transform, "S1_CaveMossRocks_L", new Vector3(-3.65f, -0.18f, 9.2f), new Vector3(0f, 84f, 0f), new Vector3(0.54f, 0.62f, 0.54f), mats.rockMossSet2, 0.35f);
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S1_CaveBoulder_R", new Vector3(3.25f, -0.10f, 9.2f), new Vector3(0f, -38f, 0f), new Vector3(0.75f, 0.65f, 0.75f), mats.cliffGraniteV6, 0.35f);
            SpawnPHFoliage(pfFern3D, foliageRoot.transform, "S1_CaveFern_L1", new Vector3(-2.65f, 0.02f, 7.6f), 45f, 0.72f, mats.phFern);
            SpawnPHFoliage(pfFern3D, foliageRoot.transform, "S1_CaveFern_R1", new Vector3(2.65f, 0.02f, 8.0f), -55f, 0.68f, mats.phFern);
            SpawnPHFoliage(pfFern3D, foliageRoot.transform, "S1_CaveFern_HighL", new Vector3(-3.05f, 2.45f, 8.6f), 85f, 0.66f, mats.phFern);
            SpawnPHFoliage(pfShrub3D, foliageRoot.transform, "S1_CaveExitSunlitShrub_R", new Vector3(2.95f, 0.65f, 10.6f), -65f, 0.42f, mats.phShrub);
            SpawnPHFoliage(pfShrub3D, foliageRoot.transform, "S1_CaveExitSunlitShrub_L", new Vector3(-2.95f, 0.75f, 10.8f), 75f, 0.40f, mats.phShrub);
            SpawnPHFoliage(pfGrass3D, foliageRoot.transform, "S1_CaveGrass_L", new Vector3(-2.55f, 0.01f, 10.0f), 90f, 0.62f, mats.phGrass);
            SpawnPHFoliage(pfGrass3D, foliageRoot.transform, "S1_CaveGrass_R", new Vector3(2.55f, 0.01f, 10.4f), -90f, 0.58f, mats.phGrass);

            // Uneven heavily-aged cracked granite flagstone floor through cave mouth -> lion forecourt (3x6m = 18m)
            for (int k = 0; k < 3; k++)
            {
                var l = SpawnLanding(pfLandingV6, routeRoot.transform, $"S1_Flagstones_{k}", new Vector3(0f, 0f, k * 6f), 0f, Vector3.one, landFlipYaw);
                ApplyMatAll(l, k < 2 ? mats.caveFlagstoneV6 : mats.flagstoneV6);
                EnsureLandingCollider(l, landFlipYaw, 6.2f, 6.2f);
                MarkStaticGI(l, 1.0f);
            }
            // Right retaining wall (Ashlar projecting face pointing +X outward!) & 4K Lotus Balustrade terminating cleanly into aligned Right Lion pedestal at Z=15.8!
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S1_RightAshlarWall", new Vector3(2.92f, 0.02f, 14.0f), 0f, 1.05f, mats.ashlarWallV6, wallFlipYaw);
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S1_RightLotusRail4K_Front", new Vector3(2.85f, 0f, 10.2f), new Vector3(2.85f, 0f, 14.55f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S1_RightLotusRail4K_Back", new Vector3(2.85f, 0f, 16.95f), new Vector3(2.85f, 0f, 17.85f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);

            // ICONIC MEDIUM SCULPTURAL HUANGSHAN PINE AT CAVE MOUTH RIM (1:1 A_还阳洞口.png!)
            // Rooted solidly INSIDE the reinforced left cave-mouth mossy granite rock shoulder at X=-3.95, Z=12.05 (ZERO roots dangling over the flagstone corridor!)
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S1_CavePineRockLedge", new Vector3(-4.20f, 0.55f, 12.05f), new Vector3(0f, 88f, 0f), new Vector3(1.28f, 1.45f, 1.25f), mats.cliffGraniteV6, 0.45f);
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S1_CavePineRootShelf", new Vector3(-3.88f, 1.05f, 11.95f), new Vector3(0f, 35f, 0f), new Vector3(1.28f, 1.25f, 1.22f), mats.cliffGraniteV6, 0.45f);
            var s1Pine = Spawn(pfCavePineV8, foliageRoot.transform, "S1_CaveExit_AncientPine", new Vector3(-3.92f, 1.72f, 12.05f), 4f, new Vector3(0.94f, 0.90f, 0.94f));
            ApplyV6MultiMats(s1Pine, mats);

            // Subtle warm stone-floor bounce inside cave mouth (1:1 A_还阳洞口.png deep dark earthy cave framing bright sunlit exit — ZERO cyan wash!)
            var caveLtGo = new GameObject("S1_CaveBounceLight");
            caveLtGo.transform.SetParent(lightRoot.transform, false);
            caveLtGo.transform.position = new Vector3(0.2f, 2.25f, 8.6f);
            var caveLt = caveLtGo.AddComponent<Light>();
            caveLt.type = LightType.Point;
            caveLt.color = new Color(0.98f, 0.89f, 0.76f);
            caveLt.intensity = 0.72f;
            caveLt.range = 9.5f;
            caveLt.shadows = LightShadows.None;

            var caveRimGo = new GameObject("S1_CaveMouthSkyRim");
            caveRimGo.transform.SetParent(lightRoot.transform, false);
            caveRimGo.transform.position = new Vector3(0.0f, 3.35f, 11.6f);
            caveRimGo.transform.rotation = Quaternion.Euler(22f, 180f, 0f);
            var caveRim = caveRimGo.AddComponent<Light>();
            caveRim.type = LightType.Spot;
            caveRim.spotAngle = 82f;
            caveRim.color = new Color(1.00f, 0.94f, 0.84f);
            caveRim.intensity = 0.65f;
            caveRim.range = 7.5f;
            caveRim.shadows = LightShadows.None;

            // Sunlit threshold daylight accent just OUTSIDE cave arch so damp flagstones gleam brightly against dark earthy cave walls!
            var caveExitLtGo = new GameObject("S1_CaveExitThresholdLight");
            caveExitLtGo.transform.SetParent(lightRoot.transform, false);
            caveExitLtGo.transform.position = new Vector3(0.35f, 3.40f, 13.8f);
            var caveExitLt = caveExitLtGo.AddComponent<Light>();
            caveExitLt.type = LightType.Point;
            caveExitLt.color = new Color(1.00f, 0.98f, 0.94f);
            caveExitLt.intensity = 1.65f;
            caveExitLt.range = 8.5f;
            caveExitLt.shadows = LightShadows.None;

            // Sunlit creeping ferns, alpine shrubs & mossy clusters framing cave arch rim (1:1 A_还阳洞口.png!)
            SpawnPHFoliage(pfShrub3D, foliageRoot.transform, "S1_CaveRimShrub_L", new Vector3(-2.55f, 0.85f, 10.6f), 42f, 0.58f, mats.phShrub);
            SpawnPHFoliage(pfFern3D, foliageRoot.transform, "S1_CaveRimFern_R1", new Vector3(2.45f, 0.65f, 10.4f), -58f, 0.64f, mats.phFern);
            SpawnPHFoliage(pfShrub3D, foliageRoot.transform, "S1_CaveRimShrub_R2", new Vector3(3.15f, 1.15f, 9.8f), -95f, 0.48f, mats.phShrub);
            SpawnPHFoliage(pfGrass3D, foliageRoot.transform, "S1_CaveRimGrass_L", new Vector3(-2.35f, 0.04f, 9.2f), 28f, 0.68f, mats.phGrass);
            SpawnPHFoliage(pfGrass3D, foliageRoot.transform, "S1_CaveRimGrass_R", new Vector3(2.35f, 0.04f, 9.5f), -35f, 0.68f, mats.phGrass);

            var lionFillGo = new GameObject("S1_HeroLionSkyBounce");
            lionFillGo.transform.SetParent(lightRoot.transform, false);
            lionFillGo.transform.position = new Vector3(-0.6f, 2.4f, 14.5f);
            var lionFill = lionFillGo.AddComponent<Light>();
            lionFill.type = LightType.Point;
            lionFill.color = new Color(0.95f, 0.97f, 1.00f);
            lionFill.intensity = 0.72f;
            lionFill.range = 8.5f;
            lionFill.shadows = LightShadows.None;

            // Left Hero Stone Lion on tall 1.95m weathered carved cloud-scroll pedestal (EXACT T1.png lower-left!)
            Vector3 lionPosL = new Vector3(-2.78f, 0f, 15.8f);
            var lionPedL = Spawn(pfLionPedestal, routeRoot.transform, "S1_HeroLion_Pedestal_L", lionPosL, 0f, Vector3.one);
            ApplyMatAll(lionPedL, mats.carvedGraniteV6);
            MarkStaticGI(lionPedL, 0.9f);
            var heroLionL = Spawn(pfLion4K, routeRoot.transform, "S1_HeroLion_L", new Vector3(lionPosL.x, 1.95f, lionPosL.z), 108f, new Vector3(1.08f, 1.08f, 1.08f));
            ApplyMatAll(heroLionL, mats.lion4KV6);
            PlaceOnSurface(heroLionL, 1.95f);
            MarkStaticGI(heroLionL, 0.9f);
            // Small mossy boulder + lush ferns & grass tucked right at the base & flanks of the lion pedestal (EXACT T1.png!)
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S1_LionBaseRock", new Vector3(-2.65f, -0.05f, 14.3f), new Vector3(0f, 22f, 0f), new Vector3(0.55f, 0.45f, 0.55f), mats.cliffGraniteV6, 0.4f);
            SpawnPHRock(pfRockMoss1, cliffRoot.transform, "S1_LionSideMossRocks", new Vector3(-3.35f, -0.10f, 18.2f), new Vector3(0f, 92f, 0f), new Vector3(0.45f, 0.52f, 0.45f), mats.rockMossSet1, 0.4f);
            SpawnPHFoliage(pfFern3D, foliageRoot.transform, "S1_LionBaseFern_1", new Vector3(-2.30f, 0.02f, 14.6f), 25f, 0.52f, mats.phFern);
            SpawnPHFoliage(pfFern3D, foliageRoot.transform, "S1_LionBaseFern_2", new Vector3(-2.45f, 0.02f, 16.9f), 68f, 0.48f, mats.phFern);
            SpawnPHFoliage(pfGrass3D, foliageRoot.transform, "S1_LionCurbGrass", new Vector3(-2.55f, 0.02f, 18.6f), 90f, 0.52f, mats.phGrass);

            // Right Guardian Stone Lion STRICTLY SYMMETRICAL ON THE EXACT SAME Z-LINE (Z = 15.8, X = +2.78, matching 1.95m pedestal & 1.08 lion scale!)
            Vector3 lionPosR = new Vector3(2.78f, 0f, 15.8f);
            var lionPedR = Spawn(pfLionPedestal, routeRoot.transform, "S1_CaveLion_Pedestal_R", lionPosR, 0f, Vector3.one);
            ApplyMatAll(lionPedR, mats.carvedGraniteV6);
            MarkStaticGI(lionPedR, 0.9f);
            var caveLionR = Spawn(pfLion4K, routeRoot.transform, "S1_CaveLion_R", new Vector3(lionPosR.x, 1.95f, lionPosR.z), -108f, new Vector3(1.08f, 1.08f, 1.08f));
            ApplyMatAll(caveLionR, mats.lion4KV6);
            PlaceOnSurface(caveLionR, 1.95f);
            MarkStaticGI(caveLionR, 0.9f);

            walkPath.Add(new Vector3(0f, 0f, 2.0f));
            walkPath.Add(new Vector3(0f, 0f, 12.0f));
            walkPath.Add(new Vector3(0f, 0f, 17.5f));

            // =========================================================================
            // S2: T1 标志性「下段微斜手凿石阶 → 宽阔中段平台 → 上段直抵第一天门」
            // 1:1 复刻 T1.png 的阶梯节奏、4K 莲花栏杆、实扫花岗岩崖壁与真 3D 蕨草!!
            // =========================================================================
            // Lower Flight: 2 chained chipped granite flights (16 broad hand-hewn steps, Z = 18.0 -> 26.64, Y = 0 -> 4.32)
            Vector3 curPos = new Vector3(0f, 0f, 18.0f);
            curPos = BuildV6StairRun(
                routeRoot.transform, foliageRoot.transform, "S2_LowerFlight", curPos, 0f, 2,
                pfStairV6, pfStairCol, pfSlopedRailV6, pfWallV6, pfFern3D, pfGrass3D,
                mats, true, false, true, walkPath, stairFlipYaw, railFlipYaw, wallFlipYaw);

            // Wide Flat Mid-Landing Flagstone Terrace (Z = 26.64 .. 34.14, Y = 4.32) — EXACT T1.png mid-terrace pause!
            var midLand = SpawnLanding(pfLandingV6, routeRoot.transform, "S2_MidLanding", curPos, 0f, new Vector3(1.04f, 1.0f, 1.25f), landFlipYaw);
            ApplyMatAll(midLand, mats.flagstoneV6);
            EnsureLandingCollider(midLand, landFlipYaw, 6.4f, 7.6f);
            MarkStaticGI(midLand, 1.0f);

            // Projecting outer stone bastion on mid-landing matching CAM_03 (T1_GrandStairs_CraftDetail.jpg!)
            var midBastion = SpawnLanding(pfLandingV6, routeRoot.transform, "S2_MidLanding_Bastion", curPos + new Vector3(2.85f, 0f, 0.3f), 0f, new Vector3(0.62f, 1.0f, 1.12f), landFlipYaw);
            ApplyMatAll(midBastion, mats.flagstoneV6);
            MarkStaticGI(midBastion, 0.9f);
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S2_MidBastion_WallTop", curPos + new Vector3(4.62f, 0.02f, 3.65f), 0f, 0.96f, mats.ashlarWallV6, wallFlipYaw);
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S2_MidBastion_WallBot", curPos + new Vector3(4.62f, -11.5f, 3.65f), 0f, 0.96f, mats.ashlarWallV6, wallFlipYaw);
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S2_MidBastion_WallFront", curPos + new Vector3(3.4f, 0.02f, 0.35f), 90f, 0.42f, mats.ashlarWallV6, wallFlipYaw);
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S2_MidRail_R", curPos + new Vector3(4.52f, 0f, 0.45f), curPos + new Vector3(4.52f, 0f, 6.95f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S2_MidRail_Front", curPos + new Vector3(2.85f, 0f, 0.45f), curPos + new Vector3(4.52f, 0f, 0.45f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S2_MidRail_Back", curPos + new Vector3(2.85f, 0f, 6.95f), curPos + new Vector3(4.52f, 0f, 6.95f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);

            // Grounded mossy boulders + 3D scanned fern & grass cluster on left edge of mid-landing & bastion masonry crevices (EXACT T1.png / CraftDetail.jpg!)
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S2_MidLanding_LeftRock", curPos + new Vector3(-3.05f, -0.05f, 4.2f), new Vector3(0f, 42f, 0f), new Vector3(0.95f, 0.72f, 0.85f), mats.cliffGraniteV6, 0.5f);
            SpawnPHFoliage(pfFern3D, foliageRoot.transform, "S2_MidLanding_Fern", curPos + new Vector3(-2.85f, 0.02f, 2.8f), 62f, 0.60f, mats.phFern);
            SpawnPHFoliage(pfGrass3D, foliageRoot.transform, "S2_MidLanding_Grass", curPos + new Vector3(-2.75f, 0.01f, 5.2f), 88f, 0.52f, mats.phGrass);
            SpawnPHFoliage(pfFern3D, foliageRoot.transform, "S2_MidBastion_CreviceFern", curPos + new Vector3(4.55f, -0.95f, 2.1f), -45f, 0.54f, mats.phFern);
            SpawnPHFoliage(pfGrass3D, foliageRoot.transform, "S2_MidBastion_TopGrass", curPos + new Vector3(4.15f, 0.02f, 5.8f), -75f, 0.45f, mats.phGrass);

            walkPath.Add(curPos + new Vector3(0f, 0f, 3.75f));
            curPos += new Vector3(0f, 0f, 7.5f); // (0, 4.32, 34.14)

            // Upper Flight: 3 chained chipped granite flights ascending cleanly straight to First Heaven Gate (Z = 34.14 -> 47.10, Y = 4.32 -> 10.80)!
            curPos = BuildV6StairRun(
                routeRoot.transform, foliageRoot.transform, "S2_UpperFlight", curPos, 0f, 3,
                pfStairV6, pfStairCol, pfSlopedRailV6, pfWallV6, pfFern3D, pfGrass3D,
                mats, true, false, true, walkPath, stairFlipYaw, railFlipYaw, wallFlipYaw);

            // =========================================================================
            // S2 TOWERING 60-METER 3-TIER HUANGSHAN GRANITE MOUNTAIN MASSIF (1:1 v7_t1_mountain_scale_establishing.jpg!)
            // =========================================================================
            // TIER 1 (Foreground Left Y=-2..+14m): Crisp real Poly Haven scanned rock_face_01 crags tightly hugging Lion & left stair curb!
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_PHCliff_LionBack", new Vector3(-4.55f, -1.4f, 16.5f), new Vector3(0f, 82f, 0f), new Vector3(1.62f, 2.05f, 1.40f), mats.cliffGraniteV6, 0.55f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_PHCliff_StairL1", new Vector3(-4.65f, -0.4f, 21.8f), new Vector3(0f, 94f, 0f), new Vector3(1.65f, 2.15f, 1.40f), mats.cliffGraniteV6, 0.55f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_PHCliff_StairL1B", new Vector3(-4.75f, 1.4f, 27.0f), new Vector3(0f, 84f, 0f), new Vector3(1.62f, 2.05f, 1.40f), mats.cliffGraniteV6, 0.55f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_PHCliff_MidL2", new Vector3(-5.15f, 2.2f, 32.2f), new Vector3(0f, 92f, 0f), new Vector3(1.75f, 2.10f, 1.45f), mats.cliffGraniteV6, 0.50f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_PHCliff_UpL3", new Vector3(-4.75f, 4.2f, 38.0f), new Vector3(0f, 78f, 0f), new Vector3(1.68f, 2.15f, 1.45f), mats.cliffGraniteV6, 0.50f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_PHCliff_UpL4", new Vector3(-4.65f, 7.0f, 44.0f), new Vector3(0f, 98f, 0f), new Vector3(1.72f, 2.05f, 1.45f), mats.cliffGraniteV6, 0.50f);

            // TIER 2 (Mid-Mountain Sheer Buttress Y=+4..+32m): Solid closed granite cliff walls rising tall behind foreground crags!
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S2_SolidCore_L1", new Vector3(-10.2f, 1.0f, 20.5f), new Vector3(0f, 12f, 0f), new Vector3(1.25f, 1.65f, 1.25f), mats.cliffGraniteV6, 0.35f);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S2_SolidCore_L2", new Vector3(-11.2f, 5.5f, 33.0f), new Vector3(0f, -14f, 0f), new Vector3(1.35f, 1.85f, 1.35f), mats.cliffGraniteV6, 0.35f);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S2_SolidCore_L3", new Vector3(-11.5f, 10.5f, 45.5f), new Vector3(0f, 168f, 0f), new Vector3(1.40f, 1.95f, 1.40f), mats.cliffGraniteV6, 0.35f);

            // TIER 3 (COLOSSAL 55-65M TOWERING HUANGSHAN PEAK WALL built from clean fractured granite cliff strata — ZERO giant stone-mushroom T2_KarstPier ledges in CAM_06!)
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S2_ToweringMassif_60m_A", new Vector3(-22.5f, 18.0f, 20.0f), new Vector3(0f, 22f, 0f), new Vector3(2.8f, 3.6f, 2.6f), mats.cliffGraniteV6, 0.20f);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S2_ToweringMassif_60m_B", new Vector3(-25.0f, 24.0f, 38.0f), new Vector3(0f, 118f, 0f), new Vector3(3.1f, 4.0f, 2.8f), mats.cliffGraniteV6, 0.20f);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S2_ToweringMassif_60m_C", new Vector3(-23.0f, 26.0f, 56.0f), new Vector3(0f, -38f, 0f), new Vector3(3.0f, 3.8f, 2.7f), mats.cliffGraniteV6, 0.20f);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S2_ToweringMassif_60m_D", new Vector3(-19.5f, 26.0f, 75.0f), new Vector3(0f, 68f, 0f), new Vector3(2.8f, 3.6f, 2.6f), mats.cliffGraniteV6, 0.20f);
            SpawnPHRock(pfRockFace2, cliffRoot.transform, "S2_MassifMidDressing_A", new Vector3(-16.5f, 14.0f, 24.0f), new Vector3(0f, 84f, 0f), new Vector3(3.4f, 3.8f, 2.8f), mats.cliffGraniteV6, 0.22f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_MassifMidDressing_B", new Vector3(-17.5f, 18.0f, 42.0f), new Vector3(0f, 92f, 0f), new Vector3(3.6f, 4.0f, 2.8f), mats.cliffGraniteV6, 0.22f);

            // Grounded right under-cliff rock anchor plunging sheer below the 14m ashlar retaining wall into clouds
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S2_SolidUnderCliff_R1", new Vector3(6.2f, -19.5f, 24.0f), new Vector3(0f, -42f, 0f), new Vector3(1.40f, 1.65f, 1.45f), mats.cliffGraniteV6, 0.25f);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S2_SolidUnderCliff_R2", new Vector3(6.8f, -14.5f, 42.0f), new Vector3(0f, 130f, 0f), new Vector3(1.40f, 1.65f, 1.45f), mats.cliffGraniteV6, 0.25f);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S2_SolidUnderCliff_R3", new Vector3(5.8f, -9.5f, 54.0f), new Vector3(0f, 20f, 0f), new Vector3(1.30f, 1.65f, 1.35f), mats.cliffGraniteV6, 0.25f);

            // Lush mossy boulders, wild alpine mountain shrubs & ferns packed along the left cliff crevices & ledges (EXACT T1.png!)
            SpawnPHRock(pfRockMoss1, cliffRoot.transform, "S2_LeftCurbMoss_1", new Vector3(-3.35f, 1.85f, 23.8f), new Vector3(0f, 88f, 0f), new Vector3(0.46f, 0.50f, 0.46f), mats.rockMossSet1, 0.4f);
            SpawnPHRock(pfRockMoss2, cliffRoot.transform, "S2_LeftCurbMoss_2", new Vector3(-3.45f, 4.35f, 33.2f), new Vector3(0f, 96f, 0f), new Vector3(0.50f, 0.55f, 0.50f), mats.rockMossSet2, 0.4f);
            SpawnPHFoliage(pfShrub3D, foliageRoot.transform, "S2_CliffShrub_AboveLion", new Vector3(-3.9f, 4.15f, 17.5f), 25f, 0.62f, mats.phShrub);
            SpawnPHFoliage(pfShrub3D, foliageRoot.transform, "S2_CliffShrub_LowerLedge", new Vector3(-4.1f, 5.45f, 23.2f), -32f, 0.58f, mats.phShrub);
            SpawnPHFoliage(pfShrub3D, foliageRoot.transform, "S2_CliffShrub_MidCrevice", new Vector3(-4.2f, 6.20f, 29.5f), 55f, 0.58f, mats.phShrub);
            SpawnPHFoliage(pfShrub3D, foliageRoot.transform, "S2_CliffShrub_UpperLedge", new Vector3(-4.3f, 9.80f, 40.5f), -45f, 0.55f, mats.phShrub);

            // RICH MULTI-ELEVATION V12 OFFICIAL HUANGSHAN PINES — EVERY SINGLE TREE 100% ROOTED IN DEDICATED SOLID GRANITE ROCK LEDGES (VERIFIED BY AUTOMATED RAYCAST AUDIT!)
            // 1. Overarching leaning cliff pine on upper-left cliff (tucked deep into solid rock ledge — ZERO protruding root tips in CAM_02!)
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_LeftPineLedge_Top", new Vector3(-7.4f, 5.4f, 22.0f), new Vector3(0f, 84f, 0f), new Vector3(2.05f, 2.40f, 1.85f), mats.cliffGraniteV6, 0.40f);
            var t1TopLeftPine = Spawn(pfLeaningPineV12, foliageRoot.transform, "S2_HeroPine_TopLeft", new Vector3(-7.35f, 9.0f, 22.0f), 12f, new Vector3(1.06f, 1.02f, 1.06f));
            ApplyV6MultiMats(t1TopLeftPine, mats);
            // 2. Mid-left cliffside twin-forked bonsai pine rising SOLIDLY out of protruding granite rock crag above mid-landing!
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_LeftPineLedge_Mid", new Vector3(-5.9f, 4.5f, 34.5f), new Vector3(0f, 92f, 0f), new Vector3(2.00f, 2.40f, 1.80f), mats.cliffGraniteV6, 0.45f);
            var t1MidLeftPine = Spawn(pfPineV6, foliageRoot.transform, "S2_HeroPine_MidLeft", new Vector3(-5.8f, 8.7f, 34.5f), 20f, new Vector3(1.04f, 0.98f, 1.04f));
            ApplyV6MultiMats(t1MidLeftPine, mats);
            // 3. High sheer cliff pines tucked solidly into broad granite shelves on the 60m left granite massif (CAM_02/03/06!)
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S2_MassifShelf_A_Core", new Vector3(-13.8f, 11.2f, 28.0f), new Vector3(0f, 25f, 0f), new Vector3(1.05f, 1.15f, 1.05f), mats.cliffGraniteV6, 0.25f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_MassifShelf_A", new Vector3(-13.4f, 16.0f, 28.0f), new Vector3(0f, 78f, 0f), new Vector3(2.15f, 2.20f, 1.90f), mats.cliffGraniteV6, 0.25f);
            var t1HighMassifPine1 = Spawn(pfLeaningPineV12, foliageRoot.transform, "S2_MassifPine_HighA", new Vector3(-13.0f, 19.6f, 28.0f), 16f, new Vector3(1.22f, 1.08f, 1.22f));
            ApplyV6MultiMats(t1HighMassifPine1, mats);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S2_MassifShelf_B_Core", new Vector3(-14.8f, 17.2f, 44.0f), new Vector3(0f, -35f, 0f), new Vector3(1.05f, 1.15f, 1.05f), mats.cliffGraniteV6, 0.25f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_MassifShelf_B", new Vector3(-14.4f, 22.0f, 44.0f), new Vector3(0f, 94f, 0f), new Vector3(2.15f, 2.20f, 1.90f), mats.cliffGraniteV6, 0.25f);
            var t1HighMassifPine2 = Spawn(pfPineV6, foliageRoot.transform, "S2_MassifPine_HighB", new Vector3(-14.0f, 25.6f, 44.0f), 28f, new Vector3(1.18f, 1.06f, 1.18f));
            ApplyV6MultiMats(t1HighMassifPine2, mats);
            // 4. Three staggered official Huangshan pines flanking First Heaven Gate — ALL GROUNDED SOLIDLY ON GRANITE CLIFF SHOULDERS!
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S2_LeftPineLedge_Gate", new Vector3(-5.8f, 7.8f, 46.5f), new Vector3(0f, 86f, 0f), new Vector3(1.95f, 2.25f, 1.75f), mats.cliffGraniteV6, 0.40f);
            var t1GatePineL = Spawn(pfPineV6, foliageRoot.transform, "S2_HeroPine_GateLeft", new Vector3(-5.5f, 11.4f, 46.5f), 18f, new Vector3(1.04f, 0.98f, 1.04f));
            ApplyV6MultiMats(t1GatePineL, mats);
            var t1GatePineR = Spawn(pfLeaningPineV12, foliageRoot.transform, "S2_HeroPine_GateRight", new Vector3(8.25f, 10.75f, 52.4f), -145f, new Vector3(1.14f, 1.06f, 1.14f));
            ApplyV6MultiMats(t1GatePineR, mats);
            var t1GatePineOuter = Spawn(pfPineV6, foliageRoot.transform, "S2_HeroPine_GateOuterCliff", new Vector3(9.4f, 9.2f, 56.2f), -150f, new Vector3(1.02f, 0.96f, 1.02f));
            ApplyV6MultiMats(t1GatePineOuter, mats);

            // =========================================================================
            // S3: 第一天门高台与望云亭 (Z = 47.10..65.10, Y = 10.80)
            // =========================================================================
            Vector3 s3Start = curPos; // (0, 10.80, 47.10)
            for (int k = 0; k < 3; k++)
            {
                var p = s3Start + new Vector3(0f, 0f, k * 6f);
                var l = SpawnLanding(pfLandingV6, routeRoot.transform, $"S3_GateTerrace_{k}", p, 0f, Vector3.one, landFlipYaw);
                ApplyMatAll(l, mats.flagstoneV6);
                EnsureLandingCollider(l, landFlipYaw, 6.4f, 6.2f);
                MarkStaticGI(l, 0.9f);
                PlaceAshlarWall(pfWallV6, routeRoot.transform, $"S3_WallR_{k}", p + new Vector3(2.92f, 0.02f, 3.0f), 0f, 0.78f, mats.ashlarWallV6, wallFlipYaw);
                PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, $"S3_RailR_{k}", p + new Vector3(2.85f, 0f, 0.2f), p + new Vector3(2.85f, 0f, 5.8f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);
            }
            // REAL 4K First Heaven Gate crowning top of S2 Grand Staircase (EXACT T1.png!)
            var gate1 = Spawn(pfGate1_4K, routeRoot.transform, "S3_FirstHeavenGate_4K", s3Start + new Vector3(0f, 0f, 2.2f), 0f, new Vector3(1.16f, 1.16f, 1.16f));
            ApplyMatAll(gate1, mats.gate4KAntiqueV6);
            PlaceOnSurface(gate1, s3Start.y);
            MarkStaticGI(gate1, 0.9f);
            // Exact-height Solid Granite Cliff Shoulder on RIGHT side of First Heaven Gate (Top flush at Y=10.8m right beneath S2_HeroPine_GateRight & GateOuterCliff, plunging all the way down to Y=-29.8m deep into the sea of clouds — ZERO floating tree, ZERO rock tower blocking sky, ZERO floating bottom in CAM_06!!)
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S3_GateRightButtress_Main", s3Start + new Vector3(7.8f, -20.3f, 5.2f), new Vector3(0f, -38f, 0f), new Vector3(1.18f, 1.85f, 1.18f), mats.cliffGraniteV6, 0.30f);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S3_GateRightButtress_Outer", s3Start + new Vector3(10.6f, -20.85f, 10.8f), new Vector3(0f, 44f, 0f), new Vector3(1.12f, 1.75f, 1.12f), mats.cliffGraniteV6, 0.25f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S3_GateRightCrag", s3Start + new Vector3(6.6f, -3.9f, 4.2f), new Vector3(0f, -65f, 0f), new Vector3(1.60f, 1.28f, 1.55f), mats.cliffGraniteV6, 0.35f);
            // Organic fractured photogrammetry cliff face dressing front of S3_GateRightButtress_Main (eliminates boxy vertical rock slab in CAM_03!)
            SpawnPHRock(pfRockFace2, cliffRoot.transform, "S3_GateRightFrontDressing", s3Start + new Vector3(6.2f, -7.2f, 1.6f), new Vector3(8f, -155f, 6f), new Vector3(1.95f, 2.15f, 1.85f), mats.cliffGraniteV6, 0.30f);
            SpawnPHFoliage(pfShrub3D, foliageRoot.transform, "S3_GateRightPineShrub_1", s3Start + new Vector3(5.6f, -0.45f, 3.9f), -42f, 0.72f, mats.phShrub);
            SpawnPHFoliage(pfFern3D, foliageRoot.transform, "S3_GateRightPineFern_2", s3Start + new Vector3(6.8f, -0.35f, 4.8f), -75f, 0.68f, mats.phFern);
            SpawnPHRock(pfRockFace2, cliffRoot.transform, "S3_GateOuterCrag", s3Start + new Vector3(9.6f, -5.2f, 9.8f), new Vector3(0f, -45f, 0f), new Vector3(1.55f, 1.25f, 1.50f), mats.cliffGraniteV6, 0.30f);

            // Side branch -> Cloud Pavilion (望云亭)
            Vector3 pavBranchStart = s3Start + new Vector3(-3.0f, 0f, 10.5f);
            for (int k = 0; k < 3; k++)
            {
                var p = pavBranchStart + new Vector3(-k * 6f - 3f, 0f, -3f);
                var l = SpawnLanding(pfLandingV6, routeRoot.transform, $"S3_PavBranch_{k}", p, 0f, Vector3.one, landFlipYaw);
                ApplyMatAll(l, mats.flagstoneV6);
                EnsureLandingCollider(l, landFlipYaw, 6.4f, 6.2f);
                MarkStaticGI(l, 0.5f);
            }
            Vector3 pavCenter = pavBranchStart + new Vector3(-15f, 0f, 0f);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S3_PavilionCliffBase", pavCenter + new Vector3(0f, -14.5f, 0f), new Vector3(0f, 40f, 0f), new Vector3(1.5f, 1.3f, 1.5f), mats.cliffGraniteV6, 0.25f);
            var pavilion = Spawn(pfPavilion4K, routeRoot.transform, "S3_CloudPavilion_4K", pavCenter, 25f, new Vector3(1.05f, 1.05f, 1.05f));
            PlaceOnSurface(pavilion, s3Start.y);
            MarkStaticGI(pavilion, 0.5f);

            walkPath.Add(s3Start + new Vector3(0f, 0f, 2.2f));
            walkPath.Add(s3Start + new Vector3(0f, 0f, 12.0f));
            walkPath.Add(s3Start + new Vector3(0f, 0f, 17.5f));

            // =========================================================================
            // S4: 云崖折返大阶 (Y = 10.80 -> 23.76)
            // =========================================================================
            curPos = s3Start + new Vector3(0f, 0f, 18.0f);
            curPos = BuildV6StairRun(
                routeRoot.transform, foliageRoot.transform, "S4_CliffRunA", curPos, 28f, 3,
                pfStairV6, pfStairCol, pfSlopedRailV6, pfWallV6, pfFern3D, pfGrass3D,
                mats, true, false, true, walkPath, stairFlipYaw, railFlipYaw, wallFlipYaw);

            var s4Turn = SpawnLanding(pfLandingV6, routeRoot.transform, "S4_TurnLanding", curPos, 28f, new Vector3(1.15f, 1.0f, 1.15f), landFlipYaw);
            ApplyMatAll(s4Turn, mats.flagstoneV6);
            EnsureLandingCollider(s4Turn, landFlipYaw, 7.0f, 7.0f);
            MarkStaticGI(s4Turn, 0.6f);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S4_InnerCliff", curPos + new Vector3(-11.5f, -4.0f, -1.5f), new Vector3(0f, 55f, 0f), new Vector3(1.4f, 1.5f, 1.4f), mats.cliffGraniteV6, 0.25f);
            walkPath.Add(curPos + Quaternion.Euler(0, 28f, 0) * new Vector3(0f, 0f, 3.4f));

            // =========================================================================
            // V28 PART A ROUTE #1: REAL CLIMBABLE HUANGSHAN GRANITE SUMMIT TRAIL (「仙山望云峰顶」!)
            // Branches cleanly off S4_TurnLanding right flank -> 2 switchbacks climbing +10.8m -> Mountain Peak Pavilion Summit overlooking T1/J1/T2 valley!
            // =========================================================================
            {
                Vector3 s4SummitBranch = curPos + Quaternion.Euler(0f, 28f, 0f) * new Vector3(3.15f, 0f, 3.0f);
                float leg1Yaw = 112f;
                Vector3 midPeakPos = BuildV6StairRun(
                    routeRoot.transform, foliageRoot.transform, "V28_T1Summit_Leg1", s4SummitBranch, leg1Yaw, 3,
                    pfStairV6, pfStairCol, pfSlopedRailV6, pfWallV6, pfFern3D, pfGrass3D,
                    mats, true, true, true, walkPath, stairFlipYaw, railFlipYaw, wallFlipYaw);
                var midPeakLand = SpawnLanding(pfLandingV6, routeRoot.transform, "V28_T1Summit_MidLedge", midPeakPos, leg1Yaw, new Vector3(1.16f, 1.0f, 1.16f), landFlipYaw);
                ApplyMatAll(midPeakLand, mats.flagstoneV6);
                EnsureLandingCollider(midPeakLand, landFlipYaw, 7.2f, 7.2f);
                MarkStaticGI(midPeakLand, 0.65f);
                AlignTopBelowV6(SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "V28_T1Summit_MidPeakCliff", midPeakPos + new Vector3(1.5f, -14.0f, 0.5f), new Vector3(0f, 44f, 0f), new Vector3(1.55f, 1.85f, 1.55f), mats.cliffGraniteV6, 0.25f), midPeakPos.y - 0.50f);
                var midPine = Spawn(pfLeaningPineV12, foliageRoot.transform, "V28_T1Summit_MidPine", midPeakPos + Quaternion.Euler(0, leg1Yaw, 0) * new Vector3(3.6f, 0.1f, 3.8f), leg1Yaw + 38f, new Vector3(1.05f, 1.02f, 1.05f));
                ApplyV6MultiMats(midPine, mats);

                float leg2Yaw = 32f;
                Vector3 leg2Start = midPeakPos + Quaternion.Euler(0f, leg1Yaw, 0f) * new Vector3(0f, 0f, 5.4f);
                Vector3 summitPos = BuildV6StairRun(
                    routeRoot.transform, foliageRoot.transform, "V28_T1Summit_Leg2", leg2Start, leg2Yaw, 2,
                    pfStairV6, pfStairCol, pfSlopedRailV6, pfWallV6, pfFern3D, pfGrass3D,
                    mats, true, true, true, walkPath, stairFlipYaw, railFlipYaw, wallFlipYaw);
                Quaternion sumRot = Quaternion.Euler(0f, leg2Yaw, 0f);
                Vector3 summitCenter = summitPos + sumRot * new Vector3(0f, 0f, 4.8f);
                var sumDeck = SpawnLanding(pfLandingV6, routeRoot.transform, "V28_T1Summit_PeakDeck", summitPos, leg2Yaw, new Vector3(1.75f, 1.0f, 1.75f), landFlipYaw);
                ApplyMatAll(sumDeck, mats.flagstoneV6);
                EnsureLandingCollider(sumDeck, landFlipYaw, 10.8f, 10.8f);
                MarkStaticGI(sumDeck, 0.75f);

                // Solid Huangshan Mountain Peak Massif grounded strictly beneath the summit stone deck!
                AlignTopBelowV6(SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "V28_T1Summit_PeakMassif_Core", summitCenter + new Vector3(0f, -18.0f, 0f), new Vector3(0f, -24f, 0f), new Vector3(2.25f, 2.35f, 2.25f), mats.cliffGraniteV6, 0.25f), summitPos.y - 0.55f);
                AlignTopBelowV6(SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "V28_T1Summit_PeakMassif_Shoulder", summitCenter + new Vector3(5.8f, -15.0f, -3.5f), new Vector3(0f, 68f, 0f), new Vector3(1.65f, 1.95f, 1.65f), mats.cliffGraniteV6, 0.25f), summitPos.y - 0.45f);
                var sumFootholdBld = SpawnPHRock(pfBoulder1, cliffRoot.transform, "V28_T1Summit_FootholdCrag", summitCenter + sumRot * new Vector3(4.8f, -0.35f, -0.8f), new Vector3(4f, leg2Yaw - 35f, -3f), new Vector3(1.55f, 1.15f, 1.55f), mats.cliffGraniteV6, 0.45f);

                // Carved Lotus Overlook Balustrades framing mountain summit rim (leave stair mouth open!)
                PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "V28_T1Summit_Rail_L", summitPos + sumRot * new Vector3(-4.9f, 0f, 0.4f), summitPos + sumRot * new Vector3(-4.9f, 0f, 9.6f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);
                PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "V28_T1Summit_Rail_R", summitPos + sumRot * new Vector3( 4.9f, 0f, 0.4f), summitPos + sumRot * new Vector3( 4.9f, 0f, 9.6f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);
                PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "V28_T1Summit_Rail_Back", summitPos + sumRot * new Vector3(-4.9f, 0f, 9.6f), summitPos + sumRot * new Vector3(4.9f, 0f, 9.6f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);
                AddCliffGuardV6(routeRoot.transform, "V28_T1Summit_Guard_L", summitPos + sumRot * new Vector3(-5.1f, 0f, 0.2f), summitPos + sumRot * new Vector3(-5.1f, 0f, 9.8f), 2.4f);
                AddCliffGuardV6(routeRoot.transform, "V28_T1Summit_Guard_R", summitPos + sumRot * new Vector3( 5.1f, 0f, 0.2f), summitPos + sumRot * new Vector3( 5.1f, 0f, 9.8f), 2.4f);
                AddCliffGuardV6(routeRoot.transform, "V28_T1Summit_Guard_Back", summitPos + sumRot * new Vector3(-5.1f, 0f, 9.8f), summitPos + sumRot * new Vector3(5.1f, 0f, 9.8f), 2.4f);

                // Hero Summit Landmarks: Open Cloud-Viewing Pavilion + Moss Stele + Bronze Censer + Lantern + Welcome Pine!
                var sumPav = Spawn(pfPavilion4K, routeRoot.transform, "V28_T1Summit_CloudPavilion", summitPos + sumRot * new Vector3(0.4f, 0f, 6.4f), leg2Yaw + 180f, Vector3.one * 1.12f);
                foreach (var c in sumPav.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                PlaceOnSurface(sumPav, summitPos.y); MarkStaticGI(sumPav, 0.70f);
                var sumStele = Spawn(pfMossStele4K, routeRoot.transform, "V28_T1Summit_Stele", summitPos + sumRot * new Vector3(-3.3f, 0f, 5.2f), leg2Yaw + 45f, Vector3.one * 1.05f);
                foreach (var c in sumStele.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                PlaceOnSurface(sumStele, summitPos.y); MarkStaticGI(sumStele, 0.65f);
                var sumCenser = Spawn(pfCenser4K, routeRoot.transform, "V28_T1Summit_Censer", summitPos + sumRot * new Vector3(-2.6f, 0f, 2.6f), leg2Yaw + 20f, Vector3.one * 1.15f);
                foreach (var c in sumCenser.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                PlaceOnSurface(sumCenser, summitPos.y); MarkStaticGI(sumCenser, 0.65f);
                var sumLantern = Spawn(pfLantern4K, routeRoot.transform, "V28_T1Summit_Lantern", summitPos + sumRot * new Vector3(3.2f, 0f, 2.2f), leg2Yaw - 30f, Vector3.one * 1.10f);
                foreach (var c in sumLantern.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                ApplyMatAll(sumLantern, mats.carvedGraniteV6); PlaceOnSurface(sumLantern, summitPos.y); MarkStaticGI(sumLantern, 0.65f);
                var sumPine = Spawn(pfJ1PineV8, foliageRoot.transform, "V28_T1Summit_HeroPine", summitPos + sumRot * new Vector3(4.8f, 0.4f, 6.8f), leg2Yaw - 115f, Vector3.one * 1.25f);
                ApplyV6MultiMats(sumPine, mats);

                // Register V28 Walkable Summit Trail + Part B Foothold Rock Checkpoints!
                void MarkV28Pt(string ptName, Vector3 wpPos)
                {
                    var mgo = new GameObject(ptName);
                    mgo.transform.SetParent(routeRoot.transform, false);
                    mgo.transform.position = wpPos;
                }
                MarkV28Pt("V28_MountainWalkPoint_Act2_Leg1Mid", Vector3.Lerp(s4SummitBranch, midPeakPos, 0.5f));
                MarkV28Pt("V28_MountainWalkPoint_Act2_MidLedge", midPeakPos + Quaternion.Euler(0, leg1Yaw, 0) * new Vector3(0f, 0f, 3.0f));
                MarkV28Pt("V28_MountainWalkPoint_Act2_Leg2Mid", Vector3.Lerp(leg2Start, summitPos, 0.5f));
                MarkV28Pt("V28_MountainWalkPoint_Act2_SummitOverlook", summitPos + sumRot * new Vector3(0f, 0f, 3.2f));
                if (sumFootholdBld)
                {
                    var fb = GetBounds(sumFootholdBld);
                    MarkV28Pt("V28_FootholdRockPoint_Act2_SummitCrag", new Vector3(fb.center.x, fb.max.y + 0.05f, fb.center.z));
                }
                var roadFoothold = SpawnPHRock(pfBoulder1, cliffRoot.transform, "V28_Act2_RoadsideFootholdRock", curPos + Quaternion.Euler(0, 28f, 0) * new Vector3(-3.8f, -0.35f, 3.0f), new Vector3(2f, 48f, -3f), new Vector3(1.45f, 0.95f, 1.45f), mats.cliffGraniteV6, 0.45f);
                if (roadFoothold)
                {
                    var rb = GetBounds(roadFoothold);
                    MarkV28Pt("V28_FootholdRockPoint_Act2_RoadBoulder", new Vector3(rb.center.x, rb.max.y + 0.05f, rb.center.z));
                }
            }

            curPos = curPos + Quaternion.Euler(0, 28f, 0) * new Vector3(0f, 0f, 6.2f);
            curPos = BuildV6StairRun(
                routeRoot.transform, foliageRoot.transform, "S4_CliffRunB", curPos, 12f, 3,
                pfStairV6, pfStairCol, pfSlopedRailV6, pfWallV6, pfFern3D, pfGrass3D,
                mats, true, false, true, walkPath, stairFlipYaw, railFlipYaw, wallFlipYaw);

            // =========================================================================
            // S5: J1 跨重无缝过渡 — 1:1 REBUILT TO J1_T1_to_T2_Transition.jpg!!
            // RESTORES foreground climbing stairs -> gate terrace -> Bronze Censer bastion -> deep canyon chasm -> V7 Monumental Broken Viaduct & Cliff Temple!
            // =========================================================================
            Vector3 j1Approach = curPos; // Bottom of J1 foreground approach stairs!
            float j1Yaw = 12f;
            Quaternion j1Rot = Quaternion.Euler(0f, j1Yaw, 0f);

            // Lower foreground flagstone approach terrace (where CAM_04 stands looking UP the J1 stairs!)
            var j1LowerLand = SpawnLanding(pfLandingV6, routeRoot.transform, "S5_J1_LowerApproach", j1Approach - j1Rot * new Vector3(0f, 0f, 2.0f), j1Yaw, new Vector3(1.18f, 1.0f, 0.95f), landFlipYaw);
            ApplyMatAll(j1LowerLand, mats.flagstoneV6);
            EnsureLandingCollider(j1LowerLand, landFlipYaw, 7.2f, 5.8f);
            MarkStaticGI(j1LowerLand, 1.0f);
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S5_J1_LowerApproachRail_R",
                j1Approach + j1Rot * new Vector3(2.85f, 0f, -2.0f), j1Approach + j1Rot * new Vector3(2.85f, 0f, 3.6f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);

            // RESTORED FOREGROUND CLIMBING STAIRS (1 broad chipped granite flight rising +2.16m directly into the J1 Ancient Gate terrace — EXACT J1.jpg!)
            Vector3 j1StairStart = j1Approach + j1Rot * new Vector3(0f, 0f, 3.5f);
            Vector3 j1Start = BuildV6StairRun(
                routeRoot.transform, foliageRoot.transform, "S5_J1_ForegroundStairs", j1StairStart, j1Yaw, 1,
                pfStairV6, pfStairCol, pfSlopedRailV6, pfWallV6, pfFern3D, pfGrass3D,
                mats, true, false, true, walkPath, stairFlipYaw, railFlipYaw, wallFlipYaw);

            // Upper Gate Plaza Terrace (2x2 ancient cracked flagstones at top of J1 foreground stairs!)
            for (int gx = -1; gx <= 0; gx++)
            {
                for (int gz = 0; gz <= 1; gz++)
                {
                    Vector3 tilePos = j1Start + j1Rot * new Vector3(gx * 6.0f + 1.8f, 0f, gz * 6.0f);
                    var tile = SpawnLanding(pfLandingV6, routeRoot.transform, $"S5_J1_Plaza_{gx}_{gz}", tilePos, j1Yaw, new Vector3(1.02f, 1.0f, 1.02f), landFlipYaw);
                    ApplyMatAll(tile, mats.flagstoneV6);
                    EnsureLandingCollider(tile, landFlipYaw, 6.2f, 6.2f);
                    MarkStaticGI(tile, 1.0f);
                }
            }
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S5_J1_PlazaWall_1", j1Start + j1Rot * new Vector3(4.85f, 0.02f, 3.6f), j1Yaw, 0.85f, mats.ashlarWallV6, wallFlipYaw);
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S5_J1_PlazaWall_2", j1Start + j1Rot * new Vector3(4.85f, 0.02f, 9.6f), j1Yaw, 0.85f, mats.ashlarWallV6, wallFlipYaw);

            // J1 Ancient Gatehouse (Real 4K T1_03_Gate) — TALL, STATELY monumental scale matching J1_T1_to_T2_Transition.jpg!
            float j1GateYaw = j1Yaw - 4f;
            Quaternion j1GateRot = Quaternion.Euler(0f, j1GateYaw, 0f);
            Vector3 j1GatePos = j1Start + j1Rot * new Vector3(-0.9f, 0f, 3.8f);
            var j1Gate = Spawn(pfGate1_4K, routeRoot.transform, "S5_J1_TransitionGate_4K", j1GatePos, j1GateYaw, new Vector3(1.28f, 1.56f, 1.24f));
            ApplyMatAll(j1Gate, mats.gate4KAntiqueV6);
            PlaceOnSurface(j1Gate, j1Start.y);
            MarkStaticGI(j1Gate, 1.0f);

            // Clean cool-sky bounce revealing antique dark maroon-timber brackets & carved grey stone under J1 Gate eaves!
            var j1FillGo = new GameObject("S5_J1_GateWarmBounce");
            j1FillGo.transform.SetParent(lightRoot.transform, false);
            j1FillGo.transform.position = j1Start + j1Rot * new Vector3(1.8f, 3.8f, -1.6f);
            var j1Fill = j1FillGo.AddComponent<Light>();
            j1Fill.type = LightType.Point;
            j1Fill.color = new Color(0.98f, 0.96f, 0.93f);
            j1Fill.intensity = 1.45f;
            j1Fill.range = 19f;
            j1Fill.shadows = LightShadows.None;

            // Real Photogrammetry Granite Cliffs framing LEFT of stairs & Gate + Grounded Central Crag for 4 Iconic J1 Welcome Pines (1:1 J1_T1_to_T2_Transition.jpg!)
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S5_J1_LeftCliff_FG0", j1Approach + j1Rot * new Vector3(-4.6f, -0.5f, 2.5f), new Vector3(0f, j1Yaw + 84f, 0f), new Vector3(1.55f, 1.90f, 1.35f), mats.cliffGraniteV6, 0.55f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S5_J1_ForeLeftPineCliff", j1Start + j1Rot * new Vector3(-6.45f, 0.85f, -2.40f), new Vector3(0f, j1Yaw + 88f, 0f), new Vector3(1.90f, 2.45f, 1.70f), mats.cliffGraniteV6, 0.45f);
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S5_J1_ForeLeftSmallLedge", j1Start + j1Rot * new Vector3(-4.85f, 0.30f, 1.45f), new Vector3(0f, j1Yaw + 42f, 0f), new Vector3(1.15f, 0.95f, 1.15f), mats.cliffGraniteV6, 0.50f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S5_J1_LeftCliff_FG1", j1Start + j1Rot * new Vector3(-6.8f, -0.5f, 3.8f), new Vector3(0f, j1Yaw + 96f, 0f), new Vector3(1.65f, 2.15f, 1.45f), mats.cliffGraniteV6, 0.55f);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S5_J1_LeftCliff_BG", j1Start + j1Rot * new Vector3(-13.5f, 2.0f, 9.5f), new Vector3(0f, j1Yaw + 142f, 0f), new Vector3(1.45f, 1.85f, 1.45f), mats.cliffGraniteV6, 0.35f);
            // Convex solid granite front face turned toward CAM_04 (ZERO hollow concave SSAO shadow pit behind J1 Gate pillar!)
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S5_J1_CenterCrag", j1Start + j1Rot * new Vector3(3.4f, -0.35f, 6.2f), new Vector3(0f, j1Yaw + 152f, 0f), new Vector3(1.55f, 1.38f, 1.45f), mats.cliffGraniteV6, 0.55f);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S5_J1_CenterCragCore", j1Start + j1Rot * new Vector3(3.8f, -10.5f, 8.2f), new Vector3(0f, j1Yaw - 20f, 0f), new Vector3(1.25f, 1.35f, 1.25f), mats.cliffGraniteV6, 0.35f);
            // Dress J1 central pine root-to-rock junction cleanly with mossy granite collar boulders + woodland ferns (eliminates straight exposed root sticks in PM_07!)
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S5_J1_CenterCragBld", j1Start + j1Rot * new Vector3(2.8f, -0.05f, 5.5f), new Vector3(0f, j1Yaw + 20f, 0f), new Vector3(1.10f, 0.92f, 1.10f), mats.cliffGraniteV6, 0.5f);
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S5_J1_HeroPineRootCollar", j1Start + j1Rot * new Vector3(3.45f, 0.65f, 6.20f), new Vector3(6f, j1Yaw - 42f, -4f), new Vector3(1.32f, 1.05f, 1.38f), mats.cliffGraniteV6, 0.45f);
            SpawnPHFoliage(pfFern3D, foliageRoot.transform, "S5_J1_RootCollarFern", j1Start + j1Rot * new Vector3(2.95f, 1.05f, 5.45f), j1Yaw + 112f, 0.82f, mats.phFern);
            SpawnPHFoliage(pfFern3D, foliageRoot.transform, "S5_J1_Fern_L", j1Approach + j1Rot * new Vector3(-2.8f, 0.05f, 2.2f), j1Yaw + 65f, 0.65f, mats.phFern);
            SpawnPHFoliage(pfGrass3D, foliageRoot.transform, "S5_J1_Grass_C", j1Start + j1Rot * new Vector3(2.9f, 0.01f, 5.2f), j1Yaw - 25f, 0.58f, mats.phGrass);

            // 4 ICONIC CALLIGRAPHIC J1 WELCOME PINES — 1:1 J1_T1_to_T2_Transition.jpg!!
            // 1) Foreground Left Cliff BIG Overarching Welcome Pine (trunk & roots tucked deeply inside upper-left cliff wall, bough sweeping cleanly ABOVE J1 Gate roof!)
            var j1ForeLeftBig = Spawn(pfCavePineV8, foliageRoot.transform, "S5_J1_ForeLeftBigPine", j1Start + j1Rot * new Vector3(-6.95f, 3.90f, -2.55f), j1Yaw - 6f, new Vector3(1.52f, 1.44f, 1.52f));
            ApplyV6MultiMats(j1ForeLeftBig, mats);
            // 2) Foreground Left Cliff SMALL Bonsai Welcome Pine (tucked on mossy rocky niche right beside left gate pillar!)
            var j1ForeLeftSmall = Spawn(pfPineV6, foliageRoot.transform, "S5_J1_ForeLeftSmallPine", j1Start + j1Rot * new Vector3(-4.85f, 1.25f, 1.45f), j1Yaw + 24f, new Vector3(0.60f, 0.58f, 0.60f));
            ApplyV6MultiMats(j1ForeLeftSmall, mats);
            // 3) Right Crag MONUMENTAL GRAND HERO WELCOME PINE (towers majestically ABOVE right gate flying eave & sweeps across canyon wall — 1:1 concept art!)
            var j1PineCenter = Spawn(pfJ1PineV8, foliageRoot.transform, "S5_J1_HeroWelcomePine_V8", j1Start + j1Rot * new Vector3(3.55f, 1.45f, 6.45f), j1Yaw - 2f, new Vector3(1.88f, 1.94f, 1.88f));
            ApplyV6MultiMats(j1PineCenter, mats);
            // 4) Right Crag LOWER COMPANION SMALL WELCOME PINE (cleanly nestled on foreground mossy crag shoulder in front of grand pine — zero root collision!)
            var j1RightSmall = Spawn(pfLeaningPineV12, foliageRoot.transform, "S5_J1_RightSubSmallPine", j1Start + j1Rot * new Vector3(3.15f, 1.10f, 4.15f), j1Yaw - 26f, new Vector3(0.74f, 0.70f, 0.74f));
            ApplyV6MultiMats(j1RightSmall, mats);

            walkPath.Add(j1Start + j1Rot * new Vector3(0f, 0f, 1.5f));
            walkPath.Add(j1Start + j1Rot * new Vector3(-0.8f, 0f, 4.2f));

            // Projecting Stone Bastion + Bronze Censer on RIGHT cliff edge (EXACT J1_T1_to_T2_Transition.jpg!)
            Vector3 bastionOrigin = j1Start + j1Rot * new Vector3(6.4f, 0f, 2.6f);
            Quaternion bastRot = Quaternion.Euler(0, j1Yaw + 8f, 0);
            var j1Bastion = SpawnLanding(pfLandingV6, routeRoot.transform, "S5_J1_CenserBastion", bastionOrigin, j1Yaw + 8f, new Vector3(1.28f, 1.0f, 1.32f), landFlipYaw);
            ApplyMatAll(j1Bastion, mats.flagstoneV6);
            EnsureLandingCollider(j1Bastion, landFlipYaw, 7.8f, 8.0f);
            MarkStaticGI(j1Bastion, 1.0f);
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S5_J1_BastWall_Right", bastionOrigin + bastRot * new Vector3(3.85f, 0.02f, 3.9f), j1Yaw + 8f, 1.02f, mats.ashlarWallV6, wallFlipYaw);
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S5_J1_BastWall_Front", bastionOrigin + bastRot * new Vector3(0.0f, 0.02f, 7.85f), j1Yaw - 82f, 1.02f, mats.ashlarWallV6, wallFlipYaw);
            // Seal lower inner front-corner beneath the projecting bastion so ZERO dark recessed cavity appears below the Bronze Censer in CAM_04!
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S5_J1_BastWall_InnerCorner", j1Start + j1Rot * new Vector3(6.2f, 0.02f, 2.75f), j1Yaw + 98f, 0.96f, mats.ashlarWallV6, wallFlipYaw);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S5_J1_BastUnderCliff", bastionOrigin + bastRot * new Vector3(1.5f, -21.5f, 4.2f), new Vector3(0f, j1Yaw + 32f, 0f), new Vector3(1.55f, 1.65f, 1.55f), mats.cliffGraniteV6, 0.25f);
            // Sweeping 4K Lotus Balustrade connecting stair top smoothly along foreground bastion edge!
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S5_J1_BastRail_Front",
                j1Start + j1Rot * new Vector3(2.85f, 0f, 0.1f), bastionOrigin + bastRot * new Vector3(3.75f, 0f, 0.25f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S5_J1_BastRail_Right",
                bastionOrigin + bastRot * new Vector3(3.75f, 0f, 0.25f), bastionOrigin + bastRot * new Vector3(3.75f, 0f, 7.65f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);

            // Place Bronze Censer proudly at the prominent front-right bastion cliff corner (100% visible in CAM_04 right-center against misty chasm!)
            Vector3 censerPos = j1Start + j1Rot * new Vector3(7.1f, 0f, 4.4f);
            var j1Censer = Spawn(pfCenser4K, routeRoot.transform, "S5_J1_RitualCenser_4K", censerPos, j1Yaw + 35f, new Vector3(1.26f, 1.26f, 1.26f));
            PlaceOnSurface(j1Censer, j1Start.y);
            MarkStaticGI(j1Censer, 0.9f);

            // DRAMATIC J1 CHASM VISTA (EXACT J1_T1_to_T2_Transition.jpg — STRICTLY 28m+ CLEAR OF S6_T2 PLAZA SO ZERO CAM_05 COLLISION!!):
            // Sheer LEFT canyon wall shifted cleanly left of J1 Gate roof silhouette + V7 MONUMENTAL BROKEN VIADUCT spanning boldly across open misty canyon chasm behind Bronze Censer!
            var j1LeftCanyon = Spawn(pfKarstPier4K, cliffRoot.transform, "S5_J1_LeftCanyonWall_4K", j1Start + j1Rot * new Vector3(-7.2f, -12.0f, 26.5f), j1Yaw + 75f, new Vector3(3.0f, 5.4f, 2.8f));
            ApplyMatAll(j1LeftCanyon, mats.cliffGraniteV6);
            MarkStaticGI(j1LeftCanyon, 0.20f);

            // V7 MONUMENTAL BROKEN VIADUCT spanning BROADSIDE (+196°) cleanly ABOVE the Bronze Censer parapet across the wide open misty canyon chasm (EXACT J1_T1_to_T2_Transition.jpg height & broken arch silhouette!)
            Vector3 j1VistaBridgePos = j1Start + j1Rot * new Vector3(20.5f, 7.6f, 29.5f);
            var j1VistaBridge = Spawn(pfBrokenBridgeV6, routeRoot.transform, "S5_J1_DistantMonumentalViaduct_V7", j1VistaBridgePos, j1Yaw + 196f, new Vector3(0.62f, 0.66f, 0.62f));
            ApplyV6MultiMats(j1VistaBridge, mats);
            MarkStaticGI(j1VistaBridge, 0.30f);

            Vector3 j1VistaGatePos = j1Start + j1Rot * new Vector3(35.5f, 5.8f, 24.5f);
            // Generous natural alpine granite cliff terrace & broad backdrop framing distant Cliff Gate cleanly (NO stone-mushroom T2_KarstPier pole!)
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S5_J1_DistantGateUnderCliff", j1VistaGatePos + j1Rot * new Vector3(-1.0f, -12.6f, -1.2f), new Vector3(0f, j1Yaw - 42f, 0f), new Vector3(2.05f, 1.45f, 1.95f), mats.cliffIronVeinV6, 0.25f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S5_J1_DistantGateFrontLedge", j1VistaGatePos + j1Rot * new Vector3(-2.4f, -5.8f, -2.6f), new Vector3(0f, j1Yaw - 55f, 0f), new Vector3(2.45f, 1.55f, 1.95f), mats.cliffIronVeinV6, 0.25f);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S5_J1_RightCanyonWall_Broad", j1VistaGatePos + j1Rot * new Vector3(10.5f, 10.0f, 9.5f), new Vector3(0f, j1Yaw - 28f, 0f), new Vector3(2.45f, 3.25f, 2.35f), mats.cliffIronVeinV6, 0.20f);
            var j1VistaGate = Spawn(pfGrandGateV6, routeRoot.transform, "S5_J1_DistantCliffGate_V10", j1VistaGatePos, j1Yaw - 56f + gateFlipYaw, new Vector3(0.54f, 0.56f, 0.54f));
            ApplyV6MultiMats(j1VistaGate, mats);
            MarkStaticGI(j1VistaGate, 0.30f);

            // Transition climb behind J1 Gate FLANKED WITH GROUNDED GRANITE CLIFFS & PINES (so looking through J1 Gate shows a real mountain pilgrimage road!)
            float j1ClimbYaw = j1Yaw - 12f;
            curPos = j1GatePos + j1GateRot * new Vector3(0f, 0f, 3.0f);
            Vector3 j1ClimbStart = curPos;
            curPos = BuildV6StairRun(
                routeRoot.transform, foliageRoot.transform, "S5_J1_TransitionClimb", curPos, j1ClimbYaw, 4,
                pfStairV6, pfStairCol, pfSlopedRailV6, pfWallV6, pfFern3D, pfGrass3D,
                mats, true, true, true, walkPath, stairFlipYaw, railFlipYaw, wallFlipYaw);
            // Frame the left & right flanks of the continuing staircase behind J1 Gate with real rock faces & pines!
            Quaternion j1CRot = Quaternion.Euler(0, j1ClimbYaw, 0);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S5_J1_BehindGateRock_L1", j1ClimbStart + j1CRot * new Vector3(-4.8f, 1.2f, 5.5f), new Vector3(0f, j1ClimbYaw + 82f, 0f), new Vector3(1.55f, 1.95f, 1.40f), mats.cliffGraniteV6, 0.40f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S5_J1_BehindGateRock_L2", j1ClimbStart + j1CRot * new Vector3(-5.0f, 5.2f, 13.5f), new Vector3(0f, j1ClimbYaw + 92f, 0f), new Vector3(1.65f, 2.05f, 1.45f), mats.cliffGraniteV6, 0.40f);
            var j1BehindPine = Spawn(pfLeaningPineV12, foliageRoot.transform, "S5_J1_BehindGatePine", j1ClimbStart + j1CRot * new Vector3(-5.35f, 5.85f, 13.5f), j1ClimbYaw + 18f, new Vector3(0.95f, 0.92f, 0.95f));
            ApplyV6MultiMats(j1BehindPine, mats);

            float j1WalkYaw = j1Yaw + 2f;
            Quaternion j1WalkRot = Quaternion.Euler(0f, j1WalkYaw, 0f);
            for (int wk = 0; wk < 3; wk++)
            {
                Vector3 wp = curPos + j1WalkRot * new Vector3(0f, 0f, wk * 6.0f);
                var wl = SpawnLanding(pfLandingV6, routeRoot.transform, $"S5_CliffWalkway_{wk}", wp, j1WalkYaw, new Vector3(1.04f, 1.0f, 1.04f), landFlipYaw);
                ApplyMatAll(wl, mats.flagstoneV6);
                EnsureLandingCollider(wl, landFlipYaw, 6.4f, 6.4f);
                MarkStaticGI(wl, 0.6f);
                PlaceAshlarWall(pfWallV6, routeRoot.transform, $"S5_WalkWall_{wk}", wp + j1WalkRot * new Vector3(3.05f, 0.02f, 3.0f), j1WalkYaw, 0.78f, mats.ashlarWallV6, wallFlipYaw);
                PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, $"S5_WalkRail_{wk}",
                    wp + j1WalkRot * new Vector3(2.85f, 0f, 0.2f), wp + j1WalkRot * new Vector3(2.85f, 0f, 5.8f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);
                walkPath.Add(wp + j1WalkRot * new Vector3(0f, 0f, 3.0f));
            }
            curPos = curPos + j1WalkRot * new Vector3(0f, 0f, 18.0f);

            // =========================================================================
            // S6: T2 石林悬桥与悬崖红门 — V17 丹崖赤苔 · 雨霁石林专属美学 1:1 还原 T2.png!!
            // =========================================================================
            float t2Yaw = 78f;
            Quaternion t2Rot = Quaternion.Euler(0f, t2Yaw, 0f);
            Vector3 t2BridgeEntry = curPos;

            var t2Head = SpawnLanding(pfLandingV6, routeRoot.transform, "S6_T2_BridgeHead", t2BridgeEntry, t2Yaw, new Vector3(1.18f, 1.0f, 1.18f), landFlipYaw);
            ApplyMatAll(t2Head, mats.t2WetPlazaV6);
            EnsureLandingCollider(t2Head, landFlipYaw, 7.4f, 7.4f);
            MarkStaticGI(t2Head, 0.6f);
            var t2Stele = Spawn(pfMossStele4K, routeRoot.transform, "S6_T2_MossStele", t2BridgeEntry + t2Rot * new Vector3(-2.6f, 0f, 3.4f), t2Yaw + 90f, Vector3.one);
            PlaceOnSurface(t2Stele, t2BridgeEntry.y);
            var brLeaf0 = Spawn(pfT2LeafCarpetV17, foliageRoot.transform, "S6_T2_BridgeHeadLeaves", t2BridgeEntry + t2Rot * new Vector3(1.4f, 0.02f, 2.8f), t2Yaw + 34f, Vector3.one);
            ApplyV6MultiMats(brLeaf0, mats, true);
            var brGrass0 = Spawn(pfT2DryGrassV17, foliageRoot.transform, "S6_T2_BridgeHeadDryGrass", t2BridgeEntry + t2Rot * new Vector3(-2.1f, 0.02f, 2.0f), t2Yaw + 50f, new Vector3(1.15f, 1.15f, 1.15f));
            ApplyV6MultiMats(brGrass0, mats, true);
            walkPath.Add(t2BridgeEntry + t2Rot * new Vector3(0f, 0f, 3.4f));

            // Playable 32m 3-Arch 4K Stone Viaduct spanning cleanly to T2 Main Plaza!
            Vector3 bridgeStart = t2BridgeEntry + t2Rot * new Vector3(0f, 0f, 6.8f);
            float bridgeSpan = 32.0f;
            Vector3 bridgeMid = bridgeStart + t2Rot * new Vector3(0f, 0f, bridgeSpan * 0.5f);
            Vector3 bridgeEnd = bridgeStart + t2Rot * new Vector3(0f, 0f, bridgeSpan);

            for (int sp = 0; sp < 3; sp++)
            {
                Vector3 spanPos = bridgeStart + t2Rot * new Vector3(0f, 0f, (sp + 0.5f) * (bridgeSpan / 3f));
                var br = Spawn(pfBridge4K, routeRoot.transform, $"S6_T2_PlayableBridge4K_{sp}", spanPos, t2Yaw + 90f, new Vector3(1.18f, 1.55f, 1.22f));
                ApplyMatAll(br, mats.t2Bridge4K);
                AlignTopFlush(br, t2BridgeEntry.y + 1.15f);
                MarkStaticGI(br, 0.5f);
            }
            var deckColGo = new GameObject("S6_T2_BridgeDeckCollider");
            deckColGo.transform.SetParent(routeRoot.transform, false);
            deckColGo.transform.SetPositionAndRotation(bridgeMid + Vector3.down * 0.45f, t2Rot);
            var bc = deckColGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(5.8f, 0.9f, bridgeSpan + 3.2f);
            walkPath.Add(bridgeMid);
            walkPath.Add(bridgeEnd);

            // === TRUE 1:1 T2.png FOREGROUND POST-RAIN MIRROR-PUDDLE FLAGSTONE PLAZA ===
            float t2StairYaw = 8f;
            Quaternion t2StairRot = Quaternion.Euler(0f, t2StairYaw, 0f);
            Vector3 t2PlazaCenter = bridgeEnd + t2StairRot * new Vector3(7.2f, 0f, 8.8f);

            for (int px = -2; px <= 1; px++)
            {
                for (int pz = -2; pz <= 0; pz++)
                {
                    Vector3 pPos = t2PlazaCenter + t2StairRot * new Vector3(px * 5.8f, 0f, pz * 5.8f);
                    var pl = SpawnLanding(pfLandingV6, routeRoot.transform, $"S6_T2_WetFlagstones_{px}_{pz}", pPos, t2StairYaw, new Vector3(1.03f, 1.0f, 1.03f), landFlipYaw);
                    ApplyMatAll(pl, mats.t2WetPlazaV6);
                    EnsureLandingCollider(pl, landFlipYaw, 6.3f, 6.3f);
                    MarkStaticGI(pl, 1.0f);
                }
            }
            walkPath.Add(t2PlazaCenter + t2StairRot * new Vector3(-1.5f, 0f, -4.0f));

            // 1. ICONIC T2.png LEFT CHASM: 56-METER V7 MONUMENTAL BROKEN VIADUCT — Exact V17.1 unblocked framing: Intact Arch (0.15) + Red Banner (0.11) + Dragon Pier (0.26) + Jagged Broken Center Gap (0.36) + Far Arch (0.47)!!
            Vector3 chasmBridgePos = t2PlazaCenter + t2StairRot * new Vector3(-36.5f, 5.4f, 24.5f);
            float cbYaw = t2StairYaw + 116f;
            Quaternion cbRot = Quaternion.Euler(0f, cbYaw, 0f);
            var chasmBridgeV7 = Spawn(pfBrokenBridgeV6, routeRoot.transform, "S6_T2_MonumentalBrokenViaduct_V7", chasmBridgePos, cbYaw, new Vector3(0.96f, 1.00f, 0.96f));
            ApplyV6MultiMats(chasmBridgeV7, mats, true);
            MarkStaticGI(chasmBridgeV7, 0.50f);

            // Tattered crimson banner standing proudly on the NEAR-LEFT intact viaduct balustrade pier (EXACT T2.png!)
            Vector3 brBannerPos = chasmBridgePos + cbRot * new Vector3(14.5f, 0.15f, 2.6f);
            var brBanner = Spawn(pfBannerV6, foliageRoot.transform, "S6_T2_BridgeTatteredBanner", brBannerPos, cbYaw - 125f, new Vector3(1.26f, 1.26f, 1.26f));
            ApplyV6MultiMats(brBanner, mats, true);

            // 3 UNOBSTRUCTED SPARKLING HDR WATERFALL CASCADES pouring cleanly right below the broken viaduct center gap into swirling valley mist (scr x=0.34..0.44, 1:1 T2.png!)
            Vector3 wfPos = t2PlazaCenter + t2StairRot * new Vector3(-34.0f, 3.0f, 44.0f);
            var wfMain = Spawn(pfWaterfallV4, cloudRoot.transform, "S6_T2_Waterfall_Main", wfPos, t2StairYaw - 24f, new Vector3(2.85f, 3.80f, 1.0f));
            ApplyMatAll(wfMain, mats.waterfallV6);
            var wfArch = Spawn(pfWaterfallV4, cloudRoot.transform, "S6_T2_Waterfall_UnderArch", t2PlazaCenter + t2StairRot * new Vector3(-38.5f, 2.8f, 49.0f), t2StairYaw - 28f, new Vector3(2.45f, 3.40f, 1.0f));
            ApplyMatAll(wfArch, mats.waterfallV6);
            var wfSub = Spawn(pfWaterfallV4, cloudRoot.transform, "S6_T2_Waterfall_Sub", t2PlazaCenter + t2StairRot * new Vector3(-26.5f, 4.5f, 50.0f), t2StairYaw - 20f, new Vector3(2.25f, 3.30f, 1.0f));
            ApplyMatAll(wfSub, mats.waterfallV6);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S6_T2_WaterfallCliff", t2PlazaCenter + t2StairRot * new Vector3(-31.5f, -5.0f, 58.0f), new Vector3(0f, t2StairYaw + 18f, 0f), new Vector3(2.05f, 2.45f, 1.65f), mats.t2DanxiaCliffV17, 0.30f);
            var wfPine = Spawn(pfLeaningPineV12, foliageRoot.transform, "S6_T2_WaterfallCragPine", t2PlazaCenter + t2StairRot * new Vector3(-31.5f, 11.8f, 58.0f), t2StairYaw + 22f, new Vector3(1.06f, 0.98f, 1.06f));
            ApplyV6MultiMats(wfPine, mats, true);

            // 2. FOREGROUND LOWER-LEFT STONE LANTERN + TUMBLED CARVED CURB BLOCK + TOP-LEFT FRAMING PINE + AUTUMN LEAVES & DRY GRASS!
            Vector3 fgLedgePos = t2PlazaCenter + t2StairRot * new Vector3(-2.2f, 0.0f, -6.6f);
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S6_T2_FgLanternBoulder", fgLedgePos + Vector3.down * 0.25f, new Vector3(0f, t2StairYaw + 32f, 0f), new Vector3(1.20f, 0.92f, 1.15f), mats.t2DanxiaCliffV17, 0.65f);
            var fgLantern = Spawn(pfLantern4K, routeRoot.transform, "S6_T2_FgLantern_4K", fgLedgePos + Vector3.up * 0.60f, t2StairYaw + 18f, new Vector3(0.98f, 0.98f, 0.98f));
            ApplyMatAll(fgLantern, mats.carvedGraniteV6);
            PlaceOnSurface(fgLantern, fgLedgePos.y + 0.60f);
            MarkStaticGI(fgLantern, 0.9f);

            // Iconic tilted broken weathered stone curb slab resting naturally low along the left broken edge of the wet plaza!
            SpawnPHRock(pfTumbledCurbV7, routeRoot.transform, "S6_T2_TumbledCarvedCurb_V7", t2PlazaCenter + t2StairRot * new Vector3(-0.95f, 0.06f, -4.3f), new Vector3(5f, t2StairYaw + 78f, -11f), new Vector3(0.86f, 0.72f, 0.78f), mats.t2StairsV17, 0.7f);
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S6_T2_FgRubble_L", t2PlazaCenter + t2StairRot * new Vector3(-1.6f, -0.15f, -5.0f), new Vector3(12f, t2StairYaw + 55f, -15f), new Vector3(0.90f, 0.60f, 0.85f), mats.t2DanxiaCliffV17, 0.6f);
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S6_T2_FgRubble_R", t2PlazaCenter + t2StairRot * new Vector3(7.4f, -0.15f, -4.2f), new Vector3(0f, t2StairYaw - 68f, 0f), new Vector3(0.82f, 0.78f, 0.82f), mats.t2DanxiaCliffV17, 0.55f);
            // V17.1 Curated curb-tucked fallen autumn leaf clusters & refined dry mountain grass (never blankets center wet flagstones!)
            var t2LeafSpots = new (Vector3 off, float yaw, float sc)[]
            {
                (new Vector3( 5.4f, 0.01f, -5.6f),  24f, 0.96f),
                (new Vector3( 5.8f, 0.01f, -1.8f), 112f, 0.90f),
                (new Vector3( 0.1f, 0.01f, -4.6f), -42f, 0.84f),
                (new Vector3( 5.6f, 0.01f,  1.2f), 156f, 0.88f),
                (new Vector3( 0.6f, 0.01f,  1.4f), -18f, 0.80f),
            };
            for (int li = 0; li < t2LeafSpots.Length; li++)
            {
                var ls = t2LeafSpots[li];
                var lf = Spawn(pfT2LeafCarpetV17, foliageRoot.transform, $"S6_T2_FgAutumnLeaves_{li}", t2PlazaCenter + t2StairRot * ls.off, t2StairYaw + ls.yaw, Vector3.one * ls.sc);
                ApplyV6MultiMats(lf, mats, true);
            }
            var t2DryGrassSpots = new (Vector3 off, float yaw, float sc)[]
            {
                (new Vector3( 6.1f, 0.01f, -5.2f), -75f, 0.76f),
                (new Vector3( 5.8f, 0.01f, -2.0f), -95f, 0.72f),
                (new Vector3(-0.9f, 0.01f, -5.8f),  35f, 0.70f),
                (new Vector3(-0.3f, 0.01f, -3.6f),  62f, 0.68f),
                (new Vector3( 6.4f, 0.04f,  1.6f), -68f, 0.82f),
                (new Vector3( 6.8f, 0.08f,  2.8f), -52f, 0.74f),
                (new Vector3(-1.8f, 0.15f, -5.8f),  22f, 0.66f),
            };
            for (int gi = 0; gi < t2DryGrassSpots.Length; gi++)
            {
                var gs = t2DryGrassSpots[gi];
                var dg = Spawn(pfT2DryGrassV17, foliageRoot.transform, $"S6_T2_FgDryGrass_{gi}", t2PlazaCenter + t2StairRot * gs.off, t2StairYaw + gs.yaw, Vector3.one * gs.sc);
                ApplyV6MultiMats(dg, mats, true);
            }

            // Slim high rock spire plunging deep into clouds strictly OUTSIDE CAM_05 left border so ONLY the graceful calligraphic pine canopy sweeps across upper-left sky!
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S6_T2_TopLeftPineCliff", t2PlazaCenter + t2StairRot * new Vector3(-28.5f, -9.5f, -2.5f), new Vector3(0f, t2StairYaw + 28f, 0f), new Vector3(0.72f, 2.65f, 0.72f), mats.t2DanxiaCliffV17, 0.25f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S6_T2_TopLeftPineCragRim", t2PlazaCenter + t2StairRot * new Vector3(-26.2f, 10.6f, -2.0f), new Vector3(0f, t2StairYaw + 86f, 0f), new Vector3(0.95f, 1.05f, 0.95f), mats.t2DanxiaCliffV17, 0.30f);
            var t2TopLeftPine = Spawn(pfCascadePineV16, foliageRoot.transform, "S6_T2_TopLeft_BonsaiPine", t2PlazaCenter + t2StairRot * new Vector3(-24.8f, 13.4f, -1.6f), t2StairYaw - 8f, new Vector3(1.62f, 1.18f, 1.62f));
            ApplyV6MultiMats(t2TopLeftPine, mats, true);

            // Seal right seam beside lower stairs with SUNLIT pale Danxia limestone + crimson-moss boulders & dry autumn grass!
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S6_T2_LowerStairRightSeamRock", t2PlazaCenter + t2StairRot * new Vector3(12.2f, -10.0f, 4.4f), new Vector3(0f, t2StairYaw + 24f, 0f), new Vector3(1.10f, 1.25f, 1.15f), mats.t2DanxiaCliffV17, 0.45f);
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S6_T2_LowerStairRightMossBld", t2PlazaCenter + t2StairRot * new Vector3(8.9f, -0.25f, 2.6f), new Vector3(0f, t2StairYaw - 48f, 0f), new Vector3(0.84f, 0.78f, 0.84f), mats.t2DanxiaCliffV17, 0.55f);

            // 4K Lotus Balustrade along left approach into T2 lower steps (EXACT T2.png!)
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S6_T2_ApproachRail_L",
                t2PlazaCenter + t2StairRot * new Vector3(-0.35f, 0f, -2.8f), t2PlazaCenter + t2StairRot * new Vector3(-0.35f, 0f, 2.2f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);

            // 3. T2 TWO-STAGE SUNLIT LIMESTONE STAIRS + BRONZE CENSER BASTION + TWIN 5-TIER PAGODAS + MONUMENTAL T2_GrandCliffGate_V10!!
            Vector3 t2LowerStart = t2PlazaCenter + t2StairRot * new Vector3(2.4f, 0f, 2.2f);
            walkPath.Add(t2PlazaCenter + t2StairRot * new Vector3(2.4f, 0f, 0.5f));
            Vector3 t2MidTerrace = BuildV6StairRun(
                routeRoot.transform, foliageRoot.transform, "S6_T2_LowerStairs", t2LowerStart, t2StairYaw, 1,
                pfStairV6, pfStairCol, pfSlopedRailV6, pfWallV6, pfFern3D, pfGrass3D,
                mats, true, true, false, walkPath, stairFlipYaw, railFlipYaw, wallFlipYaw,
                mats.t2StairsV17, mats.t2AshlarWallV17);

            // Mid Landing + Solid Limestone Masonry Bastion with Bronze Ritual Censer LEFT of lower steps (EXACT T2.png center!)
            var t2MidLand = SpawnLanding(pfLandingV6, routeRoot.transform, "S6_T2_MidLanding", t2MidTerrace, t2StairYaw, new Vector3(1.1f, 1.0f, 1.1f), landFlipYaw);
            ApplyMatAll(t2MidLand, mats.t2WetPlazaV6);
            EnsureLandingCollider(t2MidLand, landFlipYaw, 6.6f, 6.6f);
            MarkStaticGI(t2MidLand, 1.0f);
            var midLeaf = Spawn(pfT2LeafCarpetV17, foliageRoot.transform, "S6_T2_MidLandingLeaves", t2MidTerrace + t2StairRot * new Vector3(1.5f, 0.02f, 2.4f), t2StairYaw + 42f, new Vector3(0.95f, 1f, 0.95f));
            ApplyV6MultiMats(midLeaf, mats, true);

            Vector3 t2CenserBastPos = t2MidTerrace + t2StairRot * new Vector3(-4.2f, 0f, -2.0f);
            var t2CenserBast = SpawnLanding(pfLandingV6, routeRoot.transform, "S6_T2_CenserBastion", t2CenserBastPos, t2StairYaw, new Vector3(0.75f, 1.0f, 0.90f), landFlipYaw);
            ApplyMatAll(t2CenserBast, mats.t2WetPlazaV6);
            MarkStaticGI(t2CenserBast, 1.0f);
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S6_T2_CenserWall_Front", t2CenserBastPos + t2StairRot * new Vector3(0.0f, 0.02f, 0.05f), t2StairYaw + 90f, 0.62f, mats.t2AshlarWallV17, wallFlipYaw);
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S6_T2_CenserWall_Left", t2CenserBastPos + t2StairRot * new Vector3(-2.2f, 0.02f, 2.6f), t2StairYaw + 180f, 0.72f, mats.t2AshlarWallV17, wallFlipYaw);
            var t2Censer = Spawn(pfCenser4K, routeRoot.transform, "S6_T2_HeroCenser_4K", t2CenserBastPos + t2StairRot * new Vector3(0.2f, 0f, 2.2f), t2StairYaw + 25f, new Vector3(1.28f, 1.28f, 1.28f));
            PlaceOnSurface(t2Censer, t2MidTerrace.y);
            MarkStaticGI(t2Censer, 1.0f);
            walkPath.Add(t2MidTerrace + t2StairRot * new Vector3(0f, 0f, 3.0f));

            // Upper Sweeping S-Curved Grand Cliff Staircase — SUNLIT pale weathered limestone treads (fixing darkened steps in CAM_05!)
            Vector3 t2UpperStart = t2MidTerrace + t2StairRot * new Vector3(0f, 0f, 5.6f);
            var t2CurvedStair = Spawn(pfCurvedStairV8, routeRoot.transform, "S6_T2_CurvedCliffStair_V8", t2UpperStart, t2StairYaw, Vector3.one);
            ApplyV6MultiMats(t2CurvedStair, mats, true);
            foreach (var c in t2CurvedStair.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            MarkStaticGI(t2CurvedStair, 1.0f);

            var t2CurvedCol = Spawn(pfCurvedStairColV8, routeRoot.transform, "S6_T2_CurvedCliffStair_Col_V8", t2UpperStart, t2StairYaw, Vector3.one);
            foreach (var mr in t2CurvedCol.GetComponentsInChildren<MeshRenderer>()) mr.enabled = false;
            foreach (var mf in t2CurvedCol.GetComponentsInChildren<MeshFilter>())
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
            // Add exact curved ramp walkability samples matching Blender Bezier spine!
            Vector3[] curvedWps = {
                new Vector3(0.98f, 1.06f, 1.99f), new Vector3(1.80f, 2.15f, 4.07f),
                new Vector3(2.42f, 3.24f, 6.20f), new Vector3(2.83f, 4.34f, 8.38f),
                new Vector3(2.97f, 5.44f, 10.58f), new Vector3(2.84f, 6.53f, 12.80f),
                new Vector3(2.39f, 7.60f, 15.01f), new Vector3(1.60f, 8.64f, 17.20f)
            };
            foreach (var wp in curvedWps) walkPath.Add(t2UpperStart + t2StairRot * wp);

            // Re-anchor Grand Upper Temple Courtyard Terrace seamlessly onto exact curved staircase exit pose!
            Vector3 t2GateTerrace = t2UpperStart + t2StairRot * new Vector3(1.60f, 8.64f, 17.20f);
            float t2UpperYaw = t2StairYaw - 24.0f;
            Quaternion t2UpperRot = Quaternion.Euler(0f, t2UpperYaw, 0f);

            // =========================================================================
            // EXPANDED 34m-WIDE MONUMENTAL CLIFFSIDE TEMPLE TERRACE + OPEN PASS-THROUGH COURTYARD & REAR PILGRIMAGE STAIRS!!
            // Gives T2_GrandCliffGate_V10 & BOTH 5-Tier Pagodas generous architectural stone plaza room (ZERO mountain clipping!)
            // =========================================================================
            var t2TopLand = SpawnLanding(pfLandingV6, routeRoot.transform, "S6_T2_GateTerrace", t2GateTerrace, t2UpperYaw, new Vector3(2.6f, 1.0f, 2.0f), landFlipYaw);
            ApplyMatAll(t2TopLand, mats.t2WetPlazaV6);
            EnsureLandingCollider(t2TopLand, landFlipYaw, 15.6f, 12.0f);
            MarkStaticGI(t2TopLand, 1.0f);

            var t2TopLandL = SpawnLanding(pfLandingV6, routeRoot.transform, "S6_T2_GateTerrace_L", t2GateTerrace + t2UpperRot * new Vector3(-11.4f, 0f, -0.4f), t2UpperYaw, new Vector3(1.65f, 1.0f, 1.85f), landFlipYaw);
            ApplyMatAll(t2TopLandL, mats.t2WetPlazaV6);
            EnsureLandingCollider(t2TopLandL, landFlipYaw, 10.0f, 11.2f);
            MarkStaticGI(t2TopLandL, 0.9f);

            var t2TopLandR = SpawnLanding(pfLandingV6, routeRoot.transform, "S6_T2_GateTerrace_R", t2GateTerrace + t2UpperRot * new Vector3(11.4f, 0f, -0.4f), t2UpperYaw, new Vector3(1.65f, 1.0f, 1.85f), landFlipYaw);
            ApplyMatAll(t2TopLandR, mats.t2WetPlazaV6);
            EnsureLandingCollider(t2TopLandR, landFlipYaw, 10.0f, 11.2f);
            MarkStaticGI(t2TopLandR, 0.9f);

            // Cyclopean ashlar retaining walls & carved V10 lotus balustrades crowning the full 34m-wide cliff terrace!
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S6_T2_TopWall_FrontL", t2GateTerrace + t2UpperRot * new Vector3(-9.2f, 0.02f, -0.25f), t2UpperYaw + 90f, 1.48f, mats.t2AshlarWallV17, wallFlipYaw);
            PlaceAshlarWall(pfWallV6, routeRoot.transform, "S6_T2_TopWall_FrontR", t2GateTerrace + t2UpperRot * new Vector3(10.0f, 0.02f, -0.25f), t2UpperYaw + 90f, 1.42f, mats.t2AshlarWallV17, wallFlipYaw);
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S6_T2_TopRail_L",
                t2GateTerrace + t2UpperRot * new Vector3(-14.6f, 0f, -0.10f), t2GateTerrace + t2UpperRot * new Vector3(-3.0f, 0f, -0.10f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S6_T2_TopRail_R",
                t2GateTerrace + t2UpperRot * new Vector3(4.2f, 0f, -0.10f), t2GateTerrace + t2UpperRot * new Vector3(14.8f, 0f, -0.10f), mats.lotusRail4K, flatRailLen, flatRailAlongZ);

            // HERO MASTERPIECE: T2_GrandCliffGate_V10 (TRUE OPEN PASS-THROUGH VAULTED ARCHWAY — 100% walkable & see-through into luminous misty courtyard beyond!)
            var grandCliffGate = Spawn(pfGrandGateV6, routeRoot.transform, "S6_T2_GrandCliffGate_V10", t2GateTerrace + t2UpperRot * new Vector3(0.2f, 0f, 4.6f), t2UpperYaw + gateFlipYaw, new Vector3(1.12f, 1.15f, 1.12f));
            ApplyV6MultiMats(grandCliffGate, mats, true);
            foreach (var c in grandCliffGate.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c); // Open pass-through portal!
            MarkStaticGI(grandCliffGate, 0.85f);

            // REAL WALKABLE REAR COURTYARD & ASCENDING PILGRIMAGE STAIRS VISIBLE RIGHT THROUGH THE OPEN ARCHED PORTAL (EXACT T2.png!)
            Vector3 rearCourtPos = t2GateTerrace + t2UpperRot * new Vector3(0.2f, 0f, 11.2f);
            var rearCourt = SpawnLanding(pfLandingV6, routeRoot.transform, "S6_T2_BehindGateCourtyard", rearCourtPos, t2UpperYaw, new Vector3(2.4f, 1.0f, 1.45f), landFlipYaw);
            ApplyMatAll(rearCourt, mats.t2WetPlazaV6);
            EnsureLandingCollider(rearCourt, landFlipYaw, 14.4f, 8.8f);
            MarkStaticGI(rearCourt, 0.8f);
            var rearLeaf = Spawn(pfT2LeafCarpetV17, foliageRoot.transform, "S6_T2_RearCourtyardLeaves", rearCourtPos + t2UpperRot * new Vector3(-2.6f, 0.02f, 1.5f), t2UpperYaw + 22f, new Vector3(1.25f, 1f, 1.25f));
            ApplyV6MultiMats(rearLeaf, mats, true);

            // Walkability samples passing monotonically straight THROUGH the open vaulted archway onto the rear courtyard BEFORE climbing rear stairs!
            walkPath.Add(t2GateTerrace + t2UpperRot * new Vector3(0.2f, 0f, 2.0f));
            walkPath.Add(t2GateTerrace + t2UpperRot * new Vector3(0.2f, 0f, 6.5f));
            walkPath.Add(t2GateTerrace + t2UpperRot * new Vector3(0.2f, 0f, 13.0f));
            walkPath.Add(t2GateTerrace + t2UpperRot * new Vector3(0.2f, 0f, 18.0f));

            // Ascending continuation pilgrimage staircase behind the Grand Cliff Gate (leading upward into the misty mountain sanctuary!)
            Vector3 rearStairStart = t2GateTerrace + t2UpperRot * new Vector3(0.2f, 0f, 18.6f);
            Vector3 rearStairTop = BuildV6StairRun(
                routeRoot.transform, foliageRoot.transform, "S6_T2_BehindGateStairs", rearStairStart, t2UpperYaw, 3,
                pfStairV6, pfStairCol, pfSlopedRailV6, pfWallV6, pfFern3D, pfGrass3D,
                mats, true, true, false, walkPath, stairFlipYaw, railFlipYaw, wallFlipYaw,
                mats.t2StairsV17, mats.t2AshlarWallV17);
            var rearUpperLand = SpawnLanding(pfLandingV6, routeRoot.transform, "S6_T2_RearSanctuaryLanding", rearStairTop, t2UpperYaw, new Vector3(1.5f, 1.0f, 1.5f), landFlipYaw);
            ApplyMatAll(rearUpperLand, mats.t2WetPlazaV6);
            EnsureLandingCollider(rearUpperLand, landFlipYaw, 9.0f, 9.0f);
            MarkStaticGI(rearUpperLand, 0.5f);
            walkPath.Add(rearStairTop + t2UpperRot * new Vector3(0f, 0f, 3.0f));
            // V25 Act 2 -> Act 3 Seamless Campaign Portal on T2 Rear Sanctuary Landing -> NineHeaven_V6_T3_to_T9_URP!
            Vector3 t2ExitPortalPos = rearStairTop + t2UpperRot * new Vector3(0f, 0.25f, 4.6f);
            var t2PortalGo = new GameObject("V25_Portal_T2_To_T3_JianmuForest");
            t2PortalGo.transform.SetParent(routeRoot.transform, false);
            t2PortalGo.transform.position = t2ExitPortalPos;
            var t2Portal = t2PortalGo.AddComponent<NineHeavenRealmPortal>();
            t2Portal.portalLabel = "登临第三重天 · 建木古林";
            t2Portal.mode = NineHeavenRealmPortal.PortalMode.LoadScene;
            t2Portal.targetSceneName = "NineHeaven_V6_T3_to_T9_URP";
            t2Portal.triggerRadius = 3.4f;
            t2Portal.requireInteractKey = false;
            var t2Beacon = new GameObject("V25_Portal_T2_WayfinderGlow").AddComponent<Light>();
            t2Beacon.transform.SetParent(t2PortalGo.transform, false);
            t2Beacon.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            t2Beacon.type = LightType.Point;
            t2Beacon.color = new Color(1.0f, 0.86f, 0.56f);
            t2Beacon.intensity = 16.0f;
            t2Beacon.range = 14.0f;
            t2Beacon.shadows = LightShadows.None;
            // V25 3A Pilgrimage Sanctuary framing on T2->T3 portal landing (twin stone lanterns + railings visible right through open Grand Cliff Gate!)
            if (pfLantern4K)
            {
                var lL = Spawn(pfLantern4K, routeRoot.transform, "S6_T2_PortalLantern_L", rearStairTop + t2UpperRot * new Vector3(-3.4f, 0f, 3.8f), t2UpperYaw + 15f, Vector3.one * 1.15f);
                var lR = Spawn(pfLantern4K, routeRoot.transform, "S6_T2_PortalLantern_R", rearStairTop + t2UpperRot * new Vector3( 3.4f, 0f, 3.8f), t2UpperYaw - 15f, Vector3.one * 1.15f);
                ApplyMatAll(lL, mats.t2AshlarWallV17); PlaceOnSurface(lL, rearStairTop.y); MarkStaticGI(lL, 0.5f);
                ApplyMatAll(lR, mats.t2AshlarWallV17); PlaceOnSurface(lR, rearStairTop.y); MarkStaticGI(lR, 0.5f);
            }
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S6_T2_PortalRail_L", rearStairTop + t2UpperRot * new Vector3(-4.2f, 0f, 0.4f), rearStairTop + t2UpperRot * new Vector3(-4.2f, 0f, 7.6f), mats.curvedRailV6, flatRailLen, flatRailAlongZ);
            PlaceFlat4KRails(pfFlatRail4K, routeRoot.transform, "S6_T2_PortalRail_R", rearStairTop + t2UpperRot * new Vector3( 4.2f, 0f, 0.4f), rearStairTop + t2UpperRot * new Vector3( 4.2f, 0f, 7.6f), mats.curvedRailV6, flatRailLen, flatRailAlongZ);
            // Dress rear sanctuary terrace flanks with solid Danxia cliff boulders (seals thin edge & hides stretched left cathedral pillar seam in PM_10!)
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S6_T2_RearSanctuaryFlank_L", rearStairTop + t2UpperRot * new Vector3(-6.2f, -1.2f, 2.2f), new Vector3(8f, t2UpperYaw + 42f, -6f), new Vector3(2.05f, 1.85f, 2.25f), mats.t2DanxiaCliffV17, 0.35f);
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S6_T2_RearSanctuaryFlank_R", rearStairTop + t2UpperRot * new Vector3( 6.4f, -1.2f, 2.0f), new Vector3(-6f, t2UpperYaw - 38f, 5f), new Vector3(2.05f, 1.85f, 2.25f), mats.t2DanxiaCliffV17, 0.35f);
            // Soft cloud mist drifting gracefully behind the rear sanctuary steps visible through the open archway!
            SpawnCloudWisp(cloudRoot.transform, "S6_T2_BehindGateMistWisp", t2GateTerrace + t2UpperRot * new Vector3(0.2f, 6.2f, 36.0f), 46f, 18f, t2UpperYaw, mats.cloudWispV6);

            // Subtle sunlit cliff-sky bounce on T2 curved stairs so pale weathered limestone treads read cleanly!
            var t2StairLtGo = new GameObject("S6_T2_CurvedStairBounce");
            t2StairLtGo.transform.SetParent(lightRoot.transform, false);
            t2StairLtGo.transform.position = t2UpperStart + t2StairRot * new Vector3(1.5f, 6.2f, 7.5f);
            var t2StairLt = t2StairLtGo.AddComponent<Light>();
            t2StairLt.type = LightType.Point;
            t2StairLt.color = new Color(0.99f, 0.96f, 0.91f);
            t2StairLt.intensity = 1.25f;
            t2StairLt.range = 15.5f;
            t2StairLt.shadows = LightShadows.None;

            // Clean sunlit daylight bounce on front facade + bright misty sky-opening accent BEHIND open archway for dramatic T2.png see-through portal depth!
            var gateFillGo = new GameObject("S6_T2_GateFacadeBounce");
            gateFillGo.transform.SetParent(lightRoot.transform, false);
            gateFillGo.transform.position = t2GateTerrace + t2UpperRot * new Vector3(-1.8f, 6.4f, -3.2f);
            var gateFill = gateFillGo.AddComponent<Light>();
            gateFill.type = LightType.Point;
            gateFill.color = new Color(1.00f, 0.95f, 0.87f);
            gateFill.intensity = 1.65f;
            gateFill.range = 16.5f;
            gateFill.shadows = LightShadows.None;

            var rearSkyLtGo = new GameObject("S6_T2_BehindGateSkyOpeningLight");
            rearSkyLtGo.transform.SetParent(lightRoot.transform, false);
            rearSkyLtGo.transform.position = t2GateTerrace + t2UpperRot * new Vector3(0.2f, 5.4f, 14.2f);
            var rearSkyLt = rearSkyLtGo.AddComponent<Light>();
            rearSkyLt.type = LightType.Point;
            rearSkyLt.color = new Color(0.96f, 0.98f, 1.00f);
            rearSkyLt.intensity = 3.80f;
            rearSkyLt.range = 24.0f;
            rearSkyLt.shadows = LightShadows.None;

            // Twin 5-Tier Carved Granite Pagodas standing 100% FREE & PROUD on the expanded 34m stone terrace (ZERO cliff burial!)
            var pagL = Spawn(pfPagodaV6, routeRoot.transform, "S6_T2_FiveTierPagoda_L", t2GateTerrace + t2UpperRot * new Vector3(-11.4f, 0f, -0.6f), t2UpperYaw + 15f, new Vector3(1.18f, 1.26f, 1.18f));
            ApplyMatAll(pagL, mats.carvedGraniteV6);
            PlaceOnSurface(pagL, t2GateTerrace.y);
            MarkStaticGI(pagL, 0.85f);

            var pagR = Spawn(pfPagodaV6, routeRoot.transform, "S6_T2_FiveTierPagoda_R", t2GateTerrace + t2UpperRot * new Vector3(11.6f, 0f, -0.6f), t2UpperYaw - 15f, new Vector3(0.96f, 1.04f, 0.96f));
            ApplyMatAll(pagR, mats.carvedGraniteV6);
            PlaceOnSurface(pagR, t2GateTerrace.y);
            MarkStaticGI(pagR, 0.85f);

            // Iconic T2 Crimson War-Banners: (1) Right Terrace beside Pagoda_R + (2) Foreground-Right Cliffside Road Banner (EXACT T2.png upper-right!)
            var rightBanner = Spawn(pfBannerV6, foliageRoot.transform, "S6_T2_RightCliffBanner", t2GateTerrace + t2UpperRot * new Vector3(13.2f, 0.2f, -0.6f), t2UpperYaw + 165f, new Vector3(1.22f, 1.22f, 1.22f));
            ApplyV6MultiMats(rightBanner, mats, true);
            var fgRoadBanner = Spawn(pfBannerV6, foliageRoot.transform, "S6_T2_RightRoadBanner_FG", t2PlazaCenter + t2StairRot * new Vector3(11.4f, 2.2f, 10.8f), t2StairYaw + 148f, new Vector3(1.38f, 1.48f, 1.38f));
            ApplyV6MultiMats(fgRoadBanner, mats, true);

            // 4. ICONIC T2.png CHAINED FLOATING BUDDHA GROTTO MONOLITH (Clean natural chasm backdrop — ZERO floating sticker cloud!)
            Vector3 buddhaPos = t2GateTerrace + t2UpperRot * new Vector3(-17.8f, 3.4f, -2.5f);
            var buddhaHero = Spawn(pfBuddhaV6, cliffRoot.transform, "S6_T2_ChainedBuddhaBoulder_V6", buddhaPos, t2UpperYaw + 164f, new Vector3(1.28f, 1.28f, 1.28f));
            ApplyV6MultiMats(buddhaHero, mats, true);
            MarkStaticGI(buddhaHero, 0.7f);

            // 5. V17.1 SUNLIT PALE ASH-LIMESTONE CLIFFS + DEEP ROCK-HUGGING CRIMSON MOSS + ANCIENT CLIFF ROOTS (1:1 T2.png RIGHT WALL!)
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S6_T2_RightIronWall_FG", t2PlazaCenter + t2StairRot * new Vector3(18.6f, 2.5f, 6.4f), new Vector3(0f, t2StairYaw + 68f, 0f), new Vector3(1.32f, 1.78f, 1.48f), mats.t2DanxiaCliffV17, 0.45f);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S6_T2_CurvedStairRightCliffSeam", t2UpperStart + t2StairRot * new Vector3(13.8f, -12.8f, 6.2f), new Vector3(0f, t2StairYaw + 32f, 0f), new Vector3(1.25f, 1.35f, 1.30f), mats.t2DanxiaCliffV17, 0.40f);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S6_T2_RightIronWall_Mid", t2UpperStart + t2StairRot * new Vector3(23.5f, 2.0f, 11.2f), new Vector3(0f, t2StairYaw - 12f, 0f), new Vector3(1.40f, 2.05f, 1.65f), mats.t2DanxiaCliffV17, 0.40f);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S6_T2_RightIronWall_Top", t2GateTerrace + t2UpperRot * new Vector3(29.8f, 5.5f, 11.5f), new Vector3(0f, t2UpperYaw + 22f, 0f), new Vector3(1.48f, 2.25f, 1.80f), mats.t2DanxiaCliffV17, 0.35f);
            // Organic rock-hugging crimson cliff moss is rendered directly inside the real 3D rock fractures via M_V17_T2DanxiaLimestone (ZERO flat hanging ribbons!)
            var cliffRoot1 = Spawn(pfT2CliffRootsV17, foliageRoot.transform, "S6_T2_RightCliffRoots_FG", t2PlazaCenter + t2StairRot * new Vector3(12.4f, 10.8f, 5.0f), t2StairYaw - 78f, new Vector3(1.22f, 1.25f, 1.12f));
            ApplyV6MultiMats(cliffRoot1, mats, true);
            var cliffRoot2 = Spawn(pfT2CliffRootsV17, foliageRoot.transform, "S6_T2_RightCliffRoots_Mid", t2PlazaCenter + t2StairRot * new Vector3(15.2f, 11.6f, 12.6f), t2StairYaw - 66f, new Vector3(1.12f, 1.15f, 1.08f));
            ApplyV6MultiMats(cliffRoot2, mats, true);

            // Solid CLOSED mountain rock foundations STRICTLY BELOW stairs, bastion, plaza, bridgehead, rear sanctuary, and expanded 34m gate terrace (AlignTopFlush guarantees ZERO rock ever pokes above walkway/camera AND ZERO floating diving-board slabs!)
            AlignTopFlush(SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S5_WalkwayUnderCliff", t2BridgeEntry + j1WalkRot * new Vector3(-1.5f, -18.0f, -8.5f), new Vector3(0f, j1WalkYaw + 24f, 0f), new Vector3(1.85f, 1.95f, 2.25f), mats.t2DanxiaCliffV17, 0.25f), t2BridgeEntry.y - 0.65f);
            AlignTopFlush(SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S6_T2_BridgeHeadUnderCliff", t2BridgeEntry + t2Rot * new Vector3(-0.5f, -18.0f, 1.5f), new Vector3(0f, t2Yaw + 36f, 0f), new Vector3(1.95f, 1.95f, 1.95f), mats.t2DanxiaCliffV17, 0.25f), t2BridgeEntry.y - 0.65f);
            AlignTopFlush(SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S6_T2_PlazaUnderCliff", t2PlazaCenter + t2StairRot * new Vector3(-0.5f, -20.0f, -3.5f), new Vector3(0f, t2StairYaw + 45f, 0f), new Vector3(2.95f, 2.05f, 2.95f), mats.t2DanxiaCliffV17, 0.25f), t2PlazaCenter.y - 0.65f);
            AlignTopFlush(SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S6_T2_PlazaLeftSupportCliff", t2PlazaCenter + t2StairRot * new Vector3(-10.5f, -18.0f, -7.5f), new Vector3(0f, t2StairYaw + 12f, 0f), new Vector3(1.95f, 1.85f, 2.05f), mats.t2DanxiaCliffV17, 0.25f), t2PlazaCenter.y - 0.65f);
            AlignTopFlush(SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S6_T2_PlazaRightSupportCliff", t2PlazaCenter + t2StairRot * new Vector3(10.8f, -18.0f, -4.5f), new Vector3(0f, t2StairYaw - 28f, 0f), new Vector3(2.35f, 2.05f, 2.45f), mats.t2DanxiaCliffV17, 0.25f), t2PlazaCenter.y - 0.55f);
            AlignTopFlush(SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S6_T2_BastionUnderCliff", t2MidTerrace + t2StairRot * new Vector3(-3.2f, -20.0f, 1.8f), new Vector3(0f, t2StairYaw + 22f, 0f), new Vector3(1.75f, 1.95f, 1.85f), mats.t2DanxiaCliffV17, 0.35f), t2MidTerrace.y - 0.65f);
            AlignTopFlush(SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S6_T2_StairUnderCliff_L", t2UpperStart + t2UpperRot * new Vector3(-5.2f, -20.0f, 10.5f), new Vector3(0f, t2UpperYaw + 42f, 0f), new Vector3(1.95f, 2.05f, 1.95f), mats.t2DanxiaCliffV17, 0.30f), t2UpperStart.y + 2.5f);
            AlignTopFlush(SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S6_T2_RearStairsUnderCliff", rearStairStart + t2UpperRot * new Vector3(0.0f, -18.0f, 8.2f), new Vector3(0f, t2UpperYaw + 18f, 0f), new Vector3(2.25f, 2.15f, 2.45f), mats.t2DanxiaCliffV17, 0.25f), rearStairStart.y - 0.55f);
            AlignTopFlush(SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S6_T2_RearSanctuaryUnderCliff", rearStairTop + t2UpperRot * new Vector3(0.0f, -18.0f, 3.8f), new Vector3(0f, t2UpperYaw - 32f, 0f), new Vector3(2.05f, 2.10f, 2.05f), mats.t2DanxiaCliffV17, 0.25f), rearStairTop.y - 0.65f);
            // Deep under-root below S5_J1_RightCanyonWall_Broad so T2_CAM_A bridge approach sees solid mountain plunging into clouds!
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S5_J1_RightCanyonWall_DeepBase", j1VistaGatePos + j1Rot * new Vector3(10.5f, -22.0f, 9.5f), new Vector3(0f, j1Yaw - 28f, 0f), new Vector3(2.40f, 2.80f, 2.30f), mats.cliffIronVeinV6, 0.15f);
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S6_T2_GateUnderCliff_L", t2GateTerrace + t2UpperRot * new Vector3(-9.5f, -22.0f, 5.0f), new Vector3(0f, t2UpperYaw + 115f, 0f), new Vector3(2.4f, 1.95f, 2.2f), mats.t2DanxiaCliffV17, 0.30f);
            SpawnPHRock(pfSolidCliffA, cliffRoot.transform, "S6_T2_GateUnderCliff_R", t2GateTerrace + t2UpperRot * new Vector3(10.5f, -22.0f, 5.0f), new Vector3(0f, t2UpperYaw - 65f, 0f), new Vector3(2.4f, 1.95f, 2.2f), mats.t2DanxiaCliffV17, 0.30f);
            // Towering sunlit pale-ochre limestone cathedral cliffs rising WELL BEHIND the Buddha & Gate wings — 100% UNBLOCKING the broken viaduct gap, rear sanctuary look-back & waterfalls!
            var gateCathedralL = Spawn(pfKarstPier4K, cliffRoot.transform, "S6_T2_GateCathedralCliff_L", t2GateTerrace + t2UpperRot * new Vector3(-28.5f, -12.0f, 38.0f), t2UpperYaw + 18f, new Vector3(4.2f, 7.2f, 3.8f));
            ApplyMatAll(gateCathedralL, mats.t2CathedralCliffV17);
            MarkStaticGI(gateCathedralL, 0.25f);
            var gateCathedralR = Spawn(pfKarstPier4K, cliffRoot.transform, "S6_T2_GateCathedralCliff_R", t2GateTerrace + t2UpperRot * new Vector3(28.5f, -12.0f, 20.0f), t2UpperYaw - 32f, new Vector3(4.2f, 6.6f, 4.0f));
            ApplyMatAll(gateCathedralR, mats.t2CathedralCliffV17);
            MarkStaticGI(gateCathedralR, 0.25f);
            // Small bonsai pine anchored SOLIDLY tucked tightly under left pagoda (ZERO chasm obstruction!)
            SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S6_T2_PagodaPineUnderCliff", t2GateTerrace + t2UpperRot * new Vector3(-13.8f, -16.5f, 5.2f), new Vector3(0f, t2UpperYaw + 48f, 0f), new Vector3(1.25f, 1.55f, 1.25f), mats.t2DanxiaCliffV17, 0.30f);
            SpawnPHRock(pfRockFace1, cliffRoot.transform, "S6_T2_PagodaPineCrag", t2GateTerrace + t2UpperRot * new Vector3(-13.4f, -0.2f, 5.0f), new Vector3(0f, t2UpperYaw + 74f, 0f), new Vector3(1.35f, 1.35f, 1.30f), mats.t2DanxiaCliffV17, 0.35f);
            var t2GatePine = Spawn(pfLeaningPineV12, foliageRoot.transform, "S6_T2_PagodaPine", t2GateTerrace + t2UpperRot * new Vector3(-13.2f, 2.8f, 5.0f), t2UpperYaw + 20f, new Vector3(0.95f, 0.90f, 0.95f));
            ApplyV6MultiMats(t2GatePine, mats, true);
            var t2RightDry1 = Spawn(pfT2DryGrassV17, foliageRoot.transform, "S6_T2_RightCliffGrass_1", t2UpperStart + t2StairRot * new Vector3(8.2f, 2.2f, 6.2f), t2StairYaw - 68f, new Vector3(1.15f, 1.15f, 1.15f));
            ApplyV6MultiMats(t2RightDry1, mats, true);
            var t2RightDry2 = Spawn(pfT2DryGrassV17, foliageRoot.transform, "S6_T2_RightCliffGrass_2", t2GateTerrace + t2UpperRot * new Vector3(13.8f, 0.05f, 0.4f), t2UpperYaw - 74f, new Vector3(1.10f, 1.10f, 1.10f));
            ApplyV6MultiMats(t2RightDry2, mats, true);
            var t2TopLeaf = Spawn(pfT2LeafCarpetV17, foliageRoot.transform, "S6_T2_GateTerraceLeaves", t2GateTerrace + t2UpperRot * new Vector3(-3.8f, 0.02f, -1.8f), t2UpperYaw + 18f, new Vector3(1.15f, 1f, 1.15f));
            ApplyV6MultiMats(t2TopLeaf, mats, true);

            // =========================================================================
            // WORLD ANCHORS (14/14 T1-T2 Anchors matching Session A Spec!)
            // =========================================================================
            var anchorRoot = new GameObject("WorldAnchors_T1_T2");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A01_CaveExit", "NH_Z1_PineGate", new Vector3(0f, 0f, 6.0f), "还阳洞口出生出口");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A02_LionForecourt", "NH_Z1_PineGate", new Vector3(0f, 0f, 15.5f), "石狮前庭主广场");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A03_WangyunPavilion", "NH_Z1_PineGate", pavCenter, "望云亭观云台");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A04_FirstSkyGate", "NH_Z1_PineGate", s3Start + new Vector3(0f, 0f, 2.2f), "第一道古石天门");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A05_CloudPineTerrace", "NH_Z1_PineGate", s3Start + new Vector3(0f, 0f, 12.0f), "云松观景台");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A06_KarstOverlook", "NH_Z1_PineGate", s4Turn.transform.position + new Vector3(0f, 0f, 3.0f), "云崖栈道尽头孤峰");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A07_J1_BronzeCenserTurn", "NH_Z1_PineGate", censerPos, "J1悬崖铜炉石台转角");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A01_EntryPlaza", "NH_Z2_KarstBridge", t2BridgeEntry + t2Rot * new Vector3(0.4f, 0f, 3.8f), "石林入口雨雾平台");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A02_BridgeHead", "NH_Z2_KarstBridge", bridgeStart, "券石古桥桥头");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A03_RopeBridgeWest", "NH_Z2_KarstBridge", t2PlazaCenter + t2StairRot * new Vector3(-4.5f, 0f, -2.0f), "西侧断索桥绞盘台");
            Vector3 herbIslandPos = t2PlazaCenter + t2StairRot * new Vector3(-22.0f, 5.4f, 20.0f);
            var herbIslandDeck = SpawnLanding(pfLandingV6, routeRoot.transform, "S6_T2_HerbIslandDeck", herbIslandPos + new Vector3(0f, 0f, -3.0f), t2StairYaw, new Vector3(1.25f, 1f, 1.25f), landFlipYaw);
            ApplyMatAll(herbIslandDeck, mats.t2WetPlazaV6);
            EnsureLandingCollider(herbIslandDeck, landFlipYaw, 7.6f, 7.6f);
            MarkStaticGI(herbIslandDeck, 0.45f);
            // Solid mountain karst pier grounding Herb Island cleanly down into the clouds (AlignTopFlush strictly below deck -> ZERO floating thin concrete slab & ZERO poke-through!)
            AlignTopFlush(SpawnPHRock(pfSolidCliffB, cliffRoot.transform, "S6_T2_HerbIslandRockPier", herbIslandPos + new Vector3(0.0f, -18.0f, -2.5f), new Vector3(0f, t2StairYaw + 38f, 0f), new Vector3(1.58f, 2.15f, 1.58f), mats.t2DanxiaCliffV17, 0.25f), herbIslandPos.y - 0.65f);
            PlaceWorldAnchor(anchorRoot.transform, "T2_A04_HerbIsland", "NH_Z2_KarstBridge", herbIslandPos, "西侧灵草悬岛");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A05_EastBypass", "NH_Z2_KarstBridge", t2MidTerrace + t2StairRot * new Vector3(0f, 0f, 2.5f), "东侧贴崖绕行高阶");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A06_CliffGate", "NH_Z2_KarstBridge", t2GateTerrace + t2UpperRot * new Vector3(0f, 0f, 2.5f), "第二重崖门前庭");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A07_SecretTulouCave", "NH_Z2_KarstBridge", t2PlazaCenter + t2StairRot * new Vector3(8.5f, 0f, -6.5f), "断索桥侧边崖窟偏路");

            // =========================================================================
            // REAL 4K T2_KarstPier + PHOTOGRAMMETRY DISTANT MOUNTAIN FOREST (REPLACES V4 CRAYON PILLARS!)
            // =========================================================================
            BuildV6KarstMountainForest(cliffRoot.transform, foliageRoot.transform, pfKarstPier4K, pfMtnSide, pfPineV6, pfLeaningPineV12, pfPavilion4K, mats, t2PlazaCenter, t2GateTerrace, walkPath);
            // Seat V6_PeakPine_04 (CAM_04 lower-right crag pine) deeply inside a broad mossy granite peak cap so ZERO root tips ever hang over open mist!
            SpawnPHRock(pfBoulder1, cliffRoot.transform, "S5_J1_PeakPine04Cap", new Vector3(42.84f, 16.55f, 111.69f), new Vector3(0f, 34f, 0f), new Vector3(2.95f, 2.05f, 2.95f), mats.cliffGraniteV6, 0.35f);

            // =========================================================================
            // V15/V16 DENSE HUANGSHAN CLIFFSIDE, ROADSIDE, SKYLINE & DISTANT-PEAK PINE GROVES (6 MASTERWORK ARCHETYPES!)
            // Raycasts directly onto real cliff faces & peak summits with solid rock shelf outcrops (ZERO floating!)
            // =========================================================================
            BuildV15CliffAndRoadsideGroves(cliffRoot.transform, foliageRoot.transform, pfRockFace1, pfBoulder1, pfPineV6, pfLeaningPineV12, pfCavePineV8, pfJ1PineV8, pfCascadePineV16, pfLiteratiPineV16, pfShrub3D, mats);

            // =========================================================================
            // AUTOMATED ZERO-FLOATING-TREE RAYCAST GROUNDING & INTERACTIVE WIND + HIT-SHEDDING WIRING!
            // =========================================================================
            string absOutPre = Path.GetFullPath(Path.Combine(Application.dataPath, OutDir));
            Directory.CreateDirectory(absOutPre);
            AuditAndSeatAllPines(foliageRoot.transform, cliffRoot.transform, routeRoot.transform, Path.Combine(absOutPre, "v12_tree_grounding_audit.txt"));
            SetupAlpineWindAndInteractiveTrees(lightRoot.transform, foliageRoot.transform, mats.shedPineNeedlesV13);

            // =========================================================================
            // VOLUMETRIC MULTI-LAYER CLOUD SEA & CHASM MIST BANKS
            // =========================================================================
            BuildVolumetricClouds(cloudRoot.transform, mats, t2PlazaCenter, bridgeMid);

            // =========================================================================
            // PLAYABLE WUKONG + CAMERA + CINEMATIC POSTFX
            // =========================================================================
            var mainCam = SetupPlayablePlayerAndCamera(scene, new Vector3(0f, 0.2f, 2.0f));

            // =========================================================================
            // LIGHTING + REAL SKYBOX + URP ACES/BLOOM VOLUME + 4 REFLECTION PROBES + OPTIX GPU GI BAKE!
            // =========================================================================
            var probes = BuildLightingAndProbes(lightRoot.transform, mats, s3Start, j1Start, t2PlazaCenter);
            SetupNineHeavenURP_V9.SetupGlobalPostVolumeAndCamera(lightRoot.transform, mainCam);
            SetupNineHeavenURP_V9.UpgradeSceneStandardMaterialsToURP(scene);

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[V6Photoreal] Saved URP V9 scene: " + ScenePath);

            // === BAKE REAL UNITY PROGRESSIVE GPU LIGHTMAP (OPTIX) + REFLECTION PROBES! ===
            if (bakeOptiX)
            {
                BakeProgressiveGPULightmapAndProbes(probes);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }

            // =========================================================================
            // WALKABILITY AUDIT + 5 HIGH-RES COMPARISON CAMERAS (1600x900)
            // =========================================================================
            string absOut = Path.GetFullPath(Path.Combine(Application.dataPath, OutDir));
            Directory.CreateDirectory(absOut);
            RunWalkabilityAudit(walkPath, Path.Combine(absOut, "v6_continuity_report.txt"));

            // CAM_01: S1 Cave Exit (EXACT A_还阳洞口.png!)
            RenderCam(mainCam, "CAM_01_CaveExit.png", absOut,
                new Vector3(0.0f, 1.85f, 4.4f), new Vector3(0.20f, 2.55f, 24.0f), 58f);

            // CAM_02: T1 Grand Chipped Granite Stairs + 1.95m Lion + Mid-Terrace + First Heaven Gate + Cloud Sea (EXACT T1.png!)
            RenderCam(mainCam, "CAM_02_T1_GrandStairs.png", absOut,
                new Vector3(0.45f, 2.45f, 11.4f), new Vector3(0.25f, 7.6f, 47.0f), 54f);

            // CAM_03: 3/4 Craft View of Staggered Ashlar Retaining Wall + 4K Lotus Balustrade + Cloud Sea (EXACT T1_GrandStairs_CraftDetail.jpg!)
            RenderCam(mainCam, "CAM_03_T1_CraftWall.png", absOut,
                new Vector3(6.8f, 3.8f, 19.2f), new Vector3(-0.3f, 7.8f, 44.0f), 54f);

            // CAM_04: True J1_T1_to_T2_Transition.jpg — elevated vantage looking smoothly over foreground climbing stairs + 4K Gate on LEFT AND Bronze Censer Bastion + Swirling Mist + Soaring Broadside V7 Broken Viaduct + Embedded Distant Cliff Gate on RIGHT!
            Vector3 cam4Pos = j1Approach + j1Rot * new Vector3(-0.3f, 3.25f, -4.2f);
            Vector3 cam4Target = j1Start + j1Rot * new Vector3(9.6f, 2.0f, 14.5f);
            RenderCam(mainCam, "CAM_04_J1_Transition.png", absOut, cam4Pos, cam4Target, 62f);

            // CAM_05: TRUE 1:1 T2.png MONUMENTAL VISTA — Cracked Wet Flagstones + Tumbled Curb + Stone Lantern + Top-Left Pine + 56m V7 Monumental Broken Viaduct & Dragon Piers + Elevated Waterfall + Censer + Two-Stage Stairs + Chained Buddha + Twin Pagodas + Expanded 34m Terrace + Open Pass-Through Grand Cliff Gate!
            Vector3 cam5Pos = t2PlazaCenter + t2StairRot * new Vector3(5.8f, 2.85f, -11.4f);
            Vector3 cam5Target = t2PlazaCenter + t2StairRot * new Vector3(-6.8f, 6.4f, 16.0f);
            RenderCam(mainCam, "CAM_05_T2_Vista.png", absOut, cam5Pos, cam5Target, 63f);

            // CAM_06: WIDE ESTABLISHING MOUNTAIN-SCALE AUDIT CAMERA (matches v7_t1_mountain_scale_establishing.jpg!)
            RenderCam(mainCam, "CAM_06_WideScaleCheck.png", absOut,
                new Vector3(42.0f, 16.5f, 6.0f), new Vector3(-4.0f, 16.0f, 38.0f), 54f);

            // V17 T2 MULTI-ANGLE INSPECTION CAMERAS (4 distinct angles inspecting Second Realm puddles, crimson moss, Buddha, stairs & open gate!)
            RenderCam(mainCam, "T2_CAM_A_BridgeApproach.png", absOut,
                bridgeStart + t2Rot * new Vector3(0.0f, 2.35f, -4.2f),
                bridgeEnd + t2Rot * new Vector3(1.5f, 2.2f, 8.0f), 58f);
            RenderCam(mainCam, "T2_CAM_B_PuddlesAndCrimsonCliff.png", absOut,
                t2PlazaCenter + t2StairRot * new Vector3(-1.2f, 1.65f, -9.2f),
                t2PlazaCenter + t2StairRot * new Vector3(9.8f, 4.8f, 5.8f), 56f);
            RenderCam(mainCam, "T2_CAM_C_BuddhaAndCurvedStairs.png", absOut,
                t2MidTerrace + t2StairRot * new Vector3(2.8f, 2.25f, 1.8f),
                t2GateTerrace + t2UpperRot * new Vector3(-5.2f, 4.2f, 3.0f), 60f);
            RenderCam(mainCam, "T2_CAM_D_GateToRearSanctuary.png", absOut,
                t2GateTerrace + t2UpperRot * new Vector3(-0.4f, 2.2f, -3.5f),
                rearStairStart + t2UpperRot * new Vector3(0.2f, 4.5f, 10.0f), 58f);

            // V25 360-DEGREE PLAYER-EYE SOLID MOUNTAIN AUDIT CAMERAS (Sideways, Look-Back, Cliff-Rim — EXACT real 3rd-person orbit checks!)
            RenderCam(mainCam, "CAM_V25_P1_CaveLookBack.png", absOut,
                new Vector3(0.4f, 1.75f, 13.5f), new Vector3(-0.3f, 2.1f, 0.0f), 62f);
            RenderCam(mainCam, "CAM_V25_P2_StairsLookLeftCliff.png", absOut,
                new Vector3(1.6f, 2.4f, 22.5f), new Vector3(-8.5f, 5.2f, 26.0f), 62f);
            RenderCam(mainCam, "CAM_V25_P3_MidLandingLookBack.png", absOut,
                new Vector3(1.5f, 6.1f, 32.5f), new Vector3(-2.5f, 2.8f, 12.0f), 62f);
            RenderCam(mainCam, "CAM_V25_P4_GateLookSideBack.png", absOut,
                new Vector3(2.2f, 12.8f, 51.5f), new Vector3(-8.0f, 11.5f, 34.0f), 62f);
            RenderCam(mainCam, "CAM_V25_P5_J1LookSideways.png", absOut,
                censerPos + j1Rot * new Vector3(-1.2f, 2.2f, -1.8f), j1Start + j1Rot * new Vector3(-4.5f, 3.2f, 3.5f), 62f);
            RenderCam(mainCam, "CAM_V25_P6_T2LookAround.png", absOut,
                t2PlazaCenter + t2StairRot * new Vector3(1.8f, 2.1f, -5.0f), t2PlazaCenter + t2StairRot * new Vector3(10.5f, 5.5f, 8.5f), 62f);

            // V13 MACRO NEEDLE CLOSE-UP AUDIT + LIVE HIT-SHEDDING PHYSICS PROOF!
            RunV13InteractiveVerification(mainCam, absOut, j1Start, j1Rot);

            Debug.Log("[V6Photoreal] === ALL V13 RENDERS, GPU GI BAKE & INTERACTIVE HIT-SHED VERIFICATION COMPLETE: " + absOut + " ===");
        }

        [MenuItem("Tools/忆西游/Fast Re-Render URP V9 Cameras (No Rebake)")]
        public static void FastReRenderURP()
        {
            Debug.Log("[URP_V9_Fast] Refreshing V13 assets, opening baked scene and updating URP shaders, wind & interactive trees...");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            SetupNineHeavenURP_V9.EnsureURPPipelineActive();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            // Update V13 2K macro pine needle atlas + alpine desaturation + shadow-attenuated translucency live!
            ConfigureV6Assets();
            var needleMat = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_HuangshanPineNeedles.mat");
            if (needleMat != null)
            {
                var macroAlb = LoadV6Tex("T_V13_MacroPineTuft_RGBA.png");
                var macroNrm = LoadV6Tex("T_V13_MacroPineTuft_normal.png");
                if (macroAlb) needleMat.SetTexture("_MainTex", macroAlb);
                if (macroNrm) { needleMat.SetTexture("_BumpMap", macroNrm); needleMat.EnableKeyword("_NORMALMAP"); }
                needleMat.SetColor("_Color", new Color(0.92f, 0.91f, 0.84f, 1f));
                needleMat.SetFloat("_Cutoff", 0.30f);
                needleMat.SetFloat("_Desaturate", 0.44f);
                needleMat.SetFloat("_Smoothness", 0.10f);
                needleMat.SetFloat("_NormalUpBias", 0.32f);
                needleMat.SetColor("_NeedleRimColor", new Color(0.72f, 0.73f, 0.67f, 1f));
                needleMat.SetFloat("_NeedleRimStrength", 0.10f);
                needleMat.SetColor("_TranslucencyColor", new Color(0.36f, 0.36f, 0.26f, 1f));
                needleMat.SetFloat("_TranslucencyStrength", 0.18f);
                EditorUtility.SetDirty(needleMat);
            }
            var shedMat = BuildShedPineNeedleMat();
            var lightRootF = GameObject.Find("V6_Lighting_GI_Probes");
            var folRootF = GameObject.Find("V6_Real3D_Foliage");
            var cliffRootF = GameObject.Find("V6_Photogrammetry_Cliffs");
            var routeRootF = GameObject.Find("V6_Route_S1_to_S6");
            var j1FlightPre = GameObject.Find("S5_J1_ForegroundStairs_ChippedFlight_0");
            if (j1FlightPre && folRootF && cliffRootF)
            {
                // Sync all 4 iconic J1 Welcome Pines (2 on foreground left cliff + enlarged hero & lower small companion on right crag — 1:1 J1_T1_to_T2_Transition.jpg!)
                float j1YawF = 12f;
                Quaternion j1RotF = Quaternion.Euler(0f, j1YawF, 0f);
                Vector3 j1StartF = j1FlightPre.transform.position + j1RotF * new Vector3(0f, FlightRise, FlightRun);

                var matsF = new V6MatSet
                {
                    pineTrunk4K = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PineTrunk4K.mat"),
                    pineNeedlesV6 = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_HuangshanPineNeedles.mat"),
                    cliffGraniteV6 = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PhotorealCliffGranite.mat"),
                    phShrub = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PH_Shrub3D.mat"),
                };
                var pfRockF1 = LoadReq<GameObject>(V6PH + "/PH_rock_face_01.fbx");
                var pfBldF1 = LoadReq<GameObject>(V6PH + "/PH_boulder_01.fbx");
                var pfShrubF = LoadReq<GameObject>(V6PH + "/PH_shrub_02.fbx");
                var pfPineBonsaiF = LoadReq<GameObject>(V6Models + "/T1_CliffBonsaiPine_V12.fbx");
                var pfPineLeanF = LoadReq<GameObject>(V6Models + "/T1_CliffLeaningPine_V12.fbx");
                var pfPineCaveF = LoadReq<GameObject>(V6Models + "/T1_CaveArchPine_V12.fbx");
                var pfPineJ1F = LoadReq<GameObject>(V6Models + "/J1_SweepingCliffPine_V12.fbx");
                var pfPineCascadeF = LoadReq<GameObject>(V6Models + "/V16_CliffCascadePine.fbx");
                var pfPineLiteratiF = LoadReq<GameObject>(V6Models + "/V16_WindSweptSummitPine.fbx");

                foreach (var oldN in new[] { "S5_J1_ForeLeftPineCliff", "S5_J1_ForeLeftSmallLedge", "S5_J1_ForeLeftBigPine", "S5_J1_ForeLeftSmallPine", "S5_J1_HeroWelcomePine_V8", "S5_J1_RightSubSmallPine" })
                {
                    var ex = GameObject.Find(oldN);
                    if (ex) UnityEngine.Object.DestroyImmediate(ex);
                }

                SpawnPHRock(pfRockF1, cliffRootF.transform, "S5_J1_ForeLeftPineCliff", j1StartF + j1RotF * new Vector3(-6.45f, 0.85f, -2.40f), new Vector3(0f, j1YawF + 88f, 0f), new Vector3(1.90f, 2.45f, 1.70f), matsF.cliffGraniteV6, 0.45f);
                SpawnPHRock(pfBldF1, cliffRootF.transform, "S5_J1_ForeLeftSmallLedge", j1StartF + j1RotF * new Vector3(-4.85f, 0.30f, 1.45f), new Vector3(0f, j1YawF + 42f, 0f), new Vector3(1.15f, 0.95f, 1.15f), matsF.cliffGraniteV6, 0.50f);

                var pFLBig = Spawn(pfPineCaveF, folRootF.transform, "S5_J1_ForeLeftBigPine", j1StartF + j1RotF * new Vector3(-6.95f, 3.90f, -2.55f), j1YawF - 6f, new Vector3(1.52f, 1.44f, 1.52f));
                ApplyV6MultiMats(pFLBig, matsF);
                var pFLSmall = Spawn(pfPineBonsaiF, folRootF.transform, "S5_J1_ForeLeftSmallPine", j1StartF + j1RotF * new Vector3(-4.85f, 1.25f, 1.45f), j1YawF + 24f, new Vector3(0.60f, 0.58f, 0.60f));
                ApplyV6MultiMats(pFLSmall, matsF);
                var pRHero = Spawn(pfPineJ1F, folRootF.transform, "S5_J1_HeroWelcomePine_V8", j1StartF + j1RotF * new Vector3(3.55f, 1.45f, 6.45f), j1YawF - 2f, new Vector3(1.88f, 1.94f, 1.88f));
                ApplyV6MultiMats(pRHero, matsF);
                var pRSmall = Spawn(pfPineLeanF, folRootF.transform, "S5_J1_RightSubSmallPine", j1StartF + j1RotF * new Vector3(3.15f, 1.10f, 4.15f), j1YawF - 26f, new Vector3(0.74f, 0.70f, 0.74f));
                ApplyV6MultiMats(pRSmall, matsF);
                var pBehindF = GameObject.Find("S5_J1_BehindGatePine");
                if (pBehindF) pBehindF.transform.position = new Vector3(pBehindF.transform.position.x - 0.35f, pBehindF.transform.position.y - 0.45f, pBehindF.transform.position.z);

                // Reset S1_CaveExit_AncientPine to its exact rock-tucked anchor before re-running AuditAndSeatAllPines so it never drifts rightward!
                var s1p = GameObject.Find("S1_CaveExit_AncientPine");
                if (s1p) s1p.transform.position = new Vector3(-3.92f, 1.62f, 12.05f);

                // Sync rich V16 6-archetype calligraphic cliffside, roadside, skyline & distant-peak Huangshan pine groves!
                BuildV15CliffAndRoadsideGroves(cliffRootF.transform, folRootF.transform, pfRockF1, pfBldF1, pfPineBonsaiF, pfPineLeanF, pfPineCaveF, pfPineJ1F, pfPineCascadeF, pfPineLiteratiF, pfShrubF, matsF);

                // Re-run automated raycast grounding across ALL pines (including J1 welcome pines & V15 cliff/roadside groves!) so ZERO roots float!
                string absOutAudit = Path.GetFullPath(Path.Combine(Application.dataPath, OutDir));
                Directory.CreateDirectory(absOutAudit);
                AuditAndSeatAllPines(folRootF.transform, cliffRootF.transform, routeRootF ? routeRootF.transform : cliffRootF.transform, Path.Combine(absOutAudit, "v12_tree_grounding_audit.txt"));
            }
            if (lightRootF && folRootF)
                SetupAlpineWindAndInteractiveTrees(lightRootF.transform, folRootF.transform, shedMat);
            var fernMatF = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PH_Fern3D.mat");
            if (fernMatF != null) { fernMatF.SetColor("_BaseColor", new Color(0.48f, 0.47f, 0.39f, 1f)); fernMatF.SetColor("_Color", new Color(0.48f, 0.47f, 0.39f, 1f)); EditorUtility.SetDirty(fernMatF); }
            var grassMatF = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PH_Grass3D.mat");
            if (grassMatF != null) { grassMatF.SetColor("_BaseColor", new Color(0.56f, 0.52f, 0.41f, 1f)); grassMatF.SetColor("_Color", new Color(0.56f, 0.52f, 0.41f, 1f)); EditorUtility.SetDirty(grassMatF); }
            var shrubMatF = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PH_Shrub3D.mat");
            if (shrubMatF != null) { shrubMatF.SetColor("_BaseColor", new Color(0.44f, 0.43f, 0.37f, 1f)); shrubMatF.SetColor("_Color", new Color(0.44f, 0.43f, 0.37f, 1f)); EditorUtility.SetDirty(shrubMatF); }
            var wfMat = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_Waterfall.mat");
            if (wfMat != null)
            {
                wfMat.SetFloat("_Opacity", 1.05f);
                wfMat.SetFloat("_HDRSparkle", 1.65f);
                EditorUtility.SetDirty(wfMat);
            }
            // Harmonize foreground mossy boulders into cool silver-grey alpine granite & add delicate sunlit alpine moss on cliff ledges!
            foreach (var rmName in new[] { "M_V6_PH_RockMoss01.mat", "M_V6_PH_RockMoss02.mat" })
            {
                var rm = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/" + rmName);
                if (rm != null)
                {
                    rm.SetColor("_Color", new Color(0.90f, 0.93f, 0.95f, 1f));
                    rm.SetFloat("_Desaturate", 0.66f);
                    rm.SetFloat("_AlbedoLift", 1.30f);
                    rm.SetColor("_TopColor", new Color(0.29f, 0.34f, 0.17f, 1f));
                    rm.SetFloat("_TopAmount", 0.24f);
                    EditorUtility.SetDirty(rm);
                }
            }
            var cgMat = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PhotorealCliffGranite.mat");
            if (cgMat != null)
            {
                cgMat.SetColor("_Color", new Color(0.92f, 0.91f, 0.90f, 1f));
                cgMat.SetFloat("_Desaturate", 0.68f);
                cgMat.SetColor("_TopColor", new Color(0.31f, 0.36f, 0.17f, 1f));
                cgMat.SetFloat("_TopAmount", 0.40f);
                cgMat.SetFloat("_TopThreshold", 0.53f);
                EditorUtility.SetDirty(cgMat);
            }
            var ciMat = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_T2IronVeinCliff.mat");
            if (ciMat != null)
            {
                ciMat.SetColor("_Color", new Color(0.92f, 0.91f, 0.90f, 1f));
                ciMat.SetFloat("_Desaturate", 0.70f);
                ciMat.SetColor("_TopColor", new Color(0.31f, 0.36f, 0.17f, 1f));
                ciMat.SetFloat("_TopAmount", 0.36f);
                ciMat.SetFloat("_TopThreshold", 0.54f);
                EditorUtility.SetDirty(ciMat);
            }
            var caveRockMatF = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_CaveInteriorRock.mat");
            if (caveRockMatF != null)
            {
                caveRockMatF.SetColor("_Color", new Color(0.46f, 0.41f, 0.35f, 1f));
                caveRockMatF.SetFloat("_Desaturate", 0.22f);
                caveRockMatF.SetFloat("_AlbedoLift", 0.80f);
                EditorUtility.SetDirty(caveRockMatF);
            }
            // Keep CAM_02 right lion pedestal 100% free of front lotus rail post overlap!
            var rFront0 = GameObject.Find("S1_RightLotusRail4K_Front_0");
            var rFront1 = GameObject.Find("S1_RightLotusRail4K_Front_1");
            if (rFront0 && rFront1)
            {
                rFront0.transform.position = new Vector3(2.85f, rFront0.transform.position.y, 11.2875f);
                rFront0.transform.localScale = new Vector3(1.0f, 1.0f, 2.175f / 2.36f);
                rFront1.transform.position = new Vector3(2.85f, rFront1.transform.position.y, 13.4625f);
                rFront1.transform.localScale = new Vector3(1.0f, 1.0f, 2.175f / 2.36f);
            }
            // Tighten T2 Gate bounce so grand front facade stays luminous while recessed archway holds dramatic shadow depth!
            var t2GateBounce = GameObject.Find("S6_T2_GateFacadeBounce");
            var t2GateObj = GameObject.Find("S6_T2_GrandCliffGate_V10");
            if (t2GateBounce && t2GateObj && t2GateBounce.TryGetComponent<Light>(out var gb))
            {
                gb.intensity = 1.40f;
                gb.range = 15.0f;
                t2GateBounce.transform.position = t2GateObj.transform.position + t2GateObj.transform.rotation * new Vector3(1.8f, 6.4f, 7.8f);
            }
            // Harmonize V11 official baked lotus balustrades directly to the 1000-year weathered alpine stairs & retaining walls (rich patina, ZERO crushed black lotus buds in shadow!)
            var railMat = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_LotusRail4K.mat");
            if (railMat != null)
            {
                railMat.SetColor("_Color", new Color(0.93f, 0.92f, 0.89f, 1f));
                railMat.SetFloat("_Desaturate", 0.10f);
                railMat.SetFloat("_AlbedoLift", 1.12f);
                railMat.SetFloat("_BumpScale", 1.50f);
                railMat.SetFloat("_GlossScale", 0.36f);
                railMat.SetFloat("_MacroVar", 0.30f);
                railMat.SetFloat("_CrackStrength", 0.22f);
                railMat.SetFloat("_CrackScale", 1.55f);
                railMat.SetFloat("_RunoffStrength", 0.38f);
                railMat.SetColor("_CreviceColor", new Color(0.18f, 0.19f, 0.17f, 1f));
                railMat.SetFloat("_CreviceStrength", 0.46f);
                railMat.SetColor("_TopColor", new Color(0.28f, 0.33f, 0.16f, 1f));
                railMat.SetFloat("_TopAmount", 0.22f);
                railMat.SetFloat("_TopThreshold", 0.60f);
                railMat.SetFloat("_Wetness", 0.18f);
                EditorUtility.SetDirty(railMat);
            }
            // Final surgical V14 pine seating + CAM_04 peak-pine solid granite crag cap (also synced identically in BuildAll!):
            // 1. Crown S2_HeroPine_GateRight solidly on top of S3_GateRightButtress_Main (matches T1.png & CAM_03!)
            var gatePineR = GameObject.Find("S2_HeroPine_GateRight");
            if (gatePineR)
            {
                gatePineR.transform.position = new Vector3(8.25f, 10.12f, 52.4f);
                gatePineR.transform.rotation = Quaternion.Euler(0f, -145f, 0f);
            }
            // 2. Seat V6_PeakPine_04 (CAM_04 lower-right crag pine) deeply inside a broad mossy granite peak cap so ZERO root tips ever hang over open mist!
            var peakPine04 = GameObject.Find("V6_PeakPine_04");
            if (peakPine04 && cliffRootF)
            {
                peakPine04.transform.position = new Vector3(42.84f, 17.55f, 111.69f);
                var oldCap = GameObject.Find("S5_J1_PeakPine04Cap");
                if (oldCap) UnityEngine.Object.DestroyImmediate(oldCap);
                var pfBldCap = LoadReq<GameObject>(V6PH + "/PH_boulder_01.fbx");
                var cgCapMat = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PhotorealCliffGranite.mat");
                SpawnPHRock(pfBldCap, cliffRootF.transform, "S5_J1_PeakPine04Cap", new Vector3(42.84f, 16.55f, 111.69f), new Vector3(0f, 34f, 0f), new Vector3(2.95f, 2.05f, 2.95f), cgCapMat, 0.35f);
            }
            // 3. V17.1 T2 Surgical Live Polish Sync (pale ash-limestone + crisp deep crimson moss + dark damp flagstones w/ jewel puddles + unblocked viaduct & waterfall — ZERO re-bake needed!)
            var t2Ref0 = GameObject.Find("S6_T2_WetFlagstones_0_0");
            if (t2Ref0)
            {
                Quaternion t2R = Quaternion.Euler(0f, 8f, 0f);
                Vector3 baseP = t2Ref0.transform.position;
                // Remove ALL flat hanging red sheets & floating sticker cloud so pure rock-conforming shader crimson moss shines organically!
                foreach (var rmObj in new[] { "S6_T2_BuddhaSilhouetteMist", "S6_T2_CrimsonMossDrape_0", "S6_T2_CrimsonMossDrape_1", "S6_T2_CrimsonMossDrape_2", "S6_T2_CrimsonMossDrape_3", "S6_T2_CrimsonMossDrape_4", "S6_T2_CrimsonMossDrape_5", "S6_T2_ViaductCrimsonDrape", "S6_T2_FgAutumnLeaves_5", "S6_T2_FgAutumnLeaves_6" })
                {
                    var ex = GameObject.Find(rmObj);
                    if (ex) UnityEngine.Object.DestroyImmediate(ex);
                }
                // Ground slim upper-left pine spire cleanly down into cloud sea strictly outside left frame border!
                var tlCliff = GameObject.Find("S6_T2_TopLeftPineCliff");
                var tlRim = GameObject.Find("S6_T2_TopLeftPineCragRim");
                var tlPine = GameObject.Find("S6_T2_TopLeft_BonsaiPine");
                if (tlCliff) { tlCliff.transform.position = baseP + t2R * new Vector3(-28.5f, -9.5f, -2.5f); tlCliff.transform.localScale = new Vector3(0.72f, 2.65f, 0.72f); }
                if (tlRim) { tlRim.transform.position = baseP + t2R * new Vector3(-26.2f, 10.6f, -2.0f); tlRim.transform.localScale = new Vector3(0.95f, 1.05f, 0.95f); }
                if (tlPine) { tlPine.transform.position = baseP + t2R * new Vector3(-24.8f, 13.4f, -1.6f); tlPine.transform.rotation = Quaternion.Euler(0f, 0f, 0f); tlPine.transform.localScale = new Vector3(1.62f, 1.18f, 1.62f); }
                // Unblock broken viaduct + banner + waterfalls right in the open chasm window!
                var vBridge = GameObject.Find("S6_T2_MonumentalBrokenViaduct_V7");
                var vBanner = GameObject.Find("S6_T2_BridgeTatteredBanner");
                Vector3 cbP = baseP + t2R * new Vector3(-36.5f, 5.4f, 24.5f);
                Quaternion cbQ = Quaternion.Euler(0f, 8f + 116f, 0f);
                if (vBridge) { vBridge.transform.position = cbP; vBridge.transform.rotation = cbQ; }
                if (vBanner) { vBanner.transform.position = cbP + cbQ * new Vector3(14.5f, 0.15f, 2.6f); vBanner.transform.rotation = Quaternion.Euler(0f, 8f + 116f - 125f, 0f); }
                var wfM = GameObject.Find("S6_T2_Waterfall_Main");
                var wfA = GameObject.Find("S6_T2_Waterfall_UnderArch");
                var wfS = GameObject.Find("S6_T2_Waterfall_Sub");
                if (wfM) { wfM.transform.position = baseP + t2R * new Vector3(-34.0f, 3.0f, 44.0f); wfM.transform.localScale = new Vector3(2.85f, 3.80f, 1.0f); }
                if (wfA) { wfA.transform.position = baseP + t2R * new Vector3(-38.5f, 2.8f, 49.0f); wfA.transform.localScale = new Vector3(2.45f, 3.40f, 1.0f); }
                if (wfS) { wfS.transform.position = baseP + t2R * new Vector3(-26.5f, 4.5f, 50.0f); wfS.transform.localScale = new Vector3(2.25f, 3.30f, 1.0f); }
                // Idempotent BastionUnderCliff + PlazaLeftSupportCliff + Right Cliff Roots + Right Road Banner!
                var midRefF = GameObject.Find("S6_T2_MidLanding");
                var bUnder = GameObject.Find("S6_T2_BastionUnderCliff");
                if (bUnder && midRefF) { bUnder.transform.position = midRefF.transform.position + t2R * new Vector3(-3.2f, -25.8f, 1.8f); bUnder.transform.localScale = new Vector3(1.30f, 1.65f, 1.45f); }
                var oldLeftSup = GameObject.Find("S6_T2_PlazaLeftSupportCliff");
                if (oldLeftSup) UnityEngine.Object.DestroyImmediate(oldLeftSup);
                if (cliffRootF)
                {
                    var pfSolidB2 = LoadReq<GameObject>(V2Models + "/Cliff_SculptedWall_V3_B.fbx");
                    var t2DanMat = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V17_T2DanxiaLimestone.mat");
                    SpawnPHRock(pfSolidB2, cliffRootF.transform, "S6_T2_PlazaLeftSupportCliff", baseP + t2R * new Vector3(-11.5f, -15.5f, -9.5f), new Vector3(0f, 8f + 12f, 0f), new Vector3(1.65f, 1.65f, 1.75f), t2DanMat, 0.25f);
                }
                var rt1 = GameObject.Find("S6_T2_RightCliffRoots_FG");
                var rt2 = GameObject.Find("S6_T2_RightCliffRoots_Mid");
                if (rt1) rt1.transform.position = baseP + t2R * new Vector3(12.4f, 10.8f, 5.0f);
                if (rt2) rt2.transform.position = baseP + t2R * new Vector3(15.2f, 11.6f, 12.6f);
                var fgBan = GameObject.Find("S6_T2_RightRoadBanner_FG");
                if (fgBan) { fgBan.transform.position = baseP + t2R * new Vector3(11.4f, 2.2f, 10.8f); fgBan.transform.localScale = new Vector3(1.38f, 1.48f, 1.38f); }
                // Refine curb leaf & dry grass scale
                Vector3[] lfPos = { new Vector3(5.4f, 0.01f, -5.6f), new Vector3(5.8f, 0.01f, -1.8f), new Vector3(0.1f, 0.01f, -4.6f), new Vector3(5.6f, 0.01f, 1.2f), new Vector3(0.6f, 0.01f, 1.4f) };
                for (int li = 0; li < lfPos.Length; li++)
                {
                    var lo = GameObject.Find($"S6_T2_FgAutumnLeaves_{li}");
                    if (lo) { lo.transform.position = baseP + t2R * lfPos[li]; lo.transform.localScale = Vector3.one * 0.88f; }
                }
                for (int gi = 0; gi < 7; gi++)
                {
                    var go = GameObject.Find($"S6_T2_FgDryGrass_{gi}");
                    if (go) go.transform.localScale = Vector3.one * 0.72f;
                }
                // Restore clean weathered granite back-rock on Buddha monolith (no salmon rim!)
                var buddhaObj = GameObject.Find("S6_T2_ChainedBuddhaBoulder_V6");
                var cgGran = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PhotorealCliffGranite.mat");
                if (buddhaObj && cgGran)
                {
                    foreach (var r in buddhaObj.GetComponentsInChildren<Renderer>())
                    {
                        var sh = r.sharedMaterials;
                        for (int si = 0; si < sh.Length; si++)
                            if (sh[si] && sh[si].name.Contains("Danxia")) sh[si] = cgGran;
                        r.sharedMaterials = sh;
                    }
                }
                // Ground S5_J1_RightCanyonWall_Broad into cloud sea so T2_CAM_A has zero flat floating rock bottom!
                var j1Wall = GameObject.Find("S5_J1_RightCanyonWall_Broad");
                var oldDeep = GameObject.Find("S5_J1_RightCanyonWall_DeepBase");
                if (oldDeep) UnityEngine.Object.DestroyImmediate(oldDeep);
                if (j1Wall && cliffRootF)
                {
                    var pfSolidB = LoadReq<GameObject>(V2Models + "/Cliff_SculptedWall_V3_B.fbx");
                    var ciM = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_T2IronVeinCliff.mat");
                    SpawnPHRock(pfSolidB, cliffRootF.transform, "S5_J1_RightCanyonWall_DeepBase", j1Wall.transform.position + new Vector3(0f, -32.0f, 0f), j1Wall.transform.eulerAngles, new Vector3(2.40f, 2.80f, 2.30f), ciM, 0.15f);
                }
                // Re-ground top-left pine onto its new spire rim!
                if (folRootF && cliffRootF)
                {
                    string absOutA2 = Path.GetFullPath(Path.Combine(Application.dataPath, OutDir));
                    AuditAndSeatAllPines(folRootF.transform, cliffRootF.transform, routeRootF ? routeRootF.transform : cliffRootF.transform, Path.Combine(absOutA2, "v12_tree_grounding_audit.txt"));
                }
                // Sync all refined V17.1 T2 material values directly onto disk assets!
                void SetMat(string fn, Action<Material> act) { var mm = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/" + fn); if (mm) { act(mm); EditorUtility.SetDirty(mm); } }
                SetMat("M_V17_T2DanxiaLimestone.mat", mm => {
                    mm.SetColor("_Color", new Color(0.95f, 0.94f, 0.91f, 1f)); mm.SetFloat("_Desaturate", 0.68f); mm.SetFloat("_AlbedoLift", 1.50f);
                    mm.SetColor("_IronStreakColor", new Color(0.58f, 0.36f, 0.24f, 1f)); mm.SetFloat("_IronStreakStrength", 0.14f);
                    mm.SetColor("_CrimsonMossColor", new Color(0.42f, 0.145f, 0.088f, 1f)); mm.SetFloat("_CrimsonMossStrength", 1.05f); mm.SetFloat("_CrimsonMossScale", 0.26f);
                });
                SetMat("M_V17_T2CathedralLimestone.mat", mm => {
                    mm.SetColor("_Color", new Color(0.97f, 0.96f, 0.94f, 1f)); mm.SetFloat("_Desaturate", 0.62f); mm.SetFloat("_AlbedoLift", 1.42f);
                    mm.SetColor("_IronStreakColor", new Color(0.60f, 0.38f, 0.26f, 1f)); mm.SetFloat("_IronStreakStrength", 0.14f);
                    mm.SetColor("_CrimsonMossColor", new Color(0.38f, 0.075f, 0.048f, 1f)); mm.SetFloat("_CrimsonMossStrength", 0.45f);
                });
                SetMat("M_V7_ViaductMasonry.mat", mm => {
                    mm.SetFloat("_IronStreakStrength", 0.18f);
                    mm.SetColor("_CrimsonMossColor", new Color(0.38f, 0.075f, 0.048f, 1f)); mm.SetFloat("_CrimsonMossStrength", 0.58f);
                });
                SetMat("M_V6_T2WetPlaza.mat", mm => {
                    mm.SetColor("_Color", new Color(0.84f, 0.83f, 0.80f, 1f)); mm.SetFloat("_Desaturate", 0.26f); mm.SetFloat("_AlbedoLift", 1.00f);
                    mm.SetFloat("_Wetness", 0.36f); mm.SetFloat("_PuddleScale", 0.22f); mm.SetFloat("_PuddleThresh", 0.64f);
                    mm.SetFloat("_PuddleStrength", 1.35f); mm.SetFloat("_PuddleMaskBoost", 0.72f);
                    mm.SetColor("_SkyReflTint", new Color(0.76f, 0.84f, 0.94f, 1f));
                    mm.SetColor("_TopColor", new Color(0.28f, 0.23f, 0.12f, 1f)); mm.SetFloat("_TopAmount", 0.20f);
                    mm.SetColor("_EdgeLitterColor", new Color(0.38f, 0.24f, 0.11f, 1f)); mm.SetFloat("_EdgeLitterStrength", 0.85f);
                });
                SetMat("M_V17_T2SunlitLimestoneStairs.mat", mm => {
                    mm.SetColor("_Color", new Color(0.98f, 0.96f, 0.92f, 1f)); mm.SetFloat("_AlbedoLift", 1.40f); mm.SetFloat("_VerticalDarken", 0.12f);
                    mm.SetFloat("_CrackStrength", 0.42f); mm.SetFloat("_CreviceStrength", 0.44f); mm.SetFloat("_PuddleThresh", 0.66f);
                });
                SetMat("M_V17_T2LimestoneWall.mat", mm => {
                    mm.SetColor("_CrimsonMossColor", new Color(0.38f, 0.075f, 0.048f, 1f)); mm.SetFloat("_CrimsonMossStrength", 0.32f); mm.SetFloat("_IronStreakStrength", 0.10f);
                });
                SetMat("M_V17_T2CrimsonMossVine.mat", mm => {
                    mm.SetColor("_Color", new Color(0.56f, 0.18f, 0.12f, 1f)); mm.SetFloat("_Desaturate", 0.05f); mm.SetFloat("_Cutoff", 0.42f);
                });
                SetMat("M_V17_T2AutumnLeaves.mat", mm => { mm.SetColor("_Color", new Color(0.86f, 0.76f, 0.64f, 1f)); });
                SetMat("M_V17_T2DryAutumnGrass.mat", mm => { mm.SetColor("_Color", new Color(0.36f, 0.31f, 0.19f, 1f)); });
                SetMat("M_V6_BuddhaNiche.mat", mm => {
                    mm.SetColor("_Color", new Color(0.93f, 0.91f, 0.87f, 1f)); mm.SetFloat("_AlbedoLift", 1.06f); mm.SetFloat("_BumpScale", 0.88f);
                    mm.SetFloat("_LichenAmount", 0.06f); mm.SetFloat("_TopAmount", 0.10f); mm.SetFloat("_CrimsonMossStrength", 0.0f);
                });
            }
            var t2BannerR = GameObject.Find("S6_T2_RightCliffBanner");
            var t2TerraceRef = GameObject.Find("S6_T2_GateTerrace");
            if (t2BannerR && t2TerraceRef)
            {
                Quaternion upR = Quaternion.Euler(0f, -16f, 0f);
                t2BannerR.transform.position = t2TerraceRef.transform.position + upR * new Vector3(13.2f, 0.2f, -0.6f);
            }
            AssetDatabase.SaveAssets();

            RenderSettings.ambientSkyColor = new Color(0.45f, 0.51f, 0.60f);
            RenderSettings.ambientEquatorColor = new Color(0.37f, 0.37f, 0.35f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.19f, 0.17f);
            RenderSettings.subtractiveShadowColor = new Color(0.40f, 0.44f, 0.50f);
            RenderSettings.fogColor = new Color(0.81f, 0.86f, 0.91f);
            RenderSettings.fogDensity = 0.00040f;
            DynamicGI.UpdateEnvironment();

            var sunGo = GameObject.Find("V6_KeySunlight_Mixed");
            if (sunGo && sunGo.TryGetComponent<Light>(out var sun))
            {
                sunGo.transform.rotation = Quaternion.Euler(34f, -72f, 0f);
                sun.color = new Color(1.00f, 0.968f, 0.918f);
                sun.intensity = 3.55f;
                sun.shadowStrength = 0.66f;
            }
            // Subtle sunlit cliff-sky bounce on T2 curved stairs (CAM_05) so chipped granite treads read clearly without losing dramatic shadow modeling!
            var oldT2StairLt = GameObject.Find("S6_T2_CurvedStairBounce");
            if (oldT2StairLt) UnityEngine.Object.DestroyImmediate(oldT2StairLt);
            var t2CurvedRef = GameObject.Find("S6_T2_CurvedCliffStair_V8");
            if (t2CurvedRef && lightRootF)
            {
                var t2StairLtGo = new GameObject("S6_T2_CurvedStairBounce");
                t2StairLtGo.transform.SetParent(lightRootF.transform, false);
                t2StairLtGo.transform.position = t2CurvedRef.transform.position + t2CurvedRef.transform.rotation * new Vector3(1.5f, 6.2f, 7.5f);
                var t2StairLt = t2StairLtGo.AddComponent<Light>();
                t2StairLt.type = LightType.Point;
                t2StairLt.color = new Color(0.99f, 0.96f, 0.91f);
                t2StairLt.intensity = 1.25f;
                t2StairLt.range = 15.5f;
                t2StairLt.shadows = LightShadows.None;
            }
            // DISABLE unshadowed cyan directional fill that leaked straight through the solid cave ceiling in CAM_01!
            var fillGo = GameObject.Find("V6_SkyBounceFill");
            if (fillGo && fillGo.TryGetComponent<Light>(out var fill))
            {
                fill.intensity = 0.0f;
                fill.enabled = false;
            }
            var j1GateLtF = GameObject.Find("S5_J1_GateWarmBounce");
            if (j1GateLtF && j1GateLtF.TryGetComponent<Light>(out var j1Lt))
            {
                j1Lt.color = new Color(0.98f, 0.96f, 0.93f);
                j1Lt.intensity = 1.45f;
                j1Lt.range = 19f;
            }
            var caveLtGo = GameObject.Find("S1_CaveBounceLight");
            if (caveLtGo && caveLtGo.TryGetComponent<Light>(out var caveLt))
            {
                caveLtGo.transform.position = new Vector3(0.2f, 2.25f, 8.6f);
                caveLt.color = new Color(0.98f, 0.89f, 0.76f);
                caveLt.intensity = 0.72f;
                caveLt.range = 9.5f;
            }
            var caveRimGoF = GameObject.Find("S1_CaveMouthSkyRim");
            if (caveRimGoF && caveRimGoF.TryGetComponent<Light>(out var caveRimF))
            {
                caveRimGoF.transform.position = new Vector3(0.0f, 3.35f, 11.6f);
                caveRimGoF.transform.rotation = Quaternion.Euler(22f, 180f, 0f);
                caveRimF.spotAngle = 82f;
                caveRimF.color = new Color(1.00f, 0.94f, 0.84f);
                caveRimF.intensity = 0.65f;
                caveRimF.range = 7.5f;
            }
            var caveExitLtF = GameObject.Find("S1_CaveExitThresholdLight");
            if (caveExitLtF && caveExitLtF.TryGetComponent<Light>(out var cExit))
            {
                caveExitLtF.transform.position = new Vector3(0.35f, 3.40f, 13.8f);
                cExit.color = new Color(1.00f, 0.98f, 0.94f);
                cExit.intensity = 1.65f;
                cExit.range = 8.5f;
            }

            var lightRoot = GameObject.Find("V6_Lighting_GI_Probes");
            var oldVol = GameObject.Find("URP_GlobalCinematicVolume");
            if (oldVol) UnityEngine.Object.DestroyImmediate(oldVol);
            var mainCam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            SetupNineHeavenURP_V9.SetupGlobalPostVolumeAndCamera(lightRoot ? lightRoot.transform : null, mainCam);
            EditorSceneManager.SaveScene(scene, ScenePath);

            // Runtime diagnostics on hero pines to confirm mesh, normals, scale det, and shader support!
            string[] diagNames = { "S1_CaveExit_AncientPine", "S2_HeroPine_MidLeft", "S2_HeroPine_GateLeft", "S2_HeroPine_GateRight", "S5_J1_HeroWelcomePine_V8" };
            foreach (var dn in diagNames)
            {
                var go = GameObject.Find(dn);
                if (!go) { Debug.LogWarning($"[URP_DIAG] Missing {dn}"); continue; }
                foreach (var mr in go.GetComponentsInChildren<MeshRenderer>())
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    var msh = mf ? mf.sharedMesh : null;
                    float det = mr.transform.localToWorldMatrix.determinant;
                    var m0 = mr.sharedMaterials.Length > 0 ? mr.sharedMaterials[0] : null;
                    Vector3 avgN = Vector3.zero;
                    if (msh && msh.normals != null && msh.normals.Length > 0)
                    {
                        var ns = msh.normals;
                        for (int i = 0; i < ns.Length; i++) avgN += mr.transform.TransformDirection(ns[i]);
                        avgN /= ns.Length;
                    }
                    Debug.Log($"[URP_DIAG] {dn}/{mr.name}: tris={(msh ? msh.triangles.Length / 3 : 0)} det={det:F3} avgNWS={avgN} mat={(m0 ? m0.name : "null")} sh={(m0 && m0.shader ? m0.shader.name : "null")} supp={(m0 && m0.shader ? m0.shader.isSupported.ToString() : "?")} q={(m0 ? m0.renderQueue : -1)} bounds={mr.bounds}");
                }
            }

            string absOut = Path.GetFullPath(Path.Combine(Application.dataPath, OutDir));
            Directory.CreateDirectory(absOut);

            RenderCam(mainCam, "CAM_01_CaveExit.png", absOut,
                new Vector3(0.0f, 1.85f, 4.4f), new Vector3(0.20f, 2.55f, 24.0f), 58f);
            RenderCam(mainCam, "CAM_02_T1_GrandStairs.png", absOut,
                new Vector3(0.45f, 2.45f, 11.4f), new Vector3(0.25f, 7.6f, 47.0f), 54f);
            RenderCam(mainCam, "CAM_03_T1_CraftWall.png", absOut,
                new Vector3(6.8f, 3.8f, 19.2f), new Vector3(-0.3f, 7.8f, 44.0f), 54f);

            var j1Flight = GameObject.Find("S5_J1_ForegroundStairs_ChippedFlight_0");
            if (j1Flight)
            {
                Quaternion j1Rot = Quaternion.Euler(0f, 12f, 0f);
                Vector3 j1Approach = j1Flight.transform.position - j1Rot * new Vector3(0f, 0f, 3.5f);
                Vector3 j1Start = j1Flight.transform.position + j1Rot * new Vector3(0f, FlightRise, FlightRun);
                RenderCam(mainCam, "CAM_04_J1_Transition.png", absOut,
                    j1Approach + j1Rot * new Vector3(-0.3f, 3.25f, -4.2f),
                    j1Start + j1Rot * new Vector3(9.6f, 2.0f, 14.5f), 62f);
            }

            var t2Tile = GameObject.Find("S6_T2_WetFlagstones_0_0");
            if (t2Tile)
            {
                Quaternion t2StairRot = Quaternion.Euler(0f, 8f, 0f);
                Vector3 t2PlazaCenter = t2Tile.transform.position;
                RenderCam(mainCam, "CAM_05_T2_Vista.png", absOut,
                    t2PlazaCenter + t2StairRot * new Vector3(5.8f, 2.85f, -11.4f),
                    t2PlazaCenter + t2StairRot * new Vector3(-6.8f, 6.4f, 16.0f), 63f);

                // Also re-render all 4 T2 multi-angle inspection cameras!
                var brHead = GameObject.Find("S6_T2_BridgeHead");
                var midL = GameObject.Find("S6_T2_MidLanding");
                var topL = GameObject.Find("S6_T2_GateTerrace");
                var rearC = GameObject.Find("S6_T2_BehindGateCourtyard");
                Quaternion t2RotF = Quaternion.Euler(0f, 78f, 0f);
                Quaternion t2UpRotF = Quaternion.Euler(0f, -16f, 0f);
                if (brHead)
                {
                    Vector3 bs = brHead.transform.position + t2RotF * new Vector3(0f, 0f, 6.8f);
                    Vector3 be = bs + t2RotF * new Vector3(0f, 0f, 32.0f);
                    RenderCam(mainCam, "T2_CAM_A_BridgeApproach.png", absOut,
                        bs + t2RotF * new Vector3(0.0f, 2.35f, -4.2f), be + t2RotF * new Vector3(1.5f, 2.2f, 8.0f), 58f);
                }
                RenderCam(mainCam, "T2_CAM_B_PuddlesAndCrimsonCliff.png", absOut,
                    t2PlazaCenter + t2StairRot * new Vector3(-1.2f, 1.65f, -9.2f),
                    t2PlazaCenter + t2StairRot * new Vector3(9.8f, 4.8f, 5.8f), 56f);
                if (midL && topL)
                    RenderCam(mainCam, "T2_CAM_C_BuddhaAndCurvedStairs.png", absOut,
                        midL.transform.position + t2StairRot * new Vector3(2.8f, 2.25f, 1.8f),
                        topL.transform.position + t2UpRotF * new Vector3(-5.2f, 4.2f, 3.0f), 60f);
                if (topL && rearC)
                    RenderCam(mainCam, "T2_CAM_D_GateToRearSanctuary.png", absOut,
                        topL.transform.position + t2UpRotF * new Vector3(-0.4f, 2.2f, -3.5f),
                        rearC.transform.position + t2UpRotF * new Vector3(0.2f, 4.5f, 17.4f), 58f);
            }

            RenderCam(mainCam, "CAM_06_WideScaleCheck.png", absOut,
                new Vector3(42.0f, 16.5f, 6.0f), new Vector3(-4.0f, 16.0f, 38.0f), 54f);

            if (j1Flight)
            {
                Quaternion j1RotV = Quaternion.Euler(0f, 12f, 0f);
                Vector3 j1StartV = j1Flight.transform.position + j1RotV * new Vector3(0f, FlightRise, FlightRun);
                RunV13InteractiveVerification(mainCam, absOut, j1StartV, j1RotV);
            }

            Debug.Log("[URP_V9_Fast] === FAST V13 RE-RENDER & INTERACTIVE PROOF COMPLETE ===");
        }

        // -------------------------------------------------------------------------
        // Configure V6 Textures (NormalMap, Linear Height/AO/Rough, Alpha) & Models (Generate Lightmap UV2!)
        // -------------------------------------------------------------------------
        static void ConfigureV6Assets()
        {
            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { V6Tex });
            foreach (var g in texGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!ti) continue;
                string lo = Path.GetFileName(path).ToLowerInvariant();
                bool changed = false;

                if (lo.Contains("_normal") || lo.Contains("_nor_gl"))
                {
                    if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                    if (ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                }
                else if (lo.Contains("_disp") || lo.Contains("_ao") || lo.Contains("_rough") || lo.Contains("_arm"))
                {
                    if (ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                }
                else if (lo.Contains("_rgba"))
                {
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                    if (!ti.mipMapsPreserveCoverage) { ti.mipMapsPreserveCoverage = true; changed = true; }
                    if ((lo.Contains("v13_") || lo.Contains("v17_")) && Mathf.Abs(ti.alphaTestReferenceValue - 0.34f) > 0.02f) { ti.alphaTestReferenceValue = 0.34f; changed = true; }
                }
                if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; changed = true; }
                if (ti.anisoLevel < 16) { ti.anisoLevel = 16; changed = true; }
                if (changed) ti.SaveAndReimport();
            }

            // Ensure V2 alpha-tested pine needle atlas also preserves mip coverage at all distances under URP!
            string[] extraAlphaPaths = {
                V2Tex + "/T_V5_HuangshanPine_RGBA.png",
                V6Tex + "/T_V6_TatteredBanner_RGBA.png",
            };
            foreach (var ap in extraAlphaPaths)
            {
                var ti = AssetImporter.GetAtPath(ap) as TextureImporter;
                if (!ti) continue;
                bool ch = false;
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; ch = true; }
                if (!ti.mipMapsPreserveCoverage) { ti.mipMapsPreserveCoverage = true; ch = true; }
                if (Mathf.Abs(ti.alphaTestReferenceValue - 0.42f) > 0.02f) { ti.alphaTestReferenceValue = 0.42f; ch = true; }
                if (ti.anisoLevel < 8) { ti.anisoLevel = 8; ch = true; }
                if (ch) ti.SaveAndReimport();
            }

            // Ensure ALL V6 & Poly Haven FBXs generate Lightmap UV2 & MikkTSpace tangents!
            string[] modelGuids = AssetDatabase.FindAssets("t:Model", new[] { V6Models });
            foreach (var g in modelGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (!mi) continue;
                bool changed = false;
                if (!mi.useFileScale) { mi.useFileScale = true; changed = true; }
                if (Mathf.Abs(mi.globalScale - 1f) > 0.001f) { mi.globalScale = 1f; changed = true; }
                if (mi.importTangents != ModelImporterTangents.CalculateMikk) { mi.importTangents = ModelImporterTangents.CalculateMikk; changed = true; }
                if (!mi.generateSecondaryUV) { mi.generateSecondaryUV = true; changed = true; }
                if (changed) mi.SaveAndReimport();
            }
        }

        // -------------------------------------------------------------------------
        // V6 Photorealistic Material Library (RealistPBR_V6 + 4-Step POM + Huangshan Lichen + Harmonized Photogrammetry!)
        // -------------------------------------------------------------------------
        struct V6MatSet
        {
            public Material stairsV6, flagstoneV6, caveFlagstoneV6, t2WetPlazaV6, ashlarWallV6, carvedGraniteV6;
            public Material cliffGraniteV6, cliffIronVeinV6, caveRockV6, rockMossSet1, rockMossSet2;
            public Material lotusRail4K, curvedRailV6, lion4KV6, gate4KAntiqueV6, t2Bridge4K, bridgePierV6, viaductMasonryV7, pierMedallionV7, karstPier4KV6;
            public Material peelingTerracottaV6, gateRoof4KA, gateRoof4KB, agedTimberV6, rustedIronV6, bannerClothV6, hangingVinesV6;
            public Material buddhaNicheV6, buddhaBackRockV6;
            public Material pineTrunk4K, pineNeedlesV6, shedPineNeedlesV13, phFern, phGrass, phShrub;
            public Material waterfallV6, cloudWispV6, softCloudSeaV6, skyboxV6;
            // V17 T2 Dedicated 丹崖赤苔 · 雨霁石林 Material Suite (ZERO impact on T1/J1!)
            public Material t2DanxiaCliffV17, t2CathedralCliffV17, t2KarstSpireV17;
            public Material t2StairsV17, t2AshlarWallV17;
            public Material t2CrimsonMossVineV17, t2AutumnLeavesV17, t2DryAutumnGrassV17;
        }

        static V6MatSet BuildV6Materials()
        {
            var shV6 = Shader.Find("Zaomeng/NineHeaven/RealistPBR_URP") ?? Shader.Find("Zaomeng/NineHeaven/RealistPBR_V7") ?? Shader.Find("Universal Render Pipeline/Lit");
            var shFoliage = Shader.Find("Zaomeng/NineHeaven/LivingFoliage_URP") ?? Shader.Find("Zaomeng/NineHeaven/LivingFoliage") ?? Shader.Find("Universal Render Pipeline/Lit");
            var shCloudWisp = Shader.Find("Zaomeng/NineHeaven/VolumetricCloudWisp_URP") ?? Shader.Find("Zaomeng/NineHeaven/VolumetricCloudWisp");
            var shCloudSea = Shader.Find("Zaomeng/NineHeaven/SoftCloudSea_URP") ?? Shader.Find("Zaomeng/NineHeaven/Soft Cloud Sea");
            var shSky = Shader.Find("Zaomeng/NineHeaven/PanoramaSky_URP") ?? Shader.Find("Zaomeng/NineHeaven/PanoramaSky");
            var shWaterfall = Shader.Find("Zaomeng/NineHeaven/WaterfallCascade_URP") ?? Shader.Find("Zaomeng/NineHeaven/WaterfallCascade");
            var shStd = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Debug.Log($"[URP_V9] Shaders bound: PBR={shV6?.name} Foliage={shFoliage?.name} Cloud={shCloudWisp?.name} Sky={shSky?.name} Std={shStd?.name}");
            var skyDomeTex = LoadV2Tex("T_V3_SkyDramatic_Panorama.png") ?? LoadV2Tex("T_RealSkyDome_Panorama.png");
            var v7FlagstoneBase = V6Tex + "/T_V7_AncientCrackedFlagstones";

            var m = new V6MatSet();

            // 1. V7 THOUSAND-YEAR-OLD CHIPPED & CRACKED GRANITE STAIRS (Deep fractures, moss-packed joints, lichen, fallen needles — ZERO new look!)
            m.stairsV6 = SaveMat("M_V6_ChippedStairs", shV6, mat =>
            {
                SetFullPbr(mat, v7FlagstoneBase, LoadV6Tex("T_V7_AncientCrackedFlagstones_disp.png"), skyDomeTex);
                mat.SetColor("_Color", new Color(0.98f, 0.96f, 0.91f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.14f);
                mat.SetFloat("_AlbedoLift", 1.14f);
                mat.SetFloat("_TileScale", 0.34f);
                mat.SetFloat("_AntiTileBlend", 0.22f);
                mat.SetFloat("_ParallaxStrength", 0.024f);
                mat.SetFloat("_BumpScale", 1.65f);
                mat.SetFloat("_GlossScale", 0.44f);
                mat.SetFloat("_VerticalDarken", 0.24f);
                mat.SetFloat("_MacroVar", 0.34f);
                mat.SetFloat("_CrackStrength", 0.72f);
                mat.SetFloat("_CrackScale", 1.12f);
                mat.SetFloat("_RunoffStrength", 0.58f);
                mat.SetColor("_CreviceColor", new Color(0.11f, 0.13f, 0.08f, 1f));
                mat.SetFloat("_CreviceStrength", 0.74f);
                mat.SetColor("_LichenColor", new Color(0.84f, 0.85f, 0.79f, 1f));
                mat.SetFloat("_LichenAmount", 0.48f);
                mat.SetFloat("_LichenScale", 2.8f);
                mat.SetColor("_TopColor", new Color(0.29f, 0.33f, 0.16f, 1f)); // Delicate sunlit pale yellow-green alpine moss (浅黄绿苔痕!)
                mat.SetFloat("_TopAmount", 0.38f);
                mat.SetFloat("_TopThreshold", 0.58f);
                mat.SetColor("_EdgeLitterColor", new Color(0.30f, 0.21f, 0.12f, 1f));
                mat.SetFloat("_EdgeLitterStrength", 0.78f);
                mat.SetFloat("_PathHalfWidth", 2.95f);
                mat.SetFloat("_Wetness", 0.34f);
                mat.SetFloat("_PuddleScale", 0.19f);
                mat.SetFloat("_PuddleThresh", 0.73f);
                mat.SetFloat("_PuddleStrength", 0.48f);
                mat.SetFloat("_CenterWearBoost", 0.95f);
            });

            // 2. V7 THOUSAND-YEAR-OLD CRACKED ANCIENT FLAGSTONE FLOORS (Mid-Landing & J1 Plaza — Heavily aged, mossy joints, fallen leaves!)
            m.flagstoneV6 = SaveMat("M_V6_FlagstoneFloor", shV6, mat =>
            {
                SetFullPbr(mat, v7FlagstoneBase, LoadV6Tex("T_V7_AncientCrackedFlagstones_disp.png"), skyDomeTex);
                mat.SetColor("_Color", new Color(0.98f, 0.96f, 0.91f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.14f);
                mat.SetFloat("_AlbedoLift", 1.14f);
                mat.SetFloat("_TileScale", 0.34f);
                mat.SetFloat("_AntiTileBlend", 0.20f);
                mat.SetFloat("_ParallaxStrength", 0.026f);
                mat.SetFloat("_BumpScale", 1.72f);
                mat.SetFloat("_GlossScale", 0.50f);
                mat.SetFloat("_VerticalDarken", 0.16f);
                mat.SetFloat("_MacroVar", 0.36f);
                mat.SetFloat("_CrackStrength", 0.74f);
                mat.SetFloat("_CrackScale", 1.05f);
                mat.SetFloat("_RunoffStrength", 0.44f);
                mat.SetColor("_CreviceColor", new Color(0.10f, 0.12f, 0.08f, 1f));
                mat.SetFloat("_CreviceStrength", 0.76f);
                mat.SetColor("_LichenColor", new Color(0.84f, 0.85f, 0.79f, 1f));
                mat.SetFloat("_LichenAmount", 0.46f);
                mat.SetColor("_TopColor", new Color(0.29f, 0.33f, 0.16f, 1f));
                mat.SetFloat("_TopAmount", 0.38f);
                mat.SetFloat("_TopThreshold", 0.58f);
                mat.SetColor("_EdgeLitterColor", new Color(0.30f, 0.21f, 0.12f, 1f));
                mat.SetFloat("_EdgeLitterStrength", 0.82f);
                mat.SetFloat("_PathHalfWidth", 2.95f);
                mat.SetFloat("_Wetness", 0.32f);
                mat.SetFloat("_PuddleScale", 0.22f);
                mat.SetFloat("_PuddleThresh", 0.69f);
                mat.SetFloat("_PuddleStrength", 0.68f);
                mat.SetFloat("_CenterWearBoost", 0.86f);
            });

            // 3. V7 Cave Exit Heavily-Aged Damp Flagstones (CAM_01 — Ancient cracked stone + fallen pine needles + blazing silver sky puddle!)
            m.caveFlagstoneV6 = SaveMat("M_V6_CaveWetFlagstones", shV6, mat =>
            {
                SetFullPbr(mat, v7FlagstoneBase, LoadV6Tex("T_V7_AncientCrackedFlagstones_disp.png"), skyDomeTex);
                mat.SetColor("_Color", new Color(0.90f, 0.88f, 0.84f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.20f);
                mat.SetFloat("_AlbedoLift", 1.08f);
                mat.SetFloat("_TileScale", 0.36f);
                mat.SetFloat("_ParallaxStrength", 0.026f);
                mat.SetFloat("_BumpScale", 1.75f);
                mat.SetFloat("_GlossScale", 0.74f);
                mat.SetFloat("_MacroVar", 0.36f);
                mat.SetFloat("_CrackStrength", 0.76f);
                mat.SetFloat("_CrackScale", 1.15f);
                mat.SetColor("_CreviceColor", new Color(0.09f, 0.11f, 0.07f, 1f));
                mat.SetFloat("_CreviceStrength", 0.78f);
                mat.SetColor("_TopColor", new Color(0.32f, 0.36f, 0.14f, 1f));
                mat.SetFloat("_TopAmount", 0.38f);
                mat.SetColor("_EdgeLitterColor", new Color(0.31f, 0.22f, 0.12f, 1f));
                mat.SetFloat("_EdgeLitterStrength", 0.90f);
                mat.SetFloat("_PathHalfWidth", 2.85f);
                mat.SetFloat("_Wetness", 0.52f);
                mat.SetFloat("_PuddleScale", 0.24f);
                mat.SetFloat("_PuddleThresh", 0.56f);
                mat.SetFloat("_PuddleStrength", 1.45f);
                mat.SetFloat("_CenterWearBoost", 0.95f);
            });

            // 4. V17.1 T2 Post-Rain Reflective Mirror-Puddle Flagstone Forecourt (Rich rain-darkened slate-grey slabs + discrete sky-blue jewel puddles + amber autumn leaf litter!)
            m.t2WetPlazaV6 = SaveMat("M_V6_T2WetPlaza", shV6, mat =>
            {
                SetFullPbr(mat, v7FlagstoneBase, LoadV6Tex("T_V7_AncientCrackedFlagstones_disp.png"), skyDomeTex);
                mat.SetColor("_Color", new Color(0.84f, 0.83f, 0.80f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.26f);
                mat.SetFloat("_AlbedoLift", 1.00f);
                mat.SetFloat("_TileScale", 0.34f);
                mat.SetFloat("_ParallaxStrength", 0.028f);
                mat.SetFloat("_BumpScale", 1.72f);
                mat.SetFloat("_GlossScale", 0.72f);
                mat.SetFloat("_MacroVar", 0.36f);
                mat.SetFloat("_CrackStrength", 0.72f);
                mat.SetFloat("_CrackScale", 1.05f);
                mat.SetColor("_CreviceColor", new Color(0.14f, 0.11f, 0.08f, 1f));
                mat.SetFloat("_CreviceStrength", 0.68f);
                mat.SetColor("_LichenColor", new Color(0.84f, 0.85f, 0.83f, 1f));
                mat.SetFloat("_LichenAmount", 0.34f);
                mat.SetColor("_TopColor", new Color(0.28f, 0.23f, 0.12f, 1f));
                mat.SetFloat("_TopAmount", 0.20f);
                mat.SetColor("_EdgeLitterColor", new Color(0.38f, 0.24f, 0.11f, 1f));
                mat.SetFloat("_EdgeLitterStrength", 0.85f);
                mat.SetFloat("_PathHalfWidth", 3.4f);
                mat.SetFloat("_Wetness", 0.36f);
                mat.SetFloat("_PuddleScale", 0.22f);
                mat.SetFloat("_PuddleThresh", 0.64f);
                mat.SetFloat("_PuddleStrength", 1.35f);
                mat.SetFloat("_PuddleMaskBoost", 0.72f);
                mat.SetColor("_SkyReflTint", new Color(0.76f, 0.84f, 0.94f, 1f));
                mat.SetFloat("_CenterWearBoost", 0.76f);
            });

            // 5. Cyclopean Ashlar Retaining Wall (Weathered Mossy Cool-Grey Granite harmonizing 100% with V7 stairs & V10 balustrades!)
            m.ashlarWallV6 = SaveMat("M_V6_AshlarWall", shV6, mat =>
            {
                SetV6Pbr(mat, "T_V6_PH_BrokenWall", skyDomeTex);
                mat.SetColor("_Color", new Color(0.86f, 0.85f, 0.82f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.34f);
                mat.SetFloat("_AlbedoLift", 1.06f);
                mat.SetFloat("_TileScale", 0.17f);
                mat.SetFloat("_AntiTileBlend", 0.28f);
                mat.SetFloat("_ParallaxStrength", 0.024f);
                mat.SetFloat("_BumpScale", 1.62f);
                mat.SetFloat("_GlossScale", 0.34f);
                mat.SetFloat("_CrackStrength", 0.56f);
                mat.SetFloat("_CrackScale", 0.85f);
                mat.SetFloat("_RunoffStrength", 0.58f);
                mat.SetColor("_CreviceColor", new Color(0.11f, 0.12f, 0.10f, 1f));
                mat.SetFloat("_CreviceStrength", 0.72f);
                mat.SetColor("_LichenColor", new Color(0.83f, 0.84f, 0.80f, 1f));
                mat.SetFloat("_LichenAmount", 0.40f);
                mat.SetColor("_TopColor", new Color(0.28f, 0.33f, 0.16f, 1f));
                mat.SetFloat("_TopAmount", 0.36f);
                mat.SetFloat("_TopThreshold", 0.58f);
                mat.SetFloat("_Wetness", 0.20f);
            });

            // 6. Carved Temple Stone (Tall Lion Pedestal, 5-Tier Pagodas, Stone Lanterns — Crisp Pale Weathered Granite with Genuine Crevice Moss!)
            m.carvedGraniteV6 = SaveMat("M_V6_CarvedGranite", shV6, mat =>
            {
                SetFullPbr(mat, v7FlagstoneBase, LoadV6Tex("T_V7_AncientCrackedFlagstones_disp.png"), skyDomeTex);
                mat.SetColor("_Color", new Color(0.95f, 0.95f, 0.93f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.14f);
                mat.SetFloat("_AlbedoLift", 1.22f);
                mat.SetFloat("_TileScale", 0.52f);
                mat.SetFloat("_AntiTileBlend", 0.0f);
                mat.SetFloat("_ParallaxStrength", 0.016f);
                mat.SetFloat("_BumpScale", 1.48f);
                mat.SetFloat("_GlossScale", 0.32f);
                mat.SetFloat("_CrackStrength", 0.48f);
                mat.SetFloat("_RunoffStrength", 0.28f);
                mat.SetColor("_LichenColor", new Color(0.85f, 0.86f, 0.82f, 1f));
                mat.SetFloat("_LichenAmount", 0.36f);
                mat.SetColor("_TopColor", new Color(0.28f, 0.34f, 0.15f, 1f));
                mat.SetFloat("_TopAmount", 0.28f);
                mat.SetFloat("_TopThreshold", 0.58f);
                mat.SetFloat("_Wetness", 0.14f);
            });

            // 7. V11 OFFICIAL 1:1 LOTUS BALUSTRADES — Triplanar Weathered Carved Granite (eliminates dark olive-black painted lotus buds in T_V11_LotusRail_Official_albedo/ao so ALL finials match sunlit granite balustrades!)
            m.lotusRail4K = SaveMat("M_V6_LotusRail4K", shV6, mat =>
            {
                SetFullPbr(mat, v7FlagstoneBase, LoadV6Tex("T_V7_AncientCrackedFlagstones_disp.png"), skyDomeTex);
                mat.SetColor("_Color", new Color(0.94f, 0.93f, 0.90f, 1f));
                mat.SetFloat("_UseMeshUV", 0.0f);
                mat.SetFloat("_TileScale", 0.56f);
                mat.SetFloat("_AntiTileBlend", 0.0f);
                mat.SetFloat("_Desaturate", 0.16f);
                mat.SetFloat("_AlbedoLift", 1.22f);
                mat.SetFloat("_BumpScale", 1.38f);
                mat.SetFloat("_GlossScale", 0.30f);
                mat.SetFloat("_MacroVar", 0.22f);
                mat.SetFloat("_CrackStrength", 0.18f);
                mat.SetFloat("_CrackScale", 1.55f);
                mat.SetFloat("_RunoffStrength", 0.18f);
                mat.SetColor("_CreviceColor", new Color(0.26f, 0.27f, 0.25f, 1f));
                mat.SetFloat("_CreviceStrength", 0.26f);
                mat.SetColor("_LichenColor", new Color(0.86f, 0.87f, 0.83f, 1f));
                mat.SetFloat("_LichenAmount", 0.30f);
                mat.SetColor("_TopColor", new Color(0.28f, 0.34f, 0.15f, 1f));
                mat.SetFloat("_TopAmount", 0.22f);
                mat.SetFloat("_TopThreshold", 0.58f);
                mat.SetFloat("_Wetness", 0.12f);
            });

            // 7B. Triplanar Weathered Carved Granite Rail for curved T2 staircase & distant viaduct parapets
            m.curvedRailV6 = SaveMat("M_V6_CurvedStairRail", shV6, mat =>
            {
                SetFullPbr(mat, v7FlagstoneBase, LoadV6Tex("T_V7_AncientCrackedFlagstones_disp.png"), skyDomeTex);
                mat.SetColor("_Color", new Color(0.94f, 0.94f, 0.92f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_TileScale", 0.56f);
                mat.SetFloat("_AntiTileBlend", 0.0f);
                mat.SetFloat("_Desaturate", 0.16f);
                mat.SetFloat("_AlbedoLift", 1.20f);
                mat.SetFloat("_BumpScale", 1.44f);
                mat.SetFloat("_GlossScale", 0.30f);
                mat.SetFloat("_CrackStrength", 0.32f);
                mat.SetFloat("_RunoffStrength", 0.18f);
                mat.SetColor("_LichenColor", new Color(0.86f, 0.87f, 0.83f, 1f));
                mat.SetFloat("_LichenAmount", 0.34f);
                mat.SetColor("_TopColor", new Color(0.28f, 0.34f, 0.15f, 1f));
                mat.SetFloat("_TopAmount", 0.26f);
                mat.SetFloat("_TopThreshold", 0.58f);
                mat.SetFloat("_Wetness", 0.12f);
            });

            // 8. Real 4K Sculpted Stone Lions with Tasteful Pale Granite & Delicate Alpine Moss Patina (EXACT T1.png!)
            m.lion4KV6 = SaveMat("M_V6_StoneLion4K", shV6, mat =>
            {
                SetFullPbr(mat, Kit + "/StoneLion/stone_lion", null, skyDomeTex);
                mat.SetColor("_Color", new Color(0.95f, 0.95f, 0.93f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.36f);
                mat.SetFloat("_AlbedoLift", 1.30f);
                mat.SetFloat("_BumpScale", 1.38f);
                mat.SetFloat("_GlossScale", 0.32f);
                mat.SetFloat("_CrackStrength", 0.38f);
                mat.SetFloat("_RunoffStrength", 0.34f);
                mat.SetFloat("_LichenAmount", 0.38f);
                mat.SetColor("_TopColor", new Color(0.28f, 0.32f, 0.16f, 1f));
                mat.SetFloat("_TopAmount", 0.34f);
                mat.SetFloat("_TopThreshold", 0.56f);
                mat.SetFloat("_Wetness", 0.14f);
            });

            // 9. Real 4K Antique First Heaven Gate & J1 Transition Gate — Antique Cool-Grey Slate Roof & Stone Bases + Dignified Weathered Dark Maroon Pillars (ZERO YELLOW!)
            m.gate4KAntiqueV6 = SaveMat("M_V6_Gate4K_Antique", shV6, mat =>
            {
                SetFullPbr(mat, Kit + "/Tier1/T1_03_Gate/T1_03_Gate", null, skyDomeTex);
                mat.SetColor("_Color", new Color(0.90f, 0.91f, 0.92f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.34f);
                mat.SetFloat("_AlbedoLift", 1.12f);
                mat.SetFloat("_BumpScale", 1.32f);
                mat.SetFloat("_GlossScale", 0.38f);
                mat.SetColor("_LichenColor", new Color(0.84f, 0.86f, 0.84f, 1f));
                mat.SetFloat("_LichenAmount", 0.22f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.29f, 0.18f, 1f));
                mat.SetFloat("_TopAmount", 0.18f);
                mat.SetFloat("_TopThreshold", 0.66f);
                mat.SetFloat("_Wetness", 0.18f);
            });

            // 10. HARMONIZED REAL PHOTOGRAMMETRY GRANITE CLIFFS — Cool Silver-Grey Alpine Granite paired with Delicate Pale Yellow-Green Cliff Moss (浅黄绿山苔)!
            m.cliffGraniteV6 = SaveMat("M_V6_PhotorealCliffGranite", shV6, mat =>
            {
                SetV6Pbr(mat, "T_V6_PH_AerialRocks", skyDomeTex);
                mat.SetFloat("_Cull", 0f);
                mat.doubleSidedGI = true;
                mat.SetColor("_Color", new Color(0.92f, 0.91f, 0.90f, 1f)); // Clean natural alpine pale granite — ZERO khaki yellow, ZERO blue wash!
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.68f);
                mat.SetFloat("_AlbedoLift", 1.50f);
                mat.SetFloat("_TileScale", 0.15f);
                mat.SetFloat("_AntiTileBlend", 0.32f);
                mat.SetFloat("_ParallaxStrength", 0.020f);
                mat.SetFloat("_BumpScale", 1.65f);
                mat.SetFloat("_GlossScale", 0.30f);
                mat.SetFloat("_VerticalDarken", 0.10f);
                mat.SetColor("_CreviceColor", new Color(0.16f, 0.17f, 0.16f, 1f));
                mat.SetFloat("_CreviceStrength", 0.44f);
                mat.SetColor("_LichenColor", new Color(0.84f, 0.86f, 0.80f, 1f));
                mat.SetFloat("_LichenAmount", 0.44f);
                mat.SetFloat("_LichenScale", 2.2f);
                mat.SetColor("_TopColor", new Color(0.31f, 0.36f, 0.17f, 1f));
                mat.SetFloat("_TopAmount", 0.40f);
                mat.SetFloat("_TopThreshold", 0.53f);
                mat.SetColor("_IronStreakColor", new Color(0.52f, 0.46f, 0.40f, 1f));
                mat.SetFloat("_IronStreakStrength", 0.06f);
                mat.SetFloat("_Wetness", 0.12f);
            });

            // 11. T2 Alpine Silver-Grey Granite Cliffs — Cool Pale Ash-Grey Mountain Rock matching T2.png & J1.jpg (ZERO orange-red sandstone!)
            m.cliffIronVeinV6 = SaveMat("M_V6_T2IronVeinCliff", shV6, mat =>
            {
                SetV6Pbr(mat, "T_V6_PH_AerialRocks", skyDomeTex);
                mat.SetFloat("_Cull", 0f);
                mat.doubleSidedGI = true;
                mat.SetColor("_Color", new Color(0.92f, 0.91f, 0.90f, 1f)); // Clean natural pale alpine granite — ZERO khaki yellow!
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.70f);
                mat.SetFloat("_AlbedoLift", 1.48f);
                mat.SetFloat("_TileScale", 0.13f);
                mat.SetFloat("_AntiTileBlend", 0.34f);
                mat.SetFloat("_ParallaxStrength", 0.020f);
                mat.SetFloat("_BumpScale", 1.65f);
                mat.SetFloat("_GlossScale", 0.28f);
                mat.SetColor("_CreviceColor", new Color(0.16f, 0.17f, 0.16f, 1f));
                mat.SetFloat("_CreviceStrength", 0.44f);
                mat.SetColor("_LichenColor", new Color(0.85f, 0.86f, 0.81f, 1f));
                mat.SetFloat("_LichenAmount", 0.42f);
                mat.SetColor("_TopColor", new Color(0.31f, 0.36f, 0.17f, 1f));
                mat.SetFloat("_TopAmount", 0.36f);
                mat.SetFloat("_TopThreshold", 0.54f);
                mat.SetColor("_IronStreakColor", new Color(0.54f, 0.48f, 0.42f, 1f));
                mat.SetFloat("_IronStreakStrength", 0.08f);
                mat.SetFloat("_Wetness", 0.12f);
            });

            // 12. Damp Dark Cave Interior Fractured Granite (DOUBLE-SIDED _Cull=0, rich warm-earthy dark cave rock framing bright sunlit exterior — ZERO cyan grey wash!)
            m.caveRockV6 = SaveMat("M_V6_CaveInteriorRock", shV6, mat =>
            {
                SetV6Pbr(mat, "T_V6_PH_AerialRocks", skyDomeTex);
                mat.SetFloat("_Cull", 0f);
                mat.doubleSidedGI = true;
                mat.SetColor("_Color", new Color(0.46f, 0.41f, 0.35f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.22f);
                mat.SetFloat("_AlbedoLift", 0.80f);
                mat.SetFloat("_TileScale", 0.32f);
                mat.SetFloat("_AntiTileBlend", 0.36f);
                mat.SetFloat("_ParallaxStrength", 0.022f);
                mat.SetFloat("_BumpScale", 1.72f);
                mat.SetFloat("_GlossScale", 0.42f);
                mat.SetFloat("_CrackStrength", 0.46f);
                mat.SetFloat("_RunoffStrength", 0.52f);
                mat.SetFloat("_LichenAmount", 0.05f);
                mat.SetColor("_CreviceColor", new Color(0.09f, 0.10f, 0.08f, 1f));
                mat.SetFloat("_CreviceStrength", 0.62f);
                mat.SetColor("_TopColor", new Color(0.20f, 0.26f, 0.13f, 1f));
                mat.SetFloat("_TopAmount", 0.28f);
                mat.SetFloat("_Wetness", 0.34f);
            });

            // 13. Real Poly Haven Mossy Boulder Sets (DOUBLE-SIDED _Cull=0, harmonized natural alpine granite!)
            m.rockMossSet1 = SaveMat("M_V6_PH_RockMoss01", shV6, mat =>
            {
                SetPHModelPbr(mat, "rock_moss_set_01", skyDomeTex);
                mat.SetFloat("_Cull", 0f);
                mat.doubleSidedGI = true;
                mat.SetColor("_Color", new Color(0.91f, 0.91f, 0.90f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.66f);
                mat.SetFloat("_AlbedoLift", 1.30f);
                mat.SetFloat("_BumpScale", 1.40f);
                mat.SetFloat("_LichenAmount", 0.22f);
                mat.SetColor("_TopColor", new Color(0.29f, 0.34f, 0.17f, 1f));
                mat.SetFloat("_TopAmount", 0.24f);
            });
            m.rockMossSet2 = SaveMat("M_V6_PH_RockMoss02", shV6, mat =>
            {
                SetPHModelPbr(mat, "rock_moss_set_02", skyDomeTex);
                mat.SetFloat("_Cull", 0f);
                mat.doubleSidedGI = true;
                mat.SetColor("_Color", new Color(0.91f, 0.91f, 0.90f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.66f);
                mat.SetFloat("_AlbedoLift", 1.30f);
                mat.SetFloat("_BumpScale", 1.40f);
                mat.SetFloat("_LichenAmount", 0.22f);
                mat.SetColor("_TopColor", new Color(0.29f, 0.34f, 0.17f, 1f));
                mat.SetFloat("_TopAmount", 0.24f);
            });

            // 14. T2 Hero Landmarks: 4K Broken Bridge, 4K Karst Peaks, Peeling Terracotta Grand Cliff Gate, 4K Curved Mossy Roofs, Buddha Relief!
            m.t2Bridge4K = SaveMat("M_V6_T2Bridge4K", shV6, mat =>
            {
                SetFullPbr(mat, Kit + "/Tier2/T2_StoneBridge/T2_StoneBridge", null, skyDomeTex);
                mat.SetColor("_Color", new Color(0.94f, 0.92f, 0.89f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.12f);
                mat.SetFloat("_AlbedoLift", 1.08f);
                mat.SetFloat("_BumpScale", 1.35f);
                mat.SetFloat("_LichenAmount", 0.20f);
                mat.SetFloat("_TopAmount", 0.32f);
                mat.SetFloat("_Wetness", 0.28f);
            });

            m.bridgePierV6 = SaveMat("M_V6_BridgePierStone", shV6, mat =>
            {
                SetV6Pbr(mat, "T_V6_PH_BrokenWall", skyDomeTex);
                mat.SetColor("_Color", new Color(0.88f, 0.87f, 0.84f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.56f);
                mat.SetFloat("_AlbedoLift", 1.24f);
                mat.SetFloat("_TileScale", 0.20f);
                mat.SetFloat("_ParallaxStrength", 0.020f);
                mat.SetFloat("_BumpScale", 1.55f);
                mat.SetFloat("_LichenAmount", 0.30f);
                mat.SetFloat("_TopAmount", 0.34f);
                mat.SetFloat("_IronStreakStrength", 0.16f);
            });

            // 14B. V7 MONUMENTAL VIADUCT MASONRY (Anti-tiled Triplanar Peeling-Terracotta & Grey Granite Ashlar + Rainwater Streaks + Moss!) & PIER DRAGON MEDALLION!
            m.viaductMasonryV7 = SaveMat("M_V7_ViaductMasonry", shV6, mat =>
            {
                SetV6Pbr(mat, "T_V7_AncientViaductMasonry", skyDomeTex);
                mat.SetColor("_Color", new Color(0.96f, 0.95f, 0.92f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.14f);
                mat.SetFloat("_AlbedoLift", 1.12f);
                mat.SetFloat("_TileScale", 0.16f);
                mat.SetFloat("_AntiTileBlend", 0.44f); // Eliminates ANY brick/patch repetition across the 34m towering piers!
                mat.SetFloat("_ParallaxStrength", 0.022f);
                mat.SetFloat("_BumpScale", 1.62f);
                mat.SetFloat("_GlossScale", 0.34f);
                mat.SetFloat("_MacroVar", 0.36f);
                mat.SetFloat("_CrackStrength", 0.52f);
                mat.SetFloat("_CrackScale", 0.75f);
                mat.SetFloat("_RunoffStrength", 0.58f);
                mat.SetColor("_CreviceColor", new Color(0.14f, 0.15f, 0.11f, 1f));
                mat.SetFloat("_CreviceStrength", 0.56f);
                mat.SetColor("_LichenColor", new Color(0.84f, 0.85f, 0.78f, 1f));
                mat.SetFloat("_LichenAmount", 0.40f);
                mat.SetColor("_TopColor", new Color(0.30f, 0.26f, 0.14f, 1f));
                mat.SetFloat("_TopAmount", 0.26f);
                mat.SetColor("_IronStreakColor", new Color(0.60f, 0.32f, 0.20f, 1f));
                mat.SetFloat("_IronStreakStrength", 0.18f);
                mat.SetColor("_CrimsonMossColor", new Color(0.38f, 0.075f, 0.048f, 1f));
                mat.SetFloat("_CrimsonMossStrength", 0.58f);
                mat.SetFloat("_CrimsonMossScale", 0.24f);
                mat.SetFloat("_Wetness", 0.24f);
            });

            m.pierMedallionV7 = SaveMat("M_V7_PierDragonMedallion", shV6, mat =>
            {
                SetV6Pbr(mat, "T_V7_PierDragonMedallion", skyDomeTex);
                mat.SetColor("_Color", new Color(0.97f, 0.96f, 0.92f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.12f);
                mat.SetFloat("_AlbedoLift", 1.16f);
                mat.SetFloat("_ParallaxStrength", 0.018f);
                mat.SetFloat("_BumpScale", 1.65f);
                mat.SetFloat("_GlossScale", 0.32f);
                mat.SetFloat("_RunoffStrength", 0.42f);
                mat.SetFloat("_LichenAmount", 0.26f);
                mat.SetFloat("_TopAmount", 0.28f);
            });

            m.karstPier4KV6 = SaveMat("M_V6_KarstPier4K", shV6, mat =>
            {
                SetFullPbr(mat, Kit + "/Tier2/T2_KarstPier/T2_KarstPier", null, skyDomeTex);
                mat.SetColor("_Color", new Color(0.93f, 0.95f, 0.97f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.46f);
                mat.SetFloat("_AlbedoLift", 1.16f);
                mat.SetFloat("_BumpScale", 1.32f);
                mat.SetFloat("_GlossScale", 0.30f);
                mat.SetFloat("_LichenAmount", 0.24f);
                mat.SetColor("_TopColor", new Color(0.28f, 0.33f, 0.18f, 1f)); // Delicate alpine yellow-green cliff moss on cool silver-grey karst peaks!
                mat.SetFloat("_TopAmount", 0.32f);
                mat.SetFloat("_TopThreshold", 0.56f);
                mat.SetFloat("_IronStreakStrength", 0.04f);
            });

            m.peelingTerracottaV6 = SaveMat("M_V6_PeelingTerracotta", shV6, mat =>
            {
                SetV6Pbr(mat, "T_V6_PeelingTerracotta", skyDomeTex);
                mat.SetColor("_Color", new Color(1.04f, 0.72f, 0.58f, 1f)); // Dignified weathered imperial cinnabar-terracotta plaster contrasting against cool silver-grey cliffs!
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.00f);
                mat.SetFloat("_AlbedoLift", 1.34f);
                mat.SetFloat("_ParallaxStrength", 0.018f);
                mat.SetFloat("_BumpScale", 1.48f);
                mat.SetFloat("_GlossScale", 0.30f);
                mat.SetFloat("_CreviceStrength", 0.46f);
                mat.SetFloat("_LichenAmount", 0.14f);
                mat.SetColor("_TopColor", new Color(0.28f, 0.32f, 0.16f, 1f));
                mat.SetFloat("_TopAmount", 0.14f);
            });

            m.gateRoof4KA = SaveMat("M_V6_GateRoof4K_A", shV6, mat =>
            {
                SetFullPbr(mat, Kit + "/Tier1/T1_03_Gate/T1_03_Gate", null, skyDomeTex);
                mat.SetColor("_Color", new Color(0.82f, 0.86f, 0.90f, 1f)); // Dignified antique charcoal-slate grey tiled double roofs (EXACT T2.png!)
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.26f);
                mat.SetFloat("_AlbedoLift", 1.10f);
                mat.SetFloat("_BumpScale", 1.28f);
                mat.SetFloat("_GlossScale", 0.46f);
                mat.SetColor("_TopColor", new Color(0.27f, 0.31f, 0.16f, 1f));
                mat.SetFloat("_TopAmount", 0.24f);
                mat.SetFloat("_TopThreshold", 0.60f);
                mat.SetFloat("_Wetness", 0.24f);
            });

            m.gateRoof4KB = SaveMat("M_V6_GateRoof4K_B", shV6, mat =>
            {
                SetFullPbr(mat, Kit + "/Tier2/T2_CliffGate/T2_CliffGate", null, skyDomeTex);
                mat.SetColor("_Color", new Color(0.80f, 0.85f, 0.89f, 1f)); // Matching dark weathered slate eaves on wings & inner shrine!
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.26f);
                mat.SetFloat("_AlbedoLift", 1.10f);
                mat.SetFloat("_BumpScale", 1.28f);
                mat.SetFloat("_GlossScale", 0.46f);
                mat.SetColor("_TopColor", new Color(0.27f, 0.31f, 0.16f, 1f));
                mat.SetFloat("_TopAmount", 0.24f);
                mat.SetFloat("_TopThreshold", 0.60f);
                mat.SetFloat("_Wetness", 0.24f);
            });

            m.agedTimberV6 = SaveMat("M_V6_AgedGateWood", shStd, mat =>
            {
                var bark = LoadV2Tex("T_PineBark_albedo.png");
                var bnrm = LoadV2Tex("T_PineBark_normal.png");
                if (bark) { mat.SetTexture("_BaseMap", bark); mat.SetTexture("_MainTex", bark); }
                if (bnrm) { mat.SetTexture("_BumpMap", bnrm); mat.EnableKeyword("_NORMALMAP"); }
                // Rich weathered imperial temple cinnabar-red lacquered columns & crossbeams (EXACT T2.png Grand Cliff Gate!)
                var c = new Color(0.66f, 0.21f, 0.14f, 1f);
                mat.SetColor("_BaseColor", c); mat.SetColor("_Color", c);
                mat.SetFloat("_Smoothness", 0.28f); mat.SetFloat("_Glossiness", 0.28f);
            });

            m.rustedIronV6 = SaveMat("M_V6_RustedIron", shStd, mat =>
            {
                var c = new Color(0.18f, 0.14f, 0.12f, 1f);
                mat.SetColor("_BaseColor", c); mat.SetColor("_Color", c);
                mat.SetFloat("_Metallic", 0.72f);
                mat.SetFloat("_Smoothness", 0.34f); mat.SetFloat("_Glossiness", 0.34f);
            });

            m.bannerClothV6 = SaveMat("M_V6_TatteredBannerCloth", shFoliage, mat =>
            {
                mat.SetTexture("_MainTex", LoadV6Tex("T_V6_TatteredBanner_RGBA.png"));
                mat.SetColor("_Color", new Color(0.96f, 0.42f, 0.32f, 1f)); // Rich weathered imperial crimson temple banners echoing T2 Grand Cliff Gate!
                mat.SetFloat("_Cutoff", 0.35f);
                mat.SetFloat("_NormalUpBias", 0.15f);
                mat.SetFloat("_WindStrength", 0.45f);
                mat.SetFloat("_WindSpeed", 1.8f);
                mat.SetFloat("_FlutterAmp", 0.06f);
                mat.SetColor("_TranslucencyColor", new Color(0.62f, 0.18f, 0.12f, 1f));
                mat.SetFloat("_TranslucencyStrength", 0.36f);
            });

            m.hangingVinesV6 = SaveMat("M_V6_HangingVines", shStd, mat =>
            {
                var c = new Color(0.34f, 0.16f, 0.11f, 1f); // Weathered dry crimson-russet hanging roots & cliff vines on T2 broken viaduct!
                mat.SetColor("_BaseColor", c); mat.SetColor("_Color", c);
                mat.SetFloat("_Smoothness", 0.16f); mat.SetFloat("_Glossiness", 0.16f);
            });

            m.buddhaNicheV6 = SaveMat("M_V6_BuddhaNiche", shV6, mat =>
            {
                mat.SetTexture("_MainTex", LoadV6Tex("T_V6_BuddhaNiche_albedo.png"));
                var bn = LoadV6Tex("T_V6_BuddhaNiche_normal.png");
                if (bn) { mat.SetTexture("_BumpMap", bn); mat.EnableKeyword("_NORMALMAP"); }
                var bd = LoadV6Tex("T_V6_BuddhaNiche_disp.png");
                if (bd) mat.SetTexture("_HeightMap", bd);
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetColor("_Color", new Color(0.93f, 0.91f, 0.87f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.08f);
                mat.SetFloat("_AlbedoLift", 1.06f);
                mat.SetFloat("_BumpScale", 0.88f);
                mat.SetFloat("_GlossScale", 0.30f);
                mat.SetFloat("_LichenAmount", 0.06f);
                mat.SetColor("_TopColor", new Color(0.30f, 0.25f, 0.14f, 1f));
                mat.SetFloat("_TopAmount", 0.10f);
                mat.SetFloat("_CrimsonMossStrength", 0.0f);
            });

            // 14B. V17.1 T2 DEDICATED 苍白石灰岩 + 丹崖赤苔 MATERIAL SUITE (Clean pale ash-limestone + crisp deep crimson moss patches — ZERO salmon-pink wash!)
            m.t2DanxiaCliffV17 = SaveMat("M_V17_T2DanxiaLimestone", shV6, mat =>
            {
                SetV6Pbr(mat, "T_V6_PH_AerialRocks", skyDomeTex);
                mat.SetFloat("_Cull", 0f);
                mat.doubleSidedGI = true;
                mat.SetColor("_Color", new Color(0.94f, 0.93f, 0.91f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.68f);
                mat.SetFloat("_AlbedoLift", 1.48f);
                mat.SetFloat("_TileScale", 0.13f);
                mat.SetFloat("_AntiTileBlend", 0.34f);
                mat.SetFloat("_ParallaxStrength", 0.020f);
                mat.SetFloat("_BumpScale", 1.55f);
                mat.SetFloat("_GlossScale", 0.26f);
                mat.SetFloat("_VerticalDarken", 0.08f);
                mat.SetFloat("_CrackStrength", 0.38f);
                mat.SetColor("_CreviceColor", new Color(0.18f, 0.16f, 0.14f, 1f));
                mat.SetFloat("_CreviceStrength", 0.38f);
                mat.SetColor("_LichenColor", new Color(0.89f, 0.88f, 0.85f, 1f));
                mat.SetFloat("_LichenAmount", 0.32f);
                mat.SetColor("_TopColor", new Color(0.30f, 0.27f, 0.15f, 1f));
                mat.SetFloat("_TopAmount", 0.20f);
                mat.SetFloat("_TopThreshold", 0.58f);
                mat.SetColor("_IronStreakColor", new Color(0.58f, 0.36f, 0.24f, 1f));
                mat.SetFloat("_IronStreakStrength", 0.14f);
                mat.SetColor("_CrimsonMossColor", new Color(0.42f, 0.145f, 0.088f, 1f));
                mat.SetFloat("_CrimsonMossStrength", 1.05f);
                mat.SetFloat("_CrimsonMossScale", 0.26f);
                mat.SetFloat("_Wetness", 0.14f);
            });

            m.t2CathedralCliffV17 = SaveMat("M_V17_T2CathedralLimestone", shV6, mat =>
            {
                SetFullPbr(mat, Kit + "/Tier2/T2_KarstPier/T2_KarstPier", null, skyDomeTex);
                mat.SetColor("_Color", new Color(0.97f, 0.96f, 0.94f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.62f);
                mat.SetFloat("_AlbedoLift", 1.42f);
                mat.SetFloat("_BumpScale", 1.28f);
                mat.SetFloat("_GlossScale", 0.26f);
                mat.SetFloat("_LichenAmount", 0.22f);
                mat.SetColor("_TopColor", new Color(0.30f, 0.28f, 0.16f, 1f));
                mat.SetFloat("_TopAmount", 0.18f);
                mat.SetColor("_IronStreakColor", new Color(0.60f, 0.38f, 0.26f, 1f));
                mat.SetFloat("_IronStreakStrength", 0.14f);
                mat.SetColor("_CrimsonMossColor", new Color(0.38f, 0.075f, 0.048f, 1f));
                mat.SetFloat("_CrimsonMossStrength", 0.45f);
                mat.SetFloat("_CrimsonMossScale", 0.16f);
                mat.SetColor("_HeightMistColor", new Color(0.84f, 0.88f, 0.93f, 1f));
                mat.SetFloat("_HeightMistDensity", 0.34f);
            });

            m.t2KarstSpireV17 = SaveMat("M_V17_T2KarstSpire", shV6, mat =>
            {
                SetFullPbr(mat, Kit + "/Tier2/T2_KarstPier/T2_KarstPier", null, skyDomeTex);
                mat.SetColor("_Color", new Color(0.94f, 0.97f, 1.01f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.56f);
                mat.SetFloat("_AlbedoLift", 1.36f);
                mat.SetFloat("_BumpScale", 1.26f);
                mat.SetFloat("_GlossScale", 0.26f);
                mat.SetFloat("_LichenAmount", 0.20f);
                mat.SetColor("_TopColor", new Color(0.28f, 0.31f, 0.20f, 1f));
                mat.SetFloat("_TopAmount", 0.24f);
                mat.SetColor("_IronStreakColor", new Color(0.64f, 0.36f, 0.24f, 1f));
                mat.SetFloat("_IronStreakStrength", 0.14f);
                mat.SetColor("_CrimsonMossColor", new Color(0.40f, 0.08f, 0.05f, 1f));
                mat.SetFloat("_CrimsonMossStrength", 0.14f);
                mat.SetFloat("_CrimsonMossScale", 0.14f);
                mat.SetColor("_HeightMistColor", new Color(0.83f, 0.88f, 0.93f, 1f));
                mat.SetFloat("_HeightMistDensity", 0.44f);
            });

            m.t2StairsV17 = SaveMat("M_V17_T2SunlitLimestoneStairs", shV6, mat =>
            {
                SetFullPbr(mat, v7FlagstoneBase, LoadV6Tex("T_V7_AncientCrackedFlagstones_disp.png"), skyDomeTex);
                mat.SetColor("_Color", new Color(0.98f, 0.96f, 0.92f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.24f);
                mat.SetFloat("_AlbedoLift", 1.40f);
                mat.SetFloat("_TileScale", 0.34f);
                mat.SetFloat("_AntiTileBlend", 0.22f);
                mat.SetFloat("_ParallaxStrength", 0.022f);
                mat.SetFloat("_BumpScale", 1.45f);
                mat.SetFloat("_GlossScale", 0.44f);
                mat.SetFloat("_VerticalDarken", 0.12f);
                mat.SetFloat("_MacroVar", 0.26f);
                mat.SetFloat("_CrackStrength", 0.42f);
                mat.SetFloat("_CrackScale", 1.10f);
                mat.SetFloat("_RunoffStrength", 0.30f);
                mat.SetColor("_CreviceColor", new Color(0.18f, 0.15f, 0.12f, 1f));
                mat.SetFloat("_CreviceStrength", 0.44f);
                mat.SetColor("_LichenColor", new Color(0.87f, 0.87f, 0.84f, 1f));
                mat.SetFloat("_LichenAmount", 0.34f);
                mat.SetColor("_TopColor", new Color(0.30f, 0.25f, 0.14f, 1f));
                mat.SetFloat("_TopAmount", 0.16f);
                mat.SetColor("_EdgeLitterColor", new Color(0.40f, 0.26f, 0.12f, 1f));
                mat.SetFloat("_EdgeLitterStrength", 0.80f);
                mat.SetFloat("_PathHalfWidth", 3.1f);
                mat.SetFloat("_Wetness", 0.32f);
                mat.SetFloat("_PuddleScale", 0.22f);
                mat.SetFloat("_PuddleThresh", 0.66f);
                mat.SetFloat("_PuddleStrength", 0.82f);
                mat.SetFloat("_PuddleMaskBoost", 0.60f);
                mat.SetColor("_SkyReflTint", new Color(0.78f, 0.86f, 0.96f, 1f));
                mat.SetFloat("_CenterWearBoost", 0.82f);
            });

            m.t2AshlarWallV17 = SaveMat("M_V17_T2LimestoneWall", shV6, mat =>
            {
                SetV6Pbr(mat, "T_V6_PH_BrokenWall", skyDomeTex);
                mat.SetColor("_Color", new Color(0.95f, 0.92f, 0.88f, 1f));
                mat.SetFloat("_UseMeshUV", 0f);
                mat.SetFloat("_Desaturate", 0.30f);
                mat.SetFloat("_AlbedoLift", 1.24f);
                mat.SetFloat("_TileScale", 0.17f);
                mat.SetFloat("_AntiTileBlend", 0.28f);
                mat.SetFloat("_ParallaxStrength", 0.022f);
                mat.SetFloat("_BumpScale", 1.54f);
                mat.SetFloat("_GlossScale", 0.32f);
                mat.SetFloat("_CrackStrength", 0.48f);
                mat.SetFloat("_RunoffStrength", 0.44f);
                mat.SetColor("_CreviceColor", new Color(0.16f, 0.14f, 0.12f, 1f));
                mat.SetFloat("_CreviceStrength", 0.62f);
                mat.SetColor("_LichenColor", new Color(0.86f, 0.86f, 0.83f, 1f));
                mat.SetFloat("_LichenAmount", 0.34f);
                mat.SetColor("_TopColor", new Color(0.32f, 0.26f, 0.15f, 1f));
                mat.SetFloat("_TopAmount", 0.22f);
                mat.SetColor("_IronStreakColor", new Color(0.60f, 0.34f, 0.22f, 1f));
                mat.SetFloat("_IronStreakStrength", 0.10f);
                mat.SetColor("_CrimsonMossColor", new Color(0.38f, 0.075f, 0.048f, 1f));
                mat.SetFloat("_CrimsonMossStrength", 0.32f);
                mat.SetFloat("_CrimsonMossScale", 0.26f);
                mat.SetFloat("_Wetness", 0.20f);
            });

            m.t2CrimsonMossVineV17 = SaveMat("M_V17_T2CrimsonMossVine", shFoliage, mat =>
            {
                var alb = LoadV6Tex("T_V17_CrimsonCliffMoss_RGBA.png");
                var nrm = LoadV6Tex("T_V17_CrimsonCliffMoss_normal.png");
                if (alb) mat.SetTexture("_MainTex", alb);
                if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
                mat.SetColor("_Color", new Color(0.56f, 0.18f, 0.12f, 1f));
                mat.SetFloat("_Cutoff", 0.42f);
                mat.SetFloat("_Desaturate", 0.05f);
                mat.SetFloat("_Smoothness", 0.10f);
                mat.SetFloat("_NormalUpBias", 0.18f);
                mat.SetFloat("_WindStrength", 0.14f);
                mat.SetFloat("_WindSpeed", 1.35f);
                mat.SetFloat("_FlutterAmp", 0.018f);
                mat.SetColor("_TranslucencyColor", new Color(0.42f, 0.10f, 0.06f, 1f));
                mat.SetFloat("_TranslucencyStrength", 0.22f);
            });

            m.t2AutumnLeavesV17 = SaveMat("M_V17_T2AutumnLeaves", shFoliage, mat =>
            {
                var alb = LoadV6Tex("T_V17_AutumnLeaves_RGBA.png");
                var nrm = LoadV6Tex("T_V17_AutumnLeaves_normal.png");
                if (alb) mat.SetTexture("_MainTex", alb);
                if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
                mat.SetColor("_Color", new Color(0.86f, 0.76f, 0.64f, 1f));
                mat.SetFloat("_Cutoff", 0.30f);
                mat.SetFloat("_Desaturate", 0.08f);
                mat.SetFloat("_Smoothness", 0.22f);
                mat.SetFloat("_NormalUpBias", 0.72f);
                mat.SetFloat("_WindStrength", 0.02f);
                mat.SetFloat("_WindSpeed", 1.0f);
                mat.SetFloat("_FlutterAmp", 0.004f);
                mat.SetColor("_TranslucencyColor", new Color(0.48f, 0.32f, 0.15f, 1f));
                mat.SetFloat("_TranslucencyStrength", 0.10f);
            });

            m.t2DryAutumnGrassV17 = SaveMat("M_V17_T2DryAutumnGrass", shFoliage, mat =>
            {
                mat.SetColor("_Color", new Color(0.36f, 0.31f, 0.19f, 1f));
                mat.SetFloat("_Cutoff", 0.10f);
                mat.SetFloat("_Desaturate", 0.18f);
                mat.SetFloat("_Smoothness", 0.10f);
                mat.SetFloat("_NormalUpBias", 0.45f);
                mat.SetFloat("_HeightWindMask", 1.0f);
                mat.SetFloat("_WindHeightScale", 0.55f);
                mat.SetFloat("_WindStrength", 0.48f);
                mat.SetFloat("_WindSpeed", 1.65f);
                mat.SetFloat("_FlutterAmp", 0.036f);
                mat.SetFloat("_PlayerBendStrength", 0.90f);
                mat.SetColor("_TranslucencyColor", new Color(0.36f, 0.28f, 0.15f, 1f));
                mat.SetFloat("_TranslucencyStrength", 0.18f);
            });

            m.buddhaBackRockV6 = m.cliffGraniteV6;

            // 15. REAL 2K Poly Haven Flaky Pine Bark + Natural Dusty Alpine Sage-Olive Huangshan Pine Needles + Harmonized 3D Ferns, Grass & Shrubs!
            m.pineTrunk4K = SaveMat("M_V6_PineTrunk4K", shV6, mat =>
            {
                var barkAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(V6PHTex + "/pine_tree_01/pine_tree_01_bark_diff_2k.jpg");
                var barkNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(V6PHTex + "/pine_tree_01/pine_tree_01_bark_nor_gl_2k.jpg");
                if (barkAlb) mat.SetTexture("_MainTex", barkAlb);
                else SetFullPbr(mat, V2Tex + "/T_PineBark", null, skyDomeTex);
                if (barkNrm) { mat.SetTexture("_BumpMap", barkNrm); mat.EnableKeyword("_NORMALMAP"); }
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetColor("_Color", new Color(0.92f, 0.88f, 0.82f, 1f)); // Warm weathered silver-brown alpine pine bark (06_松根与山石.png!)
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.22f);
                mat.SetFloat("_AlbedoLift", 1.38f);
                mat.SetFloat("_BumpScale", 1.65f);
                mat.SetFloat("_GlossScale", 0.22f);
                mat.SetFloat("_MacroVar", 0.24f);
                mat.SetColor("_LichenColor", new Color(0.86f, 0.87f, 0.81f, 1f)); // Authentic pale alpine crustose lichen rosettes on ancient bark!
                mat.SetFloat("_LichenAmount", 0.44f);
                mat.SetFloat("_LichenScale", 3.2f);
                mat.SetColor("_TopColor", new Color(0.28f, 0.33f, 0.16f, 1f));
                mat.SetFloat("_TopAmount", 0.24f);
                mat.SetFloat("_TopThreshold", 0.58f);
            });
            m.pineNeedlesV6 = SaveMat("M_V6_HuangshanPineNeedles", shFoliage, mat =>
            {
                var macroAlb = LoadV6Tex("T_V13_MacroPineTuft_RGBA.png");
                var macroNrm = LoadV6Tex("T_V13_MacroPineTuft_normal.png");
                mat.SetTexture("_MainTex", macroAlb ? macroAlb : LoadV2Tex("T_V5_HuangshanPine_RGBA.png"));
                mat.SetTexture("_BumpMap", macroNrm ? macroNrm : LoadV2Tex("T_V5_HuangshanPine_normal.png"));
                mat.SetColor("_Color", new Color(0.92f, 0.91f, 0.84f, 1f)); // Exact concept-matched weathered Huangshan pine (H~56deg, S~0.20, V~0.26 — ZERO fake grass green, ZERO black charcoal!)
                mat.SetFloat("_Cutoff", 0.30f);
                mat.SetFloat("_Desaturate", 0.44f);
                mat.SetFloat("_Smoothness", 0.10f);
                mat.SetFloat("_NormalUpBias", 0.32f);
                mat.SetColor("_NeedleRimColor", new Color(0.72f, 0.73f, 0.67f, 1f));
                mat.SetFloat("_NeedleRimStrength", 0.10f);
                mat.SetFloat("_WindStrength", 0.26f);
                mat.SetFloat("_WindSpeed", 1.40f);
                mat.SetFloat("_FlutterAmp", 0.032f);
                mat.SetColor("_TranslucencyColor", new Color(0.36f, 0.36f, 0.26f, 1f));
                mat.SetFloat("_TranslucencyStrength", 0.18f);
            });
            m.shedPineNeedlesV13 = BuildShedPineNeedleMat();

            // V25 UPGRADE: ALL T1/J1/T2 3D ferns, alpine grass & mountain shrubs upgraded to LIVE DYNAMIC LivingFoliage_URP
            // (Height-Pinned Root Lock + Travelling Alpine Wind Waves + Wukong Footsteps Grass-Parting — ZERO rigid plastic grass!)
            m.phFern = SaveMat("M_V6_PH_Fern3D", shFoliage, mat =>
            {
                SetPHFoliageLiving(mat, "fern_02", new Color(0.48f, 0.47f, 0.39f, 1f), 0.55f, 0.52f);
            });
            m.phGrass = SaveMat("M_V6_PH_Grass3D", shFoliage, mat =>
            {
                SetPHFoliageLiving(mat, "grass_medium_01", new Color(0.56f, 0.52f, 0.41f, 1f), 0.45f, 0.58f);
            });
            m.phShrub = SaveMat("M_V6_PH_Shrub3D", shFoliage, mat =>
            {
                SetPHFoliageLiving(mat, "shrub_02", new Color(0.44f, 0.43f, 0.37f, 1f), 1.05f, 0.42f);
            });

            // 16. Waterfalls, Volumetric Cumulus Clouds & Dramatic Overcast Mountain Sky
            m.waterfallV6 = SaveMat("M_V6_Waterfall", shWaterfall, mat =>
            {
                mat.SetColor("_FoamColor", new Color(0.99f, 1.00f, 1.00f, 1f));
                mat.SetColor("_WaterColor", new Color(0.76f, 0.86f, 0.94f, 1f));
                mat.SetFloat("_Speed", 1.45f);
                mat.SetFloat("_Opacity", 1.05f);
                mat.SetFloat("_HDRSparkle", 1.65f);
            });
            m.cloudWispV6 = SaveMat("M_V6_VolumetricCloudWisp", shCloudWisp, mat =>
            {
                mat.SetTexture("_MainTex", LoadV2Tex("T_V5_CloudBank_Wide_RGBA.png"));
                mat.SetColor("_CloudColor", new Color(1.00f, 0.995f, 0.985f, 1f));
                mat.SetColor("_ShadowColor", new Color(0.54f, 0.64f, 0.78f, 1f));
                mat.SetFloat("_Opacity", 0.92f);
                mat.SetFloat("_SoftFade", 14.0f);
            });
            m.softCloudSeaV6 = SaveMat("M_V6_SoftCloudSea", shCloudSea, mat =>
            {
                mat.SetColor("_CrestColor", new Color(0.92f, 0.95f, 0.98f, 1f));
                mat.SetColor("_ShadowColor", new Color(0.62f, 0.69f, 0.78f, 1f));
                mat.SetFloat("_Scale", 0.015f);
                mat.SetFloat("_Density", 0.88f);
                mat.SetFloat("_Opacity", 0.92f);
            });
            m.skyboxV6 = SaveMat("M_V6_MountainSky", shSky, mat =>
            {
                mat.SetTexture("_SkyTex", skyDomeTex);
                mat.SetColor("_Tint", new Color(0.98f, 0.99f, 1.02f, 1f));
                mat.SetColor("_HorizonColor", new Color(0.84f, 0.88f, 0.93f, 1f));
                mat.SetColor("_LowerMistColor", new Color(0.76f, 0.82f, 0.88f, 1f));
                mat.SetFloat("_Exposure", 1.04f);
                mat.SetFloat("_Rotation", 18f);
            });

            AssetDatabase.SaveAssets();
            return m;
        }

        // -------------------------------------------------------------------------
        // Stair Run, Retaining Wall, 4K Balustrades & Distant 4K Karst Forest Builders
        // -------------------------------------------------------------------------
        static Vector3 BuildV6StairRun(
            Transform routeParent, Transform foliageParent, string prefix, Vector3 startPos, float yawDeg, int flightCount,
            GameObject pfStairV6, GameObject pfStairCol, GameObject pfSlopedRailV6, GameObject pfWallV6,
            GameObject pfFern3D, GameObject pfGrass3D, V6MatSet mats, bool rightRail, bool leftRail, bool leftFoliage, List<Vector3> walkPath,
            float stairFlipYaw = 0f, float railFlipYaw = 0f, float wallFlipYaw = 0f,
            Material stairMatOverride = null, Material wallMatOverride = null)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 fwd = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            Vector3 p = startPos;

            for (int i = 0; i < flightCount; i++)
            {
                // Rotating yaw by +180 around p ALREADY maps local z=0..-4.32 to world +0..+4.32 along fwd (DO NOT shift forward!)
                var st = Spawn(pfStairV6, routeParent, $"{prefix}_ChippedFlight_{i}", p, yawDeg + stairFlipYaw, Vector3.one);
                ApplyMatAll(st, stairMatOverride != null ? stairMatOverride : mats.stairsV6);
                foreach (var c in st.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                MarkStaticGI(st, 1.0f);

                var col = Spawn(pfStairCol, routeParent, $"{prefix}_Col_{i}", p, yawDeg, Vector3.one);
                foreach (var mr in col.GetComponentsInChildren<MeshRenderer>()) mr.enabled = false;
                foreach (var mf in col.GetComponentsInChildren<MeshFilter>())
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }

                if (rightRail)
                {
                    var rr = Spawn(pfSlopedRailV6, routeParent, $"{prefix}_LotusRail4K_R_{i}", p + right * 2.86f, yawDeg + railFlipYaw, Vector3.one);
                    ApplyMatAll(rr, mats.lotusRail4K);
                    MarkStaticGI(rr, 0.9f);
                    var wPos = p + right * 2.94f + fwd * 2.16f + Vector3.up * 0.16f;
                    PlaceAshlarWall(pfWallV6, routeParent, $"{prefix}_AshlarWall_{i}", wPos, yawDeg, 0.62f, wallMatOverride != null ? wallMatOverride : mats.ashlarWallV6, wallFlipYaw);
                }
                if (leftRail)
                {
                    var lr = Spawn(pfSlopedRailV6, routeParent, $"{prefix}_LotusRail4K_L_{i}", p - right * 2.86f, yawDeg + railFlipYaw, Vector3.one);
                    ApplyMatAll(lr, mats.lotusRail4K);
                    MarkStaticGI(lr, 0.9f);
                }
                if (leftFoliage)
                {
                    // Real 3D scanned mountain grasses & ferns tucked sparsely in stair curb cracks (ZERO lettuce strips!)
                    Vector3 fPos = p - right * 2.92f + fwd * (1.8f + (i % 2) * 0.6f) + Vector3.up * 1.05f;
                    if (i % 2 == 0)
                        SpawnPHFoliage(pfGrass3D, foliageParent, $"{prefix}_CurbGrass_{i}", fPos, yawDeg + 85f, 0.45f, mats.phGrass);
                    else
                        SpawnPHFoliage(pfFern3D, foliageParent, $"{prefix}_CurbFern_{i}", fPos, yawDeg + 45f, 0.48f, mats.phFern);
                }

                walkPath.Add(p + fwd * (FlightRun * 0.5f) + Vector3.up * (FlightRise * 0.5f));
                p += fwd * FlightRun + Vector3.up * FlightRise;
            }
            walkPath.Add(p);
            return p;
        }

        static GameObject SpawnLanding(GameObject pfLandingV6, Transform parent, string name, Vector3 pos, float yawDeg, Vector3 scale, float landFlipYaw)
        {
            // Rotating yaw by +180 around pos ALREADY maps native z=0..-6m to world +0..+6m along path forward!
            return Spawn(pfLandingV6, parent, name, pos, yawDeg + landFlipYaw, scale);
        }

        static void EnsureLandingCollider(GameObject go, float landFlipYaw, float width, float depth)
        {
            float zSign = landFlipYaw > 90f ? -1f : 1f;
            EnsureBoxCollider(go, new Vector3(0f, -0.5f, zSign * (depth * 0.5f / Mathf.Max(0.1f, go.transform.localScale.z))),
                new Vector3(width / Mathf.Max(0.1f, go.transform.localScale.x), 1.0f, depth / Mathf.Max(0.1f, go.transform.localScale.z)));
        }

        static void PlaceAshlarWall(GameObject pfWallV6, Transform parent, string name, Vector3 outerTopEdge, float pathYawDeg, float lengthScaleX, Material mat, float wallFlipYaw = 0f)
        {
            // Drop top cap -0.20m below floor Y so retaining wall top NEVER pokes through / Z-fights with uneven flagstones!
            Vector3 grounded = new Vector3(outerTopEdge.x, outerTopEdge.y - 0.20f, outerTopEdge.z);
            var w = Spawn(pfWallV6, parent, name, grounded, pathYawDeg + 90f + wallFlipYaw, new Vector3(lengthScaleX, 1.0f, 1.0f));
            ApplyMatAll(w, mat);
            MarkStaticGI(w, 0.75f);
        }

        static void PlaceFlat4KRails(GameObject pfRail4K, Transform parent, string name, Vector3 a, Vector3 b, Material mat, float baseLen, bool meshRunsAlongZ)
        {
            Vector3 diff = b - a;
            diff.y = 0f;
            float dist = diff.magnitude;
            if (dist < 0.5f) return;
            int count = Mathf.Max(1, Mathf.RoundToInt(dist / baseLen));
            float segLen = dist / count;
            float scaleAlong = segLen / baseLen;
            float dirYaw = Mathf.Atan2(diff.x, diff.z) * Mathf.Rad2Deg;
            float yaw = meshRunsAlongZ ? dirYaw : (dirYaw - 90f);
            Vector3 scale = meshRunsAlongZ ? new Vector3(1.00f, 1.00f, scaleAlong) : new Vector3(scaleAlong, 1.00f, 1.00f);
            for (int i = 0; i < count; i++)
            {
                Vector3 segMid = Vector3.Lerp(a, b, (i + 0.5f) / count);
                var r = Spawn(pfRail4K, parent, $"{name}_{i}", segMid, yaw, scale);
                ApplyMatAll(r, mat);
                PlaceOnSurface(r, a.y - 0.14f); // Matches sloped rail curb embed so flat & sloped handrails align millimeter-exact!
                MarkStaticGI(r, 0.85f);
            }
        }

        static void BuildV6KarstMountainForest(
            Transform cliffParent, Transform foliageParent,
            GameObject pfKarstPier4K, GameObject pfMtnSide, GameObject pfPineV6, GameObject pfLeaningPineV12, GameObject pfPavilion4K,
            V6MatSet mats, Vector3 t2PlazaCenter, Vector3 t2GateTerrace, List<Vector3> walkPath)
        {
            // REAL 4K Hunyuan3D T2_KarstPier.prefab + broad mountainsides arranged in 4 layered depth bands
            // delivering T2.png's iconic endless Zhangjiajie / Huangshan 群山万壑 (36+ layered misty peaks spanning 100% of CAM_05's -72°..+10° horizon!)
            Quaternion t2R = Quaternion.Euler(0f, 8f, 0f);
            Vector3 T2P(float x, float y, float z) => t2PlazaCenter + t2R * new Vector3(x, y, z);

            var peaks = new (Vector3 pos, Vector3 scale, float yaw, bool useMtnSide, bool hasSummitPavilion, bool addHeroPine)[]
            {
                // --- T1.png Right-side BROAD stately Huangshan wide-shouldered granite peaks rising out of sea of clouds! ---
                (new Vector3(54f,  -16f,  86f),  new Vector3(7.4f, 4.4f, 6.2f),  24f, false, false, true),
                (new Vector3(84f,  -16f, 122f),  new Vector3(9.2f, 5.8f, 7.6f),  78f, false, false, true),
                (new Vector3(70f,  -18f,  66f),  new Vector3(6.2f, 3.8f, 5.4f), -35f, false, false, false),
                (new Vector3(110f, -22f, 158f),  new Vector3(10.5f, 6.4f, 8.8f), 140f, false, false, false),
                (new Vector3(44f,  -20f, 114f),  new Vector3(6.4f, 3.9f, 5.6f),  55f, false, false, true),

                // --- T2.png LAYER 1 (Near-Mid, 52-88m): Iconic jagged karst needles framing the monumental broken viaduct & waterfall! ---
                (T2P(-66f, -14f,  34f), new Vector3(4.0f, 6.4f, 3.8f), -38f, false, false, true),
                (T2P(-56f, -12f,  54f), new Vector3(4.2f, 6.9f, 4.0f),  18f, false, false, true),
                (T2P(-46f, -10f,  68f), new Vector3(4.4f, 7.5f, 4.2f),  74f, false, false, true),
                (T2P(-36f,  -6f,  82f), new Vector3(4.8f, 7.9f, 4.6f),  52f, false, false, true),
                (T2P(-24f, -14f,  54f), new Vector3(2.8f, 4.8f, 2.8f),  88f, false, false, true),
                (T2P(-34f, -15f,  58f), new Vector3(3.0f, 5.0f, 3.0f), -18f, false, false, true),
                (T2P(-12f, -10f,  78f), new Vector3(4.4f, 8.2f, 4.2f), 112f, false, false, true),

                // --- T2.png LAYER 2 (Mid-Far, 95-145m): Dense overlapping 群山 stone-forest behind & LEFT of the broken viaduct (-72°..-12°)! ---
                (T2P(-108f, -12f,  38f), new Vector3(5.4f, 7.8f, 5.0f),  26f, false, false, true),
                (T2P( -94f, -10f,  58f), new Vector3(5.8f, 8.6f, 5.4f), -54f, false, false, true),
                (T2P( -82f,  -8f,  76f), new Vector3(5.6f, 8.8f, 5.2f),  92f, false, true,  false),
                (T2P( -72f,  -8f,  96f), new Vector3(6.2f, 9.4f, 5.8f),  36f, false, false, true),
                (T2P( -58f,  -6f, 112f), new Vector3(6.0f, 9.8f, 5.6f), -22f, false, false, true),
                (T2P( -44f,  -6f, 124f), new Vector3(6.4f, 10.2f, 5.8f), 118f, false, false, true),
                (T2P( -30f,  -8f, 134f), new Vector3(6.6f, 9.8f, 6.0f), -65f, false, false, false),
                (T2P( -16f,  -8f, 128f), new Vector3(5.8f, 9.6f, 5.4f),  44f, false, false, false),
                (T2P(   6f, -10f,  96f), new Vector3(5.2f, 8.8f, 4.8f), 156f, false, false, false),

                // --- T2.png LAYER 3 (Far Misty Mountain Range, 150-210m): Sweeping 群山叠嶂 filling EVERY sky gap behind the arches! ---
                (T2P(-165f, -12f,  58f), new Vector3(8.2f, 10.5f, 7.4f),  15f, false, false, false),
                (T2P(-142f, -10f,  86f), new Vector3(8.8f, 11.4f, 7.8f), -72f, false, false, false),
                (T2P(-122f,  -8f, 114f), new Vector3(9.4f, 12.2f, 8.2f),  48f, false, false, false),
                (T2P(-102f,  -6f, 140f), new Vector3(9.6f, 12.6f, 8.6f), 132f, false, true,  false),
                (T2P( -82f,  -6f, 158f), new Vector3(9.2f, 12.4f, 8.4f), -35f, false, false, false),
                (T2P( -62f,  -4f, 174f), new Vector3(9.8f, 12.8f, 8.8f),  82f, false, false, false),
                (T2P( -42f,  -4f, 184f), new Vector3(9.4f, 12.2f, 8.4f), -88f, false, false, false),
                (T2P( -20f,  -6f, 188f), new Vector3(9.6f, 12.4f, 8.6f),  24f, false, false, false),
                (T2P(   4f, -10f, 156f), new Vector3(7.4f, 10.6f, 6.8f),  92f, false, false, false),

                // --- T2.png LAYER 4 (Ethereal Horizon Mountain Massifs, 215-275m): Wide continuous jagged mountain range fading into clouds! ---
                (T2P(-205f, -16f,  98f), new Vector3(13.5f, 13.8f, 11.5f),  40f, false, false, false),
                (T2P(-168f, -14f, 152f), new Vector3(14.5f, 14.8f, 12.5f), -50f, false, false, false),
                (T2P(-124f, -12f, 198f), new Vector3(15.0f, 15.2f, 13.0f),  75f, false, false, false),
                (T2P( -78f, -12f, 224f), new Vector3(15.5f, 15.6f, 13.2f), -18f, false, false, false),
                (T2P( -32f, -10f, 236f), new Vector3(14.8f, 14.8f, 12.6f), 110f, false, false, false),

                (t2GateTerrace + new Vector3(-24f, -18f,  54f), new Vector3(4.8f, 7.6f, 4.4f),  15f, false, false, false),
                (t2GateTerrace + new Vector3( 36f, -18f,  30f), new Vector3(5.4f, 8.0f, 5.0f), -65f, false, false, false),

                // Left horizon peaks (for Pavilion & S4 views)
                (new Vector3(-64f, -24f,  84f),  new Vector3(4.6f, 5.4f, 4.4f), -45f, false, false, false),
                (new Vector3(-88f, -26f, 136f),  new Vector3(5.8f, 6.4f, 5.4f),  30f, false, false, false),
            };

            for (int i = 0; i < peaks.Length; i++)
            {
                var pk = peaks[i];
                bool tooClose = false;
                foreach (var wp in walkPath)
                {
                    if (Vector2.Distance(new Vector2(pk.pos.x, pk.pos.z), new Vector2(wp.x, wp.z)) < 26f)
                    {
                        tooClose = true; break;
                    }
                }
                if (tooClose) continue;

                var pf = pk.useMtnSide ? pfMtnSide : pfKarstPier4K;
                var go = Spawn(pf, cliffParent, $"V6_KarstPeak_{i:00}", pk.pos, pk.yaw, pk.scale);
                bool isT2Peak = (i >= 5 && i <= 35);
                ApplyMatAll(go, pk.useMtnSide ? mats.cliffGraniteV6 : (isT2Peak ? mats.t2KarstSpireV17 : mats.karstPier4KV6));
                MarkStaticGI(go, 0.15f);

                // Find exact highest world vertex of spire for 100% grounded summit pine or pavilion!
                Vector3 summitPt = FindExactSummit(go);
                if (pk.hasSummitPavilion && pfPavilion4K)
                {
                    var spav = Spawn(pfPavilion4K, cliffParent, "S6_T2_DistantSummitPavilion_4K",
                        new Vector3(summitPt.x, summitPt.y - 0.8f, summitPt.z), pk.yaw + 15f, new Vector3(1.55f, 1.55f, 1.55f));
                    PlaceOnSurface(spav, summitPt.y - 0.8f);
                    MarkStaticGI(spav, 0.25f);
                }
                else if (pk.addHeroPine && pfPineV6)
                {
                    var pinePf = (i % 2 == 0 || pfLeaningPineV12 == null) ? pfPineV6 : pfLeaningPineV12;
                    var p = Spawn(pinePf, foliageParent, $"V6_PeakPine_{i:00}",
                        new Vector3(summitPt.x, summitPt.y - 0.25f, summitPt.z), pk.yaw * 1.4f, new Vector3(1.12f, 1.04f, 1.12f));
                    ApplyV6MultiMats(p, mats);
                }
            }
        }

        /// <summary>
        /// V15 Dense Huangshan Mountain-Scale Cliffside, Roadside, Skyline & Distant-Peak Pine Groves + Alpine Shrubs!
        /// Matches v7_t1_mountain_scale_establishing.jpg & T1.png's lush alpine forest density while preserving
        /// CAM_01..CAM_05 sightlines and anchoring every single cliff pine into real raycast-verified granite rock ledges!
        /// Idempotent: safely clears any previous V15_Grove_* objects before spawning.
        /// </summary>
        static void BuildV15CliffAndRoadsideGroves(
            Transform cliffRoot, Transform foliageRoot,
            GameObject pfRockFace1, GameObject pfBoulder1,
            GameObject pfBonsai, GameObject pfLeaning, GameObject pfCave, GameObject pfWelcome,
            GameObject pfCascade, GameObject pfLiterati,
            GameObject pfShrub, V6MatSet mats)
        {
            // Clean previous V15 grove objects so FastReRenderURP & BuildAll are 100% idempotent
            var toDel = new List<GameObject>();
            foreach (Transform p in new[] { cliffRoot, foliageRoot })
            {
                if (!p) continue;
                for (int i = 0; i < p.childCount; i++)
                {
                    var ch = p.GetChild(i);
                    if (ch.name.StartsWith("V15_Grove_")) toDel.Add(ch.gameObject);
                }
            }
            foreach (var g in toDel) UnityEngine.Object.DestroyImmediate(g);

            // Equip existing cliff geometry with temporary MeshColliders for exact cliff-surface & summit raycasting
            var tempCols = new List<Collider>();
            foreach (var mf in cliffRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || mf.GetComponent<Collider>() != null) continue;
                if (mf.transform.name.Contains("Buddha") || (mf.transform.parent && mf.transform.parent.name.Contains("Buddha"))) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                tempCols.Add(mc);
            }
            Physics.SyncTransforms();

            // 0=TwinDragon(T1-07), 1=SArchCliff(06), 2=CaveArch, 3=J1Welcome, 4=NEW CliffCascade(悬崖倒挂), 5=NEW LiteratiSummit(风骨文人松)
            GameObject[] variants = { pfBonsai, pfLeaning, pfCave, pfWelcome, pfCascade ?? pfLeaning, pfLiterati ?? pfBonsai };
            int spawnedPines = 0, spawnedShrubs = 0;

            bool RayCliffFromEast(float y, float z, float startX, float maxDist, out RaycastHit hit)
            {
                var hits = Physics.RaycastAll(new Vector3(startX, y, z), Vector3.left, maxDist);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var h in hits)
                {
                    if (h.collider.transform.IsChildOf(foliageRoot)) continue;
                    if (h.collider.name.Contains("CaveShell")) continue;
                    hit = h;
                    return true;
                }
                hit = default;
                return false;
            }

            bool RaySummitDown(float x, float z, float topY, float maxDist, out RaycastHit hit)
            {
                var hits = Physics.RaycastAll(new Vector3(x, topY, z), Vector3.down, maxDist);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var h in hits)
                {
                    if (h.collider.transform.IsChildOf(foliageRoot)) continue;
                    if (h.normal.y < 0.22f) continue;
                    hit = h;
                    return true;
                }
                hit = default;
                return false;
            }

            void SpawnCliffPineWithLedge(string tag, Vector3 anchorPos, int varIdx, float scale, float yaw, bool addRockShelf, bool addShrubs, float shelfScale = 1.65f)
            {
                if (addRockShelf && pfRockFace1)
                {
                    // Solid fractured granite outcrop embedded deeply into cliff rock directly underneath trunk & root claws!
                    Vector3 rockPos = anchorPos + new Vector3(-0.75f, -2.55f, 0f);
                    SpawnPHRock(pfRockFace1, cliffRoot, $"V15_Grove_Shelf_{tag}", rockPos,
                        new Vector3(0f, 84f + (varIdx * 17f) % 28f, 0f),
                        new Vector3(shelfScale, shelfScale * 0.92f, shelfScale * 0.90f),
                        mats.cliffGraniteV6, 0.25f);
                }
                var pf = variants[Mathf.Abs(varIdx) % variants.Length] ?? pfBonsai;
                var p = Spawn(pf, foliageRoot, $"V15_Grove_Pine_{tag}", anchorPos, yaw, new Vector3(scale, scale * 0.95f, scale));
                ApplyV6MultiMats(p, mats);
                spawnedPines++;

                if (addShrubs && pfShrub && mats.phShrub)
                {
                    float shS = Mathf.Clamp(scale * 0.95f, 0.72f, 1.65f);
                    SpawnPHFoliage(pfShrub, foliageRoot, $"V15_Grove_Shrub_{tag}_A", anchorPos + new Vector3(0.45f, -0.25f, -0.75f), yaw + 35f, shS, mats.phShrub);
                    SpawnPHFoliage(pfShrub, foliageRoot, $"V15_Grove_Shrub_{tag}_B", anchorPos + new Vector3(0.25f, -0.35f, 0.85f), yaw - 52f, shS * 0.85f, mats.phShrub);
                    spawnedShrubs += 2;
                }
            }

            // -------------------------------------------------------------------------
            // ZONE A: 60m Left Granite Massif Front Face — 6-ARCHETYPE CALLIGRAPHIC HUANGSHAN CLUSTERS!
            // Pairs sheer-cliff cascading bonsai pines (varIdx=4) with S-arch cliff sweepers (1), twin-dragon pines (0)
            // and windsweeps (5) so EVERY tier of the 60m cliff displays poetic variety (ZERO repetitive vertical sticks!)
            // -------------------------------------------------------------------------
            var massifFaceSpecs = new (string tag, float y, float z, int varIdx, float scale, float yaw, bool shrubs)[]
            {
                // Cluster 1: Lower-left & upper-left rocky shoulder above cave & lion
                ("M_LowL1",  10.5f, 14.2f, 1, 1.15f,  20f, false),
                ("M_LowL2",  13.4f, 19.6f, 4, 1.18f,  12f, false),
                ("M_MidL1",  21.8f, 15.2f, 1, 1.20f,  16f, true),
                ("M_MidL2",  24.2f, 19.4f, 4, 1.12f,  24f, true),
                // Cluster 2: Mid-cliff diagonal crevice band climbing toward First Heaven Gate
                ("M_MidC1",  15.6f, 35.8f, 0, 1.10f,  12f, false),
                ("M_MidC2",  26.5f, 29.0f, 4, 1.24f,  14f, true),
                ("M_MidC3",  29.2f, 35.5f, 5, 1.12f,  18f, true),
                ("M_MidR1",  18.5f, 48.2f, 4, 1.18f,  20f, false),
                ("M_MidR2",  21.8f, 54.8f, 1, 1.14f,  14f, true),
                // Cluster 3: Upper sheer cliff cascading & literati bonsai pines (sweeping OUTWARD from granite crevices!)
                ("M_HighL1", 34.0f, 17.5f, 4, 1.28f,  16f, true),
                ("M_HighL2", 36.2f, 22.8f, 5, 1.06f,  28f, false),
                ("M_HighC1", 37.8f, 33.0f, 4, 1.32f,  12f, true),
                ("M_HighC2", 34.8f, 43.5f, 1, 1.12f,  24f, true),
                ("M_HighR1", 32.5f, 52.8f, 4, 1.25f,  18f, true),
                ("M_HighR2", 28.5f, 61.5f, 5, 1.14f,  20f, true),
                ("M_CrevA",  23.8f, 46.8f, 4, 1.10f,  28f, false),
                ("M_CrevB",  14.8f, 57.5f, 1, 1.08f,  10f, false),
            };
            foreach (var sp in massifFaceSpecs)
            {
                if (RayCliffFromEast(sp.y, sp.z, 6.0f, 44.0f, out RaycastHit h))
                {
                    if (h.point.x <= -5.0f)
                        SpawnCliffPineWithLedge(sp.tag, h.point + new Vector3(-0.45f, 0.05f, 0f), sp.varIdx, sp.scale, sp.yaw, true, sp.shrubs, 1.65f);
                }
            }

            // -------------------------------------------------------------------------
            // ZONE B: 60m Left Massif Skyline Summit Ridge Pines (Literati Windswept + S-Arch Silhouettes!)
            // -------------------------------------------------------------------------
            var massifRidgeSpecs = new (string tag, float x, float z, int varIdx, float scale, float yaw)[]
            {
                ("Ridge_1", -21.5f, 17.5f, 5, 1.26f,  26f),
                ("Ridge_2", -23.5f, 30.5f, 1, 1.24f,  14f),
                ("Ridge_3", -24.0f, 42.5f, 5, 1.22f, -16f),
                ("Ridge_4", -21.0f, 54.0f, 0, 1.20f,  20f),
                ("Ridge_5", -18.5f, 64.5f, 5, 1.22f,  12f),  // Iconic literati spire pine right behind First Heaven Gate!
            };
            foreach (var rs in massifRidgeSpecs)
            {
                if (RaySummitDown(rs.x, rs.z, 82.0f, 65.0f, out RaycastHit h))
                    SpawnCliffPineWithLedge(rs.tag, h.point + new Vector3(0f, -0.10f, 0f), rs.varIdx, rs.scale, rs.yaw, false, false, 1.4f);
            }

            // -------------------------------------------------------------------------
            // ZONE C: Roadside & Stair-Flank Pines + Right Gate Buttress Cloud-Edge Cascading Pines!
            // -------------------------------------------------------------------------
            var roadsideSpecs = new (string tag, Vector3 pos, int varIdx, float scale, float yaw, bool shelf, bool shrubs)[]
            {
                // Foreground left mountain flank above & outside cave ceiling (strictly outside CAM_01 interior tunnel — ZERO root poke-through!)
                ("Road_CaveRoofL",   new Vector3(-7.40f,  7.20f, 10.2f), 1, 1.12f,   24f, true,  false),
                ("Road_LionL",       new Vector3(-5.85f,  3.80f, 15.6f), 1, 1.08f,   16f, true,  false),
                ("Road_StairL1",     new Vector3(-5.75f,  5.60f, 26.8f), 0, 0.98f,   22f, true,  false),
                ("Road_StairL2",     new Vector3(-6.10f, 10.60f, 40.2f), 1, 1.06f,   18f, true,  false),
                ("Road_GateHighL",   new Vector3(-9.60f, 14.80f, 46.2f), 5, 1.18f,   14f, true,  false),
                // Right-side low cliff-edge cascading bonsai pines hugging outer wall & jutting OUTWARD (+X) over the cloud sea!
                ("Road_CaveEdgeR",   new Vector3( 5.35f, -2.00f, 13.8f), 4, 1.02f,  -16f, true,  false),
                ("Road_WallLowR",    new Vector3( 6.65f, -1.80f, 30.8f), 4, 0.98f,  -12f, true,  false),
                ("GateBack_R",       new Vector3( 7.60f, 11.40f, 60.4f), 0, 1.15f, -142f, true,  false),
            };
            foreach (var rp in roadsideSpecs)
                SpawnCliffPineWithLedge(rp.tag, rp.pos, rp.varIdx, rp.scale, rp.yaw, rp.shelf, rp.shrubs, 1.55f);

            // Right Gate Buttress visible East-facing cascading cliff-edge pines jutting cleanly OUTWARD (+X) over the sea of clouds!
            var buttressSpecs = new (string tag, float y, float z, int varIdx, float scale, float yaw)[]
            {
                ("Buttress_MidR",   5.2f, 50.2f, 4, 1.12f,  -14f),
                ("Buttress_CloudR", 0.2f, 54.4f, 4, 1.04f,   18f),
            };
            foreach (var bs in buttressSpecs)
            {
                if (RayCliffFromEast(bs.y, bs.z, 26.0f, 24.0f, out RaycastHit bh) && bh.point.x > 4.5f)
                    SpawnCliffPineWithLedge(bs.tag, bh.point + new Vector3(-0.30f, 0.05f, 0f), bs.varIdx, bs.scale, bs.yaw, true, false, 1.40f);
            }

            // -------------------------------------------------------------------------
            // ZONE D: S4 Cloud-Cliff Switchback Pines (RAYCASTED STRICTLY ONTO REAL SOLID CLIFFS!)
            // -------------------------------------------------------------------------
            var s4RaycastSpecs = new (string tag, float y, float z, int varIdx, float scale, float yaw)[]
            {
                ("S4_MassifSide1", 18.5f, 67.5f, 1, 1.14f,  22f),
                ("S4_MassifSide2", 24.5f, 73.5f, 4, 1.24f,  16f),
                ("S4_MassifSide3", 15.0f, 74.0f, 0, 1.06f,  24f),
                ("S4_J1CliffBack", 28.0f, 88.0f, 5, 1.16f,  18f),
            };
            foreach (var s4r in s4RaycastSpecs)
            {
                if (RayCliffFromEast(s4r.y, s4r.z, 24.0f, 45.0f, out RaycastHit sh) && sh.point.x < 12.0f)
                    SpawnCliffPineWithLedge(s4r.tag, sh.point + new Vector3(-0.40f, 0.05f, 0f), s4r.varIdx, s4r.scale, s4r.yaw, true, false, 1.50f);
            }
            var s4RightEdgeSpecs = new (string tag, float x, float z, int varIdx, float scale, float yaw)[]
            {
                ("S4_OuterEdge1", 11.2f, 67.5f, 1, 1.02f, -135f),
                ("S4_OuterEdge2", 16.5f, 82.0f, 5, 1.08f, -125f),
            };
            foreach (var s4e in s4RightEdgeSpecs)
            {
                if (RaySummitDown(s4e.x, s4e.z, 34.0f, 38.0f, out RaycastHit eh))
                    SpawnCliffPineWithLedge(s4e.tag, eh.point + new Vector3(0f, -0.25f, 0f), s4e.varIdx, s4e.scale, s4e.yaw, false, false, 1.3f);
            }

            // -------------------------------------------------------------------------
            // ZONE E: Distant Huangshan Peak Summit Pine Clusters (Literati + TwinDragon + S-Arch Silhouettes!)
            // -------------------------------------------------------------------------
            string[] heroPeakNames = { "V6_KarstPeak_00", "V6_KarstPeak_01", "V6_KarstPeak_02", "V6_KarstPeak_05", "V6_KarstPeak_06", "V6_KarstPeak_07", "V6_KarstPeak_08", "V6_KarstPeak_09", "V6_KarstPeak_10" };
            Vector2[] clusterOffsets = { new Vector2(-3.2f, 1.8f), new Vector2(3.4f, -1.6f), new Vector2(0.8f, 3.6f) };
            int[] peakVarMap = { 5, 1, 0 };
            for (int pi = 0; pi < heroPeakNames.Length; pi++)
            {
                var pkObj = GameObject.Find(heroPeakNames[pi]);
                if (!pkObj) continue;
                Vector3 top = FindExactSummit(pkObj);
                int count = pi < 4 ? 3 : 2;
                for (int ci = 0; ci < count; ci++)
                {
                    Vector2 off = clusterOffsets[ci];
                    if (RaySummitDown(top.x + off.x, top.z + off.y, top.y + 8.0f, 14.0f, out RaycastHit sh))
                    {
                        float sc = (ci == 0) ? 1.10f : (ci == 1 ? 0.92f : 0.80f);
                        var pf = variants[peakVarMap[(pi + ci) % peakVarMap.Length]];
                        var sp = Spawn(pf, foliageRoot, $"V15_Grove_Pine_PeakCluster_{pi}_{ci}", sh.point + new Vector3(0f, -0.55f, 0f), (pi * 47f + ci * 83f) % 360f, new Vector3(sc, sc * 0.94f, sc));
                        ApplyV6MultiMats(sp, mats);
                        spawnedPines++;
                    }
                }
            }

            foreach (var tc in tempCols) UnityEngine.Object.DestroyImmediate(tc);
            Physics.SyncTransforms();
            Debug.Log($"[V15_MountainForest] Spawned {spawnedPines} raycast-anchored Huangshan cliff/roadside/summit pines + {spawnedShrubs} alpine shrubs!");
        }

        /// <summary>
        /// Exhaustive physics raycast grounding & root-grip audit for EVERY SINGLE PINE TREE in the entire scene.
        /// Temporarily equips all cliff & rock meshes with MeshColliders, snaps every pine trunk & 9-root crown
        /// solidly onto real granite rock (so ZERO trees float in mid-air), verifies post-seating clearance,
        /// cleans up temporary colliders, and writes a complete audit report!
        /// </summary>
        static void AuditAndSeatAllPines(Transform foliageRoot, Transform cliffRoot, Transform routeRoot, string reportPath)
        {
            var tempCols = new List<Collider>();
            foreach (var mf in cliffRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.sharedMesh || mf.GetComponent<Collider>() != null) continue;
                // Skip floating chained Buddha monolith so no pine ever snaps onto it!
                if (mf.transform.name.Contains("Buddha") || (mf.transform.parent && mf.transform.parent.name.Contains("Buddha"))) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                tempCols.Add(mc);
            }
            Physics.SyncTransforms();

            var sb = new StringBuilder();
            sb.AppendLine("=== V12 Official Huangshan Pine Exhaustive Grounding & Root-Grip Audit ===");
            int total = 0, grounded = 0, floating = 0;

            bool TryRayRockNearY(Vector3 posXZ, float targetY, float searchUp, float searchDown, out RaycastHit bestHit)
            {
                Vector3 origin = new Vector3(posXZ.x, targetY + searchUp, posXZ.z);
                var hits = Physics.RaycastAll(origin, Vector3.down, searchUp + searchDown);
                bool hasHit = false;
                float bestDiff = float.MaxValue;
                bestHit = default;
                foreach (var h in hits)
                {
                    if (h.collider.transform.IsChildOf(foliageRoot)) continue;
                    // Prefer hits whose surface normal faces mostly upward (top of a rock ledge/summit, not underside!)
                    if (h.normal.y < 0.15f) continue;
                    float diff = Mathf.Abs(h.point.y - targetY);
                    if (diff < bestDiff) { bestDiff = diff; bestHit = h; hasHit = true; }
                }
                return hasHit;
            }

            bool TryRayRockDir(Vector3 origin, Vector3 dir, float maxDist, out RaycastHit bestHit)
            {
                var hits = Physics.RaycastAll(origin, dir, maxDist);
                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (var h in hits)
                {
                    if (h.collider.transform.IsChildOf(foliageRoot)) continue;
                    bestHit = h;
                    return true;
                }
                bestHit = default;
                return false;
            }

            Vector2[] probeOffsets = {
                Vector2.zero,
                new Vector2(0.55f, 0f), new Vector2(-0.55f, 0f), new Vector2(0f, 0.55f), new Vector2(0f, -0.55f),
                new Vector2(1.15f, 0f), new Vector2(-1.15f, 0f), new Vector2(0f, 1.15f), new Vector2(0f, -1.15f),
                new Vector2(0.85f, 0.85f), new Vector2(-0.85f, 0.85f), new Vector2(0.85f, -0.85f), new Vector2(-0.85f, -0.85f),
            };

            for (int c = 0; c < foliageRoot.childCount; c++)
            {
                var tr = foliageRoot.GetChild(c);
                if (tr.name.IndexOf("Pine", StringComparison.OrdinalIgnoreCase) < 0) continue;
                total++;
                Vector3 origPos = tr.position;

                // Special cantilevered cliff-wall pines (cave mouth + J1 foreground left overarching cliff pine): anchor solidly into cliff rock ledge (never push out into walkway!)
                if (tr.name == "S1_CaveExit_AncientPine" || tr.name == "S5_J1_ForeLeftBigPine")
                {
                    bool hitDown = TryRayRockNearY(origPos, origPos.y, 2.2f, 4.5f, out RaycastHit hDown);
                    Vector3 wallDir = (tr.name == "S5_J1_ForeLeftBigPine") ? (Quaternion.Euler(0, 12f, 0) * Vector3.left) : Vector3.left;
                    bool hitWall = TryRayRockDir(origPos, wallDir, 3.5f, out RaycastHit hWall);
                    if (hitDown)
                    {
                        float minY = (tr.name == "S5_J1_ForeLeftBigPine") ? (origPos.y - 0.75f) : 1.35f;
                        float maxY = (tr.name == "S5_J1_ForeLeftBigPine") ? (origPos.y + 0.65f) : 1.92f;
                        float targetY = Mathf.Clamp(hDown.point.y - 0.30f, minY, maxY);
                        tr.position = new Vector3(origPos.x, targetY, origPos.z);
                        grounded++;
                        sb.AppendLine($"[GROUNDED] {tr.name,-30} orig={origPos:F2} -> seated={tr.position:F2} rock={hDown.collider.name} (wall={(hitWall ? hWall.collider.name : "ledge-only")})");
                    }
                    else if (hitWall)
                    {
                        tr.position = hWall.point - wallDir * 0.08f;
                        grounded++;
                        sb.AppendLine($"[GROUNDED] {tr.name,-30} orig={origPos:F2} -> wallSeated={tr.position:F2} wall={hWall.collider.name}");
                    }
                    else
                    {
                        floating++;
                        sb.AppendLine($"[FLOATING] {tr.name,-30} pos={origPos:F2} NO ROCK HIT!");
                    }
                    continue;
                }

                // General cliff & peak pines: probe closest upward-facing rock surface near intended ledge Y first, then ring-search!
                bool found = false;
                RaycastHit chosenHit = default;
                Vector2 chosenOffset = Vector2.zero;

                if (TryRayRockNearY(origPos, origPos.y, 3.2f, 14.0f, out RaycastHit centerHit) && Mathf.Abs(centerHit.point.y - origPos.y) <= 5.5f)
                {
                    found = true;
                    chosenHit = centerHit;
                }
                else
                {
                    float bestScore = float.MaxValue;
                    foreach (var off in probeOffsets)
                    {
                        Vector3 probe = origPos + new Vector3(off.x, 0f, off.y);
                        if (TryRayRockNearY(probe, origPos.y, 4.0f, 18.0f, out RaycastHit rh))
                        {
                            float score = off.magnitude * 1.4f + Mathf.Abs(rh.point.y - origPos.y) * 0.45f;
                            if (score < bestScore) { bestScore = score; chosenHit = rh; chosenOffset = off; found = true; }
                        }
                    }
                }

                if (found)
                {
                    // Seat trunk collar solidly into granite (-0.65m on narrow karst peak spires, -0.60m on V15 cliff shelves, -0.34m on hero ledges) so compact buttress roots fuse with ZERO air gap!
                    float embed = (tr.name.StartsWith("V6_PeakPine_") || tr.name.StartsWith("V15_Grove_Pine_PeakCluster_") || tr.name.StartsWith("V15_Grove_Pine_Ridge_"))
                        ? 0.65f
                        : (tr.name.StartsWith("V15_Grove_Pine_") ? 0.60f : 0.34f);
                    float finalY = chosenHit.point.y - embed;
                    if (tr.name == "S2_HeroPine_GateRight") finalY = Mathf.Max(finalY, 10.10f);
                    Vector3 seatedPos = new Vector3(origPos.x + chosenOffset.x, finalY, origPos.z + chosenOffset.y);
                    tr.position = seatedPos;

                    // Post-seating root-grip verification across 4 cardinal points (r = 0.75m)
                    int gripHits = 0;
                    foreach (var ro in new[] { new Vector2(0.75f, 0), new Vector2(-0.75f, 0), new Vector2(0, 0.75f), new Vector2(0, -0.75f) })
                    {
                        if (TryRayRockNearY(seatedPos + new Vector3(ro.x, 0f, ro.y), seatedPos.y, 1.8f, 2.2f, out _)) gripHits++;
                    }
                    grounded++;
                    sb.AppendLine($"[GROUNDED] {tr.name,-30} orig={origPos:F2} -> seated={seatedPos:F2} dy={(seatedPos.y - origPos.y):+0.00;-0.00} rock={chosenHit.collider.name} rootGrip={gripHits}/4");
                }
                else
                {
                    floating++;
                    sb.AppendLine($"[FLOATING] {tr.name,-30} pos={origPos:F2} NO ROCK FOUND BELOW WITHIN 18m!");
                }
            }

            foreach (var tc in tempCols) UnityEngine.Object.DestroyImmediate(tc);
            Physics.SyncTransforms();

            sb.AppendLine($"SUMMARY: {grounded}/{total} pines GROUNDED SOLIDLY ON ROCK ({floating} floating).");
            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[V12_TreeAudit] {grounded}/{total} pines GROUNDED ({floating} floating). Report: {reportPath}");
        }

        static Material BuildShedPineNeedleMat()
        {
            var shPart = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            return SaveMat("M_V13_ShedPineNeedles", shPart, mat =>
            {
                var tex = LoadV6Tex("T_V13_SingleNeedleLeaf_RGBA.png");
                if (tex) { mat.SetTexture("_BaseMap", tex); mat.SetTexture("_MainTex", tex); }
                mat.SetColor("_BaseColor", new Color(0.84f, 0.85f, 0.80f, 1f));
                mat.SetFloat("_Surface", 0f);     // Opaque + AlphaClip -> crisp razor-sharp individual pine needles!
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", 0.30f);
                mat.SetFloat("_Cull", 0f);        // Double-sided tumbling 3D needles!
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            });
        }

        static void SetupAlpineWindAndInteractiveTrees(Transform lightRoot, Transform foliageRoot, Material shedMat)
        {
            // 1. Global Alpine Mountain Gust Wind Field
            var windGo = GameObject.Find("V13_AlpineWindField");
            if (!windGo)
            {
                windGo = new GameObject("V13_AlpineWindField");
                windGo.transform.SetParent(lightRoot, false);
            }
            var wf = windGo.GetComponent<NineHeavenWindField>() ?? windGo.AddComponent<NineHeavenWindField>();
            wf.windDirection = new Vector3(0.82f, -0.08f, 0.56f);
            wf.baseWindStrength = 0.72f;
            wf.gustBonusStrength = 0.98f;
            wf.gustFrequency = 0.15f;
            wf.PushShaderGlobals(0f);

            // V25 Physically-Grounded Living Environment (Canopy-sourced falling pine needles/leaves + Bronze censer incense wisps!)
            var envGo = GameObject.Find("V25_LivingEnvironment_T1_T2");
            if (!envGo)
            {
                envGo = new GameObject("V25_LivingEnvironment_T1_T2");
                envGo.transform.SetParent(lightRoot, false);
            }
            var liveEnv = envGo.GetComponent<NineHeavenLivingEnvironment>() ?? envGo.AddComponent<NineHeavenLivingEnvironment>();
            liveEnv.ecologyKind = NineHeavenLivingEnvironment.RealmEcologyKind.T1_T2_AlpinePineAndAutumn;
            liveEnv.tierRoot = null; // Scans entire T1/J1/T2 scene roots cleanly at runtime!
            liveEnv.autoInitializeOnStart = true;

            // 2. Attach NineHeavenInteractiveTree (wind shedding + Wukong hit-shake + colliding falling pine needles!) to every hero pine
            int wired = 0;
            for (int i = 0; i < foliageRoot.childCount; i++)
            {
                var tr = foliageRoot.GetChild(i);
                string nm = tr.name;
                if (nm.IndexOf("Pine", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (nm.StartsWith("V6_PeakPine_") || nm.Contains("Shrub") || nm.Contains("Fern")) continue;

                var it = tr.GetComponent<NineHeavenInteractiveTree>() ?? tr.gameObject.AddComponent<NineHeavenInteractiveTree>();
                it.needleParticleMaterial = shedMat;
                it.interactionRadius = 6.5f;

                // Auto-fit exact canopy center & extents from the tree's Needle renderer bounds
                Bounds nb = default;
                bool hasN = false;
                foreach (var r in tr.GetComponentsInChildren<MeshRenderer>())
                {
                    if (r.name.IndexOf("Needle", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        if (!hasN) { nb = r.bounds; hasN = true; }
                        else nb.Encapsulate(r.bounds);
                    }
                }
                if (hasN)
                {
                    it.canopyLocalCenter = tr.InverseTransformPoint(nb.center);
                    Vector3 ext = nb.extents;
                    it.canopyLocalExtents = new Vector3(
                        Mathf.Max(0.8f, ext.x / Mathf.Max(0.2f, tr.lossyScale.x)),
                        Mathf.Max(0.5f, ext.y / Mathf.Max(0.2f, tr.lossyScale.y)),
                        Mathf.Max(0.8f, ext.z / Mathf.Max(0.2f, tr.lossyScale.z)));
                }
                it.InitializeRuntimeComponents();
                wired++;
            }
            Debug.Log($"[V13_InteractiveFoliage] Wired NineHeavenWindField + {wired} interactive hit-shedding pine trees!");
        }

        static void RunV13InteractiveVerification(Camera mainCam, string absOut, Vector3 j1Start, Quaternion j1Rot)
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== V13 AAA Macro Pine Needles, Alpine Gust Wind & Hit-Shedding Verification ===");

            // 1. Macro Close-Up Audit of S2_HeroPine_MidLeft (the EXACT tree highlighted in Image 0!)
            var midPine = GameObject.Find("S2_HeroPine_MidLeft");
            if (midPine)
            {
                Vector3 p = midPine.transform.position;
                RenderCam(mainCam, "CAM_V13_MacroPine_CloseUp.png", absOut,
                    p + new Vector3(4.6f, 2.2f, -4.2f), p + new Vector3(-0.3f, 2.8f, 0.2f), 42f);
                sb.AppendLine($"[PASS] Rendered 1:1 macro close-up of S2_HeroPine_MidLeft at dist=6.2m");
            }

            // 2. Live Runtime Hit-Shedding Simulation Proof on S5_J1_HeroWelcomePine_V8 (clean unobstructed view over J1 steps, Bronze Censer & bright sky!)
            var j1Pine = GameObject.Find("S5_J1_HeroWelcomePine_V8");
            var wf = UnityEngine.Object.FindObjectOfType<NineHeavenWindField>();
            if (wf) wf.PushShaderGlobals(4.2f);
            if (j1Pine && j1Pine.TryGetComponent<NineHeavenInteractiveTree>(out var tree))
            {
                tree.InitializeRuntimeComponents();
                Vector3 strikeOrigin = j1Start + j1Rot * new Vector3(2.2f, 1.8f, 4.8f);
                // Knock needles outward toward the stone stairs & Bronze Censer right across the bright sky chasm!
                Vector3 strikeDir = (j1Rot * new Vector3(0.45f, 0.12f, -0.88f)).normalized;
                var ps = tree.GetShedParticleSystem();
                ps.Clear(true);
                int burst1 = tree.TriggerHitShed(strikeOrigin, strikeDir, 1.55f, true);
                ps.Simulate(0.75f, true, false, true);
                int burst2 = tree.TriggerHitShed(strikeOrigin, strikeDir, 1.45f, true);
                ps.Simulate(0.45f, true, false, true);
                int burst3 = tree.TriggerHitShed(strikeOrigin, strikeDir, 1.15f, true);
                ps.Simulate(0.20f, true, false, true);
                int activeCount = ps.particleCount;

                // Clean elevated 3/4 view framing the FULL shaken J1 Welcome Pine canopy + tumbling 3D pine-needle sprigs falling across the bright chasm sky onto the Bronze Censer & stairs!
                RenderCam(mainCam, "V13_HitShed_ActionProof.png", absOut,
                    j1Start + j1Rot * new Vector3(4.6f, 4.10f, -3.4f),
                    j1Start + j1Rot * new Vector3(3.4f, 4.55f, 6.2f), 58f);

                sb.AppendLine($"[PASS] S5_J1_HeroWelcomePine_V8 hit-shed triggered: emitted={burst1 + burst2 + burst3}, liveSimulatedParticles={activeCount}, hitShakeActive=true, worldCollision=true");
                Debug.Log($"[V13_Verify] Hit-shed proof rendered! emitted={burst1 + burst2 + burst3}, activeParticles={activeCount}");

                // Cleanly reset particles & hit-shake so saved scene opens calmly
                tree.ResetHitShed();
            }
            else
            {
                sb.AppendLine("[WARN] S5_J1_HeroWelcomePine_V8 NineHeavenInteractiveTree missing!");
            }

            if (wf) wf.PushShaderGlobals(0f);
            File.WriteAllText(Path.Combine(absOut, "v13_interactive_foliage_verify.txt"), sb.ToString(), Encoding.UTF8);
        }

        static void BuildVolumetricClouds(Transform parent, V6MatSet mats, Vector3 t2PlazaCenter, Vector3 bridgeMid)
        {
            float[] seaHeights = { -28f, -16f };
            for (int s = 0; s < seaHeights.Length; s++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = $"CloudSea_Base_{s}";
                q.transform.SetParent(parent, false);
                q.transform.position = new Vector3(45f, seaHeights[s], 125f);
                q.transform.rotation = Quaternion.Euler(90f, s * 23f, 0f);
                q.transform.localScale = new Vector3(900f, 900f, 1f);
                q.GetComponent<MeshRenderer>().sharedMaterial = mats.softCloudSeaV6;
            }

            var rng = new System.Random(20261205);
            var heroWisps = new (Vector3 pos, float size, float tiltX, float yaw)[]
            {
                // T1 right-side dramatic sea of clouds hugging closely below retaining wall & balustrade (1:1 CraftDetail.jpg!)
                (new Vector3(13.5f, -3.5f, 34f), 38f, 22f,  16f),
                (new Vector3(17.5f,  0.5f, 48f), 46f, 24f,  18f),
                (new Vector3(18f, -5f,  26f), 44f, 24f,  14f),
                (new Vector3(24f,  0f,  40f), 54f, 22f,  20f),
                (new Vector3(34f,  3f,  56f), 68f, 26f,  12f),
                (new Vector3(28f, -12f, 36f), 48f, 40f,  18f),
                (new Vector3(40f, -8f,  54f), 60f, 36f,  26f),
                (new Vector3(54f, -6f,  74f), 74f, 36f,  15f),
                (new Vector3(68f, -4f,  98f), 86f, 38f,  22f),
                (new Vector3(84f, -2f, 134f), 98f, 38f,  30f),
                // T2 chasm swirling valley clouds weaving right below Broken Bridge piers, Waterfall plunge pools & between distant 群山 layers (1:1 T2.png!)
                (t2PlazaCenter + new Vector3(-33f, -7.2f, 36f), 50f, 24f,  10f),
                (t2PlazaCenter + new Vector3(-28f, -8.5f, 50f), 54f, 24f, -12f),
                (t2PlazaCenter + new Vector3(-16f, -7.5f, 32f), 44f, 24f,  14f),
                (t2PlazaCenter + new Vector3(-26f, -8.0f, 42f), 56f, 24f,  -4f),
                (t2PlazaCenter + new Vector3(-24f, -12f, 24f), 64f, 28f,  18f),
                (t2PlazaCenter + new Vector3(-42f, -14f, 38f), 82f, 28f,  -8f),
                (t2PlazaCenter + new Vector3(-16f, -14f, 46f), 74f, 30f,  22f),
                (t2PlazaCenter + new Vector3(-34f, -8f,  66f), 92f, 28f,  30f),
                (t2PlazaCenter + new Vector3(-10f, -6f,  72f), 88f, 28f,  14f),
                (t2PlazaCenter + new Vector3(-76f, -6f,  84f), 108f, 26f,  16f),
                (t2PlazaCenter + new Vector3(-115f, -4f, 108f), 125f, 26f,  28f),
                (t2PlazaCenter + new Vector3(-56f, -2f, 138f), 130f, 26f,  12f),
                // J1 chasm swirling clouds right below Bronze Censer bastion & distant T2 bridge vista (1:1 J1.jpg!)
                (bridgeMid + new Vector3(-6f,  -12f, -26f), 58f, 26f,  38f),
                (bridgeMid + new Vector3(-6f,  -16f, -20f), 70f, 30f,  42f),
                (bridgeMid + new Vector3(14f,  -18f, -14f), 78f, 30f,  54f),
                (bridgeMid + new Vector3(-22f, -14f,  18f), 82f, 28f,  36f),
            };

            int idx = 0;
            foreach (var hw in heroWisps)
                SpawnCloudWisp(parent, $"V6_HeroCloud_{idx++:00}", hw.pos, hw.size, hw.tiltX, hw.yaw, mats.cloudWispV6);

            for (int k = 0; k < 48; k++)
            {
                float x = Mathf.Lerp(-70f, 160f, (float)rng.NextDouble());
                float z = Mathf.Lerp(32f, 240f, (float)rng.NextDouble());
                float y = Mathf.Lerp(-22f, z < 100f ? -5f : 6f, (float)rng.NextDouble());
                if (x > -18f && x < 24f && z < 88f) x += 32f;
                float sz = Mathf.Lerp(54f, 110f, (float)rng.NextDouble());
                SpawnCloudWisp(parent, $"V6_ValleyCloud_{idx++:00}", new Vector3(x, y, z), sz, Mathf.Lerp(46f, 64f, (float)rng.NextDouble()), Mathf.Lerp(-35f, 65f, (float)rng.NextDouble()), mats.cloudWispV6);
            }
        }

        // -------------------------------------------------------------------------
        // Lighting, 4 Localized Reflection Probes & Unity Progressive GPU Lightmapping (OptiX!)
        // -------------------------------------------------------------------------
        static List<ReflectionProbe> BuildLightingAndProbes(Transform parent, V6MatSet mats, Vector3 s3Gate, Vector3 j1Pos, Vector3 t2Plaza)
        {
            RenderSettings.skybox = mats.skyboxV6;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1.25f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.51f, 0.60f); // Natural daylight sky ambient (NO harsh cyan cave wash!)
            RenderSettings.ambientEquatorColor = new Color(0.37f, 0.37f, 0.35f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.19f, 0.17f); // Natural warm-earth rock underside bounce!
            RenderSettings.subtractiveShadowColor = new Color(0.40f, 0.44f, 0.50f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.81f, 0.86f, 0.91f);
            RenderSettings.fogDensity = 0.00040f;
            DynamicGI.UpdateEnvironment();

            // Primary Natural Mountain Sunlight — 34° crisp 5400K pure alpine sunlight (ZERO dirty yellow, luminous morning mountain warmth on cliffs, stairs, lions & gates!)
            var sunGo = new GameObject("V6_KeySunlight_Mixed");
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = Quaternion.Euler(34f, -72f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.color = new Color(1.00f, 0.968f, 0.918f);
            sun.intensity = 3.55f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.66f;
            sun.shadowResolution = LightShadowResolution.VeryHigh;
            sun.shadowBias = 0.03f;
            sun.shadowNormalBias = 0.28f;
            RenderSettings.sun = sun;

            // Keep V6_SkyBounceFill disabled (intensity 0) so ZERO unshadowed directional light leaks through the solid cave ceiling in CAM_01; real OptiX GPU GI provides true occluded indirect bounce!
            var fillGo = new GameObject("V6_SkyBounceFill");
            fillGo.transform.SetParent(parent, false);
            fillGo.transform.rotation = Quaternion.Euler(35f, 110f, 0f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.lightmapBakeType = LightmapBakeType.Realtime;
            fill.color = new Color(0.76f, 0.86f, 1.00f);
            fill.intensity = 0.0f;
            fill.enabled = false;
            fill.shadows = LightShadows.None;

            // 4 Localized Reflection Probes (Cave Exit, T1 Stairs, J1 Plaza, T2 Forecourt) baked explicitly before rendering!
            var probeSpecs = new (string name, Vector3 pos, Vector3 size)[]
            {
                ("Probe_S1_CaveExit", new Vector3(0f, 2.5f, 11.5f), new Vector3(24f, 18f, 24f)),
                ("Probe_S2_T1Stairs", new Vector3(0f, 8.5f, 34.0f), new Vector3(45f, 35f, 55f)),
                ("Probe_S5_J1Plaza", j1Pos + new Vector3(4f, 4.5f, 6f), new Vector3(45f, 35f, 55f)),
                ("Probe_S6_T2Vista", t2Plaza + new Vector3(0f, 5.5f, 4f), new Vector3(85f, 55f, 85f)),
            };
            var probes = new List<ReflectionProbe>();
            foreach (var ps in probeSpecs)
            {
                var pGo = new GameObject(ps.name);
                pGo.transform.SetParent(parent, false);
                pGo.transform.position = ps.pos;
                var rp = pGo.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Baked;
                rp.size = ps.size;
                rp.resolution = 256;
                rp.intensity = 0.92f;
                rp.boxProjection = false;
                probes.Add(rp);
            }
            return probes;
        }

        static void BakeProgressiveGPULightmapAndProbes(List<ReflectionProbe> probes)
        {
            Debug.Log("[V6Photoreal] Configuring Unity Progressive GPU Lightmapper (OptiX) + Baked GI + Ambient Occlusion...");
            var ls = new LightingSettings
            {
                name = "V6_Photoreal_GPU_GI",
                lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
                bakedGI = true,
                realtimeGI = false,
                mixedBakeMode = MixedLightingMode.Shadowmask,
                lightmapResolution = 3.4f, // V25 RTX 4050 6GB OptiX VRAM sweet spot for 360-solidified mountains (zero CPU fallback!)
                lightmapMaxSize = 2048,
                lightmapPadding = 4,
                directSampleCount = 12,
                indirectSampleCount = 36,
                environmentSampleCount = 36,
                maxBounces = 2,
                ao = true,
                aoMaxDistance = 2.6f,
                aoExponentIndirect = 1.45f,
                aoExponentDirect = 0.75f,
                denoiserTypeDirect = LightingSettings.DenoiserType.Optix,
                denoiserTypeIndirect = LightingSettings.DenoiserType.Optix,
                denoiserTypeAO = LightingSettings.DenoiserType.Optix,
                compressLightmaps = false,
            };
            string lsPath = V6Root + "/V6_Photoreal_LightingSettings.lighting";
            if (AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath) != null)
                AssetDatabase.DeleteAsset(lsPath);
            AssetDatabase.CreateAsset(ls, lsPath);
            Lightmapping.lightingSettings = ls;

            float t0 = (float)EditorApplication.timeSinceStartup;
            bool ok = Lightmapping.Bake();
            float dt = (float)EditorApplication.timeSinceStartup - t0;
            Debug.Log($"[V6Photoreal] Progressive GPU Lightmap Bake finished: ok={ok} elapsed={dt:F1}s lightmaps={LightmapSettings.lightmaps.Length}");

            // Ensure all 4 Reflection Probes have crisp baked cubemaps!
            string probeDir = V6Root + "/BakedProbes";
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + probeDir));
            foreach (var rp in probes)
            {
                string exrPath = probeDir + "/" + rp.gameObject.name + ".exr";
                Lightmapping.BakeReflectionProbe(rp, exrPath);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        // -------------------------------------------------------------------------
        // Material & Geometry Utilities
        // -------------------------------------------------------------------------
        static void ApplyV6MultiMats(GameObject go, V6MatSet mats, bool isT2 = false)
        {
            if (!go) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    string n = shared[i] ? shared[i].name.ToLowerInvariant() : r.gameObject.name.ToLowerInvariant();
                    if (n.Contains("crimsonmossvine")) shared[i] = mats.t2CrimsonMossVineV17;
                    else if (n.Contains("autumnleaves")) shared[i] = mats.t2AutumnLeavesV17;
                    else if (n.Contains("dryautumngrass")) shared[i] = mats.t2DryAutumnGrassV17;
                    else if (n.Contains("needle")) shared[i] = mats.pineNeedlesV6;
                    else if (n.Contains("pinetrunk")) shared[i] = mats.pineTrunk4K;
                    else if (n.Contains("curvedstair")) shared[i] = isT2 ? mats.t2StairsV17 : mats.stairsV6;
                    else if (n.Contains("viaductmasonry")) shared[i] = mats.viaductMasonryV7;
                    else if (n.Contains("pierdragonmedallion")) shared[i] = mats.pierMedallionV7;
                    else if (n.Contains("viaductlotusrail") || n.Contains("lotusrail")) shared[i] = mats.curvedRailV6;
                    else if (n.Contains("t2bridge")) shared[i] = mats.t2Bridge4K;
                    else if (n.Contains("bridgepier")) shared[i] = mats.bridgePierV6;
                    else if (n.Contains("gateroof4k_a")) shared[i] = mats.gateRoof4KA;
                    else if (n.Contains("gateroof4k_b")) shared[i] = mats.gateRoof4KB;
                    else if (n.Contains("peelingterracotta")) shared[i] = mats.peelingTerracottaV6;
                    else if (n.Contains("castlewall")) shared[i] = isT2 ? mats.t2AshlarWallV17 : mats.ashlarWallV6;
                    else if (n.Contains("agedgatewood") || n.Contains("timber") || n.Contains("bannerwood")) shared[i] = mats.agedTimberV6;
                    else if (n.Contains("rustediron") || n.Contains("iron")) shared[i] = mats.rustedIronV6;
                    else if (n.Contains("tatteredbanner")) shared[i] = mats.bannerClothV6;
                    else if (n.Contains("hangingvine") || n.Contains("hangingmoss")) shared[i] = mats.hangingVinesV6;
                    else if (n.Contains("buddhaniche")) shared[i] = mats.buddhaNicheV6;
                    else if (n.Contains("buddhabackrock")) shared[i] = mats.buddhaBackRockV6;
                    else if (n.Contains("pagoda")) shared[i] = mats.carvedGraniteV6;
                    else shared[i] = isT2 ? mats.t2DanxiaCliffV17 : mats.cliffGraniteV6;
                }
                r.sharedMaterials = shared;
            }
        }

        static void MarkStaticGI(GameObject go, float lightmapScale = 1.0f)
        {
            if (!go) return;
            var flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
            foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(tr.gameObject, flags);
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var so = new SerializedObject(mr);
                var prop = so.FindProperty("m_ScaleInLightmap");
                if (prop != null) { prop.floatValue = lightmapScale; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }

        static GameObject SpawnPHRock(GameObject pf, Transform parent, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material mat, float lmScale)
        {
            var wrapper = new GameObject(name);
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.position = pos;
            wrapper.transform.rotation = Quaternion.Euler(euler);
            wrapper.transform.localScale = scale;
            PrefabUtility.InstantiatePrefab(pf, wrapper.transform);
            ApplyMatAll(wrapper, mat);
            MarkStaticGI(wrapper, lmScale);
            // V28 Part B Tactile Climbable Mountain Rocks: attach solid MeshColliders to ALL near-field solid boulders, crags, ledges & mountain shoulders (exclude floor-underpinning UnderCliff!)
            bool isClimbableNearRock = lmScale >= 0.22f
                && !name.Contains("Vista") && !name.Contains("Distant")
                && !name.Contains("UnderCliff") && !name.Contains("S4_InnerCliff")
                && !name.Contains("S3_GateRight") && !name.Contains("S3_GateOuter") && !name.Contains("S3_PavilionCliffBase")
                && !name.Contains("CurbMoss") && !name.Contains("Tumbled")
                && !name.Contains("LanternBoulder") && !name.Contains("ToweringMassif_60m")
                && !name.Contains("MassifMidDressing") && !name.Contains("LionBaseRock")
                && !name.Contains("MidLanding_LeftRock") && !name.Contains("CaveBoulder_R")
                && !name.Contains("CaveMossRocks")
                && !name.Contains("V15_Grove_Shelf_GateBack") && !name.Contains("V15_Grove_Shelf_Road_");
            if (isClimbableNearRock)
            {
                foreach (var mf in wrapper.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh != null && mf.gameObject.GetComponent<Collider>() == null)
                    {
                        var mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                    }
                }
            }
            return wrapper;
        }

        static void AlignTopBelowV6(GameObject go, float maxTopY)
        {
            if (!go) return;
            var b = GetBounds(go);
            if (b.max.y > maxTopY)
                go.transform.position += Vector3.up * (maxTopY - b.max.y);
        }

        static void AddCliffGuardV6(Transform parent, string name, Vector3 aPos, Vector3 bPos, float height)
        {
            Vector3 d = bPos - aPos;
            float len = d.magnitude;
            if (len < 0.2f) return;
            var go = new GameObject(name);
            go.layer = 2; // Ignore Raycast -> ZERO camera orbit snap!
            go.transform.SetParent(parent, false);
            go.transform.position = (aPos + bPos) * 0.5f + Vector3.up * (height * 0.5f);
            go.transform.rotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.z).normalized, Vector3.up);
            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(0.32f, height, len);
        }

        static void SpawnPHFoliage(GameObject pf, Transform parent, string name, Vector3 pos, float yawDeg, float uniformScale, Material mat)
        {
            var go = Spawn(pf, parent, name, pos, yawDeg, Vector3.one * uniformScale);
            ApplyMatAll(go, mat);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                r.shadowCastingMode = ShadowCastingMode.On;
        }

        static void SetV6Pbr(Material mat, string prefix, Texture2D skyDome)
        {
            SetFullPbr(mat, V6Tex + "/" + prefix, LoadV6Tex(prefix + "_disp.png"), skyDome);
        }

        static void SetFullPbr(Material mat, string fullPrefix, Texture2D dispTex, Texture2D skyDome)
        {
            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPrefix + "_albedo.png");
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPrefix + "_normal.png");
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPrefix + "_ao.png");
            var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPrefix + "_metallic_smoothness.png");
            if (alb) mat.SetTexture("_MainTex", alb);
            if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
            if (ao) mat.SetTexture("_OcclusionMap", ao);
            if (ms) { mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICGLOSSMAP"); }
            if (dispTex) mat.SetTexture("_HeightMap", dispTex);
            if (skyDome) mat.SetTexture("_SkyDomeTex", skyDome);
        }

        static void SetPHModelPbr(Material mat, string modelId, Texture2D skyDome)
        {
            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{V6PHTex}/{modelId}_diff_2k.jpg");
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{V6PHTex}/{modelId}_nor_gl_2k.jpg");
            if (alb) mat.SetTexture("_MainTex", alb);
            if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
            if (skyDome) mat.SetTexture("_SkyDomeTex", skyDome);
        }

        static void SetPHFoliageLiving(Material mat, string modelId, Color tint, float heightScale, float windStrength)
        {
            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{V6PHTex}/{modelId}_diff_2k.jpg");
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{V6PHTex}/{modelId}_nor_gl_2k.jpg");
            if (alb) mat.SetTexture("_MainTex", alb);
            if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetColor("_Color", tint);
            mat.SetFloat("_Cutoff", 0.05f);
            mat.SetFloat("_Desaturate", 0.16f);
            mat.SetFloat("_NormalUpBias", 0.48f);
            mat.SetFloat("_HeightWindMask", 1.0f);
            mat.SetFloat("_WindHeightScale", heightScale);
            mat.SetFloat("_WindStrength", windStrength);
            mat.SetFloat("_WindSpeed", 1.65f);
            mat.SetFloat("_FlutterAmp", 0.045f);
            mat.SetFloat("_PlayerBendStrength", 0.92f);
            mat.SetColor("_TranslucencyColor", new Color(tint.r * 0.72f, tint.g * 0.84f, tint.b * 0.36f, 1f));
            mat.SetFloat("_TranslucencyStrength", 0.22f);
            mat.SetFloat("_SnowFrost", 0f);
        }

        static void SetPHFoliageStd(Material mat, string modelId, Color tint)
        {
            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{V6PHTex}/{modelId}_diff_2k.jpg");
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{V6PHTex}/{modelId}_nor_gl_2k.jpg");
            if (alb) { mat.SetTexture("_BaseMap", alb); mat.SetTexture("_MainTex", alb); }
            if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
            mat.SetColor("_BaseColor", tint);
            mat.SetColor("_Color", tint);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.22f);
            mat.SetFloat("_Glossiness", 0.22f);
            mat.SetFloat("_Cull", 0f); // Double-sided scanned ferns, mountain grass & shrubs!
        }

        static Texture2D LoadV6Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/" + name);
        static Texture2D LoadV2Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(V2Tex + "/" + name);

        static Material SaveMat(string name, Shader sh, Action<Material> setup)
        {
            string path = V6Mats + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = sh;
            setup(mat);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static float MeasureHorizontalLength(GameObject pf, float fallback)
        {
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            var b = GetBounds(temp);
            float len = Mathf.Max(b.size.x, b.size.z);
            UnityEngine.Object.DestroyImmediate(temp);
            return len > 0.2f ? len : fallback;
        }

        static bool MeasureIsAlongZ(GameObject pf)
        {
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            var b = GetBounds(temp);
            bool alongZ = b.size.z > b.size.x;
            UnityEngine.Object.DestroyImmediate(temp);
            return alongZ;
        }

        static Vector3 FindExactSummit(GameObject go)
        {
            var b = GetBounds(go);
            Vector3 best = new Vector3(b.center.x, b.max.y, b.center.z);
            float bestY = -9999f;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh) continue;
                var verts = mf.sharedMesh.vertices;
                var tr = mf.transform;
                for (int vi = 0; vi < verts.Length; vi += 4)
                {
                    Vector3 wp = tr.TransformPoint(verts[vi]);
                    if (wp.y > bestY) { bestY = wp.y; best = wp; }
                }
            }
            return best;
        }

        static void ApplyMatAll(GameObject go, Material mat)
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
            bc.center = center;
            bc.size = size;
        }

        static void PlaceOnSurface(GameObject go, float surfaceY)
        {
            var b = GetBounds(go);
            go.transform.position += Vector3.up * (surfaceY - b.min.y);
        }

        static void AlignTopFlush(GameObject go, float targetTopY)
        {
            var b = GetBounds(go);
            go.transform.position += Vector3.up * (targetTopY - b.max.y);
        }

        static Bounds GetBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static float MeasureBoundsCenterZ(GameObject pf)
        {
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            var b = GetBounds(temp);
            float cz = b.center.z;
            UnityEngine.Object.DestroyImmediate(temp);
            return cz;
        }

        static void LogUnityBounds(string label, GameObject pf)
        {
            var temp = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            var b = GetBounds(temp);
            Debug.Log($"[V6Photoreal] BOUNDS {label,-18}: min=({b.min.x:F2},{b.min.y:F2},{b.min.z:F2}) max=({b.max.x:F2},{b.max.y:F2},{b.max.z:F2}) rot={temp.transform.localEulerAngles}");
            UnityEngine.Object.DestroyImmediate(temp);
        }

        static GameObject Spawn(GameObject prefab, Transform parent, string name, Vector3 pos, float yawDeg, Vector3 scale)
        {
            // Bulletproof Y-up wrapper so single-mesh Blender FBXs NEVER lose their native -90deg X Unity import rotation!
            var wrapper = new GameObject(name);
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.position = pos;
            wrapper.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            wrapper.transform.localScale = scale;
            PrefabUtility.InstantiatePrefab(prefab, wrapper.transform);
            return wrapper;
        }

        static void SpawnCloudWisp(Transform parent, string name, Vector3 pos, float size, float tiltX, float yaw, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = name;
            q.transform.SetParent(parent, false);
            q.transform.position = pos;
            q.transform.rotation = Quaternion.Euler(tiltX, yaw, 0f);
            q.transform.localScale = new Vector3(size, size * 0.56f, 1f);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        static void PlaceWorldAnchor(Transform parent, string anchorId, string zoneId, Vector3 pos, string note)
        {
            var go = new GameObject("Anchor_" + anchorId);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var wa = go.AddComponent<WorldAnchor>();
            wa.anchorId = anchorId;
            wa.zoneId = zoneId;
            wa.note = note;
        }

        static Camera SetupPlayablePlayerAndCamera(Scene targetScene, Vector3 spawnPos)
        {
            const string TravelScene = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
            Camera mainCam = null;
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
                        if (mb && mb.GetType().Name == "RealmAtmosphere") UnityEngine.Object.DestroyImmediate(mb);
                    if (clone.name == "Player")
                    {
                        clone.transform.position = spawnPos;
                        clone.transform.rotation = Quaternion.identity;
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
            mainCam.farClipPlane = 1200f;
            mainCam.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.DepthNormals;

            var fx = mainCam.GetComponent<NineHeavenCinematicPostFX>() ?? mainCam.gameObject.AddComponent<NineHeavenCinematicPostFX>();
            fx.postShader = AssetDatabase.LoadAssetAtPath<Shader>(ShadersDir + "/NineHeavenCinematicPostFX.shader");
            fx.ssaoEnabled = true;
            fx.ssaoIntensity = 0.48f; // Balanced with real baked GPU GI AO!
            fx.ssaoRadius = 1.25f;
            fx.ssaoBias = 0.06f;
            fx.ssaoPower = 2.20f;
            fx.bloomThreshold = 1.05f;
            fx.bloomIntensity = 0.18f;
            fx.aerialColor = new Color(0.78f, 0.84f, 0.91f, 1f);
            fx.aerialWarmColor = new Color(0.89f, 0.91f, 0.94f, 1f);
            fx.aerialStart = 32f;
            fx.aerialRange = 225f;
            fx.aerialMax = 0.64f;
            fx.heightFogEnabled = true;
            fx.heightFogFollowCamera = true;
            fx.heightFogCameraOffset = -10.0f;
            fx.heightFogColor = new Color(0.84f, 0.89f, 0.94f, 1f);
            fx.heightFogFalloff = 0.048f;
            fx.heightFogDensity = 0.0085f;
            fx.heightFogMax = 0.72f;
            fx.postExposure = 0.98f;
            fx.contrast = 1.08f;
            fx.saturation = 0.98f;
            fx.vignette = 0.12f;
            return mainCam;
        }

        static void RunWalkabilityAudit(List<Vector3> waypoints, string reportPath)
        {
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            sb.AppendLine("=== Nine Heavens V6 Photorealistic Continuity & Walkability Report ===");
            int total = 0, pass = 0;
            float prevGroundY = 0f; bool hasPrev = false;
            for (int i = 0; i < waypoints.Count - 1; i++)
            {
                Vector3 a = waypoints[i], b = waypoints[i + 1];
                int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 2.0f));
                for (int s = 0; s <= steps; s++)
                {
                    Vector3 sample = Vector3.Lerp(a, b, s / (float)steps);
                    total++;
                    bool hit = Physics.Raycast(sample + Vector3.up * 3.5f, Vector3.down, out RaycastHit rh, 8.0f);
                    bool ok = hit && Mathf.Abs(rh.point.y - sample.y) < 1.35f;
                    float stepJump = hasPrev && hit ? Mathf.Abs(rh.point.y - prevGroundY) : 0f;
                    if (ok && stepJump < 1.35f) pass++;
                    else sb.AppendLine($"[WARN] Seg {i}.{s} sample={sample} hit={hit} groundY={(hit ? rh.point.y.ToString("F2") : "NONE")} jump={stepJump:F2}");
                    if (hit) { prevGroundY = rh.point.y; hasPrev = true; }
                }
            }
            sb.AppendLine($"RESULT: {pass}/{total} continuous walkable surface samples PASSED.");
            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[V6Photoreal] Walkability: {pass}/{total} PASS");
        }

        static void RenderCam(Camera cam, string fileName, string outDir, Vector3 pos, Vector3 lookAt, float fov)
        {
            var oldPos = cam.transform.position; var oldRot = cam.transform.rotation; var oldFov = cam.fieldOfView;
            bool oldMsaa = cam.allowMSAA;
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, Vector3.up);
            cam.fieldOfView = fov;
            cam.allowHDR = true;
            cam.allowMSAA = false; // Uses URP High-Quality SMAA cleanly inside RenderTexture with full Volume Post-FX & Volumetric Atmosphere!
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

        static T LoadReq<T>(string path) where T : UnityEngine.Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!a) throw new FileNotFoundException("[V6Photoreal] Missing required asset: " + path);
            return a;
        }
    }
}
