using UnityEngine;

namespace Zaomeng
{
    /// <summary>成长系统验证：击杀→掉球→吸附拾取→灵蕴增加；检查点推进。</summary>
    public class GrowthProbe : MonoBehaviour
    {
        float t;
        int step;
        Transform player;
        int essence0;

        void Start()
        {
            Progress.Load();
            essence0 = Progress.Essence;
            var p = GameObject.Find("Player");
            player = p != null ? p.transform : null;
            Debug.Log($"[Growth] 初始 灵蕴={Progress.Essence} 等级={Progress.Level} 检查点={Progress.CheckpointIndex}");
        }

        void Update()
        {
            t += Time.deltaTime;

            if (step == 0 && t > 0.5f)
            {
                step = 1;
                // 把玩家挪到第一只小怪旁边，然后打死它
                var mobs = FindObjectsOfType<TravelEnemyAI>();
                TravelEnemyAI mob = null;
                foreach (var m in mobs) if (!m.isBoss) { mob = m; break; }
                if (mob != null && player != null)
                {
                    Vector3 p = mob.transform.position + mob.transform.forward * 1.2f;
                    var motor = player.GetComponent<Motor3D>();
                    if (motor != null) motor.Teleport(p); else player.position = p;
                    mob.Health.TakeDamage(new DamageInfo(999f, mob.transform.position, Vector3.zero, gameObject, true));
                    Debug.Log($"[Growth] 已击杀 {mob.name}，等待掉球");
                }
                else Debug.LogError("[Growth] 找不到小怪或玩家");
            }

            if (step == 1 && t > 3.5f)
            {
                step = 2;
                Debug.Log($"[Growth] 拾取后 灵蕴={Progress.Essence}（初始 {essence0}）等级={Progress.Level}");
            }

            if (step == 2 && t > 4f)
            {
                step = 3;
                // 走到检查点 2（z>=40）
                if (player != null)
                {
                    var motor = player.GetComponent<Motor3D>();
                    Vector3 p = new Vector3(0f, 8.0f, 45f);
                    if (motor != null) motor.Teleport(p); else player.position = p;
                }
            }

            if (step == 3 && t > 5.5f)
            {
                step = 4;
                Debug.Log($"[Growth] 检查点={Progress.CheckpointIndex} 生球数={FindObjectsOfType<EssenceOrb>().Length}");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(0);
#endif
            }
        }
    }
}
