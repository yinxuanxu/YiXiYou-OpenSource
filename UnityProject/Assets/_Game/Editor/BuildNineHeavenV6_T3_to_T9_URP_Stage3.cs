using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zaomeng.Realms;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// Stage 3 of V18 URP 14 Master Builder:
    /// - New T7 · 玉槛瑶台 (NH_Z7_JadeCourt, 735m, Concept T3.png + J6/J7 + T3_CourtyardBanner/CraneBaluster/JadeTerraceWall)
    /// - T8 · 天街朱廊 (NH_Z8_VermilionGallery, 840m, Concept T8.png + J7/J8 + T8_CorridorPlinthDrain)
    /// - T9 · 阊阖双阙 (NH_Z9_ChangheGate, 925m, Concept T9.png + J8 + T9_ImperialStairEdge/QueThreshold)
    /// </summary>
    public static partial class BuildNineHeavenV6_T3_to_T9_URP
    {
        // =========================================================================
        // NEW T7 · 玉槛瑶台 (NH_Z7_JadeCourt · 735m · Exact T3.png + J7!)
        // =========================================================================
        static void BuildNewT7_JadeCourt(
            Vector3 origin, V18Assets a, V18Mats m, Transform anchorParent,
            Dictionary<string, List<Vector3>> walkByTier,
            List<CamShot> shots,
            List<NineHeavenURPRealmController.TierURPProfile> profiles,
            List<ReflectionProbe> probes)
        {
            var root = new GameObject("TierRoot_NewT7_JadeCourt");
            root.transform.position = origin;
            var walk = new List<Vector3>();

            // 1. Sunlit Pale Immortal Jade Flagstone Courtyard + Seamless Moon Screen Arrival Deck!
            for (int gx = -1; gx <= 1; gx++)
                for (int gz = -1; gz <= 1; gz++)
                    SpawnLanding(a, root.transform, $"T7_JadeCourt_{gx}_{gz}", origin + new Vector3(gx * 6.8f + 2.0f, 0f, gz * 6.2f), 0f, new Vector3(1.18f, 1f, 1.08f), m.t7JadeFloor, 7.4f, 6.8f, lightweight: true);
            SpawnLanding(a, root.transform, "T7_MoonEntryDeck", origin + new Vector3(0f, 0f, -12.4f), 0f, new Vector3(1.65f, 1f, 1.15f), m.t7JadeFloor, 10.2f, 7.2f, lightweight: true);
            walk.Add(origin + new Vector3(0f, 0f, -11.0f));
            walk.Add(origin + new Vector3(0f, 0f, -4.5f));
            walk.Add(origin + new Vector3(-2.0f, 0f, 4.5f));

            // Left foreground translucent celadon-jade V11 lotus balustrade + elevated rocky shoulder cradling overhanging top-left pine!
            PlaceFlatRailsV11(a, root.transform, "T7_FgJadeRail_L", origin + new Vector3(-6.2f, 0f, -1.5f), origin + new Vector3(-3.0f, 0f, -1.5f), m.t7CeladonJade);
            SpawnPHRock(a.pfBoulder1, root.transform, "T7_LeftCourtRocks", origin + new Vector3(-7.6f, -0.20f, 2.2f), new Vector3(0f, 25f, 0f), new Vector3(1.15f, 1.10f, 1.25f), m.t7SunlitCliff, 0.4f);
            SpawnPHRock(a.pfSolidCliffA, root.transform, "T7_LeftPineShoulderCliff", origin + new Vector3(-10.8f, -5.0f, -2.5f), new Vector3(0f, 28f, 0f), new Vector3(1.05f, 1.15f, 1.05f), m.t7SunlitCliff, 0.35f);
            SpawnPHRock(a.pfSolidCliffA, root.transform, "T7_LeftSlopeUnderTerrace", origin + new Vector3(-11.8f, -3.0f, 14.0f), new Vector3(0f, 20f, 0f), new Vector3(1.25f, 1.15f, 1.45f), m.t7SunlitCliff, 0.3f);
            if (a.pfPineCave)
                ApplyTreeMats(Spawn(a.pfPineCave, root.transform, "T7_Pine_SunlitTL", origin + new Vector3(-8.8f, 4.6f, -2.4f), -12f, Vector3.one * 1.10f), m.pineBark, m.pineNeedles);

            // 2. CURVED CELADON-JADE CARVED DOUBLE-DRAGON RELIEF SCREEN + SMOKING BRONZE CENSER + TWIN JADE LANTERNS (EXACT T3.png!)
            Vector3 dragonWallPos = origin + new Vector3(7.0f, 0f, 6.8f);
            if (a.pfJadeDragonWall)
            {
                var dw = Spawn(a.pfJadeDragonWall, root.transform, "T7_JadeDragonReliefWall", dragonWallPos, -30f, new Vector3(1.06f, 1.08f, 1.06f));
                ApplyAll(dw, m.t7CeladonJade); MarkStaticGI(dw, 0.8f);
            }
            if (a.pfT3MoonScreen)
            {
                var moonEntry = Spawn(a.pfT3MoonScreen, root.transform, "T7_EntryMoonScreen_Z7A02", origin + new Vector3(0f, 0f, -11.5f), 0f, Vector3.one);
                ApplyAll(moonEntry, m.t7CeladonJade); PlaceOnSurface(moonEntry, origin.y); MarkStaticGI(moonEntry, 0.7f);
            }
            Vector3 censerPos = origin + new Vector3(4.6f, 0f, 2.5f);
            var jadeCenser = Spawn(a.pfCenser, root.transform, "T7_JadeCourtCenser", censerPos, -25f, Vector3.one * 1.42f);
            PlaceOnSurface(jadeCenser, origin.y + 0.04f);
            // Removed rigid crossed T7_IncenseSmoke quads (stiff cylinder look); NineHeavenLivingEnvironment drives animated curling temple incense wisps cleanly from T7_JadeCourtCenser!
            // Twin Celadon Jade Carved Lanterns cleanly flanking outer courtyard curbs & dragon wall cheek (ZERO wall clipping, ZERO walkway blockage!) + V19 Courtyard Banners & Crane Balusters!
            if (a.pfV19CourtyardBanner)
            {
                foreach (var bSpec in new (string tag, Vector3 pos, float yaw)[]
                {
                    ("T7_CourtyardBanner_L", origin + new Vector3(-5.8f, 0f, 4.8f), 18f),
                    ("T7_CourtyardBanner_R", origin + new Vector3( 6.6f, 0f, -2.8f), -28f),
                })
                {
                    var bn = Spawn(a.pfV19CourtyardBanner, root.transform, bSpec.tag, bSpec.pos, bSpec.yaw, Vector3.one * 0.96f);
                    foreach (var r in bn.GetComponentsInChildren<Renderer>())
                    {
                        var arr = r.sharedMaterials;
                        for (int i = 0; i < arr.Length; i++)
                        {
                            string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                            arr[i] = n.Contains("cloth") ? m.t7SageBannerCloth : (n.Contains("pole") || n.Contains("bronze") ? m.lanternBronze : m.t7CeladonJade);
                        }
                        r.sharedMaterials = arr;
                    }
                    PlaceOnSurface(bn, origin.y); MarkStaticGI(bn, 0.6f);
                }
            }
            if (a.pfV19CraneBaluster)
            {
                foreach (var cPos in new[] { origin + new Vector3(-5.35f, 0f, 6.0f), origin + new Vector3(0.35f, 0f, 6.0f), origin + new Vector3(-6.2f, 0f, -1.5f) })
                {
                    var cbPost = Spawn(a.pfV19CraneBaluster, root.transform, "T7_CraneBalusterPost", cPos, 0f, Vector3.one * 0.92f);
                    ApplyAll(cbPost, m.t7CeladonJade); PlaceOnSurface(cbPost, origin.y); MarkStaticGI(cbPost, 0.7f);
                }
            }
            SpawnGodRayShaft(root.transform, "T7_KunlunMorningRay_1", origin + new Vector3(-2.4f, 9.5f, 6.5f), new Vector3(0f, 12f, -22f), new Vector2(6.5f, 18.0f), m.godRayWarm);
            SpawnGodRayShaft(root.transform, "T7_KunlunMorningRay_2", origin + new Vector3( 4.6f, 8.8f, 4.2f), new Vector3(0f, -8f, -20f), new Vector2(5.8f, 16.5f), m.godRayWarm);

            var jl2Base = Spawn(a.pfLionPedestal, root.transform, "T7_JadeLanternPed_FgR", origin + new Vector3(5.65f, -1.55f, -2.10f), -35f, new Vector3(0.78f, 1.0f, 0.78f));
            ApplyAll(jl2Base, m.t7CeladonJade);
            var jl2 = Spawn(a.pfT3JadeLantern ?? a.pfLantern, root.transform, "T7_JadeLantern_FgR", origin + new Vector3(5.65f, 0f, -2.10f), -35f, Vector3.one * 1.24f);
            ApplyAll(jl2, m.t7CeladonJade); PlaceOnSurface(jl2, origin.y + 0.35f); MarkStaticGI(jl2, 0.6f);

            // 3. GRAND CELADON-JADE STAIRCASE + SOLID TERRACE RETAINING WALLS -> PALE IMMORTAL SANCTUARY HALL + V18 POETIC PEACH BLOSSOM!
            Vector3 t7StairStart = origin + new Vector3(-2.6f, 0f, 6.2f);
            Vector3 t7UpperDeckPos = BuildV7StairRun(root.transform, "T7_JadeGrandStairs", t7StairStart, -4f, 3, a, m.t7JadeStair, m.t7CeladonJade, m.t7CeladonJade, true, true, walk);
            SpawnLanding(a, root.transform, "T7_UpperPalaceTerrace", t7UpperDeckPos, -4f, new Vector3(2.8f, 1f, 2.0f), m.t7JadeFloor, 16.5f, 12f, lightweight: true);
            PlaceAshlarWall(a, root.transform, "T7_UpperWall_L", t7UpperDeckPos + new Vector3(-7.6f, 0f, -1.6f), 86f, 1.0f, m.t7CeladonJade);
            PlaceAshlarWall(a, root.transform, "T7_UpperWall_R", t7UpperDeckPos + new Vector3(6.2f, 0f, -1.6f), 86f, 1.0f, m.t7CeladonJade);
            PlaceFlatRailsV11(a, root.transform, "T7_UpperBalustrade_L", t7UpperDeckPos + new Vector3(-9.5f, 0f, -1.8f), t7UpperDeckPos + new Vector3(-3.4f, 0f, -1.8f), m.t7CeladonJade, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T7_UpperBalustrade_R", t7UpperDeckPos + new Vector3(3.2f, 0f, -1.8f), t7UpperDeckPos + new Vector3(10.5f, 0f, -1.8f), m.t7CeladonJade, useLOD: true);
            var jl1 = Spawn(a.pfT3JadeLantern ?? a.pfLantern, root.transform, "T7_JadeLantern_UpperR", t7UpperDeckPos + new Vector3(3.8f, 0f, -1.35f), -18f, Vector3.one * 1.26f);
            ApplyAll(jl1, m.t7CeladonJade); PlaceOnSurface(jl1, t7UpperDeckPos.y); MarkStaticGI(jl1, 0.6f);
            SpawnPointGlow(root.transform, "T7_JadeLanternGlow_UpperR", t7UpperDeckPos + new Vector3(3.8f, 1.8f, -1.35f), new Color(0.92f, 1.0f, 0.86f), 14.0f, 11f);
            walk.Add(t7UpperDeckPos + new Vector3(0f, 0f, 4.5f));

            SpawnGrandGateV10(a, root.transform, "T7_JadeImperialHall_V10", t7UpperDeckPos + new Vector3(-0.6f, 0f, 4.2f), -4f, new Vector3(0.98f, 0.98f, 0.98f), m.t7JadeHallWall, m.t7JadeHallRoof, m.t3TempleTimber, m.t7CeladonJade, m.rustedIron);
            // V25 Seamless T7 -> T8 Portal right through the Jade Imperial Hall archway!
            SpawnRealmPortal(root.transform, "V25_Portal_T7_To_T8", t7UpperDeckPos + new Vector3(-0.6f, 0.25f, 8.2f), "登临第八重天 · 天街朱廊", new Vector3(1900f, 840f, -4.5f), 0f, 5, new Color(1.0f, 0.88f, 0.62f));
            // Warm golden Kunlun morning bounce illuminating upper sanctuary eaves & carved jade terrace (EXACT T3.png!)
            SpawnPointGlow(root.transform, "T7_UpperHallSunBounce", t7UpperDeckPos + new Vector3(-0.6f, 5.4f, -2.5f), new Color(1.00f, 0.95f, 0.84f), 36.0f, 26f);

            // Delicate low-saturation V29 sculpted twin-trunk Celestial Peach Blossom tree framing upper jade terrace (distinct silhouette from cliff maple!)
            GameObject t7PeachPf = a.pfV29T7PeachTree ? a.pfV29T7PeachTree : a.pfMapleOverhang;
            if (t7PeachPf)
            {
                ApplyTreeMats(Spawn(t7PeachPf, root.transform, "T7_PeachBlossomTree_Main", t7UpperDeckPos + new Vector3(4.55f, -0.35f, 0.45f), -138f, Vector3.one * 1.02f), m.t3AncientBark, m.t7PeachBlossom);
            }

            // V27/V29 REAL WALKABLE FLOATING CELESTIAL SANCTUARY #1: 「昆仑云屿 · 瑶池仙桃玉阁」 (Bespoke Theme: Left overarching immortal peach tree + Right-back white-jade pavilion + Tang lantern + Sage banner!)
            Vector3 t7FloatBridgeStart = origin + new Vector3(8.4f, 0f, 0.2f);
            SpawnWalkableFloatingSanctuary(
                root.transform, a, m, "T7_JadeFloatingSanctuary",
                t7FloatBridgeStart, 76f,
                m.t7JadeFloor, m.t7CeladonJade, m.t7SunlitCliff,
                m.t7JadeHallWall, m.t7JadeHallRoof, m.t3AncientBark, m.t7PeachBlossom,
                new Color(0.95f, 1.00f, 0.88f), walk,
                FloatingSanctuaryTheme.KunlunPeachJade);

            // V27 HIGH-HEAVEN CELESTIAL VISTA (T7 Transition above earthly mountains -> Boundless Cloud Sea + Floating Jade Palaces + Sky-Waterfalls + Distant Deep Peak Tips!)
            SpawnVistaKarstPeaks(root.transform, origin, a, m.t7FarPeak, new (Vector3, Vector3, float, bool)[]
            {
                // Sunk far below the cloud horizon so T7 clearly floats ABOVE the mortal mountains!
                (new Vector3(-68f, -64f, 118f), new Vector3(0.92f, 0.90f, 0.88f),  18f, false),
                (new Vector3( 74f, -66f, 112f), new Vector3(0.95f, 0.92f, 0.88f), -32f, false),
            });
            // Distant Floating Jade Sanctuary Isles, Ancient Heaven Sky-Pillars & Lingxiao Side Citadels in sunlit clouds!
            SpawnFloatingIslandVista(root.transform, a, "T7_VistaFloatIsle_Waterfall", origin + new Vector3(36f, 20f, 76f), -24f, new Vector3(1.65f, 1.55f, 1.65f), m.t7CeladonJade, m.t7SunlitCliff);
            SpawnCelestialPalaceVista(root.transform, a, "T7_VistaFloatingPalace_R", origin + new Vector3(54f, 14f, 118f), -34f, 0.95f, m.t7CeladonJade, m.t7JadeHallWall, m.t7JadeHallRoof);
            SpawnCelestialPalaceVista(root.transform, a, "T7_VistaFloatingPalace_L", origin + new Vector3(-48f, 10f, 114f), 28f, 0.88f, m.t7CeladonJade, m.t7JadeHallWall, m.t7JadeHallRoof);
            SpawnCelestialSkyPillarVista(root.transform, a, "T7_VistaSkyPillar_L", origin + new Vector3(-28f, -2f, 86f), 15f, Vector3.one * 0.95f, m.t7CeladonJade, m.lanternBronze);
            SpawnCelestialSkyPillarVista(root.transform, a, "T7_VistaSkyPillar_R", origin + new Vector3( 30f,  0f, 96f), -22f, Vector3.one * 1.05f, m.t7CeladonJade, m.lanternBronze);
            if (a.pfWaterfall)
            {
                // Sky-waterfalls spilling straight off the floating jade island down into the infinite cloud sea!
                ApplyAll(Spawn(a.pfWaterfall, root.transform, "T7_DistantWaterfall_A", origin + new Vector3(31f, 15f, 69f), 192f, new Vector3(1.30f, 1.55f, 1.0f)), m.waterfall);
                ApplyAll(Spawn(a.pfWaterfall, root.transform, "T7_DistantWaterfall_B", origin + new Vector3(39f, 17f, 72f), 198f, new Vector3(1.00f, 1.45f, 1.0f)), m.waterfall);
            }
            if (a.pfPavilion)
            {
                var dp = Spawn(a.pfPavilion, root.transform, "T7_DistantFloatingPavilion", origin + new Vector3(36f, 20.1f, 76f), -24f, Vector3.one * 1.45f);
                foreach (var c in dp.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                ApplyAll(dp, m.t7CeladonJade);
            }
            SpawnCelestialCloudSea(root.transform, origin + new Vector3(8f, -6f, 34f), m.cloudBank, m.cloudSea, 24, seaDrop: 24f, radius: 195f);
            probes.Add(AddTierProbe(root.transform, "Probe_NewT7_JadeCourt", origin + new Vector3(1f, 5f, 4f), new Vector3(95f, 55f, 95f)));

            // 5/5 LOCKED Session A WorldAnchors for New T7 (NH_Z7_JadeCourt)
            PlaceAnchor(anchorParent, "Z7_A01_JadeEntry", "NH_Z7_JadeCourt", origin + new Vector3(0f, 0f, -5.0f), "穿云抵达白玉入口");
            PlaceAnchor(anchorParent, "Z7_A02_MoonScreen", "NH_Z7_JadeCourt", origin + new Vector3(0f, 0f, -10.5f), "真圆月洞照壁前");
            PlaceAnchor(anchorParent, "Z7_A03_AlchemyCourt", "NH_Z7_JadeCourt", censerPos + new Vector3(-2.5f, 0f, -1.5f), "月洞右侧白玉丹庭");
            PlaceAnchor(anchorParent, "Z7_A04_NineWellsTerrace", "NH_Z7_JadeCourt", origin + new Vector3(-1.5f, 0f, 2.5f), "九井白玉主台");
            PlaceAnchor(anchorParent, "Z7_A05_JadeExitGate", "NH_Z7_JadeCourt", t7UpperDeckPos + new Vector3(0f, 0f, 3.5f), "玉槛云阶出口天门");

            walkByTier["NEW_T7"] = walk;
            int idx = profiles.Count;
            profiles.Add(new NineHeavenURPRealmController.TierURPProfile
            {
                tierId = "NH_Z7_JadeCourt", minAltitudeY = 670f, maxAltitudeY = 810f, tierRoot = root,
                skyboxMat = m.skyT3Jade,
                keySunColor = new Color(1.00f, 0.95f, 0.86f), keySunIntensity = 3.55f, keyShadowStrength = 0.50f, keySunEuler = new Vector3(40f, 34f, 0f),
                ambientSky = new Color(0.72f, 0.78f, 0.84f), ambientEquator = new Color(0.62f, 0.63f, 0.58f), ambientGround = new Color(0.42f, 0.44f, 0.38f),
                subtractiveShadow = new Color(0.46f, 0.52f, 0.54f),
                fogColor = new Color(0.86f, 0.90f, 0.94f), fogDensity = 0.00036f,
                postExposure = 0.24f, contrast = 10f, saturation = 6f, bloomIntensity = 0.34f, bloomThreshold = 1.15f, vignetteIntensity = 0.12f,
                whiteBalanceTemp = 4f,
                aerialColor = new Color(0.78f, 0.86f, 0.92f), aerialWarmColor = new Color(1.00f, 0.96f, 0.88f),
                aerialStart = 50f, aerialRange = 235f, aerialMax = 0.46f, heightFogColor = new Color(0.89f, 0.93f, 0.96f), heightFogMax = 0.56f, heightFogDensity = 0.0058f
            });

            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T7_Main.png", pos = origin + new Vector3(-0.2f, 2.25f, -5.8f), lookAt = origin + new Vector3(1.2f, 4.4f, 16.0f), fov = 58f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T7_Closeup_DragonCenser.png", pos = origin + new Vector3(-0.6f, 2.2f, -0.8f), lookAt = dragonWallPos + new Vector3(-1.0f, 2.0f, -1.2f), fov = 46f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T7_J6_MoonScreen.png", pos = origin + new Vector3(0.4f, 2.2f, -15.6f), lookAt = origin + new Vector3(0.0f, 2.6f, -4.0f), fov = 56f });
            AttachLivingEnv(root, NineHeavenLivingEnvironment.RealmEcologyKind.T7_JadeCourtPeach);
        }

        // =========================================================================
        // T8 · 天街朱廊 (NH_Z8_VermilionGallery · 840m · Exact T8.png + J8!)
        // =========================================================================
        static void BuildT8_VermilionGallery(
            Vector3 origin, V18Assets a, V18Mats m, Transform anchorParent,
            Dictionary<string, List<Vector3>> walkByTier,
            List<CamShot> shots,
            List<NineHeavenURPRealmController.TierURPProfile> profiles,
            List<ReflectionProbe> probes)
        {
            var root = new GameObject("TierRoot_T8_VermilionGallery");
            root.transform.position = origin;
            var walk = new List<Vector3>();

            // 1. Wide Damp Slate Approach -> Endless 80m Elevated Sky-Bridge Vermilion Corridor!
            SpawnLanding(a, root.transform, "T8_EntryDeck", origin + new Vector3(0f, 0f, -6.0f), 0f, new Vector3(1.45f, 1f, 1.05f), m.t8WetCauseway, 8.8f, 6.4f, lightweight: true);
            walk.Add(origin + new Vector3(0f, 0f, -4.5f));

            Vector3 corStart = BuildV7StairRun(root.transform, "T8_ApproachStairs", origin, 0f, 1, a, m.t8WetCauseway, m.t8WeatheredLacquer, m.t8PlinthStone, false, false, walk);
            for (int k = 0; k < 14; k++)
            {
                Vector3 tp = corStart + new Vector3(0f, 0f, k * 5.8f);
                SpawnLanding(a, root.transform, $"T8_GalleryDeck_{k:00}", tp, 0f, new Vector3(1.55f, 1f, 1.03f), m.t8WetCauseway, 9.4f, 6.3f, lightweight: true);
                if (k % 2 == 0) walk.Add(tp + new Vector3(0f, 0f, 3.0f));
            }

            void StyleT8(GameObject go)
            {
                if (!go) return;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        if (n.Contains("ornament") || n.Contains("gold")) continue; // Keep baked ornate spandrels (auto-upgraded to URP/Lit!)
                        else if (n.Contains("celadon") || n.Contains("tile") || n.Contains("roof")) arr[i] = m.t8TurquoiseTile;
                        else if (n.Contains("lantern")) arr[i] = m.warmLanternCore;
                        else if (n.Contains("stone") || n.Contains("plinth")) arr[i] = m.t8PlinthStone;
                        else if (n.Contains("red") || n.Contains("wood")) arr[i] = m.t8WeatheredLacquer;
                    }
                    r.sharedMaterials = arr;
                }
                MarkStaticGI(go, 0.75f);
            }

            if (a.pfT8CorridorGate)
            {
                StyleT8(Spawn(a.pfT8CorridorGate, root.transform, "T8_ForeCorridorGate", corStart + new Vector3(0f, -0.22f, 1.8f), 180f, new Vector3(1.16f, 1.04f, 1.14f)));
                StyleT8(Spawn(a.pfT8CorridorGate, root.transform, "T8_MidCorridorGate_1", corStart + new Vector3(0f, -0.25f, 14.8f), 180f, new Vector3(1.14f, 1.08f, 1.12f)));
                StyleT8(Spawn(a.pfT8CorridorGate, root.transform, "T8_MidCorridorGate_2", corStart + new Vector3(0f, -0.35f, 34.5f), 180f, new Vector3(1.08f, 1.00f, 1.08f)));
                StyleT8(Spawn(a.pfT8CorridorGate, root.transform, "T8_ExitCorridorGate", corStart + new Vector3(0f, 0f, 68.0f), 180f, new Vector3(1.15f, 1.15f, 1.15f)));
            }
            if (a.pfT8CorridorBay)
            {
                float[] bayZs = { 23.0f, 29.0f, 44.0f, 53.0f, 61.0f };
                for (int b = 0; b < bayZs.Length; b++)
                    StyleT8(Spawn(a.pfT8CorridorBay, root.transform, $"T8_GalleryBay_{b:00}", corStart + new Vector3(0f, 0f, bayZs[b]), 0f, new Vector3(1.08f, 1.04f, 1.08f)));
            }
            if (a.pfT8OctagonHub)
                StyleT8(Spawn(a.pfT8OctagonHub, root.transform, "T8_OctagonHub_P03", corStart + new Vector3(0f, -0.25f, 31.0f), 0f, new Vector3(1.04f, 1.00f, 1.04f)));

            // Sculpted hexagonal antique-bronze & celadon-jade hanging corridor lanterns (URP physical glow 16f!)
            foreach (float lz in new[] { 2.6f, 14.8f, 26.5f })
            {
                foreach (float lx in new[] { -4.1f, 4.1f })
                {
                    SpawnSculptedLantern(a, root.transform, $"T8_JadeLantern_{lz:F0}_{(lx < 0 ? "L" : "R")}", corStart + new Vector3(lx, 3.65f, lz), 0.72f, m.lanternBronze, m.jadeLanternCore, new Color(0.94f, 0.96f, 0.78f), lz < 20f ? 16.0f : 0f, 14f);
                }
            }

            // V19 Sculpted Corridor Plinth Drains (1:1 T8_CorridorPlinthDrain.png!) lining BOTH outer flanks of the Tang-Song Vermilion Gallery!
            if (a.pfV19CorridorPlinthDrain)
            {
                for (int pIdx = 0; pIdx < 4; pIdx++)
                {
                    float pz = 3.2f + pIdx * 5.2f;
                    var plL = Spawn(a.pfV19CorridorPlinthDrain, root.transform, $"T8_PlinthDrain_L_{pIdx}", corStart + new Vector3(-4.45f, -0.04f, pz), 90f, new Vector3(1.12f, 0.92f, 0.95f));
                    ApplyAll(plL, m.t8PlinthStone); MarkStaticGI(plL, 0.7f);
                    // Leave right-side balcony opening at pz~8.5f clear for V27 Walkable Floating Stargazing Sanctuary Bridge!
                    if (pIdx != 1)
                    {
                        var plR = Spawn(a.pfV19CorridorPlinthDrain, root.transform, $"T8_PlinthDrain_R_{pIdx}", corStart + new Vector3( 4.45f, -0.04f, pz), -90f, new Vector3(1.12f, 0.92f, 0.95f));
                        ApplyAll(plR, m.t8PlinthStone); MarkStaticGI(plR, 0.7f);
                    }
                }
            }
            // Continuous weathered cinnabar V11 balustrades + V27 Open Right Side-Balcony to Walkable Floating Stargazing Island + V25 Anti-Fall Corridor Guardrails!
            PlaceFlatRailsV11(a, root.transform, "T8_ForeRail_L", corStart + new Vector3(-4.2f, 0f, -0.5f), corStart + new Vector3(-4.2f, 0f, 22.0f), m.t8WeatheredLacquer, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T8_ForeRail_R_A", corStart + new Vector3( 4.2f, 0f, -0.5f), corStart + new Vector3( 4.2f, 0f,  6.2f), m.t8WeatheredLacquer, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T8_ForeRail_R_B", corStart + new Vector3( 4.2f, 0f, 10.8f), corStart + new Vector3( 4.2f, 0f, 22.0f), m.t8WeatheredLacquer, useLOD: true);
            AddGentleCliffGuardrail(root.transform, "T8_CorridorGuard_L", corStart + new Vector3(-4.45f, 0f, -1.0f), corStart + new Vector3(-4.45f, 0f, 79.0f), 2.5f);
            AddGentleCliffGuardrail(root.transform, "T8_CorridorGuard_R_A", corStart + new Vector3( 4.45f, 0f, -1.0f), corStart + new Vector3( 4.45f, 0f,  6.2f), 2.5f);
            AddGentleCliffGuardrail(root.transform, "T8_CorridorGuard_R_B", corStart + new Vector3( 4.45f, 0f, 10.8f), corStart + new Vector3( 4.45f, 0f, 79.0f), 2.5f);

            // V27/V29 REAL WALKABLE FLOATING CELESTIAL SANCTUARY #2: 「天街星阙 · 凌霄观星朱阁」 (Bespoke Theme: Left-back vermilion stargazing pavilion + Right dragon-coiled cliff crimson maple + Bronze Dragon Brazier + Huabiao star-pillar!)
            Vector3 t8FloatBridgeStart = corStart + new Vector3(4.5f, 0f, 8.5f);
            SpawnWalkableFloatingSanctuary(
                root.transform, a, m, "T8_StarFloatingSanctuary",
                t8FloatBridgeStart, 82f,
                m.t8WetCauseway, m.t8WeatheredLacquer, m.t8PlinthStone,
                m.t8WeatheredLacquer, m.t8TurquoiseTile, m.t3AncientBark, m.t4CrimsonMaple,
                new Color(1.00f, 0.88f, 0.66f), walk,
                FloatingSanctuaryTheme.StarObservatoryCrimson);
            // V25 3A Ceremonial Overlook Balustrades & Twin Lotus Lamps flanking J8 -> T9 Sky-Bridge Portal!
            PlaceFlatRailsV11(a, root.transform, "T8_ExitOverlookRail_L", corStart + new Vector3(-4.2f, 0f, 69.2f), corStart + new Vector3(-4.2f, 0f, 78.6f), m.t8WeatheredLacquer, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T8_ExitOverlookRail_R", corStart + new Vector3( 4.2f, 0f, 69.2f), corStart + new Vector3( 4.2f, 0f, 78.6f), m.t8WeatheredLacquer, useLOD: true);
            if (a.pfT9LotusLamp)
            {
                PlaceOnSurface(Spawn(a.pfT9LotusLamp, root.transform, "T8_ExitPortalLamp_L", corStart + new Vector3(-3.55f, 0f, 75.8f), 0f, Vector3.one * 1.15f), corStart.y);
                PlaceOnSurface(Spawn(a.pfT9LotusLamp, root.transform, "T8_ExitPortalLamp_R", corStart + new Vector3( 3.55f, 0f, 75.8f), 0f, Vector3.one * 1.15f), corStart.y);
            }
            SpawnRealmPortal(root.transform, "V25_Portal_T8_To_T9", corStart + new Vector3(0f, 0.25f, 76.0f), "登临第九重天 · 阊阖双阙", new Vector3(2280f, 925f, -10.0f), 0f, 6, new Color(1.0f, 0.80f, 0.44f));
            PlaceAshlarWall(a, root.transform, "T8_BridgeUnderWall_L", corStart + new Vector3(-4.5f, 0f, 3.5f), 180f, 1.25f, m.t8PlinthStone);
            PlaceAshlarWall(a, root.transform, "T8_BridgeUnderWall_R", corStart + new Vector3( 4.5f, 0f, 3.5f), 0f, 1.25f, m.t8PlinthStone);
            SpawnPointGlow(root.transform, "T8_ForeEaveSkyBounce", corStart + new Vector3(0f, 3.05f, 2.6f), new Color(1.00f, 0.94f, 0.86f), 14.0f, 18f);
            SpawnPointGlow(root.transform, "T8_MidGallerySkyBounce", corStart + new Vector3(0f, 3.4f, 15.0f), new Color(0.96f, 0.94f, 0.88f), 18.0f, 20f);
            SpawnPointGlow(root.transform, "T8_DeepGallerySkyBounce", corStart + new Vector3(0f, 3.6f, 31.0f), new Color(0.92f, 0.94f, 0.98f), 20.0f, 22f);
            SpawnGodRayShaft(root.transform, "T8_GallerySunShaft_1", corStart + new Vector3(-1.0f, 3.2f, 8.5f), new Vector3(0f, 14f, -38f), new Vector2(4.2f, 11.0f), m.godRayWarm);
            SpawnGodRayShaft(root.transform, "T8_GallerySunShaft_2", corStart + new Vector3(-0.8f, 3.4f, 21.5f), new Vector3(0f, 14f, -38f), new Vector2(4.6f, 11.5f), m.godRayWarm);

            // Delicate pale-blush V18 Peach Blossom boughs peeking into far-left edge (EXACT T8.png!)
            if (a.pfMapleOverhang)
                ApplyTreeMats(Spawn(a.pfMapleOverhang, root.transform, "T8_PeachBlossom_FgL", origin + new Vector3(-5.8f, 2.0f, 2.4f), 16f, Vector3.one * 0.96f), m.t3AncientBark, m.t7PeachBlossom);

            // V27 HIGH-HEAVEN CELESTIAL AVENUE VISTA (ZERO earthly mountains! 360° Boundless Cloud Sea + Ancient Heaven-Propping Sky Pillars + Floating Lingxiao Palaces!)
            SpawnCelestialSkyPillarVista(root.transform, a, "T8_HeavenPillar_L1", corStart + new Vector3(-54f, -6f, 54f),  18f, Vector3.one * 1.24f, m.t8PlinthStone, m.lanternBronze);
            SpawnCelestialSkyPillarVista(root.transform, a, "T8_HeavenPillar_R1", corStart + new Vector3( 52f, -4f, 62f), -26f, Vector3.one * 1.28f, m.t8PlinthStone, m.lanternBronze);
            SpawnCelestialPalaceVista(root.transform, a, "T8_FloatingCitadel_L",  corStart + new Vector3(-84f,  8f, 108f),  38f, 1.15f, m.t8PlinthStone, m.t8WeatheredLacquer, m.t8TurquoiseTile, m.t8FarPeak, m.cloudBank);
            SpawnCelestialPalaceVista(root.transform, a, "T8_FloatingCitadel_R",  corStart + new Vector3( 86f, 10f, 120f), -42f, 1.20f, m.t8PlinthStone, m.t8WeatheredLacquer, m.t9QueGoldRoof, m.t8FarPeak, m.cloudBank);
            SpawnCelestialPalaceVista(root.transform, a, "T8_DistantLingxiao_AheadR", corStart + new Vector3( 36f, 14f, 182f), -160f, 1.38f, m.t9DragonMarble, m.t8WeatheredLacquer, m.t9QueGoldRoof, m.t8FarPeak, m.cloudBank);
            SpawnCelestialPalaceVista(root.transform, a, "T8_DistantLingxiao_AheadL", corStart + new Vector3(-40f,  8f, 174f),  155f, 1.18f, m.t9DragonMarble, m.t8WeatheredLacquer, m.t8TurquoiseTile, m.t8FarPeak, m.cloudBank);
            SpawnFloatingIslandVista(root.transform, a, "T8_DriftingCloudIsle_R", corStart + new Vector3( 52f, -6f, 22f), 42f, new Vector3(1.45f, 1.35f, 1.45f), m.t8PlinthStone, m.t8FarPeak);
            SpawnCelestialCloudSea(root.transform, corStart + new Vector3(0f, -8f, 42f), m.cloudBank, m.cloudSea, 28, seaDrop: 24f, radius: 220f);
            probes.Add(AddTierProbe(root.transform, "Probe_T8_VermilionGallery", corStart + new Vector3(0f, 4.5f, 14f), new Vector3(60f, 40f, 110f)));

            // 6/6 LOCKED Session A WorldAnchors for T8 (NH_Z8_VermilionGallery)
            PlaceAnchor(anchorParent, "T8_A01_GalleryGate", "NH_Z8_VermilionGallery", corStart + new Vector3(0f, 0f, 2.0f), "青瓦朱廊入口");
            PlaceAnchor(anchorParent, "T8_A02_OctagonHubP03", "NH_Z8_VermilionGallery", corStart + new Vector3(0f, 0f, 33.0f), "八角攒尖亭中心");
            PlaceAnchor(anchorParent, "T8_A03_MidTower", "NH_Z8_VermilionGallery", corStart + new Vector3(0f, 0f, 22.0f), "朱廊中段望楼");
            PlaceAnchor(anchorParent, "T8_A04_ChroniclerPavilion", "NH_Z8_VermilionGallery", corStart + new Vector3(0f, 0f, 44.0f), "朱廊修史雅亭");
            PlaceAnchor(anchorParent, "T8_A05_GalleryExit", "NH_Z8_VermilionGallery", corStart + new Vector3(0f, 0f, 68.0f), "朱廊尽头天门");
            PlaceAnchor(anchorParent, "T8_A06_J8_GrandStairOverlook", "NH_Z8_VermilionGallery", corStart + new Vector3(0f, 0f, 76.0f), "J8冲天大阶望阙点");

            walkByTier["T8"] = walk;
            int idx = profiles.Count;
            profiles.Add(new NineHeavenURPRealmController.TierURPProfile
            {
                tierId = "NH_Z8_VermilionGallery", minAltitudeY = 810f, maxAltitudeY = 900f, tierRoot = root,
                skyboxMat = m.skyT3Jade,
                keySunColor = new Color(1.00f, 0.94f, 0.85f), keySunIntensity = 3.45f, keyShadowStrength = 0.54f, keySunEuler = new Vector3(24f, -54f, 0f),
                ambientSky = new Color(0.72f, 0.78f, 0.88f), ambientEquator = new Color(0.64f, 0.62f, 0.60f), ambientGround = new Color(0.42f, 0.39f, 0.38f),
                subtractiveShadow = new Color(0.42f, 0.46f, 0.54f),
                fogColor = new Color(0.80f, 0.86f, 0.92f), fogDensity = 0.00040f,
                postExposure = 0.22f, contrast = 10f, saturation = 7f, bloomIntensity = 0.22f, bloomThreshold = 1.22f, vignetteIntensity = 0.14f,
                aerialColor = new Color(0.76f, 0.83f, 0.92f), aerialWarmColor = new Color(0.98f, 0.95f, 0.88f),
                aerialStart = 46f, aerialRange = 225f, aerialMax = 0.48f, heightFogColor = new Color(0.86f, 0.90f, 0.95f), heightFogMax = 0.58f, heightFogDensity = 0.0060f
            });

            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T8_Main.png", pos = origin + new Vector3(0.0f, 2.68f, -1.0f), lookAt = origin + new Vector3(0.0f, 3.82f, 28.0f), fov = 60f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T8_Closeup_LanternBay.png", pos = corStart + new Vector3(-1.4f, 2.2f, 5.5f), lookAt = corStart + new Vector3(1.8f, 3.2f, 16.5f), fov = 48f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T8_J8_ExitOverlook.png", pos = corStart + new Vector3(0.0f, 2.6f, 58.0f), lookAt = corStart + new Vector3(0.0f, 3.4f, 84.0f), fov = 56f });
            AttachLivingEnv(root, NineHeavenLivingEnvironment.RealmEcologyKind.T8_VermilionAutumn);
        }

        // =========================================================================
        // T9 · 阊阖双阙 (NH_Z9_ChangheGate · 925m · Exact T9.png Golden-Hour Finale!)
        // =========================================================================
        static void BuildT9_ChangheTwinQue(
            Vector3 origin, V18Assets a, V18Mats m, Transform anchorParent,
            Dictionary<string, List<Vector3>> walkByTier,
            List<CamShot> shots,
            List<NineHeavenURPRealmController.TierURPProfile> profiles,
            List<ReflectionProbe> probes)
        {
            var root = new GameObject("TierRoot_T9_ChangheTwinQue");
            root.transform.position = origin;
            var walk = new List<Vector3>();

            // 1. Sunlit Golden-Hour Summit Forecourt
            for (int gx = 0; gx <= 1; gx++)
                for (int gz = 0; gz <= 1; gz++)
                    SpawnLanding(a, root.transform, $"T9_Forecourt_{gx}_{gz}", origin + new Vector3((gx - 0.5f) * 8.6f, 0f, -14.0f + gz * 7.2f), 0f, new Vector3(1.52f, 1f, 1.24f), m.t9SummitFloor, 9.4f, 7.8f, lightweight: true);

            PlaceFlatRailsV11(a, root.transform, "T9_FgCloudRail_L", origin + new Vector3(-6.2f, 0f, -14.2f), origin + new Vector3(-6.2f, 0f, -0.4f), m.t9CarvedRail);
            // V25 360° Look-Back Continuity behind T9 Forecourt: carved arrival balustrade + solid rear summit massif + grounded maple crag!
            PlaceFlatRailsV11(a, root.transform, "T9_FgCloudRail_R", origin + new Vector3( 6.8f, 0f, -14.2f), origin + new Vector3( 6.8f, 0f, -4.2f), m.t9CarvedRail, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T9_FgRearRail_L", origin + new Vector3(-8.4f, 0f, -14.4f), origin + new Vector3(-3.0f, 0f, -14.4f), m.t9CarvedRail, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T9_FgRearRail_R", origin + new Vector3( 3.0f, 0f, -14.4f), origin + new Vector3( 8.4f, 0f, -14.4f), m.t9CarvedRail, useLOD: true);
            // V27 SUPREME 9TH-HEAVEN 360° CELESTIAL PANORAMA: ZERO earthly mountains towering above Changhe Gate!
            // 1) Grounded cloud-pedestal bedrock STRICTLY BELOW forecourt deck + sweeping descending T8 Vermilion Sky-Corridor plunging into golden sunset clouds!
            SpawnLanding(a, root.transform, "T9_RearArrivalDeck", origin + new Vector3(0f, -0.6f, -20.2f), 0f, new Vector3(1.25f, 1f, 1.05f), m.t9SummitFloor, 7.6f, 6.4f, lightweight: true);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffB, root.transform, "T9_ForecourtUnderCliff", origin + new Vector3(0f, -18.5f, -12.0f), new Vector3(0f, 180f, 0f), new Vector3(2.85f, 1.85f, 2.35f), m.t9SummitCliff, 0.18f), origin.y - 0.55f);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffA, root.transform, "T9_RearArrivalUnderCliff_L", origin + new Vector3(-13.5f, -18.0f, -18.5f), new Vector3(0f, 140f, 0f), new Vector3(2.05f, 1.75f, 2.05f), m.t9SummitCliff, 0.18f), origin.y - 0.45f);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffA, root.transform, "T9_RearArrivalUnderCliff_R", origin + new Vector3( 13.5f, -18.0f, -18.5f), new Vector3(0f, -140f, 0f), new Vector3(2.05f, 1.75f, 2.05f), m.t9SummitCliff, 0.18f), origin.y - 0.45f);
            // Distant descending T8 Vermilion Sky-Corridor continuation plunging straight down into golden cloud sea in PM_20!
            if (a.pfT8CorridorBay)
            {
                for (int bk = 0; bk < 4; bk++)
                {
                    var bay = Spawn(a.pfT8CorridorBay, root.transform, $"T9_RearVistaCorridor_{bk}", origin + new Vector3(0f, -5.2f - bk * 1.4f, -30.5f - bk * 10.5f), 0f, new Vector3(1.02f, 1.02f, 1.02f));
                    foreach (var r in bay.GetComponentsInChildren<Renderer>())
                    {
                        var arr = r.sharedMaterials;
                        for (int i = 0; i < arr.Length; i++)
                        {
                            string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                            arr[i] = (n.Contains("roof") || n.Contains("tile")) ? m.t8TurquoiseTile : (n.Contains("stone") || n.Contains("floor") ? m.t9DragonMarble : m.t8WeatheredLacquer);
                        }
                        r.sharedMaterials = arr;
                    }
                    foreach (var c in bay.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                    MarkStaticGI(bay, 0.15f);
                }
            }
            if (a.pfT8MidTower)
            {
                var rearPav = Spawn(a.pfT8MidTower, root.transform, "T9_RearVistaCelestialGate", origin + new Vector3(0f, -11.5f, -74.0f), 0f, Vector3.one * 1.15f);
                foreach (var c in rearPav.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                MarkStaticGI(rearPav, 0.15f);
            }
            // V27 Rear Celestial Court Horizon (PM_20 Look-Back): Colossal Heaven-Propping Sky Pillars (weathered dark imperial bronze!) + Floating Ancient Side Citadels emerging from golden sunset clouds!
            SpawnCelestialSkyPillarVista(root.transform, a, "T9_RearHeavenPillar_L", origin + new Vector3(-42f, -10f, -64f),  24f, Vector3.one * 1.28f, m.t9DragonMarble, m.lanternBronze);
            SpawnCelestialSkyPillarVista(root.transform, a, "T9_RearHeavenPillar_R", origin + new Vector3( 46f, -12f, -68f), -32f, Vector3.one * 1.32f, m.t9DragonMarble, m.lanternBronze);
            SpawnCelestialPalaceVista(root.transform, a, "T9_RearFloatingPalace_L", origin + new Vector3(-78f, -2f, -126f),  32f, 1.35f, m.t9DragonMarble, m.t9QueWall, m.t9QueGoldRoof, m.t9SummitCliff, m.t9SunsetCloud);
            SpawnCelestialPalaceVista(root.transform, a, "T9_RearFloatingPalace_R", origin + new Vector3( 82f,  0f, -132f), -36f, 1.38f, m.t9DragonMarble, m.t9QueWall, m.t9QueGoldRoof, m.t9SummitCliff, m.t9SunsetCloud);
            SpawnFloatingIslandVista(root.transform, a, "T9_RearFloatingIsle_L", origin + new Vector3(-28f, -16f, -88f), 15f, new Vector3(1.55f, 1.45f, 1.55f), m.t9DragonMarble, m.t9SummitCliff);
            SpawnFloatingIslandVista(root.transform, a, "T9_RearFloatingIsle_R", origin + new Vector3( 30f, -18f, -94f), -25f, new Vector3(1.65f, 1.50f, 1.65f), m.t9DragonMarble, m.t9SummitCliff);
            SpawnCelestialCloudSea(root.transform, origin + new Vector3(0f, -12f, -66f), m.t9SunsetCloud, m.cloudSea, 24, seaDrop: 24f, radius: 210f);
            SpawnPHRock(a.pfBoulder1, root.transform, "T9_MapleCliffCrag_L", origin + new Vector3(-8.4f, 0.2f, -6.8f), new Vector3(0f, 24f, 0f), new Vector3(1.65f, 2.20f, 1.75f), m.t9SummitCliff, 0.30f);
            SpawnPHRock(a.pfBoulder1, root.transform, "T9_FgRightRocks", origin + new Vector3(6.6f, -0.25f, -7.2f), new Vector3(0f, -35f, 0f), new Vector3(1.1f, 0.85f, 1.25f), m.t9SummitCliff, 0.35f);
            var t9Censer = Spawn(a.pfCenser, root.transform, "T9_FgRightCenser", origin + new Vector3(5.2f, 0f, -5.4f), -35f, Vector3.one * 1.42f);
            PlaceOnSurface(t9Censer, origin.y);
            // Sweeping backlit V18 Crimson Autumn Maple grounded solidly inside T9_MapleCliffCrag_L (EXACT T9.png!)
            GameObject t9MaplePf = a.pfV29T8StarMaple ? a.pfV29T8StarMaple : a.pfMapleOverhang;
            if (t9MaplePf)
                ApplyTreeMats(Spawn(t9MaplePf, root.transform, "T9_AutumnMaple_TopLeft", origin + new Vector3(-8.2f, 3.0f, -6.5f), 24f, new Vector3(1.12f, 1.04f, 1.12f)), m.t3AncientBark, m.t4CrimsonMaple);
            if (a.pfLeafCarpetV17)
            {
                ApplyAll(Spawn(a.pfLeafCarpetV17, root.transform, "T9_AutumnLeafCarpet_L", origin + new Vector3(-4.2f, 0.02f, -6.5f), 22f, Vector3.one * 1.05f), m.autumnLeaves);
                ApplyAll(Spawn(a.pfLeafCarpetV17, root.transform, "T9_AutumnLeafCarpet_R", origin + new Vector3( 4.0f, 0.02f, -7.8f), -35f, Vector3.one * 0.95f), m.autumnLeaves);
            }
            if (a.pfT9Huabiao)
            {
                PlaceOnSurface(Spawn(a.pfT9Huabiao, root.transform, "T9_Huabiao_L", origin + new Vector3(-7.6f, 0f, -11.0f), 0f, Vector3.one * 1.1f), origin.y);
                PlaceOnSurface(Spawn(a.pfT9Huabiao, root.transform, "T9_Huabiao_R", origin + new Vector3( 7.6f, 0f, -11.0f), 0f, Vector3.one * 1.1f), origin.y);
            }
            walk.Add(origin + new Vector3(0f, 0f, -10.0f));
            walk.Add(origin + new Vector3(0f, 0f, -1.5f));

            // 2. TWIN MONUMENTAL V24 300K GUARDIAN LIONS (Positive Scale, Facing Player Inward!) + V24 300K IMPERIAL 9-DRAGON DANBI RAMP!
            foreach (float sx in new[] { -6.0f, 6.0f })
            {
                string side = sx < 0 ? "L" : "R";
                var ped = Spawn(a.pfLionPedestal, root.transform, $"T9_LionPedestal_{side}", origin + new Vector3(sx, 0f, -0.3f), 0f, new Vector3(1.32f, 1.16f, 1.32f));
                ApplyAll(ped, m.t9DragonMarble); MarkStaticGI(ped, 0.7f);
                if (a.pfV24StoneLion && m.v24StoneLion != null)
                {
                    // V24 Lion faces local -X in Unity -> yaw -112 (Left) / -68 (Right) faces player approaching along +Z angled 22° inward!
                    float lionYaw = sx < 0 ? -112f : -68f;
                    var lion = Spawn(a.pfV24StoneLion, root.transform, $"T9_V24_HeroLion_{side}", origin + new Vector3(sx, 2.26f, -0.3f), lionYaw, Vector3.one * 0.94f);
                    ApplyAll(lion, m.v24StoneLion);
                    PlaceOnSurface(lion, origin.y + 2.24f);
                    MarkStaticGI(lion, 0.8f);
                }
                else
                {
                    var lion = Spawn(a.pfLion, root.transform, $"T9_HeroLion_{side}", origin + new Vector3(sx, 2.26f, -0.3f), sx < 0 ? 158f : -158f, Vector3.one * 1.62f);
                    ApplyAll(lion, m.t9LionStone); PlaceOnSurface(lion, origin.y + 2.24f); MarkStaticGI(lion, 0.8f);
                }
            }

            Vector3 queTerracePos = origin + new Vector3(0f, 4.32f, 8.64f);
            if (a.pfT9DragonRamp)
            {
                var ramp = Spawn(a.pfT9DragonRamp, root.transform, "T9_ImperialDragonRamp", origin, 0f, Vector3.one);
                ApplyAll(ramp, m.t9DragonMarble); MarkStaticGI(ramp, 0.9f);
                // Overlay V24 300K Sculpted 9-Dragon Imperial Danbi Relief Slab FLUSH down the exact 26.57° staircase centerline!
                if (a.pfV24DragonRamp && m.v24DragonRamp != null)
                {
                    var v24Ramp = Spawn(a.pfV24DragonRamp, root.transform, "T9_V24_ImperialDragonReliefSlab", origin + new Vector3(0f, 2.16f, 4.32f), 0f, new Vector3(1.06f, 0.94f, 0.94f));
                    // Rotate built-in 56.1° slab cleanly to exact 26.57° stair incline facing approaching player (-Z/+Y)!
                    v24Ramp.transform.rotation = Quaternion.AngleAxis(29.53f, Vector3.right) * Quaternion.Euler(0f, 180f, 0f);
                    var rb = GetBounds(v24Ramp);
                    Vector3 targetCenter = origin + new Vector3(0f, 2.18f, 4.32f);
                    v24Ramp.transform.position += (targetCenter - rb.center);
                    foreach (var c in v24Ramp.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                    ApplyAll(v24Ramp, m.v24DragonRamp);
                    MarkStaticGI(v24Ramp, 0.9f);
                }
                CreateBridgeRampCollider(root.transform, "T9_DragonRampCol", origin, queTerracePos, 10.6f);
                if (a.pfSlopedRailV11)
                {
                    ApplyAll(Spawn(a.pfSlopedRailV11, root.transform, "T9_StairRailL_0", origin + new Vector3(-5.25f, 0f, 0f), a.railFlipYaw, Vector3.one), m.t9CarvedRail);
                    ApplyAll(Spawn(a.pfSlopedRailV11, root.transform, "T9_StairRailL_1", origin + new Vector3(-5.25f, 2.16f, 4.32f), a.railFlipYaw, Vector3.one), m.t9CarvedRail);
                    ApplyAll(Spawn(a.pfSlopedRailV11, root.transform, "T9_StairRailR_0", origin + new Vector3( 5.25f, 0f, 0f), a.railFlipYaw, Vector3.one), m.t9CarvedRail);
                    ApplyAll(Spawn(a.pfSlopedRailV11, root.transform, "T9_StairRailR_1", origin + new Vector3( 5.25f, 2.16f, 4.32f), a.railFlipYaw, Vector3.one), m.t9CarvedRail);
                }
                walk.Add(origin + new Vector3(0f, 2.16f, 4.32f));
                walk.Add(queTerracePos);
            }

            // 3. GRAND 30m x 30m BOSS ARENA SUMMIT TERRACE + ANTIQUE-GOLD TWIN QUE TOWERS & LINK GATE!
            for (int gx = -1; gx <= 1; gx++)
                for (int gz = 0; gz <= 2; gz++)
                    SpawnLanding(a, root.transform, $"T9_SummitArena_{gx}_{gz}", queTerracePos + new Vector3(gx * 10.0f, 0f, gz * 10.0f), 0f, new Vector3(1.75f, 1f, 1.75f), m.t9SummitFloor, 10.8f, 10.8f, lightweight: true);

            PlaceAshlarWall(a, root.transform, "T9_TerraceWall_L", queTerracePos + new Vector3(-11.0f, 0f, 0.2f), 90f, 1.1f, m.t9DragonMarble);
            PlaceAshlarWall(a, root.transform, "T9_TerraceWall_R", queTerracePos + new Vector3( 11.0f, 0f, 0.2f), 90f, 1.1f, m.t9DragonMarble);
            PlaceFlatRailsV11(a, root.transform, "T9_TerraceRail_L", queTerracePos + new Vector3(-13.8f, 0f, 0.2f), queTerracePos + new Vector3(-5.3f, 0f, 0.2f), m.t9CarvedRail, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T9_TerraceRail_R", queTerracePos + new Vector3(  5.3f, 0f, 0.2f), queTerracePos + new Vector3(13.8f, 0f, 0.2f), m.t9CarvedRail, useLOD: true);

            void StyleT9Que(GameObject go)
            {
                if (!go) return;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        if (n.Contains("rooftile") || n.Contains("roof")) arr[i] = m.t9QueGoldRoof;
                        else if (n.Contains("redwood")) arr[i] = m.t9QueWall;
                    }
                    r.sharedMaterials = arr;
                }
                MarkStaticGI(go, 0.8f);
            }

            Vector3 queLine = queTerracePos + new Vector3(0f, 0f, 5.2f);
            if (a.pfT9QueTower)
            {
                StyleT9Que(Spawn(a.pfT9QueTower, root.transform, "T9_ChangheQueTower_L", queLine + new Vector3(-8.85f, 0f, 0f), 0f, new Vector3(1.08f, 1.12f, 1.08f)));
                StyleT9Que(Spawn(a.pfT9QueTower, root.transform, "T9_ChangheQueTower_R", queLine + new Vector3( 8.85f, 0f, 0f), 0f, new Vector3(1.08f, 1.12f, 1.08f)));
            }
            if (a.pfT9QueLinkGate)
                StyleT9Que(Spawn(a.pfT9QueLinkGate, root.transform, "T9_ChangheQueLinkGate", queLine, 0f, new Vector3(1.06f, 1.08f, 1.06f)));
            // V19 Sculpted Monumental Imperial Gateway Threshold (1:1 T9_QueThreshold.png!) grounding the Link Gate entrance!
            if (a.pfV19QueThreshold)
            {
                var qTh = Spawn(a.pfV19QueThreshold, root.transform, "T9_QueThresholdStep", queLine + new Vector3(0f, -0.02f, -1.0f), 0f, new Vector3(1.18f, 0.95f, 1.05f));
                ApplyAll(qTh, m.t9DragonMarble); MarkStaticGI(qTh, 0.8f);
            }

            // Warm ceremonial lotus lamps ONLY (NO fake wide orange flood lights that turn grey stone yellow!)
            if (a.pfT9LotusLamp)
            {
                PlaceOnSurface(Spawn(a.pfT9LotusLamp, root.transform, "T9_LotusLamp_L", queLine + new Vector3(-4.2f, 0f, -2.5f), 0f, Vector3.one * 1.15f), queTerracePos.y);
                PlaceOnSurface(Spawn(a.pfT9LotusLamp, root.transform, "T9_LotusLamp_R", queLine + new Vector3( 4.2f, 0f, -2.5f), 0f, Vector3.one * 1.15f), queTerracePos.y);
            }
            walk.Add(queLine);
            walk.Add(queTerracePos + new Vector3(0f, 0f, 18.0f));
            walk.Add(queTerracePos + new Vector3(0f, 0f, 27.0f));

            // Full Boss Arena perimeter carved marble balustrades + V25 Anti-Fall Arena Perimeter Guardrails!
            PlaceFlatRailsV11(a, root.transform, "T9_ArenaRail_RearL", queTerracePos + new Vector3(-14.6f, 0f, 29.8f), queTerracePos + new Vector3(-3.6f, 0f, 29.8f), m.t9CarvedRail, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T9_ArenaRail_RearR", queTerracePos + new Vector3(  3.6f, 0f, 29.8f), queTerracePos + new Vector3(14.6f, 0f, 29.8f), m.t9CarvedRail, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T9_ArenaRail_SideL", queTerracePos + new Vector3(-14.6f, 0f, 0.5f),  queTerracePos + new Vector3(-14.6f, 0f, 29.8f), m.t9CarvedRail, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T9_ArenaRail_SideR", queTerracePos + new Vector3( 14.6f, 0f, 0.5f),  queTerracePos + new Vector3( 14.6f, 0f, 29.8f), m.t9CarvedRail, useLOD: true);
            AddGentleCliffGuardrail(root.transform, "T9_ArenaGuard_L", queTerracePos + new Vector3(-14.8f, 0f, 0f), queTerracePos + new Vector3(-14.8f, 0f, 30.2f), 2.8f);
            AddGentleCliffGuardrail(root.transform, "T9_ArenaGuard_R", queTerracePos + new Vector3( 14.8f, 0f, 0f), queTerracePos + new Vector3( 14.8f, 0f, 30.2f), 2.8f);
            AddGentleCliffGuardrail(root.transform, "T9_ArenaGuard_Back", queTerracePos + new Vector3(-14.8f, 0f, 30.2f), queTerracePos + new Vector3(14.8f, 0f, 30.2f), 2.8f);
            if (a.pfT9LotusLamp)
            {
                PlaceOnSurface(Spawn(a.pfT9LotusLamp, root.transform, "T9_OverlookLamp_L", queTerracePos + new Vector3(-3.8f, 0f, 29.2f), 0f, Vector3.one * 1.25f), queTerracePos.y);
                PlaceOnSurface(Spawn(a.pfT9LotusLamp, root.transform, "T9_OverlookLamp_R", queTerracePos + new Vector3( 3.8f, 0f, 29.2f), 0f, Vector3.one * 1.25f), queTerracePos.y);
            }

            // V27 SUPREME 9TH-HEAVEN FRONT VISTA: Monumental Floating Lingxiao Imperial Mega-Palace crowning the sunset cloud sea straight beyond Changhe Twin Que + Twin Colossal Weathered-Bronze Heaven Pillars!
            SpawnCelestialPalaceVista(root.transform, a, "T9_DistantLingxiaoMegaPalace", queTerracePos + new Vector3(0f, -14f, 158f), 180f, 1.85f, m.t9DragonMarble, m.t9QueWall, m.t9QueGoldRoof, m.t9SummitCliff, m.t9SunsetCloud);
            SpawnCelestialSkyPillarVista(root.transform, a, "T9_FrontHeavenPillar_L", queTerracePos + new Vector3(-54f, -6f, 88f),  18f, Vector3.one * 1.36f, m.t9DragonMarble, m.lanternBronze);
            SpawnCelestialSkyPillarVista(root.transform, a, "T9_FrontHeavenPillar_R", queTerracePos + new Vector3( 56f, -4f, 92f), -22f, Vector3.one * 1.38f, m.t9DragonMarble, m.lanternBronze);
            SpawnCelestialPalaceVista(root.transform, a, "T9_FrontSideCitadel_L", queTerracePos + new Vector3(-106f, 2f, 168f),  155f, 1.35f, m.t9DragonMarble, m.t9QueWall, m.t9QueGoldRoof, m.t9SummitCliff, m.t9SunsetCloud);
            SpawnCelestialPalaceVista(root.transform, a, "T9_FrontSideCitadel_R", queTerracePos + new Vector3( 108f, 4f, 172f), -152f, 1.38f, m.t9DragonMarble, m.t9QueWall, m.t9QueGoldRoof, m.t9SummitCliff, m.t9SunsetCloud);
            // Keep left cliff strictly BELOW forecourt slab as solid cloud-pedestal bedrock (NEVER rising above the 9th Heaven Twin Que!)
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffB, root.transform, "T9_LeftSummitCliff", origin + new Vector3(-16.5f, -16.5f, 8.0f), new Vector3(0f, 32f, 0f), new Vector3(1.35f, 1.35f, 1.45f), m.t9SummitCliff, 0.25f), origin.y - 0.45f);
            SpawnCelestialCloudSea(root.transform, queTerracePos + new Vector3(0f, -10f, 48f), m.t9SunsetCloud, m.cloudSea, 24, seaDrop: 26f, radius: 220f);
            probes.Add(AddTierProbe(root.transform, "Probe_T9_ChangheGate", queTerracePos + new Vector3(0f, 6f, 8f), new Vector3(105f, 60f, 105f)));

            // 4/4 LOCKED Session A WorldAnchors for T9 (NH_Z9_ChangheGate)
            PlaceAnchor(anchorParent, "T9_A01_HuabiaoRoad", "NH_Z9_ChangheGate", origin + new Vector3(0f, 0f, -9.5f), "华表金顶御道");
            PlaceAnchor(anchorParent, "T9_A02_GoldenLions", "NH_Z9_ChangheGate", origin + new Vector3(0f, 0f, -1.5f), "双阙前石狮高阶");
            PlaceAnchor(anchorParent, "T9_A03_TwinQueArena", "NH_Z9_ChangheGate", queTerracePos + new Vector3(0f, 0f, 17.0f), "金顶双阙大圆战台-巨灵神Boss");
            PlaceAnchor(anchorParent, "T9_A04_SouthGateOverlook", "NH_Z9_ChangheGate", queTerracePos + new Vector3(0f, 0f, 27.0f), "推开双阙遥望南天门崖台");

            walkByTier["T9"] = walk;
            int idx = profiles.Count;
            profiles.Add(new NineHeavenURPRealmController.TierURPProfile
            {
                tierId = "NH_Z9_ChangheGate", minAltitudeY = 900f, maxAltitudeY = 1050f, tierRoot = root,
                skyboxMat = m.skyT9Sunset,
                // TRUE REAL-WORLD SUNSET PHYSICS (EXACT T9.png!): Low apricot-gold sun raking from LEFT HORIZON (20° pitch, 64° yaw) + COOL CLEAR BLUE SKY SHADOWS (ZERO "护眼模式" yellow wash!)
                keySunColor = new Color(1.00f, 0.88f, 0.70f), keySunIntensity = 4.25f, keyShadowStrength = 0.74f, keySunEuler = new Vector3(20f, 64f, 0f),
                ambientSky = new Color(0.56f, 0.72f, 0.96f), ambientEquator = new Color(0.52f, 0.58f, 0.68f), ambientGround = new Color(0.28f, 0.31f, 0.38f),
                subtractiveShadow = new Color(0.38f, 0.46f, 0.62f),
                fogColor = new Color(0.78f, 0.83f, 0.90f), fogDensity = 0.00034f,
                postExposure = 0.22f, contrast = 12f, saturation = 6f, bloomIntensity = 0.32f, bloomThreshold = 1.15f, vignetteIntensity = 0.14f,
                whiteBalanceTemp = 0f,
                aerialColor = new Color(0.70f, 0.78f, 0.90f), aerialWarmColor = new Color(0.98f, 0.90f, 0.80f),
                aerialStart = 48f, aerialRange = 235f, aerialMax = 0.48f, heightFogColor = new Color(0.84f, 0.87f, 0.93f), heightFogMax = 0.58f, heightFogDensity = 0.0056f
            });

            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T9_Main.png", pos = origin + new Vector3(0.0f, 2.35f, -10.8f), lookAt = origin + new Vector3(0.8f, 7.6f, 15.0f), fov = 58f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T9_Closeup_LionRampQue.png", pos = origin + new Vector3(-2.6f, 3.2f, -4.8f), lookAt = queLine + new Vector3(1.5f, 4.2f, -2.0f), fov = 50f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T9_BossArena_SouthGate.png", pos = queTerracePos + new Vector3(0f, 3.4f, 10.5f), lookAt = queTerracePos + new Vector3(0f, 5.2f, 46.0f), fov = 60f });
            AttachLivingEnv(root, NineHeavenLivingEnvironment.RealmEcologyKind.T9_ChangheSummit);
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_V25_T9_LookBack_DragonRamp.png", pos = queTerracePos + new Vector3(2.4f, 3.2f, 1.8f), lookAt = origin + new Vector3(0f, 1.8f, -1.5f), fov = 56f });
        }
    }
}
