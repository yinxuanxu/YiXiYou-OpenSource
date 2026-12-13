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
    /// Builds the isolated V2 Nine Heavens Benchmark Scene:
    /// Continuous playable route: S1 Cave Exit -> S2 T1 26.6deg Grand Stairs -> S3 Gate & Cloud Pavilion
    /// -> S4 Switchback Cliff Stairs -> S5 J1 Seamless Transition (Arch + Bronze Censer Bastion) -> S6 T2 Karst Bridge & Cliff Gate.
    /// Zero edits to any baseline scene or original asset.
    /// </summary>
    public static class BuildNineHeavenV2Benchmark
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";
        const string V2Root = Kit + "/V2_Benchmark_Candidate";
        const string V2Models = V2Root + "/Models";
        const string V2Tex = V2Root + "/Textures";
        const string V2Mats = V2Root + "/Materials";
        const string ShadersDir = Kit + "/Unified_AG_Candidate/Shaders";
        const string ScenePath = V2Root + "/NineHeaven_V2_T1_J1_T2.unity";
        const string OutDir = "../../_experiments/colab/antigravity/v2_benchmark_renders";

        // 12 steps * 0.18m rise = 2.16m, 12 steps * 0.36m run = 4.32m (exact 26.565 deg)
        const float FlightRun = 4.32f;
        const float FlightRise = 2.16f;
        const float StairPitchDeg = 26.565f;

        [MenuItem("Tools/忆西游/Build V2 Benchmark (T1 -> J1 -> T2)")]
        public static void BuildAll()
        {
            Debug.Log("[V2Benchmark] === Starting Nine Heavens V2 Benchmark Build ===");
            ConfigureImportedAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var mats = BuildV2Materials();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var envRoot = new GameObject("V2_Environment");
            var routeRoot = new GameObject("V2_Route_S1_to_S6");
            var cliffRoot = new GameObject("V2_Cliffs_And_Karst");
            var foliageRoot = new GameObject("V2_LivingFoliage");
            var cloudRoot = new GameObject("V2_VolumetricClouds");
            var lightRoot = new GameObject("V2_Lighting_And_Probes");

            // Load V2 + V3 + V4 + V5 Sculpted Hero Landmarks
            var pfStair = LoadAsset<GameObject>(V2Models + "/Stair_26deg_Monolithic_V3.fbx") ?? LoadAsset<GameObject>(V2Models + "/Stair_26deg_Flight.fbx");
            var pfStairCol = LoadAsset<GameObject>(V2Models + "/Stair_26deg_Flight_Col.fbx");
            var pfWall = LoadAsset<GameObject>(V2Models + "/RetainingWall_Ashlar_8x14m.fbx");
            var pfLanding = LoadAsset<GameObject>(V2Models + "/Landing_6x6m.fbx");
            var pfSlopedRail = LoadOptional<GameObject>(V2Models + "/OrnateBalustrade_Sloped_V5.fbx") ?? LoadAsset<GameObject>(V2Models + "/Sloped_LotusRail_26deg.fbx");
            var pfFlatRailV5 = LoadOptional<GameObject>(V2Models + "/OrnateBalustrade_Flat_V5.fbx");
            var pfCaveV5 = LoadOptional<GameObject>(V2Models + "/CaveArch_Sculpted_V5.fbx");
            var pfGrandPalaceGateV5 = LoadOptional<GameObject>(V2Models + "/T2_GrandPalaceGate_Complex_V5.fbx");
            var pfBrokenViaductV5 = LoadOptional<GameObject>(V2Models + "/T2_BrokenChasmViaduct_V5.fbx");
            var pfGnarledPineV5 = LoadOptional<GameObject>(V2Models + "/GnarledPine_OverhangHero_V5.fbx");
            var pfWildShrubV5 = LoadOptional<GameObject>(V2Models + "/WildShrub_Litter_V5.fbx");
            var pfCliffA = LoadAsset<GameObject>(V2Models + "/Cliff_SculptedWall_V3_A.fbx") ?? LoadAsset<GameObject>(V2Models + "/Cliff_GraniteWall_A.fbx");
            var pfCliffB = LoadAsset<GameObject>(V2Models + "/Cliff_SculptedWall_V3_B.fbx") ?? LoadAsset<GameObject>(V2Models + "/Cliff_RockShoulder_B.fbx");
            var pfLionPedestal = LoadAsset<GameObject>(V2Models + "/LionPedestal_Tall_V4.fbx") ?? LoadAsset<GameObject>(V2Models + "/LionPedestal_Carved_V3.fbx");
            var pfFloatingBuddha = LoadAsset<GameObject>(V2Models + "/FloatingBuddhaRock_Chains_V4.fbx");
            var pfStonePagoda = LoadAsset<GameObject>(V2Models + "/StonePagoda_Stupa_V4.fbx");
            var pfViaductV4 = LoadAsset<GameObject>(V2Models + "/T2_HeroViaduct_Bridge_V4.fbx");
            var pfWaterfallV4 = LoadAsset<GameObject>(V2Models + "/Waterfall_Ribbon_V4.fbx");
            var pfMassifA = LoadAsset<GameObject>(V2Models + "/BroadMountainMassif_V4_A.fbx");
            var pfMassifB = LoadAsset<GameObject>(V2Models + "/BroadMountainMassif_V4_B.fbx");
            var pfBoulders = LoadAsset<GameObject>(V2Models + "/Boulder_Cluster_V3.fbx");
            var pfHangingVine = LoadAsset<GameObject>(V2Models + "/HangingVine_Moss_V3.fbx");
            var pfKarstC = LoadAsset<GameObject>(V2Models + "/Cliff_KarstPillar_C.fbx");
            var pfPineHero = LoadAsset<GameObject>(V2Models + "/Pine_Hero_Living_A.fbx");
            var pfPineOver = LoadAsset<GameObject>(V2Models + "/Pine_Overhang_B.fbx");
            var pfSeamFern = LoadAsset<GameObject>(V2Models + "/GroundSeam_GravelFern_4m.fbx");

            // Load existing hero sculpted assets (READ-ONLY)
            var pfCave = LoadAsset<GameObject>(Kit + "/Tier1/T1_05_CaveShell/T1_05_CaveShell.prefab");
            var pfRockShoulder = LoadAsset<GameObject>(Kit + "/Tier1/T1_06_RockShoulder/T1_06_RockShoulder.prefab");
            var pfGate1 = LoadAsset<GameObject>(Kit + "/Tier1/T1_03_Gate/T1_03_Gate.prefab");
            var pfPavilion = LoadAsset<GameObject>(Kit + "/Tier1/T1_04_Pavilion/T1_04_Pavilion.prefab");
            var pfLantern = LoadAsset<GameObject>(Kit + "/Tier1/T1_08_StoneLantern/T1_08_StoneLantern.prefab");
            var pfArchway = LoadAsset<GameObject>(Kit + "/Tier1/T1_09_StoneArchway/T1_09_StoneArchway.prefab");
            var pfLion = LoadAsset<GameObject>(Kit + "/StoneLion/StoneLion_NineHeaven.prefab");
            var pfFlatRailLegacy = LoadAsset<GameObject>(Kit + "/Unified_AG_Candidate/Models/T1_10_LotusRail_LOD.fbx");
            var pfFlatRail = pfFlatRailV5 ?? pfFlatRailLegacy;
            float flatRailBaseLen = pfFlatRailV5 ? 2.40f : 2.36f;
            var pfShrubOrFern = pfWildShrubV5 ?? pfSeamFern;
            bool useWildShrubV5 = pfWildShrubV5 != null;
            var pfCenser = LoadAsset<GameObject>(Kit + "/Tier3/T3_RitualCenser/T3_RitualCenser.prefab");
            var pfKarstPier = LoadAsset<GameObject>(Kit + "/Tier2/T2_KarstPier/T2_KarstPier.prefab");
            var pfBridge2 = LoadAsset<GameObject>(Kit + "/Tier2/T2_StoneBridge/T2_StoneBridge.prefab");
            var pfCliffGate2 = LoadAsset<GameObject>(Kit + "/Tier2/T2_CliffGate/T2_CliffGate.prefab");
            var pfMossStele = LoadAsset<GameObject>(Kit + "/Tier2/T2_MossStele/T2_MossStele.prefab");

            var flatRailOrigMat = AssetDatabase.LoadAssetAtPath<Material>(Kit + "/Tier1/T1_10_LotusRail/T1_10_LotusRail.mat");
            Material flatRailMat = mats.carvedStoneV3;

            // Keep a continuous polyline of walkable waypoints for automated continuity testing
            var walkPath = new List<Vector3>();

            // =========================================================================
            // S1: 还阳洞口与双狮出洞台 (Z = 0..18, Y = 0) — V5 Jagged Fractured Granite Cave + Crisp Puddle Pools + Bonsai Pine!
            // =========================================================================
            var cave = pfCaveV5
                ? Spawn(pfCaveV5, cliffRoot.transform, "S1_CaveArch_Sculpted_V5", new Vector3(0f, -0.05f, 0.5f), 0f, new Vector3(1.06f, 1.14f, 1.0f))
                : Spawn(pfCave, cliffRoot.transform, "S1_CaveShell", new Vector3(0f, -0.35f, 4.5f), 0f, new Vector3(1.15f, 1.15f, 1.2f));
            ApplyMaterialAll(cave, mats.caveShellDS);

            for (int k = 0; k < 3; k++)
            {
                float z = k * 6f;
                var l = Spawn(pfLanding, routeRoot.transform, $"S1_Landing_{k}", new Vector3(0f, 0f, z), 0f, Vector3.one);
                ApplyMaterialAll(l, mats.caveFlagstoneV5);
                EnsureBoxCollider(l, new Vector3(0f, -0.5f, 3f), new Vector3(6.2f, 1.0f, 6.2f));
            }
            // Retaining wall flush directly underneath right edge of S1 exit
            PlaceRetainingWall(pfWall, routeRoot.transform, "S1_RightWall", new Vector3(0.05f, -0.08f, 14f), 0f, mats.retainingWallV3);
            // Ornate flat lotus rail on right side of cave exit landing
            PlaceFlatRailsAlongLine(pfFlatRail, routeRoot.transform, "S1_RightRail", new Vector3(2.82f, 0f, 10.5f), new Vector3(2.82f, 0f, 17.6f), flatRailMat, flatRailBaseLen);

            // Dramatic rim-bounce inside S1 cave mouth (preserves rich dark cave chiaroscuro framing bright sky, EXACT A_还阳洞口.png!)
            var caveLightGo = new GameObject("S1_CaveBounceLight");
            caveLightGo.transform.SetParent(lightRoot.transform, false);
            caveLightGo.transform.position = new Vector3(0.30f, 3.05f, 8.6f);
            var caveLt = caveLightGo.AddComponent<Light>();
            caveLt.type = LightType.Point;
            caveLt.color = new Color(0.95f, 0.92f, 0.87f);
            caveLt.intensity = 0.56f;
            caveLt.range = 14f;
            caveLt.shadows = LightShadows.None;

            // V5 Set-Dressing inside & flanking Cave Mouth: Mossy Rubble Boulders + Lush Wild Alpine Crevice Shrubs + Overarching Bonsai Pine!
            if (pfBoulders)
            {
                var bCaveL = Spawn(pfBoulders, cliffRoot.transform, "S1_CaveBoulders_L", new Vector3(-3.35f, 0.0f, 12.2f), 22f, new Vector3(0.75f, 0.72f, 0.85f));
                ApplyMaterialAll(bCaveL, mats.warmForeCliffV3);
                var bCaveL2 = Spawn(pfBoulders, cliffRoot.transform, "S1_CaveBoulders_L2", new Vector3(-3.65f, 0.0f, 8.2f), 145f, new Vector3(0.65f, 0.65f, 0.75f));
                ApplyMaterialAll(bCaveL2, mats.warmForeCliffV3);
                var bCaveR = Spawn(pfBoulders, cliffRoot.transform, "S1_CaveBoulders_R", new Vector3(3.45f, 0.0f, 8.4f), -65f, new Vector3(0.60f, 0.62f, 0.70f));
                ApplyMaterialAll(bCaveR, mats.warmForeCliffV3);
            }
            if (pfWildShrubV5)
            {
                var sCaveL = Spawn(pfWildShrubV5, foliageRoot.transform, "S1_CaveShrub_L", new Vector3(-2.75f, 0.0f, 7.6f), 84f, new Vector3(0.82f, 0.88f, 0.82f));
                ApplyV5MultiMaterials(sCaveL, mats);
                var sCaveR = Spawn(pfWildShrubV5, foliageRoot.transform, "S1_CaveShrub_R", new Vector3(2.75f, 0.0f, 7.3f), -95f, new Vector3(0.78f, 0.84f, 0.78f));
                ApplyV5MultiMaterials(sCaveR, mats);
                var sCaveOutL = Spawn(pfWildShrubV5, foliageRoot.transform, "S1_CaveShrub_OutL", new Vector3(-2.85f, 0.0f, 10.6f), 70f, new Vector3(0.88f, 0.94f, 0.88f));
                ApplyV5MultiMaterials(sCaveOutL, mats);
                var sCaveOutR = Spawn(pfWildShrubV5, foliageRoot.transform, "S1_CaveShrub_OutR", new Vector3(2.85f, 0.0f, 10.1f), -75f, new Vector3(0.84f, 0.90f, 0.84f));
                ApplyV5MultiMaterials(sCaveOutR, mats);
            }
            if (pfGnarledPineV5)
            {
                // Iconic bonsai pine rooted DEEP inside solid left granite cliff, sweeping cleanly across upper cave sky (ZERO exposed root cone!)
                var caveExitPine = Spawn(pfGnarledPineV5, foliageRoot.transform, "S1_CaveExit_HeroPine", new Vector3(-6.8f, 3.8f, 14.2f), -12f, new Vector3(1.04f, 0.94f, 1.04f));
                ApplyV5MultiMaterials(caveExitPine, mats);
                var caveExitPine2 = Spawn(pfGnarledPineV5, foliageRoot.transform, "S1_CaveExit_HeroPine_Crown", new Vector3(-7.4f, 4.4f, 15.8f), -18f, new Vector3(0.96f, 0.86f, 0.96f));
                ApplyV5MultiMaterials(caveExitPine2, mats);
            }

            // Monumental Carved Cloud-Scroll Lion Pedestal (LionPedestal_Tall_V4: 1.95m tall matching T1.png 1:1!)
            Vector3 lionPosL = new Vector3(-2.72f, 0f, 15.8f);
            var lionPedestalL = Spawn(pfLionPedestal ?? pfLanding, routeRoot.transform, "S1_HeroLion_Pedestal_L", lionPosL, 0f, Vector3.one);
            ApplyMaterialAll(lionPedestalL, mats.carvedStoneV3);
            var heroLionL = Spawn(pfLion, routeRoot.transform, "S1_HeroLion_Left", new Vector3(lionPosL.x, 1.95f, lionPosL.z), 112f, new Vector3(1.06f, 1.06f, 1.06f));
            ApplyMaterialAll(heroLionL, mats.lionStoneV5);
            PlaceOnSurface(heroLionL, 1.95f);

            // Right exit lion seated DEAD-CENTER on Carved Cloud-Scroll Pedestal (1.55m scale beside cave exit railing)
            Vector3 lionPosR = new Vector3(3.05f, 0f, 11.6f);
            var lionPedestalR = Spawn(pfLionPedestal ?? pfLanding, routeRoot.transform, "S1_CaveLion_Pedestal_R", lionPosR, 0f, new Vector3(0.84f, 0.78f, 0.84f));
            ApplyMaterialAll(lionPedestalR, mats.carvedStoneV3);
            var caveLionR = Spawn(pfLion, routeRoot.transform, "S1_CaveLion_Right", new Vector3(lionPosR.x, 1.52f, lionPosR.z), -110f, new Vector3(0.90f, 0.90f, 0.90f));
            ApplyMaterialAll(caveLionR, mats.lionStoneV5);
            PlaceOnSurface(caveLionR, 1.95f * 0.78f);

            walkPath.Add(new Vector3(0f, 0f, 2.0f));
            walkPath.Add(new Vector3(0f, 0f, 12f));
            walkPath.Add(new Vector3(0f, 0f, 17.5f));

            // =========================================================================
            // S2: T1 标志性双段 26.57° 实体大楼梯 → 第一天门 (Z = 18..58.56, Y = 0 -> 17.28)
            // 1:1 复刻 T1.png & T1_GrandStairs_CraftDetail.jpg!
            // =========================================================================
            // Flight 1: 3 chained 26.57 deg flights (Z = 18.0 -> 30.96, Y = 0 -> 6.48)
            Vector3 curPos = new Vector3(0f, 0f, 18.0f);
            curPos = BuildStairRun(
                routeRoot.transform, cliffRoot.transform, foliageRoot.transform,
                "S2_Flight1", curPos, 0f, 3,
                pfStair, pfStairCol, pfSlopedRail, pfWall, pfShrubOrFern, useWildShrubV5,
                mats, true, false, true, walkPath);

            // Mid Landing at Z = 30.96 .. 36.96, Y = 6.48 (with projecting stone bastion on right matching T1_GrandStairs_CraftDetail.jpg!)
            var midLand = Spawn(pfLanding, routeRoot.transform, "S2_MidLanding", curPos, 0f, Vector3.one);
            ApplyMaterialAll(midLand, mats.flagstoneFloorV3);
            EnsureBoxCollider(midLand, new Vector3(0f, -0.5f, 3f), new Vector3(6.4f, 1.0f, 6.2f));
            // Projecting outer stone bastion flush at Y = 6.48 with ashlar retaining wall flush underneath!
            var midBastion = Spawn(pfLanding, routeRoot.transform, "S2_MidLanding_Bastion", curPos + new Vector3(2.8f, 0f, 0.2f), 0f, new Vector3(0.62f, 1.0f, 0.92f));
            ApplyMaterialAll(midBastion, mats.flagstoneFloorV3);
            PlaceRetainingWall(pfWall, routeRoot.transform, "S2_MidBastion_Wall1", curPos + new Vector3(1.70f, -0.06f, 3.0f), 0f, mats.retainingWallV3);
            PlaceRetainingWall(pfWall, routeRoot.transform, "S2_MidBastion_Wall2", curPos + new Vector3(1.65f, -13.0f, 3.0f), 0f, mats.retainingWallV3);
            PlaceFlatRailsAlongLine(pfFlatRail, routeRoot.transform, "S2_MidRail_R", curPos + new Vector3(4.52f, 0f, 0.4f), curPos + new Vector3(4.52f, 0f, 5.6f), flatRailMat, flatRailBaseLen);
            PlaceFlatRailsAlongLine(pfFlatRail, routeRoot.transform, "S2_MidRail_Front", curPos + new Vector3(2.85f, 0f, 0.35f), curPos + new Vector3(4.52f, 0f, 0.35f), flatRailMat, flatRailBaseLen);
            PlaceFlatRailsAlongLine(pfFlatRail, routeRoot.transform, "S2_MidRail_Back", curPos + new Vector3(2.85f, 0f, 5.65f), curPos + new Vector3(4.52f, 0f, 5.65f), flatRailMat, flatRailBaseLen);
            // Mid-landing stone lantern
            var midLantern = Spawn(pfLantern, routeRoot.transform, "S2_MidLantern", curPos + new Vector3(3.1f, 0f, 5.1f), -90f, Vector3.one);
            PlaceOnSurface(midLantern, curPos.y);
            // Left wild mountain shrubs & boulders on mid landing
            var midFern = Spawn(pfShrubOrFern, foliageRoot.transform, "S2_MidLanding_Shrub", curPos + new Vector3(-3.05f, -0.05f, 2.8f), useWildShrubV5 ? 82f : 0f, useWildShrubV5 ? new Vector3(0.85f, 0.88f, 0.85f) : new Vector3(1.0f, 0.95f, 1.25f));
            if (useWildShrubV5) ApplyV5MultiMaterials(midFern, mats); else ApplyLivingFoliageMaterials(midFern, mats);
            if (pfBoulders)
            {
                var midBld = Spawn(pfBoulders, cliffRoot.transform, "S2_MidLanding_Boulders", curPos + new Vector3(-4.0f, -0.15f, 2.5f), 40f, new Vector3(0.85f, 0.85f, 1.0f));
                ApplyMaterialAll(midBld, mats.warmForeCliffV3);
            }

            walkPath.Add(curPos + new Vector3(0f, 0f, 3.0f));
            curPos += new Vector3(0f, 0f, 6.0f); // (0, 6.48, 36.96)

            // Flight 2: 5 chained 26.57 deg flights (Z = 36.96 -> 58.56, Y = 6.48 -> 17.28)
            curPos = BuildStairRun(
                routeRoot.transform, cliffRoot.transform, foliageRoot.transform,
                "S2_Flight2", curPos, 0f, 5,
                pfStair, pfStairCol, pfSlopedRail, pfWall, pfShrubOrFern, useWildShrubV5,
                mats, true, false, true, walkPath);

            // =========================================================================
            // S2 V3 SCULPTED WARM-UMBER GRANITE CLIFFS (REPLACES old slotted AI rocks! ZERO black horizontal slits!)
            // =========================================================================
            // Sculpted Cliff_SculptedWall_V3_A/B hugging the entire left side of S1 & S2 solidly from Y=-5 up to Y=+26!
            PlaceHeroRock(pfCliffA, cliffRoot.transform, "S2_V3Cliff_L1", new Vector3(-7.6f, -0.5f, 19.5f), 12f, new Vector3(1.05f, 1.05f, 1.05f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S2_V3Cliff_L2", new Vector3(-7.9f, 4.2f, 29.8f), -14f, new Vector3(1.12f, 1.15f, 1.10f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffA, cliffRoot.transform, "S2_V3Cliff_L3", new Vector3(-8.1f, 9.6f, 41.2f), 174f, new Vector3(1.15f, 1.18f, 1.15f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S2_V3Cliff_L4", new Vector3(-7.8f, 15.2f, 52.8f), 18f, new Vector3(1.18f, 1.22f, 1.18f), mats.warmForeCliffV3);
            // Towering backdrop mountain ridge behind left cliff
            PlaceHeroRock(pfCliffA, cliffRoot.transform, "S2_V3BackdropCliff_1", new Vector3(-15.5f, 9.0f, 26.0f), 25f, new Vector3(1.65f, 1.70f, 1.65f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S2_V3BackdropCliff_2", new Vector3(-16.8f, 16.5f, 46.0f), 160f, new Vector3(1.80f, 1.85f, 1.80f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffA, cliffRoot.transform, "S2_V3BackdropCliff_3", new Vector3(-15.8f, 21.5f, 62.0f), -22f, new Vector3(1.75f, 1.80f, 1.75f), mats.warmForeCliffV3);

            // Rubble boulders & drooping cliff vines packed organically along the left cliff-to-stair seam!
            if (pfBoulders)
            {
                PlaceHeroRock(pfBoulders, cliffRoot.transform, "S2_SeamBoulder_1", new Vector3(-4.0f, 0.2f, 19.5f), 15f, new Vector3(0.85f, 0.85f, 0.95f), mats.warmForeCliffV3);
                PlaceHeroRock(pfBoulders, cliffRoot.transform, "S2_SeamBoulder_2", new Vector3(-4.2f, 3.2f, 25.5f), 118f, new Vector3(0.90f, 0.90f, 1.00f), mats.warmForeCliffV3);
                PlaceHeroRock(pfBoulders, cliffRoot.transform, "S2_SeamBoulder_3", new Vector3(-4.2f, 9.2f, 41.0f), -42f, new Vector3(0.95f, 0.95f, 1.05f), mats.warmForeCliffV3);
                PlaceHeroRock(pfBoulders, cliffRoot.transform, "S2_SeamBoulder_4", new Vector3(-4.1f, 14.5f, 51.5f), 78f, new Vector3(0.92f, 0.92f, 1.05f), mats.warmForeCliffV3);
            }
            // Remove dark vertical cliff vine silhouettes on pale granite; keep lush mossy boulders along left seam!
            // Overarching V5 sculptural Huangshan bonsai pine delicately framing upper-left sky corner of CAM_02 (T1.png 1:1, clear of Gate!)
            if (pfGnarledPineV5)
            {
                var pineT1Over = Spawn(pfGnarledPineV5, foliageRoot.transform, "S2_HeroPine_Overhang_L", new Vector3(-6.3f, 7.35f, 16.4f), -10f, new Vector3(0.98f, 0.92f, 0.98f));
                ApplyV5MultiMaterials(pineT1Over, mats);
            }
            else
            {
                var pineT1Over = Spawn(pfPineOver, foliageRoot.transform, "S2_HeroPine_Overhang_L", new Vector3(-8.8f, 12.6f, 25.0f), 94f, new Vector3(1.18f, 1.08f, 1.18f));
                ApplyLivingFoliageMaterials(pineT1Over, mats);
            }
            // Right under-cliff rock anchor descending cleanly beneath the ashlar retaining walls (exact Cliff_V3 top = +10.5..12*scaleY!)
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S2_RightUnderCliff_1", new Vector3(6.8f, -20.5f, 24.0f), -42f, new Vector3(1.4f, 1.7f, 1.5f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffA, cliffRoot.transform, "S2_RightUnderCliff_2", new Vector3(7.8f, -15.5f, 45.0f), 130f, new Vector3(1.4f, 1.7f, 1.5f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S2_RightUnderCliff_3", new Vector3(9.0f, -7.0f, 59.5f), 15f, new Vector3(1.35f, 1.6f, 1.45f), mats.warmForeCliffV3);

            // Mid-high left pine peeking behind Flight 2
            var pineT1MidL = Spawn(pfPineHero, foliageRoot.transform, "S2_HeroPine_MidLeft", new Vector3(-6.4f, 15.2f, 44.5f), 32f, new Vector3(1.08f, 1.05f, 1.08f));
            ApplyLivingFoliageMaterials(pineT1MidL, mats);
            // Right-side gate silhouette pine set back beside S3 Gate so CAM_03 opens straight into billowing cumulus clouds!
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S2_GateRightPineCragBase", new Vector3(11.8f, 1.8f, 64.5f), 148f, new Vector3(0.98f, 1.28f, 0.98f), mats.warmForeCliffV3);
            var pineT1Right = Spawn(pfPineHero, foliageRoot.transform, "S2_HeroPine_GateRight", new Vector3(11.2f, 14.0f, 64.5f), -58f, new Vector3(1.18f, 1.14f, 1.18f));
            ApplyLivingFoliageMaterials(pineT1Right, mats);

            // =========================================================================
            // S3: 首座天门高台与左侧望云亭观海台 (Z = 58.56..76.56, Y = 17.28)
            // =========================================================================
            Vector3 s3Start = curPos; // (0, 17.28, 58.56)
            for (int k = 0; k < 3; k++)
            {
                var p = s3Start + new Vector3(0f, 0f, k * 6f);
                var l = Spawn(pfLanding, routeRoot.transform, $"S3_GateTerrace_{k}", p, 0f, Vector3.one);
                ApplyMaterialAll(l, mats.graniteAshlar);
                EnsureBoxCollider(l, new Vector3(0f, -0.5f, 3f), new Vector3(6.4f, 1.0f, 6.2f));
                PlaceRetainingWall(pfWall, routeRoot.transform, $"S3_Wall_R_{k}", p + new Vector3(0.05f, -0.08f, 3f), 0f, mats.retainingWallV3);
                PlaceFlatRailsAlongLine(pfFlatRail, routeRoot.transform, $"S3_Rail_R_{k}", p + new Vector3(2.85f, 0f, 0.2f), p + new Vector3(2.85f, 0f, 5.8f), flatRailMat, flatRailBaseLen);
            }
            // First Heaven Gate crowning the top of S2 Grand Staircase (weathered antique stone-timber tone matching T1.png!)
            var gate1 = Spawn(pfGate1, routeRoot.transform, "S3_FirstHeavenGate", s3Start + new Vector3(0f, 0f, 3.0f), 0f, new Vector3(1.08f, 1.08f, 1.08f));
            ApplyMaterialAll(gate1, mats.j1GateAntiqueV5);
            PlaceOnSurface(gate1, s3Start.y);
            var gateLanternL = Spawn(pfLantern, routeRoot.transform, "S3_GateLantern_L", s3Start + new Vector3(-2.65f, 0f, 0.7f), 90f, Vector3.one);
            PlaceOnSurface(gateLanternL, s3Start.y);
            var gateLanternR = Spawn(pfLantern, routeRoot.transform, "S3_GateLantern_R", s3Start + new Vector3(2.65f, 0f, 0.7f), -90f, Vector3.one);
            PlaceOnSurface(gateLanternR, s3Start.y);

            // Side branch terrace on left -> Cloud Pavilion (望云亭)
            Vector3 pavBranchStart = s3Start + new Vector3(-3.0f, 0f, 10.5f);
            for (int k = 0; k < 3; k++)
            {
                var p = pavBranchStart + new Vector3(-k * 6f - 3f, 0f, -3f);
                var l = Spawn(pfLanding, routeRoot.transform, $"S3_PavBranch_{k}", p, 0f, Vector3.one);
                ApplyMaterialAll(l, mats.graniteAshlar);
                EnsureBoxCollider(l, new Vector3(0f, -0.5f, 3f), new Vector3(6.4f, 1.0f, 6.2f));
            }
            Vector3 pavCenter = pavBranchStart + new Vector3(-15f, 0f, 0f);
            PlaceHeroRock(pfRockShoulder, cliffRoot.transform, "S3_PavilionCliffBase", pavCenter + new Vector3(0f, -9.5f, 0f), 40f, new Vector3(2.2f, 1.9f, 2.2f), mats.rockShoulderDS);
            var pavilion = Spawn(pfPavilion, routeRoot.transform, "S3_CloudPavilion", pavCenter, 25f, new Vector3(1.05f, 1.05f, 1.05f));
            PlaceOnSurface(pavilion, s3Start.y);
            var pavPine = Spawn(pfPineOver, foliageRoot.transform, "S3_PavilionPine", pavCenter + new Vector3(-4.2f, -0.2f, -3.5f), 48f, new Vector3(1.1f, 1.05f, 1.1f));
            ApplyLivingFoliageMaterials(pavPine, mats);

            walkPath.Add(s3Start + new Vector3(0f, 0f, 3.0f));
            walkPath.Add(s3Start + new Vector3(0f, 0f, 12.0f));
            walkPath.Add(s3Start + new Vector3(0f, 0f, 17.5f));

            // =========================================================================
            // S4: 首门外云崖折返爬升大阶 (Y = 17.28 -> 30.24)
            // =========================================================================
            curPos = s3Start + new Vector3(0f, 0f, 18.0f); // (0, 17.28, 76.56)
            // Curve +28 deg right along sheer mountain cliff: 3 flights (+6.48 m -> 23.76)
            curPos = BuildStairRun(
                routeRoot.transform, cliffRoot.transform, foliageRoot.transform,
                "S4_CliffRunA", curPos, 28f, 3,
                pfStair, pfStairCol, pfSlopedRail, pfWall, pfShrubOrFern, useWildShrubV5,
                mats, true, false, true, walkPath);

            // Cliffside turn landing (Y = 23.76)
            var s4Turn = Spawn(pfLanding, routeRoot.transform, "S4_TurnLanding", curPos, 28f, new Vector3(1.15f, 1.0f, 1.15f));
            ApplyMaterialAll(s4Turn, mats.graniteAshlar);
            EnsureBoxCollider(s4Turn, new Vector3(0f, -0.5f, 3f), new Vector3(7.0f, 1.0f, 7.0f));
            PlaceRetainingWall(pfWall, routeRoot.transform, "S4_TurnWall", curPos + Quaternion.Euler(0, 28f, 0) * new Vector3(0.45f, -0.08f, 3.2f), 28f, mats.retainingWallV3);
            PlaceHeroRock(pfRockShoulder, cliffRoot.transform, "S4_InnerCliff_1", curPos + new Vector3(-11.5f, -3.0f, -2.0f), 55f, new Vector3(1.8f, 2.0f, 1.8f), mats.rockShoulderDS);
            walkPath.Add(curPos + Quaternion.Euler(0, 28f, 0) * new Vector3(0f, 0f, 3.4f));

            // Continue climbing another 3 flights at +12 deg (+6.48 m -> 30.24)
            curPos = curPos + Quaternion.Euler(0, 28f, 0) * new Vector3(0f, 0f, 6.2f);
            curPos = BuildStairRun(
                routeRoot.transform, cliffRoot.transform, foliageRoot.transform,
                "S4_CliffRunB", curPos, 12f, 3,
                pfStair, pfStairCol, pfSlopedRail, pfWall, pfShrubOrFern, useWildShrubV5,
                mats, true, false, true, walkPath);

            // =========================================================================
            // S5: J1 跨重无缝过渡 — V5 宽场斜构图 + 仿古灰石门 + 60m 深谷云壑遥望 T2 巨桥与红宫门
            // 1:1 复刻 J1_T1_to_T2_Transition.jpg!!
            // =========================================================================
            Vector3 j1Start = curPos; // ~ (11.5, 30.24, 108.5)
            float j1Yaw = 12f;
            Quaternion j1Rot = Quaternion.Euler(0f, j1Yaw, 0f);

            // Wide Open Flat Flagstone Plaza (12m wide x 12m deep at Y = 30.24!)
            for (int gx = -1; gx <= 0; gx++)
            {
                for (int gz = 0; gz <= 1; gz++)
                {
                    Vector3 tilePos = j1Start + j1Rot * new Vector3(gx * 6.0f + 1.8f, 0f, gz * 6.0f);
                    var tile = Spawn(pfLanding, routeRoot.transform, $"S5_J1_OpenPlaza_{gx}_{gz}", tilePos, j1Yaw, new Vector3(1.02f, 1.0f, 1.02f));
                    ApplyMaterialAll(tile, mats.flagstoneFloorV3);
                    EnsureBoxCollider(tile, new Vector3(0f, -0.5f, 3.0f), new Vector3(6.2f, 1.0f, 6.2f));
                }
            }
            PlaceRetainingWall(pfWall, routeRoot.transform, "S5_J1_PlazaWall_1", j1Start + j1Rot * new Vector3(2.1f, -0.08f, 3.6f), j1Yaw, mats.retainingWallV3);
            PlaceRetainingWall(pfWall, routeRoot.transform, "S5_J1_PlazaWall_2", j1Start + j1Rot * new Vector3(2.1f, -0.08f, 9.6f), j1Yaw, mats.retainingWallV3);
            // Sweeping foreground right balustrade curving smoothly into Censer Bastion (NO criss-cross inner rail!)
            PlaceFlatRailsAlongLine(pfFlatRail, routeRoot.transform, "S5_J1_PlazaRail_Approach",
                j1Start + j1Rot * new Vector3(3.15f, 0f, 0.2f), j1Start + j1Rot * new Vector3(5.8f, 0f, 3.8f), flatRailMat, flatRailBaseLen);

            // J1 Temple Archway on LEFT-CENTER of plaza with weathered antique stone-timber material (EXACT J1_T1_to_T2_Transition.jpg!)
            float j1GateYaw = j1Yaw - 10f;
            Quaternion j1GateRot = Quaternion.Euler(0f, j1GateYaw, 0f);
            Vector3 j1GatePos = j1Start + j1Rot * new Vector3(-2.1f, 0f, 8.6f);
            var j1Gate = Spawn(pfGate1, routeRoot.transform, "S5_J1_TransitionGate", j1GatePos, j1GateYaw, new Vector3(1.08f, 1.12f, 1.08f));
            ApplyMaterialAll(j1Gate, mats.j1GateAntiqueV5);
            PlaceOnSurface(j1Gate, j1Start.y);

            // Unified Pale-Taupe Sculpted Granite Cliff + center crag & sculptural V5 bonsai pine sweeping out over the misty chasm!
            PlaceHeroRock(pfCliffA, cliffRoot.transform, "S5_J1_LeftCliff", j1Start + j1Rot * new Vector3(-13.8f, 0.8f, 7.6f), 142f, new Vector3(1.12f, 1.22f, 1.12f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S5_J1_CenterCrag", j1Start + j1Rot * new Vector3(3.6f, -3.5f, 14.5f), -35f, new Vector3(0.72f, 0.68f, 0.72f), mats.warmForeCliffV3);
            if (pfBoulders)
            {
                PlaceHeroRock(pfBoulders, cliffRoot.transform, "S5_J1_LeftBoulders", j1Start + j1Rot * new Vector3(-6.4f, -0.1f, 3.2f), 30f, new Vector3(0.85f, 0.85f, 0.95f), mats.warmForeCliffV3);
                PlaceHeroRock(pfBoulders, cliffRoot.transform, "S5_J1_MidBoulders", j1Start + j1Rot * new Vector3(2.6f, -0.1f, 10.8f), 115f, new Vector3(0.72f, 0.68f, 0.76f), mats.warmForeCliffV3);
            }
            if (pfWildShrubV5)
            {
                var j1ShrubL = Spawn(pfWildShrubV5, foliageRoot.transform, "S5_J1_Shrub_L", j1Start + j1Rot * new Vector3(-5.0f, 0f, 4.5f), j1Yaw + 70f, new Vector3(0.78f, 0.80f, 0.78f));
                ApplyV5MultiMaterials(j1ShrubL, mats);
                var j1ShrubC = Spawn(pfWildShrubV5, foliageRoot.transform, "S5_J1_Shrub_C", j1Start + j1Rot * new Vector3(2.8f, 0f, 11.4f), j1Yaw - 40f, new Vector3(0.74f, 0.78f, 0.74f));
                ApplyV5MultiMaterials(j1ShrubC, mats);
            }
            if (pfGnarledPineV5)
            {
                // Graceful overarching top-left pine canopy framing CAM_04 upper-left sky above J1 Gate
                var j1PineOver = Spawn(pfGnarledPineV5, foliageRoot.transform, "S5_J1_PineOverhang", j1Start + j1Rot * new Vector3(-6.8f, 6.0f, 4.6f), j1Yaw - 8f, new Vector3(1.06f, 0.98f, 1.06f));
                ApplyV5MultiMaterials(j1PineOver, mats);
                // Full multi-tier ancient Huangshan bonsai pine springing from center crag beside J1 gate (EXACT J1_T1_to_T2_Transition.jpg!)
                var j1PineCenter = Spawn(pfGnarledPineV5, foliageRoot.transform, "S5_J1_PineCenterCrag", j1Start + j1Rot * new Vector3(1.4f, 1.2f, 11.4f), j1Yaw - 20f, new Vector3(1.18f, 1.12f, 1.18f));
                ApplyV5MultiMaterials(j1PineCenter, mats);
                var j1PineCrownFill = Spawn(pfPineHero, foliageRoot.transform, "S5_J1_PineCenterCrownFill", j1Start + j1Rot * new Vector3(4.0f, 0.8f, 13.6f), j1Yaw - 42f, new Vector3(1.05f, 0.96f, 1.05f));
                ApplyLivingFoliageMaterials(j1PineCrownFill, mats);
            }
            else
            {
                var j1PineOver = Spawn(pfPineOver, foliageRoot.transform, "S5_J1_PineOverhang", j1Start + j1Rot * new Vector3(-9.2f, 8.8f, 3.8f), j1Yaw + 82f, new Vector3(1.18f, 1.12f, 1.18f));
                ApplyLivingFoliageMaterials(j1PineOver, mats);
                var j1PineCenter = Spawn(pfPineHero, foliageRoot.transform, "S5_J1_PineCenterCrag", j1Start + j1Rot * new Vector3(3.8f, 0.5f, 12.8f), j1Yaw - 48f, new Vector3(1.18f, 1.14f, 1.18f));
                ApplyLivingFoliageMaterials(j1PineCenter, mats);
            }

            walkPath.Add(j1Start + j1Rot * new Vector3(0f, 0f, 3.2f));
            walkPath.Add(j1Start + j1Rot * new Vector3(-1.8f, 0f, 8.6f));

            // Wide Open Projecting Bronze-Censer Scenic Bastion on the RIGHT cliff edge (ZERO criss-crossing inner rails!)
            Vector3 bastionOrigin = j1Start + j1Rot * new Vector3(8.2f, 0f, 4.8f);
            Quaternion bastRot = Quaternion.Euler(0, j1Yaw + 10f, 0);
            var j1Bastion = Spawn(pfLanding, routeRoot.transform, "S5_J1_CenserBastion", bastionOrigin, j1Yaw + 10f, new Vector3(1.38f, 1.0f, 1.38f));
            ApplyMaterialAll(j1Bastion, mats.flagstoneFloorV3);
            EnsureBoxCollider(j1Bastion, new Vector3(0f, -0.5f, 4.1f), new Vector3(8.3f, 1.0f, 8.3f));
            PlaceRetainingWall(pfWall, routeRoot.transform, "S5_J1_BastionWall_1", bastionOrigin + bastRot * new Vector3(1.15f, -0.06f, 4.1f), j1Yaw + 10f, mats.retainingWallV3);
            PlaceRetainingWall(pfWall, routeRoot.transform, "S5_J1_BastionWall_2", bastionOrigin + bastRot * new Vector3(0.15f, -0.06f, 5.15f), j1Yaw + 100f, mats.retainingWallV3);
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S5_J1_BastionUnderCliff", bastionOrigin + bastRot * new Vector3(1.5f, -22.5f, 4.5f), 32f, new Vector3(1.6f, 1.8f, 1.6f), mats.warmForeCliffV3);
            // Outer cliff edge lotus balustrade ONLY on outer perimeter — completely clean open stone terrace to the Bronze Censer!
            PlaceFlatRailsAlongLine(pfFlatRail, routeRoot.transform, "S5_J1_BastRail_Right",
                bastionOrigin + bastRot * new Vector3(3.15f, 0f, 0.40f), bastionOrigin + bastRot * new Vector3(3.15f, 0f, 7.65f), flatRailMat, flatRailBaseLen);
            // Low outer curb lip (no high railing blocking censer silhouette against the misty chasm!)
            Vector3 censerPos = bastionOrigin + bastRot * new Vector3(1.9f, 0f, 6.2f);
            var j1Censer = Spawn(pfCenser, routeRoot.transform, "S5_J1_RitualCenser", censerPos, j1Yaw + 35f, new Vector3(1.18f, 1.18f, 1.18f));
            PlaceOnSurface(j1Censer, j1Start.y);

            // Distant chasm ruined viaduct + upper-right cliffside red temple vista soaring CLEANLY ABOVE bright valley mist behind J1 Bronze Censer (EXACT J1_T1_to_T2_Transition.jpg!)
            if (pfBrokenViaductV5)
            {
                Vector3 j1VistaBridgePos = j1Start + j1Rot * new Vector3(8.5f, 7.2f, 44.0f);
                var j1VistaBridge = Spawn(pfBrokenViaductV5, routeRoot.transform, "S5_J1_DistantChasmViaduct_Vista", j1VistaBridgePos, j1Yaw + 72f, new Vector3(0.76f, 0.78f, 0.76f));
                ApplyV5MultiMaterials(j1VistaBridge, mats);
            }
            if (pfGrandPalaceGateV5)
            {
                Vector3 j1VistaTemplePos = j1Start + j1Rot * new Vector3(31.5f, 10.2f, 49.0f);
                PlaceHeroRock(pfCliffA, cliffRoot.transform, "S5_J1_DistantTempleCliff", j1VistaTemplePos + new Vector3(2f, -15.5f, 2f), j1Yaw - 35f, new Vector3(1.6f, 2.0f, 1.5f), mats.warmForeCliffV3);
                var j1VistaTemple = Spawn(pfGrandPalaceGateV5, routeRoot.transform, "S5_J1_DistantCliffTemple_Vista", j1VistaTemplePos, j1Yaw - 48f, new Vector3(0.76f, 0.76f, 0.76f));
                ApplyV5MultiMaterials(j1VistaTemple, mats);
            }
            // V5 WIDE-CHASM ROUTING (opens 60m luminous misty cloud chasm behind J1 Censer!):
            // 4 flights curving gently LEFT (-6 deg) hugging the inner granite cliff -> Y = 38.88m
            float j1ClimbYaw = j1Yaw - 18f;
            curPos = j1GatePos + j1GateRot * new Vector3(0f, 0f, 3.2f);
            curPos = BuildStairRun(
                routeRoot.transform, cliffRoot.transform, foliageRoot.transform,
                "S5_J1_TransitionClimb", curPos, j1ClimbYaw, 4,
                pfStair, pfStairCol, pfSlopedRail, pfWall, pfShrubOrFern, useWildShrubV5,
                mats, true, false, true, walkPath);
            PlaceHeroRock(pfCliffA, cliffRoot.transform, "S5_J1_ClimbLeftCliff", curPos + new Vector3(-11.5f, -4.0f, -8.0f), 160f, new Vector3(1.3f, 1.6f, 1.4f), mats.warmForeCliffV3);

            // Scenic 18m Cliffside Flagstone Walkway curving gracefully NE (+14 deg) along the sheer left abyss rim before the T2 Viaduct!
            float j1WalkYaw = j1Yaw + 2f;
            Quaternion j1WalkRot = Quaternion.Euler(0f, j1WalkYaw, 0f);
            for (int wk = 0; wk < 3; wk++)
            {
                Vector3 wp = curPos + j1WalkRot * new Vector3(0f, 0f, wk * 6.0f);
                var wl = Spawn(pfLanding, routeRoot.transform, $"S5_CliffWalkway_{wk}", wp, j1WalkYaw, new Vector3(1.04f, 1.0f, 1.04f));
                ApplyMaterialAll(wl, mats.flagstoneFloorV3);
                EnsureBoxCollider(wl, new Vector3(0f, -0.5f, 3.0f), new Vector3(6.4f, 1.0f, 6.4f));
                PlaceRetainingWall(pfWall, routeRoot.transform, $"S5_CliffWalkWall_{wk}", wp + j1WalkRot * new Vector3(0.05f, -0.08f, 3.0f), j1WalkYaw, mats.retainingWallV3);
                PlaceFlatRailsAlongLine(pfFlatRail, routeRoot.transform, $"S5_CliffWalkRail_{wk}",
                    wp + j1WalkRot * new Vector3(2.85f, 0f, 0.2f), wp + j1WalkRot * new Vector3(2.85f, 0f, 5.8f), flatRailMat, flatRailBaseLen);
                walkPath.Add(wp + j1WalkRot * new Vector3(0f, 0f, 3.0f));
            }
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S5_CliffWalkLeftWall", curPos + j1WalkRot * new Vector3(-9.5f, -2.5f, 9.0f), 25f, new Vector3(1.4f, 1.7f, 1.6f), mats.warmForeCliffV3);
            curPos = curPos + j1WalkRot * new Vector3(0f, 0f, 18.0f);

            // =========================================================================
            // S6: T2 60m云壑可通行悬桥 → 湿青石镜面大前庭 → 左中景三拱断桥与三股瀑布 → 双段陡阶与铁链佛龛 → 双层朱红悬崖宫阙群
            // 1:1 复刻 T2.png 黄金构图 + 100% 连续无跳跃通行!!
            // =========================================================================
            float t2Yaw = 78f; // Spans dramatically 60m away across CAM_04's misty cloud chasm AND enters BACK-LEFT of T2 Plaza so CAM_05's chasm is 100% WIDE OPEN!
            Quaternion t2Rot = Quaternion.Euler(0f, t2Yaw, 0f);
            Vector3 t2BridgeEntry = curPos;

            // Bridgehead landing with mossy stele
            var t2Head = Spawn(pfLanding, routeRoot.transform, "S6_T2_BridgeHead", t2BridgeEntry, t2Yaw, new Vector3(1.18f, 1.0f, 1.18f));
            ApplyMaterialAll(t2Head, mats.flagstoneFloorV3);
            EnsureBoxCollider(t2Head, new Vector3(0f, -0.5f, 3.5f), new Vector3(7.4f, 1.0f, 7.4f));
            PlaceRetainingWall(pfWall, routeRoot.transform, "S6_T2_HeadWall", t2BridgeEntry + t2Rot * new Vector3(0.45f, -0.08f, 3.4f), t2Yaw, mats.retainingWallV3);
            var t2Stele = Spawn(pfMossStele, routeRoot.transform, "S6_T2_MossStele", t2BridgeEntry + t2Rot * new Vector3(-2.6f, 0f, 3.4f), t2Yaw + 90f, Vector3.one);
            PlaceOnSurface(t2Stele, t2BridgeEntry.y);
            walkPath.Add(t2BridgeEntry + t2Rot * new Vector3(0f, 0f, 3.4f));

            // Monumental 32m Playable 3-Arch Ancient Stone Viaduct spanning across CAM_04's luminous misty valley!
            Vector3 bridgeStart = t2BridgeEntry + t2Rot * new Vector3(0f, 0f, 6.8f);
            float bridgeSpan = 32.0f;
            Vector3 bridgeMid = bridgeStart + t2Rot * new Vector3(0f, 0f, bridgeSpan * 0.5f);
            Vector3 bridgeEnd = bridgeStart + t2Rot * new Vector3(0f, 0f, bridgeSpan);

            if (pfViaductV4)
            {
                var viaduct = Spawn(pfViaductV4, routeRoot.transform, "S6_T2_HeroViaduct_V4", bridgeStart, t2Yaw, Vector3.one);
                ApplyV4MultiMaterials(viaduct, mats);
                if (pfHangingVine)
                {
                    for (int sp = 0; sp < 3; sp++)
                    {
                        Vector3 vPos = bridgeStart + t2Rot * new Vector3(2.4f, -1.8f, 5.5f + sp * 10.5f);
                        var bv = Spawn(pfHangingVine, foliageRoot.transform, $"S6_T2_BridgeArchVines_{sp}", vPos, t2Yaw + 90f, new Vector3(0.85f, 0.78f, 0.85f));
                        ApplyMaterialAll(bv, mats.hangingVineV3);
                    }
                }
            }
            else
            {
                for (int sp = 0; sp < 3; sp++)
                {
                    Vector3 spanPos = bridgeStart + t2Rot * new Vector3(0f, 0f, (sp + 0.5f) * (bridgeSpan / 3f));
                    var bridgeObj = Spawn(pfBridge2, routeRoot.transform, $"S6_T2_StoneBridge_{sp}", spanPos, t2Yaw + 90f, new Vector3(1.14f, 1.55f, 1.18f));
                    ApplyMaterialAll(bridgeObj, mats.retainingWallV3);
                    AlignTopFlush(bridgeObj, t2BridgeEntry.y + 1.05f);
                }
            }

            // Smooth invisible deck collider over 32m viaduct for guaranteed continuous walkability!
            var deckColGo = new GameObject("S6_T2_BridgeDeckCollider");
            deckColGo.transform.SetParent(routeRoot.transform, false);
            deckColGo.transform.SetPositionAndRotation(bridgeMid + Vector3.down * 0.45f, t2Rot);
            var bc = deckColGo.AddComponent<BoxCollider>();
            bc.size = new Vector3(5.8f, 0.9f, bridgeSpan + 3.2f);

            // Solid unified-granite abutment cliffs strictly BELOW deck level
            PlaceHeroRock(pfCliffA, cliffRoot.transform, "S6_BridgeAbutment_A", bridgeStart + new Vector3(0f, -22.8f, 0f), 20f, new Vector3(1.5f, 1.8f, 1.5f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S6_BridgeAbutment_B", bridgeEnd + new Vector3(0f, -21.2f, 0f), 110f, new Vector3(1.6f, 1.9f, 1.6f), mats.warmForeCliffV3);
            walkPath.Add(bridgeMid);
            walkPath.Add(bridgeEnd);

            // === TRUE 1:1 T2.png GROUND-LEVEL PLAZA (bridgeEnd arrives cleanly at BACK-LEFT local (-7.2, 0, -8.8)!) ===
            float t2StairYaw = 8f;
            Quaternion t2StairRot = Quaternion.Euler(0f, t2StairYaw, 0f);
            Vector3 t2PlazaCenter = bridgeEnd + t2StairRot * new Vector3(7.2f, 0f, 8.8f);

            // Wide walkable Wet-Flagstone Foreground Plaza (4x3 grid so BOTH bridgeEnd(-7.2,-8.8) AND CAM_05(+5.6,-10.5) & LowerStairs(+2.4,+2.2) sit 100% solid!)
            for (int px = -2; px <= 1; px++)
            {
                for (int pz = -2; pz <= 0; pz++)
                {
                    Vector3 pPos = t2PlazaCenter + t2StairRot * new Vector3(px * 5.8f, 0f, pz * 5.8f);
                    var pl = Spawn(pfLanding, routeRoot.transform, $"S6_T2_MainPlaza_{px}_{pz}", pPos, t2StairYaw, new Vector3(1.03f, 1.0f, 1.03f));
                    ApplyMaterialAll(pl, mats.flagstoneFloorV3);
                    EnsureBoxCollider(pl, new Vector3(0f, -0.5f, 3.0f), new Vector3(6.3f, 1.0f, 6.3f));
                }
            }
            walkPath.Add(t2PlazaCenter + t2StairRot * new Vector3(-1.5f, 0f, -4.0f));

            // ICONIC T2.png WIDE-OPEN LEFT CHASM: 44m DRAMATICALLY BROKEN 3-ARCH VIADUCT + TIMBER TIE-BEAMS + RED BANNER + UNOBSTRUCTED TWIN WATERFALL!
            if (pfBrokenViaductV5 || pfViaductV4)
            {
                // Exact camera-ray trigonometry (CAM_05 looks yaw -30 deg):
                // Arch 1 + Banner at far-left above Stone Lantern, BROKEN ARCH 2 + TIMBER TIE-BEAMS + STALACTITES dead-center of chasm (-47 deg), Arch 3 receding cleanly (-32 deg) — 100% UNOBSTRUCTED!
                Vector3 chasmBridgePos = t2PlazaCenter + t2StairRot * new Vector3(-46.0f, 9.6f, 4.5f);
                var chasmViaduct = Spawn(pfBrokenViaductV5 ?? pfViaductV4, routeRoot.transform, "S6_T2_BrokenChasmViaduct_V5", chasmBridgePos, t2StairYaw + 38f, new Vector3(0.98f, 1.02f, 0.98f));
                ApplyV5MultiMaterials(chasmViaduct, mats);
                if (pfHangingVine)
                {
                    Quaternion cbRot = Quaternion.Euler(0f, t2StairYaw + 38f, 0f);
                    for (int sp = 0; sp < 3; sp++)
                    {
                        Vector3 vPos = chasmBridgePos + cbRot * new Vector3(2.3f, -2.0f, 6.5f + sp * 13.0f);
                        var bv = Spawn(pfHangingVine, foliageRoot.transform, $"S6_T2_ChasmArchVines_{sp}", vPos, t2StairYaw + 128f, new Vector3(0.85f, 0.90f, 0.85f));
                        ApplyMaterialAll(bv, mats.hangingVineV3);
                    }
                }
            }
            if (pfWaterfallV4)
            {
                // Unobstructed sparkling multi-stream white waterfall IN FRONT of cliff face (-27 deg chasm window between Arch 3 and Bronze Censer, EXACT T2.png!)
                Vector3 wf2Pos = t2PlazaCenter + t2StairRot * new Vector3(-19.5f, 5.2f, 34.5f);
                var wf2 = Spawn(pfWaterfallV4, cloudRoot.transform, "S6_T2_Cam5Waterfall_Main", wf2Pos, t2StairYaw + 205f, new Vector3(1.55f, 1.48f, 1.0f));
                ApplyMaterialAll(wf2, mats.waterfallV4);
                var wf2Sub = Spawn(pfWaterfallV4, cloudRoot.transform, "S6_T2_Cam5Waterfall_Side", wf2Pos + t2StairRot * new Vector3(-5.5f, -2.0f, -2.2f), t2StairYaw + 208f, new Vector3(1.18f, 1.25f, 1.0f));
                ApplyMaterialAll(wf2Sub, mats.waterfallV4);
                var wf2Cliff = Spawn(pfCliffA, cliffRoot.transform, "S6_T2_Cam5WaterfallCliff", wf2Pos + t2StairRot * new Vector3(-2.5f, -15.5f, 9.5f), t2StairYaw + 18f, new Vector3(1.65f, 2.05f, 1.35f));
                ApplyMaterialAll(wf2Cliff, mats.warmForeCliffV3);
            }

            // Swirling billowing 3D cumulus cloud banks tucked inside the chasm right below the Broken Viaduct & Waterfall (and below J1 Distant Bridge!)
            SpawnCloudWisp(cloudRoot.transform, "T2_ChasmCloud_1", t2PlazaCenter + t2StairRot * new Vector3(-22f, -10f, 22f), 62f, 32f, t2StairYaw + 12f, mats.cloudWisp);
            SpawnCloudWisp(cloudRoot.transform, "T2_ChasmCloud_2", t2PlazaCenter + t2StairRot * new Vector3(-38f, -14f, 36f), 82f, 28f, t2StairYaw - 8f, mats.cloudWisp);
            SpawnCloudWisp(cloudRoot.transform, "T2_ChasmCloud_3", t2PlazaCenter + t2StairRot * new Vector3(-16f, -16f, 44f), 74f, 30f, t2StairYaw + 22f, mats.cloudWisp);
            SpawnCloudWisp(cloudRoot.transform, "J1_ChasmCloud_Mid1", bridgeMid + new Vector3(-8f, -17f, -24f), 68f, 30f, 18f, mats.cloudWisp);
            SpawnCloudWisp(cloudRoot.transform, "J1_ChasmCloud_Mid2", bridgeMid + new Vector3(12f, -21f, -16f), 78f, 28f, -12f, mats.cloudWisp);

            // Grounded unified granite cliffs strictly UNDERNEATH entire plaza + SUNLIT angled right granite wall with warm terracotta-iron veins!
            PlaceHeroRock(pfCliffA, cliffRoot.transform, "S6_T2_PlazaUnderCliff", t2PlazaCenter + t2StairRot * new Vector3(0.0f, -22.8f, -4.0f), 45f, new Vector3(2.8f, 1.8f, 2.8f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S6_T2_PlazaUnderCliff_SE", t2PlazaCenter + t2StairRot * new Vector3(4.5f, -21.0f, -9.5f), -55f, new Vector3(2.2f, 1.9f, 2.2f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S6_T2_PlazaRightWall", t2PlazaCenter + t2StairRot * new Vector3(19.0f, 2.5f, 5.5f), 58f, new Vector3(1.45f, 1.65f, 1.65f), mats.warmForeCliffV3);
            if (pfBoulders)
            {
                PlaceHeroRock(pfBoulders, cliffRoot.transform, "S6_T2_PlazaRightScree", t2PlazaCenter + t2StairRot * new Vector3(8.2f, -0.1f, -3.5f), 28f, new Vector3(0.88f, 0.80f, 1.08f), mats.warmForeCliffV3);
                PlaceHeroRock(pfBoulders, cliffRoot.transform, "S6_T2_PlazaLeftEdgeRock", t2PlazaCenter + t2StairRot * new Vector3(-2.4f, -0.35f, -4.8f), 112f, new Vector3(0.68f, 0.56f, 0.78f), mats.warmForeCliffV3);
            }
            if (pfWildShrubV5)
            {
                // Scattered alpine shrubs & chipped stone curbs hugging the foreground wet flagstone edges (EXACT T2.png lower right & left!)
                var t2ShrubR1 = Spawn(pfWildShrubV5, foliageRoot.transform, "S6_T2_PlazaShrub_R1", t2PlazaCenter + t2StairRot * new Vector3(6.8f, 0f, -5.2f), t2StairYaw - 78f, new Vector3(0.85f, 0.85f, 0.85f));
                ApplyV5MultiMaterials(t2ShrubR1, mats);
                var t2ShrubR2 = Spawn(pfWildShrubV5, foliageRoot.transform, "S6_T2_PlazaShrub_R2", t2PlazaCenter + t2StairRot * new Vector3(5.8f, 0f, 0.2f), t2StairYaw - 95f, new Vector3(0.75f, 0.78f, 0.75f));
                ApplyV5MultiMaterials(t2ShrubR2, mats);
                var t2ShrubL = Spawn(pfWildShrubV5, foliageRoot.transform, "S6_T2_PlazaShrub_L", t2PlazaCenter + t2StairRot * new Vector3(-1.4f, 0f, -6.2f), t2StairYaw + 42f, new Vector3(0.72f, 0.74f, 0.72f));
                ApplyV5MultiMaterials(t2ShrubL, mats);
            }
            // Iconic UPPER-LEFT overhanging gnarled Huangshan bonsai pine rooted 100% OFF-SCREEN LEFT (Arch 1 + Red Banner 100% unobstructed, ZERO exposed root collar!)
            if (pfGnarledPineV5)
            {
                PlaceHeroRock(pfCliffB, cliffRoot.transform, "S6_T2_Cam5LeftPineCrag", t2PlazaCenter + t2StairRot * new Vector3(-22.8f, 0.5f, -6.5f), t2StairYaw + 25f, new Vector3(0.55f, 0.90f, 0.55f), mats.warmForeCliffV3);
                var t2TopLeftPine = Spawn(pfGnarledPineV5, foliageRoot.transform, "S6_T2_Cam5UpperLeftPine", t2PlazaCenter + t2StairRot * new Vector3(-21.8f, 8.6f, -6.0f), t2StairYaw + 18f, new Vector3(1.42f, 1.08f, 1.42f));
                ApplyV5MultiMaterials(t2TopLeftPine, mats);
            }
            // Low ornate carved balustrade flanking the left side of the approach into the lower steps
            PlaceFlatRailsAlongLine(pfFlatRail, routeRoot.transform, "S6_T2_PlazaApproachRail_L",
                t2PlazaCenter + t2StairRot * new Vector3(-0.35f, 0f, -2.6f), t2PlazaCenter + t2StairRot * new Vector3(-0.35f, 0f, 2.2f), flatRailMat, flatRailBaseLen);

            // Tier-1 Lower Grand Flight (1 flight = 12 broad steps climbing +2.16m -> Y=41.04m)
            Vector3 t2LowerStart = t2PlazaCenter + t2StairRot * new Vector3(2.4f, 0f, 2.2f);
            walkPath.Add(t2PlazaCenter + t2StairRot * new Vector3(2.4f, 0f, 0.5f));
            Vector3 t2MidTerrace = BuildStairRun(
                routeRoot.transform, cliffRoot.transform, foliageRoot.transform,
                "S6_T2_LowerStairs", t2LowerStart, t2StairYaw, 1,
                pfStair, pfStairCol, pfSlopedRail, pfWall, pfShrubOrFern, useWildShrubV5,
                mats, true, true, false, walkPath);

            // Mid Landing + Projecting Solid Ashlar Masonry Bastion with Bronze Ritual Censer immediately LEFT of lower steps (EXACT T2.png center!)
            var t2MidLand = Spawn(pfLanding, routeRoot.transform, "S6_T2_MidLanding", t2MidTerrace, t2StairYaw, new Vector3(1.1f, 1.0f, 1.1f));
            ApplyMaterialAll(t2MidLand, mats.flagstoneFloorV3);
            EnsureBoxCollider(t2MidLand, new Vector3(0f, -0.5f, 3.2f), new Vector3(6.6f, 1.0f, 6.6f));
            Vector3 t2CenserBastionPos = t2MidTerrace + t2StairRot * new Vector3(-4.2f, 0f, -2.0f);
            var t2CenserBastion = Spawn(pfLanding, routeRoot.transform, "S6_T2_CenserBastion", t2CenserBastionPos, t2StairYaw, new Vector3(0.75f, 1.0f, 0.90f));
            ApplyMaterialAll(t2CenserBastion, mats.flagstoneFloorV3);
            PlaceRetainingWall(pfWall, routeRoot.transform, "S6_T2_CenserWall_Front", t2CenserBastionPos + t2StairRot * new Vector3(-1.4f, -0.05f, 0.2f), t2StairYaw + 90f, mats.retainingWallV3);
            PlaceRetainingWall(pfWall, routeRoot.transform, "S6_T2_CenserWall_Left", t2CenserBastionPos + t2StairRot * new Vector3(-3.6f, -0.05f, 2.6f), t2StairYaw + 180f, mats.retainingWallV3);
            var t2Censer = Spawn(pfCenser, routeRoot.transform, "S6_T2_HeroCenser", t2CenserBastionPos + t2StairRot * new Vector3(0.2f, 0f, 2.2f), t2StairYaw + 25f, new Vector3(1.25f, 1.25f, 1.25f));
            PlaceOnSurface(t2Censer, t2MidTerrace.y);
            walkPath.Add(t2MidTerrace + t2StairRot * new Vector3(0f, 0f, 3.0f));

            // Tier-2 Upper Sweeping Grand Cliff Staircase (4 flights rising +8.64m -> Y=49.68m straight to Grand Palace Gate!)
            Vector3 t2UpperStart = t2MidTerrace + t2StairRot * new Vector3(0f, 0f, 5.8f);
            float t2UpperYaw = t2StairYaw - 4f;
            Quaternion t2UpperRot = Quaternion.Euler(0f, t2UpperYaw, 0f);
            Vector3 t2GateTerrace = BuildStairRun(
                routeRoot.transform, cliffRoot.transform, foliageRoot.transform,
                "S6_T2_CliffStairs", t2UpperStart, t2UpperYaw, 4,
                pfStair, pfStairCol, pfSlopedRail, pfWall, pfShrubOrFern, useWildShrubV5,
                mats, true, true, false, walkPath);

            // Grand Upper Cliffside Temple Courtyard Terrace + MONUMENTAL V5 2-STORY DOUBLE-EAVE PALACE GATE COMPLEX + TWIN 5-TIER PAGODAS!
            var t2TopLand = Spawn(pfLanding, routeRoot.transform, "S6_T2_GateTerrace", t2GateTerrace, t2UpperYaw, new Vector3(2.4f, 1.0f, 1.8f));
            ApplyMaterialAll(t2TopLand, mats.flagstoneFloorV3);
            EnsureBoxCollider(t2TopLand, new Vector3(0f, -0.5f, 4.8f), new Vector3(14.5f, 1.0f, 10.5f));
            PlaceRetainingWall(pfWall, routeRoot.transform, "S6_T2_TopWall_L", t2GateTerrace + t2UpperRot * new Vector3(-4.8f, -0.06f, 0.2f), t2UpperYaw + 90f, mats.retainingWallV3);
            PlaceFlatRailsAlongLine(pfFlatRail, routeRoot.transform, "S6_T2_TopRail_L",
                t2GateTerrace + t2UpperRot * new Vector3(-6.4f, 0f, 0.35f), t2GateTerrace + t2UpperRot * new Vector3(-3.0f, 0f, 0.35f), flatRailMat, flatRailBaseLen);

            if (pfGrandPalaceGateV5)
            {
                // T2_GrandPalaceGate_Complex_V5 has Y=0.00 walkable archway threshold & -3.5m foundation skirt — spawn EXACTLY at t2GateTerrace.y!
                var grandPalace = Spawn(pfGrandPalaceGateV5, routeRoot.transform, "S6_T2_GrandPalaceGate_Complex_V5", t2GateTerrace + t2UpperRot * new Vector3(0f, 0f, 3.8f), t2UpperYaw, new Vector3(1.14f, 1.14f, 1.14f));
                ApplyV5MultiMaterials(grandPalace, mats);
            }
            else
            {
                var cliffGate2 = Spawn(pfCliffGate2, routeRoot.transform, "S6_T2_CliffGate", t2GateTerrace + t2UpperRot * new Vector3(0f, 0f, 4.8f), t2UpperYaw, new Vector3(1.38f, 1.42f, 1.38f));
                PlaceOnSurface(cliffGate2, t2GateTerrace.y);
                var templeWingL = Spawn(pfPavilion, routeRoot.transform, "S6_T2_TempleWing_L", t2GateTerrace + t2UpperRot * new Vector3(-6.2f, 0f, 6.2f), t2UpperYaw + 12f, new Vector3(0.95f, 0.95f, 0.95f));
                PlaceOnSurface(templeWingL, t2GateTerrace.y);
            }

            // Twin 5-Tier Carved Stone Temple Pagodas proudly visible in foreground of upper palace terrace (EXACT T2.png!)
            if (pfStonePagoda)
            {
                var pagL = Spawn(pfStonePagoda, routeRoot.transform, "S6_T2_StonePagoda_L", t2GateTerrace + t2UpperRot * new Vector3(-6.4f, 0f, -0.8f), t2UpperYaw + 15f, new Vector3(1.22f, 1.28f, 1.22f));
                ApplyMaterialAll(pagL, mats.carvedStoneV3);
                PlaceOnSurface(pagL, t2GateTerrace.y);
                var pagR = Spawn(pfStonePagoda, routeRoot.transform, "S6_T2_StonePagoda_R", t2GateTerrace + t2UpperRot * new Vector3(5.8f, 0f, 0.2f), t2UpperYaw - 15f, new Vector3(0.92f, 0.96f, 0.92f));
                ApplyMaterialAll(pagR, mats.carvedStoneV3);
                PlaceOnSurface(pagR, t2GateTerrace.y);
            }

            // ICONIC T2.png LANDMARK: High Floating Carved-Buddha Crag Monolith with heavy 3D iron chains soaring cleanly against misty peaks!
            if (pfFloatingBuddha)
            {
                Vector3 fbPos = t2GateTerrace + t2UpperRot * new Vector3(-13.2f, 4.8f, 1.2f);
                var fb = Spawn(pfFloatingBuddha, cliffRoot.transform, "S6_T2_FloatingBuddhaChains", fbPos, t2UpperYaw - 16f, new Vector3(1.24f, 1.24f, 1.24f));
                ApplyV4MultiMaterials(fb, mats);
                PlaceHeroRock(pfCliffB, cliffRoot.transform, "S6_T2_ChainAnchorCliff", t2GateTerrace + t2UpperRot * new Vector3(-7.4f, -3.2f, 4.0f), 45f, new Vector3(0.85f, 1.15f, 0.90f), mats.warmForeCliffV3);
            }

            // Massive Towering SUNLIT Pale-Granite Cathedral Cliffs strictly UNDERNEATH stairs & rising right behind Palace Complex!
            PlaceHeroRock(pfCliffA, cliffRoot.transform, "S6_T2_StairUnderCliff_1", t2UpperStart + t2UpperRot * new Vector3(-1.0f, -24.5f, 6.0f), 42f, new Vector3(2.1f, 2.0f, 2.1f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S6_T2_StairUnderCliff_2", t2UpperStart + t2UpperRot * new Vector3(-3.2f, -20.5f, 14.5f), 125f, new Vector3(2.2f, 2.2f, 2.2f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffA, cliffRoot.transform, "S6_T2_RightCliffWall_Mid", t2UpperStart + t2UpperRot * new Vector3(12.2f, 3.0f, 9.5f), -12f, new Vector3(1.4f, 2.1f, 1.8f), mats.warmForeCliffV3);
            PlaceHeroRock(pfCliffB, cliffRoot.transform, "S6_T2_RightCliffWall_Top", t2GateTerrace + t2UpperRot * new Vector3(13.2f, 8.0f, 6.0f), 18f, new Vector3(1.5f, 2.2f, 1.9f), mats.warmForeCliffV3);
            if (pfMassifB)
            {
                PlaceHeroRock(pfMassifB, cliffRoot.transform, "S6_T2_GateCathedralCliff", t2GateTerrace + t2UpperRot * new Vector3(-3.0f, -22.0f, 28.0f), t2UpperYaw + 168f, new Vector3(1.18f, 1.28f, 1.08f), mats.warmForeCliffV3);
            }
            var t2GatePine = Spawn(pfPineOver, foliageRoot.transform, "S6_T2_GatePine", t2GateTerrace + t2UpperRot * new Vector3(-11.2f, 4.6f, 8.8f), t2UpperYaw + 65f, new Vector3(1.10f, 1.05f, 1.10f));
            ApplyLivingFoliageMaterials(t2GatePine, mats);
            walkPath.Add(t2GateTerrace + t2UpperRot * new Vector3(0f, 0f, 4.5f));

            // =========================================================================
            // PLACE T1 & T2 WORLD ANCHORS (Session A Handoff Spec — 14/55 Anchors!)
            // =========================================================================
            var anchorRoot = new GameObject("WorldAnchors_T1_T2");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A01_CaveExit", "NH_Z1_PineGate", new Vector3(0f, 0f, 6.0f), "还阳洞口出生出口");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A02_LionForecourt", "NH_Z1_PineGate", new Vector3(0f, 0f, 15.5f), "石狮前庭主广场");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A03_WangyunPavilion", "NH_Z1_PineGate", pavCenter, "望云亭观云台");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A04_FirstSkyGate", "NH_Z1_PineGate", s3Start + new Vector3(0f, 0f, 3.0f), "第一道古石天门");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A05_CloudPineTerrace", "NH_Z1_PineGate", s3Start + new Vector3(0f, 0f, 13.0f), "云松观景台");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A06_KarstOverlook", "NH_Z1_PineGate", s4Turn.transform.position + new Vector3(0f, 0f, 3.0f), "云崖栈道尽头孤峰");
            PlaceWorldAnchor(anchorRoot.transform, "T1_A07_J1_BronzeCenserTurn", "NH_Z1_PineGate", censerPos, "J1悬崖铜炉石台转角");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A01_EntryPlaza", "NH_Z2_KarstBridge", t2BridgeEntry + t2Rot * new Vector3(0f, 0f, 2.0f), "石林入口雨雾平台");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A02_BridgeHead", "NH_Z2_KarstBridge", bridgeStart, "券石古桥桥头");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A03_RopeBridgeWest", "NH_Z2_KarstBridge", t2PlazaCenter + t2StairRot * new Vector3(-4.5f, 0f, -2.0f), "西侧断索桥绞盘台");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A04_HerbIsland", "NH_Z2_KarstBridge", t2PlazaCenter + t2StairRot * new Vector3(-22.0f, 5.4f, 20.0f), "西侧灵草悬岛");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A05_EastBypass", "NH_Z2_KarstBridge", t2MidTerrace + t2StairRot * new Vector3(0f, 0f, 2.5f), "东侧贴崖绕行高阶");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A06_CliffGate", "NH_Z2_KarstBridge", t2GateTerrace + t2UpperRot * new Vector3(0f, 0f, 2.5f), "第二重崖门前庭");
            PlaceWorldAnchor(anchorRoot.transform, "T2_A07_SecretTulouCave", "NH_Z2_KarstBridge", t2PlazaCenter + t2StairRot * new Vector3(8.5f, 0f, -6.5f), "断索桥侧边崖窟偏路");

            // =========================================================================
            // EPIC BROAD HUANGSHAN / ZHANGJIAJIE MOUNTAIN MASSIFS + DISTANT SUMMIT PAVILION!
            // =========================================================================
            BuildKarstPeakVistas(cliffRoot.transform, foliageRoot.transform, pfMassifA ?? pfKarstPier, pfMassifB ?? pfKarstC, pfPineHero, pfPavilion, mats, t2PlazaCenter, t2GateTerrace, walkPath);

            // =========================================================================
            // MULTI-LAYER VOLUMETRIC CLOUD SEA + SOFT DEPTH-FADE CLIFF-HUGGING CLOUD WISPS!
            // =========================================================================
            BuildVolumetricCloudSea(cloudRoot.transform, mats, t2PlazaCenter);

            // =========================================================================
            // CLONE PLAYABLE WUKONG + CAMERA + SSAO + V5 VALLEY HEIGHT FOG POSTFX FIRST!
            // =========================================================================
            var mainCam = SetupPlayablePlayerAndCamera(scene, new Vector3(0f, 0.2f, 2.0f));

            // =========================================================================
            // APPLY REAL 2K OVERCAST PANORAMA SKY, LIGHTING & PROBES LAST SO NOTHING OVERWRITES SKYBOX!
            // =========================================================================
            BuildLightingAndProbes(lightRoot.transform, mats, s3Start, j1Start, t2PlazaCenter);

            // Save V2 Benchmark Scene
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[V2Benchmark] Saved scene: " + ScenePath);

            // =========================================================================
            // AUTOMATED CONTINUITY CHECK & 5 FIXED COMPARISON CAMERAS!
            // =========================================================================
            string absOut = Path.GetFullPath(Path.Combine(Application.dataPath, OutDir));
            Directory.CreateDirectory(absOut);

            RunWalkabilityVerification(walkPath, Path.Combine(absOut, "v2_continuity_report.txt"));

            // CAM_01: S1 Cave Exit looking out over dark damp granite flagstones with blazing mirror sky puddle streak, full bonsai pine crown & grand stairs!
            RenderCam(mainCam, "CAM_01_CaveExit.png", absOut,
                new Vector3(0.0f, 1.90f, 4.2f), new Vector3(0.25f, 2.75f, 24.0f), 58f);

            // CAM_02: Exact T1.png framing — Tall 1.95m Mossy Lion Pedestal + Lion, overarching top-left V5 pine, crisp steps, chunky ornate balustrades & 3D cumulus cloud sea!
            RenderCam(mainCam, "CAM_02_T1_GrandStairs.png", absOut,
                new Vector3(0.45f, 2.55f, 11.4f), new Vector3(0.25f, 10.6f, 54.0f), 54f);

            // CAM_03: Exact T1_GrandStairs_CraftDetail.jpg 3/4 oblique retaining wall + ornate balustrade + wide-open cumulus cloud sea & peaks!
            RenderCam(mainCam, "CAM_03_T1_CraftWall.png", absOut,
                new Vector3(6.4f, 4.4f, 20.5f), new Vector3(-0.2f, 10.6f, 48.0f), 54f);

            // CAM_04: True J1_T1_to_T2_Transition.jpg open-plaza 3/4 oblique view — antique gate, bonsai pine crag, clean Bronze Censer bastion, 55m LUMINOUS MISTY CLOUD CHASM + Distant Ruined Bridge!
            Vector3 cam4Pos = j1Start + j1Rot * new Vector3(2.2f, 3.15f, -4.4f);
            Vector3 cam4Target = j1Start + j1Rot * new Vector3(4.2f, 2.5f, 18.0f);
            RenderCam(mainCam, "CAM_04_J1_Transition.png", absOut, cam4Pos, cam4Target, 58f);

            // CAM_05: TRUE 1:1 T2.png GROUND-LEVEL MONUMENTAL VISTA — standing on REAL walkable wet mirror-puddle plaza!
            // Captures lower-left Stone Lantern + upper-left V5 bonsai pine + 44m Broken Chasm Viaduct + Twin Waterfall + Bronze Censer 2-Tier Stairs + Floating Buddha Chains + Pagodas + 2-Story Red Palace Gate!
            Vector3 cam5Pos = t2PlazaCenter + t2StairRot * new Vector3(5.6f, 2.75f, -10.5f);
            Vector3 cam5Target = t2PlazaCenter + t2StairRot * new Vector3(-9.2f, 6.0f, 15.0f);
            Vector3 fgLedgePos = t2PlazaCenter + t2StairRot * new Vector3(-1.8f, 0.0f, -7.1f);
            if (pfBoulders)
            {
                var fgRock = Spawn(pfBoulders, cliffRoot.transform, "S6_T2_Cam5FgRock", fgLedgePos + Vector3.down * 0.42f, t2StairYaw + 35f, new Vector3(0.76f, 0.66f, 0.76f));
                ApplyMaterialAll(fgRock, mats.warmForeCliffV3);
            }
            var fgLantern = Spawn(pfLantern, routeRoot.transform, "S6_T2_Cam5FgLantern", fgLedgePos + Vector3.up * 0.58f, t2StairYaw + 18f, new Vector3(0.88f, 0.88f, 0.88f));
            ApplyMaterialAll(fgLantern, mats.carvedStoneV3);
            PlaceOnSurface(fgLantern, fgLedgePos.y + 0.54f);

            RenderCam(mainCam, "CAM_05_T2_Vista.png", absOut, cam5Pos, cam5Target, 64f);

            Debug.Log("[V2Benchmark] === ALL DONE! 5 cameras rendered to " + absOut + " ===");
        }

        // -------------------------------------------------------------------------
        // Asset Importer Config (NormalMaps, Linear MetallicSmoothness, Alpha Cutout)
        // -------------------------------------------------------------------------
        static void ConfigureImportedAssets()
        {
            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { V2Tex });
            foreach (var g in texGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!ti) continue;
                string lower = Path.GetFileName(path).ToLowerInvariant();
                bool changed = false;

                if (lower.Contains("_normal"))
                {
                    if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                    if (ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                }
                else if (lower.Contains("_ao") || lower.Contains("metallic_smoothness"))
                {
                    if (ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                }
                else if (lower.Contains("_rgba"))
                {
                    if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                    if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
                    if (lower.Contains("cloud"))
                    {
                        if (ti.mipMapsPreserveCoverage) { ti.mipMapsPreserveCoverage = false; changed = true; }
                        if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
                    }
                    else
                    {
                        if (!ti.mipMapsPreserveCoverage) { ti.mipMapsPreserveCoverage = true; changed = true; }
                        if (Mathf.Abs(ti.alphaTestReferenceValue - 0.36f) > 0.01f) { ti.alphaTestReferenceValue = 0.36f; changed = true; }
                    }
                }
                else if (lower.Contains("skydome_panorama") || lower.Contains("skydramatic_panorama"))
                {
                    if (ti.wrapModeU != TextureWrapMode.Repeat) { ti.wrapModeU = TextureWrapMode.Repeat; changed = true; }
                    if (ti.wrapModeV != TextureWrapMode.Clamp) { ti.wrapModeV = TextureWrapMode.Clamp; changed = true; }
                    if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
                }

                if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; changed = true; }
                if (ti.anisoLevel < 4) { ti.anisoLevel = 4; changed = true; }

                if (changed) ti.SaveAndReimport();
            }

            // Ensure all V2 FBXs import cleanly with useFileScale=1, globalScale=1
            string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { V2Models });
            foreach (var g in fbxGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (!mi) continue;
                bool changed = false;
                if (!mi.useFileScale) { mi.useFileScale = true; changed = true; }
                if (Mathf.Abs(mi.globalScale - 1f) > 0.001f) { mi.globalScale = 1f; changed = true; }
                if (mi.importTangents != ModelImporterTangents.CalculateMikk) { mi.importTangents = ModelImporterTangents.CalculateMikk; changed = true; }
                if (changed) mi.SaveAndReimport();
            }
        }

        // -------------------------------------------------------------------------
        // Build V2 Custom Materials
        // -------------------------------------------------------------------------
        struct V2MaterialSet
        {
            public Material graniteAshlar;
            public Material stairSlabV3;
            public Material flagstoneFloorV3;
            public Material caveFlagstoneV5;
            public Material retainingWallV3;
            public Material carvedStoneV3;
            public Material warmForeCliffV3;
            public Material lionStoneV5;
            public Material j1GateAntiqueV5;
            public Material t2DarkRoofTileV5;
            public Material t2WeatheredWoodV5;
            public Material hangingVineV3;
            public Material rustIronV4;
            public Material templeRedV4;
            public Material waterfallV4;
            public Material rockShoulderDS;
            public Material karstPierDS;
            public Material caveShellDS;
            public Material cliffGraniteA;
            public Material cliffShoulderB;
            public Material cliffKarstC;
            public Material pineBark;
            public Material pineNeedles;
            public Material wildShrubV5;
            public Material gravelSoil;
            public Material fernGrass;
            public Material cloudWisp;
            public Material softCloudSea;
            public Material skybox;
        }

        static V2MaterialSet BuildV2Materials()
        {
            var shV5 = Shader.Find("Zaomeng/NineHeaven/RealistPBR_V5") ?? Shader.Find("Zaomeng/NineHeaven/RealistPBR_V3") ?? Shader.Find("Standard");
            var shTri = Shader.Find("Zaomeng/NineHeaven/TriPlanarRealStone") ?? Shader.Find("Standard");
            var shStone = Shader.Find("Zaomeng/NineHeaven/WeatheredStone") ?? Shader.Find("Standard");
            var shFoliage = Shader.Find("Zaomeng/NineHeaven/LivingFoliage") ?? Shader.Find("Standard");
            var shCloudWisp = Shader.Find("Zaomeng/NineHeaven/VolumetricCloudWisp") ?? Shader.Find("Sprites/Default");
            var shCloudSea = Shader.Find("Zaomeng/NineHeaven/Soft Cloud Sea") ?? Shader.Find("Unlit/Transparent");
            var shSky = Shader.Find("Zaomeng/NineHeaven/PanoramaSky") ?? Shader.Find("Skybox/Procedural");
            var shWaterfall = Shader.Find("Zaomeng/NineHeaven/WaterfallCascade") ?? Shader.Find("Unlit/Transparent");
            var shStd = Shader.Find("Standard");
            var skyDomeTex = LoadTex("T_V3_SkyDramatic_Panorama.png") ?? LoadTex("T_RealSkyDome_Panorama.png");

            var m = new V2MaterialSet();

            // === V5 UNIFIED WEATHERED SILVER-TAUPE HUANGSHAN GRANITE QUARRY + TRUE SKY-DOME MIRROR PUDDLES + RISER RELIEF ===

            // 1A. V5 Monolithic Worn Temple Stair Treads (Rich architectural step-by-step relief + lush mossy curbs!)
            m.stairSlabV3 = SaveMat("M_V3_StairSlab", shV5, mat =>
            {
                SetPbrTex(mat, "T_V4_StairSlab");
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetColor("_Color", new Color(0.80f, 0.79f, 0.76f, 1f));
                mat.SetFloat("_UseMeshUV", 0.0f);
                mat.SetFloat("_Desaturate", 0.0f);
                mat.SetFloat("_TileScale", 0.28f);
                mat.SetFloat("_AntiTileBlend", 0.16f);
                mat.SetFloat("_DetailScale", 3.2f);
                mat.SetFloat("_DetailStrength", 0.26f);
                mat.SetFloat("_BumpScale", 1.48f);
                mat.SetFloat("_TriBlend", 5.0f);
                mat.SetFloat("_GlossScale", 0.70f);
                mat.SetFloat("_VerticalDarken", 0.38f);
                mat.SetFloat("_MacroScale", 0.065f);
                mat.SetFloat("_MacroVar", 0.26f);
                mat.SetColor("_CreviceColor", new Color(0.15f, 0.15f, 0.11f, 1f));
                mat.SetFloat("_CreviceStrength", 0.60f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.29f, 0.14f, 1f));
                mat.SetFloat("_TopAmount", 0.40f);
                mat.SetFloat("_TopThreshold", 0.60f);
                mat.SetFloat("_IronStreakStrength", 0.0f);
                mat.SetColor("_EdgeLitterColor", new Color(0.26f, 0.18f, 0.10f, 1f));
                mat.SetFloat("_EdgeLitterStrength", 0.52f);
                mat.SetFloat("_PathHalfWidth", 3.1f);
                mat.SetFloat("_Wetness", 0.56f);
                mat.SetFloat("_PuddleScale", 0.14f);
                mat.SetFloat("_PuddleThresh", 0.72f);
                mat.SetFloat("_PuddleStrength", 0.38f);
                mat.SetColor("_SkyReflTint", new Color(0.92f, 0.95f, 0.98f, 1f));
                mat.SetFloat("_CenterWearBoost", 0.88f);
            });

            // 1B. V5 Irregular Ancient Mountain Flagstone Paving (75% earthy textured stone + 20% crisp grazing sky puddles + warm brown pine-needle edge litter!)
            m.flagstoneFloorV3 = SaveMat("M_V3_FlagstoneFloor", shV5, mat =>
            {
                SetPbrTex(mat, "T_V4_FlagstoneFloor");
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetColor("_Color", new Color(0.84f, 0.82f, 0.79f, 1f));
                mat.SetFloat("_UseMeshUV", 0.0f);
                mat.SetFloat("_Desaturate", 0.0f);
                mat.SetFloat("_TileScale", 0.32f);
                mat.SetFloat("_AntiTileBlend", 0.18f);
                mat.SetFloat("_DetailScale", 3.2f);
                mat.SetFloat("_DetailStrength", 0.26f);
                mat.SetFloat("_BumpScale", 1.48f);
                mat.SetFloat("_TriBlend", 5.0f);
                mat.SetFloat("_GlossScale", 0.68f);
                mat.SetFloat("_VerticalDarken", 0.20f);
                mat.SetFloat("_MacroScale", 0.085f);
                mat.SetFloat("_MacroVar", 0.28f);
                mat.SetColor("_CreviceColor", new Color(0.14f, 0.13f, 0.10f, 1f));
                mat.SetFloat("_CreviceStrength", 0.68f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.28f, 0.15f, 1f));
                mat.SetFloat("_TopAmount", 0.32f);
                mat.SetFloat("_TopThreshold", 0.64f);
                mat.SetFloat("_IronStreakStrength", 0.0f);
                mat.SetColor("_EdgeLitterColor", new Color(0.28f, 0.19f, 0.11f, 1f));
                mat.SetFloat("_EdgeLitterStrength", 0.86f);
                mat.SetFloat("_PathHalfWidth", 2.95f);
                mat.SetFloat("_Wetness", 0.64f);
                mat.SetFloat("_PuddleScale", 0.22f);
                mat.SetFloat("_PuddleThresh", 0.68f);
                mat.SetFloat("_PuddleStrength", 0.72f);
                mat.SetColor("_SkyReflTint", new Color(0.94f, 0.97f, 1.00f, 1f));
                mat.SetFloat("_CenterWearBoost", 0.90f);
            });

            // 1B2. V5 Cave Exit Wet Flagstone Floor (Dark damp granite + shimmering silver sky puddle streak down center + lush brown pine-needle edges, EXACT A_还阳洞口.png!)
            m.caveFlagstoneV5 = SaveMat("M_V5_CaveFlagstone", shV5, mat =>
            {
                SetPbrTex(mat, "T_V4_FlagstoneFloor");
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetColor("_Color", new Color(0.72f, 0.70f, 0.66f, 1f));
                mat.SetFloat("_UseMeshUV", 0.0f);
                mat.SetFloat("_Desaturate", 0.0f);
                mat.SetFloat("_TileScale", 0.34f);
                mat.SetFloat("_AntiTileBlend", 0.18f);
                mat.SetFloat("_DetailScale", 3.2f);
                mat.SetFloat("_DetailStrength", 0.28f);
                mat.SetFloat("_BumpScale", 1.52f);
                mat.SetFloat("_TriBlend", 5.0f);
                mat.SetFloat("_GlossScale", 0.78f);
                mat.SetFloat("_VerticalDarken", 0.18f);
                mat.SetFloat("_MacroScale", 0.09f);
                mat.SetFloat("_MacroVar", 0.28f);
                mat.SetColor("_CreviceColor", new Color(0.11f, 0.11f, 0.08f, 1f));
                mat.SetFloat("_CreviceStrength", 0.72f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.28f, 0.14f, 1f));
                mat.SetFloat("_TopAmount", 0.30f);
                mat.SetFloat("_TopThreshold", 0.64f);
                mat.SetFloat("_IronStreakStrength", 0.0f);
                mat.SetColor("_EdgeLitterColor", new Color(0.30f, 0.20f, 0.11f, 1f));
                mat.SetFloat("_EdgeLitterStrength", 0.96f);
                mat.SetFloat("_PathHalfWidth", 2.85f);
                mat.SetFloat("_Wetness", 0.76f);
                mat.SetFloat("_PuddleScale", 0.24f);
                mat.SetFloat("_PuddleThresh", 0.59f);
                mat.SetFloat("_PuddleStrength", 1.10f);
                mat.SetColor("_SkyReflTint", new Color(0.97f, 0.99f, 1.00f, 1f));
                mat.SetFloat("_CenterWearBoost", 0.95f);
            });

            // 1C. V5 Heavy Weathered Retaining Wall & Viaduct Masonry
            m.retainingWallV3 = SaveMat("M_V3_RetainingWall", shV5, mat =>
            {
                SetPbrTex(mat, "T_V4_WallMasonry");
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetColor("_Color", new Color(0.96f, 0.95f, 0.92f, 1f));
                mat.SetFloat("_UseMeshUV", 0.0f);
                mat.SetFloat("_Desaturate", 0.0f);
                mat.SetFloat("_TileScale", 0.22f);
                mat.SetFloat("_AntiTileBlend", 0.26f);
                mat.SetFloat("_DetailScale", 3.4f);
                mat.SetFloat("_DetailStrength", 0.24f);
                mat.SetFloat("_BumpScale", 1.35f);
                mat.SetFloat("_TriBlend", 5.0f);
                mat.SetFloat("_GlossScale", 0.52f);
                mat.SetFloat("_VerticalDarken", 0.16f);
                mat.SetFloat("_MacroScale", 0.06f);
                mat.SetFloat("_MacroVar", 0.28f);
                mat.SetColor("_CreviceColor", new Color(0.16f, 0.17f, 0.14f, 1f));
                mat.SetFloat("_CreviceStrength", 0.50f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.28f, 0.15f, 1f));
                mat.SetFloat("_TopAmount", 0.40f);
                mat.SetFloat("_TopThreshold", 0.58f);
                mat.SetFloat("_IronStreakStrength", 0.06f);
                mat.SetFloat("_EdgeLitterStrength", 0.0f);
                mat.SetFloat("_Wetness", 0.24f);
                mat.SetFloat("_PuddleStrength", 0.0f);
                mat.SetFloat("_CenterWearBoost", 0.0f);
            });

            // 1D. V5 Carved Temple Balustrades, Tall Lion Pedestals & 5-Tier Stone Pagodas (Lush moss cushions!)
            m.carvedStoneV3 = SaveMat("M_V3_CarvedStone", shV5, mat =>
            {
                SetPbrTex(mat, "T_V4_StairSlab");
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetColor("_Color", new Color(0.92f, 0.91f, 0.88f, 1f));
                mat.SetFloat("_UseMeshUV", 0.0f);
                mat.SetFloat("_Desaturate", 0.0f);
                mat.SetFloat("_TileScale", 0.34f);
                mat.SetFloat("_AntiTileBlend", 0.15f);
                mat.SetFloat("_DetailScale", 3.0f);
                mat.SetFloat("_DetailStrength", 0.22f);
                mat.SetFloat("_BumpScale", 1.15f);
                mat.SetFloat("_TriBlend", 4.5f);
                mat.SetFloat("_GlossScale", 0.48f);
                mat.SetFloat("_VerticalDarken", 0.18f);
                mat.SetFloat("_MacroScale", 0.08f);
                mat.SetFloat("_MacroVar", 0.22f);
                mat.SetColor("_CreviceColor", new Color(0.18f, 0.19f, 0.14f, 1f));
                mat.SetFloat("_CreviceStrength", 0.48f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.29f, 0.14f, 1f));
                mat.SetFloat("_TopAmount", 0.46f);
                mat.SetFloat("_TopThreshold", 0.56f);
                mat.SetFloat("_IronStreakStrength", 0.0f);
                mat.SetFloat("_EdgeLitterStrength", 0.0f);
                mat.SetFloat("_Wetness", 0.26f);
                mat.SetFloat("_PuddleStrength", 0.0f);
                mat.SetFloat("_CenterWearBoost", 0.0f);
            });

            // 1E. V5 Moss-Draped Carved Stone Lions (Preserves 100% original sculpted facial PBR maps + velvety moss cushions!)
            m.lionStoneV5 = SaveMat("M_V5_LionStone", shV5, mat =>
            {
                SetFullPathPbrTex(mat, Kit + "/StoneLion/stone_lion");
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetColor("_Color", new Color(0.94f, 0.93f, 0.90f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.15f);
                mat.SetFloat("_BumpScale", 1.15f);
                mat.SetFloat("_GlossScale", 0.42f);
                mat.SetFloat("_VerticalDarken", 0.14f);
                mat.SetFloat("_MacroScale", 0.14f);
                mat.SetFloat("_MacroVar", 0.18f);
                mat.SetColor("_CreviceColor", new Color(0.17f, 0.18f, 0.13f, 1f));
                mat.SetFloat("_CreviceStrength", 0.46f);
                mat.SetColor("_TopColor", new Color(0.23f, 0.28f, 0.14f, 1f));
                mat.SetFloat("_TopAmount", 0.52f);
                mat.SetFloat("_TopThreshold", 0.54f);
                mat.SetFloat("_IronStreakStrength", 0.0f);
                mat.SetFloat("_EdgeLitterStrength", 0.0f);
                mat.SetFloat("_Wetness", 0.24f);
                mat.SetFloat("_PuddleStrength", 0.0f);
                mat.SetFloat("_CenterWearBoost", 0.0f);
            });

            // 1F. V5 Weathered Antique Stone-Timber Archway for First Heaven Gate & J1 Transition Gate (EXACT T1.png / J1_T1_to_T2_Transition.jpg!)
            m.j1GateAntiqueV5 = SaveMat("M_V5_J1Gate_Antique", shV5, mat =>
            {
                SetFullPathPbrTex(mat, Kit + "/Tier1/T1_03_Gate/T1_03_Gate");
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetColor("_Color", new Color(0.80f, 0.79f, 0.76f, 1f));
                mat.SetFloat("_UseMeshUV", 1.0f);
                mat.SetFloat("_Desaturate", 0.68f);
                mat.SetFloat("_BumpScale", 1.15f);
                mat.SetFloat("_GlossScale", 0.36f);
                mat.SetFloat("_VerticalDarken", 0.16f);
                mat.SetFloat("_MacroScale", 0.12f);
                mat.SetFloat("_MacroVar", 0.20f);
                mat.SetColor("_CreviceColor", new Color(0.15f, 0.16f, 0.12f, 1f));
                mat.SetFloat("_CreviceStrength", 0.46f);
                mat.SetColor("_TopColor", new Color(0.23f, 0.28f, 0.14f, 1f));
                mat.SetFloat("_TopAmount", 0.48f);
                mat.SetFloat("_TopThreshold", 0.54f);
                mat.SetFloat("_IronStreakStrength", 0.0f);
                mat.SetFloat("_EdgeLitterStrength", 0.0f);
                mat.SetFloat("_Wetness", 0.20f);
                mat.SetFloat("_PuddleStrength", 0.0f);
                mat.SetFloat("_CenterWearBoost", 0.0f);
            });

            // Legacy alias kept for any remaining landing references
            m.graniteAshlar = m.flagstoneFloorV3;

            // 2. V5 UNIFIED Pale-Medium Silver-Taupe Mountain Granite Cliffs + Dual-Octave Anti-Tiling + Subtle Warm Terracotta-Iron Mineral Veins!
            m.warmForeCliffV3 = SaveMat("M_V3_WarmForeCliff", shV5, mat =>
            {
                SetPbrTex(mat, "T_V4_UnifiedCliff");
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetFloat("_GeoAOStrength", 0.0f);
                mat.SetColor("_Color", new Color(0.91f, 0.91f, 0.90f, 1f));
                mat.SetFloat("_UseMeshUV", 0.0f);
                mat.SetFloat("_Desaturate", 0.0f);
                mat.SetFloat("_TileScale", 0.13f);
                mat.SetFloat("_AntiTileBlend", 0.34f);
                mat.SetFloat("_DetailScale", 3.2f);
                mat.SetFloat("_DetailStrength", 0.26f);
                mat.SetFloat("_BumpScale", 1.45f);
                mat.SetFloat("_TriBlend", 4.5f);
                mat.SetFloat("_GlossScale", 0.36f);
                mat.SetFloat("_VerticalDarken", 0.14f);
                mat.SetFloat("_MacroScale", 0.05f);
                mat.SetFloat("_MacroVar", 0.26f);
                mat.SetColor("_CreviceColor", new Color(0.16f, 0.17f, 0.14f, 1f));
                mat.SetFloat("_CreviceStrength", 0.46f);
                mat.SetColor("_TopColor", new Color(0.24f, 0.28f, 0.15f, 1f));
                mat.SetFloat("_TopAmount", 0.48f);
                mat.SetFloat("_TopThreshold", 0.54f);
                mat.SetColor("_IronStreakColor", new Color(0.54f, 0.33f, 0.22f, 1f));
                mat.SetFloat("_IronStreakStrength", 0.28f);
                mat.SetFloat("_EdgeLitterStrength", 0.0f);
                mat.SetFloat("_Wetness", 0.18f);
                mat.SetFloat("_PuddleStrength", 0.0f);
                mat.SetFloat("_CenterWearBoost", 0.0f);
            });
            m.rockShoulderDS = m.warmForeCliffV3;

            // 3. V5 Broad Distant Huangshan / Zhangjiajie Pale Granite Massifs (Anti-tiled + subtle mineral veins + aerial mist!)
            m.karstPierDS = SaveMat("M_V2_KarstPier_DS", shV5, mat =>
            {
                SetPbrTex(mat, "T_V4_UnifiedCliff");
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetFloat("_GeoAOStrength", 0.0f);
                mat.SetColor("_Color", new Color(0.90f, 0.92f, 0.96f, 1f));
                mat.SetFloat("_UseMeshUV", 0.0f);
                mat.SetFloat("_Desaturate", 0.0f);
                mat.SetFloat("_TileScale", 0.055f);
                mat.SetFloat("_AntiTileBlend", 0.36f);
                mat.SetFloat("_DetailScale", 3.0f);
                mat.SetFloat("_DetailStrength", 0.22f);
                mat.SetFloat("_BumpScale", 1.25f);
                mat.SetFloat("_TriBlend", 4.0f);
                mat.SetFloat("_GlossScale", 0.30f);
                mat.SetFloat("_VerticalDarken", 0.10f);
                mat.SetFloat("_MacroScale", 0.025f);
                mat.SetFloat("_MacroVar", 0.22f);
                mat.SetColor("_CreviceColor", new Color(0.20f, 0.23f, 0.27f, 1f));
                mat.SetFloat("_CreviceStrength", 0.38f);
                mat.SetColor("_TopColor", new Color(0.22f, 0.28f, 0.16f, 1f));
                mat.SetFloat("_TopAmount", 0.42f);
                mat.SetFloat("_TopThreshold", 0.56f);
                mat.SetColor("_IronStreakColor", new Color(0.45f, 0.34f, 0.27f, 1f));
                mat.SetFloat("_IronStreakStrength", 0.14f);
                mat.SetFloat("_EdgeLitterStrength", 0.0f);
                mat.SetFloat("_Wetness", 0.06f);
                mat.SetFloat("_PuddleStrength", 0.0f);
                mat.SetFloat("_CenterWearBoost", 0.0f);
            });

            // 4. V5 Shaded Damp Fractured Cave Interior (Cinematic dark mossy granite chiaroscuro framing bright sky, EXACT A_还阳洞口.png!)
            m.caveShellDS = SaveMat("M_V2_CaveShell_DS", shV5, mat =>
            {
                SetPbrTex(mat, "T_V4_UnifiedCliff");
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetFloat("_GeoAOStrength", 0.0f);
                mat.SetColor("_Color", new Color(0.58f, 0.56f, 0.52f, 1f));
                mat.SetFloat("_UseMeshUV", 0.0f);
                mat.SetFloat("_Desaturate", 0.0f);
                mat.SetFloat("_TileScale", 0.22f);
                mat.SetFloat("_AntiTileBlend", 0.30f);
                mat.SetFloat("_DetailScale", 3.2f);
                mat.SetFloat("_DetailStrength", 0.28f);
                mat.SetFloat("_BumpScale", 1.50f);
                mat.SetFloat("_TriBlend", 4.5f);
                mat.SetFloat("_GlossScale", 0.48f);
                mat.SetFloat("_VerticalDarken", 0.14f);
                mat.SetFloat("_MacroScale", 0.08f);
                mat.SetFloat("_MacroVar", 0.26f);
                mat.SetColor("_CreviceColor", new Color(0.10f, 0.11f, 0.09f, 1f));
                mat.SetFloat("_CreviceStrength", 0.54f);
                mat.SetColor("_TopColor", new Color(0.22f, 0.26f, 0.14f, 1f));
                mat.SetFloat("_TopAmount", 0.30f);
                mat.SetFloat("_TopThreshold", 0.56f);
                mat.SetFloat("_IronStreakStrength", 0.08f);
                mat.SetFloat("_EdgeLitterStrength", 0.0f);
                mat.SetFloat("_Wetness", 0.32f);
                mat.SetFloat("_PuddleStrength", 0.0f);
                mat.SetFloat("_CenterWearBoost", 0.0f);
            });

            // 4B. V5 Accent Materials: Forged Rust Iron Chains, Deep Regal Weathered Vermilion, Dark Glazed Roof Tiles, Aged Temple Wood, Sparkling Waterfall!
            m.rustIronV4 = SaveMat("M_V4_RustIron", shStd, mat =>
            {
                mat.SetColor("_Color", new Color(0.17f, 0.15f, 0.14f, 1f));
                mat.SetFloat("_Metallic", 0.78f);
                mat.SetFloat("_Glossiness", 0.36f);
            });
            m.templeRedV4 = SaveMat("M_V4_TempleRed", shStd, mat =>
            {
                var barkNrm = LoadTex("T_PineBark_normal.png");
                if (barkNrm) { mat.SetTexture("_BumpMap", barkNrm); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", 0.45f); }
                mat.SetColor("_Color", new Color(0.46f, 0.14f, 0.10f, 1f)); // Weathered lacquer vermilion timber with wood grain!
                mat.SetFloat("_Metallic", 0.0f);
                mat.SetFloat("_Glossiness", 0.20f);
            });
            m.t2DarkRoofTileV5 = SaveMat("M_V5_DarkRoofTile", shV5, mat =>
            {
                SetPbrTex(mat, "T_V4_WallMasonry");
                if (skyDomeTex) mat.SetTexture("_SkyDomeTex", skyDomeTex);
                mat.SetColor("_Color", new Color(0.24f, 0.27f, 0.30f, 1f)); // Weathered dark slate-charcoal temple roof tiles
                mat.SetFloat("_UseMeshUV", 0.0f);
                mat.SetFloat("_TileScale", 0.65f);
                mat.SetFloat("_BumpScale", 0.85f);
                mat.SetFloat("_GlossScale", 0.55f);
                mat.SetColor("_TopColor", new Color(0.20f, 0.25f, 0.14f, 1f));
                mat.SetFloat("_TopAmount", 0.30f);
                mat.SetFloat("_TopThreshold", 0.62f);
                mat.SetFloat("_Wetness", 0.38f);
                mat.SetFloat("_PuddleStrength", 0.0f);
                mat.SetFloat("_CenterWearBoost", 0.0f);
            });
            m.t2WeatheredWoodV5 = SaveMat("M_V5_WeatheredWood", shStd, mat =>
            {
                SetPbrTex(mat, "T_PineBark");
                mat.SetColor("_Color", new Color(0.32f, 0.24f, 0.18f, 1f)); // Dark aged cedar timber beams & window mullions
                mat.SetFloat("_Metallic", 0.0f);
                mat.SetFloat("_Glossiness", 0.18f);
            });
            m.waterfallV4 = SaveMat("M_V4_Waterfall", shWaterfall, mat =>
            {
                mat.SetColor("_FoamColor", new Color(0.96f, 0.98f, 1.00f, 1f));
                mat.SetColor("_WaterColor", new Color(0.76f, 0.83f, 0.90f, 1f));
                mat.SetFloat("_Speed", 1.50f);
                mat.SetFloat("_Opacity", 0.92f);
            });

            // 5. New Sculpted Cliffs (also upgraded to Tri-Planar real granite/karst!)
            m.cliffGraniteA = SaveMat("M_V2_CliffGraniteA", shTri, mat =>
            {
                SetPbrTex(mat, "T_RealCliff");
                mat.SetColor("_Color", new Color(0.84f, 0.85f, 0.83f, 1f));
                mat.SetFloat("_TileScale", 0.14f);
                mat.SetFloat("_BumpScale", 1.35f);
                mat.SetFloat("_TopAmount", 0.38f);
                mat.SetFloat("_Wetness", 0.12f);
            });
            m.cliffShoulderB = SaveMat("M_V2_CliffShoulderB", shTri, mat =>
            {
                SetPbrTex(mat, "T_RealCliff");
                mat.SetColor("_Color", new Color(0.86f, 0.87f, 0.86f, 1f));
                mat.SetFloat("_TileScale", 0.14f);
                mat.SetFloat("_BumpScale", 1.35f);
                mat.SetFloat("_TopAmount", 0.35f);
                mat.SetFloat("_Wetness", 0.12f);
            });
            m.cliffKarstC = SaveMat("M_V2_CliffKarstC", shTri, mat =>
            {
                SetPbrTex(mat, "T_RealCliff");
                mat.SetColor("_Color", new Color(0.95f, 0.97f, 0.99f, 1f));
                mat.SetFloat("_TileScale", 0.095f);
                mat.SetFloat("_BumpScale", 1.25f);
                mat.SetFloat("_TopAmount", 0.34f);
                mat.SetFloat("_Wetness", 0.08f);
            });

            // 6. V5 Photographic Huangshan Pine Bark & Crisp Edge-Dilated Needle Clusters!
            m.pineBark = SaveMat("M_V2_PineBark", shStd, mat =>
            {
                SetPbrTex(mat, "T_PineBark");
                mat.SetColor("_Color", new Color(0.62f, 0.58f, 0.54f, 1f));
                mat.SetFloat("_BumpScale", 1.25f);
                mat.SetFloat("_GlossMapScale", 0.20f);
            });
            m.pineNeedles = SaveMat("M_V2_PineNeedles", shFoliage, mat =>
            {
                mat.SetTexture("_MainTex", LoadTex("T_V5_HuangshanPine_RGBA.png") ?? LoadTex("T_PineNeedles_RGBA.png"));
                mat.SetTexture("_BumpMap", LoadTex("T_V5_HuangshanPine_normal.png") ?? LoadTex("T_PineNeedles_normal.png"));
                mat.SetColor("_Color", new Color(0.86f, 0.90f, 0.82f, 1f));
                mat.SetFloat("_Cutoff", 0.32f);
                mat.SetFloat("_NormalUpBias", 0.72f);
                mat.SetFloat("_WindStrength", 0.28f);
                mat.SetFloat("_WindSpeed", 1.35f);
                mat.SetFloat("_FlutterAmp", 0.032f);
                mat.SetColor("_TranslucencyColor", new Color(0.30f, 0.36f, 0.23f, 1f));
                mat.SetFloat("_TranslucencyStrength", 0.28f);
            });

            // 7. V5 Sparse Wild Mountain Alpine Shrub, Dry Fern & Grass Atlas (ZERO lettuce hedge!)
            m.wildShrubV5 = SaveMat("M_V5_WildShrub", shFoliage, mat =>
            {
                mat.SetTexture("_MainTex", LoadTex("T_V5_WildShrub_RGBA.png") ?? LoadTex("T_FernGrass_RGBA.png"));
                mat.SetTexture("_BumpMap", LoadTex("T_V5_WildShrub_normal.png") ?? LoadTex("T_FernGrass_normal.png"));
                mat.SetColor("_Color", new Color(0.84f, 0.82f, 0.74f, 1f));
                mat.SetFloat("_Cutoff", 0.30f);
                mat.SetFloat("_NormalUpBias", 0.65f);
                mat.SetFloat("_WindStrength", 0.30f);
                mat.SetFloat("_FlutterAmp", 0.032f);
                mat.SetColor("_TranslucencyColor", new Color(0.24f, 0.24f, 0.16f, 1f));
                mat.SetFloat("_TranslucencyStrength", 0.16f);
            });
            m.gravelSoil = SaveMat("M_V2_GravelSoil", shStone, mat =>
            {
                SetPbrTex(mat, "T_GravelSoil");
                mat.SetColor("_Color", new Color(0.76f, 0.76f, 0.73f, 1f));
                mat.SetFloat("_TopAmount", 0.28f);
                mat.SetFloat("_Wetness", 0.14f);
            });
            m.fernGrass = m.wildShrubV5;

            m.hangingVineV3 = SaveMat("M_V3_HangingVine", shFoliage, mat =>
            {
                mat.SetTexture("_MainTex", LoadTex("T_V5_WildShrub_RGBA.png") ?? LoadTex("T_FernGrass_RGBA.png"));
                mat.SetTexture("_BumpMap", LoadTex("T_V5_WildShrub_normal.png") ?? LoadTex("T_FernGrass_normal.png"));
                mat.SetColor("_Color", new Color(0.38f, 0.42f, 0.28f, 1f));
                mat.SetFloat("_Cutoff", 0.30f);
                mat.SetFloat("_NormalUpBias", 0.45f);
                mat.SetFloat("_WindStrength", 0.38f);
                mat.SetFloat("_FlutterAmp", 0.040f);
                mat.SetColor("_TranslucencyColor", new Color(0.18f, 0.20f, 0.12f, 1f));
                mat.SetFloat("_TranslucencyStrength", 0.15f);
            });

            // 8. V5 Photographic 3D Volumetric Cumulus Cloud Banks (Silver-white sunlit crests + cool slate-blue bellies!)
            m.cloudWisp = SaveMat("M_V2_VolumetricCloudWisp", shCloudWisp, mat =>
            {
                mat.SetTexture("_MainTex", LoadTex("T_V5_CloudBank_Wide_RGBA.png") ?? LoadTex("T_RealCloudPuff_RGBA.png"));
                mat.SetColor("_CloudColor", new Color(0.98f, 0.99f, 1.00f, 1f));
                mat.SetColor("_ShadowColor", new Color(0.62f, 0.69f, 0.78f, 1f));
                mat.SetFloat("_Opacity", 0.92f);
                mat.SetFloat("_SoftFade", 14.0f);
            });

            m.softCloudSea = SaveMat("M_V2_SoftCloudSea", shCloudSea, mat =>
            {
                mat.SetColor("_CrestColor", new Color(0.92f, 0.95f, 0.98f, 1f));
                mat.SetColor("_ShadowColor", new Color(0.62f, 0.69f, 0.78f, 1f));
                mat.SetFloat("_Scale", 0.015f);
                mat.SetFloat("_Density", 0.88f);
                mat.SetFloat("_Opacity", 0.92f);
            });

            // 9. V5 Airy Luminous Celestial Overcast Mountain Skybox Panorama!
            m.skybox = SaveMat("M_V2_MountainSky", shSky, mat =>
            {
                mat.SetTexture("_SkyTex", LoadTex("T_V3_SkyDramatic_Panorama.png") ?? LoadTex("T_RealSkyDome_Panorama.png"));
                mat.SetColor("_Tint", new Color(0.98f, 0.99f, 1.02f, 1f));
                mat.SetColor("_HorizonColor", new Color(0.84f, 0.88f, 0.93f, 1f));
                mat.SetColor("_LowerMistColor", new Color(0.76f, 0.82f, 0.88f, 1f));
                mat.SetFloat("_Exposure", 1.06f);
                mat.SetFloat("_Rotation", 18f);
            });

            AssetDatabase.SaveAssets();
            return m;
        }

        static void SetPbrTex(Material mat, string prefix)
        {
            var alb = LoadTex(prefix + "_albedo.png");
            var nrm = LoadTex(prefix + "_normal.png");
            var ao = LoadTex(prefix + "_ao.png");
            var ms = LoadTex(prefix + "_metallic_smoothness.png");
            if (alb) mat.SetTexture("_MainTex", alb);
            if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
            if (ao) mat.SetTexture("_OcclusionMap", ao);
            if (ms) { mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICGLOSSMAP"); }
        }

        static void SetFullPathPbrTex(Material mat, string fullPrefix)
        {
            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPrefix + "_albedo.png");
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPrefix + "_normal.png");
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPrefix + "_ao.png");
            var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(fullPrefix + "_metallic_smoothness.png");
            if (alb) mat.SetTexture("_MainTex", alb);
            if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); }
            if (ao) mat.SetTexture("_OcclusionMap", ao);
            if (ms) { mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICGLOSSMAP"); }
        }

        static Texture2D LoadTex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(V2Tex + "/" + name);

        static Material SaveMat(string name, Shader sh, Action<Material> setup)
        {
            string path = V2Mats + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = sh;
            }
            setup(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // -------------------------------------------------------------------------
        // Modular Assembly Helpers
        // -------------------------------------------------------------------------
        static Vector3 BuildStairRun(
            Transform routeParent, Transform cliffParent, Transform foliageParent,
            string prefix, Vector3 startPos, float yawDeg, int flightCount,
            GameObject pfStair, GameObject pfStairCol, GameObject pfSlopedRail, GameObject pfWall, GameObject pfSeamFern, bool useWildShrubV5,
            V2MaterialSet mats, bool rightRail, bool leftRail, bool leftCliffFerns, List<Vector3> walkPath)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
            Vector3 fwd = rot * Vector3.forward;
            Vector3 right = rot * Vector3.right;
            Vector3 p = startPos;

            for (int i = 0; i < flightCount; i++)
            {
                var st = Spawn(pfStair, routeParent, $"{prefix}_Flight_{i}", p, yawDeg, Vector3.one);
                ApplyMaterialAll(st, mats.stairSlabV3);
                // Strip visual mesh colliders and spawn the smooth ramp collider!
                foreach (var c in st.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);

                var col = Spawn(pfStairCol, routeParent, $"{prefix}_Col_{i}", p, yawDeg, Vector3.one);
                foreach (var mr in col.GetComponentsInChildren<MeshRenderer>()) mr.enabled = false;
                foreach (var mf in col.GetComponentsInChildren<MeshFilter>())
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }

                if (rightRail)
                {
                    var rr = Spawn(pfSlopedRail, routeParent, $"{prefix}_RailR_{i}", p + right * 2.86f, yawDeg, Vector3.one);
                    ApplyMaterialAll(rr, mats.carvedStoneV3);
                    // Solid watertight retaining wall directly beneath flight (slightly overlapped Z=0.68 -> ZERO vertical seam lines!)
                    var wPos = p + right * 0.25f + fwd * 2.16f + Vector3.up * 0.12f;
                    var w = Spawn(pfWall, routeParent, $"{prefix}_WallR_{i}", wPos, yawDeg, new Vector3(0.95f, 1.0f, 0.68f));
                    ApplyMaterialAll(w, mats.retainingWallV3);
                }
                if (leftRail)
                {
                    var lr = Spawn(pfSlopedRail, routeParent, $"{prefix}_RailL_{i}", p - right * 2.86f, yawDeg, Vector3.one);
                    ApplyMaterialAll(lr, mats.carvedStoneV3);
                }
                if (leftCliffFerns)
                {
                    if (useWildShrubV5)
                    {
                        // Asymmetric organic alpine crevice pockets along cliff seam (ZERO uniform green hedge strip!)
                        if (i % 2 == 0 || flightCount <= 2)
                        {
                            float s = 0.72f + (i % 3) * 0.12f;
                            float yawJitter = ((i * 53) % 40) - 20f;
                            var shrub = Spawn(pfSeamFern, foliageParent, $"{prefix}_WildShrub_{i}",
                                p - right * 3.05f + fwd * (1.85f + (i % 2) * 0.55f) + Vector3.up * 0.92f, yawDeg + 85f + yawJitter, new Vector3(s, s * 0.95f, s));
                            ApplyV5MultiMaterials(shrub, mats);
                        }
                    }
                    else
                    {
                        float fScale = 0.72f + (i % 3) * 0.10f;
                        var fern = Spawn(pfSeamFern, foliageParent, $"{prefix}_SeamFern_{i}",
                            p - right * 3.12f + fwd * 2.16f + Vector3.up * 0.95f, yawDeg, new Vector3(fScale, fScale * 0.85f, 1.05f));
                        fern.transform.rotation = rot * Quaternion.Euler(-StairPitchDeg, 0f, 0f);
                        ApplyLivingFoliageMaterials(fern, mats);
                    }
                }

                walkPath.Add(p + fwd * (FlightRun * 0.5f) + Vector3.up * (FlightRise * 0.5f));
                p += fwd * FlightRun + Vector3.up * FlightRise;
            }
            walkPath.Add(p);
            return p;
        }

        static void PlaceRetainingWall(GameObject pfWall, Transform parent, string name, Vector3 topEdgePos, float yawDeg, Material mat)
        {
            var w = Spawn(pfWall, parent, name, topEdgePos, yawDeg, Vector3.one);
            ApplyMaterialAll(w, mat);
        }

        static void PlaceFlatRailsAlongLine(GameObject pfRail, Transform parent, string name, Vector3 a, Vector3 b, Material mat, float baseLen = 2.40f)
        {
            Vector3 diff = b - a;
            diff.y = 0f;
            float dist = diff.magnitude;
            if (dist < 0.5f) return;
            int count = Mathf.Max(1, Mathf.RoundToInt(dist / baseLen));
            float segLen = dist / count;
            float sx = segLen / baseLen; // Exact length fit so rails NEVER overhang past terrace corners!
            float yaw = Mathf.Atan2(diff.x, diff.z) * Mathf.Rad2Deg - 90f; // Flat rail runs along +X!
            for (int i = 0; i < count; i++)
            {
                Vector3 pos = Vector3.Lerp(a, b, (float)i / count);
                var r = Spawn(pfRail, parent, $"{name}_{i}", pos, yaw, new Vector3(sx, 1f, 1f));
                if (mat) ApplyMaterialAll(r, mat);
            }
        }

        static void PlaceHeroRock(GameObject pf, Transform parent, string name, Vector3 pos, float yawDeg, Vector3 scale, Material mat)
        {
            var go = Spawn(pf, parent, name, pos, yawDeg, scale);
            ApplyMaterialAll(go, mat);
        }

        static void ApplyLivingFoliageMaterials(GameObject go, V2MaterialSet mats)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    string n = shared[i] ? shared[i].name.ToLowerInvariant() : r.gameObject.name.ToLowerInvariant();
                    if (n.Contains("needle")) shared[i] = mats.pineNeedles;
                    else if (n.Contains("bark")) shared[i] = mats.pineBark;
                    else if (n.Contains("fern") || n.Contains("grass")) shared[i] = mats.fernGrass;
                    else if (n.Contains("gravel") || n.Contains("soil")) shared[i] = mats.gravelSoil;
                }
                r.sharedMaterials = shared;
            }
        }

        static void ApplyV5MultiMaterials(GameObject go, V2MaterialSet mats)
        {
            if (!go) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    string n = shared[i] ? shared[i].name.ToLowerInvariant() : r.gameObject.name.ToLowerInvariant();
                    if (n.Contains("needle")) shared[i] = mats.pineNeedles;
                    else if (n.Contains("bark")) shared[i] = mats.pineBark;
                    else if (n.Contains("shrub") || n.Contains("fern") || n.Contains("grass")) shared[i] = mats.wildShrubV5;
                    else if (n.Contains("rooftile") || n.Contains("tile")) shared[i] = mats.t2DarkRoofTileV5;
                    else if (n.Contains("wood") || n.Contains("timber")) shared[i] = mats.t2WeatheredWoodV5;
                    else if (n.Contains("templered") || n.Contains("red") || n.Contains("banner")) shared[i] = mats.templeRedV4;
                    else if (n.Contains("rust") || n.Contains("iron")) shared[i] = mats.rustIronV4;
                    else if (n.Contains("waterfall")) shared[i] = mats.waterfallV4;
                    else if (n.Contains("bridge") || n.Contains("masonry")) shared[i] = mats.retainingWallV3;
                    else if (n.Contains("cave")) shared[i] = mats.caveShellDS;
                    else if (n.Contains("carved")) shared[i] = mats.carvedStoneV3;
                    else shared[i] = mats.warmForeCliffV3;
                }
                r.sharedMaterials = shared;
            }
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

        static void ApplyV4MultiMaterials(GameObject go, V2MaterialSet mats)
        {
            if (!go) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    string n = shared[i] ? shared[i].name.ToLowerInvariant() : r.gameObject.name.ToLowerInvariant();
                    if (n.Contains("rust") || n.Contains("iron")) shared[i] = mats.rustIronV4;
                    else if (n.Contains("templered") || n.Contains("red") || n.Contains("banner")) shared[i] = mats.templeRedV4;
                    else if (n.Contains("waterfall")) shared[i] = mats.waterfallV4;
                    else if (n.Contains("bridge") || n.Contains("masonry")) shared[i] = mats.retainingWallV3;
                    else if (n.Contains("carved")) shared[i] = mats.carvedStoneV3;
                    else shared[i] = mats.warmForeCliffV3;
                }
                r.sharedMaterials = shared;
            }
        }

        static void ApplyMaterialAll(GameObject go, Material mat)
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
            var b = GetCombinedBounds(go);
            float dy = surfaceY - b.min.y;
            go.transform.position += Vector3.up * dy;
        }

        static void AlignTopFlush(GameObject go, float targetTopY)
        {
            var b = GetCombinedBounds(go);
            float dy = targetTopY - b.max.y;
            go.transform.position += Vector3.up * dy;
        }

        static Bounds GetCombinedBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static GameObject Spawn(GameObject prefab, Transform parent, string name, Vector3 pos, float yawDeg, Vector3 scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            go.transform.localScale = scale;
            return go;
        }

        // -------------------------------------------------------------------------
        // Broad Cathedral Huangshan / Zhangjiajie Mountain Massifs (NO skinny toothpicks!)
        // -------------------------------------------------------------------------
        static void BuildKarstPeakVistas(
            Transform cliffParent, Transform foliageParent,
            GameObject pfMassifA, GameObject pfMassifB, GameObject pfPineHero, GameObject pfPavilion,
            V2MaterialSet mats, Vector3 bridgeMid, Vector3 t2GateTerrace, List<Vector3> walkPath)
        {
            // BroadMountainMassif_V4_A (42x68x28m, Y:0..68) & V4_B (52x76x30m, Y:0..76) sunk deep into clouds (Y=-34..-22)!
            var peaks = new (Vector3 pos, Vector3 scale, float yaw, bool hasPines, bool useB, bool hasSummitPavilion)[]
            {
                // Right-side T1.png majestic layered Huangshan mountain massifs rising from billowing clouds!
                (new Vector3(54f,  -28f,  96f),  new Vector3(0.82f, 0.88f, 0.82f),  24f, true, false, false),
                (new Vector3(88f,  -32f, 134f),  new Vector3(1.05f, 1.15f, 1.00f),  78f, true, true,  false),
                (new Vector3(74f,  -30f,  74f),  new Vector3(0.68f, 0.72f, 0.68f), -35f, true, false, false),
                (new Vector3(115f, -34f, 178f),  new Vector3(1.25f, 1.32f, 1.15f), 140f, true, true,  false),

                // T2.png epic pale-granite massif cathedral framing behind the left chasm viaduct & waterfall (pushed cleanly behind bridge so sky & clouds breathe!)
                (bridgeMid + new Vector3(-24f, -14f,  92f), new Vector3(0.88f, 1.05f, 0.85f),  22f, true, false, false),
                (bridgeMid + new Vector3(  2f, -12f, 108f), new Vector3(0.95f, 1.12f, 0.90f),  65f, true, true,  true), // Crowned with Distant Summit Pavilion!
                (bridgeMid + new Vector3(-54f, -16f,  76f), new Vector3(0.92f, 1.08f, 0.88f), -42f, true, true,  false),
                (bridgeMid + new Vector3(-78f, -18f,  52f), new Vector3(0.88f, 1.04f, 0.85f),  18f, true, false, false),
                (bridgeMid + new Vector3( 36f, -14f,  98f), new Vector3(1.05f, 1.18f, 1.00f), 115f, true, true,  false),
                (t2GateTerrace + new Vector3(-28f, -24f, 48f), new Vector3(0.90f, 1.08f, 0.88f), 15f, true, false, false),
                (t2GateTerrace + new Vector3( 36f, -24f, 22f), new Vector3(1.05f, 1.15f, 1.00f), -65f, true, true, false),

                // Left-side distant horizon massifs (for Pavilion & S4 overlooks)
                (new Vector3(-68f, -28f,  86f),  new Vector3(0.95f, 1.00f, 0.90f), -45f, true, false, false),
                (new Vector3(-92f, -32f, 146f),  new Vector3(1.15f, 1.22f, 1.08f),  30f, true, true,  false),

                // Far atmospheric mountain silhouette horizon ring (190–290m out!)
                (new Vector3(155f, -36f, 255f),  new Vector3(1.65f, 1.65f, 1.45f),  20f, false, true,  false),
                (new Vector3( 48f, -36f, 285f),  new Vector3(1.75f, 1.70f, 1.50f),  95f, false, true,  false),
                (new Vector3(-65f, -36f, 265f),  new Vector3(1.60f, 1.55f, 1.40f), -50f, false, false, false),
            };

            for (int i = 0; i < peaks.Length; i++)
            {
                var pk = peaks[i];
                // Clearance guard: never spawn a distant vista massif within 28m XZ of any walkable waypoint!
                bool tooClose = false;
                foreach (var wp in walkPath)
                {
                    if (Vector2.Distance(new Vector2(pk.pos.x, pk.pos.z), new Vector2(wp.x, wp.z)) < 28f)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                var pf = pk.useB ? pfMassifB : pfMassifA;
                var go = Spawn(pf, cliffParent, $"VistaMassif_{i:00}", pk.pos, pk.yaw, pk.scale);
                ApplyMaterialAll(go, mats.karstPierDS);

                var b = GetCombinedBounds(go);
                // Compute EXACT highest world vertex of this massif mesh so summit pines & pavilion sit 100% ROOTED ON REAL ROCK (ZERO floating saddle pines!)
                Vector3 summitPt = new Vector3(b.center.x, b.max.y, b.center.z);
                float bestY = -9999f;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mf.sharedMesh) continue;
                    var verts = mf.sharedMesh.vertices;
                    var tr = mf.transform;
                    for (int vi = 0; vi < verts.Length; vi += 4)
                    {
                        Vector3 wp = tr.TransformPoint(verts[vi]);
                        if (wp.y > bestY) { bestY = wp.y; summitPt = wp; }
                    }
                }
                if (pk.hasPines)
                {
                    var pine1 = Spawn(pfPineHero, foliageParent, $"MassifPine_{i:00}_A",
                        new Vector3(summitPt.x, summitPt.y - 2.2f, summitPt.z), pk.yaw * 1.3f, new Vector3(1.25f, 1.15f, 1.25f));
                    ApplyLivingFoliageMaterials(pine1, mats);
                }
                if (pk.hasSummitPavilion && pfPavilion)
                {
                    var spav = Spawn(pfPavilion, cliffParent, "S6_DistantSummitPavilion",
                        new Vector3(summitPt.x, summitPt.y - 1.5f, summitPt.z), pk.yaw + 20f, new Vector3(1.45f, 1.45f, 1.45f));
                    PlaceOnSurface(spav, summitPt.y - 1.5f);
                }
            }
        }

        // -------------------------------------------------------------------------
        // Volumetric Cliff-Hugging Cloud Sea (Soft Depth-Fade Wisps + Multi-Tier Sea!)
        // -------------------------------------------------------------------------
        static void BuildVolumetricCloudSea(Transform parent, V2MaterialSet mats, Vector3 bridgeMid)
        {
            // 1. Base broad cloud sea sheets well below the peaks (no mid-air razor edge lines!)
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
                q.GetComponent<MeshRenderer>().sharedMaterial = mats.softCloudSea;
            }

            // 2. Sculpted Valley Cloud Sea Banks — rolling cotton cumulus strata STRICTLY in the valley below stairs/bridge!
            // Leaves First Heaven Gate, towering right karst peaks, and T2 multi-arch bridge 100% crisp and clear above the clouds!
            var rng = new System.Random(20261204);
            var heroWisps = new (Vector3 pos, float size, float tiltX, float yaw)[]
            {
                // Foreground & Midground 3D cumulus banks curling dramatically right up against S2 retaining wall & balustrade (EXACT T1.png!)
                (new Vector3(18f, -6f,  28f), 44f, 24f,  14f),
                (new Vector3(24f,  1f,  42f), 54f, 22f,  20f),
                (new Vector3(34f,  4f,  58f), 66f, 26f,  12f),
                (new Vector3(26f, -14f,  36f), 46f, 42f,  18f),
                (new Vector3(38f, -10f,  52f), 58f, 38f,  26f),
                (new Vector3(54f,  -8f,  72f), 72f, 36f,  15f),
                (new Vector3(32f,  -6f,  78f), 56f, 32f, -12f),
                (new Vector3(68f,  -4f,  98f), 84f, 38f,  22f),
                (new Vector3(44f,  -2f, 106f), 64f, 36f,   8f),
                (new Vector3(84f,   0f, 134f), 96f, 38f,  30f),
                (new Vector3(58f,   2f, 142f), 78f, 38f, -14f),
                (new Vector3(108f,  2f, 170f), 115f, 36f, 25f),
                // Billowing 3D cumulus clouds swirling dramatically UNDER the T2 multi-arch bridge & J1 chasm!
                (bridgeMid + new Vector3(-4f,  -18f,   2f), 72f, 30f,  42f),
                (bridgeMid + new Vector3(18f,  -16f, -12f), 78f, 32f,  58f),
                (bridgeMid + new Vector3(-24f, -14f,  22f), 84f, 28f,  38f),
                (bridgeMid + new Vector3(26f,  -14f,  24f), 86f, 30f,  52f),
                (bridgeMid + new Vector3(0f,   -12f,  44f), 94f, 30f,  45f),
                (bridgeMid + new Vector3(-30f, -10f,  54f), 92f, 28f,  30f),
                // Left cloud valley behind Pavilion
                (new Vector3(-38f, -10f,  72f), 66f, 36f, -28f),
                (new Vector3(-52f,  -4f, 114f), 82f, 34f, -18f),
            };

            int idx = 0;
            foreach (var hw in heroWisps)
            {
                SpawnCloudWisp(parent, $"HeroCloudWisp_{idx++:00}", hw.pos, hw.size, hw.tiltX, hw.yaw, mats.cloudWisp);
            }
            for (int k = 0; k < 56; k++)
            {
                float x = Mathf.Lerp(-70f, 165f, (float)rng.NextDouble());
                float z = Mathf.Lerp(36f, 255f, (float)rng.NextDouble());
                // Strictly keep cloud strata in the valley BELOW the sightline corridor!
                float y = Mathf.Lerp(-22f, z < 110f ? -4f : 10f, (float)rng.NextDouble());
                if (x > -18f && x < 26f && z < 95f) x += 34f;
                float sz = Mathf.Lerp(52f, 112f, (float)rng.NextDouble());
                SpawnCloudWisp(parent, $"ValleyCloudWisp_{idx++:00}", new Vector3(x, y, z), sz, Mathf.Lerp(46f, 66f, (float)rng.NextDouble()), Mathf.Lerp(-35f, 65f, (float)rng.NextDouble()), mats.cloudWisp);
            }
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

        // -------------------------------------------------------------------------
        // Lighting, Sky, Fog & Reflection Probes (Cool-Neutral T1.png / T2.png)
        // -------------------------------------------------------------------------
        static void BuildLightingAndProbes(Transform parent, V2MaterialSet mats, Vector3 s3Gate, Vector3 j1Pos, Vector3 bridgeMid)
        {
            RenderSettings.skybox = mats.skybox;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.reflectionIntensity = 1.40f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            // Concept-calibrated luminous overcast mountain trilight (ZERO black crushed exterior cliff shadows!)
            RenderSettings.ambientSkyColor = new Color(0.64f, 0.68f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.56f, 0.55f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.33f, 0.30f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.77f, 0.82f, 0.87f);
            RenderSettings.fogDensity = 0.0014f;
            DynamicGI.UpdateEnvironment();

            // V5 Overcast Mountain Cloud-Break Directional Key Light (Euler 52,-18 -> lights T1 left cliff, Lion, CAM_03 retaining wall AND stair step treads!)
            var sunGo = new GameObject("V2_KeySunlight");
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = Quaternion.Euler(52f, -18f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.97f, 0.93f); // Subtle natural ivory-warm mountain daylight (matches Ref warm +0.023!)
            sun.intensity = 1.18f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.44f;
            sun.shadowResolution = LightShadowResolution.VeryHigh;
            sun.shadowBias = 0.025f;
            sun.shadowNormalBias = 0.22f;
            RenderSettings.sun = sun;

            // V5 Dual-Aspect Cloud-Break Fill Light (Euler 36,+58 -> lights T2 sheer right granite cliffs & opposite walls so ZERO dead-black cliffs anywhere!)
            var fillGo = new GameObject("V2_CloudSeaBounceFill");
            fillGo.transform.SetParent(parent, false);
            fillGo.transform.rotation = Quaternion.Euler(36f, 58f, 0f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.88f, 0.90f, 0.94f);
            fill.intensity = 0.52f;
            fill.shadows = LightShadows.None;

            // 3 Realtime OnAwake Reflection Probes for wet stone & bronze sheen!
            var probePts = new (string name, Vector3 pos, Vector3 size)[]
            {
                ("Probe_S2_Stairs", new Vector3(0f, 10f, 38f), new Vector3(45f, 35f, 65f)),
                ("Probe_S5_J1", j1Pos + new Vector3(4f, 4f, 6f), new Vector3(45f, 35f, 55f)),
                ("Probe_S6_T2Bridge", bridgeMid + new Vector3(0f, 6f, 0f), new Vector3(70f, 45f, 75f)),
            };
            foreach (var pp in probePts)
            {
                var pGo = new GameObject(pp.name);
                pGo.transform.SetParent(parent, false);
                pGo.transform.position = pp.pos;
                var rp = pGo.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Realtime;
                rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                rp.size = pp.size;
                rp.resolution = 256;
                rp.intensity = 0.85f;
                rp.boxProjection = false;
            }
        }

        // -------------------------------------------------------------------------
        // Clone Playable Wukong + MainCamera + SSAO PostFX
        // -------------------------------------------------------------------------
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
                    if (keepNames.Contains(go.name))
                    {
                        var clone = UnityEngine.Object.Instantiate(go);
                        clone.name = go.name;
                        SceneManager.MoveGameObjectToScene(clone, targetScene);
                        // Strip old pink-purple RealmAtmosphere from cloned TravelHUD so V2 Real Overcast Panorama Sky stays locked!
                        foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
                        {
                            if (mb && mb.GetType().Name == "RealmAtmosphere")
                                UnityEngine.Object.DestroyImmediate(mb);
                        }
                        if (clone.name == "Player")
                        {
                            clone.transform.position = spawnPos;
                            clone.transform.rotation = Quaternion.identity;
                        }
                        var c = clone.GetComponentInChildren<Camera>();
                        if (c && !mainCam) mainCam = c;
                    }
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

            var fx = mainCam.GetComponent<NineHeavenCinematicPostFX>();
            if (!fx) fx = mainCam.gameObject.AddComponent<NineHeavenCinematicPostFX>();
            fx.postShader = AssetDatabase.LoadAssetAtPath<Shader>(ShadersDir + "/NineHeavenCinematicPostFX.shader");
            fx.ssaoEnabled = true;
            fx.ssaoIntensity = 0.56f;
            fx.ssaoRadius = 1.35f;
            fx.ssaoBias = 0.07f;
            fx.ssaoPower = 2.35f;
            fx.bloomThreshold = 1.05f;
            fx.bloomIntensity = 0.20f;
            fx.aerialColor = new Color(0.77f, 0.83f, 0.90f, 1f);
            fx.aerialWarmColor = new Color(0.89f, 0.91f, 0.94f, 1f);
            fx.aerialStart = 34f;
            fx.aerialRange = 235f;
            fx.aerialMax = 0.62f;
            fx.heightFogEnabled = true;
            fx.heightFogFollowCamera = true;
            fx.heightFogCameraOffset = -10.5f;
            fx.heightFogColor = new Color(0.84f, 0.89f, 0.94f, 1f);
            fx.heightFogFalloff = 0.048f;
            fx.heightFogDensity = 0.0085f;
            fx.heightFogMax = 0.72f;
            fx.postExposure = 0.98f;
            fx.contrast = 1.08f;
            fx.saturation = 0.96f;
            fx.vignette = 0.12f;

            return mainCam;
        }

        // -------------------------------------------------------------------------
        // Automated Continuity Verification + Fixed-Camera Screenshot Capture
        // -------------------------------------------------------------------------
        static void RunWalkabilityVerification(List<Vector3> waypoints, string reportPath)
        {
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            sb.AppendLine("=== Nine Heavens V2 Benchmark (S1 -> S6) Continuity & Walkability Report ===");
            int total = 0, pass = 0;
            float prevGroundY = 0f;
            bool hasPrev = false;

            for (int i = 0; i < waypoints.Count - 1; i++)
            {
                Vector3 a = waypoints[i];
                Vector3 b = waypoints[i + 1];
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
            Debug.Log($"[V2Benchmark] Walkability: {pass}/{total} PASS");
        }

        static void RenderCam(Camera cam, string fileName, string outDir, Vector3 pos, Vector3 lookAt, float fov)
        {
            var oldPos = cam.transform.position;
            var oldRot = cam.transform.rotation;
            var oldFov = cam.fieldOfView;

            cam.transform.position = pos;
            cam.transform.LookAt(lookAt, Vector3.up);
            cam.fieldOfView = fov;

            int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());

            cam.targetTexture = null;
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);

            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
            cam.fieldOfView = oldFov;
        }

        static T LoadAsset<T>(string path) where T : UnityEngine.Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!a) throw new FileNotFoundException("Missing required V2 asset: " + path);
            return a;
        }

        static T LoadOptional<T>(string path) where T : UnityEngine.Object
        {
            return AssetDatabase.LoadAssetAtPath<T>(path);
        }
    }
}
