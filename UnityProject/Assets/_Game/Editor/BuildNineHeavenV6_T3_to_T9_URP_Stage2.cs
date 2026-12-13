using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Zaomeng.Realms;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// Stage 2 of V18 URP 14 Master Builder:
    /// - T5 · 寒峰雪亭 (NH_Z5_FrostPeak, 415m, Concept T5.png + J4/J5 + T5_IceCrystalCluster/WindSnowWall)
    /// - T6 · 雷泽荒渊 (NH_Z6_ThunderMarsh, 565m, Concept T6.png + J5/J6 + T6_GroundingChannel)
    /// </summary>
    public static partial class BuildNineHeavenV6_T3_to_T9_URP
    {
        // =========================================================================
        // T5 · 寒峰雪亭 (NH_Z5_FrostPeak · 415m · Exact T5.png + J5!)
        // =========================================================================
        static void BuildT5_FrostPeak(
            Vector3 origin, V18Assets a, V18Mats m, Transform anchorParent,
            Dictionary<string, List<Vector3>> walkByTier,
            List<CamShot> shots,
            List<NineHeavenURPRealmController.TierURPProfile> profiles,
            List<ReflectionProbe> probes)
        {
            var root = new GameObject("TierRoot_T5_FrostPeak");
            root.transform.position = origin;
            var walk = new List<Vector3>();

            // 1. Photoreal alpine stone trail flanked by V20 Rustic Alpine Rubble Snow Wall + 3D Sculpted Wind-Drifted Snow Banks & Dry Winter Grass (EXACT T5.png!)
            for (int k = 0; k < 3; k++)
            {
                SpawnLanding(a, root.transform, $"T5_SnowPath_{k}", origin + new Vector3(0f, 0f, k * 5.8f - 6.0f), 0f, new Vector3(1.12f, 1f, 1.04f), m.t5SnowFloor, 6.8f, 6.4f, lightweight: true);
                SpawnPHRock(a.pfBoulder1, root.transform, $"T5_LeftSnowWallRock_{k}", origin + new Vector3(-3.95f, -0.45f, k * 5.8f - 3.0f), new Vector3(0f, k * 28f + 12f, 0f), new Vector3(0.76f, 0.72f, 1.85f), m.t5SnowWall, 0.4f);
            }
            var wallPf = a.pfV20RusticSnowWall ?? a.pfV19WindSnowWall;
            if (wallPf)
            {
                for (int w = 0; w < 5; w++)
                {
                    var sw = Spawn(wallPf, root.transform, $"T5_RusticSnowWall_{w}", origin + new Vector3(-3.28f, -0.05f, -4.4f + w * 3.55f), 90f, new Vector3(1.02f, 1.06f, 1.06f));
                    foreach (var r in sw.GetComponentsInChildren<Renderer>())
                    {
                        var arr = r.sharedMaterials;
                        for (int i = 0; i < arr.Length; i++)
                        {
                            string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                            arr[i] = (n.Contains("cap") || n.Contains("snow") || n.Contains("pillow")) ? m.t5SnowCapPure : m.t5SnowWall;
                        }
                        r.sharedMaterials = arr;
                    }
                    MarkStaticGI(sw, 0.7f);
                }
            }
            // Closed 3D convex organic snowdrift pillows hugging wall foot & cliff base (ZERO single-sided sheet edges or dark SSAO z-grazing streaks on the stone path!)
            for (int b = 0; b < 4; b++)
            {
                float bz = -4.2f + b * 4.2f;
                SpawnPHRock(a.pfBoulder1, root.transform, $"T5_SnowDriftPillow_L_{b}", origin + new Vector3(-2.95f, -0.18f, bz), new Vector3(0f, 12f + b * 24f, -6f), new Vector3(0.55f, 0.24f, 1.25f), m.t5SnowCapPure, 0.4f);
                SpawnPHRock(a.pfBoulder1, root.transform, $"T5_SnowDriftPillow_R_{b}", origin + new Vector3( 3.25f, -0.16f, bz + 0.6f), new Vector3(0f, -18f - b * 22f, 8f), new Vector3(0.62f, 0.28f, 1.35f), m.t5SnowCapPure, 0.4f);
            }
            if (a.pfDryGrassV17)
            {
                foreach (var gp in new[] { new Vector3(-2.55f, 0.06f, -3.2f), new Vector3(-2.45f, 0.08f, 1.4f), new Vector3(2.65f, 0.12f, -2.0f), new Vector3(2.55f, 0.10f, 3.6f) })
                    ApplyAll(Spawn(a.pfDryGrassV17, root.transform, "T5_WinterDryGrass", origin + gp, gp.z * 32f, Vector3.one * 0.68f), m.dryGrass);
            }
            // Solid rock massif strictly BELOW left edge & pavilion deck (AlignTopBelow -> ZERO jagged rock poking through T5_ShelterStairs!)
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffB, root.transform, "T5_LeftTrailUnderCliff", origin + new Vector3(-9.5f, -16.5f, 2.5f), new Vector3(0f, 30f, 0f), new Vector3(1.45f, 1.65f, 1.85f), m.t5SnowCliff, 0.25f), origin.y - 0.65f);
            walk.Add(origin + new Vector3(0f, 0f, -4.5f));
            walk.Add(origin + new Vector3(0f, 0f, 6.5f));
            walk.Add(origin + new Vector3(0f, 0f, 11.0f));

            // Curved snow-draped V7 steps climbing +2.16m directly into the open front of the Cliffside Snow Pavilion (with crisp left stone cheek parapet & zero boulder clipping!)
            Vector3 pavTerrace = BuildV7StairRun(root.transform, "T5_ShelterStairs", origin + new Vector3(0.4f, 0f, 10.2f), 6f, 1, a, m.t5SnowStair, m.t5SnowWall, m.t5SnowWall, true, true, walk);
            SpawnLanding(a, root.transform, "T5_PavilionDeck", pavTerrace, 6f, new Vector3(1.8f, 1f, 1.6f), m.t5SnowFloor, 11f, 9.8f, lightweight: true);
            AlignTopBelow(SpawnPHRock(a.pfBoulder1, root.transform, "T5_PavilionLeftFoundation", pavTerrace + new Vector3(-7.6f, -2.8f, 3.4f), new Vector3(0f, 18f, 0f), new Vector3(1.32f, 1.25f, 1.60f), m.t5SnowWall, 0.35f), pavTerrace.y - 0.55f);
            AlignTopBelow(SpawnPHRock(a.pfSolidCliffA, root.transform, "T5_PavilionUnderCliff", pavTerrace + new Vector3(-3.8f, -16.5f, 5.2f), new Vector3(0f, -18f, 0f), new Vector3(1.70f, 1.65f, 1.70f), m.t5SnowCliff, 0.25f), pavTerrace.y - 0.65f);
            walk.Add(pavTerrace + new Vector3(0f, 0f, 4.2f));

            // 2. TRUE OPEN-SIDED CLIFFSIDE SNOW PAVILION (V24 300K Sculpted Dougong Snow Pavilion + Warm Amber Hanging Lantern!)
            GameObject shelter;
            if (a.pfV24SnowPavilion && m.v24SnowPavilion != null)
            {
                shelter = Spawn(a.pfV24SnowPavilion, root.transform, "T5_V24_CliffSnowPavilion", pavTerrace + new Vector3(0.0f, 0f, 2.8f), 12f, Vector3.one * 1.12f);
                ApplyAll(shelter, m.v24SnowPavilion);
                // Keep open-sided walkthrough 100% unobstructed for Wukong!
                foreach (var c in shelter.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                PlaceOnSurface(shelter, pavTerrace.y - 0.04f);
                MarkStaticGI(shelter, 0.80f);
            }
            else
            {
                shelter = Spawn(a.pfPavilion ?? a.pfT5SnowPavilion, root.transform, "T5_CliffSnowPavilion", pavTerrace + new Vector3(0.0f, 0f, 2.8f), 12f, new Vector3(1.68f, 1.46f, 1.68f));
                foreach (var r in shelter.GetComponentsInChildren<Renderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        string gn = r.name.ToLowerInvariant();
                        if (n.Contains("roof") || n.Contains("tile") || n.Contains("eave") || gn.Contains("roof")) arr[i] = m.t5SnowRoof;
                        else if (n.Contains("stone") || n.Contains("base") || n.Contains("plinth") || gn.Contains("base")) arr[i] = m.t5SnowWall;
                        else arr[i] = m.t5FrostTimber;
                    }
                    r.sharedMaterials = arr;
                }
                PlaceOnSurface(shelter, pavTerrace.y); MarkStaticGI(shelter, 0.8f);
            }
            var innerTable = Spawn(a.pfLionPedestal, root.transform, "T5_PavilionInnerAltar", pavTerrace + new Vector3(2.95f, -0.75f, 4.75f), 12f, new Vector3(0.72f, 0.60f, 0.64f));
            ApplyAll(innerTable, m.t5SnowWall);
            // Sculpted V18 bronze hexagonal lantern glowing warm golden-amber inside the frosty shelter (calibrated intimate 3A warmth -> preserves dark cedar timber & snowy eaves!)
            SpawnSculptedLantern(a, root.transform, "T5_PavilionWarmLantern", pavTerrace + new Vector3(0.0f, 3.65f, 2.35f), 0.76f, m.lanternBronze, m.warmLanternCore, new Color(1.0f, 0.62f, 0.20f), 11.5f, 7.8f);
            SpawnPointGlow(root.transform, "T5_PavilionFrontSnowBounce", pavTerrace + new Vector3(0.0f, 2.8f, -2.0f), new Color(0.84f, 0.92f, 1.00f), 4.8f, 11f);

            // Continue past snow pavilion up 2 flights to Frost Exit Gate + J5 Moss Fortress Transition (BOTH sloped balustrades for crisp 3A framing!)
            Vector3 t5ExitPos = BuildV7StairRun(root.transform, "T5_ExitStairs", pavTerrace + new Vector3(-2.2f, 0f, 9.2f), -12f, 2, a, m.t5SnowStair, m.t5SnowWall, m.t5SnowWall, true, true, walk);
            SpawnLanding(a, root.transform, "T5_ExitGateDeck", t5ExitPos, -12f, new Vector3(1.5f, 1f, 1.5f), m.t5SnowFloor, 9.2f, 9.2f, lightweight: true);
            SpawnLanding(a, root.transform, "T5_J5_MossFortressDeck", t5ExitPos + Quaternion.Euler(0, -12f, 0) * new Vector3(0f, 0f, 8.2f), -12f, new Vector3(1.4f, 1f, 1.3f), m.t6WetFloor, 8.8f, 8.0f, lightweight: true);
            // Place J5 Stone Way-Lantern cleanly OUTSIDE the left edge of the rotated exit deck (ZERO stair/walkway blockage!)
            Vector3 j5LanternPos = t5ExitPos + Quaternion.Euler(0f, -12f, 0f) * new Vector3(-4.15f, 0f, 5.2f);
            var j5StoneLantern = Spawn(a.pfT5IceLantern ?? a.pfLantern, root.transform, "T5_J5_StoneWayLantern", j5LanternPos, 20f, Vector3.one * 1.10f);
            ApplyAll(j5StoneLantern, m.t5SnowWall); PlaceOnSurface(j5StoneLantern, t5ExitPos.y);
            SpawnPointGlow(root.transform, "T5_J5_WayLanternGlow", j5LanternPos + Vector3.up * 2.1f, new Color(1.0f, 0.72f, 0.30f), 20.0f, 15f);
            // V25 Seamless T5 -> T6 Portal + Anti-Fall Guardrail + FULL 360° Rear Alpine Mountain Switchback Continuity (ZERO cut-off path in Look-Back!)
            SpawnRealmPortal(root.transform, "V25_Portal_T5_To_T6", t5ExitPos + Quaternion.Euler(0, -12f, 0) * new Vector3(0f, 0.25f, 9.2f), "登临第六重天 · 雷泽荒渊", new Vector3(1140f, 565f, -4.5f), 0f, 3, new Color(0.68f, 0.84f, 1.0f));
            AddGentleCliffGuardrail(root.transform, "T5_LeftTrailGuard", origin + new Vector3(-3.35f, 0f, -12.0f), origin + new Vector3(-3.35f, 0f, 11.0f), 2.5f);
            SpawnLanding(a, root.transform, "T5_SnowPath_RearCont", origin + new Vector3(-0.8f, -0.35f, -12.4f), 14f, new Vector3(1.18f, 1f, 1.18f), m.t5SnowFloor, 7.2f, 7.2f, lightweight: true);
            SpawnPHRock(a.pfSolidCliffA, root.transform, "T5_RearSnowMassif_R", origin + new Vector3(10.8f, -2.5f, -12.0f), new Vector3(0f, -145f, 0f), new Vector3(1.45f, 1.70f, 1.55f), m.t5SnowCliff, 0.22f);
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T5_RearSnowMassif_Back", origin + new Vector3(-3.2f, -7.5f, -21.5f), new Vector3(0f, 175f, 0f), new Vector3(1.65f, 1.45f, 1.45f), m.t5SnowCliff, 0.20f);
            SpawnPHRock(a.pfBoulder1, root.transform, "T5_RearSwitchbackBoulder", origin + new Vector3(-4.2f, -0.35f, -11.5f), new Vector3(0f, 26f, 0f), new Vector3(1.85f, 1.45f, 1.85f), m.t5SnowWall, 0.35f);
            if (a.pfPineBonsai)
                ApplyTreeMats(Spawn(a.pfPineBonsai, root.transform, "T5_Pine_RearSwitchback", origin + new Vector3(-4.2f, 0.2f, -11.5f), 48f, Vector3.one * 1.05f), m.t5SnowBark, m.t5SnowPineNeedles);
            walk.Add(t5ExitPos + new Vector3(0f, 0f, 4.0f));
            walk.Add(t5ExitPos + Quaternion.Euler(0, -12f, 0) * new Vector3(0f, 0f, 9.5f));

            // V28 PART A ROUTE #3: REAL CLIMBABLE SNOW-PINE MOUNTAIN SUMMIT TRAIL (「凛冬松巅 · 西岭观雪峰」!)
            // Branches off OPEN LEFT flank of T5_ExitGateDeck -> climbs unobstructed sunlit west snow ridge +6.48m -> Snow Pine Peak Overlook gazing back across snow pavilion, frozen icicle cliff, alpine snow peaks & cloud-sky Celestial Citadel!
            {
                Vector3 t5SumStart = t5ExitPos + Quaternion.Euler(0f, -12f, 0f) * new Vector3(-4.4f, 0f, 3.2f);
                float t5Leg1Yaw = -68f;
                Vector3 t5MidPos = BuildV7StairRun(root.transform, "V28_T5SnowSummit_Leg1", t5SumStart, t5Leg1Yaw, 2, a, m.t5SnowStair, m.t5SnowWall, m.t5SnowWall, true, true, walk);
                SpawnLanding(a, root.transform, "V28_T5SnowSummit_MidLedge", t5MidPos, t5Leg1Yaw, new Vector3(1.16f, 1f, 1.16f), m.t5SnowFloor, 7.0f, 7.0f, lightweight: true);
                AlignTopBelow(SpawnPHRock(a.pfSolidCliffA, root.transform, "V28_T5SnowSummit_MidUnderCliff", t5MidPos + new Vector3(-1.2f, -13.5f, 0f), new Vector3(0f, 35f, 0f), new Vector3(1.55f, 1.75f, 1.55f), m.t5SnowCliff, 0.25f), t5MidPos.y - 0.55f);

                float t5Leg2Yaw = -152f;
                Quaternion t5Leg2Rot = Quaternion.Euler(0f, t5Leg2Yaw, 0f);
                Vector3 t5Leg2Start = t5MidPos + Quaternion.Euler(0f, t5Leg1Yaw, 0f) * new Vector3(0f, 0f, 5.4f);
                Vector3 t5PeakPos = BuildV7StairRun(root.transform, "V28_T5SnowSummit_Leg2", t5Leg2Start, t5Leg2Yaw, 1, a, m.t5SnowStair, m.t5SnowWall, m.t5SnowWall, true, true, walk);
                SpawnLanding(a, root.transform, "V28_T5SnowSummit_PeakDeck", t5PeakPos, t5Leg2Yaw, new Vector3(1.65f, 1f, 1.65f), m.t5SnowFloor, 10.0f, 10.0f, lightweight: true);
                Vector3 t5PeakCenter = t5PeakPos + t5Leg2Rot * new Vector3(0f, 0f, 4.6f);
                AlignTopBelow(SpawnPHRock(a.pfSolidCliffB, root.transform, "V28_T5SnowSummit_PeakUnderCliff", t5PeakCenter + new Vector3(0f, -14.5f, 0f), new Vector3(0f, -28f, 0f), new Vector3(2.05f, 2.05f, 2.05f), m.t5SnowCliff, 0.25f), t5PeakPos.y - 0.55f);
                PlaceFlatRailsV11(a, root.transform, "V28_T5SnowSummit_RailL", t5PeakPos + t5Leg2Rot * new Vector3(-4.6f, 0f, 0.4f), t5PeakPos + t5Leg2Rot * new Vector3(-4.6f, 0f, 9.0f), m.t5SnowWall, useLOD: true);
                PlaceFlatRailsV11(a, root.transform, "V28_T5SnowSummit_RailR", t5PeakPos + t5Leg2Rot * new Vector3( 4.6f, 0f, 0.4f), t5PeakPos + t5Leg2Rot * new Vector3( 4.6f, 0f, 9.0f), m.t5SnowWall, useLOD: true);
                PlaceFlatRailsV11(a, root.transform, "V28_T5SnowSummit_RailF", t5PeakPos + t5Leg2Rot * new Vector3(-4.6f, 0f, 9.0f), t5PeakPos + t5Leg2Rot * new Vector3(4.6f, 0f, 9.0f), m.t5SnowWall, useLOD: true);
                AddGentleCliffGuardrail(root.transform, "V28_T5SnowSummit_GuardL", t5PeakPos + t5Leg2Rot * new Vector3(-4.8f, 0f, 0.2f), t5PeakPos + t5Leg2Rot * new Vector3(-4.8f, 0f, 9.2f), 2.4f);
                AddGentleCliffGuardrail(root.transform, "V28_T5SnowSummit_GuardR", t5PeakPos + t5Leg2Rot * new Vector3( 4.8f, 0f, 0.2f), t5PeakPos + t5Leg2Rot * new Vector3( 4.8f, 0f, 9.2f), 2.4f);
                AddGentleCliffGuardrail(root.transform, "V28_T5SnowSummit_GuardF", t5PeakPos + t5Leg2Rot * new Vector3(-4.8f, 0f, 9.2f), t5PeakPos + t5Leg2Rot * new Vector3(4.8f, 0f, 9.2f), 2.4f);

                // Snow-draped summit shrine dressing: frost stone lantern, bronze brazier & leaning alpine snow pines!
                if (a.pfT5IceLantern ?? a.pfLantern)
                {
                    var fl = Spawn(a.pfT5IceLantern ?? a.pfLantern, root.transform, "V28_T5SnowSummit_Lantern", t5PeakPos + t5Leg2Rot * new Vector3(-3.2f, 0f, 6.2f), t5Leg2Yaw + 24f, Vector3.one * 1.15f);
                    foreach (var c in fl.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    ApplyAll(fl, m.t5SnowWall); PlaceOnSurface(fl, t5PeakPos.y);
                }
                if (a.pfCenser)
                {
                    var fc = Spawn(a.pfCenser, root.transform, "V28_T5SnowSummit_Brazier", t5PeakPos + t5Leg2Rot * new Vector3(3.1f, 0f, 5.8f), t5Leg2Yaw - 32f, Vector3.one * 1.12f);
                    foreach (var c in fc.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    PlaceOnSurface(fc, t5PeakPos.y + 0.02f);
                }
                if (a.pfPineCascade)
                    ApplyTreeMats(Spawn(a.pfPineCascade, root.transform, "V28_T5SnowSummit_PineL", t5PeakPos + t5Leg2Rot * new Vector3(-6.2f, -0.2f, 5.2f), t5Leg2Yaw + 55f, Vector3.one * 1.12f), m.t5SnowBark, m.t5SnowPineNeedles);
                if (a.pfPineBonsai)
                    ApplyTreeMats(Spawn(a.pfPineBonsai, root.transform, "V28_T5SnowSummit_PineR", t5PeakPos + t5Leg2Rot * new Vector3( 5.8f, -0.1f, 4.8f), t5Leg2Yaw - 58f, Vector3.one * 1.05f), m.t5SnowBark, m.t5SnowPineNeedles);
                SpawnPointGlow(root.transform, "V28_T5SnowSummit_LanternGlow", t5PeakPos + t5Leg2Rot * new Vector3(-3.2f, 2.2f, 6.2f), new Color(1.0f, 0.72f, 0.32f), 16.0f, 14f);

                void MarkT5ClimbPt(string ptName, Vector3 wpPos)
                {
                    var mgo = new GameObject(ptName);
                    mgo.transform.SetParent(root.transform, false);
                    mgo.transform.position = wpPos;
                    walk.Add(wpPos);
                }
                MarkT5ClimbPt("V28_MountainWalkPoint_T5_Leg1Mid", Vector3.Lerp(t5SumStart, t5MidPos, 0.5f));
                MarkT5ClimbPt("V28_MountainWalkPoint_T5_MidLedge", t5MidPos + Quaternion.Euler(0, t5Leg1Yaw, 0) * new Vector3(0f, 0f, 2.8f));
                MarkT5ClimbPt("V28_MountainWalkPoint_T5_SnowSummit", t5PeakPos + t5Leg2Rot * new Vector3(0f, 0f, 4.4f));
                var t5Foothold = SpawnPHRock(a.pfBoulder1, root.transform, "V28_T5_FootholdSnowRock", t5PeakPos + t5Leg2Rot * new Vector3(5.2f, -0.35f, 6.2f), new Vector3(3f, t5Leg2Yaw + 18f, -4f), new Vector3(1.55f, 1.05f, 1.55f), m.t5SnowCliff, 0.35f);
                if (t5Foothold)
                {
                    var fb = GetBounds(t5Foothold);
                    MarkT5ClimbPt("V28_FootholdRockPoint_Act3_T5SnowCrag", new Vector3(fb.center.x, fb.max.y + 0.05f, fb.center.z));
                }
            }

            // 3. TOWERING FROZEN GLACIAL ICICLE CURTAIN + SCULPTED FACETED V18 ICE CRYSTAL CLUSTERS on Right Snow Cliff!
            SpawnPHRock(a.pfSolidCliffA, root.transform, "T5_RightSnowCliff_1", origin + new Vector3(10.6f, -1.5f, 4.5f), new Vector3(0f, -18f, 0f), new Vector3(1.25f, 1.65f, 1.45f), m.t5SnowCliff, 0.3f);
            SpawnPHRock(a.pfRockFace1, root.transform, "T5_RightSnowCliff_PH1", origin + new Vector3(6.6f, 1.2f, 4.2f), new Vector3(0f, -86f, 0f), new Vector3(1.45f, 1.75f, 1.25f), m.t5SnowCliff, 0.4f);
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T5_RightSnowCliff_2", origin + new Vector3(11.6f, 4.5f, 16.5f), new Vector3(0f, 25f, 0f), new Vector3(1.35f, 1.85f, 1.55f), m.t5SnowCliff, 0.3f);
            SpawnPHRock(a.pfBoulder1, root.transform, "T5_RightFgSnowBoulders", origin + new Vector3(5.6f, -0.35f, 1.2f), new Vector3(0f, 45f, 0f), new Vector3(1.20f, 0.95f, 1.45f), m.t5SnowCliff, 0.35f);
            SpawnPHRock(a.pfBoulder1, root.transform, "T5_RightMidSnowBank", origin + new Vector3(6.2f, 0.15f, 7.6f), new Vector3(0f, -25f, 0f), new Vector3(1.15f, 0.95f, 1.45f), m.t5SnowCliff, 0.35f);

            // V26 Unified Sculpted Overhanging Snow-Draped Granite Cornice + Seamless Frozen Waterfall Icicle Curtains (ZERO pasted flat icicle tops!)
            if (a.pfV26T5CorniceIcicles)
            {
                var icSpecs = new (string tag, Vector3 pos, float yaw, Vector3 sc)[]
                {
                    ("T5_V26_CorniceIcicles_1",   origin + new Vector3(4.95f, 3.65f, 0.8f),  92f, new Vector3(1.12f, 1.18f, 1.12f)),
                    ("T5_V26_CorniceIcicles_2",   origin + new Vector3(5.25f, 4.45f, 4.8f),  86f, new Vector3(1.18f, 1.26f, 1.18f)),
                    ("T5_V26_CorniceIcicles_3",   origin + new Vector3(5.50f, 5.15f, 9.0f),  94f, new Vector3(1.14f, 1.22f, 1.14f)),
                    ("T5_V26_CorniceIcicles_Pav", pavTerrace + new Vector3(6.25f, 4.25f, 3.8f), 88f, new Vector3(1.12f, 1.18f, 1.12f)),
                };
                for (int ic = 0; ic < icSpecs.Length; ic++)
                {
                    var s = icSpecs[ic];
                    var icGo = Spawn(a.pfV26T5CorniceIcicles, root.transform, s.tag, s.pos, s.yaw, s.sc);
                    foreach (var r in icGo.GetComponentsInChildren<Renderer>())
                    {
                        var arr = r.sharedMaterials;
                        for (int i = 0; i < arr.Length; i++)
                        {
                            string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                            arr[i] = (n.Contains("ice") || n.Contains("icicle")) ? m.t5GlacialIce : m.t5SnowCliff;
                        }
                        r.sharedMaterials = arr;
                    }
                    MarkStaticGI(icGo, 0.45f);
                }
            }
            else if (a.pfV20RealCliffIcicles ?? a.pfV19IcicleCurtain)
            {
                var iciclePf = a.pfV20RealCliffIcicles ?? a.pfV19IcicleCurtain;
                ApplyAll(Spawn(iciclePf, root.transform, "T5_V20RealIcicles_1", origin + new Vector3(5.85f, 4.45f, 0.6f), 84f, new Vector3(1.06f, 1.15f, 1.06f)), m.t5GlacialIce);
                ApplyAll(Spawn(iciclePf, root.transform, "T5_V20RealIcicles_2", origin + new Vector3(6.20f, 5.25f, 4.5f), 96f, new Vector3(1.12f, 1.25f, 1.12f)), m.t5GlacialIce);
            }

            // 4. DENSE SNOW-LADEN CALLIGRAPHIC V16 ALPINE PINES (6 archetypes w/ _SnowFrost=0.88 — ZERO bare snow mountains, ZERO dangling roots, ZERO stair clipping!)
            SpawnPHRock(a.pfBoulder1, root.transform, "T5_PineCollarRock_L2", origin + new Vector3(-6.15f, -0.35f, 7.2f), new Vector3(0f, 32f, 0f), new Vector3(1.05f, 0.92f, 1.10f), m.t5SnowWall, 0.35f);
            var snowPines = new (GameObject pf, string tag, Vector3 pos, float yaw, float sc)[]
            {
                (a.pfPineCascade,  "T5_Pine_LeftParapet1", origin + new Vector3(-5.8f, 0.2f, 2.2f), -18f, 1.06f),
                (a.pfPineLean,     "T5_Pine_LeftParapet2", origin + new Vector3(-5.8f, 0.3f, 7.4f), -22f, 0.96f),
                (a.pfPineBonsai,   "T5_Pine_PavilionL",    pavTerrace + new Vector3(-5.8f, 0.2f, 2.2f), 42f, 1.08f),
                (a.pfPineLiterati, "T5_Pine_RightCliffTop",origin + new Vector3(7.4f, 6.8f, 5.8f), -110f, 1.18f),
                (a.pfPineCascade,  "T5_Pine_RightCliff2",  origin + new Vector3(7.8f, 8.8f, 11.2f), -125f, 1.14f),
                (a.pfPineCave,     "T5_Pine_ExitL",        t5ExitPos + new Vector3(-4.5f, 0.4f, 2.2f), 28f, 1.05f),
            };
            foreach (var sp in snowPines)
            {
                if (!sp.pf) continue;
                ApplyTreeMats(Spawn(sp.pf, root.transform, sp.tag, sp.pos, sp.yaw, Vector3.one * sp.sc), m.t5SnowBark, m.t5SnowPineNeedles);
            }

            // 5. V27 Mid-Heaven Cloud-Break Vista: Lower distant alpine peaks deep into churning cloud sea + high-altitude Celestial Citadel silhouette teasing T7-T9 above!
            SpawnVistaKarstPeaks(root.transform, origin, a, m.t5SnowFarPeak, new (Vector3, Vector3, float, bool)[]
            {
                (new Vector3(-34f, -40f, 68f), new Vector3(0.82f, 0.94f, 0.82f), 22f, false),
                (new Vector3(-74f, -46f, 98f), new Vector3(1.15f, 1.06f, 1.02f), -35f, false),
                (new Vector3(-12f, -48f, 124f),new Vector3(1.18f, 1.02f, 1.06f), 75f, false),
                (new Vector3(-50f, -42f, 48f), new Vector3(3.6f, 5.4f, 3.6f), 40f, true),
            });
            SpawnCelestialPalaceVista(root.transform, a, "T5_HighSkyCelestialTease", origin + new Vector3(-44f, 26f, 146f), 24f, 1.02f, m.t5SnowWall, m.t5SnowRoof, m.t9QueGoldRoof);
            SpawnCelestialSkyPillarVista(root.transform, a, "T5_HighSkyPillarTease", origin + new Vector3(-16f, 18f, 134f), -18f, Vector3.one * 0.92f, m.t5SnowWall, m.lanternBronze);
            SpawnTierClouds(root.transform, origin + new Vector3(-28f, -14f, 38f), m.cloudBank, m.cloudSea, 16);
            probes.Add(AddTierProbe(root.transform, "Probe_T5_FrostPeak", origin + new Vector3(0f, 6f, 10f), new Vector3(95f, 55f, 95f)));

            // 6/6 LOCKED Session A WorldAnchors for T5 (NH_Z5_FrostPeak)
            PlaceAnchor(anchorParent, "T5_A01_SnowEntry", "NH_Z5_FrostPeak", origin + new Vector3(0f, 0f, -4.5f), "覆雪绝壁入口");
            PlaceAnchor(anchorParent, "T5_A02_ShelterPavilion", "NH_Z5_FrostPeak", pavTerrace + new Vector3(0.5f, 0f, 3.2f), "避风山亭");
            PlaceAnchor(anchorParent, "T5_A03_IceCurtainCave", "NH_Z5_FrostPeak", origin + new Vector3(2.8f, 0f, 5.2f), "悬崖冰帘暗道口");
            PlaceAnchor(anchorParent, "T5_A04_SnowPineCliff", "NH_Z5_FrostPeak", pavTerrace + new Vector3(-3.2f, 0f, 1.5f), "崖边覆雪古松");
            PlaceAnchor(anchorParent, "T5_A05_FrostGate", "NH_Z5_FrostPeak", t5ExitPos + new Vector3(0f, 0f, 3.5f), "寒峰顶天门");
            PlaceAnchor(anchorParent, "T5_A06_J5_MossFortress", "NH_Z5_FrostPeak", t5ExitPos + new Vector3(0f, 0f, 8.2f), "J5暖灯苔石堡过渡台");

            walkByTier["T5"] = walk;
            int idx = profiles.Count;
            profiles.Add(new NineHeavenURPRealmController.TierURPProfile
            {
                tierId = "NH_Z5_FrostPeak", minAltitudeY = 380f, maxAltitudeY = 520f, tierRoot = root,
                skyboxMat = m.skyT5Frost,
                // Soft overcast Himalayan winter daylight -> crisp snowy atmospheric depth with ZERO harsh black/white contrast!
                keySunColor = new Color(0.96f, 0.98f, 1.00f), keySunIntensity = 2.60f, keyShadowStrength = 0.42f, keySunEuler = new Vector3(44f, 38f, 0f),
                ambientSky = new Color(0.76f, 0.83f, 0.92f), ambientEquator = new Color(0.64f, 0.70f, 0.80f), ambientGround = new Color(0.50f, 0.56f, 0.65f),
                subtractiveShadow = new Color(0.50f, 0.59f, 0.72f),
                fogColor = new Color(0.80f, 0.86f, 0.93f), fogDensity = 0.00048f,
                postExposure = 0.16f, contrast = 8f, saturation = 2f, bloomIntensity = 0.24f, bloomThreshold = 1.20f, vignetteIntensity = 0.12f,
                whiteBalanceTemp = -4f,
                aerialColor = new Color(0.76f, 0.84f, 0.93f), aerialWarmColor = new Color(0.92f, 0.96f, 1.00f),
                aerialStart = 32f, aerialRange = 195f, aerialMax = 0.58f, heightFogColor = new Color(0.84f, 0.90f, 0.96f), heightFogMax = 0.62f, heightFogDensity = 0.0070f
            });

            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T5_Main.png", pos = origin + new Vector3(-0.3f, 2.30f, -5.6f), lookAt = origin + new Vector3(-0.6f, 4.0f, 15.0f), fov = 58f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T5_Closeup_PavilionIce.png", pos = origin + new Vector3(-1.4f, 2.6f, 5.2f), lookAt = pavTerrace + new Vector3(1.4f, 2.2f, 2.4f), fov = 48f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T5_J5_MossFortress.png", pos = pavTerrace + new Vector3(-1.6f, 2.8f, 8.2f), lookAt = t5ExitPos + new Vector3(-1.0f, 2.4f, 8.5f), fov = 54f });
            AttachLivingEnv(root, NineHeavenLivingEnvironment.RealmEcologyKind.T5_FrostPeakSnow);
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_V25_T5_Snowfall_LookBack.png", pos = pavTerrace + new Vector3(0.2f, 2.4f, 0.5f), lookAt = origin + new Vector3(2.8f, 2.5f, -5.0f), fov = 60f });
        }

        // =========================================================================
        // T6 · 雷泽荒渊 (NH_Z6_ThunderMarsh · 565m · Exact T6.png + J6!)
        // =========================================================================
        static void BuildT6_ThunderMarsh(
            Vector3 origin, V18Assets a, V18Mats m, Transform anchorParent,
            Dictionary<string, List<Vector3>> walkByTier,
            List<CamShot> shots,
            List<NineHeavenURPRealmController.TierURPProfile> profiles,
            List<ReflectionProbe> probes)
        {
            var root = new GameObject("TierRoot_T6_ThunderMarsh");
            root.transform.position = origin;
            var walk = new List<Vector3>();

            // 1. Rain-drenched dark stone approach steps -> Wide Mirror-Wet Bagua Courtyard!
            SpawnLanding(a, root.transform, "T6_StormEntry", origin + new Vector3(0f, 0f, -6.0f), 0f, new Vector3(1.5f, 1f, 1.05f), m.t6WetFloor, 9.2f, 6.4f, lightweight: true);
            walk.Add(origin + new Vector3(0f, 0f, -4.5f));

            Vector3 baguaTerrace = BuildV7StairRun(root.transform, "T6_EntryStairs", origin, 0f, 1, a, m.t6WetStair, m.t6StormWall, m.t6StormWall, false, false, walk);
            for (int gx = 0; gx <= 1; gx++)
                for (int gz = 0; gz <= 1; gz++)
                    SpawnLanding(a, root.transform, $"T6_BaguaCourt_{gx}_{gz}", baguaTerrace + new Vector3((gx - 0.5f) * 8.4f, 0f, gz * 6.0f), 0f, new Vector3(1.48f, 1f, 1.06f), m.t6WetFloor, 9.0f, 6.6f, lightweight: true);
            walk.Add(baguaTerrace + new Vector3(0f, 0f, 5.5f));

            // 2. FLUSH INLAID BRONZE-STONE BAGUA ARRAY + TWIN TAOTIE VERDIGRIS BRONZE THUNDER PILLARS + GROUNDING STAKES!
            Vector3 baguaCenter = baguaTerrace + new Vector3(0f, 0f, 5.6f);
            if (a.pfT6BaguaArray)
            {
                var bg = Spawn(a.pfT6BaguaArray, root.transform, "T6_BaguaArrayDisc", baguaCenter + Vector3.up * 0.02f, 0f, new Vector3(1.18f, 0.72f, 1.18f));
                foreach (var r in bg.GetComponentsInChildren<Renderer>())
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        arr[i] = n.Contains("dark") ? m.t6BaguaDark : (n.Contains("pale") || n.Contains("carved") || n.Contains("ring") ? m.t6BaguaInlay : m.t6WetFloor);
                    }
                    r.sharedMaterials = arr;
                }
                PlaceOnSurface(bg, baguaTerrace.y + 0.008f); MarkStaticGI(bg, 0.8f);
            }
            foreach (float sx in new[] { -5.8f, 5.8f })
            {
                string side = sx < 0 ? "L" : "R";
                Vector3 pBase = baguaCenter + new Vector3(sx, 0f, 1.2f);
                var plinth = Spawn(a.pfLionPedestal, root.transform, $"T6_ThunderPillarPlinth_{side}", pBase, 0f, new Vector3(1.55f, 1.15f, 1.55f));
                ApplyAll(plinth, m.t6StormWall); MarkStaticGI(plinth, 0.7f);
                if (a.pfT6ThunderPillar)
                {
                    var pil = Spawn(a.pfT6ThunderPillar, root.transform, $"T6_ThunderPillar_{side}", pBase + Vector3.up * 2.24f, sx < 0 ? 15f : -15f, new Vector3(1.24f, 1.28f, 1.24f));
                    ApplyAll(pil, m.t6BronzePillar); PlaceOnSurface(pil, baguaTerrace.y + 2.20f); MarkStaticGI(pil, 0.7f);
                }
            }
            PlaceFlatRailsV11(a, root.transform, "T6_CourtRail_L", baguaTerrace + new Vector3(-7.6f, 0f, 0.2f), baguaTerrace + new Vector3(-7.6f, 0f, 10.6f), m.t6StormWall, useLOD: true);
            PlaceFlatRailsV11(a, root.transform, "T6_CourtRail_R", baguaTerrace + new Vector3(7.6f, 0f, 0.2f), baguaTerrace + new Vector3(7.6f, 0f, 10.6f), m.t6StormWall, useLOD: true);
            if (a.pfT6ThunderStake)
            {
                foreach (float sx in new[] { -7.6f, 7.6f })
                {
                    var st = Spawn(a.pfT6ThunderStake, root.transform, $"T6_BronzeStake_{(sx < 0 ? "L" : "R")}", baguaTerrace + new Vector3(sx, 0f, 0.6f), 0f, Vector3.one * 1.15f);
                    ApplyAll(st, m.t6VerdigrisBronze); PlaceOnSurface(st, baguaTerrace.y);
                }
            }
            // V19 Sculpted Stone & Oxidized-Bronze Lightning Grounding Channels (1:1 T6_GroundingChannel.png!) linking Twin Thunder Pillars to Bagua Plaza!
            if (a.pfV19GroundingChannel)
            {
                foreach (var chSpec in new (string tag, Vector3 pos, float yaw)[]
                {
                    ("T6_GroundingCh_L", baguaCenter + new Vector3(-4.0f, -0.04f, 1.2f), 0f),
                    ("T6_GroundingCh_R", baguaCenter + new Vector3( 4.0f, -0.04f, 1.2f), 0f),
                    ("T6_GroundingCh_N1", baguaCenter + new Vector3(-2.6f, -0.04f, 4.6f), 90f),
                    ("T6_GroundingCh_N2", baguaCenter + new Vector3( 2.6f, -0.04f, 4.6f), 90f),
                })
                {
                    var ch = Spawn(a.pfV19GroundingChannel, root.transform, chSpec.tag, chSpec.pos, chSpec.yaw, Vector3.one);
                    foreach (var r in ch.GetComponentsInChildren<Renderer>())
                    {
                        var arr = r.sharedMaterials;
                        for (int i = 0; i < arr.Length; i++)
                        {
                            string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                            arr[i] = n.Contains("bronze") ? m.t6VerdigrisBronze : m.t6StormWall;
                        }
                        r.sharedMaterials = arr;
                    }
                    MarkStaticGI(ch, 0.7f);
                }
            }

            // 3. GRAND UPPER STAIRS -> OPEN PASS-THROUGH STORMY THUNDER GATEHOUSE (V10) + SCULPTED WARM HANGING LANTERNS!
            Vector3 upperStart = baguaTerrace + new Vector3(-0.8f, 0f, 11.4f);
            Vector3 t6GatePos = BuildV7StairRun(root.transform, "T6_UpperStairs", upperStart, -6f, 3, a, m.t6WetStair, m.t6StormWall, m.t6StormWall, true, true, walk);
            SpawnLanding(a, root.transform, "T6_GateTerrace", t6GatePos, -6f, new Vector3(2.4f, 1f, 1.8f), m.t6WetFloor, 14.5f, 11f, lightweight: true);
            walk.Add(t6GatePos + new Vector3(0f, 0f, 4.5f));

            Quaternion tgRot = Quaternion.Euler(0f, -6f, 0f);
            Vector3 tgCenter = t6GatePos + tgRot * new Vector3(-0.4f, 0f, 3.8f);
            // Rich carved storm-masonry temple walls (m.t6StormWall) + aged timber beams (m.t6GateTimber) -> ZERO flat untextured box facade!
            SpawnGrandGateV10(a, root.transform, "T6_ThunderGatehouse_V10", tgCenter, -6f, new Vector3(0.95f, 0.95f, 0.95f), m.t6StormWall, m.t3DarkRoofTile, m.t6GateTimber, m.t6StormWall, m.rustedIron);
            SpawnSculptedLantern(a, root.transform, "T6_GateLantern_L", tgCenter + tgRot * new Vector3(-2.5f, 4.1f, -2.2f), 0.74f, m.lanternBronze, m.warmLanternCore, new Color(1.0f, 0.68f, 0.28f), 26.0f, 16f);
            SpawnSculptedLantern(a, root.transform, "T6_GateLantern_R", tgCenter + tgRot * new Vector3( 2.5f, 4.1f, -2.2f), 0.74f, m.lanternBronze, m.warmLanternCore, new Color(1.0f, 0.68f, 0.28f), 26.0f, 16f);
            SpawnPointGlow(root.transform, "T6_GateStormSkyFill", tgCenter + tgRot * new Vector3(0.0f, 5.2f, -4.6f), new Color(0.76f, 0.84f, 0.98f), 28.0f, 22f);
            SpawnPointGlow(root.transform, "T6_BaguaStormRainSheen", baguaCenter + new Vector3(0.0f, 5.5f, -2.5f), new Color(0.72f, 0.80f, 0.92f), 26.0f, 24f);
            // V25 Seamless T6 -> T7 Portal directly past the open Thunder Gatehouse + Bagua courtyard cliff guardrails!
            SpawnRealmPortal(root.transform, "V25_Portal_T6_To_T7", t6GatePos + tgRot * new Vector3(0f, 0.25f, 7.2f), "登临第七重天 · 玉槛瑶台", new Vector3(1520f, 735f, -10.5f), 0f, 4, new Color(0.84f, 0.96f, 0.88f));
            AddGentleCliffGuardrail(root.transform, "T6_BaguaGuard_L", baguaTerrace + new Vector3(-7.75f, 0f, 0f), baguaTerrace + new Vector3(-7.75f, 0f, 11.2f), 2.5f);
            AddGentleCliffGuardrail(root.transform, "T6_BaguaGuard_R", baguaTerrace + new Vector3( 7.75f, 0f, 0f), baguaTerrace + new Vector3( 7.75f, 0f, 11.2f), 2.5f);

            // 4. Storm Cliffs (solid rocky buttress grounding gatehouse right flank cleanly beside gorge waterfall!)
            SpawnPHRock(a.pfSolidCliffA, root.transform, "T6_LeftStormCliff", origin + new Vector3(-12.5f, 0.5f, 6.5f), new Vector3(0f, 25f, 0f), new Vector3(1.25f, 1.45f, 1.45f), m.t6StormCliff, 0.3f);
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T6_UpperRetainCliff_L", t6GatePos + new Vector3(-8.5f, -7.5f, 2.5f), new Vector3(0f, 22f, 0f), new Vector3(1.55f, 1.45f, 1.55f), m.t6StormCliff, 0.3f);
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T6_GateRightCliffButtress", t6GatePos + new Vector3(7.2f, -12.8f, 3.2f), new Vector3(0f, -24f, 0f), new Vector3(1.18f, 1.32f, 1.22f), m.t6StormCliff, 0.3f);
            SpawnPHRock(a.pfSolidCliffA, root.transform, "T6_UpperRetainCliff_R", t6GatePos + new Vector3(17.5f, -8.8f, 8.2f), new Vector3(0f, -32f, 0f), new Vector3(1.25f, 1.20f, 1.25f), m.t6StormCliff, 0.3f);

            if (a.pfPineCave)
                ApplyTreeMats(Spawn(a.pfPineCave, root.transform, "T6_Pine_LeftStormTree", origin + new Vector3(-11.8f, 11.2f, 6.2f), -12f, Vector3.one * 0.96f), m.t4CharredTimber, m.pineNeedles);
            if (a.pfT6StruckSnag) Spawn(a.pfT6StruckSnag, root.transform, "T6_Snag_StruckL", baguaTerrace + new Vector3(-6.8f, 0.5f, 2.5f), 32f, Vector3.one * 1.08f);
            if (a.pfV18VolcanicSnag) ApplyAll(Spawn(a.pfV18VolcanicSnag, root.transform, "T6_Snag_StruckR", baguaTerrace + new Vector3(6.8f, 0.5f, 9.2f), -48f, Vector3.one * 1.08f), m.t4CharredTimber);

            if (a.pfWaterfall)
            {
                // Recess waterfall cleanly inside a deep dark storm-basalt gorge cleft (flanking rock cheeks + upper spill lip -> ZERO flat hanging shower curtain!)
                ApplyAll(Spawn(a.pfWaterfall, root.transform, "T6_StormGorgeWaterfall", origin + new Vector3(15.2f, 12.2f, 32.8f), 192f, new Vector3(1.42f, 1.72f, 1.0f)), m.waterfall);
                SpawnPHRock(a.pfSolidCliffA, root.transform, "T6_WaterfallCliff", origin + new Vector3(16.8f, -4.5f, 37.5f), new Vector3(0f, 14f, 0f), new Vector3(1.65f, 2.05f, 1.45f), m.t6StormCliff, 0.25f);
                SpawnPHRock(a.pfSolidCliffB, root.transform, "T6_WaterfallGorgeFlank_L", origin + new Vector3(10.6f, -3.5f, 33.8f), new Vector3(0f, 42f, 0f), new Vector3(0.98f, 1.85f, 1.15f), m.t6StormCliff, 0.25f);
                SpawnPHRock(a.pfSolidCliffB, root.transform, "T6_WaterfallGorgeFlank_R", origin + new Vector3(21.5f, -3.0f, 32.5f), new Vector3(0f, -34f, 0f), new Vector3(1.08f, 1.92f, 1.22f), m.t6StormCliff, 0.25f);
                SpawnPHRock(a.pfBoulder1,    root.transform, "T6_WaterfallSpillLip",     origin + new Vector3(15.2f, 19.6f, 33.8f), new Vector3(6f, 18f, 0f), new Vector3(2.85f, 1.15f, 2.15f), m.t6StormCliff, 0.25f);
            }
            // V27 Mid-Heaven Storm Cloud-Break Vista: Sink flanking peaks into deep thundercloud sea + brooding ancient Celestial Sky-Pillar & Citadel in high storm clouds!
            SpawnVistaKarstPeaks(root.transform, origin, a, m.t6StormFarPeak, new (Vector3, Vector3, float, bool)[]
            {
                (new Vector3(-42f, -34f, 82f), new Vector3(0.88f, 0.98f, 0.85f), 18f, false),
                (new Vector3( 42f, -36f, 76f), new Vector3(3.9f, 5.6f, 3.8f), -42f, true),
            });
            SpawnCelestialSkyPillarVista(root.transform, a, "T6_StormSkyPillar_R", origin + new Vector3(34f, 10f, 116f), -24f, Vector3.one * 1.12f, m.t6StormWall, m.t6VerdigrisBronze);
            SpawnCelestialPalaceVista(root.transform, a, "T6_StormUpperCitadel_L", origin + new Vector3(-52f, 20f, 138f), 30f, 1.05f, m.t6StormWall, m.t6GateTimber, m.t3DarkRoofTile);
            SpawnTierClouds(root.transform, origin + new Vector3(16f, -8f, 38f), m.stormCloud, m.cloudSea, 16);
            probes.Add(AddTierProbe(root.transform, "Probe_T6_ThunderMarsh", baguaCenter + new Vector3(0f, 5f, 2f), new Vector3(95f, 55f, 95f)));

            // 6/6 LOCKED Session A WorldAnchors for T6 (NH_Z6_ThunderMarsh) — ALL 100% Grounded & Walkable!
            Vector3 t6SecretPos = baguaTerrace + new Vector3(9.5f, 0f, 8.5f);
            SpawnLanding(a, root.transform, "T6_SecretThunderAltarDeck", t6SecretPos, 0f, new Vector3(1.22f, 1f, 1.22f), m.t6WetFloor, 7.6f, 7.6f, lightweight: true);
            SpawnPHRock(a.pfSolidCliffB, root.transform, "T6_SecretAltarUnderCliff", t6SecretPos + new Vector3(0.8f, -11.8f, 0.5f), new Vector3(0f, -35f, 0f), new Vector3(1.38f, 1.50f, 1.38f), m.t6StormCliff, 0.25f);
            PlaceAnchor(anchorParent, "T6_A01_StormEntry", "NH_Z6_ThunderMarsh", origin + new Vector3(0f, 0f, -4.5f), "雷云黑石入口");
            PlaceAnchor(anchorParent, "T6_A02_StruckSnag", "NH_Z6_ThunderMarsh", baguaTerrace + new Vector3(-5.6f, 0f, 2.5f), "雷击焦黑枯木");
            PlaceAnchor(anchorParent, "T6_A03_BaguaPlatform", "NH_Z6_ThunderMarsh", baguaCenter, "西侧后天八卦平台");
            PlaceAnchor(anchorParent, "T6_A04_TwinPillars", "NH_Z6_ThunderMarsh", baguaCenter + new Vector3(0f, 0f, 3.0f), "双柱引雷主战台");
            PlaceAnchor(anchorParent, "T6_A05_ThunderGate", "NH_Z6_ThunderMarsh", t6GatePos + new Vector3(0f, 0f, 3.0f), "穿云升降云台雷门");
            PlaceAnchor(anchorParent, "T6_A06_SecretThunderAltar", "NH_Z6_ThunderMarsh", t6SecretPos, "八卦台外古雷云偏坛偏路");

            walkByTier["T6"] = walk;
            int idx = profiles.Count;
            profiles.Add(new NineHeavenURPRealmController.TierURPProfile
            {
                tierId = "NH_Z6_ThunderMarsh", minAltitudeY = 520f, maxAltitudeY = 670f, tierRoot = root,
                skyboxMat = m.skyT6Storm,
                keySunColor = new Color(0.90f, 0.92f, 0.98f), keySunIntensity = 2.95f, keyShadowStrength = 0.56f, keySunEuler = new Vector3(40f, -24f, 0f),
                ambientSky = new Color(0.56f, 0.62f, 0.72f), ambientEquator = new Color(0.48f, 0.50f, 0.54f), ambientGround = new Color(0.30f, 0.31f, 0.34f),
                subtractiveShadow = new Color(0.34f, 0.38f, 0.46f),
                fogColor = new Color(0.52f, 0.57f, 0.64f), fogDensity = 0.00050f,
                postExposure = 0.22f, contrast = 11f, saturation = 4f, bloomIntensity = 0.34f, bloomThreshold = 1.12f, vignetteIntensity = 0.16f,
                whiteBalanceTemp = -4f,
                aerialColor = new Color(0.52f, 0.58f, 0.66f), aerialWarmColor = new Color(0.80f, 0.82f, 0.86f),
                aerialStart = 40f, aerialRange = 200f, aerialMax = 0.52f, heightFogColor = new Color(0.58f, 0.64f, 0.70f), heightFogMax = 0.58f, heightFogDensity = 0.0068f
            });

            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T6_Main.png", pos = origin + new Vector3(0.0f, 4.45f, -1.6f), lookAt = origin + new Vector3(0.5f, 4.6f, 18.0f), fov = 58f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T6_Closeup_BaguaPillar.png", pos = baguaCenter + new Vector3(-2.4f, 2.6f, -5.2f), lookAt = baguaCenter + new Vector3(2.2f, 2.2f, 1.4f), fov = 48f });
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_T6_Closeup_GateWaterfall.png", pos = baguaCenter + new Vector3(-1.2f, 2.8f, 2.6f), lookAt = tgCenter + new Vector3(2.8f, 2.6f, 0.5f), fov = 54f });
            AttachLivingEnv(root, NineHeavenLivingEnvironment.RealmEcologyKind.T6_ThunderMarsh);
            shots.Add(new CamShot { profileIdx = idx, fileName = "CAM_V25_T6_TargetedLightning.png", pos = origin + new Vector3(-0.6f, 3.8f, -2.2f), lookAt = baguaCenter + new Vector3(-3.5f, 6.5f, 1.2f), fov = 60f });
        }
    }
}
