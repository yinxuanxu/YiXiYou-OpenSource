using UnityEngine;

namespace Zaomeng
{
    /// <summary>存档验证：写入 → 篡改内存值 → 读取 → 检查是否恢复。</summary>
    public class SaveProbe : MonoBehaviour
    {
        int step;
        float t;
        int savedEssence, savedLevel;

        void Start()
        {
            SaveSystem.SetActiveSlot(0);
            SaveSystem.Delete(0);
            Progress.RestoreFromSave(3, 250, 2, 88f, 300f, new int[] { 1, 2, 0, 0, 0, 1 });
            SkillProgress.RestoreKills(7);

            var player = GameObject.Find("Player");
            SaveSystem.Save(0, player != null ? player.transform : null);
            savedEssence = Progress.Essence;
            savedLevel = Progress.Level;
            Debug.Log($"[SaveProbe] 写入：Lv.{savedLevel} 灵蕴{savedEssence} 关卡{Progress.CheckpointIndex} 技能等级={Progress.GetSkillLevel(SkillId.FlameDash)}");
            Debug.Log($"[SaveProbe] 槽摘要：{SaveSystem.Summary(0).Replace("\n", " / ")}");
        }

        void Update()
        {
            t += Time.deltaTime;
            if (step == 0 && t > 0.5f)
            {
                step = 1;
                Progress.RestoreFromSave(1, 0, 0, -1f, 0f, new int[] { 0, 0, 0, 0, 0, 0 });
                SkillProgress.RestoreKills(0);
                Debug.Log($"[SaveProbe] 已清空内存：Lv.{Progress.Level} 灵蕴{Progress.Essence} 击杀{SkillProgress.Kills}");
            }

            if (step == 1 && t > 1f)
            {
                step = 2;
                var d = SaveSystem.ReadSlot(0);
                if (d == null) { Debug.LogError("[SaveProbe] 读取失败"); }
                else
                {
                    SaveSystem.Apply(d);
                    bool ok = Progress.Level == savedLevel && Progress.Essence == savedEssence;
                    Debug.Log($"[SaveProbe] 读取后：Lv.{Progress.Level} 灵蕴{Progress.Essence} 击杀{SkillProgress.Kills} 技能等级={Progress.GetSkillLevel(SkillId.FlameDash)} 一致={ok}");
                    Debug.Log($"[SaveProbe] 强化消耗：烈焰闪下一级花费 {Progress.GetSkillUpgradeCost(SkillId.FlameDash)}，当前灵蕴 {Progress.Essence}");
                    bool up = Progress.UpgradeSkill(SkillId.FlameDash);
                    Debug.Log($"[SaveProbe] 强化结果={up} 新等级={Progress.GetSkillLevel(SkillId.FlameDash)} 剩余灵蕴={Progress.Essence} 伤害倍率={Progress.SkillDamageMul(SkillId.FlameDash):F2} 耗蓝={Progress.SkillManaCost(SkillId.FlameDash):F0}");
                }
#if UNITY_EDITOR
                UnityEditor.EditorApplication.Exit(0);
#endif
            }
        }
    }
}
