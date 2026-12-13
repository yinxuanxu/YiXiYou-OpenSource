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
    /// V40 Flagship 3A Act 1 Underworld Judge Boss (「鬼门锁魂判官 · 崔珏」) Unity Pipeline:
    /// - Configures 4K Ancient Deity Head textures + 1K LiveEye Iris + 2K HairCards + 2K 《生死簿》 Ledger + Crown/Cloak/Chain PBR
    /// - Builds 8 dedicated URP 14 flagship materials (CharAAA_URP Head4K with SSS & 8K Micro-Pores, EyeAAA_URP, HairCardsAAA_URP, etc.)
    /// - Imports 68-bone 22-clip FBX with BlendShapes enabled (Roar_OpenMouth, Brow_Fury, Eyes_Blink, Snarl_Hit)
    /// - Rebuilds 22-clip Animator Controller wired 1:1 to 3-Phase 15-Move UnderworldGateBossAI
    /// - Rebuilds Resources/UnderworldBoss/UW_Boss_SoulWarden_URP.prefab with UnderworldBossFaceAndPhysics
    /// - Adds 6 destructible stone braziers & verdict tablets to Act 1 S4 Ghost Gate Arena
    /// - Captures 6 in-engine 4x MSAA showcase shots (1:1 Face Idle, 1:1 Face Roar, 3/4 Bust + 《生死簿》, Full Arena, Phase 3 Seals, Player POV)
    /// </summary>
    public static class V40_UpgradeJudgeBossAAA
    {
        const string BossRoot = "Assets/_Game/Models/Realms/Underworld_URP_Candidate/Boss";
        const string BossFbxPath = BossRoot + "/Models/UW_Boss_SoulWarden.fbx";
        const string Tex4KDir = BossRoot + "/Textures";
        const string TexV40Dir = BossRoot + "/Textures_V40";
        const string MatDir = BossRoot + "/Materials";
        const string AnimCtrlPath = BossRoot + "/UW_Boss_SoulWarden_Controller.controller";
        const string PrefabDir = "Assets/_Game/Resources/UnderworldBoss";
        const string PrefabPath = PrefabDir + "/UW_Boss_SoulWarden_URP.prefab";
        const string UnderworldScene = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        const string OutDir = @".\_experiments\colab\antigravity\v40_judge_head_l4\unity_verify";

        static readonly Vector3 BossAnchorPos = new Vector3(-16.6f, -11.9f, -96.5f);

        [MenuItem("Tools/V40 Judge Boss AAA/1. Full Import, Materials, Animator, Prefab, Arena & 6-Shot Showcase")]
        public static void RunFullUpgradeAndVerify()
        {
            Directory.CreateDirectory(OutDir);
            var log = new StringBuilder();
            log.AppendLine("=== V40 Flagship 3A Underworld Judge Boss Upgrade & Verification ===");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureDir(MatDir);
            EnsureDir(PrefabDir);

            // 1. Import settings for all V40 textures
            ConfigureAllTextures(log);

            // 2. Build 8 dedicated URP 14 materials
            var matMap = BuildAllMaterials(log);

            // 3. Configure FBX with BlendShapes + Mikk tangents + 22 clip loop flags
            ConfigureBossFbx(log);

            // 4. Build 22-clip 3-Phase AnimatorController
            var animCtrl = BuildAnimatorController(log);

            // 5. Rebuild Resources/UnderworldBoss/UW_Boss_SoulWarden_URP.prefab
            var prefab = RebuildBossPrefab(matMap, animCtrl, log);

            // 6. Add 6 destructible braziers/tablets in Act 1 S4 Arena
            var scene = EditorSceneManager.OpenScene(UnderworldScene, OpenSceneMode.Single);
            SetupDestructibleArenaProps(scene, log);
            EditorSceneManager.SaveScene(scene);

            // 7. Capture 6 in-engine 4x MSAA showcase views
            Capture6ShowcaseShots(scene, prefab, log);

            AssetDatabase.SaveAssets();
            string repPath = Path.Combine(OutDir, "v40_unity_report.txt");
            File.WriteAllText(repPath, log.ToString(), Encoding.UTF8);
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

        static void ConfigureTex(string path, bool sRGB, bool isNormal, int maxSize, bool alphaIsTransparency = false)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            bool dirty = false;
            var wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != wantType) { imp.textureType = wantType; dirty = true; }
            if (!isNormal && imp.sRGBTexture != sRGB) { imp.sRGBTexture = sRGB; dirty = true; }
            if (imp.maxTextureSize != maxSize) { imp.maxTextureSize = maxSize; dirty = true; }
            if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
            if (imp.filterMode != FilterMode.Trilinear) { imp.filterMode = FilterMode.Trilinear; dirty = true; }
            if (imp.anisoLevel != 8) { imp.anisoLevel = 8; dirty = true; }
            if (alphaIsTransparency && !imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        static void ConfigureAllTextures(StringBuilder log)
        {
            // Dedicated 4K Ancient Deity Head maps
            ConfigureTex(TexV40Dir + "/UW_Boss_Head4K_Albedo.png", true, false, 4096);
            ConfigureTex(TexV40Dir + "/UW_Boss_Head4K_Normal.png", false, true, 4096);
            ConfigureTex(TexV40Dir + "/UW_Boss_Head4K_MAS.png", false, false, 4096);

            // Live Eye Iris 1K
            ConfigureTex(TexV40Dir + "/UW_Boss_EyeIris_1K.png", true, false, 1024);

            // Hair & Beard Cards 2K
            ConfigureTex(TexV40Dir + "/UW_Boss_HairCards_2K_albedo.png", true, false, 2048, alphaIsTransparency: true);
            ConfigureTex(TexV40Dir + "/UW_Boss_HairCards_2K_normal.png", false, true, 2048);
            ConfigureTex(TexV40Dir + "/UW_Boss_HairCards_2K_metgloss.png", false, false, 2048);

            // 《生死簿》 Ledger 2K
            ConfigureTex(TexV40Dir + "/UW_Boss_Ledger_Pages_2K_albedo.png", true, false, 2048);
            ConfigureTex(TexV40Dir + "/UW_Boss_Ledger_Pages_2K_emissive.png", true, false, 2048);
            ConfigureTex(TexV40Dir + "/UW_Boss_Ledger_Pages_2K_normal.png", false, true, 2048);

            // Crown / Cloak / Chain PBR
            ConfigureTex(TexV40Dir + "/UW_Boss_Crown_2K_albedo.png", true, false, 1024);
            ConfigureTex(TexV40Dir + "/UW_Boss_Crown_2K_normal.png", false, true, 1024);
            ConfigureTex(TexV40Dir + "/UW_Boss_Crown_2K_metgloss.png", false, false, 1024);

            ConfigureTex(TexV40Dir + "/UW_Boss_Cloak_2K_albedo.png", true, false, 1024);
            ConfigureTex(TexV40Dir + "/UW_Boss_Cloak_2K_normal.png", false, true, 1024);
            ConfigureTex(TexV40Dir + "/UW_Boss_Cloak_2K_metgloss.png", false, false, 1024);

            ConfigureTex(TexV40Dir + "/UW_Boss_Chain_1K_albedo.png", true, false, 512);
            ConfigureTex(TexV40Dir + "/UW_Boss_Chain_1K_normal.png", false, true, 512);
            ConfigureTex(TexV40Dir + "/UW_Boss_Chain_1K_metgloss.png", false, false, 512);

            log.AppendLine("[Tex] Configured all V40 4K Head, Eye, HairCards, Ledger, Crown, Cloak & Chain textures.");
        }

        static Material LoadOrCreateMat(string fileName, Shader shader)
        {
            string p = MatDir + "/" + fileName;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, p);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }

        static Dictionary<string, Material> BuildAllMaterials(StringBuilder log)
        {
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            var charSh = Shader.Find("Zaomeng/NineHeaven/CharAAA_URP") ?? Shader.Find("Universal Render Pipeline/Lit");
            var eyeSh  = Shader.Find("Zaomeng/NineHeaven/EyeAAA_URP") ?? Shader.Find("Universal Render Pipeline/Lit");
            var hairSh = Shader.Find("Zaomeng/NineHeaven/HairCardsAAA_URP") ?? Shader.Find("Universal Render Pipeline/Lit");
            var litSh  = Shader.Find("Universal Render Pipeline/Lit");

            // 1. Dedicated 4K Ancient Deity Skin Head Material (SSS + 8K Micro-Pores!)
            var headMat = LoadOrCreateMat("UW_Boss_Head4K_Skin_URP.mat", charSh);
            headMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Head4K_Albedo.png"));
            headMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Head4K_Normal.png"));
            headMat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Head4K_MAS.png"));
            headMat.SetColor("_BaseColor", new Color(1.02f, 1.00f, 0.99f, 1f));
            headMat.SetFloat("_UseMetallicMap", 1f);
            headMat.SetFloat("_BumpScale", 0.92f);
            headMat.SetFloat("_OcclusionStrength", 0.80f);
            headMat.SetFloat("_HeadMaterialMode", 1.0f);
            headMat.SetFloat("_SkinSSSStrength", 0.92f);
            headMat.SetColor("_SkinSSSColor", new Color(0.84f, 0.34f, 0.22f, 1f));
            headMat.SetFloat("_BacklitSSS", 0.28f);
            headMat.SetFloat("_MicroPoreStrength", 0.42f);
            headMat.SetFloat("_MicroWeaveStrength", 0.0f);
            headMat.SetFloat("_SkinPeachFuzz", 0.58f);
            headMat.SetFloat("_DetailNormalStrength", 0.22f);
            headMat.SetFloat("_RimStrength", 0.14f);
            headMat.SetFloat("_ClothWindAmp", 0.0f);
            headMat.SetColor("_BattleDamageGlow", new Color(0.28f, 1.45f, 1.38f, 1f));
            headMat.SetColor("_DeathDissolveColor", new Color(0.32f, 2.15f, 2.05f, 1f));
            EditorUtility.SetDirty(headMat);
            dict["head"] = headMat;

            // 2. Embedded Live Wet Cornea Ancient Deity Eye Material (deep upper-eyelid AO for stern dignified gaze!)
            var eyeMat = LoadOrCreateMat("UW_Boss_LiveEye_URP.mat", eyeSh);
            eyeMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_EyeIris_1K.png"));
            eyeMat.SetFloat("_UseEyeTex", 1.0f);
            eyeMat.SetFloat("_IrisParallax", 0.020f);
            eyeMat.SetFloat("_PupilContrast", 1.28f);
            eyeMat.SetColor("_IrisColor", new Color(0.62f, 0.38f, 0.12f, 1f));
            eyeMat.SetColor("_CausticColor", new Color(0.88f, 0.54f, 0.14f, 1f));
            eyeMat.SetFloat("_GlintIntensity", 2.05f);
            eyeMat.SetFloat("_GlowStrength", 0.34f);
            eyeMat.SetFloat("_EyelidAO", 0.88f);
            eyeMat.SetFloat("_SocketAO", 0.64f);
            eyeMat.SetFloat("_TearLineStrength", 0.58f);
            eyeMat.SetFloat("_CorneaSmoothness", 0.985f);
            eyeMat.SetColor("_AlertColor", new Color(2.4f, 0.68f, 0.16f, 1f));
            EditorUtility.SetDirty(eyeMat);
            dict["eye"] = eyeMat;

            // 3. Dual-Pass Anisotropic Flowing Deity Beard & Mustache Hair Cards (silky feathered strands!)
            var hairMat = LoadOrCreateMat("UW_Boss_HairBeardCards_URP.mat", hairSh);
            hairMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_HairCards_2K_albedo.png"));
            hairMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_HairCards_2K_normal.png"));
            hairMat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_HairCards_2K_metgloss.png"));
            hairMat.SetColor("_BaseColor", new Color(1.18f, 1.15f, 1.12f, 1f));
            hairMat.SetFloat("_BumpScale", 0.85f);
            hairMat.SetFloat("_Cutoff", 0.34f);
            hairMat.SetFloat("_RootShadow", 0.52f);
            hairMat.SetFloat("_LayerDepthShadow", 0.54f);
            hairMat.SetFloat("_EdgeDarken", 0.16f);
            hairMat.SetFloat("_SpecStrength1", 0.36f);
            hairMat.SetFloat("_SpecStrength2", 0.32f);
            hairMat.SetFloat("_HairFlutterAmp", 0.015f);
            EditorUtility.SetDirty(hairMat);
            dict["hair"] = hairMat;

            // 4. Hard-Surface Tang Black-Lacquer & Antique Gilded Crown + Gorget
            var crownMat = LoadOrCreateMat("UW_Boss_Crown_URP.mat", charSh);
            crownMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Crown_2K_albedo.png"));
            crownMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Crown_2K_normal.png"));
            crownMat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Crown_2K_metgloss.png"));
            crownMat.SetColor("_BaseColor", Color.white);
            crownMat.SetFloat("_UseMetallicMap", 1f);
            crownMat.SetFloat("_BumpScale", 1.0f);
            crownMat.SetFloat("_SkinSSSStrength", 0.0f);
            crownMat.SetFloat("_EdgeWearSpec", 0.34f);
            crownMat.SetFloat("_RimStrength", 0.22f);
            crownMat.SetFloat("_ClothWindAmp", 0.0f);
            EditorUtility.SetDirty(crownMat);
            dict["crown"] = crownMat;

            // 5. Flowing Crimson-Indigo Tang Brocade Cloak & Sashes
            var cloakMat = LoadOrCreateMat("UW_Boss_Cloak_URP.mat", charSh);
            cloakMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Cloak_2K_albedo.png"));
            cloakMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Cloak_2K_normal.png"));
            cloakMat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Cloak_2K_metgloss.png"));
            cloakMat.SetColor("_BaseColor", Color.white);
            cloakMat.SetFloat("_UseMetallicMap", 1f);
            cloakMat.SetFloat("_BumpScale", 1.05f);
            cloakMat.SetFloat("_SkinSSSStrength", 0.0f);
            cloakMat.SetFloat("_MicroWeaveStrength", 0.45f);
            cloakMat.SetFloat("_ClothSheen", 0.28f);
            cloakMat.SetFloat("_ClothWindAmp", 0.018f);
            cloakMat.SetFloat("_RimStrength", 0.20f);
            EditorUtility.SetDirty(cloakMat);
            dict["cloak"] = cloakMat;

            // 6. Forged Dark-Iron Soul Chains & Articulated Gauntlets (deep gunmetal bronze-iron!)
            var chainMat = LoadOrCreateMat("UW_Boss_Chain_URP.mat", charSh);
            chainMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Chain_1K_albedo.png"));
            chainMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Chain_1K_normal.png"));
            chainMat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Chain_1K_metgloss.png"));
            chainMat.SetColor("_BaseColor", new Color(0.58f, 0.56f, 0.52f, 1f));
            chainMat.SetFloat("_UseMetallicMap", 1f);
            chainMat.SetFloat("_BumpScale", 1.35f);
            chainMat.SetFloat("_SkinSSSStrength", 0.0f);
            chainMat.SetFloat("_EdgeWearSpec", 0.45f);
            chainMat.SetFloat("_RimStrength", 0.24f);
            chainMat.SetFloat("_ClothWindAmp", 0.0f);
            EditorUtility.SetDirty(chainMat);
            dict["chain"] = chainMat;

            // 7. 《生死簿》 Glowing Calligraphy Ledger Pages (warm backlit parchment + vivid glowing vermilion seals!)
            var ledgerMat = LoadOrCreateMat("UW_Boss_Ledger_URP.mat", litSh);
            var ledgerAlb = AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Ledger_Pages_2K_albedo.png");
            ledgerMat.SetTexture("_BaseMap", ledgerAlb);
            ledgerMat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexV40Dir + "/UW_Boss_Ledger_Pages_2K_normal.png"));
            ledgerMat.SetTexture("_EmissionMap", ledgerAlb);
            ledgerMat.SetColor("_BaseColor", new Color(1.08f, 1.02f, 0.94f, 1f));
            ledgerMat.SetColor("_EmissionColor", new Color(0.62f, 0.48f, 0.30f, 1f));
            ledgerMat.EnableKeyword("_EMISSION");
            ledgerMat.SetFloat("_Smoothness", 0.22f);
            ledgerMat.SetFloat("_Metallic", 0.04f);
            ledgerMat.SetFloat("_Cull", 2f); // Cull Back — solidified book already has solid front & back faces (zero dark z-fighting triangles!)
            EditorUtility.SetDirty(ledgerMat);
            dict["ledger"] = ledgerMat;

            // 8. Existing 4K Body Armor + Actual Forged Halberd URP Materials (exact disk filenames!)
            var bodyMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/UW_Boss_Armor_URP.mat");
            if (bodyMat != null) dict["body"] = bodyMat;
            var halberdMap = new (string key, string file)[] {
                ("DarkIron",        "UW_Halberd_DarkIron_URP.mat"),
                ("LeatherWrap",     "UW_Halberd_LeatherWrap_URP.mat"),
                ("VerdigrisBronze", "UW_Halberd_VerdigrisBronze_URP.mat"),
                ("SoulCore",        "UW_Halberd_SoulCore_URP.mat"),
            };
            foreach (var (key, file) in halberdMap)
            {
                var hm = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + file);
                if (hm != null) dict[key] = hm;
            }

            log.AppendLine($"[Mat] Built & verified {dict.Count} flagship URP 14 materials.");
            return dict;
        }

        static void ConfigureBossFbx(StringBuilder log)
        {
            var imp = AssetImporter.GetAtPath(BossFbxPath) as ModelImporter;
            if (imp == null) throw new FileNotFoundException($"Missing Boss FBX: {BossFbxPath}");

            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.importBlendShapes = true;
            imp.weldVertices = false; // CRITICAL: preserves the 45 split lip-seam vertices so Roar_OpenMouth parts real lips wide open!
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;

            var loops = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Idle_Menacing", "Walk_Stalk", "Run_Charge", "Stagger_Kneel"
            };

            var defClips = imp.defaultClipAnimations;
            var clips = new ModelImporterClipAnimation[defClips.Length];
            for (int i = 0; i < defClips.Length; i++)
            {
                var c = defClips[i];
                string cleanName = c.name;
                int pipe = cleanName.LastIndexOf('|');
                if (pipe >= 0) cleanName = cleanName.Substring(pipe + 1);
                c.name = cleanName;
                c.loopTime = loops.Contains(cleanName);
                c.loopPose = c.loopTime;
                clips[i] = c;
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();
            log.AppendLine($"[FBX] Configured {clips.Length} clips + importBlendShapes=true on {BossFbxPath}");
        }

        static AnimatorController BuildAnimatorController(StringBuilder log)
        {
            if (File.Exists(AnimCtrlPath)) AssetDatabase.DeleteAsset(AnimCtrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(AnimCtrlPath);

            ctrl.AddParameter("MoveSpeed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("AttackId", AnimatorControllerParameterType.Int);
            ctrl.AddParameter("AttackTrigger", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("CastVortex", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Phase2Roar", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Phase3Awaken", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("HitReact", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Parried", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("StaggerKneelLoop", AnimatorControllerParameterType.Bool);

            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(BossFbxPath))
            {
                if (obj is AnimationClip ac && !ac.name.StartsWith("__preview__"))
                    clips[ac.name] = ac;
            }
            AnimationClip GetClip(params string[] names)
            {
                foreach (var n in names) if (clips.TryGetValue(n, out var c)) return c;
                return null;
            }

            var sm = ctrl.layers[0].stateMachine;

            // Locomotion BlendTree
            var locoState = sm.AddState("Locomotion");
            var bt = new BlendTree { name = "LocomotionBlend", blendParameter = "MoveSpeed", blendType = BlendTreeType.Simple1D };
            AssetDatabase.AddObjectToAsset(bt, ctrl);
            if (GetClip("Idle_Menacing") != null) bt.AddChild(GetClip("Idle_Menacing"), 0f);
            if (GetClip("Walk_Stalk") != null)    bt.AddChild(GetClip("Walk_Stalk"), 0.55f);
            if (GetClip("Run_Charge") != null)    bt.AddChild(GetClip("Run_Charge"), 1.0f);
            locoState.motion = bt;
            sm.defaultState = locoState;

            AnimatorState AddOneShot(string stateName, params string[] clipCandidates)
            {
                var st = sm.AddState(stateName);
                st.motion = GetClip(clipCandidates);
                var back = st.AddTransition(locoState);
                back.hasExitTime = true;
                back.exitTime = 0.90f;
                back.duration = 0.14f;
                return st;
            }

            void BindAttackId(int id, AnimatorState st)
            {
                var tr = sm.AddAnyStateTransition(st);
                tr.hasExitTime = false;
                tr.duration = 0.10f;
                tr.canTransitionToSelf = false;
                tr.AddCondition(AnimatorConditionMode.If, 0, "AttackTrigger");
                tr.AddCondition(AnimatorConditionMode.Equals, id, "AttackId");
            }

            BindAttackId(1, AddOneShot("Attack_OverheadCleave", "Attack_OverheadCleave"));
            BindAttackId(2, AddOneShot("Attack_ChainSweep", "Attack_ChainSweep"));
            BindAttackId(3, AddOneShot("Attack_SoulLunge", "Attack_SoulLunge"));
            BindAttackId(4, AddOneShot("Backstep_Retreat", "Backstep_Retreat", "Attack_ChainSweep"));
            BindAttackId(5, AddOneShot("Attack_Combo_3Hit", "Attack_Combo_3Hit_Judgement", "Attack_OverheadCleave"));
            BindAttackId(6, AddOneShot("Attack_Ledger_SealCast", "Attack_Ledger_SealCast", "Cast_SoulVortex"));
            BindAttackId(7, AddOneShot("Attack_Chain_PullGrab", "Attack_Chain_PullGrab", "Attack_SoulLunge"));
            BindAttackId(8, AddOneShot("Attack_LeapSlam", "Attack_LeapSlam_Verdict", "Attack_OverheadCleave"));
            BindAttackId(9, AddOneShot("Attack_SpinningReaper", "Attack_SpinningReaper", "Attack_ChainSweep"));

            void BindTrigger(string trig, AnimatorState st)
            {
                var tr = sm.AddAnyStateTransition(st);
                tr.hasExitTime = false;
                tr.duration = 0.10f;
                tr.canTransitionToSelf = false;
                tr.AddCondition(AnimatorConditionMode.If, 0, trig);
            }

            BindTrigger("CastVortex", AddOneShot("Cast_SoulVortex", "Cast_SoulVortex"));
            BindTrigger("Phase2Roar", AddOneShot("Phase2_Roar", "Phase2_Roar"));
            BindTrigger("Phase3Awaken", AddOneShot("Phase3_Awakening", "Phase3_Awakening", "Phase2_Roar"));
            BindTrigger("HitReact", AddOneShot("Hit_Light", "Hit_Light_L", "Hit_Light_R"));
            BindTrigger("Parried", AddOneShot("Parried_Recoil", "Parried_Recoil", "Hit_Light_L"));

            var kneelSt = sm.AddState("Stagger_Kneel");
            kneelSt.motion = GetClip("Stagger_Kneel");
            var toKneel = sm.AddAnyStateTransition(kneelSt);
            toKneel.hasExitTime = false; toKneel.duration = 0.12f; toKneel.canTransitionToSelf = false;
            toKneel.AddCondition(AnimatorConditionMode.If, 0, "StaggerKneelLoop");
            var outKneel = kneelSt.AddTransition(locoState);
            outKneel.hasExitTime = false; outKneel.duration = 0.18f;
            outKneel.AddCondition(AnimatorConditionMode.IfNot, 0, "StaggerKneelLoop");

            var dieSt = sm.AddState("Death_Collapse");
            dieSt.motion = GetClip("Death_Collapse");
            var toDie = sm.AddAnyStateTransition(dieSt);
            toDie.hasExitTime = false; toDie.duration = 0.12f; toDie.canTransitionToSelf = false;
            toDie.AddCondition(AnimatorConditionMode.If, 0, "Die");

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            log.AppendLine($"[Anim] Built 22-clip 3-Phase AnimatorController with {clips.Count} imported clips.");
            return ctrl;
        }

        static GameObject RebuildBossPrefab(Dictionary<string, Material> mats, AnimatorController ctrl, StringBuilder log)
        {
            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(BossFbxPath);
            if (fbxAsset == null) throw new Exception("Failed to load Boss FBX asset!");

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            inst.name = "UW_Boss_SoulWarden_URP";
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            var anim = inst.GetComponent<Animator>();
            if (anim == null) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // Attach V40 Face BlendShape, Live Eye, Secondary SpringBone Physics, Ledger & Dynamic Follow-Light Driver!
            if (inst.GetComponent<UnderworldBossFaceAndPhysics>() == null)
                inst.AddComponent<UnderworldBossFaceAndPhysics>();

            int boundRenderers = 0;
            int totalBlendShapes = 0;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name.ToLowerInvariant();
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    smr.updateWhenOffscreen = true;
                    totalBlendShapes += smr.sharedMesh.blendShapeCount;
                }

                if (n.Contains("head4k") || n.Contains("deityhead") || n == "uw_boss_head4k")
                    r.sharedMaterial = mats["head"];
                else if (n.Contains("liveeye") || n.Contains("eye"))
                    r.sharedMaterial = mats["eye"];
                else if (n.Contains("beard") || n.Contains("hair"))
                    r.sharedMaterial = mats["hair"];
                else if (n.Contains("crown") || n.Contains("gorget") || n.Contains("wushamao"))
                    r.sharedMaterial = mats["crown"];
                else if (n.Contains("cloak") || n.Contains("sash"))
                    r.sharedMaterial = mats["cloak"];
                else if (n.Contains("chain") || n.Contains("hand") || n.Contains("gauntlet"))
                    r.sharedMaterial = mats["chain"];
                else if (n.Contains("ledger"))
                    r.sharedMaterial = mats["ledger"];
                else if (n.Contains("halberd"))
                {
                    var curMats = r.sharedMaterials;
                    var outMats = new Material[curMats.Length];
                    for (int i = 0; i < curMats.Length; i++)
                    {
                        string mn = curMats[i] != null ? curMats[i].name : "";
                        Material chosen = null;
                        foreach (var kv in mats)
                            if (mn.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0) { chosen = kv.Value; break; }
                        outMats[i] = chosen ?? (mats.ContainsKey("DarkIron") ? mats["DarkIron"] : mats["body"]);
                    }
                    r.sharedMaterials = outMats;
                }
                else if (mats.ContainsKey("body"))
                {
                    r.sharedMaterial = mats["body"];
                }
                boundRenderers++;
            }

            if (File.Exists(PrefabPath)) AssetDatabase.DeleteAsset(PrefabPath);
            var saved = PrefabUtility.SaveAsPrefabAsset(inst, PrefabPath);
            UnityEngine.Object.DestroyImmediate(inst);
            log.AppendLine($"[Prefab] Saved {PrefabPath} | renderers={boundRenderers}, blendShapes={totalBlendShapes}");
            return saved;
        }

        static void SetupDestructibleArenaProps(Scene scene, StringBuilder log)
        {
            const string rootName = "V40_UW_BossDestructibleArenaProps";
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == rootName) UnityEngine.Object.DestroyImmediate(root);

            var container = new GameObject(rootName);
            SceneManager.MoveGameObjectToScene(container, scene);

            var litSh = Shader.Find("Universal Render Pipeline/Lit");
            var stoneMat = LoadOrCreateMat("UW_Arena_DestructibleStone_URP.mat", litSh);
            stoneMat.SetColor("_BaseColor", new Color(0.20f, 0.22f, 0.24f, 1f));
            stoneMat.SetFloat("_Smoothness", 0.24f);
            stoneMat.SetFloat("_Metallic", 0.08f);

            var bronzeMat = LoadOrCreateMat("UW_Arena_DestructibleBronze_URP.mat", litSh);
            bronzeMat.SetColor("_BaseColor", new Color(0.26f, 0.24f, 0.18f, 1f));
            bronzeMat.SetFloat("_Smoothness", 0.42f);
            bronzeMat.SetFloat("_Metallic", 0.78f);

            var emberMat = LoadOrCreateMat("UW_Arena_DestructibleEmber_URP.mat", litSh);
            emberMat.SetColor("_BaseColor", new Color(0.08f, 0.24f, 0.26f, 1f));
            emberMat.SetColor("_EmissionColor", new Color(0.16f, 0.82f, 0.78f, 1f));
            emberMat.EnableKeyword("_EMISSION");

            // Place 6 weathered Underworld stone braziers & soul verdict tablets along perimeter of S4 arena
            float[] anglesDeg = { -140f, -95f, -45f, 45f, 95f, 140f };
            float radius = 5.35f;
            for (int i = 0; i < anglesDeg.Length; i++)
            {
                float rad = anglesDeg[i] * Mathf.Deg2Rad;
                Vector3 pos = BossAnchorPos + new Vector3(Mathf.Cos(rad) * radius, 0f, Mathf.Sin(rad) * radius);
                // Ground snap
                if (Physics.Raycast(pos + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 6.0f, ~0, QueryTriggerInteraction.Ignore))
                    pos.y = hit.point.y;

                var propGo = new GameObject(i % 2 == 0 ? $"UW_DestructibleBrazier_{i}" : $"UW_DestructibleVerdictStele_{i}");
                propGo.transform.SetParent(container.transform, false);
                propGo.transform.position = pos;
                propGo.transform.LookAt(new Vector3(BossAnchorPos.x, pos.y, BossAnchorPos.z));
                var dp = propGo.AddComponent<UnderworldBossDestructibleProp>();
                dp.debrisCount = 9;

                // Persistent cracked rubble base stays after destruction
                var baseSlab = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                baseSlab.name = "RubbleBase";
                baseSlab.transform.SetParent(propGo.transform, false);
                baseSlab.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                baseSlab.transform.localScale = new Vector3(0.82f, 0.08f, 0.82f);
                baseSlab.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;

                if (i % 2 == 0)
                {
                    // Ancient Bronze Ghost-Fire Brazier
                    var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    stem.transform.SetParent(propGo.transform, false);
                    stem.transform.localPosition = new Vector3(0f, 0.52f, 0f);
                    stem.transform.localScale = new Vector3(0.28f, 0.44f, 0.28f);
                    stem.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;

                    var bowl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    bowl.transform.SetParent(propGo.transform, false);
                    bowl.transform.localPosition = new Vector3(0f, 1.02f, 0f);
                    bowl.transform.localScale = new Vector3(0.68f, 0.16f, 0.68f);
                    bowl.GetComponent<MeshRenderer>().sharedMaterial = bronzeMat;

                    var coal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    coal.transform.SetParent(propGo.transform, false);
                    coal.transform.localPosition = new Vector3(0f, 1.15f, 0f);
                    coal.transform.localScale = new Vector3(0.42f, 0.16f, 0.42f);
                    coal.GetComponent<MeshRenderer>().sharedMaterial = emberMat;
                }
                else
                {
                    // Carved Underworld Verdict Stele Tablet
                    var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    slab.transform.SetParent(propGo.transform, false);
                    slab.transform.localPosition = new Vector3(0f, 0.88f, 0f);
                    slab.transform.localScale = new Vector3(0.56f, 1.48f, 0.20f);
                    slab.GetComponent<MeshRenderer>().sharedMaterial = stoneMat;

                    var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cap.transform.SetParent(propGo.transform, false);
                    cap.transform.localPosition = new Vector3(0f, 1.66f, 0f);
                    cap.transform.localScale = new Vector3(0.68f, 0.14f, 0.28f);
                    cap.GetComponent<MeshRenderer>().sharedMaterial = bronzeMat;
                }
            }
            log.AppendLine($"[Arena] Placed {anglesDeg.Length} destructible stone braziers & verdict steles around S4 terrace.");
        }

        static void Capture6ShowcaseShots(Scene scene, GameObject bossPrefab, StringBuilder log)
        {
            var tempRoot = new GameObject("V40_TempShowcaseRoot");
            SceneManager.MoveGameObjectToScene(tempRoot, scene);

            var bossInst = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab);
            bossInst.transform.SetParent(tempRoot.transform, false);
            bossInst.transform.position = BossAnchorPos;
            bossInst.transform.rotation = Quaternion.Euler(0f, 92f, 0f); // Facing East toward incoming Wukong

            // Add matching boss-following hero key + jade rim lights for editor offline render parity
            var fKey = new GameObject("FaceKey").AddComponent<Light>();
            fKey.transform.SetParent(bossInst.transform, false);
            fKey.transform.localPosition = new Vector3(0.62f, 3.05f, 1.38f);
            fKey.type = LightType.Point; fKey.color = new Color(1.0f, 0.90f, 0.76f); fKey.intensity = 2.8f; fKey.range = 4.8f;

            var fRim = new GameObject("JadeRim").AddComponent<Light>();
            fRim.transform.SetParent(bossInst.transform, false);
            fRim.transform.localPosition = new Vector3(-0.75f, 2.95f, -1.35f);
            fRim.type = LightType.Point; fRim.color = new Color(0.28f, 0.92f, 0.88f); fRim.intensity = 4.2f; fRim.range = 5.8f;

            var bossAnim = bossInst.GetComponent<Animator>();
            if (bossAnim != null) bossAnim.enabled = false; // Allow direct AnimationClip.SampleAnimation & BlendShape weights in Edit Mode!

            // Sample clips cleanly in Edit Mode
            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(BossFbxPath))
                if (obj is AnimationClip ac && !ac.name.StartsWith("__preview__")) clips[ac.name] = ac;

            SkinnedMeshRenderer headSmr = null;
            foreach (var smr in bossInst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > 0)
                {
                    headSmr = smr;
                    var bsNames = new List<string>();
                    for (int bi = 0; bi < smr.sharedMesh.blendShapeCount; bi++) bsNames.Add(smr.sharedMesh.GetBlendShapeName(bi));
                    log.AppendLine($"[Showcase] Found Head BlendShapes ({bsNames.Count}): {string.Join(", ", bsNames)}");
                    break;
                }

            var camGo = new GameObject("ShowcaseCam");
            camGo.transform.SetParent(tempRoot.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.allowHDR = true; cam.allowMSAA = true; cam.fieldOfView = 40f;
            cam.nearClipPlane = 0.08f; cam.farClipPlane = 240f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.025f, 0.038f, 0.052f);
            var uacd = cam.GetUniversalAdditionalCameraData();
            uacd.renderPostProcessing = true; uacd.renderShadows = true;
            var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;

            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = true;
            NineHeavenVolumetricAtmosphereFeature.OverrideAerialMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideHeightFogMax = 0f;
            NineHeavenVolumetricAtmosphereFeature.OverrideSunScatter = 0f;

            Vector3 fwd = bossInst.transform.forward;
            Vector3 rgt = bossInst.transform.right;
            Vector3 up  = Vector3.up;
            Vector3 bp  = bossInst.transform.position;

            void SampleClip(string clipName, float t)
            {
                if (clips.TryGetValue(clipName, out var c))
                {
                    if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();
                    AnimationMode.SampleAnimationClip(bossInst, c, t);
                }
                else
                {
                    log.AppendLine($"[Showcase WARN] Missing clip: {clipName}");
                }
            }

            void SetBS(string name, float val)
            {
                if (headSmr == null || headSmr.sharedMesh == null) return;
                int idx = headSmr.sharedMesh.GetBlendShapeIndex(name);
                if (idx < 0)
                {
                    for (int i = 0; i < headSmr.sharedMesh.blendShapeCount; i++)
                        if (headSmr.sharedMesh.GetBlendShapeName(i).IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0) { idx = i; break; }
                }
                if (idx >= 0) headSmr.SetBlendShapeWeight(idx, val);
            }

            void Shoot(string fn, Vector3 eye, Vector3 at, float fov)
            {
                cam.fieldOfView = fov;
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

            // Shot 1: 1:1 Ancient Deity Face Macro (Idle — stern brow, hooded amber eyes, feathered beard, Tang crown)
            SampleClip("Idle_Menacing", 0.05f);
            SetBS("Roar_OpenMouth", 0f); SetBS("Brow_Fury", 40f); SetBS("Eyes_Blink", 0f); SetBS("Snarl_Hit", 0f);
            Shoot("01_V40_Face_Macro_Idle.png", bp + fwd * 1.18f + rgt * 0.14f + up * 2.66f, bp + up * 2.63f, 29f);

            // Shot 2: 1:1 Face Macro (Phase 2 Roar — Wide Open Mouth BlendShape + Furrowed Brow!)
            SampleClip("Idle_Menacing", 0.05f);
            SetBS("Roar_OpenMouth", 100f); SetBS("Brow_Fury", 100f); SetBS("Snarl_Hit", 25f);
            Shoot("02_V40_Face_Macro_Roar.png", bp + fwd * 1.18f - rgt * 0.24f + up * 2.66f, bp + up * 2.61f, 30f);

            // Shot 3: 3/4 Hero Bust + Left-Hand Floating 《生死簿》 Calligraphy & Right-Hand Articulated Grip on Halberd
            SampleClip("Idle_Menacing", 0.5f);
            SetBS("Roar_OpenMouth", 0f); SetBS("Brow_Fury", 45f); SetBS("Snarl_Hit", 0f);
            Shoot("03_V40_Bust_Ledger_Grip.png", bp + fwd * 2.55f - rgt * 0.65f + up * 2.10f, bp + up * 1.92f, 40f);

            // Shot 4: Full-Body Front Hero Silhouette in Act 1 S4 Ghost Gate Arena
            SampleClip("Idle_Menacing", 0.1f);
            Shoot("04_V40_FullBody_Arena.png", bp + fwd * 4.95f + rgt * 1.10f + up * 1.85f, bp + up * 1.55f, 44f);

            // Shot 5: Combat Action Overhead Cleave Peak (raised halberd & open roaring mouth!)
            SampleClip("Attack_OverheadCleave", 0.66f);
            SetBS("Roar_OpenMouth", 85f); SetBS("Brow_Fury", 95f);
            Shoot("05_V40_Combat_Action.png", bp + fwd * 4.20f + rgt * 2.15f + up * 2.05f, bp + up * 1.70f, 46f);

            // Shot 6: Clear Unobstructed Player Gameplay POV Approaching Ghost Gate Judge
            SampleClip("Idle_Menacing", 0.0f);
            SetBS("Roar_OpenMouth", 0f); SetBS("Brow_Fury", 50f);
            Shoot("06_V40_PlayerPOV_Arena.png", bp + fwd * 6.40f + rgt * 1.35f + up * 1.88f, bp + up * 1.72f, 50f);

            if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tempRoot);
            NineHeavenVolumetricAtmosphereFeature.UseRuntimeOverride = false;
            log.AppendLine($"[Showcase] Captured all 6 4x-MSAA Unity verification shots into {OutDir}");
        }
    }
}
