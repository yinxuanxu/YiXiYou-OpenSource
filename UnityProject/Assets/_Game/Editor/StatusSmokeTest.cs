using UnityEngine;

namespace Zaomeng.EditorTools
{
    /// <summary>B1 冒烟测试：不进 Play，直接手动 Tick 验证层数、叠加、DoT 与到期。</summary>
    public static class StatusSmokeTest
    {
        public static bool Run()
        {
            var go = new GameObject("__RealmStatusSmokeTest");
            bool pass = true;
            try
            {
                var st = go.AddComponent<RealmStatus>();
                float dealt = 0f;
                st.ApplyDamage = d => dealt += d;

                // 施加 + 叠加：层数应到 2，剩余时间取较长的 3 秒
                st.Apply(StatusType.Burn, 1, 2f, 4f, 0.85f, "unit");
                st.Apply(StatusType.Burn, 1, 3f, 4f, 0.85f, "unit");
                st.TryGet(StatusType.Burn, out var s);
                bool a = s != null && s.stacks == 2 && Mathf.Abs(s.remaining - 3f) < 0.001f;
                Debug.Log("[Smoke] 叠加层数/时间: " + (a ? "PASS" : "FAIL") +
                          " (stacks=" + (s != null ? s.stacks : -1) + ")");

                // 推进 3 秒：DoT 应为 4 * 2层 * 3秒 = 24
                for (int i = 0; i < 6; i++) st.Tick(0.5f);
                bool b = Mathf.Abs(dealt - 24f) < 0.01f;
                bool c = st.Count == 0;
                Debug.Log("[Smoke] DoT 总量: " + (b ? "PASS" : "FAIL") +
                          " (实际 " + dealt.ToString("F2") + " / 期望 24.00)");
                Debug.Log("[Smoke] 到期移除: " + (c ? "PASS" : "FAIL") + " (剩余状态 " + st.Count + ")");

                // 移速倍率：2 层冰冻 0.7 → 0.49
                st.Apply(StatusType.Freeze, 2, 1f, 0f, 0.7f, "unit");
                bool d = Mathf.Abs(st.MoveMultiplier - 0.49f) < 0.001f;
                Debug.Log("[Smoke] 移速倍率: " + (d ? "PASS" : "FAIL") +
                          " (" + st.MoveMultiplier.ToString("F3") + " / 期望 0.490)");

                // 层数上限
                for (int i = 0; i < 5; i++) st.Apply(StatusType.Shock, 1, 1f, 0f, 0.8f, "unit");
                st.TryGet(StatusType.Shock, out var s2);
                bool e = s2 != null && s2.stacks == 3;
                Debug.Log("[Smoke] 层数上限: " + (e ? "PASS" : "FAIL") + " (" + (s2 != null ? s2.stacks : -1) + ")");

                st.Clear();
                bool f = st.Count == 0;
                Debug.Log("[Smoke] Clear: " + (f ? "PASS" : "FAIL"));

                pass = a && b && c && d && e && f;
                Debug.Log("[Smoke] 结果: " + (pass ? "ALL PASS" : "FAILED"));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
            return pass;
        }
    }
}
