using UnityEngine;

namespace Zaomeng
{
    /// <summary>验证 Boss 血条的距离判定：起点远（隐藏）、到圆盘近（显示）。</summary>
    public class BossBarProbe : MonoBehaviour
    {
        int step; float t;

        void Update()
        {
            t += Time.deltaTime;
            if (step == 0 && t > 0.4f)
            {
                step = 1;
                LogDistance("起点");
            }
            if (step == 1 && t > 0.8f)
            {
                step = 2;
                var p = GameObject.Find("Player");
                var motor = p.GetComponent<Motor3D>();
                if (motor != null) motor.Teleport(new Vector3(0f, LevelLayout.TopY + 0.15f, LevelLayout.ArenaZ - 14f));
            }
            if (step == 2 && t > 1.2f)
            {
                step = 3;
                LogDistance("传送到圆盘边缘");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(0);
#endif
            }
        }

        void LogDistance(string tag)
        {
            var player = GameObject.Find("Player");
            TravelEnemyAI boss = null;
            foreach (var e in FindObjectsOfType<TravelEnemyAI>()) if (e.isBoss) { boss = e; break; }
            if (player == null || boss == null) { Debug.LogError("[BossBar] 缺对象"); return; }

            float d = Vector3.Distance(player.transform.position, boss.transform.position);
            bool show = d <= 22f;
            Debug.Log($"[BossBar] {tag}：距离={d:F1}m 血条显示={show}（阈值 22m 显示 / 28m 隐藏）");
        }
    }
}
