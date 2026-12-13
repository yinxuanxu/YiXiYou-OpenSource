using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Realms;
using Zaomeng.Systems;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V36 Physical Atmosphere, 3D Volumetric Clouds, Drifting Cloud Shadows, Volumetric God Rays,
    /// Micro Contact Shadows (SSCS), 190m 4-Cascade Shadows & Baked Box-Projected HDR Reflection Probes
    /// across all 3 playable Acts (Underworld, NineHeaven T1-T2, NineHeaven T3-T9).
    /// </summary>
    public static class V36_UpgradePhysicalAtmosphereAndLighting
    {
        const string SceneAct1 = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string SceneAct2 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        const string SceneAct3 = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";
        const string RendererAssetPath = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/URP/NineHeaven_URP_Renderer.asset";
        const string ProbeDir = "Assets/_Game/Models/Realms/V36_BakedProbes";
        const string BossPrefabPath = "Assets/_Game/Resources/UnderworldBoss/UW_Boss_SoulWarden_URP.prefab";
        const string BossModels = "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss/Models";
        const string AuditDir = @"./_local_artifacts";

        [MenuItem("Zaomeng/V36/Apply Physical Sky, Volumetric Clouds, God Rays & Baked Reflection Probes")]
        public static void RunBatchUpgradeAndAudit()
        {
            Directory.CreateDirectory(AuditDir);
            Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), ProbeDir));
            var log = new StringBuilder();
            log.AppendLine("=== V36 Physical Sky, Volumetric Clouds, God Rays, Contact Shadows & Baked Reflection Probes ===");

            try
            {
                VerifyShadersClean(log);
                UpgradeRendererFeatureSettings(log);
                UpgradeAllSkyAndWetFloorMaterials(log);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                UpgradeAndCaptureAct1(log);
                UpgradeAndCaptureAct2(log);
                UpgradeAndCaptureAct3(log);

                AssetDatabase.SaveAssets();
                log.AppendLine("V36_COMPLETE=PASS");
            }
            catch (Exception ex)
            {
                log.AppendLine($"V36_ERROR: {ex}");
                Debug.LogError(ex);
                File.WriteAllText(Path.Combine(AuditDir, "v36_report.txt"), log.ToString());
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            File.WriteAllText(Path.Combine(AuditDir, "v36_report.txt"), log.ToString());
            Debug.Log(log.ToString());
        }

        static void VerifyShadersClean(StringBuilder log)
        {
            string[] shaders =
            {
                "Zaomeng/NineHeaven/PanoramaSky_URP",
                "Zaomeng/NineHeaven/SoftCloudSea_URP",
                "Hidden/Zaomeng/NineHeaven/URPAtmosphere",
                "Zaomeng/NineHeaven/RealistPBR_URP"
            };
            bool anyErr = false;
            log.AppendLine("[0] Shader Compile Verification:");
            foreach (var sn in shaders)
            {
                var sh = Shader.Find(sn);
                if (sh == null) { log.AppendLine($"  [ERROR] Missing shader: {sn}"); anyErr = true; continue; }
                bool hasErr = ShaderUtil.ShaderHasError(sh);
                var msgs = ShaderUtil.GetShaderMessages(sh);
                log.AppendLine($"  Shader '{sn}': hasError={hasErr}, messages={msgs.Length}");
                foreach (var m in msgs)
                    log.AppendLine($"    [{m.severity}] L{m.line}: {m.message}");
                if (hasErr) anyErr = true;
            }
            if (anyErr) throw new Exception("One or more V36 shaders failed to compile! See v36_report.txt.");
        }

        static void UpgradeRendererFeatureSettings(StringBuilder log)
        {
            var objs = AssetDatabase.LoadAllAssetsAtPath(RendererAssetPath);
            int updated = 0;
            foreach (var o in objs)
            {
                if (o is NineHeavenVolumetricAtmosphereFeature feat)
                {
                    feat.settings.contactShadowStrength = 0.68f;
                    feat.settings.cloudShadowStrength = 0.40f;
                    feat.settings.godRayStrength = 0.62f;
                    feat.settings.sunScatterStrength = 0.82f;
                    feat.settings.aerialMax = 0.50f;
                    feat.settings.heightFogMax = 0.58f;
                    EditorUtility.SetDirty(feat);
                    updated++;
                }
            }
            log.AppendLine($"[1] Updated NineHeavenVolumetricAtmosphereFeature settings in renderer asset (count={updated})");
        }

        static void ConfigureSkyMat(
            string path, StringBuilder log,
            Color zenith, Color midSky, Color horizon, Color lowerMist, Color sunDisc,
            float sunSize, float coverage, float density, Color cloudLit, Color cloudDark,
            float speed, float scale, float exposure, float physBlend = 0.94f, float volBlend = 0.95f, float panoBlend = 0.05f)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { log.AppendLine($"  [Skip] Sky mat not found: {path}"); return; }

            var sh = Shader.Find("Zaomeng/NineHeaven/PanoramaSky_URP");
            if (sh != null && mat.shader != sh) mat.shader = sh;

            mat.SetColor("_Tint", Color.white);
            mat.SetColor("_HorizonColor", horizon);
            mat.SetColor("_LowerMistColor", lowerMist);
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_DuskGlowStrength", 0.0f); // Pure physical Rayleigh/Mie + 3D volumetric cloud path!

            mat.SetFloat("_PhysAtmosBlend", physBlend);
            mat.SetColor("_ZenithColor", zenith);
            mat.SetColor("_MidSkyColor", midSky);
            mat.SetColor("_SunDiscColor", sunDisc);
            mat.SetFloat("_SunDiscSize", sunSize);
            mat.SetFloat("_VolCloudBlend", volBlend);
            mat.SetFloat("_CloudCoverage", coverage);
            mat.SetFloat("_CloudDensity", density);
            mat.SetColor("_CloudLitColor", cloudLit);
            mat.SetColor("_CloudDarkColor", cloudDark);
            mat.SetFloat("_CloudSpeed", speed);
            mat.SetFloat("_CloudScale", scale);
            mat.SetFloat("_PanoramaBlend", panoBlend);

            EditorUtility.SetDirty(mat);
            log.AppendLine($"  Tuned Physical Volumetric Sky: {Path.GetFileName(path)} (cov={coverage:F2}, dens={density:F2})");
        }

        static void UpgradeAllSkyAndWetFloorMaterials(StringBuilder log)
        {
            log.AppendLine("[2] Configuring Per-Tier Physical Rayleigh/Mie + 3D Volumetric Cloud Skyboxes & Wet Reflectors:");
            const string v6Mats = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/Materials";
            const string t39Mats = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/Materials";

            // Act 2 T1/T2: Crisp High-Altitude Kunlun Alpine Sky + Sunlit Cumulus Rifts
            ConfigureSkyMat(v6Mats + "/M_V6_MountainSky.mat", log,
                zenith:    new Color(0.13f, 0.34f, 0.68f),
                midSky:    new Color(0.42f, 0.64f, 0.86f),
                horizon:   new Color(0.84f, 0.89f, 0.94f),
                lowerMist: new Color(0.72f, 0.80f, 0.88f),
                sunDisc:   new Color(1.30f, 1.16f, 0.94f),
                sunSize: 0.018f, coverage: 0.52f, density: 1.28f,
                cloudLit:  new Color(1.08f, 1.04f, 0.98f),
                cloudDark: new Color(0.32f, 0.42f, 0.58f),
                speed: 0.018f, scale: 1.0f, exposure: 1.04f);

            // Act 3 T3: Radiant Sunlit Jianmu Jade-Sky Cumulus
            ConfigureSkyMat(t39Mats + "/M_V18_Sky_T3Jade.mat", log,
                zenith:    new Color(0.11f, 0.36f, 0.72f),
                midSky:    new Color(0.42f, 0.68f, 0.88f),
                horizon:   new Color(0.86f, 0.92f, 0.92f),
                lowerMist: new Color(0.74f, 0.84f, 0.86f),
                sunDisc:   new Color(1.32f, 1.18f, 0.94f),
                sunSize: 0.019f, coverage: 0.44f, density: 1.16f,
                cloudLit:  new Color(1.10f, 1.07f, 0.99f),
                cloudDark: new Color(0.35f, 0.48f, 0.62f),
                speed: 0.016f, scale: 1.0f, exposure: 1.06f);

            // Act 3 T4: Volcanic Smoky Ember Sky + Heavy Ash-Lit Cumulus
            ConfigureSkyMat(t39Mats + "/M_V18_Sky_T4Volcanic.mat", log,
                zenith:    new Color(0.16f, 0.14f, 0.22f),
                midSky:    new Color(0.48f, 0.27f, 0.25f),
                horizon:   new Color(0.92f, 0.48f, 0.30f),
                lowerMist: new Color(0.50f, 0.32f, 0.28f),
                sunDisc:   new Color(1.38f, 0.84f, 0.48f),
                sunSize: 0.025f, coverage: 0.64f, density: 1.68f,
                cloudLit:  new Color(1.06f, 0.64f, 0.44f),
                cloudDark: new Color(0.17f, 0.14f, 0.20f),
                speed: 0.024f, scale: 0.95f, exposure: 1.02f);

            // Act 3 T5: Crystal Himalayan Cobalt Alpine Sky + Snow-Crisp Cumulus
            ConfigureSkyMat(t39Mats + "/M_V18_Sky_T5Frost.mat", log,
                zenith:    new Color(0.11f, 0.30f, 0.66f),
                midSky:    new Color(0.42f, 0.64f, 0.90f),
                horizon:   new Color(0.86f, 0.91f, 0.97f),
                lowerMist: new Color(0.74f, 0.82f, 0.92f),
                sunDisc:   new Color(1.26f, 1.22f, 1.14f),
                sunSize: 0.017f, coverage: 0.48f, density: 1.24f,
                cloudLit:  new Color(1.08f, 1.09f, 1.12f),
                cloudDark: new Color(0.34f, 0.46f, 0.66f),
                speed: 0.020f, scale: 1.05f, exposure: 1.02f);

            // Act 3 T6: Brooding Indigo Storm Front & Towering Anvil Thunderheads
            ConfigureSkyMat(t39Mats + "/M_V18_Sky_T6Storm.mat", log,
                zenith:    new Color(0.08f, 0.12f, 0.23f),
                midSky:    new Color(0.24f, 0.31f, 0.44f),
                horizon:   new Color(0.50f, 0.56f, 0.66f),
                lowerMist: new Color(0.36f, 0.42f, 0.52f),
                sunDisc:   new Color(0.96f, 1.04f, 1.18f),
                sunSize: 0.015f, coverage: 0.74f, density: 1.88f,
                cloudLit:  new Color(0.72f, 0.78f, 0.88f),
                cloudDark: new Color(0.14f, 0.18f, 0.28f),
                speed: 0.032f, scale: 0.92f, exposure: 0.98f);

            // Act 3 T7: Celestial Rose-Gold Dawn + Soft Peach-Lit Cumulus
            ConfigureSkyMat(t39Mats + "/M_V32_Sky_T7_CelestialDawn.mat", log,
                zenith:    new Color(0.15f, 0.32f, 0.64f),
                midSky:    new Color(0.60f, 0.58f, 0.72f),
                horizon:   new Color(0.98f, 0.80f, 0.64f),
                lowerMist: new Color(0.84f, 0.78f, 0.76f),
                sunDisc:   new Color(1.36f, 1.08f, 0.80f),
                sunSize: 0.021f, coverage: 0.46f, density: 1.18f,
                cloudLit:  new Color(1.12f, 0.98f, 0.86f),
                cloudDark: new Color(0.38f, 0.42f, 0.58f),
                speed: 0.015f, scale: 1.05f, exposure: 1.02f);

            // Act 3 T8: Radiant Golden-Hour Sunset Gallery
            ConfigureSkyMat(t39Mats + "/M_V32_Sky_T8_SunsetGallery.mat", log,
                zenith:    new Color(0.12f, 0.27f, 0.58f),
                midSky:    new Color(0.56f, 0.50f, 0.62f),
                horizon:   new Color(0.98f, 0.72f, 0.48f),
                lowerMist: new Color(0.80f, 0.68f, 0.62f),
                sunDisc:   new Color(1.40f, 1.02f, 0.66f),
                sunSize: 0.023f, coverage: 0.50f, density: 1.32f,
                cloudLit:  new Color(1.14f, 0.90f, 0.70f),
                cloudDark: new Color(0.32f, 0.34f, 0.52f),
                speed: 0.017f, scale: 1.0f, exposure: 1.02f);

            // Act 3 T9: Epic Molten-Gold Imperial Twilight Finale (both T9 sky mats!)
            string[] t9Skies = { t39Mats + "/M_V32_Sky_T9_ImperialDuskFinale.mat", t39Mats + "/M_V18_Sky_T9Sunset.mat" };
            foreach (var sPath in t9Skies)
            {
                ConfigureSkyMat(sPath, log,
                    zenith:    new Color(0.10f, 0.18f, 0.42f),
                    midSky:    new Color(0.58f, 0.37f, 0.44f),
                    horizon:   new Color(1.04f, 0.66f, 0.34f),
                    lowerMist: new Color(0.74f, 0.56f, 0.46f),
                    sunDisc:   new Color(1.52f, 1.02f, 0.54f),
                    sunSize: 0.026f, coverage: 0.52f, density: 1.38f,
                    cloudLit:  new Color(1.18f, 0.84f, 0.54f),
                    cloudDark: new Color(0.24f, 0.24f, 0.40f),
                    speed: 0.016f, scale: 1.0f, exposure: 1.02f);
            }

            // Fix T9 & T8 wet floor puddle sky reflection tints (eliminate cold T1 baby-blue stickers!)
            void TuneWetFloor(string mPath, Color reflTint, float puddleStr)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(mPath);
                if (m == null) return;
                m.SetColor("_SkyReflTint", reflTint);
                if (puddleStr >= 0f) m.SetFloat("_PuddleStrength", puddleStr);
                EditorUtility.SetDirty(m);
                log.AppendLine($"  Tuned Wet Floor Reflector: {Path.GetFileName(mPath)} tint={reflTint}");
            }
            TuneWetFloor(t39Mats + "/M_V18_T9_SummitFloor.mat", new Color(1.00f, 0.84f, 0.64f, 1f), 1.08f);
            TuneWetFloor(t39Mats + "/M_V18_T8_WetCauseway.mat", new Color(0.98f, 0.84f, 0.72f, 1f), -1f);
            TuneWetFloor(t39Mats + "/M_V18_T6_WetFloor.mat",    new Color(0.68f, 0.76f, 0.88f, 1f), -1f);
        }

        static ReflectionProbe CreateAndBakeProbe(
            Transform parent, string name, Vector3 worldPos, Vector3 boxSize,
            int resolution, string exrFileName, StringBuilder log, float intensity = 1.10f, float farClip = 520f, bool isSubterranean = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var rp = go.AddComponent<ReflectionProbe>();
            rp.mode = ReflectionProbeMode.Baked;
            rp.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            rp.clearFlags = isSubterranean ? ReflectionProbeClearFlags.SolidColor : ReflectionProbeClearFlags.Skybox;
            rp.backgroundColor = new Color(0.032f, 0.046f, 0.062f, 1f);
            rp.boxProjection = true;
            rp.size = boxSize;
            rp.resolution = resolution;
            rp.hdr = true;
            rp.intensity = intensity;
            rp.blendDistance = 8.0f;
            rp.nearClipPlane = 0.25f;
            rp.farClipPlane = farClip;
            rp.importance = 50; // Cleanly wins over any legacy lower-priority probes!
            rp.cullingMask = ~0;

            string assetPath = $"{ProbeDir}/{exrFileName}";
            bool ok = Lightmapping.BakeReflectionProbe(rp, assetPath);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var tex = AssetDatabase.LoadAssetAtPath<Texture>(assetPath);
            // CRITICAL: Switch to ReflectionProbeMode.Custom + customBakedTexture so Unity ALWAYS serializes & binds the baked HDR cubemap in Editor AND Standalone EXE!
            rp.mode = ReflectionProbeMode.Custom;
            if (tex != null) rp.customBakedTexture = tex;
            EditorUtility.SetDirty(rp);
            log.AppendLine($"    Baked & Bound Custom HDR Probe '{name}' @ {worldPos:F1} (res={resolution}, ok={ok}, bound={rp.customBakedTexture != null})");
            return rp;
        }

        static void AddLightProbeCluster(Transform parent, string name, Vector3[] centers, float radiusXZ, float heightY)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = Vector3.zero;
            var lpg = go.AddComponent<LightProbeGroup>();
            var pts = new List<Vector3>();
            foreach (var c in centers)
            {
                for (int ix = -1; ix <= 1; ix++)
                for (int iz = -1; iz <= 1; iz++)
                {
                    pts.Add(c + new Vector3(ix * radiusXZ, 0.8f, iz * radiusXZ));
                    pts.Add(c + new Vector3(ix * radiusXZ, heightY, iz * radiusXZ));
                }
            }
            lpg.probePositions = pts.ToArray();
        }

        static void UpgradeAndCaptureAct1(StringBuilder log)
        {
            log.AppendLine("[3] Act 1 Underworld: Baking Local HDR Cavern Reflection Probes & Auditing Physical Depth/Contact Shadows");
            var scene = EditorSceneManager.OpenScene(SceneAct1, OpenSceneMode.Single);
            var oldRig = GameObject.Find("V36_PhysicalLightRig_Act1");
            if (oldRig != null) UnityEngine.Object.DestroyImmediate(oldRig);

            ConfigureAct1Atmosphere(true);

            var rig = new GameObject("V36_PhysicalLightRig_Act1");
            SceneManager.MoveGameObjectToScene(rig, scene);

            CreateAndBakeProbe(rig.transform, "V36_Probe_A1_WheelHallNaihe", new Vector3(-10.0f, -72.0f, -182.0f), new Vector3(48f, 24f, 58f), 256, "V36_A1_WheelHall.exr", log, 1.20f, 180f, true);
            CreateAndBakeProbe(rig.transform, "V36_Probe_A1_S3_KarmaMirror", new Vector3(3.0f, -31.5f, -117.0f), new Vector3(36f, 22f, 36f), 256, "V36_A1_KarmaMirror.exr", log, 1.30f, 180f, true);
            CreateAndBakeProbe(rig.transform, "V36_Probe_A1_S4_BossArena",   new Vector3(-16.6f, -9.8f, -96.5f),  new Vector3(36f, 22f, 32f), 256, "V36_A1_BossArena.exr",   log, 1.25f, 180f, true);

            AddLightProbeCluster(rig.transform, "V36_LightProbes_Act1", new[]
            {
                new Vector3(-10.0f, -74.0f, -182.0f),
                new Vector3(3.0f, -33.5f, -117.0f),
                new Vector3(-16.6f, -12.0f, -96.5f)
            }, 6.0f, 4.2f);

            EditorSceneManager.SaveScene(scene);

            // Capture Act 1 verification shots with temp Boss stand-in (destroyed cleanly after capture!)
            var tempRoot = new GameObject("V36_TempAct1Audit");
            SceneManager.MoveGameObjectToScene(tempRoot, scene);
            var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefabPath);
            if (bossPrefab != null)
            {
                var bossGo = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
                bossGo.transform.SetParent(tempRoot.transform, false);
                bossGo.transform.position = new Vector3(-16.6f, -11.88f, -96.5f);
                bossGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                SnapFeetToY(bossGo, -11.87f);
                foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(BossModels + "/UW_Boss_SoulWarden.fbx"))
                    if (obj is AnimationClip ac && ac.name.Contains("Idle_Menacing")) { ac.SampleAnimation(bossGo, 0.1f); break; }
            }
            var fillGo = new GameObject("TempKey");
            fillGo.transform.SetParent(tempRoot.transform, false);
            fillGo.transform.position = new Vector3(-11.8f, -7.8f, -94.0f);
            var fl = fillGo.AddComponent<Light>();
            fl.type = LightType.Point; fl.color = new Color(0.86f, 0.90f, 0.96f); fl.intensity = 15f; fl.range = 19f;

            var cam = CreateAuditCamera(tempRoot.transform, new Color(0.032f, 0.046f, 0.062f), 56f, out var rt);
            Shoot(cam, rt, "V36_A1_01_WheelHall.png",  new Vector3(-10.0f, -71.8f, -203.0f), new Vector3(-10.0f, -73.8f, -174.0f));
            Shoot(cam, rt, "V36_A1_02_KarmaMirror.png", new Vector3(-4.5f,  -31.0f, -121.0f), new Vector3( 6.5f,  -32.5f, -116.5f));
            Shoot(cam, rt, "V36_A1_03_BossArena.png",   new Vector3(-8.2f,  -8.4f,  -99.8f),  new Vector3(-16.8f, -10.4f, -96.5f));
            Shoot(cam, rt, "V36_A1_04_BossCloseUp.png", new Vector3(-12.8f, -9.8f,  -94.2f),  new Vector3(-16.6f, -10.1f, -96.5f));

            CleanupAuditCamera(cam, rt, tempRoot);
            ConfigureAct1Atmosphere(false);
        }

        static void UpgradeAndCaptureAct2(StringBuilder log)
        {
            log.AppendLine("[4] Act 2 NineHeaven (T1-T2): Baking Alpine HDR Reflection Probes + Capturing Volumetric Sky, Cloud Shadows & 190m Shadows");
            var scene = EditorSceneManager.OpenScene(SceneAct2, OpenSceneMode.Single);
            var oldRig = GameObject.Find("V36_PhysicalLightRig_Act2");
            if (oldRig != null) UnityEngine.Object.DestroyImmediate(oldRig);

            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
            DynamicGI.UpdateEnvironment();

            var byId = CollectAnchors();
            var rig = new GameObject("V36_PhysicalLightRig_Act2");
            SceneManager.MoveGameObjectToScene(rig, scene);

            var probeCenters = new List<Vector3>();
            void BakeAtAnchor(string anchorId, string probeName, string exrName)
            {
                if (!byId.TryGetValue(anchorId, out var a)) return;
                Vector3 p = a.transform.position + Vector3.up * 3.0f;
                CreateAndBakeProbe(rig.transform, probeName, p, new Vector3(72f, 38f, 72f), 256, exrName, log, 1.05f, 520f);
                probeCenters.Add(a.transform.position);
            }

            BakeAtAnchor("T1_A04_FirstSkyGate",    "V36_Probe_A2_T1_FirstSkyGate",  "V36_A2_T1_SkyGate.exr");
            BakeAtAnchor("T1_A03_WangyunPavilion", "V36_Probe_A2_T1_Wangyun",       "V36_A2_T1_Wangyun.exr");
            BakeAtAnchor("T2_A02_BridgeHead",      "V36_Probe_A2_T2_KarstBridge",   "V36_A2_T2_Bridge.exr");
            BakeAtAnchor("T2_A06_CliffGate",       "V36_Probe_A2_T2_GrandCliffGate","V36_A2_T2_CliffGate.exr");

            if (probeCenters.Count > 0)
                AddLightProbeCluster(rig.transform, "V36_LightProbes_Act2", probeCenters.ToArray(), 7.5f, 5.0f);

            EditorSceneManager.SaveScene(scene);

            // Capture 4 key Act 2 views (same framing as V35 + angled sky/sun showcase!)
            var tempRoot = new GameObject("V36_TempAct2Audit");
            SceneManager.MoveGameObjectToScene(tempRoot, scene);
            var cam = CreateAuditCamera(tempRoot.transform, new Color(0.56f, 0.66f, 0.74f), 56f, out var rt);
            cam.clearFlags = CameraClearFlags.Skybox;

            void ShootAt(string fn, string anchorId, Vector3 eyeOff, Vector3 lookOff)
            {
                if (!byId.TryGetValue(anchorId, out var a)) return;
                Vector3 p = a.transform.position;
                Shoot(cam, rt, fn, p + eyeOff, p + lookOff);
            }
            ShootAt("V36_A2_01_T1_FirstSkyGate.png",    "T1_A04_FirstSkyGate",    new Vector3(-9f, 5.5f, -12f), new Vector3(0f, 4.5f, 2f));
            ShootAt("V36_A2_02_T1_WangyunSkyVista.png", "T1_A03_WangyunPavilion", new Vector3(11f, 5.0f, -10f), new Vector3(-2f, 5.0f, 4f));
            ShootAt("V36_A2_03_T2_GrandRopeBridge.png", "T2_A02_BridgeHead",      new Vector3(-8f, 6.0f, -11f), new Vector3(6f, 3.0f, 14f));
            ShootAt("V36_A2_04_T2_CliffGate.png",       "T2_A06_CliffGate",       new Vector3(-9f, 5.5f, -11f), new Vector3(0f, 3.8f, 2f));

            CleanupAuditCamera(cam, rt, tempRoot);
        }

        static void UpgradeAndCaptureAct3(StringBuilder log)
        {
            log.AppendLine("[5] Act 3 NineHeaven (T3-T9): Baking Per-Tier HDR Box-Projected Reflection Probes (512px on T9 Puddle Courtyard!)");
            var scene = EditorSceneManager.OpenScene(SceneAct3, OpenSceneMode.Single);
            var ctrl = UnityEngine.Object.FindObjectOfType<NineHeavenURPRealmController>(true);
            var byId = CollectAnchors();

            if (ctrl != null && ctrl.profiles != null)
            {
                // Ensure every tier root is temporarily clean of prior V36 probes before baking
                foreach (var prof in ctrl.profiles)
                {
                    if (prof?.tierRoot == null) continue;
                    var oldChild = prof.tierRoot.transform.Find("V36_PhysicalLightRig_" + prof.tierId);
                    if (oldChild != null) UnityEngine.Object.DestroyImmediate(oldChild.gameObject);
                }

                // Preferred landmark anchor per tier index (0=T3 .. 6=T9)
                string[][] tierAnchors =
                {
                    new[] { "Z3_A02_ElderShrine", "T3_A01_GateEntry" },
                    new[] { "T4_A02_BeaconPlaza", "T4_A01_VolcanicEntry", "Z4_A01_Entry" },
                    new[] { "T5_A02_ShelterPavilion", "T5_A01_SnowEntry" },
                    new[] { "T6_A02_ThunderAltar", "T6_A01_MarshEntry" },
                    new[] { "Z7_A02_MoonScreen", "T7_A01_JadeEntry" },
                    new[] { "T8_A02_OctagonHub", "T8_A01_GalleryEntry" },
                    new[] { "T9_A04_BossArena", "T9_A03_TwinQueArena" }
                };

                for (int i = 0; i < ctrl.profiles.Length; i++)
                {
                    var prof = ctrl.profiles[i];
                    if (prof == null || prof.tierRoot == null) continue;

                    // Activate ONLY this tier + apply its real sky, sun, ambient SH BEFORE baking its HDR probe!
                    for (int j = 0; j < ctrl.profiles.Length; j++)
                        if (ctrl.profiles[j]?.tierRoot != null)
                            ctrl.profiles[j].tierRoot.SetActive(j == i);

                    ctrl.ApplyProfileImmediate(i);
                    DynamicGI.UpdateEnvironment();

                    Vector3 probePos = prof.tierRoot.transform.position + Vector3.up * 3.2f;
                    if (i < tierAnchors.Length)
                    {
                        foreach (var aid in tierAnchors[i])
                        {
                            if (byId.TryGetValue(aid, out var wa))
                            {
                                probePos = wa.transform.position + Vector3.up * (i == 6 ? 2.6f : 3.2f);
                                break;
                            }
                        }
                    }

                    var rig = new GameObject("V36_PhysicalLightRig_" + prof.tierId);
                    rig.transform.SetParent(prof.tierRoot.transform, false);

                    int res = (i == 6) ? 512 : 256; // 512px crystal-sharp HDR reflection probe on T9 Puddle Boss Arena!
                    Vector3 box = (i == 6) ? new Vector3(130f, 48f, 130f) : new Vector3(92f, 42f, 92f);
                    CreateAndBakeProbe(rig.transform, $"V36_Probe_A3_{prof.tierId}", probePos, box, res, $"V36_A3_{prof.tierId}.exr", log, (i == 6 ? 1.25f : 1.10f), 600f, false);
                    AddLightProbeCluster(rig.transform, $"V36_LightProbes_{prof.tierId}", new[] { probePos - Vector3.up * 2.4f }, 8.0f, 5.0f);
                }

                // Restore all tier roots active for editor capture (then rest on T3 profile at save)
                for (int j = 0; j < ctrl.profiles.Length; j++)
                    if (ctrl.profiles[j]?.tierRoot != null)
                        ctrl.profiles[j].tierRoot.SetActive(true);
            }

            // Capture 6 iconic Act 3 shots proving Physical Sky, Volumetric Clouds, God Rays, Bounce GI & T9 Mirror Puddles!
            var tempRoot = new GameObject("V36_TempAct3Audit");
            SceneManager.MoveGameObjectToScene(tempRoot, scene);
            var cam = CreateAuditCamera(tempRoot.transform, new Color(0.52f, 0.64f, 0.76f), 56f, out var rt);
            cam.clearFlags = CameraClearFlags.Skybox;

            void ShootTier(string fn, int idx, string anchorId, Vector3 eyeOff, Vector3 lookOff)
            {
                if (ctrl != null && ctrl.profiles != null && idx >= 0 && idx < ctrl.profiles.Length)
                {
                    for (int j = 0; j < ctrl.profiles.Length; j++)
                        if (ctrl.profiles[j]?.tierRoot != null)
                            ctrl.profiles[j].tierRoot.SetActive(j == idx);
                    ctrl.ApplyProfileImmediate(idx);
                }
                if (!byId.TryGetValue(anchorId, out var a)) return;
                Vector3 p = a.transform.position;
                Shoot(cam, rt, fn, p + eyeOff, p + lookOff);
            }

            ShootTier("V36_A3_01_T3_JianmuForest.png",   0, "Z3_A02_ElderShrine",     new Vector3(-11f, 5.5f, -12f), new Vector3(0f, 3.2f, 0f));
            ShootTier("V36_A3_02_T5_FrostSky.png",       2, "T5_A02_ShelterPavilion", new Vector3(-12f, 5.5f, -12f), new Vector3(0f, 4.5f, 0f));
            ShootTier("V36_A3_03_T7_MoonGateDawn.png",   4, "Z7_A02_MoonScreen",      new Vector3(-12f, 6.2f, -13f), new Vector3(0f, 4.0f, 2f));
            ShootTier("V36_A3_04_T7_MoonArchBounce.png", 4, "Z7_A02_MoonScreen",      new Vector3(-2.5f, 2.5f,  4.8f), new Vector3(-2.5f, 2.2f, -6.0f));

            // T9 Twin Que Boss Arena with temp 4.80m Julingshen & real HDR reflected sunset puddles!
            if (ctrl != null && ctrl.profiles != null)
            {
                int last = ctrl.profiles.Length - 1;
                for (int j = 0; j < ctrl.profiles.Length; j++)
                    if (ctrl.profiles[j]?.tierRoot != null)
                        ctrl.profiles[j].tierRoot.SetActive(j == last);
                ctrl.ApplyProfileImmediate(last);
            }
            if (byId.TryGetValue("T9_A04_BossArena", out var bossAnchor))
            {
                var jlPrefab = Resources.Load<GameObject>("NineHeavenV4/Characters/01_Julingshen");
                if (jlPrefab != null)
                {
                    var jl = UnityEngine.Object.Instantiate(jlPrefab, tempRoot.transform);
                    jl.transform.position = bossAnchor.transform.position;
                    jl.transform.rotation = bossAnchor.transform.rotation;
                    float curH = MeasureHeight(jl);
                    if (curH > 0.2f) jl.transform.localScale *= (4.80f / curH);
                    SnapFeetToY(jl, bossAnchor.transform.position.y);
                }
                Vector3 bp = bossAnchor.transform.position;
                Shoot(cam, rt, "V36_A3_05_T9_ImperialDuskPuddles.png", bp + new Vector3(-9.5f, 4.8f, -12.5f), bp + new Vector3(0f, 3.0f, 0f));
                Shoot(cam, rt, "V36_A3_06_T9_PuddleSkyClose.png",      bp + new Vector3(-5.8f, 2.4f, -9.8f),  bp + new Vector3(0.5f, 3.6f, 2.0f));
            }

            // Restore Act 3 cleanly resting on T3 entry tier & all tier roots active for editor workflow
            if (ctrl != null && ctrl.profiles != null && ctrl.profiles.Length > 0)
            {
                for (int j = 0; j < ctrl.profiles.Length; j++)
                    if (ctrl.profiles[j]?.tierRoot != null)
                        ctrl.profiles[j].tierRoot.SetActive(true);
                ctrl.ApplyProfileImmediate(0);
            }

            CleanupAuditCamera(cam, rt, tempRoot);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("  Act 3 probes baked, shots captured, and resting T3 state saved cleanly.");
        }

        static Dictionary<string, WorldAnchor> CollectAnchors()
        {
            var dict = new Dictionary<string, WorldAnchor>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in UnityEngine.Object.FindObjectsOfType<WorldAnchor>(true))
                if (a != null && !string.IsNullOrEmpty(a.anchorId))
                    dict[a.anchorId] = a;
            return dict;
        }

        static Camera CreateAuditCamera(Transform parent, Color bg, float fov, out RenderTexture rt)
        {
            var camGo = new GameObject("V36_AuditCam");
            camGo.transform.SetParent(parent, false);
            var cam = camGo.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.fieldOfView = fov;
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

        static void CleanupAuditCamera(Camera cam, RenderTexture rt, GameObject tempRoot)
        {
            if (cam) cam.targetTexture = null;
            if (rt) { rt.Release(); UnityEngine.Object.DestroyImmediate(rt); }
            if (tempRoot) UnityEngine.Object.DestroyImmediate(tempRoot);
        }

        static void ConfigureAct1Atmosphere(bool enable)
        {
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = enable;
            if (enable)
            {
                NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideContactShadow = 0.56f;
                NineHeavenVolumetricAtmosphereFeature.OverrideCloudShadow = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideGodRay = 0f;
                NineHeavenVolumetricAtmosphereFeature.OverrideCavernAir = 0.52f;
                NineHeavenVolumetricAtmosphereFeature.OverrideCavernAirColor = new Color(0.055f, 0.115f, 0.145f, 1f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.032f, 0.046f, 0.062f);
                RenderSettings.fogDensity = 0.014f;
            }
        }

        static void Shoot(Camera cam, RenderTexture rt, string fn, Vector3 eye, Vector3 target)
        {
            cam.transform.position = eye;
            cam.transform.LookAt(target);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(AuditDir, fn), tex.EncodeToPNG());
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(tex);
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
