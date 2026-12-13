using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier3MoonRework
    {
        const string Tier3Dir = "Assets/_Game/Models/Realms/NineHeavenKit/Tier3";
        const string CandDir  = Tier3Dir + "/MoonRework_Candidate";
        const string SourceScene = Tier3Dir + "/Tier3_ArtTrial.unity";
        const string TargetScene = CandDir + "/Tier3_MoonRework_Candidate.unity";

        static readonly string[] MatPrefixes =
        {
            "T3_AG_JadeStone",
            "T3_AG_JadeRelief",
            "T8_AG_CeladonTile",
            "T9_AG_AgedGold",
            "T9_AG_OrnamentAtlas",
            "T5_AG_WarmLantern",
        };

        static readonly string[] MatNames =
        {
            "M_T3_AG_JadeStone",
            "M_T3_AG_JadeRelief",
            "M_T3_AG_CeladonTile",
            "M_T3_AG_AgedGold",
            "M_T3_AG_OrnamentAtlas",
            "M_T3_AG_WarmLantern",
        };

        static readonly float[] GlossScales = { 0.48f, 0.50f, 0.60f, 0.76f, 0.42f, 0.68f };
        static readonly float[] BumpScales  = { 0.98f, 1.08f, 1.00f, 0.85f, 0.95f, 0.65f };
        static readonly float[] OccScales   = { 0.48f, 0.55f, 0.48f, 0.38f, 0.42f, 0.20f };

        [Serializable]
        class ViewSpec { public string id; public Vector3 position; public Vector3 target; public float fov; }

        [Serializable]
        class Layout { public Vector3[] road; public Vector3[] branch; public ViewSpec[] views; }

        [MenuItem("Zaomeng/NineHeaven/Build Tier 3 Moon Screen Rework Candidate")]
        public static void Run()
        {
            string projectRoot = Path.GetFullPath("..");
            string expRoot = Path.Combine(projectRoot, "_experiments", "colab", "antigravity", "t3_moon_screen_rework");
            string outDir = Path.Combine(expRoot, "unity_verify");
            Directory.CreateDirectory(outDir);

            string absCand = Path.GetFullPath(CandDir);
            string absTex = Path.Combine(absCand, "Textures");
            Directory.CreateDirectory(absTex);

            foreach (var nm in new[] { "T3_AG_MoonScreen", "T3_AG_JadeLantern" })
                File.Copy(Path.Combine(expRoot, "models", nm + ".fbx"), Path.Combine(absCand, nm + ".fbx"), true);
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
                if (i == 5)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", alb);
                    mat.SetColor("_EmissionColor", new Color(1.0f, 0.78f, 0.40f) * 1.9f);
                }
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                materials[i] = mat;
            }

            var moonPrefab    = BuildPrefab(CandDir + "/T3_AG_MoonScreen.fbx",  CandDir + "/T3_AG_MoonScreen.prefab",  materials);
            var lanternPrefab = BuildPrefab(CandDir + "/T3_AG_JadeLantern.fbx", CandDir + "/T3_AG_JadeLantern.prefab", materials);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(scene, TargetScene);

            // Remove old sunken T3_MoonScreen ONLY inside new candidate scene copy
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name.IndexOf("T3_MoonScreen", StringComparison.OrdinalIgnoreCase) >= 0)
                    UnityEngine.Object.DestroyImmediate(root);
            }

            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(Tier3Dir + "/RouteLayout.json"));
            var ensemble = new GameObject("T3_AG_JadeTerrace_Ensemble");

            GameObject Spawn(GameObject prefab, string nm, Vector3 pos, float yawDeg)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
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
                return inst;
            }

            // 1. Place new flush Moon-Gate Screen Wall at P02 + 20m forward = (17, 2, 77), ZERO sinking needed!
            Vector3 moonPos = layout.road[2] + new Vector3(0f, 0f, 20.0f);
            Spawn(moonPrefab, "T3_AG_MoonScreen_Main", moonPos, 180f);

            // Flush carved jade threshold slab strictly level with Y = 2.002 m across the 5.93 m circular portal
            var threshMat = new Material(materials[0]);
            threshMat.name = "M_T3_AG_JadeThreshold";
            threshMat.mainTextureScale = new Vector2(2.8f, 0.9f);
            AssetDatabase.CreateAsset(threshMat, CandDir + "/M_T3_AG_JadeThreshold.mat");
            var thresh = GameObject.CreatePrimitive(PrimitiveType.Cube);
            thresh.name = "T3_AG_MoonThreshold";
            thresh.transform.SetParent(ensemble.transform, false);
            thresh.transform.position = moonPos + new Vector3(0f, -0.098f, 0f);
            thresh.transform.localScale = new Vector3(5.90f, 0.20f, 1.80f);
            thresh.GetComponent<Renderer>().sharedMaterial = threshMat;

            // 2. Flanking Carved Jade Courtyard Lantern Pillars (strictly outside 5.6m main road & 3.2m branch!)
            foreach (float sx in new[] { -3.85f, 3.85f })
            {
                Spawn(lanternPrefab, sx < 0 ? "T3_AG_Lantern_MoonFL" : "T3_AG_Lantern_MoonFR", moonPos + new Vector3(sx, 0f, -2.2f), 0f);
                Spawn(lanternPrefab, sx < 0 ? "T3_AG_Lantern_MoonBL" : "T3_AG_Lantern_MoonBR", moonPos + new Vector3(sx, 0f, +2.2f), 0f);
            }
            // Also flank the Ritual Censer side courtyard (branch[1] = (21, 6, 143)) cleanly outside the 3.2m walkway!
            Vector3 censerArea = layout.branch[1];
            Spawn(lanternPrefab, "T3_AG_Lantern_CenserN", censerArea + new Vector3(2.8f, 0f,  3.2f), 0f);
            Spawn(lanternPrefab, "T3_AG_Lantern_CenserS", censerArea + new Vector3(2.8f, 0f, -3.2f), 0f);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetScene);
            Physics.SyncTransforms();

            // Physical Raycast Clearance Check inside the Circular Moon Portal!
            float crownH = 12f;
            if (Physics.Raycast(moonPos + new Vector3(0f, 0.1f, 0f), Vector3.up, out var hitU, 12f))
                crownH = hitU.point.y - moonPos.y;
            float halfW = 10f;
            foreach (float yOff in new[] { 0.25f, 1.0f, 1.75f })
            {
                if (Physics.Raycast(moonPos + new Vector3(0f, yOff, 0f), Vector3.left, out var hl, 10f)) halfW = Mathf.Min(halfW, hl.distance);
                if (Physics.Raycast(moonPos + new Vector3(0f, yOff, 0f), Vector3.right, out var hr, 10f)) halfW = Mathf.Min(halfW, hr.distance);
            }

            var report = new StringBuilder();
            report.AppendLine("Tier 3 Jade Terrace Moon-Gate Rework Candidate - Bidirectional No-Jump Capsule Verification");
            report.AppendLine($"Scene: {TargetScene}");
            report.AppendLine();

            bool allPass = true;
            allPass &= RunPolylineCapsule("Main Route Forward (P00->P08, 307.8m)", layout.road, false, report);
            allPass &= RunPolylineCapsule("Main Route Return  (P08->P00, 307.8m)", layout.road, true, report);
            allPass &= RunPolylineCapsule("Branch Loop Forward (P03->P04, 131.1m)", layout.branch, false, report);
            allPass &= RunPolylineCapsule("Branch Loop Return  (P04->P03, 131.1m)", layout.branch, true, report);
            foreach (float lat in new[] { -2.0f, 2.0f })
            {
                var lane = new[] { moonPos + new Vector3(lat, 0f, -12f), moonPos + new Vector3(lat, 0f, 12f) };
                allPass &= RunPolylineCapsule($"Moon Portal Lane X_off={lat:+0.0;-0.0}m Forward", lane, false, report);
                allPass &= RunPolylineCapsule($"Moon Portal Lane X_off={lat:+0.0;-0.0}m Return ", lane, true, report);
            }
            report.AppendLine();
            report.AppendLine($"Moon Portal Physical Clear Width (>=0.25m..1.75m): {halfW * 2f:F3} m (spec >= 5.60 m) -> {(halfW * 2f >= 5.60f ? "PASS" : "FAIL")}");
            report.AppendLine($"Moon Portal Physical Crown Height:                 {crownH:F3} m (spec >= 3.50 m) -> {(crownH >= 3.50f ? "PASS" : "FAIL")}");
            report.AppendLine($"OVERALL RESULT: {(allPass && halfW * 2f >= 5.60f && crownH >= 3.50f ? "ALL PASS" : "FAILED")}");
            File.WriteAllText(Path.Combine(outDir, "t3_bidirectional_traversal_report.txt"), report.ToString(), Encoding.UTF8);
            Debug.Log(report.ToString());

            Camera cam = UnityEngine.Object.FindObjectOfType<Camera>();
            if (!cam) cam = new GameObject("T3ReviewCamera").AddComponent<Camera>();
            cam.farClipPlane = 1200f;
            cam.nearClipPlane = 0.1f;

            foreach (var v in layout.views)
            {
                cam.fieldOfView = v.fov;
                BuildNineHeavenTier1Review.Capture(cam, outDir, $"T3_New_{v.id}", v.position, v.target);
            }

            // Close-up shots of Moon-Gate Portal, Threshold Grounding & Jade Relief Screen Wall!
            cam.fieldOfView = 52f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "T3_Closeup_MoonPortal",
                moonPos + new Vector3(0f, 1.85f, -11.5f), moonPos + new Vector3(0f, 3.2f, 0f));
            cam.fieldOfView = 48f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "T3_Closeup_JadeReliefAndLantern",
                moonPos + new Vector3(4.5f, 2.0f, -6.5f), moonPos + new Vector3(5.6f, 2.4f, 0f));
            BuildNineHeavenTier1Review.Capture(cam, outDir, "T3_Closeup_ThresholdFlush",
                moonPos + new Vector3(-1.4f, 1.1f, -5.8f), moonPos + new Vector3(-2.6f, 0.5f, 0f));
            BuildNineHeavenTier1Review.Capture(cam, outDir, "T3_Closeup_34Overview",
                moonPos + new Vector3(11.5f, 7.2f, -14.5f), moonPos + new Vector3(0f, 3.2f, 0f));

            Debug.Log("[T3_AG] Tier 3 Moon Screen Candidate complete.");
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

            var probe = new GameObject("T3CapsuleProbe");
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
