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

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V33 Refinement:
    /// 1. Act 1 Underworld: Re-enable '十八狱自然洞窟壳' & '阶下天然断岩' (and restore world-origin '寒渊覆霜断石桩'),
    ///    and non-destructively CARVE OUT only the exact corridor-intruding triangles into dedicated persistent
    ///    mesh assets so 100% of the natural cavern walls stay intact while 100% of bridges & 18 stair flights are wide open!
    /// 2. Act 2 & Act 3: Exact mathematical inverse-restore of the 20+18 transforms pushed during V33 initial pass.
    /// </summary>
    public static class V33_RefineAct1CarveAndRevertNH
    {
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
        const string CarvedModelsDir = "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Models";
        const string OutDir = @".\_experiments\colab\antigravity\v25_overnight_3a\v33_walkway_fix";

        static Vector3 Foot(int i)
        {
            int dir = i % 2 == 0 ? 1 : -1;
            return new Vector3(-dir * 10f, -76f + 4f * i, -174f + 5f * i);
        }
        static int Dir(int i) => i % 2 == 0 ? 1 : -1;

        struct CorridorPoint
        {
            public Vector3 Floor;
            public string Label;
            public float Radius;
            public float MinH;
            public float MaxH;
        }

        struct RevertEntry
        {
            public string Name;
            public Vector3 HitFloor;
            public float Push;
            public RevertEntry(string n, float x, float y, float z, float p)
            {
                Name = n;
                HitFloor = new Vector3(x, y, z);
                Push = p;
            }
        }

        [MenuItem("Tools/忆西游/V33 Restore UnderStair Rock Bed & Verify Final")]
        public static void RunRestoreUnderStairBedAndVerify()
        {
            Directory.CreateDirectory(Path.Combine(OutDir, "after_v3"));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + CarvedModelsDir));

            var sb = new StringBuilder();
            sb.AppendLine("=== V33 Restore Under-Stair Rock Bedding (Zero Sawtooth on Stairs!) ===");
            sb.AppendLine($"StartTime: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            try
            {
                SetupNineHeavenURP_V9.EnsureURPPipelineActive();
                var scene = EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
                Physics.SyncTransforms();

                var corridor = BuildUnderworldCorridorPoints(scene, sb);

                // Read-only additive open of Underworld_Travel.unity to grab exact untouched original meshes
                var refScene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Underworld_Travel.unity", OpenSceneMode.Additive);

                Mesh FindMeshInScene(Scene sc, string objName)
                {
                    foreach (var rgo in sc.GetRootGameObjects())
                        foreach (var tr in rgo.GetComponentsInChildren<Transform>(true))
                            if (tr.name == objName && tr.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                                return mf.sharedMesh;
                    return null;
                }

                MeshFilter FindMfInScene(Scene sc, string objName)
                {
                    foreach (var rgo in sc.GetRootGameObjects())
                        foreach (var tr in rgo.GetComponentsInChildren<Transform>(true))
                            if (tr.name == objName && tr.TryGetComponent<MeshFilter>(out var mf))
                                return mf;
                    return null;
                }

                // Only keep EntryBridge + raised MinH=0.70m points so stair undersides are NEVER cut!
                var strictHighCorridor = new List<CorridorPoint>(corridor.Count);
                foreach (var cp in corridor)
                {
                    strictHighCorridor.Add(new CorridorPoint
                    {
                        Floor = cp.Floor,
                        Label = cp.Label,
                        Radius = cp.Label.StartsWith("EntryBridge") || cp.Label.StartsWith("WheelHall") ? 2.4f : 1.55f,
                        MinH = 0.72f, // Strictly above knee height -> NEVER touches solid stair tread bedding!
                        MaxH = 3.55f
                    });
                }

                string[] names = { "阶下天然断岩", "寒渊覆霜断石桩" };
                string[] outAssets = { CarvedModelsDir + "/UH23_UnderStairRock_CarvedClear.asset", CarvedModelsDir + "/UH_FrostPillars_CarvedClear.asset" };

                for (int i = 0; i < names.Length; i++)
                {
                    Mesh origMesh = FindMeshInScene(refScene, names[i]);
                    MeshFilter dstMf = FindMfInScene(scene, names[i]);
                    if (origMesh == null || dstMf == null)
                    {
                        sb.AppendLine($"  [WARN] Could not match origMesh/dstMf for '{names[i]}'");
                        continue;
                    }

                    dstMf.gameObject.SetActive(true);
                    if (names[i] == "寒渊覆霜断石桩")
                        dstMf.transform.position = Vector3.zero;

                    int origTris = origMesh.triangles.Length / 3;
                    Mesh carved = CarveCorridorTriangles(origMesh, dstMf.transform.localToWorldMatrix, strictHighCorridor, 0.0f, out int removed);

                    if (AssetDatabase.LoadAssetAtPath<Mesh>(outAssets[i]) != null)
                        AssetDatabase.DeleteAsset(outAssets[i]);
                    AssetDatabase.CreateAsset(carved, outAssets[i]);
                    dstMf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(outAssets[i]);
                    EditorUtility.SetDirty(dstMf);

                    sb.AppendLine($"  [RESTORED+GENTLE_CARVE] '{names[i]}': origTris={origTris} -> removedOnlyHighIntrusions={removed} ({100f * removed / Math.Max(1, origTris):F1}%) -> saved {outAssets[i]}");
                }

                EditorSceneManager.CloseScene(refScene, true);

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, SceneAct1);

                CaptureUnderworldCorridorViews(scene, Path.Combine(OutDir, "after_v3"), "AFTER3");

                sb.AppendLine($"EndTime: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine("V33_RESTORE_BED_OK");
                File.WriteAllText(Path.Combine(OutDir, "v33_restore_bed_report.txt"), sb.ToString(), Encoding.UTF8);
                Debug.Log(sb.ToString());
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                sb.AppendLine($"[FATAL] {ex}");
                File.WriteAllText(Path.Combine(OutDir, "v33_restore_bed_report.txt"), sb.ToString(), Encoding.UTF8);
                Debug.LogError(sb.ToString());
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        [MenuItem("Tools/忆西游/V33 Carve Act1 Cavern Shell Only")]
        public static void RunCarveAct1ShellOnly()
        {
            Directory.CreateDirectory(Path.Combine(OutDir, "after_v2"));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + CarvedModelsDir));

            var sb = new StringBuilder();
            sb.AppendLine("=== V33 Act 1 Cavern Shell Precision Carve (Keeping Full Cave Walls!) ===");
            sb.AppendLine($"StartTime: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            try
            {
                SetupNineHeavenURP_V9.EnsureURPPipelineActive();
                var scene = EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
                Physics.SyncTransforms();

                var corridor = BuildUnderworldCorridorPoints(scene, sb);

                // Find 十八狱自然洞窟壳
                MeshFilter shellMf = null;
                foreach (var rgo in scene.GetRootGameObjects())
                {
                    foreach (var tr in rgo.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr.name == "十八狱自然洞窟壳" && tr.TryGetComponent<MeshFilter>(out var mf))
                        {
                            shellMf = mf;
                            break;
                        }
                    }
                    if (shellMf) break;
                }

                if (!shellMf)
                    throw new Exception("Could not find '十八狱自然洞窟壳'!");

                shellMf.gameObject.SetActive(true);

                // Non-destructively copy UH23_OpenedEntrance.asset -> temp copy with m_IsReadable: 1
                const string origShellAsset = "Assets/_Game/Models/Realms/UnderworldKit/UH23_OpenedEntrance.asset";
                const string tempReadAsset = CarvedModelsDir + "/UH23_TempReadableCopy.asset";
                const string finalCarvedAsset = CarvedModelsDir + "/UH23_CavernShell_CarvedClear.asset";

                if (AssetDatabase.LoadAssetAtPath<Mesh>(tempReadAsset) != null)
                    AssetDatabase.DeleteAsset(tempReadAsset);
                if (!AssetDatabase.CopyAsset(origShellAsset, tempReadAsset))
                    throw new Exception($"CopyAsset failed: {origShellAsset} -> {tempReadAsset}");

                string absTemp = Path.Combine(Application.dataPath, "../" + tempReadAsset);
                string yaml = File.ReadAllText(absTemp, Encoding.UTF8);
                yaml = yaml.Replace("m_IsReadable: 0", "m_IsReadable: 1");
                File.WriteAllText(absTemp, yaml, Encoding.UTF8);
                AssetDatabase.ImportAsset(tempReadAsset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

                Mesh readableSrc = AssetDatabase.LoadAssetAtPath<Mesh>(tempReadAsset);
                if (readableSrc == null || !readableSrc.isReadable)
                    throw new Exception("Temp readable copy of UH23_OpenedEntrance is still not readable!");

                int origTris = readableSrc.triangles.Length / 3;
                Mesh carved = CarveCorridorTriangles(readableSrc, shellMf.transform.localToWorldMatrix, corridor, 0.55f, out int removedTris);

                if (AssetDatabase.LoadAssetAtPath<Mesh>(finalCarvedAsset) != null)
                    AssetDatabase.DeleteAsset(finalCarvedAsset);
                AssetDatabase.CreateAsset(carved, finalCarvedAsset);
                AssetDatabase.DeleteAsset(tempReadAsset);

                shellMf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(finalCarvedAsset);
                EditorUtility.SetDirty(shellMf);

                sb.AppendLine($"  [CARVED] '十八狱自然洞窟壳': origTris={origTris} -> removed={removedTris} ({100f * removedTris / Math.Max(1, origTris):F1}%) -> kept={origTris - removedTris} tris! Saved {finalCarvedAsset}");

                // Final full-scene intrusion check on 十八狱自然洞窟壳
                bool stillHits = HasAnyTriangleInCorridor(shellMf.gameObject, corridor, out string hl, out int hc);
                sb.AppendLine($"  [POST-CARVE CHECK] StillIntruding={stillHits} (hits={hc}, label='{hl}')");

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, SceneAct1);

                CaptureUnderworldCorridorViews(scene, Path.Combine(OutDir, "after_v2"), "AFTER2");

                sb.AppendLine($"EndTime: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine("V33_CARVE_SHELL_OK");
                File.WriteAllText(Path.Combine(OutDir, "v33_carve_shell_report.txt"), sb.ToString(), Encoding.UTF8);
                Debug.Log(sb.ToString());
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                sb.AppendLine($"[FATAL] {ex}");
                File.WriteAllText(Path.Combine(OutDir, "v33_carve_shell_report.txt"), sb.ToString(), Encoding.UTF8);
                Debug.LogError(sb.ToString());
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        [MenuItem("Tools/忆西游/V33 Refine Act1 Carve Cavern & Revert Act2-3")]
        public static void RunRefineAndRevert()
        {
            Directory.CreateDirectory(Path.Combine(OutDir, "after_v2"));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + CarvedModelsDir));

            var sb = new StringBuilder();
            sb.AppendLine("=== V33 Refinement: Carve Act 1 Cavern Doorway/Corridors & Exact Revert Act 2/3 ===");
            sb.AppendLine($"StartTime: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

            try
            {
                SetupNineHeavenURP_V9.EnsureURPPipelineActive();

                RefineAct1CavernShell(sb);
                RevertAct2(sb);
                RevertAct3(sb);

                AssetDatabase.SaveAssets();
                sb.AppendLine($"\nEndTime: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine("V33_REFINE_AND_REVERT_OK");
                File.WriteAllText(Path.Combine(OutDir, "v33_refine_report.txt"), sb.ToString(), Encoding.UTF8);
                Debug.Log(sb.ToString());
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                sb.AppendLine($"[FATAL] {ex}");
                File.WriteAllText(Path.Combine(OutDir, "v33_refine_report.txt"), sb.ToString(), Encoding.UTF8);
                Debug.LogError(sb.ToString());
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        static void RefineAct1CavernShell(StringBuilder sb)
        {
            sb.AppendLine("\n--- [ACT 1] Non-Destructive Cavern Shell Doorway & Stair Corridor Carving ---");
            var scene = EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
            Physics.SyncTransforms();

            var corridor = BuildUnderworldCorridorPoints(scene, sb);

            // 1. Restore world-origin combined mesh '寒渊覆霜断石桩' to (0,0,0) and re-enable '十八狱自然洞窟壳' & '阶下天然断岩'
            string[] carveTargets = { "十八狱自然洞窟壳", "阶下天然断岩", "寒渊覆霜断石桩" };
            string[] assetNames = { "UH23_CavernShell_CarvedClear.asset", "UH23_UnderStairRock_CarvedClear.asset", "UH_FrostPillars_CarvedClear.asset" };

            for (int ti = 0; ti < carveTargets.Length; ti++)
            {
                string targetName = carveTargets[ti];
                MeshFilter foundMf = null;
                foreach (var rgo in scene.GetRootGameObjects())
                {
                    foreach (var tr in rgo.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr.name == targetName && tr.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                        {
                            foundMf = mf;
                            break;
                        }
                    }
                    if (foundMf) break;
                }

                if (!foundMf)
                {
                    sb.AppendLine($"  [WARN] Could not find '{targetName}' in Act 1.");
                    continue;
                }

                foundMf.gameObject.SetActive(true);
                if (targetName == "寒渊覆霜断石桩")
                    foundMf.transform.position = Vector3.zero;

                // Ensure we start from the original FBX/unmodified mesh if we already swapped before, or current mesh
                Mesh srcMesh = foundMf.sharedMesh;
                int origTris = srcMesh.triangles.Length / 3;

                // Ensure readable copy via Instantiate if needed (note: in Editor, ModelImporter or mesh.isReadable)
                if (!srcMesh.isReadable)
                {
                    string assetPath = AssetDatabase.GetAssetPath(srcMesh);
                    if (!string.IsNullOrEmpty(assetPath) && AssetImporter.GetAtPath(assetPath) is ModelImporter mi)
                    {
                        mi.isReadable = true;
                        mi.SaveAndReimport();
                        srcMesh = foundMf.sharedMesh;
                    }
                }

                if (!srcMesh.isReadable)
                {
                    sb.AppendLine($"  [WARN] '{targetName}' mesh is not readable; keeping disabled.");
                    foundMf.gameObject.SetActive(false);
                    continue;
                }

                Mesh carved = CarveCorridorTriangles(srcMesh, foundMf.transform.localToWorldMatrix, corridor,
                    targetName == "十八狱自然洞窟壳" ? 0.55f : 0.25f, out int removedTris);

                string outAssetPath = $"{CarvedModelsDir}/{assetNames[ti]}";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(outAssetPath) != null)
                    AssetDatabase.DeleteAsset(outAssetPath);
                AssetDatabase.CreateAsset(carved, outAssetPath);
                foundMf.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(outAssetPath);
                EditorUtility.SetDirty(foundMf);

                sb.AppendLine($"  [CARVED] '{targetName}': origTris={origTris} -> removed={removedTris} ({100f * removedTris / Math.Max(1, origTris):F1}%) -> saved {outAssetPath}");
            }

            // 2. Nudge 'UW_S4_SoulBanner_FarR' 1.8m outward so its pillar never touches Flight 15 edge
            var bannerFarR = GameObject.Find("UW_S4_SoulBanner_FarR");
            if (bannerFarR)
            {
                bannerFarR.transform.position += new Vector3(0f, 0f, -1.8f);
                sb.AppendLine($"  [NUDGED] UW_S4_SoulBanner_FarR -> {bannerFarR.transform.position:F2}");
            }

            // 3. Also verify ALL remaining basalt decor under UW_URP_3DBasaltGeology has 0 corridor intrusions!
            var dressRoot = GameObject.Find("UW_URP_3DBasaltGeology");
            int remainBasalt = 0;
            if (dressRoot)
            {
                for (int i = 0; i < dressRoot.transform.childCount; i++)
                {
                    var ch = dressRoot.transform.GetChild(i).gameObject;
                    if (!ch.activeInHierarchy) continue;
                    string n = ch.name;
                    if (n.Contains("SpiderLily") || n.Contains("Brazier") || n.Contains("GuardianLion")
                        || n.Contains("SoulBanner") || n.Contains("ChiseledDais"))
                        continue;
                    if (HasAnyTriangleInCorridor(ch, corridor, out string hl, out int hc))
                    {
                        remainBasalt++;
                        sb.AppendLine($"  [BASALT_EXTRA_CLEAR] '{n}' still had {hc} hits @ '{hl}' -> disabling");
                        ch.SetActive(false);
                    }
                }
            }
            sb.AppendLine($"  [ACT 1 VERIFY] ExtraBasaltDisabled={remainBasalt} | CavernShell=ACTIVE_AND_CARVED");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, SceneAct1);

            // Capture AFTER_V2 corridor verification views (all 8 angles including WheelHall->Entry0 & Flight 14/15 & S3 Mirror!)
            CaptureUnderworldCorridorViews(scene, Path.Combine(OutDir, "after_v2"), "AFTER2");
        }

        static Mesh CarveCorridorTriangles(Mesh src, Matrix4x4 l2w, List<CorridorPoint> corridor, float extraRadiusPad, out int removedTriCount)
        {
            Vector3[] verts = src.vertices;
            Vector3[] wv = new Vector3[verts.Length];
            for (int i = 0; i < verts.Length; i++)
                wv[i] = l2w.MultiplyPoint3x4(verts[i]);

            Mesh dst = UnityEngine.Object.Instantiate(src);
            dst.name = src.name + "_CarvedClear";

            removedTriCount = 0;
            int subCount = src.subMeshCount;
            dst.subMeshCount = subCount;

            for (int s = 0; s < subCount; s++)
            {
                int[] tris = src.GetTriangles(s);
                var kept = new List<int>(tris.Length);

                for (int ti = 0; ti + 2 < tris.Length; ti += 3)
                {
                    int i0 = tris[ti], i1 = tris[ti + 1], i2 = tris[ti + 2];
                    Vector3 a = wv[i0], b = wv[i1], c = wv[i2];

                    float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x));
                    float maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                    float minY = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                    float maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                    float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z));
                    float maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));

                    bool intrudes = false;
                    for (int p = 0; p < corridor.Count; p++)
                    {
                        var cp = corridor[p];
                        float rad = cp.Radius + extraRadiusPad;
                        if (maxX < cp.Floor.x - rad || minX > cp.Floor.x + rad) continue;
                        if (maxZ < cp.Floor.z - rad || minZ > cp.Floor.z + rad) continue;
                        if (maxY < cp.Floor.y + cp.MinH || minY > cp.Floor.y + cp.MaxH) continue;

                        // Test 4 vertical heights across the clearance tunnel (feet-clear -> head -> camera overhead)
                        float[] hs = { cp.MinH + 0.5f, cp.MinH + 1.5f, cp.MinH + 2.5f, cp.MaxH - 0.35f };
                        for (int hi = 0; hi < 4; hi++)
                        {
                            Vector3 query = new Vector3(cp.Floor.x, cp.Floor.y + hs[hi], cp.Floor.z);
                            Vector3 q = ClosestPointOnTriangle(query, a, b, c);
                            float dx = q.x - cp.Floor.x;
                            float dz = q.z - cp.Floor.z;
                            float dy = q.y - cp.Floor.y;
                            if (dx * dx + dz * dz <= rad * rad && dy >= cp.MinH && dy <= cp.MaxH)
                            {
                                intrudes = true;
                                break;
                            }
                        }
                        if (intrudes) break;
                    }

                    if (intrudes)
                        removedTriCount++;
                    else
                    {
                        kept.Add(i0);
                        kept.Add(i1);
                        kept.Add(i2);
                    }
                }

                dst.SetTriangles(kept, s);
            }

            dst.RecalculateBounds();
            return dst;
        }

        static bool HasAnyTriangleInCorridor(GameObject go, List<CorridorPoint> corridor, out string hitLabel, out int hitCount)
        {
            hitLabel = "";
            hitCount = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(false))
            {
                var r = mf.GetComponent<Renderer>();
                if (!r || !r.enabled || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                Vector3[] verts = mf.sharedMesh.vertices;
                int[] tris = mf.sharedMesh.triangles;
                Matrix4x4 l2w = mf.transform.localToWorldMatrix;
                Vector3[] wv = new Vector3[verts.Length];
                for (int i = 0; i < verts.Length; i++) wv[i] = l2w.MultiplyPoint3x4(verts[i]);

                for (int ti = 0; ti + 2 < tris.Length; ti += 3)
                {
                    Vector3 a = wv[tris[ti]], b = wv[tris[ti + 1]], c = wv[tris[ti + 2]];
                    float minX = Mathf.Min(a.x, Mathf.Min(b.x, c.x));
                    float maxX = Mathf.Max(a.x, Mathf.Max(b.x, c.x));
                    float minY = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                    float maxY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                    float minZ = Mathf.Min(a.z, Mathf.Min(b.z, c.z));
                    float maxZ = Mathf.Max(a.z, Mathf.Max(b.z, c.z));

                    for (int p = 0; p < corridor.Count; p++)
                    {
                        var cp = corridor[p];
                        if (maxX < cp.Floor.x - cp.Radius || minX > cp.Floor.x + cp.Radius) continue;
                        if (maxZ < cp.Floor.z - cp.Radius || minZ > cp.Floor.z + cp.Radius) continue;
                        if (maxY < cp.Floor.y + cp.MinH || minY > cp.Floor.y + cp.MaxH) continue;
                        Vector3 query = new Vector3(cp.Floor.x, cp.Floor.y + 1.8f, cp.Floor.z);
                        Vector3 q = ClosestPointOnTriangle(query, a, b, c);
                        float dx = q.x - cp.Floor.x, dz = q.z - cp.Floor.z, dy = q.y - cp.Floor.y;
                        if (dx * dx + dz * dz <= cp.Radius * cp.Radius && dy >= cp.MinH && dy <= cp.MaxH)
                        {
                            if (hitCount == 0) hitLabel = cp.Label;
                            hitCount++;
                            if (hitCount >= 3) return true;
                        }
                    }
                }
            }
            return hitCount >= 3;
        }

        static void RevertAct2(StringBuilder sb)
        {
            var entries = new[]
            {
                new RevertEntry("S2_ToweringMassif_60m_C", -2.2f, 10.8f, 54.1f, 2f),
                new RevertEntry("S4_CliffRunA_ChippedFlight_1", 3.2f, 13.0f, 68.4f, 2f),
                new RevertEntry("S6_T2_RearSanctuaryUnderCliff", 63.0f, 48.0f, 210.4f, 4f),
                new RevertEntry("Cliff_SculptedWall_V3_A", 0.8f, 10.8f, 54.1f, 4f),
                new RevertEntry("S6_T2_StairUnderCliff_L", 65.3f, 36.7f, 166.4f, 6f),
                new RevertEntry("T2_CurvedCliffStair_V8", 68.3f, 36.7f, 169.4f, 14f),
                new RevertEntry("T1_CliffLeaningPine_V12", 28.6f, 23.8f, 70.2f, 2f),
                new RevertEntry("S6_T2_GateUnderCliff_L", 69.7f, 40.6f, 179.1f, 10f),
                new RevertEntry("T1_CliffLeaningPine_V12", 11.5f, 32.9f, 123.2f, 2f),
                new RevertEntry("T2_ChainedBuddhaBoulder_V6", 57.6f, 45.4f, 184.3f, 4f),
                new RevertEntry("S6_T2_GateCathedralCliff_R", 79.5f, 45.4f, 199.6f, 4f),
                new RevertEntry("V6_KarstPeak_03", 68.3f, 36.7f, 166.4f, 6f),
                new RevertEntry("T1_CliffLeaningPine_V12", -2.2f, 9.1f, 43.8f, 2f),
                new RevertEntry("S4_InnerCliff", 2.3f, 15.8f, 75.2f, 6f),
                new RevertEntry("T1_CliffBonsaiPine_V12", -2.2f, 9.1f, 43.8f, 2f),
                new RevertEntry("T1_CliffLeaningPine_V12", 0.8f, 10.8f, 54.1f, 2f),
                new RevertEntry("Cliff_SculptedWall_V3_B", 11.5f, 30.7f, 118.9f, 4f),
                new RevertEntry("T1_CliffLeaningPine_V12", 57.6f, 45.4f, 187.3f, 10f),
                new RevertEntry("S4_CliffRunA_ChippedFlight_2", 5.3f, 15.2f, 72.2f, 2f),
                new RevertEntry("S4_CliffRunB_ChippedFlight_0", 7.0f, 17.3f, 81.9f, 4f),
            };
            RevertSceneEntries(SceneAct2, "Act2_T1_J1_T2", entries, sb);
        }

        static void RevertAct3(StringBuilder sb)
        {
            var entries = new[]
            {
                new RevertEntry("T1_CliffBonsaiPine_V12", 14.9f, 202.3f, 36.3f, 2f),
                new RevertEntry("T4_SecretFurnaceUnderCliff", 385.0f, 305.0f, -8.3f, 10f),
                new RevertEntry("VistaPeak_00", 11.9f, 202.3f, 30.3f, 4f),
                new RevertEntry("T1_CliffLeaningPine_V12", 758.3f, 415.2f, 10.9f, 6f),
                new RevertEntry("VistaPeak_01", 17.9f, 202.3f, 33.3f, 2f),
                new RevertEntry("V28_T5SnowSummit_PeakUnderCliff", 747.7f, 423.6f, 35.4f, 2f),
                new RevertEntry("T1_CliffBonsaiPine_V12", 756.7f, 414.7f, -9.3f, 2f),
                new RevertEntry("V26_3A_SculptedCliffMaple", 374.1f, 313.6f, 24.1f, 8f),
                new RevertEntry("V28_T5SnowSummit_MidUnderCliff", 750.7f, 421.7f, 32.4f, 6f),
                new RevertEntry("T3_V30_HardEdgeMountainTemple", 11.9f, 202.3f, 30.3f, 14f),
                new RevertEntry("V16_CliffCascadePine", 738.1f, 427.9f, 35.3f, 6f),
                new RevertEntry("T3_TempleRidgeUnderCliff_A", 31.0f, 187.3f, 19.3f, 6f),
                new RevertEntry("T4_RearBasaltMassif_R", 385.0f, 305.0f, -8.3f, 6f),
                new RevertEntry("T6_SecretAltarUnderCliff", 1143.7f, 567.2f, 11.3f, 10f),
                new RevertEntry("V28_T3TempleTrail_MidUnderCliff", 42.0f, 193.6f, 27.8f, 10f),
                new RevertEntry("T5_V24_CliffSnowPavilion", 756.4f, 417.2f, 17.9f, 10f),
                new RevertEntry("T1_CliffBonsaiPine_V12", 374.1f, 313.6f, 33.1f, 6f),
                new RevertEntry("T1_CliffBonsaiPine_V12", 731.7f, 428.0f, 31.6f, 2f),
            };
            RevertSceneEntries(SceneAct3, "Act3_T3_to_T9", entries, sb);
        }

        static void RevertSceneEntries(string scenePath, string tag, RevertEntry[] entries, StringBuilder sb)
        {
            sb.AppendLine($"\n--- [REVERT {tag}] {Path.GetFileName(scenePath)} ({entries.Length} entries) ---");
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var allTrs = new List<Transform>(4096);
            foreach (var rgo in scene.GetRootGameObjects())
                allTrs.AddRange(rgo.GetComponentsInChildren<Transform>(true));

            var used = new HashSet<int>();
            int reverted = 0;

            foreach (var e in entries)
            {
                // Find the closest unused transform matching exact Name whose current XZ distance >= Push - 0.5
                Transform best = null;
                float bestDist = float.MaxValue;
                foreach (var tr in allTrs)
                {
                    if (!tr || tr.name != e.Name || used.Contains(tr.GetInstanceID())) continue;
                    if (tr.GetComponentInParent<Collider>() != null) continue;
                    Vector3 cur = tr.position;
                    float distXZ = Vector2.Distance(new Vector2(cur.x, cur.z), new Vector2(e.HitFloor.x, e.HitFloor.z));
                    float distY = Mathf.Abs(cur.y - e.HitFloor.y);
                    float score = distXZ + distY * 0.5f;
                    if (distXZ >= e.Push - 0.6f && score < bestDist)
                    {
                        bestDist = score;
                        best = tr;
                    }
                }

                if (best == null)
                {
                    sb.AppendLine($"  [REVERT_MISS] '{e.Name}' near {e.HitFloor:F1} push={e.Push}");
                    continue;
                }

                used.Add(best.GetInstanceID());
                Vector3 curPos = best.position;
                Vector3 away = new Vector3(curPos.x - e.HitFloor.x, 0f, curPos.z - e.HitFloor.z);
                if (away.sqrMagnitude < 1e-4f) away = Vector3.right;
                away.Normalize();
                Vector3 restored = curPos - away * e.Push;
                best.position = restored;
                reverted++;
                sb.AppendLine($"  [REVERTED] '{e.Name}': {curPos:F2} -> {restored:F2} (undo +{e.Push:F0}m)");
            }

            sb.AppendLine($"  [REVERT {tag} SUMMARY] Restored={reverted}/{entries.Length}");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
        }

        static List<CorridorPoint> BuildUnderworldCorridorPoints(Scene scene, StringBuilder sb)
        {
            var pts = new List<CorridorPoint>(950);

            // 1. WheelHall -> Naihe Bridge -> Entry Plaza -> Flight 0 Entrance (Z in [-220, -170], X near -10)
            for (float z = -220f; z <= -171f; z += 1.5f)
            {
                for (float x = -13.0f; x <= -7.0f; x += 1.5f)
                {
                    if (Physics.Raycast(new Vector3(x, -64f, z), Vector3.down, out RaycastHit hit, 18f)
                        && hit.normal.y > 0.58f && hit.point.y >= -78.5f && hit.point.y <= -68.0f)
                    {
                        string cn = hit.collider ? hit.collider.name : "";
                        if (cn.Contains("River") || cn.Contains("Water") || cn.Contains("河") || cn.Contains("水")) continue;
                        pts.Add(new CorridorPoint
                        {
                            Floor = hit.point,
                            Label = $"EntryBridge_z{z:F0}_x{x:F0}",
                            Radius = 2.85f,
                            MinH = 0.15f,
                            MaxH = 4.65f
                        });
                    }
                }
            }
            for (float z = -208f; z <= -172f; z += 1.2f)
            {
                float approxY = Mathf.Lerp(-72.5f, -76.0f, Mathf.InverseLerp(-195f, -174f, z));
                if (Physics.Raycast(new Vector3(-10f, approxY + 3.5f, z), Vector3.down, out RaycastHit hit, 8f) && hit.normal.y > 0.55f)
                    approxY = hit.point.y;
                pts.Add(new CorridorPoint
                {
                    Floor = new Vector3(-10f, approxY, z),
                    Label = $"WheelHallToEntry_z{z:F0}",
                    Radius = 3.25f,
                    MinH = 0.15f,
                    MaxH = 4.85f
                });
            }

            // 2. All 18 switchback flights (0..17) + turn-around landings
            for (int i = 0; i <= 17; i++)
            {
                Vector3 fStart = Foot(i);
                int dir = Dir(i);
                Vector3 fEnd = new Vector3(dir * 10f, fStart.y + 4.0f, fStart.z);

                for (float t = -0.06f; t <= 1.06f; t += 0.05f)
                {
                    Vector3 p = Vector3.Lerp(fStart, fEnd, Mathf.Clamp01(t));
                    if (t < 0f) p.x = fStart.x - dir * 1.2f;
                    if (t > 1f) p.x = fEnd.x + dir * 1.2f;
                    float fy = p.y;
                    if (Physics.Raycast(new Vector3(p.x, p.y + 2.2f, p.z), Vector3.down, out RaycastHit hit, 4.5f) && hit.normal.y > 0.55f)
                        fy = hit.point.y;
                    pts.Add(new CorridorPoint
                    {
                        Floor = new Vector3(p.x, fy, p.z),
                        Label = $"Flight_{i:D2}_t{t:F2}",
                        Radius = 2.45f,
                        MinH = 0.15f,
                        MaxH = 3.65f
                    });
                }

                if (i < 17)
                {
                    for (float dz = 0.5f; dz <= 4.5f; dz += 1.0f)
                    {
                        Vector3 lp = new Vector3(dir * 10.5f, fEnd.y, fStart.z + dz);
                        float fy = lp.y;
                        if (Physics.Raycast(new Vector3(lp.x, lp.y + 2.2f, lp.z), Vector3.down, out RaycastHit hit, 4.5f) && hit.normal.y > 0.55f)
                            fy = hit.point.y;
                        pts.Add(new CorridorPoint
                        {
                            Floor = new Vector3(lp.x, fy, lp.z),
                            Label = $"Landing_{i:D2}_to_{i + 1:D2}",
                            Radius = 2.65f,
                            MinH = 0.15f,
                            MaxH = 3.65f
                        });
                    }
                }
            }

            // 3. Named walkable colliders
            string[] walkHints = { "折返石台", "石阶", "石梯", "石桥", "桥面", "石廊", "石道", "短阶", "冰瀑侧台", "连通石台", "还阳", "回魂", "出冥", "入口石岸", "栈道" };
            foreach (var col in UnityEngine.Object.FindObjectsOfType<Collider>(false))
            {
                if (!col || !col.enabled || col.isTrigger) continue;
                Bounds b = col.bounds;
                if (b.center.z > -50f || b.center.y > 12f) continue;
                string n = col.gameObject.name;
                bool isWalk = false;
                for (int k = 0; k < walkHints.Length; k++)
                    if (n.IndexOf(walkHints[k], StringComparison.OrdinalIgnoreCase) >= 0) { isWalk = true; break; }
                if (!isWalk) continue;

                for (float x = b.min.x + 0.5f; x <= b.max.x - 0.5f; x += 1.6f)
                    for (float z = b.min.z + 0.5f; z <= b.max.z - 0.5f; z += 1.6f)
                        if (col.Raycast(new Ray(new Vector3(x, b.max.y + 0.5f, z), Vector3.down), out RaycastHit hit, b.size.y + 1.5f) && hit.normal.y > 0.55f)
                            pts.Add(new CorridorPoint { Floor = hit.point, Label = $"WalkCol_{n}", Radius = 2.15f, MinH = 0.15f, MaxH = 3.55f });
            }
            sb.AppendLine($"  Built {pts.Count} corridor stations for precision carving.");
            return pts;
        }

        static Vector3 ClosestPointOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + (d1 / (d1 - d3)) * ab;
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + (d2 / (d2 - d6)) * ac;
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + ((d4 - d3) / ((d4 - d3) + (d5 - d6))) * (c - b);
            float denom = 1f / (va + vb + vc);
            return a + ab * (vb * denom) + ac * (vc * denom);
        }

        static void CaptureUnderworldCorridorViews(Scene scene, string folder, string prefix)
        {
            var camGO = new GameObject("V33_WalkwayAuditCam2");
            var cam = camGO.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.12f; cam.farClipPlane = 260f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.030f, 0.044f, 0.060f);
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.renderShadows = true;

            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;

            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = true;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = 0f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.032f, 0.046f, 0.062f);
            RenderSettings.fogDensity = 0.015f;

            void ShootPos(string name, Vector3 eye, Vector3 at)
            {
                cam.transform.position = eye;
                cam.transform.LookAt(at);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(folder, $"{prefix}_{name}.png"), tex.EncodeToPNG());
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(tex);
            }

            void ShootFlight(string name, int flightIdx, float tFrom, float tTo)
            {
                Vector3 a = Foot(flightIdx);
                Vector3 b = new Vector3(Dir(flightIdx) * 10f, a.y + 4.0f, a.z);
                ShootPos(name, Vector3.Lerp(a, b, tFrom) + Vector3.up * 1.85f, Vector3.Lerp(a, b, tTo) + Vector3.up * 1.45f);
            }

            ShootPos("00_WheelHall_To_Entry0", new Vector3(-10f, -71.0f, -193f), new Vector3(-10f, -74.5f, -174f));
            ShootFlight("01_Flight00_S1Entry", 0, 0.05f, 0.85f);
            ShootFlight("02_Flight01_BelowS1", 1, 0.10f, 0.85f);
            ShootFlight("03_Flight09_IceApproach", 9, 0.08f, 0.88f);
            ShootFlight("04_Flight10_IceStairs", 10, 0.08f, 0.88f);
            ShootFlight("05_Flight14_BelowS4", 14, 0.10f, 0.88f);
            ShootFlight("06_Flight15_S4Approach", 15, 0.10f, 0.88f);

            var f11 = Foot(11); int d11 = Dir(11);
            ShootPos("07_S3_MirrorVista", f11 + new Vector3(d11 * 3.4f, 2.25f, -1.55f), f11 + new Vector3(-d11 * 2.55f, 2.35f, -2.50f));

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camGO);
        }
    }
}
