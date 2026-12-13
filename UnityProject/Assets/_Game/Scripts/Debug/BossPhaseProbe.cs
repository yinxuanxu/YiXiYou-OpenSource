using UnityEngine;

namespace Zaomeng
{
    /// <summary>验证 Boss 登场（隐身→落下）与血量阶段（66%/33% 提速）。</summary>
    public class BossPhaseProbe : MonoBehaviour
    {
        int step; float t;
        TravelEnemyAI boss;

        void Start()
        {
            foreach (var e in FindObjectsOfType<TravelEnemyAI>()) if (e.isBoss) { boss = e; break; }
            if (boss == null) { Debug.LogError("[Phase] 找不到 Boss"); return; }
            bool visible = false;
            foreach (var r in boss.GetComponentsInChildren<Renderer>()) if (r.enabled) visible = true;
            Debug.Log($"[Phase] 初始：可见={visible} 高度={boss.transform.position.y:F2}（应在高空隐藏）");
        }

        void Update()
        {
            t += Time.deltaTime;

            if (step == 0 && t > 0.4f)
            {
                step = 1;
                var p = GameObject.Find("Player");
                var motor = p.GetComponent<Motor3D>();
                if (motor != null) motor.Teleport(new Vector3(0f, LevelLayout.TopY + 0.15f, LevelLayout.ArenaZ - 13f));
                Debug.Log("[Phase] 传送到圆盘边缘，等 Boss 登场");
            }

            if (step == 1 && t > 3.5f)
            {
                step = 2;
                bool visible = false;
                float minY = 999f;
                foreach (var r in boss.GetComponentsInChildren<Renderer>()) if (r.enabled) visible = true;
                foreach (var rr in boss.GetComponentsInChildren<Renderer>())
                    if (rr.bounds.min.y < minY) minY = rr.bounds.min.y;
                Debug.Log($"[Phase] 登场后：可见={visible} 定位高度={boss.transform.position.y:F2} 底部={minY:F2} 阶段={boss.phase}");

                // 打到 60%
                var hp = boss.Health;
                hp.TakeDamage(new DamageInfo(hp.Health - hp.MaxHealth * 0.6f, boss.transform.position, Vector3.zero, gameObject, false));
                Debug.Log($"[Phase] 打掉到 {hp.HealthPercent:P0}");
            }

            if (step == 2 && t > 4.2f)
            {
                step = 3;
                Debug.Log($"[Phase] 60% 后：阶段={boss.phase} 追速={boss.chaseSpeed:F2} 攻击CD={boss.attackCooldown:F2}");

                var hp = boss.Health;
                hp.TakeDamage(new DamageInfo(hp.Health - hp.MaxHealth * 0.25f, boss.transform.position, Vector3.zero, gameObject, false));
            }

            if (step == 3 && t > 5.0f)
            {
                step = 4;
                Debug.Log($"[Phase] 25% 后：阶段={boss.phase} 追速={boss.chaseSpeed:F2} 攻击CD={boss.attackCooldown:F2}");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(0);
#endif
            }
        }
    }
}
