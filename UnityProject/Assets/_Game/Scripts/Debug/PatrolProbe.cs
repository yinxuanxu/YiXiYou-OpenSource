using UnityEngine;

namespace Zaomeng
{
    /// <summary>验证小怪会巡逻（位置变化）且 Boss 体型变大。</summary>
    public class PatrolProbe : MonoBehaviour
    {
        float t;
        Vector3 startPos;
        TravelEnemyAI mob;
        bool recorded;

        void Start()
        {
            foreach (var e in FindObjectsOfType<TravelEnemyAI>())
                if (!e.isBoss) { mob = e; break; }

            if (mob != null)
            {
                startPos = mob.transform.position;
                Debug.Log($"[Patrol] 观察对象 {mob.name} 初始位置={startPos}");
            }

            var boss = FindObjectOfType<TravelEnemyAI>();
            foreach (var e in FindObjectsOfType<TravelEnemyAI>())
                if (e.isBoss) boss = e;
            if (boss != null)
            {
                var b = boss.GetComponentInChildren<Renderer>();
                Debug.Log($"[Patrol] Boss 缩放={boss.transform.localScale.x:F2} 包围盒高度={(b != null ? b.bounds.size.y : -1):F2}m");
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            if (mob == null) return;

            if (t > 6f && !recorded)
            {
                recorded = true;
                float moved = Vector3.Distance(mob.transform.position, startPos);
                Debug.Log($"[Patrol] 6 秒后位移={moved:F2}m（>0.5 说明在巡逻）状态={mob.Current}");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(0);
#endif
            }
        }
    }
}
