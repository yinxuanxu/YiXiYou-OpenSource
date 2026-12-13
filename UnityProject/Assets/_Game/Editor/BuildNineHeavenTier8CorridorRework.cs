using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier8CorridorRework
    {
        const string Tier8Dir = "Assets/_Game/Models/Realms/NineHeavenKit/Tier8";
        const string CandDir  = Tier8Dir + "/CorridorRework_Candidate";
        const string SourceScene = Tier8Dir + "/Tier8_ArtTrial.unity";
        const string TargetScene = CandDir + "/Tier8_CorridorRework_Candidate.unity";

        static readonly string[] MatPrefixes =
        {
            "T9_AG_StonePlinth",
            "T9_AG_RedWood",
            "T8_AG_CeladonTile",
            "T9_AG_AgedGold",
            "T9_AG_OrnamentAtlas",
            "T8_AG_JadeLantern",
        };

        static readonly string[] MatNames =
        {
            "M_T8_AG_StonePlinth",
            "M_T8_AG_RedWood",
            "M_T8_AG_CeladonTile",
            "M_T8_AG_AgedGold",
            "M_T8_AG_OrnamentAtlas",
            "M_T8_AG_JadeLantern",
        };

        static readonly float[] GlossScales = { 0.36f, 0.54f, 0.62f, 0.78f, 0.44f, 0.70f };
        static readonly float[] BumpScales  = { 0.96f, 0.92f, 1.00f, 0.85f, 1.02f, 0.65f };
        static readonly float[] OccScales   = { 0.48f, 0.42f, 0.48f, 0.38f, 0.48f, 0.20f };

        [Serializable]
        class ViewSpec
        {
            public string id;
            public Vector3 position;
            public Vector3 target;
            public float fov;
        }

        [Serializable]
        class Layout
        {
            public Vector3[] road;
            public Vector3[] branch;
            public ViewSpec[] views;
        }

        [MenuItem("Zaomeng/NineHeaven/Build Tier 8 Corridor Rework Candidate")]
        public static void Run()
        {
            string projectRoot = Path.GetFullPath("..");
            string expRoot = Path.Combine(projectRoot, "_experiments", "colab", "antigravity", "t8_corridor_rework");
            string outDir = Path.Combine(expRoot, "unity_verify");
            Directory.CreateDirectory(outDir);

            string absCand = Path.GetFullPath(CandDir);
            string absTex = Path.Combine(absCand, "Textures");
            Directory.CreateDirectory(absTex);

            foreach (var name in new[] { "T8_AG_CorridorBay", "T8_AG_CorridorGate", "T8_AG_OctagonHub", "T8_AG_PavilionColumn", "T8_AG_PavilionRail" })
                File.Copy(Path.Combine(expRoot, "models", name + ".fbx"), Path.Combine(absCand, name + ".fbx"), true);

            foreach (var prefix in MatPrefixes)
                foreach (var suf in new[] { "_albedo.png", "_normal.png", "_ao.png", "_metallic_smoothness.png" })
                    File.Copy(Path.Combine(expRoot, "textures", prefix + suf), Path.Combine(absTex, prefix + suf), true);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Build 6 Unity Built-in RP Standard PBR materials (Celadon Tile + Glowing Jade Lantern + Shared Wood/Stone/Gold/Atlas)
            var materials = new Material[MatPrefixes.Length];
            for (int i = 0; i < MatPrefixes.Length; i++)
            {
                string p = CandDir + "/Textures/" + MatPrefixes[i];
                var alb = ConfigureTex(p + "_albedo.png", true, false);
                var nrm = ConfigureTex(p + "_normal.png", false, true);
                var ao  = ConfigureTex(p + "_ao.png", false, false);
                var ms  = ConfigureTex(p + "_metallic_smoothness.png", false, false);

                string matPath = $"{CandDir}/{MatNames[i]}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mat)
                {
                    mat = new Material(Shader.Find("Standard"));
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                mat.shader = Shader.Find("Standard");
                mat.SetColor("_Color", Color.white);
                mat.mainTexture = alb;
                mat.SetTexture("_BumpMap", nrm);
                mat.SetTexture("_MetallicGlossMap", ms);
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetFloat("_BumpScale", BumpScales[i]);
                mat.SetFloat("_GlossMapScale", GlossScales[i]);
                mat.SetFloat("_OcclusionStrength", OccScales[i]);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_METALLICGLOSSMAP");
                if (i == 5) // Glowing Celadon-Jade Lantern!
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", alb);
                    mat.SetColor("_EmissionColor", new Color(0.65f, 0.90f, 0.78f) * 1.15f);
                }
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                materials[i] = mat;
            }

            var bayPrefab  = BuildPrefab(CandDir + "/T8_AG_CorridorBay.fbx",    CandDir + "/T8_AG_CorridorBay.prefab",    materials);
            var gatePrefab = BuildPrefab(CandDir + "/T8_AG_CorridorGate.fbx",   CandDir + "/T8_AG_CorridorGate.prefab",   materials);
            var octPrefab  = BuildPrefab(CandDir + "/T8_AG_OctagonHub.fbx",     CandDir + "/T8_AG_OctagonHub.prefab",     materials);
            var colPrefab  = BuildPrefab(CandDir + "/T8_AG_PavilionColumn.fbx", CandDir + "/T8_AG_PavilionColumn.prefab", materials);
            var railPrefab = BuildPrefab(CandDir + "/T8_AG_PavilionRail.fbx",   CandDir + "/T8_AG_PavilionRail.prefab",   materials);
            AssetDatabase.SaveAssets();

            // Open Tier8_ArtTrial.unity read-only and save isolated copy immediately
            var scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(scene, TargetScene);

            // Remove ONLY the old T8_NearCorridor prototype inside the new candidate scene copy
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name.IndexOf("T8_NearCorridor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    root.name.IndexOf("T8_CorridorCorner", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(Tier8Dir + "/RouteLayout.json"));
            var kitRoot = new GameObject("T8_AG_VermilionCorridor_Ensemble");

            // Helper to spawn with MeshCollider and exact alignment
            GameObject Spawn(GameObject prefab, string nm, Vector3 pos, float yawDeg)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.name = nm;
                inst.transform.SetParent(kitRoot.transform, false);
                inst.transform.position = pos;
                inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
                AddMeshColliders(inst);
                return inst;
            }

            float MinDistToRoutes(Vector2 pt)
            {
                float md = 999f;
                void CheckPoly(Vector3[] poly)
                {
                    for (int i = 0; i < poly.Length - 1; i++)
                    {
                        Vector2 a = new Vector2(poly[i].x, poly[i].z);
                        Vector2 b = new Vector2(poly[i + 1].x, poly[i + 1].z);
                        Vector2 ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(pt - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-5f));
                        md = Mathf.Min(md, Vector2.Distance(pt, a + ab * t));
                    }
                }
                CheckPoly(layout.road);
                CheckPoly(layout.branch);
                return md;
            }

            void SpawnOctagonPavilion(string tag, Vector3 center, float yawDeg)
            {
                // Place octagonal hub DEAD-CENTER on the turning node (ZERO crooked sideways offset!)
                Spawn(octPrefab, tag + "_Hub", center, yawDeg);
                const float R = 4.95f;
                bool[] placed = new bool[8];
                Vector3[] vPos = new Vector3[8];
                for (int k = 0; k < 8; k++)
                {
                    // Note: Blender (sin(a), cos(a)) with FBX axis_forward=-Z maps Blender +Y -> Unity -Z?
                    // Octagon is symmetric under 180 deg! Vertex k at angle yaw + k*45 deg matches Hub vertices identically.
                    float ang = (yawDeg + k * 45f) * Mathf.Deg2Rad;
                    Vector3 wp = center + new Vector3(Mathf.Sin(ang) * R, 0f, Mathf.Cos(ang) * R);
                    vPos[k] = wp;
                    if (MinDistToRoutes(new Vector2(wp.x, wp.z)) >= 3.35f)
                    {
                        placed[k] = true;
                        Spawn(colPrefab, $"{tag}_Col_{k}", wp, yawDeg + k * 45f);
                    }
                }
                // Connect adjacent outer columns with carved vermilion balustrade (leaving walkway mouths 100% open!)
                for (int k = 0; k < 8; k++)
                {
                    int kn = (k + 1) % 8;
                    if (placed[k] && placed[kn])
                    {
                        Vector3 mid = (vPos[k] + vPos[kn]) * 0.5f;
                        if (MinDistToRoutes(new Vector2(mid.x, mid.z)) >= 3.35f)
                        {
                            Vector3 edge = vPos[kn] - vPos[k];
                            float rYaw = Mathf.Atan2(edge.z, edge.x) * Mathf.Rad2Deg;
                            Spawn(railPrefab, $"{tag}_Rail_{k}", mid, -rYaw);
                        }
                    }
                }
            }

            void PlaceStraightSpan(string tag, Vector3 a, Vector3 b, float marginStart, float marginEnd)
            {
                Vector3 delta = b - a;
                Vector3 flat = new Vector3(delta.x, 0f, delta.z);
                float totalLen = flat.magnitude;
                Vector3 dir = flat / totalLen;
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                float usable = totalLen - marginStart - marginEnd;
                // Use CeilToInt so straight corridor eaves ALWAYS tuck cleanly underneath the taller Octagonal Pavilion eaves (ZERO sky gap!)
                int count = Mathf.Max(1, Mathf.CeilToInt(usable / 8.0f));
                float step = count > 1 ? (usable - 8.0f) / (count - 1) : 0f;
                float firstCenter = marginStart + 4.0f;
                for (int i = 0; i < count; i++)
                {
                    Vector3 pos = a + dir * (firstCenter + i * step);
                    pos.y = a.y;
                    Spawn(bayPrefab, $"{tag}_Bay_{i:00}", pos, yaw);
                }
            }

            // --- Assemble Complete Gap-Free Elevated Vermilion Corridor across Tier 8 ---
            // 1. P00->P01 Approach Entry Pailou Gate
            Spawn(gatePrefab, "T8_AG_EntryGate_P01", new Vector3(0f, 0f, 22.0f), 180f);

            // 2. P02 Corridor Grand Gate + P02->P03 Straight Corridor + P03 DEAD-CENTER Octagonal Turning Pavilion
            Spawn(gatePrefab, "T8_AG_MainGate_P02", layout.road[2] + new Vector3(0f, 0f, 2.5f), 180f);
            PlaceStraightSpan("P02_P03", layout.road[2], layout.road[3], 3.8f, 3.8f);
            SpawnOctagonPavilion("T8_AG_OctPavilion_P03", layout.road[3], 0f);

            // 3. P03->P04 Diagonal Corridor + P04 DEAD-CENTER Octagonal T-Junction Pavilion
            PlaceStraightSpan("P03_P04", layout.road[3], layout.road[4], 3.8f, 3.8f);
            SpawnOctagonPavilion("T8_AG_OctPavilion_P04", layout.road[4], 0f);

            // 4. P05 & P06 Octagonal Pavilions seated cleanly on the flat Y=8.0m landing (clear of the ascending/descending stairs!)
            Vector3 p05Flat = layout.road[5] + new Vector3(0f, 0f, 5.6f);
            Vector3 p06Flat = layout.road[6] + new Vector3(0f, 0f, -5.6f);
            SpawnOctagonPavilion("T8_AG_OctPavilion_P05", p05Flat, 0f);
            PlaceStraightSpan("P05_P06", p05Flat, p06Flat, 3.8f, 3.8f);
            SpawnOctagonPavilion("T8_AG_OctPavilion_P06", p06Flat, 0f);

            // 5. P07 Summit Outer Court Entry Gate (Y=12, framing exit H camera toward Tier 9!)
            Spawn(gatePrefab, "T8_AG_SummitGate_P07", layout.road[7] + new Vector3(0f, 0f, 4.0f), 180f);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetScene);
            Physics.SyncTransforms();

            // --- Full MeshCollider No-Jump Bidirectional Capsule Verification ---
            var report = new StringBuilder();
            report.AppendLine("Tier 8 Vermilion Corridor Rework Candidate - Bidirectional No-Jump Capsule Verification");
            report.AppendLine($"Scene: {TargetScene}");
            report.AppendLine($"Placed Modules: {kitRoot.transform.childCount} (Bays + Corner Pavilions + 3-Bay Entry Gates)");
            report.AppendLine();

            bool allPass = true;
            allPass &= RunPolylineCapsule("Main Route Forward (P00->P08, 329.7m)", layout.road, false, report);
            allPass &= RunPolylineCapsule("Main Route Return  (P08->P00, 329.7m)", layout.road, true, report);
            allPass &= RunPolylineCapsule("Branch Loop Forward (P04->P05, 95.6m)", layout.branch, false, report);
            allPass &= RunPolylineCapsule("Branch Loop Return  (P05->P04, 95.6m)", layout.branch, true, report);
            // Extra lateral lanes through P02->P03 covered straight corridor (X = -23 ± 1.8m)
            foreach (float lat in new[] { -1.8f, 1.8f })
            {
                var seg = new[] { layout.road[2] + new Vector3(lat, 0f, 0f), layout.road[3] + new Vector3(lat, 0f, 0f) };
                allPass &= RunPolylineCapsule($"Corridor Lateral X_off={lat:+0.0;-0.0}m Forward", seg, false, report);
                allPass &= RunPolylineCapsule($"Corridor Lateral X_off={lat:+0.0;-0.0}m Return ", seg, true, report);
            }
            report.AppendLine();
            report.AppendLine($"OVERALL RESULT: {(allPass ? "ALL PASS" : "FAILED")}");
            File.WriteAllText(Path.Combine(outDir, "t8_bidirectional_traversal_report.txt"), report.ToString(), Encoding.UTF8);
            Debug.Log(report.ToString());

            // --- Capture ALL Official A-H Cameras + Player Close-ups in Unity Built-in RP ---
            Camera cam = UnityEngine.Object.FindObjectOfType<Camera>();
            if (!cam) cam = new GameObject("T8ReviewCamera").AddComponent<Camera>();
            cam.farClipPlane = 1200f;
            cam.nearClipPlane = 0.1f;

            foreach (var v in layout.views)
            {
                cam.fieldOfView = v.fov;
                BuildNineHeavenTier1Review.Capture(cam, outDir, $"T8_New_{v.id}", v.position, v.target);
            }

            // Extra player-distance close-ups inside the covered corridor, corner hub, and column footing!
            cam.fieldOfView = 54f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "T8_Closeup_InsideCorridor",
                new Vector3(-23.0f, 5.75f, 70.0f), new Vector3(-23.0f, 6.4f, 96.0f));
            cam.fieldOfView = 50f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "T8_Closeup_CornerJunction",
                new Vector3(-23.0f, 6.0f, 92.0f), new Vector3(-16.0f, 6.8f, 111.0f));
            cam.fieldOfView = 48f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "T8_Closeup_ColumnBaseAndLantern",
                new Vector3(-21.2f, 5.5f, 76.2f), new Vector3(-26.3f, 6.2f, 80.5f));
            cam.fieldOfView = 50f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "T8_Overview_34",
                new Vector3(-4.0f, 22.0f, 54.0f), new Vector3(-10.0f, 6.5f, 118.0f));

            Debug.Log("[T8_AG] Tier 8 Corridor Rework Candidate complete.");
        }

        static Texture2D ConfigureTex(string path, bool srgb, bool normal)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!ti) throw new FileNotFoundException("Missing texture: " + path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static GameObject BuildPrefab(string fbxPath, string prefabPath, Material[] materials)
        {
            var mi = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (!mi) throw new FileNotFoundException("Missing FBX: " + fbxPath);
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.importNormals = ModelImporterNormals.Import;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.SaveAndReimport();

            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath), preview);
                var byName = new Dictionary<string, Material>();
                for (int i = 0; i < MatNames.Length; i++) byName[MatNames[i]] = materials[i];
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = r.sharedMaterials;
                    for (int s = 0; s < slots.Length; s++)
                    {
                        string nm = slots[s] ? slots[s].name : "";
                        if (byName.TryGetValue(nm, out var mapped)) slots[s] = mapped;
                        else if (s < materials.Length) slots[s] = materials[s];
                    }
                    r.sharedMaterials = slots;
                }
                return PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }
        }

        static void AddMeshColliders(GameObject root)
        {
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh) continue;
                var mc = mf.gameObject.GetComponent<MeshCollider>();
                if (!mc) mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
        }

        static bool RunPolylineCapsule(string label, Vector3[] pts, bool reverse, StringBuilder report)
        {
            var path = new List<Vector3>(pts);
            if (reverse) path.Reverse();

            var probe = new GameObject("T8CapsuleProbe");
            probe.transform.position = path[0] + Vector3.up * 0.95f;
            var cc = probe.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.26f;
            cc.stepOffset = 0.26f;
            cc.slopeLimit = 48f;
            Physics.SyncTransforms();
            for (int k = 0; k < 20; k++) cc.Move(new Vector3(0f, -0.05f, 0f));

            float maxYErr = 0f;
            bool ok = true;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 target = path[i];
                int maxSteps = Mathf.CeilToInt(Vector3.Distance(path[i - 1], target) / 0.14f) + 60;
                bool reached = false;
                for (int s = 0; s < maxSteps; s++)
                {
                    Vector3 cur = probe.transform.position;
                    Vector3 flat = new Vector3(target.x - cur.x, 0f, target.z - cur.z);
                    float d = flat.magnitude;
                    if (d < 0.28f) { reached = true; break; }
                    cc.Move((flat / d) * Mathf.Min(0.16f, d) + Vector3.down * 0.06f);
                }
                if (!reached)
                {
                    ok = false;
                    report.AppendLine($"  [FAIL] {label} stalled before pt {i} {target} (pos={probe.transform.position:F2})");
                    break;
                }
                maxYErr = Mathf.Max(maxYErr, Mathf.Abs((probe.transform.position.y - 0.875f) - target.y));
            }
            if (ok) report.AppendLine($"  [PASS] {label} | end={probe.transform.position:F2} | maxVertDelta={maxYErr:F3}m");
            UnityEngine.Object.DestroyImmediate(probe);
            return ok;
        }
    }
}
