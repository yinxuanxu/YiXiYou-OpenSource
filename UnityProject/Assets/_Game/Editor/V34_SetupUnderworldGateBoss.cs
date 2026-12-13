using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Realms;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// V34 Act 1 Ghost Gate Boss Complete Unity URP 14 Asset, Prefab, Animator, S4 Arena Extension & Visual Proof Builder.
    /// Strictly isolated in Assets/_Game/Editor/ & Models/Realms/Underworld_URP_Candidate/Boss/ & Resources/UnderworldBoss/.
    /// Zero edits to Session A/B/C/D/E files or AlwaysIncludedShaders!
    /// </summary>
    public static class V34_SetupUnderworldGateBoss
    {
        const string BossRoot = "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss";
        const string BossFbxPath = BossRoot + "/Models/UW_Boss_SoulWarden.fbx";
        const string TexDir = BossRoot + "/Textures";
        const string MatDir = BossRoot + "/Materials";
        const string AnimCtrlPath = BossRoot + "/UW_Boss_SoulWarden_Controller.controller";
        const string PrefabDir = "Assets/_Game/Resources/UnderworldBoss";
        const string PrefabPath = PrefabDir + "/UW_Boss_SoulWarden_URP.prefab";
        const string UnderworldScene = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string OutDir = @".\_experiments\colab\antigravity\v34_underworld_boss\unity_verify";

        [MenuItem("Tools/V34 Act1 Boss/0. Build S4 Boss Terrace Only + Compile Check")]
        public static void BuildTerraceOnly()
        {
            Directory.CreateDirectory(OutDir);
            var log = new StringBuilder();
            log.AppendLine("=== V34 Act 1 Boss Terrace Build & Compile Check ===");
            EnsureDir(MatDir);
            var scene = EditorSceneManager.OpenScene(UnderworldScene, OpenSceneMode.Single);
            BuildGhostGateBossTerrace(scene, log);
            EditorSceneManager.SaveScene(scene);

            // Capture empty terrace preview + clear corridor check (Flight 15 -> Terrace -> Ghost Gate)
            var tempRoot = new GameObject("V34_TempTerraceCam");
            SceneManager.MoveGameObjectToScene(tempRoot, scene);
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(tempRoot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.fieldOfView = 58f;
            cam.nearClipPlane = 0.12f; cam.farClipPlane = 240f;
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
            RenderSettings.fogDensity = 0.014f;

            void Shoot(string fn, Vector3 eye, Vector3 at)
            {
                cam.transform.position = eye;
                cam.transform.LookAt(at);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, fn), tex.EncodeToPNG());
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(tex);
            }

            Shoot("terrace_01_from_flight15.png", new Vector3(-6.2f, -8.5f, -99.8f), new Vector3(-17.0f, -11.5f, -96.5f));
            Shoot("terrace_02_west_to_gate.png",  new Vector3(-21.8f, -8.2f, -99.5f), new Vector3(-9.5f,  -11.2f, -95.0f));

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tempRoot);
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;

            File.WriteAllText(Path.Combine(OutDir, "v34_terrace_report.txt"), log.ToString(), Encoding.UTF8);
            Debug.Log(log.ToString());
        }

        [MenuItem("Tools/V34 Act1 Boss/1. Setup Boss Prefab + Widen S4 Arena + Verify")]
        public static void SetupAllAndVerify()
        {
            Directory.CreateDirectory(OutDir);
            var log = new StringBuilder();
            log.AppendLine("=== V34 Act 1 Underworld Gate Boss Setup & Verify ===");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Configure 4K Boss PBR textures & build URP 14 materials
            EnsureDir(MatDir);
            EnsureDir(PrefabDir);
            ConfigureBossTextures(log);
            var bodyMat = BuildBodyMaterial(log);
            var halberdMats = BuildHalberdMaterials(log);

            // 2. Configure FBX model & animation clip looping
            ConfigureBossFbx(log);

            // 3. Build 10-clip AnimatorController wired 1:1 to UnderworldGateBossAI
            var animCtrl = BuildBossAnimatorController(log);

            // 4. Assemble and save Resources/UnderworldBoss/UW_Boss_SoulWarden_URP.prefab
            var bossPrefab = BuildBossPrefab(bodyMat, halberdMats, animCtrl, log);

            // 5. Open Underworld_URP_Candidate.unity & seamlessly widen S4 Ghost Gate Boss Terrace
            var scene = EditorSceneManager.OpenScene(UnderworldScene, OpenSceneMode.Single);
            BuildGhostGateBossTerrace(scene, log);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine($"Saved widened S4 Boss Terrace into {UnderworldScene}");

            // 6. Render 4x MSAA 720p URP verification views (with temp Boss + V4 Wukong stand-in, then destroy temps!)
            CaptureArenaVerificationShots(scene, bossPrefab, log);

            File.WriteAllText(Path.Combine(OutDir, "v34_setup_report.txt"), log.ToString(), Encoding.UTF8);
            Debug.Log(log.ToString());
        }

        static void EnsureDir(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath)) return;
            string parent = Path.GetDirectoryName(assetPath).Replace("\\", "/");
            string leaf = Path.GetFileName(assetPath);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureDir(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        static void ConfigureBossTextures(StringBuilder log)
        {
            ConfigureTex(TexDir + "/UW_Boss_Albedo_4K.png", isNormal: false, sRGB: true, log);
            ConfigureTex(TexDir + "/UW_Boss_Normal_4K.png", isNormal: true, sRGB: false, log);
            ConfigureTex(TexDir + "/UW_Boss_MetallicSmoothness_4K.png", isNormal: false, sRGB: false, log);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        static void ConfigureTex(string path, bool isNormal, bool sRGB, StringBuilder log)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null)
            {
                log.AppendLine($"  [Warn] Missing texture: {path}");
                return;
            }
            ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = sRGB;
            ti.maxTextureSize = 4096;
            ti.mipmapEnabled = true;
            ti.anisoLevel = 8;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
            log.AppendLine($"  Configured 4K texture: {path} (normal={isNormal}, sRGB={sRGB})");
        }

        static Material BuildBodyMaterial(StringBuilder log)
        {
            string matPath = MatDir + "/UW_Boss_Armor_URP.mat";
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = sh;
            }

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/UW_Boss_Albedo_4K.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/UW_Boss_Normal_4K.png");
            var mg = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/UW_Boss_MetallicSmoothness_4K.png");

            mat.SetColor("_BaseColor", Color.white);
            if (albedo != null) mat.SetTexture("_BaseMap", albedo);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1.15f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mg != null)
            {
                mat.SetTexture("_MetallicGlossMap", mg);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Smoothness", 0.72f);
            }
            else
            {
                mat.SetFloat("_Metallic", 0.55f);
                mat.SetFloat("_Smoothness", 0.52f);
            }
            mat.SetFloat("_Cull", 0f); // Double-sided safety for cloak/robe edges
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.015f, 0.045f, 0.055f, 1f)); // Ultra-subtle cold-jade ambient lift in dark underworld
            EditorUtility.SetDirty(mat);
            log.AppendLine($"  Built URP 14 Boss armor material: {matPath}");
            return mat;
        }

        static Dictionary<string, Material> BuildHalberdMaterials(StringBuilder log)
        {
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material MakeMat(string name, Color baseCol, float metallic, float smooth, Color emission)
            {
                string p = MatDir + "/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
                else { m.shader = sh; }
                m.SetColor("_BaseColor", baseCol);
                m.SetFloat("_Metallic", metallic);
                m.SetFloat("_Smoothness", smooth);
                if (emission.maxColorComponent > 0.001f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emission);
                }
                EditorUtility.SetDirty(m);
                return m;
            }

            dict["DarkIron"] = MakeMat("UW_Halberd_DarkIron_URP", new Color(0.16f, 0.18f, 0.21f, 1f), 0.90f, 0.66f, Color.black);
            dict["VerdigrisBronze"] = MakeMat("UW_Halberd_VerdigrisBronze_URP", new Color(0.28f, 0.42f, 0.37f, 1f), 0.78f, 0.56f, new Color(0.02f, 0.06f, 0.055f));
            dict["LeatherWrap"] = MakeMat("UW_Halberd_LeatherWrap_URP", new Color(0.20f, 0.11f, 0.09f, 1f), 0.06f, 0.30f, Color.black);
            dict["SoulCore"] = MakeMat("UW_Halberd_SoulCore_URP", new Color(0.32f, 0.96f, 1.0f, 1f), 0.15f, 0.92f, new Color(0.45f, 2.35f, 2.60f));
            log.AppendLine($"  Built {dict.Count} URP 14 Nether Soul-Reaper Halberd materials.");
            return dict;
        }

        static void ConfigureBossFbx(StringBuilder log)
        {
            var mi = AssetImporter.GetAtPath(BossFbxPath) as ModelImporter;
            if (mi == null)
                throw new FileNotFoundException("Missing rigged Boss FBX: " + BossFbxPath);

            mi.animationType = ModelImporterAnimationType.Generic;
            mi.importAnimation = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.isReadable = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;

            var loops = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Idle_Menacing", "Walk_Stalk", "Run_Charge", "Stagger_Kneel"
            };

            var defaultClips = mi.defaultClipAnimations;
            if (defaultClips != null && defaultClips.Length > 0)
            {
                var configured = new ModelImporterClipAnimation[defaultClips.Length];
                for (int i = 0; i < defaultClips.Length; i++)
                {
                    var c = defaultClips[i];
                    // Strip armature prefix if Blender FBX prepended "UW_Boss_Armature|"
                    string cleanName = c.name;
                    int bar = cleanName.LastIndexOf('|');
                    if (bar >= 0 && bar + 1 < cleanName.Length)
                        cleanName = cleanName.Substring(bar + 1);
                    c.name = cleanName;
                    c.loopTime = loops.Contains(cleanName);
                    c.keepOriginalOrientation = true;
                    c.keepOriginalPositionY = true;
                    c.keepOriginalPositionXZ = true;
                    configured[i] = c;
                }
                mi.clipAnimations = configured;
                log.AppendLine($"  Configured {configured.Length} Boss FBX animation clips.");
            }
            mi.SaveAndReimport();
        }

        static AnimatorController BuildBossAnimatorController(StringBuilder log)
        {
            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(BossFbxPath))
            {
                if (obj is AnimationClip ac && !ac.name.StartsWith("__preview__"))
                {
                    string clean = ac.name;
                    int bar = clean.LastIndexOf('|');
                    if (bar >= 0 && bar + 1 < clean.Length) clean = clean.Substring(bar + 1);
                    clips[clean] = ac;
                }
            }
            log.AppendLine($"  Discovered {clips.Count} clips inside FBX: {string.Join(", ", clips.Keys)}");

            if (File.Exists(AnimCtrlPath))
                AssetDatabase.DeleteAsset(AnimCtrlPath);

            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimCtrlPath);
            ctrl.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("AttackId", AnimatorControllerParameterType.Int);
            ctrl.AddParameter("AttackTrigger", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("CastVortex", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Phase2Roar", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("StaggerKneelLoop", AnimatorControllerParameterType.Bool);

            var sm = ctrl.layers[0].stateMachine;

            AnimatorState AddState(string stateName, string clipName, float speed = 1f)
            {
                var st = sm.AddState(stateName);
                if (clips.TryGetValue(clipName, out var cl))
                    st.motion = cl;
                st.speed = speed;
                return st;
            }

            var stIdle = AddState("Idle_Menacing", "Idle_Menacing");
            var stWalk = AddState("Walk_Stalk", "Walk_Stalk");
            var stRun = AddState("Run_Charge", "Run_Charge");
            var stCleave = AddState("Attack_OverheadCleave", "Attack_OverheadCleave");
            var stSweep = AddState("Attack_ChainSweep", "Attack_ChainSweep");
            var stLunge = AddState("Attack_SoulLunge", "Attack_SoulLunge");
            var stVortex = AddState("Cast_SoulVortex", "Cast_SoulVortex");
            var stRoar = AddState("Phase2_Roar", "Phase2_Roar");
            var stKneel = AddState("Stagger_Kneel", "Stagger_Kneel");
            var stDeath = AddState("Death_Collapse", "Death_Collapse");

            sm.defaultState = stIdle;

            // Locomotion transitions
            var t1 = stIdle.AddTransition(stWalk); t1.hasExitTime = false; t1.duration = 0.18f; t1.AddCondition(AnimatorConditionMode.Greater, 0.15f, "MoveSpeed");
            var t2 = stWalk.AddTransition(stIdle); t2.hasExitTime = false; t2.duration = 0.18f; t2.AddCondition(AnimatorConditionMode.Less, 0.12f, "MoveSpeed");
            var t3 = stWalk.AddTransition(stRun);  t3.hasExitTime = false; t3.duration = 0.15f; t3.AddCondition(AnimatorConditionMode.Greater, 0.78f, "MoveSpeed");
            var t4 = stRun.AddTransition(stWalk);  t4.hasExitTime = false; t4.duration = 0.18f; t4.AddCondition(AnimatorConditionMode.Less, 0.72f, "MoveSpeed");

            // Combat attack triggers from AnyState -> return cleanly to Idle
            void AddAttackTransition(AnimatorState target, int id)
            {
                var tr = sm.AddAnyStateTransition(target);
                tr.hasExitTime = false;
                tr.duration = 0.12f;
                tr.canTransitionToSelf = false;
                tr.AddCondition(AnimatorConditionMode.If, 0f, "AttackTrigger");
                tr.AddCondition(AnimatorConditionMode.Equals, id, "AttackId");

                var ret = target.AddTransition(stIdle);
                ret.hasExitTime = true;
                ret.exitTime = 0.90f;
                ret.duration = 0.16f;
            }

            AddAttackTransition(stCleave, 1);
            AddAttackTransition(stSweep, 2);
            AddAttackTransition(stLunge, 3);

            var tVox = sm.AddAnyStateTransition(stVortex);
            tVox.hasExitTime = false; tVox.duration = 0.14f; tVox.canTransitionToSelf = false;
            tVox.AddCondition(AnimatorConditionMode.If, 0f, "CastVortex");
            var rVox = stVortex.AddTransition(stIdle); rVox.hasExitTime = true; rVox.exitTime = 0.92f; rVox.duration = 0.18f;

            var tRoar = sm.AddAnyStateTransition(stRoar);
            tRoar.hasExitTime = false; tRoar.duration = 0.12f; tRoar.canTransitionToSelf = false;
            tRoar.AddCondition(AnimatorConditionMode.If, 0f, "Phase2Roar");
            var rRoar = stRoar.AddTransition(stIdle); rRoar.hasExitTime = true; rRoar.exitTime = 0.90f; rRoar.duration = 0.18f;

            var tKneel = sm.AddAnyStateTransition(stKneel);
            tKneel.hasExitTime = false; tKneel.duration = 0.16f; tKneel.canTransitionToSelf = false;
            tKneel.AddCondition(AnimatorConditionMode.If, 0f, "StaggerKneelLoop");
            var rKneel = stKneel.AddTransition(stIdle);
            rKneel.hasExitTime = false; rKneel.duration = 0.22f;
            rKneel.AddCondition(AnimatorConditionMode.IfNot, 0f, "StaggerKneelLoop");

            var tDie = sm.AddAnyStateTransition(stDeath);
            tDie.hasExitTime = false; tDie.duration = 0.14f; tDie.canTransitionToSelf = false;
            tDie.AddCondition(AnimatorConditionMode.If, 0f, "Die");

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            log.AppendLine($"  Built AnimatorController: {AnimCtrlPath}");
            return ctrl;
        }

        static GameObject BuildBossPrefab(Material bodyMat, Dictionary<string, Material> halberdMats, AnimatorController animCtrl, StringBuilder log)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(BossFbxPath);
            if (fbx == null) throw new FileNotFoundException("Could not load Boss FBX prefab: " + BossFbxPath);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.name = "UW_Boss_SoulWarden_URP";

            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.IndexOf("Halberd", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var srcMats = r.sharedMaterials;
                    var outMats = new Material[srcMats.Length];
                    for (int i = 0; i < srcMats.Length; i++)
                    {
                        string mn = srcMats[i] != null ? srcMats[i].name : "";
                        if (mn.IndexOf("Bronze", StringComparison.OrdinalIgnoreCase) >= 0) outMats[i] = halberdMats["VerdigrisBronze"];
                        else if (mn.IndexOf("Leather", StringComparison.OrdinalIgnoreCase) >= 0) outMats[i] = halberdMats["LeatherWrap"];
                        else if (mn.IndexOf("Soul", StringComparison.OrdinalIgnoreCase) >= 0 || mn.IndexOf("Core", StringComparison.OrdinalIgnoreCase) >= 0) outMats[i] = halberdMats["SoulCore"];
                        else outMats[i] = halberdMats["DarkIron"];
                    }
                    r.sharedMaterials = outMats;
                }
                else
                {
                    var outMats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < outMats.Length; i++) outMats[i] = bodyMat;
                    r.sharedMaterials = outMats;
                }
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            var anim = inst.GetComponent<Animator>();
            if (anim == null) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = animCtrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Attach ghostly cyan weapon-core light to WeaponSocket_R (casts dramatic cyan glow from the Soul-Reaper Halberd onto armor without washing out his face!)
            Transform wepSocket = FindDeepChild(inst.transform, "WeaponSocket_R");
            if (wepSocket != null)
            {
                var coreGlow = new GameObject("UW_Boss_HalberdCoreGlow");
                coreGlow.transform.SetParent(wepSocket, false);
                coreGlow.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                var lt = coreGlow.AddComponent<Light>();
                lt.type = LightType.Point;
                lt.color = new Color(0.20f, 0.92f, 1.0f, 1f);
                lt.intensity = 4.2f;
                lt.range = 4.5f;
                lt.shadows = LightShadows.None;
            }

            var saved = PrefabUtility.SaveAsPrefabAsset(inst, PrefabPath);
            UnityEngine.Object.DestroyImmediate(inst);
            AssetDatabase.SaveAssets();
            log.AppendLine($"  Saved Boss URP 14 Prefab: {PrefabPath}");
            return saved;
        }

        static Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform c in parent)
            {
                if (c.name == name) return c;
                var r = FindDeepChild(c, name);
                if (r != null) return r;
            }
            return null;
        }

        static void BuildGhostGateBossTerrace(Scene scene, StringBuilder log)
        {
            // Clean previous build for 100% idempotency
            var old = GameObject.Find("V34_UW_GhostGate_BossTerrace");
            if (old != null) UnityEngine.Object.DestroyImmediate(old);

            // Sample matching basalt material directly from 折返石台16
            Material stoneMat = null;
            var landing16 = GameObject.Find("折返石台16");
            if (landing16 != null)
            {
                var lr = landing16.GetComponentInChildren<Renderer>();
                if (lr != null) stoneMat = lr.sharedMaterial;
            }
            if (stoneMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                stoneMat = new Material(sh);
                stoneMat.SetColor("_BaseColor", new Color(0.18f, 0.20f, 0.22f, 1f));
                stoneMat.SetFloat("_Smoothness", 0.28f);
                AssetDatabase.CreateAsset(stoneMat, MatDir + "/UW_BossTerrace_Basalt_URP.mat");
            }

            // Darker carved rim stone material for curbs & piers
            string curbMatPath = MatDir + "/UW_BossTerrace_Curb_URP.mat";
            var curbMat = AssetDatabase.LoadAssetAtPath<Material>(curbMatPath);
            if (curbMat == null)
            {
                curbMat = new Material(stoneMat);
                curbMat.SetColor("_BaseColor", new Color(0.58f, 0.62f, 0.66f, 1f));
                AssetDatabase.CreateAsset(curbMat, curbMatPath);
            }

            // Glowing spectral cyan brazier ember material
            string emberMatPath = MatDir + "/UW_BossTerrace_BrazierEmber_URP.mat";
            var emberMat = AssetDatabase.LoadAssetAtPath<Material>(emberMatPath);
            if (emberMat == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                emberMat = new Material(sh);
                emberMat.SetColor("_BaseColor", new Color(0.28f, 0.94f, 0.98f, 1f));
                emberMat.EnableKeyword("_EMISSION");
                emberMat.SetColor("_EmissionColor", new Color(0.55f, 2.5f, 2.8f, 1f));
                AssetDatabase.CreateAsset(emberMat, emberMatPath);
            }

            var root = new GameObject("V34_UW_GhostGate_BossTerrace");
            SceneManager.MoveGameObjectToScene(root, scene);

            GameObject MakeBox(string name, Vector3 pos, Vector3 scale, Material mat, bool addCol = true)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                go.transform.SetParent(root.transform, false);
                go.transform.position = pos;
                go.transform.localScale = scale;
                go.isStatic = true;
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                if (!addCol) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                return go;
            }

            // 1. Main Ceremonial Boss Deck seamlessly flush with 折返石台16 (y_top = -12.00)
            //    折返石台16 occupies x in [-12, -8], z in [-101, -92], y in [-13, -12].
            //    Extension covers x in [-23.0, -11.8], z in [-101.8, -91.2], y in [-13.2, -12.0] => total 15.0m x 10.6m courtyard!
            MakeBox("UW_BossDeck_MainSlab",     new Vector3(-17.4f, -12.60f, -96.5f), new Vector3(11.2f, 1.20f, 10.6f), stoneMat, addCol: true);
            MakeBox("UW_BossDeck_LowerPlinth",  new Vector3(-17.4f, -13.65f, -96.5f), new Vector3(10.6f, 0.95f, 10.0f), curbMat,  addCol: false);

            // 2. Carved Stone Parapet Curbs along -X, -Z, +Z outer chasm edges (keep player & Boss cleanly framed, never obstructing Flight 15/16 on +X!)
            MakeBox("UW_BossCurb_West",   new Vector3(-22.70f, -11.68f, -96.50f), new Vector3(0.55f, 0.64f, 10.6f), curbMat, addCol: true);
            MakeBox("UW_BossCurb_South",  new Vector3(-17.40f, -11.68f, -101.55f), new Vector3(10.8f, 0.64f, 0.50f), curbMat, addCol: true);
            MakeBox("UW_BossCurb_North",  new Vector3(-17.40f, -11.68f, -91.45f), new Vector3(10.8f, 0.64f, 0.50f), curbMat, addCol: true);

            // 3. Monumental Basalt Support Piers anchored deep into the abyss (zero floating!)
            MakeBox("UW_BossPier_SW", new Vector3(-21.4f, -23.0f, -100.2f), new Vector3(1.85f, 20.0f, 1.85f), curbMat, addCol: false);
            MakeBox("UW_BossPier_NW", new Vector3(-21.4f, -23.0f,  -92.8f), new Vector3(1.85f, 20.0f, 1.85f), curbMat, addCol: false);
            MakeBox("UW_BossPier_SM", new Vector3(-15.8f, -23.0f, -100.2f), new Vector3(1.65f, 20.0f, 1.65f), curbMat, addCol: false);
            MakeBox("UW_BossPier_NM", new Vector3(-15.8f, -23.0f,  -92.8f), new Vector3(1.65f, 20.0f, 1.65f), curbMat, addCol: false);

            // 4. Four Corner Ancient Underworld Stone-Iron Braziers (tapered stone pedestals + dark-iron bowl + smooth glowing cyan soul-flame core, zero boxy cubes!)
            string ironMatPath = MatDir + "/UW_Halberd_DarkIron_URP.mat";
            var ironMat = AssetDatabase.LoadAssetAtPath<Material>(ironMatPath) ?? curbMat;

            Vector3[] corners =
            {
                new Vector3(-22.4f, -12.0f, -101.2f),
                new Vector3(-22.4f, -12.0f,  -91.8f),
                new Vector3(-12.6f, -12.0f, -101.2f),
                new Vector3(-12.6f, -12.0f,  -91.8f),
            };
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 c = corners[i];
                MakeBox($"UW_BossPillar_{i}_Plinth", c + new Vector3(0f, 0.20f, 0f), new Vector3(1.06f, 0.40f, 1.06f), curbMat, addCol: true);
                MakeBox($"UW_BossPillar_{i}_Shaft",  c + new Vector3(0f, 1.05f, 0f), new Vector3(0.74f, 1.45f, 0.74f), stoneMat, addCol: true);
                MakeBox($"UW_BossPillar_{i}_Cap",    c + new Vector3(0f, 1.88f, 0f), new Vector3(0.98f, 0.22f, 0.98f), curbMat, addCol: false);

                // Dark-iron brazier cauldron bowl
                var bowl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                bowl.name = $"UW_BossPillar_{i}_Bowl";
                bowl.transform.SetParent(root.transform, false);
                bowl.transform.position = c + new Vector3(0f, 2.12f, 0f);
                bowl.transform.localScale = new Vector3(0.78f, 0.16f, 0.78f);
                bowl.isStatic = true;
                bowl.GetComponent<Renderer>().sharedMaterial = ironMat;
                UnityEngine.Object.DestroyImmediate(bowl.GetComponent<Collider>());

                // Smooth organic spirit-flame core nested inside the dark-iron bowl
                var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                flame.name = $"UW_BossPillar_{i}_SoulFlame";
                flame.transform.SetParent(root.transform, false);
                flame.transform.position = c + new Vector3(0f, 2.30f, 0f);
                flame.transform.localScale = new Vector3(0.38f, 0.56f, 0.38f);
                flame.isStatic = true;
                flame.GetComponent<Renderer>().sharedMaterial = emberMat;
                UnityEngine.Object.DestroyImmediate(flame.GetComponent<Collider>());

                if (i < 2) // 2 tasteful spectral rim point lights framing the Boss arena cleanly
                {
                    var ltGo = new GameObject($"UW_BossArenaLight_{i}");
                    ltGo.transform.SetParent(root.transform, false);
                    ltGo.transform.position = c + new Vector3(1.4f, 3.2f, 0f);
                    var lt = ltGo.AddComponent<Light>();
                    lt.type = LightType.Point;
                    lt.color = new Color(0.24f, 0.84f, 0.96f, 1f);
                    lt.intensity = 15.0f;
                    lt.range = 14.0f;
                    lt.shadows = LightShadows.None;
                }
            }

            // 5. Crisp Elevated Ceremonial Stone Dais Ring (zero Z-fighting seam with main basalt slab!)
            var dais = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            dais.name = "UW_BossCenterSealDais";
            dais.transform.SetParent(root.transform, false);
            dais.transform.position = new Vector3(-16.5f, -11.96f, -96.5f);
            dais.transform.localScale = new Vector3(6.2f, 0.045f, 6.2f);
            dais.isStatic = true;
            dais.GetComponent<Renderer>().sharedMaterial = curbMat;
            UnityEngine.Object.DestroyImmediate(dais.GetComponent<Collider>());

            log.AppendLine("  Built V34_UW_GhostGate_BossTerrace (15.0m x 10.6m flush basalt courtyard, 4 corner lanterns, 4 piers, zero overlap with Flights 15/16).");
        }

        static void CaptureArenaVerificationShots(Scene scene, GameObject bossPrefab, StringBuilder log)
        {
            var tempRoot = new GameObject("V34_TempVerifyPreviews");
            SceneManager.MoveGameObjectToScene(tempRoot, scene);

            // Spawn Boss at (-16.2, -12.0, -96.5) facing +X (toward Flight 15 & Ghost Gate)
            var bossGo = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
            bossGo.transform.SetParent(tempRoot.transform, false);
            bossGo.transform.position = new Vector3(-16.2f, -12.0f, -96.5f);
            bossGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            SnapFeetToY(bossGo, -12.0f);

            // Sample Idle_Menacing frame 1 so Boss holds its heroic combat halberd stance!
            var clips = AssetDatabase.LoadAllAssetsAtPath(BossFbxPath);
            AnimationClip idleClip = null;
            foreach (var obj in clips)
                if (obj is AnimationClip ac && ac.name.Contains("Idle_Menacing")) { idleClip = ac; break; }
            if (idleClip != null)
                idleClip.SampleAnimation(bossGo, 0.1f);

            // Spawn V4 Wukong stand-in at (-12.8, -12.0, -96.5) facing -X (facing the Boss!) for exact 1.80m vs 3.15m scale verification
            var wkPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/WukongV4/WukongV4_AAA.prefab")
                        ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/WukongV4_AAA.prefab")
                        ?? Resources.Load<GameObject>("WukongV4/WukongV4_AAA");
            if (wkPrefab == null)
            {
                // Fallback: clone existing scene Player visual root temporarily!
                var scenePlayer = GameObject.Find("Player");
                if (scenePlayer != null)
                {
                    var wkClone = UnityEngine.Object.Instantiate(scenePlayer, tempRoot.transform);
                    wkClone.name = "TempVerifyWukong";
                    wkClone.transform.position = new Vector3(-13.0f, -12.0f, -96.5f);
                    wkClone.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                    SnapFeetToY(wkClone, -12.0f);
                }
            }
            else
            {
                var wkGo = (GameObject)PrefabUtility.InstantiatePrefab(wkPrefab);
                wkGo.transform.SetParent(tempRoot.transform, false);
                wkGo.transform.position = new Vector3(-13.0f, -12.0f, -96.5f);
                wkGo.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
                SnapFeetToY(wkGo, -12.0f);
            }

            // Soft fill light for clear verification inspection (destroyed right after capture)
            var fillGo = new GameObject("TempVerifyKeyLight");
            fillGo.transform.SetParent(tempRoot.transform, false);
            fillGo.transform.position = new Vector3(-11.5f, -7.8f, -93.5f);
            var fl = fillGo.AddComponent<Light>();
            fl.type = LightType.Point;
            fl.color = new Color(0.84f, 0.88f, 0.96f, 1f);
            fl.intensity = 15f;
            fl.range = 18f;

            var camGo = new GameObject("V34_VerifyCam");
            camGo.transform.SetParent(tempRoot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.fieldOfView = 54f;
            cam.nearClipPlane = 0.12f; cam.farClipPlane = 240f;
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
            RenderSettings.fogDensity = 0.014f;

            void Shoot(string fn, Vector3 eye, Vector3 target)
            {
                cam.transform.position = eye;
                cam.transform.LookAt(target);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(OutDir, fn), tex.EncodeToPNG());
                RenderTexture.active = null;
                UnityEngine.Object.DestroyImmediate(tex);
            }

            Shoot("01_Arena_Wide_Approach.png",   new Vector3(-8.4f,  -8.9f, -99.8f), new Vector3(-16.2f, -10.3f, -96.5f));
            Shoot("02_Boss_Hero_CloseUp.png",     new Vector3(-12.6f, -9.9f, -94.2f), new Vector3(-16.2f, -10.1f, -96.5f));
            Shoot("03_Wukong_Vs_Boss_Scale.png",  new Vector3(-13.8f, -10.0f, -91.9f), new Vector3(-14.2f, -10.4f, -96.5f));
            Shoot("04_Arena_Back_To_GhostGate.png", new Vector3(-21.2f, -8.8f, -99.5f), new Vector3(-10.5f, -10.2f, -95.2f));

            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tempRoot);
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
            log.AppendLine($"  Captured 4 verification views in {OutDir}");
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
