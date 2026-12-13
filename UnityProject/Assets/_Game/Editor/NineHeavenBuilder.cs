using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Zaomeng;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 生成九重天第三人称测试场景：三层台地 + 天柱 + 云海 + 玩家 + 敌人 + 轨道相机。
    /// 菜单：Tools/造梦西游/③ 生成九重天测试场景（第三人称）
    /// </summary>
    public static class NineHeavenBuilder
    {
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_TP.unity";
        const string MatDir = "Assets/_Game/Generated/Materials";

        const int LayerPlayer = 6;
        const int LayerEnemy = 7;

        [MenuItem("Tools/造梦西游/③ 生成九重天测试场景（第三人称）", false, 3)]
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

        static void Build(bool openAfter)
        {
            EnsureFolder(MatDir);
            EnsureFolder("Assets/_Game/Scenes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.75f);
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.72f, 0.78f, 0.92f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.008f;

            // 灯光
            GameObject sunObj = new GameObject("Sun");
            Light sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.7f;
            sunObj.transform.rotation = Quaternion.Euler(46f, -28f, 0f);

            GameObject fillObj = new GameObject("Fill");
            Light fill = fillObj.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.5f, 0.62f, 0.9f);
            fill.intensity = 0.35f;
            fill.shadows = LightShadows.None;
            fillObj.transform.rotation = Quaternion.Euler(18f, 160f, 0f);

            Material marble = Mat("Marble", new Color(0.86f, 0.85f, 0.82f), 0.35f);
            Material gold = Mat("Gold", new Color(0.85f, 0.66f, 0.28f), 0.55f);
            Material stone = Mat("Stone", new Color(0.6f, 0.58f, 0.55f), 0.2f);
            Material cloud = MatTransparent("CloudSea", new Color(0.92f, 0.95f, 1f, 0.55f));
            Material pBody = Mat("TP_PlayerBody", new Color(0.78f, 0.24f, 0.18f), 0.3f);
            Material pSkin = Mat("TP_PlayerSkin", new Color(0.95f, 0.79f, 0.62f), 0.25f);
            Material pGold = MatEmissive("TP_PlayerGold", new Color(0.95f, 0.78f, 0.32f), new Color(0.3f, 0.2f, 0.04f));
            Material pDark = Mat("TP_PlayerDark", new Color(0.12f, 0.1f, 0.09f), 0.1f);
            Material eBody = Mat("TP_EnemyBody", new Color(0.35f, 0.42f, 0.5f), 0.25f);
            Material eEye = MatEmissive("TP_EnemyEye", new Color(1f, 0.55f, 0.2f), new Color(0.9f, 0.35f, 0.05f));

            Transform env = new GameObject("Environment").transform;

            // 三层台地
            Box(env, "Terrace_1", new Vector3(0f, -0.5f, 0f), new Vector3(44f, 1f, 44f), marble);
            Box(env, "Terrace_2", new Vector3(0f, 5.5f, 26f), new Vector3(32f, 1f, 22f), marble);
            Box(env, "Terrace_3", new Vector3(0f, 13.5f, 46f), new Vector3(24f, 1f, 18f), marble);

            // 台阶（连接 1→2）
            for (int i = 0; i < 6; i++)
            {
                float y = 0.5f + i * 0.85f;
                float z = 12f + i * 1.4f;
                Box(env, "Step_A_" + i, new Vector3(0f, y, z), new Vector3(6f, 0.9f, 1.5f), stone);
            }

            // 台阶（连接 2→3）
            for (int i = 0; i < 8; i++)
            {
                float y = 6.5f + i * 0.9f;
                float z = 35f + i * 1.4f;
                Box(env, "Step_B_" + i, new Vector3(0f, y, z), new Vector3(5f, 0.9f, 1.5f), stone);
            }

            // 天柱
            Box(env, "SkyPillar", new Vector3(-14f, 26f, 34f), new Vector3(3.2f, 56f, 3.2f), marble);
            Box(env, "SkyPillar_Cap", new Vector3(-14f, 54.5f, 34f), new Vector3(5f, 1.2f, 5f), gold);

            // 南天门牌坊
            Box(env, "Gate_L", new Vector3(-5f, 4f, 8f), new Vector3(1f, 8f, 1f), gold);
            Box(env, "Gate_R", new Vector3(5f, 4f, 8f), new Vector3(1f, 8f, 1f), gold);
            Box(env, "Gate_Beam", new Vector3(0f, 8.2f, 8f), new Vector3(11f, 1f, 1.2f), gold);

            // 云海
            GameObject sea = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sea.name = "CloudSea";
            sea.transform.SetParent(env, false);
            sea.transform.position = new Vector3(0f, -9f, 20f);
            sea.transform.localScale = new Vector3(400f, 0.5f, 400f);
            Object.DestroyImmediate(sea.GetComponent<Collider>());
            sea.GetComponent<MeshRenderer>().sharedMaterial = cloud;

            // 玩家
            GameObject player = CreatePlayer(new Vector3(0f, 0.2f, -12f), pBody, pSkin, pGold, pDark);

            // 敌人
            Transform enemies = new GameObject("Enemies").transform;
            CreateDummyEnemy(enemies, "天兵·甲", new Vector3(-6f, 0.2f, -2f), 60f, eBody, eEye);
            CreateDummyEnemy(enemies, "天兵·乙", new Vector3(7f, 0.2f, 2f), 60f, eBody, eEye);
            CreateDummyEnemy(enemies, "天兵·丙", new Vector3(0f, 6.2f, 24f), 80f, eBody, eEye);

            // 相机
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.72f, 0.88f);
            camObj.AddComponent<AudioListener>();
            camObj.transform.position = new Vector3(0f, 3f, -18f);

            OrbitCamera orbit = camObj.AddComponent<OrbitCamera>();
            orbit.target = player.transform;
            orbit.lockOn = player.GetComponent<LockOnSystem>();
            orbit.collisionMask = ~0;
            orbit.SnapBehind();

            // 相机创建得比玩家晚，这里回填引用
            ThirdPersonController tpc = player.GetComponent<ThirdPersonController>();
            if (tpc != null) tpc.cameraTransform = camObj.transform;
            PlayerCombatTP combat = player.GetComponent<PlayerCombatTP>();
            if (combat != null) combat.orbitCamera = orbit;

            // 管理器
            GameObject gmObj = new GameObject("GameManager");
            GameManager gm = gmObj.AddComponent<GameManager>();
            HUD hud = gmObj.AddComponent<HUD>();

            gm.playerTransform = player.transform;
            gm.playerHealth = player.GetComponent<Damageable>();
            gm.playerEquipment = player.GetComponent<PlayerEquipment>();
            gm.spawnPoint = player.transform;
            gm.requireBoss = false;

            hud.game = gm;
            hud.playerHealth = gm.playerHealth;
            hud.equipment = gm.playerEquipment;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            AddSceneToBuildSettings();

            Debug.Log("[造梦西游] 九重天第三人称测试场景已生成：" + ScenePath);

            if (openAfter)
            {
                EditorSceneManager.OpenScene(ScenePath);
                Selection.activeGameObject = player;
                SceneView.lastActiveSceneView?.FrameSelected();
            }
        }

        // ---------- 玩家 ----------

        static GameObject CreatePlayer(Vector3 pos, Material body, Material skin, Material gold, Material dark)
        {
            GameObject root = new GameObject("Player");
            root.layer = LayerPlayer;
            root.transform.position = pos;

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 1.75f;
            cc.radius = 0.36f;
            cc.center = new Vector3(0f, 0.88f, 0f);
            cc.slopeLimit = 55f;
            cc.stepOffset = 0.4f;
            cc.skinWidth = 0.03f;

            Damageable health = root.AddComponent<Damageable>();
            health.maxHealth = 120f;
            health.invulnerableAfterHit = 0.55f;

            PlayerEquipment equip = root.AddComponent<PlayerEquipment>();
            equip.health = health;
            equip.baseMaxHealth = 120f;

            // 视觉
            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            Prim(PrimitiveType.Capsule, "Legs", visual, new Vector3(0f, 0.32f, 0f), new Vector3(0.5f, 0.28f, 0.5f), body);
            Prim(PrimitiveType.Capsule, "Torso", visual, new Vector3(0f, 0.92f, 0f), new Vector3(0.62f, 0.48f, 0.62f), body);
            Prim(PrimitiveType.Sphere, "Chest", visual, new Vector3(0f, 1.02f, 0.04f), new Vector3(0.52f, 0.42f, 0.52f), gold);
            Prim(PrimitiveType.Sphere, "Head", visual, new Vector3(0f, 1.52f, 0f), Vector3.one * 0.6f, skin);
            Prim(PrimitiveType.Sphere, "Ear_L", visual, new Vector3(-0.3f, 1.54f, 0f), new Vector3(0.16f, 0.2f, 0.12f), skin);
            Prim(PrimitiveType.Sphere, "Ear_R", visual, new Vector3(0.3f, 1.54f, 0f), new Vector3(0.16f, 0.2f, 0.12f), skin);
            Prim(PrimitiveType.Sphere, "Eye_L", visual, new Vector3(-0.13f, 1.56f, 0.26f), Vector3.one * 0.09f, dark);
            Prim(PrimitiveType.Sphere, "Eye_R", visual, new Vector3(0.13f, 1.56f, 0.26f), Vector3.one * 0.09f, dark);
            Prim(PrimitiveType.Cylinder, "Crown", visual, new Vector3(0f, 1.76f, 0f), new Vector3(0.52f, 0.03f, 0.52f), gold);
            Prim(PrimitiveType.Capsule, "Arm_L", visual, new Vector3(-0.38f, 0.98f, 0f), new Vector3(0.15f, 0.28f, 0.15f), body, Quaternion.Euler(0f, 0f, 14f));
            Prim(PrimitiveType.Capsule, "Arm_R", visual, new Vector3(0.38f, 0.98f, 0f), new Vector3(0.15f, 0.28f, 0.15f), body, Quaternion.Euler(0f, 0f, -14f));
            // 金箍棒（背在身后）
            Prim(PrimitiveType.Cylinder, "Staff", visual, new Vector3(0f, 1.05f, -0.32f), new Vector3(0.07f, 0.9f, 0.07f), gold, Quaternion.Euler(0f, 0f, 18f));

            // 判定盒
            GameObject hbObj = new GameObject("Hitbox");
            hbObj.transform.SetParent(root.transform, false);
            Hitbox hb = hbObj.AddComponent<Hitbox>();
            hb.owner = root;
            hb.localCenter = new Vector3(0f, 1f, 1.1f);
            hb.halfExtents = new Vector3(1.1f, 1f, 1.1f);
            hb.targetMask = 1 << LayerEnemy;

            ThirdPersonController tpc = root.AddComponent<ThirdPersonController>();
            tpc.cameraTransform = Camera.main != null ? Camera.main.transform : null;

            LockOnSystem los = root.AddComponent<LockOnSystem>();
            los.enemyMask = 1 << LayerEnemy;

            PlayerCombatTP combat = root.AddComponent<PlayerCombatTP>();
            combat.hitbox = hb;
            combat.controller = tpc;
            combat.lockOn = los;
            combat.equipment = equip;

            return root;
        }

        static void CreateDummyEnemy(Transform parent, string name, Vector3 pos, float hp, Material body, Material eye)
        {
            GameObject root = new GameObject(name);
            root.layer = LayerEnemy;
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 1.7f;
            cc.radius = 0.38f;
            cc.center = new Vector3(0f, 0.85f, 0f);
            cc.stepOffset = 0.35f;

            Damageable health = root.AddComponent<Damageable>();
            health.maxHealth = hp;

            Transform visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);

            Prim(PrimitiveType.Capsule, "Body", visual, new Vector3(0f, 0.85f, 0f), new Vector3(0.6f, 0.62f, 0.6f), body);
            Prim(PrimitiveType.Sphere, "Head", visual, new Vector3(0f, 1.55f, 0f), Vector3.one * 0.52f, body);
            Prim(PrimitiveType.Sphere, "Eye_L", visual, new Vector3(-0.12f, 1.58f, 0.22f), Vector3.one * 0.1f, eye);
            Prim(PrimitiveType.Sphere, "Eye_R", visual, new Vector3(0.12f, 1.58f, 0.22f), Vector3.one * 0.1f, eye);

            GameObject hbObj = new GameObject("Hitbox");
            hbObj.transform.SetParent(root.transform, false);
            Hitbox hb = hbObj.AddComponent<Hitbox>();
            hb.owner = root;
            hb.localCenter = new Vector3(0f, 1f, 1f);
            hb.halfExtents = new Vector3(0.9f, 0.9f, 0.9f);
            hb.targetMask = 1 << LayerPlayer;
            hb.damage = 9f;
            hb.knockback = 6f;

            LootDropper dropper = root.AddComponent<LootDropper>();
            dropper.coinCount = 3;

            EnemyAI ai = root.AddComponent<EnemyAI>();
            ai.displayName = name;
            ai.visual = visual;
            ai.hitbox = hb;
            ai.detectRange = 14f;
            ai.chaseSpeed = 4.2f;
            ai.attackRange = 2.4f;
            ai.attackDamage = 9f;
            ai.stationary = false;
        }

        // ---------- 工具 ----------

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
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
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static Material Mat(string name, Color color, float smoothness)
        {
            string path = MatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = color;
            m.SetFloat("_Glossiness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material MatEmissive(string name, Color color, Color emission)
        {
            string path = MatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.color = color;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material MatTransparent(string name, Color color)
        {
            string path = MatDir + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Mode", 3f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON");
            m.EnableKeyword("_ALPHABLEND_ON");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            m.color = color;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
            string leaf = System.IO.Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        static void AddSceneToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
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
    }
}
