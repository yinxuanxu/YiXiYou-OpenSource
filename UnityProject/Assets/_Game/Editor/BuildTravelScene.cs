using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using System.Collections.Generic;
using System.Linq;
using Zaomeng;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 把导入的 NineHeavenFull.fbx 场景 + monkey_final.fbx 角色组装成可跑场景。
    /// 菜单：Tools/造梦西游/④ 组装九重天跑图场景
    /// </summary>
    public static class BuildTravelScene
    {
        const string ScenePath = "Assets/_Game/Scenes/NineHeaven_Travel.unity";
        const string ModelPath = "Assets/_Game/Models/NineHeavenFull_v3.fbx";
        const string CharPath = "Assets/_Game/Models/monkey_final.fbx";

        // 关键数值统一从 LevelLayout 读：改它的 LengthScale 一处，整条天阶按倍数拉长
        const float PathWidth = 5.5f;
        static float SlopeDeg { get { return LevelLayout.SlopeDeg; } }
        static float StartZ { get { return LevelLayout.MeshStartZ; } }
        static float EndZ { get { return LevelLayout.StairEndZ; } }

        [MenuItem("Tools/造梦西游/④ 组装九重天跑图场景", false, 4)]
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

        static float Z(float z) { return LevelLayout.Y(z); }

        public static void InstallSummitArena(BoxCollider floor)
        {
            const string path = "Assets/_Game/Models/GoldenSummit.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) throw new System.InvalidOperationException("Missing arena model: " + path);
            if (floor.transform.Find("GoldenSummit") == null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, floor.transform);
                instance.name = "GoldenSummit";
                instance.transform.localPosition = floor.center + Vector3.up * (floor.size.y / 2f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
            }

            var terrain = GameObject.Find("NineHeavenMesh");
            // Bridge the two open shoulders of the stair approach. Keep the centre lane clear.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 2; i++)
                {
                    string name = "EntryKerb_" + side + "_" + i;
                    if (floor.transform.Find(name) != null) continue;
                    float angle = (12f + 12.75f * (i + 0.5f)) * Mathf.Deg2Rad;
                    Vector3 radial = new Vector3(side * Mathf.Sin(angle), 0f, -Mathf.Cos(angle));
                    var kerb = new GameObject(name);
                    kerb.transform.SetParent(floor.transform, false);
                    kerb.transform.localPosition = floor.center + Vector3.up * (floor.size.y * 0.5f + 0.9f)
                        + radial * 15.3f;
                    kerb.transform.localRotation = Quaternion.LookRotation(radial);
                    kerb.AddComponent<BoxCollider>().size = new Vector3(3.48f, 1.8f, 0.4f);
                }
            }
            if (terrain == null) return;
            foreach (var renderer in terrain.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.name != "BossPlatform" && renderer.name != "BossRim") continue;
                renderer.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
        }

        /// <summary>这些是"竖着的装饰物"：Y 缩放时保持自身比例，避免被拉成细高塔。
        /// 台阶 Step_* 和路缘 Curb* 不在此列，它们要跟着坡面一起变陡。</summary>
        static readonly string[] ProportionKeepPrefixes =
        {
            "Gate", "BossPillar", "BossPlatform", "BossRim", "Palace",
            "TreeTrunk", "TreeBranch", "SpawnRuin", "Lantern", "Statue"
        };

        /// <summary>只按明确命名补偿，不用几何特征猜测：
        /// 试过按"竖高"自动判断，会误伤台阶/桥（出现黑色斜刺、台阶变波浪），已回退。</summary>
        static bool NeedsProportionKeep(MeshFilter mf)
        {
            foreach (var p in ProportionKeepPrefixes)
                if (mf.name.StartsWith(p, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static void Build(bool openAfter)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.42f, 0.47f, 0.56f);
            RenderSettings.skybox = null;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.16f, 0.19f, 0.23f);
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.012f;

            // ---- 场景模型 ----
            var scenePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (scenePrefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(scenePrefab);
                inst.name = "NineHeavenMesh";
                inst.transform.position = Vector3.zero;
                // 关键对齐：FBX 原生楼梯沿 -Z 上升；绕 Y 转 180° 后变为沿 +Z 上升，
                // 与 LevelLayout.Y(z) 的碰撞坡面吻合。
                inst.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                // Z 拉长、Y 同比放大 → 路更长但坡度不变，保持"登天"的陡峭感
                inst.transform.localScale = new Vector3(1f, LevelLayout.MeshScaleY, LevelLayout.MeshScaleZ);

                // 竖向装饰（天门、柱子、楼阁、树）不该被一起拉成细高塔：
                // 对它们的局部 y 缩放做反向补偿，位置仍跟随坡面上升，自身比例保持原样。
                float invY = 1f / Mathf.Max(0.01f, LevelLayout.MeshScaleY);
                int kept = 0;
                var sample = new System.Collections.Generic.List<string>();
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!NeedsProportionKeep(mf)) continue;
                    var t = mf.transform;
                    var s = t.localScale;
                    t.localScale = new Vector3(s.x, s.y * invY, s.z);
                    kept++;
                    if (sample.Count < 12) sample.Add(mf.name);
                }
                Debug.Log("[Build] 保持原比例的竖向装饰 " + kept + " 个，样例: " + string.Join(", ", sample));

                // 旧 FBX 的天门会被整体 Y 缩放拉长，直接隐藏，改用独立的 TierGate_* 资产
                int hiddenGates = 0;
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.name.StartsWith("Gate", System.StringComparison.OrdinalIgnoreCase)) continue;
                    mf.gameObject.SetActive(false);
                    hiddenGates++;
                }
                Debug.Log("[Build] 隐藏旧天门部件 " + hiddenGates + " 个（改用 TierGate_* 独立资产）");

                // Y 缩放会把竖向装饰拉成细长杆（如 BossPillar 被拉到 42m 高、宽仅 1.3m）。
                // 按世界包围盒的细长比定点隐藏，避免污染画面；台阶/路缘是扁的，不会被误伤。
                int hiddenTall = 0;
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.gameObject.activeInHierarchy) continue;
                    var rr = mf.GetComponent<Renderer>();
                    if (rr == null) continue;
                    var bb = rr.bounds;
                    float horiz = Mathf.Max(bb.size.x, bb.size.z);
                    if (horiz > 0.01f && bb.size.y / horiz > 12f)
                    {
                        mf.gameObject.SetActive(false);
                        hiddenTall++;
                    }
                }
                Debug.Log("[Build] 隐藏被拉长的细长装饰 " + hiddenTall + " 个");

                // 旧 FBX 的装饰散件在 Y 缩放下会变形（石碑、枯树、宫殿、裂纹、Boss 柱等），
                // 且已有 9 座独立地标 + 9 座天门替代，统一隐藏以免黑色方块/斜杆入镜。
                // 保留 Step_* / Curb_* / SpawnPlateau / BossPlatform / BossRim / Ramp（路径与圆盘）。
                string[] legacyDecor =
                {
                    "BossPillar", "Crack", "SpawnRuin", "TreeTrunk",
                    "TreeBranch", "Palace", "Stele"
                };
                int hiddenDecor = 0;
                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.gameObject.activeInHierarchy) continue;
                    foreach (var p in legacyDecor)
                    {
                        if (!mf.name.StartsWith(p, System.StringComparison.OrdinalIgnoreCase)) continue;
                        mf.gameObject.SetActive(false);
                        hiddenDecor++;
                        break;
                    }
                }
                Debug.Log("[Build] 隐藏旧装饰散件 " + hiddenDecor + " 个");

                Debug.Log("[Build] scene mesh instantiated (rotated 180° about Y, Z x" +
                          LevelLayout.MeshScaleZ.ToString("F2") + ", Y x" +
                          LevelLayout.MeshScaleY.ToString("F2") + ", 坡度 " +
                          LevelLayout.SlopeDeg.ToString("F1") + "°, 每重 " +
                          LevelLayout.TierLength.ToString("F1") + "m, 顶部 y=" +
                          LevelLayout.TopY.ToString("F1") + ")");
            }
            else
            {
                Debug.LogError("[Build] NineHeavenFull.fbx 未找到，请先导入");
            }

            // ---- 碰撞：沿用验证过的 13° 斜面（跑图稳定）----
            var safety = new GameObject("GroundCollider");
            var sbox = safety.AddComponent<BoxCollider>();
            float lenSpan = EndZ - StartZ;
            float slopeRad = SlopeDeg * Mathf.Deg2Rad;
            sbox.size = new Vector3(PathWidth + 2.0f, 0.6f, lenSpan / Mathf.Cos(slopeRad));
            safety.transform.position = new Vector3(0f, Z((StartZ + EndZ) * 0.5f) - 0.3f, (StartZ + EndZ) * 0.5f);
            safety.transform.rotation = Quaternion.Euler(-SlopeDeg, 0f, 0f);

            // ---- 顶部 Boss 圆盘：原来只有装饰网格、没有碰撞，跑上去直接掉下去 ----
            // 用 BoxCollider 做台面（非均匀缩放的 MeshCollider 与 CharacterController 接触不稳，
            // 会导致落上去后水平速度被拖到 0.7m/s）。四角被下面那圈隐形护栏挡住，走不到外面。
            var arena = new GameObject("BossArenaCollider");
            var arenaBox = arena.AddComponent<BoxCollider>();
            arenaBox.size = new Vector3(32f, 1.2f, 32f);
            arena.transform.position = new Vector3(0f, LevelLayout.TopY - 0.6f, LevelLayout.ArenaZ);
            InstallSummitArena(arenaBox);

            // 圆盘外圈隐形护栏：Boss 台悬在云上，防止打 Boss 时一脚踩空掉下去。
            // 靠近天阶的一侧（-Z 方向，约 70° 范围）留出入口，否则会把人挡在外面。
            int rimSegments = 24;
            float rimRadius = 15.3f;
            for (int i = 0; i < rimSegments; i++)
            {
                float ang = i * Mathf.PI * 2f / rimSegments;
                float deg = ang * Mathf.Rad2Deg;
                // 入口方向 = -Z（即 sin 为负最大处，角度 270°/-90°）
                float d = Mathf.DeltaAngle(deg, -90f);
                if (Mathf.Abs(d) < 36f) continue;

                var rim = new GameObject("BossArenaRim_" + i);
                var rbc = rim.AddComponent<BoxCollider>();
                float segLen = 2f * Mathf.PI * rimRadius / rimSegments + 0.6f;
                rbc.size = new Vector3(segLen, 1.8f, 0.4f);
                rim.transform.position = new Vector3(
                    Mathf.Cos(ang) * rimRadius, LevelLayout.TopY + 0.9f,
                    LevelLayout.ArenaZ + Mathf.Sin(ang) * rimRadius);
                rim.transform.rotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f);
            }

            // ---- 地府门口平台：与可见台面齐平，避免角色陷进地板 ----
            // FBX 里 SpawnPlateau 旋转后中心(0,-0.60,-7) 尺寸(16,1.2,14)，台面 y≈0
            var pad = new GameObject("SpawnPadCollider");
            var pbox = pad.AddComponent<BoxCollider>();
            pbox.size = new Vector3(16f, 1.2f, 14f * LevelLayout.LengthScale);
            pad.transform.position = new Vector3(0f, -0.6f, -7f * LevelLayout.LengthScale);

            // ---- 左右护栏碰撞：限制横移范围，防止从栏杆缝隙掉出天阶 ----
            for (int side = -1; side <= 1; side += 2)
            {
                var rail = new GameObject(side < 0 ? "RailLeft" : "RailRight");
                var rb = rail.AddComponent<BoxCollider>();
                rb.size = new Vector3(0.4f, 2.6f, lenSpan / Mathf.Cos(slopeRad));
                rail.transform.position = new Vector3(
                    side * (PathWidth * 0.5f + 0.2f),
                    Z((StartZ + EndZ) * 0.5f) + 1.1f,
                    (StartZ + EndZ) * 0.5f);
                rail.transform.rotation = Quaternion.Euler(-SlopeDeg, 0f, 0f);
            }

            // ---- 角色 ----
            // 出生在地府门口平台前段 (Z=-5)：相机在 Z≈-11.5，已越过隧道顶，画面不会被隧道结构挡住
            Vector3 spawn = new Vector3(0f, 0.6f, -5f * LevelLayout.LengthScale);
            GameObject player = new GameObject("Player");
            player.transform.position = spawn;

            var charPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharPath);
            GameObject visual = null;
            if (charPrefab != null)
            {
                visual = (GameObject)PrefabUtility.InstantiatePrefab(charPrefab);
                visual.name = "Visual";
                visual.transform.SetParent(player.transform, false);
                visual.transform.localPosition = Vector3.zero;
                // 模型原生朝向 +Z（与前进方向一致），不要预旋转；
                // 之前预转 180° 会导致角色倒着跑（验证截图里能看到脸）。
                visual.transform.localRotation = Quaternion.identity;
                Debug.Log("[Build] character instantiated");
            }
            else
            {
                // 没有角色时放一个胶囊占位
                visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                visual.name = "Visual_Capsule";
                visual.transform.SetParent(player.transform, false);
                visual.transform.localPosition = new Vector3(0f, 0.95f, 0f);
                visual.transform.localScale = new Vector3(0.6f, 0.95f, 0.6f);
                Object.DestroyImmediate(visual.GetComponent<Collider>());
                Debug.LogWarning("[Build] monkey_final.fbx 未找到，用胶囊占位");
            }

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.45f;

            var motor = player.AddComponent<Motor3D>();
            motor.gravity = -36f;
            motor.lockZ = false;

            var travel = player.AddComponent<TravelController>();
            travel.visualPivot = visual.transform;

            // ---- 相机：跟随在角色后上方 ----
            var camObj = new GameObject("MainCamera");
            var cam = camObj.AddComponent<Camera>();
            // 音效必须有"耳朵"，否则 AudioSource 播了也没声音
            if (camObj.GetComponent<AudioListener>() == null) camObj.AddComponent<AudioListener>();
            camObj.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.Skybox;   // 九重天背景由 RealmSky 每帧设置
            cam.backgroundColor = new Color(0.13f, 0.16f, 0.20f);
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1200f;                   // 天阶拉长后仍能看到远端
            camObj.transform.position = spawn + new Vector3(0f, 3.2f, -6f);
            camObj.transform.rotation = Quaternion.Euler(8f, 0f, 0f);

            // 第三人称环绕相机：鼠标转视角、滚轮缩放、防穿墙
            var tp = camObj.AddComponent<ThirdPersonCamera>();
            tp.target = player.transform;
            tp.yaw = 0f;
            tp.pitch = 12f;
            tp.distance = 6.2f;
            tp.lookHeight = 1.5f;
            tp.lockCursor = true;

            travel.cameraRig = tp;

            // 体力条 HUD（IMGUI，零配置）
            var hudObj = new GameObject("TravelHUD");
            var staminaHud = hudObj.AddComponent<StaminaHUD>();
            staminaHud.travel = travel;

            // ---- 灯 ----
            var sunObj = new GameObject("Sun");
            var sun = sunObj.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.94f, 0.85f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sunObj.transform.rotation = Quaternion.Euler(52f, -32f, 0f);

            // ---- 存档 ----
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Debug.Log("[Build] saved -> " + ScenePath);
            if (openAfter) EditorSceneManager.OpenScene(ScenePath);
        }

        /// <summary>
        /// 把关卡里真正能站的网格（台阶 ST_*、平台 Plat_*/SpawnPlateau/UwPlateau、桥、隧道）
        /// 合并成一个 MeshCollider。比单一斜面准确，避免角色陷进平台或穿过地面。
        /// </summary>
        static int BuildWalkableCollision(GameObject sceneRoot)
        {
            if (sceneRoot == null) { Debug.LogWarning("[Build] 场景网格未找到，跳过碰撞生成"); return 0; }

            // 只收"能站的表面"。隧道外壳(uwnunnel/tun*)有端面封板，收进来会把出口堵死。
            var prefixes = new[] { "st_", "spawnplateau", "uwstep", "uwplateau", "plat_", "bridge_", "uwfloat" };
            var filters = sceneRoot.GetComponentsInChildren<MeshFilter>()
                .Where(mf => mf.sharedMesh != null &&
                             prefixes.Any(p => mf.name.ToLower().StartsWith(p)))
                .ToArray();

            Debug.Log($"[Build] walkable meshes = {filters.Length}");
            if (filters.Length == 0) return 0;

            var combines = new List<CombineInstance>(filters.Length);
            foreach (var mf in filters)
            {
                combines.Add(new CombineInstance
                {
                    mesh = mf.sharedMesh,
                    transform = mf.transform.localToWorldMatrix
                });
            }

            var mesh = new Mesh { name = "WalkCollision" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.CombineMeshes(combines.ToArray(), true, true);
            mesh.RecalculateBounds();

            System.IO.Directory.CreateDirectory("Assets/_Game/Generated");
            const string assetPath = "Assets/_Game/Generated/WalkCollision.asset";
            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mesh, assetPath);

            var go = new GameObject("WalkCollision");
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;
            mc.convex = false;

            Debug.Log($"[Build] WalkCollision verts={mesh.vertexCount} tris={mesh.triangles.Length / 3}");
            return filters.Length;
        }
    }
}
