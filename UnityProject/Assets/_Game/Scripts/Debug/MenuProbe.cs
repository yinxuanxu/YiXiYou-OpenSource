using UnityEngine;

namespace Zaomeng
{
    /// <summary>主菜单验证：新游戏清空进度 / 继续读档 / 关闭后状态复位。</summary>
    public class MenuProbe : MonoBehaviour
    {
        int step;
        float t;

        void Start()
        {
            Progress.EnsureLoaded();
            Progress.AddEssence(150);
            Inventory.Add(1, 3);
            SaveSystem.SetActiveSlot(0);
            SaveSystem.Save(0, GameObject.Find("Player").transform);
            Debug.Log($"[Menu] 存档前：Lv.{Progress.Level} 灵蕴{Progress.Essence} 丹药{Inventory.CountOf(1)}");
        }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            if (step == 0 && t > 0.4f)
            {
                step = 1;
                var go = new GameObject("MenuTest");
                var menu = go.AddComponent<MainMenu>();
                menu.StartGame(0, true);   // 新游戏
                Debug.Log($"[Menu] 新游戏后：Lv.{Progress.Level} 灵蕴{Progress.Essence} 丹药{Inventory.CountOf(1)} timeScale={Time.timeScale} UIOpen={SkillLoadout.UIOpen}");
            }

            if (step == 1 && t > 0.8f)
            {
                step = 2;
                Progress.AddEssence(300);
                Inventory.Add(2, 2);
                SaveSystem.Save(0, GameObject.Find("Player").transform);
                Debug.Log($"[Menu] 再次存档：Lv.{Progress.Level} 灵蕴{Progress.Essence} 凝神丹{Inventory.CountOf(2)}");

                var go = new GameObject("MenuTest2");
                var menu = go.AddComponent<MainMenu>();
                menu.StartGame(0, false);  // 继续
                Debug.Log($"[Menu] 继续后：Lv.{Progress.Level} 灵蕴{Progress.Essence} 凝神丹={Inventory.CountOf(2)} timeScale={Time.timeScale}");
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(0);
#endif
            }
        }
    }
}
