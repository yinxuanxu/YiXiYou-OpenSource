using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Zaomeng.Realms;
using Stone = Zaomeng.EditorTools.BuildNineHeavenTier9CodexStonework;

namespace Zaomeng.EditorTools
{
    public static class BuildNineHeavenUnifiedCandidate
    {
        const string Kit = "Assets/_Game/Models/Realms/NineHeavenKit";
        const string UnifiedRoot = Kit + "/Unified_AG_Candidate";
        const string OrganicRoot1 = UnifiedRoot + "/OrganicBatch1";
        const string OrganicRoot2 = UnifiedRoot + "/OrganicBatch2";
        const string OrganicRoot3 = UnifiedRoot + "/OrganicBatch3";
        const string MatDir = UnifiedRoot + "/Materials";
        const string TexDir = UnifiedRoot + "/Textures";
        const string ModelDir = UnifiedRoot + "/Models";
        const string ScenePath = UnifiedRoot + "/NineHeaven_Unified_Candidate.unity";
        const string PlayableScenePath = UnifiedRoot + "/NineHeaven_Unified_Playable.unity";

        [Serializable]
        sealed class TierLayout
        {
            public int tier;
            public string name;
            public string title;
            public Vector3 origin;
            public Vector3[] road;
            public Vector3[] branch;
            public Stone.View[] views;
        }

        [MenuItem("Zaomeng/Nine Heavens/Build Unified 9-Tier AG Candidate")]
        public static void Run()
        {
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + MatDir));
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "../" + TexDir));

            string outDir = Path.GetFullPath(Path.Combine(
                Application.dataPath, "../../_experiments/colab/antigravity/unified_atmosphere_merge"));
            string shotDir = Path.Combine(outDir, "renders");
            Directory.CreateDirectory(shotDir);

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. Import all 13/13 PASSED baked organic assets (Batch 1 + Batch 2A + Batch 3) & isolated LOD meshes
            var organicPrefabs = ImportAllOrganicAssets();
            var lotusRailLodMesh = LoadLodMesh(ModelDir + "/T1_10_LotusRail_LOD.fbx");
            var karstFarLodPrefab = LoadLodPrefab(ModelDir + "/T2_KarstPier_FarLOD.fbx");

            // 2. Build atmosphere materials, real sculpted Karst cliff tier variants, and tree foliage variants
            var skyMat = CreateOrUpdateMat(MatDir + "/M_NH_UnifiedSky.mat", "Zaomeng/NineHeaven/Unified Sky");
            var cloudMat = CreateOrUpdateMat(MatDir + "/M_NH_SoftCloudSea.mat", "Zaomeng/NineHeaven/Soft Cloud Sea");
            var softCircleTex = EnsureSoftParticleTexture(TexDir + "/T_NH_SoftCircle.png", false);
            var petalTex = EnsureSoftParticleTexture(TexDir + "/T_NH_Petal.png", true);

            var karstPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "/Tier2/T2_KarstPier/T2_KarstPier.prefab");
            var pinePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "/Tier1/T1_07_AncientPine/T1_07_AncientPine.prefab");
            if (!karstPrefab || !pinePrefab)
                throw new FileNotFoundException("Missing T2_KarstPier or T1_07_AncientPine prefab!");

            var karstTierMats = BuildKarstTierMaterials();
            var pineRedMapleMat = BuildTreeVariantMaterial("M_Tree_RedMaple", TexDir + "/T_Pine_RedMaple_albedo.png", Color.white);
            var pinePeachMat = BuildTreeVariantMaterial("M_Tree_PeachBlossom", TexDir + "/T_Pine_PeachBlossom_albedo.png", Color.white);
            var pineDarkMossMat = BuildTreeVariantMaterial("M_Tree_DarkMoss", Kit + "/Tier1/T1_07_AncientPine/T1_07_AncientPine_albedo.png", new Color(0.72f, 0.78f, 0.74f));
            AssetDatabase.SaveAssets();

            // 3. Read Tier 2..9 layouts
            var layouts = new Dictionary<int, TierLayout>();
            for (int t = 2; t <= 9; t++)
                layouts[t] = JsonUtility.FromJson<TierLayout>(File.ReadAllText($"{Kit}/Tier{t}/RouteLayout.json"));

            // 4. Create unified scene and merge Tier1 + Tier2..9 CodexLandmarksCandidate
            var unifiedScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var tierRoots = new Dictionary<int, GameObject>();
            var t6TrimMat = AssetDatabase.LoadAssetAtPath<Material>(
                $"{Kit}/CodexHardSurfacePack/Materials/T6_Trim_Concept.mat")
                ?? AssetDatabase.LoadAssetAtPath<Material>($"{Kit}/Tier6/CodexStoneworkCandidate/T6_Codex_Trim.mat");

            int replacedContextRocks = 0;
            for (int t = 1; t <= 9; t++)
            {
                string srcPath = t == 1
                    ? $"{Kit}/Tier1/Tier1_OpeningArtTrial.unity"
                    : $"{Kit}/Tier{t}/CodexStoneworkCandidate/Tier{t}_CodexLandmarksCandidate.unity";

                if (!File.Exists(Path.Combine(Application.dataPath, "../" + srcPath)))
                    throw new FileNotFoundException("Missing source tier scene: " + srcPath);

                var addScene = EditorSceneManager.OpenScene(srcPath, OpenSceneMode.Additive);
                var container = new GameObject($"Tier{t}_Root");
                SceneManager.MoveGameObjectToScene(container, unifiedScene);
                Vector3 origin = t == 1 ? Vector3.zero : layouts[t].origin;
                container.transform.position = origin;

                var roots = addScene.GetRootGameObjects();
                var proxiesToReplace = new List<(Vector3 localPos, Vector3 boundsSize, float yaw)>();
                foreach (var go in roots)
                {
                    if (ShouldStripOnMerge(go))
                    {
                        UnityEngine.Object.DestroyImmediate(go);
                        continue;
                    }
                    // Capture ugly stretched Minecraft-cube "Context rock proxy" cliffs in T3..T9 to replace with real T2_KarstPier!
                    if (t >= 3 && go.name == "Context rock proxy")
                    {
                        var mr = go.GetComponentInChildren<MeshRenderer>();
                        if (mr)
                        {
                            var b = mr.bounds;
                            proxiesToReplace.Add((b.center, b.size, go.transform.eulerAngles.y));
                        }
                        UnityEngine.Object.DestroyImmediate(go);
                        continue;
                    }

                    foreach (var nestedCam in go.GetComponentsInChildren<Camera>(true))
                        UnityEngine.Object.DestroyImmediate(nestedCam.gameObject);
                    foreach (var lgt in go.GetComponentsInChildren<Light>(true))
                        if (lgt.type == LightType.Directional) UnityEngine.Object.DestroyImmediate(lgt.gameObject);

                    var nestedDrop = new List<GameObject>();
                    foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr == go.transform) continue;
                        if (IsPlaceholderOrOldCloud(tr.name)) nestedDrop.Add(tr.gameObject);
                    }
                    foreach (var drop in nestedDrop)
                        if (drop) UnityEngine.Object.DestroyImmediate(drop);

                    // Unify T2..T9 8m entry/exit bland beige paving submesh (slot 1) to match each tier's own rich 2K paving (slot 0)!
                    // Note: Visual MeshRenderer only — MeshCollider is 100% untouched!
                    if (t >= 2 && go.name == "Trial Main")
                    {
                        var mr = go.GetComponent<MeshRenderer>();
                        if (mr && mr.sharedMaterials != null && mr.sharedMaterials.Length >= 2 && mr.sharedMaterials[0] != null)
                        {
                            var mats = mr.sharedMaterials;
                            mats[1] = mats[0];
                            mr.sharedMaterials = mats;
                        }
                    }

                    SceneManager.MoveGameObjectToScene(go, unifiedScene);
                    go.transform.SetParent(container.transform, false);
                }

                EditorSceneManager.CloseScene(addScene, true);
                tierRoots[t] = container;

                // Replace every removed blurry "Context rock proxy" with a REAL sculpted T2_KarstPier cliff safely clear of roads!
                if (t >= 3 && proxiesToReplace.Count > 0)
                {
                    var cliffGroup = new GameObject($"T{t}_SculptedContextCliffs");
                    cliffGroup.transform.SetParent(container.transform, false);
                    var kMat = karstTierMats[t];
                    int rIdx = 0;
                    foreach (var pr in proxiesToReplace)
                    {
                        // Skip any rock proxy right under T5 branch snow pavilion so porch stays completely clear
                        if (t == 5 && Vector3.Distance(pr.localPos, layouts[5].branch[1]) < 14f) continue;
                        // Skip any rock proxy right inside T4 beacon terrace
                        if (t == 4 && Vector3.Distance(new Vector2(pr.localPos.x, pr.localPos.z), new Vector2(26.2f, 277.5f)) < 11f) continue;

                        Vector3 safePos = PushOutsideRoute(pr.localPos, layouts[t].road, layouts[t].branch, 10.5f);
                        float targetH = Mathf.Clamp(pr.boundsSize.y * 0.95f, 11f, 26f);
                        var cliff = SpawnKarstPier(karstPrefab, cliffGroup.transform, $"T{t}_Cliff_{rIdx++:00}",
                            safePos - Vector3.up * (targetH * 0.42f), targetH, pr.yaw + rIdx * 37f, kMat, false);
                        replacedContextRocks++;
                    }
                }
            }
            Debug.Log($"[Unified] Replaced {replacedContextRocks} stretched context rock boxes with real sculpted T2_KarstPier cliffs.");

            // 5. Fix T6 west Bagua platform outer perimeter stone railing (3 cliff-facing edges)
            AddT6BaguaPerimeterRailing(tierRoots[6].transform, t6TrimMat);

            // 6. Place ALL 10 PASSED organic assets (Batch 1 + Batch 2A) + grounded cliff trees (zero floating roots!)
            var organicGroup = new GameObject("Unified_OrganicAndFoliage_Root");
            PlaceAllOrganicAndSignatureFoliage(organicGroup.transform, organicPrefabs, layouts,
                karstPrefab, karstTierMats, pinePrefab, pineRedMapleMat, pinePeachMat, pineDarkMossMat);

            // 7. Create unified main sun + HDR Camera + Cinematic Post-FX (ACES Filmic + Bloom + Aerial Depth Mist)
            var sunGo = new GameObject("NineHeaven_Unified_Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.30f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = true;
            cam.depthTextureMode |= DepthTextureMode.Depth;
            cam.fieldOfView = 56f;
            cam.nearClipPlane = 0.25f;
            cam.farClipPlane = 1800f;
            var postFX = camGo.AddComponent<NineHeavenCinematicPostFX>();
            postFX.postShader = Shader.Find("Hidden/Zaomeng/NineHeaven/CinematicPostFX");

            // 8. Capture "BEFORE" reference shots (PostFX off, flat default light, before horizon karst ring / soft cloud sea / VFX)
            postFX.enabled = false;
            sun.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
            sun.color = Color.white;
            sun.intensity = 1.2f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.60f, 0.65f, 0.70f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.70f, 0.75f, 0.80f);
            RenderSettings.fogDensity = 0.0022f;
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(Kit + "/Tier2/Tier2Sky.mat");

            var heroViews = BuildHeroViews(layouts);
            foreach (var hv in heroViews)
                CaptureShot(cam, shotDir, $"Before_T{hv.tier}_{hv.tag}", hv.pos, hv.target, hv.fov);

            // 9. Build REAL Sculpted Karst Mountain Horizon Ring (using FarLOD mesh!) + Stepped Soft Cloud Sea + Per-Tier Weather VFX
            var envRoot = new GameObject("Unified_Environment_Root");
            BuildRealKarstHorizonRing(envRoot.transform, karstFarLodPrefab ? karstFarLodPrefab : karstPrefab, karstTierMats, layouts);
            BuildSteppedSoftCloudSea(envRoot.transform, cloudMat, layouts);

            // Swap 247 ultra-high-poly (56k tri) T1_10_LotusRail render meshes ONLY in this unified scene to our 4.5k LOD copy (-12.7M tris!)
            int swappedRails = SwapLotusRailLods(lotusRailLodMesh);
            Debug.Log($"[Unified LOD] Swapped {swappedRails} T1_10_LotusRail render meshes to 4.5k LOD copy (zero baseline edits).");

            postFX.enabled = true;
            var atmoGo = new GameObject("NineHeaven_Atmosphere_Controller");
            var atmo = atmoGo.AddComponent<NineHeavenAtmosphereController>();
            atmo.mainSun = sun;
            atmo.skyboxMaterial = skyMat;
            atmo.cloudSeaMaterial = cloudMat;
            atmo.postFX = postFX;
            atmo.presets = NineHeavenAtmosphereController.CreateDefaultPresets();

            var vfxRoot = new GameObject("Unified_WeatherVFX_Root");
            atmo.vfxVolcanicEmbers = CreateWeatherVfx(vfxRoot.transform, "VFX_T4_VolcanicEmbers",
                softCircleTex, new Color(1.0f, 0.46f, 0.12f, 0.90f), new Color(1.0f, 0.20f, 0.04f, 0.0f),
                65f, 0.08f, 0.22f, 2.2f, 4.5f, new Vector3(26f, 8f, 26f), new Vector3(0.6f, 2.4f, 0.4f), false, true);
            atmo.vfxAlpineSnow = CreateWeatherVfx(vfxRoot.transform, "VFX_T5_AlpineSnow",
                softCircleTex, new Color(0.95f, 0.98f, 1.0f, 0.88f), new Color(0.90f, 0.95f, 1.0f, 0.0f),
                155f, 0.07f, 0.19f, 4.0f, 7.0f, new Vector3(36f, 16f, 36f), new Vector3(-1.4f, -2.6f, -0.6f), false, false);
            atmo.vfxThunderRain = CreateWeatherVfx(vfxRoot.transform, "VFX_T6_ThunderRain",
                softCircleTex, new Color(0.76f, 0.86f, 0.98f, 0.52f), new Color(0.68f, 0.78f, 0.90f, 0.0f),
                280f, 0.05f, 0.09f, 1.1f, 1.8f, new Vector3(34f, 18f, 34f), new Vector3(-2.5f, -18.0f, -1.5f), true, false);
            atmo.vfxForestLeaves = CreateWeatherVfx(vfxRoot.transform, "VFX_T7_ForestLeaves",
                petalTex, new Color(0.92f, 0.78f, 0.34f, 0.88f), new Color(0.65f, 0.54f, 0.20f, 0.0f),
                50f, 0.12f, 0.26f, 4.5f, 7.5f, new Vector3(34f, 14f, 34f), new Vector3(0.8f, -1.3f, 0.4f), false, false);
            atmo.vfxPeachPetals = CreateWeatherVfx(vfxRoot.transform, "VFX_T8_PeachPetals",
                petalTex, new Color(1.0f, 0.76f, 0.84f, 0.95f), new Color(1.0f, 0.88f, 0.92f, 0.0f),
                90f, 0.11f, 0.24f, 5.0f, 8.0f, new Vector3(30f, 11f, 30f), new Vector3(1.5f, -1.1f, -0.8f), false, false);
            atmo.vfxMapleLeaves = CreateWeatherVfx(vfxRoot.transform, "VFX_T9_MapleLeaves",
                petalTex, new Color(0.96f, 0.26f, 0.10f, 0.96f), new Color(0.75f, 0.16f, 0.05f, 0.0f),
                75f, 0.15f, 0.30f, 5.0f, 8.0f, new Vector3(34f, 13f, 34f), new Vector3(1.7f, -1.3f, -1.0f), false, false);

            // Dedicated HDR roaring golden-orange flame + embers inside T4_DragonBrazier
            Vector3 brazierWorld = layouts[4].origin + new Vector3(29.8f, 23.6f, 277.5f);
            var brazierFire = CreateWeatherVfx(envRoot.transform, "VFX_T4_BrazierFire",
                softCircleTex, new Color(1.6f, 1.05f, 0.30f, 0.92f), new Color(1.0f, 0.32f, 0.05f, 0.0f),
                60f, 0.32f, 0.78f, 0.80f, 1.45f, new Vector3(1.0f, 0.20f, 1.0f), new Vector3(0f, 2.3f, 0f), false, true);
            brazierFire.transform.position = brazierWorld;
            brazierFire.SetActive(true);
            PrewarmVfx(brazierFire, 2.5f);

            // 10. Sync physics & run FULL 48/48 Cross-Tier + 24/24 Organic/Landmark Clearance Capsule Tests (72/72!)
            Physics.SyncTransforms();
            var report = new StringBuilder();
            bool allPass = true;
            int passCount = 0;
            int totalCount = 0;

            report.AppendLine("=== NineHeaven Unified 9-Tier Candidate Verification (Cinema Realism Pass) ===");
            report.AppendLine("Part A: 8 Cross-Tier Junctions x 3 Lanes x 2 Directions = 48/48 No-Jump Capsule Checks");
            for (int t = 2; t <= 9; t++)
            {
                Vector3 seam = layouts[t].origin;
                report.AppendLine($"[Junction T{t - 1} -> T{t}] seam={seam:F2}");
                foreach (float lat in new[] { 0f, -2.25f, 2.25f })
                {
                    Vector3 p0 = seam + new Vector3(lat, 0f, -6f);
                    Vector3 p1 = seam + new Vector3(lat, 0f, 0f);
                    Vector3 p2 = seam + new Vector3(lat, 0f, 6f);
                    bool ok = Stone.Walk($"  T{t - 1}-T{t} lat {lat:F2}m", new[] { p0, p1, p2 }, report);
                    allPass &= ok; totalCount += 2; if (ok) passCount += 2;
                }
            }

            report.AppendLine();
            report.AppendLine("Part B: All 13/13 Organic Assets & T6 Railing Clearance Checks");
            Vector3 t9Orig = layouts[9].origin;
            foreach (float lx in new[] { -1.65f, 0f, 1.65f })
            {
                // Covers Huabiao (Z=270), LotusLamps (275.8/284.8), Lions (288.2), and Twin-Que Portal (295)!
                bool ok = Stone.Walk($"  T9 Huabiao+Lions+Portal lane {lx:F2}m",
                    new[] { t9Orig + new Vector3(lx, 22f, 260f), t9Orig + new Vector3(lx, 22f, 310f) }, report);
                allPass &= ok; totalCount += 2; if (ok) passCount += 2;
            }
            Vector3 t6Orig = layouts[6].origin;
            Vector3 baguaCenter = t6Orig + new Vector3(-23.62f, 12f, 221f);
            {
                bool ok1 = Stone.Walk("  T6 Bagua entry & diagonal (with new rail)",
                    new[] { t6Orig + new Vector3(-16.25f, 12f, 221f), t6Orig + new Vector3(-19.2f, 12f, 221f),
                            baguaCenter, baguaCenter + new Vector3(-3.35f, 0f, 1.75f) }, report);
                bool ok2 = Stone.Walk("  T6 Bagua north-south (with new rail)",
                    new[] { baguaCenter + new Vector3(1.6f, 0f, -4.0f), baguaCenter + new Vector3(1.6f, 0f, 4.0f) }, report);
                bool ok3 = Stone.Walk("  T6 ThunderGate straight past StruckSnags",
                    new[] { t6Orig + new Vector3(-16f, 15f, 265f), t6Orig + new Vector3(-16f, 15f, 290f) }, report);
                allPass &= ok1 & ok2 & ok3; totalCount += 6;
                if (ok1) passCount += 2; if (ok2) passCount += 2; if (ok3) passCount += 2;
            }
            Vector3 t7Orig = layouts[7].origin;
            {
                // Follow actual T7 road polyline through AncientTreeCanopy, ShroomRock, and ThornVines
                bool ok1 = Stone.Walk("  T7 RootBridge past Canopy+ShroomRock+ThornVines",
                    new[] { t7Orig + layouts[7].road[3], t7Orig + layouts[7].road[4], t7Orig + layouts[7].road[5] }, report);
                bool ok2 = Stone.Walk("  T7 Entry stairs past ShroomRock",
                    new[] { t7Orig + layouts[7].road[0], t7Orig + layouts[7].road[1], t7Orig + layouts[7].road[2] }, report);
                allPass &= ok1 & ok2; totalCount += 4;
                if (ok1) passCount += 2; if (ok2) passCount += 2;
            }
            Vector3 t5Orig = layouts[5].origin;
            {
                bool ok1 = Stone.Walk("  T5 Main P04 past IceCurtain & SnowPines",
                    new[] { t5Orig + new Vector3(43f, 9f, 128f), t5Orig + new Vector3(43f, 9f, 155f) }, report);
                bool ok2 = Stone.Walk("  T5 SnowPavilion porch past IceCurtain & SnowPines",
                    new[] { t5Orig + layouts[5].branch[1] + Vector3.left, t5Orig + layouts[5].branch[1] + Vector3.right * 4.5f }, report);
                allPass &= ok1 & ok2; totalCount += 4;
                if (ok1) passCount += 2; if (ok2) passCount += 2;
            }
            Vector3 t4Orig = layouts[4].origin;
            {
                bool ok1 = Stone.Walk("  T4 CliffGate straight past Lava rocks",
                    new[] { t4Orig + new Vector3(16f, 21f, 280f), t4Orig + new Vector3(16f, 21f, 304f) }, report);
                bool ok2 = Stone.Walk("  T4 Beacon stairs past LavaBank",
                    new[] { t4Orig + new Vector3(18.15f, 21f, 277.5f), t4Orig + new Vector3(21.83f, 21f, 277.5f),
                            t4Orig + new Vector3(24.3f, 21.75f, 277.5f), t4Orig + new Vector3(27.66f, 22.5f, 277.5f) }, report);
                allPass &= ok1 & ok2; totalCount += 4;
                if (ok1) passCount += 2; if (ok2) passCount += 2;
            }

            // Geometry & triangle breakdown audit
            var allRenderers = UnityEngine.Object.FindObjectsOfType<MeshRenderer>();
            long totalTris = 0;
            var meshTris = new Dictionary<string, (int count, long tris)>();
            int colliderCount = UnityEngine.Object.FindObjectsOfType<Collider>().Length;
            foreach (var r in allRenderers)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                long tri = mf.sharedMesh.triangles.Length / 3;
                totalTris += tri;
                string mn = mf.sharedMesh.name;
                meshTris.TryGetValue(mn, out var cur);
                meshTris[mn] = (cur.count + 1, cur.tris + tri);
            }
            report.AppendLine();
            report.AppendLine($"Scene Stats: MeshRenderers={allRenderers.Length}, TotalTriangles={totalTris:N0}, Colliders={colliderCount}");
            report.AppendLine("Top 8 Meshes by Total Triangles:");
            foreach (var kv in meshTris.OrderByDescending(k => k.Value.tris).Take(8))
                report.AppendLine($"  {kv.Key}: {kv.Value.count} instances, {kv.Value.tris:N0} tris");
            report.AppendLine($"Capsule Pass Summary: {passCount}/{totalCount} ({(allPass ? "ALL PASS" : "FAILED")})");
            File.WriteAllText(Path.Combine(outDir, "unified_48_verification_report.txt"), report.ToString());
            Debug.Log(report.ToString());

            // 11. Capture AFTER Hero Views (with ACES PostFX + Bloom + Depth Mist + Trilight + Real Karst Cliffs + Trees!)
            foreach (var hv in heroViews)
            {
                atmo.ApplyTierImmediate(hv.tier, hv.pos + (hv.target - hv.pos).normalized * 12f);
                PrewarmAllActiveVfx(atmo);
                CaptureShot(cam, shotDir, $"After_T{hv.tier}_{hv.tag}", hv.pos, hv.target, hv.fov);
            }

            // 12. Capture Closeups of Organic Batch 1 + Batch 2A (Huabiao, Lions, AncientTreeCanopy, SnowPine, IceCurtain, Lava, Bagua Rail)
            atmo.ApplyTierImmediate(9, t9Orig + new Vector3(0, 24f, 276f));
            PrewarmAllActiveVfx(atmo);
            CaptureShot(cam, shotDir, "Closeup_01_T9_Huabiao_Lions_TwinQue",
                t9Orig + new Vector3(0f, 24.3f, 261.0f), t9Orig + new Vector3(0f, 25.4f, 294f), 54f);
            CaptureShot(cam, shotDir, "Closeup_02_T9_Huabiao_Detail",
                t9Orig + new Vector3(-1.4f, 24.6f, 265.2f), t9Orig + new Vector3(-4.7f, 24.7f, 270.0f), 50f);

            atmo.ApplyTierImmediate(7, t7Orig + new Vector3(24f, 11f, 146f));
            PrewarmAllActiveVfx(atmo);
            CaptureShot(cam, shotDir, "Closeup_03_T7_AncientTreeCanopy",
                t7Orig + new Vector3(22.5f, 10.6f, 128.0f), t7Orig + new Vector3(24.0f, 12.0f, 152.0f), 56f);

            atmo.ApplyTierImmediate(5, t5Orig + new Vector3(62f, 12f, 134f));
            PrewarmAllActiveVfx(atmo);
            CaptureShot(cam, shotDir, "Closeup_04_T5_SnowPine_IceCurtain_Pavilion",
                t5Orig + new Vector3(54.0f, 11.8f, 125.0f), t5Orig + new Vector3(72.0f, 11.4f, 136.5f), 56f);

            atmo.ApplyTierImmediate(4, t4Orig + new Vector3(22f, 23f, 278f));
            PrewarmAllActiveVfx(atmo);
            CaptureShot(cam, shotDir, "Closeup_05_T4_LavaBank_Spire_Brazier",
                t4Orig + new Vector3(17.2f, 23.8f, 270.0f), t4Orig + new Vector3(29.8f, 22.8f, 279.5f), 56f);

            atmo.ApplyTierImmediate(6, baguaCenter + new Vector3(0, 4f, 0));
            PrewarmAllActiveVfx(atmo);
            CaptureShot(cam, shotDir, "Closeup_06_T6_Bagua_PerimeterRail",
                baguaCenter + new Vector3(8.5f, 5.2f, -8.5f), baguaCenter + new Vector3(-1.5f, 0.5f, 1.0f), 56f);
            CaptureShot(cam, shotDir, "Closeup_08_T6_StruckSnag_ThunderGate",
                t6Orig + new Vector3(-16.0f, 17.5f, 255.0f), t6Orig + new Vector3(-20.5f, 16.5f, 268.0f), 56f);

            atmo.ApplyTierImmediate(7, t7Orig + new Vector3(24f, 10f, 146f));
            PrewarmAllActiveVfx(atmo);
            CaptureShot(cam, shotDir, "Closeup_07_T7_ShroomRock_ThornVines",
                t7Orig + new Vector3(22.0f, 10.0f, 137.0f), t7Orig + new Vector3(28.0f, 9.2f, 148.0f), 54f);

            // 13. Capture all 8 Cross-Tier Junctions (now with rich 2K paving, real sculpted karst cliffs, ACES PostFX!)
            for (int t = 2; t <= 9; t++)
            {
                Vector3 seam = layouts[t].origin;
                atmo.ApplyTierImmediate(t, seam + new Vector3(0, 4f, 8f));
                PrewarmAllActiveVfx(atmo);
                CaptureShot(cam, shotDir, $"Junction_T{t - 1}_to_T{t}",
                    seam + new Vector3(0.7f, 2.2f, -12.0f), seam + new Vector3(0f, 2.0f, 22.0f), 56f);
            }

            atmo.ApplyTierImmediate(1, new Vector3(0f, 3f, 15f));
            cam.transform.SetPositionAndRotation(new Vector3(0f, 2.0f, 2.0f),
                Quaternion.LookRotation(new Vector3(0f, 1.8f, 25f) - new Vector3(0f, 2.0f, 2.0f)));

            EditorSceneManager.SaveScene(unifiedScene, ScenePath);

            // 14. Build Playable Nine-Tier Scene (clone untouched Sun Wukong Player + MainCamera + TravelHUD read-only!)
            BuildPlayableVariant(unifiedScene, camGo, atmo, postFX, shotDir, t9Orig);
            AssetDatabase.SaveAssets();

            if (!allPass)
                throw new InvalidOperationException("Unified 9-tier verification had capsule failures!");
            Debug.Log("[Unified] Saved Final 13/13 + Playable " + PlayableScenePath + $" — {passCount}/{totalCount} ALL PASS!");
        }

        static bool ShouldStripOnMerge(GameObject go)
        {
            if (go.GetComponent<Camera>()) return true;
            var l = go.GetComponent<Light>();
            if (l && l.type == LightType.Directional) return true;
            return IsPlaceholderOrOldCloud(go.name);
        }

        static bool IsPlaceholderOrOldCloud(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.StartsWith("Next tier vista envelope", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Cloud sea", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Route review camera", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Stage 2 review camera", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Route sun", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Whitebox Sun", StringComparison.OrdinalIgnoreCase);
        }

        static Dictionary<int, Material> BuildKarstTierMaterials()
        {
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>(Kit + "/Tier2/T2_KarstPier/T2_KarstPier.mat");
            if (!baseMat) throw new FileNotFoundException("Missing T2_KarstPier.mat");

            ConfigureTexture(TexDir + "/T_Karst_AlpineSnow_albedo.png", true, false);
            ConfigureTexture(TexDir + "/T_Karst_Volcanic_albedo.png", true, false);
            var snowTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_Karst_AlpineSnow_albedo.png");
            var volcTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/T_Karst_Volcanic_albedo.png");

            var dict = new Dictionary<int, Material>();
            // Per-tier color-matched real sculpted karst materials
            dict[1] = MakeKarstVariant(baseMat, "M_Karst_T1T2", null, new Color(0.92f, 0.94f, 0.92f));
            dict[2] = dict[1];
            dict[3] = MakeKarstVariant(baseMat, "M_Karst_T3_Jade", null, new Color(0.84f, 0.92f, 0.86f));
            dict[4] = MakeKarstVariant(baseMat, "M_Karst_T4_Volcanic", volcTex, new Color(0.76f, 0.72f, 0.72f));
            dict[5] = MakeKarstVariant(baseMat, "M_Karst_T5_AlpineSnow", snowTex, new Color(0.96f, 0.98f, 1.0f));
            dict[6] = MakeKarstVariant(baseMat, "M_Karst_T6_StormSlate", null, new Color(0.60f, 0.66f, 0.74f));
            dict[7] = MakeKarstVariant(baseMat, "M_Karst_T7_ForestMoss", null, new Color(0.76f, 0.86f, 0.70f));
            dict[8] = MakeKarstVariant(baseMat, "M_Karst_T8_Heaven", null, new Color(0.88f, 0.88f, 0.90f));
            dict[9] = MakeKarstVariant(baseMat, "M_Karst_T9_Summit", null, new Color(0.88f, 0.84f, 0.80f));
            return dict;
        }

        static Material MakeKarstVariant(Material src, string name, Texture2D overrideAlbedo, Color tint)
        {
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(src); AssetDatabase.CreateAsset(mat, path); }
            else mat.CopyPropertiesFromMaterial(src);
            if (overrideAlbedo) mat.SetTexture("_MainTex", overrideAlbedo);
            mat.color = tint;
            mat.SetFloat("_GlossMapScale", 0.25f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material BuildTreeVariantMaterial(string name, string albedoPath, Color tint)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(Kit + "/Tier1/T1_07_AncientPine/T1_07_AncientPine.mat");
            ConfigureTexture(albedoPath, true, false);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            string path = $"{MatDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(src); AssetDatabase.CreateAsset(mat, path); }
            else mat.CopyPropertiesFromMaterial(src);
            mat.SetTexture("_MainTex", tex);
            mat.color = tint;
            mat.SetFloat("_GlossMapScale", 0.20f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Dictionary<string, GameObject> ImportAllOrganicAssets()
        {
            var entries = new[] {
                (OrganicRoot1, "T9_CDX_GoldenLion_L"),
                (OrganicRoot1, "T9_CDX_GoldenLion_R"),
                (OrganicRoot1, "T9_CDX_SummitRockShoulder"),
                (OrganicRoot1, "T5_CDX_IceCurtain"),
                (OrganicRoot1, "T4_CDX_CooledLavaBank"),
                (OrganicRoot1, "T4_CDX_LavaSpire"),
                (OrganicRoot2, "T9_CDX_GoldenHuabiao"),
                (OrganicRoot2, "T7_CDX_AncientTreeCanopy"),
                (OrganicRoot2, "T5_CDX_SnowPine"),
                (OrganicRoot2, "T5_CDX_SnowRockShelf"),
                (OrganicRoot3, "T7_CDX_ForestShroomRock"),
                (OrganicRoot3, "T7_CDX_ThornVines"),
                (OrganicRoot3, "T6_CDX_StruckSnag"),
            };
            var result = new Dictionary<string, GameObject>();

            foreach (var (root, name) in entries)
            {
                bool isLava = name.StartsWith("T4_", StringComparison.Ordinal);
                bool isEmber = name == "T6_CDX_StruckSnag";
                bool hasEmission = isLava || isEmber;
                string texBase = $"{root}/Textures/{name}";
                ConfigureTexture(texBase + "_albedo.png", true, false);
                ConfigureTexture(texBase + "_normal.png", false, true);
                ConfigureTexture(texBase + "_ao.png", false, false);
                ConfigureTexture(texBase + "_metallic_smoothness.png", false, false);
                if (hasEmission) ConfigureTexture(texBase + "_emission.png", true, false);

                string matPath = $"{MatDir}/M_{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mat)
                {
                    mat = new Material(Shader.Find("Standard"));
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                mat.shader = Shader.Find("Standard");
                mat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(texBase + "_albedo.png"));
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texBase + "_normal.png"));
                mat.SetFloat("_BumpScale", 1.05f);
                mat.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texBase + "_ao.png"));
                mat.SetFloat("_OcclusionStrength", 0.90f);
                mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texBase + "_metallic_smoothness.png"));
                float glossScale = name.Contains("Ice") ? 0.90f : (name.Contains("Pine") || name.Contains("Canopy") || name.Contains("Rock") ? 0.25f : 0.72f);
                mat.SetFloat("_GlossMapScale", glossScale);
                mat.EnableKeyword("_NORMALMAP");
                mat.EnableKeyword("_METALLICGLOSSMAP");
                mat.enableInstancing = true;

                if (name == "T9_CDX_SummitRockShoulder") mat.color = new Color(0.92f, 0.89f, 0.84f);
                else if (name.StartsWith("T9_CDX_Golden")) mat.color = new Color(0.95f, 0.93f, 0.89f);
                else if (name == "T7_CDX_AncientTreeCanopy") mat.color = new Color(0.76f, 0.84f, 0.76f);
                else mat.color = Color.white;

                if (hasEmission)
                {
                    var emTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texBase + "_emission.png");
                    mat.SetTexture("_EmissionMap", emTex);
                    mat.SetColor("_EmissionColor", isLava ? new Color(3.4f, 1.15f, 0.28f) : new Color(2.2f, 0.72f, 0.16f));
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.black);
                }
                EditorUtility.SetDirty(mat);

                string fbxPath = $"{root}/Models/{name}.fbx";
                var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (!importer) throw new FileNotFoundException("Missing FBX importer: " + fbxPath);
                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.importNormals = ModelImporterNormals.Import;
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();

                var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                string prefabPath = $"{root}/{name}.prefab";
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
                inst.name = name;
                // Only add MeshColliders to walkable/near-road sculptural hero props (not outer cliff decoration trees)
                bool addCollider = name.Contains("Lion") || name.Contains("Huabiao");
                foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    mr.sharedMaterials = Enumerable.Repeat(mat, Math.Max(1, mr.sharedMaterials.Length)).ToArray();
                    if (addCollider && !mr.GetComponent<MeshCollider>())
                    {
                        var mf = mr.GetComponent<MeshFilter>();
                        if (mf && mf.sharedMesh)
                            mr.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    }
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
                UnityEngine.Object.DestroyImmediate(inst);
                result[name] = prefab;
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        static void ConfigureTexture(string path, bool srgb, bool normal)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!imp) throw new FileNotFoundException("Missing texture: " + path);
            bool changed = false;
            if (normal && imp.textureType != TextureImporterType.NormalMap)
            { imp.textureType = TextureImporterType.NormalMap; changed = true; }
            if (!normal && imp.textureType != TextureImporterType.Default)
            { imp.textureType = TextureImporterType.Default; changed = true; }
            if (imp.sRGBTexture != srgb)
            { imp.sRGBTexture = srgb; changed = true; }
            if (imp.maxTextureSize != 2048)
            { imp.maxTextureSize = 2048; changed = true; }
            if (changed) imp.SaveAndReimport();
        }

        static void AddT6BaguaPerimeterRailing(Transform t6Root, Material trimMat)
        {
            var railGroup = new GameObject("T6_AG_BaguaPerimeterRailing");
            railGroup.transform.SetParent(t6Root, false);

            Vector3 c = new Vector3(-23.62f, 12.0f, 221.0f);
            float half = 5.42f;
            BuildStoneRailRun(railGroup.transform, "WestRail",
                new Vector3(c.x - half, c.y, c.z - half), new Vector3(c.x - half, c.y, c.z + half), trimMat, 5);
            BuildStoneRailRun(railGroup.transform, "SouthRail",
                new Vector3(c.x - half, c.y, c.z - half), new Vector3(c.x + half, c.y, c.z - half), trimMat, 5);
            BuildStoneRailRun(railGroup.transform, "NorthRail",
                new Vector3(c.x - half, c.y, c.z + half), new Vector3(c.x + half, c.y, c.z + half), trimMat, 5);
        }

        static void BuildStoneRailRun(Transform parent, string label, Vector3 a, Vector3 b, Material mat, int bays)
        {
            var run = new GameObject(label);
            run.transform.SetParent(parent, false);
            Vector3 dir = b - a;
            float len = dir.magnitude;
            Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            Vector3 mid = (a + b) * 0.5f;

            CreateRailBox(run.transform, "Curb", mid + Vector3.up * 0.12f, new Vector3(0.32f, 0.24f, len), rot, mat, true);
            CreateRailBox(run.transform, "MidPanel", mid + Vector3.up * 0.46f, new Vector3(0.18f, 0.34f, len), rot, mat, false);
            CreateRailBox(run.transform, "TopRail", mid + Vector3.up * 0.80f, new Vector3(0.30f, 0.14f, len), rot, mat, true);

            for (int i = 0; i <= bays; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (float)i / bays);
                CreateRailBox(run.transform, $"Post_{i}", p + Vector3.up * 0.48f, new Vector3(0.38f, 0.96f, 0.38f), rot, mat, true);
                CreateRailBox(run.transform, $"PostCap_{i}", p + Vector3.up * 1.01f, new Vector3(0.44f, 0.10f, 0.44f), rot, mat, false);
                var finial = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                finial.name = $"PostOrb_{i}";
                finial.transform.SetParent(run.transform, false);
                finial.transform.localPosition = p + Vector3.up * 1.13f;
                finial.transform.localScale = new Vector3(0.24f, 0.22f, 0.24f);
                finial.GetComponent<Renderer>().sharedMaterial = mat;
                UnityEngine.Object.DestroyImmediate(finial.GetComponent<Collider>());
            }
        }

        static void CreateRailBox(Transform parent, string name, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        static void PlaceAllOrganicAndSignatureFoliage(
            Transform parent,
            Dictionary<string, GameObject> prefabs,
            Dictionary<int, TierLayout> layouts,
            GameObject karstPrefab,
            Dictionary<int, Material> karstTierMats,
            GameObject pinePrefab,
            Material redMapleMat,
            Material peachMat,
            Material darkMossMat)
        {
            // Helper to seat a real sculpted karst cliff pillar so its TOP (bounds.max.y) sits EXACTLY at rootWorldPos.y
            // extending DOWNWARD into the cloud sea — never protruding above tree roots or walkways!
            void GroundWithCliff(string id, Vector3 rootWorldPos, float cliffHeight, float yaw, Material mat)
            {
                var rock = SpawnKarstPier(karstPrefab, parent, id + "_CliffBase",
                    rootWorldPos - Vector3.up * cliffHeight, cliffHeight, yaw, mat, true);
                Physics.SyncTransforms();
                var mrs = rock.GetComponentsInChildren<MeshRenderer>(true);
                if (mrs.Length > 0)
                {
                    Bounds b = mrs[0].bounds;
                    foreach (var r in mrs) b.Encapsulate(r.bounds);
                    // Align rock crown slightly below rootWorldPos.y (+0.35m bury for roots, zero upward protrusion!)
                    rock.transform.position += Vector3.up * (rootWorldPos.y + 0.35f - b.max.y);
                }
            }

            // === TIER 9: Sculpted Huabiao on reserved pedestals + Twin Golden Lions + Rock Shoulders + Red Maple ===
            Vector3 t9 = layouts[9].origin;
            SpawnPrefab(prefabs["T9_CDX_GoldenHuabiao"], parent, "T9_GoldenHuabiao_West",
                t9 + new Vector3(-4.70f, 21.99f, 270.0f), Quaternion.Euler(0f, 180f, 0f), Vector3.one);
            SpawnPrefab(prefabs["T9_CDX_GoldenHuabiao"], parent, "T9_GoldenHuabiao_East",
                t9 + new Vector3(4.70f, 21.99f, 270.0f), Quaternion.Euler(0f, 180f, 0f), Vector3.one);

            SpawnPrefab(prefabs["T9_CDX_GoldenLion_L"], parent, "T9_GoldenLion_L",
                t9 + new Vector3(-4.15f, 22.0f, 288.2f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 1.06f);
            SpawnPrefab(prefabs["T9_CDX_GoldenLion_R"], parent, "T9_GoldenLion_R",
                t9 + new Vector3(4.15f, 22.0f, 288.2f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 1.06f);

            SpawnPrefab(prefabs["T9_CDX_SummitRockShoulder"], parent, "T9_SummitRockShoulder_West",
                t9 + new Vector3(-15.5f, 19.6f, 294.0f), Quaternion.Euler(0f, 18f, 0f), new Vector3(1.45f, 1.55f, 1.45f));
            SpawnPrefab(prefabs["T9_CDX_SummitRockShoulder"], parent, "T9_SummitRockShoulder_East",
                t9 + new Vector3(15.5f, 19.6f, 294.0f), Quaternion.Euler(0f, -162f, 0f), new Vector3(1.45f, 1.55f, 1.45f));
            SpawnPrefab(prefabs["T9_CDX_SummitRockShoulder"], parent, "T9_SummitRockShoulder_ApproachW",
                t9 + new Vector3(-12.2f, 19.4f, 263.0f), Quaternion.Euler(0f, 35f, 0f), new Vector3(1.25f, 1.35f, 1.25f));
            SpawnPrefab(prefabs["T9_CDX_SummitRockShoulder"], parent, "T9_SummitRockShoulder_ApproachE",
                t9 + new Vector3(12.2f, 19.4f, 263.0f), Quaternion.Euler(0f, -145f, 0f), new Vector3(1.25f, 1.35f, 1.25f));

            // Iconic T9.png crimson autumn maple grounded cleanly outside left parapet (X=-11.8) framing Twin-Que!
            Vector3 t9MapleL = t9 + new Vector3(-11.8f, 20.6f, 267.5f);
            GroundWithCliff("T9_RedMaple_Left", t9MapleL, 26f, 24f, karstTierMats[9]);
            SpawnTree(pinePrefab, parent, "T9_RedMaple_LeftFrame", t9MapleL, 11.8f, 42f, redMapleMat);

            Vector3 t9MapleR = t9 + new Vector3(13.8f, 20.4f, 279.0f);
            GroundWithCliff("T9_RedMaple_Right", t9MapleR, 24f, -72f, karstTierMats[9]);
            SpawnTree(pinePrefab, parent, "T9_RedMaple_RightFlank", t9MapleR, 10.2f, -125f, redMapleMat);

            // === TIER 8: Grounded Peach Blossom Trees peeking beside Vermilion Corridor ===
            Vector3 t8 = layouts[8].origin;
            foreach (var item in new[] {
                ("T8_Peach_CorridorLeft", t8 + new Vector3(28.0f, 6.4f, 213.0f), 8.2f, 30f),
                ("T8_Peach_CorridorMid", t8 + new Vector3(27.0f, 6.4f, 229.0f), 7.8f, -75f),
                ("T8_Peach_EntryGate", t8 + new Vector3(-8.2f, -0.8f, 16.0f), 7.8f, 115f)
            })
            {
                GroundWithCliff(item.Item1, item.Item2, 22f, item.Item4 + 40f, karstTierMats[8]);
                SpawnTree(pinePrefab, parent, item.Item1, item.Item2, item.Item3, item.Item4, peachMat);
            }

            // === TIER 7: Massive Gnarled Ancient Tree Canopies + Forest Shroom Rocks + Draped Thorn Vines ===
            Vector3 t7 = layouts[7].origin;
            foreach (var item in new[] {
                ("T7_AncientTree_WestAnchor", t7 + new Vector3(13.8f, 6.8f, 141.0f), 25f, 1.42f, 22f),
                ("T7_AncientTree_EastCanopy", t7 + new Vector3(36.2f, 6.8f, 154.0f), -130f, 1.48f, 24f),
                ("T7_AncientTree_FarTerrace", t7 + new Vector3(17.0f, 7.6f, 168.0f), 80f, 1.35f, 22f),
                ("T7_AncientTree_EntryFlank", t7 + new Vector3(-11.2f, -0.2f, 21.0f), 15f, 1.25f, 20f)
            })
            {
                GroundWithCliff(item.Item1, item.Item2, item.Item5, item.Item3 + 60f, karstTierMats[7]);
                SpawnPrefab(prefabs["T7_CDX_AncientTreeCanopy"], parent, item.Item1,
                    item.Item2, Quaternion.Euler(0f, item.Item3, 0f), Vector3.one * item.Item4);
            }
            // Forest Shroom Rocks seated beside the T7 root bridge & entry cliffs (safely outside walkway)
            foreach (var sr in new[] {
                ("T7_ShroomRock_BridgeE", t7 + new Vector3(30.2f, 7.8f, 149.2f), 32f, 1.25f),
                ("T7_ShroomRock_BridgeW", t7 + new Vector3(18.8f, 7.9f, 144.0f), -58f, 1.15f),
                ("T7_ShroomRock_EntryE", t7 + new Vector3(6.6f, -0.1f, 14.5f), 110f, 1.20f),
                ("T7_ShroomRock_EntryW", t7 + new Vector3(-7.2f, -0.1f, 25.0f), -25f, 1.30f)
            })
            {
                GroundWithCliff(sr.Item1, sr.Item2, 18f, sr.Item3 + 45f, karstTierMats[7]);
                SpawnPrefab(prefabs["T7_CDX_ForestShroomRock"], parent, sr.Item1,
                    sr.Item2, Quaternion.Euler(0f, sr.Item3, 0f), Vector3.one * sr.Item4);
            }
            // Thorn Vines draping cleanly along outer bridge stone flanks & ancient tree roots
            foreach (var tv in new[] {
                ("T7_ThornVines_BridgeE1", t7 + new Vector3(28.5f, 8.15f, 143.5f), 86f, new Vector3(1.45f, 1.35f, 1.35f)),
                ("T7_ThornVines_BridgeE2", t7 + new Vector3(28.8f, 8.15f, 151.0f), -94f, new Vector3(1.50f, 1.40f, 1.35f)),
                ("T7_ThornVines_BridgeW1", t7 + new Vector3(20.6f, 8.10f, 146.5f), 92f, new Vector3(1.40f, 1.30f, 1.30f)),
                ("T7_ThornVines_TreeRoot", t7 + new Vector3(16.8f, 7.20f, 139.0f), 25f, new Vector3(1.65f, 1.50f, 1.50f))
            })
            {
                SpawnPrefab(prefabs["T7_CDX_ThornVines"], parent, tv.Item1,
                    tv.Item2, Quaternion.Euler(0f, tv.Item3, 0f), tv.Item4);
            }

            // === TIER 6: Stormy Mossy Cliff Pines + Charred Lightning-Struck Snags (T6_CDX_StruckSnag) ===
            Vector3 t6 = layouts[6].origin;
            foreach (var item in new[] {
                ("T6_StormPine_LeftGate", t6 + new Vector3(-25.8f, 13.5f, 265.0f), 9.6f, 28f),
                ("T6_StormPine_RightGate", t6 + new Vector3(-6.2f, 13.8f, 277.0f), 8.8f, -140f),
                ("T6_StormPine_Entry", t6 + new Vector3(-10.2f, -0.4f, 17.0f), 8.2f, 55f)
            })
            {
                GroundWithCliff(item.Item1, item.Item2, 24f, item.Item4 + 35f, karstTierMats[6]);
                SpawnTree(pinePrefab, parent, item.Item1, item.Item2, item.Item3, item.Item4, darkMossMat);
            }
            foreach (var sn in new[] {
                ("T6_StruckSnag_GateApproachW", t6 + new Vector3(-21.8f, 14.9f, 262.0f), 38f, 1.25f),
                ("T6_StruckSnag_BaguaWest", t6 + new Vector3(-31.8f, 11.4f, 224.5f), -65f, 1.35f),
                ("T6_StruckSnag_GateApproachE", t6 + new Vector3(-9.8f, 14.8f, 264.5f), 145f, 1.18f)
            })
            {
                GroundWithCliff(sn.Item1, sn.Item2, 20f, sn.Item3 + 25f, karstTierMats[6]);
                SpawnPrefab(prefabs["T6_CDX_StruckSnag"], parent, sn.Item1,
                    sn.Item2, Quaternion.Euler(0f, sn.Item3, 0f), Vector3.one * sn.Item4);
            }

            // === TIER 5: Snow Pines (all grounded!) + Snow Rock Shelves + Ice Curtains + Pavilion Cliff Skirt ===
            Vector3 t5 = layouts[5].origin;
            SpawnPrefab(prefabs["T5_CDX_IceCurtain"], parent, "T5_IceCurtain_PavilionFlank",
                t5 + new Vector3(75.0f, 8.6f, 129.5f), Quaternion.Euler(0f, -142f, 0f), new Vector3(1.42f, 1.52f, 1.42f));
            SpawnPrefab(prefabs["T5_CDX_IceCurtain"], parent, "T5_IceCurtain_ApproachWest",
                t5 + new Vector3(36.4f, 8.6f, 148.0f), Quaternion.Euler(0f, 85f, 0f), new Vector3(1.38f, 1.48f, 1.38f));

            // Wrap cliff mountain base underneath Snow Pavilion terrace (top strictly flush at Y=7.5m, below Y=9m walkway!)
            GroundWithCliff("T5_Pavilion_MountainBase", t5 + new Vector3(72.0f, 7.6f, 137.0f), 28f, 45f, karstTierMats[5]);
            GroundWithCliff("T5_Pavilion_LeftButtress", t5 + new Vector3(57.0f, 7.2f, 135.5f), 24f, -35f, karstTierMats[5]);

            foreach (var item in new[] {
                ("T5_SnowPine_PavilionLeft", t5 + new Vector3(64.5f, 8.2f, 125.0f), 35f, 1.28f),
                ("T5_SnowPine_PavilionBack", t5 + new Vector3(79.5f, 8.6f, 144.0f), -110f, 1.45f),
                ("T5_SnowPine_MainP04West", t5 + new Vector3(35.0f, 8.2f, 136.0f), 68f, 1.32f),
                ("T5_SnowPine_MainP04East", t5 + new Vector3(51.5f, 8.4f, 154.0f), -65f, 1.25f),
                ("T5_SnowPine_Entry", t5 + new Vector3(-10.2f, -0.4f, 20.0f), 22f, 1.20f)
            })
            {
                GroundWithCliff(item.Item1, item.Item2, 22f, item.Item3 + 50f, karstTierMats[5]);
                SpawnPrefab(prefabs["T5_CDX_SnowPine"], parent, item.Item1,
                    item.Item2, Quaternion.Euler(0f, item.Item3, 0f), Vector3.one * item.Item4);
            }

            SpawnPrefab(prefabs["T5_CDX_SnowRockShelf"], parent, "T5_SnowRockShelf_PavilionBase",
                t5 + new Vector3(68.5f, 7.2f, 127.0f), Quaternion.Euler(0f, -35f, 0f), new Vector3(1.45f, 1.35f, 1.45f));
            SpawnPrefab(prefabs["T5_CDX_SnowRockShelf"], parent, "T5_SnowRockShelf_P04West",
                t5 + new Vector3(34.5f, 7.6f, 144.0f), Quaternion.Euler(0f, 80f, 0f), new Vector3(1.40f, 1.30f, 1.40f));

            // === TIER 4: Glowing Cooled Lava Banks & Lava Spires + Grounded Crimson Autumn Tree ===
            Vector3 t4 = layouts[4].origin;
            SpawnPrefab(prefabs["T4_CDX_CooledLavaBank"], parent, "T4_CooledLavaBank_BeaconFlank",
                t4 + new Vector3(32.8f, 19.5f, 272.2f), Quaternion.Euler(0f, -125f, 0f), new Vector3(1.38f, 1.38f, 1.38f));
            SpawnPrefab(prefabs["T4_CDX_CooledLavaBank"], parent, "T4_CooledLavaBank_WestApproach",
                t4 + new Vector3(8.2f, 19.8f, 277.5f), Quaternion.Euler(0f, 70f, 0f), new Vector3(1.35f, 1.35f, 1.35f));
            SpawnPrefab(prefabs["T4_CDX_LavaSpire"], parent, "T4_LavaSpire_BeaconNorth",
                t4 + new Vector3(33.2f, 19.0f, 285.0f), Quaternion.Euler(0f, -110f, 0f), new Vector3(1.75f, 1.95f, 1.75f));
            SpawnPrefab(prefabs["T4_CDX_LavaSpire"], parent, "T4_LavaSpire_GateWest",
                t4 + new Vector3(6.0f, 19.0f, 291.0f), Quaternion.Euler(0f, 45f, 0f), new Vector3(1.60f, 1.80f, 1.60f));
            SpawnPrefab(prefabs["T4_CDX_LavaSpire"], parent, "T4_LavaSpire_EntryFlank",
                t4 + new Vector3(11.5f, -1.2f, 22.0f), Quaternion.Euler(0f, -40f, 0f), new Vector3(1.45f, 1.65f, 1.45f));

            Vector3 t4Maple = t4 + new Vector3(7.5f, 19.5f, 275.5f);
            GroundWithCliff("T4_RedMaple_Gate", t4Maple, 24f, 15f, karstTierMats[4]);
            SpawnTree(pinePrefab, parent, "T4_RedMaple_CliffGateLeft", t4Maple, 10.2f, 35f, redMapleMat);

            // === TIER 3: Grounded Ancient Pine Left + Soft Pink Blossom Right framing Jade Moon-Gate ===
            Vector3 t3 = layouts[3].origin;
            foreach (var item in new[] {
                ("T3_AncientPine_LeftFrame", t3 + new Vector3(8.2f, 1.2f, 67.0f), 9.2f, 48f, (Material)null),
                ("T3_Blossom_RightTerrace", t3 + new Vector3(26.5f, 1.2f, 71.0f), 7.6f, -120f, peachMat),
                ("T3_AncientPine_Entry", t3 + new Vector3(10.2f, -0.4f, 19.0f), 7.8f, -45f, (Material)null)
            })
            {
                GroundWithCliff(item.Item1, item.Item2, 22f, item.Item4 + 30f, karstTierMats[3]);
                SpawnTree(pinePrefab, parent, item.Item1, item.Item2, item.Item3, item.Item4, item.Item5);
            }
        }

        static void SpawnPrefab(GameObject prefab, Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.SetPositionAndRotation(pos, rot);
            inst.transform.localScale = scale;
        }

        static void SpawnTree(GameObject pinePrefab, Transform parent, string name, Vector3 pos, float targetHeight, float yaw, Material overrideMat)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(pinePrefab);
            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            // Compute native prefab height and scale cleanly to targetHeight
            var renderers = inst.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float h = Mathf.Max(0.1f, b.size.y);
                float s = targetHeight / h;
                inst.transform.localScale = Vector3.one * s;
                // Ground bottom cleanly at pos.y
                Physics.SyncTransforms();
                Bounds nb = renderers[0].bounds;
                foreach (var r in renderers) nb.Encapsulate(r.bounds);
                inst.transform.position += Vector3.up * (pos.y - nb.min.y);
                if (overrideMat)
                    foreach (var r in renderers)
                        r.sharedMaterials = Enumerable.Repeat(overrideMat, Math.Max(1, r.sharedMaterials.Length)).ToArray();
            }
            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);
        }

        static GameObject SpawnKarstPier(GameObject karstPrefab, Transform parent, string name, Vector3 localOrWorldPos, float targetHeight, float yaw, Material mat, bool isWorldPos)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(karstPrefab);
            inst.name = name;
            inst.transform.SetParent(parent, false);
            if (isWorldPos) inst.transform.position = localOrWorldPos;
            else inst.transform.localPosition = localOrWorldPos;
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

            var renderers = inst.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                float s = targetHeight / Mathf.Max(0.1f, b.size.y);
                inst.transform.localScale = Vector3.one * s;
                foreach (var r in renderers)
                {
                    if (mat) r.sharedMaterials = Enumerable.Repeat(mat, Math.Max(1, r.sharedMaterials.Length)).ToArray();
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = true;
                }
            }
            foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(col);
            return inst;
        }

        static Vector3 PushOutsideRoute(Vector3 pos, Vector3[] road, Vector3[] branch, float minClear)
        {
            Vector3 p = pos;
            for (int iter = 0; iter < 3; iter++)
            {
                Vector3 nearest = ClosestOnPolylines(p, road, branch);
                Vector3 delta = new Vector3(p.x - nearest.x, 0f, p.z - nearest.z);
                float d = delta.magnitude;
                if (d >= minClear) break;
                Vector3 dir = d > 1e-3f ? delta / d : Vector3.right;
                p += dir * (minClear - d + 0.5f);
            }
            return p;
        }

        static Vector3 ClosestOnPolylines(Vector3 p, Vector3[] a, Vector3[] b)
        {
            Vector3 best = a[0];
            float bestSq = float.PositiveInfinity;
            foreach (var poly in new[] { a, b })
            {
                if (poly == null || poly.Length < 2) continue;
                for (int i = 1; i < poly.Length; i++)
                {
                    Vector3 s0 = poly[i - 1], s1 = poly[i];
                    Vector2 v = new Vector2(s1.x - s0.x, s1.z - s0.z);
                    float lenSq = v.sqrMagnitude;
                    float t = lenSq > 1e-5f ? Mathf.Clamp01(Vector2.Dot(new Vector2(p.x - s0.x, p.z - s0.z), v) / lenSq) : 0f;
                    Vector3 q = Vector3.Lerp(s0, s1, t);
                    float dSq = (p.x - q.x) * (p.x - q.x) + (p.z - q.z) * (p.z - q.z);
                    if (dSq < bestSq) { bestSq = dSq; best = q; }
                }
            }
            return best;
        }

        static void BuildRealKarstHorizonRing(
            Transform parent,
            GameObject karstPrefab,
            Dictionary<int, Material> karstTierMats,
            Dictionary<int, TierLayout> layouts)
        {
            var peaksRoot = new GameObject("Real_Sculpted_Karst_Horizon_Ring");
            peaksRoot.transform.SetParent(parent, false);

            var centers = new List<(float z, Vector3 pt, int tier)>
            {
                (0f, new Vector3(0, 0, 0), 1),
                (210f, new Vector3(35, 22, 210), 1)
            };
            for (int t = 2; t <= 9; t++)
            {
                Vector3 o = layouts[t].origin;
                Vector3 mid = o + layouts[t].road[layouts[t].road.Length / 2];
                centers.Add((o.z, o, t));
                centers.Add((mid.z, mid, t));
            }
            centers.Add((layouts[9].origin.z + layouts[9].road.Last().z, layouts[9].origin + layouts[9].road.Last(), 9));

            var rng = new System.Random(202612);
            int idx = 0;
            for (float z = 80f; z <= 3040f; z += 130f)
            {
                var (refPt, tier) = SampleCenterAndTierAtZ(centers, z);
                var kMat = karstTierMats[tier];
                foreach (float side in new[] { -1f, 1f })
                {
                    // Near-mid majestic sculpted karst peak + far towering misty range
                    for (int band = 0; band < 2; band++)
                    {
                        float dist = band == 0
                            ? 105f + (float)rng.NextDouble() * 75f
                            : 235f + (float)rng.NextDouble() * 145f;
                        float dz = (float)(rng.NextDouble() - 0.5) * 60f;
                        float height = (band == 0 ? 78f : 135f) * (0.78f + (float)rng.NextDouble() * 0.48f);
                        Vector3 pos = new Vector3(
                            refPt.x + side * dist,
                            refPt.y - height * 0.42f - band * 16f,
                            z + dz);
                        SpawnKarstPier(karstPrefab, peaksRoot.transform, $"HorizonKarst_{idx++:000}",
                            pos, height, (float)rng.NextDouble() * 360f, kMat, true);
                    }
                }
            }

            // Dramatic far cloud-sea karst ranges framing left & right behind Tier 9 Twin-Que (center archway X in [-90,+90] stays wide open!)
            Vector3 summit = layouts[9].origin + layouts[9].road.Last();
            foreach (float xOff in new[] { -260f, -155f, -105f, 105f, 160f, 265f })
            {
                float zOff = 195f + Mathf.Abs(xOff) * 0.30f;
                float height = 110f + (idx % 3) * 28f;
                SpawnKarstPier(karstPrefab, peaksRoot.transform, $"SummitHorizonKarst_{idx++:000}",
                    new Vector3(summit.x + xOff, summit.y - height * 0.52f, summit.z + zOff),
                    height, xOff * 1.1f, karstTierMats[9], true);
            }
        }

        static (Vector3 pt, int tier) SampleCenterAndTierAtZ(List<(float z, Vector3 pt, int tier)> pts, float z)
        {
            if (z <= pts[0].z) return (pts[0].pt, pts[0].tier);
            for (int i = 1; i < pts.Count; i++)
            {
                if (z <= pts[i].z)
                {
                    float u = Mathf.InverseLerp(pts[i - 1].z, pts[i].z, z);
                    return (Vector3.Lerp(pts[i - 1].pt, pts[i].pt, u), pts[i].tier);
                }
            }
            var last = pts[pts.Count - 1];
            return (last.pt, last.tier);
        }

        static void BuildSteppedSoftCloudSea(Transform parent, Material cloudMat, Dictionary<int, TierLayout> layouts)
        {
            var seaRoot = new GameObject("Stepped_Soft_Cloud_Sea");
            seaRoot.transform.SetParent(parent, false);

            for (int t = 1; t <= 9; t++)
            {
                Vector3 center = t == 1
                    ? new Vector3(36f, 16f, 210f)
                    : layouts[t].origin + layouts[t].road[layouts[t].road.Length / 2];

                for (int layer = 0; layer < 2; layer++)
                {
                    var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
                    plane.name = $"CloudSea_T{t}_L{layer}";
                    UnityEngine.Object.DestroyImmediate(plane.GetComponent<Collider>());
                    plane.transform.SetParent(seaRoot.transform, false);
                    plane.transform.position = new Vector3(center.x, center.y - 22f - layer * 14f, center.z);
                    plane.transform.localScale = new Vector3(120f, 1f, 75f);
                    var mr = plane.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = cloudMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
        }

        static GameObject CreateWeatherVfx(
            Transform parent, string name, Texture2D spriteTex,
            Color startCol, Color endCol, float rate, float minSize, float maxSize,
            float minLife, float maxLife, Vector3 boxScale, Vector3 velocity,
            bool stretchedRain, bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = 0.25f;
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = startCol;
            main.maxParticles = 900;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxScale;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(velocity.x - 0.35f, velocity.x + 0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(velocity.y * 0.85f, velocity.y * 1.15f);
            vel.z = new ParticleSystem.MinMaxCurve(velocity.z - 0.35f, velocity.z + 0.35f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(startCol, 0f), new GradientColorKey(endCol, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(startCol.a, 0.15f),
                        new GradientAlphaKey(startCol.a, 0.78f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (stretchedRain)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.lengthScale = 6.5f;
                pr.velocityScale = 0.04f;
            }
            else
            {
                pr.renderMode = ParticleSystemRenderMode.Billboard;
            }

            string matPath = $"{MatDir}/M_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader sh = Shader.Find(additive ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended");
            if (!sh) sh = Shader.Find("Particles/Standard Unlit");
            if (!mat)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.shader = sh;
            mat.mainTexture = spriteTex;
            EditorUtility.SetDirty(mat);
            pr.sharedMaterial = mat;

            go.SetActive(false);
            return go;
        }

        static Texture2D EnsureSoftParticleTexture(string assetPath, bool petalShape)
        {
            string fullPath = Path.Combine(Application.dataPath, "../" + assetPath);
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f;
                    float v = (y + 0.5f) / N * 2f - 1f;
                    float a;
                    if (petalShape)
                    {
                        float ux = u * 1.45f;
                        float vy = v * 0.95f;
                        float d = Mathf.Sqrt(ux * ux + vy * vy);
                        a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.45f, 0.96f, d));
                    }
                    else
                    {
                        float d = Mathf.Sqrt(u * u + v * v);
                        a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.15f, 0.98f, d));
                        a = a * a;
                    }
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp)
            {
                imp.alphaIsTransparency = true;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        static Material CreateOrUpdateMat(string path, string shaderName)
        {
            var sh = Shader.Find(shaderName);
            if (!sh) throw new InvalidOperationException("Shader not found: " + shaderName);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = sh;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void PrewarmAllActiveVfx(NineHeavenAtmosphereController atmo)
        {
            foreach (var g in new[] { atmo.vfxVolcanicEmbers, atmo.vfxAlpineSnow, atmo.vfxThunderRain,
                                      atmo.vfxForestLeaves, atmo.vfxPeachPetals, atmo.vfxMapleLeaves })
                if (g && g.activeSelf) PrewarmVfx(g, 3.0f);
        }

        static void PrewarmVfx(GameObject go, float seconds)
        {
            var ps = go.GetComponent<ParticleSystem>();
            if (!ps) return;
            ps.Clear(true);
            ps.Simulate(seconds, true, true, false);
        }

        struct HeroView { public int tier; public string tag; public Vector3 pos; public Vector3 target; public float fov; }

        static List<HeroView> BuildHeroViews(Dictionary<int, TierLayout> layouts)
        {
            return new List<HeroView>
            {
                new HeroView { tier = 2, tag = "Bridge", pos = layouts[2].origin + new Vector3(-47.5f, 8.2f, 102f), target = layouts[2].origin + new Vector3(-46f, 6.5f, 130f), fov = 56f },
                new HeroView { tier = 3, tag = "MoonGate", pos = layouts[3].origin + new Vector3(17f, 4.0f, 59f), target = layouts[3].origin + new Vector3(17f, 4.8f, 77f), fov = 56f },
                new HeroView { tier = 4, tag = "CliffBeacon", pos = layouts[4].origin + new Vector3(14.5f, 23.4f, 268f), target = layouts[4].origin + new Vector3(22f, 23.6f, 286f), fov = 56f },
                new HeroView { tier = 5, tag = "SnowPavilion", pos = layouts[5].origin + new Vector3(54f, 11.6f, 125f), target = layouts[5].origin + new Vector3(72f, 11.4f, 136.5f), fov = 56f },
                new HeroView { tier = 6, tag = "ThunderGate", pos = layouts[6].origin + new Vector3(-16f, 17.2f, 259f), target = layouts[6].origin + new Vector3(-16f, 18.8f, 273f), fov = 56f },
                new HeroView { tier = 7, tag = "RootBridge", pos = layouts[7].origin + new Vector3(22.5f, 10.6f, 128f), target = layouts[7].origin + new Vector3(24.5f, 11.8f, 152f), fov = 56f },
                new HeroView { tier = 8, tag = "Corridor", pos = layouts[8].origin + new Vector3(36f, 10.6f, 206f), target = layouts[8].origin + new Vector3(44f, 11.0f, 226f), fov = 56f },
                new HeroView { tier = 9, tag = "TwinQue", pos = layouts[9].origin + new Vector3(0f, 24.3f, 261.5f), target = layouts[9].origin + new Vector3(0f, 25.4f, 295f), fov = 54f }
            };
        }

        static void CaptureShot(Camera cam, string outDir, string name, Vector3 pos, Vector3 target, float fov)
        {
            cam.fieldOfView = fov;
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation((target - pos).normalized, Vector3.up));
            int w = 1280, h = 720;
            // Render into sRGB ARGB32 target while camera uses internal HDR FP16 -> OnRenderImage ACES + Bloom outputs crisp sRGB!
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = prev;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static Mesh LoadLodMesh(string fbxPath)
        {
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (!imp) return null;
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.SaveAndReimport();
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (!go) return null;
            var mf = go.GetComponentInChildren<MeshFilter>(true);
            return mf ? mf.sharedMesh : null;
        }

        static GameObject LoadLodPrefab(string fbxPath)
        {
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (!imp) return null;
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        }

        static int SwapLotusRailLods(Mesh lodMesh)
        {
            if (!lodMesh) return 0;
            int swapped = 0;
            foreach (var mf in UnityEngine.Object.FindObjectsOfType<MeshFilter>())
            {
                if (!mf || !mf.sharedMesh) continue;
                if (mf.sharedMesh.name == "T1_10_LotusRail" || mf.gameObject.name.Contains("T1_10_LotusRail"))
                {
                    if (mf.sharedMesh.triangles.Length / 3 > 10000)
                    {
                        mf.sharedMesh = lodMesh;
                        swapped++;
                    }
                }
            }
            return swapped;
        }

        static void BuildPlayableVariant(
            Scene unifiedScene,
            GameObject previewCamGo,
            NineHeavenAtmosphereController atmo,
            NineHeavenCinematicPostFX previewPostFX,
            string shotDir,
            Vector3 t9Orig)
        {
            const string travelScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
            if (!File.Exists(Path.Combine(Application.dataPath, "../" + travelScenePath)))
            {
                Debug.LogWarning("NineHeaven_Travel.unity not found; skipping playable variant.");
                return;
            }

            // Open NineHeaven_Travel.unity read-only (Additive) and clone ONLY Player + MainCamera + TravelHUD (zero edits to baseline!)
            var travelScene = EditorSceneManager.OpenScene(travelScenePath, OpenSceneMode.Additive);
            GameObject player = null;
            GameObject travelCam = null;
            GameObject travelHud = null;
            foreach (var root in travelScene.GetRootGameObjects())
            {
                if (root.name == "Player") player = root;
                else if (root.name == "MainCamera") travelCam = root;
                else if (root.name == "TravelHUD") travelHud = root;
            }

            if (player && travelCam)
            {
                // Move untouched Player, MainCamera, and TravelHUD into our new unified playable scene
                SceneManager.MoveGameObjectToScene(player, unifiedScene);
                SceneManager.MoveGameObjectToScene(travelCam, unifiedScene);
                if (travelHud) SceneManager.MoveGameObjectToScene(travelHud, unifiedScene);

                // Close baseline scene WITHOUT saving so NineHeaven_Travel.unity stays 100% untouched!
                EditorSceneManager.CloseScene(travelScene, true);

                // Disable/remove the static preview camera so Wukong's MainCamera is the active camera
                var previewCam = previewCamGo.GetComponent<Camera>();
                var wukongCam = travelCam.GetComponent<Camera>();
                if (wukongCam)
                {
                    wukongCam.clearFlags = CameraClearFlags.Skybox;
                    wukongCam.allowHDR = true;
                    wukongCam.depthTextureMode |= DepthTextureMode.Depth;
                    wukongCam.farClipPlane = 1800f;
                    var wukongPost = travelCam.GetComponent<NineHeavenCinematicPostFX>()
                        ?? travelCam.AddComponent<NineHeavenCinematicPostFX>();
                    wukongPost.postShader = previewPostFX.postShader;
                    atmo.postFX = wukongPost;
                }
                atmo.followTarget = player.transform;

                var tour = atmo.gameObject.AddComponent<NineHeavenQuickTour>();
                tour.player = player.transform;
                tour.atmosphere = atmo;

                // Capture Wukong Hero Scale & Grounding Shot right on T9 Royal Approach in front of Huabiao + Lions + Twin-Que!
                var cc = player.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                Vector3 heroPos = t9Orig + new Vector3(0f, 22.02f, 273.5f);
                player.transform.SetPositionAndRotation(heroPos, Quaternion.identity);
                Physics.SyncTransforms();

                atmo.ApplyTierImmediate(9, heroPos + Vector3.forward * 10f);
                PrewarmAllActiveVfx(atmo);
                // Temporarily use previewCam with postFX synced to capture a crisp over-the-shoulder Wukong shot!
                if (previewCam)
                {
                    previewPostFX.enabled = true;
                    atmo.postFX = previewPostFX;
                    atmo.ApplyTierImmediate(9, heroPos + Vector3.forward * 10f);
                    CaptureShot(previewCam, shotDir, "Closeup_09_Wukong_At_T9_TwinQue",
                        heroPos + new Vector3(1.1f, 2.15f, -5.2f), heroPos + new Vector3(0f, 2.6f, 18.0f), 54f);
                }

                // Move Sun Wukong cleanly to Tier 1 Opening Spawn (0, 0.25, 4.0) facing +Z and remove preview camera
                player.transform.SetPositionAndRotation(new Vector3(0f, 0.25f, 4.0f), Quaternion.identity);
                if (cc) cc.enabled = true;
                if (travelCam)
                {
                    travelCam.transform.SetPositionAndRotation(
                        new Vector3(0f, 2.8f, -2.5f),
                        Quaternion.LookRotation((new Vector3(0f, 1.5f, 6f) - new Vector3(0f, 2.8f, -2.5f)).normalized, Vector3.up));
                }
                if (wukongCam) atmo.postFX = wukongCam.GetComponent<NineHeavenCinematicPostFX>();
                UnityEngine.Object.DestroyImmediate(previewCamGo);
                atmo.ApplyTierImmediate(1, new Vector3(0f, 3f, 12f));

                EditorSceneManager.SaveScene(unifiedScene, PlayableScenePath);
                Debug.Log("[Unified Playable] Saved playable Wukong 9-Tier scene: " + PlayableScenePath);
            }
            else
            {
                EditorSceneManager.CloseScene(travelScene, true);
                Debug.LogWarning("Could not find Player/MainCamera in NineHeaven_Travel.unity");
            }
        }
    }
}
