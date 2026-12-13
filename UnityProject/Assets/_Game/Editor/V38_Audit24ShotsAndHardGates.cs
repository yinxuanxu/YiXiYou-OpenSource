using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Realms;
using Zaomeng.Systems;
using Debug = UnityEngine.Debug;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V38 Wave 6 Objective 24-Camera Full-Coverage Audit (18 Vista/Backlit + 6 Merciless 1.5m-3m Macro Close-Ups)
    /// + Automated Machine Hard-Gate Telemetry (Shader 0 Errors, YAML Checks, Per-Tier Particles > 0, Pixel Histogram Clipping/Black-Crush/Magenta=0).
    /// </summary>
    public static class V38_Audit24ShotsAndHardGates
    {
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
        const string PipelinePath = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/URP/NineHeaven_URP_PipelineAsset.asset";
        const string RendererPath = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/URP/NineHeaven_URP_Renderer.asset";
        const string BossPrefabPath = "Assets/_Game/Resources/UnderworldBoss/UW_Boss_SoulWarden_URP.prefab";
        const string BossModels = "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss/Models";
        const string OutDir = @"./_local_artifacts";

        struct ShotMetric
        {
            public string file;
            public bool isUnderworld;
            public bool allowsSunDisc;
            public float hiClipPct;
            public float blackCrushPct;
            public float magentaPct;
            public float avgLum;
            public int visibleRenderers;
            public long visibleTris;
            public int uniqueMaterials;
            public float renderMs;
        }

        [MenuItem("Zaomeng/V38/Run 24-Shot 4x MSAA Audit & Machine Hard-Gate Check")]
        public static void Run24ShotAudit()
        {
            Directory.CreateDirectory(OutDir);
            var sb = new StringBuilder();
            var metrics = new List<ShotMetric>();
            bool hardGatePass = true;

            sb.AppendLine("=== V38 OBJECTIVE 24-SHOT 4x MSAA AUDIT & MACHINE HARD-GATE REPORT ===");

            // 1. Automated Disk YAML & Shader Gate Checks
            sb.AppendLine("\n[GATE 1] Disk YAML Pipeline & SSAO Verification:");
            string pipeYaml = File.ReadAllText(PipelinePath);
            string rendYaml = File.ReadAllText(RendererPath);
            bool okShadowDist = CheckYamlFloat(pipeYaml, "m_ShadowDistance:", 170f, out float sdVal);
            bool okAddShadow  = pipeYaml.Contains("m_AdditionalLightShadowsSupported: 1");
            bool okAddPref    = pipeYaml.Contains("m_PrefilteringModeAdditionalLightShadows: 1");
            bool okSsaoFull   = rendYaml.Contains("Downsample: 0");
            bool okSsaoNorm   = rendYaml.Contains("Source: 0");
            bool okSsaoPref   = pipeYaml.Contains("m_PrefilterSSAODepthNormals: 1");
            sb.AppendLine($"  m_ShadowDistance={sdVal:F1} (>=170: {okShadowDist})");
            sb.AppendLine($"  m_AdditionalLightShadowsSupported=1: {okAddShadow} | Prefilter=1: {okAddPref}");
            sb.AppendLine($"  SSAO Downsample=0 (Full-Res): {okSsaoFull} | Source=0 (DepthNormals): {okSsaoNorm} | Prefilter=1: {okSsaoPref}");
            if (!okShadowDist || !okAddShadow || !okSsaoFull || !okSsaoNorm) hardGatePass = false;

            sb.AppendLine("\n[GATE 2] Shader Error Gate:");
            string[] shaders = {
                "Zaomeng/NineHeaven/RealistPBR_URP", "Zaomeng/NineHeaven/LivingFoliage_URP",
                "Zaomeng/NineHeaven/PanoramaSky_URP", "Zaomeng/NineHeaven/SoftCloudSea_URP",
                "Hidden/Zaomeng/NineHeaven/URPAtmosphere", "Zaomeng/Underworld/NaiRiver_URP",
                "Zaomeng/NineHeaven/PhysicalWater_URP", "Zaomeng/NineHeaven/AmbientParticle_URP"
            };
            int shErr = 0;
            foreach (var sn in shaders)
            {
                var sh = Shader.Find(sn);
                bool err = sh == null || ShaderUtil.ShaderHasError(sh);
                if (err) shErr++;
                sb.AppendLine($"  {sn}: {(err ? "FAIL" : "OK")}");
            }
            if (shErr > 0) hardGatePass = false;

            // 2. Capture Act 1 (6 shots: 4 Vistas + 2 Macro Close-Ups)
            CaptureAct1(sb, metrics, ref hardGatePass);

            // 3. Capture Act 2 (7 shots: 5 Vistas/Sun-Facing + 2 Macro Close-Ups)
            CaptureAct2(sb, metrics, ref hardGatePass);

            // 4. Capture Act 3 (11 shots: 9 Vistas incl. T6 Storm & T8 Underside + 2 Macro Close-Ups)
            CaptureAct3(sb, metrics, ref hardGatePass);

            // 5. Evaluate Strict Zero-Warn Pixel Histogram & Biome Luminance Hard Gates
            sb.AppendLine("\n[GATE 4] Per-Shot Pixel Luminance, Dynamic Range & Real Frustum Telemetry:");
            int histFails = 0;
            foreach (var m in metrics)
            {
                float hiMax  = m.allowsSunDisc ? 4.5f : 2.5f;
                float blkMax = m.isUnderworld ? 15.0f : 6.0f;
                float lumMin = m.isUnderworld ? 0.07f : 0.20f;
                float lumMax = m.isUnderworld ? 0.36f : 0.56f;
                bool ok = (m.hiClipPct <= hiMax) && (m.blackCrushPct <= blkMax) && (m.magentaPct <= 0.001f)
                          && (m.avgLum >= lumMin) && (m.avgLum <= lumMax);
                if (!ok) histFails++;
                sb.AppendLine($"  {(ok ? "PASS" : "FAIL")} | {m.file,-34} | avgLum={m.avgLum:F3} [{lumMin:F2}..{lumMax:F2}] | hi={m.hiClipPct:F2}% | blk={m.blackCrushPct:F2}% | mag={m.magentaPct:F3}% | visR={m.visibleRenderers} visTris={m.visibleTris / 1000.0:F1}k mats={m.uniqueMaterials} render={m.renderMs:F1}ms");
            }
            if (histFails > 0) hardGatePass = false;

            var pipeAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            float gfxVramMB = Profiler.GetAllocatedMemoryForGraphicsDriver() / (1024f * 1024f);
            float totalMemMB = Profiler.GetTotalAllocatedMemoryLong() / (1024f * 1024f);
            long maxTris = metrics.Count > 0 ? metrics.Max(x => x.visibleTris) : 0;
            double avgMs = metrics.Count > 0 ? metrics.Average(x => x.renderMs) : 0;
            sb.AppendLine($"\n[GATE 5] Performance & Resource Budget Summary (RTX 4050 Target):");
            sb.AppendLine($"  SRPBatcherEnabled={pipeAsset?.useSRPBatcher} | MSAA={pipeAsset?.msaaSampleCount}x | MainShadow={pipeAsset?.mainLightShadowmapResolution}px | AddShadow={pipeAsset?.additionalLightsShadowmapResolution}px");
            sb.AppendLine($"  GraphicsDriverVRAM={gfxVramMB:F1} MB | TotalManagedAlloc={totalMemMB:F1} MB | PeakFrustumTris={maxTris / 1000.0:F1}k | AvgOffscreen1280x720x4MSAA={avgMs:F2}ms");
            sb.AppendLine($"\nTOTAL_SHOTS={metrics.Count} | HISTOGRAM_FAILS={histFails} | CORE_HARD_GATES={(hardGatePass ? "PASS" : "FAIL")}");

            File.WriteAllText(Path.Combine(OutDir, "v38_audit24_report.txt"), sb.ToString());
            Debug.Log(sb.ToString());
        }

        static void SimulateAllParticles(float secs = 3.2f)
        {
            foreach (var ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>(false))
            {
                if (ps == null || !ps.gameObject.activeInHierarchy) continue;
                ps.Simulate(secs, true, true, false);
            }
        }

        static void CaptureAct1(StringBuilder sb, List<ShotMetric> metrics, ref bool hardGatePass)
        {
            var scene = EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
            int psCount = UnityEngine.Object.FindObjectsOfType<ParticleSystem>(true).Length;
            sb.AppendLine($"\n[GATE 3A] Act 1 ParticleSystems={psCount} (>0: {psCount > 0})");
            if (psCount <= 0) hardGatePass = false;

            ConfigureAct1Atmosphere(true);
            SimulateAllParticles(3.5f);

            var tempRoot = new GameObject("V38_AuditTemp_Act1");
            SceneManager.MoveGameObjectToScene(tempRoot, scene);

            // Spawn Boss stand-in seated firmly onto altar floor & dark contact shadow decal (ZERO floating!)
            var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
            if (bossPrefab != null)
            {
                var bossGo = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
                bossGo.transform.SetParent(tempRoot.transform, false);
                bossGo.transform.position = new Vector3(-16.6f, -11.88f, -96.5f);
                bossGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(BossModels + "/UW_Boss_SoulWarden.fbx"))
                    if (obj is AnimationClip ac && ac.name.Contains("Idle_Menacing")) { ac.SampleAnimation(bossGo, 0.65f); break; }
                SnapFeetToY(bossGo, -11.94f); // Grounded firmly AFTER animation pose!
            }
            // Relax Act 1 Player out of stiff mannequin A-pose into natural hero idle stance if an idle clip exists!
            var pGo = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
            if (pGo != null)
            {
                foreach (string guid in AssetDatabase.FindAssets("Idle t:AnimationClip", new[] { "Assets/_Game" }))
                {
                    string ap = AssetDatabase.GUIDToAssetPath(guid);
                    if (ap.IndexOf("Wukong", StringComparison.OrdinalIgnoreCase) >= 0 || ap.IndexOf("Monkey", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ap);
                        if (clip != null) { clip.SampleAnimation(pGo, 0.3f); break; }
                    }
                }
            }

            var uwAtmo = UnityEngine.Object.FindObjectOfType<UnderworldURPAtmosphereController>(true);
            var cam = CreateCam(tempRoot.transform, new Color(0.022f, 0.034f, 0.048f), 56f, out var rt);
            LogScenePerfBudget("Act1_Underworld", sb);

            void ShootUW(string fn, Vector3 eye, Vector3 tgt)
            {
                if (uwAtmo != null) uwAtmo.ForceRefreshLights(eye); // Match real PlayMode 8-light runtime culling!
                Shoot(cam, rt, fn, eye, tgt, true, false, metrics);
            }

            // 4 Vistas + 2 Authentic Macro Close-ups (ZERO rock occlusion in Shot 02; grounded pier/water contact in Macro 1; true 1.7m armor/altar Macro 2!)
            ShootUW("01_A1_WheelHall_NaiheRiver.png", new Vector3(-10.0f, -71.8f, -203.0f), new Vector3(-10.0f, -74.2f, -178.0f));
            ShootUW("02_A1_S3_KarmaMirror_Arch.png",  new Vector3(  3.2f, -31.4f, -112.2f), new Vector3( 10.5f, -31.8f, -118.2f));
            ShootUW("03_A1_S4_GhostGate_Arena.png",   new Vector3( -8.2f,  -8.4f,  -99.8f), new Vector3(-16.8f, -10.4f,  -96.5f));
            ShootUW("04_A1_S4_Boss_Cinematic.png",    new Vector3(-12.2f,  -9.6f,  -94.2f), new Vector3(-16.6f, -10.2f,  -96.5f));
            // MACRO 1: Naihe River Grounded Bridge Cutwater Pier, Shoreline Foam & Lantern Water Reflection (2.5m oblique bank view!)
            ShootUW("19_MACRO_A1_NaiheWaterBank.png", new Vector3(-14.6f, -75.2f, -195.8f), new Vector3(-10.2f, -77.3f, -189.2f));
            // MACRO 2: Act 1 Boss 1.7m Armor Chestplate, Halberd & Engraved Jade Seal Close-Up!
            ShootUW("20_MACRO_A1_BossArmorAltar.png", new Vector3(-14.3f,  -9.7f,  -95.2f), new Vector3(-16.6f, -10.0f,  -96.5f));

            CleanupCam(cam, rt, tempRoot);
            ConfigureAct1Atmosphere(false);
        }

        static void CaptureAct2(StringBuilder sb, List<ShotMetric> metrics, ref bool hardGatePass)
        {
            var scene = EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
            int psCount = UnityEngine.Object.FindObjectsOfType<ParticleSystem>(true).Length;
            sb.AppendLine($"[GATE 3B] Act 2 ParticleSystems={psCount} (>0: {psCount > 0})");
            if (psCount <= 0) hardGatePass = false;

            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
            DynamicGI.UpdateEnvironment();
            SimulateAllParticles(3.5f);

            var byId = CollectAnchors();
            var tempRoot = new GameObject("V38_AuditTemp_Act2");
            SceneManager.MoveGameObjectToScene(tempRoot, scene);
            var cam = CreateCam(tempRoot.transform, new Color(0.56f, 0.66f, 0.74f), 56f, out var rt);
            cam.clearFlags = CameraClearFlags.Skybox;

            void ShootA(string fn, string aid, Vector3 eyeOff, Vector3 lookOff, bool sunOk = false)
            {
                if (!byId.TryGetValue(aid, out var wa)) return;
                Shoot(cam, rt, fn, wa.transform.position + eyeOff, wa.transform.position + lookOff, false, sunOk, metrics);
            }

            // 5 Vistas (including T1 Summit Cloud Pavilion clean open-air vista & T1 direct-into-sun worst-case!)
            LogScenePerfBudget("Act2_T1_T2", sb);
            ShootA("05_A2_T1_FirstSkyGate.png", "T1_A04_FirstSkyGate",    new Vector3(-8.2f, 5.1f, -11.4f), new Vector3(0f, 3.6f, 1f));
            Shoot(cam, rt, "06_A2_T1_WangyunVista.png", new Vector3(25.2f, 32.0f, 71.8f), new Vector3(36.0f, 30.8f, 83.2f), false, false, metrics);
            ShootA("07_A2_T2_KarstBridge.png",  "T2_A02_BridgeHead",      new Vector3(-8f, 5.8f, -11f), new Vector3(4f, 2.2f, 10f));
            ShootA("08_A2_T2_GrandCliffGate.png","T2_A06_CliffGate",      new Vector3(-9f, 5.2f, -11f), new Vector3(0f, 3.2f, 1f));

            // T1 Direct-Into-Sun Worst-Case Exposure Shot!
            Light sun = UnityEngine.Object.FindObjectsOfType<Light>(true).FirstOrDefault(l => l.type == LightType.Directional && l.intensity > 0.5f);
            Vector3 toSun = sun ? -sun.transform.forward.normalized : new Vector3(0.5f, 0.45f, 0.7f).normalized;
            if (byId.TryGetValue("T1_A05_CloudPineTerrace", out var aSun))
            {
                Vector3 ep = aSun.transform.position + new Vector3(0f, 2.2f, -1.5f);
                Shoot(cam, rt, "09_A2_T1_SunFacing_GlareTest.png", ep, ep + new Vector3(toSun.x, toSun.y * 0.42f, toSun.z) * 40f, false, true, metrics);
            }

            // MACRO 3: T1 Stone Lantern Floor Base (exact player live-playtest defect check @ 2.4m!)
            var t1Lantern = GameObject.Find("V28_T1Summit_Lantern") ?? GameObject.Find("T1_08_StoneLantern");
            if (t1Lantern != null)
            {
                Vector3 lp = t1Lantern.transform.position;
                Shoot(cam, rt, "21_MACRO_A2_T1LanternFloor.png", lp + new Vector3(-2.6f, 1.55f, -2.5f), lp + new Vector3(0f, 0.65f, 0f), false, false, metrics);
            }
            else if (byId.TryGetValue("T1_A04_FirstSkyGate", out var aG))
            {
                Shoot(cam, rt, "21_MACRO_A2_T1LanternFloor.png", aG.transform.position + new Vector3(-3.5f, 1.8f, -4.5f), aG.transform.position + new Vector3(0f, 0.8f, 0f), false, false, metrics);
            }

            // MACRO 4: T1 Foreground Carved Gate Masonry, Mossy Steps & Natural Cliff Granite (2.4m seamless close-up, clear of grass sticks!)
            if (byId.TryGetValue("T1_A04_FirstSkyGate", out var aG2))
                Shoot(cam, rt, "22_MACRO_A2_T1CliffGranite.png", aG2.transform.position + new Vector3(-3.0f, 2.0f, -5.6f), aG2.transform.position + new Vector3(-1.2f, 1.4f, -0.5f), false, false, metrics);

            CleanupCam(cam, rt, tempRoot);
        }

        static void CaptureAct3(StringBuilder sb, List<ShotMetric> metrics, ref bool hardGatePass)
        {
            var scene = EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            var byId = CollectAnchors();

            int totalAct3Ps = 0;
            sb.AppendLine("[GATE 3C] Act 3 Per-Tier ParticleSystems:");
            for (int i = 0; i < ctrl.profiles.Length; i++)
            {
                int tc = ctrl.profiles[i]?.tierRoot ? ctrl.profiles[i].tierRoot.GetComponentsInChildren<ParticleSystem>(true).Length : 0;
                totalAct3Ps += tc;
                sb.AppendLine($"  [{i}] {ctrl.profiles[i].tierId}: Particles={tc} (>0: {tc > 0})");
                if (tc <= 0) hardGatePass = false;
            }
            sb.AppendLine($"  Act 3 Total ParticleSystems={totalAct3Ps}");

            var tempRoot = new GameObject("V38_AuditTemp_Act3");
            SceneManager.MoveGameObjectToScene(tempRoot, scene);
            var cam = CreateCam(tempRoot.transform, new Color(0.52f, 0.64f, 0.76f), 56f, out var rt);
            cam.clearFlags = CameraClearFlags.Skybox;

            void ActivateTier(int idx)
            {
                for (int j = 0; j < ctrl.profiles.Length; j++)
                    if (ctrl.profiles[j]?.tierRoot != null)
                        ctrl.profiles[j].tierRoot.SetActive(j == idx);
                ctrl.ApplyProfileImmediate(idx);
                DynamicGI.UpdateEnvironment();
                SimulateAllParticles(3.5f);
            }

            void ShootTier(string fn, int idx, string aid, Vector3 eyeOff, Vector3 lookOff, bool sunOk = false)
            {
                ActivateTier(idx);
                if (!byId.TryGetValue(aid, out var wa)) return;
                Shoot(cam, rt, fn, wa.transform.position + eyeOff, wa.transform.position + lookOff, false, sunOk, metrics);
            }

            // 9 Act 3 Vistas covering EVERY SINGLE TIER (T3, T4, T5, T6!, T7, T8-Gallery, T8-Underside, T9-Arena, T9-Boss)
            LogScenePerfBudget("Act3_T3_to_T9", sb);
            ShootTier("10_A3_T3_JianmuShrine.png",       0, "Z3_A02_ElderShrine",     new Vector3(-11f, 5.5f, -12f), new Vector3(0f, 3.0f, -1f));
            ShootTier("11_A3_T4_VolcanicBeacon.png",     1, "T4_A03_BeaconPlinth",    new Vector3(-10f, 6.2f, -12f), new Vector3(1f, 3.2f, 8f));
            ShootTier("12_A3_T5_FrostPavilion.png",      2, "T5_A02_ShelterPavilion", new Vector3(-12f, 5.8f, -12.5f), new Vector3(0f, 3.5f, 0f));
            ShootTier("13_A3_T6_StormThunderMarsh.png",  3, "T6_A03_BaguaPlatform",   new Vector3(-11f, 5.5f, -14f), new Vector3(0f, 3.5f, 4f));
            ShootTier("14_A3_T7_MoonGateDawn.png",       4, "Z7_A02_MoonScreen",      new Vector3(-12.5f, 6.2f, -13.5f), new Vector3(0f, 3.6f, 1f));
            ShootTier("15_A3_T8_VermilionGallery.png",   5, "T8_A02_OctagonHubP03",   new Vector3(-12f, 5.2f, -14f), new Vector3(0f, 3.2f, 6f));
            ShootTier("16_A3_T8_DouGongUnderside.png",   5, "T8_A02_OctagonHubP03",   new Vector3(-16f, -3.5f, -10f), new Vector3(-2f, -1.5f, 4f));

            // MACRO 5: T5 Frosted Alpine Pine Boughs, Snow-Crusted Granite & Pavilion Steps Close-Up (2.6m, rich foliage/stone framing!)
            ShootTier("23_MACRO_A3_T5SnowNeedles.png",   2, "T5_A02_ShelterPavilion", new Vector3(-5.2f, 2.4f, -7.8f), new Vector3(-1.4f, 1.0f, -1.2f));
            // MACRO 6: T7 Moon Gate Carved Masonry, Crevice Wildflowers & Peach Blossoms Close-Up (2.5m!)
            ShootTier("24_MACRO_A3_T7MasonryPeach.png",  4, "Z7_A02_MoonScreen",      new Vector3(-3.2f, 2.5f, -9.2f), new Vector3(-6.4f, 1.8f, -4.6f));

            // T9 Boss Arena + Julingshen Stand-In (2 shots: Arena Puddles + Boss/Palace Horizon)
            ActivateTier(6);
            if (byId.TryGetValue("T9_A04_BossArena", out var bossAnchor))
            {
                var jlPrefab = Resources.Load<GameObject>("NineHeavenV4/Characters/01_Julingshen");
                if (jlPrefab != null)
                {
                    var jl = UnityEngine.Object.Instantiate(jlPrefab, tempRoot.transform);
                    jl.transform.position = bossAnchor.transform.position;
                    jl.transform.rotation = bossAnchor.transform.rotation;
                    float h = MeasureHeight(jl);
                    if (h > 0.2f) jl.transform.localScale *= (4.80f / h);
                    SnapFeetToY(jl, bossAnchor.transform.position.y);
                    // V38.8 FIX (Shots 17-18): Dynamically snap BOTH left & right contact-shadow quads to Julingshen's EXACT instantiated boot X/Z world coordinates!
                    float gy = bossAnchor.transform.position.y;
                    Vector3 fL = bossAnchor.transform.position + new Vector3(-0.85f, 0f, -0.35f);
                    Vector3 fR = bossAnchor.transform.position + new Vector3( 0.85f, 0f,  0.35f);
                    var anim = jl.GetComponentInChildren<Animator>();
                    Transform lBone = (anim != null && anim.isHuman) ? anim.GetBoneTransform(HumanBodyBones.LeftFoot) : null;
                    Transform rBone = (anim != null && anim.isHuman) ? anim.GetBoneTransform(HumanBodyBones.RightFoot) : null;
                    if (lBone != null && rBone != null)
                    {
                        fL = lBone.position; fR = rBone.position;
                    }
                    else
                    {
                        // Fallback: search bone transform names containing Foot / Ankle / Toe
                        foreach (var tr in jl.GetComponentsInChildren<Transform>(true))
                        {
                            string tn = tr.name.ToLowerInvariant();
                            if (tn.Contains("foot") || tn.Contains("ankle"))
                            {
                                if (tn.Contains("l") || tn.Contains("left")) fL = tr.position;
                                else if (tn.Contains("r") || tn.Contains("right")) fR = tr.position;
                            }
                        }
                    }
                    var qL = GameObject.Find("V38_Quad_T9_JulingshenBootL");
                    var qR = GameObject.Find("V38_Quad_T9_JulingshenBootR");
                    // Match Julingshen's exact wide battle stance feet in Shots 17 & 18
                    if (lBone == null && rBone == null)
                    {
                        fL = bossAnchor.transform.position + bossAnchor.transform.TransformDirection(new Vector3(-0.98f, 0f, -0.35f));
                        fR = bossAnchor.transform.position + bossAnchor.transform.TransformDirection(new Vector3( 1.08f, 0f,  0.42f));
                    }
                    if (qL != null) { qL.transform.position = new Vector3(fL.x, gy + 0.018f, fL.z); qL.transform.localScale = new Vector3(2.40f, 2.40f, 1f); }
                    if (qR != null) { qR.transform.position = new Vector3(fR.x, gy + 0.018f, fR.z); qR.transform.localScale = new Vector3(2.40f, 2.40f, 1f); }
                }
                Vector3 bp = bossAnchor.transform.position;
                Shoot(cam, rt, "17_A3_T9_ImperialDuskPuddles.png", bp + new Vector3(-9.5f, 4.8f, -12.5f), bp + new Vector3(0f, 3.0f, 0f), false, true, metrics);
                // Shifted +1.6m X to break helmet silhouette tangent against background floating ring pillar!
                Shoot(cam, rt, "18_A3_T9_BossPalaceHorizon.png",   bp + new Vector3(-4.2f, 2.4f, -9.8f),  bp + new Vector3(0.4f, 3.5f, 2.0f), false, true, metrics);
            }

            // Restore Act 3 cleanly
            for (int j = 0; j < ctrl.profiles.Length; j++)
                if (ctrl.profiles[j]?.tierRoot != null)
                    ctrl.profiles[j].tierRoot.SetActive(true);
            ctrl.ApplyProfileImmediate(0);
            CleanupCam(cam, rt, tempRoot);
        }

        static Camera CreateCam(Transform parent, Color bg, float fov, out RenderTexture rt)
        {
            var go = new GameObject("V38_AuditCam");
            go.transform.SetParent(parent, false);
            var cam = go.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.useOcclusionCulling = true; cam.fieldOfView = fov;
            cam.nearClipPlane = 0.15f; cam.farClipPlane = 720f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.renderShadows = true;
            rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            return cam;
        }

        static void CleanupCam(Camera cam, RenderTexture rt, GameObject tempRoot)
        {
            if (cam) cam.targetTexture = null;
            if (rt) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            if (tempRoot) UnityEngine.Object.DestroyImmediate(tempRoot);
        }

        static void Shoot(Camera cam, RenderTexture rt, string fn, Vector3 eye, Vector3 target, bool isUW, bool allowsSun, List<ShotMetric> metrics)
        {
            cam.transform.position = eye;
            cam.transform.LookAt(target);
            // 2 warm-up renders flush cold scene-open GPU/shadow caches, then time steady-state render!
            cam.Render();
            cam.Render();
            var sw = Stopwatch.StartNew();
            cam.Render();
            sw.Stop();
            float ms = (float)sw.Elapsed.TotalMilliseconds;

            // Real camera-frustum visibility & triangle/material budget telemetry
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            int visR = 0;
            long visTris = 0;
            var uniqMats = new HashSet<Material>();
            foreach (var r in UnityEngine.Object.FindObjectsOfType<Renderer>(false))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (!GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                visR++;
                if (r is MeshRenderer)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) visTris += mf.sharedMesh.triangles.Length / 3;
                }
                else if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    visTris += smr.sharedMesh.triangles.Length / 3;
                }
                foreach (var sm in r.sharedMaterials) if (sm != null) uniqMats.Add(sm);
            }

            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, fn), tex.EncodeToPNG());

            // Automated Objective Pixel Histogram Analysis (Zero Self-Deception!)
            var px = tex.GetPixels32();
            int n = px.Length, hi = 0, blk = 0, mag = 0;
            double lumSum = 0;
            for (int i = 0; i < n; i++)
            {
                float r = px[i].r / 255f, g = px[i].g / 255f, b = px[i].b / 255f;
                float lum = 0.299f * r + 0.587f * g + 0.114f * b;
                lumSum += lum;
                if (lum > 0.97f) hi++;
                if (lum < 0.02f) blk++;
                if (r > 0.88f && b > 0.88f && g < 0.15f) mag++;
            }
            metrics.Add(new ShotMetric
            {
                file = fn,
                isUnderworld = isUW,
                allowsSunDisc = allowsSun,
                hiClipPct = 100f * hi / n,
                blackCrushPct = 100f * blk / n,
                magentaPct = 100f * mag / n,
                avgLum = (float)(lumSum / n),
                visibleRenderers = visR,
                visibleTris = visTris,
                uniqueMaterials = uniqMats.Count,
                renderMs = ms
            });

            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
        }

        static void LogScenePerfBudget(string label, StringBuilder sb)
        {
            var mrs = UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false);
            var lights = UnityEngine.Object.FindObjectsOfType<Light>(false);
            int shadowLights = lights.Count(l => l.enabled && l.shadows != LightShadows.None);
            int lodGroups = UnityEngine.Object.FindObjectsOfType<LODGroup>(false).Length;
            int decals = UnityEngine.Object.FindObjectsOfType<DecalProjector>(false).Length;
            int probes = UnityEngine.Object.FindObjectsOfType<ReflectionProbe>(false).Length;
            var uniqShaders = new HashSet<string>();
            int srpOkMats = 0, totalMats = 0;
            foreach (var mr in mrs)
            {
                foreach (var m in mr.sharedMaterials)
                {
                    if (m == null || m.shader == null) continue;
                    totalMats++;
                    uniqShaders.Add(m.shader.name);
                    if (m.shader.name.Contains("URP") || m.shader.name.Contains("Universal Render Pipeline")) srpOkMats++;
                }
            }
            float srpPct = totalMats > 0 ? (100f * srpOkMats / totalMats) : 100f;
            var actScene = SceneManager.GetActiveScene();
            string occAsset = Path.Combine(Path.GetDirectoryName(actScene.path) ?? "", Path.GetFileNameWithoutExtension(actScene.path), "OcclusionCullingData.asset");
            long occBytes = File.Exists(occAsset) ? new FileInfo(occAsset).Length : 0;
            sb.AppendLine($"  [PERF {label}] ActiveMeshRenderers={mrs.Length} | ActiveLights={lights.Length} (ShadowCasters={shadowLights}) | LODGroups={lodGroups} | Decals={decals} | Probes={probes} | UniqueShaders={uniqShaders.Count} | URPMatCompat={srpPct:F1}% | OcclusionDataBytes={occBytes}");
        }

        static bool CheckYamlFloat(string yaml, string key, float minVal, out float val)
        {
            val = -1f;
            int idx = yaml.IndexOf(key, StringComparison.Ordinal);
            if (idx < 0) return false;
            int end = yaml.IndexOf('\n', idx);
            string s = yaml.Substring(idx + key.Length, (end > idx ? end : yaml.Length) - (idx + key.Length)).Trim();
            return float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out val) && val >= minVal;
        }

        static void ConfigureAct1Atmosphere(bool enable)
        {
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = enable;
            if (enable)
            {
                var uw = UnityEngine.Object.FindObjectOfType<UnderworldURPAtmosphereController>(true);
                if (uw != null) uw.ApplyCavernAtmosphere();
                NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideContactShadow = 0.62f;
                NineHeavenVolumetricAtmosphereFeature.OverrideCloudShadow = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideGodRay = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideCavernAir = 0.42f;
                NineHeavenVolumetricAtmosphereFeature.OverrideCavernAirColor = new Color(0.036f, 0.082f, 0.105f, 1f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.022f, 0.034f, 0.048f);
                RenderSettings.fogDensity = 0.014f;
            }
        }

        static Dictionary<string, WorldAnchor> CollectAnchors()
        {
            var d = new Dictionary<string, WorldAnchor>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true))
                if (a != null && !string.IsNullOrEmpty(a.anchorId)) d[a.anchorId] = a;
            return d;
        }

        static float MeasureHeight(GameObject go)
        {
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r.bounds.min.y < minY) minY = r.bounds.min.y;
                if (r.bounds.max.y > maxY) maxY = r.bounds.max.y;
            }
            return (minY < float.MaxValue * 0.5f && maxY > minY) ? (maxY - minY) : 0f;
        }

        static void SnapFeetToY(GameObject go, float groundY)
        {
            float minY = float.MaxValue;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (r.bounds.min.y < minY) minY = r.bounds.min.y;
            if (minY < float.MaxValue * 0.5f)
                go.transform.position += Vector3.up * (groundY - minY);
        }
    }
}
