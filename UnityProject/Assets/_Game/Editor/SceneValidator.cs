using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zaomeng;

namespace Zaomeng.EditorTools
{
    /// <summary>
    /// 场景自检：确认生成的关卡里组件、引用、Layer、Build Settings 都正确。
    /// 命令行：-executeMethod Zaomeng.EditorTools.SceneValidator.ValidateFromCommandLine
    /// </summary>
    public static class SceneValidator
    {
        const string ScenePath = "Assets/_Game/Scenes/Prototype.unity";

        [MenuItem("Tools/造梦西游/② 自检关卡", false, 2)]
        public static void ValidateMenu()
        {
            Validate(false);
        }

        public static void ValidateFromCommandLine()
        {
            bool ok = Validate(true);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool Validate(bool exitWhenDone)
        {
            if (!System.IO.File.Exists(ScenePath))
            {
                Debug.LogError("[自检] 场景不存在：" + ScenePath + "，请先执行一键生成。");
                return false;
            }

            EditorSceneManager.OpenScene(ScenePath);
            StringBuilder sb = new StringBuilder();
            int fail = 0;

            PlayerController3D player = Object.FindObjectOfType<PlayerController3D>();
            Check(sb, ref fail, player != null, "玩家存在");
            if (player != null)
            {
                GameObject p = player.gameObject;
                Check(sb, ref fail, p.GetComponent<Motor3D>() != null, "玩家有 Motor3D");
                Check(sb, ref fail, p.GetComponent<Damageable>() != null, "玩家有 Damageable");
                Check(sb, ref fail, p.GetComponent<PlayerCombat>() != null, "玩家有 PlayerCombat");
                Check(sb, ref fail, p.GetComponent<PlayerEquipment>() != null, "玩家有 PlayerEquipment");
                Check(sb, ref fail, p.GetComponent<CharacterController>() != null, "玩家有 CharacterController");
                Check(sb, ref fail, player.visualPivot != null, "玩家视觉根已绑定");

                Hitbox hb = p.GetComponentInChildren<Hitbox>();
                Check(sb, ref fail, hb != null, "玩家有 Hitbox");
                if (hb != null)
                {
                    Check(sb, ref fail, hb.targetMask == (1 << 7), "玩家判定只打 Enemy 层（当前 " + hb.targetMask + "）");
                }
            }

            EnemyAI[] enemies = Object.FindObjectsOfType<EnemyAI>();
            Check(sb, ref fail, enemies.Length == 6, "敌人数量为 6（当前 " + enemies.Length + "）");

            int bossCount = 0;
            for (int i = 0; i < enemies.Length; i++)
            {
                EnemyAI e = enemies[i];
                if (e.isBoss) bossCount++;
                Check(sb, ref fail, e.GetComponent<Damageable>() != null, e.name + " 有 Damageable");
                Check(sb, ref fail, e.visual != null, e.name + " 视觉根已绑定");
                Check(sb, ref fail, e.hitbox != null, e.name + " 有 Hitbox");
                Check(sb, ref fail, e.GetComponent<LootDropper>() != null, e.name + " 有掉落表");
                if (e.hitbox != null)
                    Check(sb, ref fail, e.hitbox.targetMask == (1 << 6), e.name + " 判定只打 Player 层");
            }
            Check(sb, ref fail, bossCount == 1, "Boss 数量为 1（当前 " + bossCount + "）");

            CameraFollow cam = Object.FindObjectOfType<CameraFollow>();
            Check(sb, ref fail, cam != null, "摄像机跟随存在");
            if (cam != null) Check(sb, ref fail, cam.target != null, "摄像机目标已绑定");

            GameManager gm = Object.FindObjectOfType<GameManager>();
            Check(sb, ref fail, gm != null, "GameManager 存在");
            if (gm != null)
            {
                Check(sb, ref fail, gm.playerTransform != null, "GameManager 绑定玩家");
                Check(sb, ref fail, gm.playerHealth != null, "GameManager 绑定玩家生命");
                Check(sb, ref fail, gm.playerEquipment != null, "GameManager 绑定装备");
                Check(sb, ref fail, gm.boss != null, "GameManager 绑定 Boss");
                Check(sb, ref fail, gm.cameraFollow != null, "GameManager 绑定摄像机");
            }

            HUD hud = Object.FindObjectOfType<HUD>();
            Check(sb, ref fail, hud != null, "HUD 存在");
            if (hud != null) Check(sb, ref fail, hud.game != null, "HUD 绑定 GameManager");

            Check(sb, ref fail, LayerMask.LayerToName(6) == "Player", "Layer 6 = Player（当前 " + LayerMask.LayerToName(6) + "）");
            Check(sb, ref fail, LayerMask.LayerToName(7) == "Enemy", "Layer 7 = Enemy（当前 " + LayerMask.LayerToName(7) + "）");

            bool inBuild = false;
            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            for (int i = 0; i < buildScenes.Length; i++)
                if (buildScenes[i].path == ScenePath && buildScenes[i].enabled) inBuild = true;
            Check(sb, ref fail, inBuild, "场景已加入 Build Settings");

            string result = "[自检] " + (fail == 0 ? "全部通过" : fail + " 项失败") + "\n" + sb;
            if (fail == 0) Debug.Log(result);
            else Debug.LogError(result);

            return fail == 0;
        }

        static void Check(StringBuilder sb, ref int fail, bool condition, string label)
        {
            if (condition)
            {
                sb.AppendLine("  ✓ " + label);
            }
            else
            {
                fail++;
                sb.AppendLine("  ✗ " + label);
            }
        }
    }
}
