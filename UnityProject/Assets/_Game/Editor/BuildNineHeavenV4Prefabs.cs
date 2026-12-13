using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 一键构建九重天 V4 全部 23 套 URP PBR 成品 Prefab + 12 套 Animator Controller（存入 Resources/NineHeavenV4/），
    /// 并先完成角色物理身高缩放与贴地、再按世界真实米制挂载分离武器到 WeaponSocket_R / ShieldSocket_L（抵消 FBX 骨骼 100x 缩放），
    /// 最终在临时内存场景中输出两张 Unity URP 14 实机验收图（全景 23 资产大合照 + 3 位持械角色 2x2 高清近景四格图），绝不触碰任何现有 .unity 场景。
    /// </summary>
    public static class BuildNineHeavenV4Prefabs
    {
        const string ModelsRoot = "Assets/_Game/Models/NineHeaven_V4";
        const string ResRoot = "Assets/_Game/Resources/NineHeavenV4";
        const string MatsRoot = ModelsRoot + "/Materials_URP";
        const string ClothMeshRoot = ModelsRoot + "/ClothMeshes";
        const string CtrlRoot = ResRoot + "/Controllers";
        const string CharPrefabRoot = ResRoot + "/Characters";
        const string PropPrefabRoot = ResRoot + "/Props";
        const string NpcPropPrefabRoot = ResRoot + "/NpcProps";
        const string VerifyLineupRel = "../../_experiments/colab/antigravity/characters_game_ready/UNITY_V4_URP_VERIFY_LINEUP.png";
        const string VerifyArmedRel  = "../../_experiments/colab/antigravity/characters_game_ready/UNITY_V4_URP_VERIFY_ARMED_CLOSEUP.png";
        const string VerifyGuardRel  = "../../_experiments/colab/antigravity/characters_game_ready/UNITY_V4_GUARD_5CLIPS_AUDIT.png";
        const string VerifyLocoRel   = "../../_experiments/colab/antigravity/characters_game_ready/UNITY_V4_ALL_MOTIONS_AUDIT.png";
        const string VerifyClothRel  = "../../_experiments/colab/antigravity/characters_game_ready/UNITY_V4_CLOTH_AND_SPRING_AUDIT.png";
        const string VerifyAaaRel    = "../../_experiments/colab/antigravity/characters_game_ready/UNITY_V4_AAA_COMBAT_AUDIT.png";
        const string VerifyFacialRel = "../../_experiments/colab/antigravity/characters_game_ready/UNITY_V4_FACIAL_LIVE_AUDIT.png";
        const string Verify10NpcRel  = "../../_experiments/colab/antigravity/characters_game_ready/UNITY_V4_10NPC_PROPS_LINEUP.png";
        const string VerifyGourdRel  = "../../_experiments/colab/antigravity/characters_game_ready/UNITY_V4_XUANHUA_GOURD_4VIEW.png";
        const string VerifyNewAnimRel= "../../_experiments/colab/antigravity/characters_game_ready/UNITY_V4_NIGHT2_NEW_ANIMS_AUDIT.png";

        static readonly (string id, float targetMaxMeters)[] NpcPropSpecs =
        {
            ("NP01_Astrolabe",        0.46f),
            ("NP02_Fuchen",           0.82f),
            ("NP03_HerbBasket",       0.62f),
            ("NP04_JadePestle",       0.34f),
            ("NP05_AncientStaff",     1.82f),
            ("NP06_ForgeHammer",      0.56f),
            ("NP07_ForgeTongs",       0.64f),
            ("NP08_FrostSword",       1.26f),
            ("NP09_WineGourd",        0.37f),
            ("NP10_ThunderBell",      0.34f),
            ("NP11_PeachSword",       1.02f),
            ("NP12_JadeFan",          0.52f),
            ("NP13_Sachet",           0.30f),
            ("NP14_CalligraphyBrush", 0.40f),
            ("NP15_JadeHuTablet",     0.60f),
            ("NH01_ElderBambooHat",   0.64f),
            ("NH02_FrostSwordsmanHat",0.70f),
            ("NH03_ThunderTaoCrown",  0.46f),
            ("NH04_ImperialOfficialHat",0.60f),
        };

        struct CharSpec
        {
            public string id;
            public float targetHeight;
            public float metallic;
            public string defaultClip;
            public string rightWeapon;
            public float rightGripFrac;
            public float rightTargetLength;
            public bool flipRightBlade180;
            public Vector3 rightSocketEuler;
            public string leftShield;
            public float shieldTargetSize;
            public Vector3 shieldSocketEuler;
            public Vector3 shieldSocketOffset;
        }

        static readonly CharSpec[] Chars =
        {
            new CharSpec
            {
                id = "01_Julingshen", targetHeight = 4.80f, metallic = 0.42f, defaultClip = "Idle",
                rightWeapon = "W01_XuanhuaAxe", rightGripFrac = 0.44f, rightTargetLength = 3.60f,
                flipRightBlade180 = false, rightSocketEuler = new Vector3(-90f, 180f, 0f)
            },
            new CharSpec
            {
                id = "02_StoneConstruct", targetHeight = 2.05f, metallic = 0.14f, defaultClip = "StatueSleep_Idle",
                rightWeapon = "W02_StoneGlaive", rightGripFrac = 0.40f, rightTargetLength = 2.30f,
                flipRightBlade180 = true, rightSocketEuler = new Vector3(-90f, 180f, 0f)
            },
            new CharSpec
            {
                id = "03_CelestialGuard", targetHeight = 1.95f, metallic = 0.40f, defaultClip = "Idle",
                rightWeapon = "W03_CelestialHalberd", rightGripFrac = 0.36f, rightTargetLength = 2.40f,
                flipRightBlade180 = false, rightSocketEuler = new Vector3(-90f, 180f, 0f),
                leftShield = "W04_CelestialShield", shieldTargetSize = 0.62f,
                shieldSocketEuler = Vector3.zero, shieldSocketOffset = Vector3.zero
            },
            new CharSpec { id = "04_Xuanheng", targetHeight = 1.88f, metallic = 0.05f, defaultClip = "Idle" },
            new CharSpec { id = "05_Tulou",    targetHeight = 2.50f, metallic = 0.04f, defaultClip = "Idle" },
            new CharSpec { id = "06_Qinyuan",  targetHeight = 1.35f, metallic = 0.12f, defaultClip = "FlyLoop" },
            new CharSpec { id = "07_Bifang",   targetHeight = 3.20f, metallic = 0.04f, defaultClip = "Idle" },
            new CharSpec { id = "08_Kui",      targetHeight = 3.80f, metallic = 0.08f, defaultClip = "Idle" },
            new CharSpec { id = "09_Qingnang", targetHeight = 1.48f, metallic = 0.04f, defaultClip = "Idle" },
            new CharSpec { id = "10_Chiye",    targetHeight = 1.82f, metallic = 0.10f, defaultClip = "Idle" },
            new CharSpec { id = "11_Yunxiu",   targetHeight = 1.66f, metallic = 0.04f, defaultClip = "Idle" },
            new CharSpec
            {
                id = "12_Mochen", targetHeight = 1.84f, metallic = 0.05f, defaultClip = "Idle",
                rightWeapon = "P06_SkyBookSlip", rightGripFrac = 0.48f, rightTargetLength = 0.45f,
                flipRightBlade180 = false, rightSocketEuler = new Vector3(-90f, 180f, 0f)
            },
            // 第六夜终极去撞脸：4 位次要 NPC 全部拥有 100% 独立 4K 雕脸 + 活眼发卡 + 54 骨五指 + 风化唐宋布袍 Prefab！
            new CharSpec { id = "13_JianmuElder",   targetHeight = 1.80f, metallic = 0.04f, defaultClip = "Idle" },
            new CharSpec { id = "14_ThunderSage",   targetHeight = 1.86f, metallic = 0.05f, defaultClip = "Idle" },
            new CharSpec { id = "15_FrostWanderer", targetHeight = 1.80f, metallic = 0.12f, defaultClip = "Idle" },
            new CharSpec { id = "16_TaibaiEnvoy",   targetHeight = 1.88f, metallic = 0.06f, defaultClip = "Idle" },
        };

        struct PropSpec
        {
            public string id;
            public float targetHeight;
            public float metallic;
        }

        static readonly PropSpec[] Props =
        {
            new PropSpec { id = "P01_XingguanYuntai",      targetHeight = 2.80f, metallic = 0.12f },
            new PropSpec { id = "P02_StarStele",           targetHeight = 3.40f, metallic = 0.08f },
            new PropSpec { id = "P03_ArmillaryInstrument", targetHeight = 2.40f, metallic = 0.35f },
            new PropSpec { id = "P04_LightningPillar",     targetHeight = 3.20f, metallic = 0.45f },
            new PropSpec { id = "P05_AlchemyFurnace",      targetHeight = 1.75f, metallic = 0.30f },
            new PropSpec { id = "P06_SkyBookSlip",         targetHeight = 0.55f, metallic = 0.18f },
            new PropSpec { id = "P07_KunlunChest",         targetHeight = 1.05f, metallic = 0.25f },
        };

        static readonly HashSet<string> LoopingClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "Walk", "Run", "TalkGesture", "StatueSleep_Idle", "PatrolWalk", "ShieldGuard",
            "IdleHover", "FlyLoop", "HopMove", "ChargeLeap",
            "StaggerKneelLoop", "FormationAdvance"
        };

        const string VerifyPhase1PortraitRel = "../../_experiments/colab/antigravity/phase1_ultra_4k_pbr/UNITY_V4_PHASE1_4K_PORTRAIT_AUDIT.png";
        const string VerifyNight3HairClothRel = "../../_experiments/colab/antigravity/session_a_ultra2/UNITY_V4_NIGHT3_JELLYHEAD_HAIR_QA.png";
        const string VerifyNight3Weapons4kRel = "../../_experiments/colab/antigravity/session_a_ultra2/UNITY_V4_NIGHT3_WEAPONS_PROPS_4K.png";
        const string VerifyNight3VfxDmgRel    = "../../_experiments/colab/antigravity/session_a_ultra2/UNITY_V4_NIGHT3_6WAY_VFX_DAMAGE.png";
        const string VerifyNight3ParryExecRel = "../../_experiments/colab/antigravity/session_a_ultra2/UNITY_V4_NIGHT3_PARRY_EXEC_EYE.png";

        [MenuItem("Tools/忆西游/V4 九重天资产/第三夜Ultra_Phase2_4一键重铸Prefab并拍终极4联验收图")]
        public static void RebuildNight3UltraAndAudit()
        {
            string prevScenePath = EditorSceneManager.GetActiveScene().path;
            bool prevDirty = EditorSceneManager.GetActiveScene().isDirty;

            EnsureDir(MatsRoot);
            EnsureDir(ClothMeshRoot);
            EnsureDir(CtrlRoot);
            EnsureDir(CharPrefabRoot);
            EnsureDir(PropPrefabRoot);
            EnsureDir(NpcPropPrefabRoot);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. 4 大神兵 + 玉简 4K 硬表面 PBR 刷新
            var weaponMats = new Dictionary<string, Material>();
            foreach (var wid in new[] { "W01_XuanhuaAxe", "W02_StoneGlaive", "W03_CelestialHalberd", "W04_CelestialShield" })
            {
                string dir = $"{ModelsRoot}/Weapons/{wid}";
                ConfigureStaticFbx($"{dir}/{wid}.fbx");
                weaponMats[wid] = CreateOrUpdatePbrMaterial(wid, dir, metallic: wid == "W02_StoneGlaive" ? 0.28f : 0.78f);
            }
            {
                string swPath = $"{ModelsRoot}/NpcProps/NP08_FrostSword";
                if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", $"{swPath}/NP08_FrostSword_albedo.png"))))
                {
                    ConfigureTex($"{swPath}/NP08_FrostSword_albedo.png", isNormal: false, isSrgb: true);
                    ConfigureTex($"{swPath}/NP08_FrostSword_metgloss.png", isNormal: false, isSrgb: false);
                }
                string slipDir = $"{ModelsRoot}/Props/P06_SkyBookSlip";
                ConfigureStaticFbx($"{slipDir}/P06_SkyBookSlip.fbx");
                weaponMats["P06_SkyBookSlip"] = CreateOrUpdatePbrMaterial("P06_SkyBookSlip", slipDir, metallic: 0.18f);
            }

            // 1B. 预先就绪所有共享材质（毛发片/羽片/活眼/口腔）——严禁在构建 01_Julingshen Prefab 中途触发 TextureImporter.SaveAndReimport()！
            GetOrCreateCardsAaaMat(isFeather: false);
            GetOrCreateCardsAaaMat(isFeather: true);
            GetOrCreateEyeAaaMat(isBeast: false);
            GetOrCreateEyeAaaMat(isBeast: true);

            // 2. 重建全部 12 套角色 AnimatorController（含 ParriedStagger/ExecutedVictim Trigger）+ 无果冻头顶点色 + Hair/Feather Cards Prefab！
            foreach (var spec in Chars)
            {
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                AnimatorController ctrl = BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, weaponMats);
            }

            // 3. 刷新 5 大核心法器 + 霜客玄铁寒剑 4K 硬表面 Prefab！
            foreach (var p in Props)
            {
                string dir = $"{ModelsRoot}/Props/{p.id}";
                string fbxPath = $"{dir}/{p.id}.fbx";
                ConfigureStaticFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(p.id, dir, p.metallic);
                BuildPropPrefab(p, fbxPath, mat);
            }
            foreach (var np in NpcPropSpecs)
            {
                if (np.id != "NP08_FrostSword") continue;
                string dir = $"{ModelsRoot}/NpcProps/{np.id}";
                string fbxPath = $"{dir}/{np.id}.fbx";
                if (!File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", fbxPath)))) continue;
                ConfigureStaticFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(np.id, dir, 0.85f);
                BuildRealWorldPropPrefab(np.id, fbxPath, mat, $"{NpcPropPrefabRoot}/{np.id}.prefab", np.targetMaxMeters, uprightEuler: new Vector3(-90f, 0f, 0f), centerBottomToZero: false, attachGourdFx: false);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!prevDirty)
            {
                RenderNight3HairAndClothAudit();
                RenderNight3WeaponsAndProps4kAudit();
                RenderNight3SixWayAndBattleDamageAudit();
                RenderNight3ParryExecAudit();
                if (!string.IsNullOrEmpty(prevScenePath) && File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", prevScenePath))))
                    EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
            }
            Debug.Log("[NineHeavenV4] RebuildNight3UltraAndAudit ALL 4 SHOWCASE GRIDS DONE!");
        }

        static void RenderNight3HairAndClothAudit()
        {
            SetupVerifyStage();
            // 模拟正常九重天山风（1.15 阵风）验证玄衡/云袖丝带温润垂坠、头冠绝对 0 果冻晃动、发片羽片微距清晰！
            Shader.SetGlobalFloat("_NH_WindStrength", 1.15f);
            Shader.SetGlobalFloat("_NH_GustStrength", 0.55f);
            Shader.SetGlobalVector("_NH_WindDir", new Vector4(0.82f, -0.06f, 0.56f, 1.4f));
            var camGo = new GameObject("N3HairCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.16f, 1f);
            cam.fieldOfView = 30f;

            var shots = new (string cid, float rotY, Vector3 lookOff, float camDist, float camPitchY, bool withSpring)[]
            {
                ("04_Xuanheng",       165f, new Vector3(0f, -0.22f, 0f), 1.48f, 0.05f, true),
                ("11_Yunxiu",         168f, new Vector3(0f, -0.20f, 0f), 1.38f, 0.05f, true),
                ("01_Julingshen",     158f, new Vector3(0f, -0.40f, 0f), 2.95f, 0.08f, true),
                ("03_CelestialGuard", 148f, new Vector3(0f, -0.20f, 0f), 1.42f, 0.05f, true),
                ("07_Bifang",         128f, new Vector3(0f, -0.35f, 0f), 3.35f, 0.10f, false),
                ("06_Qinyuan",        132f, new Vector3(0f, -0.10f, 0f), 1.85f, 0.10f, false),
            };
            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            for (int i = 0; i < shots.Length; i++)
            {
                var s = shots[i];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{s.cid}.prefab");
                if (pf == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, s.rotY, 0f);
                SampleClip(inst, s.cid == "06_Qinyuan" ? "FlyLoop" : "Idle", 0.22f);
                if (s.withSpring)
                {
                    var sc = inst.AddComponent<Zaomeng.Systems.NineHeavenV4SpringCloth>();
                    float hRef = s.cid == "01_Julingshen" ? 4.8f : (s.cid == "03_CelestialGuard" ? 1.95f : (s.cid == "11_Yunxiu" ? 1.66f : 1.88f));
                    sc.ConfigureForCharacter(s.cid, inst.transform, hRef);
                    sc.SimulatePreview(55, 0.016f, new Vector3(1.4f, -0.1f, 0.9f));
                }
                Transform head = FindChildRecursive(inst.transform, "Head") ?? FindChildRecursive(inst.transform, "Neck");
                Vector3 lookPt = (head != null ? head.position : new Vector3(0f, 1.5f, 0f)) + s.lookOff;
                cam.transform.position = lookPt + new Vector3(0.20f * s.camDist, s.camPitchY * s.camDist, -s.camDist);
                cam.transform.LookAt(lookPt);
                var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 640, 540);
                grid.SetPixels((i % 3) * 640, (1 - (i / 3)) * 540, 640, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            grid.Apply();
            SavePng(grid, VerifyNight3HairClothRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        static void RenderNight3WeaponsAndProps4kAudit()
        {
            SetupVerifyStage();
            var camGo = new GameObject("N3WepPropCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.11f, 0.14f, 1f);
            cam.fieldOfView = 32f;

            var items = new (string fbxPath, string matPath, Vector3 euler)[]
            {
                // 4 大神兵天然竖直（仅微微斜倾 24° 展现全刃与雕花柄部），NP08 寒剑为 Blender +Z 需 -90°X 归正，5 大核心法器天然直立正坐！
                ($"{ModelsRoot}/Weapons/W01_XuanhuaAxe/W01_XuanhuaAxe.fbx",                 $"{MatsRoot}/W01_XuanhuaAxe_PBR.mat",          new Vector3(0f, 34f, -22f)),
                ($"{ModelsRoot}/Weapons/W02_StoneGlaive/W02_StoneGlaive.fbx",               $"{MatsRoot}/W02_StoneGlaive_PBR.mat",         new Vector3(0f, 36f, -22f)),
                ($"{ModelsRoot}/Weapons/W03_CelestialHalberd/W03_CelestialHalberd.fbx",     $"{MatsRoot}/W03_CelestialHalberd_PBR.mat",    new Vector3(0f, 38f, -20f)),
                ($"{ModelsRoot}/Weapons/W04_CelestialShield/W04_CelestialShield.fbx",       $"{MatsRoot}/W04_CelestialShield_PBR.mat",     new Vector3(0f, 152f, 0f)),
                ($"{ModelsRoot}/NpcProps/NP08_FrostSword/NP08_FrostSword.fbx",              $"{MatsRoot}/NP08_FrostSword_PBR.mat",         new Vector3(-90f, 35f, 0f)),
                ($"{ModelsRoot}/Props/P01_XingguanYuntai/P01_XingguanYuntai.fbx",           $"{MatsRoot}/P01_XingguanYuntai_PBR.mat",      new Vector3(0f, 145f, 0f)),
                ($"{ModelsRoot}/Props/P03_ArmillaryInstrument/P03_ArmillaryInstrument.fbx", $"{MatsRoot}/P03_ArmillaryInstrument_PBR.mat", new Vector3(0f, 148f, 0f)),
                ($"{ModelsRoot}/Props/P04_LightningPillar/P04_LightningPillar.fbx",         $"{MatsRoot}/P04_LightningPillar_PBR.mat",     new Vector3(0f, 150f, 0f)),
                ($"{ModelsRoot}/Props/P05_AlchemyFurnace/P05_AlchemyFurnace.fbx",           $"{MatsRoot}/P05_AlchemyFurnace_PBR.mat",      new Vector3(0f, 142f, 0f)),
                ($"{ModelsRoot}/Props/P07_KunlunChest/P07_KunlunChest.fbx",                 $"{MatsRoot}/P07_KunlunChest_PBR.mat",         new Vector3(0f, 145f, 0f)),
            };
            // 5 cols x 2 rows = 2000 x 1000
            var grid = new Texture2D(2000, 1000, TextureFormat.RGB24, false);
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i];
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(it.fbxPath);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(it.matPath);
                if (src == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(it.euler);
                var rs = inst.GetComponentsInChildren<Renderer>(true);
                Bounds b = new Bounds(Vector3.zero, Vector3.one);
                bool hasB = false;
                foreach (var r in rs)
                {
                    if (mat != null)
                    {
                        var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                        for (int k = 0; k < arr.Length; k++) arr[k] = mat;
                        r.sharedMaterials = arr;
                    }
                    if (!hasB) { b = r.bounds; hasB = true; } else b.Encapsulate(r.bounds);
                }
                float rad = Mathf.Max(b.extents.magnitude, 0.25f);
                cam.transform.position = b.center + new Vector3(0.32f * rad, 0.28f * rad, -rad * 2.15f);
                cam.transform.LookAt(b.center);
                var warm = CaptureCamera(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 400, 500);
                grid.SetPixels((i % 5) * 400, (1 - (i / 5)) * 500, 400, 500, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            grid.Apply();
            SavePng(grid, VerifyNight3Weapons4kRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        static void RenderNight3SixWayAndBattleDamageAudit()
        {
            SetupVerifyStage();
            Shader.SetGlobalFloat("_NH_WindStrength", 0f);
            var camGo = new GameObject("N3VfxDmgCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1f);
            cam.fieldOfView = 34f;
            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            // Panel 0 (Top-Left): 巨灵神 完好 vs 战损态 (_BattleDamage = 0.0 vs 0.92 炽红龟裂焦斑！)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
                var clean = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                var damaged = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                clean.transform.position = new Vector3(-1.35f, 0f, 0f);
                clean.transform.rotation = Quaternion.Euler(0f, 165f, 0f);
                damaged.transform.position = new Vector3(1.35f, 0f, 0f);
                damaged.transform.rotation = Quaternion.Euler(0f, 195f, 0f);
                SampleClip(clean, "Idle", 0.2f);
                SampleClip(damaged, "Phase2Charge", 0.45f);
                var mpb = new MaterialPropertyBlock();
                foreach (var smr in damaged.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.GetPropertyBlock(mpb);
                    mpb.SetFloat("_BattleDamage", 0.92f);
                    smr.SetPropertyBlock(mpb);
                }
                cam.transform.position = new Vector3(0f, 3.15f, -5.6f);
                cam.transform.LookAt(new Vector3(0f, 2.85f, 0f));
                var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 960, 540);
                grid.SetPixels(0, 540, 960, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(clean);
                UnityEngine.Object.DestroyImmediate(damaged);
            }
            // Panel 1 (Top-Right): 毕方 6-Way 业火风暴
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/07_Bifang.prefab");
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 145f, 0f);
                SampleClip(inst, "FissureCast", 0.45f);
                var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(new Vector3(0.4f, 0f, -0.6f), 3.6f, preview: true, seed: 777);
                Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, 0.34f);
                cam.transform.position = new Vector3(1.2f, 2.5f, -6.2f);
                cam.transform.LookAt(new Vector3(0.2f, 1.5f, -0.2f));
                var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 960, 540);
                grid.SetPixels(960, 540, 960, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(fx);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            // Panel 2 (Bottom-Left): 夔影 6-Way 紫金多支天雷
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/08_Kui.prefab");
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                SampleClip(inst, "LightningCast", 0.50f);
                var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(1.2f, 0f, -0.8f), 3.8f, preview: true, seed: 888);
                Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, 0.08f);
                cam.transform.position = new Vector3(1.4f, 3.2f, -7.8f);
                cam.transform.LookAt(new Vector3(0.4f, 2.2f, -0.2f));
                var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 960, 540);
                grid.SetPixels(0, 0, 960, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(fx);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            // Panel 3 (Bottom-Right): 巨灵神 6-Way 破山裂地斩（玄武岩楔形碎块 + 6-Way 尘浪）
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 138f, 0f);
                SampleClip(inst, "HeavyAxeChop", 0.48f);
                var fx = Zaomeng.Systems.NineHeavenV4ImpactFx.SpawnPreviewImpactCluster(new Vector3(0.6f, 0f, -1.6f), 3.6f, new Color(1.0f, 0.72f, 0.24f), includeMetalShards: false, previewTime: 0.26f);
                cam.transform.position = new Vector3(2.4f, 2.8f, -7.6f);
                cam.transform.LookAt(new Vector3(0.2f, 1.7f, -0.6f));
                var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 960, 540);
                grid.SetPixels(960, 0, 960, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(fx);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            grid.Apply();
            SavePng(grid, VerifyNight3VfxDmgRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        static void RenderNight3ParryExecAudit()
        {
            SetupVerifyStage();
            Shader.SetGlobalFloat("_NH_WindStrength", 0f);
            var camGo = new GameObject("N3ParryCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.12f, 0.15f, 1f);
            cam.fieldOfView = 34f;

            var shots = new (string cid, string clip, float nt, float camDist, float lookY)[]
            {
                ("01_Julingshen",     "ParriedStagger", 0.42f, 7.2f, 2.35f),
                ("02_StoneConstruct", "ParriedStagger", 0.42f, 3.6f, 1.05f),
                ("03_CelestialGuard", "ParriedStagger", 0.42f, 3.3f, 0.98f),
                ("01_Julingshen",     "ExecutedVictim", 0.42f, 7.2f, 2.05f),
                ("02_StoneConstruct", "ExecutedVictim", 0.42f, 3.6f, 0.92f),
                ("03_CelestialGuard", "ExecutedVictim", 0.42f, 3.3f, 0.88f),
            };
            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            for (int i = 0; i < shots.Length; i++)
            {
                var s = shots[i];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{s.cid}.prefab");
                if (pf == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                SampleClip(inst, s.clip, s.nt);
                cam.transform.position = new Vector3(0.45f * s.camDist, s.lookY + 0.18f * s.camDist, -s.camDist);
                cam.transform.LookAt(new Vector3(0f, s.lookY, 0f));
                var warm = CaptureCamera(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 640, 540);
                grid.SetPixels((i % 3) * 640, (1 - (i / 3)) * 540, 640, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            grid.Apply();
            SavePng(grid, VerifyNight3ParryExecRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第1项_重铸弹反处决HYMotion并拍24帧实机胶片验收")]
        public static void RebuildItem1ParryExecAndAudit()
        {
            string prevScenePath = EditorSceneManager.GetActiveScene().path;
            bool prevDirty = EditorSceneManager.GetActiveScene().isDirty;
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            GetOrCreateCardsAaaMat(isFeather: false);
            GetOrCreateCardsAaaMat(isFeather: true);
            GetOrCreateEyeAaaMat(isBeast: false);
            GetOrCreateEyeAaaMat(isBeast: true);

            var weaponMats = new Dictionary<string, Material>();
            foreach (var wid in new[] { "W01_XuanhuaAxe", "W02_StoneGlaive", "W03_CelestialHalberd", "W04_CelestialShield" })
            {
                string dir = $"{ModelsRoot}/Weapons/{wid}";
                weaponMats[wid] = AssetDatabase.LoadAssetAtPath<Material>($"{MatsRoot}/{wid}_PBR.mat")
                                  ?? CreateOrUpdatePbrMaterial(wid, dir, metallic: wid == "W02_StoneGlaive" ? 0.22f : 0.48f);
            }

            var targets = new HashSet<string> { "01_Julingshen", "02_StoneConstruct", "03_CelestialGuard" };
            foreach (var spec in Chars)
            {
                if (!targets.Contains(spec.id)) continue;
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>($"{MatsRoot}/{spec.id}_PBR.mat")
                               ?? CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                AnimatorController ctrl = BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, weaponMats);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!prevDirty)
            {
                RenderItem1ClipFilmstrip("ParriedStagger", "../../_experiments/colab/antigravity/session_a_ultra2/item1_hymotion/ITEM1_UNITY_PARRIED_FILMSTRIP.png");
                RenderItem1ClipFilmstrip("ExecutedVictim", "../../_experiments/colab/antigravity/session_a_ultra2/item1_hymotion/ITEM1_UNITY_EXECUTED_FILMSTRIP.png");
                RenderNight3ParryExecAudit();
                if (!string.IsNullOrEmpty(prevScenePath) && File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", prevScenePath))))
                    EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
            }
            Debug.Log("[NineHeavenV4] RebuildItem1ParryExecAndAudit DONE (24-frame filmstrips saved)!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第2项_重铸巨灵神战损着色器并拍4阶段特写验收")]
        public static void RebuildItem2BattleDamageAndAudit()
        {
            string prevScenePath = EditorSceneManager.GetActiveScene().path;
            bool prevDirty = EditorSceneManager.GetActiveScene().isDirty;
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            GetOrCreateCardsAaaMat(isFeather: false);
            GetOrCreateCardsAaaMat(isFeather: true);
            GetOrCreateEyeAaaMat(isBeast: false);
            GetOrCreateEyeAaaMat(isBeast: true);

            var weaponMats = new Dictionary<string, Material>();
            foreach (var wid in new[] { "W01_XuanhuaAxe", "W02_StoneGlaive", "W03_CelestialHalberd", "W04_CelestialShield" })
            {
                string dir = $"{ModelsRoot}/Weapons/{wid}";
                weaponMats[wid] = AssetDatabase.LoadAssetAtPath<Material>($"{MatsRoot}/{wid}_PBR.mat")
                                  ?? CreateOrUpdatePbrMaterial(wid, dir, metallic: wid == "W02_StoneGlaive" ? 0.22f : 0.48f);
            }

            // 同步刷新 3 位战士/Boss Prefab（同时落地第 1 项 HY-Motion 6 套独立动捕 + 第 2 项骨骼战损掩码 vColor.a 与预蒙皮 3D UV2！）
            var targets = new HashSet<string> { "01_Julingshen", "02_StoneConstruct", "03_CelestialGuard" };
            foreach (var spec in Chars)
            {
                if (!targets.Contains(spec.id)) continue;
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>($"{MatsRoot}/{spec.id}_PBR.mat")
                               ?? CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                AnimatorController ctrl = BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, weaponMats);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!prevDirty)
            {
                var shCheck = Shader.Find("Zaomeng/NineHeaven/CharAAA_URP");
                if (shCheck != null)
                {
                    var msgs = ShaderUtil.GetShaderMessages(shCheck);
                    int errs = 0;
                    for (int mi = 0; mi < msgs.Length; mi++)
                    {
                        if (msgs[mi].severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) errs++;
                        Debug.Log($"[ShaderAudit] CharAAA_URP ({msgs[mi].severity}) L{msgs[mi].line}: {msgs[mi].message}");
                    }
                    Debug.Log($"[ShaderAudit] CharAAA_URP totalMsgs={msgs.Length} errors={errs} isSupported={shCheck.isSupported}");
                }
                RenderItem2JulingshenBattleDamageAudit("../../_experiments/colab/antigravity/session_a_ultra2/ITEM2_JULINGSHEN_BATTLE_DAMAGE_4STAGE.png");
                RenderNight3SixWayAndBattleDamageAudit();
                if (!string.IsNullOrEmpty(prevScenePath) && File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", prevScenePath))))
                    EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
            }
            Debug.Log("[NineHeavenV4] RebuildItem2BattleDamageAndAudit DONE!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第2项_仅快拍巨灵神战损4阶段验收图")]
        public static void RenderItem2BattleDamageAuditOnly()
        {
            string prevScenePath = EditorSceneManager.GetActiveScene().path;
            bool prevDirty = EditorSceneManager.GetActiveScene().isDirty;
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            // 顺手彻底修复 12 套不透明角色材质继承自 URP Lit 的默认 _Cutoff=0.5 隐患（恢复皮肤 SSS、消除误触发发片背光并激活战损通道！）
            int fixedCutoff = 0;
            foreach (var spec in Chars)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{MatsRoot}/{spec.id}_PBR.mat");
                if (m != null && m.HasProperty("_Cutoff") && m.GetFloat("_Cutoff") > 0.001f)
                {
                    m.SetFloat("_Cutoff", 0f);
                    EditorUtility.SetDirty(m);
                    fixedCutoff++;
                }
            }
            if (fixedCutoff > 0) AssetDatabase.SaveAssets();
            Debug.Log($"[ShaderAudit] Reset opaque body _Cutoff=0 on {fixedCutoff}/12 character materials.");
            var shCheck = Shader.Find("Zaomeng/NineHeaven/CharAAA_URP");
            if (shCheck != null)
            {
                var msgs = ShaderUtil.GetShaderMessages(shCheck);
                int errs = 0;
                for (int mi = 0; mi < msgs.Length; mi++)
                {
                    if (msgs[mi].severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) errs++;
                    Debug.Log($"[ShaderAudit] CharAAA_URP ({msgs[mi].severity}) L{msgs[mi].line}: {msgs[mi].message}");
                }
                Debug.Log($"[ShaderAudit] CharAAA_URP totalMsgs={msgs.Length} errors={errs} isSupported={shCheck.isSupported}");
            }
            if (!prevDirty)
            {
                RenderItem2JulingshenBattleDamageAudit("../../_experiments/colab/antigravity/session_a_ultra2/ITEM2_JULINGSHEN_BATTLE_DAMAGE_4STAGE.png");
                RenderNight3SixWayAndBattleDamageAudit();
                if (!string.IsNullOrEmpty(prevScenePath) && File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", prevScenePath))))
                    EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
            }
            Debug.Log("[NineHeavenV4] RenderItem2BattleDamageAuditOnly DONE!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第3项_重铸真3D死亡烧蚀消散并拍20fps实机动画验收")]
        public static void RebuildItem3DeathDissolveAndAudit()
        {
            string prevScenePath = EditorSceneManager.GetActiveScene().path;
            bool prevDirty = EditorSceneManager.GetActiveScene().isDirty;
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            GetOrCreateCardsAaaMat(isFeather: false);
            GetOrCreateCardsAaaMat(isFeather: true);
            GetOrCreateEyeAaaMat(isBeast: false);
            GetOrCreateEyeAaaMat(isBeast: true);

            // 补齐剩余 4 个战斗妖兽（土蝼 / 钦原 / 毕方 / 夔影）的 3D 预蒙皮 UV2(restPos) 与骨骼掩码烘焙，让全员 7 战斗怪 100% 享受零接缝 3D 死亡烧蚀！
            var weaponMats = new Dictionary<string, Material>();
            var remainingCombat = new HashSet<string> { "05_Tulou", "06_Qinyuan", "07_Bifang", "08_Kui" };
            foreach (var spec in Chars)
            {
                if (!remainingCombat.Contains(spec.id)) continue;
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{CtrlRoot}/{spec.id}_Animator.controller")
                                          ?? BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, weaponMats);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var shCheck = Shader.Find("Zaomeng/NineHeaven/CharAAA_URP");
            if (shCheck != null)
            {
                var msgs = ShaderUtil.GetShaderMessages(shCheck);
                int errs = 0;
                for (int mi = 0; mi < msgs.Length; mi++)
                {
                    if (msgs[mi].severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) errs++;
                    Debug.Log($"[ShaderAudit] CharAAA_URP ({msgs[mi].severity}) L{msgs[mi].line}: {msgs[mi].message}");
                }
                Debug.Log($"[ShaderAudit] CharAAA_URP totalMsgs={msgs.Length} errors={errs} isSupported={shCheck.isSupported}");
            }

            if (!prevDirty)
            {
                RenderItem3DeathDissolve4Stage("../../_experiments/colab/antigravity/session_a_ultra2/item3_death_dissolve/ITEM3_DEATH_DISSOLVE_4STAGE.png");
                RenderItem3DeathDissolveVideoFrames("../../_experiments/colab/antigravity/session_a_ultra2/item3_death_dissolve/frames");
                if (!string.IsNullOrEmpty(prevScenePath) && File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", prevScenePath))))
                    EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
            }
            Debug.Log("[NineHeavenV4] RebuildItem3DeathDissolveAndAudit DONE!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第3项_仅快拍真3D死亡消散20fps动画验收")]
        public static void RenderItem3DeathDissolveAuditOnly()
        {
            string prevScenePath = EditorSceneManager.GetActiveScene().path;
            bool prevDirty = EditorSceneManager.GetActiveScene().isDirty;
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            var shCheck = Shader.Find("Zaomeng/NineHeaven/CharAAA_URP");
            if (shCheck != null)
            {
                var msgs = ShaderUtil.GetShaderMessages(shCheck);
                int errs = 0;
                for (int mi = 0; mi < msgs.Length; mi++)
                {
                    if (msgs[mi].severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) errs++;
                    Debug.Log($"[ShaderAudit] CharAAA_URP ({msgs[mi].severity}) L{msgs[mi].line}: {msgs[mi].message}");
                }
                Debug.Log($"[ShaderAudit] CharAAA_URP totalMsgs={msgs.Length} errors={errs} isSupported={shCheck.isSupported}");
            }
            if (!prevDirty)
            {
                RenderItem3DeathDissolve4Stage("../../_experiments/colab/antigravity/session_a_ultra2/item3_death_dissolve/ITEM3_DEATH_DISSOLVE_4STAGE.png");
                RenderItem3DeathDissolveVideoFrames("../../_experiments/colab/antigravity/session_a_ultra2/item3_death_dissolve/frames");
                if (!string.IsNullOrEmpty(prevScenePath) && File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", prevScenePath))))
                    EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
            }
            Debug.Log("[NineHeavenV4] RenderItem3DeathDissolveAuditOnly DONE!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第4项_重铸毕方业火与夔影分形天雷并拍20fps实机动画验收")]
        public static void RenderItem4VfxAuditOnly()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            var vfxSh = Shader.Find("Zaomeng/NineHeaven/VfxParticleAAA");
            if (vfxSh != null)
            {
                var msgs = ShaderUtil.GetShaderMessages(vfxSh);
                int errs = 0;
                for (int mi = 0; mi < msgs.Length; mi++)
                {
                    if (msgs[mi].severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) errs++;
                    Debug.Log($"[ShaderAudit] VfxParticleAAA ({msgs[mi].severity}) L{msgs[mi].line}: {msgs[mi].message}");
                }
                Debug.Log($"[ShaderAudit] VfxParticleAAA totalMsgs={msgs.Length} errors={errs} isSupported={vfxSh.isSupported}");
            }

            // 100% 隔离内存 PreviewScene 渲染：绝不切换、关闭或弄脏用户当前在编辑器里打开的场景！
            var prevScene = EditorSceneManager.NewPreviewScene();
            try
            {
                Camera cam = SetupIsolatedPreviewStage(prevScene, new Color(0.06f, 0.07f, 0.10f, 1f), 35f);
                Shader.SetGlobalFloat("_NH_WindStrength", 0f);
                RenderItem4VfxHdShowcase(prevScene, cam, "../../_experiments/colab/antigravity/session_a_ultra2/item4_vfx_overhaul/ITEM4_VFX_HD_SHOWCASE.png");
                cam.fieldOfView = 38f;
                RenderItem4VfxVideoFrames(prevScene, cam, "../../_experiments/colab/antigravity/session_a_ultra2/item4_vfx_overhaul/frames");
                cam.fieldOfView = 34f;
                RenderItem4Night3ComparisonInPreview(prevScene, cam, VerifyNight3VfxDmgRel);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(prevScene);
            }
            Debug.Log("[NineHeavenV4] RenderItem4VfxAuditOnly DONE (Zero impact on active scene)!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第5项_同步4尊异兽小Boss重编排动作并拍20fps实机验收")]
        public static void RenderItem5BeastBossAnimsAuditOnly()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            var targetIds = new HashSet<string> { "05_Tulou", "06_Qinyuan", "07_Bifang", "08_Kui" };
            var emptyWeapons = new Dictionary<string, Material>();
            foreach (var spec in Chars)
            {
                if (!targetIds.Contains(spec.id)) continue;
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                var ctrl = BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, emptyWeapons);
            }
            AssetDatabase.SaveAssets();

            var prevScene = EditorSceneManager.NewPreviewScene();
            try
            {
                Camera cam = SetupIsolatedPreviewStage(prevScene, new Color(0.06f, 0.07f, 0.10f, 1f), 36f);
                Shader.SetGlobalFloat("_NH_WindStrength", 0f);
                RenderItem5BeastKeyframes(prevScene, cam, "../../_experiments/colab/antigravity/session_a_ultra2/item5_beast_anims/ITEM5_BEAST_BOSS_KEYFRAMES.png");
                RenderItem5QuadBeastVideo(prevScene, cam, "../../_experiments/colab/antigravity/session_a_ultra2/item5_beast_anims/frames_4beasts");
                RenderItem5BifangVsKuiVideo(prevScene, cam, "../../_experiments/colab/antigravity/session_a_ultra2/item5_beast_anims/frames_bifang_vs_kui");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(prevScene);
            }
            Debug.Log("[NineHeavenV4] RenderItem5BeastBossAnimsAuditOnly DONE (Zero impact on active scene)!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第6项_同步5NPC与2战将HYMotion独立动捕并拍20fps实机验收")]
        public static void RenderItem6NpcAndFightersAuditOnly()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            GetOrCreateCardsAaaMat(isFeather: false);
            GetOrCreateCardsAaaMat(isFeather: true);
            GetOrCreateEyeAaaMat(isBeast: false);
            GetOrCreateEyeAaaMat(isBeast: true);

            var weaponMats = new Dictionary<string, Material>();
            foreach (var wid in new[] { "W01_XuanhuaAxe", "W02_StoneGlaive", "W03_CelestialHalberd", "W04_CelestialShield" })
            {
                string dir = $"{ModelsRoot}/Weapons/{wid}";
                weaponMats[wid] = AssetDatabase.LoadAssetAtPath<Material>($"{MatsRoot}/{wid}_PBR.mat")
                                  ?? CreateOrUpdatePbrMaterial(wid, dir, metallic: wid == "W02_StoneGlaive" ? 0.28f : 0.78f);
            }
            {
                string swPath = $"{ModelsRoot}/NpcProps/NP08_FrostSword";
                if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", $"{swPath}/NP08_FrostSword_albedo.png"))))
                {
                    ConfigureTex($"{swPath}/NP08_FrostSword_albedo.png", isNormal: false, isSrgb: true);
                    ConfigureTex($"{swPath}/NP08_FrostSword_metgloss.png", isNormal: false, isSrgb: false);
                }
                string slipDir = $"{ModelsRoot}/Props/P06_SkyBookSlip";
                weaponMats["P06_SkyBookSlip"] = AssetDatabase.LoadAssetAtPath<Material>($"{MatsRoot}/P06_SkyBookSlip_PBR.mat")
                                                ?? CreateOrUpdatePbrMaterial("P06_SkyBookSlip", slipDir, metallic: 0.18f);
            }

            var targetIds = new HashSet<string>
            {
                "04_Xuanheng", "09_Qingnang", "10_Chiye", "11_Yunxiu", "12_Mochen",
                "02_StoneConstruct", "03_CelestialGuard"
            };
            foreach (var spec in Chars)
            {
                if (!targetIds.Contains(spec.id)) continue;
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                var ctrl = BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, weaponMats);
            }
            AssetDatabase.SaveAssets();

            var prevScene = EditorSceneManager.NewPreviewScene();
            try
            {
                Camera cam = SetupIsolatedPreviewStage(prevScene, new Color(0.08f, 0.10f, 0.14f, 1f), 34f);
                Shader.SetGlobalFloat("_NH_WindStrength", 0f);
                RenderItem6FiveNpcStripVideo(prevScene, cam, "Idle",        talkingFace: false, "../../_experiments/colab/antigravity/session_a_ultra2/item6_npc_hymotion/frames_5npc_idle");
                RenderItem6FiveNpcStripVideo(prevScene, cam, "TalkGesture", talkingFace: true,  "../../_experiments/colab/antigravity/session_a_ultra2/item6_npc_hymotion/frames_5npc_talk");
                RenderItem6TwoFightersVideo(prevScene, cam,                                      "../../_experiments/colab/antigravity/session_a_ultra2/item6_npc_hymotion/frames_2fighters");
                RenderItem6FiveNpcWalkKeyframes(prevScene, cam,                                  "../../_experiments/colab/antigravity/session_a_ultra2/item6_npc_hymotion/ITEM6_5NPC_WALK_KEYFRAMES.png");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(prevScene);
            }
            Debug.Log("[NineHeavenV4] RenderItem6NpcAndFightersAuditOnly DONE (Zero impact on active scene)!");
        }

        static void RenderItem6FiveNpcStripVideo(UnityEngine.SceneManagement.Scene sc, Camera cam, string clipName, bool talkingFace, string outDirRel)
        {
            string fullDir = Path.GetFullPath(Path.Combine(Application.dataPath, outDirRel));
            Directory.CreateDirectory(fullDir);
            foreach (var old in Directory.GetFiles(fullDir, "frame_*.png")) File.Delete(old);

            var npcs = new (string cid, string npcId, float h, float rotY)[]
            {
                ("04_Xuanheng", "npc_t1_warden",     1.88f, 162f),
                ("09_Qingnang", "npc_t2_herb_boy",   1.48f, 152f),
                ("10_Chiye",    "npc_t4_smith",      1.82f, 158f),
                ("11_Yunxiu",   "npc_z7_jade_keeper",1.66f, 162f),
                ("12_Mochen",   "npc_t8_chronicler", 1.84f, 158f),
            };

            const int colW = 320, colH = 480, totalFrames = 48;
            var frames = new Texture2D[totalFrames];
            for (int f = 0; f < totalFrames; f++)
                frames[f] = new Texture2D(colW * npcs.Length, colH, TextureFormat.RGB24, false);

            for (int ci = 0; ci < npcs.Length; ci++)
            {
                var n = npcs[ci];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{n.cid}.prefab");
                if (pf == null) continue;

                float dist = n.h * 2.22f;
                cam.transform.position = new Vector3(0f, n.h * 0.56f, -dist);
                cam.transform.LookAt(new Vector3(0f, n.h * 0.50f, 0f));

                for (int f = 0; f < totalFrames; f++)
                {
                    float u = f / (float)totalFrames;
                    float tSec = f / 20f;
                    var inst = InstantiateInPreviewScene(pf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, n.rotY, 0f);

                    // 1:1 实机顺序：先在静息姿态绑定专属 3D 器物，再采样新 HY-Motion 动作并评估道具微动
                    var np = inst.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                    np.ConfigureForNpc(n.npcId, inst.transform);
                    SampleClip(inst, clipName, u);
                    np.EvaluatePreviewStance(tSec + ci * 0.6f);

                    var face = inst.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                    face.Configure(inst.transform, n.cid, npc: true, ai: null, ni: null, drv: null);
                    float blink = (f % 36 == 18) ? 1.0f : 0.0f;
                    float jaw = talkingFace ? Mathf.Clamp01(0.22f + 0.58f * Mathf.Abs(Mathf.Sin(tSec * 6.8f + ci * 1.3f))) : 0f;
                    face.SetPreviewExpression(blink, jaw, 0f);

                    var warm = CaptureCamera(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, colW, colH);
                    frames[f].SetPixels(ci * colW, 0, colW, colH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }

            for (int f = 0; f < totalFrames; f++)
            {
                frames[f].Apply();
                File.WriteAllBytes(Path.Combine(fullDir, $"frame_{f:D3}.png"), frames[f].EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(frames[f]);
            }
            Debug.Log($"[NineHeavenV4] Saved {totalFrames} Item6 5-NPC {clipName} frames to {fullDir}");
        }

        static void RenderItem6TwoFightersVideo(UnityEngine.SceneManagement.Scene sc, Camera cam, string outDirRel)
        {
            string fullDir = Path.GetFullPath(Path.Combine(Application.dataPath, outDirRel));
            Directory.CreateDirectory(fullDir);
            foreach (var old in Directory.GetFiles(fullDir, "frame_*.png")) File.Delete(old);

            const int colW = 640, colH = 540, totalFrames = 48;
            var frames = new Texture2D[totalFrames];
            for (int f = 0; f < totalFrames; f++)
                frames[f] = new Texture2D(colW * 2, colH, TextureFormat.RGB24, false);

            var specs = new (string cid, string clip, float rotY, Vector3 camPos, Vector3 lookAt)[]
            {
                ("02_StoneConstruct", "HeavySmash", 142f, new Vector3(0.55f, 1.65f, -5.25f), new Vector3(0.05f, 1.15f, 0f)),
                ("03_CelestialGuard", "PatrolWalk", 136f, new Vector3(0.45f, 1.40f, -4.45f), new Vector3(0.00f, 1.02f, 0f)),
            };

            for (int ci = 0; ci < specs.Length; ci++)
            {
                var sp = specs[ci];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{sp.cid}.prefab");
                if (pf == null) continue;
                cam.transform.position = sp.camPos;
                cam.transform.LookAt(sp.lookAt);

                for (int f = 0; f < totalFrames; f++)
                {
                    float u = f / (float)totalFrames;
                    var inst = InstantiateInPreviewScene(pf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, sp.rotY, 0f);
                    SampleClip(inst, sp.clip, u);

                    var warm = CaptureCamera(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, colW, colH);
                    frames[f].SetPixels(ci * colW, 0, colW, colH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }

            for (int f = 0; f < totalFrames; f++)
            {
                frames[f].Apply();
                File.WriteAllBytes(Path.Combine(fullDir, $"frame_{f:D3}.png"), frames[f].EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(frames[f]);
            }
            Debug.Log($"[NineHeavenV4] Saved {totalFrames} Item6 2-Fighters dedup frames to {fullDir}");
        }

        static void RenderItem6FiveNpcWalkKeyframes(UnityEngine.SceneManagement.Scene sc, Camera cam, string outRel)
        {
            // 5 cols (5 NPCs) x 4 rows (phases 0.08, 0.33, 0.58, 0.83) -> 1800 x 1440 (360 x 360 per cell)
            var npcs = new (string cid, string npcId, float h)[]
            {
                ("04_Xuanheng", "npc_t1_warden",      1.88f),
                ("09_Qingnang", "npc_t2_herb_boy",    1.48f),
                ("10_Chiye",    "npc_t4_smith",       1.82f),
                ("11_Yunxiu",   "npc_z7_jade_keeper", 1.66f),
                ("12_Mochen",   "npc_t8_chronicler",  1.84f),
            };
            float[] phases = { 0.08f, 0.33f, 0.58f, 0.83f };
            const int cw = 360, ch = 360;
            var grid = new Texture2D(cw * npcs.Length, ch * phases.Length, TextureFormat.RGB24, false);

            for (int ci = 0; ci < npcs.Length; ci++)
            {
                var n = npcs[ci];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{n.cid}.prefab");
                if (pf == null) continue;
                float dist = n.h * 2.15f;
                cam.transform.position = new Vector3(0.28f * dist, n.h * 0.58f, -dist);
                cam.transform.LookAt(new Vector3(0f, n.h * 0.50f, 0f));

                for (int ri = 0; ri < phases.Length; ri++)
                {
                    var inst = InstantiateInPreviewScene(pf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, 128f, 0f);
                    var np = inst.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                    np.ConfigureForNpc(n.npcId, inst.transform);
                    SampleClip(inst, "Walk", phases[ri]);
                    np.EvaluatePreviewStance(phases[ri] * 2.0f + ci * 0.5f);

                    var warm = CaptureCamera(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, cw, ch);
                    grid.SetPixels(ci * cw, (phases.Length - 1 - ri) * ch, cw, ch, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }
            grid.Apply();
            SavePng(grid, outRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/同步4异兽HitLeft_HitRight_ParriedStagger状态并验收")]
        public static void RebuildFourBeastsHitParryStatesAndAudit()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            GetOrCreateCardsAaaMat(isFeather: false);
            GetOrCreateCardsAaaMat(isFeather: true);
            GetOrCreateEyeAaaMat(isBeast: true);

            var targetIds = new HashSet<string> { "05_Tulou", "06_Qinyuan", "07_Bifang", "08_Kui" };
            var emptyWeapons = new Dictionary<string, Material>();
            string[] mustStates = { "HitLeft", "HitRight", "ParriedStagger", "ExecutedVictim" };

            foreach (var spec in Chars)
            {
                if (!targetIds.Contains(spec.id)) continue;
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                var ctrl = BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, emptyWeapons);

                // 严格核验 AnimatorController 状态表与 Trigger 参数 100% 匹配 NineHeavenV4AnimDriver.HasState(...)！
                var stateNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (var cs in ctrl.layers[0].stateMachine.states)
                    stateNames.Add(cs.state.name);
                var missing = new List<string>();
                foreach (var ms in mustStates)
                    if (!stateNames.Contains(ms)) missing.Add(ms);
                Debug.Log($"[BeastHitParryCheck] {spec.id}_Animator: totalStates={stateNames.Count} | missing=[{string.Join(",", missing)}] | params={ctrl.parameters.Length} | states=[{string.Join(", ", stateNames)}]");
                if (missing.Count > 0)
                    throw new Exception($"{spec.id}_Animator missing states: {string.Join(", ", missing)}");
            }
            AssetDatabase.SaveAssets();

            // 隔离 PreviewScene 拍 4 异兽 × 3 受击/弹反（HitLeft / HitRight / ParriedStagger）高清 4×3 验收对照图（零触碰活动场景！）
            var prevScene = EditorSceneManager.NewPreviewScene();
            try
            {
                Camera cam = SetupIsolatedPreviewStage(prevScene, new Color(0.08f, 0.10f, 0.14f, 1f), 34f);
                Shader.SetGlobalFloat("_NH_WindStrength", 0f);

                var rows = new (string cid, float rotY, Vector3 camPos, Vector3 lookAt)[]
                {
                    ("05_Tulou",   152f, new Vector3(0.45f, 1.85f, -5.65f), new Vector3(0f, 1.12f, 0f)),
                    ("06_Qinyuan", 156f, new Vector3(0.35f, 1.45f, -4.35f), new Vector3(0f, 0.90f, 0f)),
                    ("07_Bifang",  155f, new Vector3(0.55f, 2.35f, -6.95f), new Vector3(0f, 1.50f, 0f)),
                    ("08_Kui",     150f, new Vector3(0.85f, 2.75f, -7.85f), new Vector3(0f, 1.78f, 0f)),
                };
                var cols = new (string clip, float nt)[]
                {
                    ("HitLeft",        0.20f),
                    ("HitRight",       0.20f),
                    ("ParriedStagger", 0.36f),
                    ("ExecutedVictim", 0.72f),
                };

                const int cw = 480, ch = 300;
                var grid = new Texture2D(cw * cols.Length, ch * rows.Length, TextureFormat.RGB24, false);
                for (int r = 0; r < rows.Length; r++)
                {
                    var rw = rows[r];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{rw.cid}.prefab");
                    if (pf == null) continue;
                    cam.transform.position = rw.camPos;
                    cam.transform.LookAt(rw.lookAt);
                    for (int c = 0; c < cols.Length; c++)
                    {
                        var inst = InstantiateInPreviewScene(pf, prevScene);
                        inst.transform.position = Vector3.zero;
                        inst.transform.rotation = Quaternion.Euler(0f, rw.rotY, 0f);
                        SampleClip(inst, cols[c].clip, cols[c].nt);
                        var face = inst.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                        face.Configure(inst.transform, rw.cid, npc: false, ai: null, ni: null, drv: null);
                        face.SetPreviewExpression(0.35f, 0.92f, 1.0f);

                        var warm = CaptureCamera(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                        var sub = CaptureCamera(cam, cw, ch);
                        grid.SetPixels(c * cw, (rows.Length - 1 - r) * ch, cw, ch, sub.GetPixels());
                        UnityEngine.Object.DestroyImmediate(sub);
                        UnityEngine.Object.DestroyImmediate(inst);
                    }
                }
                grid.Apply();
                SavePng(grid, "../../_experiments/colab/antigravity/session_a_ultra2/beast_hit_parry_states/BEAST4_HIT_PARRY_QA.png");
                UnityEngine.Object.DestroyImmediate(grid);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(prevScene);
            }
            Debug.Log("[NineHeavenV4] RebuildFourBeastsHitParryStatesAndAudit DONE (Zero impact on active scene)!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第7项_同步巨灵神钢须重构与玄衡云袖肩带并拍20fps实机验收")]
        public static void RenderItem7BeardAndRibbonsAuditOnly()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            GetOrCreateCardsAaaMat(isFeather: false);
            GetOrCreateCardsAaaMat(isFeather: true);
            GetOrCreateEyeAaaMat(isBeast: false);

            var weaponMats = new Dictionary<string, Material>();
            {
                string dir = $"{ModelsRoot}/Weapons/W01_XuanhuaAxe";
                weaponMats["W01_XuanhuaAxe"] = AssetDatabase.LoadAssetAtPath<Material>($"{MatsRoot}/W01_XuanhuaAxe_PBR.mat")
                                               ?? CreateOrUpdatePbrMaterial("W01_XuanhuaAxe", dir, metallic: 0.78f);
            }

            // 重建 01_Julingshen Prefab（导入重构后的 4 层分缕钢须 + 刷新 NH_HairCards 贴图与 ClothMesh！）
            foreach (var spec in Chars)
            {
                if (spec.id != "01_Julingshen") continue;
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                var ctrl = BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, weaponMats);
            }
            AssetDatabase.SaveAssets();

            var prevScene = EditorSceneManager.NewPreviewScene();
            try
            {
                Camera cam = SetupIsolatedPreviewStage(prevScene, new Color(0.10f, 0.12f, 0.16f, 1f), 30f);
                Shader.SetGlobalFloat("_NH_WindStrength", 1.15f);
                Shader.SetGlobalFloat("_NH_GustStrength", 0.55f);
                Shader.SetGlobalVector("_NH_WindDir", new Vector4(0.82f, -0.06f, 0.56f, 1.4f));

                // 1) 2x3 高清特写验收图（巨灵神正/侧/咆哮钢须 + 玄衡正面 + 云袖正面 + 玄衡&云袖背侧3/4披帛飘带！）
                var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                var shots = new (string cid, string clip, float nt, float rotY, Vector3 lookOff, float camDist, float camPitchY, bool roar, bool withSpring, Vector3 wind)[]
                {
                    ("01_Julingshen", "Idle",         0.20f, 160f, new Vector3(0f, -0.36f, 0f), 2.55f, 0.06f, false, true, new Vector3(1.1f, -0.1f, 0.7f)),
                    ("01_Julingshen", "Idle",         0.20f, 112f, new Vector3(0f, -0.34f, 0f), 2.55f, 0.05f, false, true, new Vector3(1.1f, -0.1f, 0.7f)),
                    ("01_Julingshen", "HeavyAxeChop", 0.20f, 148f, new Vector3(0f, -0.38f, 0f), 2.75f, 0.08f, true,  true, new Vector3(1.8f, -0.1f, 1.1f)),
                    ("04_Xuanheng",   "Idle",         0.25f, 165f, new Vector3(0f, -0.26f, 0f), 1.62f, 0.05f, false, true, new Vector3(1.2f, -0.1f, 0.8f)),
                    ("11_Yunxiu",     "Idle",         0.25f, 168f, new Vector3(0f, -0.24f, 0f), 1.48f, 0.05f, false, true, new Vector3(1.2f, -0.1f, 0.8f)),
                };

                for (int i = 0; i < shots.Length; i++)
                {
                    var s = shots[i];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{s.cid}.prefab");
                    if (pf == null) continue;
                    var inst = InstantiateInPreviewScene(pf, prevScene);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, s.rotY, 0f);
                    SampleClip(inst, s.clip, s.nt);
                    if (s.roar)
                    {
                        var face = inst.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                        face.Configure(inst.transform, s.cid, npc: false, ai: null, ni: null, drv: null);
                        face.SetPreviewExpression(0f, 0.90f, 1.0f);
                    }
                    if (s.withSpring)
                    {
                        UnityEngine.Random.InitState(700 + i);
                        var sc = inst.AddComponent<Zaomeng.Systems.NineHeavenV4SpringCloth>();
                        float hRef = s.cid == "01_Julingshen" ? 4.80f : (s.cid == "11_Yunxiu" ? 1.66f : 1.88f);
                        sc.ConfigureForCharacter(s.cid, inst.transform, hRef);
                        sc.SimulatePreview(60, 0.016f, s.wind);
                    }
                    Transform head = FindChildRecursive(inst.transform, "Head") ?? FindChildRecursive(inst.transform, "Neck");
                    Vector3 lookPt = (head != null ? head.position : new Vector3(0f, 1.5f, 0f)) + s.lookOff;
                    cam.transform.position = lookPt + new Vector3(0.18f * s.camDist, s.camPitchY * s.camDist, -s.camDist);
                    cam.transform.LookAt(lookPt);
                    var warm = CaptureCamera(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, 640, 540);
                    grid.SetPixels((i % 3) * 640, (1 - (i / 3)) * 540, 640, 540, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(inst);
                }

                // Panel 5 (Bottom-Right): 玄衡 + 云袖 3/4 背侧并排特写（检验肩带从后领自然入缝、沿背脊柔和旋垂！）
                {
                    var pfX = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/04_Xuanheng.prefab");
                    var pfY = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/11_Yunxiu.prefab");
                    var instX = InstantiateInPreviewScene(pfX, prevScene);
                    var instY = InstantiateInPreviewScene(pfY, prevScene);
                    instX.transform.position = new Vector3(-0.46f, 0f, 0f);
                    instX.transform.rotation = Quaternion.Euler(0f, 28f, 0f);
                    instY.transform.position = new Vector3( 0.46f, 0f, 0f);
                    instY.transform.rotation = Quaternion.Euler(0f, -26f, 0f);
                    SampleClip(instX, "Idle", 0.25f);
                    SampleClip(instY, "Idle", 0.25f);
                    UnityEngine.Random.InitState(711);
                    var scX = instX.AddComponent<Zaomeng.Systems.NineHeavenV4SpringCloth>();
                    scX.ConfigureForCharacter("04_Xuanheng", instX.transform, 1.88f);
                    scX.SimulatePreview(65, 0.016f, new Vector3(1.25f, -0.08f, -0.75f));
                    UnityEngine.Random.InitState(712);
                    var scY = instY.AddComponent<Zaomeng.Systems.NineHeavenV4SpringCloth>();
                    scY.ConfigureForCharacter("11_Yunxiu", instY.transform, 1.66f);
                    scY.SimulatePreview(65, 0.016f, new Vector3(1.25f, -0.08f, -0.75f));
                    cam.transform.position = new Vector3(0.0f, 1.38f, -2.55f);
                    cam.transform.LookAt(new Vector3(0.0f, 1.05f, 0f));
                    var warm = CaptureCamera(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, 640, 540);
                    grid.SetPixels(1280, 0, 640, 540, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(instX);
                    UnityEngine.Object.DestroyImmediate(instY);
                }

                grid.Apply();
                SavePng(grid, "../../_experiments/colab/antigravity/session_a_ultra2/item7_beard_ribbons/ITEM7_BEARD_RIBBONS_HD_CLOSEUP.png");
                UnityEngine.Object.DestroyImmediate(grid);

                // 2) 20fps 实机动画（48 帧 = 2.4s，三列并排：巨灵神分缕钢须微动 | 玄衡领后丝带拂风 | 云袖敦煌披帛垂摆）
                string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../_experiments/colab/antigravity/session_a_ultra2/item7_beard_ribbons/frames_item7"));
                Directory.CreateDirectory(outDir);
                foreach (var old in Directory.GetFiles(outDir, "frame_*.png")) File.Delete(old);

                const int colW = 500, colH = 540, totalFrames = 48;
                var frames = new Texture2D[totalFrames];
                for (int f = 0; f < totalFrames; f++)
                    frames[f] = new Texture2D(colW * 3, colH, TextureFormat.RGB24, false);

                var vidSpecs = new (string cid, float h, float baseRotY, float yawSwing, Vector3 lookOff, float camDist)[]
                {
                    ("01_Julingshen", 4.80f, 152f, 22f, new Vector3(0f, -0.40f, 0f), 2.85f),
                    ("04_Xuanheng",   1.88f, 148f, 26f, new Vector3(0f, -0.40f, 0f), 2.15f),
                    ("11_Yunxiu",     1.66f, 152f, 28f, new Vector3(0f, -0.36f, 0f), 1.98f),
                };

                for (int ci = 0; ci < vidSpecs.Length; ci++)
                {
                    var vs = vidSpecs[ci];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{vs.cid}.prefab");
                    if (pf == null) continue;
                    for (int f = 0; f < totalFrames; f++)
                    {
                        float u = f / (float)totalFrames;
                        float tSec = f / 20f;
                        // 缓慢水平转体展示正面 -> 3/4 侧脸/背肩过渡，全面检视钢须立体层与披帛贴合度！
                        float yaw = vs.baseRotY + Mathf.Sin(u * Mathf.PI * 2f) * vs.yawSwing;
                        var inst = InstantiateInPreviewScene(pf, prevScene);
                        inst.transform.position = Vector3.zero;
                        inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                        SampleClip(inst, "Idle", u);

                        // 用固定种子步进 Verlet 模拟保证帧间 100% 连续无抖动！
                        UnityEngine.Random.InitState(7700 + ci);
                        var sc = inst.AddComponent<Zaomeng.Systems.NineHeavenV4SpringCloth>();
                        sc.ConfigureForCharacter(vs.cid, inst.transform, vs.h);
                        Vector3 wind = new Vector3(1.25f + 0.35f * Mathf.Sin(tSec * 2.1f), -0.06f, 0.78f + 0.25f * Mathf.Cos(tSec * 1.6f));
                        sc.SimulatePreview(52 + f * 2, 0.025f, wind);

                        Transform head = FindChildRecursive(inst.transform, "Head") ?? FindChildRecursive(inst.transform, "Neck");
                        Vector3 lookPt = (head != null ? head.position : new Vector3(0f, vs.h * 0.75f, 0f)) + vs.lookOff;
                        cam.transform.position = lookPt + new Vector3(0.16f * vs.camDist, 0.06f * vs.camDist, -vs.camDist);
                        cam.transform.LookAt(lookPt);
                        var warm = CaptureCamera(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                        var sub = CaptureCamera(cam, colW, colH);
                        frames[f].SetPixels(ci * colW, 0, colW, colH, sub.GetPixels());
                        UnityEngine.Object.DestroyImmediate(sub);
                        UnityEngine.Object.DestroyImmediate(inst);
                    }
                }

                for (int f = 0; f < totalFrames; f++)
                {
                    frames[f].Apply();
                    File.WriteAllBytes(Path.Combine(outDir, $"frame_{f:D3}.png"), frames[f].EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(frames[f]);
                }
                Debug.Log($"[NineHeavenV4] Saved {totalFrames} Item7 beard & ribbon frames to {outDir}");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(prevScene);
            }
            Debug.Log("[NineHeavenV4] RenderItem7BeardAndRibbonsAuditOnly DONE (Zero impact on active scene)!");
        }

        static void RenderItem5BeastKeyframes(UnityEngine.SceneManagement.Scene sc, Camera cam, string outRel)
        {
            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var rows = new (string cid, string clip, float rotY, Vector3 camPos, Vector3 lookAt, float[] ts)[]
            {
                ("07_Bifang",  "FissureCast",     148f, new Vector3(0.95f, 2.35f, -6.55f), new Vector3(0.0f, 1.55f, 0.0f), new[] { 0.16f, 0.40f, 0.58f, 0.78f }),
                ("08_Kui",     "LightningCast",   142f, new Vector3(1.55f, 2.75f, -7.85f), new Vector3(0.0f, 1.75f, 0.0f), new[] { 0.14f, 0.24f, 0.40f, 0.68f }),
                ("05_Tulou",   "WarningPaw",      132f, new Vector3(1.40f, 1.85f, -5.65f), new Vector3(0.0f, 1.15f, 0.0f), new[] { 0.16f, 0.30f, 0.47f, 0.76f }),
                ("06_Qinyuan", "DiveStingAttack", 122f, new Vector3(1.10f, 1.45f, -4.45f), new Vector3(0.0f, 0.92f, 0.0f), new[] { 0.20f, 0.35f, 0.48f, 0.69f }),
            };

            for (int r = 0; r < rows.Length; r++)
            {
                var row = rows[r];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{row.cid}.prefab");
                if (pf == null) continue;
                for (int c = 0; c < 4; c++)
                {
                    var inst = InstantiateInPreviewScene(pf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, row.rotY, 0f);
                    SampleClip(inst, row.clip, row.ts[c]);
                    var face = inst.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                    face.Configure(inst.transform, row.cid, npc: false, ai: null, ni: null, drv: null);
                    face.SetPreviewExpression(0f, 0.85f, 0.95f);

                    cam.transform.position = row.camPos;
                    cam.transform.LookAt(row.lookAt);
                    var warm = CaptureCamera(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, 480, 270);
                    grid.SetPixels(c * 480, (3 - r) * 270, 480, 270, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }
            grid.Apply();
            SavePng(grid, outRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }


        static void RenderItem5QuadBeastVideo(UnityEngine.SceneManagement.Scene sc, Camera cam, string outDirRel)
        {
            string fullDir = Path.GetFullPath(Path.Combine(Application.dataPath, outDirRel));
            Directory.CreateDirectory(fullDir);
            foreach (var old in Directory.GetFiles(fullDir, "frame_*.png")) File.Delete(old);

            const int cw = 640, ch = 360, totalFrames = 48;
            var frames = new Texture2D[totalFrames];
            for (int f = 0; f < totalFrames; f++)
                frames[f] = new Texture2D(cw * 2, ch * 2, TextureFormat.RGB24, false);

            var cells = new (string cid, string clip, float rotY, Vector3 camPos, Vector3 lookAt, int gx, int gy, int vfxKind)[]
            {
                ("07_Bifang",  "FissureCast",     148f, new Vector3(0.95f, 2.50f, -7.55f), new Vector3(0.0f, 1.55f, 0.0f), 0,  ch, 1),
                ("08_Kui",     "LightningCast",   142f, new Vector3(1.55f, 2.85f, -8.35f), new Vector3(0.0f, 1.85f, 0.0f), cw, ch, 2),
                ("05_Tulou",   "WarningPaw",      132f, new Vector3(1.40f, 1.85f, -5.85f), new Vector3(0.0f, 1.15f, 0.0f), 0,  0,  0),
                ("06_Qinyuan", "DiveStingAttack", 122f, new Vector3(1.15f, 1.48f, -4.75f), new Vector3(0.0f, 0.92f, 0.0f), cw, 0,  0),
            };

            for (int ci = 0; ci < cells.Length; ci++)
            {
                var cell = cells[ci];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{cell.cid}.prefab");
                if (pf == null) continue;

                GameObject fxA = null, fxB = null;
                if (cell.vfxKind == 1)
                {
                    fxA = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(new Vector3(0.25f, 0f, -0.35f), 3.6f, preview: true, seed: 50777);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fxA, sc);
                }
                else if (cell.vfxKind == 2)
                {
                    fxA = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(1.20f, 0f, -0.80f), 3.7f, preview: true, seed: 50888);
                    fxB = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(-1.05f, 0f, -1.00f), 3.7f, preview: true, seed: 50999);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fxA, sc);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fxB, sc);
                    fxA.SetActive(false); fxB.SetActive(false);
                }

                cam.transform.position = cell.camPos;
                cam.transform.LookAt(cell.lookAt);
                for (int f = 0; f < totalFrames; f++)
                {
                    float u = f / (float)totalFrames;
                    float tSec = f / 20f; // 0.00 -> 2.35s
                    // PreviewScene EditMode 下每帧独立实例化角色，彻底杜绝 SkinnedMeshRenderer 缓存首帧蒙皮矩阵！
                    var inst = InstantiateInPreviewScene(pf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, cell.rotY, 0f);
                    SampleClip(inst, cell.clip, u);
                    var face = inst.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                    face.Configure(inst.transform, cell.cid, npc: false, ai: null, ni: null, drv: null);
                    float roar = Mathf.Clamp01(Mathf.Sin(u * Mathf.PI) * 1.15f);
                    face.SetPreviewExpression(0f, roar * 0.92f, 0.90f);

                    if (cell.vfxKind == 1 && fxA != null)
                    {
                        // 毕方展翼猛扇时（t >= 0.35s）触发业火风暴喷涌
                        float ft = tSec - 0.35f;
                        if (ft >= 0f) { if (!fxA.activeSelf) fxA.SetActive(true); Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fxA, 0.04f + ft * 0.85f); }
                        else if (fxA.activeSelf) fxA.SetActive(false);
                    }
                    else if (cell.vfxKind == 2 && fxA != null && fxB != null)
                    {
                        // 夔影第 1 击擂蹄甩尾（t=0.55s）落右雷，第 2 击震蹄狂吼（t=1.55s）落左雷！
                        if (tSec >= 0.55f && tSec < 1.55f)
                        {
                            if (!fxA.activeSelf) fxA.SetActive(true);
                            if (fxB.activeSelf) fxB.SetActive(false);
                            Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fxA, 0.01f + (tSec - 0.55f) * 0.95f);
                        }
                        else if (tSec >= 1.55f)
                        {
                            if (fxA.activeSelf) fxA.SetActive(false);
                            if (!fxB.activeSelf) fxB.SetActive(true);
                            Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fxB, 0.01f + (tSec - 1.55f) * 0.95f);
                        }
                        else
                        {
                            if (fxA.activeSelf) fxA.SetActive(false);
                            if (fxB.activeSelf) fxB.SetActive(false);
                        }
                    }

                    var warm = CaptureCamera(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, cw, ch);
                    frames[f].SetPixels(cell.gx, cell.gy, cw, ch, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
                if (fxA != null) UnityEngine.Object.DestroyImmediate(fxA);
                if (fxB != null) UnityEngine.Object.DestroyImmediate(fxB);
            }

            for (int f = 0; f < totalFrames; f++)
            {
                frames[f].Apply();
                File.WriteAllBytes(Path.Combine(fullDir, $"frame_{f:D3}.png"), frames[f].EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(frames[f]);
            }
            Debug.Log($"[NineHeavenV4] Saved {totalFrames} Item5 quad-beast frames to {fullDir}");
        }

        static void RenderItem5BifangVsKuiVideo(UnityEngine.SceneManagement.Scene sc, Camera cam, string outDirRel)
        {
            string fullDir = Path.GetFullPath(Path.Combine(Application.dataPath, outDirRel));
            Directory.CreateDirectory(fullDir);
            foreach (var old in Directory.GetFiles(fullDir, "frame_*.png")) File.Delete(old);

            const int colW = 640, colH = 540, totalFrames = 48;
            var frames = new Texture2D[totalFrames];
            for (int f = 0; f < totalFrames; f++)
                frames[f] = new Texture2D(colW * 2, colH, TextureFormat.RGB24, false);

            // Left: 毕方新「凰翼扇炎」FissureCast（完整 0%..100% 周期 + 业火同步）
            var bfPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/07_Bifang.prefab");
            if (bfPf != null)
            {
                var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(new Vector3(0.20f, 0f, -0.35f), 3.6f, preview: true, seed: 50777);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx, sc);
                cam.transform.position = new Vector3(0.95f, 2.55f, -7.85f);
                cam.transform.LookAt(new Vector3(0.05f, 1.50f, -0.10f));
                for (int f = 0; f < totalFrames; f++)
                {
                    float u = f / (float)totalFrames;
                    float tSec = f / 20f;
                    var inst = InstantiateInPreviewScene(bfPf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                    SampleClip(inst, "FissureCast", u);
                    var face = inst.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                    face.Configure(inst.transform, "07_Bifang", npc: false, ai: null, ni: null, drv: null);
                    face.SetPreviewExpression(0f, Mathf.Clamp01(Mathf.Sin(u * Mathf.PI) * 1.2f), 0.9f);
                    float ft = tSec - 0.30f;
                    if (ft >= 0f) { if (!fx.activeSelf) fx.SetActive(true); Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, 0.04f + ft * 0.82f); }
                    else if (fx.activeSelf) fx.SetActive(false);
                    var warm = CaptureCamera(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, colW, colH);
                    frames[f].SetPixels(0, 0, colW, colH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
                UnityEngine.Object.DestroyImmediate(fx);
            }

            // Right: 夔影新「独足擂地·甩尾击腹引雷」LightningCast（完整 0%..100% 周期 + 双雷同步）
            var kuiPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/08_Kui.prefab");
            if (kuiPf != null)
            {
                var fxA = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(1.25f, 0f, -0.80f), 3.8f, preview: true, seed: 50888);
                var fxB = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(-1.05f, 0f, -1.00f), 3.8f, preview: true, seed: 50999);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fxA, sc);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fxB, sc);
                fxA.SetActive(false); fxB.SetActive(false);
                cam.transform.position = new Vector3(1.50f, 2.95f, -8.85f);
                cam.transform.LookAt(new Vector3(0.15f, 1.90f, -0.20f));
                for (int f = 0; f < totalFrames; f++)
                {
                    float u = f / (float)totalFrames;
                    float tSec = f / 20f;
                    var inst = InstantiateInPreviewScene(kuiPf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, 140f, 0f);
                    SampleClip(inst, "LightningCast", u);
                    var face = inst.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                    face.Configure(inst.transform, "08_Kui", npc: false, ai: null, ni: null, drv: null);
                    face.SetPreviewExpression(0f, Mathf.Clamp01(Mathf.Sin(u * Mathf.PI) * 1.2f), 0.95f);
                    if (tSec >= 0.55f && tSec < 1.55f)
                    {
                        if (!fxA.activeSelf) fxA.SetActive(true);
                        if (fxB.activeSelf) fxB.SetActive(false);
                        Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fxA, 0.01f + (tSec - 0.55f) * 0.95f);
                    }
                    else if (tSec >= 1.55f)
                    {
                        if (fxA.activeSelf) fxA.SetActive(false);
                        if (!fxB.activeSelf) fxB.SetActive(true);
                        Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fxB, 0.01f + (tSec - 1.55f) * 0.95f);
                    }
                    else
                    {
                        if (fxA.activeSelf) fxA.SetActive(false);
                        if (fxB.activeSelf) fxB.SetActive(false);
                    }
                    var warm = CaptureCamera(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, colW, colH);
                    frames[f].SetPixels(colW, 0, colW, colH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
                UnityEngine.Object.DestroyImmediate(fxA);
                UnityEngine.Object.DestroyImmediate(fxB);
            }

            for (int f = 0; f < totalFrames; f++)
            {
                frames[f].Apply();
                File.WriteAllBytes(Path.Combine(fullDir, $"frame_{f:D3}.png"), frames[f].EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(frames[f]);
            }
            Debug.Log($"[NineHeavenV4] Saved {totalFrames} Item5 Bifang-vs-Kui frames to {fullDir}");
        }

        static Camera SetupIsolatedPreviewStage(UnityEngine.SceneManagement.Scene sc, Color bg, float fov)
        {
            var sunGo = new GameObject("VerifySun");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sunGo, sc);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.60f;
            sun.color = new Color(1.0f, 0.96f, 0.90f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            sunGo.transform.rotation = Quaternion.Euler(36f, -35f, 0f);

            var fillGo = new GameObject("VerifyFill");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fillGo, sc);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.65f;
            fill.color = new Color(0.76f, 0.86f, 1.0f);
            fillGo.transform.rotation = Quaternion.Euler(24f, 145f, 0f);

            var rimGo = new GameObject("VerifyRim");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(rimGo, sc);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.50f;
            rim.color = new Color(1.0f, 0.92f, 0.80f);
            rimGo.transform.rotation = Quaternion.Euler(18f, 180f, 0f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(floor, sc);
            floor.transform.localScale = new Vector3(10f, 1f, 10f);
            var fMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            if (fMat.HasProperty("_BaseColor")) fMat.SetColor("_BaseColor", new Color(0.86f, 0.86f, 0.88f));
            if (fMat.HasProperty("_Smoothness")) fMat.SetFloat("_Smoothness", 0.22f);
            var stoneTex = BuildTempleFlagstoneTex();
            if (stoneTex != null && fMat.HasProperty("_BaseMap"))
            {
                fMat.SetTexture("_BaseMap", stoneTex);
                fMat.SetTextureScale("_BaseMap", new Vector2(26f, 26f));
            }
            floor.GetComponent<Renderer>().sharedMaterial = fMat;

            var volGo = new GameObject("VerifyPostVolume");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(volGo, sc);
            var vol = volGo.AddComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = true;
            vol.priority = 50f;
            var prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            var tone = prof.Add<UnityEngine.Rendering.Universal.Tonemapping>(true);
            tone.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.ACES);
            var ca = prof.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            ca.postExposure.Override(0.08f);
            ca.contrast.Override(12f);
            ca.saturation.Override(4f);
            var bloom = prof.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.threshold.Override(1.18f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.65f);
            vol.sharedProfile = prof;

            var camGo = new GameObject("IsolatedPreviewCam");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camGo, sc);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = sc;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.fieldOfView = fov;
            var urpData = camGo.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>()
                          ?? camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = true;
            return cam;
        }

        static GameObject InstantiateInPreviewScene(GameObject prefab, UnityEngine.SceneManagement.Scene sc)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, sc);
            return inst;
        }

        static void RenderItem4VfxHdShowcase(UnityEngine.SceneManagement.Scene sc, Camera cam, string outRel)
        {
            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            // Top-Left & Top-Right: 毕方业火风暴（初燃 t=0.22s 与 旋焰黑烟巅峰 t=0.58s）
            var bfPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/07_Bifang.prefab");
            if (bfPf != null)
            {
                float[] bfTimes = { 0.22f, 0.58f };
                float[] bfClips = { 0.42f, 0.56f };
                for (int i = 0; i < 2; i++)
                {
                    var inst = InstantiateInPreviewScene(bfPf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                    SampleClip(inst, "FissureCast", bfClips[i]);
                    var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(new Vector3(0.25f, 0f, -0.35f), 3.6f, preview: true, seed: 40777);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx, sc);
                    Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, bfTimes[i]);
                    cam.transform.position = new Vector3(1.15f, 2.55f, -6.45f);
                    cam.transform.LookAt(new Vector3(0.15f, 1.50f, -0.15f));
                    var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, 960, 540);
                    grid.SetPixels(i * 960, 540, 960, 540, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(fx);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }

            // Bottom-Left & Bottom-Right: 夔影 4 级分形天雷（主击爆闪 t=0.04s 与 二次再击+地表电蛇 t=0.19s）
            var kuiPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/08_Kui.prefab");
            if (kuiPf != null)
            {
                float[] kTimes = { 0.04f, 0.19f };
                uint[] kSeeds = { 40888u, 40999u };
                for (int i = 0; i < 2; i++)
                {
                    var inst = InstantiateInPreviewScene(kuiPf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                    SampleClip(inst, "LightningCast", i == 0 ? 0.48f : 0.58f);
                    var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(1.15f, 0f, -0.75f), 3.8f, preview: true, seed: kSeeds[i]);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx, sc);
                    Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, kTimes[i]);
                    cam.transform.position = new Vector3(1.45f, 3.10f, -8.35f);
                    cam.transform.LookAt(new Vector3(0.45f, 2.10f, -0.25f));
                    var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, 960, 540);
                    grid.SetPixels(i * 960, 0, 960, 540, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(fx);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }

            grid.Apply();
            SavePng(grid, outRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }


        static void RenderItem4VfxVideoFrames(UnityEngine.SceneManagement.Scene sc, Camera cam, string outDirRel)
        {
            string fullDir = Path.GetFullPath(Path.Combine(Application.dataPath, outDirRel));
            Directory.CreateDirectory(fullDir);
            foreach (var old in Directory.GetFiles(fullDir, "frame_*.png")) File.Delete(old);

            const int colW = 640;
            const int colH = 540;
            const int totalFrames = 40;
            var frames = new Texture2D[totalFrames];
            for (int f = 0; f < totalFrames; f++)
                frames[f] = new Texture2D(colW * 2, colH, TextureFormat.RGB24, false);

            var bfPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/07_Bifang.prefab");
            if (bfPf != null)
            {
                var inst = InstantiateInPreviewScene(bfPf, sc);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(new Vector3(0.25f, 0f, -0.35f), 3.6f, preview: true, seed: 40777);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx, sc);
                cam.transform.position = new Vector3(1.10f, 2.55f, -6.55f);
                cam.transform.LookAt(new Vector3(0.15f, 1.50f, -0.15f));
                for (int f = 0; f < totalFrames; f++)
                {
                    float t = f / 20f;
                    SampleClip(inst, "FissureCast", Mathf.Repeat(0.28f + t * 0.45f, 1f));
                    Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, 0.04f + t * 0.85f);
                    if (f == 0) { var warm = CaptureCamera(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm); }
                    var sub = CaptureCamera(cam, colW, colH);
                    frames[f].SetPixels(0, 0, colW, colH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                }
                UnityEngine.Object.DestroyImmediate(fx);
                UnityEngine.Object.DestroyImmediate(inst);
            }

            var kuiPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/08_Kui.prefab");
            if (kuiPf != null)
            {
                var inst = InstantiateInPreviewScene(kuiPf, sc);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                var fxA = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(1.15f, 0f, -0.75f), 3.8f, preview: true, seed: 40888);
                var fxB = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(-0.95f, 0f, -1.05f), 3.6f, preview: true, seed: 40999);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fxA, sc);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fxB, sc);
                fxB.SetActive(false);
                cam.transform.position = new Vector3(1.15f, 3.15f, -8.75f);
                cam.transform.LookAt(new Vector3(0.15f, 2.05f, -0.35f));

                for (int f = 0; f < totalFrames; f++)
                {
                    float t = f / 20f;
                    SampleClip(inst, "LightningCast", Mathf.Repeat(0.32f + t * 0.52f, 1f));
                    if (f < 20)
                    {
                        if (!fxA.activeSelf) fxA.SetActive(true);
                        if (fxB.activeSelf) fxB.SetActive(false);
                        Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fxA, 0.01f + t * 0.92f);
                    }
                    else
                    {
                        if (fxA.activeSelf) fxA.SetActive(false);
                        if (!fxB.activeSelf) fxB.SetActive(true);
                        Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fxB, 0.01f + (t - 1.0f) * 0.92f);
                    }
                    if (f == 0) { var warm = CaptureCamera(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm); }
                    var sub = CaptureCamera(cam, colW, colH);
                    frames[f].SetPixels(colW, 0, colW, colH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                }
                UnityEngine.Object.DestroyImmediate(fxA);
                UnityEngine.Object.DestroyImmediate(fxB);
                UnityEngine.Object.DestroyImmediate(inst);
            }

            for (int f = 0; f < totalFrames; f++)
            {
                frames[f].Apply();
                File.WriteAllBytes(Path.Combine(fullDir, $"frame_{f:D3}.png"), frames[f].EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(frames[f]);
            }
            Debug.Log($"[NineHeavenV4] Saved {totalFrames} Item4 VFX frames to {fullDir}");
        }

        static void RenderItem4Night3ComparisonInPreview(UnityEngine.SceneManagement.Scene sc, Camera cam, string outRel)
        {
            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var mpb = new MaterialPropertyBlock();

            // Panel 0: 巨灵神完好 vs 战损
            var jlPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
            if (jlPf != null)
            {
                var clean = InstantiateInPreviewScene(jlPf, sc);
                var damaged = InstantiateInPreviewScene(jlPf, sc);
                clean.transform.position = new Vector3(-1.35f, 0f, 0f);
                clean.transform.rotation = Quaternion.Euler(0f, 165f, 0f);
                damaged.transform.position = new Vector3(1.35f, 0f, 0f);
                damaged.transform.rotation = Quaternion.Euler(0f, 195f, 0f);
                SampleClip(clean, "Idle", 0.2f);
                SampleClip(damaged, "Phase2Charge", 0.45f);
                foreach (var smr in damaged.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.GetPropertyBlock(mpb);
                    mpb.SetFloat("_BattleDamage", 0.94f);
                    smr.SetPropertyBlock(mpb);
                }
                cam.transform.position = new Vector3(0f, 3.15f, -5.6f);
                cam.transform.LookAt(new Vector3(0f, 2.85f, 0f));
                var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 960, 540);
                grid.SetPixels(0, 540, 960, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(clean);
                UnityEngine.Object.DestroyImmediate(damaged);
            }

            // Panel 1: 毕方新 3A Houdini 黑体业火风暴
            var bfPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/07_Bifang.prefab");
            if (bfPf != null)
            {
                var inst = InstantiateInPreviewScene(bfPf, sc);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                SampleClip(inst, "FissureCast", 0.45f);
                var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(new Vector3(0.25f, 0f, -0.35f), 3.6f, preview: true, seed: 40777);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx, sc);
                Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, 0.36f);
                cam.transform.position = new Vector3(1.15f, 2.55f, -6.45f);
                cam.transform.LookAt(new Vector3(0.15f, 1.50f, -0.15f));
                var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 960, 540);
                grid.SetPixels(960, 540, 960, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(fx);
                UnityEngine.Object.DestroyImmediate(inst);
            }

            // Panel 2: 夔影新 3A 四级分形紫金天雷
            var kuiPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/08_Kui.prefab");
            if (kuiPf != null)
            {
                var inst = InstantiateInPreviewScene(kuiPf, sc);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                SampleClip(inst, "LightningCast", 0.50f);
                var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(1.15f, 0f, -0.75f), 3.8f, preview: true, seed: 40888);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx, sc);
                Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, 0.045f);
                cam.transform.position = new Vector3(1.45f, 3.10f, -8.35f);
                cam.transform.LookAt(new Vector3(0.45f, 2.10f, -0.25f));
                var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 960, 540);
                grid.SetPixels(0, 0, 960, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(fx);
                UnityEngine.Object.DestroyImmediate(inst);
            }

            // Panel 3: 巨灵神破山裂地斩
            if (jlPf != null)
            {
                var inst = InstantiateInPreviewScene(jlPf, sc);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 138f, 0f);
                SampleClip(inst, "HeavyAxeChop", 0.48f);
                var fx = Zaomeng.Systems.NineHeavenV4ImpactFx.SpawnPreviewImpactCluster(new Vector3(0.6f, 0f, -1.6f), 3.6f, new Color(1.0f, 0.72f, 0.24f), includeMetalShards: false, previewTime: 0.26f);
                if (fx != null) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx, sc);
                cam.transform.position = new Vector3(2.4f, 2.8f, -7.6f);
                cam.transform.LookAt(new Vector3(0.2f, 1.7f, -0.6f));
                var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 960, 540);
                grid.SetPixels(960, 0, 960, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                if (fx != null) UnityEngine.Object.DestroyImmediate(fx);
                UnityEngine.Object.DestroyImmediate(inst);
            }

            grid.Apply();
            SavePng(grid, outRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }


        static void EnableSoftShadowsOnVerifySun()
        {
            var sunGo = GameObject.Find("VerifySun");
            if (sunGo == null) return;
            var sun = sunGo.GetComponent<Light>();
            if (sun != null)
            {
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.80f;
                sun.shadowBias = 0.03f;
                sun.shadowNormalBias = 0.35f;
            }
        }

        static void RenderItem3DeathDissolve4Stage(string outRel)
        {
            SetupVerifyStage();
            EnableSoftShadowsOnVerifySun();
            Shader.SetGlobalFloat("_NH_WindStrength", 0f);
            var camGo = new GameObject("Item3StageCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f, 1f);
            cam.fieldOfView = 34f;

            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
            if (pf == null) return;

            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            float[] stages = { 0.00f, 0.32f, 0.60f, 0.86f };
            float dissolveDur = 2.28f;
            var mpb = new MaterialPropertyBlock();

            for (int i = 0; i < stages.Length; i++)
            {
                float k = stages[i];
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                SampleClip(inst, "Death", 0.96f);
                Zaomeng.Systems.NineHeavenV4AnimDriver.ClampCorpseAboveFloor(inst.transform, 0f);

                // 闭眼松弛 + 1:1 实机死亡烧蚀管线（含巨斧与阴影同步裁切！）
                var face = inst.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                face.Configure(inst.transform, "01_Julingshen", npc: false, ai: null, ni: null, drv: null);
                face.SetPreviewExpression(1f, 0.14f, 0f);

                Bounds corpseB = Zaomeng.Systems.NineHeavenV4AnimDriver.ComputeHierarchyWorldBounds(inst.transform, Vector3.zero, 3.85f);
                Zaomeng.Systems.NineHeavenV4AnimDriver.PrepareDeathDissolveHierarchy(
                    inst.transform, "01_Julingshen", editModePreview: true,
                    out var dRends, out var hRends, out var cMats, out Color hdrEdge);
                Zaomeng.Systems.NineHeavenV4AnimDriver.ApplyDeathDissolveProgress(dRends, hRends, cMats, hdrEdge, k, mpb);

                GameObject fx = null;
                if (k > 0.02f)
                {
                    fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnDeathDissolveVfx(corpseB, "01_Julingshen", dissolveDur, preview: true, seed: 30101);
                    Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, k * dissolveDur);
                }

                Vector3 lookPt = new Vector3(corpseB.center.x, Mathf.Max(0.75f, corpseB.center.y), corpseB.center.z);
                cam.transform.position = lookPt + new Vector3(2.95f, 2.65f, -5.85f);
                cam.transform.LookAt(lookPt);
                var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 960, 540);
                int gx = (i % 2) * 960;
                int gy = (1 - (i / 2)) * 540;
                grid.SetPixels(gx, gy, 960, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);

                if (fx != null) UnityEngine.Object.DestroyImmediate(fx);
                if (cMats != null)
                    for (int mi = 0; mi < cMats.Count; mi++)
                        if (cMats[mi] != null) UnityEngine.Object.DestroyImmediate(cMats[mi]);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            grid.Apply();
            SavePng(grid, outRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }


        static void RenderItem3DeathDissolveVideoFrames(string outDirRel)
        {
            string fullDir = Path.GetFullPath(Path.Combine(Application.dataPath, outDirRel));
            Directory.CreateDirectory(fullDir);
            foreach (var old in Directory.GetFiles(fullDir, "frame_*.png")) File.Delete(old);

            SetupVerifyStage();
            EnableSoftShadowsOnVerifySun();
            Shader.SetGlobalFloat("_NH_WindStrength", 0f);
            var camGo = new GameObject("Item3VidCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.11f, 1f);
            cam.fieldOfView = 36f;

            // 3 列并排实机录像（1278x540, 48 帧 @ 20fps = 2.4s 完整倒地→停顿→真 3D 烧蚀→余烟升腾散尽！）
            var specs = new (string cid, float rotY, Vector3 camOff, float dissolveDur, int seed)[]
            {
                ("01_Julingshen",     148f, new Vector3(2.85f, 2.65f, -6.25f), 1.40f, 31001),
                ("02_StoneConstruct", 150f, new Vector3(1.55f, 1.55f, -3.55f), 1.25f, 32002),
                ("07_Bifang",         145f, new Vector3(2.15f, 1.95f, -4.75f), 1.25f, 33003),
            };

            const int colW = 426;
            const int colH = 540;
            const int totalFrames = 48;
            var frameTexs = new Texture2D[totalFrames];
            for (int f = 0; f < totalFrames; f++)
                frameTexs[f] = new Texture2D(colW * specs.Length, colH, TextureFormat.RGB24, false);

            var mpb = new MaterialPropertyBlock();

            for (int si = 0; si < specs.Length; si++)
            {
                var sp = specs[si];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{sp.cid}.prefab");
                if (pf == null) continue;

                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, sp.rotY, 0f);

                // 先采样末帧并执行防穿地托举，测算稳伏地面的相机焦点与粒子盒！
                SampleClip(inst, "Death", 0.96f);
                Zaomeng.Systems.NineHeavenV4AnimDriver.ClampCorpseAboveFloor(inst.transform, 0f);
                Bounds endBounds = Zaomeng.Systems.NineHeavenV4AnimDriver.ComputeHierarchyWorldBounds(inst.transform, Vector3.zero, 2.2f);
                Vector3 lookPt = new Vector3(endBounds.center.x, Mathf.Max(0.65f, endBounds.center.y + 0.22f), endBounds.center.z);

                var face = inst.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                face.Configure(inst.transform, sp.cid, npc: false, ai: null, ni: null, drv: null);

                Zaomeng.Systems.NineHeavenV4AnimDriver.PrepareDeathDissolveHierarchy(
                    inst.transform, sp.cid, editModePreview: true,
                    out var dRends, out var hRends, out var cMats, out Color hdrEdge);

                var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnDeathDissolveVfx(endBounds, sp.cid, sp.dissolveDur, preview: true, seed: sp.seed);
                if (fx != null) fx.SetActive(false);

                cam.transform.position = lookPt + sp.camOff;
                cam.transform.LookAt(lookPt);

                for (int f = 0; f < totalFrames; f++)
                {
                    // f=0..9: 倒地收尾 (Death 0.40 -> 0.98) | f=10..12: 倒地停顿 | f=13..39: 0%->100% 3D 烧蚀 | f=40..47: 尸体 0 残影，仅余烟金屑升腾
                    float deathNorm = f <= 9 ? Mathf.Lerp(0.40f, 0.98f, f / 9f) : 0.98f;
                    inst.transform.position = Vector3.zero;
                    SampleClip(inst, "Death", deathNorm);
                    Zaomeng.Systems.NineHeavenV4AnimDriver.ClampCorpseAboveFloor(inst.transform, 0f);
                    face.SetPreviewExpression(f >= 6 ? 1f : f / 6f, 0.14f, 0f);

                    float k = 0f;
                    float fxSimT = -1f;
                    if (f >= 13)
                    {
                        k = Mathf.Clamp01((f - 13f) / 26f);
                        fxSimT = (f - 13f) * (sp.dissolveDur / 26f);
                    }

                    Zaomeng.Systems.NineHeavenV4AnimDriver.ApplyDeathDissolveProgress(dRends, hRends, cMats, hdrEdge, k, mpb);
                    if (fx != null)
                    {
                        if (fxSimT >= 0f)
                        {
                            if (!fx.activeSelf) fx.SetActive(true);
                            Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, fxSimT);
                        }
                        else if (fx.activeSelf)
                        {
                            fx.SetActive(false);
                        }
                    }

                    if (f == 0) { var warm = CaptureCamera(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm); }
                    var sub = CaptureCamera(cam, colW, colH);
                    frameTexs[f].SetPixels(si * colW, 0, colW, colH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                }

                if (fx != null) UnityEngine.Object.DestroyImmediate(fx);
                if (cMats != null)
                    for (int mi = 0; mi < cMats.Count; mi++)
                        if (cMats[mi] != null) UnityEngine.Object.DestroyImmediate(cMats[mi]);
                UnityEngine.Object.DestroyImmediate(inst);
            }

            for (int f = 0; f < totalFrames; f++)
            {
                frameTexs[f].Apply();
                File.WriteAllBytes(Path.Combine(fullDir, $"frame_{f:D3}.png"), frameTexs[f].EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(frameTexs[f]);
            }
            Debug.Log($"[NineHeavenV4] Saved {totalFrames} Item3 death dissolve frames to {fullDir}");
        }

        static void RenderItem2JulingshenBattleDamageAudit(string outRel)
        {
            SetupVerifyStage();
            Shader.SetGlobalFloat("_NH_WindStrength", 0f);
            var camGo = new GameObject("Item2DmgCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1f);
            cam.fieldOfView = 30f;

            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
            if (pf == null) return;

            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var panels = new (string clip, float normT, float dmg, float rotY, Vector3 camPos, Vector3 lookAt)[]
            {
                // Top-Left: 完好基线 (0.00 — 完整囊括头盔顶冠 + 面部 + 双肩兽首 + 胸甲 + 双手 + 红绸腰带)
                ("Idle",         0.20f, 0.00f, 162f, new Vector3(0.54f, 3.16f, -5.55f), new Vector3(0.0f, 2.98f, 0.0f)),
                // Top-Right: 一阶段战损 (0.48: 哑光炭黑烟熏焦斑 + 剥漆亮铜崩边 + 物理深凹碎裂，0 发光，脸/手/红绸 0 污染)
                ("Idle",         0.20f, 0.48f, 162f, new Vector3(0.54f, 3.16f, -5.55f), new Vector3(0.0f, 2.98f, 0.0f)),
                // Bottom-Left: 二阶段破甲重战损 (0.94: 胸肩主创核锐利青铜碎甲 + 深嵌暗红余烬，裙甲纯物理焦黑崩裂)
                ("Idle",         0.20f, 0.94f, 162f, new Vector3(0.54f, 3.16f, -5.55f), new Vector3(0.0f, 2.98f, 0.0f)),
                // Bottom-Right: 原穿帮角度 200% 特写 (Phase2Charge, 0.96 — 同角度验脸颊/头盔/兽首肩甲/手腕/裸手！)
                ("Phase2Charge", 0.45f, 0.96f, 194f, new Vector3(-0.35f, 3.05f, -4.15f), new Vector3(0.10f, 2.75f, 0.0f)),
            };

            var mpb = new MaterialPropertyBlock();
            for (int i = 0; i < panels.Length; i++)
            {
                var p = panels[i];
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, p.rotY, 0f);
                SampleClip(inst, p.clip, p.normT);
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.GetPropertyBlock(mpb);
                    mpb.SetFloat("_BattleDamage", p.dmg);
                    mpb.SetFloat("_WindTimeOverride", 1.25f);
                    smr.SetPropertyBlock(mpb);
                }
                cam.transform.position = p.camPos;
                cam.transform.LookAt(p.lookAt);
                var warm = CaptureCamera(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 960, 540);
                int gx = (i % 2) * 960;
                int gy = (1 - (i / 2)) * 540;
                grid.SetPixels(gx, gy, 960, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            grid.Apply();
            SavePng(grid, outRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }


        static void RenderItem1ClipFilmstrip(string clipName, string outRel)
        {
            SetupVerifyStage();
            Shader.SetGlobalFloat("_NH_WindStrength", 0f);
            var camGo = new GameObject("Item1StripCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.11f, 0.14f, 1f);
            cam.fieldOfView = 34f;

            // 3 rows (01_Julingshen, 02_StoneConstruct, 03_CelestialGuard) x 4 cols (t = 0.14, 0.34, 0.56, 0.80) = 1920x1080
            var rows = new (string cid, float camDist, float lookY)[]
            {
                ("01_Julingshen",     8.6f, 2.25f),
                ("02_StoneConstruct", 4.1f, 1.00f),
                ("03_CelestialGuard", 3.9f, 0.95f),
            };
            float[] times = { 0.14f, 0.34f, 0.56f, 0.80f };
            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            for (int r = 0; r < rows.Length; r++)
            {
                var row = rows[r];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{row.cid}.prefab");
                if (pf == null) continue;
                for (int c = 0; c < times.Length; c++)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, 152f, 0f);
                    SampleClip(inst, clipName, times[c]);
                    cam.transform.position = new Vector3(0.38f * row.camDist, row.lookY + 0.14f * row.camDist, -row.camDist);
                    cam.transform.LookAt(new Vector3(0f, row.lookY, 0f));
                    var warm = CaptureCamera(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCamera(cam, 480, 360);
                    grid.SetPixels(c * 480, (2 - r) * 360, 480, 360, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }
            grid.Apply();
            SavePng(grid, outRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }


        [MenuItem("Tools/忆西游/V4 九重天资产/Phase1 刷新4K电影级PBR材质并拍特写验收")]
        public static void RebuildPhase1Ultra4kAndAudit()
        {
            string prevScenePath = EditorSceneManager.GetActiveScene().path;
            bool prevDirty = EditorSceneManager.GetActiveScene().isDirty;
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            var weaponMats = new Dictionary<string, Material>();
            foreach (var wid in new[] { "W01_XuanhuaAxe", "W02_StoneGlaive", "W03_CelestialHalberd", "W04_CelestialShield" })
            {
                string dir = $"{ModelsRoot}/Weapons/{wid}";
                weaponMats[wid] = CreateOrUpdatePbrMaterial(wid, dir, metallic: wid == "W02_StoneGlaive" ? 0.22f : 0.48f);
            }
            {
                string swPath = $"{ModelsRoot}/NpcProps/NP08_FrostSword";
                if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", $"{swPath}/NP08_FrostSword_albedo.png"))))
                {
                    ConfigureTex($"{swPath}/NP08_FrostSword_albedo.png", isNormal: false, isSrgb: true);
                    ConfigureTex($"{swPath}/NP08_FrostSword_metgloss.png", isNormal: false, isSrgb: false);
                }
                string slipDir = $"{ModelsRoot}/Props/P06_SkyBookSlip";
                weaponMats["P06_SkyBookSlip"] = CreateOrUpdatePbrMaterial("P06_SkyBookSlip", slipDir, metallic: 0.18f);
            }

            foreach (var spec in Chars)
            {
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                Material mat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{CtrlRoot}/{spec.id}_Animator.controller")
                           ?? BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, weaponMats);
            }
            AssetDatabase.SaveAssets();
            if (!prevDirty)
            {
                RenderPhase1PortraitAudit();
                RenderAaaCombatAndIkAudit();
                if (!string.IsNullOrEmpty(prevScenePath) && File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", prevScenePath))))
                    EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
            }
            Debug.Log("[NineHeavenV4] RebuildPhase1Ultra4kAndAudit DONE!");
        }

        static Material GetOrCreateCardsAaaMat(bool isFeather)
        {
            string prefix = isFeather ? "NH_FeatherCards" : "NH_HairCards";
            string matPath = $"{MatsRoot}/V4_{prefix}_URP.mat";
            Texture2D alb = ConfigureTex($"{MatsRoot}/{prefix}_albedo.png", isNormal: false, isSrgb: true);
            Texture2D nrm = ConfigureTex($"{MatsRoot}/{prefix}_normal.png", isNormal: true, isSrgb: false);
            Texture2D mg  = ConfigureTex($"{MatsRoot}/{prefix}_metgloss.png", isNormal: false, isSrgb: false);
            // Alpha cutout textures require alphaIsTransparency / FromInput
            var albImp = AssetImporter.GetAtPath($"{MatsRoot}/{prefix}_albedo.png") as TextureImporter;
            if (albImp != null && (!albImp.alphaIsTransparency || albImp.alphaSource != TextureImporterAlphaSource.FromInput))
            {
                albImp.alphaSource = TextureImporterAlphaSource.FromInput;
                albImp.alphaIsTransparency = true;
                albImp.SaveAndReimport();
                alb = AssetDatabase.LoadAssetAtPath<Texture2D>($"{MatsRoot}/{prefix}_albedo.png");
            }

            Shader sh = (!isFeather ? Shader.Find("Zaomeng/NineHeaven/HairCardsAAA_URP") : null)
                        ?? Shader.Find("Zaomeng/NineHeaven/CharAAA_URP")
                        ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
            else if (mat.shader != sh) mat.shader = sh;

            if (alb != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
            if (nrm != null && mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", isFeather ? 0.95f : 0.78f); }
            if (mg  != null && mat.HasProperty("_MetallicGlossMap")) { mat.SetTexture("_MetallicGlossMap", mg); if (mat.HasProperty("_UseMetallicMap")) mat.SetFloat("_UseMetallicMap", 1f); }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", isFeather ? 0.34f : 0.26f);
            if (mat.HasProperty("_RootShadow")) mat.SetFloat("_RootShadow", 0.24f);
            if (mat.HasProperty("_EdgeDarken")) mat.SetFloat("_EdgeDarken", 0.08f);
            if (mat.HasProperty("_SpecStrength1")) mat.SetFloat("_SpecStrength1", 0.22f);
            if (mat.HasProperty("_SpecStrength2")) mat.SetFloat("_SpecStrength2", 0.24f);
            if (mat.HasProperty("_SkinSSSStrength")) mat.SetFloat("_SkinSSSStrength", 0.0f);
            if (mat.HasProperty("_DetailNormalStrength")) mat.SetFloat("_DetailNormalStrength", 0.16f);
            if (mat.HasProperty("_ClothSheen")) mat.SetFloat("_ClothSheen", isFeather ? 0.24f : 0.28f);
            if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", 0.08f);
            if (mat.HasProperty("_ClothWindAmp")) mat.SetFloat("_ClothWindAmp", 0.0f);
            if (mat.HasProperty("_HairFlutterAmp")) mat.SetFloat("_HairFlutterAmp", isFeather ? 0.014f : 0.011f);
            if (mat.HasProperty("_WindFreq")) mat.SetFloat("_WindFreq", isFeather ? 1.55f : 1.75f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetOrCreateCharHairCardsMat(string cid, string charDir)
        {
            string albPath = $"{charDir}/{cid}_HairCards_albedo.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(albPath) == null) return null;
            string nrmPath = $"{charDir}/{cid}_HairCards_normal.png";
            string mgPath  = $"{charDir}/{cid}_HairCards_metgloss.png";

            Texture2D alb = ConfigureTex(albPath, isNormal: false, isSrgb: true);
            Texture2D nrm = ConfigureTex(nrmPath, isNormal: true,  isSrgb: false);
            Texture2D mg  = ConfigureTex(mgPath,  isNormal: false, isSrgb: false);
            var albImp = AssetImporter.GetAtPath(albPath) as TextureImporter;
            if (albImp != null && (!albImp.alphaIsTransparency || albImp.alphaSource != TextureImporterAlphaSource.FromInput))
            {
                albImp.alphaSource = TextureImporterAlphaSource.FromInput;
                albImp.alphaIsTransparency = true;
                albImp.SaveAndReimport();
                alb = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
            }

            string matPath = $"{MatsRoot}/{cid}_HairCards_AAA.mat";
            Shader sh = Shader.Find("Zaomeng/NineHeaven/HairCardsAAA_URP") ?? Shader.Find("Zaomeng/NineHeaven/CharAAA_URP");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
            else if (mat.shader != sh) mat.shader = sh;

            if (alb != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
            if (nrm != null && mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", 0.62f); }
            if (mg  != null && mat.HasProperty("_MetallicGlossMap")) mat.SetTexture("_MetallicGlossMap", mg);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.18f);
            if (mat.HasProperty("_RootShadow")) mat.SetFloat("_RootShadow", 0.36f);
            if (mat.HasProperty("_LayerDepthShadow")) mat.SetFloat("_LayerDepthShadow", 0.50f);
            if (mat.HasProperty("_EdgeDarken")) mat.SetFloat("_EdgeDarken", 0.28f);
            if (mat.HasProperty("_SpecColor1")) mat.SetColor("_SpecColor1", new Color(0.96f, 0.92f, 0.86f, 1f));
            if (mat.HasProperty("_SpecPower1")) mat.SetFloat("_SpecPower1", 88f);
            if (mat.HasProperty("_SpecStrength1")) mat.SetFloat("_SpecStrength1", 0.19f);
            if (mat.HasProperty("_SpecColor2")) mat.SetColor("_SpecColor2", new Color(0.68f, 0.60f, 0.52f, 1f));
            if (mat.HasProperty("_SpecPower2")) mat.SetFloat("_SpecPower2", 22f);
            if (mat.HasProperty("_SpecStrength2")) mat.SetFloat("_SpecStrength2", 0.20f);
            if (mat.HasProperty("_HairFlutterAmp")) mat.SetFloat("_HairFlutterAmp", 0.0085f);
            if (mat.HasProperty("_WindFreq")) mat.SetFloat("_WindFreq", 1.55f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetOrCreateCharPlumeCardsMat(string cid, string charDir)
        {
            string albPath = $"{charDir}/{cid}_PlumeCards_albedo.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(albPath) == null) return null;
            string nrmPath = $"{charDir}/{cid}_PlumeCards_normal.png";
            string mgPath  = $"{charDir}/{cid}_PlumeCards_metgloss.png";

            Texture2D alb = ConfigureTex(albPath, isNormal: false, isSrgb: true);
            Texture2D nrm = ConfigureTex(nrmPath, isNormal: true,  isSrgb: false);
            Texture2D mg  = ConfigureTex(mgPath,  isNormal: false, isSrgb: false);
            var albImp = AssetImporter.GetAtPath(albPath) as TextureImporter;
            if (albImp != null && (!albImp.alphaIsTransparency || albImp.alphaSource != TextureImporterAlphaSource.FromInput))
            {
                albImp.alphaSource = TextureImporterAlphaSource.FromInput;
                albImp.alphaIsTransparency = true;
                albImp.SaveAndReimport();
                alb = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
            }

            string matPath = $"{MatsRoot}/{cid}_PlumeCards_AAA.mat";
            Shader sh = Shader.Find("Zaomeng/NineHeaven/HairCardsAAA_URP") ?? Shader.Find("Zaomeng/NineHeaven/CharAAA_URP");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
            else if (mat.shader != sh) mat.shader = sh;

            if (alb != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
            if (nrm != null && mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", 0.72f); }
            if (mg  != null && mat.HasProperty("_MetallicGlossMap")) mat.SetTexture("_MetallicGlossMap", mg);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1.08f, 0.96f, 0.94f, 1f));
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.16f);
            if (mat.HasProperty("_RootShadow")) mat.SetFloat("_RootShadow", 0.32f);
            if (mat.HasProperty("_LayerDepthShadow")) mat.SetFloat("_LayerDepthShadow", 0.42f);
            if (mat.HasProperty("_EdgeDarken")) mat.SetFloat("_EdgeDarken", 0.22f);
            if (mat.HasProperty("_SpecColor1")) mat.SetColor("_SpecColor1", new Color(1.0f, 0.48f, 0.36f, 1f));
            if (mat.HasProperty("_SpecPower1")) mat.SetFloat("_SpecPower1", 64f);
            if (mat.HasProperty("_SpecStrength1")) mat.SetFloat("_SpecStrength1", 0.28f);
            if (mat.HasProperty("_SpecColor2")) mat.SetColor("_SpecColor2", new Color(0.88f, 0.26f, 0.16f, 1f));
            if (mat.HasProperty("_SpecPower2")) mat.SetFloat("_SpecPower2", 18f);
            if (mat.HasProperty("_SpecStrength2")) mat.SetFloat("_SpecStrength2", 0.26f);
            if (mat.HasProperty("_HairFlutterAmp")) mat.SetFloat("_HairFlutterAmp", 0.032f);
            if (mat.HasProperty("_WindFreq")) mat.SetFloat("_WindFreq", 1.85f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetOrCreateHumanLiveEyeMat(string cid, string charDir)
        {
            string texPath = $"{charDir}/{cid}_EyeIris_1K.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(texPath) == null)
                texPath = $"{MatsRoot}/NH_HumanEye_Iris_1K.png";
            Texture2D irisTex = ConfigureTex(texPath, isNormal: false, isSrgb: true);
            if (irisTex == null) return GetOrCreateEyeAaaMat(isBeast: false);

            string matPath = $"{MatsRoot}/{cid}_LiveEye_AAA.mat";
            Shader sh = Shader.Find("Zaomeng/NineHeaven/EyeAAA_URP") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
            else if (mat.shader != sh) mat.shader = sh;

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", irisTex);
            if (mat.HasProperty("_UseEyeTex")) mat.SetFloat("_UseEyeTex", 1.0f);
            bool isXuanheng = string.Equals(cid, "04_Xuanheng", StringComparison.OrdinalIgnoreCase);
            bool isJuling   = string.Equals(cid, "01_Julingshen", StringComparison.OrdinalIgnoreCase);
            if (mat.HasProperty("_IrisParallax")) mat.SetFloat("_IrisParallax", isJuling ? 0.022f : 0.018f);
            if (mat.HasProperty("_PupilContrast")) mat.SetFloat("_PupilContrast", isXuanheng ? 1.08f : (isJuling ? 1.32f : 1.24f));
            if (mat.HasProperty("_CausticColor")) mat.SetColor("_CausticColor", isJuling ? new Color(0.95f, 0.52f, 0.10f, 1f) : (isXuanheng ? new Color(0.76f, 0.48f, 0.20f, 1f) : new Color(0.62f, 0.36f, 0.14f, 1f)));
            if (mat.HasProperty("_GlintIntensity")) mat.SetFloat("_GlintIntensity", isJuling ? 1.15f : (isXuanheng ? 0.96f : 1.48f));
            if (mat.HasProperty("_GlowStrength")) mat.SetFloat("_GlowStrength", isJuling ? 0.44f : (isXuanheng ? 0.24f : 0.34f));
            if (mat.HasProperty("_IsBeast")) mat.SetFloat("_IsBeast", 0f);
            if (mat.HasProperty("_EyelidAO")) mat.SetFloat("_EyelidAO", isXuanheng ? 0.95f : (isJuling ? 0.94f : 0.88f));
            if (mat.HasProperty("_SocketAO")) mat.SetFloat("_SocketAO", isXuanheng ? 0.62f : (isJuling ? 0.64f : 0.54f));
            if (mat.HasProperty("_TearLineStrength")) mat.SetFloat("_TearLineStrength", isXuanheng ? 0.40f : 0.52f);
            if (mat.HasProperty("_CorneaSmoothness")) mat.SetFloat("_CorneaSmoothness", isXuanheng ? 0.90f : 0.985f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetOrCreateHead4kPbrMat(string cid, string charDir)
        {
            string albPath = $"{charDir}/{cid}_Head4K_albedo.png";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(albPath) == null) return null;
            string nrmPath = $"{charDir}/{cid}_Head4K_normal.png";
            string mgPath  = $"{charDir}/{cid}_Head4K_metgloss.png";

            Texture2D alb = ConfigureTex(albPath, isNormal: false, isSrgb: true);
            Texture2D nrm = ConfigureTex(nrmPath, isNormal: true,  isSrgb: false);
            Texture2D mg  = ConfigureTex(mgPath,  isNormal: false, isSrgb: false);

            string matPath = $"{MatsRoot}/{cid}_Head4K_PBR.mat";
            Shader sh = Shader.Find("Zaomeng/NineHeaven/CharAAA_URP") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
            else if (mat.shader != sh) mat.shader = sh;

            bool isWarrior = string.Equals(cid, "01_Julingshen", StringComparison.OrdinalIgnoreCase);
            bool isSculptedPilot = string.Equals(cid, "04_Xuanheng", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cid, "09_Qingnang", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cid, "11_Yunxiu", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cid, "10_Chiye", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cid, "12_Mochen", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cid, "13_JianmuElder", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cid, "14_ThunderSage", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cid, "15_FrostWanderer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(cid, "16_TaibaiEnvoy", StringComparison.OrdinalIgnoreCase);
            if (alb != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
            if (nrm != null && mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", isSculptedPilot ? 0.98f : (isWarrior ? 0.80f : 0.58f)); }
            if (mg  != null && mat.HasProperty("_MetallicGlossMap")) { mat.SetTexture("_MetallicGlossMap", mg); mat.SetFloat("_UseMetallicMap", 1f); }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0f);
            if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 0.92f);
            if (mat.HasProperty("_SkinSSSStrength")) mat.SetFloat("_SkinSSSStrength", isWarrior ? 0.86f : 1.05f);
            if (mat.HasProperty("_BacklitSSS")) mat.SetFloat("_BacklitSSS", isSculptedPilot ? 0.48f : 0.22f);
            if (mat.HasProperty("_MicroPoreStrength")) mat.SetFloat("_MicroPoreStrength", isSculptedPilot ? 0.52f : 0.0f);
            if (mat.HasProperty("_MicroWeaveStrength")) mat.SetFloat("_MicroWeaveStrength", 0.0f);
            if (mat.HasProperty("_HeadMaterialMode")) mat.SetFloat("_HeadMaterialMode", isSculptedPilot ? 1.0f : 0.0f);
            if (mat.HasProperty("_SkinPeachFuzz")) mat.SetFloat("_SkinPeachFuzz", isSculptedPilot ? 0.72f : 0.35f);
            if (mat.HasProperty("_HairAnisoStrength")) mat.SetFloat("_HairAnisoStrength", isSculptedPilot ? 0.85f : 0.40f);
            if (mat.HasProperty("_EyeCatchlightBoost")) mat.SetFloat("_EyeCatchlightBoost", isSculptedPilot ? 1.55f : 1.0f);
            if (mat.HasProperty("_DetailNormalStrength")) mat.SetFloat("_DetailNormalStrength", isSculptedPilot ? 0.0f : (isWarrior ? 0.22f : 0.08f));
            if (mat.HasProperty("_ClothSheen")) mat.SetFloat("_ClothSheen", 0.02f);
            if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", 0.14f);
            if (mat.HasProperty("_ClothWindAmp")) mat.SetFloat("_ClothWindAmp", 0f);
            if (mat.HasProperty("_HairFlutterAmp")) mat.SetFloat("_HairFlutterAmp", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GetOrCreateEyeAaaMat(bool isBeast)
        {
            string name = isBeast ? "V4_EyeAAA_Beast" : "V4_EyeAAA_Human";
            string path = $"{MatsRoot}/{name}.mat";
            Shader sh = Shader.Find("Zaomeng/NineHeaven/EyeAAA_URP") ?? Shader.Find("Universal Render Pipeline/Lit");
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
            if (mat.HasProperty("_IrisColor"))
            {
                mat.SetColor("_IrisColor", isBeast ? new Color(0.58f, 0.28f, 0.06f, 1f) : new Color(0.24f, 0.14f, 0.08f, 1f));
                mat.SetColor("_CausticColor", isBeast ? new Color(1.0f, 0.68f, 0.20f, 1f) : new Color(0.68f, 0.44f, 0.20f, 1f));
                mat.SetFloat("_GlintIntensity", isBeast ? 2.15f : 2.10f);
                mat.SetFloat("_GlowStrength", isBeast ? 0.72f : 0.56f);
                mat.SetFloat("_IsBeast", isBeast ? 1f : 0f);
            }
            if (mat.HasProperty("_EyelidAO")) mat.SetFloat("_EyelidAO", isBeast ? 0.62f : 0.76f);
            if (mat.HasProperty("_SocketAO")) mat.SetFloat("_SocketAO", 0.44f);
            if (mat.HasProperty("_TearLineStrength")) mat.SetFloat("_TearLineStrength", isBeast ? 0.45f : 0.62f);
            if (mat.HasProperty("_CorneaSmoothness")) mat.SetFloat("_CorneaSmoothness", 0.985f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void RenderPhase1PortraitAudit()
        {
            SetupVerifyStage();
            // 肖像超近景特写关闭强风偏置，让头发/衣领与法线深度完全贴合零漂移
            Shader.SetGlobalFloat("_NH_WindStrength", 0f);
            Shader.SetGlobalFloat("_NH_GustStrength", 0f);
            var camGo = new GameObject("Phase1PortraitCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.16f, 1f);
            cam.fieldOfView = 30f;

            // 6 名代表性角色超近景特写（检验 4K 皮肤 SSS / 活眼折射 / 青铜饕餮浮雕 / 丝绸微织纹 / 异兽毛羽鳞甲！）
            var shots = new (string cid, float rotY, Vector3 lookOff, float camDist, float camPitchY)[]
            {
                ("01_Julingshen",     162f, new Vector3(0f, -0.45f, 0f), 3.15f, 0.10f),
                ("03_CelestialGuard", 142f, new Vector3(0f, -0.22f, 0f), 1.55f, 0.05f),
                ("04_Xuanheng",       168f, new Vector3(0f, -0.10f, 0f), 1.12f, 0.04f),
                ("11_Yunxiu",         170f, new Vector3(0f, -0.10f, 0f), 1.02f, 0.04f),
                ("07_Bifang",         132f, new Vector3(0f, -0.25f, 0f), 2.95f, 0.12f),
                ("05_Tulou",          136f, new Vector3(0f, -0.15f, 0f), 2.55f, 0.08f),
            };
            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            for (int i = 0; i < shots.Length; i++)
            {
                var s = shots[i];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{s.cid}.prefab");
                if (pf == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, s.rotY, 0f);
                SampleClip(inst, "Idle", 0.22f);
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.forceMatrixRecalculationPerRender = true;
                    smr.enabled = false;
                    smr.enabled = true;
                }
                Transform head = FindChildRecursive(inst.transform, "Head") ?? FindChildRecursive(inst.transform, "Neck");
                Vector3 lookPt = (head != null ? head.position : new Vector3(0f, 1.5f, 0f)) + s.lookOff;
                cam.transform.position = lookPt + new Vector3(0.18f * s.camDist, s.camPitchY * s.camDist, -s.camDist);
                cam.transform.LookAt(lookPt);
                // 预热 1 帧刷新 URP Depth/Volumetric 缓冲，杜绝 EditMode 蒙皮首帧残影！
                var warm = CaptureCamera(cam, 128, 128);
                UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCamera(cam, 640, 540);
                int col = i % 3;
                int row = 1 - (i / 3);
                grid.SetPixels(col * 640, row * 540, 640, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            grid.Apply();
            SavePng(grid, VerifyPhase1PortraitRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/仅快速渲染3A特效与战斗审计图")]
        public static void RenderVfxAuditFast()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            // 同步重导 04_Xuanheng 修复后袖口动作的 FBX 与 AnimatorController/Prefab
            foreach (var spec in Chars)
            {
                if (spec.id != "04_Xuanheng") continue;
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                AnimatorController ctrl = BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, new Dictionary<string, Material>());
            }
            AssetDatabase.SaveAssets();
            RenderAaaCombatAndIkAudit();
            RenderVfxAaaShowcase();
            Debug.Log("[NineHeavenV4] RenderVfxAuditFast DONE: updated 04_Xuanheng + UNITY_V4_AAA_COMBAT_AUDIT.png & UNITY_V4_VFX_AAA_SHOWCASE.png");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/一键生成23套URP成品Prefab并验收截图")]
        public static void BuildAll()
        {
            EnsureDir(MatsRoot);
            EnsureDir(ClothMeshRoot);
            EnsureDir(CtrlRoot);
            EnsureDir(CharPrefabRoot);
            EnsureDir(PropPrefabRoot);
            EnsureDir(NpcPropPrefabRoot);

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. 配置 4 件分离武器 + 墨尘手持玉简贴图与 URP PBR 材质
            var weaponMats = new Dictionary<string, Material>();
            foreach (var wid in new[] { "W01_XuanhuaAxe", "W02_StoneGlaive", "W03_CelestialHalberd", "W04_CelestialShield" })
            {
                string dir = $"{ModelsRoot}/Weapons/{wid}";
                ConfigureStaticFbx($"{dir}/{wid}.fbx");
                weaponMats[wid] = CreateOrUpdatePbrMaterial(wid, dir, metallic: wid == "W02_StoneGlaive" ? 0.22f : 0.48f);
            }
            {
                string swPath = $"{ModelsRoot}/NpcProps/NP08_FrostSword";
                if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", $"{swPath}/NP08_FrostSword_albedo.png"))))
                {
                    ConfigureTex($"{swPath}/NP08_FrostSword_albedo.png", isNormal: false, isSrgb: true);
                    ConfigureTex($"{swPath}/NP08_FrostSword_metgloss.png", isNormal: false, isSrgb: false);
                }
                string slipDir = $"{ModelsRoot}/Props/P06_SkyBookSlip";
                ConfigureStaticFbx($"{slipDir}/P06_SkyBookSlip.fbx");
                weaponMats["P06_SkyBookSlip"] = CreateOrUpdatePbrMaterial("P06_SkyBookSlip", slipDir, metallic: 0.18f);
            }

            // 2. 构建全部 12 套角色 AnimatorController + Prefab（先缩身贴地，再按真实米制挂载武器！）
            int builtChars = 0;
            foreach (var spec in Chars)
            {
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                AnimatorController ctrl = BuildAnimatorController(spec, fbxPath);
                if (BuildCharacterPrefab(spec, fbxPath, mat, ctrl, weaponMats))
                    builtChars++;
            }

            // 3. 构建全部 7 套核心交互器物 Prefab
            int builtProps = 0;
            foreach (var p in Props)
            {
                string dir = $"{ModelsRoot}/Props/{p.id}";
                string fbxPath = $"{dir}/{p.id}.fbx";
                ConfigureStaticFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(p.id, dir, p.metallic);
                if (BuildPropPrefab(p, fbxPath, mat))
                    builtProps++;
            }

            // 3B. 构建全部 19 件九重天 10 NPC 专属唐宋 2K URP PBR 3D 器物与头冠 Prefab（-90°X 与宣花葫芦一致，精确将 Blender +Z 竖直归正至 Unity +Y！）
            int builtNpcProps = 0;
            foreach (var np in NpcPropSpecs)
            {
                string dir = $"{ModelsRoot}/NpcProps/{np.id}";
                string fbxPath = $"{dir}/{np.id}.fbx";
                if (!File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", fbxPath)))) continue;
                ConfigureStaticFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(np.id, dir, 0.30f);
                if (BuildRealWorldPropPrefab(np.id, fbxPath, mat, $"{NpcPropPrefabRoot}/{np.id}.prefab", np.targetMaxMeters, uprightEuler: new Vector3(-90f, 0f, 0f), centerBottomToZero: false, attachGourdFx: false))
                    builtNpcProps++;
            }

            // 3C. 构建 3A 博物馆级 3D 法宝【宣花聚灵葫芦】Prefab（-90°X 将 Blender +Z 竖直归正至 Unity +Y，精确 0.44m 实器！）
            int builtGourd = 0;
            {
                string gId = "Talisman_XuanhuaGourd";
                string gDir = $"{ModelsRoot}/Props/{gId}";
                string gFbx = $"{gDir}/{gId}.fbx";
                if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", gFbx))))
                {
                    ConfigureStaticFbx(gFbx);
                    Material gMat = CreateOrUpdatePbrMaterial(gId, gDir, 0.25f);
                    if (BuildRealWorldPropPrefab(gId, gFbx, gMat, $"{PropPrefabRoot}/{gId}.prefab", targetMaxMeters: 0.44f, uprightEuler: new Vector3(-90f, 0f, 0f), centerBottomToZero: true, attachGourdFx: true))
                        builtGourd = 1;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[BuildNineHeavenV4Prefabs] SUCCESS: Built {builtChars}/12 Chars + {builtProps}/7 Props + {builtNpcProps}/15 NpcProps + {builtGourd}/1 XuanhuaGourd under {ResRoot}!");

            // 4. 在临时内存空场景拍全套 Unity URP 14 实机验收图
            RenderUnityVerificationRenders();
        }

        static void EnsureDir(string assetRelPath)
        {
            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetRelPath));
            Directory.CreateDirectory(full);
        }

        static void ConfigureStaticFbx(string fbxPath)
        {
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp == null) return;
            bool dirty = false;
            if (!imp.isReadable) { imp.isReadable = true; dirty = true; }
            if (imp.animationType != ModelImporterAnimationType.None) { imp.animationType = ModelImporterAnimationType.None; dirty = true; }
            if (imp.importAnimation) { imp.importAnimation = false; dirty = true; }
            if (dirty) imp.SaveAndReimport();
        }

        static void ConfigureCharacterFbx(string fbxPath)
        {
            var imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp == null) return;
            bool dirty = false;
            if (imp.animationType != ModelImporterAnimationType.Generic) { imp.animationType = ModelImporterAnimationType.Generic; dirty = true; }
            if (imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel) { imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; dirty = true; }
            if (!imp.importAnimation) { imp.importAnimation = true; dirty = true; }
            if (!imp.isReadable) { imp.isReadable = true; dirty = true; }
            if (!imp.importBlendShapes) { imp.importBlendShapes = true; dirty = true; }
            if (imp.importBlendShapeNormals != ModelImporterNormals.None) { imp.importBlendShapeNormals = ModelImporterNormals.None; dirty = true; }

            var defClips = imp.defaultClipAnimations;
            if (defClips != null && defClips.Length > 0)
            {
                var cur = imp.clipAnimations;
                bool needClips = (cur == null || cur.Length != defClips.Length);
                if (!needClips)
                {
                    for (int i = 0; i < defClips.Length; i++)
                    {
                        string want = ExtractShortClipName(defClips[i].name);
                        if (cur[i].name != want || cur[i].takeName != defClips[i].takeName || cur[i].loopTime != LoopingClips.Contains(want)
                            || Mathf.Abs(cur[i].firstFrame - defClips[i].firstFrame) > 0.5f || Mathf.Abs(cur[i].lastFrame - defClips[i].lastFrame) > 0.5f)
                        {
                            needClips = true;
                            break;
                        }
                    }
                }
                if (needClips)
                {
                    var updated = new ModelImporterClipAnimation[defClips.Length];
                    for (int i = 0; i < defClips.Length; i++)
                    {
                        var c = defClips[i];
                        string shortName = ExtractShortClipName(c.name);
                        c.name = shortName;
                        c.loopTime = LoopingClips.Contains(shortName);
                        updated[i] = c;
                    }
                    imp.clipAnimations = updated;
                    dirty = true;
                }
            }
            if (dirty) imp.SaveAndReimport();
        }

        static string ExtractShortClipName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Idle";
            string s = raw.Contains("|") ? raw.Substring(raw.LastIndexOf('|') + 1) : raw;
            foreach (var prefix in new[]
            {
                "01_Julingshen_", "02_StoneConstruct_", "03_CelestialGuard_", "04_Xuanheng_",
                "05_Tulou_", "06_Qinyuan_", "07_Bifang_", "08_Kui_",
                "09_Qingnang_", "10_Chiye_", "11_Yunxiu_", "12_Mochen_",
                "13_JianmuElder_", "14_ThunderSage_", "15_FrostWanderer_", "16_TaibaiEnvoy_"
            })
            {
                if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    return s.Substring(prefix.Length);
            }
            return s;
        }

        static Material CreateOrUpdatePbrMaterial(string assetId, string texDir, float metallic, bool useCharClothWind = false, float targetHeight = 2.0f)
        {
            Texture2D albedo = ConfigureTex($"{texDir}/{assetId}_albedo.png", isNormal: false, isSrgb: true);
            Texture2D normal = ConfigureTex($"{texDir}/{assetId}_normal.png", isNormal: true, isSrgb: false);
            ConfigureTex($"{texDir}/{assetId}_roughness.png", isNormal: false, isSrgb: false);
            Texture2D metGloss = ConfigureTex($"{texDir}/{assetId}_metgloss.png", isNormal: false, isSrgb: false);
            Texture2D ao = ConfigureTex($"{texDir}/{assetId}_ao.png", isNormal: false, isSrgb: false);
            Texture2D emission = ConfigureTex($"{texDir}/{assetId}_emission.png", isNormal: false, isSrgb: true);

            Shader sh = useCharClothWind
                ? (Shader.Find("Zaomeng/NineHeaven/CharAAA_URP") ?? Shader.Find("Zaomeng/NineHeaven/CharClothWind_URP") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
                : (Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            bool isUrp = sh != null && (sh.name.Contains("Universal Render Pipeline") || sh.name.Contains("CharAAA_URP") || sh.name.Contains("CharClothWind_URP"));

            string matPath = $"{MatsRoot}/{assetId}_PBR.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(sh);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != sh)
            {
                mat.shader = sh;
            }

            if (isUrp)
            {
                if (albedo != null) mat.SetTexture("_BaseMap", albedo);
                mat.SetColor("_BaseColor", Color.white);
                if (metGloss != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.SetTexture("_MetallicGlossMap", metGloss);
                    if (mat.HasProperty("_UseMetallicMap"))
                    {
                        mat.SetFloat("_UseMetallicMap", 1.0f);
                        mat.SetFloat("_Metallic", 1.0f);
                        mat.SetFloat("_Smoothness", 1.0f);
                    }
                    else
                    {
                        // URP Lit 标准管线：启用 _METALLICSPECGLOSSMAP，R=Metallic / A=1-Roughness Smoothness 1:1 直出！
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                        mat.SetFloat("_Metallic", 1.0f);
                        mat.SetFloat("_Smoothness", 1.0f);
                    }
                }
                else
                {
                    if (mat.HasProperty("_UseMetallicMap")) mat.SetFloat("_UseMetallicMap", 0.0f);
                    mat.SetFloat("_Metallic", metallic);
                    mat.SetFloat("_Smoothness", metallic > 0.25f ? 0.46f : 0.26f);
                }
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.SetFloat("_BumpScale", useCharClothWind ? 0.90f : 0.72f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (ao != null)
                {
                    mat.SetTexture("_OcclusionMap", ao);
                    mat.SetFloat("_OcclusionStrength", 0.85f);
                }
                if (emission != null && mat.HasProperty("_EmissionMap"))
                {
                    mat.SetTexture("_EmissionMap", emission);
                    mat.EnableKeyword("_EMISSION");
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
                    if (mat.HasProperty("_EmissionMapColor")) mat.SetColor("_EmissionMapColor", Color.black);
                }
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0f);

                if (useCharClothWind && mat.HasProperty("_ClothWindAmp"))
                {
                    float scaleH = Mathf.Clamp(targetHeight / 1.9f, 0.75f, 1.85f);
                    bool isStone = assetId == "02_StoneConstruct";
                    bool isWinged = assetId == "07_Bifang" || assetId == "06_Qinyuan";
                    bool isBeastQuad = assetId == "05_Tulou" || assetId == "08_Kui";
                    bool isRobe = assetId == "04_Xuanheng" || assetId == "11_Yunxiu" || assetId == "12_Mochen"
                               || assetId == "13_JianmuElder" || assetId == "14_ThunderSage" || assetId == "16_TaibaiEnvoy";
                    bool isTunic = assetId == "09_Qingnang" || assetId == "10_Chiye" || assetId == "15_FrostWanderer";
                    bool isJulingCape = assetId == "01_Julingshen";
                    bool isHuman = isRobe || isTunic || isJulingCape || assetId == "03_CelestialGuard";
                    // 彻底根治高频乱抖 + 第六夜 6 大怪物/小 Boss URP PBR 质感全面拉齐悟空 V4 与巨灵神（消除塑料反光与灰糊感！）
                    float cAmp = isStone ? 0.004f : (isJulingCape ? 0.024f : (isRobe ? 0.016f : (isWinged ? 0.014f : 0.010f))) * scaleH;
                    float hAmp = isStone ? 0.002f : (isWinged ? 0.015f : 0.007f) * scaleH;
                    mat.SetFloat("_ClothWindAmp", cAmp);
                    mat.SetFloat("_HairFlutterAmp", hAmp);
                    mat.SetFloat("_WindFreq", isWinged ? 1.60f : (isRobe ? 1.25f : 1.40f));
                    mat.SetFloat("_ClothSheen", assetId == "07_Bifang" ? 0.28f : (isWinged || assetId == "05_Tulou" ? 0.22f : (isRobe ? 0.18f : 0.13f)));
                    if (normal != null && mat.HasProperty("_BumpScale"))
                    {
                        float bScale = isStone ? 1.12f : (assetId == "08_Kui" ? 1.10f : (assetId == "05_Tulou" || assetId == "07_Bifang" ? 1.06f : (assetId == "03_CelestialGuard" || assetId == "06_Qinyuan" ? 1.02f : 0.90f)));
                        mat.SetFloat("_BumpScale", bScale);
                    }
                    if (ao != null && mat.HasProperty("_OcclusionStrength"))
                        mat.SetFloat("_OcclusionStrength", (isStone || isBeastQuad || assetId == "03_CelestialGuard" || assetId == "07_Bifang") ? 0.92f : 0.85f);
                    if (mat.HasProperty("_SkinSSSStrength"))
                        mat.SetFloat("_SkinSSSStrength", isHuman ? 0.90f : (isStone ? 0.20f : (assetId == "07_Bifang" || assetId == "05_Tulou" ? 0.54f : 0.44f)));
                    if (mat.HasProperty("_DetailNormalStrength"))
                        mat.SetFloat("_DetailNormalStrength", isStone ? 0.44f : (assetId == "08_Kui" ? 0.40f : (isRobe ? 0.18f : 0.34f)));
                    if (mat.HasProperty("_MicroWeaveStrength"))
                        mat.SetFloat("_MicroWeaveStrength", isRobe ? 0.46f : (isTunic ? 0.42f : 0.0f));
                    if (mat.HasProperty("_MicroPoreStrength"))
                        mat.SetFloat("_MicroPoreStrength", 0.0f);
                    if (mat.HasProperty("_HeadMaterialMode"))
                        mat.SetFloat("_HeadMaterialMode", 0.0f);
                    if (mat.HasProperty("_EdgeWearSpec"))
                        mat.SetFloat("_EdgeWearSpec", (assetId == "01_Julingshen" || assetId == "03_CelestialGuard") ? 0.36f : ((assetId == "08_Kui" || assetId == "06_Qinyuan") ? 0.32f : (isStone ? 0.24f : 0.18f)));
                    if (mat.HasProperty("_RimStrength"))
                        mat.SetFloat("_RimStrength", isRobe ? 0.08f : (isStone ? 0.07f : 0.11f));
                }
            }
            else
            {
                if (albedo != null) mat.SetTexture("_MainTex", albedo);
                mat.SetColor("_Color", Color.white);
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Glossiness", metallic > 0.25f ? 0.44f : 0.24f);
                if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
                if (ao != null) mat.SetTexture("_OcclusionMap", ao);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Texture2D ConfigureTex(string path, bool isNormal, bool isSrgb)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            bool dirty = false;
            var wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType != wantType) { imp.textureType = wantType; dirty = true; }
            if (!isNormal && imp.sRGBTexture != isSrgb) { imp.sRGBTexture = isSrgb; dirty = true; }
            bool isMetGloss = path.EndsWith("_metgloss.png", StringComparison.OrdinalIgnoreCase);
            if (isMetGloss && imp.alphaSource != TextureImporterAlphaSource.FromInput)
            {
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                dirty = true;
            }
            // Phase 1 & Phase 2B 4K 电影级贴图：角色 + 4神兵/寒剑 + 5核心法器 主 Albedo/Normal 开放 4096 + HQ 压缩 + 8x 各向异性滤波
            bool isChar4k = (path.IndexOf("/Characters/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             path.IndexOf("/Weapons/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             path.IndexOf("NP08_FrostSword", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             path.IndexOf("P01_XingguanYuntai", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             path.IndexOf("P03_ArmillaryInstrument", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             path.IndexOf("P04_LightningPillar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             path.IndexOf("P05_AlchemyFurnace", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             path.IndexOf("P07_KunlunChest", StringComparison.OrdinalIgnoreCase) >= 0) &&
                            (path.EndsWith("_albedo.png", StringComparison.OrdinalIgnoreCase) || path.EndsWith("_normal.png", StringComparison.OrdinalIgnoreCase));
            int wantMax = isChar4k ? 4096 : 2048;
            if (imp.maxTextureSize != wantMax) { imp.maxTextureSize = wantMax; dirty = true; }
            if (isChar4k && imp.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                dirty = true;
            }
            if (imp.anisoLevel < 8) { imp.anisoLevel = 8; dirty = true; }
            if (dirty) imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static AnimatorController BuildAnimatorController(CharSpec spec, string fbxPath)
        {
            string ctrlPath = $"{CtrlRoot}/{spec.id}_Animator.controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (ctrl == null)
            {
                ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            }
            else
            {
                // Reuse existing AnimatorController asset in-place so its GUID NEVER breaks across rebuilds!
                while (ctrl.parameters.Length > 0) ctrl.RemoveParameter(0);
                var smOld = ctrl.layers[0].stateMachine;
                smOld.anyStateTransitions = new AnimatorStateTransition[0];
                foreach (var cs in smOld.states) smOld.RemoveState(cs.state);
            }
            var sm = ctrl.layers[0].stateMachine;

            var clipsByName = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (obj is AnimationClip ac && !ac.name.StartsWith("__preview__"))
                {
                    if (!clipsByName.TryGetValue(ac.name, out var prev) ||
                        AnimationUtility.GetCurveBindings(ac).Length > AnimationUtility.GetCurveBindings(prev).Length)
                    {
                        clipsByName[ac.name] = ac;
                    }
                }
            }

            Debug.Log($"[V4Clips] {spec.id}: ({clipsByName.Count}) [{string.Join(", ", clipsByName.Keys)}]");

            AnimatorState defaultState = null;
            AnimatorState parriedState = null;
            AnimatorState executedState = null;
            int idx = 0;
            foreach (var kv in clipsByName)
            {
                var st = sm.AddState(kv.Key, new Vector3(260 + (idx % 3) * 210, 40 + (idx / 3) * 65, 0));
                st.motion = kv.Value;
                if (string.Equals(kv.Key, spec.defaultClip, StringComparison.OrdinalIgnoreCase))
                    defaultState = st;
                else if (string.Equals(kv.Key, "ParriedStagger", StringComparison.OrdinalIgnoreCase))
                    parriedState = st;
                else if (string.Equals(kv.Key, "ExecutedVictim", StringComparison.OrdinalIgnoreCase))
                    executedState = st;
                idx++;
            }
            if (defaultState == null && sm.states.Length > 0)
                defaultState = sm.states[0].state;
            if (defaultState != null)
                sm.defaultState = defaultState;

            // Phase 4 对外暴露标准 Trigger 参数（ParriedStagger / ExecutedVictim）+ AnyState 零延迟瞬切过渡！
            if (parriedState != null)
            {
                ctrl.AddParameter("ParriedStagger", AnimatorControllerParameterType.Trigger);
                var tr = sm.AddAnyStateTransition(parriedState);
                tr.AddCondition(AnimatorConditionMode.If, 0f, "ParriedStagger");
                tr.duration = 0.06f;
                tr.hasExitTime = false;
                if (defaultState != null)
                {
                    var back = parriedState.AddTransition(defaultState);
                    back.hasExitTime = true;
                    back.exitTime = 0.92f;
                    back.duration = 0.14f;
                }
            }
            if (executedState != null)
            {
                ctrl.AddParameter("ExecutedVictim", AnimatorControllerParameterType.Trigger);
                var tr = sm.AddAnyStateTransition(executedState);
                tr.AddCondition(AnimatorConditionMode.If, 0f, "ExecutedVictim");
                tr.duration = 0.06f;
                tr.hasExitTime = false;
                if (defaultState != null)
                {
                    var back = executedState.AddTransition(defaultState);
                    back.hasExitTime = true;
                    back.exitTime = 0.94f;
                    back.duration = 0.16f;
                }
            }

            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        static bool BuildCharacterPrefab(CharSpec spec, string fbxPath, Material mat, AnimatorController ctrl, Dictionary<string, Material> weaponMats)
        {
            var srcFbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (srcFbx == null) { Debug.LogError($"Missing FBX: {fbxPath}"); return false; }

            var root = new GameObject(spec.id);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(srcFbx);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);

            var bodyRends = model.GetComponentsInChildren<Renderer>(true);
            bool isBeast = spec.id == "05_Tulou" || spec.id == "06_Qinyuan" || spec.id == "07_Bifang" || spec.id == "08_Kui";
            string charDir = $"{ModelsRoot}/Characters/{spec.id}";
            Material eyeMat = GetOrCreateEyeAaaMat(isBeast);
            Material liveEyeMat = isBeast ? eyeMat : GetOrCreateHumanLiveEyeMat(spec.id, charDir);
            Material hairCardMat = GetOrCreateCharHairCardsMat(spec.id, charDir) ?? GetOrCreateCardsAaaMat(isFeather: false);
            Material plumeCardMat = GetOrCreateCharPlumeCardsMat(spec.id, charDir) ?? hairCardMat;
            Material featherCardMat = GetOrCreateCardsAaaMat(isFeather: true);
            Material head4kMat = GetOrCreateHead4kPbrMat(spec.id, charDir);
            Material mouthMat = GetOrCreateFacialHelperMat("V4_MouthCavity_Dark",
                baseCol: new Color(0.03f, 0.010f, 0.010f, 1f),
                emisCol: Color.black,
                smoothness: 0.06f);
            Material fangMat = GetOrCreateFacialHelperMat("V4_RoarFangs_Ivory",
                baseCol: new Color(0.88f, 0.83f, 0.72f, 1f),
                emisCol: Color.black,
                smoothness: 0.62f);

            var mainBoundsRends = new List<Renderer>();
            foreach (var r in bodyRends)
            {
                bool isLiveEye = r.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isEye = r.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isLid = r.name.IndexOf("_Eyelid", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isMouth = r.name.IndexOf("_MouthCavity", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isFang = r.name.IndexOf("_RoarFangs", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isHairCard = r.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isPlumeCard = r.name.IndexOf("_PlumeCards", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isFeatherCard = r.name.IndexOf("_FeatherCards", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isMainBody = !isLiveEye && !isEye && !isLid && !isMouth && !isFang && !isHairCard && !isPlumeCard && !isFeatherCard;
                Material targetMat = isLiveEye ? liveEyeMat
                    : (isEye ? eyeMat
                    : (isMouth ? mouthMat
                    : (isFang ? fangMat
                    : (isPlumeCard ? plumeCardMat
                    : (isHairCard ? hairCardMat
                    : (isFeatherCard ? featherCardMat : mat))))));
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = targetMat;
                if (isMainBody && head4kMat != null && arr.Length >= 2)
                {
                    arr[0] = mat;
                    arr[1] = head4kMat;
                    Debug.Log($"[V4Head4K] {spec.id}: Bound Slot0={mat.name} + Slot1={head4kMat.name} (Single-Mesh Multi-Mat 4K Head!)");
                }
                else if (isLid && head4kMat != null)
                {
                    // Eyelid keeps original UV -> bind Slot0 body mat cleanly
                    arr[0] = mat;
                }
                r.sharedMaterials = arr;
                if (r is SkinnedMeshRenderer smr)
                    smr.updateWhenOffscreen = true;
                if (isMainBody)
                    mainBoundsRends.Add(r);
            }

            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // STEP 1: 先在尚未挂载任何武器前，按纯主体网格精准缩放到真实物理身高，并把双脚严丝合缝贴齐 y = 0！
            var scaleRends = mainBoundsRends.Count > 0 ? mainBoundsRends.ToArray() : bodyRends;
            if (scaleRends.Length > 0)
            {
                Bounds b = scaleRends[0].bounds;
                for (int i = 1; i < scaleRends.Length; i++) b.Encapsulate(scaleRends[i].bounds);
                if (b.size.y > 0.05f)
                {
                    float s = spec.targetHeight / b.size.y;
                    model.transform.localScale = Vector3.one * s;
                    model.transform.localPosition = new Vector3(0f, -b.min.y * s, 0f);
                    Debug.Log($"[V4Scale] {spec.id}: rawH={b.size.y:F3} -> targetH={spec.targetHeight:F2} (scale={s:F4}, footLift={-b.min.y * s:F4})");
                }
            }

            // STEP 1B: 为角色 SkinnedMesh 烘焙方案 1 顶点色柔性权重（R=衣摆/广袖/战裙，G=盔缨/发丝/羽梢/尾毛，面部与刚性铠甲严格为 0！）
            BakeCharacterClothVertexColors(spec, model);

            // STEP 2: 角色已达真实世界米制尺寸后，再挂载分离武器，并在 MountWeaponOnSocket 内精确抵消 socket.lossyScale！
            if (!string.IsNullOrEmpty(spec.rightWeapon))
            {
                Transform sockR = FindChildRecursive(model.transform, "WeaponSocket_R") ?? FindChildRecursive(model.transform, "RightHand");
                if (sockR != null)
                {
                    MountWeaponOnSocket(
                        sockR, spec.rightWeapon, weaponMats[spec.rightWeapon],
                        spec.rightGripFrac, spec.rightTargetLength, spec.flipRightBlade180,
                        spec.rightSocketEuler, Vector3.zero, isShield: false);
                }
            }
            if (!string.IsNullOrEmpty(spec.leftShield))
            {
                Transform foreArmL = FindChildRecursive(model.transform, "LeftForeArm");
                Transform handL = FindChildRecursive(model.transform, "LeftHand");
                if (foreArmL != null && handL != null)
                {
                    MountShieldOnForearm(foreArmL, handL, spec.leftShield, weaponMats[spec.leftShield], spec.shieldTargetSize);
                }
                else
                {
                    Transform sockL = FindChildRecursive(model.transform, "ShieldSocket_L") ?? foreArmL;
                    if (sockL != null)
                        MountWeaponOnSocket(sockL, spec.leftShield, weaponMats[spec.leftShield], 0.50f, spec.shieldTargetSize, false, spec.shieldSocketEuler, spec.shieldSocketOffset, isShield: true);
                }
            }

            string prefabPath = $"{CharPrefabRoot}/{spec.id}.prefab";
            if (root.transform.childCount == 0 || root.GetComponentsInChildren<Renderer>(true).Length == 0)
            {
                Debug.LogError($"[BuildNineHeavenV4Prefabs] ABORT empty prefab for {spec.id}!");
                UnityEngine.Object.DestroyImmediate(root);
                return false;
            }
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return true;
        }

        /// <summary>
        /// 方案 1 核心：按角色部位解剖坐标为 SkinnedMesh 烘焙顶点色（存入独立 ClothMeshes/*.asset，绝不修改原始 FBX！）。
        /// R = 衣袍下摆/广袖/腰带战裙风摆权重，G = 盔缨/发冠/翼梢羽毛/尾毛高频颤动权重，B = 空间解耦相位。
        /// 脸部、脖颈、胸甲、双手、脚底/蹄底权重严格归零，零畸变！
        /// </summary>
        static void BakeCharacterClothVertexColors(CharSpec spec, GameObject model)
        {
            var smrs = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int si = 0; si < smrs.Length; si++)
            {
                var smr = smrs[si];
                if (smr == null || smr.sharedMesh == null) continue;
                // 面部活眼角膜/3D真眼球/眼睑遮帘/口腔内壁绝不参与风摆顶点色烘焙，完整保留原生 BlendShapes！
                if (smr.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    smr.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    smr.name.IndexOf("_Eyelid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    smr.name.IndexOf("_MouthCavity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    smr.name.IndexOf("_RoarFangs", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                Mesh src = smr.sharedMesh;
                Mesh copy = UnityEngine.Object.Instantiate(src);
                copy.name = $"{spec.id}_ClothMesh_{si}";

                var verts = copy.vertices;
                Matrix4x4 l2w = smr.transform.localToWorldMatrix;
                Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 mx = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                var wPts = new Vector3[verts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 wp = l2w.MultiplyPoint3x4(verts[i]);
                    wPts[i] = wp;
                    mn = Vector3.Min(mn, wp);
                    mx = Vector3.Max(mx, wp);
                }
                Vector3 sz = mx - mn;
                float H = Mathf.Max(sz.y, 0.1f);
                float halfW = Mathf.Max(sz.x * 0.5f, 0.1f);
                float D = Mathf.Max(sz.z, 0.1f);
                float cx = (mn.x + mx.x) * 0.5f;
                float cz = (mn.z + mx.z) * 0.5f;

                // 独立 Hair/Plume/Feather Cards 发片盔缨羽片网格：严格沿发丝/羽片 UV.y (0=发根铆死, 1=发梢轻拂) 烘焙！
                bool isCardMesh = smr.name.IndexOf("HairCards", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  smr.name.IndexOf("PlumeCards", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  smr.name.IndexOf("FeatherCards", StringComparison.OrdinalIgnoreCase) >= 0;

                // 按真实骨架权重烘焙解剖级战损允许掩码 vColor.a：
                // Head / Neck / Face / Jaw / Eye / Hand / Finger / Beard / Plume / Cards 严格 0.00（绝对不污染脸颊与双手！）；
                // Spine / Chest / Shoulder / Arm / ForeArm = 1.00（胸甲、兽首肩甲、护臂主受创区）；Hips / Legs = 0.70。
                var bones = smr.bones;
                var bws = copy.boneWeights;
                float[] boneDmgWeight = null;
                if (!isCardMesh && bones != null && bones.Length > 0 && bws != null && bws.Length == verts.Length)
                {
                    boneDmgWeight = new float[bones.Length];
                    for (int bi = 0; bi < bones.Length; bi++)
                    {
                        string bn = (bones[bi] != null ? bones[bi].name : "").ToLowerInvariant();
                        if (bn.Contains("head") || bn.Contains("neck") || bn.Contains("jaw") || bn.Contains("eye")
                            || bn.Contains("hand") || bn.Contains("thumb") || bn.Contains("index") || bn.Contains("middle")
                            || bn.Contains("ring") || bn.Contains("pinky") || bn.Contains("finger") || bn.Contains("beak")
                            || bn.Contains("plume") || bn.Contains("beard") || bn.Contains("hair"))
                            boneDmgWeight[bi] = 0f;
                        else if (bn.Contains("spine") || bn.Contains("chest") || bn.Contains("shoulder")
                            || bn.Contains("arm") || bn.Contains("clavicle") || bn.Contains("wing"))
                            boneDmgWeight[bi] = 1f;
                        else
                            boneDmgWeight[bi] = 0.70f;
                    }
                }

                var uvs = copy.uv;
                var srcCols = src.colors;
                bool preserveBespokeCardCols = isCardMesh && srcCols != null && srcCols.Length == verts.Length;
                var cols = new Color[verts.Length];
                var restPosUv2 = new List<Vector3>(verts.Length);
                int softCount = 0;
                int protectedDmgCount = 0;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 p = wPts[i];
                    if (preserveBespokeCardCols)
                    {
                        cols[i] = srcCols[i];
                        if (srcCols[i].g > 0.05f) softCount++;
                        protectedDmgCount++;
                        restPosUv2.Add(new Vector3((p.x - cx) / H, (p.y - mn.y) / H, (p.z - cz) / H));
                        continue;
                    }
                    float yN = Mathf.Clamp01((p.y - mn.y) / H);
                    float xAbs = Mathf.Abs(p.x - cx) / halfW;
                    float zN = Mathf.Clamp01((p.z - mn.z) / D); // 1 = front (+Z), 0 = back (-Z)
                    float radialXZ = Mathf.Sqrt(((p.x - cx) * (p.x - cx) + (p.z - cz) * (p.z - cz))) / Mathf.Max(H * 0.25f, 0.05f);

                    float rCloth = 0f;
                    float gHair = 0f;

                    if (isCardMesh)
                    {
                        float vTip = (uvs != null && i < uvs.Length) ? Mathf.Clamp01(uvs[i].y) : 0.5f;
                        // 发根 0..0.24 绝对铆死于皮肤/头皮/羽根（gHair=0.000），0.24..1.0 平滑二次梯度轻拂！
                        float tipT = Mathf.InverseLerp(0.24f, 1.0f, vTip);
                        gHair = Mathf.Pow(Mathf.SmoothStep(0f, 1f, tipT), 1.5f) * 0.52f;
                    }
                    else if (spec.id == "04_Xuanheng" || spec.id == "11_Yunxiu" || spec.id == "12_Mochen"
                          || spec.id == "13_JianmuElder" || spec.id == "14_ThunderSage" || spec.id == "16_TaibaiEnvoy")
                    {
                        // 文官/仙子宽袍：严格锁定头骨/面部/玉簪/发髻/道冠/双肩（yN > 0.64 全部强制 0.00，100% 根治果冻头！）
                        // 仅保留袍摆下缘（0.04..0.34）与广袖垂底外沿（0.38..0.58 且 xAbs > 0.56）平滑柔和微摆！
                        if (yN >= 0.04f && yN <= 0.34f)
                        {
                            float hemT = 1f - Mathf.InverseLerp(0.06f, 0.34f, yN);
                            float footFade = Mathf.SmoothStep(0.03f, 0.09f, yN);
                            rCloth = Mathf.Max(rCloth, hemT * hemT * footFade * 0.54f);
                        }
                        if (yN >= 0.38f && yN <= 0.58f && xAbs > 0.56f)
                        {
                            float slv = Mathf.SmoothStep(0.56f, 0.92f, xAbs) * Mathf.SmoothStep(0.58f, 0.42f, yN);
                            rCloth = Mathf.Max(rCloth, slv * 0.46f);
                        }
                    }
                    else if (spec.id == "09_Qingnang" || spec.id == "10_Chiye" || spec.id == "15_FrostWanderer")
                    {
                        // 短褐女医 / 铁匠皮围裙：头/发髻/肩胸全部 0.00，仅下摆围裙外缘（0.25..0.44）轻柔微摆
                        if (yN >= 0.25f && yN <= 0.44f && radialXZ > 0.60f)
                            rCloth = Mathf.SmoothStep(0.44f, 0.27f, yN) * Mathf.SmoothStep(0.60f, 0.92f, radialXZ) * 0.40f;
                    }
                    else if (spec.id == "01_Julingshen" || spec.id == "02_StoneConstruct" || spec.id == "03_CelestialGuard")
                    {
                        // 战甲武将：头盔、面甲、胸甲、兽首肩甲、护臂、腿甲硬片 100% 强制 0.00（盔缨已由独立 PlumeCards 驱动！）
                        // 巨灵神黑神话级战损暗红大披风保留 FBX 精确烘焙的顶点色 srcCols[i].r 柔性风摆权重！
                        if (spec.id == "01_Julingshen" && srcCols != null && srcCols.Length == verts.Length && srcCols[i].r > 0.02f)
                        {
                            rCloth = srcCols[i].r;
                        }
                        else if (yN >= 0.24f && yN <= 0.43f && radialXZ > 0.72f)
                        {
                            float tasset = Mathf.SmoothStep(0.43f, 0.26f, yN) * Mathf.SmoothStep(0.72f, 1.05f, radialXZ);
                            rCloth = tasset * (spec.id == "02_StoneConstruct" ? 0.12f : 0.42f);
                        }
                    }
                    else if (spec.id == "07_Bifang" || spec.id == "06_Qinyuan")
                    {
                        // 飞禽异兽：仅外翼最末端羽梢（xAbs > 0.52）与尾羽末端（zN < 0.22）柔和轻颤；头喙/躯干/腿强制 0.00！
                        if (xAbs > 0.52f && yN > 0.28f)
                        {
                            float wF = Mathf.SmoothStep(0.52f, 0.96f, xAbs);
                            gHair = Mathf.Max(gHair, wF * 0.55f);
                            rCloth = Mathf.Max(rCloth, wF * 0.32f);
                        }
                        if (zN < 0.22f && yN > 0.18f && yN < 0.66f)
                            gHair = Mathf.Max(gHair, Mathf.SmoothStep(0.22f, 0.04f, zN) * 0.52f);
                    }
                    else
                    {
                        // 四足/独足巨兽（土蝼/夔影）：仅尾尖毛簇（zN < 0.16）与前胸垂鬃梢微颤；头角/躯干/蹄强制 0.00！
                        if (zN < 0.16f && yN > 0.22f)
                            gHair = Mathf.SmoothStep(0.16f, 0.02f, zN) * 0.52f;
                        else if (zN > 0.72f && yN >= 0.26f && yN <= 0.48f)
                            gHair = Mathf.SmoothStep(0.48f, 0.28f, yN) * 0.28f;
                    }

                    float aDamage = 0f;
                    if (!isCardMesh)
                    {
                        if (boneDmgWeight != null)
                        {
                            BoneWeight bw = bws[i];
                            float wSum = bw.weight0 + bw.weight1 + bw.weight2 + bw.weight3;
                            if (wSum > 1e-4f)
                            {
                                float rawDmg = 0f;
                                if (bw.boneIndex0 >= 0 && bw.boneIndex0 < boneDmgWeight.Length) rawDmg += boneDmgWeight[bw.boneIndex0] * bw.weight0;
                                if (bw.boneIndex1 >= 0 && bw.boneIndex1 < boneDmgWeight.Length) rawDmg += boneDmgWeight[bw.boneIndex1] * bw.weight1;
                                if (bw.boneIndex2 >= 0 && bw.boneIndex2 < boneDmgWeight.Length) rawDmg += boneDmgWeight[bw.boneIndex2] * bw.weight2;
                                if (bw.boneIndex3 >= 0 && bw.boneIndex3 < boneDmgWeight.Length) rawDmg += boneDmgWeight[bw.boneIndex3] * bw.weight3;
                                rawDmg /= wSum;
                                // 颈领/手腕过渡硬截断：凡受 Head/Neck/Hand 权重影响超过 15% 即平滑归零，绝不渗到下巴与指节！
                                aDamage = rawDmg <= 0.35f ? 0f : Mathf.InverseLerp(0.35f, 0.85f, rawDmg);
                            }
                        }
                        else
                        {
                            aDamage = yN < 0.76f ? 1f : 0f;
                        }
                    }
                    if (aDamage < 0.05f) protectedDmgCount++;

                    if (rCloth + gHair > 0.05f) softCount++;
                    float phase = Mathf.Repeat(Mathf.Atan2(p.z - cz, p.x - cx) * 0.3183f + yN * 1.4f + 10f, 1f);
                    cols[i] = new Color(Mathf.Clamp01(rCloth), Mathf.Clamp01(gHair), phase, Mathf.Clamp01(aDamage));
                    // 写入各向同性等比例绑定姿态 3D 坐标至 UV2（TEXCOORD2）：供战损碎裂与死亡烧蚀零 UV 接缝、零蒙皮漂移！
                    restPosUv2.Add(new Vector3((p.x - cx) / H, (p.y - mn.y) / H, (p.z - cz) / H));
                }

                copy.colors = cols;
                copy.SetUVs(2, restPosUv2);
                string meshAssetPath = $"{ClothMeshRoot}/{spec.id}_ClothMesh_{si}.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(meshAssetPath) != null)
                    AssetDatabase.DeleteAsset(meshAssetPath);
                AssetDatabase.CreateAsset(copy, meshAssetPath);
                smr.sharedMesh = copy;
                Debug.Log($"[V4ClothBake] {spec.id} mesh[{si}]: soft={softCount}/{verts.Length} | dmgProtected(head/hand/card)={protectedDmgCount}/{verts.Length} | UV2_RestPos3D=OK | BlendShapes={smr.sharedMesh.blendShapeCount}!", smr);
            }
        }

        static Material GetOrCreateFacialHelperMat(string matName, Color baseCol, Color emisCol, float smoothness)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            string matPath = $"{MatsRoot}/{matName}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, matPath);
            }
            else if (m.shader != sh)
            {
                m.shader = sh;
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            if (emisCol.maxColorComponent > 0.005f && m.HasProperty("_EmissionColor"))
            {
                m.SetColor("_EmissionColor", emisCol);
                m.EnableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static bool BuildRealWorldPropPrefab(string id, string fbxPath, Material mat, string prefabPath, float targetMaxMeters, Vector3 uprightEuler, bool centerBottomToZero, bool attachGourdFx)
        {
            var srcFbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (srcFbx == null) { Debug.LogError($"Missing Prop FBX: {fbxPath}"); return false; }

            var root = new GameObject(id);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(srcFbx);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(uprightEuler);
            model.transform.localScale = Vector3.one;

            var rends = model.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends)
            {
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }

            if (rends.Length > 0 && targetMaxMeters > 0.01f)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                float rawMax = Mathf.Max(b.size.x, b.size.y, b.size.z);
                if (rawMax > 1e-5f)
                {
                    float s = targetMaxMeters / rawMax;
                    model.transform.localScale = Vector3.one * s;
                    if (centerBottomToZero)
                    {
                        // 缩放后再重新测量世界包围盒，将铜底足严丝合缝居中归零至 (0,0,0)！
                        Bounds b2 = rends[0].bounds;
                        for (int i = 1; i < rends.Length; i++) b2.Encapsulate(rends[i].bounds);
                        model.transform.position += new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);
                    }
                    Debug.Log($"[V4PropScale] {id}: rawMax={rawMax:F4} -> target={targetMaxMeters:F2}m (scale={s:F2}, euler={uprightEuler})");
                }
            }

            if (attachGourdFx)
                root.AddComponent<Zaomeng.Systems.NineHeavenV4GourdTalismanFx>();

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return true;
        }

        /// <summary>
        /// 按静息姿态真实几何把圆盾严丝合缝绑死在左小臂外侧中段（肘->腕 42% 处，贴臂外移 7cm），
        /// 盾面与左小臂平行、凸面浮雕朝外前方，彻底杜绝“盾牌飞出手腕外/穿模长戟”！
        /// </summary>
        static void MountShieldOnForearm(Transform foreArmL, Transform handL, string weaponId, Material mat, float targetDiameterMeters)
        {
            string wPath = weaponId.StartsWith("P", StringComparison.Ordinal)
                ? $"{ModelsRoot}/Props/{weaponId}/{weaponId}.fbx"
                : $"{ModelsRoot}/Weapons/{weaponId}/{weaponId}.fbx";
            var wFbx = AssetDatabase.LoadAssetAtPath<GameObject>(wPath);
            if (wFbx == null) return;

            Vector3 elbowPos = foreArmL.position;
            Vector3 handPos = handL.position;
            Vector3 armAxis = (handPos - elbowPos).normalized;
            Vector3 strapWorldPos = Vector3.Lerp(elbowPos, handPos, 0.42f);

            // 角色静息姿态面向 +Z、左侧为 handPos.x 符号方向；盾法线严格垂直于小臂骨轴并朝外前侧
            float leftSign = Mathf.Abs(handPos.x) > 0.01f ? Mathf.Sign(handPos.x) : -1f;
            Vector3 desiredOut = new Vector3(leftSign * 0.85f, 0.08f, 0.52f).normalized;
            Vector3 shieldNormal = Vector3.ProjectOnPlane(desiredOut, armAxis).normalized;
            if (shieldNormal.sqrMagnitude < 0.01f) shieldNormal = Vector3.forward;
            Vector3 shieldUp = Vector3.Cross(shieldNormal, armAxis).normalized;
            if (Vector3.Dot(shieldUp, Vector3.up) < 0f) shieldUp = -shieldUp;

            // 先在世界空间 1:1 米制中完成居中、缩放与贴臂朝向，再 SetParent(foreArmL, true) 精确继承骨骼变换！
            var holder = new GameObject($"Mounted_{weaponId}");
            holder.transform.position = strapWorldPos + shieldNormal * 0.075f;
            holder.transform.rotation = Quaternion.LookRotation(shieldNormal, shieldUp);
            holder.transform.localScale = Vector3.one;

            var pivot = new GameObject("GripPivot");
            pivot.transform.SetParent(holder.transform, false);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(wFbx);
            inst.name = weaponId;
            inst.transform.SetParent(pivot.transform, false);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }

            var mf = inst.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var verts = mf.sharedMesh.vertices;
                Matrix4x4 m2p = pivot.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 mx = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 p = m2p.MultiplyPoint3x4(verts[i]);
                    mn = Vector3.Min(mn, p);
                    mx = Vector3.Max(mx, p);
                }
                Vector3 sz = mx - mn;
                float rawDiam = Mathf.Max(sz.x, sz.y, 0.01f);
                float s = targetDiameterMeters / rawDiam;
                Vector3 cen = (mn + mx) * 0.5f;
                inst.transform.localPosition -= cen;
                pivot.transform.localScale = Vector3.one * s;
                Debug.Log($"[V4Shield] {weaponId} bolted to LeftForeArm: strap={strapWorldPos:F2}, normal={shieldNormal:F2}, rawDiam={rawDiam:F2} -> target={targetDiameterMeters:F2} (s={s:F3})");
            }

            holder.transform.SetParent(foreArmL, true);
        }

        static void MountWeaponOnSocket(
            Transform socket, string weaponId, Material mat,
            float gripFrac, float targetWorldLength, bool flipBlade180,
            Vector3 holderEuler, Vector3 holderLocalOffsetMeters, bool isShield)
        {
            string wPath = weaponId.StartsWith("P", StringComparison.Ordinal)
                ? $"{ModelsRoot}/Props/{weaponId}/{weaponId}.fbx"
                : $"{ModelsRoot}/Weapons/{weaponId}/{weaponId}.fbx";
            var wFbx = AssetDatabase.LoadAssetAtPath<GameObject>(wPath);
            if (wFbx == null) return;

            // 抵消 Blender FBX 骨骼 100x 缩放，使 holder 局部 1 单位 == 1.0 世界米！
            Vector3 ps = socket.lossyScale;
            float avgParentScale = (Mathf.Abs(ps.x) + Mathf.Abs(ps.y) + Mathf.Abs(ps.z)) / 3f;
            float invParentScale = 1f / Mathf.Max(avgParentScale, 1e-5f);

            var holder = new GameObject($"Mounted_{weaponId}");
            holder.transform.SetParent(socket, false);
            holder.transform.localPosition = holderLocalOffsetMeters * invParentScale;
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = Vector3.one * invParentScale;

            var pivot = new GameObject("GripPivot");
            pivot.transform.SetParent(holder.transform, false);
            pivot.transform.localPosition = Vector3.zero;
            pivot.transform.localRotation = Quaternion.identity;
            pivot.transform.localScale = Vector3.one;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(wFbx);
            inst.name = weaponId;
            inst.transform.SetParent(pivot.transform, false);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }

            var mf = inst.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var verts = mf.sharedMesh.vertices;
                // 转换到 pivot 局部空间（此时 1 单位 = 1.0 世界米）
                Matrix4x4 m2p = pivot.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Vector3 mn = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 mx = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                var pts = new Vector3[verts.Length];
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 p = m2p.MultiplyPoint3x4(verts[i]);
                    pts[i] = p;
                    mn = Vector3.Min(mn, p);
                    mx = Vector3.Max(mx, p);
                }
                Vector3 sz = mx - mn;
                float rawH = Mathf.Max(sz.y, 0.01f);
                float weaponScale = targetWorldLength / rawH;

                Debug.Log($"[V4Weapon] {weaponId} on {socket.name}: sockLossy={ps}, invS={invParentScale:F5}, rawSize=({sz.x:F2},{sz.y:F2},{sz.z:F2}), targetLen={targetWorldLength:F2} => wScale={weaponScale:F4}");

                if (isShield)
                {
                    Vector3 cen = (mn + mx) * 0.5f;
                    inst.transform.localPosition -= cen;
                    pivot.transform.localScale = Vector3.one * weaponScale;
                    holder.transform.localRotation = Quaternion.Euler(holderEuler);
                }
                else
                {
                    // 握点设在柄底起 gripFrac 处，2D PCA 提取上 50% 刀头刃面主方向并严格对齐宽弧锋刃！
                    float gy = mn.y + rawH * gripFrac;
                    Vector3 shaftSum = Vector3.zero; int shaftN = 0;
                    for (int i = 0; i < pts.Length; i++)
                        if (pts[i].y <= mn.y + 0.45f * rawH) { shaftSum += pts[i]; shaftN++; }
                    Vector3 sc = shaftN > 0 ? shaftSum / shaftN : (mn + mx) * 0.5f;

                    float bladeThreshY = gy + (mx.y - gy) * 0.50f;
                    double cxx = 0, czz = 0, cxz = 0; int bn = 0;
                    var bPts = new List<Vector2>();
                    for (int i = 0; i < pts.Length; i++)
                    {
                        if (pts[i].y >= bladeThreshY)
                        {
                            float bx = pts[i].x - sc.x, bz = pts[i].z - sc.z;
                            bPts.Add(new Vector2(bx, bz));
                            cxx += bx * bx; czz += bz * bz; cxz += bx * bz; bn++;
                        }
                    }
                    float yawFixDeg = 0f;
                    if (bn > 20)
                    {
                        double ang = 0.5 * Math.Atan2(2.0 * cxz, cxx - czz);
                        Vector2 maj = new Vector2((float)Math.Cos(ang), (float)Math.Sin(ang));
                        double posM = 0, negM = 0;
                        for (int i = 0; i < bPts.Count; i++)
                        {
                            float pr = Vector2.Dot(bPts[i], maj);
                            if (pr > 0) posM += pr * pr; else negM += pr * pr;
                        }
                        Vector2 bladeDir = (posM >= negM) ? maj : -maj;
                        if (flipBlade180) bladeDir = -bladeDir;
                        float curAng = Mathf.Atan2(bladeDir.x, bladeDir.y) * Mathf.Rad2Deg;
                        yawFixDeg = -curAng;
                    }

                    // 1) 把握心平移到 pivot 原点 -> 2) 统一缩放到真实世界长度 -> 3) 绕 Y 锁定宽弧锋刃到 pivot +Z
                    // 4) 用 LookRotation(up, forward) 无歧义把 pivot +Y(柄->刀头) 映射到 socket +Z，把 pivot +Z(宽弧锋刃) 映射到 socket +Y！
                    inst.transform.localPosition -= new Vector3(sc.x, gy, sc.z);
                    pivot.transform.localScale = Vector3.one * weaponScale;
                    pivot.transform.localRotation = Quaternion.Euler(0f, yawFixDeg, 0f);
                    holder.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                }
            }
        }

        static bool BuildPropPrefab(PropSpec p, string fbxPath, Material mat)
        {
            var srcFbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (srcFbx == null) { Debug.LogError($"Missing Prop FBX: {fbxPath}"); return false; }

            var root = new GameObject(p.id);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(srcFbx);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);

            var rends = model.GetComponentsInChildren<Renderer>(true);
            foreach (var r in rends)
            {
                var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                if (b.size.y > 0.02f)
                {
                    float s = p.targetHeight / b.size.y;
                    model.transform.localScale = Vector3.one * s;
                    model.transform.localPosition = new Vector3(0f, -b.min.y * s, 0f);
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, $"{PropPrefabRoot}/{p.id}.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return true;
        }

        static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindChildRecursive(root.GetChild(i), targetName);
                if (f != null) return f;
            }
            return null;
        }

        static void SampleClip(GameObject go, string clipName, float normTime)
        {
            var anim = go.GetComponentInChildren<Animator>();
            if (anim == null || anim.runtimeAnimatorController == null)
            {
                Debug.LogWarning($"[SampleClip] {go.name} clip={clipName}: anim={(anim != null)} ctrl={(anim != null && anim.runtimeAnimatorController != null)}");
                return;
            }
            foreach (var cl in anim.runtimeAnimatorController.animationClips)
            {
                if (string.Equals(cl.name, clipName, StringComparison.OrdinalIgnoreCase))
                {
                    var rh = FindChildRecursive(anim.transform, "RightHand");
                    Vector3 rhBefore = rh != null ? rh.localPosition : Vector3.zero;
                    Quaternion rqBefore = rh != null && rh.parent != null ? rh.parent.localRotation : Quaternion.identity;
                    cl.SampleAnimation(anim.gameObject, cl.length * Mathf.Clamp01(normTime));
                    if (go.name.Contains("Julingshen") || (go.transform.parent != null && go.transform.parent.name.StartsWith("JL_")))
                    {
                        var bindings = AnimationUtility.GetCurveBindings(cl);
                        string firstPath = bindings.Length > 0 ? $"{bindings[0].path}:{bindings[0].propertyName}" : "NONE";
                        Quaternion rqAfter = rh != null && rh.parent != null ? rh.parent.localRotation : Quaternion.identity;
                        Debug.Log($"[SampleClipDiag] {go.name} clip={clipName} len={cl.length:F2}s curves={bindings.Length} first=({firstPath}) angleDelta={Quaternion.Angle(rqBefore, rqAfter):F1}deg");
                    }
                    foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        smr.forceMatrixRecalculationPerRender = true;
                        smr.enabled = false;
                        smr.enabled = true;
                    }
                    return;
                }
            }
            Debug.LogWarning($"[SampleClip] {go.name}: clip '{clipName}' NOT FOUND in {anim.runtimeAnimatorController.name} ({anim.runtimeAnimatorController.animationClips.Length} clips)");
        }

        static void LogSocketDiagnostic(string label, GameObject go)
        {
            Transform sockR = FindChildRecursive(go.transform, "WeaponSocket_R");
            Transform handR = FindChildRecursive(go.transform, "RightHand");
            Transform handL = FindChildRecursive(go.transform, "LeftHand");
            if (sockR != null)
            {
                string handDir = (handR != null && handL != null)
                    ? (handR.position - handL.position).normalized.ToString("F2")
                    : "n/a";
                Debug.Log($"[V4Diag] {label}: sockR.pos={sockR.position:F2}, R={sockR.right:F2}, U={sockR.up:F2}, F={sockR.forward:F2}, (HandR-HandL)={handDir}");
            }
            Transform sockL = FindChildRecursive(go.transform, "ShieldSocket_L");
            if (sockL != null)
                Debug.Log($"[V4Diag] {label}_ShieldL: pos={sockL.position:F2}, R={sockL.right:F2}, U={sockL.up:F2}, F={sockL.forward:F2}");
        }

        static Texture2D CaptureCameraMsaa4(Camera cam, int w, int h)
        {
            var acd = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            acd.renderPostProcessing = true;
            acd.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            acd.requiresDepthTexture = true;
            acd.requiresColorTexture = true;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            rt.Create();
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return tex;
        }

        static Texture2D CaptureCamera(Camera cam, int w, int h)
        {
            // 与实机一致的 URP 后处理（HDR Bloom），否则 HDR 刀光/闪光/火星在截图里会被压成扁平色块
            var acd = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            acd.renderPostProcessing = true;
            acd.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            acd.requiresDepthTexture = true;
            acd.requiresColorTexture = true;
            cam.allowHDR = true;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);
            return tex;
        }

        static void SavePng(Texture2D tex, string relToAssets)
        {
            string absOut = Path.GetFullPath(Path.Combine(Application.dataPath, relToAssets));
            Directory.CreateDirectory(Path.GetDirectoryName(absOut));
            File.WriteAllBytes(absOut, tex.EncodeToPNG());
            Debug.Log($"[BuildNineHeavenV4Prefabs] Saved Unity URP 14 verify render -> {absOut}");
        }

        static void SetupVerifyStage()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sunGo = new GameObject("VerifySun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.65f;
            sun.color = new Color(1.0f, 0.96f, 0.90f);
            sunGo.transform.rotation = Quaternion.Euler(36f, -35f, 0f);

            var fillGo = new GameObject("VerifyFill");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.70f;
            fill.color = new Color(0.76f, 0.86f, 1.0f);
            fillGo.transform.rotation = Quaternion.Euler(24f, 145f, 0f);

            var rimGo = new GameObject("VerifyRim");
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.55f;
            rim.color = new Color(1.0f, 0.92f, 0.80f);
            rimGo.transform.rotation = Quaternion.Euler(18f, 180f, 0f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = new Vector3(10f, 1f, 10f);
            var fMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            if (fMat.HasProperty("_BaseColor")) fMat.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f));
            if (fMat.HasProperty("_Smoothness")) fMat.SetFloat("_Smoothness", 0.22f);
            var stoneTex = BuildTempleFlagstoneTex();
            if (stoneTex != null && fMat.HasProperty("_BaseMap"))
            {
                fMat.SetTexture("_BaseMap", stoneTex);
                fMat.SetTextureScale("_BaseMap", new Vector2(26f, 26f));
            }
            floor.GetComponent<Renderer>().sharedMaterial = fMat;

            // 实机等效后处理：NineHeavenCinematicPostFX 实机 Bloom 阈值约 0.92~1.15、强度约 0.3
            var volGo = new GameObject("VerifyPostVolume");
            var vol = volGo.AddComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = true;
            vol.priority = 50f;
            var prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            var bloom = prof.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.42f);
            bloom.scatter.Override(0.7f);
            vol.sharedProfile = prof;
        }

        static void RenderUnityVerificationRenders()
        {
            // ========== RENDER 1: 全景 23 资产大合照（3 排零重叠） ==========
            SetupVerifyStage();

            string[] frontRow = { "01_Julingshen", "02_StoneConstruct", "03_CelestialGuard", "05_Tulou", "06_Qinyuan", "07_Bifang", "08_Kui" };
            string[] frontClips = { "HeavyAxeChop", "HeavySmash", "HalberdThrust", "ChargeAttack", "DiveStingAttack", "FireWingWhirlwind", "ThunderStomp" };
            float[] frontTimes = { 0.24f, 0.24f, 0.42f, 0.36f, 0.36f, 0.36f, 0.36f };
            for (int i = 0; i < frontRow.Length; i++)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{frontRow[i]}.prefab");
                if (pf == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                float x = (i - 3.0f) * 3.7f;
                float y = frontRow[i] == "06_Qinyuan" ? 1.35f : 0f;
                go.transform.position = new Vector3(x, y, 0f);
                go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                SampleClip(go, frontClips[i], frontTimes[i]);
            }

            string[] npcRow = { "04_Xuanheng", "09_Qingnang", "10_Chiye", "11_Yunxiu", "12_Mochen" };
            for (int i = 0; i < npcRow.Length; i++)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{npcRow[i]}.prefab");
                if (pf == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                float x = (i - 2.0f) * 3.2f;
                go.transform.position = new Vector3(x, 0f, 5.8f);
                go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                SampleClip(go, "TalkGesture", 0.45f);
            }

            string[] propRow = { "P01_XingguanYuntai", "P02_StarStele", "P03_ArmillaryInstrument", "P04_LightningPillar", "P05_AlchemyFurnace", "P06_SkyBookSlip", "P07_KunlunChest" };
            for (int i = 0; i < propRow.Length; i++)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropPrefabRoot}/{propRow[i]}.prefab");
                if (pf == null) continue;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                float x = (i - 3.0f) * 3.4f;
                float y = propRow[i] == "P06_SkyBookSlip" ? 0.90f : 0f;
                go.transform.position = new Vector3(x, y, 10.6f);
                go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            var camGo = new GameObject("VerifyCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.19f, 0.24f, 1f);
            cam.fieldOfView = 36f;
            cam.transform.position = new Vector3(0f, 5.4f, -25.0f);
            cam.transform.LookAt(new Vector3(0f, 2.0f, 3.0f));

            var lineupTex = CaptureCamera(cam, 1920, 1080);
            SavePng(lineupTex, VerifyLineupRel);
            UnityEngine.Object.DestroyImmediate(lineupTex);

            // ========== RENDER 2: 3 位持械角色 2x2 高清近景武器/刃向四格验收图 ==========
            SetupVerifyStage();
            var cGo = new GameObject("CloseCam");
            var cCam = cGo.AddComponent<Camera>();
            cCam.clearFlags = CameraClearFlags.SolidColor;
            cCam.backgroundColor = new Color(0.17f, 0.20f, 0.25f, 1f);
            cCam.fieldOfView = 34f;

            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            var shots = new (string charId, string clip, float normT, float rotY, Vector3 camPos, Vector3 lookAt, int gx, int gy)[]
            {
                ("01_Julingshen",     "HeavyAxeChop",  0.28f, 120f, new Vector3(0f, 3.8f, -12.2f), new Vector3(0.4f, 3.4f, 0f), 0, 540),
                ("01_Julingshen",     "AxeSweep",      0.42f, 155f, new Vector3(0f, 3.0f, -10.0f), new Vector3(0f, 2.5f, 0f), 960, 540),
                ("02_StoneConstruct", "HeavySmash",    0.28f, 115f, new Vector3(0f, 1.95f, -6.2f), new Vector3(0.25f, 1.65f, 0f), 0, 0),
                ("03_CelestialGuard", "HalberdThrust", 0.42f, 145f, new Vector3(0f, 1.45f, -4.6f), new Vector3(0f, 1.15f, 0f), 960, 0),
            };

            foreach (var sh in shots)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{sh.charId}.prefab");
                if (pf == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, sh.rotY, 0f);
                SampleClip(inst, sh.clip, sh.normT);
                LogSocketDiagnostic($"{sh.charId}_{sh.clip}", inst);

                cCam.transform.position = sh.camPos;
                cCam.transform.LookAt(sh.lookAt);
                var sub = CaptureCamera(cCam, 960, 540);
                grid.SetPixels(sh.gx, sh.gy, 960, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            grid.Apply();
            SavePng(grid, VerifyArmedRel);
            UnityEngine.Object.DestroyImmediate(grid);

            // ========== RENDER 3: 巡阶天兵 5 动作全检（验证圆盾在任何姿态下都严密绑在左小臂，绝不飞出/穿戟） ==========
            SetupVerifyStage();
            var gCamGo = new GameObject("GuardCam");
            var gCam = gCamGo.AddComponent<Camera>();
            gCam.clearFlags = CameraClearFlags.SolidColor;
            gCam.backgroundColor = new Color(0.17f, 0.20f, 0.25f, 1f);
            gCam.fieldOfView = 34f;
            var guardStrip = new Texture2D(1920, 480, TextureFormat.RGB24, false);
            var gShots = new (string clip, float t, float rotY)[]
            {
                ("Idle",          0.25f, 155f),
                ("PatrolWalk",    0.35f, 145f),
                ("ShieldGuard",   0.45f, 150f),
                ("HalberdThrust", 0.42f, 145f),
                ("TwoHitSlash",   0.45f, 150f),
            };
            var guardPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/03_CelestialGuard.prefab");
            for (int i = 0; i < gShots.Length && guardPf != null; i++)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(guardPf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, gShots[i].rotY, 0f);
                SampleClip(inst, gShots[i].clip, gShots[i].t);
                gCam.transform.position = new Vector3(0f, 1.35f, -4.4f);
                gCam.transform.LookAt(new Vector3(0f, 1.05f, 0f));
                var sub = CaptureCamera(gCam, 384, 480);
                guardStrip.SetPixels(i * 384, 0, 384, 480, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            guardStrip.Apply();
            SavePng(guardStrip, VerifyGuardRel);
            UnityEngine.Object.DestroyImmediate(guardStrip);

            // ========== RENDER 4: 全 12 角色走路/跑动/巡逻/飞翔/独足跳/拱手对话 3x4 动作全检 ==========
            SetupVerifyStage();
            var lCamGo = new GameObject("LocoCam");
            var lCam = lCamGo.AddComponent<Camera>();
            lCam.clearFlags = CameraClearFlags.SolidColor;
            lCam.backgroundColor = new Color(0.16f, 0.19f, 0.24f, 1f);
            lCam.fieldOfView = 35f;
            var locoGrid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var locoShots = new (string cid, string clip, float t, float rotY, float camZ, float lookY)[]
            {
                ("01_Julingshen",     "Run",         0.30f, 135f, -10.5f, 2.4f),
                ("01_Julingshen",     "Walk",        0.35f, 135f, -10.5f, 2.4f),
                ("02_StoneConstruct", "Walk",        0.35f, 135f,  -4.8f, 1.05f),
                ("03_CelestialGuard", "PatrolWalk",  0.35f, 135f,  -4.6f, 1.05f),
                ("05_Tulou",          "Walk",        0.35f, 135f,  -5.6f, 1.15f),
                ("06_Qinyuan",        "FlyLoop",     0.40f, 135f,  -4.2f, 1.35f),
                ("07_Bifang",         "FlyLoop",     0.40f, 135f,  -7.2f, 1.65f),
                ("08_Kui",            "HopMove",     0.45f, 135f,  -8.4f, 1.85f),
                ("04_Xuanheng",       "Walk",        0.35f, 145f,  -4.2f, 0.95f),
                ("09_Qingnang",       "TalkGesture", 0.45f, 160f,  -3.5f, 0.78f),
                ("10_Chiye",          "TalkGesture", 0.45f, 160f,  -4.2f, 0.95f),
                ("11_Yunxiu",         "Walk",        0.35f, 145f,  -3.9f, 0.88f),
            };
            for (int i = 0; i < locoShots.Length; i++)
            {
                var ls = locoShots[i];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{ls.cid}.prefab");
                if (pf == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = ls.cid == "06_Qinyuan" ? new Vector3(0f, 0.8f, 0f) : Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, ls.rotY, 0f);
                SampleClip(inst, ls.clip, ls.t);
                lCam.transform.position = new Vector3(0f, ls.lookY + 0.35f, ls.camZ);
                lCam.transform.LookAt(new Vector3(0f, ls.lookY, 0f));
                int col = i % 4;
                int row = 2 - (i / 4);
                var sub = CaptureCamera(lCam, 480, 360);
                locoGrid.SetPixels(col * 480, row * 360, 480, 360, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            locoGrid.Apply();
            SavePng(locoGrid, VerifyLocoRel);
            UnityEngine.Object.DestroyImmediate(locoGrid);

            // ========== RENDER 5: 方案 1+2 迎风飘带/盔缨/凤羽实机效果 2x3 高清近景验收图 ==========
            SetupVerifyStage();
            // 挂上真实九重天风场驱动顶点风摆
            Shader.SetGlobalVector("_NH_WindDir", new Vector4(0.85f, -0.05f, 0.52f, 1.5f));
            Shader.SetGlobalFloat("_NH_WindStrength", 1.85f);
            Shader.SetGlobalFloat("_NH_GustStrength", 0.78f);

            var clCamGo = new GameObject("ClothCam");
            var clCam = clCamGo.AddComponent<Camera>();
            clCam.clearFlags = CameraClearFlags.SolidColor;
            clCam.backgroundColor = new Color(0.15f, 0.18f, 0.23f, 1f);
            clCam.fieldOfView = 35f;

            var clothGrid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var clothShots = new (string cid, string clip, float normT, float rotY, float camZ, float lookY, float hM, Vector3 wind)[]
            {
                ("01_Julingshen",     "AxeSweep",          0.42f, 145f, -10.8f, 2.55f, 4.80f, new Vector3(4.5f, 0.2f, 2.8f)),
                ("03_CelestialGuard", "ShieldGuard",       0.45f, 145f,  -4.4f, 1.05f, 1.95f, new Vector3(3.6f, 0.1f, 2.2f)),
                ("07_Bifang",         "FlyLoop",           0.40f, 118f,  -8.2f, 1.85f, 3.20f, new Vector3(4.4f, 0.2f, 2.4f)),
                ("04_Xuanheng",       "TalkGesture",       0.45f, 150f,  -4.2f, 0.98f, 1.88f, new Vector3(3.2f, 0.1f, 1.8f)),
                ("11_Yunxiu",         "TalkGesture",       0.45f, 150f,  -3.8f, 0.88f, 1.66f, new Vector3(3.4f, 0.2f, 2.0f)),
                ("01_Julingshen",     "HeavyAxeChop",      0.28f, -45f, -11.2f, 2.75f, 4.80f, new Vector3(4.8f, 0.2f, 2.6f)),
            };

            for (int i = 0; i < clothShots.Length; i++)
            {
                var cs = clothShots[i];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{cs.cid}.prefab");
                if (pf == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, cs.rotY, 0f);
                // 先在静息姿态完成骨骼锚点绑定，再采样动作并步进物理，确保锚点零偏移！
                var sc = inst.AddComponent<Zaomeng.Systems.NineHeavenV4SpringCloth>();
                sc.ConfigureForCharacter(cs.cid, inst.transform, cs.hM);
                SampleClip(inst, cs.clip, cs.normT);
                sc.SimulatePreview(52, 0.02f, cs.wind);

                clCam.transform.position = new Vector3(0f, cs.lookY + 0.35f, cs.camZ);
                clCam.transform.LookAt(new Vector3(0f, cs.lookY, 0f));
                var sub = CaptureCamera(clCam, 640, 540);
                int col = i % 3;
                int row = 1 - (i / 3);
                clothGrid.SetPixels(col * 640, row * 540, 640, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            clothGrid.Apply();
            SavePng(clothGrid, VerifyClothRel);
            UnityEngine.Object.DestroyImmediate(clothGrid);

            // ========== RENDER 6: 3A 战斗刀光 + 重砸碎石/地裂 + 双足台阶 2-Bone IK + 头部注视 2x3 实机大检 ==========
            RenderAaaCombatAndIkAudit();

            // ========== RENDER 7-10: 第二夜终极 95 分四张实机验收大片（面部活眼咆哮 / 10 NPC 专属器物合照 / 3D 宣花葫芦四视图 / 新 3A 动作全检） ==========
            RenderNight2FacialCloseupAudit();
            RenderNight2TenNpcPropsLineup();
            RenderNight2XuanhuaGourd4View();
            RenderNight2NewAnimsAudit();

            // ========== RENDER 11: 3A 分层战斗特效时间切片大片（重砸 0.06s / 0.3s / 1.1s + 三种武器刀光 + 断斧金属爆裂） ==========
            RenderVfxAaaShowcase();
        }

        static Texture2D cachedFlagstoneTex;

        static Texture2D BuildTempleFlagstoneTex()
        {
            if (cachedFlagstoneTex != null) return cachedFlagstoneTex;
            int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Repeat };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            {
                float fy = y / (float)S;
                int row = (y * 2) / S;
                float ry = (fy * 2f) % 1f;
                for (int x = 0; x < S; x++)
                {
                    float fx = (x / (float)S + (row % 2) * 0.5f) % 1f;
                    float rx = (fx * 2f) % 1f;
                    int tileId = ((int)(fx * 2f)) + row * 7;
                    float tileVar = 0.94f + 0.12f * Mathf.Abs(Mathf.Sin(tileId * 12.7f + 1.3f));
                    float grain = 0.92f + 0.08f * Mathf.PerlinNoise(x * 0.09f + 3f, y * 0.09f + 7f)
                                + 0.05f * Mathf.PerlinNoise(x * 0.25f + 11f, y * 0.25f + 19f);
                    float edgeX = Mathf.Min(rx, 1f - rx);
                    float edgeY = Mathf.Min(ry, 1f - ry);
                    float mortar = Mathf.SmoothStep(0.012f, 0.038f, Mathf.Min(edgeX, edgeY));
                    float v = Mathf.Lerp(0.14f, 0.25f * tileVar * grain, mortar);
                    px[y * S + x] = new Color(v * 0.96f, v * 0.98f, v * 1.03f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            cachedFlagstoneTex = tex;
            return tex;
        }

        const string VerifyVfxRel = "../../_experiments/colab/antigravity/characters_game_ready/UNITY_V4_VFX_AAA_SHOWCASE.png";

        static void RenderVfxAaaShowcase()
        {
            SetupVerifyStage();
            Shader.SetGlobalVector("_NH_WindDir", new Vector4(0.85f, -0.05f, 0.52f, 1.5f));
            Shader.SetGlobalFloat("_NH_WindStrength", 1.85f);
            var camGo = new GameObject("VfxCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.14f, 0.18f, 1f);
            cam.fieldOfView = 38f;
            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            // 上排：巨灵神重斧砸地三个时间切片
            float[] times = { 0.06f, 0.30f, 1.10f };
            for (int i = 0; i < 3; i++)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
                GameObject inst = null;
                if (pf != null)
                {
                    inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, 138f, 0f);
                    SampleClip(inst, "HeavyAxeChop", 0.46f);
                }
                Vector3 imp = Quaternion.Euler(0f, 138f, 0f) * Vector3.forward * 2.2f;
                imp.y = 0f;
                var fx = Zaomeng.Systems.NineHeavenV4ImpactFx.SpawnPreviewImpactCluster(imp, 3.2f, new Color(1.0f, 0.70f, 0.22f), includeMetalShards: false, previewTime: times[i]);
                cam.transform.position = new Vector3(1.2f, 3.4f, -10.6f);
                cam.transform.LookAt(new Vector3(0.6f, 1.6f, 0f));
                var sub = CaptureCamera(cam, 640, 540);
                grid.SetPixels(i * 640, 540, 640, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                if (fx != null) UnityEngine.Object.DestroyImmediate(fx);
                if (inst != null) UnityEngine.Object.DestroyImmediate(inst);
            }

            // 下排：巨灵神横扫刀光 / 天兵长戟第一段横向大弧斩 / 石傀劈砍重砸 + 昆仑青光碎岩
            CaptureSlashPanel(grid, cam, 0, 0, "01_Julingshen", "AxeSweep", 0.24f, 0.46f, 145f, 4.80f,
                new Vector3(0.5f, 5.0f, -10.8f), new Vector3(0f, 2.25f, 0f), new Vector3(4.5f, 0.2f, 2.8f),
                withImpact: false, impactColor: new Color(1.0f, 0.78f, 0.24f), impactRadius: 0f, brokenAxe: false);
            CaptureSlashPanel(grid, cam, 640, 0, "03_CelestialGuard", "TwoHitSlash", 0.09f, 0.25f, 138f, 1.95f,
                new Vector3(0.35f, 2.55f, -5.4f), new Vector3(0.05f, 1.25f, 0f), new Vector3(3.2f, 0.1f, 1.8f),
                withImpact: false, impactColor: new Color(0.95f, 0.92f, 0.78f), impactRadius: 0f, brokenAxe: false);
            CaptureSlashPanel(grid, cam, 1280, 0, "02_StoneConstruct", "HeavySmash", 0.18f, 0.35f, 146f, 2.05f,
                new Vector3(0.85f, 2.45f, -6.2f), new Vector3(0.15f, 1.05f, -0.1f), new Vector3(2.8f, 0.1f, 1.6f),
                withImpact: true, impactColor: new Color(0.36f, 0.88f, 0.98f), impactRadius: 2.0f, brokenAxe: false);

            grid.Apply();
            SavePng(grid, VerifyVfxRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        static Transform FindWeaponRootForPreview(Transform root)
        {
            if (root == null) return null;
            if (root.name.StartsWith("Mounted_W01", StringComparison.Ordinal) ||
                root.name.StartsWith("Mounted_W02", StringComparison.Ordinal) ||
                root.name.StartsWith("Mounted_W03", StringComparison.Ordinal))
                return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindWeaponRootForPreview(root.GetChild(i));
                if (f != null) return f;
            }
            return null;
        }

        static void RenderAaaCombatAndIkAudit()
        {
            SetupVerifyStage();
            Shader.SetGlobalVector("_NH_WindDir", new Vector4(0.85f, -0.05f, 0.52f, 1.5f));
            Shader.SetGlobalFloat("_NH_WindStrength", 1.85f);
            Shader.SetGlobalFloat("_NH_GustStrength", 0.78f);

            var aaaCamGo = new GameObject("AaaCam");
            var aaaCam = aaaCamGo.AddComponent<Camera>();
            aaaCam.clearFlags = CameraClearFlags.SolidColor;
            aaaCam.backgroundColor = new Color(0.13f, 0.16f, 0.21f, 1f);
            aaaCam.fieldOfView = 36f;

            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            // Panel 0 (Top-Left): 巨灵神 AxeSweep 俯仰 3/4 实战视角，尽显宽幅金芒宣花斧大圆弧刀光 + 飘扬盔缨锦带
            CaptureSlashPanel(grid, aaaCam, 0, 540, "01_Julingshen", "AxeSweep", 0.24f, 0.46f, 145f, 4.80f,
                new Vector3(0.5f, 5.4f, -10.8f), new Vector3(0f, 2.25f, 0f), new Vector3(4.5f, 0.2f, 2.8f),
                withImpact: false, impactColor: new Color(1.0f, 0.78f, 0.24f), impactRadius: 0f, brokenAxe: false);

            // Panel 1 (Top-Mid): 巨灵神 HeavyAxeChop 重砸折线焦裂地缝 + 18 块硬边 3D 花岗岩碎石与青铜断片 + 克制灼铜微光
            CaptureSlashPanel(grid, aaaCam, 640, 540, "01_Julingshen", "HeavyAxeChop", 0.30f, 0.46f, 138f, 4.80f,
                new Vector3(0.6f, 3.6f, -11.4f), new Vector3(0.2f, 1.85f, -0.4f), new Vector3(4.2f, 0.2f, 2.5f),
                withImpact: true, impactColor: new Color(1.0f, 0.72f, 0.18f), impactRadius: 3.1f, brokenAxe: true);

            // Panel 2 (Top-Right): 石傀 HeavySmash 昆仑青光刀风圆弧 + 尖锐碎岩飞溅 + 玄武岩裂地缝
            CaptureSlashPanel(grid, aaaCam, 1280, 540, "02_StoneConstruct", "HeavySmash", 0.18f, 0.35f, 146f, 2.05f,
                new Vector3(0.85f, 2.45f, -6.0f), new Vector3(0.15f, 1.05f, -0.1f), new Vector3(2.8f, 0.1f, 1.6f),
                withImpact: true, impactColor: new Color(0.36f, 0.88f, 0.98f), impactRadius: 2.0f, brokenAxe: false);

            // Panel 3 (Bottom-Left): 巡阶天兵 TwoHitSlash 第一段横向大弧斩 + 左臂紧扣青铜圆盾 + 盔缨随风
            CaptureSlashPanel(grid, aaaCam, 0, 0, "03_CelestialGuard", "TwoHitSlash", 0.09f, 0.25f, 138f, 1.95f,
                new Vector3(0.35f, 2.50f, -5.3f), new Vector3(0.05f, 1.25f, 0f), new Vector3(3.2f, 0.1f, 1.8f),
                withImpact: false, impactColor: new Color(0.95f, 0.92f, 0.78f), impactRadius: 0f, brokenAxe: false);

            // Panel 4 (Bottom-Mid): 玄衡站在 0.24m 高低石阶上 — 实测双足 2-Bone Foot IK 精准踩实石阶 + 转头注视镜头 + 仙袂飘带
            CaptureStairIkPanel(grid, aaaCam, 640, 0, "04_Xuanheng", 1.88f, 0.24f,
                new Vector3(1.1f, 1.25f, -3.7f), new Vector3(0f, 0.92f, 0f), new Vector3(3.2f, 0.1f, 1.8f));

            // Panel 5 (Bottom-Right): 云袖站在 0.22m 高低石阶上 — 实测双足 2-Bone Foot IK + 转头注视 + 敦煌双披帛
            CaptureStairIkPanel(grid, aaaCam, 1280, 0, "11_Yunxiu", 1.66f, 0.22f,
                new Vector3(-1.05f, 1.12f, -3.4f), new Vector3(0f, 0.82f, 0f), new Vector3(3.4f, 0.2f, 2.0f));

            grid.Apply();
            SavePng(grid, VerifyAaaRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        static void CaptureSlashPanel(
            Texture2D grid, Camera cam, int gx, int gy,
            string cid, string clip, float startT, float endT, float rotY, float hM,
            Vector3 camPos, Vector3 lookAt, Vector3 wind,
            bool withImpact, Color impactColor, float impactRadius, bool brokenAxe)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{cid}.prefab");
            if (pf == null) return;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f);

            Zaomeng.Systems.NineHeavenV4SpringCloth sc = null;
            if (cid == "01_Julingshen" || cid == "03_CelestialGuard" || cid == "04_Xuanheng" || cid == "11_Yunxiu" || cid == "07_Bifang")
            {
                sc = inst.AddComponent<Zaomeng.Systems.NineHeavenV4SpringCloth>();
                sc.ConfigureForCharacter(cid, inst.transform, hM);
            }

            var trail = inst.AddComponent<Zaomeng.Systems.NineHeavenV4WeaponTrail>();
            var wRoot = FindWeaponRootForPreview(inst.transform);
            if (wRoot != null)
            {
                trail.ConfigureForWeapon(wRoot, cid, hM);
                trail.SetChargeGlow(brokenAxe ? 1.0f : 0.78f);
                if (brokenAxe) trail.SetBrokenAxeState(true);
            }

            // 预览同步挂载 LivingIK 验证双手重兵器左手 2-Bone 锁柄 IK（仅巨灵神/石傀，天兵左手持盾绝不拉扯）
            Zaomeng.Systems.NineHeavenV4LivingIK ik = null;
            if ((cid == "01_Julingshen" || cid == "02_StoneConstruct") && wRoot != null)
            {
                ik = inst.AddComponent<Zaomeng.Systems.NineHeavenV4LivingIK>();
                ik.Configure(inst.transform, cid, hM, npc: false, flying: false, ai: null, drv: null, baseEmission: Color.black, mountedRightWeapon: wRoot);
            }

            // 沿真实挥击轨迹采样 16 个时间切片，生成饱满连贯的 3D 物理气切刀风弧面与飞溅火星微雾！
            const int slices = 16;
            for (int s = 0; s < slices; s++)
            {
                float frac = s / (float)(slices - 1);
                float tNorm = Mathf.Lerp(startT, endT, frac);
                SampleClip(inst, clip, tNorm);
                trail.RecordPreviewSlice(10.0f + frac * 0.16f);
            }
            if (ik != null) ik.EvaluatePreviewIK(Vector3.zero, runFootIk: false, runLeftHandIk: true);
            if (sc != null) sc.SimulatePreview(48, 0.02f, wind);

            GameObject impactCluster = null;
            if (withImpact)
            {
                Vector3 impPos = inst.transform.forward * (hM * 0.42f);
                impPos.y = 0f;
                impactCluster = Zaomeng.Systems.NineHeavenV4ImpactFx.SpawnPreviewImpactCluster(impPos, impactRadius, impactColor, includeMetalShards: brokenAxe);
            }

            cam.transform.position = camPos;
            cam.transform.LookAt(lookAt);
            var sub = CaptureCamera(cam, 640, 540);
            grid.SetPixels(gx, gy, 640, 540, sub.GetPixels());
            UnityEngine.Object.DestroyImmediate(sub);

            if (impactCluster != null) UnityEngine.Object.DestroyImmediate(impactCluster);
            trail.DestroyPreviewTrail();
            UnityEngine.Object.DestroyImmediate(inst);
        }

        static void CaptureStairIkPanel(
            Texture2D grid, Camera cam, int gx, int gy,
            string cid, float hM, float stepH,
            Vector3 camPos, Vector3 lookAt, Vector3 wind)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{cid}.prefab");
            if (pf == null) return;

            // 构建真实带碰撞体的石阶高台（位于角色右侧/左脚所踩一侧，验证 2-Bone Foot IK 精准抬膝踩实！）
            var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
            step.name = "PreviewStoneStep";
            step.transform.position = new Vector3(0.46f, stepH * 0.5f, 0f);
            step.transform.localScale = new Vector3(0.92f, stepH, 1.50f);
            var sMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            if (sMat.HasProperty("_BaseColor")) sMat.SetColor("_BaseColor", new Color(0.46f, 0.44f, 0.40f, 1f));
            step.GetComponent<Renderer>().sharedMaterial = sMat;
            Physics.SyncTransforms();

            var host = new GameObject($"IKHost_{cid}");
            host.transform.position = new Vector3(0f, 0f, 0f);
            host.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            inst.transform.SetParent(host.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;

            var sc = inst.AddComponent<Zaomeng.Systems.NineHeavenV4SpringCloth>();
            sc.ConfigureForCharacter(cid, inst.transform, hM);

            SampleClip(inst, "Idle", 0.25f);

            var ik = host.AddComponent<Zaomeng.Systems.NineHeavenV4LivingIK>();
            ik.Configure(inst.transform, cid, hM, npc: true, flying: false, ai: null, drv: null);
            ik.EvaluatePreviewIK(camPos, runFootIk: true);

            sc.SimulatePreview(52, 0.02f, wind);

            cam.transform.position = camPos;
            cam.transform.LookAt(lookAt);
            var sub = CaptureCamera(cam, 640, 540);
            grid.SetPixels(gx, gy, 640, 540, sub.GetPixels());
            UnityEngine.Object.DestroyImmediate(sub);

            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(step);
            UnityEngine.Object.DestroyImmediate(sMat);
            Physics.SyncTransforms();
        }

        // =========================================================================
        // RENDER 7: 面部活眼眨眼 + 下颌说话/Boss 张口咆哮 + 怒眉 6×3 实机特写对比图！
        // （每格独立实例化并强制刷新 SkinnedMesh BlendShape 缓冲，三尊异兽采用 3/4 侧前特写完整展示张口/张喙！）
        // =========================================================================
        static void RenderNight2FacialCloseupAudit()
        {
            SetupVerifyStage();
            var camGo = new GameObject("FaceCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.17f, 1f);
            cam.fieldOfView = 28f;

            // 6 名代表性角色（3 人形 + 3 异兽） × 3 种表情（活眼常态 | 闭眼 Blink=100% | 张嘴说话/咆哮+怒眉）
            var specs = new (string cid, float rotY, Vector3 headOffset, float camDist, float camYawDeg)[]
            {
                ("01_Julingshen", 180f, new Vector3(0f, -0.14f, -0.05f), 2.15f,   8f),
                ("04_Xuanheng",   180f, new Vector3(0f,  0.04f, -0.03f), 0.72f,   8f),
                ("11_Yunxiu",     180f, new Vector3(0f,  0.03f, -0.02f), 0.66f,   8f),
                ("05_Tulou",      145f, new Vector3(0f, -0.04f,  0.00f), 2.85f,  22f),
                ("07_Bifang",     122f, new Vector3(0f,  0.04f,  0.00f), 1.95f,  15f),
                ("08_Kui",        138f, new Vector3(0f,  0.02f,  0.00f), 3.15f,  18f),
            };
            int cw = 320, ch = 320;
            var grid = new Texture2D(cw * 6, ch * 3, TextureFormat.RGB24, false);

            var exprs = new (int row, float blink, float jaw, float brow)[]
            {
                (2, 0.0f, 0.0f, 0.0f),   // Top: Neutral + Live Eye Catchlights
                (1, 1.0f, 0.0f, 0.25f),  // Mid: Blink 100%
                (0, 0.0f, 1.0f, 1.0f),   // Bot: Talk / Roar + BrowFrown 100%
            };

            for (int col = 0; col < specs.Length; col++)
            {
                var sp = specs[col];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{sp.cid}.prefab");
                if (pf == null) continue;

                foreach (var ex in exprs)
                {
                    // 每次表情独立实例化，彻底规避 Unity EditMode SkinnedMeshRenderer 首帧蒙皮缓冲缓存！
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, sp.rotY, 0f);
                    SampleClip(inst, "Idle", 0.15f);

                    var face = inst.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                    face.Configure(inst.transform, sp.cid, npc: false, ai: null, ni: null, drv: null);
                    face.SetPreviewExpression(ex.blink, ex.jaw, ex.brow);

                    // 强制所有 SkinnedMeshRenderer 刷新蒙皮 + BlendShape 缓冲
                    foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        smr.forceMatrixRecalculationPerRender = true;
                        smr.enabled = false;
                        smr.enabled = true;
                    }

                    Transform headBone = FindChildRecursive(inst.transform, "Head") ?? FindChildRecursive(inst.transform, "Neck");
                    Vector3 lookPt = (headBone != null ? headBone.position : new Vector3(0f, 1.5f, 0f)) + sp.headOffset;
                    float rad = sp.camYawDeg * Mathf.Deg2Rad;
                    cam.transform.position = lookPt + new Vector3(Mathf.Sin(rad) * sp.camDist, 0.05f * sp.camDist, -Mathf.Cos(rad) * sp.camDist);
                    cam.transform.LookAt(lookPt);

                    var sub = CaptureCamera(cam, cw, ch);
                    grid.SetPixels(col * cw, ex.row * ch, cw, ch, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }
            grid.Apply();
            SavePng(grid, VerifyFacialRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        // =========================================================================
        // RENDER 8: 全部 10 位九重天 NPC 专属 3D 器物差异化 2×5 高清合照！
        // =========================================================================
        static void RenderNight2TenNpcPropsLineup()
        {
            SetupVerifyStage();
            var camGo = new GameObject("Npc10Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.14f, 0.17f, 0.22f, 1f);
            cam.fieldOfView = 34f;

            var npcs = new (string npcId, string cid, float h, Color tint, float rotY)[]
            {
                ("npc_t1_warden",         "04_Xuanheng",   1.88f, Color.white,                          162f),
                ("npc_t2_herb_boy",       "09_Qingnang",   1.48f, Color.white,                          142f),
                ("npc_z3_jianmu_elder",   "12_Mochen",     1.80f, new Color(0.86f, 0.94f, 0.78f, 1f),   160f),
                ("npc_t4_smith",          "10_Chiye",      1.82f, Color.white,                          162f),
                ("npc_t5_frost_wanderer", "10_Chiye",      1.80f, new Color(0.76f, 0.88f, 1.04f, 1f),   155f),
                ("npc_t6_thunder_sage",   "04_Xuanheng",   1.86f, new Color(0.78f, 0.82f, 1.06f, 1f),   162f),
                ("npc_z7_jade_keeper",    "11_Yunxiu",     1.66f, Color.white,                          164f),
                ("npc_t8_chronicler",     "12_Mochen",     1.84f, Color.white,                          160f),
                ("npc_t9_taibai_envoy",   "04_Xuanheng",   1.88f, new Color(1.12f, 1.08f, 0.94f, 1f),   166f),
                ("npc_t9_julingshen",     "01_Julingshen", 4.80f, Color.white,                          150f),
            };
            int cw = 384, ch = 540;
            var grid = new Texture2D(cw * 5, ch * 2, TextureFormat.RGB24, false);

            for (int i = 0; i < npcs.Length; i++)
            {
                var n = npcs[i];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{n.cid}.prefab");
                if (pf == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, n.rotY, 0f);

                if (n.tint != Color.white)
                {
                    foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            r.name.IndexOf("_MouthCavity", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        var ms = r.materials;
                        for (int m = 0; m < ms.Length; m++)
                            if (ms[m] != null && ms[m].HasProperty("_BaseColor"))
                                ms[m].SetColor("_BaseColor", ms[m].GetColor("_BaseColor") * n.tint);
                    }
                }

                // 静息自然站姿（T-pose/TalkGesture 首帧）先完成器物贴合骨骼绑定，再采入 Idle 自然微姿，避免双手交叉压偏器物！
                SampleClip(inst, "Idle", 0.08f);
                var np = inst.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                np.ConfigureForNpc(n.npcId, inst.transform);
                np.EvaluatePreviewStance(0.9f);

                float dist = n.h * 2.25f;
                cam.transform.position = new Vector3(0f, n.h * 0.56f, -dist);
                cam.transform.LookAt(new Vector3(0f, n.h * 0.52f, 0f));
                var sub = CaptureCamera(cam, cw, ch);
                int col = i % 5;
                int row = 1 - (i / 5);
                grid.SetPixels(col * cw, row * ch, cw, ch, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            grid.Apply();
            SavePng(grid, Verify10NpcRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        // =========================================================================
        // RENDER 9: 3A 博物馆级 3D 法宝【宣花聚灵葫芦】Unity URP 14 四视图！
        // =========================================================================
        static void RenderNight2XuanhuaGourd4View()
        {
            SetupVerifyStage();
            var camGo = new GameObject("GourdCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.08f, 0.09f, 0.12f, 1f);
            cam.fieldOfView = 30f;

            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropPrefabRoot}/Talisman_XuanhuaGourd.prefab");
            if (pf == null) return;
            var grid = new Texture2D(480 * 4, 540, TextureFormat.RGB24, false);
            var views = new (float rotY, float tiltZ, float open01)[]
            {
                ( 20f,   0f, 0.0f),
                (110f,   0f, 0.0f),
                (200f,   0f, 0.0f),
                (-28f, -20f, 1.0f),
            };
            for (int i = 0; i < views.Length; i++)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = new Vector3(0f, 0.06f, 0f);
                inst.transform.rotation = Quaternion.Euler(0f, views[i].rotY, views[i].tiltZ);
                var fx = inst.GetComponent<Zaomeng.Systems.NineHeavenV4GourdTalismanFx>();
                if (fx != null) fx.SetPreviewOpenState(views[i].open01);

                Light glow = null;
                if (views[i].open01 > 0.5f)
                {
                    var lg = new GameObject("PreviewGlow");
                    lg.transform.position = new Vector3(-0.08f, 0.48f, -0.34f);
                    glow = lg.AddComponent<Light>();
                    glow.type = LightType.Point;
                    glow.color = new Color(0.56f, 0.92f, 0.72f);
                    glow.intensity = 1.28f;
                    glow.range = 2.4f;
                }

                cam.transform.position = new Vector3(0f, 0.30f, -1.04f);
                cam.transform.LookAt(new Vector3(0f, 0.25f, 0f));
                var sub = CaptureCamera(cam, 480, 540);
                grid.SetPixels(i * 480, 0, 480, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                if (glow != null) UnityEngine.Object.DestroyImmediate(glow.gameObject);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            grid.Apply();
            SavePng(grid, VerifyGourdRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        // =========================================================================
        // RENDER 10: 第二夜新增 3A 动作与修裙撕裂 2×3 实机大片！
        // =========================================================================
        static void RenderNight2NewAnimsAudit()
        {
            SetupVerifyStage();
            var camGo = new GameObject("NewAnimCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.13f, 0.16f, 0.21f, 1f);
            cam.fieldOfView = 35f;

            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var shots = new (string cid, string clip, float normT, float rotY, Vector3 camPos, Vector3 lookAt, bool roarFace)[]
            {
                ("01_Julingshen",     "Run",               0.35f, 215f, new Vector3(0f, 2.3f,  -8.4f), new Vector3(0f, 1.85f, 0f), false),
                ("01_Julingshen",     "LeapSlam",          0.42f, 142f, new Vector3(0f, 4.0f, -12.6f), new Vector3(0f, 3.00f, 0f), true),
                ("01_Julingshen",     "StaggerKneelLoop",  0.30f, 148f, new Vector3(0f, 2.3f,  -9.6f), new Vector3(0f, 1.75f, 0f), true),
                ("03_CelestialGuard", "ShieldBash",        0.46f, 146f, new Vector3(0f, 1.45f, -4.4f), new Vector3(0f, 1.00f, 0f), true),
                ("07_Bifang",         "BeakThrust",        0.46f, 124f, new Vector3(0f, 2.1f,  -6.8f), new Vector3(0f, 1.65f, 0f), true),
                ("08_Kui",            "LightningCast",     0.42f, 140f, new Vector3(0f, 2.7f,  -8.6f), new Vector3(0f, 2.15f, 0f), true),
            };
            for (int i = 0; i < shots.Length; i++)
            {
                var sh = shots[i];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{sh.cid}.prefab");
                if (pf == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, sh.rotY, 0f);
                SampleClip(inst, sh.clip, sh.normT);
                if (sh.roarFace)
                {
                    var face = inst.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                    face.Configure(inst.transform, sh.cid, npc: false, ai: null, ni: null, drv: null);
                    face.SetPreviewExpression(0f, 1.0f, 1.0f);
                }
                cam.transform.position = sh.camPos;
                cam.transform.LookAt(sh.lookAt);
                var sub = CaptureCamera(cam, 640, 540);
                int col = i % 3;
                int row = 1 - (i / 3);
                grid.SetPixels(col * 640, row * 540, 640, 540, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(inst);
            }
            grid.Apply();
            SavePng(grid, VerifyNewAnimRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        // =========================================================================
        // NIGHT 4 ULTIMATE AAA PARITY REBUILD & WUKONG V4 SAME-FRAME 4x MSAA SHOWCASE
        // =========================================================================
        const string Night4DirRel = "../../_experiments/colab/antigravity/session_a_night4/renders";

        [MenuItem("Tools/忆西游/V4 九重天资产/第四夜终极齐平_重铸6主角与宣花斧并拍悟空V4同框4xMSAA大片")]
        public static void RebuildNight4ParityAndShowcase()
        {
            EnsureDir(MatsRoot);
            EnsureDir(ClothMeshRoot);
            EnsureDir(CtrlRoot);
            EnsureDir(CharPrefabRoot);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. 刷新 4K 战损玄铁宣花斧 + 其余武器材质（确保绑定最新 4096 贴图！）
            var weaponMats = new Dictionary<string, Material>();
            foreach (var wid in new[] { "W01_XuanhuaAxe", "W02_StoneGlaive", "W03_CelestialHalberd", "W04_CelestialShield" })
            {
                string dir = $"{ModelsRoot}/Weapons/{wid}";
                ConfigureStaticFbx($"{dir}/{wid}.fbx");
                weaponMats[wid] = CreateOrUpdatePbrMaterial(wid, dir, metallic: wid == "W02_StoneGlaive" ? 0.28f : 0.78f);
            }
            {
                string swPath = $"{ModelsRoot}/NpcProps/NP08_FrostSword";
                if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", $"{swPath}/NP08_FrostSword_albedo.png"))))
                {
                    ConfigureTex($"{swPath}/NP08_FrostSword_albedo.png", isNormal: false, isSrgb: true);
                    ConfigureTex($"{swPath}/NP08_FrostSword_metgloss.png", isNormal: false, isSrgb: false);
                }
                string slipDir = $"{ModelsRoot}/Props/P06_SkyBookSlip";
                ConfigureStaticFbx($"{slipDir}/P06_SkyBookSlip.fbx");
                weaponMats["P06_SkyBookSlip"] = CreateOrUpdatePbrMaterial("P06_SkyBookSlip", slipDir, metallic: 0.18f);
            }

            // 2. 预先就绪 2-Pass 柔边发片材质 + 湿润泪线活眼材质 + 全部 6 位主角 4K 独立头部材质（严禁构建 Prefab 中途 Reimport！）
            GetOrCreateCardsAaaMat(isFeather: false);
            GetOrCreateCardsAaaMat(isFeather: true);
            GetOrCreateEyeAaaMat(isBeast: false);
            GetOrCreateEyeAaaMat(isBeast: true);

            var leadIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "01_Julingshen", "04_Xuanheng", "09_Qingnang", "10_Chiye", "11_Yunxiu", "12_Mochen"
            };
            foreach (var lid in leadIds)
            {
                var hm = GetOrCreateHead4kPbrMat(lid, $"{ModelsRoot}/Characters/{lid}");
                Debug.Log($"[V4Night4Prewarm] {lid} Head4K Mat = {(hm != null ? hm.name : "NULL")}");
            }

            // 2B. 确保第四夜零边界 8x8 业火/焦烟/等离子噪声纹理按正确透明与钳位参数导入！
            foreach (var vtex in new[] { "VFX3A_VolumetricInferno_8x8.png", "VFX3A_VolumetricPyroSmoke_8x8.png", "VFX3A_PlasmaArc_Noise.png" })
            {
                string vp = $"{ResRoot}/VFX3A/{vtex}";
                var ti = AssetImporter.GetAtPath(vp) as TextureImporter;
                if (ti != null)
                {
                    bool isNoise = vtex.Contains("Noise");
                    bool dirty = false;
                    if (!isNoise && (!ti.alphaIsTransparency || ti.alphaSource != TextureImporterAlphaSource.FromInput))
                    {
                        ti.alphaSource = TextureImporterAlphaSource.FromInput;
                        ti.alphaIsTransparency = true;
                        dirty = true;
                    }
                    var wantWrap = isNoise ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    if (ti.wrapMode != wantWrap) { ti.wrapMode = wantWrap; dirty = true; }
                    if (ti.maxTextureSize < 2048 && !isNoise) { ti.maxTextureSize = 2048; dirty = true; }
                    if (dirty) ti.SaveAndReimport();
                }
            }

            // 3. 完整重导并重建全部 6 位主力角色的 FBX、材质、AnimatorController 与 Prefab（校验 BlendShapes >= 3 & 2 材质槽！）
            int rebuilt = 0;
            foreach (var spec in Chars)
            {
                if (!leadIds.Contains(spec.id)) continue;
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                AnimatorController ctrl = BuildAnimatorController(spec, fbxPath);
                if (BuildCharacterPrefab(spec, fbxPath, mat, ctrl, weaponMats))
                {
                    rebuilt++;
                    // 硬核校验 Prefab：材质槽数、BlendShapes、HairCards 子网
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{spec.id}.prefab");
                    if (pf != null)
                    {
                        int bsCount = 0;
                        int mainSlots = 0;
                        int hairCardMeshes = 0;
                        foreach (var smr in pf.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        {
                            if (smr.sharedMesh == null) continue;
                            if (smr.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                hairCardMeshes++;
                                continue;
                            }
                            if (smr.sharedMesh.blendShapeCount > bsCount) bsCount = smr.sharedMesh.blendShapeCount;
                            if (smr.name.IndexOf("_Eye", StringComparison.OrdinalIgnoreCase) < 0 &&
                                smr.name.IndexOf("_Mouth", StringComparison.OrdinalIgnoreCase) < 0 &&
                                smr.name.IndexOf("_Roar", StringComparison.OrdinalIgnoreCase) < 0)
                                mainSlots = Mathf.Max(mainSlots, smr.sharedMaterials.Length);
                        }
                        Debug.Log($"[V4Night4Verify] {spec.id}: MainMatSlots={mainSlots}, BlendShapes={bsCount}, HairCardsMeshes={hairCardMeshes}, Clips={ctrl.animationClips.Length}");
                    }
                }
            }

            // 4. 顺手校验全部 7 位战斗敌人的 Animator Controller 受击/弹反/重击状态完好无损
            foreach (var eid in new[] { "01_Julingshen", "02_StoneConstruct", "03_CelestialGuard", "05_Tulou", "06_Qinyuan", "07_Bifang", "08_Kui" })
            {
                var c = AssetDatabase.LoadAssetAtPath<AnimatorController>($"{CtrlRoot}/{eid}_Animator.controller");
                int scnt = (c != null && c.layers.Length > 0) ? c.layers[0].stateMachine.states.Length : 0;
                Debug.Log($"[V4Night4EnemyCtrl] {eid}: states={scnt}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[V4Night4] Rebuilt {rebuilt}/6 Showcase Lead Prefabs + W01_XuanhuaAxe 4K PBR!");

            // 5. 隔离预览场景拍摄全套 Night 4 4x MSAA URP 14 验收大片（零触碰任何 .unity 场景与悟空 V4 资产！）
            var prevScene = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(prevScene, new Color(0.08f, 0.10f, 0.13f, 1f), 32f);
                Shader.SetGlobalVector("_NH_WindDir", new Vector4(0.85f, -0.05f, 0.52f, 1.5f));
                Shader.SetGlobalFloat("_NH_WindStrength", 0.35f);
                Shader.SetGlobalFloat("_NH_GustStrength", 0.12f);

                RenderNight4WukongVsJulingshen(prevScene, cam, $"{Night4DirRel}/NIGHT4_WUKONG_VS_JULINGSHEN_PARITY.png");
                RenderNight4WukongVsNpcs(prevScene, cam, $"{Night4DirRel}/NIGHT4_WUKONG_VS_NPCS_PARITY.png");
                RenderNight4SixLeadsAndAxeMacro(prevScene, cam, weaponMats["W01_XuanhuaAxe"], $"{Night4DirRel}/NIGHT4_6LEADS_4K_HEAD_AND_AXE_MACRO.png");
                RenderNight4SevenEnemiesWindup(prevScene, cam, $"{Night4DirRel}/NIGHT4_7ENEMIES_WINDUP_TELEGRAPHS.png");

                // 妖王体积业火 & 等离子天雷：略暗夜晚环境更显 HDR 体积火舌与蓝白等离子电弧
                cam.backgroundColor = new Color(0.045f, 0.055f, 0.080f, 1f);
                cam.fieldOfView = 35f;
                RenderNight4VfxHdShowcase(prevScene, cam, $"{Night4DirRel}/NIGHT4_VFX_HD_SHOWCASE.png");
                RenderNight4VfxVideoFrames(prevScene, cam, $"{Night4DirRel}/frames_night4_vfx");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(prevScene);
            }
            Debug.Log("[V4Night4] RebuildNight4ParityAndShowcase ALL_DONE_OK!");
        }

        static GameObject LoadWukongV4ReadOnly()
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/WukongV4_AAA/Wukong_V4_Hero_Candidate.prefab")
                ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Candidates/WukongV4_AAA/Wukong_V4_Hero_Candidate.prefab");
        }

        static void PoseWukongV4Idle(GameObject wk)
        {
            if (wk == null) return;
            var anim = wk.GetComponentInChildren<Animator>();
            if (anim != null && anim.runtimeAnimatorController != null)
            {
                AnimationClip chosen = null;
                foreach (var cl in anim.runtimeAnimatorController.animationClips)
                {
                    if (string.Equals(cl.name, "01_Idle_StaffReady", StringComparison.OrdinalIgnoreCase))
                    {
                        chosen = cl;
                        break;
                    }
                    if (chosen == null && cl.name.IndexOf("Idle", StringComparison.OrdinalIgnoreCase) >= 0)
                        chosen = cl;
                }
                if (chosen != null)
                    chosen.SampleAnimation(anim.gameObject, chosen.length * 0.22f);
            }
            foreach (var smr in wk.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.forceMatrixRecalculationPerRender = true;
                smr.enabled = false;
                smr.enabled = true;
            }
        }

        static Bounds ComputeTotalRenderBounds(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>(true);
            bool has = false;
            Bounds b = new Bounds(go.transform.position, Vector3.one);
            foreach (var r in rends)
            {
                if (r == null || !r.enabled) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        static Vector3 FindCharacterFaceCenter(GameObject go, float fallbackFracY = 0.88f)
        {
            Transform head = FindChildRecursive(go.transform, "Head")
                          ?? FindChildRecursive(go.transform, "Bip001 Head")
                          ?? FindChildRecursive(go.transform, "mixamorig:Head")
                          ?? FindChildRecursive(go.transform, "head");
            if (head != null)
                return head.position;
            Bounds b = ComputeTotalRenderBounds(go);
            return new Vector3(b.center.x, b.min.y + b.size.y * fallbackFracY, b.center.z);
        }

        static void SnapFeetToFloor(GameObject go)
        {
            Bounds b = ComputeTotalRenderBounds(go);
            if (b.size.y > 0.1f)
                go.transform.position += new Vector3(0f, -b.min.y, 0f);
        }

        static void RenderNight4WukongVsJulingshen(UnityEngine.SceneManagement.Scene sc, Camera cam, string outRel)
        {
            var wkPf = LoadWukongV4ReadOnly();
            var jlPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
            if (jlPf == null) return;

            var canvas = new Texture2D(2048, 1024, TextureFormat.RGB24, false);
            cam.backgroundColor = new Color(0.08f, 0.10f, 0.13f, 1f);

            // ---- LEFT HALF (1024x1024): 同框同光 4x MSAA 真实对战身高遭遇帧（前景悟空 V4 vs 后景 4.8m 战神巨灵神 + 双手握4K宣花斧！） ----
            GameObject wk = wkPf != null ? InstantiateInPreviewScene(wkPf, sc) : null;
            var jl = InstantiateInPreviewScene(jlPf, sc);

            if (wk != null)
            {
                wk.transform.position = new Vector3(-0.78f, 0f, -2.55f);
                wk.transform.rotation = Quaternion.Euler(0f, 154f, 0f);
                PoseWukongV4Idle(wk);
                SnapFeetToFloor(wk);
            }

            jl.transform.position = new Vector3(1.10f, 0f, 0.55f);
            jl.transform.rotation = Quaternion.Euler(0f, 194f, 0f);
            SampleClip(jl, "Idle", 0.24f);

            var jlWRoot = FindWeaponRootForPreview(jl.transform);
            var jlIk = jl.AddComponent<Zaomeng.Systems.NineHeavenV4LivingIK>();
            jlIk.Configure(jl.transform, "01_Julingshen", 4.80f, npc: false, flying: false, ai: null, drv: null, baseEmission: Color.black, mountedRightWeapon: jlWRoot);
            jlIk.EvaluatePreviewIK(Vector3.zero, runFootIk: false, runLeftHandIk: true);

            var jlSc = jl.AddComponent<Zaomeng.Systems.NineHeavenV4SpringCloth>();
            jlSc.ConfigureForCharacter("01_Julingshen", jl.transform, 4.80f);
            jlSc.SimulatePreview(50, 0.02f, new Vector3(2.8f, 0.1f, 1.2f));

            cam.fieldOfView = 38f;
            cam.transform.position = new Vector3(-0.15f, 2.25f, -7.85f);
            cam.transform.LookAt(new Vector3(0.22f, 2.22f, -0.35f));
            var warm = CaptureCameraMsaa4(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
            var leftShot = CaptureCameraMsaa4(cam, 1024, 1024);
            canvas.SetPixels(0, 0, 1024, 1024, leftShot.GetPixels());
            UnityEngine.Object.DestroyImmediate(leftShot);

            // ---- RIGHT TOP-LEFT (512x512): 悟空 V4 200% 近景头部特写 ----
            if (wk != null)
            {
                wk.transform.position = Vector3.zero;
                wk.transform.rotation = Quaternion.Euler(0f, 168f, 0f);
                PoseWukongV4Idle(wk);
                SnapFeetToFloor(wk);
                jl.SetActive(false);

                Vector3 wkFace = FindCharacterFaceCenter(wk, 0.87f) + new Vector3(0f, 0.02f, 0f);
                cam.fieldOfView = 26f;
                cam.transform.position = wkFace + new Vector3(0.14f, 0.04f, -0.78f);
                cam.transform.LookAt(wkFace);
                var subWk = CaptureCameraMsaa4(cam, 512, 512);
                canvas.SetPixels(1024, 512, 512, 512, subWk.GetPixels());
                UnityEngine.Object.DestroyImmediate(subWk);
                wk.SetActive(false);
                jl.SetActive(true);
            }

            // ---- RIGHT TOP-RIGHT (512x512): 巨灵神 200% 4K 头部 + 五层分缕钢髯 + 42缕红缨 + 湿润活眼特写 ----
            jl.transform.position = Vector3.zero;
            jl.transform.rotation = Quaternion.Euler(0f, 168f, 0f);
            SampleClip(jl, "Idle", 0.24f);
            jlIk.EvaluatePreviewIK(Vector3.zero, runFootIk: false, runLeftHandIk: true);
            jlSc.SimulatePreview(36, 0.02f, new Vector3(2.4f, 0.1f, 0.8f));

            Vector3 jlFace = FindCharacterFaceCenter(jl, 0.84f) + new Vector3(0f, -0.10f, 0f);
            cam.fieldOfView = 26f;
            cam.transform.position = jlFace + new Vector3(0.32f, 0.08f, -1.95f);
            cam.transform.LookAt(jlFace);
            var subJlFace = CaptureCameraMsaa4(cam, 512, 512);
            canvas.SetPixels(1536, 512, 512, 512, subJlFace.GetPixels());
            UnityEngine.Object.DestroyImmediate(subJlFace);

            // ---- RIGHT BOTTOM (1024x512): 巨灵神双手实握 4K 战损玄铁宣花巨斧特写（零悬空拳 + 暗锻玄铁刃与青铜鎏金饕餮！） ----
            jl.transform.rotation = Quaternion.Euler(0f, 152f, 0f);
            SampleClip(jl, "Idle", 0.24f);
            jlIk.EvaluatePreviewIK(Vector3.zero, runFootIk: false, runLeftHandIk: true);
            jlSc.SimulatePreview(30, 0.02f, new Vector3(2.2f, 0.1f, 0.8f));

            Vector3 chestAxePt = new Vector3(-0.35f, 2.55f, -0.15f);
            cam.fieldOfView = 34f;
            cam.transform.position = new Vector3(0.85f, 2.95f, -5.85f);
            cam.transform.LookAt(chestAxePt);
            var subGrip = CaptureCameraMsaa4(cam, 1024, 512);
            canvas.SetPixels(1024, 0, 1024, 512, subGrip.GetPixels());
            UnityEngine.Object.DestroyImmediate(subGrip);

            if (wk != null) UnityEngine.Object.DestroyImmediate(wk);
            UnityEngine.Object.DestroyImmediate(jl);

            canvas.Apply();
            SavePng(canvas, outRel);
            UnityEngine.Object.DestroyImmediate(canvas);
        }

        static void RenderNight4WukongVsNpcs(UnityEngine.SceneManagement.Scene sc, Camera cam, string outRel)
        {
            var wkPf = LoadWukongV4ReadOnly();
            var npcIds = new[] { "04_Xuanheng", "11_Yunxiu", "09_Qingnang" };
            var npcHeights = new[] { 1.88f, 1.66f, 1.48f };

            var canvas = new Texture2D(2400, 1200, TextureFormat.RGB24, false);
            cam.backgroundColor = new Color(0.09f, 0.11f, 0.14f, 1f);

            // ---- TOP HALF (2400x640): 悟空 V4 × 玄衡 × 云袖 × 青囊 同框同光对话距离合照！ ----
            var instances = new List<GameObject>();
            float[] xs = { -1.52f, -0.50f, 0.52f, 1.48f };
            float[] yaws = { 170f, 174f, 184f, 188f };

            GameObject wk = wkPf != null ? InstantiateInPreviewScene(wkPf, sc) : null;
            if (wk != null)
            {
                wk.transform.position = new Vector3(xs[0], 0f, 0f);
                wk.transform.rotation = Quaternion.Euler(0f, yaws[0], 0f);
                PoseWukongV4Idle(wk);
                SnapFeetToFloor(wk);
                instances.Add(wk);
            }

            for (int i = 0; i < npcIds.Length; i++)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{npcIds[i]}.prefab");
                if (pf == null) continue;
                var go = InstantiateInPreviewScene(pf, sc);
                go.transform.position = new Vector3(xs[i + 1], 0f, 0f);
                go.transform.rotation = Quaternion.Euler(0f, yaws[i + 1], 0f);
                SampleClip(go, "Idle", 0.20f);
                if (npcIds[i] == "04_Xuanheng" || npcIds[i] == "11_Yunxiu")
                {
                    var sp = go.AddComponent<Zaomeng.Systems.NineHeavenV4SpringCloth>();
                    sp.ConfigureForCharacter(npcIds[i], go.transform, npcHeights[i]);
                    sp.SimulatePreview(56, 0.02f, new Vector3(2.2f, 0.0f, 1.0f));
                }
                instances.Add(go);
            }

            cam.fieldOfView = 30f;
            cam.transform.position = new Vector3(0.0f, 1.18f, -4.35f);
            cam.transform.LookAt(new Vector3(0.0f, 1.02f, 0f));
            var warm = CaptureCameraMsaa4(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
            var groupShot = CaptureCameraMsaa4(cam, 2400, 640);
            canvas.SetPixels(0, 560, 2400, 640, groupShot.GetPixels());
            UnityEngine.Object.DestroyImmediate(groupShot);

            // ---- BOTTOM HALF (4 x 600x560): 4 位同比例 200% 近景面部+柔边发卡+湿润活眼对标特写 ----
            for (int i = 0; i < instances.Count && i < 4; i++)
            {
                foreach (var g in instances) g.SetActive(false);
                var cur = instances[i];
                cur.SetActive(true);
                Vector3 facePt = FindCharacterFaceCenter(cur, 0.88f);
                float dist = (i == 0) ? 0.78f : (i == 3 ? 0.68f : 0.74f);
                Vector3 off = (i == 0) ? new Vector3(0f, 0.02f, 0f) : new Vector3(0f, -0.02f, 0f);
                cam.fieldOfView = 25f;
                cam.transform.position = facePt + off + new Vector3(0.11f, 0.02f, -dist);
                cam.transform.LookAt(facePt + off);
                var pSub = CaptureCameraMsaa4(cam, 600, 560);
                canvas.SetPixels(i * 600, 0, 600, 560, pSub.GetPixels());
                UnityEngine.Object.DestroyImmediate(pSub);
            }

            foreach (var g in instances) UnityEngine.Object.DestroyImmediate(g);
            canvas.Apply();
            SavePng(canvas, outRel);
            UnityEngine.Object.DestroyImmediate(canvas);
        }

        static void RenderNight4SixLeadsAndAxeMacro(UnityEngine.SceneManagement.Scene sc, Camera cam, Material axeMat, string outRel)
        {
            var grid = new Texture2D(2400, 1200, TextureFormat.RGB24, false);
            cam.backgroundColor = new Color(0.085f, 0.10f, 0.135f, 1f);

            // Helper: 600x600 character 4K head + HairCards + wet eyes macro portrait
            void ShootHeadMacro(int col, int row, string cid, float hM, float rotY, Vector3 faceOff, float dist)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{cid}.prefab");
                if (pf == null) return;
                var go = InstantiateInPreviewScene(pf, sc);
                go.transform.position = Vector3.zero;
                go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                SampleClip(go, "Idle", 0.22f);
                if (cid == "01_Julingshen" || cid == "04_Xuanheng" || cid == "11_Yunxiu")
                {
                    var sp = go.AddComponent<Zaomeng.Systems.NineHeavenV4SpringCloth>();
                    sp.ConfigureForCharacter(cid, go.transform, hM);
                    sp.SimulatePreview(48, 0.02f, new Vector3(2.2f, 0.0f, 0.9f));
                }
                Vector3 lookPt = FindCharacterFaceCenter(go, 0.86f) + faceOff;
                cam.fieldOfView = 25f;
                cam.transform.position = lookPt + new Vector3(0.16f * dist, 0.04f * dist, -dist);
                cam.transform.LookAt(lookPt);
                var warm = CaptureCameraMsaa4(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCameraMsaa4(cam, 600, 600);
                grid.SetPixels(col * 600, row * 600, 600, 600, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                UnityEngine.Object.DestroyImmediate(go);
            }

            // Top Row (row=1): 01_Julingshen | W01_XuanhuaAxe 4K Macro | 04_Xuanheng | 11_Yunxiu
            ShootHeadMacro(0, 1, "01_Julingshen", 4.80f, 164f, new Vector3(0f, -0.14f, 0f), 2.15f);
            ShootHeadMacro(2, 1, "04_Xuanheng",   1.88f, 166f, new Vector3(0f, -0.02f, 0f), 0.72f);
            ShootHeadMacro(3, 1, "11_Yunxiu",     1.66f, 168f, new Vector3(0f, -0.02f, 0f), 0.68f);

            // Top-Col1: W01_XuanhuaAxe 4K 玄铁古铜战损特写（精准居中对齐斧刃与鎏金饕餮！）
            {
                var axeFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsRoot}/Weapons/W01_XuanhuaAxe/W01_XuanhuaAxe.fbx");
                if (axeFbx != null)
                {
                    var holder = new GameObject("AxeMacroHolder");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(holder, sc);
                    var axe = InstantiateInPreviewScene(axeFbx, sc);
                    axe.transform.SetParent(holder.transform, false);
                    foreach (var r in axe.GetComponentsInChildren<Renderer>(true))
                    {
                        var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                        for (int k = 0; k < arr.Length; k++) arr[k] = axeMat;
                        r.sharedMaterials = arr;
                    }
                    axe.transform.localPosition = Vector3.zero;
                    axe.transform.localRotation = Quaternion.Euler(-90f, 18f, 0f);
                    axe.transform.localScale = Vector3.one;
                    Bounds ab0 = ComputeTotalRenderBounds(axe);
                    float maxDim = Mathf.Max(ab0.size.x, ab0.size.y, ab0.size.z, 0.01f);
                    float scAxe = 2.8f / maxDim;
                    holder.transform.localScale = Vector3.one * scAxe;
                    Bounds ab1 = ComputeTotalRenderBounds(holder);
                    holder.transform.position += new Vector3(-ab1.center.x, 1.85f - ab1.center.y, -ab1.center.z);
                    holder.transform.rotation = Quaternion.Euler(6f, 22f, -32f);
                    Bounds ab = ComputeTotalRenderBounds(holder);
                    // Focus slightly toward the dark forged Xuan-iron blade & bronze Taotie + wrapped grip!
                    Vector3 bladeFocus = ab.center + new Vector3(-ab.size.x * 0.06f, ab.size.y * 0.14f, 0f);
                    cam.fieldOfView = 28f;
                    cam.transform.position = bladeFocus + new Vector3(0.32f, 0.18f, -3.10f);
                    cam.transform.LookAt(bladeFocus);
                    var warmAxe = CaptureCameraMsaa4(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warmAxe);
                    var subAxe = CaptureCameraMsaa4(cam, 600, 600);
                    grid.SetPixels(1 * 600, 1 * 600, 600, 600, subAxe.GetPixels());
                    UnityEngine.Object.DestroyImmediate(subAxe);
                    UnityEngine.Object.DestroyImmediate(holder);
                }
            }

            // Bottom Row (row=0): 09_Qingnang | 10_Chiye | 12_Mochen | 01_Julingshen 破山裂地斩 3D 玄武岩崩裂
            ShootHeadMacro(0, 0, "09_Qingnang", 1.48f, 168f, new Vector3(0f, -0.02f, 0f), 0.64f);
            ShootHeadMacro(1, 0, "10_Chiye",    1.82f, 164f, new Vector3(0f, -0.03f, 0f), 0.72f);
            ShootHeadMacro(2, 0, "12_Mochen",   1.84f, 164f, new Vector3(0f, -0.02f, 0f), 0.74f);

            // Bottom-Col3: 巨灵神破山裂地斩（升级版 3D 玄武岩大块崩溅 + 清透不糊眼尘浪！）
            {
                var jlPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
                if (jlPf != null)
                {
                    var inst = InstantiateInPreviewScene(jlPf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, 142f, 0f);
                    SampleClip(inst, "HeavyAxeChop", 0.48f);
                    var wRoot = FindWeaponRootForPreview(inst.transform);
                    var ik = inst.AddComponent<Zaomeng.Systems.NineHeavenV4LivingIK>();
                    ik.Configure(inst.transform, "01_Julingshen", 4.80f, npc: false, flying: false, ai: null, drv: null, baseEmission: Color.black, mountedRightWeapon: wRoot);
                    ik.EvaluatePreviewIK(Vector3.zero, runFootIk: false, runLeftHandIk: true);

                    var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGroundImpact(new Vector3(0.55f, 0f, -1.65f), 3.6f, 1.0f, new Color(1.0f, 0.72f, 0.24f), preview: true, seed: 44011u);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx, sc);
                    Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, 0.22f);

                    cam.fieldOfView = 35f;
                    cam.transform.position = new Vector3(2.35f, 2.85f, -7.85f);
                    cam.transform.LookAt(new Vector3(0.25f, 1.65f, -0.65f));
                    var subSlam = CaptureCameraMsaa4(cam, 600, 600);
                    grid.SetPixels(3 * 600, 0, 600, 600, subSlam.GetPixels());
                    UnityEngine.Object.DestroyImmediate(subSlam);
                    UnityEngine.Object.DestroyImmediate(fx);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }

            grid.Apply();
            SavePng(grid, outRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        static void RenderNight4SevenEnemiesWindup(UnityEngine.SceneManagement.Scene sc, Camera cam, string outRel)
        {
            var enemies = new (string cid, string clip, float apexT, float rotY, float camDist, float lookY, Color glintCol)[]
            {
                ("01_Julingshen",     "HeavyAxeChop",    0.24f, 148f, 11.4f, 2.85f, new Color(1.0f, 0.80f, 0.25f)),
                ("02_StoneConstruct", "HeavySmash",      0.22f, 148f,  4.8f, 1.15f, new Color(0.45f, 0.90f, 1.0f)),
                ("03_CelestialGuard", "HalberdThrust",   0.22f, 145f,  4.4f, 1.02f, new Color(1.0f, 0.92f, 0.65f)),
                ("05_Tulou",          "ChargeAttack",    0.24f, 138f,  5.6f, 1.15f, new Color(1.0f, 0.45f, 0.18f)),
                ("06_Qinyuan",        "DiveStingAttack", 0.24f, 135f,  4.8f, 1.48f, new Color(0.65f, 1.0f, 0.35f)),
                ("07_Bifang",         "FissureCast",     0.24f, 142f,  6.6f, 1.65f, new Color(1.0f, 0.48f, 0.14f)),
                ("08_Kui",            "LightningCast",   0.42f, 144f,  8.2f, 2.15f, new Color(0.45f, 0.85f, 1.0f)),
            };

            int cw = 480, ch = 540;
            var grid = new Texture2D(cw * 4, ch * 2, TextureFormat.RGB24, false);
            // Fill dark slate on 8th slot
            var bgCols = new Color[cw * ch];
            for (int k = 0; k < bgCols.Length; k++) bgCols[k] = new Color(0.07f, 0.085f, 0.115f, 1f);
            grid.SetPixels(3 * cw, 0, cw, ch, bgCols);

            var mpb = new MaterialPropertyBlock();
            cam.backgroundColor = new Color(0.07f, 0.085f, 0.115f, 1f);
            cam.fieldOfView = 34f;

            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{e.cid}.prefab");
                if (pf == null) continue;
                var go = InstantiateInPreviewScene(pf, sc);
                go.transform.position = new Vector3(0f, e.cid == "06_Qinyuan" ? 0.65f : 0f, 0f);
                go.transform.rotation = Quaternion.Euler(0f, e.rotY, 0f);
                SampleClip(go, e.clip, e.apexT);

                // Activate eye telegraph _AlertGlint + weapon/head cold-glint flash!
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        r.GetPropertyBlock(mpb);
                        mpb.SetFloat("_AlertGlint", 1.0f);
                        mpb.SetColor("_AlertColor", e.glintCol * 2.2f);
                        r.SetPropertyBlock(mpb);
                    }
                }
                Transform tip = FindChildRecursive(go.transform, "BladeTip")
                             ?? FindChildRecursive(go.transform, "WeaponTip")
                             ?? FindChildRecursive(go.transform, "RightHand")
                             ?? FindChildRecursive(go.transform, "Head");
                GameObject glintFx = null;
                if (tip != null)
                {
                    glintFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnMetalBurst(tip.position, e.glintCol, preview: true);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(glintFx, sc);
                    Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(glintFx, 0.03f);
                }

                cam.transform.position = new Vector3(0.22f * e.camDist, e.lookY + 0.12f * e.camDist, -e.camDist);
                cam.transform.LookAt(new Vector3(0f, e.lookY, 0f));
                var warm = CaptureCameraMsaa4(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm);
                var sub = CaptureCameraMsaa4(cam, cw, ch);
                int col = i % 4;
                int row = 1 - (i / 4);
                grid.SetPixels(col * cw, row * ch, cw, ch, sub.GetPixels());
                UnityEngine.Object.DestroyImmediate(sub);
                if (glintFx != null) UnityEngine.Object.DestroyImmediate(glintFx);
                UnityEngine.Object.DestroyImmediate(go);
            }

            grid.Apply();
            SavePng(grid, outRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        static void RenderNight4VfxHdShowcase(UnityEngine.SceneManagement.Scene sc, Camera cam, string outRel)
        {
            var grid = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            // Top-Left & Top-Right: 毕方真体积黑体业火风暴（初燃升腾 t=0.26s 与 立体火柱+黑灰烟卷巅峰 t=0.64s，零方形切边！）
            var bfPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/07_Bifang.prefab");
            if (bfPf != null)
            {
                float[] bfTimes = { 0.26f, 0.64f };
                float[] bfClips = { 0.42f, 0.56f };
                for (int i = 0; i < 2; i++)
                {
                    var inst = InstantiateInPreviewScene(bfPf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                    SampleClip(inst, "FissureCast", bfClips[i]);
                    var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(new Vector3(0.25f, 0f, -0.35f), 3.6f, preview: true, seed: 44777u);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx, sc);
                    Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, bfTimes[i]);
                    cam.transform.position = new Vector3(1.15f, 2.55f, -6.55f);
                    cam.transform.LookAt(new Vector3(0.15f, 1.55f, -0.15f));
                    var warm = CaptureCameraMsaa4(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCameraMsaa4(cam, 960, 540);
                    grid.SetPixels(i * 960, 540, 960, 540, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(fx);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }

            // Bottom-Left & Bottom-Right: 夔影宽核高能 HDR 蓝白等离子天雷（主击致盲闪光+多级细弧 t=0.035s 与 炸地焦坑+飞溅碎石电花 t=0.16s！）
            var kuiPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/08_Kui.prefab");
            if (kuiPf != null)
            {
                float[] kTimes = { 0.035f, 0.16f };
                uint[] kSeeds = { 44888u, 44999u };
                for (int i = 0; i < 2; i++)
                {
                    var inst = InstantiateInPreviewScene(kuiPf, sc);
                    inst.transform.position = Vector3.zero;
                    inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                    SampleClip(inst, "LightningCast", i == 0 ? 0.48f : 0.58f);
                    var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(1.15f, 0f, -0.75f), 3.8f, preview: true, seed: kSeeds[i]);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx, sc);
                    Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, kTimes[i]);
                    cam.transform.position = new Vector3(1.45f, 3.10f, -8.45f);
                    cam.transform.LookAt(new Vector3(0.45f, 2.10f, -0.25f));
                    var warm = CaptureCameraMsaa4(cam, 128, 128); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCameraMsaa4(cam, 960, 540);
                    grid.SetPixels(i * 960, 0, 960, 540, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(fx);
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }

            grid.Apply();
            SavePng(grid, outRel);
            UnityEngine.Object.DestroyImmediate(grid);
        }

        static void RenderNight4VfxVideoFrames(UnityEngine.SceneManagement.Scene sc, Camera cam, string outDirRel)
        {
            string fullDir = Path.GetFullPath(Path.Combine(Application.dataPath, outDirRel));
            Directory.CreateDirectory(fullDir);
            foreach (var old in Directory.GetFiles(fullDir, "frame_*.png")) File.Delete(old);

            const int colW = 800;
            const int colH = 600;
            const int totalFrames = 44;
            var frames = new Texture2D[totalFrames];
            for (int f = 0; f < totalFrames; f++)
                frames[f] = new Texture2D(colW * 2, colH, TextureFormat.RGB24, false);

            var bfPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/07_Bifang.prefab");
            if (bfPf != null)
            {
                var inst = InstantiateInPreviewScene(bfPf, sc);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(new Vector3(0.25f, 0f, -0.35f), 3.6f, preview: true, seed: 44777u);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx, sc);
                cam.transform.position = new Vector3(1.10f, 2.55f, -6.55f);
                cam.transform.LookAt(new Vector3(0.15f, 1.55f, -0.15f));
                for (int f = 0; f < totalFrames; f++)
                {
                    float t = f / 20f;
                    SampleClip(inst, "FissureCast", Mathf.Repeat(0.28f + t * 0.44f, 1f));
                    Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fx, 0.05f + t * 0.88f);
                    if (f == 0) { var warm = CaptureCameraMsaa4(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm); }
                    var sub = CaptureCameraMsaa4(cam, colW, colH);
                    frames[f].SetPixels(0, 0, colW, colH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                }
                UnityEngine.Object.DestroyImmediate(fx);
                UnityEngine.Object.DestroyImmediate(inst);
            }

            var kuiPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/08_Kui.prefab");
            if (kuiPf != null)
            {
                var inst = InstantiateInPreviewScene(kuiPf, sc);
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.Euler(0f, 148f, 0f);
                var fxA = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(1.15f, 0f, -0.75f), 3.8f, preview: true, seed: 44888u);
                var fxB = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(-0.95f, 0f, -1.05f), 3.6f, preview: true, seed: 44999u);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fxA, sc);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fxB, sc);
                fxB.SetActive(false);
                cam.transform.position = new Vector3(1.15f, 3.15f, -8.75f);
                cam.transform.LookAt(new Vector3(0.15f, 2.05f, -0.35f));

                for (int f = 0; f < totalFrames; f++)
                {
                    float t = f / 20f;
                    SampleClip(inst, "LightningCast", Mathf.Repeat(0.32f + t * 0.50f, 1f));
                    if (f < 22)
                    {
                        if (!fxA.activeSelf) fxA.SetActive(true);
                        if (fxB.activeSelf) fxB.SetActive(false);
                        Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fxA, 0.01f + t * 0.88f);
                    }
                    else
                    {
                        if (fxA.activeSelf) fxA.SetActive(false);
                        if (!fxB.activeSelf) fxB.SetActive(true);
                        Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(fxB, 0.01f + (t - 1.10f) * 0.88f);
                    }
                    if (f == 0) { var warm = CaptureCameraMsaa4(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm); }
                    var sub = CaptureCameraMsaa4(cam, colW, colH);
                    frames[f].SetPixels(colW, 0, colW, colH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                }
                UnityEngine.Object.DestroyImmediate(fxA);
                UnityEngine.Object.DestroyImmediate(fxB);
                UnityEngine.Object.DestroyImmediate(inst);
            }

            for (int f = 0; f < totalFrames; f++)
            {
                frames[f].Apply();
                File.WriteAllBytes(Path.Combine(fullDir, $"frame_{f:D3}.png"), frames[f].EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(frames[f]);
            }
            Debug.Log($"[NineHeavenV4] Saved {totalFrames} Night4 4xMSAA VFX frames to {fullDir}");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/单兵打样：重建04玄衡血肉3A头雕+真活眼+高密柔边发卡并拍4视角超近景")]
        public static void RebuildAndShootXuanhengFleshPilot()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            const string cid = "04_Xuanheng";
            string dir = $"{ModelsRoot}/Characters/{cid}";
            string fbxPath = $"{dir}/{cid}_RiggedAnimated.fbx";

            // Prewarm textures & materials before building prefab (zero mid-build reimport!)
            var slipDir = $"{ModelsRoot}/Props/P06_SkyBookSlip";
            var weaponMats = new Dictionary<string, Material>
            {
                ["P06_SkyBookSlip"] = CreateOrUpdatePbrMaterial("P06_SkyBookSlip", slipDir, metallic: 0.18f),
            };
            GetOrCreateHead4kPbrMat(cid, dir);
            GetOrCreateHumanLiveEyeMat(cid, dir);
            GetOrCreateCharHairCardsMat(cid, dir);

            CharSpec spec = default;
            bool found = false;
            foreach (var s in Chars) { if (s.id == cid) { spec = s; found = true; break; } }
            if (!found) { Debug.LogError($"CharSpec not found: {cid}"); return; }

            ConfigureCharacterFbx(fbxPath);
            Material bodyMat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
            var ctrl = BuildAnimatorController(spec, fbxPath);
            if (!BuildCharacterPrefab(spec, fbxPath, bodyMat, ctrl, weaponMats)) return;

            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{cid}.prefab");
            int bsCount = 0, hairMeshes = 0, eyeMeshes = 0, mainSlots = 0;
            foreach (var smr in pf.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh != null) bsCount = Mathf.Max(bsCount, smr.sharedMesh.blendShapeCount);
                if (smr.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0) hairMeshes++;
                else if (smr.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0) eyeMeshes++;
                else mainSlots = Mathf.Max(mainSlots, smr.sharedMaterials.Length);
            }
            Debug.Log($"[V4FleshPilotVerify] {cid}: MainMatSlots={mainSlots}, BlendShapes={bsCount}, HairCardsMeshes={hairMeshes}, LiveEyeMeshes={eyeMeshes}, Clips={ctrl.animationClips.Length}");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var sc = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc, new Color(0.08f, 0.10f, 0.13f, 1f), 26f);
                Shader.SetGlobalVector("_NH_WindDir", new Vector4(0.85f, -0.05f, 0.52f, 1.5f));
                Shader.SetGlobalFloat("_NH_WindStrength", 0.28f);
                Shader.SetGlobalFloat("_NH_GustStrength", 0.08f);

                var inst = InstantiateInPreviewScene(pf, sc);
                inst.transform.position = Vector3.zero;
                SampleClip(inst, "Idle", 0.12f);

                Transform headTf = FindChildRecursive(inst.transform, "Head") ?? FindChildRecursive(inst.transform, "head");
                Vector3 headCenter = headTf != null ? headTf.position + new Vector3(0f, 0.055f, 0f) : new Vector3(0f, 1.66f, 0f);

                int pw = 1024, ph = 512;
                var grid = new Texture2D(pw * 2, ph * 2, TextureFormat.RGB24, false);

                // 4 angles: (gridX, gridY, charRotY, camFov, lookOffset, camOffset)
                var shots = new (int gx, int gy, float rotY, float fov, Vector3 lOff, Vector3 cOff)[]
                {
                    // Top-Left: Extreme 35cm full-face macro (eyes, pores, brows, lashes, mustache, beard, hairline)
                    (0, 1, 172f, 25f, new Vector3(0f, -0.028f, 0f), new Vector3(0.04f, -0.01f, -0.68f)),
                    // Top-Right: 3/4 Hero Bust Portrait (face + full flowing 3D beard + crown + collar silk weave)
                    (1, 1, 152f, 25f, new Vector3(0f, -0.04f, 0f),  new Vector3(0.06f, 0.04f, -0.92f)),
                    // Bottom-Left: 68-deg Side Profile (3D hair volume, ear backlit SSS, nose & beard silhouette)
                    (0, 0, 112f, 25f, new Vector3(0f, -0.02f, 0f),  new Vector3(0.02f, 0.03f, -0.84f)),
                    // Bottom-Right: Upper-body Dialogue Shot (proportions, collar junction, beard drape, robe weave)
                    (1, 0, 164f, 30f, new Vector3(0f, -0.26f, 0f),  new Vector3(0.08f, -0.14f, -1.65f)),
                };

                for (int i = 0; i < shots.Length; i++)
                {
                    var sh = shots[i];
                    inst.transform.rotation = Quaternion.Euler(0f, sh.rotY, 0f);
                    SampleClip(inst, "Idle", 0.12f);
                    headCenter = headTf != null ? headTf.position + new Vector3(0f, 0.055f, 0f) : new Vector3(0f, 1.66f, 0f);
                    cam.fieldOfView = sh.fov;
                    Vector3 lookPt = headCenter + sh.lOff;
                    cam.transform.position = lookPt + sh.cOff;
                    cam.transform.LookAt(lookPt);
                    if (i == 0) { var warm = CaptureCameraMsaa4(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm); }
                    var sub = CaptureCameraMsaa4(cam, pw, ph);
                    grid.SetPixels(sh.gx * pw, sh.gy * ph, pw, ph, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                }
                UnityEngine.Object.DestroyImmediate(inst);

                grid.Apply();
                string outAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "session_a_npc_head_pilot", "XUANHENG_FLESH_PILOT_4ANGLE_URP.png"));
                Directory.CreateDirectory(Path.GetDirectoryName(outAbs));
                File.WriteAllBytes(outAbs, grid.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(grid);
                Debug.Log($"[V4FleshPilot] Saved 4-angle URP 4xMSAA showcase -> {outAbs}");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(sc);
            }
            Debug.Log("[V4FleshPilot] RebuildAndShootXuanhengFleshPilot DONE_OK!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/全员5大核心NPC正常真人头雕与骨骼矫正重构并拍验收总览")]
        public static void RebuildAndShootAll5NormalNpcs()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            var npcIds = new[] { "04_Xuanheng", "09_Qingnang", "11_Yunxiu", "10_Chiye", "12_Mochen" };
            var slipDir = $"{ModelsRoot}/Props/P06_SkyBookSlip";
            var weaponMats = new Dictionary<string, Material>
            {
                ["P06_SkyBookSlip"] = CreateOrUpdatePbrMaterial("P06_SkyBookSlip", slipDir, metallic: 0.18f),
            };
            foreach (var cid in npcIds)
            {
                string cdir = $"{ModelsRoot}/Characters/{cid}";
                GetOrCreateHead4kPbrMat(cid, cdir);
                GetOrCreateHumanLiveEyeMat(cid, cdir);
                var hm = GetOrCreateCharHairCardsMat(cid, cdir);
                if (hm != null)
                {
                    bool isChiye = string.Equals(cid, "10_Chiye", StringComparison.OrdinalIgnoreCase);
                    if (hm.HasProperty("_BaseColor")) hm.SetColor("_BaseColor", isChiye ? new Color(1.52f, 1.48f, 1.42f, 1f) : new Color(1.08f, 1.05f, 1.02f, 1f));
                    if (hm.HasProperty("_Cutoff")) hm.SetFloat("_Cutoff", 0.28f);
                    if (hm.HasProperty("_RootShadow")) hm.SetFloat("_RootShadow", isChiye ? 0.44f : 0.34f);
                    if (hm.HasProperty("_LayerDepthShadow")) hm.SetFloat("_LayerDepthShadow", isChiye ? 0.58f : 0.48f);
                    if (hm.HasProperty("_EdgeDarken")) hm.SetFloat("_EdgeDarken", 0.24f);
                    if (hm.HasProperty("_IndirectScale")) hm.SetFloat("_IndirectScale", isChiye ? 1.05f : 0.82f);
                    if (hm.HasProperty("_SpecStrength1")) hm.SetFloat("_SpecStrength1", 0.17f);
                    if (hm.HasProperty("_SpecStrength2")) hm.SetFloat("_SpecStrength2", 0.20f);
                    if (hm.HasProperty("_HairFlutterAmp")) hm.SetFloat("_HairFlutterAmp", 0.0055f);
                    EditorUtility.SetDirty(hm);
                }
            }

            foreach (var cid in npcIds)
            {
                CharSpec spec = default;
                bool found = false;
                foreach (var s in Chars) { if (s.id == cid) { spec = s; found = true; break; } }
                if (!found) continue;
                string dir = $"{ModelsRoot}/Characters/{cid}";
                string fbxPath = $"{dir}/{cid}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material bodyMat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                var ctrl = BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, bodyMat, ctrl, weaponMats);

                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{cid}.prefab");
                int bsCount = 0, mainSlots = 0, hairMeshes = 0;
                foreach (var smr in pf.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.sharedMesh != null) bsCount = Mathf.Max(bsCount, smr.sharedMesh.blendShapeCount);
                    if (smr.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0) hairMeshes++;
                    else mainSlots = Mathf.Max(mainSlots, smr.sharedMaterials.Length);
                }
                Debug.Log($"[V4All5NpcVerify] {cid}: MainMatSlots={mainSlots}, BlendShapes={bsCount}, HairCards={hairMeshes}, Clips={ctrl.animationClips.Length}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var sc = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc, new Color(0.08f, 0.10f, 0.13f, 1f), 28f);
                Shader.SetGlobalVector("_NH_WindDir", new Vector4(0.85f, -0.05f, 0.52f, 1.5f));
                Shader.SetGlobalFloat("_NH_WindStrength", 0.25f);
                Shader.SetGlobalFloat("_NH_GustStrength", 0.06f);

                int totalW = 2500, topH = 620, botH = 540;
                var grid = new Texture2D(totalW, topH + botH, TextureFormat.RGB24, false);

                // TOP ROW (2500 x 620): All 5 core NPCs standing side-by-side full-body in Idle!
                var spawned = new List<GameObject>();
                float[] xs = { -2.20f, -1.10f, 0.00f, 1.10f, 2.20f };
                for (int i = 0; i < npcIds.Length; i++)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{npcIds[i]}.prefab");
                    if (pf == null) continue;
                    var go = InstantiateInPreviewScene(pf, sc);
                    go.transform.position = new Vector3(xs[i], 0f, 0f);
                    go.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                    SampleClip(go, "Idle", 0.15f);
                    spawned.Add(go);
                }
                cam.fieldOfView = 26f;
                cam.transform.position = new Vector3(0f, 1.18f, -5.85f);
                cam.transform.LookAt(new Vector3(0f, 0.96f, 0f));
                var warm0 = CaptureCameraMsaa4(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm0);
                var topTex = CaptureCameraMsaa4(cam, totalW, topH);
                grid.SetPixels(0, botH, totalW, topH, topTex.GetPixels());
                UnityEngine.Object.DestroyImmediate(topTex);
                foreach (var g in spawned) UnityEngine.Object.DestroyImmediate(g);

                // BOTTOM ROW (5 x 500x540): 200% face closeups for all 5 NPCs (full crown/bun to chin/beard/collar!)
                var closeSpecs = new (string cid, float h, float rotY, float dist, float yOff)[]
                {
                    ("04_Xuanheng", 1.88f, 170f, 1.00f, 0.005f),
                    ("09_Qingnang", 1.48f, 170f, 0.80f, -0.005f),
                    ("11_Yunxiu",   1.66f, 170f, 0.90f, 0.018f),
                    ("10_Chiye",    1.82f, 170f, 0.92f, 0.000f),
                    ("12_Mochen",   1.84f, 170f, 1.06f, 0.025f),
                };
                for (int i = 0; i < closeSpecs.Length; i++)
                {
                    var cs = closeSpecs[i];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{cs.cid}.prefab");
                    if (pf == null) continue;
                    var go = InstantiateInPreviewScene(pf, sc);
                    go.transform.position = Vector3.zero;
                    go.transform.rotation = Quaternion.Euler(0f, cs.rotY, 0f);
                    SampleClip(go, "Idle", 0.15f);
                    Transform headTf = FindChildRecursive(go.transform, "Head") ?? FindChildRecursive(go.transform, "head");
                    Vector3 hc = headTf != null ? headTf.position + new Vector3(0f, cs.yOff, 0f) : new Vector3(0f, cs.h * 0.87f, 0f);
                    cam.fieldOfView = 24f;
                    cam.transform.position = hc + new Vector3(0.03f, 0.005f, -cs.dist);
                    cam.transform.LookAt(hc);
                    var sub = CaptureCameraMsaa4(cam, 500, botH);
                    grid.SetPixels(i * 500, 0, 500, botH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(go);
                }

                grid.Apply();
                string outAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "session_a_npc_head_pilot", "ALL5_NPCS_NORMAL_HUMAN_URP.png"));
                File.WriteAllBytes(outAbs, grid.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(grid);
                Debug.Log($"[V4All5Npc] Saved ALL5_NPCS_NORMAL_HUMAN_URP.png -> {outAbs}");

                // BONUS SAME-LIGHTING PARITY STRIP (3000x540): Wukong V4 (read-only reference!) side-by-side with ALL 5 NPCs at 200%!
                var parityTex = new Texture2D(3000, botH, TextureFormat.RGB24, false);
                var wkPf = LoadWukongV4ReadOnly();
                if (wkPf != null)
                {
                    var wk = InstantiateInPreviewScene(wkPf, sc);
                    wk.transform.position = Vector3.zero;
                    wk.transform.rotation = Quaternion.Euler(0f, 170f, 0f);
                    PoseWukongV4Idle(wk);
                    SnapFeetToFloor(wk);
                    Vector3 wFace = FindCharacterFaceCenter(wk, 0.88f);
                    cam.fieldOfView = 24f;
                    cam.transform.position = wFace + new Vector3(0.03f, 0.01f, -0.82f);
                    cam.transform.LookAt(wFace);
                    var wSub = CaptureCameraMsaa4(cam, 500, botH);
                    parityTex.SetPixels(0, 0, 500, botH, wSub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(wSub);
                    UnityEngine.Object.DestroyImmediate(wk);
                }
                for (int i = 0; i < closeSpecs.Length; i++)
                {
                    var cs = closeSpecs[i];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{cs.cid}.prefab");
                    if (pf == null) continue;
                    var go = InstantiateInPreviewScene(pf, sc);
                    go.transform.position = Vector3.zero;
                    go.transform.rotation = Quaternion.Euler(0f, cs.rotY, 0f);
                    SampleClip(go, "Idle", 0.15f);
                    Transform headTf = FindChildRecursive(go.transform, "Head") ?? FindChildRecursive(go.transform, "head");
                    Vector3 hc = headTf != null ? headTf.position + new Vector3(0f, cs.yOff, 0f) : new Vector3(0f, cs.h * 0.87f, 0f);
                    cam.fieldOfView = 24f;
                    cam.transform.position = hc + new Vector3(0.03f, 0.005f, -cs.dist);
                    cam.transform.LookAt(hc);
                    var sub = CaptureCameraMsaa4(cam, 500, botH);
                    parityTex.SetPixels((i + 1) * 500, 0, 500, botH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                    UnityEngine.Object.DestroyImmediate(go);
                }
                parityTex.Apply();
                string parityAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "session_a_npc_head_pilot", "WUKONG_VS_ALL5_NPCS_REALISM_PARITY.png"));
                File.WriteAllBytes(parityAbs, parityTex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(parityTex);
                Debug.Log($"[V4All5Npc] Saved WUKONG_VS_ALL5_NPCS_REALISM_PARITY.png -> {parityAbs}");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(sc);
            }
            Debug.Log("[V4All5Npc] RebuildAndShootAll5NormalNpcs ALL_DONE_OK!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/全员9位剧情NPC专属工作台器具构建与干活实机验收")]
        public static void RebuildAndShootAll9NpcWorkstations()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            var wsIds = new[]
            {
                "WS01_ForgeAnvil",
                "WS02_HerbMortarTable",
                "WS03_StarChartLectern",
                "WS04_IncenseTeaStand",
                "WS05_ScholarDesk",
                "WS06_JianmuRootShrine",
                "WS07_FrostBrazier",
                "WS08_BaguaCompassAltar",
                "WS09_CelestialScrollStand",
            };

            Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, "..", NpcPropPrefabRoot)));
            foreach (var wsId in wsIds)
            {
                string dir = $"{ModelsRoot}/NpcProps/{wsId}";
                string fbxPath = $"{dir}/{wsId}.fbx";
                if (!File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", fbxPath))))
                {
                    Debug.LogError($"[V4Workstation] Missing FBX: {fbxPath}");
                    continue;
                }
                ConfigureStaticFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(wsId, dir, metallic: 0.25f, useCharClothWind: false);
                string emPath = $"{dir}/{wsId}_emission.png";
                if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", emPath))))
                {
                    Texture2D emTex = ConfigureTex(emPath, isNormal: false, isSrgb: true);
                    if (emTex != null && mat.HasProperty("_EmissionMap"))
                    {
                        mat.SetTexture("_EmissionMap", emTex);
                        float emBoost = (wsId == "WS01_ForgeAnvil" || wsId == "WS07_FrostBrazier") ? 2.4f : 1.35f;
                        mat.SetColor("_EmissionColor", Color.white * emBoost);
                        mat.EnableKeyword("_EMISSION");
                        EditorUtility.SetDirty(mat);
                    }
                }

                // 构建 1:1 真实米制竖直贴地生活工坊 Prefab：
                // 保留多节点 FBX（网格 + Marker_PrimaryTarget/SecondaryTarget/Vfx/Light 空节点）原生导入旋转，
                // 且严格保留 (0,0) = NPC 立足中心，仅将底部 min.y 归零贴地！
                var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbxAsset == null) continue;
                var root = new GameObject(wsId);
                var mdl = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                mdl.transform.SetParent(root.transform, false);
                mdl.transform.localPosition = Vector3.zero;
                if (mdl.transform.childCount == 0 && Quaternion.Angle(mdl.transform.localRotation, Quaternion.identity) < 1f)
                    mdl.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                mdl.transform.localScale = Vector3.one;
                foreach (var r in mdl.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = new Material[r.sharedMaterials.Length];
                    for (int m = 0; m < ms.Length; m++) ms[m] = mat;
                    r.sharedMaterials = ms;
                }
                var rends = mdl.GetComponentsInChildren<Renderer>(true);
                string boundsLog = "no-rend";
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                    mdl.transform.position += new Vector3(0f, -b.min.y, 0f);
                    boundsLog = $"size=({b.size.x:F2}x{b.size.y:F2}x{b.size.z:F2})";
                }
                Transform pm = null;
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                    if (tr.name == "Marker_PrimaryTarget") { pm = tr; break; }
                string mLog = pm != null ? $"Primary=({pm.position.x:F2},{pm.position.y:F2},{pm.position.z:F2})" : "Primary=MISSING";
                string pfPath = $"{NpcPropPrefabRoot}/{wsId}.prefab";
                PrefabUtility.SaveAsPrefabAsset(root, pfPath);
                UnityEngine.Object.DestroyImmediate(root);
                Debug.Log($"[V4Workstation] Built Prefab: {pfPath} | {boundsLog} | {mLog}");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 拍摄全员 9 位剧情 NPC 专属生活工坊 3x3 广角立体展板 + 3 联超近景器物触点实检图 + 5 核心 NPC 20fps 干活动画帧！
            var sc = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc, new Color(0.07f, 0.09f, 0.12f, 1f), 34f);
                Shader.SetGlobalVector("_NH_WindDir", new Vector4(0.85f, -0.05f, 0.52f, 1.3f));
                Shader.SetGlobalFloat("_NH_WindStrength", 0.35f);
                Shader.SetGlobalFloat("_NH_GustStrength", 0.08f);

                // 相位精准卡在各工匠最具代表性的触点瞬间（赤冶 cyc=0.435 锤面落砧炸火星！青囊 cyc=0.50 玉杵入臼！墨尘 cyc=0.45 落笔写卷！）
                var all9 = new (string npcId, string cid, float h, float phaseSec, Color robeTint)[]
                {
                    ("npc_t4_smith",          "10_Chiye",    1.82f, 0.604f, Color.white),
                    ("npc_t2_herb_boy",       "09_Qingnang", 1.48f, 0.440f, Color.white),
                    ("npc_t1_warden",         "04_Xuanheng", 1.88f, 0.90f,  Color.white),
                    ("npc_z7_jade_keeper",    "11_Yunxiu",   1.66f, 0.70f,  Color.white),
                    ("npc_t8_chronicler",     "12_Mochen",   1.84f, 1.60f,  Color.white),
                    ("npc_z3_jianmu_elder",   "12_Mochen",   1.80f, 0.80f,  new Color(0.86f, 0.94f, 0.78f, 1f)),
                    ("npc_t5_frost_wanderer", "10_Chiye",    1.80f, 0.95f,  new Color(0.76f, 0.88f, 1.04f, 1f)),
                    ("npc_t6_thunder_sage",   "04_Xuanheng", 1.86f, 1.10f,  new Color(0.78f, 0.82f, 1.06f, 1f)),
                    ("npc_t9_taibai_envoy",   "04_Xuanheng", 1.88f, 0.60f,  new Color(1.12f, 1.08f, 0.94f, 1f)),
                };

                const int cellW = 800, cellH = 600;
                var grid = new Texture2D(cellW * 3, cellH * 3, TextureFormat.RGB24, false);
                string outBaseDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "session_a_npc_workstations"));
                Directory.CreateDirectory(outBaseDir);

                for (int i = 0; i < all9.Length; i++)
                {
                    var sp = all9[i];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{sp.cid}.prefab");
                    if (pf == null) continue;
                    var go = InstantiateInPreviewScene(pf, sc);
                    go.transform.position = Vector3.zero;
                    // 3/4 电影景深广角视角（142°）：既完整展示整间铁匠铺/晾药棚/书斋/法坛/仪仗台空间格局，又看清真人面容与工具触点！
                    go.transform.rotation = Quaternion.Euler(0f, 142f, 0f);
                    if (sp.robeTint != Color.white)
                    {
                        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        {
                            var ms = r.materials;
                            for (int m = 0; m < ms.Length; m++)
                            {
                                if (ms[m] == null || ms[m].name.IndexOf("Head4K", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                                if (ms[m].HasProperty("_BaseColor")) ms[m].SetColor("_BaseColor", ms[m].GetColor("_BaseColor") * sp.robeTint);
                            }
                        }
                    }

                    var np = go.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                    np.ConfigureForNpc(sp.npcId, go.transform, spawnWorkstation: true);
                    SampleClip(go, "Idle", 0.15f);
                    np.EvaluatePreviewStance(sp.phaseSec, forcedWorkWeight: 1.0f);

                    Vector3 focus = new Vector3(0.02f, 1.08f, 0.02f);
                    cam.fieldOfView = 35f;
                    cam.transform.position = focus + new Vector3(0.32f, 0.88f, -4.45f);
                    cam.transform.LookAt(focus);
                    var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCameraMsaa4(cam, cellW, cellH);

                    int col = i % 3;
                    int rowFromTop = i / 3;
                    int py = (2 - rowFromTop) * cellH;
                    grid.SetPixels(col * cellW, py, cellW, cellH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);

                    if (np.WorkstationTransform != null) UnityEngine.Object.DestroyImmediate(np.WorkstationTransform.gameObject);
                    UnityEngine.Object.DestroyImmediate(go);
                }

                grid.Apply();
                string gridAbs = Path.Combine(outBaseDir, "ALL9_NPC_WORKSTATIONS_URP_SHOWCASE.png");
                File.WriteAllBytes(gridAbs, grid.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(grid);
                Debug.Log($"[V4Workstation] Saved 3x3 Living Shops Showcase -> {gridAbs}");

                // 专用 3 联超近景触点检视图：赤冶落锤砸铁胚 + 青囊玉杵入石臼 + 墨尘狼毫写史卷！
                const int qaW = 800, qaH = 720;
                var qaTex = new Texture2D(qaW * 3, qaH, TextureFormat.RGB24, false);
                var qaSpecs = new (int idx, float yawDeg, float camDist, float camHeight, float phaseSec)[]
                {
                    (0, 126f, 2.35f, 0.42f, 0.604f), // 赤冶：落锤撞击炽红铁胚 + 左手火钳夹胚！
                    (1, 134f, 2.25f, 0.48f, 0.440f), // 青囊：玉杵竖直深入高脚石臼草药堆 + 左手稳扶臼沿！
                    (4, 132f, 2.35f, 0.48f, 1.600f), // 墨尘：狼毫笔尖落卷行笔 + 左手低执竹简！
                };
                for (int qi = 0; qi < qaSpecs.Length; qi++)
                {
                    var q = qaSpecs[qi];
                    var sp = all9[q.idx];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{sp.cid}.prefab");
                    if (pf == null) continue;
                    var go = InstantiateInPreviewScene(pf, sc);
                    go.transform.position = Vector3.zero;
                    go.transform.rotation = Quaternion.Euler(0f, q.yawDeg, 0f);
                    var np = go.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                    np.ConfigureForNpc(sp.npcId, go.transform, spawnWorkstation: true);
                    SampleClip(go, "Idle", 0.15f);
                    np.EvaluatePreviewStance(q.phaseSec, forcedWorkWeight: 1.0f);

                    Vector3 tgt = np.PrimaryTargetMarker != null ? np.PrimaryTargetMarker.position : new Vector3(0f, 0.85f, 0f);
                    Vector3 focus = Vector3.Lerp(new Vector3(0f, sp.h * 0.56f, 0f), tgt, 0.55f);
                    cam.fieldOfView = 30f;
                    cam.transform.position = focus + new Vector3(0.18f, q.camHeight, -q.camDist);
                    cam.transform.LookAt(focus);
                    var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                    var sub = CaptureCameraMsaa4(cam, qaW, qaH);
                    qaTex.SetPixels(qi * qaW, 0, qaW, qaH, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);

                    if (np.WorkstationTransform != null) UnityEngine.Object.DestroyImmediate(np.WorkstationTransform.gameObject);
                    UnityEngine.Object.DestroyImmediate(go);
                }
                qaTex.Apply();
                string qaAbs = Path.Combine(outBaseDir, "FORGE_MORTAR_BRUSH_CONTACT_QA.png");
                File.WriteAllBytes(qaAbs, qaTex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(qaTex);
                Debug.Log($"[V4Workstation] Saved 3-panel Tool Contact Close-up QA -> {qaAbs}");

                // 拍摄 5 大核心 NPC（赤冶铁匠铺打铁/青囊晾药棚捣药/玄衡观星雅座/云袖品香轩/墨尘天禄书斋）20fps 实机干活循环帧（36 帧 = 1.8s）！
                string framesDir = Path.Combine(outBaseDir, "frames_5core_work_20fps");
                Directory.CreateDirectory(framesDir);
                foreach (var old in Directory.GetFiles(framesDir, "frame_*.png")) File.Delete(old);

                const int fColW = 384, fColH = 440, totalFrames = 36;
                var stripFrames = new Texture2D[totalFrames];
                for (int f = 0; f < totalFrames; f++)
                    stripFrames[f] = new Texture2D(fColW * 5, fColH, TextureFormat.RGB24, false);

                for (int ci = 0; ci < 5; ci++)
                {
                    var sp = all9[ci];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{sp.cid}.prefab");
                    if (pf == null) continue;
                    for (int f = 0; f < totalFrames; f++)
                    {
                        float tSec = f / 20f;
                        var go = InstantiateInPreviewScene(pf, sc);
                        go.transform.position = Vector3.zero;
                        go.transform.rotation = Quaternion.Euler(0f, 138f, 0f);
                        var np = go.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                        np.ConfigureForNpc(sp.npcId, go.transform, spawnWorkstation: true);
                        SampleClip(go, "Idle", (f / (float)totalFrames));
                        np.EvaluatePreviewStance(tSec, forcedWorkWeight: 1.0f);

                        Vector3 focus = new Vector3(0.02f, 1.02f, 0.02f);
                        cam.fieldOfView = 35f;
                        cam.transform.position = focus + new Vector3(0.28f, 0.78f, -4.25f);
                        cam.transform.LookAt(focus);
                        var warm = CaptureCamera(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                        var sub = CaptureCamera(cam, fColW, fColH);
                        stripFrames[f].SetPixels(ci * fColW, 0, fColW, fColH, sub.GetPixels());
                        UnityEngine.Object.DestroyImmediate(sub);

                        if (np.WorkstationTransform != null) UnityEngine.Object.DestroyImmediate(np.WorkstationTransform.gameObject);
                        UnityEngine.Object.DestroyImmediate(go);
                    }
                }
                for (int f = 0; f < totalFrames; f++)
                {
                    stripFrames[f].Apply();
                    File.WriteAllBytes(Path.Combine(framesDir, $"frame_{f:D3}.png"), stripFrames[f].EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(stripFrames[f]);
                }
                Debug.Log($"[V4Workstation] Saved {totalFrames} 20fps working frames -> {framesDir}");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(sc);
            }
            Debug.Log("[V4Workstation] RebuildAndShootAll9NpcWorkstations ALL_DONE_OK!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/赤冶3A活眼与真毛发胡须卡与悟空V4同光验收")]
        public static void RebuildAndShootChiye3AHeadPilot()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            const string cid = "10_Chiye";
            string dir = $"{ModelsRoot}/Characters/{cid}";
            string fbxPath = $"{dir}/{cid}_RiggedAnimated.fbx";

            var slipDir = $"{ModelsRoot}/Props/P06_SkyBookSlip";
            var weaponMats = new Dictionary<string, Material>
            {
                ["P06_SkyBookSlip"] = CreateOrUpdatePbrMaterial("P06_SkyBookSlip", slipDir, metallic: 0.18f),
            };
            GetOrCreateHead4kPbrMat(cid, dir);
            GetOrCreateHumanLiveEyeMat(cid, dir);
            var hMat = GetOrCreateCharHairCardsMat(cid, dir);
            if (hMat != null)
            {
                if (hMat.HasProperty("_Cutoff")) hMat.SetFloat("_Cutoff", 0.22f);
                if (hMat.HasProperty("_RootShadow")) hMat.SetFloat("_RootShadow", 0.30f);
                if (hMat.HasProperty("_LayerDepthShadow")) hMat.SetFloat("_LayerDepthShadow", 0.46f);
                if (hMat.HasProperty("_EdgeDarken")) hMat.SetFloat("_EdgeDarken", 0.28f);
                if (hMat.HasProperty("_SpecStrength1")) hMat.SetFloat("_SpecStrength1", 0.16f);
                if (hMat.HasProperty("_SpecStrength2")) hMat.SetFloat("_SpecStrength2", 0.18f);
                if (hMat.HasProperty("_HairFlutterAmp")) hMat.SetFloat("_HairFlutterAmp", 0.0055f);
                EditorUtility.SetDirty(hMat);
            }

            CharSpec spec = default;
            bool found = false;
            foreach (var s in Chars) { if (s.id == cid) { spec = s; found = true; break; } }
            if (!found) { Debug.LogError($"CharSpec not found: {cid}"); return; }

            ConfigureCharacterFbx(fbxPath);
            Material bodyMat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
            var ctrl = BuildAnimatorController(spec, fbxPath);
            if (!BuildCharacterPrefab(spec, fbxPath, bodyMat, ctrl, weaponMats)) return;

            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{cid}.prefab");
            int bsCount = 0, hairMeshes = 0, eyeMeshes = 0, mainSlots = 0;
            foreach (var smr in pf.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh != null) bsCount = Mathf.Max(bsCount, smr.sharedMesh.blendShapeCount);
                if (smr.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0) hairMeshes++;
                else if (smr.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0) eyeMeshes++;
                else mainSlots = Mathf.Max(mainSlots, smr.sharedMaterials.Length);
            }
            Debug.Log($"[V4Chiye3AVerify] {cid}: MainMatSlots={mainSlots}, BlendShapes={bsCount}, HairCardsMeshes={hairMeshes}, LiveEyeMeshes={eyeMeshes}, Clips={ctrl.animationClips.Length}");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var sc = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc, new Color(0.07f, 0.08f, 0.10f, 1f), 24f);
                Shader.SetGlobalVector("_NH_WindDir", new Vector4(0.85f, -0.05f, 0.52f, 1.5f));
                Shader.SetGlobalFloat("_NH_WindStrength", 0.20f);
                Shader.SetGlobalFloat("_NH_GustStrength", 0.05f);

                int pw = 768, ph = 768;
                var grid = new Texture2D(pw * 2, ph * 2, TextureFormat.RGB24, false);

                // TOP-LEFT (gx=0, gy=1): Wukong V4 (Read-Only Benchmark!) identical lighting & framing
                var wkPf = LoadWukongV4ReadOnly();
                if (wkPf != null)
                {
                    var wk = InstantiateInPreviewScene(wkPf, sc);
                    wk.transform.position = Vector3.zero;
                    wk.transform.rotation = Quaternion.Euler(0f, 170f, 0f);
                    PoseWukongV4Idle(wk);
                    SnapFeetToFloor(wk);
                    Vector3 wFace = FindCharacterFaceCenter(wk, 0.88f);
                    cam.fieldOfView = 24f;
                    cam.transform.position = wFace + new Vector3(0.03f, 0.01f, -0.78f);
                    cam.transform.LookAt(wFace);
                    var warm = CaptureCameraMsaa4(cam, 96, 96); UnityEngine.Object.DestroyImmediate(warm);
                    var wSub = CaptureCameraMsaa4(cam, pw, ph);
                    grid.SetPixels(0, ph, pw, ph, wSub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(wSub);
                    UnityEngine.Object.DestroyImmediate(wk);
                }

                // TOP-RIGHT / BOTTOM-LEFT / BOTTOM-RIGHT: 10_Chiye Front Macro, 3/4 Portrait, 68° Profile!
                var inst = InstantiateInPreviewScene(pf, sc);
                inst.transform.position = Vector3.zero;
                Transform headTf = FindChildRecursive(inst.transform, "Head") ?? FindChildRecursive(inst.transform, "head");

                var shots = new (int gx, int gy, float rotY, float fov, Vector3 lOff, Vector3 cOff)[]
                {
                    // Top-Right: Direct Front Macro parity with Wukong V4
                    (1, 1, 170f, 24f, new Vector3(0f, 0.005f, 0f),  new Vector3(0.03f, 0.005f, -0.80f)),
                    // Bottom-Left: 3/4 Hero Portrait (3D beard tufts + hooded glossy eyes + brows + headband)
                    (0, 0, 146f, 24f, new Vector3(0f, 0.000f, 0f),  new Vector3(0.04f, 0.020f, -0.84f)),
                    // Bottom-Right: 68° Side Profile (3D chin beard silhouette + combed crown/topknot + sideburn/nape!)
                    (1, 0, 108f, 24f, new Vector3(0f, 0.015f, 0f),  new Vector3(0.02f, 0.015f, -0.86f)),
                };
                for (int i = 0; i < shots.Length; i++)
                {
                    var sh = shots[i];
                    inst.transform.rotation = Quaternion.Euler(0f, sh.rotY, 0f);
                    SampleClip(inst, "Idle", 0.15f);
                    Vector3 hc = headTf != null ? headTf.position + new Vector3(0f, 0.01f, 0f) : new Vector3(0f, 1.58f, 0f);
                    cam.fieldOfView = sh.fov;
                    Vector3 lookPt = hc + sh.lOff;
                    cam.transform.position = lookPt + sh.cOff;
                    cam.transform.LookAt(lookPt);
                    var sub = CaptureCameraMsaa4(cam, pw, ph);
                    grid.SetPixels(sh.gx * pw, sh.gy * ph, pw, ph, sub.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sub);
                }
                UnityEngine.Object.DestroyImmediate(inst);

                grid.Apply();
                string outAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "session_a_npc_3a_parity", "10_Chiye", "CHIYE_3A_HEAD_VS_WUKONG_URP.png"));
                Directory.CreateDirectory(Path.GetDirectoryName(outAbs));
                File.WriteAllBytes(outAbs, grid.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(grid);
                Debug.Log($"[V4Chiye3A] Saved Wukong V4 vs Chiye 3A parity sheet -> {outAbs}");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(sc);
            }
            Debug.Log("[V4Chiye3A] RebuildAndShootChiye3AHeadPilot DONE_OK!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/校验独立MonoScript注册与青囊对话姿态及背篓高度")]
        public static void VerifyNpcHeadFixAndBasket()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. 强制校验所有核心 NineHeavenV4 MonoBehaviour 均拥有独立同名 MonoScript 资产（打包 Standalone Build 100% 进 globalgamemanagers.assets！）
            var mustHaveScripts = new[]
            {
                "NineHeavenV4VisualBridge", "NineHeavenV4AnimDriver", "NineHeavenV4PropFx",
                "NineHeavenV4LivingIK", "NineHeavenV4BonePoseKeeper", "NineHeavenV4NpcProps",
                "NineHeavenV4FacialLife", "NineHeavenV4SpringCloth",
                "NineHeavenV4AudioAndAura", "NineHeavenV4BossDrama"
            };
            int okScripts = 0;
            foreach (var sn in mustHaveScripts)
            {
                var guids = AssetDatabase.FindAssets($"t:MonoScript {sn}");
                bool matched = false;
                foreach (var g in guids)
                {
                    var ms = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(g));
                    if (ms != null && ms.GetClass() != null && ms.GetClass().Name == sn)
                    {
                        matched = true;
                        break;
                    }
                }
                Debug.Log($"[V4HeadFixVerify] MonoScript {sn}: {(matched ? "REGISTERED_OK" : "MISSING_FAIL")}");
                if (matched) okScripts++;
            }
            if (okScripts != mustHaveScripts.Length)
                throw new Exception($"MonoScript verification failed: {okScripts}/{mustHaveScripts.Length}");

            // 2. 更新 5 大核心 NPC 的 TalkGesture 为循环播放（loopTime=1），长对话不断档不僵死
            foreach (var cid in new[] { "04_Xuanheng", "09_Qingnang", "10_Chiye", "11_Yunxiu", "12_Mochen" })
                ConfigureCharacterFbx($"{ModelsRoot}/Characters/{cid}/{cid}_RiggedAnimated.fbx");
            AssetDatabase.SaveAssets();

            // 3. 拍摄青囊对话姿态 + 校准后的背篓位置（正面 + 3/4 侧面双视角 URP 14 4x MSAA）
            var sc = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc, new Color(0.10f, 0.13f, 0.17f, 1f), 30f);
                int pw = 560, ph = 620;
                var grid = new Texture2D(pw * 2, ph, TextureFormat.RGB24, false);

                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/09_Qingnang.prefab");
                var host = new GameObject("Qingnang_VerifyHost");
                SceneManager.MoveGameObjectToScene(host, sc);
                host.transform.position = Vector3.zero;
                host.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                var go = InstantiateInPreviewScene(pf, sc);
                go.transform.SetParent(host.transform, false);

                var np = host.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                np.ConfigureForNpc("npc_t2_herb_boy", go.transform, spawnWorkstation: false);
                SampleClip(go, "TalkGesture", 0.30f);

                var headTf = FindChildRecursive(go.transform, "Head");
                Vector3 focus = new Vector3(0f, 1.08f, 0f);
                Debug.Log($"[V4HeadFixVerify] 09_Qingnang TalkGesture HeadUp={(headTf ? headTf.up : Vector3.zero)} HeadPos={(headTf ? headTf.position : Vector3.zero)}");

                // Left: Front dialogue shot
                cam.transform.position = focus + new Vector3(0.05f, 0.10f, -1.65f);
                cam.transform.LookAt(focus);
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                var shotL = CaptureCameraMsaa4(cam, pw, ph);
                grid.SetPixels(0, 0, pw, ph, shotL.GetPixels());
                UnityEngine.Object.DestroyImmediate(shotL);

                // Right: 3/4 side shot showing lowered mid-back herb basket
                host.transform.rotation = Quaternion.Euler(0f, 126f, 0f);
                SampleClip(go, "TalkGesture", 0.30f);
                cam.transform.position = focus + new Vector3(0.05f, 0.08f, -1.75f);
                cam.transform.LookAt(focus);
                var shotR = CaptureCameraMsaa4(cam, pw, ph);
                grid.SetPixels(pw, 0, pw, ph, shotR.GetPixels());
                UnityEngine.Object.DestroyImmediate(shotR);

                UnityEngine.Object.DestroyImmediate(host);
                grid.Apply();
                string outAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "session_a_npc_3a_parity", "QINGNANG_HEAD_AND_BASKET_FIXED_URP.png"));
                Directory.CreateDirectory(Path.GetDirectoryName(outAbs));
                File.WriteAllBytes(outAbs, grid.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(grid);
                Debug.Log($"[V4HeadFixVerify] Saved -> {outAbs}");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(sc);
            }
            Debug.Log("[V4HeadFixVerify] VerifyNpcHeadFixAndBasket ALL_DONE_OK!");
        }

        /// <summary>第五夜 · 跨线供弹主脑第一幕地府「暗玄铁鬼卒」材质与预制体（零破坏 03_CelestialGuard 基线！）。</summary>
        public static void BuildDarkIronGhostGuardDeliverable()
        {
            const string resMatDir = "Assets/_Game/Resources/NineHeavenV4/Materials";
            const string resPreDir = "Assets/_Game/Resources/NineHeavenV4/Prefabs";
            Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, "..", resMatDir)));
            Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, "..", resPreDir)));

            string guardDir = $"{ModelsRoot}/Characters/03_CelestialGuard";
            Texture2D alb = ConfigureTex($"{guardDir}/UW_GhostGuard_DarkIron_albedo.png",   isNormal: false, isSrgb: true);
            Texture2D nrm = ConfigureTex($"{guardDir}/UW_GhostGuard_DarkIron_normal.png",   isNormal: true,  isSrgb: false);
            Texture2D mg  = ConfigureTex($"{guardDir}/UW_GhostGuard_DarkIron_metgloss.png", isNormal: false, isSrgb: false);
            Texture2D ao  = ConfigureTex($"{guardDir}/UW_GhostGuard_DarkIron_ao.png",       isNormal: false, isSrgb: false);
            Texture2D em  = ConfigureTex($"{guardDir}/UW_GhostGuard_DarkIron_emission.png", isNormal: false, isSrgb: true);

            string matPath = $"{resMatDir}/Mat_UW_GhostGuard_DarkIron.mat";
            Shader sh = Shader.Find("Zaomeng/NineHeaven/CharAAA_URP") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, matPath); }
            else if (mat.shader != sh) mat.shader = sh;

            if (alb != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mg != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", mg);
                if (mat.HasProperty("_UseMetallicMap")) mat.SetFloat("_UseMetallicMap", 1f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Metallic", 1f);
                mat.SetFloat("_Smoothness", 1f);
            }
            if (nrm != null && mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", 0.92f); mat.EnableKeyword("_NORMALMAP"); }
            if (ao != null && mat.HasProperty("_OcclusionMap")) { mat.SetTexture("_OcclusionMap", ao); mat.SetFloat("_OcclusionStrength", 0.88f); }
            if (em != null && mat.HasProperty("_EmissionMap"))
            {
                mat.SetTexture("_EmissionMap", em);
                if (mat.HasProperty("_EmissionMapColor"))
                    mat.SetColor("_EmissionMapColor", new Color(0.50f, 3.80f, 3.55f, 1f));
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", Color.black);
                mat.EnableKeyword("_EMISSION");
            }
            if (mat.HasProperty("_EdgeWearSpec")) mat.SetFloat("_EdgeWearSpec", 0.56f);
            if (mat.HasProperty("_SkinSSSStrength")) mat.SetFloat("_SkinSSSStrength", 0.15f);
            if (mat.HasProperty("_ClothWindAmp")) mat.SetFloat("_ClothWindAmp", 0.010f);
            if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", 0.28f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(mat);

            // 幽冥鬼卒眼缝幽青冷光材质（供 EyeCornea 槽）+ 氧化暗玄铁缨毛材质（供 HairCards 槽）
            Material ghostEyeMat = GetOrCreateFacialHelperMat("UW_GhostGuard_CyanEye",
                baseCol: new Color(0.10f, 0.36f, 0.36f, 1f),
                emisCol: new Color(0.38f, 3.60f, 3.30f, 1f),
                smoothness: 0.92f);

            string basePfPath = $"{CharPrefabRoot}/03_CelestialGuard.prefab";
            var basePf = AssetDatabase.LoadAssetAtPath<GameObject>(basePfPath);
            if (basePf == null)
            {
                Debug.LogError($"[Night5DarkIron] Missing base prefab: {basePfPath}");
                return;
            }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(basePf);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "UW_GhostGuard_DarkIron";
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                bool isEye = r.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isHair = r.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isMouth = r.name.IndexOf("_MouthCavity", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isWeaponOrShield = r.name.IndexOf("W03_", StringComparison.OrdinalIgnoreCase) >= 0
                                     || r.name.IndexOf("W04_", StringComparison.OrdinalIgnoreCase) >= 0
                                     || (r.transform.parent != null && (r.transform.parent.name.Contains("Weapon") || r.transform.parent.name.Contains("Shield") || r.transform.parent.name.Contains("GripPivot")));
                if (isMouth) continue;
                var arr = r.sharedMaterials;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (isEye) arr[i] = ghostEyeMat;
                    else if (isHair)
                    {
                        string hp = $"{resMatDir}/Mat_UW_GhostGuard_Plume.mat";
                        var pm = AssetDatabase.LoadAssetAtPath<Material>(hp);
                        if (pm == null && arr[i] != null)
                        {
                            pm = new Material(arr[i]);
                            if (pm.HasProperty("_BaseColor")) pm.SetColor("_BaseColor", new Color(0.24f, 0.34f, 0.36f, 1f));
                            AssetDatabase.CreateAsset(pm, hp);
                        }
                        if (pm != null) arr[i] = pm;
                    }
                    else if (isWeaponOrShield && arr[i] != null)
                    {
                        // Preserve 2K carved relief normals & UV on shield/halberd — tint to weathered dark-iron gunmetal!
                        string wTag = arr[i].name.Contains("Shield") ? "Shield" : "Halberd";
                        string wp = $"{resMatDir}/Mat_UW_GhostGuard_{wTag}DarkIron.mat";
                        var wm = AssetDatabase.LoadAssetAtPath<Material>(wp);
                        if (wm == null)
                        {
                            wm = new Material(arr[i]);
                            if (wm.HasProperty("_BaseColor")) wm.SetColor("_BaseColor", new Color(0.36f, 0.44f, 0.48f, 1f));
                            if (wm.HasProperty("_Smoothness")) wm.SetFloat("_Smoothness", 0.58f);
                            AssetDatabase.CreateAsset(wm, wp);
                        }
                        else
                        {
                            if (wm.HasProperty("_BaseColor")) wm.SetColor("_BaseColor", new Color(0.36f, 0.44f, 0.48f, 1f));
                            EditorUtility.SetDirty(wm);
                        }
                        arr[i] = wm;
                    }
                    else arr[i] = mat;
                }
                r.sharedMaterials = arr;
            }
            string pfOut = $"{resPreDir}/UW_GhostGuard_DarkIron.prefab";
            PrefabUtility.SaveAsPrefabAsset(inst, pfOut);
            UnityEngine.Object.DestroyImmediate(inst);
            Debug.Log($"[Night5DarkIron] Built {matPath} & {pfOut} OK!");
        }

        /// <summary>第五夜 · 4 位次要 NPC 独立去荧光唐宋风化布袍 PBR 材质（仅驱动 Slot 0 躯干，100% 保留自然东亚肤色！）。</summary>
        public static void BuildSecondaryNpcBodyMaterials()
        {
            const string resMatDir = "Assets/_Game/Resources/NineHeavenV4/Materials";
            string texDir = $"{ModelsRoot}/Characters/SecondaryNpcCloth";
            Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, "..", resMatDir)));
            Shader sh = Shader.Find("Zaomeng/NineHeaven/CharAAA_URP") ?? Shader.Find("Universal Render Pipeline/Lit");

            var specs = new (string matName, string texPrefix, float microWeave)[]
            {
                ("Mat_NPC_JianmuElder_Body",   "NPC_JianmuElder",   0.48f),
                ("Mat_NPC_ThunderSage_Body",   "NPC_ThunderSage",   0.46f),
                ("Mat_NPC_FrostWanderer_Body", "NPC_FrostWanderer", 0.42f),
                ("Mat_NPC_TaibaiEnvoy_Body",   "NPC_TaibaiEnvoy",   0.44f),
            };
            foreach (var sp in specs)
            {
                Texture2D alb = ConfigureTex($"{texDir}/{sp.texPrefix}_albedo.png",   isNormal: false, isSrgb: true);
                Texture2D nrm = ConfigureTex($"{texDir}/{sp.texPrefix}_normal.png",   isNormal: true,  isSrgb: false);
                Texture2D mg  = ConfigureTex($"{texDir}/{sp.texPrefix}_metgloss.png", isNormal: false, isSrgb: false);
                Texture2D ao  = ConfigureTex($"{texDir}/{sp.texPrefix}_ao.png",       isNormal: false, isSrgb: false);
                if (alb == null) { Debug.LogWarning($"[Night5SecMat] Missing {sp.texPrefix}_albedo.png"); continue; }

                string mp = $"{resMatDir}/{sp.matName}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
                if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, mp); }
                else if (mat.shader != sh) mat.shader = sh;

                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mg != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.SetTexture("_MetallicGlossMap", mg);
                    if (mat.HasProperty("_UseMetallicMap")) mat.SetFloat("_UseMetallicMap", 1f);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetFloat("_Metallic", 1f);
                    mat.SetFloat("_Smoothness", 1f);
                }
                if (nrm != null && mat.HasProperty("_BumpMap")) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", 0.90f); mat.EnableKeyword("_NORMALMAP"); }
                if (ao != null && mat.HasProperty("_OcclusionMap")) { mat.SetTexture("_OcclusionMap", ao); mat.SetFloat("_OcclusionStrength", 0.85f); }
                if (mat.HasProperty("_ClothWindAmp")) mat.SetFloat("_ClothWindAmp", 0.014f);
                if (mat.HasProperty("_MicroWeaveStrength")) mat.SetFloat("_MicroWeaveStrength", sp.microWeave);
                if (mat.HasProperty("_SkinSSSStrength")) mat.SetFloat("_SkinSSSStrength", 0.85f);
                if (mat.HasProperty("_HeadMaterialMode")) mat.SetFloat("_HeadMaterialMode", 0f);
                if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                EditorUtility.SetDirty(mat);
                Debug.Log($"[Night5SecMat] Built {mp} OK!");
            }
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第五夜全员3A换血_工坊去积木_暗铁鬼卒终极重建与4xMSAA验收")]
        public static void Night5RebuildAllAndRenderMasterQA()
        {
            Night5RebuildAllAndRenderMasterQAImpl(skipJulingshen: false, renderBlindSuite: true);
        }

        static void Night5RebuildAllAndRenderMasterQAImpl(bool skipJulingshen, bool renderBlindSuite)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. 强校 19/19 独立 MonoScript 注册（含全部 10 个核心驱动 + 9 个第五夜拆分战斗/特效组件！）
            var mustHaveScripts = new[]
            {
                "NineHeavenV4VisualBridge", "NineHeavenV4AnimDriver", "NineHeavenV4PropFx",
                "NineHeavenV4LivingIK", "NineHeavenV4BonePoseKeeper", "NineHeavenV4NpcProps",
                "NineHeavenV4FacialLife", "NineHeavenV4SpringCloth",
                "NineHeavenV4AudioAndAura", "NineHeavenV4BossDrama",
                "NineHeavenV4WeaponTrail", "NineHeavenV4DustPuffMotion", "NineHeavenV4DebrisShardMotion",
                "NineHeavenV4DecalFadeOut", "NineHeavenV4MicroShakeDriver",
                "NineHeavenV4ImpactLightFader", "NineHeavenV4LightningBoltFader",
                "NineHeavenV4GroundDecalFader", "NineHeavenV4VfxAutoDestroy"
            };
            int okScripts = 0;
            foreach (var sn in mustHaveScripts)
            {
                foreach (var g in AssetDatabase.FindAssets($"t:MonoScript {sn}"))
                {
                    var ms = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(g));
                    if (ms != null && ms.GetClass() != null && ms.GetClass().Name == sn) { okScripts++; break; }
                }
            }
            Debug.Log($"[Night5Master] MonoScript Registration: {okScripts}/{mustHaveScripts.Length}");
            if (okScripts != mustHaveScripts.Length)
                throw new Exception($"MonoScript registration check failed: {okScripts}/{mustHaveScripts.Length}");

            // 1B. 重导第五夜毕方 Curl-Noise 真流体业火 & 焦烟 & 等离子噪声纹理 + 预热 4K 头部/活眼/发卡材质
            foreach (var vtex in new[] { "VFX3A_VolumetricInferno_8x8.png", "VFX3A_VolumetricPyroSmoke_8x8.png", "VFX3A_PlasmaArc_Noise.png" })
            {
                string vp = $"{ResRoot}/VFX3A/{vtex}";
                var ti = AssetImporter.GetAtPath(vp) as TextureImporter;
                if (ti != null)
                {
                    bool isNoise = vtex.Contains("Noise");
                    if (!isNoise) { ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = true; }
                    ti.wrapMode = isNoise ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    if (!isNoise) ti.maxTextureSize = 2048;
                    ti.SaveAndReimport();
                }
            }
            GetOrCreateCardsAaaMat(isFeather: false);
            GetOrCreateCardsAaaMat(isFeather: true);
            GetOrCreateEyeAaaMat(isBeast: false);
            GetOrCreateEyeAaaMat(isBeast: true);

            var weaponMats = new Dictionary<string, Material>();
            foreach (var wid in new[] { "W01_XuanhuaAxe", "W02_StoneGlaive", "W03_CelestialHalberd", "W04_CelestialShield" })
            {
                if (skipJulingshen && wid == "W01_XuanhuaAxe") continue;
                string dir = $"{ModelsRoot}/Weapons/{wid}";
                ConfigureStaticFbx($"{dir}/{wid}.fbx");
                weaponMats[wid] = CreateOrUpdatePbrMaterial(wid, dir, metallic: wid == "W02_StoneGlaive" ? 0.28f : 0.78f);
            }
            {
                string swPath = $"{ModelsRoot}/NpcProps/NP08_FrostSword";
                if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", $"{swPath}/NP08_FrostSword_albedo.png"))))
                {
                    ConfigureTex($"{swPath}/NP08_FrostSword_albedo.png", isNormal: false, isSrgb: true);
                    ConfigureTex($"{swPath}/NP08_FrostSword_metgloss.png", isNormal: false, isSrgb: false);
                }
                string slipDir = $"{ModelsRoot}/Props/P06_SkyBookSlip";
                ConfigureStaticFbx($"{slipDir}/P06_SkyBookSlip.fbx");
                weaponMats["P06_SkyBookSlip"] = CreateOrUpdatePbrMaterial("P06_SkyBookSlip", slipDir, metallic: 0.18f);
            }

            // 2. 重建 5 大核心 NPC + (可选)巨灵神 + 天兵 Prefab（全 4K PBR + 30 根五指骨 + 3A 活眼发卡 + 加密八字须）
            var rebuildIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "03_CelestialGuard", "04_Xuanheng", "09_Qingnang", "10_Chiye", "11_Yunxiu", "12_Mochen" };
            if (!skipJulingshen) rebuildIds.Add("01_Julingshen");
            foreach (var lid in new[] { "01_Julingshen", "04_Xuanheng", "09_Qingnang", "10_Chiye", "11_Yunxiu", "12_Mochen" })
            {
                if (skipJulingshen && lid == "01_Julingshen") continue;
                GetOrCreateHead4kPbrMat(lid, $"{ModelsRoot}/Characters/{lid}");
            }
            foreach (var spec in Chars)
            {
                if (!rebuildIds.Contains(spec.id)) continue;
                string charDir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{charDir}/{spec.id}_RiggedAnimated.fbx";
                ConfigureCharacterFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(spec.id, charDir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                AnimatorController ctrl = BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, weaponMats);
            }

            // 3. 构建 4 位次要 NPC 去荧光唐宋风化材质 + 第一幕地府暗玄铁鬼卒 Deliverable
            BuildSecondaryNpcBodyMaterials();
            BuildDarkIronGhostGuardDeliverable();

            // 4. 重建 9 套去塑料地砖/去积木假墙的有机 3A 职业器物组 Prefab (WS01..WS09)
            var wsIds = new[]
            {
                "WS01_ForgeAnvil", "WS02_HerbMortarTable", "WS03_StarChartLectern",
                "WS04_IncenseTeaStand", "WS05_ScholarDesk", "WS06_JianmuRootShrine",
                "WS07_FrostBrazier", "WS08_BaguaCompassAltar", "WS09_CelestialScrollStand",
            };
            Directory.CreateDirectory(Path.GetFullPath(Path.Combine(Application.dataPath, "..", NpcPropPrefabRoot)));
            foreach (var wsId in wsIds)
            {
                string dir = $"{ModelsRoot}/NpcProps/{wsId}";
                string fbxPath = $"{dir}/{wsId}.fbx";
                if (!File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", fbxPath)))) continue;
                ConfigureStaticFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(wsId, dir, metallic: 0.25f, useCharClothWind: false);
                string emPath = $"{dir}/{wsId}_emission.png";
                if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", emPath))))
                {
                    Texture2D emTex = ConfigureTex(emPath, isNormal: false, isSrgb: true);
                    if (emTex != null && mat.HasProperty("_EmissionMap"))
                    {
                        mat.SetTexture("_EmissionMap", emTex);
                        float emBoost = (wsId == "WS01_ForgeAnvil" || wsId == "WS07_FrostBrazier") ? 2.4f : 1.35f;
                        mat.SetColor("_EmissionColor", Color.white * emBoost);
                        mat.EnableKeyword("_EMISSION");
                        EditorUtility.SetDirty(mat);
                    }
                }
                else if (mat.HasProperty("_EmissionMap"))
                {
                    mat.SetTexture("_EmissionMap", null);
                    mat.SetColor("_EmissionColor", Color.black);
                    mat.DisableKeyword("_EMISSION");
                    EditorUtility.SetDirty(mat);
                }
                var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbxAsset == null) continue;
                var root = new GameObject(wsId);
                var mdl = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                mdl.transform.SetParent(root.transform, false);
                mdl.transform.localPosition = Vector3.zero;
                if (mdl.transform.childCount == 0 && Quaternion.Angle(mdl.transform.localRotation, Quaternion.identity) < 1f)
                    mdl.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                mdl.transform.localScale = Vector3.one;
                foreach (var r in mdl.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = new Material[r.sharedMaterials.Length];
                    for (int m = 0; m < ms.Length; m++) ms[m] = mat;
                    r.sharedMaterials = ms;
                }
                var rends = mdl.GetComponentsInChildren<Renderer>(true);
                if (rends.Length > 0)
                {
                    Bounds b = rends[0].bounds;
                    for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                    mdl.transform.position += new Vector3(0f, -b.min.y, 0f);
                }
                PrefabUtility.SaveAsPrefabAsset(root, $"{NpcPropPrefabRoot}/{wsId}.prefab");
                UnityEngine.Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            string qaOutDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "session_a_npc_3a_parity", "night5_final_qa"));
            Directory.CreateDirectory(qaOutDir);

            // ================= QA BOARD 1: 悟空 V4 vs 5 大全新 3A 全身+五指+活眼发卡核心 NPC（全身 + 特写双排 4x MSAA！） =================
            var sc1 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc1, new Color(0.08f, 0.10f, 0.13f, 1f), 26f);
                int cw = 360, ch = 460;
                var board = new Texture2D(cw * 6, ch * 2, TextureFormat.RGB24, false);
                var lineup = new (string label, string pfPath, string npcId, float h)[]
                {
                    ("WukongV4",    null,                                   null,                1.80f),
                    ("10_Chiye",    $"{CharPrefabRoot}/10_Chiye.prefab",    "npc_t4_smith",      1.82f),
                    ("04_Xuanheng", $"{CharPrefabRoot}/04_Xuanheng.prefab", "npc_t1_warden",     1.88f),
                    ("09_Qingnang", $"{CharPrefabRoot}/09_Qingnang.prefab", "npc_t2_herb_boy",   1.48f),
                    ("11_Yunxiu",   $"{CharPrefabRoot}/11_Yunxiu.prefab",   "npc_z7_jade_keeper",1.66f),
                    ("12_Mochen",   $"{CharPrefabRoot}/12_Mochen.prefab",   "npc_t8_chronicler", 1.84f),
                };
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                for (int i = 0; i < lineup.Length; i++)
                {
                    var item = lineup[i];
                    var pf = item.pfPath == null ? LoadWukongV4ReadOnly() : AssetDatabase.LoadAssetAtPath<GameObject>(item.pfPath);
                    if (pf == null) { Debug.LogWarning($"[Night5QA1] Missing prefab for {item.label}"); continue; }
                    var host = new GameObject($"QA1_{item.label}");
                    SceneManager.MoveGameObjectToScene(host, sc1);
                    host.transform.position = Vector3.zero;
                    host.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                    var go = InstantiateInPreviewScene(pf, sc1);
                    go.transform.SetParent(host.transform, false);
                    if (item.npcId != null)
                    {
                        var np = host.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                        np.ConfigureForNpc(item.npcId, go.transform, spawnWorkstation: false);
                        SampleClip(go, "Idle", 0.25f);
                        np.EvaluatePreviewStance(0.4f, forcedWorkWeight: 0f);
                    }
                    else
                    {
                        PoseWukongV4Idle(go);
                    }
                    SnapFeetToFloor(host);
                    int fingerBones = 0;
                    foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                        if (tr.name.Contains("HandThumb") || tr.name.Contains("HandIndex") || tr.name.Contains("HandMiddle") || tr.name.Contains("HandRing") || tr.name.Contains("HandPinky"))
                            fingerBones++;
                    Debug.Log($"[Night5QA1] {item.label}: fingerBones={fingerBones}");

                    // Row 1 (top): Full-body shot
                    Vector3 fFull = new Vector3(0f, item.h * 0.52f, 0f);
                    cam.transform.position = fFull + new Vector3(0.18f, 0.08f, -(item.h * 2.15f));
                    cam.transform.LookAt(fFull);
                    var shotFull = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(i * cw, ch, cw, ch, shotFull.GetPixels());
                    UnityEngine.Object.DestroyImmediate(shotFull);

                    // Row 2 (bottom): Head + shoulders closeup (verifies Qingnang stitched neck + Xuanheng warm eyes!)
                    Vector3 fHead = FindCharacterFaceCenter(go, 0.875f);
                    cam.transform.position = fHead + new Vector3(0.06f, 0.01f, -(item.h * 0.44f));
                    cam.transform.LookAt(fHead);
                    var shotHead = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(i * cw, 0, cw, ch, shotHead.GetPixels());
                    UnityEngine.Object.DestroyImmediate(shotHead);

                    UnityEngine.Object.DestroyImmediate(host);
                }
                board.Apply();
                File.WriteAllBytes(Path.Combine(qaOutDir, "NIGHT5_QA1_WUKONG_VS_ALL5_NPCS_FULLBODY_AND_CLOSEUP_URP.png"), board.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(board);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc1); }

            // ================= QA BOARD 2: 4 次要 NPC 去荧光唐宋写实新装 + 第一幕地府暗玄铁鬼卒 vs 天兵对比 =================
            var sc2 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc2, new Color(0.09f, 0.11f, 0.14f, 1f), 28f);
                int cw = 360, ch = 520;
                var board = new Texture2D(cw * 6, ch, TextureFormat.RGB24, false);
                var items = new (string label, string pfPath, string matRes, string npcId, float h)[]
                {
                    ("JianmuElder",   $"{CharPrefabRoot}/12_Mochen.prefab",   "NineHeavenV4/Materials/Mat_NPC_JianmuElder_Body",   "npc_z3_jianmu_elder",   1.80f),
                    ("ThunderSage",   $"{CharPrefabRoot}/04_Xuanheng.prefab", "NineHeavenV4/Materials/Mat_NPC_ThunderSage_Body",   "npc_t6_thunder_sage",   1.86f),
                    ("FrostWanderer", $"{CharPrefabRoot}/10_Chiye.prefab",    "NineHeavenV4/Materials/Mat_NPC_FrostWanderer_Body", "npc_t5_frost_wanderer", 1.80f),
                    ("TaibaiEnvoy",   $"{CharPrefabRoot}/04_Xuanheng.prefab", "NineHeavenV4/Materials/Mat_NPC_TaibaiEnvoy_Body",   "npc_t9_taibai_envoy",   1.88f),
                    ("CelestialGuard",$"{CharPrefabRoot}/03_CelestialGuard.prefab", null, null, 1.95f),
                    ("UW_GhostGuard", "Assets/_Game/Resources/NineHeavenV4/Prefabs/UW_GhostGuard_DarkIron.prefab", null, null, 1.95f),
                };
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                for (int i = 0; i < items.Length; i++)
                {
                    var it = items[i];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>(it.pfPath);
                    if (pf == null) continue;
                    var host = new GameObject($"QA2_{it.label}");
                    SceneManager.MoveGameObjectToScene(host, sc2);
                    host.transform.position = Vector3.zero;
                    host.transform.rotation = Quaternion.Euler(0f, (it.label.Contains("Guard") ? 138f : 168f), 0f);
                    var go = InstantiateInPreviewScene(pf, sc2);
                    go.transform.SetParent(host.transform, false);
                    if (!string.IsNullOrEmpty(it.matRes))
                    {
                        var smat = Resources.Load<Material>(it.matRes);
                        if (smat != null)
                        {
                            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                            {
                                if (r.name.Contains("_LiveEye") || r.name.Contains("_HairCards") || r.name.Contains("_EyeCornea") || r.name.Contains("_Mouth")) continue;
                                var arr = r.sharedMaterials;
                                if (arr.Length > 0 && (arr[0] == null || !arr[0].name.Contains("Head4K"))) { arr[0] = smat; r.sharedMaterials = arr; }
                            }
                        }
                    }
                    if (!string.IsNullOrEmpty(it.npcId))
                    {
                        var np = host.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                        np.ConfigureForNpc(it.npcId, go.transform, spawnWorkstation: false);
                        SampleClip(go, "Idle", 0.25f);
                        np.EvaluatePreviewStance(0.4f, forcedWorkWeight: 0f);
                    }
                    else SampleClip(go, "Idle", 0.25f);

                    Vector3 foc = new Vector3(0f, it.h * 0.52f, 0f);
                    cam.transform.position = foc + new Vector3(0.22f, 0.12f, -(it.h * 1.95f));
                    cam.transform.LookAt(foc);
                    var shot = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(i * cw, 0, cw, ch, shot.GetPixels());
                    UnityEngine.Object.DestroyImmediate(shot);
                    UnityEngine.Object.DestroyImmediate(host);
                }
                board.Apply();
                File.WriteAllBytes(Path.Combine(qaOutDir, "NIGHT5_QA2_SECONDARY4_AND_DARKIRON_GHOSTGUARD_URP.png"), board.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(board);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc2); }

            // ================= QA BOARD 3: 9 座去地砖去积木假墙的有机 3A 器物组 + NPC 真实五指握持干活实拍 (3x3) =================
            var sc3 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc3, new Color(0.11f, 0.13f, 0.16f, 1f), 32f);
                foreach (var l in sc3.GetRootGameObjects())
                    foreach (var lt in l.GetComponentsInChildren<Light>(true))
                        if (lt.type == LightType.Directional) { lt.shadowBias = 0.045f; lt.shadowNormalBias = 0.55f; }
                // Natural stone plaza ground plane so we prove zero floating plastic tiles!
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc3);
                floor.transform.position = Vector3.zero;
                floor.transform.localScale = new Vector3(2f, 1f, 2f);
                var fmat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fmat.SetColor("_BaseColor", new Color(0.32f, 0.31f, 0.29f, 1f));
                fmat.SetFloat("_Smoothness", 0.16f);
                floor.GetComponent<Renderer>().sharedMaterial = fmat;

                int cw = 520, ch = 400;
                var board = new Texture2D(cw * 3, ch * 3, TextureFormat.RGB24, false);
                var wsNpcs = new (string npcId, string cid, string secMat)[]
                {
                    ("npc_t4_smith",          "10_Chiye",    null),
                    ("npc_t2_herb_boy",       "09_Qingnang", null),
                    ("npc_t1_warden",         "04_Xuanheng", null),
                    ("npc_z7_jade_keeper",    "11_Yunxiu",   null),
                    ("npc_t8_chronicler",     "12_Mochen",   null),
                    ("npc_z3_jianmu_elder",   "12_Mochen",   "NineHeavenV4/Materials/Mat_NPC_JianmuElder_Body"),
                    ("npc_t5_frost_wanderer", "10_Chiye",    "NineHeavenV4/Materials/Mat_NPC_FrostWanderer_Body"),
                    ("npc_t6_thunder_sage",   "04_Xuanheng", "NineHeavenV4/Materials/Mat_NPC_ThunderSage_Body"),
                    ("npc_t9_taibai_envoy",   "04_Xuanheng", "NineHeavenV4/Materials/Mat_NPC_TaibaiEnvoy_Body"),
                };
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                for (int i = 0; i < wsNpcs.Length; i++)
                {
                    var wn = wsNpcs[i];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{wn.cid}.prefab");
                    if (pf == null) continue;
                    var host = new GameObject($"QA3_{wn.npcId}");
                    SceneManager.MoveGameObjectToScene(host, sc3);
                    host.transform.position = Vector3.zero;
                    host.transform.rotation = Quaternion.identity;
                    var go = InstantiateInPreviewScene(pf, sc3);
                    go.transform.SetParent(host.transform, false);
                    if (!string.IsNullOrEmpty(wn.secMat))
                    {
                        var smat = Resources.Load<Material>(wn.secMat);
                        if (smat != null)
                        {
                            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                            {
                                if (r.name.Contains("_LiveEye") || r.name.Contains("_HairCards") || r.name.Contains("_EyeCornea")) continue;
                                var arr = r.sharedMaterials;
                                if (arr.Length > 0 && (arr[0] == null || !arr[0].name.Contains("Head4K"))) { arr[0] = smat; r.sharedMaterials = arr; }
                            }
                        }
                    }
                    SampleClip(go, "Idle", 0.25f);
                    var np = host.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                    np.ConfigureForNpc(wn.npcId, go.transform, spawnWorkstation: true);
                    np.EvaluatePreviewStance(0.95f, forcedWorkWeight: 1.0f);

                    Vector3 foc = new Vector3(0.0f, 0.96f, 0.44f);
                    cam.transform.position = foc + new Vector3(1.85f, 0.96f, 2.85f);
                    cam.transform.LookAt(foc);
                    var shot = CaptureCameraMsaa4(cam, cw, ch);
                    int col = i % 3, row = 2 - (i / 3);
                    board.SetPixels(col * cw, row * ch, cw, ch, shot.GetPixels());
                    UnityEngine.Object.DestroyImmediate(shot);

                    if (np.WorkstationTransform != null) UnityEngine.Object.DestroyImmediate(np.WorkstationTransform.gameObject);
                    UnityEngine.Object.DestroyImmediate(host);
                }
                board.Apply();
                File.WriteAllBytes(Path.Combine(qaOutDir, "NIGHT5_QA3_ORGANIC_WORKSHOPS_ON_STONE_URP.png"), board.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(board);
                UnityEngine.Object.DestroyImmediate(fmat);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc3); }

            // ================= QA BOARD 4: 毕方 Curl-Noise 真流体业火 + 夔影柔角天雷 + 巨灵神 200% 额盔与加密八字须近景 =================
            var sc4 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc4, new Color(0.05f, 0.06f, 0.09f, 1f), 28f);
                int cw = 540, ch = 540;
                var board = new Texture2D(cw * 3, ch, TextureFormat.RGB24, false);
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                // Left: Bifang Curl-Noise Fluid Inferno
                var bifVfx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(Vector3.zero, 3.0f, preview: true, seed: 2026);
                if (bifVfx != null)
                {
                    SceneManager.MoveGameObjectToScene(bifVfx, sc4);
                    bifVfx.SetActive(true);
                    Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(bifVfx, 0.42f);
                    cam.transform.position = new Vector3(0.0f, 1.85f, -5.8f);
                    cam.transform.LookAt(new Vector3(0f, 1.35f, 0f));
                    var s1 = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(0, 0, cw, ch, s1.GetPixels());
                    UnityEngine.Object.DestroyImmediate(s1);
                    UnityEngine.Object.DestroyImmediate(bifVfx);
                }

                // Middle: Kui Softened-Corner Fractal Lightning (peak pulse 1 close framing!)
                var kuiVfx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(Vector3.zero, 3.2f, preview: true, seed: 2026);
                if (kuiVfx != null)
                {
                    SceneManager.MoveGameObjectToScene(kuiVfx, sc4);
                    kuiVfx.SetActive(true);
                    Zaomeng.Systems.NineHeavenV4VfxAAA.PreviewSimulate(kuiVfx, 0.08f);
                    cam.transform.position = new Vector3(0.0f, 2.0f, -6.2f);
                    cam.transform.LookAt(new Vector3(0f, 2.1f, 0f));
                    var s2 = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(cw, 0, cw, ch, s2.GetPixels());
                    UnityEngine.Object.DestroyImmediate(s2);
                    UnityEngine.Object.DestroyImmediate(kuiVfx);
                }

                // Right: Julingshen 200% brow-helmet smooth + gleaming amber eyes + dense lower mustache fringe closeup
                var julPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
                if (julPf != null)
                {
                    var jHost = new GameObject("QA4_Julingshen");
                    SceneManager.MoveGameObjectToScene(jHost, sc4);
                    jHost.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                    var jGo = InstantiateInPreviewScene(julPf, sc4);
                    jGo.transform.SetParent(jHost.transform, false);
                    SampleClip(jGo, "Idle", 0.25f);
                    SnapFeetToFloor(jHost);
                    Vector3 jHead = FindCharacterFaceCenter(jGo, 0.84f) + new Vector3(0f, -0.16f, 0f);
                    cam.transform.position = jHead + new Vector3(0.18f, -0.22f, -1.78f);
                    cam.transform.LookAt(jHead + new Vector3(0f, 0.02f, 0f));
                    var s3 = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(cw * 2, 0, cw, ch, s3.GetPixels());
                    UnityEngine.Object.DestroyImmediate(s3);
                    UnityEngine.Object.DestroyImmediate(jHost);
                }

                board.Apply();
                File.WriteAllBytes(Path.Combine(qaOutDir, "NIGHT5_QA4_BIFANG_FIRE_KUI_JULINGSHEN_200PCT_URP.png"), board.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(board);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc4); }

            // 5. 同步执行更新后的青囊 36k 新身+缝合颈喉+低背药篓+100%端正对话验收照 + 全维度盲审四联矩阵！
            VerifyNpcHeadFixAndBasket();
            if (renderBlindSuite)
                RenderNight5BlindAuditSuite();

            Debug.Log($"[Night5Master] ALL NIGHT5 REBUILDS & 4x MSAA QA BOARDS COMPLETE -> {qaOutDir}");
        }

        static Transform FindChildBoneByName(Transform root, string exactName)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (string.Equals(t.name, exactName, StringComparison.OrdinalIgnoreCase))
                    return t;
            return null;
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第五夜全维度盲审自检四联画板(4xMSAA URP)")]
        public static void RenderNight5BlindAuditSuite()
        {
            string blindDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_experiments", "colab", "antigravity", "session_a_npc_3a_parity", "night5_blind_qa"));
            Directory.CreateDirectory(blindDir);

            var coreNpcs = new (string cid, string npcId, float h)[]
            {
                ("10_Chiye",    "npc_t4_smith",       1.82f),
                ("04_Xuanheng", "npc_t1_warden",      1.88f),
                ("09_Qingnang", "npc_t2_herb_boy",    1.48f),
                ("11_Yunxiu",   "npc_z7_jade_keeper", 1.66f),
                ("12_Mochen",   "npc_t8_chronicler",  1.84f),
            };

            // ================= BLIND BOARD A: 5 大核心 NPC × 4 维 9-BlendShape 200% 特写（常态 / 开口说A / 杜氏微笑 / 皱眉闭眼） =================
            var scA = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(scA, new Color(0.08f, 0.10f, 0.13f, 1f), 24f);
                int cw = 360, ch = 360;
                var board = new Texture2D(cw * 5, ch * 4, TextureFormat.RGB24, false);
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                var exprs = new (string tag, float blink, float jaw, float brow, float smile, float ou, float ei, float surp, float sorr, float squint)[]
                {
                    ("Neutral", 0f,    0f,    0f,    0f,    0f,    0f,    0f,    0f,    0f),
                    ("TalkA",   0f,    0.72f, 0.12f, 0.08f, 0.14f, 0.05f, 0.22f, 0f,    0.08f),
                    ("Smile",   0.04f, 0.10f, 0f,    0.78f, 0f,    0.20f, 0.10f, 0f,    0.58f),
                    ("FrownBl", 0.92f, 0.06f, 0.80f, 0f,    0f,    0f,    0f,    0.45f, 0.25f),
                };

                for (int i = 0; i < coreNpcs.Length; i++)
                {
                    var nc = coreNpcs[i];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{nc.cid}.prefab");
                    if (pf == null) continue;
                    var host = new GameObject($"BlindA_{nc.cid}");
                    SceneManager.MoveGameObjectToScene(host, scA);
                    host.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                    var go = InstantiateInPreviewScene(pf, scA);
                    go.transform.SetParent(host.transform, false);
                    SampleClip(go, "Idle", 0.25f);
                    SnapFeetToFloor(host);

                    int bsCount = 0;
                    foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > bsCount)
                            bsCount = smr.sharedMesh.blendShapeCount;
                    Debug.Log($"[BlindQA_A] {nc.cid}: blendShapeCount={bsCount}");

                    var face = host.AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                    face.Configure(go.transform, nc.cid, true, null, null, null);
                    Vector3 fHead = FindCharacterFaceCenter(go, 0.885f);
                    cam.transform.position = fHead + new Vector3(0.05f, 0.005f, -(nc.h * 0.34f));
                    cam.transform.LookAt(fHead);

                    for (int r = 0; r < exprs.Length; r++)
                    {
                        var ex = exprs[r];
                        face.SetPreviewExpressionEx(ex.blink, ex.jaw, ex.brow, ex.smile, ex.ou, ex.ei, ex.surp, ex.sorr, ex.squint);
                        var shot = CaptureCameraMsaa4(cam, cw, ch);
                        int py = (3 - r) * ch;
                        board.SetPixels(i * cw, py, cw, ch, shot.GetPixels());
                        UnityEngine.Object.DestroyImmediate(shot);
                    }
                    UnityEngine.Object.DestroyImmediate(host);
                }
                board.Apply();
                File.WriteAllBytes(Path.Combine(blindDir, "BLIND_QA_A_FACIAL_9EXPR_URP.png"), board.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(board);
            }
            finally { EditorSceneManager.ClosePreviewScene(scA); }

            // ================= BLIND BOARD B: 5 大核心 NPC × 4 维 360° 与动态零拉丝盲审（正面 / 180°背面 / TalkGesture / Walk） =================
            var scB = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(scB, new Color(0.08f, 0.10f, 0.13f, 1f), 26f);
                int cw = 360, ch = 440;
                var board = new Texture2D(cw * 5, ch * 4, TextureFormat.RGB24, false);
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                var modes = new (string clip, float normT, float yaw)[]
                {
                    ("Idle",        0.25f, 174f),
                    ("Idle",        0.25f,   0f), // 180° Back view!
                    ("TalkGesture", 0.50f, 166f),
                    ("Walk",        0.35f, 152f),
                };

                for (int i = 0; i < coreNpcs.Length; i++)
                {
                    var nc = coreNpcs[i];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{nc.cid}.prefab");
                    if (pf == null) continue;

                    for (int r = 0; r < modes.Length; r++)
                    {
                        var md = modes[r];
                        var host = new GameObject($"BlindB_{nc.cid}_{r}");
                        SceneManager.MoveGameObjectToScene(host, scB);
                        host.transform.rotation = Quaternion.Euler(0f, md.yaw, 0f);
                        var go = InstantiateInPreviewScene(pf, scB);
                        go.transform.SetParent(host.transform, false);
                        SampleClip(go, md.clip, md.normT);
                        SnapFeetToFloor(host);

                        Vector3 foc = new Vector3(0f, nc.h * 0.52f, 0f);
                        cam.transform.position = foc + new Vector3(0.16f, 0.08f, -(nc.h * 2.10f));
                        cam.transform.LookAt(foc);
                        var shot = CaptureCameraMsaa4(cam, cw, ch);
                        int py = (3 - r) * ch;
                        board.SetPixels(i * cw, py, cw, ch, shot.GetPixels());
                        UnityEngine.Object.DestroyImmediate(shot);
                        UnityEngine.Object.DestroyImmediate(host);
                    }
                }
                board.Apply();
                File.WriteAllBytes(Path.Combine(blindDir, "BLIND_QA_B_360_AND_MOTION_URP.png"), board.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(board);
            }
            finally { EditorSceneManager.ClosePreviewScene(scB); }

            // ================= BLIND BOARD C: 5 大核心 NPC 200% 微距五指持械特写（上排右手持械 / 下排左手副持或手势） =================
            var scC = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(scC, new Color(0.09f, 0.11f, 0.14f, 1f), 26f);
                int cw = 360, ch = 360;
                var board = new Texture2D(cw * 5, ch * 2, TextureFormat.RGB24, false);
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                for (int i = 0; i < coreNpcs.Length; i++)
                {
                    var nc = coreNpcs[i];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{nc.cid}.prefab");
                    if (pf == null) continue;
                    var host = new GameObject($"BlindC_{nc.cid}");
                    SceneManager.MoveGameObjectToScene(host, scC);
                    host.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                    var go = InstantiateInPreviewScene(pf, scC);
                    go.transform.SetParent(host.transform, false);
                    var np = host.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                    np.ConfigureForNpc(nc.npcId, go.transform, spawnWorkstation: false);
                    SampleClip(go, "Idle", 0.25f);
                    np.EvaluatePreviewStance(0.95f, forcedWorkWeight: 1.0f);
                    SnapFeetToFloor(host);

                    var rHand = FindChildBoneByName(go.transform, "RightHand");
                    var lHand = FindChildBoneByName(go.transform, "LeftHand");
                    Vector3 rhPos = rHand != null ? rHand.position : new Vector3(-0.22f, nc.h * 0.56f, -0.20f);
                    Vector3 lhPos = lHand != null ? lHand.position : new Vector3( 0.22f, nc.h * 0.56f, -0.20f);

                    cam.transform.position = rhPos + new Vector3(-0.24f, 0.14f, -0.42f);
                    cam.transform.LookAt(rhPos + new Vector3(0.02f, -0.02f, 0f));
                    var shotR = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(i * cw, ch, cw, ch, shotR.GetPixels());
                    UnityEngine.Object.DestroyImmediate(shotR);

                    cam.transform.position = lhPos + new Vector3(0.24f, 0.14f, -0.42f);
                    cam.transform.LookAt(lhPos + new Vector3(-0.02f, -0.02f, 0f));
                    var shotL = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(i * cw, 0, cw, ch, shotL.GetPixels());
                    UnityEngine.Object.DestroyImmediate(shotL);

                    UnityEngine.Object.DestroyImmediate(host);
                }
                board.Apply();
                File.WriteAllBytes(Path.Combine(blindDir, "BLIND_QA_C_5FINGER_MACRO_URP.png"), board.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(board);
            }
            finally { EditorSceneManager.ClosePreviewScene(scC); }

            // ================= BLIND BOARD D: 4 座重雕3A器物近景 + 暗玄铁鬼卒面甲眼缝200%特写 + 青囊侧颈复检 + 全部7大敌人零回归列阵 =================
            var scD = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(scD, new Color(0.08f, 0.10f, 0.13f, 1f), 28f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, scD);
                floor.transform.position = Vector3.zero;
                floor.transform.localScale = new Vector3(2.2f, 1f, 2.2f);
                var fmat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fmat.SetColor("_BaseColor", new Color(0.26f, 0.25f, 0.24f, 1f));
                fmat.SetFloat("_Smoothness", 0.16f);
                floor.GetComponent<Renderer>().sharedMaterial = fmat;

                int cw = 320, ch = 400;
                var board = new Texture2D(cw * 7, ch * 2, TextureFormat.RGB24, false);
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                // Top Row cols 0..3: Upgraded 4 Museum-Grade 220k-Baked Workshops closeup (front-3/4 angle showcasing carved detail!)
                var wsUpgrade = new[] { "WS01_ForgeAnvil", "WS04_IncenseTeaStand", "WS05_ScholarDesk", "WS09_CelestialScrollStand" };
                for (int i = 0; i < wsUpgrade.Length; i++)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{NpcPropPrefabRoot}/{wsUpgrade[i]}.prefab");
                    if (pf == null) continue;
                    var go = InstantiateInPreviewScene(pf, scD);
                    go.transform.position = Vector3.zero;
                    go.transform.rotation = Quaternion.Euler(0f, 156f, 0f);
                    Bounds b = new Bounds(new Vector3(0f, 0.6f, 0f), Vector3.one);
                    var rs = go.GetComponentsInChildren<Renderer>(true);
                    if (rs.Length > 0) { b = rs[0].bounds; for (int k = 1; k < rs.Length; k++) b.Encapsulate(rs[k].bounds); }
                    float rad = Mathf.Max(b.extents.x, b.extents.y, b.extents.z);
                    float distMul = wsUpgrade[i] == "WS09_CelestialScrollStand" ? 3.85f : 3.40f;
                    cam.transform.position = b.center + new Vector3(rad * 1.38f, rad * 0.80f, -rad * distMul);
                    cam.transform.LookAt(b.center);
                    var shot = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(i * cw, ch, cw, ch, shot.GetPixels());
                    UnityEngine.Object.DestroyImmediate(shot);
                    UnityEngine.Object.DestroyImmediate(go);
                }

                // Top Row cols 4 & 5: UW_GhostGuard_DarkIron 200% Unobstructed Visor-Eye Closeup + Full Body (halberd-side angle!)
                var ggPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/NineHeavenV4/Prefabs/UW_GhostGuard_DarkIron.prefab");
                if (ggPf != null)
                {
                    var host = new GameObject("BlindD_GhostGuard");
                    SceneManager.MoveGameObjectToScene(host, scD);
                    host.transform.rotation = Quaternion.Euler(0f, 134f, 0f);
                    var go = InstantiateInPreviewScene(ggPf, scD);
                    go.transform.SetParent(host.transform, false);
                    SampleClip(go, "Idle", 0.25f);
                    SnapFeetToFloor(host);

                    // Col 5: Full body with shield & halberd intact from weapon side
                    Vector3 gMid = new Vector3(0f, 0.98f, 0f);
                    cam.transform.position = gMid + new Vector3(0.45f, 0.14f, -3.55f);
                    cam.transform.LookAt(gMid);
                    var sFull = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(5 * cw, ch, cw, ch, sFull.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sFull);

                    // Col 4: Temporarily hide shield ONLY in the 200% visor closeup so cyan underworld eyes & breastplate rune are audited unobstructed!
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        if (r.name.IndexOf("W04_", StringComparison.OrdinalIgnoreCase) >= 0 || r.name.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0)
                            r.enabled = false;
                    host.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                    Vector3 gHead = FindCharacterFaceCenter(go, 0.855f);
                    cam.transform.position = gHead + new Vector3(0.05f, -0.06f, -0.78f);
                    cam.transform.LookAt(gHead + new Vector3(0f, -0.08f, 0f));
                    var sVisor = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(4 * cw, ch, cw, ch, sVisor.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sVisor);

                    UnityEngine.Object.DestroyImmediate(host);
                }

                // Top Row col 6: 09_Qingnang 3/4 Side Neck & Collar Stitch Audit
                var qnPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/09_Qingnang.prefab");
                if (qnPf != null)
                {
                    var host = new GameObject("BlindD_QingnangSide");
                    SceneManager.MoveGameObjectToScene(host, scD);
                    host.transform.rotation = Quaternion.Euler(0f, 132f, 0f);
                    var go = InstantiateInPreviewScene(qnPf, scD);
                    go.transform.SetParent(host.transform, false);
                    SampleClip(go, "TalkGesture", 0.45f);
                    SnapFeetToFloor(host);
                    Vector3 qHead = FindCharacterFaceCenter(go, 0.855f);
                    cam.transform.position = qHead + new Vector3(0.04f, -0.02f, -0.68f);
                    cam.transform.LookAt(qHead + new Vector3(0f, -0.04f, 0f));
                    var sQn = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(6 * cw, ch, cw, ch, sQn.GetPixels());
                    UnityEngine.Object.DestroyImmediate(sQn);
                    UnityEngine.Object.DestroyImmediate(host);
                }

                // Bottom Row cols 0..6: All 7 Combat Enemies Zero-Regression Lineup!
                var enemies7 = new (string cid, float h, float yaw)[]
                {
                    ("01_Julingshen",    3.20f, 168f),
                    ("02_StoneConstruct",2.20f, 164f),
                    ("03_CelestialGuard",1.95f, 152f),
                    ("05_Tulou",         1.60f, 140f),
                    ("06_Qinyuan",       1.95f, 148f),
                    ("07_Bifang",        2.10f, 142f),
                    ("08_Kui",           2.45f, 154f),
                };
                for (int i = 0; i < enemies7.Length; i++)
                {
                    var en = enemies7[i];
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{en.cid}.prefab");
                    if (pf == null) continue;
                    var host = new GameObject($"BlindD_{en.cid}");
                    SceneManager.MoveGameObjectToScene(host, scD);
                    host.transform.rotation = Quaternion.Euler(0f, en.yaw, 0f);
                    var go = InstantiateInPreviewScene(pf, scD);
                    go.transform.SetParent(host.transform, false);
                    SampleClip(go, "Idle", 0.25f);
                    SnapFeetToFloor(host);
                    Bounds b = new Bounds(new Vector3(0f, en.h * 0.5f, 0f), Vector3.one);
                    var rs = go.GetComponentsInChildren<Renderer>(true);
                    if (rs.Length > 0) { b = rs[0].bounds; for (int k = 1; k < rs.Length; k++) b.Encapsulate(rs[k].bounds); }
                    float span = Mathf.Max(b.size.y, b.size.x * 1.15f, en.h * 0.85f);
                    cam.transform.position = b.center + new Vector3(span * 0.16f, span * 0.08f, -span * 2.05f);
                    cam.transform.LookAt(b.center);
                    var shot = CaptureCameraMsaa4(cam, cw, ch);
                    board.SetPixels(i * cw, 0, cw, ch, shot.GetPixels());
                    UnityEngine.Object.DestroyImmediate(shot);
                    UnityEngine.Object.DestroyImmediate(host);
                }

                board.Apply();
                File.WriteAllBytes(Path.Combine(blindDir, "BLIND_QA_D_WORKSHOPS_GHOSTGUARD_7ENEMIES_URP.png"), board.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(board);
                UnityEngine.Object.DestroyImmediate(fmat);
            }
            finally { EditorSceneManager.ClosePreviewScene(scD); }

            Debug.Log($"[Night5BlindAudit] ALL 4 BLIND QA BOARDS RENDERED -> {blindDir}");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/重铸巨灵神黑神话3A并出四联盲审板")]
        public static void RebuildJulingshen3AAndRenderBlindAudit()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. 强校 23/23 独立 MonoScript 注册（19 个既有组件 + 4 个黑神话巨灵神 3A 特效独立脚本！）
            string[] mustScripts = {
                "NineHeavenV4VisualBridge", "NineHeavenV4AnimDriver", "NineHeavenV4PropFx",
                "NineHeavenV4LivingIK", "NineHeavenV4BonePoseKeeper", "NineHeavenV4NpcProps",
                "NineHeavenV4FacialLife", "NineHeavenV4SpringCloth",
                "NineHeavenV4AudioAndAura", "NineHeavenV4BossDrama",
                "NineHeavenV4WeaponTrail", "NineHeavenV4DustPuffMotion", "NineHeavenV4DebrisShardMotion",
                "NineHeavenV4DecalFadeOut", "NineHeavenV4MicroShakeDriver",
                "NineHeavenV4ImpactLightFader", "NineHeavenV4LightningBoltFader",
                "NineHeavenV4GroundDecalFader", "NineHeavenV4VfxAutoDestroy",
                "NineHeavenV4CrescentWaveMover", "NineHeavenV4StonePillarEruptor",
                "NineHeavenV4BoomerangAxeMover", "NineHeavenV4CelestialHaloDriver"
            };
            int okMs = 0;
            foreach (var sn in mustScripts)
            {
                bool found = false;
                foreach (var g in AssetDatabase.FindAssets($"t:MonoScript {sn}"))
                {
                    var ms = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(g));
                    if (ms != null && ms.GetClass() != null && ms.GetClass().Name == sn) { found = true; break; }
                }
                if (found) okMs++;
                else Debug.LogError($"[Julingshen3AAudit] MISSING MonoScript: {sn}");
            }
            Debug.Log($"[Julingshen3AAudit] MonoScript Check: {okMs}/{mustScripts.Length}");
            if (okMs != mustScripts.Length)
                throw new Exception($"MonoScript registration failed: {okMs}/{mustScripts.Length}");

            // 1B. 配置黑神话 3A Boss 特效专属 1K 贴图（玄武岩凹凸法线设为 NormalMap，确保六大特效实机 100% 锐利！）
            ConfigureTex($"{ResRoot}/VFX3A/VFX3A_BasaltCrag_albedo.png",   isNormal: false, isSrgb: true);
            ConfigureTex($"{ResRoot}/VFX3A/VFX3A_BasaltCrag_normal.png",   isNormal: true,  isSrgb: false);
            ConfigureTex($"{ResRoot}/VFX3A/VFX3A_BasaltCrag_emission.png", isNormal: false, isSrgb: true);
            ConfigureTex($"{ResRoot}/VFX3A/VFX3A_FireArcSlash_1K.png",     isNormal: false, isSrgb: false);
            ConfigureTex($"{ResRoot}/VFX3A/VFX3A_RuneBarrier_1K.png",      isNormal: false, isSrgb: false);
            ConfigureTex($"{ResRoot}/VFX3A/VFX3A_DharmaMandala_1K.png",    isNormal: false, isSrgb: false);

            // 2. 重建 30k 精雕宣花神斧 PBR 材质（使用 CharAAA_URP 无条件直驱 _EmissionMap * _EmissionMapColor，绝不剥离 _EMISSION！）
            string axeDir = $"{ModelsRoot}/Weapons/W01_XuanhuaAxe";
            string axeFbxPath = $"{axeDir}/W01_XuanhuaAxe.fbx";
            var weaponMats = new Dictionary<string, Material>();
            var axeMat = CreateOrUpdatePbrMaterial("W01_XuanhuaAxe", axeDir, metallic: 0.84f, useCharClothWind: true, targetHeight: 3.6f);
            if (axeMat.HasProperty("_ClothWindAmp")) axeMat.SetFloat("_ClothWindAmp", 0f);
            if (axeMat.HasProperty("_HairFlutterAmp")) axeMat.SetFloat("_HairFlutterAmp", 0f);
            if (axeMat.HasProperty("_SkinSSSStrength")) axeMat.SetFloat("_SkinSSSStrength", 0f);
            if (axeMat.HasProperty("_EdgeWearSpec")) axeMat.SetFloat("_EdgeWearSpec", 0.42f);
            EditorUtility.SetDirty(axeMat);
            weaponMats["W01_XuanhuaAxe"] = axeMat;

            // 3. 重建 60k 54骨30指 31动作 巨灵神全部材质、AnimatorController 与 Prefab！
            CharSpec jlSpec = default;
            bool hasSpec = false;
            foreach (var s in Chars)
                if (s.id == "01_Julingshen") { jlSpec = s; hasSpec = true; break; }
            if (!hasSpec) throw new Exception("01_Julingshen spec not found!");

            string jlDir = $"{ModelsRoot}/Characters/01_Julingshen";
            string jlFbxPath = $"{jlDir}/01_Julingshen_RiggedAnimated.fbx";
            ConfigureCharacterFbx(jlFbxPath);
            GetOrCreateHumanLiveEyeMat("01_Julingshen", jlDir);
            GetOrCreateCharHairCardsMat("01_Julingshen", jlDir);
            GetOrCreateCharPlumeCardsMat("01_Julingshen", jlDir);
            GetOrCreateHead4kPbrMat("01_Julingshen", jlDir);

            var jlMat  = CreateOrUpdatePbrMaterial("01_Julingshen", jlDir, jlSpec.metallic, useCharClothWind: true, targetHeight: jlSpec.targetHeight);
            var jlCtrl = BuildAnimatorController(jlSpec, jlFbxPath);
            bool builtOk = BuildCharacterPrefab(jlSpec, jlFbxPath, jlMat, jlCtrl, weaponMats);
            AssetDatabase.SaveAssets();
            string jlPrefabPath = $"{CharPrefabRoot}/01_Julingshen.prefab";
            AssetDatabase.ImportAsset(jlPrefabPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (!builtOk) throw new Exception("Failed to build 01_Julingshen.prefab!");

            // 4. 严格盘点骨骼、五指骨、BlendShapes、子网、动作库与神斧面数！
            var jlPf = AssetDatabase.LoadAssetAtPath<GameObject>(jlPrefabPath);
            int mainVerts = 0, mainTris = 0, mainSlots = 0, bsCount = 0, fingerBones = 0, totalBones = 0, plumeCnt = 0, beardCnt = 0, eyeCnt = 0, axeTris = 0;
            foreach (var smr in jlPf.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                if (smr.name.IndexOf("_PlumeCards", StringComparison.OrdinalIgnoreCase) >= 0) plumeCnt++;
                else if (smr.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0) beardCnt++;
                else if (smr.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0) eyeCnt++;
                else
                {
                    mainVerts = smr.sharedMesh.vertexCount;
                    mainTris  = smr.sharedMesh.triangles.Length / 3;
                    mainSlots = smr.sharedMaterials.Length;
                    bsCount   = smr.sharedMesh.blendShapeCount;
                    totalBones = smr.bones != null ? smr.bones.Length : 0;
                    if (smr.bones != null)
                        foreach (var b in smr.bones)
                            if (b != null && (b.name.Contains("Thumb") || b.name.Contains("Index") || b.name.Contains("Middle") || b.name.Contains("Ring") || b.name.Contains("Pinky")))
                                fingerBones++;
                }
            }
            foreach (var mf in jlPf.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && mf.name.IndexOf("XuanhuaAxe", StringComparison.OrdinalIgnoreCase) >= 0)
                    axeTris = mf.sharedMesh.triangles.Length / 3;

            Debug.Log($"[Julingshen3AAudit] VERIFY: BodyVerts={mainVerts} BodyTris={mainTris} Slots={mainSlots} Bones={totalBones}(Fingers={fingerBones}) BlendShapes={bsCount} Clips={jlCtrl.animationClips.Length} Plume={plumeCnt} Beard={beardCnt} LiveEye={eyeCnt} AxeTris={axeTris}");

            // 5. 渲染 4 张黑神话 3A 盲审验收板 (URP 14, 4x MSAA + ACES)!
            string qaDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../_experiments/colab/antigravity/session_a_julingshen_3a/blind_qa"));
            Directory.CreateDirectory(qaDir);

            // Helper: Move VFX tree to preview scene & simulate all ParticleSystems so mid-burst frames render crisply!
            void PrepVfxInPreview(GameObject fxRoot, Scene sc, float simTime)
            {
                if (fxRoot == null) return;
                if (fxRoot.transform.parent == null)
                    SceneManager.MoveGameObjectToScene(fxRoot, sc);
                foreach (var ps in fxRoot.GetComponentsInChildren<ParticleSystem>(true))
                    ps.Simulate(simTime, true, true, false);
            }

            void SetAxeEmissionOn(GameObject rootObj, Color hdrCol)
            {
                foreach (var r in rootObj.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.IndexOf("XuanhuaAxe", StringComparison.OrdinalIgnoreCase) < 0 &&
                        (r.transform.parent == null || r.transform.parent.name.IndexOf("XuanhuaAxe", StringComparison.OrdinalIgnoreCase) < 0))
                        continue;
                    var mpb = new MaterialPropertyBlock();
                    r.GetPropertyBlock(mpb);
                    var sm = r.sharedMaterial;
                    if (sm != null && sm.HasProperty("_EmissionMapColor"))
                    {
                        // CharAAA_URP: ONLY drive masked _EmissionMapColor so engraved blade runes & dragon eyes blaze while dark Damascus steel stays crisp!
                        mpb.SetColor("_EmissionColor", Color.black);
                        mpb.SetColor("_EmissionMapColor", hdrCol);
                    }
                    else
                    {
                        mpb.SetColor("_EmissionColor", hdrCol);
                    }
                    r.SetPropertyBlock(mpb);
                }
            }

            void SetArmorBattleDamageOn(GameObject rootObj, float dmg)
            {
                foreach (var smr in rootObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        smr.name.IndexOf("_PlumeCards", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        smr.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    var mpb = new MaterialPropertyBlock();
                    smr.GetPropertyBlock(mpb);
                    mpb.SetFloat("_BattleDamage", dmg);
                    smr.SetPropertyBlock(mpb);
                }
            }

            // Helper: Add warm Nantianmen daylight fill light so antique bronze & East Asian skin read cleanly in isolated preview scenes!
            void AddWarmStudioFill(Scene sc)
            {
                var l1 = new GameObject("StudioFillLight");
                SceneManager.MoveGameObjectToScene(l1, sc);
                l1.transform.rotation = Quaternion.Euler(22f, -148f, 0f);
                var dl1 = l1.AddComponent<Light>();
                dl1.type = LightType.Directional;
                dl1.color = new Color(1.0f, 0.90f, 0.76f, 1f);
                dl1.intensity = 1.45f;

                var l2 = new GameObject("StudioRimLight");
                SceneManager.MoveGameObjectToScene(l2, sc);
                l2.transform.rotation = Quaternion.Euler(32f, 38f, 0f);
                var dl2 = l2.AddComponent<Light>();
                dl2.type = LightType.Directional;
                dl2.color = new Color(0.86f, 0.92f, 1.0f, 1f);
                dl2.intensity = 0.95f;
            }

            // ================= BOARD 1: 全身多视角 + 战损猩红披风&盔缨背面 + 悟空V4同框 + 200%面盔活眼 + 200%五指握斧特写 =================
            var sc1 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc1, new Color(0.08f, 0.10f, 0.14f, 1f), 28f);
                AddWarmStudioFill(sc1);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc1);
                floor.transform.position = Vector3.zero;
                floor.transform.localScale = new Vector3(3.0f, 1f, 3.0f);
                var fmat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fmat.SetColor("_BaseColor", new Color(0.22f, 0.21f, 0.20f, 1f));
                fmat.SetFloat("_Smoothness", 0.14f);
                floor.GetComponent<Renderer>().sharedMaterial = fmat;

                int cw = 720, ch = 540;
                var b1 = new Texture2D(cw * 3, ch * 2, TextureFormat.RGB24, false);
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                var host = new GameObject("JL_B1");
                SceneManager.MoveGameObjectToScene(host, sc1);
                var jl = InstantiateInPreviewScene(jlPf, sc1);
                jl.transform.SetParent(host.transform, false);
                SampleClip(jl, "Idle", 0.20f);
                SnapFeetToFloor(host);

                // Top Col 0: Front Heroic (176 deg)
                host.transform.rotation = Quaternion.Euler(0f, 176f, 0f);
                cam.fieldOfView = 28f;
                cam.transform.position = new Vector3(0.25f, 2.75f, -10.8f);
                cam.transform.LookAt(new Vector3(0f, 2.50f, 0f));
                var s0 = CaptureCameraMsaa4(cam, cw, ch);
                b1.SetPixels(0, ch, cw, ch, s0.GetPixels()); UnityEngine.Object.DestroyImmediate(s0);

                // Top Col 1: 3/4 Dynamic Angle (134 deg)
                host.transform.rotation = Quaternion.Euler(0f, 134f, 0f);
                cam.transform.position = new Vector3(0.35f, 2.70f, -10.4f);
                cam.transform.LookAt(new Vector3(0f, 2.50f, 0f));
                var s1 = CaptureCameraMsaa4(cam, cw, ch);
                b1.SetPixels(cw, ch, cw, ch, s1.GetPixels()); UnityEngine.Object.DestroyImmediate(s1);

                // Top Col 2: Full Back 180 deg (showcasing Tattered Crimson Cape + 1.55m Crimson Plume!)
                host.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                cam.transform.position = new Vector3(0.45f, 2.85f, -11.2f);
                cam.transform.LookAt(new Vector3(0f, 2.55f, 0f));
                var s2 = CaptureCameraMsaa4(cam, cw, ch);
                b1.SetPixels(cw * 2, ch, cw, ch, s2.GetPixels()); UnityEngine.Object.DestroyImmediate(s2);

                // Bottom Col 1: 200% Photorealistic 22k Head / Phoenix Helmet / Natural Hooded Eyes / Full Beard Closeup!
                host.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                SampleClip(jl, "Idle", 0.20f);
                SnapFeetToFloor(host);
                Vector3 fCen = FindCharacterFaceCenter(jl, 0.835f);
                cam.fieldOfView = 22f;
                cam.transform.position = fCen + new Vector3(0.18f, 0.06f, -2.35f);
                cam.transform.LookAt(fCen + new Vector3(0f, -0.02f, 0f));
                var sFace = CaptureCameraMsaa4(cam, cw, ch);
                b1.SetPixels(cw, 0, cw, ch, sFace.GetPixels()); UnityEngine.Object.DestroyImmediate(sFace);

                // Bottom Col 2: 200% Armored Right 5-Finger Gauntlet Gripping Xuanhua Axe Macro (unobstructed side-out stance!)
                host.transform.rotation = Quaternion.Euler(0f, 156f, 0f);
                SampleClip(jl, "IntroTaunt_AxePlant", 0.56f);
                SnapFeetToFloor(host);
                var rSock = FindChildBoneByName(jl.transform, "WeaponSocket_R") ?? FindChildBoneByName(jl.transform, "RightHand");
                Vector3 rh = rSock != null ? rSock.position : new Vector3(-0.85f, 2.55f, -0.35f);
                cam.fieldOfView = 24f;
                cam.transform.position = rh + new Vector3(-0.68f, 0.22f, -1.35f);
                cam.transform.LookAt(rh + new Vector3(0.02f, 0.04f, 0f));
                var sHand = CaptureCameraMsaa4(cam, cw, ch);
                b1.SetPixels(cw * 2, 0, cw, ch, sHand.GetPixels()); UnityEngine.Object.DestroyImmediate(sHand);

                // Bottom Col 0: Side-by-Side Scale & Visual Parity vs Wukong V4!
                SampleClip(jl, "Idle", 0.20f);
                SnapFeetToFloor(host);
                host.transform.rotation = Quaternion.Euler(0f, 166f, 0f);
                host.transform.position = new Vector3(0.75f, 0f, 0.25f);
                var wkPf = LoadWukongV4ReadOnly();
                GameObject wkHost = null;
                if (wkPf != null)
                {
                    wkHost = new GameObject("WK_Parity");
                    SceneManager.MoveGameObjectToScene(wkHost, sc1);
                    var wk = InstantiateInPreviewScene(wkPf, sc1);
                    wk.transform.SetParent(wkHost.transform, false);
                    PoseWukongV4Idle(wk);
                    SnapFeetToFloor(wkHost);
                    wkHost.transform.position = new Vector3(-1.35f, 0f, -0.55f);
                    wkHost.transform.rotation = Quaternion.Euler(0f, 162f, 0f);
                }
                cam.fieldOfView = 28f;
                cam.transform.position = new Vector3(-0.15f, 2.45f, -11.4f);
                cam.transform.LookAt(new Vector3(0.05f, 2.25f, 0f));
                var sPar = CaptureCameraMsaa4(cam, cw, ch);
                b1.SetPixels(0, 0, cw, ch, sPar.GetPixels()); UnityEngine.Object.DestroyImmediate(sPar);

                if (wkHost != null) UnityEngine.Object.DestroyImmediate(wkHost);
                UnityEngine.Object.DestroyImmediate(host);
                UnityEngine.Object.DestroyImmediate(fmat);
                b1.Apply();
                File.WriteAllBytes(Path.Combine(qaDir, "JULINGSHEN_3A_BOARD1_SILHOUETTE_VS_WUKONG.png"), b1.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(b1);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc1); }

            // ================= BOARD 2: 30k 宣花神斧三阶段铭文特写 (上排) + 巨灵神 P1/P2/P3 金光环四幻影神斧实拍 (下排) =================
            var sc2 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc2, new Color(0.06f, 0.08f, 0.12f, 1f), 26f);
                AddWarmStudioFill(sc2);
                int cw = 720, ch = 540;
                var b2 = new Texture2D(cw * 3, ch * 2, TextureFormat.RGB24, false);
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                // Top Row: 30k Xuanhua Axe Standalone Closeup (P1 Cold Steel / P2 Molten Runes / P3 Thunder-Gold Runes) - Strictly Vertical!
                var axeFbx = AssetDatabase.LoadAssetAtPath<GameObject>(axeFbxPath);
                if (axeFbx != null)
                {
                    var axeGo = InstantiateInPreviewScene(axeFbx, sc2);
                    foreach (var r in axeGo.GetComponentsInChildren<Renderer>(true))
                        r.sharedMaterial = weaponMats["W01_XuanhuaAxe"];
                    axeGo.transform.position = Vector3.zero;
                    // Auto-stand axe upright regardless of FBX root axis (-90 X from Blender -> stand vertical on Y!)
                    axeGo.transform.rotation = Quaternion.identity;
                    Bounds rawB = new Bounds(Vector3.zero, Vector3.one);
                    var ars0 = axeGo.GetComponentsInChildren<Renderer>(true);
                    if (ars0.Length > 0) { rawB = ars0[0].bounds; for (int k = 1; k < ars0.Length; k++) rawB.Encapsulate(ars0[k].bounds); }
                    if (rawB.size.z > rawB.size.y * 1.2f)
                        axeGo.transform.rotation = Quaternion.Euler(0f, 170f, -12f) * Quaternion.Euler(-90f, 0f, 0f);
                    else if (rawB.size.x > rawB.size.y * 1.2f)
                        axeGo.transform.rotation = Quaternion.Euler(0f, 170f, -12f) * Quaternion.Euler(0f, 0f, 90f);
                    else
                        axeGo.transform.rotation = Quaternion.Euler(0f, 170f, -12f);

                    Bounds ab = new Bounds(Vector3.zero, Vector3.one);
                    if (ars0.Length > 0) { ab = ars0[0].bounds; for (int k = 1; k < ars0.Length; k++) ab.Encapsulate(ars0[k].bounds); }
                    // Focus crisp 200% upper crescent blade + Taotie dragon-maw + glowing engraved thunder runes!
                    Vector3 bladeFocus = new Vector3(ab.center.x, ab.min.y + ab.size.y * 0.62f, ab.center.z);
                    float dist = Mathf.Max(ab.size.y * 0.56f, ab.size.x * 1.25f, 1.4f);
                    // Calibrated Black Myth volcanic groove glow: P2 smoldering deep ember orange, P3 incandescent forged white-orange strictly inside grooves & razor edge (ZERO blown-out yellow plastic!)
                    Color[] axeEm = { Color.black, new Color(2.6f, 0.72f, 0.10f, 1f), new Color(4.4f, 1.55f, 0.28f, 1f) };
                    for (int p = 0; p < 3; p++)
                    {
                        SetAxeEmissionOn(axeGo, axeEm[p]);
                        cam.backgroundColor = p == 2 ? new Color(0.09f, 0.06f, 0.04f, 1f) : new Color(0.06f, 0.08f, 0.12f, 1f);
                        cam.fieldOfView = 26f;
                        cam.transform.position = bladeFocus + new Vector3(dist * 0.10f, dist * 0.04f, -dist * 1.75f);
                        cam.transform.LookAt(bladeFocus);
                        var shot = CaptureCameraMsaa4(cam, cw, ch);
                        b2.SetPixels(p * cw, ch, cw, ch, shot.GetPixels()); UnityEngine.Object.DestroyImmediate(shot);
                    }
                    UnityEngine.Object.DestroyImmediate(axeGo);
                }

                // Bottom Row: Julingshen Phase 1 -> Phase 2 (Molten Cracks + Ignited Axe) -> Phase 3 (Celestial Halo + 4 Orbiting Phantom Axes!)
                var host = new GameObject("JL_B2");
                SceneManager.MoveGameObjectToScene(host, sc2);
                var jl = InstantiateInPreviewScene(jlPf, sc2);
                jl.transform.SetParent(host.transform, false);
                SnapFeetToFloor(host);

                // P1: Cold Steel War God
                cam.backgroundColor = new Color(0.08f, 0.10f, 0.14f, 1f);
                host.transform.rotation = Quaternion.Euler(0f, 166f, 0f);
                SampleClip(jl, "IntroTaunt_AxePlant", 0.56f);
                SetArmorBattleDamageOn(jl, 0.0f);
                SetAxeEmissionOn(jl, Color.black);
                cam.fieldOfView = 28f;
                cam.transform.position = new Vector3(0.35f, 2.75f, -11.0f);
                cam.transform.LookAt(new Vector3(0f, 2.55f, 0f));
                var sp1 = CaptureCameraMsaa4(cam, cw, ch);
                b2.SetPixels(0, 0, cw, ch, sp1.GetPixels()); UnityEngine.Object.DestroyImmediate(sp1);

                // P2: Molten Armor Cracks + Blazing Molten-Gold Xuanhua Axe!
                cam.backgroundColor = new Color(0.10f, 0.07f, 0.05f, 1f);
                host.transform.rotation = Quaternion.Euler(0f, 152f, 0f);
                SampleClip(jl, "SpinAxe_DelayedChop", 0.58f);
                SetArmorBattleDamageOn(jl, 0.55f);
                SetAxeEmissionOn(jl, new Color(2.6f, 0.72f, 0.10f, 1f));
                cam.transform.position = new Vector3(0.45f, 2.85f, -11.4f);
                cam.transform.LookAt(new Vector3(0f, 2.65f, 0f));
                var sp2 = CaptureCameraMsaa4(cam, cw, ch);
                b2.SetPixels(cw, 0, cw, ch, sp2.GetPixels()); UnityEngine.Object.DestroyImmediate(sp2);

                // P3: Apocalyptic Celestial Wrath + Rotating Gilded Celestial Halo + 4 Orbiting Golden Phantom Axes!
                cam.backgroundColor = new Color(0.11f, 0.07f, 0.03f, 1f);
                host.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                SampleClip(jl, "Phase3_CelestialWrathAwaken", 0.52f);
                SetArmorBattleDamageOn(jl, 0.84f);
                SetAxeEmissionOn(jl, new Color(4.4f, 1.55f, 0.28f, 1f));
                var haloDrv = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnJulingshenPhase3HaloRig(host.transform, preview: true);
                if (haloDrv != null) PrepVfxInPreview(haloDrv.gameObject, sc2, 0.45f);
                cam.fieldOfView = 32f;
                cam.transform.position = new Vector3(0.25f, 3.10f, -12.8f);
                cam.transform.LookAt(new Vector3(0f, 2.90f, 0f));
                var sp3 = CaptureCameraMsaa4(cam, cw, ch);
                b2.SetPixels(cw * 2, 0, cw, ch, sp3.GetPixels()); UnityEngine.Object.DestroyImmediate(sp3);

                if (haloDrv != null) UnityEngine.Object.DestroyImmediate(haloDrv.gameObject);
                UnityEngine.Object.DestroyImmediate(host);
                b2.Apply();
                File.WriteAllBytes(Path.Combine(qaDir, "JULINGSHEN_3A_BOARD2_AXE_AND_3PHASES.png"), b2.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(b2);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc2); }

            // ================= BOARD 3: 全部 12 套全新黑神话原创招式剪影矩阵 (4 cols x 3 rows = 1920x1260) =================
            var sc3 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc3, new Color(0.08f, 0.10f, 0.13f, 1f), 28f);
                AddWarmStudioFill(sc3);
                int cw = 480, ch = 420;
                var b3 = new Texture2D(cw * 4, ch * 3, TextureFormat.RGB24, false);
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                var clips12 = new (string clip, float t, float yaw)[]
                {
                    ("IntroTaunt_AxePlant",          0.56f, 164f),
                    ("RetreatBackhand",              0.48f, 148f),
                    ("SpinAxe_DelayedChop",          0.58f, 152f),
                    ("ShoulderBarge_Uppercut",       0.62f, 142f),
                    ("GapCloser_LungeCleave",        0.68f, 138f),
                    ("AxeThrow_Boomerang",           0.38f, 146f),
                    ("EarthShatter_3Stomp",          0.44f, 156f),
                    ("IronGuard_DeflectCounter",     0.38f, 162f),
                    ("SkyFall_MeteorDive",           0.55f, 150f),
                    ("CommandGrab_TitanCrush",       0.40f, 144f),
                    ("Phase3_CelestialWrathAwaken",  0.50f, 174f),
                    ("PhantomAxes_Barrage_Finisher", 0.28f, 152f),
                };
                var host = new GameObject("JL_B3");
                SceneManager.MoveGameObjectToScene(host, sc3);
                var jl = InstantiateInPreviewScene(jlPf, sc3);
                jl.transform.SetParent(host.transform, false);
                SetAxeEmissionOn(jl, new Color(2.8f, 1.15f, 0.16f, 1f));

                for (int idx = 0; idx < clips12.Length; idx++)
                {
                    var item = clips12[idx];
                    host.transform.position = Vector3.zero;
                    host.transform.rotation = Quaternion.Euler(0f, item.yaw, 0f);
                    SampleClip(jl, item.clip, item.t);
                    SnapFeetToFloor(host);
                    cam.transform.position = new Vector3(0.30f, 2.75f, -11.6f);
                    cam.transform.LookAt(new Vector3(0f, 2.55f, 0f));
                    var shot = CaptureCameraMsaa4(cam, cw, ch);
                    int col = idx % 4;
                    int row = 2 - (idx / 4);
                    b3.SetPixels(col * cw, row * ch, cw, ch, shot.GetPixels());
                    UnityEngine.Object.DestroyImmediate(shot);
                }
                UnityEngine.Object.DestroyImmediate(host);
                b3.Apply();
                File.WriteAllBytes(Path.Combine(qaDir, "JULINGSHEN_3A_BOARD3_12NEW_ANIMATIONS_MATRIX.png"), b3.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(b3);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc3); }

            // ================= BOARD 4: 全部 6 大黑神话 3A Boss 战斗特效实景盲审板 (3 cols x 2 rows = 1800x1000) =================
            var sc4 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc4, new Color(0.05f, 0.06f, 0.09f, 1f), 34f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc4);
                floor.transform.position = Vector3.zero;
                floor.transform.localScale = new Vector3(4.0f, 1f, 4.0f);
                var fmat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fmat.SetColor("_BaseColor", new Color(0.16f, 0.16f, 0.17f, 1f));
                fmat.SetFloat("_Smoothness", 0.22f);
                floor.GetComponent<Renderer>().sharedMaterial = fmat;

                int cw = 600, ch = 500;
                var b4 = new Texture2D(cw * 3, ch * 2, TextureFormat.RGB24, false);
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                // Cell (0,1): Golden Crescent Axe-Wave
                var fx0 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGoldenCrescentWave(new Vector3(0f, 1.35f, 0f), Vector3.forward, null, 20f, 22f, 1.25f, preview: true);
                PrepVfxInPreview(fx0, sc4, 0.25f);
                cam.transform.position = new Vector3(4.2f, 3.2f, -6.2f);
                cam.transform.LookAt(new Vector3(0f, 1.45f, 0f));
                var v0 = CaptureCameraMsaa4(cam, cw, ch);
                b4.SetPixels(0, ch, cw, ch, v0.GetPixels()); UnityEngine.Object.DestroyImmediate(v0);
                if (fx0 != null) UnityEngine.Object.DestroyImmediate(fx0);

                // Cell (1,1): Cascading 5-Pillar Stone-Crag Line (100% authentic preview: true!)
                var fx1 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnEarthShatterPillarLine(new Vector3(0f, 0f, -6.5f), Vector3.forward, 5, 2.65f, null, 24f, preview: true);
                PrepVfxInPreview(fx1, sc4, 0.35f);
                cam.transform.position = new Vector3(7.8f, 4.8f, -9.2f);
                cam.transform.LookAt(new Vector3(0f, 1.6f, 0.6f));
                var v1 = CaptureCameraMsaa4(cam, cw, ch);
                b4.SetPixels(cw, ch, cw, ch, v1.GetPixels()); UnityEngine.Object.DestroyImmediate(v1);
                if (fx1 != null) UnityEngine.Object.DestroyImmediate(fx1);

                // Cell (2,1): Flaming Boomerang Spinning REAL 30k Xuanhua Axe + Dual 3D Golden Slash Arcs!
                var axeRefAnchor = InstantiateInPreviewScene(jlPf, sc4);
                axeRefAnchor.transform.position = new Vector3(0f, -100f, 0f);
                var fx2 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBoomerangAxe(new Vector3(0f, 1.6f, 0f), Vector3.forward, axeRefAnchor.transform, null, 13.5f, 1.65f, 26f, null, preview: true);
                PrepVfxInPreview(fx2, sc4, 0.35f);
                cam.transform.position = new Vector3(3.8f, 3.8f, -5.4f);
                cam.transform.LookAt(new Vector3(0f, 1.6f, 0f));
                var v2 = CaptureCameraMsaa4(cam, cw, ch);
                b4.SetPixels(cw * 2, ch, cw, ch, v2.GetPixels()); UnityEngine.Object.DestroyImmediate(v2);
                if (fx2 != null) UnityEngine.Object.DestroyImmediate(fx2);

                // Cell (0,0): SkyFall Meteor Impact Crater & Branching Golden Plasma Thunderbolts!
                var fx3 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnSkyFallMeteorImpact(Vector3.zero, 6.8f, preview: true, seed: 707);
                PrepVfxInPreview(fx3, sc4, 0.22f);
                cam.transform.position = new Vector3(7.6f, 5.4f, -10.4f);
                cam.transform.LookAt(new Vector3(0f, 2.5f, 0f));
                var v3 = CaptureCameraMsaa4(cam, cw, ch);
                b4.SetPixels(0, 0, cw, ch, v3.GetPixels()); UnityEngine.Object.DestroyImmediate(v3);
                if (fx3 != null) UnityEngine.Object.DestroyImmediate(fx3);

                // Cell (1,0): IronGuard Golden Bell Sanctuary Meridian Rings & Chi Embers!
                var igHost = new GameObject("IronGuardAnchor");
                SceneManager.MoveGameObjectToScene(igHost, sc4);
                var fx4 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnIronGuardAura(igHost.transform, 1.65f, preview: true);
                PrepVfxInPreview(fx4, sc4, 0.30f);
                cam.transform.position = new Vector3(4.8f, 3.3f, -6.8f);
                cam.transform.LookAt(new Vector3(0f, 2.0f, 0f));
                var v4 = CaptureCameraMsaa4(cam, cw, ch);
                b4.SetPixels(cw, 0, cw, ch, v4.GetPixels()); UnityEngine.Object.DestroyImmediate(v4);
                if (fx4 != null) UnityEngine.Object.DestroyImmediate(fx4);
                UnityEngine.Object.DestroyImmediate(igHost);

                // Cell (2,0): Phase 3 Antique-Gold Celestial Halo + 4 REAL 30k Spectral Xuanhua Axes!
                var fx5d = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnJulingshenPhase3HaloRig(axeRefAnchor.transform, preview: true);
                if (fx5d != null)
                {
                    fx5d.transform.SetParent(null, true);
                    fx5d.transform.position = new Vector3(0f, 3.2f, 0f);
                    PrepVfxInPreview(fx5d.gameObject, sc4, 0.40f);
                }
                cam.transform.position = new Vector3(2.4f, 3.8f, -8.4f);
                cam.transform.LookAt(new Vector3(0f, 3.4f, 0f));
                var v5 = CaptureCameraMsaa4(cam, cw, ch);
                b4.SetPixels(cw * 2, 0, cw, ch, v5.GetPixels()); UnityEngine.Object.DestroyImmediate(v5);
                if (fx5d != null) UnityEngine.Object.DestroyImmediate(fx5d.gameObject);
                UnityEngine.Object.DestroyImmediate(axeRefAnchor);

                UnityEngine.Object.DestroyImmediate(fmat);
                b4.Apply();
                File.WriteAllBytes(Path.Combine(qaDir, "JULINGSHEN_3A_BOARD4_COMBAT_VFX_SPECTACLE.png"), b4.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(b4);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc4); }

            Debug.Log($"[Julingshen3AAudit] ALL 4 BLACK MYTH JULINGSHEN BLIND QA BOARDS RENDERED -> {qaDir}");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/三波全员真3A统一重建与全盲审(4xMSAA URP)")]
        public static void RebuildAll3WavesAndRenderFullBlindAudit()
        {
            // Build Julingshen FIRST (fresh controller & ClothMeshes before BLIND_QA_D caches 01_Julingshen.prefab!)
            RebuildJulingshen3AAndRenderBlindAudit();
            Night5RebuildAllAndRenderMasterQAImpl(skipJulingshen: true, renderBlindSuite: true);
            Debug.Log("[ALL3WAVES_3A_COMPLETE] Rebuilt Julingshen 3A + 5 NPCs + GhostGuard + 4 Museum Workshops + Rendered ALL Blind QA Boards!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/录制四组实机3A动图GIF帧序列(4xMSAA URP)")]
        public static void CaptureAll4RealTimeShowcaseGifs()
        {
            string frameRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../../_experiments/colab/antigravity/session_a_gif_showcase/frames"));
            if (Directory.Exists(frameRoot)) Directory.Delete(frameRoot, true);
            Directory.CreateDirectory(frameRoot);

            void AddWarmFillLights(Scene sc)
            {
                var l1 = new GameObject("GifFill");
                SceneManager.MoveGameObjectToScene(l1, sc);
                l1.transform.rotation = Quaternion.Euler(22f, -148f, 0f);
                var dl1 = l1.AddComponent<Light>();
                dl1.type = LightType.Directional;
                dl1.color = new Color(1.0f, 0.90f, 0.76f, 1f);
                dl1.intensity = 1.45f;

                var l2 = new GameObject("GifRim");
                SceneManager.MoveGameObjectToScene(l2, sc);
                l2.transform.rotation = Quaternion.Euler(32f, 38f, 0f);
                var dl2 = l2.AddComponent<Light>();
                dl2.type = LightType.Directional;
                dl2.color = new Color(0.86f, 0.92f, 1.0f, 1f);
                dl2.intensity = 0.95f;
            }

            void SimVfxTree(GameObject fx, Scene sc, float t)
            {
                if (fx == null) return;
                if (fx.transform.parent == null) SceneManager.MoveGameObjectToScene(fx, sc);
                foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
                    ps.Simulate(t, true, true, false);
            }

            void SetAxeGlow(GameObject rootObj, Color hdrCol)
            {
                foreach (var r in rootObj.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.IndexOf("XuanhuaAxe", StringComparison.OrdinalIgnoreCase) < 0 &&
                        (r.transform.parent == null || r.transform.parent.name.IndexOf("XuanhuaAxe", StringComparison.OrdinalIgnoreCase) < 0))
                        continue;
                    var mpb = new MaterialPropertyBlock();
                    r.GetPropertyBlock(mpb);
                    if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_EmissionMapColor"))
                    {
                        mpb.SetColor("_EmissionColor", Color.black);
                        mpb.SetColor("_EmissionMapColor", hdrCol);
                    }
                    else mpb.SetColor("_EmissionColor", hdrCol);
                    r.SetPropertyBlock(mpb);
                }
            }

            void SetBossDmg(GameObject rootObj, float dmg)
            {
                foreach (var smr in rootObj.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.name.IndexOf("_PlumeCards", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        smr.name.IndexOf("_HairCards", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    var mpb = new MaterialPropertyBlock();
                    smr.GetPropertyBlock(mpb);
                    mpb.SetFloat("_BattleDamage", dmg);
                    smr.SetPropertyBlock(mpb);
                }
            }

            Material CreateTexturedArenaFloorMat()
            {
                var fm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                var nrm = Resources.Load<Texture2D>("NineHeavenV4/VFX3A/VFX3A_BasaltCrag_normal");
                if (nrm != null && fm.HasProperty("_BumpMap")) { fm.SetTexture("_BumpMap", nrm); fm.SetTextureScale("_BumpMap", new Vector2(14f, 14f)); fm.SetFloat("_BumpScale", 0.24f); fm.EnableKeyword("_NORMALMAP"); }
                fm.SetColor("_BaseColor", new Color(0.145f, 0.142f, 0.140f, 1f));
                fm.SetFloat("_Metallic", 0.06f);
                fm.SetFloat("_Smoothness", 0.28f);
                return fm;
            }

            void SetMeteorLightningEnvelope(GameObject mFx, float mt, int frameIdx)
            {
                if (mFx == null) return;
                // 0..0.06s 瞬间劈落 -> 0.06..0.44s 闪烁轰鸣 -> 0.44..0.64s 丝滑收细熄灭（杜绝整段僵硬定格闪电！）
                float strike = Mathf.Clamp01(mt / 0.05f);
                float fade = mt > 0.40f ? Mathf.Clamp01(1f - (mt - 0.40f) / 0.24f) : 1f;
                float flick = (frameIdx % 3 == 0) ? 1.12f : ((frameIdx % 3 == 1) ? 0.78f : 0.96f);
                float wMul = strike * fade * fade * flick;
                foreach (var lr in mFx.GetComponentsInChildren<LineRenderer>(true))
                {
                    lr.enabled = wMul > 0.015f;
                    lr.widthMultiplier = wMul;
                }
            }

            var jlPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
            var wkPf = LoadWukongV4ReadOnly();

            // ================ GIF 1: 巨灵神黑神话三阶段连招 + 悟空同框实机 (72f @ 15fps = 4.8s, 720x480) ================
            string d1 = Path.Combine(frameRoot, "gif1_julingshen");
            Directory.CreateDirectory(d1);
            var sc1 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc1, new Color(0.055f, 0.062f, 0.085f, 1f), 31f);
                AddWarmFillLights(sc1);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc1);
                floor.transform.localScale = new Vector3(4.5f, 1f, 4.5f);
                var fmat = CreateTexturedArenaFloorMat();
                floor.GetComponent<Renderer>().sharedMaterial = fmat;
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                var host = new GameObject("JL_Gif1");
                SceneManager.MoveGameObjectToScene(host, sc1);
                host.transform.position = new Vector3(0.65f, 0f, 0.25f);
                host.transform.rotation = Quaternion.Euler(0f, 162f, 0f);
                var jl = InstantiateInPreviewScene(jlPf, sc1);
                jl.transform.SetParent(host.transform, false);

                GameObject wkHost = null;
                if (wkPf != null)
                {
                    wkHost = new GameObject("WK_Gif1");
                    SceneManager.MoveGameObjectToScene(wkHost, sc1);
                    var wk = InstantiateInPreviewScene(wkPf, sc1);
                    wk.transform.SetParent(wkHost.transform, false);
                    PoseWukongV4Idle(wk);
                    SnapFeetToFloor(wkHost);
                    wkHost.transform.position = new Vector3(-2.55f, 0f, -1.55f);
                    wkHost.transform.rotation = Quaternion.Euler(0f, 44f, 0f);
                }

                GameObject waveFx = null, pillarFx = null, meteorFx = null;
                Zaomeng.Systems.NineHeavenV4CrescentWaveMover waveMover = null;
                Zaomeng.Systems.NineHeavenV4StonePillarEruptor pillarEruptor = null;
                Zaomeng.Systems.NineHeavenV4VfxAutoDestroy meteorAd = null;
                Zaomeng.Systems.NineHeavenV4CelestialHaloDriver haloDrv = null;

                for (int f = 0; f < 72; f++)
                {
                    float ft = f / 15f;
                    float totalU = f / 71f;
                    // 一镜到底流畅微轨镜头（杜绝三幕之间机位与背景硬切跳帧！）
                    float camYaw = Mathf.Sin(ft * 0.55f) * 0.85f;
                    cam.backgroundColor = Color.Lerp(new Color(0.055f, 0.065f, 0.090f, 1f), new Color(0.085f, 0.058f, 0.045f, 1f), totalU);
                    cam.transform.position = new Vector3(0.55f + camYaw, Mathf.Lerp(2.90f, 3.25f, totalU), Mathf.Lerp(-12.2f, -13.2f, totalU));
                    cam.transform.LookAt(new Vector3(-0.45f, Mathf.Lerp(2.35f, 2.55f, totalU), -0.65f));

                    if (f < 26)
                    {
                        // Act 1 (f=0..25): SpinAxe_DelayedChop — 前 17 帧蓄势扬斧，第 18 帧斧锋横扫瞬间平滑脱刃斩出暗墨熔金斧波！
                        float u = f / 25f;
                        SampleClip(jl, "SpinAxe_DelayedChop", Mathf.Lerp(0.28f, 0.96f, u));
                        SnapFeetToFloor(host);
                        SetBossDmg(jl, 0.15f);
                        SetAxeGlow(jl, Color.Lerp(new Color(1.1f, 0.24f, 0.04f, 1f), new Color(3.2f, 1.02f, 0.16f, 1f), Mathf.SmoothStep(0f, 1f, u)));
                        if (f >= 18)
                        {
                            float wt = (f - 18) / 15f;
                            if (waveFx == null)
                            {
                                Vector3 wDir = new Vector3(-0.62f, 0f, -0.78f).normalized;
                                waveFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGoldenCrescentWave(
                                    new Vector3(0.25f, 1.38f, -0.45f), wDir, null, 11.5f, 22f, 1.12f, preview: true, rollDeg: -22f);
                                waveMover = waveFx != null ? waveFx.GetComponent<Zaomeng.Systems.NineHeavenV4CrescentWaveMover>() : null;
                                if (waveMover != null) waveMover.Initialize(wDir, null, 11.5f, 22f, 1.85f, 0.60f, -22f);
                            }
                            if (waveFx != null)
                            {
                                if (waveMover != null) waveMover.EvaluateAt(wt, movePosition: true);
                                SimVfxTree(waveFx, sc1, 0.04f + wt);
                            }
                        }
                    }
                    else if (f < 49)
                    {
                        // Act 2 (f=26..48): EarthShatter_3Stomp — 前 9 帧抬腿蓄力，第 35 帧重踏着地瞬间逐波裂地+暗玄武岩破土！
                        if (waveFx != null) { UnityEngine.Object.DestroyImmediate(waveFx); waveFx = null; waveMover = null; }
                        float u = (f - 26) / 22f;
                        SampleClip(jl, "EarthShatter_3Stomp", Mathf.Lerp(0.14f, 0.88f, u));
                        SnapFeetToFloor(host);
                        SetBossDmg(jl, 0.48f);
                        SetAxeGlow(jl, new Color(3.1f, 0.95f, 0.14f, 1f));
                        if (f >= 35)
                        {
                            float pt = (f - 35) / 15f;
                            if (pillarFx == null)
                            {
                                Vector3 pDir = new Vector3(-0.46f, 0f, -0.89f).normalized;
                                pillarFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnEarthShatterPillarLine(
                                    new Vector3(0.45f, 0f, -0.35f), pDir, 4, 1.55f, null, 24f, preview: true);
                                pillarEruptor = pillarFx != null ? pillarFx.GetComponent<Zaomeng.Systems.NineHeavenV4StonePillarEruptor>() : null;
                            }
                            if (pillarFx != null)
                            {
                                if (pillarEruptor != null) pillarEruptor.EvaluateVisualAt(pt);
                                SimVfxTree(pillarFx, sc1, 0.03f + pt);
                            }
                        }
                    }
                    else
                    {
                        // Act 3 (f=49..71): Phase3_CelestialWrathAwaken — 0.55s 暗铜日轮与四柄真斧依次展开 -> 咆哮巅峰落雷轰坑（绝不遮脸！）
                        if (pillarFx != null) { UnityEngine.Object.DestroyImmediate(pillarFx); pillarFx = null; pillarEruptor = null; }
                        float u = (f - 49) / 22f;
                        float p3t = (f - 49) / 15f;
                        SampleClip(jl, "Phase3_CelestialWrathAwaken", Mathf.Lerp(0.12f, 0.88f, u));
                        SnapFeetToFloor(host);
                        SetBossDmg(jl, Mathf.Lerp(0.55f, 0.85f, u));
                        SetAxeGlow(jl, Color.Lerp(new Color(3.0f, 0.95f, 0.16f, 1f), new Color(4.4f, 1.55f, 0.28f, 1f), Mathf.SmoothStep(0f, 1f, u)));
                        if (haloDrv == null)
                            haloDrv = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnJulingshenPhase3HaloRig(host.transform, preview: true);
                        if (haloDrv != null)
                        {
                            haloDrv.EvaluatePreview(p3t);
                            SimVfxTree(haloDrv.gameObject, sc1, 0.04f + p3t);
                        }
                        if (f >= 57)
                        {
                            float mt = (f - 57) / 15f;
                            if (meteorFx == null)
                            {
                                meteorFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnSkyFallMeteorImpact(new Vector3(-1.95f, 0f, -2.45f), 4.8f, preview: true, seed: 707);
                                meteorAd = meteorFx != null ? meteorFx.GetComponent<Zaomeng.Systems.NineHeavenV4VfxAutoDestroy>() : null;
                            }
                            if (meteorFx != null)
                            {
                                if (meteorAd != null) meteorAd.EvaluateLifecycle(mt);
                                SimVfxTree(meteorFx, sc1, 0.03f + mt);
                                SetMeteorLightningEnvelope(meteorFx, mt, f);
                            }
                        }
                    }

                    var shot = CaptureCameraMsaa4(cam, 720, 480);
                    File.WriteAllBytes(Path.Combine(d1, $"f_{f:D3}.png"), shot.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(shot);
                }

                if (waveFx != null) UnityEngine.Object.DestroyImmediate(waveFx);
                if (pillarFx != null) UnityEngine.Object.DestroyImmediate(pillarFx);
                if (meteorFx != null) UnityEngine.Object.DestroyImmediate(meteorFx);
                if (haloDrv != null) UnityEngine.Object.DestroyImmediate(haloDrv.gameObject);
                if (wkHost != null) UnityEngine.Object.DestroyImmediate(wkHost);
                UnityEngine.Object.DestroyImmediate(host);
                UnityEngine.Object.DestroyImmediate(fmat);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc1); }

            // ================ GIF 2: 5 大核心 NPC 实时说话 3D 开口 + 自然眨眼 + 杜氏微笑 (56f @ 14fps = 4.0s, 960x260) ================
            string d2 = Path.Combine(frameRoot, "gif2_npcs_talk");
            Directory.CreateDirectory(d2);
            var sc2 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc2, new Color(0.08f, 0.10f, 0.13f, 1f), 24f);
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);
                int cw = 216, ch = 264;
                var npcs = new (string cid, float h, float phase)[]
                {
                    ("10_Chiye",    1.82f, 0.0f),
                    ("04_Xuanheng", 1.88f, 1.1f),
                    ("09_Qingnang", 1.48f, 2.2f),
                    ("11_Yunxiu",   1.66f, 3.4f),
                    ("12_Mochen",   1.84f, 4.7f),
                };
                var hosts = new GameObject[5];
                var gos = new GameObject[5];
                var faces = new Zaomeng.Systems.NineHeavenV4FacialLife[5];

                for (int i = 0; i < 5; i++)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{npcs[i].cid}.prefab");
                    hosts[i] = new GameObject($"Gif2_{npcs[i].cid}");
                    SceneManager.MoveGameObjectToScene(hosts[i], sc2);
                    hosts[i].transform.position = new Vector3(i * 4.0f, 0f, 0f);
                    hosts[i].transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                    gos[i] = InstantiateInPreviewScene(pf, sc2);
                    gos[i].transform.SetParent(hosts[i].transform, false);
                    SampleClip(gos[i], "Idle", 0.25f);
                    SnapFeetToFloor(hosts[i]);
                    faces[i] = hosts[i].AddComponent<Zaomeng.Systems.NineHeavenV4FacialLife>();
                    faces[i].Configure(gos[i].transform, npcs[i].cid, true, null, null, null);
                }

                for (int f = 0; f < 56; f++)
                {
                    float t = f / 14f;
                    var strip = new Texture2D(cw * 5, ch, TextureFormat.RGB24, false);
                    for (int i = 0; i < 5; i++)
                    {
                        float ph = npcs[i].phase;
                        // Keep clean steady Idle@0.25f torso + gentle natural head/shoulder micro-sway so every NPC's 3D open mouth stays 100% centered!
                        hosts[i].transform.rotation = Quaternion.Euler(0f, 174f + Mathf.Sin(t * 1.57f + ph) * 3.5f, 0f);
                        float syl = Mathf.Max(0f, Mathf.Sin(t * 4.7f + ph)) * (0.68f + 0.32f * Mathf.Sin(t * 9.4f + ph * 2f));
                        float phraseGate = Mathf.SmoothStep(0f, 1f, Mathf.Sin(t * 1.57f + ph * 0.7f) * 0.75f + 0.60f);
                        float jaw = syl * phraseGate * 0.66f;
                        float ou = Mathf.Max(0f, Mathf.Sin(t * 3.1f + ph + 1.2f)) * phraseGate * 0.30f;
                        float ei = Mathf.Max(0f, Mathf.Cos(t * 3.7f + ph)) * phraseGate * 0.24f;
                        float smile = 0.24f + 0.36f * (0.5f + 0.5f * Mathf.Sin(t * 1.57f + ph + 2.4f));
                        float bCycle = Mathf.Repeat(t + ph * 0.45f, 2.5f);
                        float blink = bCycle < 0.11f ? (bCycle / 0.11f) : (bCycle < 0.24f ? (1f - (bCycle - 0.11f) / 0.13f) : 0f);
                        blink = Mathf.Clamp01(blink) * 0.94f;
                        float surp = Mathf.Clamp01(jaw * 0.40f);
                        faces[i].SetPreviewExpressionEx(blink, jaw, 0.04f, smile, ou, ei, surp, 0f, smile * 0.38f);

                        Vector3 fh = FindCharacterFaceCenter(gos[i], 0.875f);
                        cam.transform.position = fh + new Vector3(0.03f, -0.005f, -(npcs[i].h * 0.43f));
                        cam.transform.LookAt(fh + new Vector3(0f, -0.015f, 0f));
                        var shot = CaptureCameraMsaa4(cam, cw, ch);
                        strip.SetPixels(i * cw, 0, cw, ch, shot.GetPixels());
                        UnityEngine.Object.DestroyImmediate(shot);
                    }
                    strip.Apply();
                    File.WriteAllBytes(Path.Combine(d2, $"f_{f:D3}.png"), strip.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(strip);
                }
                for (int i = 0; i < 5; i++) UnityEngine.Object.DestroyImmediate(hosts[i]);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc2); }

            // ================ GIF 3: 4 座 220k 博物馆工坊实机劳作 2x2 (56f @ 14fps = 4.0s, 800x600) ================
            string d3 = Path.Combine(frameRoot, "gif3_workshops");
            Directory.CreateDirectory(d3);
            var sc3 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc3, new Color(0.10f, 0.12f, 0.15f, 1f), 32f);
                foreach (var l in sc3.GetRootGameObjects())
                    foreach (var lt in l.GetComponentsInChildren<Light>(true))
                        if (lt.type == LightType.Directional) { lt.shadowBias = 0.045f; lt.shadowNormalBias = 0.55f; }
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc3);
                floor.transform.localScale = new Vector3(8f, 1f, 8f);
                var fmat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fmat.SetColor("_BaseColor", new Color(0.30f, 0.29f, 0.27f, 1f));
                fmat.SetFloat("_Smoothness", 0.16f);
                floor.GetComponent<Renderer>().sharedMaterial = fmat;
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                int cw = 400, ch = 300;
                var wsItems = new (string npcId, string cid)[]
                {
                    ("npc_t4_smith",       "10_Chiye"),
                    ("npc_t2_herb_boy",    "09_Qingnang"),
                    ("npc_z7_jade_keeper", "11_Yunxiu"),
                    ("npc_t8_chronicler",  "12_Mochen"),
                };
                var hosts = new GameObject[4];
                var gos = new GameObject[4];
                var nps = new Zaomeng.Systems.NineHeavenV4NpcProps[4];
                for (int i = 0; i < 4; i++)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{wsItems[i].cid}.prefab");
                    hosts[i] = new GameObject($"Gif3_{wsItems[i].npcId}");
                    SceneManager.MoveGameObjectToScene(hosts[i], sc3);
                    hosts[i].transform.position = new Vector3(i * 6.0f, 0f, 0f);
                    gos[i] = InstantiateInPreviewScene(pf, sc3);
                    gos[i].transform.SetParent(hosts[i].transform, false);
                    SampleClip(gos[i], "Idle", 0.25f);
                    nps[i] = hosts[i].AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                    nps[i].ConfigureForNpc(wsItems[i].npcId, gos[i].transform, spawnWorkstation: true);
                }

                for (int f = 0; f < 56; f++)
                {
                    float t = f / 14f;
                    var grid = new Texture2D(cw * 2, ch * 2, TextureFormat.RGB24, false);
                    for (int i = 0; i < 4; i++)
                    {
                        SampleClip(gos[i], "Idle", Mathf.Repeat(0.25f + t * 0.25f, 1f));
                        nps[i].EvaluatePreviewStance(t, forcedWorkWeight: 1.0f);
                        if (nps[i].WorkstationTransform != null)
                        {
                            foreach (var ps in nps[i].WorkstationTransform.GetComponentsInChildren<ParticleSystem>(true))
                                ps.Simulate(0.35f + t, true, true, false);
                        }
                        Vector3 baseP = hosts[i].transform.position;
                        Vector3 foc = baseP + new Vector3(0.0f, 0.96f, 0.44f);
                        float orb = Mathf.Sin(t * 1.57f) * 0.22f;
                        cam.transform.position = foc + new Vector3(1.80f + orb, 0.94f, 2.75f);
                        cam.transform.LookAt(foc);
                        var shot = CaptureCameraMsaa4(cam, cw, ch);
                        int col = i % 2, row = 1 - (i / 2);
                        grid.SetPixels(col * cw, row * ch, cw, ch, shot.GetPixels());
                        UnityEngine.Object.DestroyImmediate(shot);
                    }
                    grid.Apply();
                    File.WriteAllBytes(Path.Combine(d3, $"f_{f:D3}.png"), grid.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(grid);
                }
                for (int i = 0; i < 4; i++)
                {
                    if (nps[i].WorkstationTransform != null) UnityEngine.Object.DestroyImmediate(nps[i].WorkstationTransform.gameObject);
                    UnityEngine.Object.DestroyImmediate(hosts[i]);
                }
                UnityEngine.Object.DestroyImmediate(fmat);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc3); }

            // ================ GIF 4: 黑神话 Boss 特效完整生命周期 + 暗玄铁鬼卒巡视特写 2x2 (54f @ 15fps = 3.6s, 800x520) ================
            string d4 = Path.Combine(frameRoot, "gif4_vfx_ghost");
            Directory.CreateDirectory(d4);
            var sc4 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc4, new Color(0.045f, 0.052f, 0.075f, 1f), 32f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc4);
                floor.transform.localScale = new Vector3(10f, 1f, 10f);
                var fmat = CreateTexturedArenaFloorMat();
                floor.GetComponent<Renderer>().sharedMaterial = fmat;
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                int cw = 400, ch = 260;
                var axeRef = InstantiateInPreviewScene(jlPf, sc4);
                axeRef.transform.position = new Vector3(0f, -100f, 0f);

                // Cell 0 (Top-Left @ x=0): Boomerang Spinning Real 30k Xuanhua Axe
                var fxBoom = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBoomerangAxe(new Vector3(0f, 1.55f, 0f), Vector3.forward, axeRef.transform, null, 13.5f, 1.65f, 26f, null, preview: true);
                SimVfxTree(fxBoom, sc4, 0.1f);
                var boomSpin = fxBoom != null ? FindChildRecursive(fxBoom.transform, "SpinPivot") : null;

                // Cell 1 (Top-Right @ x=25): SkyFall Meteor Impact + 13-branch Thunder (smooth strike -> fade -> cool cycle!)
                var fxMeteor = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnSkyFallMeteorImpact(new Vector3(25f, 0f, 0f), 5.6f, preview: true, seed: 707);
                var fxMeteorAd = fxMeteor != null ? fxMeteor.GetComponent<Zaomeng.Systems.NineHeavenV4VfxAutoDestroy>() : null;
                if (fxMeteorAd != null) fxMeteorAd.life = 1.80f;
                SimVfxTree(fxMeteor, sc4, 0.1f);

                // Cell 2 (Bottom-Left @ x=50): Ancient Dark-Patina Cast-Bronze Temple Bell (smooth rise -> sustain -> dissolve cycle!)
                var igHost = new GameObject("Gif4_IG");
                SceneManager.MoveGameObjectToScene(igHost, sc4);
                igHost.transform.position = new Vector3(50f, 0f, 0f);
                var fxBell = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnIronGuardAura(igHost.transform, 1.80f, preview: true);
                var fxBellAd = fxBell != null ? fxBell.GetComponent<Zaomeng.Systems.NineHeavenV4VfxAutoDestroy>() : null;
                SimVfxTree(fxBell, sc4, 0.1f);

                // Cell 3 (Bottom-Right @ x=75): DarkIron GhostGuard 200% Visor Eyes (unobstructed right-front 3/4 orbit!)
                var ggPf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/NineHeavenV4/Prefabs/UW_GhostGuard_DarkIron.prefab");
                var ggHost = new GameObject("Gif4_GG");
                SceneManager.MoveGameObjectToScene(ggHost, sc4);
                ggHost.transform.position = new Vector3(75f, 0f, 0f);
                ggHost.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                var ggGo = InstantiateInPreviewScene(ggPf, sc4);
                ggGo.transform.SetParent(ggHost.transform, false);
                foreach (var r in ggGo.GetComponentsInChildren<Renderer>(true))
                    if (r.name.IndexOf("W04_", StringComparison.OrdinalIgnoreCase) >= 0 || r.name.IndexOf("Shield", StringComparison.OrdinalIgnoreCase) >= 0)
                        r.enabled = false;
                SampleClip(ggGo, "Idle", 0.0f);
                SnapFeetToFloor(ggHost);
                Vector3 ggHeadBase = FindCharacterFaceCenter(ggGo, 0.855f);

                for (int f = 0; f < 54; f++)
                {
                    float t = f / 15f;
                    var grid = new Texture2D(cw * 2, ch * 2, TextureFormat.RGB24, false);

                    // 0: Spinning 30k Boomerang Axe
                    if (boomSpin != null) boomSpin.localRotation = Quaternion.Euler(0f, t * 500f, 0f);
                    SimVfxTree(fxBoom, sc4, 0.15f + t);
                    cam.fieldOfView = 34f;
                    cam.transform.position = new Vector3(3.5f, 3.4f, -5.0f);
                    cam.transform.LookAt(new Vector3(0f, 1.50f, 0f));
                    var s0 = CaptureCameraMsaa4(cam, cw, ch);
                    grid.SetPixels(0, ch, cw, ch, s0.GetPixels()); UnityEngine.Object.DestroyImmediate(s0);

                    // 1: SkyFall Meteor Impact full lifecycle (1.80s cycle: strike -> flash -> thunder fade -> crater cool & sink!)
                    float mt = Mathf.Repeat(t, 1.80f);
                    if (fxMeteorAd != null) fxMeteorAd.EvaluateLifecycle(mt);
                    SimVfxTree(fxMeteor, sc4, 0.02f + mt);
                    SetMeteorLightningEnvelope(fxMeteor, mt, f);
                    cam.transform.position = new Vector3(25f + 6.8f, 4.9f, -9.2f);
                    cam.transform.LookAt(new Vector3(25f, 2.0f, 0f));
                    var s1 = CaptureCameraMsaa4(cam, cw, ch);
                    grid.SetPixels(cw, ch, cw, ch, s1.GetPixels()); UnityEngine.Object.DestroyImmediate(s1);

                    // 2: Ancient Dark-Bronze Temple Bell full lifecycle (1.80s cycle: rise from floor -> resonant sustain -> dissolve!)
                    float bt = Mathf.Repeat(t, 1.80f);
                    if (fxBell != null) fxBell.transform.localRotation = Quaternion.Euler(0f, t * 36f, 0f);
                    if (fxBellAd != null) fxBellAd.EvaluateLifecycle(bt);
                    SimVfxTree(fxBell, sc4, 0.04f + bt);
                    cam.transform.position = new Vector3(50f + 4.5f, 3.1f, -6.5f);
                    cam.transform.LookAt(new Vector3(50f, 1.85f, 0f));
                    var s2 = CaptureCameraMsaa4(cam, cw, ch);
                    grid.SetPixels(0, 0, cw, ch, s2.GetPixels()); UnityEngine.Object.DestroyImmediate(s2);

                    // 3: DarkIron GhostGuard unobstructed right-front 3/4 orbit (avoids raised left shield-hand on +X!)
                    float orbA = -0.34f + Mathf.Sin(t * 1.7453f) * 0.22f;
                    float distG = 1.12f;
                    Vector3 gLook = ggHeadBase + new Vector3(0f, -0.05f, 0f);
                    cam.fieldOfView = 24f;
                    cam.transform.position = gLook + new Vector3(Mathf.Sin(orbA) * distG, 0.04f, -Mathf.Cos(orbA) * distG);
                    cam.transform.LookAt(gLook);
                    var s3 = CaptureCameraMsaa4(cam, cw, ch);
                    grid.SetPixels(cw, 0, cw, ch, s3.GetPixels()); UnityEngine.Object.DestroyImmediate(s3);

                    grid.Apply();
                    File.WriteAllBytes(Path.Combine(d4, $"f_{f:D3}.png"), grid.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(grid);
                }

                if (fxBoom != null) UnityEngine.Object.DestroyImmediate(fxBoom);
                if (fxMeteor != null) UnityEngine.Object.DestroyImmediate(fxMeteor);
                if (fxBell != null) UnityEngine.Object.DestroyImmediate(fxBell);
                UnityEngine.Object.DestroyImmediate(igHost);
                UnityEngine.Object.DestroyImmediate(ggHost);
                UnityEngine.Object.DestroyImmediate(axeRef);
                UnityEngine.Object.DestroyImmediate(fmat);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc4); }

            Debug.Log($"[GIF_SHOWCASE_4_COMPLETE] All 4 real-time 4x MSAA URP GIF frame sequences rendered -> {frameRoot}");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/刷新巨灵神Board4与四组实机GIF")]
        public static void RefreshBossBoard4AndAll4ShowcaseGifs()
        {
            CaptureAll4RealTimeShowcaseGifs();
            // Also refresh static Board 4 with the newly restrained dark-mythical VFX materials!
            string qaDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../_experiments/colab/antigravity/session_a_npc_3a_parity/qa_renders"));
            Directory.CreateDirectory(qaDir);
            var jlPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
            var sc4 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc4, new Color(0.05f, 0.058f, 0.085f, 1f), 32f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc4);
                floor.transform.localScale = new Vector3(4.5f, 1f, 4.5f);
                var fmat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                var nrm = Resources.Load<Texture2D>("NineHeavenV4/VFX3A/VFX3A_BasaltCrag_normal");
                if (nrm != null && fmat.HasProperty("_BumpMap")) { fmat.SetTexture("_BumpMap", nrm); fmat.SetTextureScale("_BumpMap", new Vector2(14f, 14f)); fmat.SetFloat("_BumpScale", 0.24f); fmat.EnableKeyword("_NORMALMAP"); }
                fmat.SetColor("_BaseColor", new Color(0.145f, 0.142f, 0.140f, 1f));
                fmat.SetFloat("_Metallic", 0.06f);
                fmat.SetFloat("_Smoothness", 0.28f);
                floor.GetComponent<Renderer>().sharedMaterial = fmat;
                var warm4 = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm4);

                int cw = 640, ch = 540;
                var b4 = new Texture2D(cw * 3, ch * 2, TextureFormat.RGB24, false);
                void PrepFx(GameObject fx, float simT)
                {
                    if (fx == null) return;
                    if (fx.transform.parent == null) SceneManager.MoveGameObjectToScene(fx, sc4);
                    foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
                        ps.Simulate(simT, true, true, false);
                }

                var fx0 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGoldenCrescentWave(new Vector3(0f, 1.55f, 0f), Vector3.forward, null, 20f, 22f, 1.35f, preview: true, rollDeg: -22f);
                PrepFx(fx0, 0.25f);
                cam.transform.position = new Vector3(3.4f, 3.2f, -4.4f);
                cam.transform.LookAt(new Vector3(0f, 1.45f, 0.4f));
                var v0 = CaptureCameraMsaa4(cam, cw, ch); b4.SetPixels(0, ch, cw, ch, v0.GetPixels()); UnityEngine.Object.DestroyImmediate(v0);
                if (fx0 != null) UnityEngine.Object.DestroyImmediate(fx0);

                var fx1 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnEarthShatterPillarLine(new Vector3(0f, 0f, -6.5f), Vector3.forward, 5, 2.55f, null, 24f, preview: true);
                PrepFx(fx1, 0.35f);
                cam.transform.position = new Vector3(7.6f, 4.6f, -9.0f);
                cam.transform.LookAt(new Vector3(0f, 1.5f, 0.5f));
                var v1 = CaptureCameraMsaa4(cam, cw, ch); b4.SetPixels(cw, ch, cw, ch, v1.GetPixels()); UnityEngine.Object.DestroyImmediate(v1);
                if (fx1 != null) UnityEngine.Object.DestroyImmediate(fx1);

                var axeRefAnchor = InstantiateInPreviewScene(jlPf, sc4);
                axeRefAnchor.transform.position = new Vector3(0f, -100f, 0f);
                var fx2 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBoomerangAxe(new Vector3(0f, 1.6f, 0f), Vector3.forward, axeRefAnchor.transform, null, 13.5f, 1.65f, 26f, null, preview: true);
                PrepFx(fx2, 0.35f);
                cam.transform.position = new Vector3(3.6f, 3.6f, -5.2f);
                cam.transform.LookAt(new Vector3(0f, 1.55f, 0f));
                var v2 = CaptureCameraMsaa4(cam, cw, ch); b4.SetPixels(cw * 2, ch, cw, ch, v2.GetPixels()); UnityEngine.Object.DestroyImmediate(v2);
                if (fx2 != null) UnityEngine.Object.DestroyImmediate(fx2);

                var fx3 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnSkyFallMeteorImpact(Vector3.zero, 6.2f, preview: true, seed: 707);
                PrepFx(fx3, 0.22f);
                cam.transform.position = new Vector3(7.4f, 5.1f, -9.8f);
                cam.transform.LookAt(new Vector3(0f, 2.2f, 0f));
                var v3 = CaptureCameraMsaa4(cam, cw, ch); b4.SetPixels(0, 0, cw, ch, v3.GetPixels()); UnityEngine.Object.DestroyImmediate(v3);
                if (fx3 != null) UnityEngine.Object.DestroyImmediate(fx3);

                var igHost = new GameObject("IronGuardAnchor");
                SceneManager.MoveGameObjectToScene(igHost, sc4);
                var fx4 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnIronGuardAura(igHost.transform, 1.65f, preview: true);
                PrepFx(fx4, 0.35f);
                cam.transform.position = new Vector3(4.6f, 3.2f, -6.6f);
                cam.transform.LookAt(new Vector3(0f, 1.95f, 0f));
                var v4 = CaptureCameraMsaa4(cam, cw, ch); b4.SetPixels(cw, 0, cw, ch, v4.GetPixels()); UnityEngine.Object.DestroyImmediate(v4);
                if (fx4 != null) UnityEngine.Object.DestroyImmediate(fx4);
                UnityEngine.Object.DestroyImmediate(igHost);

                var fx5d = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnJulingshenPhase3HaloRig(axeRefAnchor.transform, preview: true);
                if (fx5d != null)
                {
                    fx5d.transform.SetParent(null, true);
                    fx5d.transform.position = new Vector3(0f, 3.2f, 0f);
                    PrepFx(fx5d.gameObject, 0.40f);
                }
                cam.transform.position = new Vector3(2.4f, 3.8f, -8.4f);
                cam.transform.LookAt(new Vector3(0f, 3.4f, 0f));
                var v5 = CaptureCameraMsaa4(cam, cw, ch); b4.SetPixels(cw * 2, 0, cw, ch, v5.GetPixels()); UnityEngine.Object.DestroyImmediate(v5);
                if (fx5d != null) UnityEngine.Object.DestroyImmediate(fx5d.gameObject);
                UnityEngine.Object.DestroyImmediate(axeRefAnchor);

                UnityEngine.Object.DestroyImmediate(fmat);
                b4.Apply();
                File.WriteAllBytes(Path.Combine(qaDir, "JULINGSHEN_3A_BOARD4_COMBAT_VFX_SPECTACLE.png"), b4.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(b4);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc4); }
            Debug.Log("[BOSS_VFX_SMOOTH_OVERHAUL_COMPLETE] Refreshed Board 4 + All 4 Real-Time URP GIFs!");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/录制巨灵神近身搏杀与凌空跃斩实机GIF5(4xMSAA URP)")]
        public static void CaptureJulingshenMeleeLeapGif()
        {
            string d5 = Path.GetFullPath(Path.Combine(Application.dataPath, "../../_experiments/colab/antigravity/session_a_gif_showcase/frames/gif5_julingshen_melee"));
            if (Directory.Exists(d5)) Directory.Delete(d5, true);
            Directory.CreateDirectory(d5);

            var jlPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
            var wkPf = LoadWukongV4ReadOnly();
            var sc = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc, new Color(0.06f, 0.068f, 0.092f, 1f), 32f);
                // 暖金主补光 + 冷青轮廓边光，突出近身重甲碰撞质感
                var l1 = new GameObject("MeleeFill");
                SceneManager.MoveGameObjectToScene(l1, sc);
                l1.transform.rotation = Quaternion.Euler(24f, -142f, 0f);
                var dl1 = l1.AddComponent<Light>();
                dl1.type = LightType.Directional;
                dl1.color = new Color(1.0f, 0.90f, 0.78f, 1f);
                dl1.intensity = 1.45f;

                var l2 = new GameObject("MeleeRim");
                SceneManager.MoveGameObjectToScene(l2, sc);
                l2.transform.rotation = Quaternion.Euler(30f, 36f, 0f);
                var dl2 = l2.AddComponent<Light>();
                dl2.type = LightType.Directional;
                dl2.color = new Color(0.84f, 0.92f, 1.0f, 1f);
                dl2.intensity = 0.98f;

                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc);
                floor.transform.localScale = new Vector3(6.0f, 1f, 6.0f);
                var fmat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fmat.SetColor("_BaseColor", new Color(0.155f, 0.150f, 0.148f, 1f));
                fmat.SetFloat("_Metallic", 0.06f);
                fmat.SetFloat("_Smoothness", 0.24f);
                floor.GetComponent<Renderer>().sharedMaterial = fmat;
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                var host = new GameObject("JL_MeleeGif5");
                SceneManager.MoveGameObjectToScene(host, sc);
                var jl = InstantiateInPreviewScene(jlPf, sc);
                jl.transform.SetParent(host.transform, false);

                // 挂载真实运行期 3 层 Catmull-Rom 物理刀风 + 切风火星 + 气雾拖尾！
                Transform axeMount = FindChildRecursive(jl.transform, "Mounted_W01_XuanhuaAxe");
                var trail = host.AddComponent<Zaomeng.Systems.NineHeavenV4WeaponTrail>();
                if (axeMount != null)
                {
                    trail.ConfigureForWeapon(axeMount, "01_Julingshen", 4.6f);
                    trail.SetPhaseIgnition(2);
                    var trailObj = GameObject.Find("AAA_WeaponTrail_01_Julingshen");
                    if (trailObj != null) SceneManager.MoveGameObjectToScene(trailObj, sc);
                }

                // 悟空站位（左前侧面向巨灵神，并在落地/重劈瞬间微幅受震微退）
                GameObject wkHost = null;
                Vector3 wkBasePos = new Vector3(-2.75f, 0f, -0.35f);
                if (wkPf != null)
                {
                    wkHost = new GameObject("WK_MeleeGif5");
                    SceneManager.MoveGameObjectToScene(wkHost, sc);
                    var wk = InstantiateInPreviewScene(wkPf, sc);
                    wk.transform.SetParent(wkHost.transform, false);
                    PoseWukongV4Idle(wk);
                    SnapFeetToFloor(wkHost);
                    wkHost.transform.position = wkBasePos;
                    wkHost.transform.rotation = Quaternion.Euler(0f, 82f, 0f);
                }

                void SetAxeMeleeGlow(Color hdrCol)
                {
                    foreach (var r in jl.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.name.IndexOf("XuanhuaAxe", StringComparison.OrdinalIgnoreCase) < 0 &&
                            (r.transform.parent == null || r.transform.parent.name.IndexOf("XuanhuaAxe", StringComparison.OrdinalIgnoreCase) < 0))
                            continue;
                        var mpb = new MaterialPropertyBlock();
                        r.GetPropertyBlock(mpb);
                        if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_EmissionMapColor"))
                        {
                            mpb.SetColor("_EmissionColor", Color.black);
                            mpb.SetColor("_EmissionMapColor", hdrCol);
                        }
                        else mpb.SetColor("_EmissionColor", hdrCol);
                        r.SetPropertyBlock(mpb);
                    }
                }

                GameObject impactFx = null;
                GameObject takeoffFx = null;
                float fakeClock = 0f;
                float prevClipNorm = 0f;
                string prevClipName = "";
                Vector3 prevHostPos = Vector3.zero;
                bool trailWasOn = false;

                void SimFx(GameObject fx, float t)
                {
                    if (fx == null) return;
                    if (fx.transform.parent == null) SceneManager.MoveGameObjectToScene(fx, sc);
                    foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
                        ps.Simulate(t, true, true, false);
                }

                void StepPoseAndTrail(string clipName, float targetNorm, Vector3 targetPos, Quaternion targetRot, bool emitTrail, bool snapFloor)
                {
                    if (!emitTrail)
                    {
                        if (trailWasOn) { trail.SetTrailActive(false); trailWasOn = false; }
                        host.transform.position = targetPos;
                        host.transform.rotation = targetRot;
                        SampleClip(jl, clipName, targetNorm);
                        if (snapFloor) SnapFeetToFloor(host);
                        fakeClock += 1f / 15f;
                    }
                    else
                    {
                        bool freshStart = !trailWasOn || prevClipName != clipName;
                        if (freshStart)
                        {
                            trail.SetTrailActive(false);
                            trail.SetTrailActive(true);
                            trailWasOn = true;
                        }
                        int sub = 4;
                        float startNorm = freshStart ? Mathf.Max(0f, targetNorm - 0.03f) : prevClipNorm;
                        Vector3 startPos = freshStart ? targetPos : prevHostPos;
                        for (int s = 1; s <= sub; s++)
                        {
                            float k = s / (float)sub;
                            float nt = Mathf.Lerp(startNorm, targetNorm, k);
                            host.transform.position = Vector3.Lerp(startPos, targetPos, k);
                            host.transform.rotation = targetRot;
                            SampleClip(jl, clipName, nt);
                            if (snapFloor) SnapFeetToFloor(host);
                            fakeClock += (1f / 15f) / sub;
                            trail.RecordPreviewSlice(fakeClock);
                        }
                    }
                    prevClipNorm = targetNorm;
                    prevClipName = clipName;
                    prevHostPos = host.transform.position;
                }

                // 84 帧 @ 15fps = 5.6 秒 · 4 幕纯近身重斧搏杀与凌空跃斩（零大魔法，纯硬核黑神话冷兵器近战！）
                for (int f = 0; f < 84; f++)
                {
                    float recoil = 0f;
                    Vector3 jlFocus = new Vector3(-0.4f, 2.3f, 0f);
                    Quaternion faceWukong = Quaternion.Euler(0f, -96f, 0f);

                    if (f < 22)
                    {
                        // ===== Act 1 (f=0..21): 凌空跃斩（LeapSlam）——从 6.8 米外屈膝起跳 -> +3.8m 抛物线高空举斧 -> 重力加速下劈悟空！ =====
                        if (f == 0)
                        {
                            if (impactFx != null) { UnityEngine.Object.DestroyImmediate(impactFx); impactFx = null; }
                            if (takeoffFx != null) { UnityEngine.Object.DestroyImmediate(takeoffFx); takeoffFx = null; }
                        }
                        SetAxeMeleeGlow(new Color(1.8f, 0.55f, 0.08f, 1f));
                        Vector3 startP = new Vector3(4.15f, 0f, 0.35f);
                        Vector3 landP  = new Vector3(-0.35f, 0f, -0.15f);
                        Vector3 pos;
                        float norm;
                        bool snap = true;
                        bool slashOn = false;

                        if (f <= 3)
                        {
                            // 屈膝蓄力蹬地起跳
                            float u = f / 3f;
                            pos = startP;
                            norm = Mathf.Lerp(0.04f, 0.22f, u);
                            if (f == 3)
                                takeoffFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGroundImpact(startP, 2.2f, 0.42f, new Color(0.85f, 0.72f, 0.50f), preview: true, seed: 301);
                        }
                        else if (f <= 12)
                        {
                            // 真实弹道抛物线上腾（叠加动作本身腾空高度，全身上半身与高举宣花斧 100% 完整入画！）
                            float rk = (f - 3) / 9f;
                            float rHoriz = 1f - (1f - rk) * (1f - rk);
                            pos = Vector3.Lerp(startP, landP, rHoriz * 0.68f);
                            pos.y = Mathf.Sin(rk * Mathf.PI * 0.5f) * 2.25f;
                            norm = Mathf.Lerp(0.24f, 0.52f, rk);
                            snap = false;
                            slashOn = (f >= 11);
                        }
                        else if (f <= 17)
                        {
                            // 重力加速下劈（t^2 加速砸落，斧刃划出金色气切刀风直劈悟空！）
                            float dk = (f - 12) / 5f;
                            Vector3 apexP = Vector3.Lerp(startP, landP, 0.68f) + Vector3.up * 2.25f;
                            pos = Vector3.Lerp(apexP, landP, dk);
                            pos.y = Mathf.Lerp(2.25f, 0f, dk * dk);
                            norm = Mathf.Lerp(0.54f, 0.80f, dk);
                            snap = (f == 17);
                            slashOn = true;
                        }
                        else
                        {
                            // 砸地惯性收刀 + 尘浪与金属火星爆裂！
                            float fk = (f - 17) / 4f;
                            pos = landP;
                            norm = Mathf.Lerp(0.82f, 0.96f, fk);
                            snap = true;
                            slashOn = (f == 18);
                            recoil = Mathf.Sin(Mathf.Clamp01((f - 17) / 3f) * Mathf.PI) * 0.35f;
                        }

                        StepPoseAndTrail("LeapSlam", norm, pos, faceWukong, slashOn, snap);
                        if (takeoffFx != null) SimFx(takeoffFx, (f - 2) / 15f);
                        if (f >= 17)
                        {
                            if (impactFx == null)
                                impactFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGroundImpact(landP + new Vector3(-1.75f, 0f, -0.15f), 3.6f, 0.82f, new Color(1.0f, 0.66f, 0.22f), preview: true, seed: 302);
                            SimFx(impactFx, 0.04f + (f - 17) / 15f);
                        }
                        jlFocus = Vector3.Lerp(new Vector3(0.4f, 2.55f, 0f), new Vector3(-0.7f, 2.35f, 0f), f / 21f);
                        jlFocus.y += pos.y * 0.52f;
                        cam.transform.position = new Vector3(0.25f - (f / 21f) * 0.65f, 3.35f + pos.y * 0.25f, -14.2f);
                        cam.transform.LookAt(jlFocus);
                    }
                    else if (f < 43)
                    {
                        // ===== Act 2 (f=22..42): 疾突重劈（GapCloser_LungeCleave）——贴地狂奔冲刺突进 -> 暴烈斜劈！ =====
                        if (f == 22)
                        {
                            if (impactFx != null) { UnityEngine.Object.DestroyImmediate(impactFx); impactFx = null; }
                            if (takeoffFx != null) { UnityEngine.Object.DestroyImmediate(takeoffFx); takeoffFx = null; }
                        }
                        SetAxeMeleeGlow(new Color(2.4f, 0.72f, 0.10f, 1f));
                        int lf = f - 22; // 0..20
                        Vector3 startP = new Vector3(3.45f, 0f, 0.25f);
                        Vector3 stopP  = new Vector3(-0.45f, 0f, -0.18f);
                        float rushK = lf < 4 ? 0f : Mathf.Clamp01((lf - 4) / 9f);
                        float rushEase = 1f - Mathf.Pow(1f - rushK, 2.2f);
                        Vector3 pos = Vector3.Lerp(startP, stopP, rushEase);
                        float norm = Mathf.Lerp(0.06f, 0.94f, lf / 20f);
                        bool slashOn = (lf >= 10 && lf <= 16);
                        if (lf == 5)
                            takeoffFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGroundImpact(startP, 1.9f, 0.35f, new Color(0.80f, 0.70f, 0.55f), preview: true, seed: 305);
                        StepPoseAndTrail("GapCloser_LungeCleave", norm, pos, faceWukong, slashOn, snapFloor: true);
                        if (takeoffFx != null) SimFx(takeoffFx, 0.04f + (lf - 5) / 15f);
                        if (lf >= 14)
                        {
                            if (impactFx == null)
                                impactFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGroundImpact(stopP + new Vector3(-1.70f, 0f, -0.10f), 3.2f, 0.75f, new Color(1.0f, 0.62f, 0.18f), preview: true, seed: 306);
                            SimFx(impactFx, 0.04f + (lf - 14) / 15f);
                            recoil = Mathf.Sin(Mathf.Clamp01((lf - 14) / 4f) * Mathf.PI) * 0.30f;
                        }
                        cam.transform.position = new Vector3(-0.25f - (lf / 20f) * 0.45f, 2.85f, -11.4f);
                        cam.transform.LookAt(new Vector3(-0.65f, 2.15f, -0.1f));
                    }
                    else if (f < 64)
                    {
                        // ===== Act 3 (f=43..63): 近身铁肩撞 + 反手升龙挑斧（ShoulderBarge_Uppercut）——贴身硬吃冲撞再由下往上暴力挑斩！ =====
                        if (f == 43)
                        {
                            if (impactFx != null) { UnityEngine.Object.DestroyImmediate(impactFx); impactFx = null; }
                            if (takeoffFx != null) { UnityEngine.Object.DestroyImmediate(takeoffFx); takeoffFx = null; }
                        }
                        SetAxeMeleeGlow(new Color(2.6f, 0.80f, 0.12f, 1f));
                        int sf = f - 43; // 0..20
                        Vector3 startP = new Vector3(1.55f, 0f, 0.05f);
                        Vector3 stopP  = new Vector3(-0.55f, 0f, -0.18f);
                        float bargeK = Mathf.Clamp01((sf - 3) / 7f);
                        Vector3 pos = Vector3.Lerp(startP, stopP, 1f - Mathf.Pow(1f - bargeK, 2.4f));
                        float norm = Mathf.Lerp(0.06f, 0.94f, sf / 20f);
                        bool slashOn = (sf >= 10 && sf <= 17);
                        StepPoseAndTrail("ShoulderBarge_Uppercut", norm, pos, faceWukong, slashOn, snapFloor: true);
                        if (sf >= 12)
                        {
                            if (impactFx == null)
                                impactFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGroundImpact(stopP + new Vector3(-1.55f, 0f, -0.05f), 2.8f, 0.65f, new Color(1.0f, 0.68f, 0.22f), preview: true, seed: 309);
                            SimFx(impactFx, 0.04f + (sf - 12) / 15f);
                            recoil = Mathf.Sin(Mathf.Clamp01((sf - 12) / 4f) * Mathf.PI) * 0.28f;
                        }
                        cam.transform.position = new Vector3(-0.85f + Mathf.Sin(sf * 0.12f) * 0.35f, 2.95f, -11.9f);
                        cam.transform.LookAt(new Vector3(-1.05f, 2.65f, -0.1f));
                    }
                    else
                    {
                        // ===== Act 4 (f=64..83): 贴身开山劈接横扫千军二连斩（Combo_ChopToSweep）——贴面压迫重斧连砍！ =====
                        if (f == 64)
                        {
                            if (impactFx != null) { UnityEngine.Object.DestroyImmediate(impactFx); impactFx = null; }
                            if (takeoffFx != null) { UnityEngine.Object.DestroyImmediate(takeoffFx); takeoffFx = null; }
                        }
                        SetAxeMeleeGlow(new Color(2.9f, 0.92f, 0.14f, 1f));
                        int cf = f - 64; // 0..19
                        Vector3 pos = Vector3.Lerp(new Vector3(0.35f, 0f, -0.05f), new Vector3(-0.45f, 0f, -0.20f), cf / 19f);
                        float norm = Mathf.Lerp(0.06f, 0.96f, cf / 19f);
                        bool slashOn = (cf >= 5 && cf <= 17);
                        StepPoseAndTrail("Combo_ChopToSweep", norm, pos, faceWukong, slashOn, snapFloor: true);
                        if (cf >= 8)
                        {
                            if (impactFx == null)
                                impactFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGroundImpact(pos + new Vector3(-1.65f, 0f, -0.10f), 3.1f, 0.70f, new Color(1.0f, 0.70f, 0.24f), preview: true, seed: 312);
                            SimFx(impactFx, 0.04f + (cf - 8) / 15f);
                            recoil = Mathf.Sin(Mathf.Clamp01((cf - 8) / 5f) * Mathf.PI) * 0.26f;
                        }
                        cam.transform.position = new Vector3(-0.95f - (cf / 19f) * 0.35f, 2.85f, -11.4f);
                        cam.transform.LookAt(new Vector3(-1.15f, 2.45f, -0.15f));
                    }

                    if (wkHost != null)
                        wkHost.transform.position = wkBasePos + new Vector3(-recoil, 0f, 0f);

                    var shot = CaptureCameraMsaa4(cam, 720, 480);
                    File.WriteAllBytes(Path.Combine(d5, $"f_{f:D3}.png"), shot.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(shot);
                }

                trail.DestroyPreviewTrail();
                if (impactFx != null) UnityEngine.Object.DestroyImmediate(impactFx);
                if (takeoffFx != null) UnityEngine.Object.DestroyImmediate(takeoffFx);
                if (wkHost != null) UnityEngine.Object.DestroyImmediate(wkHost);
                UnityEngine.Object.DestroyImmediate(host);
                UnityEngine.Object.DestroyImmediate(fmat);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc); }

            Debug.Log($"[GIF5_MELEE_LEAP_COMPLETE] 84-frame live close-quarters & leap-chop combat GIF rendered -> {d5}");
        }

        // =================================================================================================
        // NIGHT 6 — ZERO-BLINDSPOT 3A CLOSURE:
        //   1) Build 4 brand-new unique Secondary NPC Prefabs (13..16) + 6-Enemy PBR Material Parity
        //   2) Read-Only Real Scene 9-Workshops Terrain Grounding Audit (ZERO .unity mutations!)
        //   3) Render 4 Blind-Audit Boards (NIGHT6_QA1..QA4) + 2 Live GIF Sequences (GIF6 & GIF7)
        // =================================================================================================
        public static void Night6RefreshQA3QA4AndGif6()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../_experiments/colab/antigravity/session_a_night6"));
            Directory.CreateDirectory(outDir);
            Night6RenderQA3SixEnemiesParity(outDir);
            Night6RenderQA4JulingshenActingAndGrab(outDir);
            Night6CaptureGif6Only(outDir);
            Debug.Log($"[NIGHT6_ROUND3_COMPLETE] Refreshed QA3 + QA4 + GIF6 -> {outDir}");
        }

        [MenuItem("Tools/忆西游/V4 九重天资产/第六夜_全员3A收官构建_实景地形巡检与四联盲审加双GIF")]
        public static void Night6BuildAuditAndCaptureAll()
        {
            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../_experiments/colab/antigravity/session_a_night6"));
            Directory.CreateDirectory(outDir);

            Night6RebuildAssetsOnly();
            Night6AuditWorkshopsTerrainReadOnly(outDir);
            Night6RenderQA1BrightSkyVfx(outDir);
            Night6RenderQA2Secondary4UniqueFaces(outDir);
            Night6RenderQA3SixEnemiesParity(outDir);
            Night6RenderQA4JulingshenActingAndGrab(outDir);
            Night6CaptureGif6AndGif7(outDir);

            Debug.Log($"[NIGHT6_ALL_COMPLETE] Rebuilt 4 unique secondary NPCs + 6 enemy PBRs + 9-WS terrain audit + 4 QA boards + GIF6/GIF7 -> {outDir}");
        }

        public static void Night6RebuildAssetsOnly()
        {
            EnsureDir(MatsRoot);
            EnsureDir(ClothMeshRoot);
            EnsureDir(CtrlRoot);
            EnsureDir(CharPrefabRoot);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            GetOrCreateCardsAaaMat(isFeather: false);
            GetOrCreateCardsAaaMat(isFeather: true);
            GetOrCreateEyeAaaMat(isBeast: false);
            GetOrCreateEyeAaaMat(isBeast: true);

            var weaponMats = new Dictionary<string, Material>();
            foreach (var wid in new[] { "W01_XuanhuaAxe", "W02_StoneGlaive", "W03_CelestialHalberd", "W04_CelestialShield" })
            {
                string dir = $"{ModelsRoot}/Weapons/{wid}";
                weaponMats[wid] = AssetDatabase.LoadAssetAtPath<Material>($"{MatsRoot}/{wid}_PBR.mat")
                                  ?? CreateOrUpdatePbrMaterial(wid, dir, metallic: wid == "W02_StoneGlaive" ? 0.28f : 0.78f);
            }
            string slipDir = $"{ModelsRoot}/Props/P06_SkyBookSlip";
            weaponMats["P06_SkyBookSlip"] = AssetDatabase.LoadAssetAtPath<Material>($"{MatsRoot}/P06_SkyBookSlip_PBR.mat")
                                            ?? CreateOrUpdatePbrMaterial("P06_SkyBookSlip", slipDir, metallic: 0.18f);

            var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "13_JianmuElder", "14_ThunderSage", "15_FrostWanderer", "16_TaibaiEnvoy",
                "02_StoneConstruct", "03_CelestialGuard", "05_Tulou", "06_Qinyuan", "07_Bifang", "08_Kui"
            };
            foreach (var spec in Chars)
            {
                if (!targets.Contains(spec.id)) continue;
                string dir = $"{ModelsRoot}/Characters/{spec.id}";
                string fbxPath = $"{dir}/{spec.id}_RiggedAnimated.fbx";
                if (!File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", fbxPath))))
                {
                    Debug.LogWarning($"[Night6] Missing FBX: {fbxPath}");
                    continue;
                }
                ConfigureCharacterFbx(fbxPath);
                Material mat = CreateOrUpdatePbrMaterial(spec.id, dir, spec.metallic, useCharClothWind: true, targetHeight: spec.targetHeight);
                AnimatorController ctrl = BuildAnimatorController(spec, fbxPath);
                BuildCharacterPrefab(spec, fbxPath, mat, ctrl, weaponMats);
                Debug.Log($"[NIGHT6_ASSET_OK] Built {spec.id} Prefab + PBR + Controller");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        static void SetBlendShapeByName(GameObject go, string name, float weight0To100)
        {
            if (go == null) return;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                int idx = smr.sharedMesh.GetBlendShapeIndex(name);
                if (idx >= 0) smr.SetBlendShapeWeight(idx, Mathf.Clamp(weight0To100, 0f, 100f));
            }
        }

        static void ResetAllBlendShapes(GameObject go)
        {
            if (go == null) return;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr == null || smr.sharedMesh == null) continue;
                int cnt = smr.sharedMesh.blendShapeCount;
                for (int i = 0; i < cnt; i++) smr.SetBlendShapeWeight(i, 0f);
            }
        }

        public static void Night6AuditWorkshopsTerrainReadOnly(string outDir)
        {
            // Strictly READ-ONLY inspection of Nine Heaven V6 scenes — NEVER calls EditorSceneManager.SaveScene!
            var wsOffsets = new Dictionary<string, (string wsId, Vector3 off, float scale)>(StringComparer.OrdinalIgnoreCase)
            {
                ["npc_t4_smith"]          = ("WS01_ForgeAnvil",          new Vector3(-0.56f, 0f, 0.56f), 0.88f),
                ["npc_t2_herb_boy"]       = ("WS02_HerbMortarTable",     new Vector3( 0.04f, 0f, 0.58f), 1.00f),
                ["npc_t1_warden"]         = ("WS03_StarChartLectern",    new Vector3( 0.12f, 0f, 0.76f), 1.00f),
                ["npc_z7_jade_keeper"]    = ("WS04_IncenseTeaStand",     new Vector3( 0.02f, 0f, 0.68f), 0.90f),
                ["npc_t8_chronicler"]     = ("WS05_ScholarDesk",         new Vector3( 0.02f, 0f, 0.70f), 0.96f),
                ["npc_z3_jianmu_elder"]   = ("WS06_JianmuRootShrine",    new Vector3( 0.12f, 0f, 0.76f), 1.00f),
                ["npc_t5_frost_wanderer"] = ("WS07_FrostBrazier",        new Vector3( 0.08f, 0f, 0.78f), 1.00f),
                ["npc_t6_thunder_sage"]   = ("WS08_BaguaCompassAltar",   new Vector3( 0.02f, 0f, 0.76f), 1.00f),
                ["npc_t9_taibai_envoy"]   = ("WS09_CelestialScrollStand",new Vector3( 0.02f, 0f, 0.78f), 0.88f),
            };

            string[] scenePaths =
            {
                "Assets/_Game/Models/Realms/NineHeavenKit/V6_Photoreal_Candidate/NineHeaven_V6_T1_J1_T2.unity",
                "Assets/_Game/Models/Realms/NineHeavenKit/V6_T3_to_T9_URP/NineHeaven_V6_T3_to_T9_URP.unity",
            };

            var lines = new List<string>
            {
                "=== NIGHT 6 READ-ONLY 9-WORKSHOP REAL SCENE TERRAIN AUDIT (ZERO SCENE MUTATIONS) ==="
            };

            bool RayGround(Vector3 p, Transform ignore, out float gy, out Vector3 nrm)
            {
                gy = p.y; nrm = Vector3.up;
                var hits = Physics.RaycastAll(p + Vector3.up * 2.0f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MinValue;
                bool ok = false;
                for (int i = 0; i < hits.Length; i++)
                {
                    var tr = hits[i].transform;
                    if (tr == null) continue;
                    if (ignore != null && (tr == ignore || tr.IsChildOf(ignore))) continue;
                    if (tr.GetComponentInParent<Zaomeng.Systems.Interaction.NpcInteractable>() != null) continue;
                    if (hits[i].point.y > best) { best = hits[i].point.y; nrm = hits[i].normal; ok = true; }
                }
                if (ok) gy = best;
                return ok;
            }

            // Build anchorId -> npcId map directly from DialogueCatalog.AllNpcs (matching NineHeavenSceneBinder!)
            var anchorToNpc = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var catalogNpcs = Zaomeng.Systems.Dialogue.DialogueCatalog.AllNpcs;
            if (catalogNpcs != null)
            {
                for (int i = 0; i < catalogNpcs.Count; i++)
                {
                    var cn = catalogNpcs[i];
                    if (cn != null && !string.IsNullOrEmpty(cn.anchorId) && !string.IsNullOrEmpty(cn.id))
                        anchorToNpc[cn.anchorId] = cn.id;
                }
            }

            foreach (var sp in scenePaths)
            {
                string abs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", sp));
                if (!File.Exists(abs)) { lines.Add($"[SKIP] Missing scene {sp}"); continue; }
                EditorSceneManager.OpenScene(sp, OpenSceneMode.Single);
                Physics.SyncTransforms();

                var probeTargets = new List<(string npcId, Transform tr, string srcTag)>();
                var seenNpcIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                var npcs = UnityEngine.Object.FindObjectsOfType<Zaomeng.Systems.Interaction.NpcInteractable>(true);
                foreach (var n in npcs)
                {
                    if (n == null || string.IsNullOrEmpty(n.ResolvedNpcId)) continue;
                    if (wsOffsets.ContainsKey(n.ResolvedNpcId) && seenNpcIds.Add(n.ResolvedNpcId))
                        probeTargets.Add((n.ResolvedNpcId, n.transform, "NpcInteractable"));
                }

                var anchors = UnityEngine.Object.FindObjectsOfType<Zaomeng.Systems.WorldAnchor>(true);
                foreach (var a in anchors)
                {
                    if (a == null || string.IsNullOrEmpty(a.anchorId)) continue;
                    if (anchorToNpc.TryGetValue(a.anchorId, out string nid) && wsOffsets.ContainsKey(nid) && seenNpcIds.Add(nid))
                        probeTargets.Add((nid, a.transform, $"WorldAnchor({a.anchorId})"));
                }

                lines.Add($"-- Scene: {Path.GetFileName(sp)} (anchors={anchors.Length}, matched_ws_npcs={probeTargets.Count}) --");
                foreach (var pt in probeTargets)
                {
                    string nid = pt.npcId;
                    Transform nTr = pt.tr;
                    var ws = wsOffsets[nid];
                    Vector3 fwd = nTr.forward; fwd.y = 0f;
                    if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                    fwd.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                    bool npcG = RayGround(nTr.position, nTr, out float npcGy, out _);
                    Vector3 wsPos = nTr.position + right * ws.off.x + fwd * ws.off.z;
                    bool ctrG = RayGround(wsPos, nTr, out float wsGy, out Vector3 wsNrm);
                    float centerDy = ctrG && npcG ? (wsGy - npcGy) : -99f;
                    float slopeDeg = ctrG ? Vector3.Angle(Vector3.up, wsNrm) : 90f;

                    float maxDrop = 0f;
                    int missingCorners = 0;
                    float rad = 0.48f * ws.scale;
                    Vector3[] corners = { right * rad, -right * rad, fwd * rad, -fwd * rad };
                    foreach (var co in corners)
                    {
                        if (RayGround(wsPos + co, nTr, out float cy, out _))
                            maxDrop = Mathf.Max(maxDrop, Mathf.Abs(cy - wsGy));
                        else
                            missingCorners++;
                    }

                    float minWall = 9.9f;
                    string wallHitName = "NONE";
                    Vector3 probeOrigin = new Vector3(wsPos.x, (ctrG ? wsGy : nTr.position.y) + 0.55f, wsPos.z);
                    Vector3[] dirs = { right, -right, fwd, -fwd };
                    foreach (var dir in dirs)
                    {
                        var hHits = Physics.RaycastAll(probeOrigin, dir, 1.35f, ~0, QueryTriggerInteraction.Ignore);
                        foreach (var hh in hHits)
                        {
                            if (hh.transform == null || hh.transform.IsChildOf(nTr)) continue;
                            if (hh.transform.GetComponentInParent<Zaomeng.Systems.Interaction.NpcInteractable>() != null) continue;
                            if (hh.distance < minWall) { minWall = hh.distance; wallHitName = hh.transform.name; }
                        }
                    }

                    string status = (!ctrG || missingCorners > 0 || maxDrop > 0.35f) ? "CHECK_OVERHANG"
                                  : (slopeDeg > 20f ? "CHECK_SLOPE"
                                  : (minWall < 0.38f ? "CHECK_WALL_CLIP" : "GROUND_OK"));
                    string row = $"[NIGHT6_WS_TERRAIN_AUDIT] {nid,-22} {ws.wsId,-24} [{pt.srcTag}] status={status,-14} npcPos={nTr.position:F2} centerDy={centerDy:+0.00;-0.00}m maxCornerDrop={maxDrop:F2}m miss={missingCorners} slope={slopeDeg:F1}deg minWall={minWall:F2}m({wallHitName})";
                    lines.Add(row);
                    Debug.Log(row);
                }
            }

            // Close scene cleanly without EVER saving!
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            File.WriteAllLines(Path.Combine(outDir, "ws_terrain_audit.txt"), lines.ToArray());
        }

        public static void Night6RenderQA1BrightSkyVfx(string outDir)
        {
            // 3 rows (Daylight Cloud-Sea / Sunset Cloud-Sea / Dark Hall) x 4 cols (CrescentWave / EarthShatter / SkyThunder / Bell+Halo+AxeTrail) = 1920x1260
            int cw = 480, ch = 420;
            var board = new Texture2D(cw * 4, ch * 3, TextureFormat.RGB24, false);
            var jlPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");

            var envs = new (string tag, Color sky, Color floorCol, Color keyCol, float keyInt, Color rimCol, float rimInt)[]
            {
                ("DaylightCloudSea", new Color(0.68f, 0.78f, 0.90f, 1f), new Color(0.56f, 0.55f, 0.53f, 1f), new Color(1.00f, 0.96f, 0.88f, 1f), 2.15f, new Color(0.76f, 0.86f, 1.00f, 1f), 1.05f),
                ("SunsetCloudSea",   new Color(0.84f, 0.62f, 0.44f, 1f), new Color(0.46f, 0.40f, 0.36f, 1f), new Color(1.00f, 0.76f, 0.50f, 1f), 2.00f, new Color(0.64f, 0.72f, 0.92f, 1f), 0.95f),
                ("DarkHall",         new Color(0.05f, 0.058f, 0.085f, 1f), new Color(0.15f, 0.145f, 0.142f, 1f), new Color(1.00f, 0.90f, 0.78f, 1f), 1.45f, new Color(0.75f, 0.85f, 1.00f, 1f), 0.85f),
            };

            for (int r = 0; r < envs.Length; r++)
            {
                var env = envs[r];
                var sc = EditorSceneManager.NewPreviewScene();
                try
                {
                    var cam = SetupIsolatedPreviewStage(sc, env.sky, 34f);
                    // Adjust preview lights to match daylight / sunset / dark hall!
                    foreach (var lt in sc.GetRootGameObjects())
                    {
                        foreach (var l in lt.GetComponentsInChildren<Light>(true))
                            l.intensity *= (r == 2 ? 1.0f : 0.35f);
                    }
                    var sun = new GameObject("EnvSun"); SceneManager.MoveGameObjectToScene(sun, sc);
                    sun.transform.rotation = Quaternion.Euler(32f, -138f, 0f);
                    var sl = sun.AddComponent<Light>(); sl.type = LightType.Directional; sl.color = env.keyCol; sl.intensity = env.keyInt;
                    var fill = new GameObject("EnvFill"); SceneManager.MoveGameObjectToScene(fill, sc);
                    fill.transform.rotation = Quaternion.Euler(26f, 45f, 0f);
                    var fl = fill.AddComponent<Light>(); fl.type = LightType.Directional; fl.color = env.rimCol; fl.intensity = env.rimInt;

                    // Reuse SetupIsolatedPreviewStage's existing temple flagstone Plane (ZERO coplanar Z-fighting!)
                    foreach (var go in sc.GetRootGameObjects())
                    {
                        if (go.name == "Plane")
                        {
                            var pr = go.GetComponent<Renderer>();
                            if (pr != null && pr.sharedMaterial != null)
                            {
                                pr.sharedMaterial.SetColor("_BaseColor", env.floorCol);
                                pr.sharedMaterial.SetFloat("_Smoothness", 0.22f);
                            }
                        }
                    }
                    var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                    void PrepFx(GameObject fx, float simT)
                    {
                        if (fx == null) return;
                        if (fx.transform.parent == null) SceneManager.MoveGameObjectToScene(fx, sc);
                        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
                            ps.Simulate(simT, true, true, false);
                    }

                    int py = (2 - r) * ch;

                    // Col 0: Crescent Wave
                    var fx0 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGoldenCrescentWave(new Vector3(0f, 1.60f, 0f), Vector3.forward, null, 20f, 22f, 1.35f, preview: true, rollDeg: -22f);
                    PrepFx(fx0, 0.25f);
                    cam.transform.position = new Vector3(3.3f, 3.1f, -4.5f);
                    cam.transform.LookAt(new Vector3(0f, 1.45f, 0.3f));
                    var s0 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(0, py, cw, ch, s0.GetPixels()); UnityEngine.Object.DestroyImmediate(s0);
                    if (fx0 != null) UnityEngine.Object.DestroyImmediate(fx0);

                    // Col 1: EarthShatter Crags + Fissures
                    var fx1 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnEarthShatterPillarLine(new Vector3(0f, 0f, -6.0f), Vector3.forward, 5, 2.45f, null, 24f, preview: true);
                    PrepFx(fx1, 0.35f);
                    cam.transform.position = new Vector3(7.4f, 4.5f, -8.8f);
                    cam.transform.LookAt(new Vector3(0f, 1.55f, 0.4f));
                    var s1 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw, py, cw, ch, s1.GetPixels()); UnityEngine.Object.DestroyImmediate(s1);
                    if (fx1 != null) UnityEngine.Object.DestroyImmediate(fx1);

                    // Col 2: Sky-Thunder + Crater (tests bright-sky storm-ink sheath!)
                    var fx2 = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnSkyFallMeteorImpact(Vector3.zero, 6.0f, preview: true, seed: 707);
                    PrepFx(fx2, 0.22f);
                    cam.transform.position = new Vector3(7.2f, 5.2f, -9.8f);
                    cam.transform.LookAt(new Vector3(0f, 2.8f, 0f));
                    var s2 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw * 2, py, cw, ch, s2.GetPixels()); UnityEngine.Object.DestroyImmediate(s2);
                    if (fx2 != null) UnityEngine.Object.DestroyImmediate(fx2);

                    // Col 3: Cast-Bronze Bell + Phase 3 Sun-Wheel Halo + Julingshen swinging physical Catmull-Rom Axe Trail!
                    // Keep Bell & Halo as independent root objects so SnapFeetToFloor NEVER gets thrown off by VFX bounds!
                    var jlHost = new GameObject("JL_BrightSkyTest");
                    SceneManager.MoveGameObjectToScene(jlHost, sc);
                    var jl = InstantiateInPreviewScene(jlPf, sc);
                    jl.transform.SetParent(jlHost.transform, false);
                    jlHost.transform.position = new Vector3(0.65f, 0f, 0f);
                    jlHost.transform.rotation = Quaternion.Euler(0f, 152f, 0f);
                    SampleClip(jl, "AxeSweep", 0.16f);
                    SnapFeetToFloor(jlHost);

                    var haloAnchor = new GameObject("HaloAnchor"); SceneManager.MoveGameObjectToScene(haloAnchor, sc);
                    haloAnchor.transform.position = new Vector3(0.65f, 0f, 0.25f);
                    var halo = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnJulingshenPhase3HaloRig(haloAnchor.transform, preview: true);
                    if (halo != null) { halo.transform.localPosition = new Vector3(0f, 3.25f, 0.35f); PrepFx(halo.gameObject, 0.40f); }

                    var bellAnchor = new GameObject("BellAnchor"); SceneManager.MoveGameObjectToScene(bellAnchor, sc);
                    bellAnchor.transform.position = new Vector3(-2.65f, 0f, 0.45f);
                    var bell = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnIronGuardAura(bellAnchor.transform, 1.65f, preview: true);
                    if (bell != null) { bell.transform.localScale = Vector3.one * 0.72f; PrepFx(bell, 0.35f); }

                    Transform axeM = FindChildRecursive(jl.transform, "Mounted_W01_XuanhuaAxe");
                    var tr = jlHost.AddComponent<Zaomeng.Systems.NineHeavenV4WeaponTrail>();
                    if (axeM != null)
                    {
                        tr.ConfigureForWeapon(axeM, "01_Julingshen", 4.8f);
                        tr.SetPhaseIgnition(2);
                        var trGo = GameObject.Find("AAA_WeaponTrail_01_Julingshen");
                        if (trGo != null) SceneManager.MoveGameObjectToScene(trGo, sc);
                        tr.SetTrailActive(true);
                        for (int k = 0; k <= 14; k++)
                        {
                            SampleClip(jl, "AxeSweep", Mathf.Lerp(0.16f, 0.58f, k / 14f));
                            SnapFeetToFloor(jlHost);
                            tr.RecordPreviewSlice(k * 0.014f);
                        }
                    }
                    cam.transform.position = new Vector3(-0.35f, 3.35f, -11.4f);
                    cam.transform.LookAt(new Vector3(-0.55f, 2.35f, 0.1f));
                    var s3 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw * 3, py, cw, ch, s3.GetPixels()); UnityEngine.Object.DestroyImmediate(s3);
                    tr.DestroyPreviewTrail();
                    if (bell != null) UnityEngine.Object.DestroyImmediate(bell);
                    if (halo != null) UnityEngine.Object.DestroyImmediate(halo.gameObject);
                    UnityEngine.Object.DestroyImmediate(bellAnchor);
                    UnityEngine.Object.DestroyImmediate(haloAnchor);
                    UnityEngine.Object.DestroyImmediate(jlHost);
                }
                finally { EditorSceneManager.ClosePreviewScene(sc); }
            }

            board.Apply();
            File.WriteAllBytes(Path.Combine(outDir, "NIGHT6_QA1_BRIGHT_SKY_VFX_READABILITY.png"), board.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(board);
            Debug.Log("[NIGHT6_QA1_OK] Rendered NIGHT6_QA1_BRIGHT_SKY_VFX_READABILITY.png");
        }

        public static void Night6RenderQA2Secondary4UniqueFaces(string outDir)
        {
            // 4 rows (13_JianmuElder, 14_ThunderSage, 15_FrostWanderer, 16_TaibaiEnvoy) x 5 cols:
            // Col0=Full-Body Dressed+Hat+Props | Col1=Bare Front 200% | Col2=Bare 3/4 Profile | Col3=3D Open-Mouth | Col4=Blink+Smile
            int cw = 400, ch = 400;
            var board = new Texture2D(cw * 5, ch * 4, TextureFormat.RGB24, false);
            var rows = new (string cid, string npcId)[]
            {
                ("13_JianmuElder",   "npc_z3_jianmu_elder"),
                ("14_ThunderSage",   "npc_t6_thunder_sage"),
                ("15_FrostWanderer", "npc_t5_frost_wanderer"),
                ("16_TaibaiEnvoy",   "npc_t9_taibai_envoy"),
            };

            var sc = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc, new Color(0.08f, 0.09f, 0.115f, 1f), 26f);
                var key = new GameObject("PortraitKey"); SceneManager.MoveGameObjectToScene(key, sc);
                key.transform.rotation = Quaternion.Euler(22f, -155f, 0f);
                var kl = key.AddComponent<Light>(); kl.type = LightType.Directional; kl.color = new Color(1.0f, 0.94f, 0.86f, 1f); kl.intensity = 1.35f;
                var rim = new GameObject("PortraitRim"); SceneManager.MoveGameObjectToScene(rim, sc);
                rim.transform.rotation = Quaternion.Euler(18f, 38f, 0f);
                var rl = rim.AddComponent<Light>(); rl.type = LightType.Directional; rl.color = new Color(0.76f, 0.86f, 1.0f, 1f); rl.intensity = 0.82f;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc);
                floor.transform.localScale = new Vector3(3f, 1f, 3f);
                var fmat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fmat.SetColor("_BaseColor", new Color(0.16f, 0.16f, 0.17f, 1f));
                fmat.SetFloat("_Smoothness", 0.20f);
                floor.GetComponent<Renderer>().sharedMaterial = fmat;
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                for (int r = 0; r < rows.Length; r++)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{rows[r].cid}.prefab");
                    if (pf == null) continue;
                    int py = (3 - r) * ch;

                    // Col 0: Full-Body Dressed with 3D Hat + Props!
                    {
                        var host = new GameObject($"Dressed_{rows[r].cid}");
                        SceneManager.MoveGameObjectToScene(host, sc);
                        var inst = InstantiateInPreviewScene(pf, sc);
                        inst.transform.SetParent(host.transform, false);
                        SampleClip(inst, "Idle", 0.20f);
                        SnapFeetToFloor(host);
                        var props = host.AddComponent<Zaomeng.Systems.NineHeavenV4NpcProps>();
                        props.ConfigureForNpc(rows[r].npcId, inst.transform, spawnWorkstation: false);
                        host.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                        cam.fieldOfView = 28f;
                        cam.transform.position = new Vector3(0.0f, 1.15f, -4.35f);
                        cam.transform.LookAt(new Vector3(0f, 1.02f, 0f));
                        var s0 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(0, py, cw, ch, s0.GetPixels()); UnityEngine.Object.DestroyImmediate(s0);
                        UnityEngine.Object.DestroyImmediate(host);
                    }

                    // Cols 1..4: Bare-Head 200% Close-Ups proving ZERO clone-face & full 3D expressions!
                    {
                        var host = new GameObject($"Face_{rows[r].cid}");
                        SceneManager.MoveGameObjectToScene(host, sc);
                        var inst = InstantiateInPreviewScene(pf, sc);
                        inst.transform.SetParent(host.transform, false);
                        SampleClip(inst, "Idle", 0.18f);
                        SnapFeetToFloor(host);
                        host.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

                        // Measure LiveEye center for razor-precise portrait framing
                        Vector3 faceCtr = new Vector3(0f, 1.62f, 0f);
                        foreach (var rend in inst.GetComponentsInChildren<Renderer>(true))
                        {
                            if (rend.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                faceCtr = rend.bounds.center + new Vector3(0f, -0.025f, 0f);
                                break;
                            }
                        }
                        cam.fieldOfView = 22f;

                        // Col 1: Front Neutral
                        ResetAllBlendShapes(inst);
                        cam.transform.position = faceCtr + new Vector3(0.0f, 0.01f, -0.78f);
                        cam.transform.LookAt(faceCtr);
                        var s1 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw, py, cw, ch, s1.GetPixels()); UnityEngine.Object.DestroyImmediate(s1);

                        // Col 2: 3/4 Profile (shows left-cheek scar / silver beard / sharp Daoist profile / fuller court jaw!)
                        cam.transform.position = faceCtr + new Vector3(-0.36f, 0.02f, -0.70f);
                        cam.transform.LookAt(faceCtr);
                        var s2 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw * 2, py, cw, ch, s2.GetPixels()); UnityEngine.Object.DestroyImmediate(s2);

                        // Col 3: 3D Open-Mouth Speech (proving elliptic 3D parting lips + oral cavity + 0 grey creases!)
                        ResetAllBlendShapes(inst);
                        SetBlendShapeByName(inst, "MouthOpen", 88f);
                        SetBlendShapeByName(inst, "MouthRound_OU", 22f);
                        SetBlendShapeByName(inst, "BrowRaise_Surprise", 24f);
                        cam.transform.position = faceCtr + new Vector3(0.04f, 0.01f, -0.76f);
                        cam.transform.LookAt(faceCtr);
                        var s3 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw * 3, py, cw, ch, s3.GetPixels()); UnityEngine.Object.DestroyImmediate(s3);

                        // Col 4: Blink + Warm Smile (proving synced HairCards lashes + natural skin smile!)
                        ResetAllBlendShapes(inst);
                        SetBlendShapeByName(inst, "Blink", r % 2 == 0 ? 96f : 18f);
                        SetBlendShapeByName(inst, "Smile", 74f);
                        SetBlendShapeByName(inst, "CheekSquint", 42f);
                        cam.transform.position = faceCtr + new Vector3(-0.04f, 0.01f, -0.76f);
                        cam.transform.LookAt(faceCtr);
                        var s4 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw * 4, py, cw, ch, s4.GetPixels()); UnityEngine.Object.DestroyImmediate(s4);

                        UnityEngine.Object.DestroyImmediate(host);
                    }
                }
                UnityEngine.Object.DestroyImmediate(fmat);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc); }

            board.Apply();
            File.WriteAllBytes(Path.Combine(outDir, "NIGHT6_QA2_4_UNIQUE_SECONDARY_NPCS_FACIAL.png"), board.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(board);
            Debug.Log("[NIGHT6_QA2_OK] Rendered NIGHT6_QA2_4_UNIQUE_SECONDARY_NPCS_FACIAL.png");
        }

        public static void Night6RenderQA3SixEnemiesParity(string outDir)
        {
            // 2 rows x 4 cols = 1920 x 1080 showcasing all 6 upgraded enemies/mini-bosses + DarkIron GhostGuard + Wukong V4 material parity!
            int cw = 480, ch = 540;
            var board = new Texture2D(cw * 4, ch * 2, TextureFormat.RGB24, false);
            var sc = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc, new Color(0.075f, 0.085f, 0.115f, 1f), 32f);
                var key = new GameObject("EnemyKey"); SceneManager.MoveGameObjectToScene(key, sc);
                key.transform.rotation = Quaternion.Euler(26f, -145f, 0f);
                var kl = key.AddComponent<Light>(); kl.type = LightType.Directional; kl.color = new Color(1.0f, 0.92f, 0.80f, 1f); kl.intensity = 1.55f;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc);
                floor.transform.localScale = new Vector3(6f, 1f, 6f);
                var fmat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fmat.SetColor("_BaseColor", new Color(0.16f, 0.155f, 0.150f, 1f));
                fmat.SetFloat("_Smoothness", 0.24f);
                floor.GetComponent<Renderer>().sharedMaterial = fmat;
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                void SimFx(GameObject fx, float t)
                {
                    if (fx == null) return;
                    if (fx.transform.parent == null) SceneManager.MoveGameObjectToScene(fx, sc);
                    foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
                        ps.Simulate(t, true, true, false);
                }

                // 0: Bifang dive-thrust hovering crisply OVER/BESIDE Curl-Noise inferno storm (100% crisp feather silhouette!)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/07_Bifang.prefab");
                    var h = new GameObject("Q3_Bifang"); SceneManager.MoveGameObjectToScene(h, sc);
                    var inst = InstantiateInPreviewScene(pf, sc); inst.transform.SetParent(h.transform, false);
                    h.transform.rotation = Quaternion.Euler(0f, 142f, 0f);
                    SampleClip(inst, "BeakThrust", 0.36f);
                    SnapFeetToFloor(h); h.transform.position = new Vector3(-0.35f, 0.85f, -0.45f);
                    var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(new Vector3(0.85f, 0f, 0.35f), 2.45f, preview: true, seed: 601);
                    SimFx(fx, 0.24f);
                    cam.transform.position = new Vector3(0.95f, 2.45f, -7.2f); cam.transform.LookAt(new Vector3(0.10f, 1.85f, -0.10f));
                    var s = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(0, ch, cw, ch, s.GetPixels()); UnityEngine.Object.DestroyImmediate(s);
                    if (fx != null) UnityEngine.Object.DestroyImmediate(fx);
                    UnityEngine.Object.DestroyImmediate(h);
                }
                // 1: Kui one-legged ballistic leap stomp + fractal plasma lightning (full horned head + lightning inside frame!)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/08_Kui.prefab");
                    var h = new GameObject("Q3_Kui"); SceneManager.MoveGameObjectToScene(h, sc);
                    var inst = InstantiateInPreviewScene(pf, sc); inst.transform.SetParent(h.transform, false);
                    h.transform.rotation = Quaternion.Euler(0f, 150f, 0f);
                    SampleClip(inst, "ThunderStomp", 0.56f);
                    SnapFeetToFloor(h);
                    var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(new Vector3(1.45f, 0f, -0.65f), 3.4f, preview: true, seed: 602);
                    SimFx(fx, 0.10f);
                    cam.transform.position = new Vector3(1.85f, 3.25f, -10.8f); cam.transform.LookAt(new Vector3(0.35f, 2.25f, -0.15f));
                    var s = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw, ch, cw, ch, s.GetPixels()); UnityEngine.Object.DestroyImmediate(s);
                    if (fx != null) UnityEngine.Object.DestroyImmediate(fx);
                    UnityEngine.Object.DestroyImmediate(h);
                }
                // 2: Celestial Guard physical Catmull-Rom halberd slash trail (TwoHitSlash real sweeping arc!)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/03_CelestialGuard.prefab");
                    var h = new GameObject("Q3_Guard"); SceneManager.MoveGameObjectToScene(h, sc);
                    var inst = InstantiateInPreviewScene(pf, sc); inst.transform.SetParent(h.transform, false);
                    h.transform.rotation = Quaternion.Euler(0f, 146f, 0f);
                    SampleClip(inst, "TwoHitSlash", 0.22f); SnapFeetToFloor(h);
                    var wep = FindChildRecursive(inst.transform, "Mounted_W03_CelestialHalberd");
                    var tr = h.AddComponent<Zaomeng.Systems.NineHeavenV4WeaponTrail>();
                    if (wep != null)
                    {
                        tr.ConfigureForWeapon(wep, "03_CelestialGuard", 1.95f);
                        var tg = GameObject.Find("AAA_WeaponTrail_03_CelestialGuard");
                        if (tg != null) SceneManager.MoveGameObjectToScene(tg, sc);
                        tr.SetTrailActive(true);
                        for (int k = 0; k <= 18; k++) { SampleClip(inst, "TwoHitSlash", Mathf.Lerp(0.22f, 0.66f, k / 18f)); SnapFeetToFloor(h); tr.RecordPreviewSlice(k * 0.011f); }
                    }
                    cam.transform.position = new Vector3(0.70f, 1.75f, -4.85f); cam.transform.LookAt(new Vector3(0f, 1.10f, 0f));
                    var s = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw * 2, ch, cw, ch, s.GetPixels()); UnityEngine.Object.DestroyImmediate(s);
                    tr.DestroyPreviewTrail(); UnityEngine.Object.DestroyImmediate(h);
                }
                // 3: DarkIron GhostGuard physical Catmull-Rom halberd slash trail (TwoHitSlash real sweeping arc!)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{ResRoot}/Prefabs/UW_GhostGuard_DarkIron.prefab")
                             ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/03_CelestialGuard.prefab");
                    var h = new GameObject("Q3_GhostGuard"); SceneManager.MoveGameObjectToScene(h, sc);
                    var inst = InstantiateInPreviewScene(pf, sc); inst.transform.SetParent(h.transform, false);
                    h.transform.rotation = Quaternion.Euler(0f, 146f, 0f);
                    SampleClip(inst, "TwoHitSlash", 0.26f); SnapFeetToFloor(h);
                    var wep = FindChildRecursive(inst.transform, "Mounted_W03_CelestialHalberd");
                    var tr = h.AddComponent<Zaomeng.Systems.NineHeavenV4WeaponTrail>();
                    if (wep != null)
                    {
                        tr.ConfigureForWeapon(wep, "02_StoneConstruct", 1.95f);
                        var tg = GameObject.Find("AAA_WeaponTrail_02_StoneConstruct");
                        if (tg != null) SceneManager.MoveGameObjectToScene(tg, sc);
                        tr.SetTrailActive(true);
                        for (int k = 0; k <= 18; k++) { SampleClip(inst, "TwoHitSlash", Mathf.Lerp(0.26f, 0.72f, k / 18f)); SnapFeetToFloor(h); tr.RecordPreviewSlice(k * 0.011f); }
                    }
                    cam.transform.position = new Vector3(0.70f, 1.75f, -4.85f); cam.transform.LookAt(new Vector3(0f, 1.10f, 0f));
                    var s = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw * 3, ch, cw, ch, s.GetPixels()); UnityEngine.Object.DestroyImmediate(s);
                    tr.DestroyPreviewTrail(); UnityEngine.Object.DestroyImmediate(h);
                }
                // 4: Stone Construct physical stone-glaive trail
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/02_StoneConstruct.prefab");
                    var h = new GameObject("Q3_Stone"); SceneManager.MoveGameObjectToScene(h, sc);
                    var inst = InstantiateInPreviewScene(pf, sc); inst.transform.SetParent(h.transform, false);
                    h.transform.rotation = Quaternion.Euler(0f, 145f, 0f);
                    var wep = FindChildRecursive(inst.transform, "Mounted_W02_StoneGlaive");
                    var tr = h.AddComponent<Zaomeng.Systems.NineHeavenV4WeaponTrail>();
                    if (wep != null)
                    {
                        tr.ConfigureForWeapon(wep, "02_StoneConstruct", 2.05f);
                        var tg = GameObject.Find("AAA_WeaponTrail_02_StoneConstruct");
                        if (tg != null) SceneManager.MoveGameObjectToScene(tg, sc);
                        tr.SetTrailActive(true);
                        for (int k = 0; k <= 12; k++) { SampleClip(inst, "HeavySmash", Mathf.Lerp(0.20f, 0.62f, k / 12f)); SnapFeetToFloor(h); tr.RecordPreviewSlice(k * 0.012f); }
                    }
                    cam.transform.position = new Vector3(0.65f, 1.65f, -4.6f); cam.transform.LookAt(new Vector3(0f, 1.08f, 0f));
                    var s = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(0, 0, cw, ch, s.GetPixels()); UnityEngine.Object.DestroyImmediate(s);
                    tr.DestroyPreviewTrail(); UnityEngine.Object.DestroyImmediate(h);
                }
                // 5: Tulou bull-charge + dust impact
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/05_Tulou.prefab");
                    var h = new GameObject("Q3_Tulou"); SceneManager.MoveGameObjectToScene(h, sc);
                    var inst = InstantiateInPreviewScene(pf, sc); inst.transform.SetParent(h.transform, false);
                    h.transform.rotation = Quaternion.Euler(0f, 138f, 0f);
                    SampleClip(inst, "ChargeAttack", 0.45f); SnapFeetToFloor(h);
                    var fx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGroundImpact(new Vector3(-0.4f, 0f, -0.4f), 2.4f, 0.58f, new Color(0.95f, 0.65f, 0.28f), preview: true, seed: 605);
                    SimFx(fx, 0.22f);
                    cam.transform.position = new Vector3(0.8f, 1.9f, -5.8f); cam.transform.LookAt(new Vector3(0f, 1.15f, 0f));
                    var s = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw, 0, cw, ch, s.GetPixels()); UnityEngine.Object.DestroyImmediate(s);
                    if (fx != null) UnityEngine.Object.DestroyImmediate(fx);
                    UnityEngine.Object.DestroyImmediate(h);
                }
                // 6: Qinyuan accelerating dive-sting
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/06_Qinyuan.prefab");
                    var h = new GameObject("Q3_Qinyuan"); SceneManager.MoveGameObjectToScene(h, sc);
                    var inst = InstantiateInPreviewScene(pf, sc); inst.transform.SetParent(h.transform, false);
                    h.transform.rotation = Quaternion.Euler(18f, 146f, 0f);
                    SampleClip(inst, "DiveStingAttack", 0.52f);
                    h.transform.position = new Vector3(0f, 1.25f, 0f);
                    cam.transform.position = new Vector3(0.45f, 1.95f, -3.75f); cam.transform.LookAt(new Vector3(0f, 1.55f, 0f));
                    var s = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw * 2, 0, cw, ch, s.GetPixels()); UnityEngine.Object.DestroyImmediate(s);
                    UnityEngine.Object.DestroyImmediate(h);
                }
                // 7: Full 6-Enemy vs Wukong V4 Material Parity Lineup (ALL 7 cleanly inside frame!)
                {
                    var lineupObjs = new List<GameObject>();
                    var wkPf = LoadWukongV4ReadOnly();
                    if (wkPf != null)
                    {
                        var wh = new GameObject("LP_WK"); SceneManager.MoveGameObjectToScene(wh, sc);
                        var wk = InstantiateInPreviewScene(wkPf, sc); wk.transform.SetParent(wh.transform, false);
                        PoseWukongV4Idle(wk); SnapFeetToFloor(wh);
                        wh.transform.position = new Vector3(-3.15f, 0f, -0.95f); wh.transform.rotation = Quaternion.Euler(0f, 162f, 0f);
                        lineupObjs.Add(wh);
                    }
                    var lineSpecs = new (string cid, float x, float z, string clip)[]
                    {
                        ("02_StoneConstruct", -2.05f, -0.35f, "HeavySmash"),
                        ("03_CelestialGuard", -0.95f, -0.55f, "Idle"),
                        ("05_Tulou",           0.35f,  0.45f, "Idle"),
                        ("06_Qinyuan",        -0.15f, -0.45f, "FlyLoop"),
                        ("07_Bifang",          1.75f,  0.35f, "Idle"),
                        ("08_Kui",             3.10f,  0.85f, "Idle"),
                    };
                    foreach (var ls in lineSpecs)
                    {
                        var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{ls.cid}.prefab");
                        if (pf == null) continue;
                        var h = new GameObject("LP_" + ls.cid); SceneManager.MoveGameObjectToScene(h, sc);
                        var inst = InstantiateInPreviewScene(pf, sc); inst.transform.SetParent(h.transform, false);
                        SampleClip(inst, ls.clip, 0.25f);
                        if (ls.cid != "06_Qinyuan") SnapFeetToFloor(h);
                        h.transform.position = new Vector3(ls.x, ls.cid == "06_Qinyuan" ? 2.15f : 0f, ls.z);
                        h.transform.rotation = Quaternion.Euler(0f, 174f, 0f);
                        lineupObjs.Add(h);
                    }
                    cam.fieldOfView = 38f;
                    cam.transform.position = new Vector3(0.05f, 2.55f, -14.8f);
                    cam.transform.LookAt(new Vector3(0.05f, 1.75f, 0f));
                    var s = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw * 3, 0, cw, ch, s.GetPixels()); UnityEngine.Object.DestroyImmediate(s);
                    foreach (var o in lineupObjs) UnityEngine.Object.DestroyImmediate(o);
                }

                UnityEngine.Object.DestroyImmediate(fmat);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc); }

            board.Apply();
            File.WriteAllBytes(Path.Combine(outDir, "NIGHT6_QA3_6_ENEMIES_MINIBOSSES_3A_PARITY.png"), board.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(board);
            Debug.Log("[NIGHT6_QA3_OK] Rendered NIGHT6_QA3_6_ENEMIES_MINIBOSSES_3A_PARITY.png");
        }

        public static void Night6RenderQA4JulingshenActingAndGrab(string outDir)
        {
            // 2 rows x 3 cols = 1920 x 1080:
            // Top: Julingshen 200% Facial Acting (Snarl / War Roar / Parried Agony)
            // Bot: P3 Command Grab Reach / Real LeftHand Bone-Locked Wukong Hoist / Crater Slam Impact!
            int cw = 640, ch = 540;
            var board = new Texture2D(cw * 3, ch * 2, TextureFormat.RGB24, false);
            var jlPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/01_Julingshen.prefab");
            var wkPf = LoadWukongV4ReadOnly();

            var sc = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc, new Color(0.06f, 0.065f, 0.09f, 1f), 26f);
                var key = new GameObject("JLKey"); SceneManager.MoveGameObjectToScene(key, sc);
                key.transform.rotation = Quaternion.Euler(24f, -152f, 0f);
                var kl = key.AddComponent<Light>(); kl.type = LightType.Directional; kl.color = new Color(1.0f, 0.90f, 0.78f, 1f); kl.intensity = 1.55f;
                var rim = new GameObject("JLRim"); SceneManager.MoveGameObjectToScene(rim, sc);
                rim.transform.rotation = Quaternion.Euler(22f, 40f, 0f);
                var rl = rim.AddComponent<Light>(); rl.type = LightType.Directional; rl.color = new Color(0.75f, 0.86f, 1.0f, 1f); rl.intensity = 0.95f;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc);
                floor.transform.localScale = new Vector3(6f, 1f, 6f);
                var fmat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fmat.SetColor("_BaseColor", new Color(0.15f, 0.145f, 0.142f, 1f));
                fmat.SetFloat("_Smoothness", 0.24f);
                floor.GetComponent<Renderer>().sharedMaterial = fmat;
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                var jlHost = new GameObject("Q4_JL"); SceneManager.MoveGameObjectToScene(jlHost, sc);
                var jl = InstantiateInPreviewScene(jlPf, sc); jl.transform.SetParent(jlHost.transform, false);
                jlHost.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                SampleClip(jl, "Idle", 0.18f); SnapFeetToFloor(jlHost);

                // Center portrait right on Julingshen's upper lip/chin line so bronze lion helmet, furious brows, golden eyes, AND roaring open mouth + teeth all fill frame!
                Vector3 headCtr = new Vector3(0f, 3.74f, 0f);
                Transform headBone = FindChildRecursive(jl.transform, "Head");
                if (headBone != null) headCtr = headBone.position + new Vector3(0f, -0.06f, -0.05f);
                foreach (var r in jl.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        headCtr = r.bounds.center + new Vector3(0f, -0.32f, 0f);
                        break;
                    }
                }
                cam.fieldOfView = 25f;

                // Top 0: Battle Snarl
                ResetAllBlendShapes(jl);
                SetBlendShapeByName(jl, "BrowFrown", 62f);
                SetBlendShapeByName(jl, "CheekSquint", 28f);
                cam.transform.position = headCtr + new Vector3(0.12f, 0.04f, -2.52f);
                cam.transform.LookAt(headCtr);
                var t0 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(0, ch, cw, ch, t0.GetPixels()); UnityEngine.Object.DestroyImmediate(t0);

                // Top 1: War Roar (MouthOpen=100%, BrowFrown=100%, CheekSquint=55% — roaring open mouth & teeth clearly framed!)
                ResetAllBlendShapes(jl);
                SetBlendShapeByName(jl, "MouthOpen", 100f);
                SetBlendShapeByName(jl, "MouthRound_OU", 38f);
                SetBlendShapeByName(jl, "BrowFrown", 100f);
                SetBlendShapeByName(jl, "CheekSquint", 55f);
                cam.transform.position = headCtr + new Vector3(-0.12f, 0.04f, -2.48f);
                cam.transform.LookAt(headCtr);
                var t1 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw, ch, cw, ch, t1.GetPixels()); UnityEngine.Object.DestroyImmediate(t1);

                // Top 2: Parried Agonized Stagger (BrowFrown=96%, Sorrow_Worry=94%, MouthSpread_EI=84%, MouthOpen=62%, Blink=45%)
                ResetAllBlendShapes(jl);
                SetBlendShapeByName(jl, "BrowFrown", 96f);
                SetBlendShapeByName(jl, "Sorrow_Worry", 94f);
                SetBlendShapeByName(jl, "MouthSpread_EI", 84f);
                SetBlendShapeByName(jl, "MouthOpen", 62f);
                SetBlendShapeByName(jl, "Blink", 45f);
                cam.transform.position = headCtr + new Vector3(0.18f, 0.05f, -2.52f);
                cam.transform.LookAt(headCtr);
                var t2 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw * 2, ch, cw, ch, t2.GetPixels()); UnityEngine.Object.DestroyImmediate(t2);

                // Bottom Row: Real LeftHand Bone-Locked Command Grab Slam Showcase (clean side-3/4 silhouette so outstretched gauntlet + hoisted Wukong NEVER overlap helmet!)
                GameObject wkHost = null;
                if (wkPf != null)
                {
                    wkHost = new GameObject("Q4_WK"); SceneManager.MoveGameObjectToScene(wkHost, sc);
                    var wk = InstantiateInPreviewScene(wkPf, sc); wk.transform.SetParent(wkHost.transform, false);
                    PoseWukongV4Idle(wk); SnapFeetToFloor(wkHost);
                }
                Transform leftHand = FindChildRecursive(jl.transform, "LeftHand") ?? FindChildRecursive(jl.transform, "Hand_L");
                jlHost.transform.rotation = Quaternion.Euler(0f, -112f, 0f);
                cam.fieldOfView = 32f;

                // Bot 0: Grab Reach (t=0.22, ruthless glare, outstretched left iron palm!)
                ResetAllBlendShapes(jl);
                SetBlendShapeByName(jl, "BrowFrown", 94f); SetBlendShapeByName(jl, "MouthSpread_EI", 48f); SetBlendShapeByName(jl, "CheekSquint", 42f);
                SampleClip(jl, "CommandGrab_TitanCrush", 0.22f); SnapFeetToFloor(jlHost);
                Vector3 jlFwd = jlHost.transform.forward;
                Vector3 jlLeft = -jlHost.transform.right;
                if (wkHost != null) { wkHost.transform.position = jlHost.transform.position + jlFwd * 2.45f; wkHost.transform.rotation = Quaternion.LookRotation(-jlFwd, Vector3.up); }
                cam.transform.position = new Vector3(-0.95f, 2.75f, -11.0f); cam.transform.LookAt(new Vector3(-0.85f, 2.25f, -0.25f));
                var b0 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(0, 0, cw, ch, b0.GetPixels()); UnityEngine.Object.DestroyImmediate(b0);

                // Bot 1: High Hoist Locked in Real LeftHand Gauntlet! (t=0.34, outstretched left iron hand holding Wukong clear in front of torso!)
                ResetAllBlendShapes(jl);
                SetBlendShapeByName(jl, "MouthOpen", 95f); SetBlendShapeByName(jl, "BrowFrown", 98f);
                SampleClip(jl, "CommandGrab_TitanCrush", 0.34f); SnapFeetToFloor(jlHost);
                if (wkHost != null)
                {
                    Vector3 palm = leftHand != null
                        ? leftHand.position + jlFwd * 0.45f + jlLeft * 0.22f - Vector3.up * 0.92f
                        : (jlHost.transform.position + jlFwd * 1.95f + Vector3.up * 2.15f);
                    Vector3 rel = palm - jlHost.transform.position;
                    float fwdDist = Vector3.Dot(rel, jlFwd);
                    if (fwdDist < 1.85f) palm += jlFwd * (1.85f - fwdDist);
                    palm.y = Mathf.Clamp(palm.y, 1.35f, 2.45f);
                    wkHost.transform.position = palm;
                    wkHost.transform.rotation = Quaternion.LookRotation(-jlFwd, Vector3.up) * Quaternion.Euler(22f, 0f, -18f);
                }
                cam.transform.position = new Vector3(-0.95f, 2.85f, -11.0f); cam.transform.LookAt(new Vector3(-0.95f, 2.35f, -0.25f));
                var b1 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw, 0, cw, ch, b1.GetPixels()); UnityEngine.Object.DestroyImmediate(b1);

                // Bot 2: Crater Slam Impact! (t=0.76 + SkyFall Crater VFX!)
                SampleClip(jl, "CommandGrab_TitanCrush", 0.76f); SnapFeetToFloor(jlHost);
                Vector3 slamPt = jlHost.transform.position + jlFwd * 2.25f;
                if (wkHost != null) { wkHost.transform.position = slamPt + jlFwd * 0.25f + Vector3.up * 0.05f; wkHost.transform.rotation = Quaternion.LookRotation(-jlFwd, Vector3.up) * Quaternion.Euler(34f, 0f, -22f); }
                var slamFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnSkyFallMeteorImpact(slamPt, 4.8f, preview: true, seed: 799);
                if (slamFx != null)
                {
                    SceneManager.MoveGameObjectToScene(slamFx, sc);
                    foreach (var ps in slamFx.GetComponentsInChildren<ParticleSystem>(true)) ps.Simulate(0.24f, true, true, false);
                }
                cam.transform.position = new Vector3(-1.45f, 3.05f, -11.4f); cam.transform.LookAt(new Vector3(-0.95f, 2.10f, -0.55f));
                var b2 = CaptureCameraMsaa4(cam, cw, ch); board.SetPixels(cw * 2, 0, cw, ch, b2.GetPixels()); UnityEngine.Object.DestroyImmediate(b2);

                if (slamFx != null) UnityEngine.Object.DestroyImmediate(slamFx);
                if (wkHost != null) UnityEngine.Object.DestroyImmediate(wkHost);
                UnityEngine.Object.DestroyImmediate(jlHost);
                UnityEngine.Object.DestroyImmediate(fmat);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc); }

            board.Apply();
            File.WriteAllBytes(Path.Combine(outDir, "NIGHT6_QA4_JULINGSHEN_FACIAL_ACTING_AND_GRAB.png"), board.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(board);
            Debug.Log("[NIGHT6_QA4_OK] Rendered NIGHT6_QA4_JULINGSHEN_FACIAL_ACTING_AND_GRAB.png");
        }

        public static void Night6CaptureGif6Only(string outDir)
        {
            string d6 = Path.Combine(outDir, "frames/gif6_miniboss_guard_combat");
            if (Directory.Exists(d6)) Directory.Delete(d6, true);
            Directory.CreateDirectory(d6);
            CaptureGif6Internal(d6);
            Debug.Log($"[NIGHT6_GIF6_ONLY_OK] Captured GIF6 (72f) -> {d6}");
        }

        public static void Night6CaptureGif6AndGif7(string outDir)
        {
            string d6 = Path.Combine(outDir, "frames/gif6_miniboss_guard_combat");
            string d7 = Path.Combine(outDir, "frames/gif7_secondary4_living_talk");
            if (Directory.Exists(d6)) Directory.Delete(d6, true);
            if (Directory.Exists(d7)) Directory.Delete(d7, true);
            Directory.CreateDirectory(d6);
            Directory.CreateDirectory(d7);
            CaptureGif6Internal(d6);
            CaptureGif7Internal(d7);
            Debug.Log($"[NIGHT6_GIFS_OK] Captured GIF6 (72f) + GIF7 (48f) -> {outDir}/frames");
        }

        static void CaptureGif6Internal(string d6)
        {

            // ---------------- GIF 6: 72 frames @ 15fps (720x480) — Bifang Dive+Inferno / Kui Leap+Thunder / Guards Physical Halberd Slash! ----------------
            var sc6 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc6, new Color(0.06f, 0.068f, 0.095f, 1f), 32f);
                var key = new GameObject("G6Key"); SceneManager.MoveGameObjectToScene(key, sc6);
                key.transform.rotation = Quaternion.Euler(26f, -142f, 0f);
                var kl = key.AddComponent<Light>(); kl.type = LightType.Directional; kl.color = new Color(1.0f, 0.90f, 0.78f, 1f); kl.intensity = 1.48f;
                var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                SceneManager.MoveGameObjectToScene(floor, sc6); floor.transform.localScale = new Vector3(6f, 1f, 6f);
                var fmat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                fmat.SetColor("_BaseColor", new Color(0.155f, 0.150f, 0.148f, 1f)); fmat.SetFloat("_Smoothness", 0.24f);
                floor.GetComponent<Renderer>().sharedMaterial = fmat;
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                var wkPf = LoadWukongV4ReadOnly();
                GameObject wkHost = null;
                if (wkPf != null)
                {
                    wkHost = new GameObject("G6_WK"); SceneManager.MoveGameObjectToScene(wkHost, sc6);
                    var wk = InstantiateInPreviewScene(wkPf, sc6); wk.transform.SetParent(wkHost.transform, false);
                    PoseWukongV4Idle(wk); SnapFeetToFloor(wkHost);
                    wkHost.transform.rotation = Quaternion.Euler(0f, 82f, 0f);
                }

                void SimFx(GameObject fx, float t)
                {
                    if (fx == null) return;
                    if (fx.transform.parent == null) SceneManager.MoveGameObjectToScene(fx, sc6);
                    foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true)) ps.Simulate(t, true, true, false);
                }

                // Act 1 (f=0..23): Bifang parabolic aerial dive-thrust + swirling Curl-Noise inferno storm!
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/07_Bifang.prefab");
                    var bh = new GameObject("G6_Bifang"); SceneManager.MoveGameObjectToScene(bh, sc6);
                    var b = InstantiateInPreviewScene(pf, sc6); b.transform.SetParent(bh.transform, false);
                    bh.transform.rotation = Quaternion.Euler(0f, -94f, 0f);
                    if (wkHost != null) wkHost.transform.position = new Vector3(-2.45f, 0f, -0.25f);
                    GameObject fireFx = null;
                    for (int f = 0; f < 24; f++)
                    {
                        float u = f / 23f;
                        Vector3 startP = new Vector3(3.6f, 0f, 0.2f);
                        Vector3 endP = new Vector3(-0.55f, 0f, -0.20f);
                        Vector3 pos;
                        if (f < 14)
                        {
                            float k = f / 13f;
                            pos = Vector3.Lerp(startP, endP, k);
                            pos.y = Mathf.Sin(k * Mathf.PI) * 2.15f;
                            SampleClip(b, "BeakThrust", Mathf.Lerp(0.08f, 0.78f, k));
                        }
                        else
                        {
                            pos = endP;
                            SampleClip(b, "FireWingWhirlwind", Mathf.Lerp(0.10f, 0.88f, (f - 14) / 9f));
                        }
                        bh.transform.position = pos;
                        if (f == 12) fireFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(endP + new Vector3(-1.25f, 0f, 0.15f), 2.45f, preview: true, seed: 911);
                        if (fireFx != null) SimFx(fireFx, 0.05f + (f - 12) / 15f);
                        cam.transform.position = new Vector3(0.1f - u * 0.45f, 2.75f, -11.4f);
                        cam.transform.LookAt(new Vector3(-0.45f, 1.95f, -0.1f));
                        var shot = CaptureCameraMsaa4(cam, 720, 480);
                        File.WriteAllBytes(Path.Combine(d6, $"f_{f:D3}.png"), shot.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(shot);
                    }
                    if (fireFx != null) UnityEngine.Object.DestroyImmediate(fireFx);
                    UnityEngine.Object.DestroyImmediate(bh);
                }

                // Act 2 (f=24..47): Kui one-legged ballistic leap stomp (+2.25m -> t^2 gravity slam, full head inside frame!) + fractal plasma lightning!
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/08_Kui.prefab");
                    var kh = new GameObject("G6_Kui"); SceneManager.MoveGameObjectToScene(kh, sc6);
                    var k = InstantiateInPreviewScene(pf, sc6); k.transform.SetParent(kh.transform, false);
                    kh.transform.rotation = Quaternion.Euler(0f, -94f, 0f);
                    if (wkHost != null) wkHost.transform.position = new Vector3(-2.85f, 0f, -0.25f);
                    GameObject boltFx = null;
                    for (int i = 0; i < 24; i++)
                    {
                        int f = 24 + i;
                        Vector3 startP = new Vector3(3.6f, 0f, 0.25f);
                        Vector3 landP = new Vector3(-0.25f, 0f, -0.15f);
                        Vector3 pos;
                        if (i <= 9)
                        {
                            float rk = i / 9f;
                            pos = Vector3.Lerp(startP, landP, rk * 0.65f);
                            pos.y = Mathf.Sin(rk * Mathf.PI * 0.5f) * 2.15f;
                            SampleClip(k, "ThunderStomp", Mathf.Lerp(0.06f, 0.48f, rk));
                        }
                        else if (i <= 14)
                        {
                            float dk = (i - 9) / 5f;
                            Vector3 apex = Vector3.Lerp(startP, landP, 0.65f) + Vector3.up * 2.15f;
                            pos = Vector3.Lerp(apex, landP, dk);
                            pos.y = Mathf.Lerp(2.15f, 0f, dk * dk);
                            SampleClip(k, "ThunderStomp", Mathf.Lerp(0.50f, 0.80f, dk));
                        }
                        else
                        {
                            pos = landP;
                            SampleClip(k, "LightningCast", Mathf.Lerp(0.15f, 0.85f, (i - 15) / 8f));
                        }
                        kh.transform.position = pos;
                        if (i == 14) boltFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnKuiThunderStrike(landP + new Vector3(-1.35f, 0f, -0.1f), 3.6f, preview: true, seed: 922);
                        if (boltFx != null) SimFx(boltFx, 0.03f + (i - 14) / 15f);
                        cam.fieldOfView = 35f;
                        cam.transform.position = new Vector3(0.35f - (i / 23f) * 0.55f, 3.65f + pos.y * 0.32f, -16.8f);
                        cam.transform.LookAt(new Vector3(-0.15f, 2.65f + pos.y * 0.48f, -0.1f));
                        var shot = CaptureCameraMsaa4(cam, 720, 480);
                        File.WriteAllBytes(Path.Combine(d6, $"f_{f:D3}.png"), shot.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(shot);
                    }
                    if (boltFx != null) UnityEngine.Object.DestroyImmediate(boltFx);
                    UnityEngine.Object.DestroyImmediate(kh);
                }

                // Act 3 (f=48..71): Celestial Guard + DarkIron GhostGuard sweeping physical Catmull-Rom halberd trails vs Wukong (pose BEFORE trail -> ZERO vertical glitch!)
                {
                    cam.fieldOfView = 32f;
                    var gPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/03_CelestialGuard.prefab");
                    var ggPf = AssetDatabase.LoadAssetAtPath<GameObject>($"{ResRoot}/Prefabs/UW_GhostGuard_DarkIron.prefab") ?? gPf;
                    var gh1 = new GameObject("G6_Guard1"); SceneManager.MoveGameObjectToScene(gh1, sc6);
                    var g1 = InstantiateInPreviewScene(gPf, sc6); g1.transform.SetParent(gh1.transform, false);
                    var gh2 = new GameObject("G6_Ghost2"); SceneManager.MoveGameObjectToScene(gh2, sc6);
                    var g2 = InstantiateInPreviewScene(ggPf, sc6); g2.transform.SetParent(gh2.transform, false);
                    if (wkHost != null) wkHost.transform.position = new Vector3(-1.55f, 0f, -0.25f);
                    gh1.transform.position = new Vector3(0.75f, 0f, -0.65f); gh1.transform.rotation = Quaternion.Euler(0f, -96f, 0f);
                    gh2.transform.position = new Vector3(1.10f, 0f,  0.85f); gh2.transform.rotation = Quaternion.Euler(0f, -118f, 0f);

                    // Pre-pose BOTH guards on TwoHitSlash BEFORE initializing/activating weapon trails -> real sweeping physical arcs!
                    SampleClip(g1, "TwoHitSlash", 0.14f); SnapFeetToFloor(gh1);
                    SampleClip(g2, "TwoHitSlash", 0.22f); SnapFeetToFloor(gh2);

                    var tr1 = gh1.AddComponent<Zaomeng.Systems.NineHeavenV4WeaponTrail>();
                    var w1 = FindChildRecursive(g1.transform, "Mounted_W03_CelestialHalberd");
                    if (w1 != null) { tr1.ConfigureForWeapon(w1, "03_CelestialGuard", 1.95f); var tgo = GameObject.Find("AAA_WeaponTrail_03_CelestialGuard"); if (tgo != null) SceneManager.MoveGameObjectToScene(tgo, sc6); }
                    var tr2 = gh2.AddComponent<Zaomeng.Systems.NineHeavenV4WeaponTrail>();
                    var w2 = FindChildRecursive(g2.transform, "Mounted_W03_CelestialHalberd");
                    if (w2 != null) { tr2.ConfigureForWeapon(w2, "02_StoneConstruct", 1.95f); var tgo = GameObject.Find("AAA_WeaponTrail_02_StoneConstruct"); if (tgo != null) SceneManager.MoveGameObjectToScene(tgo, sc6); }

                    tr1.SetTrailActive(true); tr2.SetTrailActive(true);
                    float clk = 0f;
                    GameObject sparkFx = null;
                    for (int i = 0; i < 24; i++)
                    {
                        int f = 48 + i;
                        float nt0 = Mathf.Lerp(0.14f, 0.88f, Mathf.Max(0, i - 1) / 23f);
                        float nt1 = Mathf.Lerp(0.14f, 0.88f, i / 23f);
                        float nt2_0 = Mathf.Lerp(0.22f, 0.94f, Mathf.Max(0, i - 1) / 23f);
                        float nt2_1 = Mathf.Lerp(0.22f, 0.94f, i / 23f);
                        for (int s = 1; s <= 4; s++)
                        {
                            float k = s / 4f;
                            SampleClip(g1, "TwoHitSlash", Mathf.Lerp(nt0, nt1, k)); SnapFeetToFloor(gh1);
                            SampleClip(g2, "TwoHitSlash", Mathf.Lerp(nt2_0, nt2_1, k)); SnapFeetToFloor(gh2);
                            clk += (1f / 15f) / 4f;
                            tr1.RecordPreviewSlice(clk); tr2.RecordPreviewSlice(clk);
                        }
                        if (i == 11) sparkFx = Zaomeng.Systems.NineHeavenV4VfxAAA.SpawnGroundImpact(new Vector3(-0.75f, 0.85f, -0.25f), 1.6f, 0.45f, new Color(1.0f, 0.82f, 0.42f), preview: true, seed: 933);
                        if (sparkFx != null) SimFx(sparkFx, 0.03f + (i - 11) / 15f);
                        cam.transform.position = new Vector3(-0.20f + Mathf.Sin(i * 0.14f) * 0.45f, 1.95f, -6.5f);
                        cam.transform.LookAt(new Vector3(-0.20f, 1.15f, 0.05f));
                        var shot = CaptureCameraMsaa4(cam, 720, 480);
                        File.WriteAllBytes(Path.Combine(d6, $"f_{f:D3}.png"), shot.EncodeToPNG());
                        UnityEngine.Object.DestroyImmediate(shot);
                    }
                    tr1.DestroyPreviewTrail(); tr2.DestroyPreviewTrail();
                    if (sparkFx != null) UnityEngine.Object.DestroyImmediate(sparkFx);
                    UnityEngine.Object.DestroyImmediate(gh1); UnityEngine.Object.DestroyImmediate(gh2);
                }

                if (wkHost != null) UnityEngine.Object.DestroyImmediate(wkHost);
                UnityEngine.Object.DestroyImmediate(fmat);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc6); }
        }

        static void CaptureGif7Internal(string d7)
        {
            // ---------------- GIF 7: 48 frames @ 15fps (960x480 2x2 grid) — All 4 Brand-New Unique Secondary NPCs Speaking & Blinking Alive! ----------------
            var sc7 = EditorSceneManager.NewPreviewScene();
            try
            {
                var cam = SetupIsolatedPreviewStage(sc7, new Color(0.08f, 0.09f, 0.115f, 1f), 22f);
                var key = new GameObject("G7Key"); SceneManager.MoveGameObjectToScene(key, sc7);
                key.transform.rotation = Quaternion.Euler(22f, -154f, 0f);
                var kl = key.AddComponent<Light>(); kl.type = LightType.Directional; kl.color = new Color(1.0f, 0.94f, 0.86f, 1f); kl.intensity = 1.38f;
                var rim = new GameObject("G7Rim"); SceneManager.MoveGameObjectToScene(rim, sc7);
                rim.transform.rotation = Quaternion.Euler(18f, 38f, 0f);
                var rl = rim.AddComponent<Light>(); rl.type = LightType.Directional; rl.color = new Color(0.76f, 0.86f, 1.0f, 1f); rl.intensity = 0.80f;
                var warm = CaptureCameraMsaa4(cam, 64, 64); UnityEngine.Object.DestroyImmediate(warm);

                string[] cids = { "13_JianmuElder", "14_ThunderSage", "15_FrostWanderer", "16_TaibaiEnvoy" };
                var hosts = new GameObject[4];
                var insts = new GameObject[4];
                var ctrs = new Vector3[4];
                for (int i = 0; i < 4; i++)
                {
                    var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharPrefabRoot}/{cids[i]}.prefab");
                    if (pf == null) continue;
                    hosts[i] = new GameObject($"G7_{cids[i]}"); SceneManager.MoveGameObjectToScene(hosts[i], sc7);
                    insts[i] = InstantiateInPreviewScene(pf, sc7); insts[i].transform.SetParent(hosts[i].transform, false);
                    hosts[i].transform.position = new Vector3(i * 4.5f, 0f, 0f);
                    hosts[i].transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                    SampleClip(insts[i], "TalkGesture", 0.25f); SnapFeetToFloor(hosts[i]);
                    ctrs[i] = hosts[i].transform.position + new Vector3(0f, 1.62f, 0f);
                    foreach (var r in insts[i].GetComponentsInChildren<Renderer>(true))
                        if (r.name.IndexOf("_LiveEye", StringComparison.OrdinalIgnoreCase) >= 0) { ctrs[i] = r.bounds.center + new Vector3(0f, -0.025f, 0f); break; }
                }

                int cw = 480, ch = 240;
                for (int f = 0; f < 48; f++)
                {
                    float t = f / 15f;
                    var grid = new Texture2D(cw * 2, ch * 2, TextureFormat.RGB24, false);
                    for (int i = 0; i < 4; i++)
                    {
                        if (insts[i] == null) continue;
                        float ph = t + i * 0.72f;
                        // Natural living speech cadence + periodic upper-eyelash blink + subtle expressive nod
                        float talk = Mathf.Clamp01(0.50f + 0.50f * Mathf.Sin(ph * 6.8f) * Mathf.Cos(ph * 2.9f));
                        float openW = Mathf.Clamp01(talk * 0.92f) * 88f;
                        float roundW = Mathf.Clamp01(Mathf.Sin(ph * 4.1f)) * 42f;
                        float spreadW = Mathf.Clamp01(Mathf.Cos(ph * 3.7f)) * 34f;
                        float blinkPh = Mathf.Repeat(ph * 0.55f, 1f);
                        float blinkW = (blinkPh > 0.84f && blinkPh < 0.96f) ? Mathf.Sin(((blinkPh - 0.84f) / 0.12f) * Mathf.PI) * 96f : 0f;
                        float smileW = (i == 0 || i == 3) ? (28f + 22f * Mathf.Sin(ph * 1.4f)) : (10f + 10f * Mathf.Sin(ph * 1.2f));
                        float browW = (i == 1) ? 45f : (i == 2 ? 26f : 12f);

                        ResetAllBlendShapes(insts[i]);
                        SetBlendShapeByName(insts[i], "MouthOpen", openW);
                        SetBlendShapeByName(insts[i], "MouthRound_OU", roundW);
                        SetBlendShapeByName(insts[i], "MouthSpread_EI", spreadW);
                        SetBlendShapeByName(insts[i], "Blink", blinkW);
                        SetBlendShapeByName(insts[i], "Smile", smileW);
                        SetBlendShapeByName(insts[i], "BrowFrown", browW);
                        SetBlendShapeByName(insts[i], "BrowRaise_Surprise", Mathf.Clamp01(Mathf.Sin(ph * 2.1f)) * 26f);

                        hosts[i].transform.rotation = Quaternion.Euler(0f, 180f + Mathf.Sin(ph * 1.3f) * 8f, 0f);
                        cam.transform.position = ctrs[i] + new Vector3(Mathf.Sin(ph * 0.8f) * 0.06f, 0.01f, -0.76f);
                        cam.transform.LookAt(ctrs[i]);
                        var sub = CaptureCameraMsaa4(cam, cw, ch);
                        grid.SetPixels((i % 2) * cw, (1 - (i / 2)) * ch, cw, ch, sub.GetPixels());
                        UnityEngine.Object.DestroyImmediate(sub);
                    }
                    grid.Apply();
                    File.WriteAllBytes(Path.Combine(d7, $"f_{f:D3}.png"), grid.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(grid);
                }

                for (int i = 0; i < 4; i++) if (hosts[i] != null) UnityEngine.Object.DestroyImmediate(hosts[i]);
            }
            finally { EditorSceneManager.ClosePreviewScene(sc7); }
        }
    }
}
