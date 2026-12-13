using UnityEngine;

namespace Zaomeng
{
    /// <summary>流程验证：直接打死 Boss，检查是否进入胜利状态、暂停是否生效。</summary>
    public class FlowProbe : MonoBehaviour
    {
        float t;
        int step;
        GameFlow flow;

        void Start()
        {
            flow = FindObjectOfType<GameFlow>();
            Debug.Log("[FlowProbe] flow=" + (flow != null) + " state=" + (flow != null ? flow.State.ToString() : "-"));
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;

            if (step == 0 && t > 1f)
            {
                step = 1;
                flow.Pause();
                Debug.Log("[FlowProbe] 暂停后 state=" + flow.State + " timeScale=" + Time.timeScale);
                flow.Resume();
                Debug.Log("[FlowProbe] 继续后 state=" + flow.State + " timeScale=" + Time.timeScale);
            }

            if (step == 1 && t > 2f)
            {
                step = 2;
                var boss = flow.boss;
                if (boss != null && boss.Health != null)
                {
                    boss.Health.TakeDamage(new DamageInfo(9999f, boss.transform.position, Vector3.zero, gameObject, true));
                    Debug.Log("[FlowProbe] 已击杀 Boss，bossAlive=" + boss.Health.IsAlive);
                }
                else Debug.LogError("[FlowProbe] 找不到 boss");
            }

            if (step == 2 && t > 3f)
            {
                step = 3;
                Debug.Log("[FlowProbe] 击杀后 state=" + flow.State);
                UnityEngine.SceneManagement.Scene s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                Debug.Log("[FlowProbe] 场景 buildIndex=" + s.buildIndex + " name=" + s.name);
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(0);
#endif
            }
        }
    }
}
