using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 战斗冒烟测试：把玩家挪到最近的小怪面前，自动连续攻击，记录敌人血量/AI 状态/玩家掉血，
    /// 结束后写 summary.txt 并退出编辑器。只用于批处理验证，不参与正式玩法。
    /// </summary>
    public class BattleSmoke : MonoBehaviour
    {
        public string outDir = "./_concept/battle_shots";
        public float duration = 14f;
        public float attackInterval = 0.45f;

        TravelCombat combat;
        TravelEnemyAI target;
        Damageable targetHp;
        Damageable playerHp;
        Motor3D playerMotor;

        float t, attackTimer, logTimer;
        float hpStart, playerHpStart;
        int enemyDeaths;
        readonly List<string> logs = new List<string>();
        bool done;

        void Start()
        {
            Directory.CreateDirectory(outDir);
            combat = FindObjectOfType<TravelCombat>();
            playerHp = combat != null ? combat.GetComponent<Damageable>() : null;
            playerMotor = combat != null ? combat.GetComponent<Motor3D>() : null;

            // 找最近的小怪（非 Boss）
            float best = 9999f;
            foreach (var e in FindObjectsOfType<TravelEnemyAI>())
            {
                if (e.isBoss || e.Health == null) continue;
                float d = Vector3.Distance(e.transform.position, transform.position);
                if (d < best) { best = d; target = e; }
            }

            if (target == null) { Debug.LogError("[BattleSmoke] 没找到小怪"); Finish("NO_ENEMY"); return; }

            targetHp = target.Health;
            hpStart = targetHp.Health;
            playerHpStart = playerHp != null ? playerHp.Health : 0f;

            // 站到小怪正前方 2.2 米
            Vector3 p = target.transform.position + target.transform.forward * 2.2f;
            p.y = target.transform.position.y + 0.2f;
            if (playerMotor != null) playerMotor.Teleport(p);
            else transform.position = p;

            Debug.Log($"[BattleSmoke] 目标={target.displayName} 血量={hpStart} 距离={Vector3.Distance(p, target.transform.position):F2}");
        }

        void Update()
        {
            if (done) return;
            float dt = Time.deltaTime;
            t += dt;

            if (combat != null && targetHp != null && targetHp.IsAlive)
            {
                attackTimer += dt;
                if (attackTimer >= attackInterval)
                {
                    attackTimer = 0f;
                    combat.DebugAttack();
                }
            }

            logTimer += dt;
            if (logTimer >= 1f)
            {
                logTimer = 0f;
                string line = string.Format("t={0:F0}s  敌人:{1} HP={2:F0} 状态={3}  玩家HP={4:F0}",
                    t,
                    target != null ? target.displayName : "-",
                    targetHp != null ? targetHp.Health : -1f,
                    target != null ? target.Current.ToString() : "-",
                    playerHp != null ? playerHp.Health : -1f);
                logs.Add(line);
                if (target != null && targetHp != null && !targetHp.IsAlive && enemyDeaths == 0) enemyDeaths++;
                Debug.Log("[BattleSmoke] " + line);
            }

            if (t >= duration) Finish("OK");
        }

        void Finish(string reason)
        {
            done = true;
            float endHp = targetHp != null ? targetHp.Health : -1f;
            string summary = string.Format(
                "REASON={0} ENEMY={1} HP_START={2:F0} HP_END={3:F0} DAMAGE_DEALT={4:F0} KILLED={5} PLAYER_HP_START={6:F0} PLAYER_HP_END={7:F0} PLAYER_HURT={8:F0}",
                reason,
                target != null ? target.displayName : "-",
                hpStart, endHp, Mathf.Max(0f, hpStart - endHp),
                (targetHp != null && !targetHp.IsAlive) ? 1 : 0,
                playerHpStart,
                playerHp != null ? playerHp.Health : -1f,
                Mathf.Max(0f, playerHpStart - (playerHp != null ? playerHp.Health : playerHpStart)));

            try
            {
                File.WriteAllText(Path.Combine(outDir, "summary.txt"), summary + "\n\n" + string.Join("\n", logs.ToArray()));
            }
            catch (System.Exception e) { Debug.LogWarning("[BattleSmoke] 写文件失败 " + e.Message); }

            Debug.Log("[BattleSmoke] " + summary);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#endif
        }
    }
}
