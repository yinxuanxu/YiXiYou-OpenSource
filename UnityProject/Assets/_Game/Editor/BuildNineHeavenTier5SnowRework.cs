using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier5SnowRework
    {
        const string Tier5Dir = "Assets/_Game/Models/Realms/NineHeavenKit/Tier5";
        const string CandDir  = Tier5Dir + "/SnowRework_Candidate";
        const string SourceScene = Tier5Dir + "/Tier5_ArtTrial.unity";
        const string TargetScene = CandDir + "/Tier5_SnowRework_Candidate.unity";

        static readonly string[] MatPrefixes =
        {
            "T5_AG_SnowStone",
            "T5_AG_FrostTimber",
            "T5_AG_SnowTile",
            "T9_AG_AgedGold",
            "T9_AG_OrnamentAtlas",
            "T5_AG_WarmLantern",
            "T5_AG_PackedSnow",
        };

        static readonly string[] MatNames =
        {
            "M_T5_AG_SnowStone",
            "M_T5_AG_FrostTimber",
            "M_T5_AG_SnowTile",
            "M_T5_AG_AgedGold",
            "M_T5_AG_OrnamentAtlas",
            "M_T5_AG_WarmLantern",
            "M_T5_AG_PackedSnow",
        };

        static readonly float[] GlossScales = { 0.34f, 0.32f, 0.48f, 0.72f, 0.38f, 0.65f, 0.36f };
        static readonly float[] BumpScales  = { 0.98f, 0.92f, 1.00f, 0.85f, 0.95f, 0.70f, 0.85f };
        static readonly float[] OccScales   = { 0.45f, 0.42f, 0.45f, 0.38f, 0.42f, 0.20f, 0.30f };

        [Serializable]
        class ViewSpec { public string id; public Vector3 position; public Vector3 target; public float fov; }

        [Serializable]
        class Layout { public Vector3[] road; public Vector3[] branch; public ViewSpec[] views; }

        [MenuItem("Zaomeng/NineHeaven/Build Tier 5 Snow Pavilion Rework Candidate")]
        public static void Run()
        {
            string projectRoot = Path.GetFullPath("..");
            string expRoot = Path.Combine(projectRoot, "_experiments", "colab", "antigravity", "t5_snow_pavilion_rework");
            string outDir = Path.Combine(expRoot, "unity_verify");
            Directory.CreateDirectory(outDir);

            string absCand = Path.GetFullPath(CandDir);
            string absTex = Path.Combine(absCand, "Textures");
            Directory.CreateDirectory(absTex);

            File.Copy(Path.Combine(expRoot, "models", "T5_AG_SnowPavilion.fbx"), Path.Combine(absCand, "T5_AG_SnowPavilion.fbx"), true);
            foreach (var prefix in MatPrefixes)
                foreach (var suf in new[] { "_albedo.png", "_normal.png", "_ao.png", "_metallic_smoothness.png" })
                    File.Copy(Path.Combine(expRoot, "textures", prefix + suf), Path.Combine(absTex, prefix + suf), true);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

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
                if (!mat) { mat = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(mat, matPath); }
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
                if (i == 5) // Warm Golden Amber Lantern Glow!
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", alb);
                    mat.SetColor("_EmissionColor", new Color(1.0f, 0.72f, 0.28f) * 2.2f);
                }
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                materials[i] = mat;
            }

            var pavPrefab = BuildPrefab(CandDir + "/T5_AG_SnowPavilion.fbx", CandDir + "/T5_AG_SnowPavilion.prefab", materials);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(scene, TargetScene);

            // Remove old T5_SnowShelter prototype & its blue-gray proxy foundation box ONLY in new candidate scene
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name.IndexOf("T5_SnowShelter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    root.name.IndexOf("Snow shelter foundation reserve", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(Tier5Dir + "/RouteLayout.json"));
            var ensemble = new GameObject("T5_AG_SnowPavilion_Ensemble");

            GameObject SpawnPavilion(string nm, Vector3 pos, float yawDeg)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pavPrefab);
                inst.name = nm;
                inst.transform.SetParent(ensemble.transform, false);
                inst.transform.position = pos;
                inst.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mf.sharedMesh) continue;
                    var mc = mf.gameObject.GetComponent<MeshCollider>();
                    if (!mc) mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
                // Warm amber shelter lantern point light illuminating the interior stone table & frosted beams!
                var lightGo = new GameObject("WarmShelterLanternLight");
                lightGo.transform.SetParent(inst.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 2.75f, 0.35f);
                var pt = lightGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.0f, 0.74f, 0.36f);
                pt.intensity = 2.8f;
                pt.range = 10.5f;
                return inst;
            }

            // 1. Branch Terrace Snow Shelter Pavilion (open front facing West toward the branch walkway!)
            Vector3 branchNode = layout.branch[1]; // (73, 9, 135)
            SpawnPavilion("T5_AG_SnowPavilion_Branch", branchNode + new Vector3(5.8f, 0f, 0f), -90f);

            // 2. Main Route Trailside Shelter Pavilion beside P03-P04 flat landing (open front facing East directly onto main road!)
            Vector3 mainOverlook = new Vector3(35.0f, 9.0f, 136.0f);
            SpawnPavilion("T5_AG_SnowPavilion_MainLookout", mainOverlook, 90f);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetScene);
            Physics.SyncTransforms();

            var report = new StringBuilder();
            report.AppendLine("Tier 5 Snow Pavilion Rework Candidate - Bidirectional No-Jump Capsule Verification");
            report.AppendLine($"Scene: {TargetScene}");
            report.AppendLine();

            bool allPass = true;
            allPass &= RunPolylineCapsule("Main Route Forward (P00->P08, 336.7m)", layout.road, false, report);
            allPass &= RunPolylineCapsule("Main Route Return  (P08->P00, 336.7m)", layout.road, true, report);
            allPass &= RunPolylineCapsule("Branch Loop Forward (P03->P04, 79.0m)", layout.branch, false, report);
            allPass &= RunPolylineCapsule("Branch Loop Return  (P04->P03, 79.0m)", layout.branch, true, report);
            report.AppendLine();
            report.AppendLine($"OVERALL RESULT: {(allPass ? "ALL PASS" : "FAILED")}");
            File.WriteAllText(Path.Combine(outDir, "t5_bidirectional_traversal_report.txt"), report.ToString(), Encoding.UTF8);
            Debug.Log(report.ToString());

            Camera cam = UnityEngine.Object.FindObjectOfType<Camera>();
            if (!cam) cam = new GameObject("T5ReviewCamera").AddComponent<Camera>();
            cam.farClipPlane = 1200f;
            cam.nearClipPlane = 0.1f;

            foreach (var v in layout.views)
            {
                cam.fieldOfView = v.fov;
                BuildNineHeavenTier1Review.Capture(cam, outDir, $"T5_New_{v.id}", v.position, v.target);
            }

            // Player 2.8m close-ups of Snow Pavilion (Branch & Main Lookout)
            cam.fieldOfView = 50f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "T5_Closeup_MainPavilion",
                new Vector3(43.2f, 10.9f, 129.0f), new Vector3(35.0f, 11.4f, 136.0f));
            BuildNineHeavenTier1Review.Capture(cam, outDir, "T5_Closeup_BranchPavilion",
                new Vector3(71.8f, 10.9f, 135.0f), new Vector3(78.8f, 11.3f, 135.0f));
            BuildNineHeavenTier1Review.Capture(cam, outDir, "T5_Closeup_InteriorLantern",
                new Vector3(40.2f, 10.7f, 135.6f), new Vector3(34.6f, 11.0f, 136.0f));

            Debug.Log("[T5_AG] Tier 5 Snow Pavilion Candidate complete.");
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

        static bool RunPolylineCapsule(string label, Vector3[] pts, bool reverse, StringBuilder report)
        {
            var path = new List<Vector3>(pts);
            if (reverse) path.Reverse();

            var probe = new GameObject("T5CapsuleProbe");
            probe.transform.position = path[0] + Vector3.up * 0.95f;
            var cc = probe.AddComponent<CharacterController>();
            cc.height = 1.75f; cc.radius = 0.26f; cc.stepOffset = 0.26f; cc.slopeLimit = 48f;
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
