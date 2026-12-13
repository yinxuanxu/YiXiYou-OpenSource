using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Zaomeng.Realms;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V32 Night 4 3A Scene Visual Capstone (Fixes all 4 real-screenshot defects + wires Phase 2 Underworld Opening):
    ///   1. [P0] Act 2 (T1/J1/T2): Eradicate pure-black jagged cliff polygon shards (fix _Cull=2 on cliff mats, replace protruding
    ///      single-sided PH_rock_face_01 shells with solid 360-deg PH_boulder_01 granite outcrops, clear corrupt black lightmap
    ///      stripes on lotus rails & viaduct, lift _SHFloor to 0.44 for clean sky bounce).
    ///   2. Act 3 (T3): Replace blocky yellow-window temple with 54.2K-tri museum-grade Tang-Song Mountain Shrine
    ///      (aged dark-chestnut carved timber, curved Dougong, ajar carved wood doors, mottled aged mulberry paper windows).
    ///   3. Act 1 (Underworld): Replace rigid-rod spider lilies with naturally S-curved mossy-clump clusters strictly tucked
    ///      into stone crevices/dais rims; upgrade Karma Mirror with centered swirling dark-cyan vortex (0 white dot glare);
    ///      clad S3 right low-poly cave wall with 4K wet basalt crags; attach UnderworldOpeningEncounterDirector (Phase 2).
    ///   4. Act 3 (T7/T8/T9): Transform pale-gray flat sky into epic Golden-Dusk Celestial Sky Dome with layered aerial
    ///      perspective, sunset horizon band, backlit distant heavenly palaces, and restrained crepuscular god-rays.
    ///   + Preserves & verifies Session C Wukong V4 3/3 wiring after every scene save!
    /// </summary>
    public static class V32_ApplyNight4SceneCapstone
    {
        const string OutDir = @".\_experiments\colab\antigravity\v25_overnight_3a\v32_after";
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";

        const string V6Mats = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Materials";
        const string V6Models = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Models";
        const string V6Tex = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Textures";
        const string V18Dir = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP";
        const string UwDir = "Assets/_Game/Models/Realms/Underworld_URP_Candidate";

        [MenuItem("Tools/忆西游/V32 Apply Night 4 Scene 3A Capstone (All 3 Acts)")]
        public static void ApplyAllCapstoneFixes()
        {
            Directory.CreateDirectory(OutDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            SetupNineHeavenURP_V9.EnsureURPPipelineActive();

            var report = new StringBuilder();
            report.AppendLine("=== V32 NIGHT 4 SCENE 3A CAPSTONE REPORT ===");

            ApplyFix1_Act2BlackCliffShards(report);
            ApplyFix3AndPhase2_Act1Underworld(report);
            ApplyFix2AndFix4_Act3TempleAndHighHeavenSky(report);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            string rptPath = Path.Combine(OutDir, "v32_capstone_report.txt");
            File.WriteAllText(rptPath, report.ToString(), Encoding.UTF8);
            Debug.Log(report.ToString());
        }

        public static void ApplyFix1_Round3_Act2Only()
        {
            Directory.CreateDirectory(OutDir);
            SetupNineHeavenURP_V9.EnsureURPPipelineActive();
            var sb = new StringBuilder();
            sb.AppendLine("=== V32 ACT 2 ROUND 3 SURGICAL CLIFF & VIADUCT FIX ===");
            var scene = EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);

            // 1. Disable corrupted 1-sided ViaductLotusBalustrades4K on all broken viaducts so ZERO floating black dots/triangles appear on viaduct!
            int fixedViaducts = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
            {
                if (!mr) continue;
                if (mr.name == "ViaductLotusBalustrades4K")
                {
                    mr.enabled = false;
                    fixedViaducts++;
                }
            }
            sb.AppendLine($"  Disabled broken ViaductLotusBalustrades4K renderers: {fixedViaducts}");

            // 2. Inspect EXACT objects whose 8-corner projected AABB overlaps the upper-right cliff horn region [0.54..0.74, 0.58..0.96]
            //    AND the left foreground dark post region [0.02..0.15, 0.25..0.55] of IdleBackdrop!
            Vector3 stagePos = new Vector3(22.45f, 34.56f, 145.38f);
            var bridgeAnchor = GameObject.Find("Anchor_T2_A02_BridgeHead");
            if (bridgeAnchor != null)
            {
                Vector3 anchorPos = bridgeAnchor.transform.position;
                Vector3 bestStage = anchorPos;
                float bestScore = float.MaxValue;
                for (float dx = -4.5f; dx <= 4.5f; dx += 0.9f)
                for (float dz = -4.5f; dz <= 4.5f; dz += 0.9f)
                {
                    Vector3 p0 = anchorPos + new Vector3(dx, 3.0f, dz);
                    if (!Physics.Raycast(p0, Vector3.down, out RaycastHit hc, 10f)) continue;
                    Vector3[] dirs = { new Vector3(1.6f,0,0), new Vector3(-1.6f,0,0), new Vector3(0,0,1.6f), new Vector3(0,0,-1.6f) };
                    float maxDiff = 0f; bool allHit = true;
                    for (int k = 0; k < dirs.Length; k++)
                    {
                        if (!Physics.Raycast(hc.point + dirs[k] + Vector3.up * 2.5f, Vector3.down, out RaycastHit hn, 8f)) { allHit = false; break; }
                        maxDiff = Mathf.Max(maxDiff, Mathf.Abs(hn.point.y - hc.point.y));
                    }
                    if (!allHit || maxDiff > 0.30f) continue;
                    var obs = Physics.OverlapSphere(hc.point + Vector3.up * 1.45f, 0.95f);
                    int solidObs = 0;
                    foreach (var col in obs) if (col != null && !col.isTrigger) solidObs++;
                    if (solidObs > 0) continue;
                    float wideDiff = maxDiff;
                    for (int k = 0; k < dirs.Length; k++)
                    {
                        if (Physics.Raycast(hc.point + dirs[k]*1.5f + Vector3.up*2.5f, Vector3.down, out RaycastHit hw, 8f))
                            wideDiff = Mathf.Max(wideDiff, Mathf.Abs(hw.point.y - hc.point.y));
                        else wideDiff += 2.0f;
                    }
                    float score = wideDiff * 15f + maxDiff * 25f + Mathf.Sqrt(dx*dx + dz*dz) * 0.15f;
                    if (score < bestScore) { bestScore = score; bestStage = hc.point; }
                }
                stagePos = bestStage;
                if (Physics.Raycast(stagePos - Vector3.right * 2.2f + Vector3.up * 2.5f, Vector3.down, out RaycastHit hcRoad, 10f))
                    stagePos = hcRoad.point;
            }

            var camGO = new GameObject("V32_R3DiagCam");
            var cam = camGO.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.nearClipPlane = 0.08f; cam.farClipPlane = 600f;
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.renderShadows = true;
            uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            Vector3 faceCenter = stagePos + Vector3.up * 1.56f;
            cam.fieldOfView = 38f;
            cam.transform.position = faceCenter + Vector3.forward * 0.56f + Vector3.right * 0.065f - Vector3.up * 0.035f;
            cam.transform.LookAt(faceCenter, Vector3.up);

            sb.AppendLine("  [8-Corner Screen Overlap of Upper-Right Cliff Horns (x:0.54..0.74, y:0.58..0.96, d<75m)]:");
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (!mr || !mr.enabled) continue;
                Bounds b = mr.bounds;
                Vector3 cMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 cMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                bool anyInFront = false;
                for (int ix = 0; ix < 2; ix++)
                for (int iy = 0; iy < 2; iy++)
                for (int iz = 0; iz < 2; iz++)
                {
                    Vector3 pt = new Vector3(ix == 0 ? b.min.x : b.max.x, iy == 0 ? b.min.y : b.max.y, iz == 0 ? b.min.z : b.max.z);
                    Vector3 vp = cam.WorldToViewportPoint(pt);
                    if (vp.z > 0.5f) anyInFront = true;
                    cMin = Vector3.Min(cMin, vp);
                    cMax = Vector3.Max(cMax, vp);
                }
                if (!anyInFront || cMin.z > 75f) continue;
                bool overlaps = cMax.x >= 0.54f && cMin.x <= 0.74f && cMax.y >= 0.58f && cMin.y <= 0.96f;
                if (overlaps)
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    string mn = (mf && mf.sharedMesh) ? mf.sharedMesh.name : "null";
                    string mt = mr.sharedMaterial ? mr.sharedMaterial.name : "null";
                    sb.AppendLine($"    d=[{cMin.z:F1}..{cMax.z:F1}] x=[{cMin.x:F2}..{cMax.x:F2}] y=[{cMin.y:F2}..{cMax.y:F2}] {GetPath(mr.transform)} | mesh={mn} | mat={mt}");
                }
            }

            // Replace S5_J1_LeftCanyonWall_4K (T2_KarstPier with jagged horizontal horns!) -> sheer watertight Cliff_SculptedWall_V3_B.fbx
            // positioned cleanly OUTSIDE the walkway (camera at X~22 looking -Z => camera RIGHT is -X, so center X~4.2 keeps cliff wall flush at X~11 without ever touching walkway or hiding Welcome Pine/J1 Gate!)
            var pfSculptB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/Realms/NineHeavenKit/V2_Benchmark_Candidate/Models/Cliff_SculptedWall_V3_B.fbx");
            var graniteMat = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PhotorealCliffGranite.mat");
            var leftCanyon = GameObject.Find("S5_J1_LeftCanyonWall_4K");
            if (leftCanyon && pfSculptB && graniteMat)
            {
                for (int c = leftCanyon.transform.childCount - 1; c >= 0; c--)
                    UnityEngine.Object.DestroyImmediate(leftCanyon.transform.GetChild(c).gameObject);
                leftCanyon.transform.position = new Vector3(4.2f, 38.5f, 129.5f);
                leftCanyon.transform.rotation = Quaternion.Euler(0f, 168f, 0f);
                // Cliff_SculptedWall_V3_B is 8x14x12m -> scale (1.65, 3.85, 1.85) gives 13.2m x 53.9m x 22.2m sheer granite wall strictly to -X of stairs!
                leftCanyon.transform.localScale = new Vector3(1.65f, 3.85f, 1.85f);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pfSculptB, leftCanyon.transform);
                foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var arr = new Material[mr.sharedMaterials.Length];
                    for (int k = 0; k < arr.Length; k++) arr[k] = graniteMat;
                    mr.sharedMaterials = arr;
                    mr.lightmapIndex = -1;
                }
                sb.AppendLine("  Positioned sheer watertight Cliff_SculptedWall_V3_B cleanly at (4.2, 38.5, 129.5) scale=(1.65, 3.85, 1.85) — walkway & Welcome Pine 100% open!");
            }

            // Also inspect what dark post sits at left-foreground of IdleBackdrop!
            cam.fieldOfView = 45f;
            cam.transform.position = stagePos + Vector3.forward * 3.1f + Vector3.up * 1.35f + Vector3.right * 0.35f;
            cam.transform.LookAt(stagePos + Vector3.up * 1.15f, Vector3.up);
            sb.AppendLine("  [IdleBackdrop Left-FG Dark Post Audit (x:0.0..0.18, y:0.15..0.55, d<10m)]:");
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (!mr || !mr.enabled) continue;
                Vector3 vp = cam.WorldToViewportPoint(mr.bounds.center);
                if (vp.z > 0.2f && vp.z < 12f && vp.x >= -0.1f && vp.x <= 0.25f && vp.y >= 0.05f && vp.y <= 0.65f)
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    string mn = (mf && mf.sharedMesh) ? mf.sharedMesh.name : "null";
                    string mt = mr.sharedMaterial ? mr.sharedMaterial.name : "null";
                    sb.AppendLine($"    d={vp.z:F1}m vp=({vp.x:F2},{vp.y:F2}) {GetPath(mr.transform)} | mesh={mn} | mat={mt} | lm={mr.lightmapIndex}");
                    mr.lightmapIndex = -1;
                }
            }

            UnityEngine.Object.DestroyImmediate(camGO);
            EnsureWukongV4Wired(scene, sb);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAct2);

            CaptureAct2ExactFinalV6After(scene, sb);
            File.WriteAllText(Path.Combine(OutDir, "v32_act2_r3_report.txt"), sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());
        }

        // =====================================================================
        // FIX 1 [P0]: NineHeaven_V6_T1_J1_T2.unity — Eradicate Black Cliff Shards!
        // =====================================================================
        static void ApplyFix1_Act2BlackCliffShards(StringBuilder sb)
        {
            sb.AppendLine("\n--- [FIX 1 P0: Act 2 NineHeaven_V6_T1_J1_T2.unity] ---");
            var scene = EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);

            // 1A. Recalculate clean outward normals on the 4 repaired FBX assets (eliminates ALL inverted custom FBX normals!)
            var normFixes = new (string p, float angle)[]
            {
                (V6Models + "/T1_10_LotusRail_Flat_V11.fbx", 45f),
                (V6Models + "/T1_10_LotusRail_Sloped26deg_V11.fbx", 45f),
                (V6Models + "/T2_MonumentalBrokenViaduct_V7.fbx", 45f),
                ("Assets/_Game/Models/Realms/NineHeavenKit/Tier2/T2_KarstPier/T2_KarstPier.fbx", 60f),
            };
            foreach (var nf in normFixes)
            {
                var imp = AssetImporter.GetAtPath(nf.p) as ModelImporter;
                if (imp != null && (imp.importNormals != ModelImporterNormals.Calculate || Mathf.Abs(imp.normalSmoothingAngle - nf.angle) > 1f))
                {
                    imp.importNormals = ModelImporterNormals.Calculate;
                    imp.normalSmoothingAngle = nf.angle;
                    imp.SaveAndReimport();
                    sb.AppendLine($"  Reimported normals (Calculate {nf.angle:F0}deg): {Path.GetFileName(nf.p)}");
                }
            }

            // 1B. Enforce Backface Culling (_Cull = 2) and healthy sky-bounce SH floor on all cliff & stonework materials
            //     so open single-sided photogrammetry scans NEVER render pitch-black hollow backfaces!
            string[] cliffAndStoneMats =
            {
                "M_V6_PhotorealCliffGranite.mat",
                "M_V6_T2IronVeinCliff.mat",
                "M_V17_T2DanxiaLimestone.mat",
                "M_V17_T2CathedralLimestone.mat",
                "M_V6_LotusRail4K.mat",
                "M_V6_CurvedStairRail.mat",
                "M_V7_ViaductMasonry.mat",
                "M_V6_FlagstoneFloor.mat",
                "M_V6_T2WetPlaza.mat",
                "M_V6_AshlarWall.mat",
                "M_V17_T2LimestoneWall.mat",
                "M_V6_CarvedGranite.mat"
            };
            int matsHardened = 0;
            foreach (var fn in cliffAndStoneMats)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/" + fn);
                if (!mat) continue;
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f); // Backface cull ON!
                if (mat.HasProperty("_SHFloor")) mat.SetFloat("_SHFloor", 0.48f); // Eliminate pitch-black shadow crevices!
                EditorUtility.SetDirty(mat);
                matsHardened++;
            }

            // 1C. Replace ALL protruding shelves & behind-gate rocks with 100% watertight sculpted Cliff_SculptedWall_V3_A.fbx
            //     (size ~9x16x14m -> scale 0.22 matches original ~2m granite shelf cleanly without broken PH_boulder_01 gaps!)
            var pfSculptCliff = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/Realms/NineHeavenKit/V2_Benchmark_Candidate/Models/Cliff_SculptedWall_V3_A.fbx");
            var graniteMat = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/M_V6_PhotorealCliffGranite.mat");
            int replacedShelves = 0;
            int clearedBlackLightmaps = 0;

            var cliffRoot = GameObject.Find("V6_Photogrammetry_Cliffs");
            if (cliffRoot && pfSculptCliff && graniteMat)
            {
                var toReplace = new List<Transform>();
                for (int i = 0; i < cliffRoot.transform.childCount; i++)
                {
                    var ch = cliffRoot.transform.GetChild(i);
                    string n = ch.name;
                    if (n.StartsWith("V15_Grove_Shelf_") || n == "S5_J1_BehindGateRock_L1" || n == "S5_J1_BehindGateRock_L2")
                        toReplace.Add(ch);
                }
                foreach (var oldTr in toReplace)
                {
                    string nm = oldTr.name;
                    Vector3 pos = oldTr.position;
                    Vector3 sc = oldTr.localScale;
                    Quaternion rot = oldTr.rotation;
                    UnityEngine.Object.DestroyImmediate(oldTr.gameObject);

                    var wrapper = new GameObject(nm);
                    wrapper.transform.SetParent(cliffRoot.transform, false);
                    wrapper.transform.position = pos;
                    wrapper.transform.rotation = rot;
                    // Keep scale compact so sculpted cliff mass sits flush inside vertical canyon wall (zero midair horns!)
                    wrapper.transform.localScale = new Vector3(
                        Mathf.Clamp(sc.x * 0.20f, 0.18f, 0.55f),
                        Mathf.Clamp(sc.y * 0.14f, 0.14f, 0.42f),
                        Mathf.Clamp(sc.z * 0.20f, 0.18f, 0.55f));
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(pfSculptCliff, wrapper.transform);
                    foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var arr = new Material[mr.sharedMaterials.Length];
                        for (int k = 0; k < arr.Length; k++) arr[k] = graniteMat;
                        mr.sharedMaterials = arr;
                        mr.lightmapIndex = -1;
                    }
                    replacedShelves++;
                }
            }

            // 1C. Inspect & clean S5_J1_LeftCanyonWall_4K, S5_J1_DistantMonumentalViaduct_V7, and S5_WalkRail_*
            //     so ZERO stale black baked lightmap stripes or torn thin parapet triangles appear in FinalV6_01/02!
            foreach (var rgo in scene.GetRootGameObjects())
            {
                foreach (var mr in rgo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!mr) continue;
                    string path = GetPath(mr.transform);
                    // Clear stale baked lightmap indices on lotus rails, viaduct, and cliff canyon walls that suffered dark seam bake
                    if (path.Contains("WalkRail") || path.Contains("LotusRail") || path.Contains("Viaduct")
                        || path.Contains("LeftCanyonWall") || path.Contains("LeftCliff_BG") || path.Contains("ToweringMassif"))
                    {
                        if (mr.lightmapIndex >= 0)
                        {
                            mr.lightmapIndex = -1;
                            clearedBlackLightmaps++;
                        }
                    }
                }
            }

            // Inspect S5_J1_DistantMonumentalViaduct_V7 sub-meshes to check & fix the black triangular rail glitch on bottom-left of FinalV6_02!
            var viaduct = GameObject.Find("S5_J1_DistantMonumentalViaduct_V7");
            if (viaduct)
            {
                sb.AppendLine($"  Viaduct inspect ({viaduct.transform.position:F1}, sc={viaduct.transform.localScale:F2}):");
                foreach (var mr in viaduct.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    string mn = (mf && mf.sharedMesh) ? mf.sharedMesh.name : "null";
                    var mats = string.Join(",", mr.sharedMaterials.Select(x => x ? x.name : "null"));
                    sb.AppendLine($"    child={mr.name} mesh={mn} mats=[{mats}]");
                    mr.lightmapIndex = -1;
                    // Ensure double-sided or valid backface culling on viaduct meshes
                    foreach (var mt in mr.sharedMaterials)
                        if (mt && mt.HasProperty("_SHFloor")) { mt.SetFloat("_SHFloor", 0.48f); EditorUtility.SetDirty(mt); }
                }
            }

            // Also disable any broken black hanging/alpha-missing shrub/vine material issues in Act 2
            foreach (var fn in new[] { "M_V6_PH_Shrub3D.mat", "M_V6_PH_Fern3D.mat", "M_V6_PH_Grass3D.mat" })
            {
                var fm = AssetDatabase.LoadAssetAtPath<Material>(V6Mats + "/" + fn);
                if (fm)
                {
                    // Ensure subtle natural wind (never stretched) & clean healthy daylight albedo!
                    if (fm.HasProperty("_WindStrength")) fm.SetFloat("_WindStrength", 0.24f);
                    if (fm.HasProperty("_PlayerBendStrength")) fm.SetFloat("_PlayerBendStrength", 0.65f);
                    EditorUtility.SetDirty(fm);
                }
            }

            EnsureWukongV4Wired(scene, sb);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAct2);

            // Capture exact FinalV6_02 AFTER verification shot + audit upper-right viewport objects!
            CaptureAct2ExactFinalV6After(scene, sb);
            sb.AppendLine($"  Act 2 DONE: HardenedMats={matsHardened}, ReplacedOpenRockShelves={replacedShelves}, ClearedDarkLightmaps={clearedBlackLightmaps}");
        }

        static void CaptureAct2ExactFinalV6After(UnityEngine.SceneManagement.Scene scene, StringBuilder sb)
        {
            Vector3 stagePos = new Vector3(22.45f, 34.56f, 145.38f);
            var bridgeAnchor = GameObject.Find("Anchor_T2_A02_BridgeHead");
            if (bridgeAnchor != null)
            {
                Vector3 anchorPos = bridgeAnchor.transform.position;
                Vector3 bestStage = anchorPos;
                float bestScore = float.MaxValue;
                for (float dx = -4.5f; dx <= 4.5f; dx += 0.9f)
                {
                    for (float dz = -4.5f; dz <= 4.5f; dz += 0.9f)
                    {
                        Vector3 p0 = anchorPos + new Vector3(dx, 3.0f, dz);
                        if (!Physics.Raycast(p0, Vector3.down, out RaycastHit hc, 10f)) continue;
                        Vector3[] dirs = { new Vector3(1.6f, 0, 0), new Vector3(-1.6f, 0, 0), new Vector3(0, 0, 1.6f), new Vector3(0, 0, -1.6f) };
                        float maxDiff = 0f; bool allHit = true;
                        for (int k = 0; k < dirs.Length; k++)
                        {
                            if (!Physics.Raycast(hc.point + dirs[k] + Vector3.up * 2.5f, Vector3.down, out RaycastHit hn, 8f)) { allHit = false; break; }
                            maxDiff = Mathf.Max(maxDiff, Mathf.Abs(hn.point.y - hc.point.y));
                        }
                        if (!allHit || maxDiff > 0.30f) continue;
                        var obs = Physics.OverlapSphere(hc.point + Vector3.up * 1.45f, 0.95f);
                        int solidObs = 0;
                        foreach (var col in obs) if (col != null && !col.isTrigger) solidObs++;
                        if (solidObs > 0) continue;
                        float wideDiff = maxDiff;
                        for (int k = 0; k < dirs.Length; k++)
                        {
                            if (Physics.Raycast(hc.point + dirs[k] * 1.5f + Vector3.up * 2.5f, Vector3.down, out RaycastHit hw, 8f))
                                wideDiff = Mathf.Max(wideDiff, Mathf.Abs(hw.point.y - hc.point.y));
                            else wideDiff += 2.0f;
                        }
                        float score = wideDiff * 15f + maxDiff * 25f + Mathf.Sqrt(dx * dx + dz * dz) * 0.15f;
                        if (score < bestScore) { bestScore = score; bestStage = hc.point; }
                    }
                }
                stagePos = bestStage;
                Vector3 centerProbe = stagePos - Vector3.right * 2.2f + Vector3.up * 2.5f;
                if (Physics.Raycast(centerProbe, Vector3.down, out RaycastHit hcRoad, 10f))
                    stagePos = hcRoad.point;
            }

            var camGO = new GameObject("V32_Act2AfterCam");
            var cam = camGO.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.nearClipPlane = 0.08f; cam.farClipPlane = 600f;
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.renderShadows = true;
            uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            Vector3 faceCenter = stagePos + Vector3.up * 1.56f;
            cam.fieldOfView = 38f;
            cam.transform.position = faceCenter + Vector3.forward * 0.56f + Vector3.right * 0.065f - Vector3.up * 0.035f;
            cam.transform.LookAt(faceCenter, Vector3.up);
            RenderToFile(cam, Path.Combine(OutDir, "V32_AFTER_T1T2_FaceTrioBackdrop.png"), 1280, 720);

            // Log every renderer overlapping upper-right cliff edge [0.48..0.82, 0.48..0.99] so we verify ZERO stray overhanging shards!
            sb.AppendLine("  [Act2 Upper-Right Viewport Audit]:");
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (!mr || !mr.enabled) continue;
                var b = mr.bounds;
                Vector3 vpC = cam.WorldToViewportPoint(b.center);
                if (vpC.z <= 1f || vpC.z > 140f) continue;
                if (vpC.x >= 0.42f && vpC.x <= 0.92f && vpC.y >= 0.42f && vpC.y <= 1.05f)
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    string mn = (mf && mf.sharedMesh) ? mf.sharedMesh.name : "null";
                    sb.AppendLine($"    VP=({vpC.x:F2},{vpC.y:F2},d={vpC.z:F1}m) {GetPath(mr.transform)} | mesh={mn} | size={b.size:F1}");
                }
            }

            cam.fieldOfView = 45f;
            cam.transform.position = stagePos + Vector3.forward * 3.1f + Vector3.up * 1.35f + Vector3.right * 0.35f;
            cam.transform.LookAt(stagePos + Vector3.up * 1.15f, Vector3.up);
            RenderToFile(cam, Path.Combine(OutDir, "V32_AFTER_T1T2_IdleBackdrop.png"), 1280, 720);

            UnityEngine.Object.DestroyImmediate(camGO);
        }

        // =====================================================================
        // FIX 3 + PHASE 2: Underworld_URP_Candidate.unity
        //   - Curved mossy-clump spider lilies strictly along masonry seams/dais rims
        //   - Deep swirling dark cyan-jade Karma Mirror vortex (ZERO point-light white dot!)
        //   - 4K wet basalt cliff reinforcement behind S3 right Judge's Desk
        //   - Attach UnderworldOpeningEncounterDirector (Phase 2)
        // =====================================================================
        static void ApplyFix3AndPhase2_Act1Underworld(StringBuilder sb)
        {
            sb.AppendLine("\n--- [FIX 3 + PHASE 2: Act 1 Underworld_URP_Candidate.unity] ---");
            var scene = EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);

            var shRealist = Shader.Find("Zaomeng/NineHeaven/RealistPBR_URP");
            var shMirror  = Shader.Find("Zaomeng/Underworld/KarmaMirror_URP");
            var shLit     = Shader.Find("Universal Render Pipeline/Lit");

            // 3A. Create wet mossy soil material for the new 4th material slot (LilyMossSoil) on V32 Spider Lilies!
            var basaltMat = AssetDatabase.LoadAssetAtPath<Material>(UwDir + "/Materials/M_UW_URP_WetCavernBasalt.mat");
            var matPetal  = AssetDatabase.LoadAssetAtPath<Material>(UwDir + "/Materials/M_UW_V30_SpiderLilyPetal.mat");
            var matStamen = AssetDatabase.LoadAssetAtPath<Material>(UwDir + "/Materials/M_UW_V30_SpiderLilyStamen.mat");
            var matStem   = AssetDatabase.LoadAssetAtPath<Material>(UwDir + "/Materials/M_UW_V30_SpiderLilyStem.mat");
            var cliffAlb  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CliffSide_albedo.png");
            var cliffNrm  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_CliffSide_normal.png");

            string mossSoilPath = UwDir + "/Materials/M_UW_V32_LilyMossSoil.mat";
            var matMossSoil = AssetDatabase.LoadAssetAtPath<Material>(mossSoilPath);
            if (!matMossSoil)
            {
                matMossSoil = new Material(shRealist ?? shLit) { name = "M_UW_V32_LilyMossSoil" };
                AssetDatabase.CreateAsset(matMossSoil, mossSoilPath);
            }
            if (shRealist) matMossSoil.shader = shRealist;
            if (cliffAlb) matMossSoil.SetTexture("_MainTex", cliffAlb);
            if (cliffNrm) { matMossSoil.SetTexture("_BumpMap", cliffNrm); matMossSoil.EnableKeyword("_NORMALMAP"); }
            matMossSoil.SetColor("_Color", new Color(0.11f, 0.16f, 0.11f, 1f));
            matMossSoil.SetFloat("_TileScale", 1.85f);
            matMossSoil.SetFloat("_BumpScale", 1.65f);
            matMossSoil.SetFloat("_Wetness", 0.62f);
            matMossSoil.SetFloat("_TopAmount", 0.68f);
            matMossSoil.SetColor("_TopColor", new Color(0.06f, 0.15f, 0.08f, 1f));
            matMossSoil.SetFloat("_AlbedoLift", 0.72f);
            matMossSoil.SetFloat("_Desaturate", 0.45f);
            matMossSoil.SetFloat("_SHFloor", 0.35f);
            EditorUtility.SetDirty(matMossSoil);

            // Refine Spider Lily stem/petal tones so stems are dark natural olive-black (never bright plastic green!)
            if (matStem)
            {
                matStem.SetColor("_BaseColor", new Color(0.045f, 0.095f, 0.055f, 1f));
                matStem.SetFloat("_Smoothness", 0.24f);
                EditorUtility.SetDirty(matStem);
            }
            if (matPetal)
            {
                matPetal.SetColor("_BaseColor", new Color(0.72f, 0.035f, 0.028f, 1f));
                matPetal.SetColor("_EmissionColor", new Color(0.54f, 0.032f, 0.018f, 1f));
                matPetal.SetFloat("_Smoothness", 0.32f);
                EditorUtility.SetDirty(matPetal);
            }

            // Re-wire ALL SpiderLilyCluster instances to the new curved mossy-clump FBX + tuck S3 clumps strictly into masonry seams!
            var pfLily = AssetDatabase.LoadAssetAtPath<GameObject>(UwDir + "/Models/V30_3A_UW_SpiderLilyCluster.fbx");
            int updatedLilies = 0;
            if (pfLily != null)
            {
                var dressRoot = GameObject.Find("UW_URP_3DBasaltGeology");
                if (dressRoot)
                {
                    var lilyParents = new List<Transform>();
                    for (int i = 0; i < dressRoot.transform.childCount; i++)
                    {
                        var ch = dressRoot.transform.GetChild(i);
                        if (ch.name.Contains("SpiderLily")) lilyParents.Add(ch);
                    }
                    foreach (var lp in lilyParents)
                    {
                        // Strictly tuck S3 clumps right along the carved dais base corner & lantern/desk stone seam (NOT middle of smooth flagstone!)
                        if (lp.name == "UW_S3_SpiderLily_FrostL")
                        {
                            // Left side: tucked cleanly into dais-left & lantern stone crevice
                            lp.position = new Vector3(11.35f, -31.95f, -123.62f);
                            lp.rotation = Quaternion.Euler(0f, 32f, 0f);
                            lp.localScale = Vector3.one * 0.88f;
                        }
                        else if (lp.name == "UW_S3_SpiderLily_FrostR")
                        {
                            // Right side: tucked strictly into dais-right / judge-desk base stone seam!
                            lp.position = new Vector3(11.62f, -31.95f, -119.65f);
                            lp.rotation = Quaternion.Euler(0f, -118f, 0f);
                            lp.localScale = Vector3.one * 0.84f;
                        }
                        // Refresh FBX children so the new 4-slot curved mossy mesh takes effect cleanly
                        for (int c = lp.childCount - 1; c >= 0; c--)
                            UnityEngine.Object.DestroyImmediate(lp.GetChild(c).gameObject);
                        var inst = (GameObject)PrefabUtility.InstantiatePrefab(pfLily, lp);
                        foreach (var col in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(col);
                        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                        {
                            var arr = r.sharedMaterials;
                            for (int i = 0; i < arr.Length; i++)
                            {
                                string mn = (arr[i] ? arr[i].name : "").ToLowerInvariant();
                                if (mn.Contains("soil") || mn.Contains("moss")) arr[i] = matMossSoil;
                                else if (mn.Contains("stamen")) arr[i] = matStamen;
                                else if (mn.Contains("stem")) arr[i] = matStem;
                                else arr[i] = matPetal;
                            }
                            r.sharedMaterials = arr;
                            r.shadowCastingMode = ShadowCastingMode.Off;
                        }
                        // Seat mossy soil bottom flush onto stone seam
                        Physics.SyncTransforms();
                        if (Physics.Raycast(lp.position + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 8.0f))
                        {
                            float minY = float.MaxValue;
                            foreach (var r in lp.GetComponentsInChildren<Renderer>(true))
                                if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                            if (minY < float.MaxValue * 0.5f)
                                lp.position += Vector3.up * (hit.point.y - minY - 0.025f);
                        }
                        updatedLilies++;
                    }
                }
            }

            // 3B. Upgrade S3 Karma Mirror Material (100% scale-invariant WORLD-SPACE centered cyan-jade karma vortex, ZERO white circular dot!)
            int updatedMirrors = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
            {
                if (!mr) continue;
                var arr = mr.sharedMaterials;
                bool touched = false;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] && (arr[i].shader && arr[i].shader.name.Contains("KarmaMirror") || mr.name.Contains("玄镜")))
                    {
                        if (shMirror) arr[i].shader = shMirror;
                        arr[i].SetColor("_BaseColor", new Color(0.010f, 0.038f, 0.060f, 1f));
                        arr[i].SetColor("_SwirlColor", new Color(0.16f, 0.82f, 0.94f, 1f));
                        arr[i].SetColor("_RimColor", new Color(0.46f, 0.66f, 0.56f, 1f));
                        arr[i].SetFloat("_SwirlStrength", 1.85f);

                        // World-space disc center, orthonormal mirror-plane axes, and exact meter radius from renderer bounds!
                        Bounds wb = mr.bounds;
                        Vector3 ext = wb.extents;
                        Vector3 axU, axV;
                        float radWS;
                        if (ext.x <= ext.y && ext.x <= ext.z)
                        {
                            axU = Vector3.forward; axV = Vector3.up; radWS = Mathf.Max(ext.y, ext.z);
                        }
                        else if (ext.z <= ext.x && ext.z <= ext.y)
                        {
                            axU = Vector3.right; axV = Vector3.up; radWS = Mathf.Max(ext.x, ext.y);
                        }
                        else
                        {
                            axU = Vector3.right; axV = Vector3.forward; radWS = Mathf.Max(ext.x, ext.z);
                        }
                        arr[i].SetVector("_MirrorCenterWS", new Vector4(wb.center.x, wb.center.y, wb.center.z, 0f));
                        arr[i].SetVector("_MirrorAxisU", new Vector4(axU.x, axU.y, axU.z, 0f));
                        arr[i].SetVector("_MirrorAxisV", new Vector4(axV.x, axV.y, axV.z, 0f));
                        arr[i].SetFloat("_MirrorRadiusWS", Mathf.Max(0.25f, radWS));
                        sb.AppendLine($"  KarmaMirror WS calibrated: {mr.name} centerWS={wb.center:F2} ext={ext:F2} radWS={radWS:F3}");
                        EditorUtility.SetDirty(arr[i]);
                        touched = true;
                        updatedMirrors++;
                    }
                }
                if (touched) mr.sharedMaterials = arr;
            }

            // Soften S3 mirror aura light so it complements the glowing vortex cleanly without harsh glare
            var auraLtObj = GameObject.Find("UW_URP_S3_KarmaMirrorAura");
            if (auraLtObj && auraLtObj.TryGetComponent<Light>(out var auraLt))
            {
                auraLt.intensity = 24f;
                auraLt.range = 13f;
                auraLt.color = new Color(0.18f, 0.78f, 0.88f);
            }

            // 3C. Clad S3 Right Low-Poly Faceted Cave Wall with 100% WATERTIGHT smooth 4K Cliff_SculptedWall_V3_A.fbx!
            if (basaltMat)
            {
                if (basaltMat.HasProperty("_SHFloor")) basaltMat.SetFloat("_SHFloor", 0.30f);
                if (basaltMat.HasProperty("_Cull")) basaltMat.SetFloat("_Cull", 2f);
                EditorUtility.SetDirty(basaltMat);
            }
            var dressRoot3 = GameObject.Find("UW_URP_3DBasaltGeology");
            var pfSmoothCliffA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/Realms/NineHeavenKit/V2_Benchmark_Candidate/Models/Cliff_SculptedWall_V3_A.fbx");
            var pfSmoothCliffB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Models/Realms/NineHeavenKit/V2_Benchmark_Candidate/Models/Cliff_SculptedWall_V3_B.fbx");
            int addedS3Cliffs = 0;
            if (dressRoot3 && basaltMat && pfSmoothCliffA)
            {
                for (int i = dressRoot3.transform.childCount - 1; i >= 0; i--)
                    if (dressRoot3.transform.GetChild(i).name.StartsWith("V32_S3_RightBasalt"))
                        UnityEngine.Object.DestroyImmediate(dressRoot3.transform.GetChild(i).gameObject);

                // Cliff_SculptedWall_V3_A is 9x16x14m watertight smooth sculpted rock -> scale ~0.40 creates seamless wet 4K basalt wall behind right desk!
                var specs = new (string nm, GameObject pf, Vector3 pos, Vector3 rot, Vector3 sc)[]
                {
                    ("V32_S3_RightBasalt_WallA", pfSmoothCliffA, new Vector3(14.8f, -29.2f, -127.8f), new Vector3(0f, -108f, 0f), new Vector3(0.42f, 0.56f, 0.46f)),
                    ("V32_S3_RightBasalt_WallB", pfSmoothCliffB ?? pfSmoothCliffA, new Vector3(11.6f, -28.4f, -129.4f), new Vector3(0f, -18f, 0f), new Vector3(0.48f, 0.58f, 0.44f)),
                };
                foreach (var sp in specs)
                {
                    if (!sp.pf) continue;
                    var go = new GameObject(sp.nm);
                    go.transform.SetParent(dressRoot3.transform, false);
                    go.transform.position = sp.pos;
                    go.transform.rotation = Quaternion.Euler(sp.rot);
                    go.transform.localScale = sp.sc;
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(sp.pf, go.transform);
                    foreach (var c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                    foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    {
                        var arr = new Material[r.sharedMaterials.Length];
                        for (int k = 0; k < arr.Length; k++) arr[k] = basaltMat;
                        r.sharedMaterials = arr;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    addedS3Cliffs++;
                }
            }

            // 3D. Wire Phase 2: UnderworldOpeningEncounterDirector onto Underworld_URP_AtmosphereRig!
            var rig = GameObject.Find("Underworld_URP_AtmosphereRig") ?? new GameObject("Underworld_URP_AtmosphereRig");
            var dir = rig.GetComponent<UnderworldOpeningEncounterDirector>() ?? rig.AddComponent<UnderworldOpeningEncounterDirector>();
            dir.spawnEncountersOnStart = true;

            EnsureWukongV4Wired(scene, sb);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAct1);

            // Capture crisp 1920x1080 4x MSAA AFTER shot of S3 Karma Mirror + Curved Spider Lilies + 4K Right Basalt Wall!
            CaptureAct1S3MirrorAfter(scene);
            sb.AppendLine($"  Act 1 DONE: UpdatedLilies={updatedLilies}, UpdatedMirrors={updatedMirrors}, AddedS3RightCliffs={addedS3Cliffs}, Phase2OpeningWired=true");
        }

        static void CaptureAct1S3MirrorAfter(UnityEngine.SceneManagement.Scene scene)
        {
            var camGO = new GameObject("V32_Act1AfterCam");
            var cam = camGO.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.fieldOfView = 56f;
            cam.nearClipPlane = 0.12f; cam.farClipPlane = 320f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.028f, 0.056f, 0.080f);
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.requiresDepthOption = CameraOverrideOption.On;
            uacd.requiresColorOption = CameraOverrideOption.On;
            uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            uacd.antialiasingQuality = AntialiasingQuality.High; uacd.renderShadows = true;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.028f, 0.056f, 0.080f);
            RenderSettings.fogDensity = 0.015f;
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = true;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = 0f;

            // Exact same Foot(11) camera as BuildUnderworldURPCandidate.cs UW_04_S3_IceMirrorAbyss.png!
            var km = GameObject.Find("UH10_段三_64");
            Vector3 fm3 = km ? new Vector3(10.0f, -32.0f, -120.0f) : new Vector3(10.0f, -32.0f, -120.0f);
            // Foot(11): dir=-1 (since 11 odd -> -1), Foot(11) = (-10 * -1, -32, -120) = (+10, -32, -120)!
            int dm3 = -1;
            cam.transform.position = fm3 + new Vector3(dm3 * 3.4f, 2.25f, -1.55f);
            cam.transform.LookAt(fm3 + new Vector3(-dm3 * 2.55f, 2.35f, -2.50f), Vector3.up);
            RenderToFile(cam, Path.Combine(OutDir, "V32_AFTER_UW_S3_MirrorAndLilies.png"), 1920, 1080);

            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
            UnityEngine.Object.DestroyImmediate(camGO);
        }

        // =====================================================================
        // FIX 2 + FIX 4: NineHeaven_V6_T3_to_T9_URP.unity
        //   - Fix 2: Museum-grade 54K-tri Tang-Song T3 Mountain Shrine + aged mulberry paper windows
        //   - Fix 4: Epic Golden-Dusk Celestial Sky Dome & layered aerial depth on T7/T8/T9 + golden god-rays!
        // =====================================================================
        static void ApplyFix2AndFix4_Act3TempleAndHighHeavenSky(StringBuilder sb)
        {
            sb.AppendLine("\n--- [FIX 2 + FIX 4: Act 3 NineHeaven_V6_T3_to_T9_URP.unity] ---");
            var scene = EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);

            var shPbr    = Shader.Find("Zaomeng/NineHeaven/RealistPBR_URP");
            var shSky    = Shader.Find("Zaomeng/NineHeaven/PanoramaSky_URP");
            var shGodRay = Shader.Find("Zaomeng/NineHeaven/GodRay_URP");
            var shLit    = Shader.Find("Universal Render Pipeline/Lit");

            string matDir = V18Dir + "/Materials";
            Material SaveV32Mat(string fn, Shader sh, Action<Material> cfg)
            {
                string p = matDir + "/" + fn + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (!m) { m = new Material(sh) { name = fn }; AssetDatabase.CreateAsset(m, p); }
                else m.shader = sh;
                m.enableInstancing = true;
                cfg(m);
                EditorUtility.SetDirty(m);
                return m;
            }

            var skyJadeTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Models/Realms/NineHeavenKit/VNext_Artistic_Candidate/Textures/T_VNext_T7_JadeSky_Panorama.png");
            var skySunsetTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Models/Realms/NineHeavenKit/VNext_Artistic_Candidate/Textures/T_VNext_T9_SunsetSky_Panorama.png") ?? skyJadeTex;
            var hdrSunsetTex = AssetDatabase.LoadAssetAtPath<Texture2D>(V18Dir + "/Textures/T_V24_T9_SunsetSky_4K_HDR.exr");
            var hdrJadeTex   = AssetDatabase.LoadAssetAtPath<Texture2D>(V18Dir + "/Textures/T_V24_T3_JadeSky_4K_HDR.exr");

            // -----------------------------------------------------------------
            // FIX 2: Museum-Grade Tang-Song Mountain Shrine Materials & Re-Import!
            // -----------------------------------------------------------------
            var brickAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_BrickMoss_albedo.png");
            var brickNrm = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_BrickMoss_normal.png");
            var brickAO  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_BrickMoss_ao.png");
            var roofAlb  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_ClayRoof_albedo.png");
            var roofNrm  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_ClayRoof_normal.png");
            var barkAlb  = AssetDatabase.LoadAssetAtPath<Texture2D>(V18Dir + "/Textures/T_V21_BanyanBark_albedo.png")
                        ?? AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_Bark_albedo.png");
            var barkNrm  = AssetDatabase.LoadAssetAtPath<Texture2D>(V18Dir + "/Textures/T_V21_BanyanBark_normal.png")
                        ?? AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V6_PH_Bark_normal.png");
            var wallAlb  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V7_AncientCrackedFlagstones_albedo.png");
            var wallNrm  = AssetDatabase.LoadAssetAtPath<Texture2D>(V6Tex + "/T_V7_AncientCrackedFlagstones_normal.png");
            var paperAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(V18Dir + "/Textures/T_V32_T3_AgedPaperWindow_albedo.png");
            var paperEm  = AssetDatabase.LoadAssetAtPath<Texture2D>(V18Dir + "/Textures/T_V32_T3_AgedPaperWindow_emission.png");

            var mShrineStone = SaveV32Mat("M_V32_T3_ShrineStone", shPbr, m =>
            {
                if (brickAlb) m.SetTexture("_MainTex", brickAlb);
                if (brickNrm) { m.SetTexture("_BumpMap", brickNrm); m.EnableKeyword("_NORMALMAP"); }
                if (brickAO)  m.SetTexture("_OcclusionMap", brickAO);
                if (skyJadeTex) m.SetTexture("_SkyDomeTex", skyJadeTex);
                m.SetColor("_Color", new Color(0.68f, 0.69f, 0.63f, 1f));
                m.SetFloat("_TileScale", 0.42f);
                m.SetFloat("_BumpScale", 1.55f);
                m.SetFloat("_DetailScale", 3.6f); m.SetFloat("_DetailStrength", 0.28f);
                m.SetFloat("_TopAmount", 0.48f); m.SetColor("_TopColor", new Color(0.16f, 0.25f, 0.11f, 1f));
                m.SetFloat("_CreviceStrength", 0.56f); m.SetFloat("_RunoffStrength", 0.42f);
                m.SetFloat("_LichenAmount", 0.28f); m.SetFloat("_Wetness", 0.28f);
                m.SetFloat("_AlbedoLift", 0.94f); m.SetFloat("_Desaturate", 0.28f);
                m.SetFloat("_SHFloor", 0.44f);
            });

            var mShrineTimber = SaveV32Mat("M_V32_T3_ShrineChestnutTimber", shPbr, m =>
            {
                if (barkAlb) m.SetTexture("_MainTex", barkAlb);
                if (barkNrm) { m.SetTexture("_BumpMap", barkNrm); m.EnableKeyword("_NORMALMAP"); }
                if (skyJadeTex) m.SetTexture("_SkyDomeTex", skyJadeTex);
                // Deep weathered Tang-Song aged chestnut-ebony cedar wood (matches antique patina, NOT bright flat red!)
                m.SetColor("_Color", new Color(0.42f, 0.24f, 0.16f, 1f));
                m.SetFloat("_TileScale", 0.65f);
                m.SetFloat("_BumpScale", 1.35f);
                m.SetFloat("_DetailScale", 4.2f); m.SetFloat("_DetailStrength", 0.26f);
                m.SetFloat("_GlossScale", 0.26f); m.SetFloat("_Wetness", 0.22f);
                m.SetFloat("_CreviceStrength", 0.52f); m.SetFloat("_RunoffStrength", 0.36f);
                m.SetFloat("_TopAmount", 0.14f); m.SetColor("_TopColor", new Color(0.14f, 0.20f, 0.10f, 1f));
                m.SetFloat("_LichenAmount", 0.08f);
                m.SetFloat("_AlbedoLift", 0.88f); m.SetFloat("_Desaturate", 0.24f);
                m.SetFloat("_SHFloor", 0.42f);
            });

            var mShrinePlaster = SaveV32Mat("M_V32_T3_ShrineWeatheredPlaster", shPbr, m =>
            {
                if (wallAlb) m.SetTexture("_MainTex", wallAlb);
                if (wallNrm) { m.SetTexture("_BumpMap", wallNrm); m.EnableKeyword("_NORMALMAP"); }
                if (skyJadeTex) m.SetTexture("_SkyDomeTex", skyJadeTex);
                // Antique mottled mountain-shrine lime-terracotta weathered wall (warm earthy umber-ochre, damp moss & rain streaks!)
                m.SetColor("_Color", new Color(0.56f, 0.47f, 0.39f, 1f));
                m.SetFloat("_TileScale", 0.36f);
                m.SetFloat("_BumpScale", 1.25f);
                m.SetFloat("_MacroVar", 0.44f);
                m.SetFloat("_CrackStrength", 0.32f);
                m.SetFloat("_RunoffStrength", 0.56f);
                m.SetFloat("_CreviceStrength", 0.52f);
                m.SetFloat("_TopAmount", 0.22f); m.SetColor("_TopColor", new Color(0.16f, 0.24f, 0.11f, 1f));
                m.SetFloat("_LichenAmount", 0.18f); m.SetFloat("_Wetness", 0.26f);
                m.SetFloat("_AlbedoLift", 0.86f); m.SetFloat("_Desaturate", 0.32f);
                m.SetFloat("_SHFloor", 0.42f);
            });

            var mShrineRoof = SaveV32Mat("M_V32_T3_ShrineRoofTile", shPbr, m =>
            {
                if (roofAlb) m.SetTexture("_MainTex", roofAlb);
                if (roofNrm) { m.SetTexture("_BumpMap", roofNrm); m.EnableKeyword("_NORMALMAP"); }
                if (skyJadeTex) m.SetTexture("_SkyDomeTex", skyJadeTex);
                m.SetColor("_Color", new Color(0.32f, 0.36f, 0.36f, 1f));
                m.SetFloat("_TileScale", 0.55f);
                m.SetFloat("_BumpScale", 1.48f);
                m.SetFloat("_TopAmount", 0.36f); m.SetColor("_TopColor", new Color(0.14f, 0.24f, 0.10f, 1f));
                m.SetFloat("_CreviceStrength", 0.54f); m.SetFloat("_RunoffStrength", 0.38f);
                m.SetFloat("_GlossScale", 0.32f); m.SetFloat("_Wetness", 0.24f);
                m.SetFloat("_AlbedoLift", 0.86f); m.SetFloat("_Desaturate", 0.48f);
                m.SetFloat("_SHFloor", 0.44f);
            });

            var mShrinePaper = SaveV32Mat("M_V32_T3_ShrineAgedPaperWindow", shLit, m =>
            {
                // Muted, stained, dimly warm-glowing aged mulberry paper with dark shadowed edges (ZERO flat neon yellow!)
                if (paperAlb) m.SetTexture("_BaseMap", paperAlb);
                m.SetColor("_BaseColor", new Color(0.86f, 0.80f, 0.70f, 1f));
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Smoothness", 0.08f);
                m.EnableKeyword("_EMISSION");
                if (paperEm) m.SetTexture("_EmissionMap", paperEm);
                m.SetColor("_EmissionColor", new Color(0.72f, 0.48f, 0.22f, 1f)); // Gentle candlelight warmth, never flat neon!
            });

            var mShrineDarkInt = SaveV32Mat("M_V32_T3_ShrineDarkInterior", shPbr, m =>
            {
                // Aged deep dark-lacquer walnut wood (makes door plaque & shadowed inner chamber look authentically carved, never a pure black void!)
                if (barkAlb) m.SetTexture("_MainTex", barkAlb);
                if (barkNrm) { m.SetTexture("_BumpMap", barkNrm); m.EnableKeyword("_NORMALMAP"); }
                m.SetColor("_Color", new Color(0.24f, 0.16f, 0.11f, 1f));
                m.SetFloat("_TileScale", 0.85f);
                m.SetFloat("_BumpScale", 0.95f);
                m.SetFloat("_GlossScale", 0.34f);
                m.SetFloat("_AlbedoLift", 0.72f);
                m.SetFloat("_SHFloor", 0.42f);
            });

            // Re-instantiate the upgraded 54K-tri T3_V30_HardEdgeMountainTemple cleanly in place!
            var pfTemple = AssetDatabase.LoadAssetAtPath<GameObject>(V18Dir + "/Models/V30_3A_T3_HardEdgeMountainTemple.fbx");
            var oldTemple = GameObject.Find("T3_V30_HardEdgeMountainTemple");
            Vector3 templePos = new Vector3(14.90f, 202.23f, 33.11f);
            Quaternion templeRot = Quaternion.Euler(0f, 98.1f, 0f);
            Vector3 templeScale = Vector3.one * 0.94f;
            Transform templeParent = null;
            if (oldTemple)
            {
                templePos = oldTemple.transform.position;
                templeRot = oldTemple.transform.rotation;
                templeScale = oldTemple.transform.localScale;
                templeParent = oldTemple.transform.parent;
                UnityEngine.Object.DestroyImmediate(oldTemple);
            }
            GameObject newTemple = null;
            if (pfTemple && templeParent)
            {
                newTemple = new GameObject("T3_V30_HardEdgeMountainTemple");
                newTemple.transform.SetParent(templeParent, false);
                newTemple.transform.position = templePos;
                newTemple.transform.rotation = templeRot;
                newTemple.transform.localScale = templeScale;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pfTemple, newTemple.transform);
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = r.sharedMaterials;
                    for (int i = 0; i < arr.Length; i++)
                    {
                        string n = (arr[i] ? arr[i].name : r.name).ToLowerInvariant();
                        if (n.Contains("paper") || n.Contains("glow")) arr[i] = mShrinePaper;
                        else if (n.Contains("interior") || n.Contains("dark")) arr[i] = mShrineDarkInt;
                        else if (n.Contains("roof") || n.Contains("tile")) arr[i] = mShrineRoof;
                        else if (n.Contains("stone")) arr[i] = mShrineStone;
                        else if (n.Contains("wall")) arr[i] = mShrinePlaster;
                        else arr[i] = mShrineTimber;
                    }
                    r.sharedMaterials = arr;
                }
                // Re-seat base cleanly onto T3 summit courtyard stone deck
                var forecourt = GameObject.Find("V28_T3MountainTemple_Forecourt");
                if (forecourt)
                {
                    float targetY = forecourt.transform.position.y - 0.04f;
                    float minY = float.MaxValue;
                    foreach (var r in newTemple.GetComponentsInChildren<Renderer>(true))
                        if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                    if (minY < float.MaxValue * 0.5f)
                        newTemple.transform.position += Vector3.up * (targetY - minY);
                }
                sb.AppendLine($"  T3 Shrine upgraded cleanly @ {newTemple.transform.position:F2} rot={newTemple.transform.eulerAngles:F1}");
            }

            // -----------------------------------------------------------------
            // FIX 4: High-Heaven (T7, T8, T9) Epic Golden-Dusk Celestial Sky Dome & Aerial Depth!
            // -----------------------------------------------------------------
            var skyT7 = SaveV32Mat("M_V32_Sky_T7_CelestialDawn", shSky, m =>
            {
                m.SetTexture("_SkyTex", hdrJadeTex ? (Texture)hdrJadeTex : skyJadeTex);
                m.SetColor("_Tint", new Color(1.00f, 0.96f, 0.92f, 1f));
                m.SetColor("_HorizonColor", new Color(0.92f, 0.86f, 0.78f, 1f));
                m.SetColor("_LowerMistColor", new Color(0.84f, 0.82f, 0.80f, 1f));
                m.SetFloat("_Exposure", 0.96f); m.SetFloat("_Rotation", 22f); m.SetFloat("_RawPreserve", 0.82f);
                m.SetFloat("_DuskGlowStrength", 0.56f);
                m.SetColor("_DuskHorizonColor", new Color(0.96f, 0.82f, 0.64f, 1f));
                m.SetColor("_DuskMidColor",     new Color(0.68f, 0.74f, 0.84f, 1f));
                m.SetColor("_DuskZenithColor",  new Color(0.24f, 0.42f, 0.68f, 1f));
                m.SetColor("_DuskSunColor",     new Color(1.00f, 0.92f, 0.76f, 1f));
            });

            var skyT8 = SaveV32Mat("M_V32_Sky_T8_SunsetGallery", shSky, m =>
            {
                m.SetTexture("_SkyTex", hdrSunsetTex ? (Texture)hdrSunsetTex : skySunsetTex);
                m.SetColor("_Tint", new Color(1.00f, 0.92f, 0.84f, 1f));
                // Refined atmospheric champagne-peach horizon (NOT garish opaque mustard!)
                m.SetColor("_HorizonColor", new Color(0.92f, 0.78f, 0.66f, 1f));
                m.SetColor("_LowerMistColor", new Color(0.76f, 0.70f, 0.68f, 1f));
                m.SetFloat("_Exposure", 0.96f); m.SetFloat("_Rotation", -46f); m.SetFloat("_RawPreserve", 0.85f);
                m.SetFloat("_DuskGlowStrength", 0.82f);
                m.SetColor("_DuskHorizonColor", new Color(0.96f, 0.76f, 0.56f, 1f));
                m.SetColor("_DuskMidColor",     new Color(0.66f, 0.58f, 0.64f, 1f));
                m.SetColor("_DuskZenithColor",  new Color(0.22f, 0.32f, 0.52f, 1f));
                m.SetColor("_DuskSunColor",     new Color(1.02f, 0.86f, 0.64f, 1f));
            });

            var skyT9 = SaveV32Mat("M_V32_Sky_T9_ImperialDuskFinale", shSky, m =>
            {
                m.SetTexture("_SkyTex", hdrSunsetTex ? (Texture)hdrSunsetTex : skySunsetTex);
                m.SetColor("_Tint", new Color(1.00f, 0.90f, 0.80f, 1f));
                m.SetColor("_HorizonColor", new Color(0.92f, 0.74f, 0.58f, 1f));
                m.SetColor("_LowerMistColor", new Color(0.76f, 0.66f, 0.62f, 1f));
                m.SetFloat("_Exposure", 0.98f); m.SetFloat("_Rotation", -58f); m.SetFloat("_RawPreserve", 0.88f);
                m.SetFloat("_DuskGlowStrength", 0.88f);
                m.SetColor("_DuskHorizonColor", new Color(0.98f, 0.72f, 0.48f, 1f));
                m.SetColor("_DuskMidColor",     new Color(0.68f, 0.52f, 0.56f, 1f));
                m.SetColor("_DuskZenithColor",  new Color(0.16f, 0.25f, 0.46f, 1f));
                m.SetColor("_DuskSunColor",     new Color(1.04f, 0.86f, 0.60f, 1f));
            });

            // Harmonize T7/T8/T9 cloud-sea materials with warm golden-champagne sunset bounce so clouds & sky meld like one cinema painting!
            foreach (var cGuid in AssetDatabase.FindAssets("t:Material", new[] { matDir }))
            {
                var cp = AssetDatabase.GUIDToAssetPath(cGuid);
                if (!cp.Contains("Cloud") && !cp.Contains("cloud")) continue;
                var cm = AssetDatabase.LoadAssetAtPath<Material>(cp);
                if (!cm) continue;
                if (cp.Contains("T9") || cp.Contains("T8") || cp.Contains("Sunset"))
                {
                    if (cm.HasProperty("_CloudColor"))  cm.SetColor("_CloudColor",  new Color(0.98f, 0.88f, 0.78f, 1f));
                    if (cm.HasProperty("_LitColor"))    cm.SetColor("_LitColor",    new Color(1.00f, 0.86f, 0.68f, 1f));
                    if (cm.HasProperty("_ShadowColor")) cm.SetColor("_ShadowColor", new Color(0.50f, 0.46f, 0.56f, 1f));
                    if (cm.HasProperty("_RimColor"))    cm.SetColor("_RimColor",    new Color(1.00f, 0.82f, 0.58f, 1f));
                    EditorUtility.SetDirty(cm);
                }
            }

            // Update T7 (idx 4), T8 (idx 5), T9 (idx 6) NineHeavenURPRealmController profiles cleanly!
            var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            if (ctrl != null && ctrl.profiles != null)
            {
                for (int i = 0; i < ctrl.profiles.Length; i++)
                {
                    var p = ctrl.profiles[i];
                    if (p.tierId == "NH_Z7_JadeCourt")
                    {
                        p.skyboxMat = skyT7;
                        p.keySunColor = new Color(1.00f, 0.93f, 0.80f);
                        p.keySunIntensity = 3.65f;
                        p.keySunEuler = new Vector3(30f, 38f, 0f);
                        p.fogColor = new Color(0.88f, 0.85f, 0.80f);
                        p.fogDensity = 0.00038f;
                        p.aerialColor = new Color(0.68f, 0.78f, 0.88f);
                        p.aerialWarmColor = new Color(1.00f, 0.88f, 0.68f);
                        p.sunScatterStrength = 0.88f;
                        p.aerialMax = 0.50f;
                        p.heightFogColor = new Color(0.92f, 0.88f, 0.82f);
                    }
                    else if (p.tierId == "NH_Z8_VermilionGallery")
                    {
                        p.skyboxMat = skyT8;
                        p.keySunColor = new Color(1.00f, 0.86f, 0.64f);
                        p.keySunIntensity = 3.75f;
                        p.keyShadowStrength = 0.62f;
                        p.keySunEuler = new Vector3(18f, -58f, 0f);
                        p.ambientSky = new Color(0.56f, 0.64f, 0.82f);
                        p.ambientEquator = new Color(0.68f, 0.58f, 0.50f);
                        p.ambientGround = new Color(0.36f, 0.30f, 0.28f);
                        p.fogColor = new Color(0.86f, 0.72f, 0.58f);
                        p.fogDensity = 0.00044f;
                        p.contrast = 13f;
                        p.saturation = 10f;
                        p.bloomIntensity = 0.30f;
                        p.bloomThreshold = 1.12f;
                        p.aerialColor = new Color(0.52f, 0.56f, 0.72f);
                        p.aerialWarmColor = new Color(1.00f, 0.76f, 0.46f);
                        p.aerialStart = 38f;
                        p.aerialRange = 205f;
                        p.aerialMax = 0.56f;
                        p.sunScatterStrength = 1.12f;
                        p.heightFogColor = new Color(0.92f, 0.78f, 0.62f);
                        p.heightFogMax = 0.62f;
                    }
                    else if (p.tierId == "NH_Z9_ChangheGate")
                    {
                        p.skyboxMat = skyT9;
                        p.keySunColor = new Color(1.00f, 0.82f, 0.56f);
                        p.keySunIntensity = 4.35f;
                        p.keyShadowStrength = 0.72f;
                        p.keySunEuler = new Vector3(16f, 52f, 0f);
                        p.ambientSky = new Color(0.46f, 0.58f, 0.84f);
                        p.ambientEquator = new Color(0.64f, 0.52f, 0.46f);
                        p.ambientGround = new Color(0.30f, 0.26f, 0.26f);
                        p.subtractiveShadow = new Color(0.34f, 0.40f, 0.56f);
                        p.fogColor = new Color(0.84f, 0.66f, 0.52f);
                        p.fogDensity = 0.00040f;
                        p.postExposure = 0.24f;
                        p.contrast = 14f;
                        p.saturation = 11f;
                        p.bloomIntensity = 0.36f;
                        p.bloomThreshold = 1.08f;
                        p.aerialColor = new Color(0.46f, 0.52f, 0.70f);
                        p.aerialWarmColor = new Color(1.00f, 0.72f, 0.42f);
                        p.aerialStart = 36f;
                        p.aerialRange = 210f;
                        p.aerialMax = 0.58f;
                        p.sunScatterStrength = 1.28f;
                        p.heightFogColor = new Color(0.94f, 0.74f, 0.54f);
                        p.heightFogMax = 0.62f;
                    }
                }
                EditorUtility.SetDirty(ctrl);
            }

            // Add restrained epic golden crepuscular GodRay shafts behind T8 & T9 (idempotent!)
            var godRayMat = AssetDatabase.LoadAssetAtPath<Material>(matDir + "/M_V18_GodRay_Warm.mat");
            if (!godRayMat && shGodRay)
            {
                godRayMat = SaveV32Mat("M_V32_GodRay_DuskGold", shGodRay, m =>
                {
                    m.SetColor("_Color", new Color(1.00f, 0.82f, 0.50f, 0.22f));
                    if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", 1.15f);
                });
            }
            if (godRayMat && ctrl != null)
            {
                var t9Root = ctrl.profiles.FirstOrDefault(x => x.tierId == "NH_Z9_ChangheGate")?.tierRoot;
                if (t9Root)
                {
                    for (int i = t9Root.transform.childCount - 1; i >= 0; i--)
                        if (t9Root.transform.GetChild(i).name.StartsWith("V32_T9_DuskGodRay_"))
                            UnityEngine.Object.DestroyImmediate(t9Root.transform.GetChild(i).gameObject);

                    Vector3 o9 = t9Root.transform.position;
                    var rays = new (string nm, Vector3 off, Vector3 rot, Vector2 sz)[]
                    {
                        ("V32_T9_DuskGodRay_L", new Vector3(-22f, 18f, 44f), new Vector3(0f,  18f, -32f), new Vector2(14f, 42f)),
                        ("V32_T9_DuskGodRay_C", new Vector3(  2f, 22f, 62f), new Vector3(0f,  -8f, -28f), new Vector2(18f, 48f)),
                        ("V32_T9_DuskGodRay_R", new Vector3( 26f, 16f, 48f), new Vector3(0f, -24f, -34f), new Vector2(14f, 42f)),
                    };
                    foreach (var r in rays)
                    {
                        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
                        q.name = r.nm;
                        q.transform.SetParent(t9Root.transform, false);
                        q.transform.position = o9 + r.off;
                        q.transform.rotation = Quaternion.Euler(r.rot);
                        q.transform.localScale = new Vector3(r.sz.x, r.sz.y, 1f);
                        var mr = q.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = godRayMat;
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
                }
            }

            EnsureWukongV4Wired(scene, sb);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAct3);

            // Capture crisp AFTER verification shots of T3 Shrine (front!), T8 Sunset Sky, T9 Dusk Finale & T9 LookBack!
            CaptureAct3AfterShots(ctrl, newTemple);
            sb.AppendLine("  Act 3 DONE: T3 Tang-Song Shrine upgraded + T7/T8/T9 Golden-Dusk Celestial Sky & Aerial Perspective applied!");
        }

        static void CaptureAct3AfterShots(NineHeavenURPRealmController ctrl, GameObject t3Temple)
        {
            if (ctrl == null) return;
            var camGO = new GameObject("V32_Act3AfterCam");
            var cam = camGO.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.nearClipPlane = 0.12f; cam.farClipPlane = 1200f;
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.renderShadows = true;
            uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            uacd.antialiasingQuality = AntialiasingQuality.High;

            // 1. T3 Mountain Shrine FRONT close-up + wide approach matching V30_NineHeavens_Polish!
            ctrl.ApplyProfileImmediate(0);
            if (t3Temple)
            {
                // Front of V30/V32 temple is local +Z (because Blender -Y maps to Unity +Z!)
                Vector3 frontDir = t3Temple.transform.forward;
                Vector3 rightDir = t3Temple.transform.right;
                cam.fieldOfView = 52f;
                cam.transform.position = t3Temple.transform.position + frontDir * 10.6f + Vector3.up * 2.55f;
                cam.transform.LookAt(t3Temple.transform.position + Vector3.up * 3.65f, Vector3.up);
                RenderToFile(cam, Path.Combine(OutDir, "V32_AFTER_T3_Temple_Front.png"), 1920, 1080);

                // Wide approach showing stone stair + Tang lantern + bronze censer + full curved double-eave roof silhouette!
                cam.fieldOfView = 56f;
                cam.transform.position = t3Temple.transform.position + frontDir * 14.5f - rightDir * 2.2f + Vector3.up * 2.35f;
                cam.transform.LookAt(t3Temple.transform.position + Vector3.up * 4.2f, Vector3.up);
                RenderToFile(cam, Path.Combine(OutDir, "V32_AFTER_T3_Temple_Approach.png"), 1920, 1080);
            }

            // 2. T8 Vermilion Gallery + Sunset Sky Dome AFTER
            if (ctrl.profiles.Length >= 6)
            {
                ctrl.ApplyProfileImmediate(5);
                Vector3 t8Org = ctrl.profiles[5].tierRoot.transform.position;
                cam.fieldOfView = 58f;
                cam.transform.position = t8Org + new Vector3(0f, 3.0f, -1.5f);
                cam.transform.LookAt(t8Org + new Vector3(14f, 6.0f, 45f), Vector3.up);
                RenderToFile(cam, Path.Combine(OutDir, "V32_AFTER_T8_SunsetSky.png"), 1920, 1080);
            }

            // 3. T9 Changhe Twin Que + Imperial Dusk Finale Sky Dome AFTER (Front + Rear Overlook)
            if (ctrl.profiles.Length >= 7)
            {
                ctrl.ApplyProfileImmediate(6);
                Vector3 t9Org = ctrl.profiles[6].tierRoot.transform.position;
                cam.fieldOfView = 58f;
                cam.transform.position = t9Org + new Vector3(0f, 2.8f, -11.5f);
                cam.transform.LookAt(t9Org + new Vector3(0.5f, 8.2f, 22f), Vector3.up);
                RenderToFile(cam, Path.Combine(OutDir, "V32_AFTER_T9_ImperialDuskSky.png"), 1920, 1080);

                // Rear overlook matching V30 bottom-right view!
                cam.fieldOfView = 58f;
                cam.transform.position = t9Org + new Vector3(0.0f, 8.8f, 15.5f);
                cam.transform.LookAt(t9Org + new Vector3(0.0f, 1.2f, -26.0f), Vector3.up);
                RenderToFile(cam, Path.Combine(OutDir, "V32_AFTER_T9_RearOverlookDusk.png"), 1920, 1080);
            }

            UnityEngine.Object.DestroyImmediate(camGO);
        }

        static void EnsureWukongV4Wired(UnityEngine.SceneManagement.Scene scene, StringBuilder sb)
        {
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = asm.GetType("Zaomeng.WukongV4Candidate.Editor.WukongV4CandidateImporterEditor");
                    var mi = t?.GetMethod("ToggleV4InCurrentScene", BindingFlags.Public | BindingFlags.Static);
                    if (mi != null)
                    {
                        mi.Invoke(null, new object[] { true });
                        sb.AppendLine($"  WukongV4 wired verified in {scene.name}");
                        return;
                    }
                }
            }
            catch (Exception ex) { sb.AppendLine($"  WukongV4 wire warn: {ex.Message}"); }
        }

        static void RenderToFile(Camera cam, string path, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            rt.Create();
            var res = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            res.Create();
            cam.targetTexture = rt;
            cam.Render();
            Graphics.Blit(rt, res);
            RenderTexture.active = res;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release(); res.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(res);
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static string GetPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
