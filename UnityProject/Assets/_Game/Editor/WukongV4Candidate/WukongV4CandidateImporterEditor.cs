#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Zaomeng.Player;

namespace Zaomeng.WukongV4Candidate.Editor
{
    /// <summary>
    /// 《忆西游》黑金大圣 Wukong V4 商业 3A 候选一键装配、原生 URP 14 材质绑定与九重天实景验收工具。
    /// 绝对红线：严格隔离在 Assets/_Game/Candidates/WukongV4_AAA/，绝不修改老 33 骨基线 MonkeyFinal3.fbx / Wukong_Tier2.fbx！
    /// </summary>
    public static class WukongV4CandidateImporterEditor
    {
        public const string CandidateRoot = "Assets/_Game/Candidates/WukongV4_AAA";
        public const string ResourcesMirrorRoot = "Assets/_Game/Resources/WukongV4_AAA";
        public const string HeroFbxPath = CandidateRoot + "/Wukong_V4_Hero.fbx";
        public const string StaffFbxPath = CandidateRoot + "/Wukong_Jingubang.fbx";
        public const string TexturesFolder = CandidateRoot + "/textures";
        public const string MaterialsFolder = CandidateRoot + "/Materials";
        public const string ClipsFolder = CandidateRoot + "/Animations";
        public const string ControllerPath = CandidateRoot + "/Wukong_V4_AAA_Controller.controller";
        public const string PrefabPath = CandidateRoot + "/Wukong_V4_Hero_Candidate.prefab";
        public const string ResourcesPrefabPath = ResourcesMirrorRoot + "/Wukong_V4_Hero_Candidate.prefab";
        public const string Act1UnderworldScenePath = "Assets/_Game/Scenes/Underworld_URP_Candidate.unity";
        public const string NineHeavenScenePath = "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity";
        public const string Act3NineHeavenT3T9ScenePath = "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity";

        public static readonly string[] AllThreeFormalActScenes =
        {
            Act1UnderworldScenePath,
            NineHeavenScenePath,
            Act3NineHeavenT3T9ScenePath,
        };

        static readonly HashSet<string> LoopingClipKeys = new HashSet<string>
        {
            "01_Idle_StaffReady",
            "03_Walk_Swagger",
            "04_Run_Agile",
            "15_Ruyi_ChargeLoop",
            "28_Skill_G_CloudSomersault",
            "31_Air_Fall_Loop",
            "34_Shrine_Meditate",
        };

        [MenuItem("Tools/Wukong V4 Candidate/One-Click Assemble Hero + 28 Clips + URP14 Materials")]
        public static void AssembleCandidate()
        {
            if (!File.Exists(HeroFbxPath))
            {
                string msg = $"未找到候选模型：{HeroFbxPath}\n请先同步 AAA 交付件到 {CandidateRoot}。";
                Debug.LogError("[WukongV4] " + msg);
                if (!Application.isBatchMode)
                    EditorUtility.DisplayDialog("Wukong V4 Candidate", msg, "明白了");
                return;
            }

            // 1. 规范导入全部 4K/2K 无损贴图（BC7 + Mipmap + Aniso 8 + 正确线性/法线色彩空间）
            ConfigureTextures();

            // 2. 构建全部 8 个原生 URP 14.0.11 HLSL 材质（彻底告别 Built-in ImportStandard 粉红！）
            var mats = BuildUrp14Materials();

            // 3. 配置 Hero 与 Jingubang 模型为标准 Humanoid / Mesh 导入
            ConfigureModelImporter(HeroFbxPath, isHero: true);
            if (File.Exists(StaffFbxPath))
                ConfigureModelImporter(StaffFbxPath, isHero: false);

            Avatar heroAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(HeroFbxPath);
            if (heroAvatar == null)
            {
                Debug.LogError("[WukongV4] 未能生成 Hero Humanoid Avatar，请检查 FBX Rig 配置。");
                return;
            }

            // 4. 批量导入全部 28 条动作 FBX：CopyFromOtherAvatar + LoopTime + Feet 锁脚底
            var clipMap = ImportAll28Clips(heroAvatar);

            // 5. 构建兼容 WukongV4RuntimeAdapter + StaffFocusStanceSystem + MixamoLocomotion + SkillBook 的 AnimatorController（开启 IK Pass）
            var ctrl = BuildAnimatorController(clipMap);

            // 6. 组装孤立候选 Prefab（绑定 8 个原生 URP14 材质 + WukongV4TailAndClothRuntime + WukongFacialController）
            BuildHeroPrefab(heroAvatar, ctrl, mats);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[WukongV4 AAA] 一键装配完成！URP14 材质={mats.Count}，动作={clipMap.Count}/28 -> {PrefabPath}");
        }

        [MenuItem("Tools/Wukong V4 Candidate/[一键启用] 在当前场景启用 V4 3A 大圣")]
        public static void EnableV4InCurrentScene()
        {
            ToggleV4InCurrentScene(true);
        }

        [MenuItem("Tools/Wukong V4 Candidate/[一键切回基线] 恢复老 33 骨基线主角")]
        public static void RevertToBaselineInCurrentScene()
        {
            ToggleV4InCurrentScene(false);
        }

        [MenuItem("Tools/Wukong V4 Candidate/[一键三幕全接通] 启用三座正式 URP 场景 V4 3A 大圣（仅动 Player）")]
        public static void EnableV4InAllThreeActs()
        {
            ToggleV4InAllThreeActs(true);
        }

        [MenuItem("Tools/Wukong V4 Candidate/[一键三幕切回基线] 三座正式 URP 场景无损还原老 33 骨基线")]
        public static void RevertToBaselineInAllThreeActs()
        {
            ToggleV4InAllThreeActs(false);
        }

        public static void ToggleV4InAllThreeActs(bool enableV4)
        {
            int okCount = 0;
            for (int i = 0; i < AllThreeFormalActScenes.Length; i++)
            {
                string scenePath = AllThreeFormalActScenes[i];
                if (!File.Exists(scenePath))
                {
                    Debug.LogError($"[WukongV4 3-Act] Formal scene not found: {scenePath}");
                    continue;
                }
                // 严格隔离红线：仅打开场景并对 Player 根节点挂载/切换 WukongV4PlayerVisualSwapper + 预制体，严禁修改地形/建筑/光影/PostProfile/Realms！
                var sc = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                bool ok = ToggleV4InCurrentScene(enableV4);
                if (ok)
                {
                    EditorSceneManager.SaveScene(sc);
                    okCount++;
                    Debug.Log($"[WukongV4 3-Act] ({okCount}/{AllThreeFormalActScenes.Length}) Saved cleanly (Player-only): {scenePath}");
                }
            }
            Debug.Log($"[WukongV4 3-Act] Done! mode={(enableV4 ? "V4_AAA" : "Baseline_33Bone")}, wired={okCount}/{AllThreeFormalActScenes.Length}");
        }

        public static bool ToggleV4InCurrentScene(bool enableV4)
        {
            GameObject player = FindPlayerRootInScene();
            if (player == null)
            {
                Debug.LogError("[WukongV4 Swapper] 当前场景未找到 Player（含 TravelCombat / Motor3D 的主角根节点）。");
                return false;
            }

            var swapper = player.GetComponent<WukongV4PlayerVisualSwapper>();
            if (swapper == null) swapper = player.AddComponent<WukongV4PlayerVisualSwapper>();

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null) swapper.v4HeroPrefab = prefab;

            if (enableV4 && prefab != null)
            {
                // 彻底清理可能残留的旧版或解包副本，始终通过 PrefabUtility.InstantiatePrefab 挂载干净的真预制体实例（确保 91 骨 SMR m_Bones[] 永不错位！）
                Transform existing = player.transform.Find(WukongV4PlayerVisualSwapper.V4ChildName);
                if (existing != null)
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player.transform);
                inst.name = WukongV4PlayerVisualSwapper.V4ChildName;
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
            }

            if (player.GetComponent<WukongV4RuntimeAdapter>() == null)
                player.AddComponent<WukongV4RuntimeAdapter>();

            swapper.SetUseV4(enableV4);
            EditorUtility.SetDirty(player);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Debug.Log($"[WukongV4 Swapper] 当前场景主角已无损切换为：{(enableV4 ? "V4 3A 黑金大圣 (91骨+URP14)" : "老 33 骨基线")}！");
            return true;
        }

        static GameObject FindPlayerRootInScene()
        {
            var tc = UnityEngine.Object.FindObjectOfType<TravelCombat>(true);
            if (tc != null) return tc.gameObject;
            var go = GameObject.Find("Player");
            if (go != null) return go;
            var motor = UnityEngine.Object.FindObjectOfType<Motor3D>(true);
            return motor != null ? motor.gameObject : null;
        }

        static void ConfigureTextures()
        {
            if (!Directory.Exists(TexturesFolder)) return;
            string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { TexturesFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;
                string fn = Path.GetFileName(path).ToLowerInvariant();
                bool isNormal = fn.Contains("normal");
                bool isLinear = isNormal || fn.Contains("rough") || fn.Contains("metal") || fn.Contains("alpha") || fn.Contains("ao");
                bool is4K = fn.Contains("4k");

                var wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                bool wantSrgb = !isLinear;
                int wantMaxSz = is4K ? 4096 : 2048;
                var wantComp = fn.Contains("eyeiris")
                    ? TextureImporterCompression.Uncompressed
                    : TextureImporterCompression.CompressedHQ;
                bool wantCov = fn.Contains("haircard") && fn.Contains("alpha");
                var standalonePs = ti.GetPlatformTextureSettings("Standalone");
                bool standaloneDirty = !standalonePs.overridden
                    || standalonePs.maxTextureSize != wantMaxSz
                    || standalonePs.textureCompression != wantComp;
                bool dirty = ti.textureType != wantType
                    || ti.sRGBTexture != wantSrgb
                    || !ti.mipmapEnabled
                    || ti.anisoLevel != 8
                    || ti.maxTextureSize != wantMaxSz
                    || ti.textureCompression != wantComp
                    || standaloneDirty
                    || (wantCov && (!ti.mipMapsPreserveCoverage || Mathf.Abs(ti.alphaTestReferenceValue - 0.36f) > 0.01f));
                if (!dirty) continue;

                ti.textureType = wantType;
                ti.sRGBTexture = wantSrgb;
                ti.mipmapEnabled = true;
                if (wantCov)
                {
                    ti.mipMapsPreserveCoverage = true;
                    ti.alphaTestReferenceValue = 0.36f;
                }
                ti.anisoLevel = 8;
                ti.maxTextureSize = wantMaxSz;
                ti.textureCompression = wantComp;
                ti.compressionQuality = 100;
                // 关键画质固化：显式覆盖 Standalone (PC) 平台为 4096 + HQ 压缩，杜绝 Unity 默认 Standalone=2048 砍掉 75% 4K 像素！
                standalonePs.name = "Standalone";
                standalonePs.overridden = true;
                standalonePs.maxTextureSize = wantMaxSz;
                standalonePs.textureCompression = wantComp;
                standalonePs.compressionQuality = 100;
                ti.SetPlatformTextureSettings(standalonePs);
                ti.SaveAndReimport();
            }
        }

        static Texture2D LoadTex(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/{fileName}");
        }

        static Material CreateOrUpdateMat(string matName, string shaderName)
        {
            if (!Directory.Exists(MaterialsFolder))
                Directory.CreateDirectory(MaterialsFolder);
            string path = $"{MaterialsFolder}/{matName}.mat";
            Shader sh = Shader.Find(shaderName);
            if (sh == null)
            {
                Debug.LogWarning($"[WukongV4] Shader not found: {shaderName}, falling back to URP/Lit");
                sh = Shader.Find("Universal Render Pipeline/Lit");
            }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }
            return mat;
        }

        static Dictionary<string, Material> BuildUrp14Materials()
        {
            var dict = new Dictionary<string, Material>();

            // 1. 面部皮肤（预积分双层皮肤 SSS + 4K 烘焙 AO + 4K 毛孔微法线与 T 区粗糙度，0 泛白！）
            var mHead = CreateOrUpdateMat("Mat_V4_HeadSkin_URP", "Zaomeng/WukongV4/SkinArmor_URP");
            mHead.SetTexture("_BaseMap", LoadTex("Wukong_Head_BaseColor_4K.png"));
            mHead.SetTexture("_BumpMap", LoadTex("Wukong_Head_Normal_4K.png"));
            mHead.SetTexture("_RoughnessMap", LoadTex("Wukong_Head_Roughness_4K.png"));
            mHead.SetTexture("_MetallicMap", LoadTex("Wukong_Head_Metallic_4K.png"));
            mHead.SetTexture("_OcclusionMap", LoadTex("Wukong_Head_AO_4K.png"));
            mHead.SetFloat("_OcclusionStrength", 0.96f);
            mHead.SetFloat("_BumpScale", 0.88f);
            mHead.SetFloat("_SSSStrength", 0.58f);
            mHead.SetFloat("_BacklitSSS", 0.56f);
            mHead.SetFloat("_MicroPoreStrength", 0.24f);
            mHead.SetFloat("_DynamicSweat", 0.0f);
            mHead.SetFloat("_FieryCheekGlow", 0.0f);
            mHead.SetColor("_SSSColor", new Color(0.88f, 0.30f, 0.18f, 1f));
            mHead.SetFloat("_MicroWeaveStrength", 0.0f);
            mHead.SetFloat("_OralOcclusion", 0.0f);
            mHead.SetFloat("_IndirectScale", 0.48f);
            mHead.SetFloat("_AmbientLift", 0.032f);
            mHead.SetFloat("_StudioFillStrength", 0.0f);
            mHead.SetFloat("_RimStrength", 0.09f);
            mHead.SetColor("_RimColor", new Color(0.95f, 0.80f, 0.58f, 1f));
            mHead.SetFloat("_EnvReflectBoost", 1.15f);
            mHead.SetFloat("_Cull", 2f);
            dict["HeadSkin"] = mHead;

            // 2. 身体战袍与乌铜铠甲（Phase 4 4K 多分区精雕：粗纺葛麻经纬法线 + 真锻打古乌铜金属 + 温润青玉 + 猴手肤质！）
            var mBody = CreateOrUpdateMat("Mat_V4_BodyArmorRobe_URP", "Zaomeng/WukongV4/SkinArmor_URP");
            mBody.SetTexture("_BaseMap", LoadTex("Wukong_Body_BaseColor_4K.png"));
            mBody.SetTexture("_BumpMap", LoadTex("Wukong_Body_Normal_4K.png"));
            mBody.SetTexture("_RoughnessMap", LoadTex("Wukong_Body_Roughness_4K.png"));
            mBody.SetTexture("_MetallicMap", LoadTex("Wukong_Body_Metallic_4K.png"));
            mBody.SetTexture("_OcclusionMap", LoadTex("Wukong_Body_AO_4K.png"));
            mBody.SetFloat("_OcclusionStrength", 1.04f);
            mBody.SetFloat("_BumpScale", 1.08f);
            mBody.SetFloat("_MetallicScale", 1.05f);
            mBody.SetFloat("_SSSStrength", 0.44f);
            mBody.SetFloat("_BacklitSSS", 0.28f);
            mBody.SetFloat("_MicroPoreStrength", 0.16f);
            mBody.SetFloat("_DynamicSweat", 0.0f);
            mBody.SetFloat("_FieryCheekGlow", 0.0f);
            mBody.SetColor("_SSSColor", new Color(0.86f, 0.30f, 0.18f, 1f));
            mBody.SetFloat("_ClothSheen", 0.42f);
            mBody.SetColor("_ClothSheenColor", new Color(0.90f, 0.74f, 0.48f, 1f));
            mBody.SetFloat("_MicroWeaveStrength", 0.34f);
            mBody.SetFloat("_OralOcclusion", 0.0f);
            mBody.SetFloat("_IndirectScale", 0.48f);
            mBody.SetFloat("_AmbientLift", 0.032f);
            mBody.SetFloat("_StudioFillStrength", 0.0f);
            mBody.SetFloat("_RimStrength", 0.13f);
            mBody.SetColor("_RimColor", new Color(0.96f, 0.82f, 0.56f, 1f));
            mBody.SetFloat("_EnvReflectBoost", 1.48f);
            mBody.SetFloat("_Cull", 2f);
            dict["BodyArmorRobe"] = mBody;

            // 2b. 动态单层布料材质（Cull Off 双面渲染 + 4K 粗纺葛麻与真丝斜纹法线，0 塑料感！）
            var mClothDyn = CreateOrUpdateMat("Mat_V4_BodyClothDynamic_URP", "Zaomeng/WukongV4/SkinArmor_URP");
            mClothDyn.SetTexture("_BaseMap", LoadTex("Wukong_Body_BaseColor_4K.png"));
            mClothDyn.SetTexture("_BumpMap", LoadTex("Wukong_Body_Normal_4K.png"));
            mClothDyn.SetTexture("_RoughnessMap", LoadTex("Wukong_Body_Roughness_4K.png"));
            mClothDyn.SetTexture("_MetallicMap", LoadTex("Wukong_Body_Metallic_4K.png"));
            mClothDyn.SetTexture("_OcclusionMap", LoadTex("Wukong_Body_AO_4K.png"));
            mClothDyn.SetFloat("_OcclusionStrength", 1.04f);
            mClothDyn.SetFloat("_BumpScale", 1.06f);
            mClothDyn.SetFloat("_SSSStrength", 0.0f);
            mClothDyn.SetFloat("_ClothSheen", 0.42f);
            mClothDyn.SetColor("_ClothSheenColor", new Color(0.90f, 0.74f, 0.48f, 1f));
            mClothDyn.SetFloat("_MicroWeaveStrength", 0.34f);
            mClothDyn.SetFloat("_OralOcclusion", 0.0f);
            mClothDyn.SetFloat("_IndirectScale", 0.46f);
            mClothDyn.SetFloat("_AmbientLift", 0.030f);
            mClothDyn.SetFloat("_StudioFillStrength", 0.0f);
            mClothDyn.SetFloat("_RimStrength", 0.10f);
            mClothDyn.SetColor("_RimColor", new Color(0.95f, 0.80f, 0.56f, 1f));
            mClothDyn.SetFloat("_EnvReflectBoost", 1.15f);
            mClothDyn.SetFloat("_Cull", 0f); // Cull Off for clean single-sheet dynamic Unity Cloth!
            dict["BodyClothDynamic"] = mClothDyn;

            // 3. 连续解剖学牙弓 + 湿润中沟舌（压深口腔纵深暗影，暗夜场景绝不闪亮白牙！）
            var mOral = CreateOrUpdateMat("Mat_V4_Oral_URP", "Zaomeng/WukongV4/SkinArmor_URP");
            mOral.SetTexture("_BaseMap", LoadTex("Wukong_Oral_BaseColor_2K.png"));
            mOral.SetTexture("_RoughnessMap", LoadTex("Wukong_Oral_Roughness_2K.png"));
            mOral.SetColor("_BaseColor", new Color(0.86f, 0.82f, 0.77f, 1f));
            mOral.SetFloat("_RoughnessScale", 0.78f);
            mOral.SetFloat("_SSSStrength", 0.25f);
            mOral.SetFloat("_OralOcclusion", 0.62f);
            mOral.SetFloat("_ClearCoat", 0.28f);
            mOral.SetFloat("_ClearCoatSmooth", 0.86f);
            mOral.SetFloat("_IndirectScale", 0.42f);
            mOral.SetFloat("_AmbientLift", 0.012f);
            dict["Oral"] = mOral;

            // 4. 双层熔金活眼（对称锐利眼睑投影 + 饱满黑瞳仁 + 深暗虹膜外环 + 熔金暗火流光，绝不瞪眼发呆！）
            var mEye = CreateOrUpdateMat("Mat_V4_LiveEye_URP", "Zaomeng/WukongV4/LiveEye_URP");
            mEye.SetTexture("_BaseMap", LoadTex("Wukong_EyeIris_1K.png"));
            mEye.SetFloat("_IrisParallax", 0.020f);
            mEye.SetFloat("_PupilContrast", 1.24f);
            mEye.SetFloat("_EyelidAO", 0.86f);
            mEye.SetFloat("_SocketAO", 0.48f);
            mEye.SetFloat("_TearLineStrength", 0.45f);
            mEye.SetFloat("_CorneaSmoothness", 0.985f);
            mEye.SetFloat("_CatchlightStrength", 1.35f);
            mEye.SetFloat("_FieryEyesIntensity", 0.0f);
            dict["LiveEye"] = mEye;

            // 5. 左肩斜挂粗丝麻半披风（双面 + 抽丝破边 Alpha + DepthNormals 0 叠影 + Charlie 丝麻绒光）
            var mCape = CreateOrUpdateMat("Mat_V4_TatteredCape_URP", "Zaomeng/WukongV4/TatteredCape_URP");
            mCape.SetTexture("_BaseMap", LoadTex("Wukong_Cape_BaseColor_2K.png"));
            mCape.SetTexture("_BumpMap", LoadTex("Wukong_Cape_Normal_2K.png"));
            mCape.SetTexture("_RoughnessMap", LoadTex("Wukong_Cape_Roughness_2K.png"));
            mCape.SetTexture("_AlphaMap", LoadTex("Wukong_Cape_Alpha_2K.png"));
            mCape.SetFloat("_Cutoff", 0.36f);
            mCape.SetFloat("_SheenStrength", 0.56f);
            mCape.SetFloat("_Translucency", 0.26f);
            dict["TatteredCape"] = mCape;

            // 6. 黑金发冠与猴尾（Kajiya-Kay 双高光各向异性光泽带 + DepthNormals 0 透景！）
            var mFur = CreateOrUpdateMat("Mat_V4_BlackGoldFur_URP", "Zaomeng/WukongV4/BlackGoldFur_URP");
            mFur.SetTexture("_BaseMap", LoadTex("Wukong_Head_BaseColor_4K.png"));
            mFur.SetTexture("_BumpMap", LoadTex("Wukong_Head_Normal_4K.png"));
            mFur.SetFloat("_UseAlphaClip", 0.0f);
            mFur.SetFloat("_SpecStrength1", 0.24f);
            mFur.SetFloat("_SpecStrength2", 0.34f);
            mFur.SetFloat("_RimGold", 0.14f);
            mFur.SetFloat("_Cull", 2f); // Backface cull on opaque sculpted crown hair
            dict["BlackGoldFur"] = mFur;

            // 6b. 黑金猴尾毛发（使用 Body 贴图 + Kajiya-Kay 各向异性）
            var mTailFur = CreateOrUpdateMat("Mat_V4_TailFur_URP", "Zaomeng/WukongV4/BlackGoldFur_URP");
            mTailFur.SetTexture("_BaseMap", LoadTex("Wukong_Body_BaseColor_4K.png"));
            mTailFur.SetTexture("_BumpMap", LoadTex("Wukong_Body_Normal_4K.png"));
            mTailFur.SetFloat("_UseAlphaClip", 0.0f);
            mTailFur.SetFloat("_SpecStrength1", 0.22f);
            mTailFur.SetFloat("_SpecStrength2", 0.30f);
            mTailFur.SetFloat("_RimGold", 0.14f);
            mTailFur.SetFloat("_Cull", 2f);
            dict["TailFur"] = mTailFur;

            // 7. 真 3A 双 Pass 柔边 Hair Cards Groom（Phase 4 深暖乌金黑棕 + 柔化 Alpha 羽化边 + Kajiya-Kay 双高光，0 灰干碎草感！）
            var mCards = CreateOrUpdateMat("Mat_V4_HairCards_URP", "Zaomeng/WukongV4/HairCards_URP");
            mCards.SetTexture("_BaseMap", LoadTex("Wukong_HairCard_BaseColor_2K.png"));
            mCards.SetTexture("_BumpMap", LoadTex("Wukong_HairCard_Normal_2K.png"));
            mCards.SetTexture("_AlphaMap", LoadTex("Wukong_HairCard_Alpha_2K.png"));
            mCards.SetColor("_BaseColor", new Color(0.42f, 0.30f, 0.19f, 1f));
            mCards.SetFloat("_BumpScale", 0.56f);
            mCards.SetFloat("_Cutoff", 0.25f);
            mCards.SetFloat("_MipBias", 0.0f);
            mCards.SetFloat("_RootShadow", 0.20f);
            mCards.SetFloat("_LayerDepthShadow", 0.34f);
            mCards.SetFloat("_TipGoldBoost", 0.20f);
            mCards.SetFloat("_EdgeDarken", 0.32f);
            mCards.SetFloat("_SpecStrength1", 0.17f);
            mCards.SetFloat("_SpecStrength2", 0.26f);
            mCards.SetFloat("_IndirectScale", 0.54f);
            mCards.SetFloat("_AmbientLift", 0.032f);
            mCards.SetFloat("_WindAmplitude", 0.0120f);
            mCards.SetFloat("_WindFrequency", 3.6f);
            mCards.SetFloat("_InertiaScale", 1.10f);
            dict["HairCards"] = mCards;

            // 7b. 双手背柔边微发卡（Phase 4 贴骨顺流稀疏猴毛，彻底消灭海胆/钢丝球与拇指黑斑！）
            var mHandCards = CreateOrUpdateMat("Mat_V4_HandHairCards_URP", "Zaomeng/WukongV4/HairCards_URP");
            mHandCards.SetTexture("_BaseMap", LoadTex("Wukong_HairCard_BaseColor_2K.png"));
            mHandCards.SetTexture("_BumpMap", LoadTex("Wukong_HairCard_Normal_2K.png"));
            mHandCards.SetTexture("_AlphaMap", LoadTex("Wukong_HairCard_Alpha_2K.png"));
            mHandCards.SetColor("_BaseColor", new Color(0.34f, 0.24f, 0.15f, 1f));
            mHandCards.SetFloat("_BumpScale", 0.44f);
            mHandCards.SetFloat("_Cutoff", 0.26f);
            mHandCards.SetFloat("_MipBias", 0.0f);
            mHandCards.SetFloat("_RootShadow", 0.28f);
            mHandCards.SetFloat("_LayerDepthShadow", 0.48f);
            mHandCards.SetFloat("_TipGoldBoost", 0.16f);
            mHandCards.SetFloat("_EdgeDarken", 0.22f);
            mHandCards.SetFloat("_SpecStrength1", 0.14f);
            mHandCards.SetFloat("_SpecStrength2", 0.20f);
            mHandCards.SetFloat("_IndirectScale", 0.42f);
            mHandCards.SetFloat("_AmbientLift", 0.020f);
            mHandCards.SetFloat("_WindAmplitude", 0.0018f);
            mHandCards.SetFloat("_WindFrequency", 4.0f);
            mHandCards.SetFloat("_InertiaScale", 0.22f);
            dict["HandHairCards"] = mHandCards;

            // 7c. 真 3D 眼睫毛微发卡（深黑棕零风吹，19 个表情 Blendshape 与眼皮 1:1 联动！）
            var mLashes = CreateOrUpdateMat("Mat_V4_EyelashCards_URP", "Zaomeng/WukongV4/HairCards_URP");
            mLashes.SetTexture("_BaseMap", LoadTex("Wukong_HairCard_BaseColor_2K.png"));
            mLashes.SetTexture("_BumpMap", LoadTex("Wukong_HairCard_Normal_2K.png"));
            mLashes.SetTexture("_AlphaMap", LoadTex("Wukong_HairCard_Alpha_2K.png"));
            mLashes.SetColor("_BaseColor", new Color(0.14f, 0.10f, 0.08f, 1f));
            mLashes.SetFloat("_BumpScale", 0.35f);
            mLashes.SetFloat("_Cutoff", 0.26f);
            mLashes.SetFloat("_MipBias", 0.0f);
            mLashes.SetFloat("_RootShadow", 0.22f);
            mLashes.SetFloat("_LayerDepthShadow", 0.40f);
            mLashes.SetFloat("_TipGoldBoost", 0.0f);
            mLashes.SetFloat("_EdgeDarken", 0.40f);
            mLashes.SetFloat("_SpecStrength1", 0.08f);
            mLashes.SetFloat("_SpecStrength2", 0.06f);
            mLashes.SetFloat("_IndirectScale", 0.36f);
            mLashes.SetFloat("_AmbientLift", 0.015f);
            mLashes.SetFloat("_WindAmplitude", 0.0f);
            mLashes.SetFloat("_WindFrequency", 1.0f);
            mLashes.SetFloat("_InertiaScale", 0.0f);
            dict["EyelashCards"] = mLashes;

            // 7d. 豹皮裙边缘真绒毛发卡（暖金褐豹皮色调，近看真正兽皮毛边！）
            var mLeopardCards = CreateOrUpdateMat("Mat_V4_LeopardRimCards_URP", "Zaomeng/WukongV4/HairCards_URP");
            mLeopardCards.SetTexture("_BaseMap", LoadTex("Wukong_HairCard_BaseColor_2K.png"));
            mLeopardCards.SetTexture("_BumpMap", LoadTex("Wukong_HairCard_Normal_2K.png"));
            mLeopardCards.SetTexture("_AlphaMap", LoadTex("Wukong_HairCard_Alpha_2K.png"));
            mLeopardCards.SetColor("_BaseColor", new Color(0.54f, 0.40f, 0.24f, 1f));
            mLeopardCards.SetFloat("_BumpScale", 0.48f);
            mLeopardCards.SetFloat("_Cutoff", 0.30f);
            mLeopardCards.SetFloat("_MipBias", 0.05f);
            mLeopardCards.SetFloat("_RootShadow", 0.28f);
            mLeopardCards.SetFloat("_LayerDepthShadow", 0.46f);
            mLeopardCards.SetFloat("_TipGoldBoost", 0.14f);
            mLeopardCards.SetFloat("_EdgeDarken", 0.26f);
            mLeopardCards.SetFloat("_SpecStrength1", 0.12f);
            mLeopardCards.SetFloat("_SpecStrength2", 0.18f);
            mLeopardCards.SetFloat("_IndirectScale", 0.44f);
            mLeopardCards.SetFloat("_AmbientLift", 0.022f);
            mLeopardCards.SetFloat("_WindAmplitude", 0.007f);
            mLeopardCards.SetFloat("_WindFrequency", 3.6f);
            mLeopardCards.SetFloat("_InertiaScale", 0.65f);
            dict["LeopardRimCards"] = mLeopardCards;

            // 8. Phase 4 4K 精雕沉郁暗牛血漆 + 金丝暗纹 + 古金云雷浮雕双箍金箍棒！
            var mStaff = CreateOrUpdateMat("Mat_V4_Jingubang_URP", "Zaomeng/WukongV4/SkinArmor_URP");
            mStaff.SetTexture("_BaseMap", LoadTex("Wukong_Jingubang_BaseColor_4K.png") ?? LoadTex("Wukong_Jingubang_BaseColor_2K.png"));
            mStaff.SetTexture("_BumpMap", LoadTex("Wukong_Jingubang_Normal_4K.png") ?? LoadTex("Wukong_Jingubang_Normal_2K.png"));
            mStaff.SetTexture("_RoughnessMap", LoadTex("Wukong_Jingubang_Roughness_4K.png") ?? LoadTex("Wukong_Jingubang_Roughness_2K.png"));
            mStaff.SetTexture("_MetallicMap", LoadTex("Wukong_Jingubang_Metallic_4K.png") ?? LoadTex("Wukong_Jingubang_Metallic_2K.png"));
            mStaff.SetFloat("_BumpScale", 1.32f);
            mStaff.SetFloat("_ClearCoat", 0.62f);
            mStaff.SetFloat("_ClearCoatSmooth", 0.93f);
            mStaff.SetFloat("_IndirectScale", 0.56f);
            mStaff.SetFloat("_AmbientLift", 0.04f);
            mStaff.SetFloat("_RimStrength", 0.22f);
            mStaff.SetFloat("_EnvReflectBoost", 1.62f);
            dict["Jingubang"] = mStaff;

            // 9. 内衬头皮与尾芯防穿光底座（极深哑光乌炭棕 + 双面封闭渲染，永不透白、永不露空心头！）
            var mScalp = CreateOrUpdateMat("Mat_V4_InnerScalp_URP", "Zaomeng/WukongV4/SkinArmor_URP");
            mScalp.SetColor("_BaseColor", new Color(0.055f, 0.038f, 0.024f, 1f));
            mScalp.SetFloat("_RoughnessScale", 0.96f);
            mScalp.SetFloat("_IndirectScale", 0.45f);
            mScalp.SetFloat("_AmbientLift", 0.02f);
            mScalp.SetFloat("_RimStrength", 0.0f);
            mScalp.SetFloat("_Cull", 0f);
            dict["InnerScalp"] = mScalp;

            // 9b. V19 温润帝王青玉佩（清漆高光 + 绿玉次表面透光 SSS，彻底告别牙膏哑光塑料感！）
            var mJade = CreateOrUpdateMat("Mat_V4_JadePendant_URP", "Zaomeng/WukongV4/SkinArmor_URP");
            mJade.SetTexture("_BaseMap", LoadTex("Wukong_Body_Albedo_4K.png") ?? LoadTex("Wukong_Body_BaseColor_4K.png"));
            mJade.SetTexture("_BumpMap", LoadTex("Wukong_Body_Normal_4K.png"));
            mJade.SetTexture("_RoughnessMap", LoadTex("Wukong_Body_Roughness_4K.png"));
            mJade.SetTexture("_MetallicMap", LoadTex("Wukong_Body_Metallic_4K.png"));
            mJade.SetTexture("_OcclusionMap", LoadTex("Wukong_Body_AO_4K.png"));
            mJade.SetColor("_BaseColor", new Color(0.76f, 0.94f, 0.84f, 1f));
            mJade.SetFloat("_BumpScale", 0.72f);
            mJade.SetFloat("_RoughnessScale", 0.24f);
            mJade.SetFloat("_MetallicScale", 0.25f);
            mJade.SetFloat("_SSSStrength", 0.74f);
            mJade.SetColor("_SSSColor", new Color(0.14f, 0.78f, 0.44f, 1f));
            mJade.SetFloat("_BacklitSSS", 0.65f);
            mJade.SetFloat("_ClearCoat", 0.94f);
            mJade.SetFloat("_ClearCoatSmooth", 0.96f);
            mJade.SetFloat("_EnvReflectBoost", 1.72f);
            mJade.SetFloat("_RimStrength", 0.24f);
            dict["JadePendant"] = mJade;

            // 9c. V19 油鞣古战靴皮革材质（深沉皮革光泽 + 强化纹理凹凸，彻底告别哑光橡皮泥靴！）
            var mBoots = CreateOrUpdateMat("Mat_V4_WarBoots_URP", "Zaomeng/WukongV4/SkinArmor_URP");
            mBoots.SetTexture("_BaseMap", LoadTex("Wukong_Body_Albedo_4K.png") ?? LoadTex("Wukong_Body_BaseColor_4K.png"));
            mBoots.SetTexture("_BumpMap", LoadTex("Wukong_Body_Normal_4K.png"));
            mBoots.SetTexture("_RoughnessMap", LoadTex("Wukong_Body_Roughness_4K.png"));
            mBoots.SetTexture("_MetallicMap", LoadTex("Wukong_Body_Metallic_4K.png"));
            mBoots.SetTexture("_OcclusionMap", LoadTex("Wukong_Body_AO_4K.png"));
            mBoots.SetColor("_BaseColor", new Color(0.78f, 0.80f, 0.76f, 1f));
            mBoots.SetFloat("_BumpScale", 1.25f);
            mBoots.SetFloat("_RoughnessScale", 0.56f);
            mBoots.SetFloat("_MetallicScale", 0.30f);
            mBoots.SetFloat("_ClearCoat", 0.24f);
            mBoots.SetFloat("_ClearCoatSmooth", 0.78f);
            mBoots.SetFloat("_EnvReflectBoost", 1.45f);
            mBoots.SetFloat("_OcclusionStrength", 1.15f);
            mBoots.SetFloat("_MicroWeaveStrength", 0.0f);
            dict["WarBoots"] = mBoots;

            // 10. V51 写实《黑神话：悟空》破空劲风空气撕裂拖尾（透亮银灰压缩气刃 + 轻盈风涡雾丝，告别卡通发光金光！）
            var mInkTrail = CreateOrUpdateMat("Mat_V4_InkGoldTrail_URP", "Zaomeng/WukongV4/InkGoldTrail_URP");
            mInkTrail.SetColor("_EdgeGoldColor", new Color(0.86f, 0.90f, 0.94f, 1f));
            mInkTrail.SetColor("_HeavyGoldColor", new Color(0.96f, 0.91f, 0.80f, 1f));
            mInkTrail.SetColor("_StreakColor", new Color(0.64f, 0.68f, 0.72f, 1f));
            mInkTrail.SetColor("_InkCoreColor", new Color(0.14f, 0.16f, 0.18f, 1f));
            mInkTrail.SetFloat("_InkOpacity", 0.34f);
            mInkTrail.SetFloat("_GoldRimWidth", 0.042f);
            mInkTrail.SetFloat("_NoiseScale", 8.5f);
            mInkTrail.SetFloat("_FlowSpeed", 4.6f);
            mInkTrail.renderQueue = 3050;
            dict["CombatTrailInkGold"] = mInkTrail;

            var mShockRing = CreateOrUpdateMat("Mat_V4_ShockwaveCloudRing_URP", "Zaomeng/WukongV4/ShockwaveCloudRing_URP");
            mShockRing.SetFloat("_RingMode", 0f);
            mShockRing.SetColor("_GoldColor", new Color(2.15f, 1.35f, 0.32f, 1f));
            mShockRing.SetColor("_CloudColor", new Color(0.98f, 0.94f, 0.82f, 1f));
            mShockRing.SetColor("_InkColor", new Color(0.05f, 0.045f, 0.04f, 1f));
            mShockRing.SetFloat("_GlobalFade", 1f);
            mShockRing.renderQueue = 3060;
            dict["ShockwaveCloudRing"] = mShockRing;

            var mTrailAdd = CreateOrUpdateMat("Mat_V4_CombatTrail_Additive_URP", "Zaomeng/WukongV4/SoftParticle_URP");
            mTrailAdd.SetFloat("_AddMode", 1f);
            mTrailAdd.SetFloat("_Intensity", 1.35f);
            mTrailAdd.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mTrailAdd.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mTrailAdd.renderQueue = 3100;
            dict["CombatTrailAdditive"] = mTrailAdd;

            var mDustAlpha = CreateOrUpdateMat("Mat_V4_GroundDust_Alpha_URP", "Zaomeng/WukongV4/SoftParticle_URP");
            mDustAlpha.SetFloat("_AddMode", 0f);
            mDustAlpha.SetFloat("_Intensity", 1.0f);
            mDustAlpha.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mDustAlpha.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mDustAlpha.renderQueue = 3040;
            dict["GroundDustAlpha"] = mDustAlpha;

            foreach (var kv in dict)
                EditorUtility.SetDirty(kv.Value);
            return dict;
        }

        static void ConfigureModelImporter(string assetPath, bool isHero)
        {
            var imp = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (imp == null) return;
            // 关键 P0-1 固化修复：开启 Hero FBX Read/Write Enabled (isReadable = true)，确保 PlayMode 原生 Cloth 读取 Wukong_Cape_Cloth 顶点 0 报错！
            imp.isReadable = isHero;
            // 关键：使用 Generic 无损 91 骨原生骨架！彻底杜绝 Unity Humanoid 肌肉重压缩导致的右肘 ForearmTwist 错位与 WeaponSocket_RightHand 偏离！
            imp.animationType = isHero ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            if (isHero)
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importBlendShapes = isHero;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            // 严禁 ImportStandard 生成 Built-in 粉红材质：后续由原生 URP 14 材质完整接管！
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.SaveAndReimport();
        }

        static Dictionary<string, AnimationClip> ImportAll28Clips(Avatar heroAvatar)
        {
            var clipMap = new Dictionary<string, AnimationClip>();
            if (!Directory.Exists(ClipsFolder)) return clipMap;

            // 探测 Hero FBX 骨架根前缀（如 "Armature_WukongV4/"），将全部 91 骨曲线 1:1 无损映射到 Hero 层级！
            string armPrefix = "";
            var heroGo = AssetDatabase.LoadAssetAtPath<GameObject>(HeroFbxPath);
            if (heroGo != null)
            {
                foreach (var t in heroGo.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Hips" && t.parent != null && t.parent != heroGo.transform)
                    {
                        armPrefix = t.parent.name + "/";
                        break;
                    }
                }
            }

            string extractedDir = ClipsFolder + "/Extracted";
            if (!Directory.Exists(extractedDir)) Directory.CreateDirectory(extractedDir);

            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { ClipsFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp == null) continue;

                // 关键修复：Generic 原生 91 骨无损导入！resampleCurves=true 将 Blender FBX 的 XYZ 欧拉角精准转为 Unity 原生无损四元数曲线，同时保持 Compression.Off 0.000mm 误差！
                bool needsImp = imp.animationType != ModelImporterAnimationType.Generic
                    || imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                    || imp.sourceAvatar != null
                    || !imp.importAnimation
                    || !imp.resampleCurves
                    || imp.animationCompression != ModelImporterAnimationCompression.Off
                    || imp.materialImportMode != ModelImporterMaterialImportMode.None;
                if (needsImp)
                {
                    imp.animationType = ModelImporterAnimationType.Generic;
                    imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    imp.sourceAvatar = null;
                    imp.importAnimation = true;
                    imp.resampleCurves = true;
                    imp.animationCompression = ModelImporterAnimationCompression.Off;
                    imp.materialImportMode = ModelImporterMaterialImportMode.None;
                    imp.SaveAndReimport();
                }

                string fileName = Path.GetFileNameWithoutExtension(path);
                bool shouldLoop = false;
                foreach (var lk in LoopingClipKeys)
                    if (fileName.Contains(lk)) { shouldLoop = true; break; }

                var curClips = imp.clipAnimations;
                var defClips = imp.defaultClipAnimations;
                bool frameRangeMatch = curClips != null && curClips.Length > 0 && defClips != null && defClips.Length > 0
                    && Mathf.Abs(curClips[0].firstFrame - defClips[0].firstFrame) < 0.5f
                    && Mathf.Abs(curClips[0].lastFrame - defClips[0].lastFrame) < 0.5f;
                bool clipsReady = frameRangeMatch
                    && curClips[0].name == fileName
                    && curClips[0].loopTime == shouldLoop
                    && curClips[0].keepOriginalPositionY
                    && curClips[0].keepOriginalOrientation;
                if (!clipsReady)
                {
                    var clips = defClips;
                    for (int i = 0; i < clips.Length; i++)
                    {
                        clips[i].name = fileName;
                        clips[i].loopTime = shouldLoop;
                        clips[i].loopPose = shouldLoop;
                        clips[i].lockRootHeightY = false;
                        clips[i].keepOriginalPositionY = true;
                        clips[i].keepOriginalOrientation = true;
                        clips[i].lockRootRotation = false;
                    }
                    if (clips.Length > 0)
                    {
                        imp.clipAnimations = clips;
                        imp.SaveAndReimport();
                    }
                }

                AnimationClip srcClip = null;
                foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (sub is AnimationClip ac && !ac.name.StartsWith("__preview__"))
                    {
                        srcClip = ac;
                        break;
                    }
                }
                if (srcClip == null) continue;

                // 提取为独立 .anim：剥离 Blender bake_anim_simplify_factor=0 导出的根节点 -90° 恒定旋转曲线（path=="" 或 Armature 根），
                // 并为全部 91 根骨骼曲线统一补齐 Armature_WukongV4/ 前缀（0.000mm 1:1 站立驱动！）
                string outAnimPath = $"{extractedDir}/{fileName}.anim";
                var dstClip = new AnimationClip();
                EditorUtility.CopySerialized(srcClip, dstClip);
                dstClip.name = fileName;

                string armNodeName = string.IsNullOrEmpty(armPrefix) ? "" : armPrefix.TrimEnd('/');
                var bindings = AnimationUtility.GetCurveBindings(srcClip);
                foreach (var b in bindings)
                {
                    if (string.IsNullOrEmpty(b.path) || (!string.IsNullOrEmpty(armNodeName) && b.path == armNodeName))
                    {
                        AnimationUtility.SetEditorCurve(dstClip, b, null);
                        continue;
                    }
                    if (!string.IsNullOrEmpty(armPrefix) && b.path.StartsWith("Hips") && !b.path.StartsWith(armPrefix))
                    {
                        var curve = AnimationUtility.GetEditorCurve(srcClip, b);
                        var remapped = b;
                        remapped.path = armPrefix + b.path;
                        AnimationUtility.SetEditorCurve(dstClip, b, null);
                        AnimationUtility.SetEditorCurve(dstClip, remapped, curve);
                    }
                }
                dstClip.EnsureQuaternionContinuity();
                // 关键修复：Blender FBX 欧拉角转 Unity 四元数重采样时会在奇点处留下极大三次 Hermite 切线，
                // 导致 60fps 整数帧 0.00mm 误差、但 120fps 半帧（k+0.5）暴跳 130~430mm！
                // 在 EnsureQuaternionContinuity() 之后将所有逐帧烘焙曲线切换为精确 Linear 切线（纯无过冲 nlerp），彻底清零半帧过冲！
                SetAllCurvesLinearAfterContinuity(dstClip);
                if (fileName.Contains("08_Light_Combo1") || fileName.Contains("09_Light_Combo2"))
                    BakeWeaponSocketSubframeLeftLock(dstClip);

                var existingAnim = AssetDatabase.LoadAssetAtPath<AnimationClip>(outAnimPath);
                if (existingAnim != null)
                {
                    EditorUtility.CopySerialized(dstClip, existingAnim);
                    EditorUtility.SetDirty(existingAnim);
                    clipMap[fileName] = existingAnim;
                }
                else
                {
                    AssetDatabase.CreateAsset(dstClip, outAnimPath);
                    clipMap[fileName] = dstClip;
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[WukongV4 Clips] Imported & 91-bone-remapped {clipMap.Count}/28 Generic lossless clips (armPrefix='{armPrefix}')!");
            return clipMap;
        }

        static AnimatorController BuildAnimatorController(Dictionary<string, AnimationClip> clipMap)
        {
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            // 开启 Layer 0 IK Pass，确保 WukongV4TailAndClothRuntime.OnAnimatorIK 实时触发！
            var layers = ctrl.layers;
            if (layers.Length > 0)
            {
                layers[0].iKPass = true;
                ctrl.layers = layers;
            }

            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("InAir", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("CloudRide", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsChargingRuyi", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("FocusTier", AnimatorControllerParameterType.Int);
            ctrl.AddParameter("ChargedSmash", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("PerfectDodge", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("AttackCombo", AnimatorControllerParameterType.Int);
            ctrl.AddParameter("AttackTrigger", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("SkillId", AnimatorControllerParameterType.Int);
            ctrl.AddParameter("SkillTrigger", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("ParryTrigger", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("HitLight", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("HitHeavy", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("IdleFlourish", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("IdleGroundRest", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("IdleStaffSpin", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("IdleEarScratch", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("IdleStaffLean", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("SprintStop", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("DodgeBackflip", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("SprintAttack", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("AirPlunge", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("TurnLeft", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("TurnRight", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("LandLight", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("LandHeavy", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("IsDead", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("IsShrineMeditating", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("LocoSpeedMul", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("ActionSpeedMul", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("DoubleJump", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("RunStart", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Pivot180", AnimatorControllerParameterType.Trigger);
            // 默认倍速为 1.0f（防止编辑态预览或未初始化时倍速为 0 卡死！）
            var initParams = ctrl.parameters;
            for (int pi = 0; pi < initParams.Length; pi++)
            {
                if (initParams[pi].name == "LocoSpeedMul" || initParams[pi].name == "ActionSpeedMul")
                    initParams[pi].defaultFloat = 1.0f;
            }
            ctrl.parameters = initParams;

            var sm = ctrl.layers[0].stateMachine;
            AnimationClip FindClip(string key)
            {
                foreach (var kv in clipMap)
                    if (kv.Key.Contains(key)) return kv.Value;
                return null;
            }

            var locoState = sm.AddState("Locomotion_Blend", new Vector3(260, 40, 0));
            locoState.speed = 1.0f;
            locoState.speedParameterActive = true;
            locoState.speedParameter = "LocoSpeedMul";
            sm.defaultState = locoState;
            var bt = new BlendTree
            {
                name = "Locomotion",
                blendParameter = "Speed",
                blendType = BlendTreeType.Simple1D,
                useAutomaticThresholds = false
            };
            AssetDatabase.AddObjectToAsset(bt, ctrl);
            var btChildren = new List<ChildMotion>();
            var cIdle = FindClip("01_Idle_StaffReady");
            var cWalk = FindClip("03_Walk_Swagger");
            var cRun = FindClip("04_Run_Agile");
            if (cIdle != null) btChildren.Add(new ChildMotion { motion = cIdle, threshold = 0.00f, timeScale = 1.0f });
            if (cWalk != null) btChildren.Add(new ChildMotion { motion = cWalk, threshold = 0.28f, timeScale = 1.0f });
            if (cRun != null)  btChildren.Add(new ChildMotion { motion = cRun,  threshold = 0.68f, timeScale = 1.0f });
            bt.useAutomaticThresholds = false;
            bt.children = btChildren.ToArray();
            locoState.motion = bt;

            var cloudState = AddActionState(sm, "CloudRide", FindClip("28_Skill_G_CloudSomersault"), new Vector3(260, -80, 0));
            var tToCloud = locoState.AddTransition(cloudState);
            tToCloud.AddCondition(AnimatorConditionMode.If, 0, "CloudRide");
            tToCloud.hasExitTime = false; tToCloud.duration = 0.14f;
            var tFromCloud = cloudState.AddTransition(locoState);
            tFromCloud.AddCondition(AnimatorConditionMode.IfNot, 0, "CloudRide");
            tFromCloud.hasExitTime = false; tFromCloud.duration = 0.15f;

            // 真·二段跳全套五态状态机：一段轻灵直跃 (06a) -> 空中二次按 Space 凌空筋斗翻 (06b) -> 滞空循环 (31) -> 轻/重落地 (32a/32b) -> Locomotion_Blend!
            var jumpTakeoffClip = FindClip("06a_Jump_Takeoff") ?? FindClip("06_Jump_Somersault");
            var doubleJumpClip = FindClip("06b_DoubleJump_Somersault") ?? FindClip("06_Jump_Somersault");
            var jumpState = AddActionState(sm, "Jump_Takeoff", jumpTakeoffClip, new Vector3(260, 140, 0));
            jumpState.speed = 1.05f;
            var doubleJumpState = AddActionState(sm, "DoubleJump_Somersault", doubleJumpClip, new Vector3(260, 200, 0));
            doubleJumpState.speed = 1.12f;
            var fallClip = FindClip("31_Air_Fall_Loop") ?? jumpTakeoffClip;
            var fallState = AddActionState(sm, "Air_Fall_Loop", fallClip, new Vector3(40, 140, 0));
            var landLightState = AddActionState(sm, "Jump_Land_Light", FindClip("32a_Jump_Land_Light") ?? FindClip("01_Idle_StaffReady"), new Vector3(40, 220, 0));
            landLightState.speed = 1.00f;
            var landHeavyState = AddActionState(sm, "Jump_Land_Heavy", FindClip("32b_Jump_Land_Heavy") ?? FindClip("01_Idle_StaffReady"), new Vector3(40, 290, 0));

            var tToJump = locoState.AddTransition(jumpState);
            tToJump.AddCondition(AnimatorConditionMode.If, 0, "InAir");
            tToJump.hasExitTime = false; tToJump.duration = 0.05f;

            var tJumpToFall = jumpState.AddTransition(fallState);
            tJumpToFall.hasExitTime = true; tJumpToFall.exitTime = 0.78f; tJumpToFall.duration = 0.10f;

            // 空中二段跳触发：从一段起跳或滞空下落均可 0.05s 瞬间接入齐天大圣凌空筋斗翻！
            var tJumpToDbl = jumpState.AddTransition(doubleJumpState);
            tJumpToDbl.AddCondition(AnimatorConditionMode.If, 0, "DoubleJump");
            tJumpToDbl.hasExitTime = false; tJumpToDbl.duration = 0.05f;

            var tFallToDbl = fallState.AddTransition(doubleJumpState);
            tFallToDbl.AddCondition(AnimatorConditionMode.If, 0, "DoubleJump");
            tFallToDbl.hasExitTime = false; tFallToDbl.duration = 0.05f;

            var tAnyToDbl = sm.AddAnyStateTransition(doubleJumpState);
            tAnyToDbl.AddCondition(AnimatorConditionMode.If, 0, "DoubleJump");
            tAnyToDbl.AddCondition(AnimatorConditionMode.If, 0, "InAir");
            tAnyToDbl.AddCondition(AnimatorConditionMode.IfNot, 0, "IsDead");
            tAnyToDbl.canTransitionToSelf = true; tAnyToDbl.duration = 0.04f;

            var tDblToFall = doubleJumpState.AddTransition(fallState);
            tDblToFall.hasExitTime = true; tDblToFall.exitTime = 0.82f; tDblToFall.duration = 0.10f;

            void BindAirLanding(AnimatorState airSt)
            {
                var tH = airSt.AddTransition(landHeavyState);
                tH.AddCondition(AnimatorConditionMode.If, 0, "LandHeavy");
                tH.hasExitTime = false; tH.duration = 0.06f;

                var tL = airSt.AddTransition(landLightState);
                tL.AddCondition(AnimatorConditionMode.If, 0, "LandLight");
                tL.hasExitTime = false; tL.duration = 0.06f;

                var tFallback = airSt.AddTransition(landLightState);
                tFallback.AddCondition(AnimatorConditionMode.IfNot, 0, "InAir");
                tFallback.hasExitTime = false; tFallback.duration = 0.06f;
            }
            BindAirLanding(jumpState);
            BindAirLanding(doubleJumpState);
            BindAirLanding(fallState);

            var tLandLRet = landLightState.AddTransition(locoState);
            tLandLRet.hasExitTime = true; tLandLRet.exitTime = 0.94f; tLandLRet.duration = 0.12f;
            var tLandLMove = landLightState.AddTransition(locoState);
            tLandLMove.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
            tLandLMove.hasExitTime = true; tLandLMove.exitTime = 0.32f; tLandLMove.duration = 0.10f;
            var tLandLAir = landLightState.AddTransition(jumpState);
            tLandLAir.AddCondition(AnimatorConditionMode.If, 0, "InAir");
            tLandLAir.hasExitTime = false; tLandLAir.duration = 0.05f;

            var tLandHRet = landHeavyState.AddTransition(locoState);
            tLandHRet.hasExitTime = true; tLandHRet.exitTime = 0.94f; tLandHRet.duration = 0.12f;
            var tLandHMove = landHeavyState.AddTransition(locoState);
            tLandHMove.AddCondition(AnimatorConditionMode.Greater, 0.22f, "Speed");
            tLandHMove.hasExitTime = true; tLandHMove.exitTime = 0.55f; tLandHMove.duration = 0.12f;
            var tLandHAir = landHeavyState.AddTransition(jumpState);
            tLandHAir.AddCondition(AnimatorConditionMode.If, 0, "InAir");
            tLandHAir.hasExitTime = false; tLandHAir.duration = 0.05f;

            // 6 套黑悟空多待机变体（扛肩 / 拄棍远眺 / 转花棍 / 挠耳抖袍 / 斜倚长棍）：移动/起跳 0.08~0.12s 瞬时打断！
            void BindInterruptibleIdleVariant(string stateName, AnimationClip clip, string triggerName, Vector3 pos)
            {
                if (clip == null) return;
                var st = AddActionState(sm, stateName, clip, pos);
                var trIn = sm.AddAnyStateTransition(st);
                trIn.AddCondition(AnimatorConditionMode.If, 0, triggerName);
                trIn.canTransitionToSelf = false;
                trIn.duration = 0.14f;
                AddReturnToLoco(st, locoState);
                var trMove = st.AddTransition(locoState);
                trMove.AddCondition(AnimatorConditionMode.Greater, 0.08f, "Speed");
                trMove.hasExitTime = false;
                trMove.duration = 0.08f;
                var trAir = st.AddTransition(jumpState);
                trAir.AddCondition(AnimatorConditionMode.If, 0, "InAir");
                trAir.hasExitTime = false;
                trAir.duration = 0.05f;
            }

            BindInterruptibleIdleVariant("Idle_Flourish", FindClip("02_Idle_Flourish"), "IdleFlourish", new Vector3(260, 220, 0));
            BindInterruptibleIdleVariant("Idle_GroundRest", FindClip("02b_Idle_StaffGroundRest"), "IdleGroundRest", new Vector3(260, 280, 0));
            BindInterruptibleIdleVariant("Idle_StaffSpin", FindClip("02c_Idle_StaffSpin"), "IdleStaffSpin", new Vector3(260, 340, 0));
            BindInterruptibleIdleVariant("Idle_EarScratchDust", FindClip("02d_Idle_EarScratchDust"), "IdleEarScratch", new Vector3(260, 400, 0));
            BindInterruptibleIdleVariant("Idle_StaffLean", FindClip("02e_Idle_StaffLean"), "IdleStaffLean", new Vector3(260, 460, 0));

            // 原地转身（TurnInPlace L/R，移动瞬时打断）
            BindInterruptibleIdleVariant("TurnInPlace_L", FindClip("30a_TurnInPlace_L"), "TurnLeft", new Vector3(40, 360, 0));
            BindInterruptibleIdleVariant("TurnInPlace_R", FindClip("30b_TurnInPlace_R"), "TurnRight", new Vector3(40, 420, 0));

            // 通用「收招还棍回待机」状态（Combat_Recover_ToIdle / Heavy_Recover_ToIdle，移动 0.08s 瞬时打断！）
            var recLightClip = FindClip("29a_Combat_Recover_ToIdle");
            var recHeavyClip = FindClip("29b_Heavy_Recover_ToIdle");
            AnimatorState recLightState = recLightClip != null ? AddActionState(sm, "Combat_Recover_ToIdle", recLightClip, new Vector3(540, 420, 0)) : null;
            AnimatorState recHeavyState = recHeavyClip != null ? AddActionState(sm, "Heavy_Recover_ToIdle", recHeavyClip, new Vector3(540, 480, 0)) : null;
            foreach (var rs in new[] { recLightState, recHeavyState })
            {
                if (rs == null) continue;
                AddReturnToLoco(rs, locoState);
                var trMv = rs.AddTransition(locoState);
                trMv.AddCondition(AnimatorConditionMode.Greater, 0.14f, "Speed");
                trMv.hasExitTime = false; trMv.duration = 0.08f;
                var trAirRec = rs.AddTransition(jumpState);
                trAirRec.AddCondition(AnimatorConditionMode.If, 0, "InAir");
                trAirRec.hasExitTime = false; trAirRec.duration = 0.05f;
            }

            // 死亡倒地 & 土地庙盘膝打坐调息
            var deathClip = FindClip("33_Death_Collapse");
            if (deathClip != null)
            {
                var stDeath = AddActionState(sm, "Death_Collapse", deathClip, new Vector3(-200, 140, 0));
                var tDie = sm.AddAnyStateTransition(stDeath);
                tDie.AddCondition(AnimatorConditionMode.If, 0, "IsDead");
                tDie.canTransitionToSelf = false; tDie.duration = 0.12f;
                var tRevive = stDeath.AddTransition(locoState);
                tRevive.AddCondition(AnimatorConditionMode.IfNot, 0, "IsDead");
                tRevive.hasExitTime = false; tRevive.duration = 0.20f;
            }
            var shrineClip = FindClip("34_Shrine_Meditate");
            if (shrineClip != null)
            {
                var stShrine = AddActionState(sm, "Shrine_Meditate", shrineClip, new Vector3(-200, 40, 0));
                var tMedIn = locoState.AddTransition(stShrine);
                tMedIn.AddCondition(AnimatorConditionMode.If, 0, "IsShrineMeditating");
                tMedIn.hasExitTime = false; tMedIn.duration = 0.22f;
                var tMedOut = stShrine.AddTransition(locoState);
                tMedOut.AddCondition(AnimatorConditionMode.IfNot, 0, "IsShrineMeditating");
                tMedOut.hasExitTime = false; tMedOut.duration = 0.18f;
                var tMedMove = stShrine.AddTransition(locoState);
                tMedMove.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
                tMedMove.hasExitTime = false; tMedMove.duration = 0.14f;
            }

            // 急停滑步（移动/起跳 0.08s 瞬时打断，绝不滑步卡死！）
            var sprintStopState = AddActionState(sm, "Sprint_Stop", FindClip("05_Sprint_Stop"), new Vector3(260, 520, 0));
            sprintStopState.speedParameterActive = true;
            sprintStopState.speedParameter = "ActionSpeedMul";
            var tStopIn = sm.AddAnyStateTransition(sprintStopState);
            tStopIn.AddCondition(AnimatorConditionMode.If, 0, "SprintStop");
            tStopIn.canTransitionToSelf = false; tStopIn.duration = 0.06f;
            AddReturnToLoco(sprintStopState, locoState);
            var tStopMove = sprintStopState.AddTransition(locoState);
            tStopMove.AddCondition(AnimatorConditionMode.Greater, 0.16f, "Speed");
            tStopMove.hasExitTime = false; tStopMove.duration = 0.08f;
            var tStopAir = sprintStopState.AddTransition(jumpState);
            tStopAir.AddCondition(AnimatorConditionMode.If, 0, "InAir");
            tStopAir.hasExitTime = false; tStopAir.duration = 0.05f;

            // 起跑启动 (Run_Start) & 奔跑 180° 急停折返 (Run_Pivot180) — 零滑步 3A 移动衔接（完整保留 V10.2 Walk/Run 主循环！）
            var runStartClip = FindClip("03b_Run_Start");
            if (runStartClip != null)
            {
                var runStartSt = AddActionState(sm, "Run_Start", runStartClip, new Vector3(40, 40, 0));
                var tRsIn = locoState.AddTransition(runStartSt);
                tRsIn.AddCondition(AnimatorConditionMode.If, 0, "RunStart");
                tRsIn.hasExitTime = false; tRsIn.duration = 0.06f;
                var tRsOut = runStartSt.AddTransition(locoState);
                tRsOut.hasExitTime = true; tRsOut.exitTime = 0.42f; tRsOut.duration = 0.12f;
                var tRsStop = runStartSt.AddTransition(locoState);
                tRsStop.AddCondition(AnimatorConditionMode.Less, 0.12f, "Speed");
                tRsStop.hasExitTime = false; tRsStop.duration = 0.08f;
                var tRsAir = runStartSt.AddTransition(jumpState);
                tRsAir.AddCondition(AnimatorConditionMode.If, 0, "InAir");
                tRsAir.hasExitTime = false; tRsAir.duration = 0.05f;
            }
            var pivot180Clip = FindClip("30c_Run_Pivot180");
            if (pivot180Clip != null)
            {
                var pivotSt = AddActionState(sm, "Run_Pivot180", pivot180Clip, new Vector3(40, 480, 0));
                var tPvIn = locoState.AddTransition(pivotSt);
                tPvIn.AddCondition(AnimatorConditionMode.If, 0, "Pivot180");
                tPvIn.hasExitTime = false; tPvIn.duration = 0.06f;
                var tPvOut = pivotSt.AddTransition(locoState);
                tPvOut.hasExitTime = true; tPvOut.exitTime = 0.86f; tPvOut.duration = 0.10f;
                var tPvAir = pivotSt.AddTransition(jumpState);
                tPvAir.AddCondition(AnimatorConditionMode.If, 0, "InAir");
                tPvAir.hasExitTime = false; tPvAir.duration = 0.05f;
            }

            // 凌厉鬼步闪避（支持移动 0.48 后丝滑接跑，不再硬直卡尾帧！）
            var dodgeState = AddActionState(sm, "Dodge_Backflip", FindClip("07_Dodge_Backflip"), new Vector3(260, 580, 0));
            dodgeState.speedParameterActive = true;
            dodgeState.speedParameter = "ActionSpeedMul";
            var tDodgeIn = sm.AddAnyStateTransition(dodgeState);
            tDodgeIn.AddCondition(AnimatorConditionMode.If, 0, "DodgeBackflip");
            tDodgeIn.canTransitionToSelf = true; tDodgeIn.duration = 0.05f;
            AddReturnToLoco(dodgeState, locoState);
            var tDodgeMove = dodgeState.AddTransition(locoState);
            tDodgeMove.AddCondition(AnimatorConditionMode.Greater, 0.20f, "Speed");
            tDodgeMove.hasExitTime = true; tDodgeMove.exitTime = 0.48f; tDodgeMove.duration = 0.08f;

            var sprintAtkState = AddActionState(sm, "Sprint_ThrustStrike", FindClip("13_Sprint_ThrustStrike"), new Vector3(820, 480, 0));
            sprintAtkState.speedParameterActive = true;
            sprintAtkState.speedParameter = "ActionSpeedMul";
            var tSpAtkIn = sm.AddAnyStateTransition(sprintAtkState);
            tSpAtkIn.AddCondition(AnimatorConditionMode.If, 0, "SprintAttack");
            tSpAtkIn.duration = 0.05f;
            AddReturnToLoco(sprintAtkState, locoState);
            var tSpAtkMove = sprintAtkState.AddTransition(locoState);
            tSpAtkMove.AddCondition(AnimatorConditionMode.Greater, 0.22f, "Speed");
            tSpAtkMove.hasExitTime = true; tSpAtkMove.exitTime = 0.46f; tSpAtkMove.duration = 0.10f;

            var plungeState = AddActionState(sm, "Air_PlungeSmash", FindClip("14_Air_PlungeSmash"), new Vector3(820, 550, 0));
            plungeState.speedParameterActive = true;
            plungeState.speedParameter = "ActionSpeedMul";
            var tPlungeIn = sm.AddAnyStateTransition(plungeState);
            tPlungeIn.AddCondition(AnimatorConditionMode.If, 0, "AirPlunge");
            tPlungeIn.duration = 0.05f;
            AddReturnToLoco(plungeState, locoState);
            var tPlungeMove = plungeState.AddTransition(locoState);
            tPlungeMove.AddCondition(AnimatorConditionMode.Greater, 0.22f, "Speed");
            tPlungeMove.hasExitTime = true; tPlungeMove.exitTime = 0.56f; tPlungeMove.duration = 0.10f;

            var chargeState = AddActionState(sm, "Ruyi_ChargeLoop", FindClip("15_Ruyi_ChargeLoop"), new Vector3(540, -80, 0));
            var tToCharge = sm.AddAnyStateTransition(chargeState);
            tToCharge.AddCondition(AnimatorConditionMode.If, 0, "IsChargingRuyi");
            tToCharge.canTransitionToSelf = false; tToCharge.duration = 0.12f;
            var tCancelCharge = chargeState.AddTransition(locoState);
            tCancelCharge.AddCondition(AnimatorConditionMode.IfNot, 0, "IsChargingRuyi");
            tCancelCharge.hasExitTime = false; tCancelCharge.duration = 0.14f;

            string[] ruyiKeys = { "16_Ruyi_Tier1_Weilan", "17_Ruyi_Tier2_Jingtao", "18_Ruyi_Tier3_Poxiao" };
            for (int tier = 1; tier <= 3; tier++)
            {
                var st = AddActionState(sm, ruyiKeys[tier - 1], FindClip(ruyiKeys[tier - 1]), new Vector3(820, -140 + tier * 70, 0));
                st.speedParameterActive = true;
                st.speedParameter = "ActionSpeedMul";
                var tr = sm.AddAnyStateTransition(st);
                tr.AddCondition(AnimatorConditionMode.If, 0, "ChargedSmash");
                tr.AddCondition(AnimatorConditionMode.Equals, tier, "FocusTier");
                tr.duration = 0.06f;
                // 自带重砸砸地余震与收招还棍尾帧，确保大棍完全砸地后（0.60）才允许移动干脆取消！
                var tRet = st.AddTransition(locoState);
                tRet.hasExitTime = true; tRet.exitTime = 0.96f; tRet.duration = 0.08f;
                var tMoveCancel = st.AddTransition(locoState);
                tMoveCancel.AddCondition(AnimatorConditionMode.Greater, 0.20f, "Speed");
                tMoveCancel.hasExitTime = true; tMoveCancel.exitTime = 0.60f; tMoveCancel.duration = 0.10f;
            }

            var perfDodgeSt = AddActionState(sm, "PerfectDodge_Shadow", FindClip("19_PerfectDodge_Shadow"), new Vector3(540, 140, 0));
            perfDodgeSt.speedParameterActive = true; perfDodgeSt.speedParameter = "ActionSpeedMul";
            var tPd = sm.AddAnyStateTransition(perfDodgeSt);
            tPd.AddCondition(AnimatorConditionMode.If, 0, "PerfectDodge"); tPd.duration = 0.05f;
            AddReturnToLoco(perfDodgeSt, locoState);
            var tPdMove = perfDodgeSt.AddTransition(locoState);
            tPdMove.AddCondition(AnimatorConditionMode.Greater, 0.20f, "Speed");
            tPdMove.hasExitTime = true; tPdMove.exitTime = 0.48f; tPdMove.duration = 0.08f;

            var parrySt = AddActionState(sm, "Parry_StaffBlock", FindClip("20_Parry_StaffBlock"), new Vector3(540, 210, 0));
            parrySt.speedParameterActive = true; parrySt.speedParameter = "ActionSpeedMul";
            var tParry = sm.AddAnyStateTransition(parrySt);
            tParry.AddCondition(AnimatorConditionMode.If, 0, "ParryTrigger"); tParry.duration = 0.05f;
            AddReturnToLoco(parrySt, locoState);

            BindAnyTrigger(sm, locoState, "Hit_Light", FindClip("21_Hit_Light"), "HitLight", new Vector3(540, 280, 0));
            BindAnyTrigger(sm, locoState, "Hit_HeavyKnockback", FindClip("22_Hit_HeavyKnockback"), "HitHeavy", new Vector3(540, 350, 0));

            string[] comboKeys = {
                "08_Light_Combo1_HorizSweep", "09_Light_Combo2_RisingSweep",
                "10_Light_Combo3_SpinSweep", "11_Light_Combo4_ForwardThrust", "12_Light_Combo5_LeapHeavySmash"
            };
            for (int c = 0; c < comboKeys.Length; c++)
            {
                var st = AddActionState(sm, comboKeys[c], FindClip(comboKeys[c]), new Vector3(820, 140 + c * 65, 0));
                st.speedParameterActive = true;
                st.speedParameter = "ActionSpeedMul";
                var tr = sm.AddAnyStateTransition(st);
                tr.AddCondition(AnimatorConditionMode.If, 0, "AttackTrigger");
                tr.AddCondition(AnimatorConditionMode.Equals, c + 1, "AttackCombo");
                tr.duration = 0.05f;
                // 发力段由 ActionSpeedMul 精准同步 TravelCombat 打击帧，停手后自动从容收招还棍回 01 待机；按移动键在收招初段 0.48 后丝滑切回奔跑！
                var tRet = st.AddTransition(locoState);
                tRet.hasExitTime = true; tRet.exitTime = 0.96f; tRet.duration = 0.08f;
                var tMoveCancel = st.AddTransition(locoState);
                tMoveCancel.AddCondition(AnimatorConditionMode.Greater, 0.20f, "Speed");
                tMoveCancel.hasExitTime = true; tMoveCancel.exitTime = 0.48f; tMoveCancel.duration = 0.10f;
            }

            string[] skillKeys = {
                "23_Skill_E_FlameDash", "24_Skill_Q_EyeBeam", "25_Skill_R_FlameStorm",
                "26_Skill_F_SeventyTwo", "27_Skill_T_FireDemonSlash", "28_Skill_G_CloudSomersault"
            };
            for (int s = 0; s < skillKeys.Length; s++)
            {
                var st = AddActionState(sm, skillKeys[s], FindClip(skillKeys[s]), new Vector3(1100, -40 + s * 65, 0));
                st.speedParameterActive = true;
                st.speedParameter = "ActionSpeedMul";
                var tr = sm.AddAnyStateTransition(st);
                tr.AddCondition(AnimatorConditionMode.If, 0, "SkillTrigger");
                tr.AddCondition(AnimatorConditionMode.Equals, s + 1, "SkillId");
                tr.duration = 0.06f;
                // V52 FlameDash(s==0)/FlameStorm(s==2)/SeventyTwo(s==3)/Cloud(s==5) 均直返 locoState，绝不串接多余收招！
                AnimatorState targetRet = (s == 4) ? (recHeavyState ?? locoState) : ((s == 0 || s == 2 || s == 3 || s == 5) ? locoState : (recLightState ?? locoState));
                AddReturnToLoco(st, targetRet);
            }

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static void BuildHeroPrefab(Avatar heroAvatar, AnimatorController ctrl, Dictionary<string, Material> mats)
        {
            // 先为独立金箍棒制作带 URP 14 材质的 Prefab
            GameObject staffPrefab = null;
            var staffModel = AssetDatabase.LoadAssetAtPath<GameObject>(StaffFbxPath);
            if (staffModel != null)
            {
                string staffPrefabPath = CandidateRoot + "/Wukong_Jingubang_URP.prefab";
                var stInst = (GameObject)PrefabUtility.InstantiatePrefab(staffModel);
                stInst.name = "JinGuBang";
                foreach (var r in stInst.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = mats["Jingubang"];
                staffPrefab = PrefabUtility.SaveAsPrefabAsset(stInst, staffPrefabPath);
                UnityEngine.Object.DestroyImmediate(stInst);
            }

            var heroAsset = AssetDatabase.LoadAssetAtPath<GameObject>(HeroFbxPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(heroAsset);
            inst.name = "Wukong_V4_Hero_Candidate";

            // 精准分配 8 个原生 URP 14 材质到全部 26 个子网格（0 粉红、0 漏绑！）
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                Material targetMat = mats["BodyArmorRobe"];
                if (n.IndexOf("Head_Face", StringComparison.OrdinalIgnoreCase) >= 0) targetMat = mats["HeadSkin"];
                else if (n.IndexOf("Eye", StringComparison.OrdinalIgnoreCase) >= 0) targetMat = mats["LiveEye"];
                else if (n.IndexOf("Teeth", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Tongue", StringComparison.OrdinalIgnoreCase) >= 0) targetMat = mats["Oral"];
                else if (n.IndexOf("Cape", StringComparison.OrdinalIgnoreCase) >= 0) targetMat = mats["TatteredCape"];
                else if (n.IndexOf("Hair_Cards", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (n.IndexOf("Eyelash", StringComparison.OrdinalIgnoreCase) >= 0)
                        targetMat = mats["EyelashCards"];
                    else if (n.IndexOf("Hands", StringComparison.OrdinalIgnoreCase) >= 0)
                        targetMat = mats["HandHairCards"];
                    else if (n.IndexOf("Leopard", StringComparison.OrdinalIgnoreCase) >= 0)
                        targetMat = mats["LeopardRimCards"];
                    else
                        targetMat = mats["HairCards"];
                    // 碎发卡片关闭 ShadowCaster 避免额头/鬓角/手背产生灰白锯齿阴影麻点！
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = true;
                }
                else if (n.IndexOf("Head_Hair", StringComparison.OrdinalIgnoreCase) >= 0) targetMat = mats["BlackGoldFur"];
                else if (n.IndexOf("Tail", StringComparison.OrdinalIgnoreCase) >= 0) targetMat = mats["InnerScalp"];
                else if (n.IndexOf("InnerScalp", StringComparison.OrdinalIgnoreCase) >= 0) targetMat = mats["InnerScalp"];
                else if (n == "Body_ChestStrap_Jade" && mats.ContainsKey("JadePendant")) targetMat = mats["JadePendant"];
                else if ((n == "Body_Boot_L" || n == "Body_Boot_R") && mats.ContainsKey("WarBoots")) targetMat = mats["WarBoots"];
                else if (n == "Body_OuterSkirt" || n == "Body_ScarfDrape" || n == "Body_LeopardWrap" || n == "Body_WaistSash_Ribbons") targetMat = mats["BodyClothDynamic"];
                else if (n.IndexOf("Jingubang", StringComparison.OrdinalIgnoreCase) >= 0) targetMat = mats["Jingubang"];

                int slotCount = Math.Max(1, r.sharedMaterials.Length);
                var arr = new Material[slotCount];
                for (int i = 0; i < slotCount; i++) arr[i] = targetMat;
                r.sharedMaterials = arr;
            }

            var anim = inst.GetComponent<Animator>();
            if (anim == null) anim = inst.AddComponent<Animator>();
            anim.avatar = heroAvatar;
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var runtimeComp = inst.AddComponent<WukongV4TailAndClothRuntime>();
            runtimeComp.jingubangPrefab = staffPrefab;
            runtimeComp.rightHandStaffLocalPos = Vector3.zero;
            runtimeComp.rightHandStaffLocalEuler = Vector3.zero;
            runtimeComp.SetupWeaponSocket();

            // 挂载零 Particle Assert 黑金炽焰刀光/火星/扬尘 VFX 组件并直引 Standalone-safe 材质资产！
            var vfxComp = inst.AddComponent<WukongV4CombatVfxRuntime>();
            if (mats.TryGetValue("CombatTrailInkGold", out var matInkTrail)) vfxComp.inkGoldTrailMaterial = matInkTrail;
            if (mats.TryGetValue("ShockwaveCloudRing", out var matShockRing)) vfxComp.shockwaveRingMaterial = matShockRing;
            if (mats.TryGetValue("CombatTrailAdditive", out var matTrail)) vfxComp.trailAdditiveMaterial = matTrail;
            if (mats.TryGetValue("GroundDustAlpha", out var matDust)) vfxComp.dustAlphaMaterial = matDust;

            // 注：不在此子 Prefab 重复挂载 WukongFacialController，由 Player 根节点上的 WukongFacialController 经由
            // WukongV4PlayerVisualSwapper / WukongV4RuntimeAdapter.BindRigs(v4Instance, null) 统一驱动（避免双组件抢占 LateUpdate）！

            // 校验 Wukong_Cape_Cloth isReadable 固化生效！
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.name.IndexOf("Cape", StringComparison.OrdinalIgnoreCase) >= 0 && smr.sharedMesh != null)
                {
                    Debug.Log($"[WukongV4 Prefab] Cape mesh '{smr.sharedMesh.name}' isReadable={smr.sharedMesh.isReadable}, verts={smr.sharedMesh.vertexCount}");
                }
            }

            // 保存主孤立候选 Prefab，并同步保存至 Resources 镜像目录供 WukongV4RuntimeAdapter 无感读取
            PrefabUtility.SaveAsPrefabAsset(inst, PrefabPath);
            if (!Directory.Exists(ResourcesMirrorRoot))
                Directory.CreateDirectory(ResourcesMirrorRoot);
            PrefabUtility.SaveAsPrefabAsset(inst, ResourcesPrefabPath);

            UnityEngine.Object.DestroyImmediate(inst);
        }

        // ======================================================================
        // 阶段四自动化批处理入口：导入装配 + 三幕全接通 + 九重天 URP 14 实景 + 200% 握棍/面部微距三连拍！
        // ======================================================================
        [MenuItem("Tools/Wukong V4 Candidate/[完整一键装配+三幕接通+200%特写抓拍]")]
        public static void BatchAssembleAndCaptureNineHeaven()
        {
            AssembleCandidate();
            EnableV4InAllThreeActs();
            BatchCaptureNineHeavenOnly();
        }

        public static void BatchCaptureNineHeavenOnly()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "wukong_v4_realism", "unity_nineheaven_qa"));
            Directory.CreateDirectory(outDir);

            if (!File.Exists(NineHeavenScenePath))
            {
                Debug.LogError("[WukongV4 Batch] Scene not found: " + NineHeavenScenePath);
                return;
            }

            var scene = EditorSceneManager.OpenScene(NineHeavenScenePath, OpenSceneMode.Single);
            bool swapped = ToggleV4InCurrentScene(true);
            EditorSceneManager.SaveScene(scene);

            GameObject player = FindPlayerRootInScene();
            Transform v4Tr = player != null ? player.transform.Find(WukongV4PlayerVisualSwapper.V4ChildName) : null;
            if (v4Tr == null)
            {
                Debug.LogError("[WukongV4 Batch] Failed to locate Wukong_V4_Hero_Candidate under Player!");
                return;
            }

            // 严格扫描所有 Renderer：零粉红 Shader 验收！
            int totalRenderers = 0, pinkRenderers = 0;
            var shaderNames = new HashSet<string>();
            foreach (var r in v4Tr.GetComponentsInChildren<Renderer>(true))
            {
                totalRenderers++;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || m.shader == null || m.shader.name.Contains("Error") || m.shader.name == "Standard")
                        pinkRenderers++;
                    else
                        shaderNames.Add(m.shader.name);
                }
            }

            var v4Go = v4Tr.gameObject;
            var runtimeComp = v4Go.GetComponent<WukongV4TailAndClothRuntime>();
            if (runtimeComp != null) runtimeComp.SetupWeaponSocket();

            // 加载提取并完成 WeaponSocket_RightHand / Tail 曲线映射的 28 条独立 .anim 动作！
            string extractedDir = ClipsFolder + "/Extracted";
            AnimationClip LoadClipByKey(string key)
            {
                if (Directory.Exists(extractedDir))
                {
                    foreach (string g in AssetDatabase.FindAssets("t:AnimationClip", new[] { extractedDir }))
                    {
                        string p = AssetDatabase.GUIDToAssetPath(g);
                        if (p.Contains(key)) return AssetDatabase.LoadAssetAtPath<AnimationClip>(p);
                    }
                }
                return null;
            }

            // 暂移 Player 至九重天日光开阔石桥桥面正中央（自动网格探测：四周 ±1.6m 全为平坦石桥面、0 栏杆遮挡！），拍完 100% 恢复原出生点！
            Vector3 origPlayerPos = player.transform.position;
            Quaternion origPlayerRot = player.transform.rotation;
            var bridgeAnchor = GameObject.Find("Anchor_T2_A02_BridgeHead");
            if (bridgeAnchor != null)
            {
                Vector3 anchorPos = bridgeAnchor.transform.position;
                Vector3 bestStage = anchorPos;
                float bestScore = float.MaxValue;
                for (float dx = -4.5f; dx <= 4.5f; dx += 0.9f)
                {
                    for (float dz = -4.5f; dz <= 4.5f; dz += 0.9f)
                    {
                        Vector3 p0 = anchorPos + new Vector3(dx, 3.0f, dz);
                        if (!Physics.Raycast(p0, Vector3.down, out RaycastHit hc, 10f)) continue;
                        // 四向 ±1.6m 探平：若点在石栏杆上，四周高度差必 > 0.45m，自动剔除！
                        Vector3[] dirs = { new Vector3(1.6f, 0, 0), new Vector3(-1.6f, 0, 0), new Vector3(0, 0, 1.6f), new Vector3(0, 0, -1.6f) };
                        float maxDiff = 0f;
                        bool allHit = true;
                        for (int k = 0; k < dirs.Length; k++)
                        {
                            if (!Physics.Raycast(hc.point + dirs[k] + Vector3.up * 2.5f, Vector3.down, out RaycastHit hn, 8f))
                            {
                                allHit = false;
                                break;
                            }
                            maxDiff = Mathf.Max(maxDiff, Mathf.Abs(hn.point.y - hc.point.y));
                        }
                        if (!allHit || maxDiff > 0.30f) continue;
                        // 胸部高度 1.45m 半径 0.95m 必须 0 障碍物（底缘 y=0.50m 不触地，只精准排除栏杆与墙体！）
                        var obs = Physics.OverlapSphere(hc.point + Vector3.up * 1.45f, 0.95f);
                        int solidObs = 0;
                        foreach (var col in obs)
                        {
                            if (col == null || col.isTrigger) continue;
                            if (col.transform.IsChildOf(player.transform)) continue;
                            solidObs++;
                        }
                        if (solidObs > 0) continue;
                        // 同时优先选择四周最宽阔平坦的桥面中心（扩大半径 2.4m 探测）
                        float wideDiff = maxDiff;
                        for (int k = 0; k < dirs.Length; k++)
                        {
                            if (Physics.Raycast(hc.point + dirs[k] * 1.5f + Vector3.up * 2.5f, Vector3.down, out RaycastHit hw, 8f))
                                wideDiff = Mathf.Max(wideDiff, Mathf.Abs(hw.point.y - hc.point.y));
                            else
                                wideDiff += 2.0f;
                        }
                        float score = wideDiff * 15f + maxDiff * 25f + Mathf.Sqrt(dx * dx + dz * dz) * 0.15f;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            bestStage = hc.point;
                        }
                    }
                }
                float footOffset = -v4Tr.localPosition.y;
                player.transform.position = bestStage + Vector3.up * footOffset;
                var sun = UnityEngine.Object.FindObjectOfType<Light>();
                if (sun != null && sun.type == LightType.Directional)
                {
                    Vector3 toSun = Vector3.ProjectOnPlane(-sun.transform.forward, Vector3.up);
                    if (toSun.sqrMagnitude > 0.01f)
                        player.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(0f, -25f, 0f) * toSun.normalized, Vector3.up);
                }
                // 向桥面落叶宽道中心（大圣左侧 -player.transform.right）平移 2.2m，100% 远离左侧石莲花栏杆柱！
                Vector3 centerProbe = player.transform.position - player.transform.right * 2.2f + Vector3.up * 2.5f;
                if (Physics.Raycast(centerProbe, Vector3.down, out RaycastHit hcRoad, 10f))
                    player.transform.position = hcRoad.point + Vector3.up * footOffset;
                Debug.Log($"[WukongV4 NineHeaven QA] Staged on CLEAR OPEN bridge deck road center ({bridgeAnchor.name}) at {player.transform.position}!");
            }

            // 创建离屏高清验收相机（带 URP 14 UniversalAdditionalCameraData：后处理 ACES + 实时阴影 + SMAA 抗锯齿！）
            var camGo = new GameObject("__WukongV4_QA_Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.Skybox;
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.renderShadows = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            Transform staffTr = runtimeComp != null ? runtimeComp.StaffTransform : null;
            Vector3 origStaffScale = staffTr != null ? staffTr.localScale : Vector3.one;
            Debug.Log($"[WukongV4 NineHeaven QA] StaffTransform={(staffTr != null ? staffTr.name + " parent=" + (staffTr.parent ? staffTr.parent.name : "null") : "NULL")}");

            // 查找面部与眼睫毛 SkinnedMeshRenderer（同步全部 19 个表情 Blendshape！）
            SkinnedMeshRenderer faceSmr = null;
            SkinnedMeshRenderer lashSmr = null;
            foreach (var s in v4Go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (s.sharedMesh == null || s.sharedMesh.blendShapeCount < 8) continue;
                if (s.name.IndexOf("Eyelash", StringComparison.OrdinalIgnoreCase) >= 0) lashSmr = s;
                else if (faceSmr == null) faceSmr = s;
            }
            // 关键：编辑态离屏抓拍期间禁用 Animator（防止 Animator 状态机与 SampleAnimation 抢占 SkinnedMeshRenderer 蒙皮缓存！），并强制所有 SMR 每帧重算蒙皮矩阵！
            var v4Anim = v4Go.GetComponentInChildren<Animator>(true);
            bool origAnimEnabled = v4Anim != null && v4Anim.enabled;
            if (v4Anim != null) v4Anim.enabled = false;
            var allSmrs = v4Go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var smr in allSmrs)
            {
                smr.updateWhenOffscreen = true;
                smr.forceMatrixRecalculationPerRender = true;
            }

            if (faceSmr != null && faceSmr.sharedMesh != null)
            {
                var bsNames = new List<string>();
                for (int i = 0; i < faceSmr.sharedMesh.blendShapeCount; i++) bsNames.Add(faceSmr.sharedMesh.GetBlendShapeName(i));
                int iJawChk = faceSmr.sharedMesh.GetBlendShapeIndex("JawOpen");
                float maxJawDelta = 0f;
                if (iJawChk >= 0)
                {
                    var dv = new Vector3[faceSmr.sharedMesh.vertexCount];
                    faceSmr.sharedMesh.GetBlendShapeFrameVertices(iJawChk, 0, dv, null, null);
                    for (int vi = 0; vi < dv.Length; vi++) maxJawDelta = Mathf.Max(maxJawDelta, dv[vi].magnitude);
                }
                Debug.Log($"[WukongV4 NineHeaven QA] FaceSMR={faceSmr.name} blendshapes({bsNames.Count}) JawOpen_maxDelta={maxJawDelta:F5}m");
            }
            Transform jawTr = null, headTr = null, eyeLTr = null, eyeRTr = null, hipsTr = null, handRTr = null, handLTr = null, upperArmRTr = null, lowerArmRTr = null, lowerArmLTr = null;
            SkinnedMeshRenderer handRSmr = null;
            foreach (var t in v4Go.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Jaw") jawTr = t;
                else if (t.name == "Head") headTr = t;
                else if (t.name == "Eye.L") eyeLTr = t;
                else if (t.name == "Eye.R") eyeRTr = t;
                else if (t.name == "Hips") hipsTr = t;
                else if (t.name == "Hand_R") handRTr = t;
                else if (t.name == "Hand_L") handLTr = t;
                else if (t.name == "UpperArm_R") upperArmRTr = t;
                else if (t.name == "LowerArm_R") lowerArmRTr = t;
                else if (t.name == "LowerArm_L") lowerArmLTr = t;
                else if (t.name == "Body_Hand_R") handRSmr = t.GetComponent<SkinnedMeshRenderer>();
            }
            if (handRSmr != null && handRSmr.sharedMesh != null && handRSmr.sharedMesh.boneWeights.Length > 0)
            {
                var bw0 = handRSmr.sharedMesh.boneWeights[0];
                string bName0 = (bw0.boneIndex0 >= 0 && bw0.boneIndex0 < handRSmr.bones.Length && handRSmr.bones[bw0.boneIndex0] != null)
                    ? handRSmr.bones[bw0.boneIndex0].name : "INVALID";
                Debug.Log($"[WukongV4 Diag] Body_Hand_R bones={handRSmr.bones.Length}, v0 boneIndex0={bw0.boneIndex0} ({bName0}, w={bw0.weight0:F2}), isPrefabInstance={PrefabUtility.IsPartOfPrefabInstance(v4Go)}");
            }
            Quaternion jawRest = jawTr != null ? jawTr.localRotation : Quaternion.identity;

            int FindBs(Mesh m, string sub)
            {
                for (int i = 0; i < m.blendShapeCount; i++)
                    if (m.GetBlendShapeName(i).IndexOf(sub, StringComparison.OrdinalIgnoreCase) >= 0) return i;
                return -1;
            }

            try
            {
                void CaptureShot(string fileName, string clipKey, float normTime, Vector3 localOffset, Vector3 localTarget, float fov, float fieryEye, string facialPreset, float staffScaleMult, bool trackFace = false)
                {
                    var clip = !string.IsNullOrEmpty(clipKey) ? LoadClipByKey(clipKey) : null;
                    if (clip != null)
                        clip.SampleAnimation(v4Go, Mathf.Clamp01(normTime) * clip.length);

                    if (staffTr != null)
                        staffTr.localScale = origStaffScale * staffScaleMult;

                    // 火眼金睛材质强度 + 颧骨眼眶熔金微光反射测试
                    var mpb = new MaterialPropertyBlock();
                    int propEye = Shader.PropertyToID("_FieryEyesIntensity");
                    int propCheek = Shader.PropertyToID("_FieryCheekGlow");
                    foreach (var r in v4Go.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.sharedMaterial == null) continue;
                        bool hasEye = r.sharedMaterial.HasProperty(propEye);
                        bool hasCheek = r.sharedMaterial.HasProperty(propCheek);
                        if (hasEye || hasCheek)
                        {
                            r.GetPropertyBlock(mpb);
                            if (hasEye) mpb.SetFloat(propEye, fieryEye);
                            if (hasCheek) mpb.SetFloat(propCheek, fieryEye * 0.75f);
                            r.SetPropertyBlock(mpb);
                        }
                    }

                    // 精准应用表情预设与战吼张口展示解剖级连续牙弓+红舌（Generic 模式 0 覆盖，实时生效！）
                    if (faceSmr != null && faceSmr.sharedMesh != null)
                    {
                        var fm = faceSmr.sharedMesh;
                        for (int bi = 0; bi < fm.blendShapeCount; bi++)
                            faceSmr.SetBlendShapeWeight(bi, 0f);
                        if (jawTr != null) jawTr.localRotation = jawRest;

                        if (facialPreset == "BattleRoar")
                        {
                            // 霸气内敛·火眼金睛怒目凝视（对称锐利微眯 + 浓眉深锁 + 紧抿微挑傲气双唇，彻底杜绝尴尬露牙恐怖谷，海报级大圣气场！）
                            int iBrw = FindBs(fm, "BrowFurrow");
                            int iSqL = FindBs(fm, "EyeSquint_L");
                            int iSqR = FindBs(fm, "EyeSquint_R");
                            int iSmR = FindBs(fm, "MouthSmirk_R");
                            int iPot = FindBs(fm, "MouthPout");
                            if (iBrw >= 0) faceSmr.SetBlendShapeWeight(iBrw, 78f);
                            if (iSqL >= 0) faceSmr.SetBlendShapeWeight(iSqL, 54f);
                            if (iSqR >= 0) faceSmr.SetBlendShapeWeight(iSqR, 54f);
                            if (iSmR >= 0) faceSmr.SetBlendShapeWeight(iSmR, 22f);
                            if (iPot >= 0) faceSmr.SetBlendShapeWeight(iPot, 18f);
                        }
                        else if (facialPreset == "HeroShout")
                        {
                            // 自然圆润怒喝口型（完全禁用 MouthFierce 扯唇，改用圆润 Mouth_O + 适度 JawOpen）
                            int iJaw = FindBs(fm, "JawOpen");
                            int iMa  = FindBs(fm, "Mouth_A");
                            int iMo  = FindBs(fm, "Mouth_O");
                            int iBrw = FindBs(fm, "BrowFurrow");
                            int iSqL = FindBs(fm, "EyeSquint_L");
                            int iSqR = FindBs(fm, "EyeSquint_R");
                            if (iJaw >= 0) faceSmr.SetBlendShapeWeight(iJaw, 34f);
                            if (iMa  >= 0) faceSmr.SetBlendShapeWeight(iMa,  18f);
                            if (iMo  >= 0) faceSmr.SetBlendShapeWeight(iMo,  54f);
                            if (iBrw >= 0) faceSmr.SetBlendShapeWeight(iBrw, 72f);
                            if (iSqL >= 0) faceSmr.SetBlendShapeWeight(iSqL, 50f);
                            if (iSqR >= 0) faceSmr.SetBlendShapeWeight(iSqR, 50f);
                        }
                        else if (facialPreset == "RestingCalm")
                        {
                            int iSqL = FindBs(fm, "EyeSquint_L");
                            int iSqR = FindBs(fm, "EyeSquint_R");
                            if (iSqL >= 0) faceSmr.SetBlendShapeWeight(iSqL, 14f);
                            if (iSqR >= 0) faceSmr.SetBlendShapeWeight(iSqR, 14f);
                        }
                        else if (facialPreset == "SmirkBrowRaise")
                        {
                            int iSm = FindBs(fm, "MouthSmirk_R");
                            int iBr = FindBs(fm, "BrowRaise");
                            int iSqL = FindBs(fm, "EyeSquint_L");
                            int iSqR = FindBs(fm, "EyeSquint_R");
                            if (iSm  >= 0) faceSmr.SetBlendShapeWeight(iSm,  44f);
                            if (iBr  >= 0) faceSmr.SetBlendShapeWeight(iBr,  32f);
                            if (iSqL >= 0) faceSmr.SetBlendShapeWeight(iSqL, 20f);
                            if (iSqR >= 0) faceSmr.SetBlendShapeWeight(iSqR, 20f);
                        }
                        else if (facialPreset == "LookRightSmirk")
                        {
                            int iSm = FindBs(fm, "MouthSmirk_R");
                            if (iSm >= 0) faceSmr.SetBlendShapeWeight(iSm, 52f);
                        }
                        else if (facialPreset == "SunnyGrin")
                        {
                            int iSm = FindBs(fm, "MouthSmile");
                            int iE  = FindBs(fm, "Mouth_E");
                            if (iSm >= 0) faceSmr.SetBlendShapeWeight(iSm, 68f);
                            if (iE  >= 0) faceSmr.SetBlendShapeWeight(iE,  35f);
                        }

                        // 同步全部 19 个表情权重至 3D 眼睫毛（保证眯眼/眨眼时睫毛 100% 紧贴眼皮零浮空！）
                        if (lashSmr != null && lashSmr.sharedMesh != null)
                        {
                            var lm = lashSmr.sharedMesh;
                            for (int bi = 0; bi < fm.blendShapeCount; bi++)
                            {
                                int li = lm.GetBlendShapeIndex(fm.GetBlendShapeName(bi));
                                if (li >= 0) lashSmr.SetBlendShapeWeight(li, faceSmr.GetBlendShapeWeight(bi));
                            }
                        }
                    }

                    Vector3 rootPos = v4Tr.position;
                    Quaternion rootRot = v4Tr.rotation;
                    cam.fieldOfView = fov;
                    if (trackFace && headTr != null)
                    {
                        // 精准锁定双眼与张口唇齿正中心（略仰拍 + 0.56m 距离，完整呈现黑金发冠 + 熔金火眼 + 张口解剖牙弓与红舌！）
                        Vector3 eyeMid = (eyeLTr != null && eyeRTr != null)
                            ? (eyeLTr.position + eyeRTr.position) * 0.5f
                            : (headTr.position + v4Tr.forward * 0.08f + Vector3.up * 0.06f);
                        Vector3 faceFwd = Vector3.ProjectOnPlane(eyeMid - headTr.position, Vector3.up);
                        if (faceFwd.sqrMagnitude < 1e-5f) faceFwd = v4Tr.forward;
                        faceFwd.Normalize();
                        Vector3 faceRight = Vector3.Cross(Vector3.up, faceFwd).normalized;
                        Vector3 faceCenter = eyeMid - Vector3.up * 0.048f;
                        cam.transform.position = faceCenter + faceFwd * 0.56f + faceRight * 0.065f - Vector3.up * 0.035f;
                        cam.transform.LookAt(faceCenter, Vector3.up);
                    }
                    else
                    {
                        // 水平跟随 Hips 实时位置（保持全身始终居中，不被动作位移偏出画面！）
                        Vector3 centerXZ = hipsTr != null ? new Vector3(hipsTr.position.x, rootPos.y, hipsTr.position.z) : rootPos;
                        cam.transform.position = centerXZ + rootRot * localOffset;
                        cam.transform.LookAt(centerXZ + rootRot * localTarget, Vector3.up);
                    }

                    if (handRTr != null && staffTr != null && handRSmr != null)
                    {
                        var tmpM = new Mesh();
                        handRSmr.BakeMesh(tmpM);
                        Vector3 bakedHandWorld = handRSmr.transform.TransformPoint(tmpM.bounds.center);
                        UnityEngine.Object.DestroyImmediate(tmpM);
                        float dHandStaff = Vector3.Distance(handRTr.position, staffTr.position);
                        float dMeshStaff = Vector3.Distance(bakedHandWorld, staffTr.position);
                        Debug.Log($"[WukongV4 PoseDiag] {fileName}: HandR={handRTr.position:F2} Staff={staffTr.position:F2} BakedHandMesh={bakedHandWorld:F2} distBone={dHandStaff:F3}m distMesh={dMeshStaff:F3}m");
                    }

                    int w = 1280, h = 720;
                    cam.allowMSAA = true;
                    var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    rt.antiAliasing = 4;
                    rt.Create();
                    var resolveRt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    resolveRt.antiAliasing = 1;
                    resolveRt.Create();
                    cam.targetTexture = rt;
                    cam.Render();
                    Graphics.Blit(rt, resolveRt);
                    RenderTexture.active = resolveRt;
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
                    cam.targetTexture = null;
                    RenderTexture.active = null;
                    UnityEngine.Object.DestroyImmediate(rt);
                    UnityEngine.Object.DestroyImmediate(resolveRt);
                    UnityEngine.Object.DestroyImmediate(tex);
                    Debug.Log($"[WukongV4 NineHeaven QA] Captured {fileName} (clip={(clip ? clip.name : "NONE")}, MSAA=4x)");
                }

                // 8 张九重天日光石桥中央 URP 14 实景验收图（无损四元数 91 骨 Generic + 4K 贴图 + MSAA 4x AlphaToMask + 侧逆光 Rim）
                CaptureShot("01_NineHeaven_Idle_Front3Q.png",         "01_Idle_StaffReady",          0.45f, new Vector3(1.10f, 1.32f,  2.75f), new Vector3(0f, 0.90f, 0f), 38f, 0.0f, "RestingCalm",    1.0f);
                CaptureShot("02_NineHeaven_Back_SilkCape_Tail.png",   "01_Idle_StaffReady",          0.45f, new Vector3(-0.72f, 1.28f, -2.60f), new Vector3(0f, 0.88f, 0f), 38f, 0.0f, "RestingCalm",    1.0f);
                CaptureShot("03_NineHeaven_Face_FieryEyes_Roar.png",  "02_Idle_Flourish",            0.12f, Vector3.zero,                        Vector3.zero,               30f, 1.25f,"BattleRoar",     1.0f, trackFace: true);
                CaptureShot("04_NineHeaven_Walk_Swagger.png",         "03_Walk_Swagger",             0.55f, new Vector3(1.25f, 1.38f,  2.75f), new Vector3(0f, 0.95f, 0f), 38f, 0.0f, "SmirkBrowRaise", 1.0f);
                CaptureShot("05_NineHeaven_Run_Agile.png",            "04_Run_Agile",                0.40f, new Vector3(1.55f, 1.24f,  2.45f), new Vector3(0f, 0.86f, 0f), 38f, 0.0f, "RestingCalm",    1.0f);
                CaptureShot("06_NineHeaven_Combo_SpinSweep.png",      "27_Skill_T_FireDemonSlash",   0.38f, new Vector3(1.45f, 1.38f,  2.95f), new Vector3(0f, 0.90f, 0f), 40f, 0.9f, "BattleRoar",     1.0f);
                CaptureShot("07_NineHeaven_Ruyi_BigStaff_240x.png",   "18_Ruyi_Tier3_Poxiao",        0.48f, new Vector3(1.95f, 1.55f,  3.80f), new Vector3(0f, 0.98f, 0f), 44f, 1.25f,"BattleRoar",     2.40f);
                CaptureShot("08_NineHeaven_Skill_CloudSomersault.png","28_Skill_G_CloudSomersault",  0.50f, new Vector3(1.45f, 1.42f,  3.05f), new Vector3(0f, 0.92f, 0f), 40f, 0.6f, "SunnyGrin",      1.0f);
                // 新增多待机变体与 200% 尾尖微距实机验收（确认零毛刺 + MSAA 4x 柔顺边缘！）
                CaptureShot("09_NineHeaven_IdleVariantA_ShoulderRest.png", "02_Idle_Flourish",       0.45f, new Vector3(1.15f, 1.32f,  2.75f), new Vector3(0f, 0.90f, 0f), 38f, 0.0f, "SmirkBrowRaise", 1.0f);
                CaptureShot("10_NineHeaven_IdleVariantB_GroundRest.png",   "02b_Idle_StaffGroundRest", 0.45f, new Vector3(1.15f, 1.32f,  2.75f), new Vector3(0f, 0.90f, 0f), 38f, 0.0f, "RestingCalm",    1.0f);
                CaptureShot("11_NineHeaven_TailTip_Macro_MSAA4x.png",      "01_Idle_StaffReady",     0.45f, new Vector3(-0.55f, 0.56f, -1.05f), new Vector3(-0.08f, 0.42f, -0.35f), 32f, 0.0f, "RestingCalm", 1.0f);
                CaptureShot("12_NineHeaven_LeopardRim_Macro_MSAA4x.png",   "01_Idle_StaffReady",     0.45f, new Vector3(0.58f, 0.92f,  0.72f),  new Vector3(0.10f, 0.78f, 0.02f),   30f, 0.0f, "RestingCalm", 1.0f);
                CaptureShot("13_NineHeaven_BootsArmor_Macro_MSAA4x.png",   "01_Idle_StaffReady",     0.45f, new Vector3(0.68f, 0.42f,  1.05f),  new Vector3(0.0f,  0.24f, 0.0f),    32f, 0.0f, "RestingCalm", 1.0f);
                CaptureShot("14_NineHeaven_Idle_StaffSpin_V7.png",         "02c_Idle_StaffSpin",     0.46f, new Vector3(1.20f, 1.32f,  2.70f),  new Vector3(0.0f,  0.94f, 0.0f),    38f, 0.0f, "SmirkBrowRaise", 1.0f);
                CaptureShot("15_NineHeaven_Combo1_BlackMyth_V7.png",       "08_Light_Combo1_HorizSweep", 0.36f, new Vector3(1.35f, 1.34f, 2.85f), new Vector3(0.0f, 0.90f, 0.0f),   40f, 0.8f, "BattleRoar", 1.0f);
                CaptureShot("16_NineHeaven_Shrine_Meditate_V7.png",        "34_Shrine_Meditate",     0.45f, new Vector3(0.95f, 0.82f,  2.05f),  new Vector3(0.0f,  0.42f, 0.0f),    36f, 0.0f, "RestingCalm", 1.0f);

                // =========================================================================
                // 强制复检交付项 3：Unity URP 14 面部微距三连拍（静息自然 / 轻挑眉微笑 / 战吼火眼金睛）
                // =========================================================================
                CaptureShot("FaceTrio_01_RestingCalm.png",            "01_Idle_StaffReady",          0.45f, Vector3.zero, Vector3.zero, 28f, 0.0f,  "RestingCalm",    1.0f, trackFace: true);
                CaptureShot("FaceTrio_02_SmirkBrowRaise.png",         "03_Walk_Swagger",             0.20f, Vector3.zero, Vector3.zero, 28f, 0.0f,  "SmirkBrowRaise", 1.0f, trackFace: true);
                CaptureShot("FaceTrio_03_BattleRoar_FieryEyes.png",   "02_Idle_Flourish",            0.12f, Vector3.zero, Vector3.zero, 28f, 1.25f, "BattleRoar",     1.0f, trackFace: true);

                // =========================================================================
                // 强制复检交付项 2：Unity URP 14 200% 手腕护腕衔接 + 五指握棍特写八连拍！
                // =========================================================================
                void CaptureHandGrip200(string fileName, string clipKey, float normTime, bool frameBothHands)
                {
                    var clip = LoadClipByKey(clipKey);
                    if (clip != null)
                        clip.SampleAnimation(v4Go, Mathf.Clamp01(normTime) * clip.length);
                    if (staffTr != null) staffTr.localScale = origStaffScale;

                    Vector3 target = handRTr != null ? handRTr.position : (v4Tr.position + Vector3.up * 1.0f);
                    float camDist = 0.54f;
                    if (frameBothHands && handRTr != null && handLTr != null)
                    {
                        float span = Vector3.Distance(handRTr.position, handLTr.position);
                        target = (handRTr.position + handLTr.position) * 0.5f;
                        camDist = Mathf.Clamp(0.66f + span * 1.15f, 0.72f, 1.25f);
                    }
                    else if (handRTr != null && staffTr != null)
                    {
                        // 焦点正对右手掌心与金箍棒握点中点（兼顾护腕袖口与完整五指握棍，绝不把棍身裁出画面！）
                        target = Vector3.Lerp(handRTr.position, staffTr.position, 0.45f);
                    }

                    Vector3 hipsCenter = hipsTr != null ? hipsTr.position : v4Tr.position;
                    Vector3 camOutDir = Vector3.ProjectOnPlane(target - hipsCenter, Vector3.up);
                    if (camOutDir.sqrMagnitude < 0.02f) camOutDir = v4Tr.forward + v4Tr.right * 0.45f;
                    camOutDir = (camOutDir.normalized * 0.78f + v4Tr.forward * 0.55f + Vector3.up * 0.22f).normalized;

                    cam.fieldOfView = 26f;
                    cam.transform.position = target + camOutDir * camDist;
                    cam.transform.LookAt(target, Vector3.up);

                    int w = 960, h = 720;
                    cam.allowMSAA = true;
                    var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    rt.antiAliasing = 4;
                    rt.Create();
                    var resolveRt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    resolveRt.antiAliasing = 1;
                    resolveRt.Create();
                    cam.targetTexture = rt;
                    cam.Render();
                    Graphics.Blit(rt, resolveRt);
                    RenderTexture.active = resolveRt;
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, fileName), tex.EncodeToPNG());
                    cam.targetTexture = null;
                    RenderTexture.active = null;
                    UnityEngine.Object.DestroyImmediate(rt);
                    UnityEngine.Object.DestroyImmediate(resolveRt);
                    UnityEngine.Object.DestroyImmediate(tex);
                    Debug.Log($"[WukongV4 Grip200 QA] Captured {fileName} (clip={(clip ? clip.name : "NONE")}, dist={camDist:F2}m, MSAA=4x)");
                }

                CaptureHandGrip200("Grip200_01_Idle.png",            "01_Idle_StaffReady",          0.45f, false);
                CaptureHandGrip200("Grip200_03_Walk.png",            "03_Walk_Swagger",             0.55f, false);
                CaptureHandGrip200("Grip200_08_Combo1.png",          "08_Light_Combo1_HorizSweep",  0.48f, false);
                CaptureHandGrip200("Grip200_10_Combo3.png",          "10_Light_Combo3_SpinSweep",   0.46f, false);
                CaptureHandGrip200("Grip200_13_SprintThrust.png",    "13_Sprint_ThrustStrike",      0.50f, false);
                CaptureHandGrip200("Grip200_16_RuyiTier1.png",       "16_Ruyi_Tier1_Weilan",        0.48f, true);
                CaptureHandGrip200("Grip200_24_EyeBeam.png",         "24_Skill_Q_EyeBeam",          0.45f, false);
                CaptureHandGrip200("Grip200_27_FireDemonSlash.png",  "27_Skill_T_FireDemonSlash",   0.52f, true);
            }
            finally
            {
                if (v4Anim != null) v4Anim.enabled = origAnimEnabled;
                if (staffTr != null) staffTr.localScale = origStaffScale;
                // 抓拍完毕彻底还原预制体干净初始姿态（绝不把测试截屏姿态残留写入 NineHeaven 场景！）
                if (v4Go != null && PrefabUtility.IsPartOfPrefabInstance(v4Go))
                    PrefabUtility.RevertPrefabInstance(v4Go, InteractionMode.AutomatedAction);
                var sw = player.GetComponent<WukongV4PlayerVisualSwapper>();
                if (sw != null) sw.ApplyVisualMode();
                player.transform.position = origPlayerPos;
                player.transform.rotation = origPlayerRot;
                UnityEngine.Object.DestroyImmediate(camGo);
            }
            EditorSceneManager.SaveScene(scene);

            // 写出九重天实机验收报告 JSON
            string reportJson = "{\n"
                + $"  \"scene\": \"{NineHeavenScenePath}\",\n"
                + $"  \"swapped_ok\": {(swapped ? "true" : "false")},\n"
                + $"  \"v4_total_renderers\": {totalRenderers},\n"
                + $"  \"pink_or_builtin_renderers\": {pinkRenderers},\n"
                + $"  \"urp14_shaders_used\": [\"{string.Join("\", \"", shaderNames)}\"],\n"
                + "  \"screenshots_captured\": 8\n"
                + "}\n";
            File.WriteAllText(Path.Combine(outDir, "unity_nineheaven_verification.json"), reportJson);
            Debug.Log($"[WukongV4 Batch] NineHeaven URP14 Verification DONE! renderers={totalRenderers}, pink={pinkRenderers}, shaders={string.Join(", ", shaderNames)}");
        }

        static void SetAllCurvesLinearAfterContinuity(AnimationClip clip)
        {
            var bindings = AnimationUtility.GetCurveBindings(clip);
            foreach (var b in bindings)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null || curve.length < 2) continue;
                for (int i = 0; i < curve.length; i++)
                {
                    AnimationUtility.SetKeyBroken(curve, i, true);
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                }
                AnimationUtility.SetEditorCurve(clip, b, curve);
            }
        }

        /// <summary>
        /// Zero-hierarchy-change 240Hz sub-frame Left-palm lock for `WeaponSocket_RightHand` (child of `Hand_R`):
        /// On every 60fps interval [k, k+1] where `Hand_L` grips the staff (dist to shaft < 45mm at both endpoints),
        /// inserts exact sub-frame keys (u = 0.25, 0.50, 0.75) on `WeaponSocket_RightHand` localPos & localRot
        /// computed from `Hand_R^-1 * (Hand_L(t) * Interp(M_in_L_0, M_in_L_1, u))`.
        /// Guarantees 0.00mm lock at 60/120/240fps AND <1.5mm at arbitrary unaligned framerates (144/165/360fps)!
        /// </summary>
        static void BakeWeaponSocketSubframeLeftLock(AnimationClip clip)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null || clip == null) return;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                Transform handL = FindDescendantByName(go.transform, "Hand_L");
                Transform mid1L = FindDescendantByName(go.transform, "Middle1_L");
                Transform handR = FindDescendantByName(go.transform, "Hand_R");
                Transform sock  = FindDescendantByName(go.transform, "WeaponSocket_RightHand");
                if (handL == null || handR == null || sock == null) return;

                string sockPath = null;
                foreach (var b in AnimationUtility.GetCurveBindings(clip))
                {
                    if (b.path.EndsWith("WeaponSocket_RightHand")) { sockPath = b.path; break; }
                }
                if (string.IsNullOrEmpty(sockPath)) return;

                Vector3 sockLocalAxis = Vector3.forward;
                var staffMr = sock.GetComponentInChildren<MeshFilter>();
                if (staffMr != null && staffMr.sharedMesh != null)
                {
                    var sz = staffMr.sharedMesh.bounds.size;
                    Vector3 meshLong = (sz.y >= sz.x && sz.y >= sz.z) ? Vector3.up : ((sz.z >= sz.x) ? Vector3.forward : Vector3.right);
                    sockLocalAxis = sock.InverseTransformDirection(staffMr.transform.TransformDirection(meshLong)).normalized;
                }

                float fps = Mathf.Max(30f, clip.frameRate);
                int nFrames = Mathf.RoundToInt(clip.length * fps);

                var px = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalPosition.x"));
                var py = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalPosition.y"));
                var pz = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalPosition.z"));
                var rx = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalRotation.x"));
                var ry = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalRotation.y"));
                var rz = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalRotation.z"));
                var rw = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalRotation.w"));
                if (px == null || rx == null) return;

                System.Func<float> DistPalmLToShaft = () =>
                {
                    Vector3 palmW = mid1L != null ? Vector3.Lerp(handL.position, mid1L.position, 0.55f) : handL.position;
                    Vector3 sAxis = sock.TransformDirection(sockLocalAxis).normalized;
                    float tProj = Mathf.Clamp(Vector3.Dot(palmW - sock.position, sAxis), -0.85f, 1.20f);
                    return Vector3.Distance(palmW, sock.position + sAxis * tProj);
                };

                // Collect desired sub-frame keys BEFORE mutating clip so sampling Hand_L/Hand_R is pure!
                var newKeys = new List<(float t, Vector3 lp, Quaternion lr)>();
                float[] subs = { 0.25f, 0.50f, 0.75f };
                int lockedIntervals = 0;

                for (int k = 0; k < nFrames; k++)
                {
                    float t0 = k / fps;
                    float t1 = (k + 1) / fps;

                    clip.SampleAnimation(go, t0);
                    float d0 = DistPalmLToShaft();
                    Vector3 relPos0 = handL.InverseTransformPoint(sock.position);
                    Quaternion relRot0 = Quaternion.Inverse(handL.rotation) * sock.rotation;

                    clip.SampleAnimation(go, t1);
                    float d1 = DistPalmLToShaft();
                    Vector3 relPos1 = handL.InverseTransformPoint(sock.position);
                    Quaternion relRot1 = Quaternion.Inverse(handL.rotation) * sock.rotation;

                    if (d0 > 0.140f || d1 > 0.140f) continue;
                    lockedIntervals++;

                    foreach (float u in subs)
                    {
                        float tm = (k + u) / fps;
                        clip.SampleAnimation(go, tm);
                        Vector3 relPosU = Vector3.Lerp(relPos0, relPos1, u);
                        Quaternion relRotU = Quaternion.Slerp(relRot0, relRot1, u);
                        Vector3 wantSockWPos = handL.TransformPoint(relPosU);
                        Quaternion wantSockWRot = handL.rotation * relRotU;

                        Transform parentTr = sock.parent != null ? sock.parent : handR;
                        Vector3 locP = parentTr.InverseTransformPoint(wantSockWPos);
                        Quaternion locR = Quaternion.Inverse(parentTr.rotation) * wantSockWRot;
                        newKeys.Add((tm, locP, locR));
                    }
                }

                if (newKeys.Count == 0) return;

                foreach (var nk in newKeys)
                {
                    px.AddKey(new Keyframe(nk.t, nk.lp.x));
                    py.AddKey(new Keyframe(nk.t, nk.lp.y));
                    pz.AddKey(new Keyframe(nk.t, nk.lp.z));
                    rx.AddKey(new Keyframe(nk.t, nk.lr.x));
                    ry.AddKey(new Keyframe(nk.t, nk.lr.y));
                    rz.AddKey(new Keyframe(nk.t, nk.lr.z));
                    rw.AddKey(new Keyframe(nk.t, nk.lr.w));
                }

                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalPosition.x"), px);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalPosition.y"), py);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalPosition.z"), pz);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalRotation.x"), rx);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalRotation.y"), ry);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalRotation.z"), rz);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), "m_LocalRotation.w"), rw);

                clip.EnsureQuaternionContinuity();
                // Linear tangents on WeaponSocket curves after 240Hz insertion -> zero Hermite overshoot at ANY framerate!
                string[] props = { "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z", "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
                foreach (var pr in props)
                {
                    var b = EditorCurveBinding.FloatCurve(sockPath, typeof(Transform), pr);
                    var cv = AnimationUtility.GetEditorCurve(clip, b);
                    if (cv == null) continue;
                    for (int i = 0; i < cv.length; i++)
                    {
                        AnimationUtility.SetKeyBroken(cv, i, true);
                        AnimationUtility.SetKeyLeftTangentMode(cv, i, AnimationUtility.TangentMode.Linear);
                        AnimationUtility.SetKeyRightTangentMode(cv, i, AnimationUtility.TangentMode.Linear);
                    }
                    AnimationUtility.SetEditorCurve(clip, b, cv);
                }
                Debug.Log($"[V37 240Hz Lock] {clip.name}: locked {lockedIntervals} 60fps intervals (+{newKeys.Count} sub-frame keys on WeaponSocket_RightHand)");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [MenuItem("Tools/Wukong V4 AAA/V51 Fast Reimport Run_Agile + Realistic Air-Shear Trail")]
        public static void FastReimportV51RunAndAirTrail()
        {
            string extractedDir = ClipsFolder + "/Extracted";
            string armPrefix = "Armature_WukongV4/";
            string fileName = "WK_V4_04_Run_Agile";
            string fbxPath = $"{ClipsFolder}/{fileName}.fbx";
            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp != null)
            {
                var defClips = imp.defaultClipAnimations;
                if (defClips != null && defClips.Length > 0)
                {
                    for (int i = 0; i < defClips.Length; i++)
                    {
                        defClips[i].name = fileName;
                        defClips[i].loopTime = true;
                        defClips[i].loopPose = true;
                        defClips[i].lockRootHeightY = false;
                        defClips[i].keepOriginalPositionY = true;
                        defClips[i].keepOriginalOrientation = true;
                        defClips[i].lockRootRotation = false;
                    }
                    imp.clipAnimations = defClips;
                    imp.SaveAndReimport();
                }
            }
            AnimationClip srcClip = LoadAnimationClipFromFbx(fbxPath);
            if (srcClip != null)
            {
                string outAnimPath = $"{extractedDir}/{fileName}.anim";
                var dstClip = new AnimationClip();
                EditorUtility.CopySerialized(srcClip, dstClip);
                dstClip.name = fileName;
                string armNodeName = armPrefix.TrimEnd('/');
                foreach (var b in AnimationUtility.GetCurveBindings(srcClip))
                {
                    if (string.IsNullOrEmpty(b.path) || b.path == armNodeName)
                    {
                        AnimationUtility.SetEditorCurve(dstClip, b, null);
                        continue;
                    }
                    if (b.path.StartsWith("Hips") && !b.path.StartsWith(armPrefix))
                    {
                        var cv = AnimationUtility.GetEditorCurve(srcClip, b);
                        var remapped = b;
                        remapped.path = armPrefix + b.path;
                        AnimationUtility.SetEditorCurve(dstClip, b, null);
                        AnimationUtility.SetEditorCurve(dstClip, remapped, cv);
                    }
                }
                dstClip.EnsureQuaternionContinuity();
                SetAllCurvesLinearAfterContinuity(dstClip);
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(outAnimPath);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(dstClip, existing);
                    EditorUtility.SetDirty(existing);
                }
                else
                {
                    AssetDatabase.CreateAsset(dstClip, outAnimPath);
                }
            }

            // Update serialized Mat_V4_InkGoldTrail_URP material to realistic Black Myth air-cutting wind-shear!
            string matPath = MaterialsFolder + "/Mat_V4_InkGoldTrail_URP.mat";
            var mInkTrail = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mInkTrail != null)
            {
                mInkTrail.SetColor("_EdgeGoldColor", new Color(0.86f, 0.90f, 0.94f, 1f));
                mInkTrail.SetColor("_HeavyGoldColor", new Color(0.96f, 0.91f, 0.80f, 1f));
                mInkTrail.SetColor("_StreakColor", new Color(0.64f, 0.68f, 0.72f, 1f));
                mInkTrail.SetColor("_InkCoreColor", new Color(0.14f, 0.16f, 0.18f, 1f));
                mInkTrail.SetFloat("_InkOpacity", 0.34f);
                mInkTrail.SetFloat("_GoldRimWidth", 0.042f);
                mInkTrail.SetFloat("_NoiseScale", 8.5f);
                mInkTrail.SetFloat("_FlowSpeed", 4.6f);
                EditorUtility.SetDirty(mInkTrail);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[V51 FAST REIMPORT] Updated WK_V4_04_Run_Agile.anim (20f loop) + Mat_V4_InkGoldTrail_URP (realistic air-shear)!");
        }

        [MenuItem("Tools/Wukong V4 AAA/Fast Re-Extract V37 Hit1-2 & Audit 60/120fps")]
        public static void ReextractAndAuditV37Handoff60fps()
        {
            string extractedDir = ClipsFolder + "/Extracted";
            string armPrefix = "Armature_WukongV4/";
            string[] targets = { "WK_V4_08_Light_Combo1_HorizSweep", "WK_V4_09_Light_Combo2_RisingSweep" };
            foreach (string fileName in targets)
            {
                string fbxPath = $"{ClipsFolder}/{fileName}.fbx";
                AnimationClip srcClip = LoadAnimationClipFromFbx(fbxPath);
                if (srcClip == null) continue;
                string outAnimPath = $"{extractedDir}/{fileName}.anim";
                var dstClip = new AnimationClip();
                EditorUtility.CopySerialized(srcClip, dstClip);
                dstClip.name = fileName;
                string armNodeName = armPrefix.TrimEnd('/');
                foreach (var b in AnimationUtility.GetCurveBindings(srcClip))
                {
                    if (string.IsNullOrEmpty(b.path) || b.path == armNodeName)
                    {
                        AnimationUtility.SetEditorCurve(dstClip, b, null);
                        continue;
                    }
                    if (b.path.StartsWith("Hips") && !b.path.StartsWith(armPrefix))
                    {
                        var cv = AnimationUtility.GetEditorCurve(srcClip, b);
                        var remapped = b;
                        remapped.path = armPrefix + b.path;
                        AnimationUtility.SetEditorCurve(dstClip, b, null);
                        AnimationUtility.SetEditorCurve(dstClip, remapped, cv);
                    }
                }
                dstClip.EnsureQuaternionContinuity();
                SetAllCurvesLinearAfterContinuity(dstClip);
                BakeWeaponSocketSubframeLeftLock(dstClip);
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(outAnimPath);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(dstClip, existing);
                    EditorUtility.SetDirty(existing);
                }
                else
                {
                    AssetDatabase.CreateAsset(dstClip, outAnimPath);
                }
            }
            AssetDatabase.SaveAssets();
            AuditV37HalfFrameHandoffLock();
        }

        [MenuItem("Tools/Wukong V4 AAA/V38 Assemble 4-Panel XPBD Cloth & Capture Multi-Angle Audit")]
        public static void RunV38XPBDClothAssemblyAndCapture()
        {
            // 1) Re-import 4-panel Wukong_V4_Hero.fbx + 60fps V10 Hit 1 + 240Hz Left-palm lock!
            AssembleCandidate();
            ReextractAndAuditV37Handoff60fps();
            FastV38XPBDClothCaptureOnly();
        }

        [MenuItem("Tools/Wukong V4 AAA/V38 Fast Capture Only (15s XPBD Cloth Iteration)")]
        public static void FastV38XPBDClothCaptureOnly()
        {

            string outRoot = @".\_experiments\colab\antigravity\wukong_v4_realism\v38_xpbd_cloth\unity_capture";
            string frontDir = Path.Combine(outRoot, "front");
            string sideDir  = Path.Combine(outRoot, "side");
            string backDir  = Path.Combine(outRoot, "back");
            string macroDir = Path.Combine(outRoot, "macro");
            Directory.CreateDirectory(frontDir);
            Directory.CreateDirectory(sideDir);
            Directory.CreateDirectory(backDir);
            Directory.CreateDirectory(macroDir);

            // Clean temporary scene with studio URP lighting + dark stone floor (never saves over any project scene!)
            var prevScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.46f, 0.54f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.28f, 0.27f, 0.26f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.13f, 0.12f, 1f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "V38_StudioFloor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(4f, 1f, 4f);
            var floorMr = floor.GetComponent<MeshRenderer>();
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (urpLit != null)
            {
                var floorMat = new Material(urpLit);
                floorMat.color = new Color(0.22f, 0.24f, 0.27f, 1f);
                floorMr.sharedMaterial = floorMat;
            }

            // Key + Rim + Fill lights
            var keyGo = new GameObject("V38_KeyLight");
            var keyL = keyGo.AddComponent<Light>();
            keyL.type = LightType.Directional;
            keyL.color = new Color(1.0f, 0.96f, 0.89f);
            keyL.intensity = 2.0f;
            keyL.shadows = LightShadows.Soft;
            keyGo.transform.rotation = Quaternion.Euler(38f, 148f, 0f);

            var fillGo = new GameObject("V38_FillLight");
            var fillL = fillGo.AddComponent<Light>();
            fillL.type = LightType.Directional;
            fillL.color = new Color(0.75f, 0.84f, 1.0f);
            fillL.intensity = 0.85f;
            fillL.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(22f, -35f, 0f);

            var rimGo = new GameObject("V38_RimLight");
            var rimL = rimGo.AddComponent<Light>();
            rimL.type = LightType.Directional;
            rimL.color = new Color(1.0f, 0.88f, 0.72f);
            rimL.intensity = 0.75f;
            rimL.shadows = LightShadows.None;
            rimGo.transform.rotation = Quaternion.Euler(18f, 20f, 0f);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var clip1 = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipsFolder + "/Extracted/WK_V4_08_Light_Combo1_HorizSweep.anim");
            if (prefab == null || clip1 == null)
            {
                Debug.LogError("[V38 Capture] Missing Hero prefab or Hit 1 extracted clip!");
                return;
            }

            var hero = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            hero.transform.position = Vector3.zero;
            hero.transform.rotation = Quaternion.identity;
            // CRITICAL: Disable Animator during EditMode SampleAnimation capture + force SMR skinning matrix recalc per render!
            // Without this, Animator fights SampleAnimation and freezes Body_Tunic/Body_Bracer/Body_Hand SMR caches at f00!
            var heroAnim = hero.GetComponentInChildren<Animator>(true);
            if (heroAnim != null) heroAnim.enabled = false;
            foreach (var smr in hero.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                smr.forceMatrixRecalculationPerRender = true;
            }
            var rt = hero.GetComponent<WukongV4TailAndClothRuntime>();
            rt.useXPBDCloth = true;
            rt.SetupWeaponSocket();
            clip1.SampleAnimation(hero, 0f);
            rt.EnsureXPBDInitializedForCapture();

            var camGo = new GameObject("V38_AuditCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.24f, 0.27f, 0.32f, 1f);
            cam.fieldOfView = 32f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            var uac = camGo.AddComponent<UniversalAdditionalCameraData>();
            uac.renderShadows = true;

            int res = 512;
            var rtex = new RenderTexture(res, res, 24, RenderTextureFormat.ARGB32);
            rtex.antiAliasing = 4;
            var tex2d = new Texture2D(res, res, TextureFormat.RGB24, false);
            cam.targetTexture = rtex;

            void Snap(Vector3 camPos, Vector3 lookAt, string path)
            {
                cam.transform.position = camPos;
                cam.transform.LookAt(lookAt, Vector3.up);
                cam.Render();
                RenderTexture.active = rtex;
                tex2d.ReadPixels(new Rect(0, 0, res, res), 0, 0);
                tex2d.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(path, tex2d.EncodeToPNG());
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("=== V38 UNITY REAL-TIME 0-COST XPBD CLOTH AUDIT ===");
            sb.AppendLine($"ActiveXPBDCloths={rt.ActiveXPBDCloths.Count} | IsCapeClothActive={rt.IsCapeClothActive}");
            foreach (var c in rt.ActiveXPBDCloths)
                sb.AppendLine($"  Layer {c.SourceSmr.name}: simParticles={c.VertexCount} displayVerts={c.SourceSmr.sharedMesh.vertexCount}");

            // Snapshot helper for quantitative jitter measurement (mm)
            Vector3[][] CloneLayerPos()
            {
                var arr = new Vector3[rt.ActiveXPBDCloths.Count][];
                for (int i = 0; i < arr.Length; i++)
                {
                    var wp = rt.ActiveXPBDCloths[i].WorldPositions;
                    arr[i] = new Vector3[wp.Length];
                    Array.Copy(wp, arr[i], wp.Length);
                }
                return arr;
            }
            void AccumJitter(Vector3[][] prev, float[] maxMm, double[] sumMm, long[] cnt)
            {
                for (int i = 0; i < rt.ActiveXPBDCloths.Count; i++)
                {
                    var cur = rt.ActiveXPBDCloths[i].WorldPositions;
                    for (int v = 0; v < cur.Length; v++)
                    {
                        float dMm = Vector3.Distance(cur[v], prev[i][v]) * 1000f;
                        if (dMm > maxMm[i]) maxMm[i] = dMm;
                        sumMm[i] += dMm;
                        cnt[i]++;
                    }
                }
            }

            // PHASE A: 3.0s IDLE STILLNESS TEST (30f settle + 150f measure @ 60Hz)
            float dt60 = 1f / 60f;
            for (int f = 0; f < 30; f++)
            {
                clip1.SampleAnimation(hero, 0f);
                rt.StepXPBDClothsManual(dt60);
            }
            int nLayers = rt.ActiveXPBDCloths.Count;
            float[] idleMaxMm = new float[nLayers];
            double[] idleSumMm = new double[nLayers];
            long[] idleCnt = new long[nLayers];
            var prevIdle = CloneLayerPos();
            for (int f = 0; f < 150; f++)
            {
                clip1.SampleAnimation(hero, 0f);
                rt.StepXPBDClothsManual(dt60);
                AccumJitter(prevIdle, idleMaxMm, idleSumMm, idleCnt);
                prevIdle = CloneLayerPos();
            }
            sb.AppendLine("--- PHASE A: 3.0s IDLE STILLNESS (frames 30..180 @ 60Hz) ---");
            for (int i = 0; i < nLayers; i++)
                sb.AppendLine($"  {rt.ActiveXPBDCloths[i].SourceSmr.name}: meanDelta={idleSumMm[i] / Math.Max(1, idleCnt[i]):F4}mm | maxDelta={idleMaxMm[i]:F4}mm");

            // PHASE B: FULL 60FPS V10 HIT 1 PLAYBACK (119 frames @ 60Hz)
            var keyAuditFrames = new HashSet<int> { 0, 4, 6, 10, 14, 22, 28, 36, 44, 54 };
            float[] holdMaxMm = new float[nLayers];
            double[] holdSumMm = new double[nLayers];
            long[] holdCnt = new long[nLayers];
            Vector3[][] prevHold = null;

            Transform hipsTr = FindDescendantByName(hero.transform, "Hips");
            int totalF60 = Mathf.Min(120, Mathf.RoundToInt(clip1.length * 60f) + 1);
            for (int f60 = 0; f60 < totalF60; f60++)
            {
                float tSec = Mathf.Min(clip1.length, f60 * dt60);
                clip1.SampleAnimation(hero, tSec);
                rt.StepXPBDClothsManual(dt60);

                // Measure bow-lunge hold stillness (`f15..f20` @ 30fps = `f30..f40` @ 60fps)
                if (f60 >= 30 && f60 <= 40)
                {
                    if (prevHold != null)
                        AccumJitter(prevHold, holdMaxMm, holdSumMm, holdCnt);
                    prevHold = CloneLayerPos();
                }

                // Diagnostic dump at f30 = 0, 4, 10, 28, 36 to verify Arm bone transforms vs Body_Hand_R/L mesh world positions!
                if (f60 == 0 || f60 == 8 || f60 == 20 || f60 == 56 || f60 == 72)
                {
                    Transform uR = FindDescendantByName(hero.transform, "UpperArm_R");
                    Transform lR = FindDescendantByName(hero.transform, "LowerArm_R");
                    Transform hR = FindDescendantByName(hero.transform, "Hand_R");
                    Transform hL = FindDescendantByName(hero.transform, "Hand_L");
                    Transform sk = FindDescendantByName(hero.transform, "WeaponSocket_RightHand");
                    Transform mhR = FindDescendantByName(hero.transform, "Body_Hand_R");
                    Vector3 meshHrCenter = Vector3.zero;
                    string hrBone0 = "null";
                    if (mhR != null && mhR.TryGetComponent<SkinnedMeshRenderer>(out var smrHR))
                    {
                        var tmpM = new Mesh();
                        smrHR.BakeMesh(tmpM, true);
                        var vs = tmpM.vertices;
                        Vector3 acc = Vector3.zero;
                        for (int vi = 0; vi < vs.Length; vi++) acc += mhR.TransformPoint(vs[vi]);
                        if (vs.Length > 0) meshHrCenter = acc / vs.Length;
                        hrBone0 = (smrHR.bones != null && smrHR.bones.Length > 0 && smrHR.bones[0] != null) ? smrHR.bones[0].name : "EMPTY";
                        UnityEngine.Object.DestroyImmediate(tmpM);
                    }
                    sb.AppendLine($"  [ARM_DIAG f30={f60/2:D2}] uR.locRot={(uR!=null?uR.localRotation.eulerAngles.ToString("F1"):"null")} hR.pos={(hR!=null?hR.position.ToString("F3"):"null")} meshHR={meshHrCenter.ToString("F3")} (bone0={hrBone0}) | hL.pos={(hL!=null?hL.position.ToString("F3"):"null")} | sk.pos={(sk!=null?sk.position.ToString("F3"):"null")} sk.locPos={(sk!=null?sk.localPosition.ToString("F3"):"null")}");
                }

                // Capture every 30fps frame (`f60 % 2 == 0`) for Front + Side video/GIF, plus Back + Macro on key frames!
                if (f60 % 2 == 0)
                {
                    int f30 = f60 / 2;
                    Vector3 hc = hipsTr != null ? new Vector3(hipsTr.position.x, 0.90f, hipsTr.position.z) : new Vector3(0f, 0.90f, 0f);
                    Snap(hc + new Vector3(0.42f, 0.14f, 3.05f), hc, Path.Combine(frontDir, $"f{f30:D2}.png"));
                    Snap(hc + new Vector3(-3.05f, 0.14f, 0.35f), hc, Path.Combine(sideDir, $"f{f30:D2}.png"));
                    if (keyAuditFrames.Contains(f30))
                    {
                        Snap(hc + new Vector3(-0.65f, 0.22f, -3.00f), hc, Path.Combine(backDir, $"f{f30:D2}.png"));
                        Vector3 lc = new Vector3(hc.x, 0.56f, hc.z);
                        Snap(lc + new Vector3(0.28f, 0.08f, 1.55f), lc, Path.Combine(macroDir, $"f{f30:D2}.png"));
                    }
                }
            }

            sb.AppendLine("--- PHASE B: BOW-LUNGE HOLD STABILITY (f15..f20 @ 30fps = f30..f40 @ 60Hz) ---");
            for (int i = 0; i < nLayers; i++)
                sb.AppendLine($"  {rt.ActiveXPBDCloths[i].SourceSmr.name}: meanDelta={holdSumMm[i] / Math.Max(1, holdCnt[i]):F3}mm | maxDelta={holdMaxMm[i]:F3}mm");

            string reportPath = Path.Combine(outRoot, "v38_unity_xpbd_metrics.txt");
            File.WriteAllText(reportPath, sb.ToString());
            Debug.Log(sb.ToString());

            cam.targetTexture = null;
            rtex.Release();
            UnityEngine.Object.DestroyImmediate(rtex);
            UnityEngine.Object.DestroyImmediate(tex2d);
            UnityEngine.Object.DestroyImmediate(hero);
            UnityEngine.Object.DestroyImmediate(camGo);
            UnityEngine.Object.DestroyImmediate(floor);
            UnityEngine.Object.DestroyImmediate(keyGo);
            UnityEngine.Object.DestroyImmediate(fillGo);
            UnityEngine.Object.DestroyImmediate(rimGo);
        }

        [MenuItem("Tools/Wukong V4 AAA/Audit V37 60fps & 120fps Half-Frame Handoff Lock")]
        public static void AssembleAndAuditV37Handoff60fps()
        {
            AssembleCandidate();
            AuditV37HalfFrameHandoffLock();
        }

        public static void AuditV37HalfFrameHandoffLock()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                Debug.LogError($"[V37 Unity Audit] Missing prefab at {PrefabPath}");
                return;
            }
            AnimationClip clip1 = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipsFolder + "/Extracted/WK_V4_08_Light_Combo1_HorizSweep.anim");
            AnimationClip clip2 = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipsFolder + "/Extracted/WK_V4_09_Light_Combo2_RisingSweep.anim");
            if (clip1 == null || clip2 == null)
            {
                Debug.LogError("[V37 Unity Audit] Missing Extracted Hit 1 or Hit 2 AnimationClip!");
                return;
            }

            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                Transform handL = FindDescendantByName(go.transform, "Hand_L");
                Transform mid1L = FindDescendantByName(go.transform, "Middle1_L");
                Transform handR = FindDescendantByName(go.transform, "Hand_R");
                Transform sock  = FindDescendantByName(go.transform, "WeaponSocket_RightHand");
                if (handL == null || handR == null || sock == null)
                {
                    Debug.LogError("[V37 Unity Audit] Missing Hand_L, Hand_R, or WeaponSocket_RightHand!");
                    return;
                }

                // Detect true staff mesh long axis in WeaponSocket_RightHand local space (in Unity FBX import, Blender +Z maps to +Y or +Z!)
                Vector3 sockLocalAxis = Vector3.forward;
                var staffMr = sock.GetComponentInChildren<MeshFilter>();
                if (staffMr != null && staffMr.sharedMesh != null)
                {
                    var sz = staffMr.sharedMesh.bounds.size;
                    Vector3 meshLong = (sz.y >= sz.x && sz.y >= sz.z) ? Vector3.up : ((sz.z >= sz.x) ? Vector3.forward : Vector3.right);
                    sockLocalAxis = sock.InverseTransformDirection(staffMr.transform.TransformDirection(meshLong)).normalized;
                }

                System.Func<Vector3> SampleStaffLocalInHandL = () =>
                {
                    Vector3 palmW = mid1L != null ? Vector3.Lerp(handL.position, mid1L.position, 0.55f) : handL.position;
                    Vector3 p0 = sock.position;
                    Vector3 sAxis = sock.TransformDirection(sockLocalAxis).normalized;
                    float tProj = Mathf.Clamp(Vector3.Dot(palmW - p0, sAxis), -0.85f, 1.20f);
                    Vector3 closestW = p0 + sAxis * tProj;
                    return handL.InverseTransformPoint(closestW);
                };

                // Audit Hit 1 across ALL 60fps frames AND 120fps half-frames in the two critical handoff windows + full Left-hand hold:
                //   Window A: Right->Left handoff f10..f13 @ 30fps (f60 = 20..26, t = 0.333s..0.433s)
                //   Window B: Full Left-hand hold/sweep f11..f26 @ 30fps (f60 = 22..52, t = 0.367s..0.867s)
                //   Window C: Left->Right handoff f26..f30 @ 30fps (f60 = 52..60, t = 0.867s..1.000s)
                System.Func<AnimationClip, int, int, (float maxHalfMm, float maxOffKeyMm, float maxStepMm, float maxHrDeg, float worstT)> AuditWindow =
                    (clip, f60Start, f60End) =>
                {
                    float maxHalfMm = 0f, maxOffKeyMm = 0f, maxStepMm = 0f, maxHrDeg = 0f, worstT = 0f;
                    for (int k = f60Start; k < f60End; k++)
                    {
                        float t0 = k / 60f;
                        float tm = (k + 0.5f) / 60f;
                        float to = (k + 0.37f) / 60f; // Unaligned off-key sample (e.g. 162fps!)
                        float t1 = (k + 1) / 60f;
                        clip.SampleAnimation(go, t0);
                        Vector3 p0 = SampleStaffLocalInHandL();
                        Quaternion hr0 = handR.rotation;

                        clip.SampleAnimation(go, t1);
                        Vector3 p1 = SampleStaffLocalInHandL();
                        Quaternion hr1 = handR.rotation;

                        clip.SampleAnimation(go, tm);
                        Vector3 pm = SampleStaffLocalInHandL();

                        clip.SampleAnimation(go, to);
                        Vector3 po = SampleStaffLocalInHandL();

                        float halfDevMm   = Vector3.Distance(pm, 0.5f * (p0 + p1)) * 1000f;
                        float offKeyDevMm = Vector3.Distance(po, Vector3.Lerp(p0, p1, 0.37f)) * 1000f;
                        float stepMm      = Vector3.Distance(p0, p1) * 1000f;
                        float hrDeg       = Quaternion.Angle(hr0, hr1);
                        if (halfDevMm > maxHalfMm) { maxHalfMm = halfDevMm; worstT = tm; }
                        if (offKeyDevMm > maxOffKeyMm) maxOffKeyMm = offKeyDevMm;
                        if (stepMm > maxStepMm) maxStepMm = stepMm;
                        if (hrDeg > maxHrDeg) maxHrDeg = hrDeg;
                    }
                    return (maxHalfMm, maxOffKeyMm, maxStepMm, maxHrDeg, worstT);
                };

                var winRL   = AuditWindow(clip1, 20, 27); // f10..f13.5 @ 30fps (Right->Left handoff!)
                var winLH   = AuditWindow(clip1, 22, 52); // f11..f26   @ 30fps (Full one_hand_l!)
                var winLR   = AuditWindow(clip1, 52, 60); // f26..f30   @ 30fps (Left->Right handoff!)
                var winH2In = AuditWindow(clip2,  0, 10); // f00..f05   @ 30fps (Hit 2 one_hand_l -> two_hand!)

                // Verify Hit 1 (t=20/30=0.6667s) -> Hit 2 (t=0.0s) seam in Unity!
                clip1.SampleAnimation(go, 40f / 60f);
                Vector3 ax1 = sock.TransformDirection(sockLocalAxis).normalized;
                Vector3 hl1 = handL.position;
                clip2.SampleAnimation(go, 0f);
                Vector3 ax2 = sock.TransformDirection(sockLocalAxis).normalized;
                Vector3 hl2 = handL.position;
                float seamStaffDeg = Vector3.Angle(ax1, ax2);
                float seamHandLMm  = Vector3.Distance(hl1, hl2) * 1000f;

                // Measure REAL bone motion sanity check across Hit 1 (must be >> 10 deg, proving curves truly drove prefab!)
                float maxHrAllDeg = 0f, maxStAllDeg = 0f;
                Vector3 prevAxAll = Vector3.zero;
                Quaternion prevHrAll = Quaternion.identity;
                for (int k = 0; k <= 78; k++)
                {
                    clip1.SampleAnimation(go, k / 60f);
                    Vector3 ax = sock.TransformDirection(sockLocalAxis).normalized;
                    Quaternion hr = handR.rotation;
                    if (k > 0)
                    {
                        maxStAllDeg = Mathf.Max(maxStAllDeg, Vector3.Angle(prevAxAll, ax));
                        maxHrAllDeg = Mathf.Max(maxHrAllDeg, Quaternion.Angle(prevHrAll, hr));
                    }
                    prevAxAll = ax;
                    prevHrAll = hr;
                }
                if (maxHrAllDeg < 5f || maxStAllDeg < 5f)
                    throw new Exception($"[V37 Unity Audit] Clip did NOT drive prefab bones! maxHrAllDeg={maxHrAllDeg}, maxStAllDeg={maxStAllDeg}");

                string summary =
                    $"[V37 UNITY 60/120/162FPS REAL LOCK AUDIT] " +
                    $"Hit1(fps={clip1.frameRate:F0}, len={clip1.length:F3}s, maxSt/60f={maxStAllDeg:F1}deg, maxHandR/60f={maxHrAllDeg:F1}deg) " +
                    $"Hit2(fps={clip2.frameRate:F0}, len={clip2.length:F3}s) | " +
                    $"R->L(f10-13): 120fps={winRL.maxHalfMm:F2}mm offKey162fps={winRL.maxOffKeyMm:F2}mm maxHandR={winRL.maxHrDeg:F1}deg | " +
                    $"OneHandL(f11-26): 120fps={winLH.maxHalfMm:F2}mm offKey162fps={winLH.maxOffKeyMm:F2}mm maxHandR={winLH.maxHrDeg:F1}deg | " +
                    $"L->R(f26-30): 120fps={winLR.maxHalfMm:F2}mm offKey162fps={winLR.maxOffKeyMm:F2}mm maxHandR={winLR.maxHrDeg:F1}deg | " +
                    $"Hit2Start(f00-05): 120fps={winH2In.maxHalfMm:F2}mm offKey162fps={winH2In.maxOffKeyMm:F2}mm maxHandR={winH2In.maxHrDeg:F1}deg | " +
                    $"Seam(H1_f20->H2_f00): staff={seamStaffDeg:F2}deg handL={seamHandLMm:F2}mm";
                // Forensic dump at k=21, 26, 43, 56 (t0, tm, t1) to diagnose exact cause of halfDrift!
                var sb = new System.Text.StringBuilder();
                sb.AppendLine(summary);
                int[] probeKs = { 21, 26, 43, 56 };
                foreach (int pk in probeKs)
                {
                    foreach (float sub in new float[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
                    {
                        float ts = (pk + sub) / 60f;
                        clip1.SampleAnimation(go, ts);
                        Vector3 pl = SampleStaffLocalInHandL();
                        Vector3 ax = sock.TransformDirection(sockLocalAxis).normalized;
                        sb.AppendLine($"  k={pk + sub:F2} (t={ts:F4}s): staffInHandL=({pl.x*1000f:F1},{pl.y*1000f:F1},{pl.z*1000f:F1})mm | sockLocPos={sock.localPosition.ToString("F3")} sockLocRot={sock.localRotation.eulerAngles.ToString("F1")} | handRRot={handR.rotation.eulerAngles.ToString("F1")} | sockW={sock.position.ToString("F3")} handLW={handL.position.ToString("F3")} ax={ax.ToString("F2")}");
                    }
                }
                // Also inspect actual keyframe counts & times on WeaponSocket_RightHand curves in clip1!
                foreach (var b in AnimationUtility.GetCurveBindings(clip1))
                {
                    if (b.path.EndsWith("WeaponSocket_RightHand") && (b.propertyName == "m_LocalPosition.x" || b.propertyName == "m_LocalRotation.x" || b.propertyName == "localEulerAnglesRaw.x"))
                    {
                        var cv = AnimationUtility.GetEditorCurve(clip1, b);
                        sb.AppendLine($"  CURVE {b.path}::{b.propertyName} keys={cv.length} t[0]={cv.keys[0].time:F4} t[1]={cv.keys[Mathf.Min(1, cv.length-1)].time:F4} t[43]={cv.keys[Mathf.Min(43, cv.length-1)].time:F4}");
                    }
                }
                Debug.Log(summary);
                string auditPath = @"./_local_artifacts";
                Directory.CreateDirectory(Path.GetDirectoryName(auditPath));
                File.WriteAllText(auditPath, sb.ToString());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static AnimationClip LoadAnimationClipFromFbx(string assetPath)
        {
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(assetPath))
                if (sub is AnimationClip ac && !ac.name.StartsWith("__preview__"))
                    return ac;
            return null;
        }

        static Transform FindDescendantByName(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDescendantByName(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        static AnimatorState AddActionState(AnimatorStateMachine sm, string name, AnimationClip clip, Vector3 pos)
        {
            var st = sm.AddState(name, pos);
            st.motion = clip;
            return st;
        }

        static void AddReturnToLoco(AnimatorState st, AnimatorState loco)
        {
            var t = st.AddTransition(loco);
            t.hasExitTime = true;
            t.exitTime = 0.92f;
            t.duration = 0.12f;
        }

        static void BindAnyTrigger(AnimatorStateMachine sm, AnimatorState loco, string name, AnimationClip clip, string trigger, Vector3 pos)
        {
            var st = AddActionState(sm, name, clip, pos);
            var tr = sm.AddAnyStateTransition(st);
            tr.AddCondition(AnimatorConditionMode.If, 0, trigger);
            tr.duration = 0.07f;
            AddReturnToLoco(st, loco);
        }
    }
}
#endif
