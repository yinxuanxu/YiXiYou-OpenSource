using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Zaomeng;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 一键生成可玩的 2.5D 横版测试关卡：地形、玩家、小怪、Boss、摄像机、HUD 全部用代码搭。
    /// 菜单：Tools/造梦西游/① 一键生成测试关卡
    /// 命令行：-executeMethod Zaomeng.EditorTools.PrototypeBuilder.BuildFromCommandLine
    /// </summary>
    public static class PrototypeBuilder
    {
        const string GeneratedRoot = "Assets/_Game/Generated";
        const string MaterialDir = GeneratedRoot + "/Materials";
        const string SceneDir = "Assets/_Game/Scenes";
        const string ScenePath = SceneDir + "/Prototype.unity";

        const int LayerPlayer = 6;
        const int LayerEnemy = 7;

        // ---------- 入口 ----------

        [MenuItem("Tools/造梦西游/① 一键生成测试关卡", false, 1)]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build(true);
        }

        public static void BuildFromCommandLine()
        {
            Build(false);
            EditorApplication.Exit(0);
        }

        // ---------- 主流程 ----------

        static void Build(bool openAfterBuild)
        {
            EnsureLayers();
            EnsureFolder(GeneratedRoot);
            EnsureFolder(MaterialDir);
            EnsureFolder(SceneDir);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SetupEnvironment();
            BuildLighting();

            Transform env = new GameObject("Environment").transform;

            BuildGround(env);
            BuildPlatforms(env);
            BuildDecor(env);
            BuildGate(env);

            // 玩家
            Material pBody = Mat("PlayerBody", new Color(0.76f, 0.22f, 0.17f), 0.3f);
            Material pSkin = Mat("PlayerSkin", new Color(0.95f, 0.78f, 0.61f), 0.25f);
            Material pGold = MatEmissive("PlayerGold", new Color(0.95f, 0.76f, 0.3f), new Color(0.35f, 0.24f, 0.05f));
            Material pDark = Mat("PlayerDark", new Color(0.12f, 0.1f, 0.09f));

            GameObject player = CreatePlayer(new Vector3(-9f, 1.35f, 0f), pBody, pSkin, pGold, pDark);

            // 敌人
            Material eBody = Mat("EnemyBody", new Color(0.27f, 0.44f, 0.3f), 0.2f);
            Material eSkin = Mat("EnemySkin", new Color(0.42f, 0.6f, 0.4f), 0.2f);
            Material eEye = MatEmissive("EnemyEye", new Color(1f, 0.78f, 0.2f), new Color(0.9f, 0.55f, 0.05f));
            Material eHorn = Mat("EnemyHorn", new Color(0.86f, 0.82f, 0.7f), 0.3f);

            Transform enemyRoot = new GameObject("Enemies").transform;

            CreateEnemy(enemyRoot, "小妖·甲", new Vector3(2f, 0.05f, 0f), 60f, eBody, eSkin, eEye, eHorn, false, 1.6f);
            CreateEnemy(enemyRoot, "小妖·乙", new Vector3(9f, 0.05f, 0f), 60f, eBody, eSkin, eEye, eHorn, false, 1.6f);
            CreateEnemy(enemyRoot, "小妖·丙", new Vector3(21f, 0.05f, 0f), 70f, eBody, eSkin, eEye, eHorn, false, 1.6f);
            CreateEnemy(enemyRoot, "小妖·丁", new Vector3(30f, 0.05f, 0f), 70f, eBody, eSkin, eEye, eHorn, false, 1.6f);
            CreateEnemy(enemyRoot, "狼妖", new Vector3(38f, 0.05f, 0f), 90f, eBody, eSkin, eEye, eHorn, false, 1.9f);

            // Boss
            Material bBody = Mat("BossBody", new Color(0.34f, 0.2f, 0.38f), 0.35f);
            Material bSkin = Mat("BossSkin", new Color(0.45f, 0.3f, 0.5f), 0.3f);
            Material bEye = MatEmissive("BossEye", new Color(1f, 0.24f, 0.14f), new Color(1f, 0.15f, 0.05f));
            Material bHorn = Mat("BossHorn", new Color(0.9f, 0.86f, 0.72f), 0.4f);

            GameObject boss = CreateBoss(new Vector3(52f, 0.05f, 0f), bBody, bSkin, bEye, bHorn);

            // 摄像机
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.12f, 0.1f, 0.18f);
            camObj.transform.position = new Vector3(-9f, 5.6f, -12f);
            camObj.AddComponent<AudioListener>();
            CameraFollow follow = camObj.AddComponent<CameraFollow>();
            follow.target = player.transform;
            follow.offset = new Vector3(0f, 3.4f, -12f);
            follow.minX = -10f;
            follow.maxX = 62f;
            follow.minY = 3.2f;
            follow.maxY = 7f;

            // 管理器
            GameObject gmObj = new GameObject("GameManager");
            GameManager gm = gmObj.AddComponent<GameManager>();
            HUD hud = gmObj.AddComponent<HUD>();

            gm.playerTransform = player.transform;
            gm.playerController = player.GetComponent<PlayerController3D>();
            gm.playerHealth = player.GetComponent<Damageable>();
            gm.playerEquipment = player.GetComponent<PlayerEquipment>();
            gm.cameraFollow = follow;
            gm.boss = boss.GetComponent<EnemyAI>();
            gm.spawnPoint = player.transform;

            hud.game = gm;
            hud.playerHealth = gm.playerHealth;
            hud.combat = player.GetComponent<PlayerCombat>();
            hud.equipment = gm.playerEquipment;
            hud.boss = gm.boss;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            AddSceneToBuildSettings();

            if (openAfterBuild)
            {
                EditorSceneManager.OpenScene(ScenePath);
                Selection.activeGameObject = player;
                SceneView.lastActiveSceneView?.FrameSelected();
            }

            Debug.Log("[造梦西游] 测试关卡已生成：" + ScenePath + "，直接点 Play 即可试玩。");
        }

        // ---------- 环境 ----------

        static void SetupEnvironment()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.38f, 0.48f);
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.14f, 0.12f, 0.22f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.016f;
        }

        static void BuildLighting()
        {
            GameObject lightObj = new GameObject("Directional Light");
            Light light = lightObj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.94f, 0.84f);
            light.intensity = 1.15f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.75f;
            lightObj.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            GameObject fillObj = new GameObject("Fill Light");
            Light fill = fillObj.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.45f, 0.5f, 0.85f);
            fill.intensity = 0.28f;
            fill.shadows = LightShadows.None;
            fillObj.transform.rotation = Quaternion.Euler(20f, 150f, 0f);
        }

        static void BuildGround(Transform env)
        {
            Material ground = Mat("Ground", new Color(0.30f, 0.27f, 0.24f));
            Material top = Mat("GroundTop", new Color(0.44f, 0.38f, 0.28f));

            Box(env, "Ground_Main", new Vector3(25f, -0.6f, 0f), new Vector3(84f, 1.2f, 6f), ground);
            Box(env, "Ground_Top", new Vector3(25f, -0.04f, 0f), new Vector3(84f, 0.1f, 6f), top);

            // 左侧起点平台
            Box(env, "Ground_Start", new Vector3(-10f, 0.3f, 0f), new Vector3(8f, 1.8f, 6f), ground);

            // 边界墙
            Box(env, "Wall_Left", new Vector3(-14f, 5f, 0f), new Vector3(1f, 12f, 6f), ground);
            Box(env, "Wall_Right", new Vector3(67f, 5f, 0f), new Vector3(1f, 12f, 6f), ground);
        }

        static void BuildPlatforms(Transform env)
        {
            Material plat = Mat("Platform", new Color(0.36f, 0.31f, 0.26f));

            Box(env, "Platform_1", new Vector3(6f, 2.1f, 0f), new Vector3(4.5f, 0.45f, 4.5f), plat);
            Box(env, "Platform_2", new Vector3(14f, 3.5f, 0f), new Vector3(3.5f, 0.45f, 4.5f), plat);
            Box(env, "Platform_3", new Vector3(24f, 2.4f, 0f), new Vector3(5f, 0.45f, 4.5f), plat);
            Box(env, "Platform_4", new Vector3(33f, 3.2f, 0f), new Vector3(4f, 0.45f, 4.5f), plat);
            Box(env, "Platform_5", new Vector3(45f, 2.2f, 0f), new Vector3(6f, 0.45f, 4.5f), plat);

            // Boss 场地两边的石柱
            Box(env, "Pillar_L", new Vector3(44f, 3f, 1.8f), new Vector3(1.2f, 6f, 1.2f), plat);
            Box(env, "Pillar_R", new Vector3(60f, 3f, 1.8f), new Vector3(1.2f, 6f, 1.2f), plat);
        }

        static void BuildDecor(Transform env)
        {
            Material back = Mat("Background", new Color(0.20f, 0.17f, 0.28f));
            Material rock = Mat("Rock", new Color(0.26f, 0.24f, 0.28f));
            Material cloud = Mat("Cloud", new Color(0.78f, 0.78f, 0.86f));
            Material trunk = Mat("TreeTrunk", new Color(0.24f, 0.17f, 0.12f));
            Material leaf = Mat("TreeLeaf", new Color(0.18f, 0.34f, 0.24f));

            // 远景山体
            for (int i = 0; i < 9; i++)
            {
                float x = -12f + i * 9.5f;
                float h = 10f + (i % 3) * 5f;
                GameObject m = Box(env, "Mountain_" + i, new Vector3(x, h * 0.35f, 11f + (i % 2) * 3f), new Vector3(7f, h, 7f), back);
                m.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
            }

            // 云
            for (int i = 0; i < 7; i++)
            {
                GameObject c = Sphere(env, "Cloud_" + i, new Vector3(-8f + i * 11f, 9f + (i % 3) * 1.6f, 7f), Vector3.one * (2.4f + (i % 2) * 0.8f), cloud);
                c.transform.localScale = new Vector3(3.4f, 1.1f, 1.4f);
            }

            // 地面石块与树
            for (int i = 0; i < 14; i++)
            {
                float x = -8f + i * 5.3f;
                if (Mathf.Abs(x - 52f) < 8f) continue;
                GameObject r = Box(env, "Rock_" + i, new Vector3(x + 1.2f, 0.3f, 2.3f), new Vector3(0.8f, 0.6f, 0.7f), rock);
                r.transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);
            }

            for (int i = 0; i < 8; i++)
            {
                float x = -4f + i * 8.4f;
                if (Mathf.Abs(x - 52f) < 9f) continue;
                float z = -3.2f;
                Box(env, "Trunk_" + i, new Vector3(x, 1.4f, z), new Vector3(0.5f, 2.8f, 0.5f), trunk);
                Sphere(env, "Leaf_" + i, new Vector3(x, 3.4f, z), new Vector3(2.4f, 1.8f, 2.4f), leaf);
            }
        }

        static void BuildGate(Transform env)
        {
            Material gold = MatEmissive("GateGold", new Color(0.86f, 0.68f, 0.28f), new Color(0.25f, 0.16f, 0.03f));

            Box(env, "Gate_Pillar_L", new Vector3(63f, 2.2f, 0f), new Vector3(0.6f, 4.4f, 0.6f), gold);
            Box(env, "Gate_Pillar_R", new Vector3(65.6f, 2.2f, 0f), new Vector3(0.6f, 4.4f, 0.6f), gold);
            Box(env, "Gate_Beam", new Vector3(64.3f, 4.6f, 0f), new Vector3(3.4f, 0.6f, 0.7f), gold);
            Box(env, "Gate_Plaque", new Vector3(64.3f, 3.9f, 0f), new Vector3(2.2f, 0.9f, 0.25f), gold);
        }

        // ---------- 角色 ----------

        static GameObject CreatePlayer(Vector3 pos, Material bodyMat, Material skinMat, Material goldMat, Material darkMat)
        {
            GameObject root = new GameObject("Player");
            root.layer = LayerPlayer;
            root.transform.position = pos;

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.42f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.4f;
            cc.skinWidth = 0.03f;

            Motor3D motor = root.AddComponent<Motor3D>();
            motor.lockZ = true;
            motor.gravity = -36f;

            Damageable health = root.AddComponent<Damageable>();
            health.maxHealth = 100f;
            health.invulnerableAfterHit = 0.55f;
            health.flashColor = new Color(1f, 0.6f, 0.55f);

            PlayerEquipment equipment = root.AddComponent<PlayerEquipment>();
            equipment.health = health;
            equipment.baseMaxHealth = 100f;
            equipment.baseAttack = 8;

            Transform pivot = new GameObject("VisualPivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localRotation = Quaternion.Euler(0f, 90f, 0f);

            Transform body = new GameObject("Body").transform;
            body.SetParent(pivot, false);

            // 腿
            Prim(PrimitiveType.Capsule, "Leg_L", body, new Vector3(-0.19f, 0.3f, 0f), new Vector3(0.22f, 0.28f, 0.22f), bodyMat);
            Prim(PrimitiveType.Capsule, "Leg_R", body, new Vector3(0.19f, 0.3f, 0f), new Vector3(0.22f, 0.28f, 0.22f), bodyMat);

            // 身体
            Prim(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, 0.88f, 0f), new Vector3(0.72f, 0.52f, 0.72f), bodyMat);
            // 胸甲
            Prim(PrimitiveType.Sphere, "Chest", body, new Vector3(0f, 1.02f, 0.02f), new Vector3(0.62f, 0.5f, 0.62f), goldMat);

            // 手臂
            Prim(PrimitiveType.Capsule, "Arm_L", body, new Vector3(-0.44f, 0.95f, 0f), new Vector3(0.17f, 0.32f, 0.17f), bodyMat, Quaternion.Euler(0f, 0f, 18f));
            Prim(PrimitiveType.Capsule, "Arm_R", body, new Vector3(0.44f, 0.95f, 0f), new Vector3(0.17f, 0.32f, 0.17f), bodyMat, Quaternion.Euler(0f, 0f, -18f));

            // 头
            Prim(PrimitiveType.Sphere, "Head", body, new Vector3(0f, 1.55f, 0f), Vector3.one * 0.74f, skinMat);
            // 耳朵
            Prim(PrimitiveType.Sphere, "Ear_L", body, new Vector3(-0.37f, 1.57f, 0f), new Vector3(0.2f, 0.26f, 0.16f), skinMat);
            Prim(PrimitiveType.Sphere, "Ear_R", body, new Vector3(0.37f, 1.57f, 0f), new Vector3(0.2f, 0.26f, 0.16f), skinMat);
            // 眼睛
            Prim(PrimitiveType.Sphere, "Eye_L", body, new Vector3(-0.16f, 1.6f, 0.33f), Vector3.one * 0.11f, darkMat);
            Prim(PrimitiveType.Sphere, "Eye_R", body, new Vector3(0.16f, 1.6f, 0.33f), Vector3.one * 0.11f, darkMat);
            // 金箍
            Prim(PrimitiveType.Cylinder, "Crown", body, new Vector3(0f, 1.82f, 0f), new Vector3(0.62f, 0.035f, 0.62f), goldMat);
            // 尾巴
            Prim(PrimitiveType.Capsule, "Tail", body, new Vector3(0f, 0.95f, -0.42f), new Vector3(0.1f, 0.4f, 0.1f), bodyMat, Quaternion.Euler(30f, 0f, 0f));

            // 判定盒
            GameObject hbObj = new GameObject("Hitbox");
            hbObj.transform.SetParent(root.transform, false);
            Hitbox hb = hbObj.AddComponent<Hitbox>();
            hb.owner = root;
            hb.localCenter = new Vector3(0.95f, 0.95f, 0f);
            hb.halfExtents = new Vector3(0.85f, 0.8f, 0.9f);
            hb.targetMask = 1 << LayerEnemy;

            PlayerController3D controller = root.AddComponent<PlayerController3D>();
            controller.visualPivot = pivot;

            PlayerCombat combat = root.AddComponent<PlayerCombat>();
            combat.hitbox = hb;
            combat.controller = controller;
            combat.motor = motor;
            combat.equipment = equipment;

            CharacterWobble wobble = body.gameObject.AddComponent<CharacterWobble>();
            wobble.motor = motor;
            wobble.controller = controller;

            return root;
        }

        static GameObject CreateEnemy(Transform parent, string name, Vector3 pos, float hp, Material bodyMat, Material skinMat, Material eyeMat, Material hornMat, bool boss, float height)
        {
            GameObject root = new GameObject(name);
            root.layer = LayerEnemy;
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = height;
            cc.radius = height * 0.26f;
            cc.center = new Vector3(0f, height * 0.5f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.35f;

            Motor3D motor = root.AddComponent<Motor3D>();
            motor.lockZ = true;

            Damageable health = root.AddComponent<Damageable>();
            health.maxHealth = hp;
            health.flashColor = new Color(1f, 0.72f, 0.62f);

            Transform pivot = new GameObject("VisualPivot").transform;
            pivot.SetParent(root.transform, false);
            pivot.localRotation = Quaternion.Euler(0f, -90f, 0f);

            float s = height / 1.6f;

            Prim(PrimitiveType.Capsule, "Torso", pivot, new Vector3(0f, 0.72f * s, 0f), new Vector3(0.66f * s, 0.46f * s, 0.66f * s), bodyMat);
            Prim(PrimitiveType.Sphere, "Head", pivot, new Vector3(0f, 1.34f * s, 0f), Vector3.one * 0.66f * s, skinMat);

            Prim(PrimitiveType.Sphere, "Eye_L", pivot, new Vector3(-0.14f * s, 1.4f * s, 0.27f * s), Vector3.one * 0.13f * s, eyeMat);
            Prim(PrimitiveType.Sphere, "Eye_R", pivot, new Vector3(0.14f * s, 1.4f * s, 0.27f * s), Vector3.one * 0.13f * s, eyeMat);

            Prim(PrimitiveType.Cube, "Horn_L", pivot, new Vector3(-0.24f * s, 1.72f * s, 0f), new Vector3(0.09f, 0.3f, 0.09f) * s, hornMat, Quaternion.Euler(0f, 0f, 22f));
            Prim(PrimitiveType.Cube, "Horn_R", pivot, new Vector3(0.24f * s, 1.72f * s, 0f), new Vector3(0.09f, 0.3f, 0.09f) * s, hornMat, Quaternion.Euler(0f, 0f, -22f));

            Prim(PrimitiveType.Capsule, "Arm_L", pivot, new Vector3(-0.4f * s, 0.82f * s, 0f), new Vector3(0.15f, 0.28f, 0.15f) * s, bodyMat);
            Prim(PrimitiveType.Capsule, "Arm_R", pivot, new Vector3(0.4f * s, 0.82f * s, 0f), new Vector3(0.15f, 0.28f, 0.15f) * s, bodyMat);

            GameObject hbObj = new GameObject("Hitbox");
            hbObj.transform.SetParent(root.transform, false);
            Hitbox hb = hbObj.AddComponent<Hitbox>();
            hb.owner = root;
            hb.localCenter = new Vector3(0.85f * s, 0.85f * s, 0f);
            hb.halfExtents = new Vector3(0.7f * s, 0.7f * s, 0.8f * s);
            hb.targetMask = 1 << LayerPlayer;
            hb.damage = 8f;
            hb.knockback = 6f;

            LootDropper dropper = root.AddComponent<LootDropper>();
            dropper.coinCount = boss ? 8 : 3;
            dropper.weaponChance = boss ? 1f : 0.14f;
            dropper.armorChance = boss ? 1f : 0.1f;
            dropper.healthChance = boss ? 1f : 0.12f;

            EnemyAI ai = root.AddComponent<EnemyAI>();
            ai.displayName = name;
            ai.isBoss = boss;
            ai.superArmor = boss;
            ai.visual = pivot;
            ai.hitbox = hb;
            ai.attackDamage = boss ? 16f : 8f;
            ai.attackKnockback = boss ? 9f : 5.5f;
            ai.detectRange = boss ? 15f : 11f;
            ai.chaseSpeed = boss ? 4.6f : 4f;
            ai.attackRange = boss ? 2.8f : 2.1f;
            ai.attackCooldown = boss ? 1.9f : 1.5f;
            ai.windupTime = boss ? 0.62f : 0.48f;
            ai.recoverTime = boss ? 0.65f : 0.5f;
            ai.patrolRadius = boss ? 0f : 3.5f;
            ai.stationary = false;

            return root;
        }

        static GameObject CreateBoss(Vector3 pos, Material bodyMat, Material skinMat, Material eyeMat, Material hornMat)
        {
            Transform parent = new GameObject("Boss").transform;
            GameObject root = CreateEnemy(parent, "牛魔王", pos, 320f, bodyMat, skinMat, eyeMat, hornMat, true, 2.9f);
            root.transform.SetParent(null, true);

            // 给 Boss 加角和披风，做出体积感
            Transform pivot = root.transform.Find("VisualPivot");
            Prim(PrimitiveType.Cylinder, "Horn_Big_L", pivot, new Vector3(-0.42f, 2.5f, 0f), new Vector3(0.16f, 0.45f, 0.16f), hornMat, Quaternion.Euler(0f, 0f, 38f));
            Prim(PrimitiveType.Cylinder, "Horn_Big_R", pivot, new Vector3(0.42f, 2.5f, 0f), new Vector3(0.16f, 0.45f, 0.16f), hornMat, Quaternion.Euler(0f, 0f, -38f));
            Prim(PrimitiveType.Cube, "Cape", pivot, new Vector3(0f, 1.5f, -0.42f), new Vector3(1.5f, 1.7f, 0.08f), bodyMat, Quaternion.Euler(-8f, 0f, 0f));

            Object.DestroyImmediate(parent.gameObject);
            return root;
        }

        // ---------- 基础构件 ----------

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        static GameObject Sphere(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, Quaternion? localRot = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (localRot.HasValue) go.transform.localRotation = localRot.Value;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }

        // ---------- 资源 ----------

        static Material Mat(string name, Color color, float smoothness = 0.15f)
        {
            string path = MaterialDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = color;
            m.SetFloat("_Glossiness", smoothness);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material MatEmissive(string name, Color color, Color emission)
        {
            string path = MaterialDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = color;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.SetFloat("_Glossiness", 0.4f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(parent)) parent = parent.Replace("\\", "/");
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        static void AddSceneToBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == ScenePath)
                {
                    scenes[i].enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                    return;
                }
            }
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        static void EnsureLayers()
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return;

            SerializedObject tagManager = new SerializedObject(assets[0]);
            SerializedProperty layers = tagManager.FindProperty("layers");
            if (layers == null) return;

            SetLayer(layers, LayerPlayer, "Player");
            SetLayer(layers, LayerEnemy, "Enemy");
            tagManager.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }

        static void SetLayer(SerializedProperty layers, int index, string name)
        {
            if (index < 0 || index >= layers.arraySize) return;
            SerializedProperty element = layers.GetArrayElementAtIndex(index);
            if (string.IsNullOrEmpty(element.stringValue)) element.stringValue = name;
        }
    }
}
