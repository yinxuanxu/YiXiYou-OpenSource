using System.IO;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 普攻三段验证：连续打出三段普攻，记录手臂骨骼的旋转角度曲线，
    /// 三段如果角度范围/方向不同，说明招式确实不同。
    /// </summary>
    [DefaultExecutionOrder(1000)]   // 保证在 StaffVisual 写骨骼之后再采样
    public class ComboProbe : MonoBehaviour
    {
        public string outDir = "./_concept/combo_probe";

        TravelCombat combat;
        Transform arm;
        float t;
        int phase;             // 0/1/2 = 三段
        float phaseTime;
        readonly float[] minYaw = { 999f, 999f, 999f };
        readonly float[] maxYaw = { -999f, -999f, -999f };
        readonly float[] minPitch = { 999f, 999f, 999f };
        readonly float[] maxPitch = { -999f, -999f, -999f };
        readonly System.Text.StringBuilder sb = new System.Text.StringBuilder();
        bool done;

        void Start()
        {
            Directory.CreateDirectory(outDir);
            combat = FindObjectOfType<TravelCombat>();
            if (combat == null) { Debug.LogError("[ComboProbe] 没有 TravelCombat"); Finish(); return; }

            foreach (var tr in combat.GetComponentsInChildren<Transform>())
            {
                string n = tr.name.ToLower().Replace(" ", "");
                if (n.EndsWith("righthand")) { arm = tr; break; }
            }
            if (arm == null)
            {
                foreach (var tr in combat.GetComponentsInChildren<Transform>())
                    if (tr.name.ToLower().EndsWith("rightarm")) { arm = tr; break; }
            }
            Debug.Log($"[ComboProbe] 采样骨骼 = {(arm != null ? arm.name : "未找到")}");
            sb.AppendLine("t,phase,eulerX,eulerY,eulerZ");
        }

        void Update()
        {
            if (done || combat == null) return;
            t += Time.deltaTime;
            phaseTime += Time.deltaTime;


            // 每 0.85 秒打一段，共三段
            if (phase < 3 && phaseTime > 0.34f)
            {
                phaseTime = 0f;
                phase++;
                combat.DebugAttack();
                Debug.Log("[ComboProbe] 第 " + phase + " 段");
            }

            if (phase >= 3 && phaseTime > 1.0f) Finish();
        }

        void LateUpdate()
        {
            if (done || combat == null || arm == null || !combat.IsAttacking || phase <= 0) return;
            // 量右手骨骼相对角色的本地坐标（IK 驱动后会大幅变化）
            var local = combat.transform.InverseTransformPoint(arm.position);
            int i = Mathf.Clamp(phase - 1, 0, 2);
            minYaw[i] = Mathf.Min(minYaw[i], local.y); maxYaw[i] = Mathf.Max(maxYaw[i], local.y);
            minPitch[i] = Mathf.Min(minPitch[i], local.z); maxPitch[i] = Mathf.Max(maxPitch[i], local.z);
            sb.AppendLine($"{t:F2},{phase},handY={local.y:F2},handZ={local.z:F2},tipX={local.x:F2}");
        }

        void Finish()
        {
            done = true;
            var summary = new System.Text.StringBuilder();
            summary.AppendLine("段, 右手高度范围(Y), 右手前后范围(Z)");
            for (int i = 0; i < 3; i++)
            {
                summary.AppendLine($"第{i + 1}段, {minYaw[i]:F1}~{maxYaw[i]:F1} (跨度{maxYaw[i] - minYaw[i]:F1}), {minPitch[i]:F1}~{maxPitch[i]:F1} (跨度{maxPitch[i] - minPitch[i]:F1})");
            }
            try { File.WriteAllText(Path.Combine(outDir, "combo.csv"), summary.ToString() + "\n\n" + sb.ToString()); }
            catch (System.Exception e) { Debug.LogWarning(e.Message); }
            Debug.Log("[ComboProbe] 汇总\n" + summary.ToString());
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#endif
        }
    }
}
