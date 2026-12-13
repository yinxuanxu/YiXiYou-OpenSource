using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zaomeng.Realms;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// Stage 1 of V18 URP 14 Master Builder (Pass 2 Cinema Polish):
    /// - New T3 · 建木古林 (NH_Z3_JianmuForest, 185m, Concept T7.png + J2/J3)
    /// - T4 · 炎火危崖 (NH_Z4_FlameBeacon, 305m, Concept T4.png + J3/J4)
    /// </summary>
    public static partial class BuildNineHeavenV6_T3_to_T9_URP
    {
        // =========================================================================
        // NEW T3 · 建木古林 (NH_Z3_JianmuForest · 185m · Exact T7.png + J2/J3!)
        // =========================================================================
        static void BuildNewT3_JianmuForest(
            Vector3 origin, V18Assets a, V18Mats m, Transform anchorParent,
            Dictionary<string, List<Vector3>> walkByTier,
            List<CamShot> shots,
            List<NineHeavenURPRealmController.TierURPProfile> profiles,
            List<ReflectionProbe> probes)
        {
            var root = new GameObject("TierRoot_NewT3_JianmuForest");
            root.transform.position = origin;
            var walk = new List<Vector3>();

            // 1. Seamless Sun-Dappled Mossy Flagstone Courtyard (clean Landing_6x6m dressed in 4K POM flagstones -> ZERO tile seam grooves & saves 700k tris!)
            SpawnLanding(a, root.transform, "T3_ForeTile_MainL", origin + new Vector3(-3.6f, 0f, -9.8f), 0f, new Vector3(1.45f, 1f, 1.65f), m.t3MossFloor, 9.0f, 10.2f, lightweight: true);
            SpawnLanding(a, root.transform, "T3_ForeTile_MainR", origin + new Vector3( 3.6f, 0f, -9.8f), 0f, new Vector3(1.45f, 1f, 1.65f), m.t3MossFloor, 9.0f, 10.2f, lightweight: true);
            SpawnLanding(a, root.transform, "T3_J2_EntryTile", origin + new Vector3(0f, 0f, -16.8f), 0f, new Vector3(1.85f, 1f, 1.25f), m.t3MossFloor, 11.4f, 7.6f, lightweight: true);

            if (a.pfGate1)
            {
                var j2Gate = Spawn(a.pfGate1, root.transform, "T3_J2_ArrivalGate", origin + new Vector3(0f, 0f, -15.5f), 0f, new Vector3(1.08f, 1.05f, 1.08f));
                ApplyAll(j2Gate, m.t3MossWall); PlaceOnSurface(j2Gate, origin.y - 0.1f);
            }
            PlaceFlatRailsV11(a, root.transform, "T3_J2_Rail_R", origin + new Vector3(4.8f, 0f, -15.0f), origin + new Vector3(4.8f, 0f, -5.8f), m.t3MossRail);
            walk.Add(origin + new Vector3(0f, 0f, -12.0f));
            walk.Add(origin + new Vector3(0f, 0f, -8.0f));
            walk.Add(origin + new Vector3(0f, 0f, -1.0f));

            // Foreground mossy boulders + V21 Authentic Tang/Song Carved Mossy Stone Lantern cleanly perched OUTSIDE left stair curb (1:1 T7.png — ZERO walkway blockage!)
            SpawnPHRock(a.pfBoulder1, root.transform, "T3_FgBoulder_L", origin + new Vector3(-4.15f, -0.18f, -4.05f), new Vector3(0f, 28f, 0f), new Vector3(0.95f, 0.80f, 0.98f), m.t3MossCliff, 0.4f);
            SpawnPHRock(a.pfBoulder1, root.transform, "T3_FgRootCliffRock_L", origin + new Vector3(-4.65f, 0.25f, -0.45f), new Vector3(0f, 64f, 0f), new Vector3(1.18f, 0.96f, 1.32f), m.t3MossCliff, 0.4f);
            SpawnPHRock(a.pfBoulder1, root.transform, "T3_FgBoulder_R", origin + new Vector3(4.95f, -0.25f, -6.0f), new Vector3(0f, -42f, 0f), new Vector3(0.88f, 0.65f, 0.88f), m.t3MossCliff, 0.4f);
            void StyleTangLantern(GameObject go)
            {
                if (!go) return;
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        arr[i] = n.Contains("glow") ? m.warmLanternCore : (n.Contains("vine") || n.Contains("ivy") || n.Contains("bark") ? m.t3AncientBark : m.t3MossStair);
                    }
                    r.sharedMaterials = arr;
                }
                MarkStaticGI(go, 0.65f);
            }
            var fgLantern = Spawn(a.pfV24TangLantern ?? a.pfV21TangStoneLantern ?? a.pfV19VineLanternPost ?? a.pfLantern, root.transform, "T3_FgTangStoneLantern_L", origin + new Vector3(-3.85f, 0.65f, -3.95f), 22f, Vector3.one * (a.pfV24TangLantern ? 0.88f : 0.96f));
            if (a.pfV24TangLantern && m.v24TangLantern != null)
            {
                ApplyAll(fgLantern, m.v24TangLantern);
                MarkStaticGI(fgLantern, 0.65f);
                PlaceOnSurface(fgLantern, origin.y + 0.56f);
                // Glowing warm amber paper-screen candle core seated cleanly inside the hollow 6-window Tang firebox!
                var lb = GetBounds(fgLantern);
                var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                UnityEngine.Object.DestroyImmediate(core.GetComponent<Collider>());
                core.name = "T3_V24_TangLantern_CandleCore";
                core.transform.SetParent(fgLantern.transform, true);
                core.transform.position = new Vector3(lb.center.x, lb.min.y + lb.size.y * 0.64f, lb.center.z);
                core.transform.localScale = Vector3.one * 0.24f;
                core.GetComponent<MeshRenderer>().sharedMaterial = m.warmLanternCore;
            }
            else
            {
                StyleTangLantern(fgLantern); PlaceOnSurface(fgLantern, origin.y + 0.56f);
            }
            // Subtle warm inner paper-screen candle light (kept strictly tiny so mossy grey carved stone roof stays natural cool granite!)
            SpawnPointGlow(root.transform, "T3_FgLanternWarmGlow", origin + new Vector3(-3.85f, 1.92f, -3.95f), new Color(1.0f, 0.78f, 0.44f), 0.95f, 2.2f);

            static void DisableShadowCasting(GameObject go)
            {
                if (!go) return;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Sunlit golden-brown fallen forest leaves scattered naturally across foreground stone courtyard & bottom steps (EXACT T7.png!)
            if (a.pfLeafCarpetV17)
            {
                var lc1 = Spawn(a.pfLeafCarpetV17, root.transform, "T3_SunlitLeafLitter_L", origin + new Vector3(-2.1f, 0.02f, -3.8f), 14f, Vector3.one * 1.05f); ApplyAll(lc1, m.autumnLeaves); DisableShadowCasting(lc1);
                var lc2 = Spawn(a.pfLeafCarpetV17, root.transform, "T3_SunlitLeafLitter_M", origin + new Vector3(-0.2f, 0.02f, -5.0f), 62f, Vector3.one * 0.96f); ApplyAll(lc2, m.autumnLeaves); DisableShadowCasting(lc2);
                var lc3 = Spawn(a.pfLeafCarpetV17, root.transform, "T3_SunlitLeafLitter_R", origin + new Vector3( 2.4f, 0.02f, -4.8f), -38f, Vector3.one * 0.92f); ApplyAll(lc3, m.autumnLeaves); DisableShadowCasting(lc3);
            }

            // V22 ZONE 1 & 4: LUSH FOREST ECOLOGY SET-DRESSING (V31 60+ FPS perf: secondary understory/background foliage receives hero Jianmu shadows without duplicating 4096 alpha-cutout shadow casters!)
            void SpawnLushShrub(string nm, Vector3 p, float yaw, float sc)
            {
                if (!a.pfV22LushShrub) return;
                var g = Spawn(a.pfV22LushShrub, root.transform, nm, p, yaw, Vector3.one * sc);
                ApplyTreeMats(g, m.t3AncientBark, m.t3LushShrubLeaves);
                DisableShadowCasting(g);
            }
            void SpawnFernPatch(string nm, Vector3 p, float yaw, float sc)
            {
                if (!a.pfV22FernPatch) return;
                var g = Spawn(a.pfV22FernPatch, root.transform, nm, p, yaw, Vector3.one * sc);
                ApplyAll(g, m.t3LushFernMat);
                DisableShadowCasting(g);
            }
            void SpawnLeafyVine(string nm, Vector3 p, float yaw, Vector3 sc)
            {
                if (!a.pfV22HangingLeafyVine) return;
                var g = Spawn(a.pfV22HangingLeafyVine, root.transform, nm, p, yaw, sc);
                ApplyTreeMats(g, m.t3AncientBark, m.t3LushShrubLeaves);
                DisableShadowCasting(g);
            }
            void SpawnHillTree(string nm, Vector3 p, float yaw, float sc)
            {
                if (!a.pfV22HillsideTree) return;
                var g = Spawn(a.pfV22HillsideTree, root.transform, nm, p, yaw, Vector3.one * sc);
                ApplyTreeMats(g, m.t3AncientBark, m.t3LushShrubLeaves);
                DisableShadowCasting(g);
            }

            // Left foreground lantern rockery, banyan buttress root hollows & left stair flank (lush emerald woodland understory!)
            SpawnLushShrub("T3_EcoShrub_LanternBack",  origin + new Vector3(-4.15f, 0.55f, -2.65f),  24f, 0.96f);
            SpawnLushShrub("T3_EcoShrub_LanternFront", origin + new Vector3(-3.35f, 0.15f, -4.85f), -48f, 0.72f);
            SpawnLushShrub("T3_EcoShrub_RootEdgeL",    origin + new Vector3(-3.85f, 0.45f, -0.55f),  65f, 0.85f);
            SpawnLushShrub("T3_EcoShrub_RootUpperL",   origin + new Vector3(-4.45f, 1.85f,  2.10f), -22f, 1.05f);
            SpawnFernPatch("T3_EcoFern_LanternBase1",  origin + new Vector3(-3.05f, 0.04f, -3.45f),  18f, 1.08f);
            SpawnFernPatch("T3_EcoFern_LanternBase2",  origin + new Vector3(-3.65f, 0.45f, -2.95f),  82f, 1.15f);
            SpawnFernPatch("T3_EcoFern_StairLeft1",    origin + new Vector3(-3.55f, 0.12f, -1.55f), -35f, 1.12f);
            SpawnFernPatch("T3_EcoFern_StairLeft2",    origin + new Vector3(-3.75f, 0.72f,  0.45f),  48f, 1.05f);
            SpawnFernPatch("T3_EcoFern_FgLeftCurb",    origin + new Vector3(-2.65f, 0.02f, -5.25f), 110f, 0.88f);

            // Bottom-right chasm rim mossy boulders + lush sunlit shrubs & ferns poking up over the cliff drop-off (EXACT T7.png bottom-right!)
            SpawnPHRock(a.pfBoulder1, root.transform, "T3_ChasmRimBoulder_FgR1", origin + new Vector3(4.65f, -0.35f, -4.55f), new Vector3(0f, -28f, 0f), new Vector3(1.12f, 0.82f, 1.15f), m.t3MossCliff, 0.4f);
            SpawnPHRock(a.pfBoulder1, root.transform, "T3_ChasmRimBoulder_FgR2", origin + new Vector3(3.45f, -0.68f, -1.85f), new Vector3(0f,  42f, 0f), new Vector3(0.95f, 0.72f, 1.02f), m.t3MossCliff, 0.4f);
            SpawnLushShrub("T3_EcoShrub_ChasmRim1",    origin + new Vector3(3.25f, -0.35f, -1.65f),  35f, 1.08f);
            SpawnLushShrub("T3_EcoShrub_ChasmRim2",    origin + new Vector3(4.45f, -0.18f, -3.15f), -62f, 1.12f);
            SpawnLushShrub("T3_EcoShrub_ChasmRim3",    origin + new Vector3(5.25f, -0.25f, -5.25f),  14f, 0.96f);
            SpawnLushShrub("T3_EcoShrub_ChasmRim4",    origin + new Vector3(2.35f, -0.58f, -0.15f), 115f, 0.94f);
            SpawnFernPatch("T3_EcoFern_ChasmRim1",     origin + new Vector3(3.35f,  0.02f, -4.10f), -42f, 1.05f);
            SpawnFernPatch("T3_EcoFern_ChasmRim2",     origin + new Vector3(2.85f,  0.02f, -2.55f),  64f, 0.96f);
            SpawnFernPatch("T3_EcoFern_ChasmRim3",     origin + new Vector3(4.15f,  0.05f, -5.65f), 140f, 1.08f);

            if (a.pfFern3D && a.pfGrass3D && a.pfShrub3D)
            {
                ApplyAll(Spawn(a.pfFern3D,  root.transform, "T3_FgFern_L1",  origin + new Vector3(-2.75f, 0.02f, -2.5f),  42f, Vector3.one * 0.95f), m.t3PhFern);
                ApplyAll(Spawn(a.pfFern3D,  root.transform, "T3_FgFern_L2",  origin + new Vector3(-3.55f, 0.04f, -5.2f),  84f, Vector3.one * 0.90f), m.t3PhFern);
                ApplyAll(Spawn(a.pfFern3D,  root.transform, "T3_FgFern_R1",  origin + new Vector3( 3.25f, 0.02f, -4.4f), -56f, Vector3.one * 0.96f), m.t3PhFern);
                ApplyAll(Spawn(a.pfShrub3D, root.transform, "T3_FgShrub_L",  origin + new Vector3(-4.2f,  0.08f, -1.8f),  32f, Vector3.one * 0.85f), m.t3PhShrub);
                ApplyAll(Spawn(a.pfShrub3D, root.transform, "T3_FgShrub_R",  origin + new Vector3( 3.8f,  0.05f, -2.8f), -72f, Vector3.one * 0.88f), m.t3PhShrub);
                ApplyAll(Spawn(a.pfGrass3D, root.transform, "T3_FgGrass_L1", origin + new Vector3(-2.6f,  0.02f, -4.8f),  15f, Vector3.one * 0.86f), m.t3PhGrass);
                ApplyAll(Spawn(a.pfGrass3D, root.transform, "T3_FgGrass_L2", origin + new Vector3(-3.1f,  0.02f, -1.1f),  75f, Vector3.one * 0.82f), m.t3PhGrass);
                ApplyAll(Spawn(a.pfGrass3D, root.transform, "T3_FgGrass_R1", origin + new Vector3( 2.85f, 0.02f, -5.4f), -25f, Vector3.one * 0.88f), m.t3PhGrass);
                ApplyAll(Spawn(a.pfGrass3D, root.transform, "T3_FgGrass_R2", origin + new Vector3( 2.35f, 0.02f, -1.4f),  48f, Vector3.one * 0.84f), m.t3PhGrass);
            }

            // 2. Foreground broad V7 chipped granite steps ascending +2.16m onto Root Bridge Entry Terrace + MONUMENTAL 1.28x Sunlit Stone Bridgehead Pier & Carved Parapet (EXACT T7.png 3x zoom!)
            Vector3 bridgeHeadPos = BuildV7StairRun(root.transform, "T3_ApproachStair", origin + new Vector3(-1.2f, 0f, -0.4f), 0f, 1, a, m.t3MossStair, m.t3MossRail, m.t3MossWall, false, false, walk, true, m.t3PhGrass, m.t3PhFern);
            SpawnLanding(a, root.transform, "T3_BridgeEntryTerrace", bridgeHeadPos, 0f, new Vector3(1.16f, 1f, 1.04f), m.t3MossFloor, 7.0f, 6.4f, lightweight: true);
            // Solid ashlar stone bridgehead pier seated FLUSH directly beneath the monumental front-right carved parapet!
            SpawnLanding(a, root.transform, "T3_BridgeheadPierCap_R", bridgeHeadPos + new Vector3(3.15f, -0.02f, 0.22f), 22f, new Vector3(0.36f, 1f, 0.34f), m.t3MossFloor, 2.2f, 2.1f, lightweight: true);
            PlaceAshlarWall(a, root.transform, "T3_BridgeheadPierWall_Front", bridgeHeadPos + new Vector3(3.15f, 0f, 0.24f), 112f, 0.56f, m.t3MossWall);
            PlaceAshlarWall(a, root.transform, "T3_EntryWall_R", bridgeHeadPos + new Vector3(3.45f, 0f, 3.05f), 0f, 0.92f, m.t3MossWall);
            // 1.26x Monumental carved lotus parapet: left pillar sits DIRECTLY atop the top end of the right stair curb -> seamless stair-curb -> pier -> root-bridge guard line (EXACT T7.png!)
            PlaceFlatRailsV11(a, root.transform, "T3_EntryRail_FrontCorner", bridgeHeadPos + new Vector3(2.26f, 0f, -0.14f), bridgeHeadPos + new Vector3(4.06f, 0f, 0.58f), m.t3MossRail);
            var fcRail = root.transform.Find("T3_EntryRail_FrontCorner");
            if (fcRail) fcRail.localScale = new Vector3(1.06f, 1.24f, 1.18f);
            // Dedicated soft warm morning sun graze illuminating the carved bridgehead pier & parapet cleanly against misty valley!
            SpawnPointGlow(root.transform, "T3_BridgeheadPierSunGraze", bridgeHeadPos + new Vector3(1.8f, 1.45f, -1.85f), new Color(1.00f, 0.96f, 0.86f), 8.5f, 6.8f);
            // Cloak right retaining-wall cut edge visible on far right of PM_11 with mossy granite crag + woodland foliage seam dressing!
            SpawnPHRock(a.pfBoulder1, root.transform, "T3_RightEdgeSeamRock_1", bridgeHeadPos + new Vector3(4.65f, -0.85f, 2.85f), new Vector3(8f, -42f, -6f), new Vector3(1.45f, 1.35f, 1.65f), m.t3MossCliff, 0.35f);
            SpawnPHRock(a.pfBoulder1, root.transform, "T3_RightEdgeSeamRock_2", bridgeHeadPos + new Vector3(5.65f, -0.95f, 4.10f), new Vector3(-6f, 38f, 8f), new Vector3(1.55f, 1.45f, 1.55f), m.t3MossCliff, 0.35f);
            SpawnLushShrub("T3_RightEdgeSeamShrub", bridgeHeadPos + new Vector3(4.35f, 0.15f, 2.55f), -48f, 1.12f);
            // Lush green shrub & ferns tucked right into the nook between the right stair cheek and stone bridgehead pier (EXACT T7.png 3x zoom!)
            SpawnLushShrub("T3_EcoShrub_PierNook", origin + new Vector3(2.05f, 0.05f, 2.85f), -32f, 0.72f);
            SpawnFernPatch("T3_EcoFern_PierBase",  origin + new Vector3(2.25f, 0.04f, 2.05f),  44f, 0.95f);
            walk.Add(bridgeHeadPos + new Vector3(0f, 0f, 2.65f));

            // 3. V21 TRUE SCULPTURAL MILLENNIUM BANYAN-JIANMU + Mossy Granite Root-Cradle Boulder gripped directly inside the cascading buttress roots!
            SpawnPHRock(a.pfBoulder1, root.transform, "T3_RootCradleBoulder_L", origin + new Vector3(-5.65f, 0.45f, 1.35f), new Vector3(0f, 38f, 0f), new Vector3(1.55f, 1.25f, 1.55f), m.t3MossCliff, 0.4f);
            if (a.pfV21HeroJianmuL)
            {
                var heroTree1 = Spawn(a.pfV21HeroJianmuL, root.transform, "T3_V21_HeroJianmuTree_L", origin + new Vector3(-6.35f, 2.15f, 1.55f), 0f, new Vector3(1.04f, 1.04f, 1.04f));
                ApplyTreeMats(heroTree1, m.t3AncientBark, m.t3JianmuLeaves);
                MarkStaticGI(heroTree1, 0.65f);
            }
            else if (a.pfV20HeroJianmuTree)
            {
                var heroTree1 = Spawn(a.pfV20HeroJianmuTree, root.transform, "T3_V20_HeroJianmuTree_L", origin + new Vector3(-7.7f, -0.35f, 3.2f), -150f, new Vector3(0.98f, 1.02f, 0.98f));
                ApplyTreeMats(heroTree1, m.t3AncientBark, m.t3JianmuLeaves);
                MarkStaticGI(heroTree1, 0.65f);
            }
            SpawnPHRock(a.pfSolidCliffA, root.transform, "T3_LeftTreeCliff_Core", origin + new Vector3(-11.8f, -3.8f, 2.5f), new Vector3(0f, 22f, 0f), new Vector3(1.25f, 1.18f, 1.35f), m.t3MossCliff, 0.3f);
            SpawnPHRock(a.pfRockFace1, root.transform, "T3_LeftTreeCliff_PH", origin + new Vector3(-8.4f, 0.4f, 1.6f), new Vector3(0f, 74f, 0f), new Vector3(1.35f, 1.50f, 1.25f), m.t3MossCliff, 0.4f);

            // Natural sunlit-flagstone bounce illuminating camera-facing sculpted banyan trunk ridges & deep hollows cleanly after OptiX GI bake!
            SpawnPointGlow(root.transform, "T3_TrunkSunBounceFill", origin + new Vector3(-2.4f, 4.4f, -3.2f), new Color(1.00f, 0.96f, 0.88f), 18.0f, 14.5f);
            // Soft dappled forest sky-bounce + Volumetric Sunlit Canopy God-Rays piercing Jianmu boughs (EXACT J2 & T7.png! ZERO lantern blocking bridge mouth!)
            SpawnPointGlow(root.transform, "T3_CanopyDappledBounce", bridgeHeadPos + new Vector3(4.5f, 4.2f, 1.8f), new Color(0.96f, 0.97f, 0.92f), 16.0f, 22f);
            SpawnGodRayShaft(root.transform, "T3_CanopyGodRay_1", origin + new Vector3(-1.4f, 7.2f, 2.6f), new Vector3(0f, 18f, -32f), new Vector2(4.8f, 15.0f), m.godRayWarm);
            SpawnGodRayShaft(root.transform, "T3_CanopyGodRay_2", origin + new Vector3(3.8f, 8.0f, 7.2f), new Vector3(0f, 22f, -30f), new Vector2(5.6f, 16.5f), m.godRayWarm);

            // 4. V21 SCULPTED 36-STRAND INTERWOVEN LIVING-ROOT ARCH BRIDGE + 32 HANGING AERIAL ROOT TENDRILS (right root curb meets bridgehead parapet right post FLUSH at (3.85, 0.72)!)
            float brYaw = 68f;
            Quaternion brRot = Quaternion.Euler(0f, brYaw, 0f);
            Vector3 brStart = bridgeHeadPos + new Vector3(3.25f, -0.01f, 2.55f);
            Vector3 brMid = brStart + brRot * new Vector3(0f, 1.72f, 12.6f);
            Vector3 brEnd = brStart + brRot * new Vector3(0f, 0f, 25.2f);

            var bridgePf = a.pfV21WovenRootBridge ?? a.pfV20WovenRootBridge;
            if (bridgePf)
            {
                var rbr = Spawn(bridgePf, root.transform, "T3_V21_WovenRootBridge", brStart, brYaw, Vector3.one);
                foreach (var r in rbr.GetComponentsInChildren<Renderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        arr[i] = (n.Contains("stone") || n.Contains("deck") || n.Contains("flag")) ? m.t3MossStair : m.t3AncientBark;
                    }
                    r.sharedMaterials = arr;
                }
                MarkStaticGI(rbr, 0.75f);
            }
            else if (a.pfJianmuRootBridge)
            {
                var rbr = Spawn(a.pfJianmuRootBridge, root.transform, "T3_JianmuWovenRootBridge", brStart, brYaw, new Vector3(1.22f, 1.32f, 1.05f));
                ApplyTreeMats(rbr, m.t3AncientBark, m.t3JianmuLeaves);
                MarkStaticGI(rbr, 0.7f);
            }
            // V22 ZONE 3: Lush living epiphytes, woodland ferns & hanging leafy vine garlands clothing the outer flanks of the woven root bridge (ZERO clutter on stone walkway!)
            for (int s = 0; s < 6; s++)
            {
                float f = 0.16f + s * 0.135f;
                Vector3 sp = Vector3.Lerp(brStart, brEnd, f) + Vector3.up * (Mathf.Sin(f * Mathf.PI) * 1.58f - 0.34f) + brRot * new Vector3(s % 2 == 0 ? 2.18f : -2.18f, 0f, 0f);
                if (s % 2 == 0)
                    SpawnFernPatch($"T3_BridgeEpiphyteFern_{s}", sp, s * 58f, 0.72f);
                else
                    SpawnLushShrub($"T3_BridgeEpiphyteShrub_{s}", sp + Vector3.down * 0.15f, s * 64f, 0.54f);
            }
            // 4 lush draped hanging leafy vine curtains falling organically beneath the woven root arch + 2 trailing from left banyan arch!
            for (int vi = 0; vi < 4; vi++)
            {
                float f = 0.20f + vi * 0.20f;
                Vector3 vp = Vector3.Lerp(brStart, brEnd, f) + Vector3.up * (Mathf.Sin(f * Mathf.PI) * 1.55f - 0.55f) + brRot * new Vector3(vi % 2 == 0 ? 1.65f : -1.45f, 0f, 0f);
                SpawnLeafyVine($"T3_BridgeHangingVine_{vi}", vp, brYaw + (vi % 2 == 0 ? 12f : -18f), new Vector3(0.95f, 0.92f + (vi % 2) * 0.22f, 0.95f));
            }
            SpawnLeafyVine("T3_ArchHangingVine_1", origin + new Vector3(-1.4f, 9.5f, 3.2f), 22f, new Vector3(0.85f, 0.88f, 0.85f));
            SpawnLeafyVine("T3_ArchHangingVine_2", origin + new Vector3( 2.2f, 9.8f, 4.6f), -18f, new Vector3(0.92f, 0.80f, 0.92f));

            SpawnPHRock(a.pfBoulder1, root.transform, "T3_FarAbutmentMossRock", brEnd + new Vector3(0.2f, -2.1f, -0.6f), new Vector3(0f, -24f, 0f), new Vector3(2.65f, 2.55f, 2.55f), m.t3MossCliff, 0.35f);
            SpawnPHRock(a.pfSolidCliffA, root.transform, "T3_FarAbutmentCliffCap", brEnd + new Vector3(1.2f, -15.6f, 1.8f), new Vector3(0f, 18f, 0f), new Vector3(1.38f, 1.50f, 1.38f), m.t3MossCliff, 0.30f);
            SpawnLushShrub("T3_FarAbutmentEcoShrub_1", brEnd + new Vector3(-0.6f, -0.25f, -1.95f), 28f, 1.15f);
            SpawnLushShrub("T3_FarAbutmentEcoShrub_2", brEnd + new Vector3( 3.2f, -1.85f, -1.85f), -54f, 1.35f);
            SpawnLushShrub("T3_FarAbutmentEcoShrub_3", brEnd + new Vector3( 5.8f, -2.65f,  0.45f), 82f, 1.42f);
            SpawnFernPatch("T3_FarAbutmentEcoFern_1",  brEnd + new Vector3(-1.8f, -0.15f, -0.85f), 42f, 1.25f);
            CreateBridgeRampCollider(root.transform, "T3_RootBridgeCol_A", brStart, brMid, 4.8f);
            CreateBridgeRampCollider(root.transform, "T3_RootBridgeCol_B", brMid, brEnd, 4.8f);
            // V25 Anti-Fall Cliff Guardrails along open root bridge flanks (Layer 2 IgnoreRaycast -> zero camera snap!)
            AddGentleCliffGuardrail(root.transform, "T3_BridgeGuard_L1", brStart + brRot * new Vector3(-2.35f, 0f, 0f), brMid + brRot * new Vector3(-2.35f, 0f, 0f), 2.4f);
            AddGentleCliffGuardrail(root.transform, "T3_BridgeGuard_L2", brMid + brRot * new Vector3(-2.35f, 0f, 0f), brEnd + brRot * new Vector3(-2.35f, 0f, 0f), 2.4f);
            AddGentleCliffGuardrail(root.transform, "T3_BridgeGuard_R1", brStart + brRot * new Vector3( 2.35f, 0f, 0f), brMid + brRot * new Vector3( 2.35f, 0f, 0f), 2.4f);
            AddGentleCliffGuardrail(root.transform, "T3_BridgeGuard_R2", brMid + brRot * new Vector3( 2.35f, 0f, 0f), brEnd + brRot * new Vector3( 2.35f, 0f, 0f), 2.4f);
            // V25 Thick Solid Mountain Core Backing behind T3 arrival, foreground courtyard & bridgehead (AlignTopBelow guarantees flush foundation with ZERO rock poking above flagstones!)
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T3_ArrivalRearMassif_L", origin + new Vector3(-12.5f, -5.0f, -15.5f), new Vector3(0f, 145f, 0f), new Vector3(1.45f, 1.35f, 1.45f), m.t3MossCliff, 0.25f);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffA, root.transform, "T3_ArrivalRearMassif_R", origin + new Vector3( 10.5f, -8.2f, -15.2f), new Vector3(0f, -120f, 0f), new Vector3(1.48f, 1.45f, 1.48f), m.t3MossCliff, 0.25f), origin.y + 1.8f);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffB, root.transform, "T3_ArrivalRearRidge_Back", origin + new Vector3(-3.5f, -10.5f, -24.5f), new Vector3(0f, 175f, 0f), new Vector3(1.85f, 1.65f, 1.55f), m.t3MossCliff, 0.20f), origin.y + 3.2f);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffA, root.transform, "T3_ForeCourtUnderCliff_R", origin + new Vector3( 4.8f, -11.2f, -6.5f), new Vector3(0f, -48f, 0f), new Vector3(1.55f, 1.50f, 1.65f), m.t3MossCliff, 0.25f), origin.y - 0.55f);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffB, root.transform, "T3_ForeCourtUnderCliff_C", origin + new Vector3( 0.2f, -11.8f, -11.5f), new Vector3(0f, 12f, 0f), new Vector3(1.75f, 1.55f, 1.75f), m.t3MossCliff, 0.25f), origin.y - 0.55f);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffA, root.transform, "T3_ApproachBastionUnderCliff", bridgeHeadPos + new Vector3(1.2f, -11.8f, -0.5f), new Vector3(0f, 64f, 0f), new Vector3(1.58f, 1.55f, 1.58f), m.t3MossCliff, 0.25f), origin.y - 0.45f);
            // Seat J2 rear guardrails firmly ON the solid T3_J2_EntryTile stone margin (zero midair floating segments!)
            PlaceFlatRailsV11(a, root.transform, "T3_J2_RearGuardRail_L", origin + new Vector3(-4.5f, 0f, -19.0f), origin + new Vector3(-2.3f, 0f, -19.0f), m.t3MossRail, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T3_J2_RearGuardRail_R", origin + new Vector3( 2.3f, 0f, -19.0f), origin + new Vector3( 4.5f, 0f, -19.0f), m.t3MossRail, useLOD: true);
            walk.Add(brStart); walk.Add(brMid); walk.Add(brEnd);

            // 5. Far Bridgehead Terrace (flush at brEnd for 61/61 walkability!)
            SpawnLanding(a, root.transform, "T3_FarBridgeTerrace", brEnd, brYaw, new Vector3(1.22f, 1f, 1.12f), m.t3MossFloor, 7.5f, 6.8f, lightweight: true);
            PlaceFlatRailsV11(a, root.transform, "T3_FarRail_R", brEnd + brRot * new Vector3(3.1f, 0f, 0.3f), brEnd + brRot * new Vector3(3.1f, 0f, 5.4f), m.t3MossRail);
            PlaceFlatRailsV11(a, root.transform, "T3_FarRail_L", brEnd + brRot * new Vector3(-3.1f, 0f, 0.3f), brEnd + brRot * new Vector3(-3.1f, 0f, 5.4f), m.t3MossRail);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffA, root.transform, "T3_FarBridgeheadRock", brEnd + new Vector3(4.5f, -13.5f, 3.8f), new Vector3(0f, 42f, 0f), new Vector3(1.52f, 1.62f, 1.52f), m.t3MossCliff, 0.3f), brEnd.y - 0.55f);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffB, root.transform, "T3_BridgeStartUnderCliff", brStart + new Vector3(-2.0f, -12.5f, -0.5f), new Vector3(0f, 40f, 0f), new Vector3(1.65f, 1.75f, 1.65f), m.t3MossCliff, 0.25f), bridgeHeadPos.y - 0.55f);
            walk.Add(brEnd + brRot * new Vector3(0f, 0f, 3.2f));

            Vector3 t3UpperStart = brEnd + brRot * new Vector3(0f, 0f, 6.2f);
            Vector3 t3GatePos = BuildV7StairRun(root.transform, "T3_FarAscent", t3UpperStart, brYaw, 3, a, m.t3MossStair, m.t3MossRail, m.t3MossWall, false, false, walk, true, m.phGrass, m.phFern);
            SpawnLanding(a, root.transform, "T3_TopTempleTerrace", t3GatePos, brYaw, new Vector3(1.8f, 1f, 1.5f), m.t3MossFloor, 11.5f, 9.5f, lightweight: true);
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T3_FarTopTerraceCliff", t3GatePos + new Vector3(2.5f, -13.5f, 1.5f), new Vector3(0f, 58f, 0f), new Vector3(2.10f, 2.05f, 2.10f), m.t3MossCliff, 0.25f);
            walk.Add(t3GatePos + brRot * new Vector3(0f, 0f, 4.5f));

            // J3 Forest-to-Flame Exit Path + V25 Seamless T3 -> T4 Portal!
            Vector3 j3Start = t3GatePos + brRot * new Vector3(0f, 0f, 8.6f);
            SpawnLanding(a, root.transform, "T3_J3_TransitionDeck", j3Start, brYaw, new Vector3(1.3f, 1f, 1.1f), m.t4BasaltFloor, 8.0f, 6.8f, lightweight: true);
            Vector3 t3PortalPos = j3Start + brRot * new Vector3(0f, 0.25f, 3.0f);
            SpawnRealmPortal(root.transform, "V25_Portal_T3_To_T4", t3PortalPos, "登临第四重天 · 炎火危崖", new Vector3(380f, 305f, -5.5f), 0f, 1, new Color(1.0f, 0.48f, 0.16f));
            walk.Add(j3Start + brRot * new Vector3(0f, 0f, 3.0f));

            // V28 PART A ROUTE #2: REAL CLIMBABLE MOUNTAIN TRAIL TO 「建木山巅古庙」(T3_V24_ForestTempleHall) — 所见即所达!!
            // Branches directly off T3_TopTempleTerrace -> 2 forest ridge switchbacks (+8.64m = 4 exact flights) -> Sunlit Walkable Mountain Temple Forecourt!
            Vector3 t3TrailStart = t3GatePos + brRot * new Vector3(-4.2f, 0f, 4.6f);
            Vector3 templePos = origin + new Vector3(12.2f, 17.28f, 33.5f);
            Vector3 toTemple = new Vector3(templePos.x - t3TrailStart.x, 0f, templePos.z - t3TrailStart.z);
            float t3TrailYaw = Mathf.Atan2(toTemple.x, toTemple.z) * Mathf.Rad2Deg;
            Quaternion t3TrailRot = Quaternion.Euler(0f, t3TrailYaw, 0f);

            Vector3 t3RidgeMid = BuildV7StairRun(root.transform, "V28_T3TempleTrail_Leg1", t3TrailStart, t3TrailYaw, 2, a, m.t3MossStair, m.t3MossRail, m.t3MossWall, true, true, walk, false);
            SpawnLanding(a, root.transform, "V28_T3TempleTrail_MidTerrace", t3RidgeMid, t3TrailYaw, new Vector3(1.18f, 1f, 1.18f), m.t3MossFloor, 7.2f, 7.2f, lightweight: true);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffA, root.transform, "V28_T3TempleTrail_MidUnderCliff", t3RidgeMid + new Vector3(0f, -13.5f, 0f), new Vector3(0f, 38f, 0f), new Vector3(1.55f, 1.75f, 1.55f), m.t3MossCliff, 0.25f), t3RidgeMid.y - 0.55f);
            SpawnLushShrub("V28_T3TempleTrail_MidShrub", t3RidgeMid + t3TrailRot * new Vector3(5.6f, -0.55f, 1.2f), 42f, 0.85f);

            Vector3 t3Leg2Start = t3RidgeMid + t3TrailRot * new Vector3(0f, 0f, 5.8f);
            Vector3 t3SummitDeckPos = BuildV7StairRun(root.transform, "V28_T3TempleTrail_Leg2", t3Leg2Start, t3TrailYaw, 2, a, m.t3MossStair, m.t3MossRail, m.t3MossWall, true, true, walk, false);
            SpawnLanding(a, root.transform, "V28_T3MountainTemple_Forecourt", t3SummitDeckPos, t3TrailYaw, new Vector3(1.85f, 1f, 1.85f), m.t3MossFloor, 11.4f, 11.4f, lightweight: true);
            Vector3 templeForeCenter = t3SummitDeckPos + t3TrailRot * new Vector3(0f, 0f, 5.2f);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffB, root.transform, "T3_TempleRidgeUnderCliff_A", templeForeCenter + new Vector3(-0.5f, -14.0f, 0.5f), new Vector3(0f, 28f, 0f), new Vector3(2.35f, 2.20f, 2.35f), m.t3MossCliff, 0.25f), t3SummitDeckPos.y - 1.15f);
            PlaceFlatRailsV11(a, root.transform, "V28_T3TempleCourt_RailL", t3SummitDeckPos + t3TrailRot * new Vector3(-5.2f, 0f, 0.4f), t3SummitDeckPos + t3TrailRot * new Vector3(-5.2f, 0f, 10.0f), m.t3MossRail, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "V28_T3TempleCourt_RailR", t3SummitDeckPos + t3TrailRot * new Vector3( 5.2f, 0f, 0.4f), t3SummitDeckPos + t3TrailRot * new Vector3( 5.2f, 0f, 10.0f), m.t3MossRail, useLOD: true);
            AddGentleCliffGuardrail(root.transform, "V28_T3TempleCourt_GuardL", t3SummitDeckPos + t3TrailRot * new Vector3(-5.4f, 0f, 0.2f), t3SummitDeckPos + t3TrailRot * new Vector3(-5.4f, 0f, 10.4f), 2.4f);
            AddGentleCliffGuardrail(root.transform, "V28_T3TempleCourt_GuardR", t3SummitDeckPos + t3TrailRot * new Vector3( 5.4f, 0f, 0.2f), t3SummitDeckPos + t3TrailRot * new Vector3( 5.4f, 0f, 10.4f), 2.4f);
            AddGentleCliffGuardrail(root.transform, "V28_T3TempleCourt_GuardB", t3SummitDeckPos + t3TrailRot * new Vector3(-5.4f, 0f, 10.4f), t3SummitDeckPos + t3TrailRot * new Vector3(5.4f, 0f, 10.4f), 2.4f);

            // V30 Crisp Hard-Edge Architectural Tang-Song Mountain Temple Hall crowning the walkable T3 summit courtyard (ZERO blurry AI-reconstruct clay!)
            templePos = t3SummitDeckPos + t3TrailRot * new Vector3(0f, 0f, 8.2f);
            if (a.pfV30T3MountainTemple)
            {
                var t3Temple = Spawn(a.pfV30T3MountainTemple, root.transform, "T3_V30_HardEdgeMountainTemple", templePos, t3TrailYaw + 180f, Vector3.one * 0.94f);
                foreach (var c in t3Temple.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var r in t3Temple.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        if (n.Contains("glow")) arr[i] = m.warmLanternCore;
                        else if (n.Contains("roof") || n.Contains("tile")) arr[i] = m.t3DarkRoofTile;
                        else if (n.Contains("stone")) arr[i] = m.t3MossWall;
                        else if (n.Contains("wall")) arr[i] = m.t3AgedWood;
                        else arr[i] = m.t8WeatheredLacquer;
                    }
                    r.sharedMaterials = arr;
                }
                PlaceOnSurface(t3Temple, t3SummitDeckPos.y - 0.04f);
                MarkStaticGI(t3Temple, 0.72f);
            }
            else if (a.pfV24JianmuHall && m.v24JianmuHall != null)
            {
                var t3Temple = Spawn(a.pfV24JianmuHall, root.transform, "T3_V24_ForestTempleHall", templePos, t3TrailYaw + 180f, Vector3.one * 1.04f);
                foreach (var c in t3Temple.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                ApplyAll(t3Temple, m.v24JianmuHall);
                PlaceOnSurface(t3Temple, t3SummitDeckPos.y - 0.05f);
                MarkStaticGI(t3Temple, 0.60f);
            }
            else if (a.pfPavilion)
            {
                var t3Temple = Spawn(a.pfPavilion, root.transform, "T3_ForestTempleHall", templePos, t3TrailYaw + 180f, new Vector3(1.80f, 1.72f, 1.80f));
                foreach (var c in t3Temple.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var r in t3Temple.GetComponentsInChildren<Renderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        arr[i] = (n.Contains("roof") || n.Contains("tile")) ? m.t9QueGoldRoof : (n.Contains("stone") || n.Contains("base") ? m.t3MossWall : m.t8WeatheredLacquer);
                    }
                    r.sharedMaterials = arr;
                }
                PlaceOnSurface(t3Temple, t3SummitDeckPos.y); MarkStaticGI(t3Temple, 0.55f);
            }
            if (a.pfV21TangStoneLantern)
            {
                var tl = Spawn(a.pfV21TangStoneLantern, root.transform, "V28_T3SummitTemple_Lantern", t3SummitDeckPos + t3TrailRot * new Vector3(-3.6f, 0f, 4.0f), t3TrailYaw + 20f, Vector3.one * 0.92f);
                foreach (var c in tl.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                StyleTangLantern(tl); PlaceOnSurface(tl, t3SummitDeckPos.y);
            }
            if (a.pfCenser)
            {
                var tc = Spawn(a.pfCenser, root.transform, "V28_T3SummitTemple_Censer", t3SummitDeckPos + t3TrailRot * new Vector3(3.2f, 0f, 4.2f), t3TrailYaw - 35f, Vector3.one * 1.18f);
                foreach (var c in tc.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                PlaceOnSurface(tc, t3SummitDeckPos.y + 0.02f);
            }
            SpawnPointGlow(root.transform, "V28_T3SummitTemple_WarmSunBounce", templeForeCenter + Vector3.up * 3.8f, new Color(1.00f, 0.94f, 0.80f), 16.0f, 18f);

            // Register V28 T3 Mountain Temple Trail + Part B Foothold Rock Checkpoints!
            void MarkT3ClimbPt(string ptName, Vector3 wpPos)
            {
                var mgo = new GameObject(ptName);
                mgo.transform.SetParent(root.transform, false);
                mgo.transform.position = wpPos;
                walk.Add(wpPos);
            }
            MarkT3ClimbPt("V28_MountainWalkPoint_T3_Leg1Mid", Vector3.Lerp(t3TrailStart, t3RidgeMid, 0.5f));
            MarkT3ClimbPt("V28_MountainWalkPoint_T3_MidTerrace", t3RidgeMid + t3TrailRot * new Vector3(0f, 0f, 3.0f));
            MarkT3ClimbPt("V28_MountainWalkPoint_T3_Leg2Mid", Vector3.Lerp(t3Leg2Start, t3SummitDeckPos, 0.5f));
            MarkT3ClimbPt("V28_MountainWalkPoint_T3_TempleForecourt", t3SummitDeckPos + t3TrailRot * new Vector3(0f, 0f, 3.8f));
            var t3FootholdRock = SpawnPHRock(a.pfBoulder1, root.transform, "V28_T3_FootholdMossCrag", t3SummitDeckPos + t3TrailRot * new Vector3(5.6f, -0.35f, 3.2f), new Vector3(4f, t3TrailYaw + 25f, -3f), new Vector3(1.65f, 1.15f, 1.65f), m.t3MossCliff, 0.35f);
            if (t3FootholdRock)
            {
                var fb = GetBounds(t3FootholdRock);
                MarkT3ClimbPt("V28_FootholdRockPoint_Act3_T3Crag", new Vector3(fb.center.x, fb.max.y + 0.05f, fb.center.z));
            }
            // V21 Monumental Right-Cliff Temple Banyan grounded solidly inside mossy rock mound + grounded Crimson Maple peeking cleanly upper-right!
            if (a.pfV21HeroJianmuR)
            {
                Vector3 rTreePos = brEnd + new Vector3(4.6f, 1.9f, 5.8f);
                SpawnPHRock(a.pfBoulder1, root.transform, "T3_RightTreeRootMound", rTreePos + new Vector3(-0.6f, -1.5f, -0.4f), new Vector3(0f, 34f, 0f), new Vector3(2.15f, 1.55f, 2.15f), m.t3MossCliff, 0.35f);
                var heroTreeR = Spawn(a.pfV21HeroJianmuR, root.transform, "T3_V21_HeroJianmuTree_R", rTreePos, -22f, new Vector3(1.18f, 1.18f, 1.18f));
                ApplyTreeMats(heroTreeR, m.t3AncientBark, m.t3JianmuLeaves);
                MarkStaticGI(heroTreeR, 0.60f);
            }
            else if (a.pfV20HeroJianmuTree)
                ApplyTreeMats(Spawn(a.pfV20HeroJianmuTree, root.transform, "T3_V20_HeroJianmuTree_R", brEnd + new Vector3(4.2f, 0.5f, 5.8f), 178f, new Vector3(0.95f, 0.95f, 0.95f)), m.t3AncientBark, m.t3JianmuLeaves);

            if (a.pfMapleOverhang)
            {
                Vector3 maplePos = t3GatePos + brRot * new Vector3(2.8f, -0.6f, 0.4f);
                SpawnPHRock(a.pfBoulder1, root.transform, "T3_MapleCliffCollar", maplePos + new Vector3(0f, -0.9f, 0f), new Vector3(0f, -20f, 0f), new Vector3(1.55f, 1.25f, 1.55f), m.t3MossCliff, 0.35f);
                ApplyTreeMats(Spawn(a.pfMapleOverhang, root.transform, "T3_TempleRidgeMaple_R", maplePos, -124f, new Vector3(1.15f, 1.10f, 1.15f)), m.t3AncientBark, m.t4CrimsonMaple);
            }

            if (a.pfV21TangStoneLantern)
            {
                var farL1 = Spawn(a.pfV21TangStoneLantern, root.transform, "T3_FarStairLantern_1", brEnd + brRot * new Vector3(-3.85f, 0f, 3.2f), 18f, Vector3.one * 0.78f);
                StyleTangLantern(farL1); PlaceOnSurface(farL1, brEnd.y);
                var farL2 = Spawn(a.pfV21TangStoneLantern, root.transform, "T3_FarStairLantern_2", t3UpperStart + brRot * new Vector3(-3.85f, 1.08f, 2.2f), 18f, Vector3.one * 0.76f);
                StyleTangLantern(farL2); PlaceOnSurface(farL2, t3UpperStart.y + 1.08f);
            }
            // V22 ZONE 5: LUSH LAYERED EMERALD FOREST BLANKETING KARST SPIRES, MIDGROUND CLIFF LEDGES & UPPER TEMPLE HILLSIDE (strictly clear of V28 Climbable Mountain Temple Stairs & Forecourt!)
            SpawnHillTree("T3_ForestSpireCrown_1",  origin + new Vector3(11.4f, 12.2f, 24.0f),  24f, 1.18f);
            SpawnHillTree("T3_ForestSpireLedge_1",  origin + new Vector3( 8.6f,  6.0f, 22.8f), -42f, 0.96f);
            SpawnHillTree("T3_ForestSpireCrown_2",  origin + new Vector3(29.5f, 11.8f, 44.5f),  78f, 1.25f);
            SpawnHillTree("T3_ForestSpireCrown_3",  origin + new Vector3( 4.2f,  9.8f, 49.0f), -15f, 1.38f);
            SpawnHillTree("T3_ForestChasmSpire_L",  origin + new Vector3(14.6f, -5.0f, 18.8f),  55f, 1.08f);
            SpawnHillTree("T3_ForestTempleGrove_L", t3SummitDeckPos + t3TrailRot * new Vector3(-9.5f, -2.5f, 7.5f), 18f, 1.12f);
            SpawnHillTree("T3_ForestTempleGrove_R", t3SummitDeckPos + t3TrailRot * new Vector3( 9.5f, -2.5f, 7.5f), -65f, 1.16f);
            SpawnHillTree("T3_ForestFarCliff_1",    brEnd + new Vector3( 8.5f,  0.7f,  2.4f),  38f, 1.05f);
            SpawnHillTree("T3_ForestFarCliff_2",    t3UpperStart + brRot * new Vector3( 5.0f, 0.8f, 4.5f), -32f, 0.98f);
            SpawnHillTree("T3_ForestFarCliff_3",    t3UpperStart + brRot * new Vector3(-5.4f, 0.4f, 3.8f),  62f, 1.02f);
            SpawnHillTree("T3_ForestLeftValley_1",  origin + new Vector3(-12.4f, 3.6f, 13.8f), -28f, 1.15f);
            // Midground & far-cliff lush bush clusters hugging trunk bases & rock ledges cleanly!
            SpawnLushShrub("T3_CliffLedgeBush_1",   origin + new Vector3( 7.6f,  4.8f, 21.5f),  22f, 1.85f);
            SpawnLushShrub("T3_CliffLedgeBush_2",   origin + new Vector3(12.2f,  5.6f, 22.0f), -48f, 2.05f);
            SpawnLushShrub("T3_CliffLedgeBush_3",   origin + new Vector3(16.8f,  4.2f, 21.5f),  85f, 1.85f);
            SpawnLushShrub("T3_CliffLedgeBush_4",   brEnd + new Vector3( 7.2f, -3.4f, -0.5f), -18f, 1.85f);
            SpawnLushShrub("T3_CliffLedgeBush_5",   brEnd + new Vector3( 8.6f,  1.2f,  2.8f),  44f, 1.95f);
            SpawnLushShrub("T3_CliffLedgeBush_6",   origin + new Vector3(-8.2f,  4.2f,  2.8f),  15f, 1.65f);
            SpawnLushShrub("T3_CliffLedgeBush_7",   t3UpperStart + brRot * new Vector3(4.8f, 1.2f, 4.2f), -55f, 1.75f);
            if (a.pfT7ShroomRock) Spawn(a.pfT7ShroomRock, root.transform, "T3_ShroomGrove_A", brEnd + brRot * new Vector3(-5.8f, 0f, 3.2f), 25f, Vector3.one * 1.2f);

            // Layered Misty Karst Peaks rising out of luminous valley clouds cleanly underneath, behind root bridge AND across rear -Z look-back vista (PM_12 360° solid horizon!)
            SpawnVistaKarstPeaks(root.transform, origin, a, m.t3FarPeak, new (Vector3, Vector3, float, bool)[]
            {
                (new Vector3(11.5f, -24f, 24f), new Vector3(2.1f, 4.4f, 2.1f), 20f, true),
                (new Vector3(27.5f, -29f, 45f), new Vector3(2.8f, 5.4f, 2.8f), -62f, true),
                (new Vector3( 4.0f, -32f, 50f), new Vector3(3.4f, 6.2f, 3.4f), -35f, true),
                (new Vector3(-26f,  -36f, 74f), new Vector3(1.02f, 1.18f, 0.94f), 115f, false),
                (new Vector3(44f,   -28f, 68f), new Vector3(4.5f, 7.2f, 4.5f), 44f, true),
                (new Vector3(72f,   -30f, 96f), new Vector3(6.2f, 8.6f, 5.8f), -22f, true),
                (new Vector3(-42f,  -24f, -64f), new Vector3(4.2f, 6.8f, 4.2f), 28f, true),
                (new Vector3(-10f,  -26f, -86f), new Vector3(5.2f, 7.6f, 5.0f), -44f, true),
                (new Vector3(-62f,  -20f, -36f), new Vector3(3.8f, 5.8f, 3.8f), 85f, true),
            });
            // Calligraphic V16 summit pines placed solidly framing outer flanks of the walkable temple ridge (100% clear of stairs & courtyard!)
            if (a.pfPineCascade && a.pfPineLiterati && a.pfPineBonsai)
            {
                ApplyTreeMats(Spawn(a.pfPineCascade, root.transform, "T3_Pine_TempleRidgeL", t3SummitDeckPos + t3TrailRot * new Vector3(-7.4f, 0.6f, 9.6f), t3TrailYaw + 28f, Vector3.one * 1.05f), m.pineBark, m.pineNeedles);
                ApplyTreeMats(Spawn(a.pfPineBonsai,  root.transform, "T3_Pine_TempleRidgeR", t3SummitDeckPos + t3TrailRot * new Vector3( 7.4f, 0.6f, 9.2f), t3TrailYaw - 48f, Vector3.one * 0.98f), m.pineBark, m.pineNeedles);
                ApplyTreeMats(Spawn(a.pfPineLiterati,root.transform, "T3_Pine_LeftCliffCrown", origin + new Vector3(-11.2f, 11.2f, 2.2f), 24f, Vector3.one * 1.10f), m.pineBark, m.pineNeedles);
            }
            // Layered luminous valley cloud sea weaving between karst spires!
            SpawnTierClouds(root.transform, origin + new Vector3(18f, -2f, 36f), m.cloudBank, m.cloudSea, 16, 18f);
            probes.Add(AddTierProbe(root.transform, "Probe_NewT3_Jianmu", origin + new Vector3(6f, 6f, 8f), new Vector3(90f, 55f, 90f)));

            // 7/7 LOCKED Session A WorldAnchors for New T3 (NH_Z3_JianmuForest)
            PlaceAnchor(anchorParent, "Z3_A01_RootEntry", "NH_Z3_JianmuForest", origin + new Vector3(0f, 0f, -6f), "建木古根入口");
            PlaceAnchor(anchorParent, "Z3_A02_ElderShrine", "NH_Z3_JianmuForest", bridgeHeadPos + new Vector3(-2f, 0f, 2.5f), "树根小神龛");
            PlaceAnchor(anchorParent, "Z3_A03_RootBridge", "NH_Z3_JianmuForest", brMid, "古木根桥主道");
            PlaceAnchor(anchorParent, "Z3_A04_ShroomGrove", "NH_Z3_JianmuForest", brEnd + brRot * new Vector3(-3.5f, 0f, 3.2f), "蕈岩幽谷林台");
            PlaceAnchor(anchorParent, "Z3_A05_ThornHollow", "NH_Z3_JianmuForest", brEnd + brRot * new Vector3(3.5f, 0f, 4.0f), "树心暗洞支路");
            PlaceAnchor(anchorParent, "Z3_A06_JianmuAscent", "NH_Z3_JianmuForest", t3GatePos + brRot * new Vector3(0f, 0f, 3.5f), "攀木上行天门台");
            Vector3 t3SecretPos = brEnd + brRot * new Vector3(6.2f, 1.2f, 14.5f);
            SpawnLanding(a, root.transform, "T3_SecretCanopyNestDeck", t3SecretPos + brRot * new Vector3(0f, 0f, -2.5f), brYaw, new Vector3(1.2f, 1f, 1.2f), m.t3MossFloor, 7.4f, 7.4f, lightweight: true);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffA, root.transform, "T3_SecretNestUnderCliff", t3SecretPos + new Vector3(0f, -12.0f, -0.5f), new Vector3(0f, 42f, 0f), new Vector3(1.85f, 1.85f, 1.85f), m.t3MossCliff, 0.25f), t3SecretPos.y - 0.55f);
            SpawnPHRock(a.pfBoulder1, root.transform, "T3_SecretNestUnderRock", t3SecretPos + new Vector3(-2.4f, -1.6f, -2.2f), new Vector3(0f, 40f, 0f), new Vector3(2.6f, 2.2f, 2.6f), m.t3MossCliff, 0.30f);
            SpawnLushShrub("T3_SecretNestRimShrub", t3SecretPos + new Vector3(-3.2f, -0.4f, -3.5f), 32f, 1.65f);
            PlaceAnchor(anchorParent, "Z3_A07_SecretCanopyNest", "NH_Z3_JianmuForest", t3SecretPos, "建木高冠毒巢偏路");

            walkByTier["NEW_T3"] = walk;
            int idx = profiles.Count;
            profiles.Add(new NineHeavenURPRealmController.TierURPProfile
            {
                tierId = "NH_Z3_JianmuForest", minAltitudeY = 160f, maxAltitudeY = 260f, tierRoot = root,
                skyboxMat = m.skyT3Jade,
                // EXACT T7.png sunlit forest optics: crisp warm morning sun slicing from HIGH-LEFT-AHEAD (34° pitch, 116° yaw) THROUGH the Jianmu canopy -> casts dappled leaf shadows on pale stone stairs, illuminates sculpted bark ridges & ignites golden-green leaf backlight!
                keySunColor = new Color(1.00f, 0.95f, 0.84f), keySunIntensity = 3.85f, keyShadowStrength = 0.64f, keySunEuler = new Vector3(34f, 116f, 0f),
                ambientSky = new Color(0.66f, 0.76f, 0.88f), ambientEquator = new Color(0.54f, 0.56f, 0.54f), ambientGround = new Color(0.36f, 0.35f, 0.30f),
                subtractiveShadow = new Color(0.42f, 0.48f, 0.56f),
                fogColor = new Color(0.82f, 0.88f, 0.93f), fogDensity = 0.00044f,
                postExposure = 0.24f, contrast = 11f, saturation = 6f, bloomIntensity = 0.30f, bloomThreshold = 1.15f, vignetteIntensity = 0.12f,
                aerialColor = new Color(0.76f, 0.85f, 0.93f), aerialWarmColor = new Color(0.98f, 0.96f, 0.89f),
                aerialStart = 36f, aerialRange = 195f, aerialMax = 0.52f, heightFogColor = new Color(0.86f, 0.92f, 0.96f), heightFogMax = 0.62f, heightFogDensity = 0.0068f
            });

            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T3_Main.png", pos = origin + new Vector3(-1.6f, 3.15f, -9.4f), lookAt = origin + new Vector3(7.8f, 3.8f, 15.2f), fov = 58f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T3_Closeup_BridgeRoot.png", pos = origin + new Vector3(-0.2f, 3.2f, 0.8f), lookAt = brStart + brRot * new Vector3(0.2f, 0.8f, 6.5f), fov = 46f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T3_Closeup_HeroTree.png", pos = origin + new Vector3(1.8f, 3.0f, -6.2f), lookAt = origin + new Vector3(-3.8f, 4.8f, 2.2f), fov = 54f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T3_J2_Arrival.png", pos = origin + new Vector3(1.8f, 2.4f, -13.5f), lookAt = origin + new Vector3(-0.6f, 2.1f, -2.5f), fov = 56f });
            // V31 60+ FPS Native 1.0 + 4xMSAA + 4096 Shadow Budget for T3 Dense Woodland:
            // Keep hero Jianmu canopies, bridge, stairs, temple & boulders casting full crisp 4096 shadows;
            // disable redundant 4096 alpha-cutout shadow casting on distant hillside canopy & ground understory while keeping shadows received!
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!r) continue;
                string rn = r.gameObject.name;
                bool isHeroTree = rn.Contains("HeroJianmu") || (r.transform.parent && r.transform.parent.name.Contains("HeroJianmu"));
                bool hasFoliageMat = false;
                foreach (var mt in r.sharedMaterials)
                {
                    if (mt && mt.shader && mt.shader.name.Contains("LivingFoliage"))
                        hasFoliageMat = true;
                }
                if (hasFoliageMat && !isHeroTree)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                else if (!isHeroTree && Vector3.Distance(r.bounds.center, origin) > 36f)
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // V25 Living Woodland Ecology + 360 Look-Back Anti-Shell Audit!
            AttachLivingEnv(root, NineHeavenLivingEnvironment.RealmEcologyKind.T3_JianmuWoodland);
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_V25_T3_LookBack_Solid.png", pos = brMid + new Vector3(0f, 2.2f, 0f), lookAt = origin + new Vector3(-4.5f, 2.5f, -6.0f), fov = 62f });
        }

        // =========================================================================
        // T4 · 炎火危崖 (NH_Z4_FlameBeacon · 305m · Exact T4.png + J3/J4!)
        // =========================================================================
        static void BuildT4_FlameBeacon(
            Vector3 origin, V18Assets a, V18Mats m, Transform anchorParent,
            Dictionary<string, List<Vector3>> walkByTier,
            List<CamShot> shots,
            List<NineHeavenURPRealmController.TierURPProfile> profiles,
            List<ReflectionProbe> probes)
        {
            var root = new GameObject("TierRoot_T4_FlameBeacon");
            root.transform.position = origin;
            var walk = new List<Vector3>();

            // 1. Dark Volcanic Basalt Foreground Plaza (clean seamless Landing_6x6m dressed in 4K POM basalt -> saves 450k tris!)
            SpawnLanding(a, root.transform, "T4_ForeTile_MainL", origin + new Vector3(-3.4f, 0f, -7.2f), 0f, new Vector3(1.42f, 1f, 1.32f), m.t4BasaltFloor, 8.8f, 8.2f, lightweight: true);
            SpawnLanding(a, root.transform, "T4_ForeTile_MainR", origin + new Vector3( 3.4f, 0f, -7.2f), 0f, new Vector3(1.42f, 1f, 1.32f), m.t4BasaltFloor, 8.8f, 8.2f, lightweight: true);
            walk.Add(origin + new Vector3(0f, 0f, -5.5f));
            walk.Add(origin + new Vector3(0f, 0f, -0.5f));

            Vector3 midPos = BuildV7StairRun(root.transform, "T4_LowerStairs", origin, -14f, 1, a, m.t4BasaltStair, m.t4BasaltWall, m.t4BasaltWall, false, false, walk);
            SpawnLanding(a, root.transform, "T4_MidLanding", midPos, -14f, new Vector3(1.15f, 1f, 1.05f), m.t4BasaltFloor, 6.8f, 6.4f, lightweight: true);
            walk.Add(midPos + Quaternion.Euler(0, -14f, 0) * new Vector3(0f, 0f, 3.0f));

            Vector3 upperStart = midPos + Quaternion.Euler(0, -14f, 0) * new Vector3(0f, 0f, 5.8f);
            Vector3 gateTerrace = BuildV7StairRun(root.transform, "T4_UpperStairs", upperStart, -18f, 3, a, m.t4BasaltStair, m.t4BasaltWall, m.t4BasaltWall, true, false, walk);
            SpawnLanding(a, root.transform, "T4_GateTerrace", gateTerrace, -18f, new Vector3(2.2f, 1f, 1.8f), m.t4BasaltFloor, 13f, 10.5f, lightweight: true);
            walk.Add(gateTerrace + Quaternion.Euler(0, -18f, 0) * new Vector3(0f, 0f, 4.5f));

            // J4 Fire-Frost Transition Steps cleanly visible through the open pass-through Flame Cliff Gate!
            Quaternion gateRot = Quaternion.Euler(0f, -18f, 0f);
            Vector3 j4Start = gateTerrace + gateRot * new Vector3(0f, 0f, 8.2f);
            SpawnLanding(a, root.transform, "T4_J4_FireFrostDeck", j4Start, -18f, new Vector3(1.5f, 1f, 1.3f), m.t5SnowFloor, 9.2f, 8.0f, lightweight: true);
            SpawnPHRock(a.pfBoulder1, root.transform, "T4_J4_FrostBoulder_L", j4Start + gateRot * new Vector3(-4.2f, 0.0f, 3.5f), new Vector3(0f, 24f, 0f), new Vector3(1.05f, 0.92f, 1.15f), m.t5SnowWall, 0.35f);
            SpawnPHRock(a.pfBoulder1, root.transform, "T4_J4_FrostBoulder_R", j4Start + gateRot * new Vector3( 3.85f, -0.35f, 5.10f), new Vector3(0f, -38f, 0f), new Vector3(1.28f, 1.05f, 1.25f), m.t5SnowWall, 0.35f);
            if (a.pfPineBonsai)
                ApplyTreeMats(Spawn(a.pfPineBonsai, root.transform, "T4_J4_FrostBorderPine", j4Start + gateRot * new Vector3(3.8f, -0.20f, 5.1f), -45f, Vector3.one * 0.92f), m.t5SnowBark, m.t5SnowPineNeedles);
            SpawnRealmPortal(root.transform, "V25_Portal_T4_To_T5", j4Start + gateRot * new Vector3(0f, 0.25f, 3.2f), "登临第五重天 · 寒峰雪亭", new Vector3(760f, 415f, -4.5f), 0f, 2, new Color(0.74f, 0.88f, 1.0f));
            walk.Add(j4Start + gateRot * new Vector3(0f, 0f, 3.2f));

            // 2. MONUMENTAL SCORCHED-TIMBER OPEN PASS-THROUGH FLAME CLIFF GATE (doorway FLUSH at gateTerrace.y!) + Sculpted Hanging Lanterns!
            Vector3 gateCenter = gateTerrace + gateRot * new Vector3(-0.2f, 0f, 3.6f);
            SpawnGrandGateV10(a, root.transform, "T4_FlameCliffGate_V10", gateCenter, -18f, new Vector3(0.92f, 0.92f, 0.92f), m.t4ScorchedWall, m.t4AshRoof, m.t4CharredTimber, m.t4BasaltWall, m.rustedIron);
            // Solid basalt cliff foundation cleanly beside the right wing of the Flame Gate (keeps doorway 100% open!)
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T4_GateFoundationCliff_R", gateTerrace + gateRot * new Vector3(7.4f, -11.4f, 2.2f), new Vector3(0f, 35f, 0f), new Vector3(1.15f, 1.32f, 1.25f), m.t4BasaltCliff, 0.25f);
            SpawnSculptedLantern(a, root.transform, "T4_GateLantern_L", gateCenter + gateRot * new Vector3(-2.5f, 3.8f, -2.0f), 0.74f, m.lanternBronze, m.warmLanternCore, new Color(1.0f, 0.54f, 0.16f), 11.0f, 8.5f);
            SpawnSculptedLantern(a, root.transform, "T4_GateLantern_R", gateCenter + gateRot * new Vector3( 2.5f, 3.8f, -2.0f), 0.74f, m.lanternBronze, m.warmLanternCore, new Color(1.0f, 0.54f, 0.16f), 11.0f, 8.5f);
            // Tight warm eave accent strictly illuminating red temple columns inside Flame Gate (ZERO spill onto cold grey stairs!)
            SpawnPointGlow(root.transform, "T4_GateRedColumnAccent", gateCenter + gateRot * new Vector3(0.0f, 3.6f, -2.8f), new Color(1.0f, 0.52f, 0.24f), 9.0f, 6.5f);

            // 3. ICONIC RIGHT PROJECTING BEACON BASTION + MONUMENTAL BRONZE DRAGON BRAZIER + ROARING FIRE & VOLCANIC SMOKE PLUME!
            Vector3 beaconOrigin = origin + new Vector3(6.8f, 2.16f, 5.2f);
            SpawnLanding(a, root.transform, "T4_BeaconBastionDeck", beaconOrigin, 10f, new Vector3(1.36f, 1f, 1.36f), m.t4BasaltFloor, 8.2f, 8.2f, lightweight: true);
            PlaceAshlarWall(a, root.transform, "T4_BeaconWall_F", beaconOrigin + new Vector3(0.2f, 0f, 0.2f), 100f, 1.05f, m.t4BasaltWall);
            PlaceAshlarWall(a, root.transform, "T4_BeaconWall_R", beaconOrigin + new Vector3(4.1f, 0f, 4.1f), 10f, 1.05f, m.t4BasaltWall);
            PlaceFlatRailsV11(a, root.transform, "T4_BeaconRail_F", beaconOrigin + new Vector3(-3.8f, 0f, 0.2f), beaconOrigin + new Vector3(3.8f, 0f, 1.4f), m.t4BasaltWall);
            PlaceFlatRailsV11(a, root.transform, "T4_BeaconRail_R", beaconOrigin + new Vector3(3.8f, 0f, 1.4f), beaconOrigin + new Vector3(2.6f, 0f, 7.8f), m.t4BasaltWall);

            Vector3 brazierBase = beaconOrigin + new Vector3(0.2f, 0f, 3.6f);
            GameObject brazier;
            if (a.pfV24DragonBrazier && m.v24DragonBrazier != null)
            {
                // V24 300K Sculpted Patinated Bronze Dragon Cauldron + Built-in Carved Hexagonal Stone Plinth!
                brazier = Spawn(a.pfV24DragonBrazier, root.transform, "T4_V24_HeroDragonBrazier", brazierBase, 18f, Vector3.one * 1.15f);
                ApplyAll(brazier, m.v24DragonBrazier);
                PlaceOnSurface(brazier, beaconOrigin.y - 0.04f);
                MarkStaticGI(brazier, 0.70f);
            }
            else
            {
                var brazPed = Spawn(a.pfLionPedestal, root.transform, "T4_BrazierPedestal", brazierBase, 10f, new Vector3(1.65f, 0.88f, 1.65f));
                ApplyAll(brazPed, m.t4BasaltWall); MarkStaticGI(brazPed, 0.6f);
                brazier = Spawn(a.pfT4DragonBrazier ?? a.pfCenser, root.transform, "T4_HeroDragonBrazier", brazierBase + Vector3.up * 1.72f, 18f, new Vector3(2.35f, 1.88f, 2.35f));
                PlaceOnSurface(brazier, brazierBase.y + 1.68f);
            }
            var brazBounds = GetBounds(brazier);
            SpawnBeaconFireAndSmoke(root.transform, "T4_HeroBrazierFire", new Vector3(brazBounds.center.x, brazBounds.max.y - 0.52f, brazBounds.center.z), m.t4FlameCore, m.t4SmokePlume, 0.92f, m.t4VolcanicSmokeSprite);
            // TIGHT localized firelight ONLY around the cauldron rim -> razor-sharp hot-vs-cold contrast against cold ash-grey volcanic basalt (ZERO wide yellow flood!)
            SpawnPointGlow(root.transform, "T4_BrazierFireLight", new Vector3(brazBounds.center.x, brazBounds.max.y + 1.10f, brazBounds.center.z), new Color(1.0f, 0.36f, 0.06f), 34.0f, 9.5f);
            // V25 Anti-Fall Guardrail along T4 bastion cliff drops + FULL 360° solid rear volcanic ridge & parapet (ZERO cut-off slab in Look-Back!)
            AddGentleCliffGuardrail(root.transform, "T4_BeaconGuard_R", beaconOrigin + new Vector3(4.0f, 0f, 0.5f), beaconOrigin + new Vector3(3.0f, 0f, 8.2f), 2.5f);
            PlaceFlatRailsV11(a, root.transform, "T4_RearArrivalRail_L", origin + new Vector3(-7.4f, 0f, -11.0f), origin + new Vector3(-2.6f, 0f, -11.0f), m.t4BasaltWall, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T4_RearArrivalRail_R", origin + new Vector3( 2.6f, 0f, -11.0f), origin + new Vector3( 7.4f, 0f, -11.0f), m.t4BasaltWall, useLOD: true);
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T4_RearBasaltMassif_L", origin + new Vector3(-11.5f, -3.5f, -12.5f), new Vector3(0f, 130f, 0f), new Vector3(1.48f, 1.38f, 1.45f), m.t4BasaltCliff, 0.22f);
            SpawnPHRock(a.pfSolidCliffA, root.transform, "T4_RearBasaltMassif_C", origin + new Vector3(  1.5f, -15.0f, -16.5f), new Vector3(0f, -165f, 0f), new Vector3(1.95f, 1.35f, 1.50f), m.t4BasaltCliff, 0.20f);
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T4_RearBasaltMassif_R", origin + new Vector3( 13.5f, -9.5f, -12.0f), new Vector3(0f, -115f, 0f), new Vector3(1.42f, 1.28f, 1.42f), m.t4BasaltCliff, 0.22f);

            // 4. SOLID CLOSED 3D VOLCANIC MAGMA FISSURE SCREE cleanly BELOW bastion wall (vivid crimson-orange molten veins slicing down cold charcoal volcanic boulders — ZERO backface shards!)
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T4_MoltenLavaSlope_R1", origin + new Vector3(11.6f, -9.2f, 2.0f), new Vector3(0f, -32f, 0f), new Vector3(1.30f, 0.92f, 1.40f), m.t4BasaltLava, 0.3f);
            SpawnPHRock(a.pfBoulder1,    root.transform, "T4_LavaSlope_FgR1",     origin + new Vector3(6.6f, -0.65f, -3.2f), new Vector3(8f, -32f, -12f), new Vector3(1.18f, 0.46f, 1.12f), m.t4BasaltLava, 0.35f);
            SpawnPHRock(a.pfBoulder1,    root.transform, "T4_LavaSlope_FgR2",     origin + new Vector3(8.8f, -1.15f, -2.0f), new Vector3(14f, -18f, -16f), new Vector3(1.45f, 0.58f, 1.35f), m.t4BasaltLava, 0.35f);
            SpawnPHRock(a.pfBoulder1,    root.transform, "T4_LavaSlope_FgR3",     origin + new Vector3(10.6f, -2.40f, -0.4f), new Vector3(18f, 22f, -10f), new Vector3(1.75f, 0.92f, 1.65f), m.t4BasaltLava, 0.35f);
            SpawnPHRock(a.pfSolidCliffA, root.transform, "T4_MoltenLavaSlope_R2", origin + new Vector3(24.0f, -21.5f, 14.0f), new Vector3(0f, 45f, 0f), new Vector3(1.25f, 0.85f, 1.35f), m.t4BasaltCliff, 0.25f);
            if (a.pfT4LavaSpire) ApplyAll(Spawn(a.pfT4LavaSpire, root.transform, "T4_LavaSpire_R",    origin + new Vector3(88f, -44f, 84f), 25f, new Vector3(1.5f, 1.8f, 1.5f)), m.t4BasaltLava);
            SpawnPointGlow(root.transform, "T4_LavaCrackUnderGlow", origin + new Vector3(8.0f, 0.25f, -2.2f), new Color(1.0f, 0.30f, 0.04f), 28.0f, 7.5f);

            // 5. Rugged Columnar Basalt Left Cliff + Grounded V18 Crimson Maple + Volcanic Ember Snags + Fallen Leaves!
            SpawnPHRock(a.pfSolidCliffA, root.transform, "T4_LeftBasaltCliff_1", origin + new Vector3(-10.8f, -2.5f, 2.2f), new Vector3(0f, 15f, 0f), new Vector3(1.18f, 1.15f, 1.28f), m.t4BasaltCliff, 0.3f);
            SpawnPHRock(a.pfRockFace1,   root.transform, "T4_LeftBasaltCliff_PH1", origin + new Vector3(-6.8f, 0.8f, 1.6f), new Vector3(0f, 84f, 0f), new Vector3(1.35f, 1.55f, 1.25f), m.t4BasaltCliff, 0.35f);
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T4_LeftBasaltCliff_2", origin + new Vector3(-11.2f, 2.2f, 12.2f), new Vector3(0f, 160f, 0f), new Vector3(1.32f, 1.38f, 1.32f), m.t4BasaltCliff, 0.3f);
            SpawnPHRock(a.pfBoulder1,    root.transform, "T4_UpperStairRock_L",  origin + new Vector3(-5.2f, 2.8f, 10.5f), new Vector3(0f, 25f, 0f), new Vector3(1.45f, 1.75f, 1.55f), m.t4BasaltCliff, 0.35f);
            SpawnPHRock(a.pfBoulder1,    root.transform, "T4_LeftFgBoulders",    origin + new Vector3(-4.8f, -0.20f, -2.6f), new Vector3(0f, 22f, 0f), new Vector3(1.12f, 0.92f, 1.18f), m.t4BasaltCliff, 0.35f);

            if (a.pfMapleOverhang)
            {
                ApplyTreeMats(Spawn(a.pfMapleOverhang, root.transform, "T4_CrimsonMaple_TopLeft", origin + new Vector3(-6.2f, 3.2f, -2.4f), -8f, new Vector3(1.26f, 1.14f, 1.26f)), m.t4CharredTimber, m.t4CrimsonMaple);
                ApplyTreeMats(Spawn(a.pfMapleOverhang, root.transform, "T4_CrimsonMaple_GateSide", gateTerrace + gateRot * new Vector3(7.4f, -0.5f, 1.4f), -22f, new Vector3(0.86f, 0.86f, 0.86f)), m.t4CharredTimber, m.t4CrimsonMaple);
            }
            if (a.pfV18VolcanicSnag)
            {
                ApplyAll(Spawn(a.pfV18VolcanicSnag, root.transform, "T4_Snag_FgLeft", origin + new Vector3(-4.6f, 0.8f, -3.2f), 24f, Vector3.one * 0.95f), m.t4CharredBark);
                ApplyAll(Spawn(a.pfV18VolcanicSnag, root.transform, "T4_Snag_BastionBack", beaconOrigin + new Vector3(3.4f, 0.4f, 7.6f), -65f, Vector3.one * 1.12f), m.t4CharredBark);
            }
            if (a.pfLeafCarpetV17)
            {
                ApplyAll(Spawn(a.pfLeafCarpetV17, root.transform, "T4_EmberLeafLitter_L", origin + new Vector3(-2.6f, 0.02f, -3.8f), 18f, Vector3.one * 0.95f), m.autumnLeaves);
                ApplyAll(Spawn(a.pfLeafCarpetV17, root.transform, "T4_EmberLeafLitter_R", origin + new Vector3( 2.8f, 0.02f, -4.6f), -42f, Vector3.one * 0.88f), m.autumnLeaves);
            }

            // Distant moody volcanic spires + summit watch pavilion (leaving hazy crimson sky & blood-sun open cleanly behind Dragon Brazier — EXACT T4.png!)
            SpawnVistaKarstPeaks(root.transform, origin, a, m.t4FarPeak, new (Vector3, Vector3, float, bool)[]
            {
                (new Vector3(-14f, -24f, 70f), new Vector3(0.75f, 0.92f, 0.75f), 25f, false),
                (new Vector3(92f, -34f, 112f), new Vector3(1.22f, 1.30f, 1.12f), -42f, false),
                (new Vector3(-44f, -26f, 84f), new Vector3(4.2f, 6.2f, 4.0f), 18f, true),
            });
            if (a.pfPavilion)
            {
                var watchPav = Spawn(a.pfPavilion, root.transform, "T4_DistantSummitPavilion", origin + new Vector3(-14f, 34f, 68f), 15f, Vector3.one * 1.35f);
                ApplyAll(watchPav, m.t4BasaltCliff);
            }
            SpawnTierClouds(root.transform, origin + new Vector3(18f, -12f, 32f), m.volcanicCloud, m.cloudSea, 12, 24f);
            probes.Add(AddTierProbe(root.transform, "Probe_T4_FlameBeacon", origin + new Vector3(3f, 6f, 6f), new Vector3(95f, 55f, 95f)));

            // 7/7 LOCKED Session A WorldAnchors for T4 (NH_Z4_FlameBeacon) — ALL clear of V24 Dragon Brazier plinth & dead snag!
            Vector3 t4SecretDeckPos = origin + new Vector3(7.4f, 0f, -6.8f);
            SpawnLanding(a, root.transform, "T4_SecretFurnaceDeck", t4SecretDeckPos + new Vector3(0f, 0f, -2.5f), 0f, new Vector3(1.10f, 1f, 1.10f), m.t4BasaltFloor, 6.8f, 6.8f, lightweight: true);
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T4_SecretFurnaceUnderCliff", t4SecretDeckPos + new Vector3(1.2f, -11.5f, -1.5f), new Vector3(0f, -35f, 0f), new Vector3(1.35f, 1.45f, 1.35f), m.t4BasaltCliff, 0.25f);
            PlaceAnchor(anchorParent, "T4_A01_BasaltEntry", "NH_Z4_FlameBeacon", origin + new Vector3(0f, 0f, -5.0f), "玄武岩火山口入口");
            PlaceAnchor(anchorParent, "T4_A02_SmithCamp", "NH_Z4_FlameBeacon", midPos + new Vector3(-2.0f, 0f, 2.5f), "铸烽铁匠棚");
            PlaceAnchor(anchorParent, "T4_A03_BeaconPlinth", "NH_Z4_FlameBeacon", origin + new Vector3(3.4f, 0f, -3.0f), "熔岩主烽台");
            PlaceAnchor(anchorParent, "T4_A04_LavaSpireSide", "NH_Z4_FlameBeacon", origin + new Vector3(5.2f, 0f, -4.2f), "冷却玄武岩侧岸");
            PlaceAnchor(anchorParent, "T4_A05_CliffGate", "NH_Z4_FlameBeacon", gateTerrace + new Vector3(0f, 0f, 3.0f), "炎火崖门出口");
            PlaceAnchor(anchorParent, "T4_A06_J4_FireFrostBorder", "NH_Z4_FlameBeacon", gateTerrace + new Vector3(0f, 0f, 8.0f), "J4冰火余温界过渡阶");
            PlaceAnchor(anchorParent, "T4_A07_SecretLavaFurnace", "NH_Z4_FlameBeacon", t4SecretDeckPos, "主路外熔岩暗炉台偏路");

            walkByTier["T4"] = walk;
            int idx = profiles.Count;
            profiles.Add(new NineHeavenURPRealmController.TierURPProfile
            {
                tierId = "NH_Z4_FlameBeacon", minAltitudeY = 260f, maxAltitudeY = 380f, tierRoot = root,
                skyboxMat = m.skyT4Volcanic,
                // COLD OVERCAST VOLCANIC ASH-SLATE DAYLIGHT (EXACT T4.png!) -> zero yellow wash, razor-sharp contrast against fiery brazier, lava & red maples!
                keySunColor = new Color(0.86f, 0.90f, 0.95f), keySunIntensity = 2.40f, keyShadowStrength = 0.64f, keySunEuler = new Vector3(44f, 28f, 0f),
                ambientSky = new Color(0.58f, 0.62f, 0.68f), ambientEquator = new Color(0.46f, 0.49f, 0.54f), ambientGround = new Color(0.24f, 0.26f, 0.30f),
                subtractiveShadow = new Color(0.30f, 0.33f, 0.38f),
                fogColor = new Color(0.55f, 0.58f, 0.63f), fogDensity = 0.00050f,
                postExposure = 0.22f, contrast = 13f, saturation = 6f, bloomIntensity = 0.36f, bloomThreshold = 1.10f, vignetteIntensity = 0.16f,
                whiteBalanceTemp = -5f,
                aerialColor = new Color(0.56f, 0.60f, 0.66f), aerialWarmColor = new Color(0.74f, 0.68f, 0.68f),
                aerialStart = 34f, aerialRange = 185f, aerialMax = 0.56f, heightFogColor = new Color(0.58f, 0.61f, 0.66f), heightFogMax = 0.58f, heightFogDensity = 0.0068f
            });

            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T4_Main.png", pos = origin + new Vector3(0.4f, 2.25f, -7.8f), lookAt = origin + new Vector3(2.2f, 4.8f, 14.0f), fov = 56f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T4_Closeup_BrazierLava.png", pos = origin + new Vector3(1.6f, 4.2f, -2.4f), lookAt = brazierBase + new Vector3(0.8f, 0.8f, 0.4f), fov = 50f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T4_Closeup_GateMaple.png", pos = midPos + new Vector3(1.5f, 3.2f, 1.5f), lookAt = gateCenter + new Vector3(0f, 3.0f, 0f), fov = 50f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T4_J4_FireFrostBorder.png", pos = gateTerrace + gateRot * new Vector3(0.0f, 2.4f, -1.8f), lookAt = j4Start + gateRot * new Vector3(0f, 1.6f, 4.0f), fov = 56f });
            AttachLivingEnv(root, NineHeavenLivingEnvironment.RealmEcologyKind.T4_VolcanicBeacon);
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_V25_T4_Embers_LookBack.png", pos = gateTerrace + new Vector3(0f, 2.4f, -1.0f), lookAt = brazierBase + new Vector3(-2.0f, 2.2f, -1.5f), fov = 60f });
        }
    }
}
