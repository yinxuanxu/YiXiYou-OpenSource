using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using Zaomeng;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 在跑图场景里布置战斗：玩家挂 Damageable/TravelCombat/CombatHUD，
    /// 沿途放小怪（黑羽鸦，AI 生成的模型），Boss 圆盘上放 Boss（金翅鹰）。
    /// 模型是静态网格，用 HoverMotion 做浮动/摇摆。
    /// </summary>
    public static class BuildTravelBattle
    {
        const string MobFbxPath = "Assets/_Game/Models/Enemies/crow_rigged.fbx";
        const string BossFbxPath = "Assets/_Game/Models/Enemies/eagle_rigged.fbx";
        const string FallbackFbxPath = "Assets/_Game/Models/MonkeyRun.fbx";
        const string FallbackMatPath = "Assets/_Game/Generated/MonkeySkin.mat";
        const string ControllerPath = "Assets/_Game/Generated/MonkeyRun.controller";

        static TravelEnemyAI baiTemplateHolder;

        [MenuItem("Tools/造梦西游/⑤ 布置战斗（小怪+Boss）", false, 5)]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildScene();
        }

        public static void BuildAndValidate()
        {
            BuildScene();
            TravelValidator.SetupRunnerAndPlay();
        }

        public static void BuildAndQuit()
        {
            BuildScene();
            EditorApplication.Exit(0);
        }

        public static void BuildScene()
        {
            baiTemplateHolder = null;
            BuildMixamoCharacter.Build();          // 角色 + 相机 + 体力条
            Physics.SyncTransforms();

            var player = GameObject.Find("Player");
            if (player == null) { Debug.LogError("[Battle] Player 未找到"); return; }

            // ---- 玩家战斗组件 ----
            var health = player.GetComponent<Damageable>();
            if (health == null) health = player.AddComponent<Damageable>();
            health.maxHealth = 120f;
            health.ResetHealth();

            var combat = player.GetComponent<TravelCombat>();
            if (combat == null) combat = player.AddComponent<TravelCombat>();

            if (player.GetComponent<PlayerRespawn>() == null) player.AddComponent<PlayerRespawn>();
            if (player.GetComponent<StaffVisual>() == null) player.AddComponent<StaffVisual>();

            // 棍法动作：右手 IK（必须挂在 Animator 所在的物体上，否则 OnAnimatorIK 不会被调用）
            EnableIKPass(ControllerPath);
            var playerAnim = player.GetComponentInChildren<Animator>();
            if (playerAnim != null)
            {
                if (playerAnim.GetComponent<WukongPose>() == null)
                {
                    playerAnim.gameObject.AddComponent<WukongPose>();
                    Debug.Log("[Battle] WukongPose 已挂到 Animator 物体: " + playerAnim.gameObject.name);
                }
                if (playerAnim.GetComponent<WukongIK>() == null) playerAnim.gameObject.AddComponent<WukongIK>();
            }

            // 成长与存档
            Progress.EnsureLoaded();
            if (player.GetComponent<PlayerStats>() == null) player.AddComponent<PlayerStats>();
            var cp = player.GetComponent<CheckpointManager>();
            if (cp == null) cp = player.AddComponent<CheckpointManager>();
            cp.player = player.transform;
            // 每一重起点一个检查点：后续每重都是独立难关，死了不用重跑整条天阶
            cp.zMarks = new float[LevelLayout.TierCount];
            cp.names = new string[LevelLayout.TierCount];
            for (int i = 0; i < LevelLayout.TierCount; i++)
            {
                cp.zMarks[i] = LevelLayout.TierStart(i);
                cp.names[i] = "第 " + (i + 1) + " 重 · " + LevelLayout.TierNames[i];
            }

            // 法力池：技能改为耗蓝
            var mp = player.GetComponent<ManaPool>();
            if (mp == null) mp = player.AddComponent<ManaPool>();
            mp.maxMana = 100f;
            mp.regenPerSecond = 4.5f;
            mp.regenOnHit = 1.5f;
            combat.mana = mp;

            // 技能装配系统：技能全部做出来，但只能装 4 个
            var loadout = player.GetComponent<SkillLoadout>();
            if (loadout == null) loadout = player.AddComponent<SkillLoadout>();
            loadout.combat = combat;
            loadout.Load();

            var hudGo = GameObject.Find("TravelHUD");
            if (hudGo == null) hudGo = new GameObject("TravelHUD");
            var hud = hudGo.GetComponent<CombatHUD>();
            if (hud == null) hud = hudGo.AddComponent<CombatHUD>();
            hud.player = health;
            hud.combat = combat;
            hud.mana = mp;

            // 九重天氛围：按高度插值雾/光，右上角显示天名
            var realm = hudGo.GetComponent<RealmAtmosphere>();
            if (realm == null) realm = hudGo.AddComponent<RealmAtmosphere>();
            realm.player = player.transform;

            // 九重天背景（天空盒，不是几何体）——复用已有对象，避免多次构建后多个组件互相覆盖
            var skyGo = GameObject.Find("RealmSky");
            if (skyGo == null) skyGo = new GameObject("RealmSky");
            var sky = skyGo.GetComponent<RealmSky>();
            if (sky == null) sky = skyGo.AddComponent<RealmSky>();
            sky.player = player.transform;
            sky.previewTier = -1;          // 跟随玩家；想逐重看就在 Inspector 里设 0..8
            sky.blendZone = 0.25f;
            sky.showDebug = true;

            Inventory.Load();
            var menuComp = hudGo.GetComponent<MainMenu>();
            if (menuComp == null) menuComp = hudGo.AddComponent<MainMenu>();
            menuComp.enabled = true;    // 恢复：主菜单负责开始游戏/读档/解锁鼠标
            var invUi = hudGo.GetComponent<InventoryUI>();
            if (invUi == null) invUi = hudGo.AddComponent<InventoryUI>();

            var skillHud = hudGo.GetComponent<SkillHUD>();
            if (skillHud == null) skillHud = hudGo.AddComponent<SkillHUD>();
            skillHud.loadout = loadout;

            var flow = hudGo.GetComponent<GameFlow>();
            if (flow == null) flow = hudGo.AddComponent<GameFlow>();
            flow.player = health;

            // ---- 模型 ----
            ConfigureEnemyImporter(MobFbxPath);
            ConfigureEnemyImporter(BossFbxPath);
            var mobPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobFbxPath);
            var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossFbxPath);
            if (bossPrefab == null) bossPrefab = mobPrefab;         // Boss 还没生成时先用小怪放大
            if (mobPrefab == null)
            {
                mobPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FallbackFbxPath);
                Debug.LogWarning("[Battle] 敌人模型缺失，回退到猴子模型");
            }
            if (bossPrefab == null) bossPrefab = mobPrefab;

            bool usingMonkey = mobPrefab != null && mobPrefab.name.ToLower().Contains("monkeyrun");
            var avatar = AssetDatabase.LoadAllAssetsAtPath(FallbackFbxPath).OfType<Avatar>().FirstOrDefault();
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            Material mobMat, bossMat;
            if (usingMonkey)
            {
                mobMat = MakeTinted("Assets/_Game/Generated/EnemySkin_Mob.mat", new Color(0.72f, 0.58f, 0.95f));
                bossMat = MakeTinted("Assets/_Game/Generated/EnemySkin_Boss.mat", new Color(1f, 0.55f, 0.45f));
            }
            else
            {
                mobMat = MakeTextured("Assets/_Game/Models/Enemies/Textures/crow_texture_pbr_20250901.png",
                                      "Assets/_Game/Generated/Enemy_Crow.mat");
                bossMat = MakeTextured("Assets/_Game/Models/Enemies/Textures/eagle_texture_pbr_20250901.png",
                                       "Assets/_Game/Generated/Enemy_Eagle.mat");
            }

            // ---- 小怪：每一重中段各一只，九重外貌、招式与元素效果全部差异化 ----
            GameObject firstMob = null;
            for (int i = 0; i < LevelLayout.TierCount; i++)
            {
                float z = LevelLayout.TierCenter(i);
                float y = LevelLayout.Y(z) + 0.05f;
                string mobName = TierBirdSpecs[i].name;
                var e = SpawnEnemy(mobPrefab, avatar, ctrl, mobMat, new Vector3(0f, y, z), TierBirdSpecs[i].scale, 1.25f, mobName, false);
                ApplyTierBirdSpec(e, i, usingMonkey ? mobMat : GetOrCreateTierBirdMaterial(i));
                if (firstMob == null) firstMob = e;
                Debug.Log("[Battle] " + mobName + " @ z=" + z.ToString("F1") + " y=" + y.ToString("F2"));
            }

            // ---- 小鸦模板：Boss 召唤用（禁用状态，运行时 Instantiate） ----
            if (firstMob != null)
            {
                var template = Object.Instantiate(firstMob);
                template.name = "MinionTemplate";
                template.transform.position = new Vector3(0f, -60f, 0f);
                template.SetActive(false);
                var tai = template.GetComponent<TravelEnemyAI>();
                if (tai != null) { tai.isBoss = false; tai.minionTemplate = null; }
                ApplyTierBirdSpec(template, 8, usingMonkey ? mobMat : GetOrCreateTierBirdMaterial(8));
                template.transform.localScale = Vector3.one * 1.65f;
                baiTemplateHolder = tai;
            }

            // ---- Boss：圆盘中心 ----
            var boss = SpawnEnemy(bossPrefab, avatar, ctrl, bossMat,
                new Vector3(0f, LevelLayout.TopY + 0.05f, LevelLayout.ArenaZ),
                3.9f, 3.8f, 1.15f, "巫鹰", true);
            var bai = boss.GetComponent<TravelEnemyAI>();
            bai.displayName = "巫 鹰";
            bai.isBoss = true;
            bai.detectRange = 16f;
            bai.chaseSpeed = 3.2f;
            bai.attackDamage = 14f;
            bai.attackCooldown = 1.9f;
            bai.attackRange = 4.6f;     // 体型变大，攻击距离同步放大
            bai.attackRadius = 3.2f;
            bai.attackForward = 2.8f;
            bai.canPatrol = false;      // Boss 站桩镇守，不巡逻
            bai.canRespawn = false;
            if (baiTemplateHolder != null) bai.minionTemplate = baiTemplateHolder.gameObject;
            var bHealth = boss.GetComponent<Damageable>();
            if (bHealth != null) { bHealth.maxHealth = 320f; bHealth.ResetHealth(); }

            var gf = hudGo.GetComponent<GameFlow>();
            if (gf != null) gf.boss = bai;

            // 程序化石阶：替换被 Y 缩放拉长的旧 Step_*/Curb_*
            StairBuilder.Build();

            // 九重天门：Blender 批量生成的独立资产，每重起点一座
            RealmAssetPlacer.PlaceAll();

            // 九重天沿途分重布景、可走入支路/侧庭/避风亭与五类周期机关
            RouteSceneryBuilder.BuildAll();

            EnsureSceneInBuildSettings();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[Battle] 战斗布置完成：小怪 " + LevelLayout.TierCount + " + Boss 1，" +
                      "每重 " + LevelLayout.TierLength.ToString("F1") + "m，天阶终点 z=" +
                      LevelLayout.StairEndZ.ToString("F1") + "，Boss z=" + LevelLayout.ArenaZ.ToString("F1") +
                      "（模型=" + (usingMonkey ? "猴子回退" : mobPrefab.name) + "）");
        }

        /// <summary>
        /// AI 生成的 FBX 是厘米单位（Unity 会按 0.01 缩放，模型只剩 2cm），这里强制按米导入。
        /// </summary>
        static void ConfigureEnemyImporter(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) return;
            bool changed = false;
            if (imp.useFileScale) { imp.useFileScale = false; changed = true; }
            if (Mathf.Abs(imp.globalScale - 1f) > 0.001f) { imp.globalScale = 1f; changed = true; }
            if (!imp.importAnimation) { imp.importAnimation = true; }
            if (changed)
            {
                imp.SaveAndReimport();
                Debug.Log($"[Battle] 修正模型导入单位：{path}（useFileScale=false, globalScale=1）");
            }
        }

        /// <summary>把当前场景加进 Build Settings，否则"重新开始"无法 LoadScene。</summary>
        static void EnsureSceneInBuildSettings()
        {
            var scenePath = EditorSceneManager.GetActiveScene().path;
            if (string.IsNullOrEmpty(scenePath)) return;

            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < list.Count; i++)
                if (list[i].path == scenePath) return;

            list.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("[Battle] 场景已加入 Build Settings: " + scenePath);
        }

        /// <summary>给动画控制器打开 IK Pass，否则 OnAnimatorIK 不会被调用。</summary>
        static void EnableIKPass(string path)
        {
            var ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(path);
            if (ac == null) { Debug.LogWarning("[Battle] 控制器未找到: " + path); return; }
            bool changed = false;
            for (int i = 0; i < ac.layers.Length; i++)
            {
                if (!ac.layers[i].iKPass)
                {
                    ac.layers[i].iKPass = true;
                    changed = true;
                }
            }
            if (changed)
            {
                EditorUtility.SetDirty(ac);
                AssetDatabase.SaveAssets();
                Debug.Log("[Battle] 已为动画控制器开启 IK Pass");
            }
        }

        /// <summary>用 GLB 里提取的 base color 贴图建 Standard 材质。</summary>
        static Material MakeTextured(string texPath, string matPath)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) { Debug.LogWarning("[Battle] 贴图缺失: " + texPath); return null; }

            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(m, matPath);
            }
            m.shader = Shader.Find("Standard");
            m.SetTexture("_MainTex", tex);
            m.SetFloat("_Glossiness", 0.18f);
            m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        static Material MakeTinted(string path, Color tint)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(FallbackMatPath);
            if (src == null) return null;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(src);
                AssetDatabase.CreateAsset(m, path);
            }
            m.CopyPropertiesFromMaterial(src);
            if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        static GameObject SpawnEnemy(GameObject prefab, Avatar avatar, RuntimeAnimatorController ctrl,
                                     Material mat, Vector3 pos, float scale, float ccHeight, string name, bool boss)
        {
            return SpawnEnemy(prefab, avatar, ctrl, mat, pos, scale, ccHeight, boss ? 0.8f : 0.42f, name, boss);
        }

        static GameObject SpawnEnemy(GameObject prefab, Avatar avatar, RuntimeAnimatorController ctrl,
                                     Material mat, Vector3 pos, float scale, float ccHeight, float ccRadiusWorld, string name, bool boss)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);   // 面朝 -Z（玩家来路）
            go.transform.localScale = Vector3.one * scale;

            var cc = go.GetComponent<CharacterController>();
            if (cc == null) cc = go.AddComponent<CharacterController>();
            // CharacterController 的尺寸是局部空间，要除以缩放
            cc.height = ccHeight / scale;
            cc.radius = ccRadiusWorld / scale;
            cc.center = new Vector3(0f, ccHeight / scale * 0.5f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.35f / scale;

            var motor = go.GetComponent<Motor3D>();
            if (motor == null) motor = go.AddComponent<Motor3D>();
            motor.gravity = -36f;
            motor.lockZ = false;

            // 只有人形（猴子回退）才需要 Animator
            if (prefab.name.ToLower().Contains("monkeyrun"))
            {
                var animator = go.GetComponent<Animator>();
                if (animator == null) animator = go.AddComponent<Animator>();
                animator.runtimeAnimatorController = ctrl;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                if (avatar != null && avatar.isValid) animator.avatar = avatar;
            }

            var dmg = go.GetComponent<Damageable>();
            if (dmg == null) dmg = go.AddComponent<Damageable>();
            dmg.maxHealth = boss ? 320f : 60f;
            dmg.ResetHealth();

            var ai = go.GetComponent<TravelEnemyAI>();
            if (ai == null) ai = go.AddComponent<TravelEnemyAI>();
            ai.isBoss = boss;
            ai.displayName = name;

            // 有骨骼就走 BirdFlap 扇翅，没有就退回 HoverMotion 浮动
            bool rigged = go.GetComponentInChildren<SkinnedMeshRenderer>() != null;
            if (rigged)
            {
                var flap = go.GetComponent<BirdFlap>();
                if (flap == null) flap = go.AddComponent<BirdFlap>();
                flap.idleFlapAngle = boss ? 16f : 12f;
                flap.moveFlapAngle = boss ? 40f : 34f;
                flap.moveFlapSpeed = boss ? 5.5f : 7f;
                flap.headNodDeg = 0f;   // 头部保持刚性，避免歪头
                // 注意：hoverLift 在骨架的局部空间，会被模型缩放放大（Boss 缩放 3.9）
                flap.hoverLift = boss ? 0.12f : 0.16f;
                flap.hoverBob = boss ? 0.03f : 0.03f;
            }
            else
            {
                var hover = go.GetComponent<HoverMotion>();
                if (hover == null) hover = go.AddComponent<HoverMotion>();
                hover.bobAmplitude = boss ? 0.16f : 0.09f;
                hover.bobSpeed = boss ? 1.3f : 2.0f;
            }

            if (mat != null)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    int n = Mathf.Max(1, r.sharedMaterials.Length);
                    var mats = new Material[n];
                    for (int i = 0; i < n; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }
            }

            return go;
        }

        struct TierBirdSpec
        {
            public string name;
            public TravelEnemyAI.AttackStyle style;
            public TravelEnemyAI.HitEffectKind effect;
            public Color color;
            public float hp, dmg, speed, scale, windup, cooldown, radius;
            public float featherDmg, diveDmg;
        }

        static readonly TierBirdSpec[] TierBirdSpecs =
        {
            new TierBirdSpec { name = "云翼青鸦", style = TravelEnemyAI.AttackStyle.PeckLunge, effect = TravelEnemyAI.HitEffectKind.Physical, color = new Color(0.68f, 0.92f, 1.00f), hp = 56f, dmg = 7f, speed = 3.6f, scale = 1.85f, windup = 0.38f, cooldown = 1.40f, radius = 1.65f },
            new TierBirdSpec { name = "玄岩铁喙鸦", style = TravelEnemyAI.AttackStyle.HeavyPeck, effect = TravelEnemyAI.HitEffectKind.HeavyStagger, color = new Color(0.96f, 0.78f, 0.34f), hp = 72f, dmg = 10f, speed = 3.1f, scale = 1.95f, windup = 0.54f, cooldown = 1.75f, radius = 1.80f },
            new TierBirdSpec { name = "玉羽灵鸦", style = TravelEnemyAI.AttackStyle.FeatherShot, effect = TravelEnemyAI.HitEffectKind.ManaDrain, color = new Color(0.32f, 0.90f, 0.96f), hp = 78f, dmg = 8f, featherDmg = 7f, speed = 3.4f, scale = 1.92f, windup = 0.42f, cooldown = 1.50f, radius = 1.65f },
            new TierBirdSpec { name = "赤炎火鸦", style = TravelEnemyAI.AttackStyle.FlamePeck, effect = TravelEnemyAI.HitEffectKind.Burn, color = new Color(1.00f, 0.42f, 0.12f), hp = 88f, dmg = 9f, speed = 3.65f, scale = 1.98f, windup = 0.40f, cooldown = 1.45f, radius = 1.85f },
            new TierBirdSpec { name = "霜晶雪鸦", style = TravelEnemyAI.AttackStyle.FrostShot, effect = TravelEnemyAI.HitEffectKind.Freeze, color = new Color(0.46f, 0.90f, 1.00f), hp = 95f, dmg = 9f, featherDmg = 7.5f, speed = 3.3f, scale = 2.02f, windup = 0.44f, cooldown = 1.55f, radius = 1.70f },
            new TierBirdSpec { name = "紫电雷鸦", style = TravelEnemyAI.AttackStyle.VoltDive, effect = TravelEnemyAI.HitEffectKind.Shock, color = new Color(0.80f, 0.44f, 1.00f), hp = 104f, dmg = 10f, diveDmg = 12f, speed = 3.85f, scale = 2.06f, windup = 0.38f, cooldown = 1.45f, radius = 1.75f },
            new TierBirdSpec { name = "幽藤毒鸦", style = TravelEnemyAI.AttackStyle.VenomBarrage, effect = TravelEnemyAI.HitEffectKind.Poison, color = new Color(0.42f, 0.96f, 0.34f), hp = 112f, dmg = 10f, featherDmg = 8f, speed = 3.5f, scale = 2.10f, windup = 0.42f, cooldown = 1.50f, radius = 1.70f },
            new TierBirdSpec { name = "青琉护殿鸦", style = TravelEnemyAI.AttackStyle.WingGust, effect = TravelEnemyAI.HitEffectKind.Sunder, color = new Color(0.42f, 0.94f, 0.80f), hp = 124f, dmg = 12f, speed = 3.6f, scale = 2.16f, windup = 0.48f, cooldown = 1.60f, radius = 2.45f },
            new TierBirdSpec { name = "金乌神卫", style = TravelEnemyAI.AttackStyle.SolarElite, effect = TravelEnemyAI.HitEffectKind.SolarBurn, color = new Color(1.00f, 0.84f, 0.28f), hp = 140f, dmg = 14f, featherDmg = 10f, diveDmg = 15f, speed = 3.9f, scale = 2.25f, windup = 0.40f, cooldown = 1.45f, radius = 1.95f },
        };

        public static Material GetOrCreateTierBirdMaterial(int tierIdx)
        {
            int idx = Mathf.Clamp(tierIdx, 0, 8) + 1;
            System.IO.Directory.CreateDirectory("Assets/_Game/Generated/EnemyMats");
            string matPath = $"Assets/_Game/Generated/EnemyMats/Enemy_Bird_T{idx}.mat";
            string albPath = $"Assets/_Game/Models/Enemies/Textures/Tiers/Bird_T{idx}_Albedo.png";
            string emtPath = $"Assets/_Game/Models/Enemies/Textures/Tiers/Bird_T{idx}_Emission.png";
            string nrmPath = "Assets/_Game/Models/Enemies/Textures/crow_texture_pbr_20250901_normal.png";

            var nrmImp = AssetImporter.GetAtPath(nrmPath) as TextureImporter;
            if (nrmImp != null && nrmImp.textureType != TextureImporterType.NormalMap)
            {
                nrmImp.textureType = TextureImporterType.NormalMap;
                nrmImp.SaveAndReimport();
            }

            var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(albPath);
            var emt = AssetDatabase.LoadAssetAtPath<Texture2D>(emtPath);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);

            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard")) { name = $"Enemy_Bird_T{idx}" };
                AssetDatabase.CreateAsset(m, matPath);
            }
            m.shader = Shader.Find("Standard");
            m.SetColor("_Color", Color.white);
            if (alb != null) m.SetTexture("_MainTex", alb);
            if (nrm != null)
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", 0.9f);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Metallic", idx == 3 || idx == 8 || idx == 9 ? 0.25f : 0.08f);
            m.SetFloat("_Glossiness", idx == 5 ? 0.48f : (idx == 9 || idx == 8 ? 0.42f : 0.26f));
            if (emt != null)
            {
                m.SetTexture("_EmissionMap", emt);
                m.SetColor("_EmissionColor", Color.white * 1.45f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void ApplyTierBirdSpec(GameObject go, int tierIdx, Material mat)
        {
            var spec = TierBirdSpecs[Mathf.Clamp(tierIdx, 0, TierBirdSpecs.Length - 1)];
            go.name = spec.name;
            go.transform.localScale = Vector3.one * spec.scale;

            var cc = go.GetComponent<CharacterController>();
            if (cc != null)
            {
                float ccHeight = 1.25f, ccRadiusWorld = 0.42f;
                cc.height = ccHeight / spec.scale;
                cc.radius = ccRadiusWorld / spec.scale;
                cc.center = new Vector3(0f, ccHeight / spec.scale * 0.5f, 0f);
                cc.stepOffset = 0.35f / spec.scale;
            }

            var dmg = go.GetComponent<Damageable>();
            if (dmg != null) { dmg.maxHealth = spec.hp; dmg.ResetHealth(); }

            var ai = go.GetComponent<TravelEnemyAI>();
            if (ai != null)
            {
                ai.isBoss = false;
                ai.tierIndex = tierIdx;
                ai.displayName = spec.name;
                ai.attackStyle = spec.style;
                ai.hitEffect = spec.effect;
                ai.elementColor = spec.color;
                ai.detectRange = 12.5f;
                ai.chaseSpeed = spec.speed;
                ai.attackDamage = spec.dmg;
                ai.attackRange = 2.4f;
                ai.attackRadius = spec.radius;
                ai.windupTime = spec.windup;
                ai.attackCooldown = spec.cooldown;
                if (spec.featherDmg > 0f)
                {
                    ai.featherDamage = spec.featherDmg;
                    ai.featherMinRange = 4.0f;
                    ai.featherMaxRange = 13.5f;
                    ai.featherCooldown = 4.0f;
                }
                if (spec.diveDmg > 0f)
                {
                    ai.diveDamage = spec.diveDmg;
                    ai.diveMinRange = 4.6f;
                    ai.diveMaxRange = 12.5f;
                    ai.diveCooldown = 5.5f;
                }
            }

            if (mat != null)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    int n = Mathf.Max(1, r.sharedMaterials.Length);
                    var mats = new Material[n];
                    for (int k = 0; k < n; k++) mats[k] = mat;
                    r.sharedMaterials = mats;
                    EditorUtility.SetDirty(r);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            }
            EditorUtility.SetDirty(go);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            if (ai != null) PrefabUtility.RecordPrefabInstancePropertyModifications(ai);
            if (dmg != null) PrefabUtility.RecordPrefabInstancePropertyModifications(dmg);
        }

        [MenuItem("Tools/造梦西游/⑫ 升级九重妖鸟（外貌+动作+元素）", false, 12)]
        public static void UpgradeTierEnemiesInScene()
        {
            AssetDatabase.Refresh();
            int updated = UpgradeTierEnemiesInSceneCore();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[Battle] 已升级场景中全部九重妖鸟（专属羽色/前啄动作/九重差异化元素攻击），共 " + updated + " 只。");
        }

        public static int UpgradeTierEnemiesInSceneCore()
        {
            var all = Object.FindObjectsOfType<TravelEnemyAI>(true);
            int updated = 0;
            for (int i = 0; i < all.Length; i++)
            {
                var ai = all[i];
                if (ai == null || ai.isBoss) continue;
                int t = LevelLayout.TierAt(ai.transform.position.z);
                if (ai.gameObject.name == "MinionTemplate")
                {
                    ApplyTierBirdSpec(ai.gameObject, 8, GetOrCreateTierBirdMaterial(8));
                    ai.gameObject.name = "MinionTemplate";
                    ai.transform.localScale = Vector3.one * 1.65f;
                }
                else
                {
                    ApplyTierBirdSpec(ai.gameObject, t, GetOrCreateTierBirdMaterial(t));
                }
                updated++;
            }
            return updated;
        }
    }
}
