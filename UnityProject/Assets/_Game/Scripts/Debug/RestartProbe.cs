using UnityEngine;
using UnityEngine.SceneManagement;

namespace Zaomeng
{
    /// <summary>重开验证：制造"暂停中重开"，检查回来后 UIOpen 是否复位、能否出招。</summary>
    public class RestartProbe : MonoBehaviour
    {
        static RestartProbe instance;
        int phase;
        float t;

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void Start()
        {
            if (phase == 0)
            {
                SceneManager.sceneLoaded += OnLoaded;
                phase = 1;
                Debug.Log("[Restart] 阶段1：模拟暂停（UIOpen=true, timeScale=0）");
                SkillLoadout.UIOpen = true;
                Time.timeScale = 0f;
            }
        }

        void OnLoaded(Scene s, LoadSceneMode mode)
        {
            Debug.Log("[Restart] 场景已重载：" + s.name);
            phase = 2;
            t = 0f;
        }

        void Update()
        {
            if (phase == 1 && Time.unscaledDeltaTime > 0f)
            {
                t += Time.unscaledDeltaTime;
                if (t > 0.6f)
                {
                    t = 0f;
                    phase = 3;
                    Debug.Log("[Restart] 调用 Restart()");
                    var flow = FindObjectOfType<GameFlow>();
                    if (flow != null) flow.Restart();
                    else
                    {
                        Debug.LogError("[Restart] 找不到 GameFlow");
#if UNITY_EDITOR
                        UnityEditor.EditorApplication.Exit(0);
#endif
                    }
                }
            }

            if (phase == 2)
            {
                t += Time.unscaledDeltaTime;
                if (t > 0.8f)
                {
                    phase = 4;
                    var combat = FindObjectOfType<TravelCombat>();
                    var loadout = FindObjectOfType<SkillLoadout>();
                    Debug.Log($"[Restart] 重开后 UIOpen={(loadout != null ? SkillLoadout.UIOpen.ToString() : "无 loadout")} timeScale={Time.timeScale}");
                    if (combat != null)
                    {
                        combat.DebugAttack();
                        Debug.Log($"[Restart] 尝试普攻 action={combat.CurrentAction} attacking={combat.IsAttacking}");
                    }
                    else Debug.LogError("[Restart] 找不到 TravelCombat");
                }
            }

            if (phase == 4)
            {
                t += Time.unscaledDeltaTime;
                if (t > 0.5f)
                {
                    var combat = FindObjectOfType<TravelCombat>();
                    Debug.Log($"[Restart] 0.5s 后仍是 attacking={(combat != null && combat.IsAttacking)} action={(combat != null ? combat.CurrentAction : -1)}");
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.Exit(0);
#endif
                }
            }
        }
    }
}
