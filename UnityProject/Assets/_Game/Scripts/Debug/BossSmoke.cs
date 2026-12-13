using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// Boss 技能冒烟测试：把玩家放到 Boss 面前，自动轮流放技能并记录 Boss 状态、
    /// 投射物数量、召唤数量、双方血量，用于验证俯冲/羽刃/召唤是否真的触发。
    /// </summary>
    public class BossSmoke : MonoBehaviour
    {
        public string outDir = "./_concept/boss_shots";
        public float duration = 26f;

        TravelCombat combat;
        TravelEnemyAI boss;
        Damageable bossHp;
        Damageable playerHp;
        Motor3D playerMotor;

        float t, logTimer, skillTimer;
        int attackStep;
        int maxProjectiles, maxEnemies;
        readonly List<string> logs = new List<string>();
        bool done;

        void Start()
        {
            Directory.CreateDirectory(outDir);
            combat = FindObjectOfType<TravelCombat>();
            playerHp = combat != null ? combat.GetComponent<Damageable>() : null;
            playerMotor = combat != null ? combat.GetComponent<Motor3D>() : null;

            foreach (var e in FindObjectsOfType<TravelEnemyAI>())
                if (e.isBoss) { boss = e; break; }

            if (boss == null) { Finish("NO_BOSS"); return; }
            bossHp = boss.Health;

            // 站到 Boss 正前方 8 米
            Vector3 p = boss.transform.position + boss.transform.forward * 8f;
            p.y = boss.transform.position.y + 0.3f;
            if (playerMotor != null) playerMotor.Teleport(p);
            else transform.position = p;

            Debug.Log($"[BossSmoke] Boss={boss.displayName} HP={bossHp.Health} 距离=8m");
        }

        void Update()
        {
            if (done || boss == null) return;
            float dt = Time.deltaTime;
            t += dt;

            // 轮流放技能，验证玩家技能对 Boss 有效
            skillTimer += dt;
            if (skillTimer > 1.2f)
            {
                skillTimer = 0f;
                if (combat != null)
                {
                    switch (attackStep % 4)
                    {
                        case 0: combat.DebugAttack(); break;
                        case 1: combat.DebugDash(); break;
                        case 2: combat.DebugWhirl(); break;
                        case 3: combat.DebugEye(); break;
                    }
                    attackStep++;
                }
            }

            maxProjectiles = Mathf.Max(maxProjectiles, FindObjectsOfType<EnemyProjectile>().Length);
            maxEnemies = Mathf.Max(maxEnemies, FindObjectsOfType<TravelEnemyAI>().Length);

            logTimer += dt;
            if (logTimer >= 2f)
            {
                logTimer = 0f;
                string line = string.Format("t={0:F0}s bossHP={1:F0} bossState={2} dist={3:F1} 玩家HP={4:F0} 投射物={5} 敌人数={6}",
                    t,
                    bossHp != null ? bossHp.Health : -1f,
                    boss.Current.ToString(),
                    Vector3.Distance(transform.position, boss.transform.position),
                    playerHp != null ? playerHp.Health : -1f,
                    FindObjectsOfType<EnemyProjectile>().Length,
                    FindObjectsOfType<TravelEnemyAI>().Length);
                logs.Add(line);
                Debug.Log("[BossSmoke] " + line);
            }

            if (t >= duration) Finish("OK");
        }


        void Finish(string reason)
        {
            done = true;
            string summary = string.Format(
                "REASON={0} BOSS={1} BOSS_HP_START=320 BOSS_HP_END={2:F0} PLAYER_HP_END={3:F0} MAX_PROJECTILES={4} MAX_ENEMIES={5}",
                reason,
                boss != null ? boss.displayName : "-",
                bossHp != null ? bossHp.Health : -1f,
                playerHp != null ? playerHp.Health : -1f,
                maxProjectiles, maxEnemies);

            try { File.WriteAllText(Path.Combine(outDir, "summary.txt"), summary + "\n\n" + string.Join("\n", logs.ToArray())); }
            catch (System.Exception e) { Debug.LogWarning("[BossSmoke] " + e.Message); }

            Debug.Log("[BossSmoke] " + summary);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#endif
        }
    }
}
