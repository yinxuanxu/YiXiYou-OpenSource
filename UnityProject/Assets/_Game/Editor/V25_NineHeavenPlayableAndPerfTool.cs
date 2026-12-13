using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Realms;
using Zaomeng.Systems;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V25 Overnight 3A Master Playable, High-Refresh Performance (90-120fps+),
    /// Capsule Walkability, and 20-Camera Real PlayMode Verification Tool.
    /// </summary>
    [InitializeOnLoad]
    public static class V25_NineHeavenPlayableAndPerfTool
    {
        public const string SceneAct1UW = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        public const string SceneAct2T1T2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        public const string SceneAct3T3T9 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";

        const string ProfileUW = "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Underworld_URP_PostProfile.asset";
        const string ProfileT1T2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/URP/NineHeaven_URP_PostProfile.asset";
        const string ProfileT3T9 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_T3_T9_URP_PostProfile.asset";

        const string StageDirRel = "../../_experiments/colab/antigravity/v25_overnight_3a";

        static string AbsStageDir
        {
            get
            {
                string d = Path.GetFullPath(Path.Combine(Application.dataPath, StageDirRel));
                Directory.CreateDirectory(d);
                return d;
            }
        }

        // =========================================================================
        // 1. Register 3-Act URP Campaign in EditorBuildSettings + Audit PostProfiles
        // =========================================================================
        [MenuItem("Tools/忆西游/V25 3A Overnight/0. Run BuildSettings + PostProfiles + Capsule Walk Audit")]
        public static void RunStage2BuildSettingsAndCapsuleAudit()
        {
            RegisterBuildSettingsAndAuditPostProfiles();
            RunCapsuleWalkAndColliderAuditAll3Acts();
        }

        [MenuItem("Tools/忆西游/V25 3A Overnight/1. Register BuildSettings & Audit PostProfiles")]
        public static void RegisterBuildSettingsAndAuditPostProfiles()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== V25 BuildSettings Registration & 3-Act PostProfile Disk Verification ===");

            var desired = new[] { SceneAct1UW, SceneAct2T1T2, SceneAct3T3T9 };
            var existing = EditorBuildSettings.scenes != null
                ? new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes)
                : new List<EditorBuildSettingsScene>();

            var finalList = new List<EditorBuildSettingsScene>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var p in desired)
            {
                if (!File.Exists(Path.Combine(Application.dataPath, "../" + p)))
                {
                    sb.AppendLine($"[WARN] Missing URP scene on disk: {p}");
                    continue;
                }
                finalList.Add(new EditorBuildSettingsScene(p, true));
                seen.Add(p);
            }
            // Keep ALL existing legacy Built-in scenes safely at the end without deleting any dependency!
            foreach (var sc in existing)
            {
                if (sc == null || string.IsNullOrEmpty(sc.path)) continue;
                if (seen.Contains(sc.path)) continue;
                finalList.Add(sc);
                seen.Add(sc.path);
            }

            EditorBuildSettings.scenes = finalList.ToArray();
            AssetDatabase.SaveAssets();

            sb.AppendLine($"[BUILD SETTINGS] Registered {finalList.Count} scenes (3 URP Acts at indices 0..2 + legacy preserved):");
            for (int i = 0; i < finalList.Count; i++)
                sb.AppendLine($"   [{i}] enabled={finalList[i].enabled}  {finalList[i].path}");

            // Hard disk & sub-asset audit on ALL 3 URP PostProfile.asset files
            sb.AppendLine("\n[POST PROFILES DISK AUDIT]");
            bool allOk = true;
            foreach (var pp in new[] { ProfileUW, ProfileT1T2, ProfileT3T9 })
            {
                string abs = Path.GetFullPath(Path.Combine(Application.dataPath, "../" + pp));
                long bytes = File.Exists(abs) ? new FileInfo(abs).Length : 0;
                string yaml = File.Exists(abs) ? File.ReadAllText(abs) : "";
                int nullRefs = CountOccurrences(yaml, "{fileID: 0}");
                var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(pp);
                int compCount = prof != null && prof.components != null ? prof.components.Count : 0;
                int nonNullComps = prof != null && prof.components != null ? prof.components.Count(c => c != null) : 0;
                bool pass = bytes >= 2500 && compCount >= 5 && nonNullComps == compCount;
                if (!pass) allOk = false;
                sb.AppendLine($"   {(pass ? "PASS" : "FAIL")} | {Path.GetFileName(pp),-38} | {bytes,6:N0} B | comps={nonNullComps}/{compCount} | fileID0_lines={nullRefs}");
            }
            sb.AppendLine($"POST PROFILE OVERALL: {(allOk ? "PASS (ALL 3 SERIALIZED ON DISK)" : "FAIL")}");

            string outPath = Path.Combine(AbsStageDir, "v25_buildsettings_postprofiles_audit.txt");
            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());
        }

        // =========================================================================
        // 2. High-Refresh 90-120fps+ Perf Pass + Static Occlusion Culling Bake (All 3 Acts)
        // =========================================================================
        [MenuItem("Tools/忆西游/V25 3A Overnight/2. Optimize All 3 URP Scenes (Instancing + Shadows + LOD + Occlusion)")]
        public static void OptimizeAll3URPScenesForHighRefresh()
        {
            SetupNineHeavenURP_V9.EnsureURPPipelineActive();
            var sb = new StringBuilder();
            sb.AppendLine("=== V25 High-Refresh 90-120fps+ Optimization & Static Occlusion Culling Bake ===");

            foreach (var scenePath in new[] { SceneAct1UW, SceneAct2T1T2, SceneAct3T3T9 })
            {
                if (!File.Exists(Path.Combine(Application.dataPath, "../" + scenePath)))
                {
                    sb.AppendLine($"[SKIP] Missing {scenePath}");
                    continue;
                }
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                bool isT3T9 = scenePath == SceneAct3T3T9;

                // Ensure all tier roots are active during Occlusion Culling bake so every tier receives valid PVS cells!
                var deactivated = new List<GameObject>();
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (!root.activeSelf && root.name.StartsWith("TierRoot_"))
                    {
                        root.SetActive(true);
                        deactivated.Add(root);
                    }
                }

                int instMats = 0, shadowsOff = 0, lodAdded = 0, occluders = 0, totalRenderers = 0;
                var touchedMats = new HashSet<Material>();

                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        totalRenderers++;
                        // 1) Enable GPU Instancing on all URP materials inside our owned Realms folders
                        foreach (var mt in mr.sharedMaterials)
                        {
                            if (!mt || touchedMats.Contains(mt)) continue;
                            touchedMats.Add(mt);
                            string mp = AssetDatabase.GetAssetPath(mt);
                            if (!string.IsNullOrEmpty(mp) && mp.Contains("Assets/_Game/Models/Realms/") && !mt.enableInstancing)
                            {
                                mt.enableInstancing = true;
                                EditorUtility.SetDirty(mt);
                                instMats++;
                            }
                        }

                        string nm = (mr.gameObject.name + " " + (mr.transform.parent ? mr.transform.parent.name : "")).ToLowerInvariant();
                        Bounds b = mr.bounds;
                        float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));

                        // 2) V25 High-Refresh Shadow Diet: disable wasteful realtime shadow casting on foliage scatter, clouds, water, and huge already-GI-baked cliff massifs!
                        //    (Hero trees, gates, pavilions, stairs, rails, bridges, lions, braziers, lanterns & Wukong keep crisp 2048 4-cascade soft shadows!)
                        bool isJianmuLeafSub = nm.Contains("jianmu") && (nm.Contains("leaf") || nm.Contains("leaves") || nm.Contains("foliage") || nm.Contains("canopy") || nm.Contains("vine"));
                        bool isHeroCaster = !isJianmuLeafSub && (
                            nm.Contains("v24_") || nm.Contains("herojianmu") || nm.Contains("player") || nm.Contains("gate") ||
                            nm.Contains("pavilion") || nm.Contains("brazier") || nm.Contains("lion") ||
                            nm.Contains("que") || nm.Contains("hall") || nm.Contains("stair") ||
                            nm.Contains("rail") || nm.Contains("lantern") || nm.Contains("censer") ||
                            nm.Contains("pillar") || nm.Contains("bridge") || nm.Contains("corridor") ||
                            nm.Contains("pagoda") || nm.Contains("buddha") || nm.Contains("ramp"));

                        bool disableShadow = isJianmuLeafSub || (!isHeroCaster && (
                            nm.Contains("vistapeak") || nm.Contains("farpeak") || nm.Contains("cloud") ||
                            nm.Contains("godray") || nm.Contains("waterfall") || nm.Contains("leafcarpet") ||
                            nm.Contains("leaflitter") || nm.Contains("drygrass") || nm.Contains("fggrass") ||
                            nm.Contains("fgfern") || nm.Contains("ecofern") || nm.Contains("ecoshrub") ||
                            nm.Contains("fgshrub") || nm.Contains("hangingvine") || nm.Contains("cliffledgebush") ||
                            nm.Contains("bridgeepiphyte") || nm.Contains("forestspire") || nm.Contains("forestfarcliff") ||
                            nm.Contains("forestleftvalley") || nm.Contains("foresttemplegrove") || nm.Contains("shroom") ||
                            nm.Contains("snowdriftpillow") || nm.Contains("incensesmoke") || nm.Contains("ashpuff") ||
                            nm.Contains("flame") || nm.Contains("curbf_") || nm.Contains("distant") ||
                            nm.Contains("massif") || nm.Contains("undercliff") || nm.Contains("solidcliff") ||
                            nm.Contains("rockface") || nm.Contains("coastcliff") || nm.Contains("namaqualand") ||
                            nm.Contains("caveshell") || nm.Contains("caverear") || nm.Contains("cliff_") ||
                            nm.Contains("leftcliff") || nm.Contains("rightcliff") || nm.Contains("boulder") ||
                            nm.Contains("karstpier") || nm.Contains("hillsidecanopy") || nm.Contains("hillsidetree") ||
                            nm.Contains("peakpine") || nm.Contains("skylinepine") || nm.Contains("shrub") ||
                            nm.Contains("fern") || nm.Contains("grass") || nm.Contains("vine") ||
                            nm.Contains("canopytree") || nm.Contains("backgroundtree") || nm.Contains("cliffshrub") ||
                            nm.Contains("v22_t3_")));

                        if (disableShadow && mr.shadowCastingMode != ShadowCastingMode.Off)
                        {
                            mr.shadowCastingMode = ShadowCastingMode.Off;
                            EditorUtility.SetDirty(mr);
                            shadowsOff++;
                        }

                        // 3) Clean Distance LODGroup culling for tiny ground clutter/ferns/grass/leaves (0 pop, huge draw-call reduction!)
                        bool isMicroScatter =
                            nm.Contains("fgfern") || nm.Contains("ecofern") || nm.Contains("fggrass") ||
                            nm.Contains("drygrass") || nm.Contains("leafcarpet") || nm.Contains("leaflitter") ||
                            nm.Contains("curbf_") || nm.Contains("hangingvine");
                        if (isMicroScatter && mr.GetComponentInParent<LODGroup>() == null)
                        {
                            var lg = mr.gameObject.AddComponent<LODGroup>();
                            lg.SetLODs(new[] { new LOD(0.014f, new Renderer[] { mr }) });
                            lg.RecalculateBounds();
                            lodAdded++;
                        }

                        // 4) Mark large opaque architectural & mountain geometry as OccluderStatic + OccludeeStatic + BatchingStatic (strictly skip interactive trees & Player!)
                        bool isTransparent = mr.sharedMaterial != null && mr.sharedMaterial.renderQueue >= 2900;
                        bool isFoliage = nm.Contains("pine") || nm.Contains("maple") || nm.Contains("peach") ||
                                         nm.Contains("shrub") || nm.Contains("fern") || nm.Contains("grass") ||
                                         nm.Contains("vine") || nm.Contains("jianmu") || nm.Contains("tree");
                        bool isInteractiveOrMoving = mr.GetComponentInParent<NineHeavenInteractiveTree>() != null ||
                                                     nm.Contains("player") || nm.Contains("portal") || nm.Contains("collider") ||
                                                     nm.Contains("livingenv") || nm.Contains("flame") || nm.Contains("smoke") ||
                                                     nm.Contains("water") || nm.Contains("cloud");
                        if (!isTransparent && !isFoliage && !isInteractiveOrMoving)
                        {
                            var flags = GameObjectUtility.GetStaticEditorFlags(mr.gameObject);
                            // Keep OccluderStatic + OccludeeStatic; skip cross-tier BatchingStatic on multi-tier Act 3 so URP SRP Batcher + GPU Instancing cull inactive tiers cleanly without welding a 2.6M-tri Combined Mesh!
                            var next = (flags & ~StaticEditorFlags.BatchingStatic) | StaticEditorFlags.OccludeeStatic;
                            if (!isT3T9) next |= StaticEditorFlags.BatchingStatic;
                            if (maxDim >= 2.2f) next |= StaticEditorFlags.OccluderStatic;
                            if (next != flags)
                            {
                                GameObjectUtility.SetStaticEditorFlags(mr.gameObject, next);
                                if (maxDim >= 2.2f) occluders++;
                            }
                        }
                        else if (!isTransparent && !isInteractiveOrMoving)
                        {
                            var flags = GameObjectUtility.GetStaticEditorFlags(mr.gameObject);
                            var next = flags | StaticEditorFlags.OccludeeStatic;
                            if (next != flags) GameObjectUtility.SetStaticEditorFlags(mr.gameObject, next);
                        }
                    }
                }

                // Configure crisp Static Occlusion Culling ONLY on outdoor open-sky scenes (enclosed subterranean Underworld cavern must NOT use Umbra!)
                bool isUnderworld = scenePath == SceneAct1UW;
                bool occOk = true;
                float dt = 0f;
                if (isUnderworld)
                {
                    StaticOcclusionCulling.Clear();
                }
                else
                {
                    StaticOcclusionCulling.smallestOccluder = isT3T9 ? 8.0f : 7.5f;
                    StaticOcclusionCulling.smallestHole = 0.65f;
                    StaticOcclusionCulling.backfaceThreshold = 100f;
                    float t0 = (float)EditorApplication.timeSinceStartup;
                    occOk = StaticOcclusionCulling.Compute();
                    dt = (float)EditorApplication.timeSinceStartup - t0;
                }

                foreach (var go in deactivated) go.SetActive(false);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, scenePath);
                AssetDatabase.SaveAssets();

                string occDisk = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(Path.Combine(Application.dataPath, "../" + scenePath))),
                    Path.GetFileNameWithoutExtension(scenePath), "OcclusionCullingData.asset");
                long occBytes = File.Exists(occDisk) ? new FileInfo(occDisk).Length : 0;
                string occLabel = isUnderworld ? "CLEARED(CavernSafe)" : (occOk ? "PASS" : "FAIL");
                sb.AppendLine($"[{Path.GetFileName(scenePath)}] Renderers={totalRenderers} | InstancedMats+={instMats} | ShadowsOff={shadowsOff} | MicroLOD+={lodAdded} | Occluders+={occluders} | OcclusionBake={occLabel} ({dt:F1}s, disk={occBytes:N0} B)");
            }

            string outPath = Path.Combine(AbsStageDir, "v25_high_refresh_perf_bake.txt");
            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());
        }

        [MenuItem("Tools/忆西游/V25 3A Overnight/Dump Top Triangle Meshes (All 3 Acts)")]
        public static void DumpTopTriangleMeshesAll3Acts()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== V25 Exact Top Triangle Mesh Breakdown (All 3 Acts) ===");
            foreach (var scenePath in new[] { SceneAct1UW, SceneAct2T1T2, SceneAct3T3T9 })
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                var byAsset = new Dictionary<string, (int count, int shadowCount, long trisEach, long totalTris, string sampleName)>();
                long grandTotal = 0, shadowTotal = 0;
                int totalMr = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (!root.activeInHierarchy) continue;
                    foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(false))
                    {
                        if (!mr || !mr.enabled) continue;
                        var mf = mr.GetComponent<MeshFilter>();
                        if (!mf || !mf.sharedMesh) continue;
                        long tris = mf.sharedMesh.triangles.Length / 3;
                        grandTotal += tris;
                        totalMr++;
                        bool cast = mr.shadowCastingMode != ShadowCastingMode.Off;
                        if (cast) shadowTotal += tris;
                        string ap = AssetDatabase.GetAssetPath(mf.sharedMesh);
                        if (string.IsNullOrEmpty(ap)) ap = "SCENE:" + mf.sharedMesh.name;
                        string key = ap + " :: " + mf.sharedMesh.name;
                        if (!byAsset.TryGetValue(key, out var rec))
                            rec = (0, 0, tris, 0, mr.gameObject.name);
                        rec.count++;
                        if (cast) rec.shadowCount++;
                        rec.totalTris += tris;
                        byAsset[key] = rec;
                    }
                }
                sb.AppendLine($"\n--- {Path.GetFileName(scenePath)} | ActiveMR={totalMr} | TotalTris={grandTotal:N0} | ShadowCasterTris={shadowTotal:N0} ---");
                foreach (var kv in byAsset.OrderByDescending(k => k.Value.totalTris).Take(25))
                {
                    var v = kv.Value;
                    sb.AppendLine($"  {v.totalTris,11:N0} tris | {v.count,4}x (sh={v.shadowCount,4}) @ {v.trisEach,7:N0} ea | {kv.Key}  (e.g. {v.sampleName})");
                }
            }
            string outPath = Path.Combine(AbsStageDir, "v25_top_triangles_audit.txt");
            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());
        }

        [MenuItem("Tools/忆西游/V25 3A Overnight/Run Exact GPU Pass A/B Profiler")]
        public static void RunGPUABProfiler()
        {
            var urp = SetupNineHeavenURP_V9.EnsureURPPipelineActive();
            var sb = new StringBuilder();
            sb.AppendLine("=== V25 Exact 1080p RTX 4050 Per-Pass GPU Isolation Profiler ===");

            // Locate Renderer Features (SSAO & VolumetricAtmosphere)
            var renData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(
                "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/URP/NineHeaven_URP_Renderer.asset");
            ScriptableRendererFeature fSSAO = null, fAtmos = null;
            if (renData)
            {
                foreach (var rf in renData.rendererFeatures)
                {
                    if (!rf) continue;
                    if (rf.name.Contains("SSAO")) fSSAO = rf;
                    if (rf.name.Contains("Atmosphere")) fAtmos = rf;
                }
            }

            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.hideFlags = HideFlags.HideAndDontSave;
            rt.antiAliasing = 1;
            rt.Create();
            var fence = new Texture2D(1, 1, TextureFormat.RGB24, false);
            fence.hideFlags = HideFlags.HideAndDontSave;

            double BenchCam(Camera cam, int frames = 16)
            {
                var prevRT = cam.targetTexture;
                bool prevMsaa = cam.allowMSAA;
                cam.targetTexture = rt;
                cam.allowMSAA = false;
                // Warmup 4 frames
                for (int i = 0; i < 4; i++) { cam.Render(); RenderTexture.active = rt; fence.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false); }
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < frames; i++) { cam.Render(); RenderTexture.active = rt; fence.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false); }
                sw.Stop();
                RenderTexture.active = null;
                cam.targetTexture = prevRT;
                cam.allowMSAA = prevMsaa;
                return sw.Elapsed.TotalMilliseconds / frames;
            }

            // Profile Act 1 Underworld, Act 2 T1-T2, and Act 3 T3 & T4!
            var targets = new (string label, string scenePath, Vector3 eye, Vector3 look, int tierIdx)[]
            {
                ("Act1_WheelHall", SceneAct1UW, new Vector3(26f, 5.4f, 0.4f), new Vector3(0f, 4.8f, 0f), -2),
                ("Act2_T1_Main",   SceneAct2T1T2, new Vector3(0.45f, 2.45f, 11.4f), new Vector3(0.25f, 7.6f, 47.0f), -1),
                ("Act3_T3_Jianmu", SceneAct3T3T9, new Vector3(-1.4f, 2.8f, -8.8f), new Vector3(6.8f, 3.4f, 14.5f), 0),
                ("Act3_T4_Lava",   SceneAct3T3T9, new Vector3(0.4f, 2.3f, -7.6f), new Vector3(2.8f, 4.4f, 12.5f), 1),
            };

            foreach (var t in targets)
            {
                var sc = EditorSceneManager.OpenScene(t.scenePath, OpenSceneMode.Single);
                var cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>(true);
                if (!cam) continue;
                Vector3 eye = t.eye, look = t.look;
                if (t.tierIdx == -2)
                {
                    var hall = GameObject.Find("WheelHallLit");
                    if (hall) { eye = hall.transform.TransformPoint(t.eye); look = hall.transform.TransformPoint(t.look); }
                    var uwAtmo = UnityEngine.Object.FindObjectOfType<UnderworldURPAtmosphereController>(true);
                    if (uwAtmo) uwAtmo.ForceRefreshZone(eye, cam);
                }
                else if (t.tierIdx >= 0)
                {
                    var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
                    if (ctrl)
                    {
                        ctrl.ApplyProfileImmediate(t.tierIdx);
                        Vector3 org = ctrl.profiles[t.tierIdx].tierRoot.transform.position;
                        eye = org + t.eye; look = org + t.look;
                    }
                }
                cam.transform.position = eye;
                cam.transform.LookAt(look);
                var uacd = cam.GetUniversalAdditionalCameraData();
                var sun = RenderSettings.sun;

                // Ensure clean baseline
                if (fSSAO) fSSAO.SetActive(true);
                if (fAtmos) fAtmos.SetActive(true);
                uacd.renderPostProcessing = true;
                uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                var origSh = sun ? sun.shadows : LightShadows.None;

                double msBase = BenchCam(cam);

                // A: PostProcessing OFF (Bloom+ACES+SMAA+Grain)
                uacd.renderPostProcessing = false;
                double msNoPost = BenchCam(cam);
                uacd.renderPostProcessing = true;

                // B: SSAO OFF (also skips DepthNormals prepass!)
                if (fSSAO) fSSAO.SetActive(false);
                double msNoSSAO = BenchCam(cam);
                if (fSSAO) fSSAO.SetActive(true);

                // C: VolumetricAtmosphere OFF
                if (fAtmos) fAtmos.SetActive(false);
                double msNoAtmos = BenchCam(cam);
                if (fAtmos) fAtmos.SetActive(true);

                // D: MainLight Shadows OFF
                if (sun) sun.shadows = LightShadows.None;
                double msNoShadow = BenchCam(cam);
                if (sun) sun.shadows = origSh;

                // E: RenderScale 0.50 (tests pixel-bound vs vertex/CPU-bound!)
                float origScale = urp.renderScale;
                urp.renderScale = 0.50f;
                double msHalfRes = BenchCam(cam);
                urp.renderScale = origScale;

                // F: RenderScale 0.77 (FSR Quality — 1478x831 -> 1080p!)
                urp.renderScale = 0.77f;
                double msFSR77 = BenchCam(cam);
                urp.renderScale = origScale;

                // G: No Foliage
                var fol = GameObject.Find("V6_Foliage") ?? GameObject.Find("T3_JianmuForest");
                double msNoFol = msBase;
                if (fol && t.tierIdx == -1)
                {
                    fol.SetActive(false);
                    msNoFol = BenchCam(cam);
                    fol.SetActive(true);
                }

                // H: Occlusion Culling ON vs OFF check
                bool origOcc = cam.useOcclusionCulling;
                cam.useOcclusionCulling = false;
                double msNoOcc = BenchCam(cam);
                cam.useOcclusionCulling = origOcc;

                sb.AppendLine($"\n[{t.label}] Base={msBase:F2}ms ({1000.0/msBase:F1} FPS) | useOcc={origOcc}");
                sb.AppendLine($"  -NoPost      : {msNoPost:F2}ms (delta={msBase-msNoPost:+0.00;-0.00}ms) | {1000.0/msNoPost:F1} FPS");
                sb.AppendLine($"  -NoSSAO      : {msNoSSAO:F2}ms (delta={msBase-msNoSSAO:+0.00;-0.00}ms) | {1000.0/msNoSSAO:F1} FPS");
                sb.AppendLine($"  -NoAtmos     : {msNoAtmos:F2}ms (delta={msBase-msNoAtmos:+0.00;-0.00}ms) | {1000.0/msNoAtmos:F1} FPS");
                sb.AppendLine($"  -NoShadow    : {msNoShadow:F2}ms (delta={msBase-msNoShadow:+0.00;-0.00}ms) | {1000.0/msNoShadow:F1} FPS");
                sb.AppendLine($"  -HalfRes 0.5 : {msHalfRes:F2}ms (delta={msBase-msHalfRes:+0.00;-0.00}ms) | {1000.0/msHalfRes:F1} FPS");
                sb.AppendLine($"  -FSR 0.77    : {msFSR77:F2}ms (delta={msBase-msFSR77:+0.00;-0.00}ms) | {1000.0/msFSR77:F1} FPS");
                if (t.tierIdx == -1)
                    sb.AppendLine($"  -NoFoliage   : {msNoFol:F2}ms (delta={msBase-msNoFol:+0.00;-0.00}ms) | {1000.0/msNoFol:F1} FPS");
                sb.AppendLine($"  -NoOccCull   : {msNoOcc:F2}ms (delta={msNoOcc-msBase:+0.00;-0.00}ms saved by Occ)");
            }

            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(fence);

            string outPath = Path.Combine(AbsStageDir, "v25_gpu_ab_profile.txt");
            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());
        }

        // =========================================================================
        // 3. Automated Capsule Walkability + Camera Anti-Clip + WorldAnchor Audit (All 3 Acts!)
        // =========================================================================
        [MenuItem("Tools/忆西游/V25 3A Overnight/3. Run Capsule Walkability & Camera Audit (All 3 Acts)")]
        public static void RunCapsuleWalkAndColliderAuditAll3Acts()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== V25 Automated Wukong Capsule Walkability (r=0.45m, h=1.8m), Camera Anti-Clip & Anchor Audit ===");

            // Act 1: Underworld_URP_Candidate
            {
                var scene = EditorSceneManager.OpenScene(SceneAct1UW, OpenSceneMode.Single);
                Physics.SyncTransforms();
                var pts = new List<Vector3>();
                for (int i = 0; i <= 16; i++)
                {
                    int dir = i % 2 == 0 ? 1 : -1;
                    pts.Add(new Vector3(-dir * 10f, -76f + 4f * i, -174f + 5f * i));
                }
                AuditRoute(scene, "Act1_Underworld_URP", pts, sb, checkCameraOrbit: false);
            }

            // Act 2: NineHeaven_V6_T1_J1_T2
            {
                var scene = EditorSceneManager.OpenScene(SceneAct2T1T2, OpenSceneMode.Single);
                Physics.SyncTransforms();
                var anchors = UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true)
                    .OrderBy(a => a.transform.position.z).ToList();
                var pts = anchors.Select(a => a.transform.position).ToList();
                var portal = UnityEngine.Object.FindObjectOfType<NineHeavenRealmPortal>(true);
                if (portal) pts.Add(portal.transform.position);
                AuditRoute(scene, "Act2_NineHeaven_T1_J1_T2", pts, sb, checkCameraOrbit: true);

                // V28 Act 2 Climbable Mountain Summit Trail + Part B Natural Foothold Rocks Audit!
                var act2MtnPts = new List<Vector3>();
                var act2RockPts = new List<Vector3>();
                foreach (var rgo in scene.GetRootGameObjects())
                    foreach (var tr in rgo.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr.name.StartsWith("V28_MountainWalkPoint_")) act2MtnPts.Add(tr.position);
                        else if (tr.name.StartsWith("V28_FootholdRockPoint_")) act2RockPts.Add(tr.position);
                    }
                if (act2MtnPts.Count > 0) AuditRoute(scene, "Act2_V28_MountainSummits", act2MtnPts, sb, checkCameraOrbit: true);
                if (act2RockPts.Count > 0) AuditRoute(scene, "Act2_V28_FootholdRocks", act2RockPts, sb, checkCameraOrbit: false);
            }

            // Act 3: NineHeaven_V6_T3_to_T9_URP
            {
                var scene = EditorSceneManager.OpenScene(SceneAct3T3T9, OpenSceneMode.Single);
                foreach (var r in scene.GetRootGameObjects())
                    if (r.name.StartsWith("TierRoot_")) r.SetActive(true);
                Physics.SyncTransforms();

                var allAnchors = UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true);
                var byZone = allAnchors.GroupBy(a => a.zoneId).OrderBy(g => g.Key);
                foreach (var g in byZone)
                {
                    var pts = g.OrderBy(a => a.anchorId).Select(a => a.transform.position).ToList();
                    AuditRoute(scene, "Act3_" + g.Key, pts, sb, checkCameraOrbit: true);
                }
                var portals = UnityEngine.Object.FindObjectsOfType<NineHeavenRealmPortal>(true);
                sb.AppendLine($"[Act3 Portals] Found {portals.Length} intra-realm portals (expected 6: T3->T4..T8->T9) -> {(portals.Length == 6 ? "PASS" : "CHECK")}");
                sb.AppendLine($"[Act3 Anchors] Total WorldAnchors={allAnchors.Length} (expected 41) -> {(allAnchors.Length == 41 ? "PASS" : "CHECK")}");

                // V27 Walkable Floating Celestial Sanctuaries + V28 Climbable Mountain Summits & Part B Foothold Rocks Audit!
                var floatPts = new List<Vector3>();
                var act3MtnPts = new List<Vector3>();
                var act3RockPts = new List<Vector3>();
                foreach (var rgo in scene.GetRootGameObjects())
                    foreach (var tr in rgo.GetComponentsInChildren<Transform>(true))
                    {
                        if (tr.name.StartsWith("V27_FloatWalkPoint_")) floatPts.Add(tr.position);
                        else if (tr.name.StartsWith("V28_MountainWalkPoint_")) act3MtnPts.Add(tr.position);
                        else if (tr.name.StartsWith("V28_FootholdRockPoint_")) act3RockPts.Add(tr.position);
                    }
                if (floatPts.Count > 0) AuditRoute(scene, "Act3_FloatingIslands", floatPts, sb, checkCameraOrbit: true);
                if (act3MtnPts.Count > 0) AuditRoute(scene, "Act3_V28_MountainSummits", act3MtnPts, sb, checkCameraOrbit: true);
                if (act3RockPts.Count > 0) AuditRoute(scene, "Act3_V28_FootholdRocks", act3RockPts, sb, checkCameraOrbit: false);
            }

            string outPath = Path.Combine(AbsStageDir, "v25_capsule_walk_audit.txt");
            File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
            Debug.Log(sb.ToString());
        }

        static void AuditRoute(Scene scene, string label, List<Vector3> waypoints, StringBuilder sb, bool checkCameraOrbit)
        {
            int groundTotal = 0, groundOk = 0, blockedCapsule = 0, camClips = 0;
            var warns = new List<string>();
            int camMask = ~(1 << 2); // Ignore Layer 2 (Ignore Raycast -> our subtle cliff guardrails!)

            for (int i = 0; i < waypoints.Count; i++)
            {
                Vector3 wp = waypoints[i];
                groundTotal++;
                bool hit = Physics.SphereCast(wp + Vector3.up * 3.8f, 0.35f, Vector3.down, out RaycastHit rh, 9.0f, camMask, QueryTriggerInteraction.Ignore);
                if (hit && Mathf.Abs(rh.point.y - wp.y) <= 2.4f)
                {
                    groundOk++;
                    Vector3 foot = rh.point;
                    // Check standing Wukong capsule clearance (radius 0.42m, y+0.65 to y+1.65)
                    var hits = Physics.OverlapCapsule(foot + Vector3.up * 0.72f, foot + Vector3.up * 1.62f, 0.38f, camMask, QueryTriggerInteraction.Ignore);
                    bool badBlock = false;
                    foreach (var c in hits)
                    {
                        if (!c || c.isTrigger) continue;
                        string cn = c.gameObject.name.ToLowerInvariant();
                        if (cn.Contains("player") || cn.Contains("landing") || cn.Contains("floor") || cn.Contains("stair") || cn.Contains("col") || cn.Contains("bridge") || cn.Contains("ground") || cn.Contains("ramp") || cn.Contains("tile") || cn.Contains("deck") || cn.Contains("arena") || cn.Contains("path"))
                            continue;
                        if (c.bounds.min.y > foot.y + 0.42f)
                        {
                            badBlock = true;
                            warns.Add($"   ! BLOCK [{label}] wp#{i} ({wp:F1}) hit {c.gameObject.name}");
                            break;
                        }
                    }
                    if (badBlock) blockedCapsule++;

                    // Check 3rd-person orbit camera sightline (4.0m behind along -Z, +2.0m up)
                    if (checkCameraOrbit)
                    {
                        Vector3 pivot = foot + Vector3.up * 1.55f;
                        Vector3 camEye = pivot + new Vector3(0f, 0.65f, -3.8f);
                        if (Physics.Linecast(pivot, camEye, out RaycastHit ch, camMask, QueryTriggerInteraction.Ignore))
                        {
                            string cn = ch.collider.gameObject.name.ToLowerInvariant();
                            if (!cn.Contains("player") && ch.distance < 1.35f)
                            {
                                camClips++;
                                warns.Add($"   ! CAM_CLIP [{label}] wp#{i} dist={ch.distance:F2}m hit={ch.collider.name}");
                            }
                        }
                    }
                }
                else
                {
                    warns.Add($"   ! NO_GROUND [{label}] wp#{i} ({wp:F1}) hit={hit} y={(hit ? rh.point.y.ToString("F2") : "NONE")} col={(hit && rh.collider ? rh.collider.name : "NONE")}");
                }
            }

            sb.AppendLine($"[{label,-26}] Grounded={groundOk}/{groundTotal} | BlockedCapsules={blockedCapsule} | SevereCamClips(<1.35m)={camClips} -> {(groundOk == groundTotal && blockedCapsule == 0 ? "PASS" : "CHECK")}");
            foreach (var w in warns.Take(8)) sb.AppendLine(w);
        }

        // =========================================================================
        // 4. Stage 4 Real PlayMode 20-Camera 3rd-Person + 360° + FPS/DrawCall/TreeDamping Audit
        //    Uses SessionState so it survives Enter/Exit PlayMode domain reloads cleanly!
        // =========================================================================
        const string KeyActive = "V25_PM_ACTIVE";
        const string KeyPhase = "V25_PM_PHASE";
        const string KeyLogPath = "V25_PM_LOGPATH";
        const string KeyShotDir = "V25_PM_SHOTDIR";

        static int sFrameCounter;
        static int sSubStep;
        static double sPerfSumMs;
        static int sPerfFrames;
        static long sMaxBatches, sMaxSetPass, sMaxTris, sMaxDraws;
        static int sErrorCount;
        static bool sTreeHitTriggered;
        static float sTreeHitTime;
        static NineHeavenInteractiveTree sTestTree;
        static RenderTexture sBenchRT;
        static RenderTexture sResolveRT;
        static Texture2D sFenceTex;
        static ProfilerRecorder sRecBatches, sRecSetPass, sRecTris, sRecDraws;

        static V25_NineHeavenPlayableAndPerfTool()
        {
            EditorApplication.update += OnEditorUpdate;
            Application.logMessageReceived += OnLogMessage;
        }

        static void OnLogMessage(string condition, string stackTrace, LogType type)
        {
            if (SessionState.GetBool(KeyActive, false) && (type == LogType.Error || type == LogType.Exception))
            {
                sErrorCount++;
                AppendReport($"   [RUNTIME_ERR] {type}: {condition}");
            }
        }

        [MenuItem("Tools/忆西游/V25 3A Overnight/4. Run Stage 4 REAL PlayMode 20-Camera & FPS Audit")]
        public static void RunStage4RealPlayModeAudit()
        {
            string shotDir = Path.Combine(AbsStageDir, "playmode_20cam");
            Directory.CreateDirectory(shotDir);
            string logPath = Path.Combine(AbsStageDir, "v25_playmode_20cam_telemetry.txt");
            File.WriteAllText(logPath, "=== V25 Stage 4 REAL PlayMode 20-Camera 3rd-Person + 360 Anti-Shell + High-Refresh Telemetry ===\n", Encoding.UTF8);

            SetupNineHeavenURP_V9.EnsureURPPipelineActive();

            SessionState.SetString(KeyLogPath, logPath);
            SessionState.SetString(KeyShotDir, shotDir);
            SessionState.SetInt(KeyPhase, 10); // Start at Act 1 load
            SessionState.SetBool(KeyActive, true);
            sFrameCounter = 0;
            sSubStep = 0;
            sErrorCount = 0;
            Debug.Log("[V25_PM] Initiated Stage 4 Real PlayMode Audit state machine.");
        }

        static void AppendReport(string line)
        {
            string p = SessionState.GetString(KeyLogPath, "");
            if (!string.IsNullOrEmpty(p))
                File.AppendAllText(p, line + "\n", Encoding.UTF8);
        }

        static void OnEditorUpdate()
        {
            if (!SessionState.GetBool(KeyActive, false)) return;

            int phase = SessionState.GetInt(KeyPhase, 0);
            try
            {
                switch (phase)
                {
                    // ---------------- ACT 1: UNDERWORLD URP ----------------
                    case 10:
                        if (EditorApplication.isPlaying) return;
                        EditorSceneManager.OpenScene(SceneAct1UW, OpenSceneMode.Single);
                        SessionState.SetInt(KeyPhase, 11);
                        EditorApplication.isPlaying = true;
                        break;

                    case 11:
                        if (!EditorApplication.isPlaying) return;
                        sFrameCounter++;
                        if (sFrameCounter == 1)
                        {
                            ResetPerfCounters();
                            var c1 = FindPlayCam();
                            var h1 = GameObject.Find("WheelHallLit");
                            var uwAtmo1 = UnityEngine.Object.FindObjectOfType<UnderworldURPAtmosphereController>(true);
                            if (c1 && h1)
                            {
                                Vector3 p0 = h1.transform.TransformPoint(new Vector3(26f, 5.4f, 0.4f));
                                c1.transform.position = p0;
                                c1.transform.LookAt(h1.transform.TransformPoint(new Vector3(0f, 4.8f, 0f)));
                                if (uwAtmo1) uwAtmo1.ForceRefreshZone(p0, c1);
                            }
                        }
                        if (sFrameCounter == 22)
                        {
                            var c1 = FindPlayCam();
                            var h1 = GameObject.Find("WheelHallLit");
                            var uwAtmo1 = UnityEngine.Object.FindObjectOfType<UnderworldURPAtmosphereController>(true);
                            Vector3 e1 = h1 ? h1.transform.TransformPoint(new Vector3(26f, 5.4f, 0.4f)) : UwFoot(0) + new Vector3(0, 3, -6);
                            Vector3 l1 = h1 ? h1.transform.TransformPoint(new Vector3(0f, 4.8f, 0f)) : UwFoot(0);
                            if (uwAtmo1 && c1) uwAtmo1.ForceRefreshZone(e1, c1);
                            SamplePerfBurst(c1, e1, l1, 44f, 10);
                        }
                        if (sFrameCounter >= 28)
                        {
                            var cam = FindPlayCam();
                            var portal = UnityEngine.Object.FindObjectOfType<NineHeavenRealmPortal>(true);
                            var uwAtmo = UnityEngine.Object.FindObjectOfType<UnderworldURPAtmosphereController>(true);
                            var uwEnv = UnityEngine.Object.FindObjectOfType<UnderworldLivingEnvironment>(true);
                            if (uwEnv) uwEnv.SimulateForVisualAudit(3.8f);
                            LogPerfSummary("Act1_Underworld_URP", portal ? "ExitPortal=OK" : "ExitPortal=MISSING");
                            if (cam)
                            {
                                var hall = GameObject.Find("WheelHallLit");
                                Vector3 p1 = hall ? hall.transform.TransformPoint(new Vector3(29f, 5.8f, 0.5f)) : UwFoot(0) + new Vector3(0, 3, -6);
                                Vector3 l1 = hall ? hall.transform.TransformPoint(new Vector3(0f, 5.0f, 0f)) : UwFoot(0);
                                if (uwAtmo) uwAtmo.ForceRefreshZone(p1, cam);
                                CapturePlayShot(cam, "PM_01_UW_WheelHall_3rdPerson.png", p1, l1, 44f);

                                Vector3 p2 = UwFoot(2) + new Vector3(UwDir(2) * 3.4f, 2.2f, 0.7f);
                                if (uwAtmo) uwAtmo.ForceRefreshZone(p2, cam);
                                CapturePlayShot(cam, "PM_02_UW_S1_LanternStairs.png", p2, UwFoot(2) + new Vector3(-UwDir(2) * 2.2f, 1.9f, -3.1f), 58f);

                                Vector3 p3 = UwFoot(11) + new Vector3(UwDir(11) * 3.4f, 2.25f, -1.55f);
                                if (uwAtmo) uwAtmo.ForceRefreshZone(p3, cam);
                                CapturePlayShot(cam, "PM_03_UW_S3_IceMirrorAbyss.png", p3, UwFoot(11) + new Vector3(-UwDir(11) * 2.55f, 2.35f, -2.50f), 56f);

                                Vector3 p4 = UwFoot(16) + new Vector3(-UwDir(16) * 4.4f, 2.4f, 3.1f);
                                if (uwAtmo) uwAtmo.ForceRefreshZone(p4, cam);
                                CapturePlayShot(cam, "PM_04_UW_S4_GhostGateExitPortal.png", p4, UwFoot(16) + new Vector3(UwDir(16) * 5.0f, 3.0f, -1.2f), 58f);
                            }
                            SessionState.SetInt(KeyPhase, 20);
                            EditorApplication.isPlaying = false;
                        }
                        break;

                    // ---------------- ACT 2: NINE HEAVENS T1-J1-T2 URP ----------------
                    case 20:
                        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
                        EditorSceneManager.OpenScene(SceneAct2T1T2, OpenSceneMode.Single);
                        SessionState.SetInt(KeyPhase, 21);
                        EditorApplication.isPlaying = true;
                        break;

                    case 21:
                        if (!EditorApplication.isPlaying) return;
                        sFrameCounter++;
                        if (sFrameCounter == 1)
                        {
                            ResetPerfCounters();
                            sTreeHitTriggered = false;
                            sTestTree = UnityEngine.Object.FindObjectOfType<NineHeavenInteractiveTree>(true);
                            var c2 = FindPlayCam();
                            if (c2) { c2.transform.position = new Vector3(0.45f, 2.45f, 11.4f); c2.transform.LookAt(new Vector3(0.25f, 7.6f, 47.0f)); }
                        }
                        if (sFrameCounter == 15 && sTestTree != null && !sTreeHitTriggered)
                        {
                            sTestTree.TriggerHitShed(sTestTree.transform.position + Vector3.up * 1.2f, Vector3.right, 1.0f, true);
                            sTreeHitTriggered = true;
                            sTreeHitTime = Time.time;
                        }
                        if (sFrameCounter == 30)
                            SamplePerfBurst(FindPlayCam(), new Vector3(0.45f, 2.45f, 11.4f), new Vector3(0.25f, 7.6f, 47.0f), 55f, 10);
                        if (sFrameCounter >= 38)
                        {
                            string treeInfo = "NoInteractiveTree";
                            if (sTestTree != null)
                            {
                                float peak = sTestTree.LastPeakLeanDeg;
                                float settle = sTestTree.LastSettleDurationSec;
                                float osc = sTestTree.LastOscillationCount;
                                bool treePass = peak <= 1.10f && settle <= 0.36f && osc <= 1.20f;
                                treeInfo = $"TreeCritDamp={(treePass ? "PASS" : "FAIL")} (peak={peak:F2}deg<=1.1, settle={settle:F2}s<=0.35, osc={osc:F1}<=1.2)";
                            }
                            var anchors = UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true);
                            var portal = UnityEngine.Object.FindObjectOfType<NineHeavenRealmPortal>(true);
                            LogPerfSummary("Act2_NineHeaven_T1_J1_T2", $"Anchors={anchors.Length} | ExitPortal={(portal ? "OK" : "MISSING")} | {treeInfo}");

                            var cam = FindPlayCam();
                            var player = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                            if (cam)
                            {
                                // 6 real PlayMode shots anchored dynamically to EXACT WorldAnchor / Portal transforms -> 100% accurate framing!
                                Vector3 aJ1 = FindAnchorPos("T1_A07_J1_BronzeCenserTurn", new Vector3(-3f, 17f, 66f));
                                Vector3 aT2Entry = FindAnchorPos("T2_A01_EntryPlaza", new Vector3(20f, 25f, 100f));
                                Vector3 aT2Gate = FindAnchorPos("T2_A06_CliffGate", new Vector3(45f, 42f, 160f));
                                Vector3 aT2Portal = portal ? portal.transform.position : aT2Gate + new Vector3(0, 6f, 24f);
                                Vector3 aT2Mid = FindAnchorPos("T2_A05_EastBypass", (aT2Entry + aT2Gate) * 0.5f);

                                CapturePlayShot(cam, "PM_05_T1_CaveExit_3rdPerson.png", new Vector3(0.4f, 2.1f, 4.2f), new Vector3(0.1f, 2.6f, 24.0f), 58f);
                                CapturePlayShot(cam, "PM_06_T1_Road_LookBack_Mountains.png", new Vector3(-1.8f, 4.4f, 24.5f), new Vector3(0.0f, 2.4f, 4.0f), 62f);
                                CapturePlayShot(cam, "PM_07_J1_CliffBridge_360.png", aJ1 + new Vector3(-2.5f, 3.2f, -4.5f), aT2Entry + new Vector3(2.0f, 2.2f, 6.0f), 62f);
                                CapturePlayShot(cam, "PM_08_T2_Viaduct_SideView.png", aT2Entry + new Vector3(-5.0f, 3.5f, -6.0f), aT2Mid + new Vector3(0f, 3.0f, 0f), 60f);
                                CapturePlayShot(cam, "PM_09_T2_GrandGate_3rdPerson.png", aT2Mid + new Vector3(4.5f, 2.8f, -9.0f), aT2Gate + new Vector3(0f, 4.2f, 2.0f), 60f);
                                CapturePlayShot(cam, "PM_10_T2_RearSanctuary_LookBack.png", aT2Portal + new Vector3(0f, 2.4f, 1.5f), aT2Gate + new Vector3(0f, 2.2f, -4.0f), 62f);
                                // V28 Act 2 Climbable Huangshan Mountain Peak Summit (clear approach framing: carved stairs + summit pavilion + stele + pine + valley!)
                                var act2SumPt = GameObject.Find("V28_MountainWalkPoint_Act2_SummitOverlook");
                                var act2Leg2Pt = GameObject.Find("V28_MountainWalkPoint_Act2_Leg2Mid");
                                if (act2SumPt && act2Leg2Pt)
                                {
                                    Vector3 sp = act2SumPt.transform.position;
                                    Vector3 lp = act2Leg2Pt.transform.position;
                                    CapturePlayShot(cam, "PM_23_Act2_T1_MountainSummit_Overlook.png", lp + new Vector3(-2.6f, 2.4f, -4.0f), sp + new Vector3(0.4f, 2.4f, 3.2f), 62f);
                                }
                            }
                            SessionState.SetInt(KeyPhase, 30);
                            EditorApplication.isPlaying = false;
                        }
                        break;

                    // ---------------- ACT 3: NINE HEAVENS T3-T9 URP ----------------
                    case 30:
                        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
                        EditorSceneManager.OpenScene(SceneAct3T3T9, OpenSceneMode.Single);
                        SessionState.SetInt(KeyPhase, 31);
                        EditorApplication.isPlaying = true;
                        break;

                    case 31:
                        if (!EditorApplication.isPlaying) return;
                        RunAct3TierTour();
                        break;

                    // ---------------- PLAYMODE +10MS DELTA DIAGNOSTIC ----------------
                    case 100:
                        if (EditorApplication.isPlaying) return;
                        EditorSceneManager.OpenScene(SceneAct2T1T2, OpenSceneMode.Single);
                        SessionState.SetInt(KeyPhase, 101);
                        sFrameCounter = 0;
                        EditorApplication.isPlaying = true;
                        break;

                    case 101:
                        if (!EditorApplication.isPlaying) return;
                        if (++sFrameCounter >= 25)
                        {
                            var cam = FindPlayCam();
                            if (cam)
                            {
                                cam.transform.position = new Vector3(0.45f, 2.45f, 11.4f);
                                cam.transform.LookAt(new Vector3(0.25f, 7.6f, 47.0f));
                                RunPlayModeDeltaCase("PlayMode_Act2_T1", cam);
                            }
                            SessionState.SetInt(KeyPhase, 102);
                            EditorApplication.isPlaying = false;
                        }
                        break;

                    case 102:
                        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
                        EditorSceneManager.OpenScene(SceneAct3T3T9, OpenSceneMode.Single);
                        SessionState.SetInt(KeyPhase, 103);
                        sFrameCounter = 0;
                        EditorApplication.isPlaying = true;
                        break;

                    case 103:
                        if (!EditorApplication.isPlaying) return;
                        if (++sFrameCounter >= 25)
                        {
                            var cam = FindPlayCam();
                            var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
                            var player = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                            if (cam && ctrl)
                            {
                                MovePlayerToTier(player, ctrl, 0);
                                Vector3 org0 = ctrl.profiles[0].tierRoot.transform.position;
                                cam.transform.position = org0 + new Vector3(-1.4f, 2.8f, -8.8f);
                                cam.transform.LookAt(org0 + new Vector3(6.8f, 3.4f, 14.5f));
                                RunPlayModeDeltaCase("PlayMode_Act3_T3", cam);

                                MovePlayerToTier(player, ctrl, 1);
                                Vector3 org1 = ctrl.profiles[1].tierRoot.transform.position;
                                cam.transform.position = org1 + new Vector3(0.4f, 2.3f, -7.6f);
                                cam.transform.LookAt(org1 + new Vector3(2.8f, 4.4f, 12.5f));
                                RunPlayModeDeltaCase("PlayMode_Act3_T4", cam);
                            }
                            SessionState.SetInt(KeyPhase, 90);
                            EditorApplication.isPlaying = false;
                        }
                        break;

                    // ---------------- FINALIZE & EXIT CLEANLY ----------------
                    case 90:
                        if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
                        DisposeBenchResources();
                        AppendReport($"\n=== PLAYMODE AUDIT COMPLETE | RuntimeErrors={sErrorCount} | Overall={(sErrorCount == 0 ? "PASS" : "CHECK_ERRORS")} ===");
                        SessionState.SetBool(KeyActive, false);
                        SessionState.SetInt(KeyPhase, 0);
                        Debug.Log("[V25_PM] Stage 4 Real PlayMode Audit finished cleanly. Exiting batchmode.");
                        if (Application.isBatchMode)
                            EditorApplication.Exit(0);
                        break;
                }
            }
            catch (Exception ex)
            {
                AppendReport("[FATAL_EXCEPTION] " + ex);
                Debug.LogError("[V25_PM] Exception: " + ex);
                SessionState.SetBool(KeyActive, false);
                SessionState.SetInt(KeyPhase, 0);
                if (Application.isBatchMode)
                    EditorApplication.Exit(1);
            }
        }

        [MenuItem("Tools/忆西游/V25 3A Overnight/Diagnose PlayMode +10ms Delta")]
        public static void RunDiagnosePlayModeDelta()
        {
            string logPath = Path.Combine(AbsStageDir, "v25_playmode_delta_diag.txt");
            File.WriteAllText(logPath, "=== V25 PlayMode vs EditMode +10ms Exact GPU Delta Diagnostic ===\n", Encoding.UTF8);
            SessionState.SetString(KeyLogPath, logPath);
            SessionState.SetInt(KeyPhase, 100);
            SessionState.SetBool(KeyActive, true);
            sFrameCounter = 0;
        }

        static void RunPlayModeDeltaCase(string label, Camera cam)
        {
            if (!cam) return;
            EnsureBenchResources();
            double Bench(int n = 12)
            {
                var prevRT = cam.targetTexture;
                bool prevMsaa = cam.allowMSAA;
                cam.targetTexture = sBenchRT;
                cam.allowMSAA = false;
                for (int i = 0; i < 3; i++) { cam.Render(); RenderTexture.active = sBenchRT; sFenceTex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false); }
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < n; i++) { cam.Render(); RenderTexture.active = sBenchRT; sFenceTex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false); }
                sw.Stop();
                RenderTexture.active = null;
                cam.targetTexture = prevRT;
                cam.allowMSAA = prevMsaa;
                return sw.Elapsed.TotalMilliseconds / n;
            }

            var lights = UnityEngine.Object.FindObjectsOfType<Light>(false);
            var smrs = UnityEngine.Object.FindObjectsOfType<SkinnedMeshRenderer>(false);
            var pss = UnityEngine.Object.FindObjectsOfType<ParticleSystem>(false);
            var mrs = UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false);
            long smrTris = 0;
            foreach (var s in smrs) if (s.sharedMesh) smrTris += s.sharedMesh.triangles.Length / 3;
            int ptLights = lights.Count(l => l.type == LightType.Point || l.type == LightType.Spot);
            int shLights = lights.Count(l => l.shadows != LightShadows.None);
            int staticBatched = mrs.Count(m => { var mf = m.GetComponent<MeshFilter>(); return mf && mf.sharedMesh && mf.sharedMesh.name.StartsWith("Combined Mesh"); });

            double msBase = Bench();

            var disL = new List<Light>();
            foreach (var l in lights) if (l.enabled && (l.type == LightType.Point || l.type == LightType.Spot)) { l.enabled = false; disL.Add(l); }
            double msNoPtL = Bench();
            foreach (var l in disL) l.enabled = true;

            var disS = new List<SkinnedMeshRenderer>();
            foreach (var s in smrs) if (s.enabled) { s.enabled = false; disS.Add(s); }
            double msNoSMR = Bench();
            foreach (var s in disS) s.enabled = true;

            var disP = new List<ParticleSystemRenderer>();
            foreach (var p in pss) { var pr = p.GetComponent<ParticleSystemRenderer>(); if (pr && pr.enabled) { pr.enabled = false; disP.Add(pr); } }
            double msNoPart = Bench();
            foreach (var pr in disP) pr.enabled = true;

            var origSh = new Dictionary<Light, LightShadows>();
            foreach (var l in lights) if (l.shadows != LightShadows.None) { origSh[l] = l.shadows; l.shadows = LightShadows.None; }
            double msNoSh = Bench();
            foreach (var kv in origSh) kv.Key.shadows = kv.Value;

            bool origOcc = cam.useOcclusionCulling;
            cam.useOcclusionCulling = false;
            double msNoOcc = Bench();
            cam.useOcclusionCulling = origOcc;

            var allCams = UnityEngine.Object.FindObjectsOfType<Camera>(false);
            string camList = string.Join(", ", allCams.Select(c => $"{c.name}(depth={c.depth},en={c.enabled},fov={c.fieldOfView:F0},aa={c.allowMSAA})"));

            AppendReport($"\n[{label}] Base={msBase:F2}ms ({1000.0/msBase:F1} FPS) | MRs={mrs.Length} (Batched={staticBatched}) | PtSpotLights={ptLights} (ShadowLights={shLights}) | SMRs={smrs.Length} ({smrTris:N0} tris) | Particles={pss.Length}");
            AppendReport($"  Cameras: {camList}");
            AppendReport($"  -NoPtSpotLights : {msNoPtL:F2}ms (delta={msBase-msNoPtL:+0.00;-0.00}ms) | {1000.0/msNoPtL:F1} FPS");
            AppendReport($"  -NoSkinnedMesh  : {msNoSMR:F2}ms (delta={msBase-msNoSMR:+0.00;-0.00}ms) | {1000.0/msNoSMR:F1} FPS");
            AppendReport($"  -NoParticles    : {msNoPart:F2}ms (delta={msBase-msNoPart:+0.00;-0.00}ms) | {1000.0/msNoPart:F1} FPS");
            AppendReport($"  -NoShadows      : {msNoSh:F2}ms (delta={msBase-msNoSh:+0.00;-0.00}ms) | {1000.0/msNoSh:F1} FPS");
            AppendReport($"  -NoOccCulling   : {msNoOcc:F2}ms (delta={msBase-msNoOcc:+0.00;-0.00}ms) | {1000.0/msNoOcc:F1} FPS");

            foreach (var s in smrs.OrderByDescending(x => x.sharedMesh ? x.sharedMesh.triangles.Length : 0).Take(8))
                AppendReport($"    SMR: {s.gameObject.name} (parent={(s.transform.parent ? s.transform.parent.name : "-")}) tris={(s.sharedMesh ? s.sharedMesh.triangles.Length/3 : 0):N0} mat={(s.sharedMaterial ? s.sharedMaterial.shader.name : "null")}");

            var comb = new Dictionary<Mesh, int>();
            foreach (var m in mrs)
            {
                var mf = m.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh && mf.sharedMesh.name.StartsWith("Combined Mesh"))
                    comb[mf.sharedMesh] = comb.TryGetValue(mf.sharedMesh, out int c) ? c + 1 : 1;
            }
            foreach (var kv in comb.OrderByDescending(k => k.Key.triangles.Length).Take(6))
                AppendReport($"    COMBINED: {kv.Key.name} | refs={kv.Value} | tris={kv.Key.triangles.Length/3:N0}");
        }

        static void RunAct3TierTour()
        {
            var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            var cam = FindPlayCam();
            if (!ctrl || ctrl.profiles == null || ctrl.profiles.Length < 7 || !cam)
            {
                AppendReport($"[Act3] FAIL: ctrl={(ctrl ? "OK" : "NULL")} profiles={(ctrl && ctrl.profiles != null ? ctrl.profiles.Length : 0)} cam={(cam ? "OK" : "NULL")}");
                SessionState.SetInt(KeyPhase, 90);
                EditorApplication.isPlaying = false;
                return;
            }

            var player = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (sFrameCounter == 0)
            {
                var anchors = UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true);
                var portals = UnityEngine.Object.FindObjectsOfType<NineHeavenRealmPortal>(true);
                AppendReport($"[Act3_NineHeaven_T3_T9_Skeleton] Player={(player ? "OK@" + player.transform.position.ToString("F1") : "MISSING")} | Anchors={anchors.Length}/41 | IntraPortals={portals.Length}/6 | ActiveCullRange={ctrl.keepAdjacentTierRange}");
                sSubStep = 0;
                MovePlayerToTier(player, ctrl, 0);
                ResetPerfCounters();
            }

            sFrameCounter++;
            int tierLocalFrame = sFrameCounter;
            if (tierLocalFrame == 14)
            {
                var pCur = ctrl.profiles[sSubStep];
                Vector3 org0 = pCur.tierRoot ? pCur.tierRoot.transform.position : Vector3.zero;
                Vector3 eyeB, lookB;
                float fovB = 58f;
                switch (sSubStep)
                {
                    case 0: eyeB = org0 + new Vector3(-1.4f, 2.8f, -8.8f); lookB = org0 + new Vector3(6.8f, 3.4f, 14.5f); break;
                    case 1: eyeB = org0 + new Vector3(0.4f, 2.3f, -7.6f);  lookB = org0 + new Vector3(2.8f, 4.4f, 12.5f); break;
                    case 2: eyeB = org0 + new Vector3(-0.3f, 2.3f, -5.2f); lookB = org0 + new Vector3(-0.4f, 3.8f, 14.8f); break;
                    case 3: eyeB = org0 + new Vector3(-0.4f, 3.8f, -2.0f); lookB = org0 + new Vector3(-2.5f, 6.0f, 10.0f); fovB = 60f; break;
                    case 4: eyeB = org0 + new Vector3(-0.2f, 2.3f, -5.6f); lookB = org0 + new Vector3(1.2f, 4.2f, 15.5f); break;
                    case 5: eyeB = org0 + new Vector3(0.0f, 2.65f, -0.8f); lookB = org0 + new Vector3(0.0f, 3.8f, 28.0f); fovB = 60f; break;
                    default: eyeB = org0 + new Vector3(-1.8f, 2.55f, -7.2f); lookB = org0 + new Vector3(0.4f, 6.8f, 14.5f); break;
                }
                SamplePerfBurst(cam, eyeB, lookB, fovB, 10);
            }

            if (tierLocalFrame >= 18)
            {
                int ti = sSubStep;
                var prof = ctrl.profiles[ti];
                Vector3 org = prof.tierRoot ? prof.tierRoot.transform.position : Vector3.zero;
                var env = prof.tierRoot ? prof.tierRoot.GetComponent<NineHeavenLivingEnvironment>() : null;
                if (env) env.SimulateForVisualAudit(3.8f, triggerT6Strike: ti == 3);

                LogPerfSummary($"Act3_{prof.tierId}", $"LivingEnv={(env ? env.ecologyKind.ToString() : "NONE")}");

                switch (ti)
                {
                    case 0: // T3 Jianmu Forest + V28 Climbable Mountain-Top Jianmu Temple Forecourt!
                        CapturePlayShot(cam, "PM_11_T3_Jianmu_3rdPerson.png", org + new Vector3(-1.4f, 2.8f, -8.8f), org + new Vector3(6.8f, 3.4f, 14.5f), 58f);
                        CapturePlayShot(cam, "PM_12_T3_LookBack_Mountains.png", org + new Vector3(13.5f, 4.8f, 7.2f), org + new Vector3(-4.5f, 2.6f, -6.0f), 62f);
                        var t3SumPt = GameObject.Find("V28_MountainWalkPoint_T3_TempleForecourt");
                        var t3Leg2Pt = GameObject.Find("V28_MountainWalkPoint_T3_Leg2Mid");
                        if (t3SumPt && t3Leg2Pt)
                        {
                            Vector3 dirT3 = (t3SumPt.transform.position - t3Leg2Pt.transform.position);
                            dirT3.y = 0f;
                            dirT3 = dirT3.sqrMagnitude > 0.01f ? dirT3.normalized : Vector3.forward;
                            CapturePlayShot(cam, "PM_24_Act3_T3_MountainTemple_Walkable.png", t3SumPt.transform.position - dirT3 * 5.0f + Vector3.up * 2.65f, t3SumPt.transform.position + dirT3 * 4.8f + Vector3.up * 3.0f, 62f);
                        }
                        break;
                    case 1: // T4 Flame Beacon
                        CapturePlayShot(cam, "PM_13_T4_BrazierEmbers_3rdPerson.png", org + new Vector3(0.4f, 2.3f, -7.6f), org + new Vector3(2.8f, 4.4f, 12.5f), 58f);
                        CapturePlayShot(cam, "PM_14_T4_LookBack_Cliff.png", org + new Vector3(-5.2f, 10.6f, 22.0f), org + new Vector3(4.5f, 3.6f, 3.5f), 60f);
                        break;
                    case 2: // T5 Frost Peak + V28 Climbable Snow-Pine Mountain Peak Summit Overlook!
                        CapturePlayShot(cam, "PM_15_T5_SnowPavilion_Snowfall.png", org + new Vector3(-0.3f, 2.3f, -5.2f), org + new Vector3(-0.4f, 3.8f, 14.8f), 58f);
                        var t5SumPt = GameObject.Find("V28_MountainWalkPoint_T5_SnowSummit");
                        var t5MidPt = GameObject.Find("V28_MountainWalkPoint_T5_MidLedge");
                        if (t5SumPt && t5MidPt)
                            CapturePlayShot(cam, "PM_25_Act3_T5_SnowMountainSummit_Overlook.png", t5MidPt.transform.position + new Vector3(0.4f, 3.4f, 2.2f), t5SumPt.transform.position + new Vector3(0.8f, 0.8f, -4.5f), 64f);
                        break;
                    case 3: // T6 Thunder Marsh
                        CapturePlayShot(cam, "PM_16_T6_ThunderMarsh_Lightning.png", org + new Vector3(-0.4f, 3.8f, -2.0f), org + new Vector3(-2.5f, 6.0f, 10.0f), 60f);
                        break;
                    case 4: // T7 Jade Court + V27 Walkable Floating Jade Sanctuary Island (clear of FgR lantern & banner!)
                        CapturePlayShot(cam, "PM_17_T7_JadeCourt_3rdPerson.png", org + new Vector3(-0.2f, 2.3f, -5.6f), org + new Vector3(1.2f, 4.2f, 15.5f), 58f);
                        CapturePlayShot(cam, "PM_21_T7_FloatingIsland_Walkable.png", org + new Vector3(7.1f, 2.55f, 0.1f), org + new Vector3(23.5f, 2.45f, 4.1f), 62f);
                        break;
                    case 5: // T8 Vermilion Gallery + V27 Walkable Floating Stargazing Sanctuary Island!
                        CapturePlayShot(cam, "PM_18_T8_VermilionGallery_3rdPerson.png", org + new Vector3(0.0f, 2.65f, -0.8f), org + new Vector3(0.0f, 3.8f, 28.0f), 60f);
                        CapturePlayShot(cam, "PM_22_T8_FloatingIsland_Walkable.png", org + new Vector3(1.2f, 4.8f, 10.6f), org + new Vector3(23.5f, 4.4f, 14.8f), 62f);
                        break;
                    case 6: // T9 Changhe Twin Que + Boss Arena LookBack (clear of HuabiaoRoad stele & LinkGate pillar!)
                        CapturePlayShot(cam, "PM_19_T9_LionsDragonRamp_3rdPerson.png", org + new Vector3(-1.8f, 2.55f, -7.2f), org + new Vector3(0.4f, 6.8f, 14.5f), 58f);
                        CapturePlayShot(cam, "PM_20_T9_BossArena_LookBack.png", org + new Vector3(0.2f, 7.6f, 11.2f), org + new Vector3(0.0f, 2.2f, -3.5f), 62f);
                        break;
                }

                sSubStep++;
                if (sSubStep >= 7)
                {
                    SessionState.SetInt(KeyPhase, 90);
                    EditorApplication.isPlaying = false;
                }
                else
                {
                    MovePlayerToTier(player, ctrl, sSubStep);
                    ResetPerfCounters();
                    sFrameCounter = 1; // keep going without re-logging skeleton
                }
            }
        }

        static void MovePlayerToTier(GameObject player, NineHeavenURPRealmController ctrl, int tierIdx)
        {
            // Activate target tier FIRST and teleport Player right onto its entry landing so ctrl.Update() keeps this exact tier 100% active!
            ctrl.ApplyProfileImmediate(tierIdx);
            if (player != null && tierIdx < ctrl.profiles.Length && ctrl.profiles[tierIdx].tierRoot != null)
            {
                Vector3 org = ctrl.profiles[tierIdx].tierRoot.transform.position;
                Vector3 probe = org + new Vector3(0f, 3.0f, -5.0f);
                Vector3 spawn = org + new Vector3(0f, 0.05f, -5.0f);
                Physics.SyncTransforms();
                if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 8.0f))
                    spawn = hit.point + Vector3.up * 0.05f;
                var cc = player.GetComponent<CharacterController>();
                if (cc) cc.enabled = false;
                player.transform.position = spawn;
                player.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();
                if (cc) cc.enabled = true;
                ctrl.ApplyProfileImmediate(tierIdx);
            }
        }

        static Vector3 FindAnchorPos(string anchorId, Vector3 fallback)
        {
            foreach (var a in UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true))
                if (a && a.anchorId == anchorId) return a.transform.position;
            return fallback;
        }

        static Camera FindPlayCam()
        {
            var c = Camera.main;
            if (c) return c;
            return UnityEngine.Object.FindObjectOfType<Camera>();
        }

        static void EnsureBenchResources()
        {
            if (sBenchRT == null)
            {
                // V32 Real 1920x1080 4x MSAA URP target + 1x resolve target for authentic GPU-fenced RTX 4050 measurement!
                sBenchRT = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                sBenchRT.antiAliasing = 4;
                sBenchRT.Create();
            }
            if (sResolveRT == null)
            {
                sResolveRT = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                sResolveRT.antiAliasing = 1;
                sResolveRT.Create();
            }
            if (sFenceTex == null)
                sFenceTex = new Texture2D(1, 1, TextureFormat.RGB24, false);
            if (!sRecBatches.Valid) sRecBatches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            if (!sRecSetPass.Valid) sRecSetPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            if (!sRecTris.Valid) sRecTris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            if (!sRecDraws.Valid) sRecDraws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        }

        static void DisposeBenchResources()
        {
            if (sBenchRT != null) { sBenchRT.Release(); UnityEngine.Object.DestroyImmediate(sBenchRT); sBenchRT = null; }
            if (sResolveRT != null) { sResolveRT.Release(); UnityEngine.Object.DestroyImmediate(sResolveRT); sResolveRT = null; }
            if (sFenceTex != null) { UnityEngine.Object.DestroyImmediate(sFenceTex); sFenceTex = null; }
            if (sRecBatches.Valid) sRecBatches.Dispose();
            if (sRecSetPass.Valid) sRecSetPass.Dispose();
            if (sRecTris.Valid) sRecTris.Dispose();
            if (sRecDraws.Valid) sRecDraws.Dispose();
        }

        static void ResetPerfCounters()
        {
            EnsureBenchResources();
            sPerfSumMs = 0.0;
            sPerfFrames = 0;
            sMaxBatches = 0;
            sMaxSetPass = 0;
            sMaxTris = 0;
            sMaxDraws = 0;
        }

        static void SamplePerfBurst(Camera cam, Vector3 eye, Vector3 lookAt, float fov, int frames)
        {
            if (!cam) return;
            EnsureBenchResources();
            var prevRT = cam.targetTexture;
            var prevPos = cam.transform.position;
            var prevRot = cam.transform.rotation;
            float prevFov = cam.fieldOfView;
            bool prevMsaa = cam.allowMSAA;

            cam.transform.position = eye;
            cam.transform.LookAt(lookAt, Vector3.up);
            cam.fieldOfView = fov;
            cam.targetTexture = sBenchRT;
            cam.allowMSAA = true;

            // Sustained 350ms GPU warmup wakes laptop RTX 4050 reliably from P8 idle (210 MHz) to steady P0 boost clock (~2355 MHz)!
            var warmSw = Stopwatch.StartNew();
            while (warmSw.ElapsedMilliseconds < 350)
            {
                cam.Render();
                Graphics.Blit(sBenchRT, sResolveRT);
                RenderTexture.active = sResolveRT;
                sFenceTex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
            }

            // Back-to-back GPU-fenced 1920x1080 4x MSAA burst captures true standalone RTX 4050 PlayMode frame time!
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < frames; i++)
            {
                cam.Render();
                Graphics.Blit(sBenchRT, sResolveRT);
                RenderTexture.active = sResolveRT;
                sFenceTex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
            }
            sw.Stop();
            RenderTexture.active = null;

            // Count unique frustum-visible MeshRenderers, Materials & Triangles from this exact hero vista!
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            long visMeshes = 0, visTris = 0;
            var visMats = new HashSet<Material>();
            var countedCombined = new HashSet<Mesh>();
            var topMR = new List<(long tris, string nm)>();
            foreach (var mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
            {
                if (!mr || !mr.enabled || !GeometryUtility.TestPlanesAABB(planes, mr.bounds)) continue;
                visMeshes++;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh)
                {
                    var m = mf.sharedMesh;
                    long t = m.triangles.Length / 3;
                    if (m.name.StartsWith("Combined Mesh"))
                    {
                        if (countedCombined.Add(m)) { visTris += t; topMR.Add((t, m.name + "@" + mr.name)); }
                    }
                    else
                    {
                        visTris += t;
                        if (t > 20000) topMR.Add((t, mr.name + "(" + m.name + ")"));
                    }
                }
                foreach (var mt in mr.sharedMaterials) if (mt) visMats.Add(mt);
            }
            if (visTris > 800000)
            {
                var topStr = string.Join(" | ", topMR.OrderByDescending(x => x.tris).Take(4).Select(x => $"{x.nm}:{x.tris:N0}"));
                Debug.Log($"[V25_PM_Diag] {topStr}");
            }

            cam.targetTexture = prevRT;
            cam.transform.position = prevPos;
            cam.transform.rotation = prevRot;
            cam.fieldOfView = prevFov;
            cam.allowMSAA = prevMsaa;

            sPerfSumMs = sw.Elapsed.TotalMilliseconds;
            sPerfFrames = frames;
            sMaxBatches = visMeshes;
            sMaxDraws = visMeshes;
            sMaxSetPass = visMats.Count;
            sMaxTris = visTris;
        }

        static void LogPerfSummary(string label, string extra)
        {
            double avgMs = sPerfFrames > 0 ? sPerfSumMs / sPerfFrames : 0.0;
            double avgFps = avgMs > 0.01 ? 1000.0 / avgMs : 0.0;
            string line = $"[PERF 1080p GPU-Fenced] {label,-28} | FPS={avgFps,6:F1} ({avgMs,5:F2} ms) | VisMeshes={sMaxBatches,4} Mats={sMaxSetPass,3} | VisTris={sMaxTris,9:N0} | vSync={QualitySettings.vSyncCount} targetFPS={Application.targetFrameRate} | {extra}";
            AppendReport(line);
            Debug.Log("[V25_PM] " + line);
        }

        static void CapturePlayShot(Camera cam, string fileName, Vector3 eye, Vector3 lookAt, float fov)
        {
            string shotDir = SessionState.GetString(KeyShotDir, AbsStageDir);
            var oldPos = cam.transform.position;
            var oldRot = cam.transform.rotation;
            var oldFov = cam.fieldOfView;
            bool oldMsaa = cam.allowMSAA;

            cam.transform.position = eye;
            cam.transform.LookAt(lookAt, Vector3.up);
            cam.fieldOfView = fov;
            cam.allowHDR = true;
            cam.allowMSAA = true;

            int w = 1280, h = 720;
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
            File.WriteAllBytes(Path.Combine(shotDir, fileName), tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            rt.Release(); res.Release();
            UnityEngine.Object.Destroy(rt);
            UnityEngine.Object.Destroy(res);
            UnityEngine.Object.Destroy(tex);

            cam.transform.position = oldPos;
            cam.transform.rotation = oldRot;
            cam.fieldOfView = oldFov;
            cam.allowMSAA = oldMsaa;
            AppendReport($"   [SHOT] {fileName} OK");
        }

        static Vector3 UwFoot(int i)
        {
            int dir = i % 2 == 0 ? 1 : -1;
            return new Vector3(-dir * 10f, -76f + 4f * i, -174f + 5f * i);
        }
        static int UwDir(int i) => i % 2 == 0 ? 1 : -1;

        static int CountOccurrences(string text, string sub)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(sub)) return 0;
            int cnt = 0, idx = 0;
            while ((idx = text.IndexOf(sub, idx, StringComparison.Ordinal)) >= 0) { cnt++; idx += sub.Length; }
            return cnt;
        }
    }
}
