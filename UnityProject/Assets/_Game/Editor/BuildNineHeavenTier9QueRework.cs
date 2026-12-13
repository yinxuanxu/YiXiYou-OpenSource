using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenTier9QueRework
    {
        const string Tier9Dir = "Assets/_Game/Models/Realms/NineHeavenKit/Tier9";
        const string CandDir = Tier9Dir + "/QueRework_Candidate";
        const string SourceScene = Tier9Dir + "/Tier9_ArtTrial.unity";
        const string TargetScene = CandDir + "/Tier9_QueRework_Candidate.unity";

        static readonly string[] MatPrefixes =
        {
            "T9_AG_StonePlinth",
            "T9_AG_RedWood",
            "T9_AG_RoofTile",
            "T9_AG_AgedGold",
            "T9_AG_OrnamentAtlas",
        };

        static readonly string[] MatNames =
        {
            "M_T9_AG_StonePlinth",
            "M_T9_AG_RedWood",
            "M_T9_AG_RoofTile",
            "M_T9_AG_AgedGold",
            "M_T9_AG_OrnamentAtlas",
        };

        static readonly float[] GlossScales = { 0.36f, 0.54f, 0.28f, 0.78f, 0.44f };
        static readonly float[] BumpScales  = { 0.96f, 0.92f, 1.00f, 0.85f, 1.02f };
        static readonly float[] OccScales   = { 0.48f, 0.42f, 0.52f, 0.38f, 0.48f };

        [Serializable]
        class Layout
        {
            public Vector3[] road;
            public Vector3[] branch;
        }

        [MenuItem("Zaomeng/NineHeaven/Build Tier 9 Que Rework Candidate")]
        public static void Run()
        {
            string projectRoot = Path.GetFullPath("..");
            string expRoot = Path.Combine(projectRoot, "_experiments", "colab", "antigravity", "t9_que_rework");
            string outDir = Path.Combine(expRoot, "unity_verify");
            Directory.CreateDirectory(outDir);

            // 1. Copy FBXs & 2K PBR texture maps into isolated Unity candidate folder
            string absCand = Path.GetFullPath(CandDir);
            string absTex = Path.Combine(absCand, "Textures");
            Directory.CreateDirectory(absTex);

            File.Copy(Path.Combine(expRoot, "tower", "T9_AG_QueTower.fbx"), Path.Combine(absCand, "T9_AG_QueTower.fbx"), true);
            File.Copy(Path.Combine(expRoot, "gate", "T9_AG_QueLinkGate.fbx"), Path.Combine(absCand, "T9_AG_QueLinkGate.fbx"), true);

            foreach (var prefix in MatPrefixes)
            {
                foreach (var suffix in new[] { "_albedo.png", "_normal.png", "_ao.png", "_metallic_smoothness.png" })
                {
                    string src = Path.Combine(expRoot, "textures", prefix + suffix);
                    string dst = Path.Combine(absTex, prefix + suffix);
                    File.Copy(src, dst, true);
                }
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. Configure TextureImporters (Normal Map, Non-sRGB AO & MetallicSmoothness, 2K) & create 5 Standard materials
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
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                materials[i] = mat;
            }

            // 3. Configure FBX ModelImporters (CalculateMikk tangents, Import normals) & create clean Prefabs
            var towerPrefab = BuildPrefab(CandDir + "/T9_AG_QueTower.fbx", CandDir + "/T9_AG_QueTower.prefab", materials);
            var gatePrefab  = BuildPrefab(CandDir + "/T9_AG_QueLinkGate.fbx", CandDir + "/T9_AG_QueLinkGate.prefab", materials);
            AssetDatabase.SaveAssets();

            // 4. Open existing Tier9_ArtTrial.unity read-only and immediately save as ISOLATED new candidate scene!
            var scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            EditorSceneManager.SaveScene(scene, TargetScene);

            // Disable/remove old T9_GoldenQue ONLY inside the new candidate scene copy
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name.IndexOf("T9_GoldenQue", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            // 5. Assemble New Twin-Que Ensemble at P07 (0, 22, 295), front facing -Z toward incoming H camera (Z=277)
            var ensemble = new GameObject("T9_AG_TwinQue_Ensemble");
            Vector3 p07 = new Vector3(0f, 22.0f, 295.0f);
            Quaternion faceSouth = Quaternion.Euler(0f, 180f, 0f);

            // Central Link Gate on exact centerline, front facing -Z toward incoming player
            var gate = (GameObject)PrefabUtility.InstantiatePrefab(gatePrefab);
            gate.name = "T9_AG_QueLinkGate";
            gate.transform.SetParent(ensemble.transform, false);
            gate.transform.position = p07;
            gate.transform.rotation = faceSouth;
            AddMeshColliders(gate);

            // Left & Right Que Towers symmetrically flanking the central gatehouse, seated flush at Y = 22.00 m
            const float towerOffsetX = 8.85f;
            var leftTower = (GameObject)PrefabUtility.InstantiatePrefab(towerPrefab);
            leftTower.name = "T9_AG_QueTower_Left";
            leftTower.transform.SetParent(ensemble.transform, false);
            leftTower.transform.position = p07 + new Vector3(-towerOffsetX, 0f, 0f);
            leftTower.transform.rotation = faceSouth;
            AddMeshColliders(leftTower);

            var rightTower = (GameObject)PrefabUtility.InstantiatePrefab(towerPrefab);
            rightTower.name = "T9_AG_QueTower_Right";
            rightTower.transform.SetParent(ensemble.transform, false);
            rightTower.transform.position = p07 + new Vector3(+towerOffsetX, 0f, 0f);
            rightTower.transform.rotation = faceSouth;
            AddMeshColliders(rightTower);

            // Meter-matched granite materials for wing terrace piers & flush threshold stone
            var wingMat = new Material(materials[0]);
            wingMat.name = "M_T9_AG_WingTerrace";
            wingMat.mainTextureScale = new Vector2(4.2f, 3.2f);
            AssetDatabase.CreateAsset(wingMat, CandDir + "/M_T9_AG_WingTerrace.mat");

            var threshMat = new Material(materials[0]);
            threshMat.name = "M_T9_AG_ThresholdStone";
            threshMat.mainTextureScale = new Vector2(2.2f, 1.3f);
            AssetDatabase.CreateAsset(threshMat, CandDir + "/M_T9_AG_ThresholdStone.mat");

            // Solid granite side-terrace grounding decks under Left & Right Towers so outer plinths never overhang air!
            foreach (float side in new[] { -1f, 1f })
            {
                var wingDeck = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wingDeck.name = side < 0 ? "T9_AG_WingTerrace_Left" : "T9_AG_WingTerrace_Right";
                wingDeck.transform.SetParent(ensemble.transform, false);
                wingDeck.transform.position = p07 + new Vector3(side * 10.6f, -3.5f, 0.2f);
                wingDeck.transform.localScale = new Vector3(9.4f, 7.0f, 12.6f);
                wingDeck.GetComponent<Renderer>().sharedMaterial = wingMat;
            }

            // Flush granite transition threshold slab under central archway (top strictly flush at Y = 22.002 m!)
            var threshold = GameObject.CreatePrimitive(PrimitiveType.Cube);
            threshold.name = "T9_AG_CentralThresholdSlab";
            threshold.transform.SetParent(ensemble.transform, false);
            threshold.transform.position = p07 + new Vector3(0f, -0.098f, 0f);
            threshold.transform.localScale = new Vector3(4.50f, 0.20f, 2.60f);
            threshold.GetComponent<Renderer>().sharedMaterial = threshMat;

            // Verify actual imported world bounds of Single Tower & Central Gate
            var towerBounds = CalcBounds(leftTower);
            var gateBounds = CalcBounds(gate);
            Debug.Log($"[T9_AG] Tower World Size={towerBounds.size:F3}, MinY={towerBounds.min.y:F3}");
            Debug.Log($"[T9_AG] Gate  World Size={gateBounds.size:F3}, MinY={gateBounds.min.y:F3}");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, TargetScene);
            Physics.SyncTransforms();

            // 6. Run Real Mesh-Collider Bidirectional No-Jump Capsule Traversal Tests!
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(Tier9Dir + "/RouteLayout.json"));
            var report = new StringBuilder();
            report.AppendLine("Tier 9 Twin-Que Rework Candidate - Bidirectional No-Jump Capsule Verification");
            report.AppendLine($"Scene: {TargetScene}");
            report.AppendLine($"Tower Bounds: size={towerBounds.size:F3}m, bottomY={towerBounds.min.y:F3}m (P07=22.000m)");
            report.AppendLine($"Gate  Bounds: size={gateBounds.size:F3}m, bottomY={gateBounds.min.y:F3}m");
            report.AppendLine();

            bool allPass = true;
            // A) Full Main Route P00->P08 & P08->P00
            allPass &= RunPolylineCapsule("Main Route Forward (P00->P08)", layout.road, false, report);
            allPass &= RunPolylineCapsule("Main Route Return  (P08->P00)", layout.road, true, report);
            // B) Branch Route Forward & Return
            allPass &= RunPolylineCapsule("Branch Forward (P05->P06)", layout.branch, false, report);
            allPass &= RunPolylineCapsule("Branch Return  (P06->P05)", layout.branch, true, report);
            // C) Central Archway 3-Lane Clearance Test (X = 0.0, -1.65, +1.65 -> spans 3.30m + 2*0.26m = 3.82m + margin inside 4.44m!)
            foreach (float laneX in new[] { 0.0f, -1.65f, 1.65f })
            {
                var lane = new[] { new Vector3(laneX, 22f, 280f), new Vector3(laneX, 22f, 312f) };
                allPass &= RunPolylineCapsule($"Portal Lane X={laneX:+0.00;-0.00;0.00} Forward (Z 280->312)", lane, false, report);
                allPass &= RunPolylineCapsule($"Portal Lane X={laneX:+0.00;-0.00;0.00} Return  (Z 312->280)", lane, true, report);
            }

            // D) Physical Headroom & Clear Width Raycast Probe right through the Central Gate MeshCollider
            float clearHeadroom = ProbePortalHeadroom(p07);
            float clearHalfW = ProbePortalHalfWidth(p07);
            report.AppendLine();
            report.AppendLine($"Portal Physical Raycast Clear Width:  {clearHalfW * 2f:F3} m (spec >= 4.20 m) -> {(clearHalfW * 2f >= 4.20f ? "PASS" : "FAIL")}");
            report.AppendLine($"Portal Physical Raycast Clear Height: {clearHeadroom:F3} m (spec >= 3.50 m) -> {(clearHeadroom >= 3.50f ? "PASS" : "FAIL")}");
            report.AppendLine($"OVERALL RESULT: {(allPass && clearHalfW * 2f >= 4.20f && clearHeadroom >= 3.50f ? "ALL PASS" : "FAILED")}");
            File.WriteAllText(Path.Combine(outDir, "bidirectional_traversal_report.txt"), report.ToString(), Encoding.UTF8);
            Debug.Log(report.ToString());

            // 7. Capture Required Unity Built-in RP Verification Screenshots (1600x900)
            Camera cam = UnityEngine.Object.FindObjectOfType<Camera>();
            if (!cam)
            {
                var go = new GameObject("ReworkReviewCamera");
                cam = go.AddComponent<Camera>();
            }
            cam.farClipPlane = 1200f;
            cam.nearClipPlane = 0.1f;

            // Exact H camera matching Tier9_ArtTrial/H.png!
            cam.fieldOfView = 56f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "Unity_H_new",
                new Vector3(0f, 23.7f, 277f), new Vector3(0f, 25.8f, 295f));

            // Portal front close-up (player approaching gatehouse)
            cam.fieldOfView = 52f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "Unity_Portal_Closeup",
                new Vector3(0f, 23.8f, 286.8f), new Vector3(0f, 25.3f, 295.0f));

            // 2.5m Player close-up of Left Tower FRONT (stairs, cloud plinth, columns, doors & 3D golden lotus medallion!)
            cam.fieldOfView = 50f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "Unity_Tower_Closeup_2_5m",
                new Vector3(-7.0f, 25.0f, 286.6f), new Vector3(-8.85f, 26.2f, 292.6f));

            // Under-eave upward shot (frieze, dougong brackets, exposed rafters, barrel-tile eaves)
            cam.fieldOfView = 54f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "Unity_UnderEave_Closeup",
                new Vector3(-6.2f, 24.4f, 288.6f), new Vector3(-8.4f, 29.6f, 292.8f));

            // Threshold & plinth grounding inspection
            cam.fieldOfView = 48f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "Unity_Threshold_Grounding",
                new Vector3(1.6f, 23.0f, 289.2f), new Vector3(3.1f, 22.4f, 295.0f));

            // 3/4 Ensemble overview (checks right tower visibility & stepped skyline)
            cam.fieldOfView = 50f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "Unity_Ensemble_34",
                new Vector3(16.8f, 29.5f, 270.5f), new Vector3(0f, 26.8f, 295.0f));

            // Rear lookback through portal toward Tier 9 approach & Tier 8 direction
            cam.fieldOfView = 56f;
            BuildNineHeavenTier1Review.Capture(cam, outDir, "Unity_Back_Lookback",
                new Vector3(0f, 24.0f, 311.0f), new Vector3(0f, 25.4f, 295.0f));

            Debug.Log("[T9_AG] All Unity Built-in RP captures & traversal tests finished.");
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
                var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, preview);
                var byName = new Dictionary<string, Material>();
                for (int i = 0; i < MatNames.Length; i++) byName[MatNames[i]] = materials[i];

                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = r.sharedMaterials;
                    for (int s = 0; s < slots.Length; s++)
                    {
                        string nm = slots[s] ? slots[s].name : "";
                        if (byName.TryGetValue(nm, out var mapped))
                            slots[s] = mapped;
                        else if (s < materials.Length)
                            slots[s] = materials[s];
                    }
                    r.sharedMaterials = slots;
                }
                return PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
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

        static Bounds CalcBounds(GameObject root)
        {
            var rs = root.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static float ProbePortalHeadroom(Vector3 p07)
        {
            // Cast upward ray at center & ±1.8m from Y=22.1m to measure lowest overhead beam/spandrel
            float minH = 12f;
            foreach (float x in new[] { -1.8f, 0f, 1.8f })
            {
                foreach (float dz in new[] { -0.8f, 0f, 0.8f })
                {
                    Vector3 origin = p07 + new Vector3(x, 0.1f, dz);
                    if (Physics.Raycast(origin, Vector3.up, out var hit, 12f))
                        minH = Mathf.Min(minH, hit.point.y - p07.y);
                }
            }
            return minH;
        }

        static float ProbePortalHalfWidth(Vector3 p07)
        {
            // Cast left/right horizontal rays at player heights (0.25m, 1.0m, 2.0m, 3.2m) from center Z=295±0.9m
            float minHalf = 10f;
            foreach (float yOff in new[] { 0.25f, 1.0f, 2.0f, 3.2f })
            {
                foreach (float dz in new[] { -0.9f, 0f, 0.9f })
                {
                    Vector3 origin = p07 + new Vector3(0f, yOff, dz);
                    if (Physics.Raycast(origin, Vector3.left, out var hitL, 10f))
                        minHalf = Mathf.Min(minHalf, hitL.distance);
                    if (Physics.Raycast(origin, Vector3.right, out var hitR, 10f))
                        minHalf = Mathf.Min(minHalf, hitR.distance);
                }
            }
            return minHalf;
        }

        static bool RunPolylineCapsule(string label, Vector3[] pts, bool reverse, StringBuilder report)
        {
            var path = new List<Vector3>(pts);
            if (reverse) path.Reverse();

            var probe = new GameObject("CapsuleProbe");
            probe.transform.position = path[0] + Vector3.up * 0.95f;
            var cc = probe.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.26f;
            cc.stepOffset = 0.26f;
            cc.slopeLimit = 48f;
            Physics.SyncTransforms();

            // Settle on ground
            for (int k = 0; k < 20; k++) cc.Move(new Vector3(0f, -0.05f, 0f));

            float maxLateralErr = 0f;
            bool ok = true;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 target = path[i];
                int maxSteps = Mathf.CeilToInt(Vector3.Distance(path[i - 1], target) / 0.14f) + 60;
                bool reached = false;
                for (int s = 0; s < maxSteps; s++)
                {
                    Vector3 cur = probe.transform.position;
                    Vector3 flatDelta = new Vector3(target.x - cur.x, 0f, target.z - cur.z);
                    float dist = flatDelta.magnitude;
                    if (dist < 0.28f)
                    {
                        reached = true;
                        break;
                    }
                    Vector3 dir = flatDelta / dist;
                    float step = Mathf.Min(0.16f, dist);
                    cc.Move(dir * step + Vector3.down * 0.06f);
                }
                if (!reached)
                {
                    ok = false;
                    report.AppendLine($"  [FAIL] {label} stalled before pt {i} {target} (pos={probe.transform.position:F2})");
                    break;
                }
                float yErr = Mathf.Abs((probe.transform.position.y - 0.875f) - target.y);
                maxLateralErr = Mathf.Max(maxLateralErr, yErr);
            }

            if (ok)
                report.AppendLine($"  [PASS] {label} | end={probe.transform.position:F2} | maxVertDelta={maxLateralErr:F3}m");

            UnityEngine.Object.DestroyImmediate(probe);
            return ok;
        }
    }
}
