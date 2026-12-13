using System.IO;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 法力系统验证：连续施放技能，记录 MP 变化、失败次数、回复速度，
    /// 确认「耗蓝 → 蓝不足无法释放 → 随时间/命中回复」这条链路成立。
    /// </summary>
    public class ManaProbe : MonoBehaviour
    {
        public string outDir = "./_concept/mana_probe";
        public float duration = 9f;

        TravelCombat combat;
        ManaPool mana;
        float t, sampleTimer;
        int castOk, castFail;
        float minMana = 999f;
        readonly System.Text.StringBuilder sb = new System.Text.StringBuilder();
        bool done;

        void Start()
        {
            Directory.CreateDirectory(outDir);
            sb.AppendLine("t,mana,cast,ok,fail");

            combat = FindObjectOfType<TravelCombat>();
            if (combat == null) { Debug.LogError("[ManaProbe] 没找到 TravelCombat"); Finish(); return; }
            mana = combat.GetComponent<ManaPool>();
            if (mana == null) { Debug.LogError("[ManaProbe] 没找到 ManaPool"); Finish(); return; }
        }

        void Update()
        {
            if (done || combat == null || mana == null) return;
            t += Time.deltaTime;

            // 每 0.35s 尝试放一次烈焰闪（耗蓝 20）
            sampleTimer += Time.deltaTime;
            if (sampleTimer >= 0.35f)
            {
                sampleTimer = 0f;
                float before = mana.Current;
                bool ok = combat.ExecuteSkill(SkillId.FlameDash);
                if (ok) castOk++; else castFail++;
                minMana = Mathf.Min(minMana, mana.Current);
                sb.AppendLine($"{t:F2},{before:F1},{(ok ? "烈焰闪" : "-")},{castOk},{castFail}");
            }

            if (t >= duration) Finish();
        }

        void Finish()
        {
            done = true;
            string summary = $"CAST_OK={castOk} CAST_FAIL={castFail} MIN_MANA={minMana:F1} FINAL_MANA={(mana != null ? mana.Current : -1f):F1} MAX={(mana != null ? mana.Max : -1f):F1}";
            try { File.WriteAllText(Path.Combine(outDir, "mana.csv"), summary + "\n\n" + sb.ToString()); }
            catch (System.Exception e) { Debug.LogWarning(e.Message); }
            Debug.Log("[ManaProbe] " + summary);
            Debug.Log("[ManaProbe] 明细\n" + sb.ToString());
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#endif
        }
    }
}
