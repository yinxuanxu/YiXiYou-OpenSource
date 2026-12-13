using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Zaomeng;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 自动跑图验证入口（批处理）：
    /// 组装九重天跑图场景 -> 关掉 TravelController（避免抢输入）-> 给 Player 挂 TravelValidatorRunner
    /// -> 进入 Play Mode，由场景里的 Runner 真正走物理爬坡、记录遥测并截图。
    /// 命令行：Unity -batchmode -projectPath ... -executeMethod Zaomeng.EditorTools.TravelValidator.RunFromCommandLine -logFile ...
    /// </summary>
    public static class TravelValidator
    {
        public static void RunFromCommandLine()
        {
            Debug.Log("[Validate] building travel scene...");
            BuildTravelScene.Build(false);
            SetupRunnerAndPlay();
        }

        /// <summary>在当前场景的 Player 上挂验证器并进入 Play Mode（供其它构建流程复用）。</summary>
        public static void SetupRunnerAndPlay()
        {
            var player = GameObject.Find("Player");
            if (player == null) { Debug.LogError("[Validate] Player 未找到"); EditorApplication.Exit(1); return; }

            // 关掉键盘控制器，改由 Runner 驱动
            var tc = player.GetComponent<TravelController>();
            if (tc != null) tc.enabled = false;

            // 挂运行时验证器
            var runner = player.AddComponent<TravelValidatorRunner>();
            runner.moveSpeed = 5f;   // 与 TravelController 当前设定一致
            runner.jumpSpeed = 13f;
            runner.runSeconds = 45f;
            runner.stopZ = 124f;
            runner.outDir = "./_concept/run_shots";
            runner.driveCamera = false;   // 交给场景里的 CameraFollow，真实还原游玩视角
            runner.autoJump = true;       // 打开自动跳，验证 Jump 状态与空中动作
            runner.pauseAt = 6f;          // 第 6 秒停车 3 秒，验证 Idle 状态
            runner.pauseDuration = 3f;
            runner.strafeAt = 3f;         // 第 3 秒向右横移 2 秒，验证 A/D 与护栏
            runner.strafeDuration = 2f;
            runner.strafeSpeed = 3f;

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("[Validate] entering play mode (runner will drive physics)...");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// 沿路逐点向下打射线，检查"脚下有没有地面"。用于确认跑图路径（含 Boss 圆盘）没有空洞。
        /// 命令行：-executeMethod Zaomeng.EditorTools.TravelValidator.CheckGround
        /// </summary>
        public static void CheckGround()
        {
            BuildTravelScene.Build(false);
            Physics.SyncTransforms();   // 刚建的碰撞体要先同步，否则射线读到旧位置

            int holes = 0;
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (float z = LevelLayout.MeshStartZ - 8f; z <= LevelLayout.ArenaZ + 20f; z += 8f)
            {
                float expectY = LevelLayout.Y(z);
                foreach (float x in new float[] { 0f, -1.8f, 1.8f })
                {
                    Vector3 from = new Vector3(x, expectY + 25f, z);
                    if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        float gap = hit.point.y - expectY;
                        if (z <= LevelLayout.StairEndZ && Mathf.Abs(gap) > 1.5f)
                            sb.AppendLine($"[Ground] Z={z:F0} X={x:F1} 偏差过大 gap={gap:F2} hit={hit.collider.name}");
                    }
                    else
                    {
                        // 天阶终点之后是 Boss 圆盘区域，单独判断
                        bool inArena = (z > LevelLayout.StairEndZ && z < LevelLayout.ArenaZ + 16f);
                        if (!inArena)
                        {
                            holes++;
                            sb.AppendLine($"[Ground] Z={z:F0} X={x:F1} 空洞（无地面）");
                        }
                        else
                        {
                            sb.AppendLine($"[Ground] Z={z:F0} X={x:F1} 圆盘区域无命中（X 超出半径时正常）");
                        }
                    }
                }
            }
            sb.AppendLine($"[Ground] 主路空洞数={holes}");
            Debug.Log(sb.ToString());
            EditorApplication.Exit(0);
        }

        /// <summary>列出场景里所有碰撞体的世界包围盒，用于核对碰撞覆盖范围。</summary>
        public static void DumpColliders()
        {
            BuildTravelScene.Build(false);
            Physics.SyncTransforms();
            var sb = new System.Text.StringBuilder();
            foreach (var c in Object.FindObjectsOfType<Collider>())
            {
                if (c is CharacterController) continue;
                var b = c.bounds;
                sb.AppendLine($"[Col] {c.name,-22} {c.GetType().Name,-14} center=({b.center.x:F1},{b.center.y:F1},{b.center.z:F1}) size=({b.size.x:F1},{b.size.y:F1},{b.size.z:F1})");
            }
            Debug.Log(sb.ToString());
            EditorApplication.Exit(0);
        }

        /// <summary>
        /// 专项验证：把角色直接放到 Boss 圆盘边缘，跑向圆心，确认不会掉下去。
        /// 命令行：-executeMethod Zaomeng.EditorTools.TravelValidator.TestArena
        /// </summary>
        public static void TestArena()
        {
            BuildTravelBattle.BuildScene();   // 带上玩家材质与敌人
            Physics.SyncTransforms();

            var player = GameObject.Find("Player");
            if (player == null) { Debug.LogError("[Arena] Player 未找到"); EditorApplication.Exit(1); return; }

            // 编辑模式下 Motor3D 尚未 Awake，直接改 Transform（CharacterController 进 Play 后会同步）
            player.transform.position = new Vector3(0f, 30.6f, 128f);   // 圆盘边缘上方

            var tc = player.GetComponent<TravelController>();
            if (tc != null) tc.enabled = false;

            var runner = player.AddComponent<TravelValidatorRunner>();
            runner.moveSpeed = 4f;
            runner.jumpSpeed = 13f;
            runner.runSeconds = 16f;
            runner.stopZ = 155f;
            runner.outDir = "./_concept/arena_shots";
            runner.driveCamera = false;
            runner.autoJump = false;
            runner.pauseAt = 0f;
            runner.strafeAt = 0f;

            Debug.Log("[Arena] 从圆盘边缘 Z=128 起跑，验证不会掉落");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// 头部特写验证：原地站定，相机贴近脸部拍照，用于检查脸/脖子的蒙皮变形。
        /// 命令行：-executeMethod Zaomeng.EditorTools.TravelValidator.HeadCloseup
        /// </summary>
        public static void HeadCloseup()
        {
            // 必须走 Mixamo 构建流程，否则拿到的是没贴图的备用模型
            BuildMixamoCharacter.Build();
            Physics.SyncTransforms();

            var player = GameObject.Find("Player");
            if (player == null) { Debug.LogError("[Closeup] Player 未找到"); EditorApplication.Exit(1); return; }

            var tc = player.GetComponent<TravelController>();
            if (tc != null) tc.enabled = false;

            var runner = player.AddComponent<TravelValidatorRunner>();
            runner.moveSpeed = 0f;          // 原地不动，播 Idle
            runner.jumpSpeed = 13f;
            runner.runSeconds = 8f;
            runner.stopZ = 9999f;
            runner.outDir = "./_concept/head_shots";
            runner.driveCamera = false;
            runner.autoJump = false;
            runner.pauseAt = 0.5f;          // 0.5 秒后开始"暂停"并把相机贴到脸前
            runner.pauseDuration = 7f;
            runner.pauseCamDistance = 2.2f;
            runner.pauseCamHeight = 1.5f;
            runner.pauseCamLookY = 1.5f;

            // 补光：从镜头侧和反侧各打一盏，避免特写全黑
            for (int i = 0; i < 2; i++)
            {
                var lgo = new GameObject("CloseupFill" + i);
                var lt = lgo.AddComponent<Light>();
                lt.type = LightType.Directional;
                lt.intensity = i == 0 ? 1.5f : 0.8f;
                lt.color = Color.white;
                lgo.transform.rotation = i == 0
                    ? Quaternion.LookRotation(new Vector3(0.2f, -0.25f, -1f))
                    : Quaternion.LookRotation(new Vector3(-0.3f, -0.2f, 1f));
            }

            Debug.Log("[Closeup] 头部特写模式，相机距脸 2.2m + 补光");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// 跑动中的头部特写：角色正常跑，相机全程贴脸跟拍，用于检查下巴/脸是否还被身体拽。
        /// 命令行：-executeMethod Zaomeng.EditorTools.TravelValidator.RunCloseup
        /// </summary>
        public static void RunCloseup()
        {
            BuildMixamoCharacter.Build();
            Physics.SyncTransforms();

            var player = GameObject.Find("Player");
            if (player == null) { Debug.LogError("[RunCloseup] Player 未找到"); EditorApplication.Exit(1); return; }

            var tc = player.GetComponent<TravelController>();
            if (tc != null) tc.enabled = false;

            var runner = player.AddComponent<TravelValidatorRunner>();
            runner.moveSpeed = 5f;
            runner.jumpSpeed = 13f;
            runner.runSeconds = 9f;
            runner.stopZ = 9999f;
            runner.outDir = "./_concept/run_head_shots";
            runner.driveCamera = false;
            runner.autoJump = false;
            runner.pauseAt = -1f;
            runner.strafeAt = -1f;
            runner.closeupFollow = true;
            runner.closeupDistance = 2.0f;   // 站在角色正面（+Z 侧）跟拍
            runner.closeupHeight = 1.45f;
            runner.closeupLookY = 1.4f;

            for (int i = 0; i < 2; i++)
            {
                var lgo = new GameObject("CloseupFill" + i);
                var lt = lgo.AddComponent<Light>();
                lt.type = LightType.Directional;
                lt.intensity = i == 0 ? 1.4f : 0.7f;
                lt.color = Color.white;
                lgo.transform.rotation = i == 0
                    ? Quaternion.LookRotation(new Vector3(0.2f, -0.25f, 1f))
                    : Quaternion.LookRotation(new Vector3(-0.3f, -0.2f, -1f));
            }

            Debug.Log("[RunCloseup] 跑动贴脸跟拍，检查下巴是否仍被躯干拖拽");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>战斗冒烟测试：布置战斗 → 自动靠近小怪连打 → 输出血量与 AI 状态。</summary>
        public static void BattleSmokeTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();

            var player = GameObject.Find("Player");
            if (player == null) { Debug.LogError("[Smoke] Player 未找到"); EditorApplication.Exit(1); return; }
            player.AddComponent<BattleSmoke>();

            Debug.Log("[Smoke] 进入 Play，自动战斗测试");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>列出所有敌人的位置/缩放/子物体/渲染包围盒，排查"看不见"的问题。</summary>
        public static void DumpEnemies()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            var sb = new System.Text.StringBuilder();
            foreach (var e in Object.FindObjectsOfType<TravelEnemyAI>())
            {
                var t = e.transform;
                var rends = e.GetComponentsInChildren<Renderer>();
                Bounds b = new Bounds(t.position, Vector3.zero);
                if (rends.Length > 0) { b = rends[0].bounds; for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds); }
                sb.AppendLine($"[Enemy] {e.name} pos={t.position} scale={t.localScale.x:F2} children={t.childCount} renderers={rends.Length} boundsSize=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2}) boundsCenter={b.center}");
            }
            Debug.Log(sb.ToString());
            EditorApplication.Exit(0);
        }

        /// <summary>Boss 技能冒烟测试：布置战斗 → 站到 Boss 面前轮流放技能 → 记录技能触发情况。</summary>
        public static void BossSmokeTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();

            var player = GameObject.Find("Player");
            if (player == null) { Debug.LogError("[Smoke] Player 未找到"); EditorApplication.Exit(1); return; }
            player.AddComponent<BossSmoke>();

            Debug.Log("[Smoke] 进入 Play，Boss 技能测试");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>扇翅验证：进入 Play，采样翅膀骨骼旋转，确认动画在工作。</summary>
        public static void FlapTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();

            var go = new GameObject("FlapProbe");
            go.AddComponent<FlapProbe>();
            Debug.Log("[Smoke] 进入 Play，扇翅采样");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>全身正面特写：相机在正前方 2.8m、带补光，用来检查武器握持与角色造型。</summary>
        public static void BodyCloseup()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();

            var player = GameObject.Find("Player");
            if (player == null) { Debug.LogError("[Closeup] Player 未找到"); EditorApplication.Exit(1); return; }
            var tc = player.GetComponent<TravelController>();
            if (tc != null) tc.enabled = false;

            var runner = player.AddComponent<TravelValidatorRunner>();
            runner.moveSpeed = 0f;
            runner.runSeconds = 7f;
            runner.stopZ = 9999f;
            runner.outDir = "./_concept/body_shots";
            runner.driveCamera = false;
            runner.autoJump = false;
            runner.pauseAt = 0.4f;
            runner.pauseDuration = 6f;
            runner.pauseCamDistance = 2.8f;
            runner.pauseCamHeight = 1.35f;
            runner.pauseCamLookY = 0.95f;

            for (int i = 0; i < 2; i++)
            {
                var lgo = new GameObject("Fill" + i);
                var lt = lgo.AddComponent<Light>();
                lt.type = LightType.Directional;
                lt.intensity = i == 0 ? 1.5f : 0.7f;
                lgo.transform.rotation = i == 0
                    ? Quaternion.LookRotation(new Vector3(0.15f, -0.2f, -1f))
                    : Quaternion.LookRotation(new Vector3(-0.2f, -0.15f, 1f));
            }

            Debug.Log("[Closeup] 全身正面特写");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>法力系统验证：进 Play 连续放技能，记录蓝量变化。</summary>
        public static void ManaTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            var go = new GameObject("ManaProbe");
            go.AddComponent<ManaProbe>();
            Debug.Log("[Smoke] 进入 Play，法力验证");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>普攻三段验证：打三段并记录手臂角度曲线。</summary>
        public static void ComboTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("ComboProbe").AddComponent<ComboProbe>();
            Debug.Log("[Smoke] 进入 Play，普攻三段验证");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>攻击动作截图：连打三段，按相位截图，用于肉眼判断动作质量。</summary>
        public static void PoseShots()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("PoseShot").AddComponent<PoseShot>();
            Debug.Log("[Smoke] 进入 Play，攻击动作截图");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>关卡流程验证：暂停/继续/击杀 Boss 是否进入胜利。</summary>
        public static void FlowTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("FlowProbe").AddComponent<FlowProbe>();
            Debug.Log("[Smoke] 进入 Play，流程验证");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>成长系统验证：击杀掉球 → 拾取 → 灵蕴/等级 → 检查点。</summary>
        public static void GrowthTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("GrowthProbe").AddComponent<GrowthProbe>();
            Debug.Log("[Smoke] 进入 Play，成长验证");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>存档验证：写槽 → 清空 → 读回 → 强化技能。</summary>
        public static void SaveTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("SaveProbe").AddComponent<SaveProbe>();
            Debug.Log("[Smoke] 进入 Play，存档验证");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>清空测试留下的进度与存档，恢复全新开局。</summary>
        public static void ResetProgressAndQuit()
        {
            Progress.Load();
            Progress.ResetAll();
            SkillProgress.ResetAll();
            for (int i = 0; i < SaveSystem.SlotCount; i++) SaveSystem.Delete(i);
            PlayerPrefs.DeleteKey("zm_cp_x");
            PlayerPrefs.DeleteKey("zm_cp_y");
            PlayerPrefs.DeleteKey("zm_cp_z");
            PlayerPrefs.SetInt("zm_active_slot", 0);

            // 清空背包与装备
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                PlayerPrefs.DeleteKey("zm_inv_id_" + i);
                PlayerPrefs.DeleteKey("zm_inv_ct_" + i);
            }
            PlayerPrefs.DeleteKey("zm_eq_w");
            PlayerPrefs.DeleteKey("zm_eq_a");
            PlayerPrefs.DeleteKey("zm_eq_c");
            PlayerPrefs.Save();
            Debug.Log("[Reset] 已清空进度、存档与背包");
            EditorApplication.Exit(0);
        }

        /// <summary>重开验证：暂停中重开 → 检查能否出招。</summary>
        public static void RestartTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("RestartProbe").AddComponent<RestartProbe>();
            Debug.Log("[Smoke] 进入 Play，重开验证");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>打开暂停界面停住（供窗口模式截屏）。</summary>
        public static void ShowPauseUI()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("ShowPause").AddComponent<ShowPause>();
            Debug.Log("[Smoke] 进入 Play，显示暂停界面");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>背包验证：堆叠/使用/装备/存档。</summary>
        public static void InvTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("InvProbe").AddComponent<InvProbe>();
            Debug.Log("[Smoke] 进入 Play，背包验证");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>主菜单验证：新游戏/继续/状态复位。</summary>
        public static void MenuTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("MenuProbe").AddComponent<MenuProbe>();
            Debug.Log("[Smoke] 进入 Play，主菜单验证");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>Boss 血条距离判定验证。</summary>
        public static void BossBarTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("BossBarProbe").AddComponent<BossBarProbe>();
            Debug.Log("[Smoke] 进入 Play，Boss 血条距离验证");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>巡逻与 Boss 体型验证。</summary>
        public static void PatrolTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("PatrolProbe").AddComponent<PatrolProbe>();
            Debug.Log("[Smoke] 进入 Play，巡逻验证");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>Boss 登场与阶段验证。</summary>
        public static void BossPhaseTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("BossPhaseProbe").AddComponent<BossPhaseProbe>();
            Debug.Log("[Smoke] 进入 Play，Boss 登场与阶段验证");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>石板预览：单独生成一段路面并截图。</summary>
        public static void TilePreviewShot()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("TilePreview").AddComponent<TilePreview>();
            Debug.Log("[Smoke] 石板预览");
            EditorApplication.EnterPlaymode();
        }

        /// <summary>建一个"只看石板"的预览场景并保存（真实物体，Scene 视图直接可见）。</summary>
        public static void BuildTilePreviewScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            float k = Mathf.Tan(13f * Mathf.Deg2Rad);

            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sunGo.transform.rotation = Quaternion.Euler(52f, -38f, 0f);
            RenderSettings.ambientLight = new Color(0.42f, 0.47f, 0.55f);

            // 底板：两点定位，和石板斜率一致
            Vector3 p0 = new Vector3(0f, 4f * k, 4f);
            Vector3 p1 = new Vector3(0f, 26f * k, 26f);
            Vector3 dir = (p1 - p0).normalized;
            Vector3 nrm = Vector3.Cross(Vector3.right, dir).normalized;
            var bed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bed.name = "Bed";
            bed.transform.position = (p0 + p1) * 0.5f - nrm * 0.25f;
            bed.transform.rotation = Quaternion.LookRotation(dir, nrm);
            bed.transform.localScale = new Vector3(5.6f, 0.5f, (p1 - p0).magnitude);
            var bmat = new Material(Shader.Find("Standard"));
            bmat.color = new Color(0.12f, 0.11f, 0.10f);
            bed.GetComponent<MeshRenderer>().sharedMaterial = bmat;

            // 石板（真实物体，Scene 视图可见）
            var fieldGo = new GameObject("TileField");
            var field = fieldGo.AddComponent<TileFieldRenderer>();
            field.instantiateObjects = true;
            field.yStart = 4f;
            field.yEnd = 26f;
            field.Build();

            // 关键：把运行时生成的网格/材质存成资源，否则存盘后石板会"没有模型"
            System.IO.Directory.CreateDirectory("Assets/_Game/Models");
            System.IO.Directory.CreateDirectory("Assets/_Game/Models/Materials");

            Mesh sharedMesh = field.SharedHexMesh;
            string meshPath = "Assets/_Game/Models/HexTile.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(sharedMesh, meshPath);

            // 材质按颜色量化成 8 档，避免 158 个材质
            var palette = new System.Collections.Generic.Dictionary<int, Material>();
            foreach (var mf in fieldGo.GetComponentsInChildren<MeshFilter>())
            {
                mf.sharedMesh = sharedMesh;
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null) continue;

                Color c = mr.sharedMaterial != null ? mr.sharedMaterial.color : Color.grey;
                int key = Mathf.Clamp(Mathf.RoundToInt(c.grayscale * 8f), 0, 7);
                if (!palette.ContainsKey(key))
                {
                    var mat = new Material(Shader.Find("Standard"));
                    mat.color = new Color(0.42f + key * 0.045f, 0.42f + key * 0.045f, 0.41f + key * 0.045f);
                    mat.SetFloat("_Glossiness", 0.18f);
                    string mp = "Assets/_Game/Models/Materials/TileShade" + key + ".mat";
                    AssetDatabase.DeleteAsset(mp);
                    AssetDatabase.CreateAsset(mat, mp);
                    palette[key] = mat;
                }
                mr.sharedMaterial = palette[key];
            }
            AssetDatabase.SaveAssets();

            var camGo = new GameObject("PreviewCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            camGo.transform.position = new Vector3(2.6f, 6.8f, 8.6f);
            camGo.transform.LookAt(new Vector3(0f, 4.2f, 18f));

            System.IO.Directory.CreateDirectory("Assets/_Game/Scenes");
            EditorSceneManager.SaveScene(scene, "Assets/_Game/Scenes/TilePreview.unity");
            AssetDatabase.Refresh();
            Debug.Log("[TilePreview] 场景已生成：Assets/_Game/Scenes/TilePreview.unity（石板 " + fieldGo.transform.childCount + " 块）");
        }

        /// <summary>九重天氛围验证。</summary>
        public static void RealmTest()
        {
            BuildTravelBattle.BuildScene();
            Physics.SyncTransforms();
            new GameObject("RealmProbe").AddComponent<RealmProbe>();
            Debug.Log("[Smoke] 进入 Play，氛围验证");
            EditorApplication.EnterPlaymode();
        }

        public static void DumpRun()
        {
            BuildTravelScene.Build(false);
            var mesh = GameObject.Find("NineHeavenMesh");
            if (mesh != null)
            {
                Debug.Log($"[Dump] NineHeavenMesh pos={mesh.transform.position} rot={mesh.transform.eulerAngles} scale={mesh.transform.localScale}");
                int n = 0;
                foreach (var c in mesh.GetComponentsInChildren<MeshFilter>())
                {
                    if (c.sharedMesh != null)
                    {
                        Debug.Log($"[Dump] child[{n}] {c.name} localBounds center={c.sharedMesh.bounds.center} size={c.sharedMesh.bounds.size}");
                        n++;
                    }
                }
                foreach (var r in mesh.GetComponentsInChildren<MeshRenderer>())
                    Debug.Log($"[Dump] renderer {r.name} worldBounds center={r.bounds.center} size={r.bounds.size}");
                Debug.Log($"[Dump] total meshfilters={n}");
            }
            else Debug.LogError("[Dump] NineHeavenMesh 未找到");
            var player = GameObject.Find("Player");
            if (player != null) Debug.Log($"[Dump] Player pos={player.transform.position}");
            var ground = GameObject.Find("GroundCollider");
            if (ground != null) Debug.Log($"[Dump] GroundCollider pos={ground.transform.position} rot={ground.transform.eulerAngles}");
            EditorApplication.Exit(0);
        }
    }
}
