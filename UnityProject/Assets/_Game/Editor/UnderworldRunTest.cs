using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Zaomeng;

/// <summary>
/// 十八狱中段「无跳跃实跑」验证：进 Play 模式后逐个走向 18 个存档点标记，
/// 全程不使用跳跃，记录卡位与耗时。存档走副本工程的独立键。
/// </summary>
public static class UnderworldRunTest
{
    const string PendingKey = "URT_pending";

    [InitializeOnLoadMethod]
    static void Hook()
    {
        if (SessionState.GetBool(PendingKey, false))
        {
            EditorApplication.update -= Wait;
            EditorApplication.update += Wait;
        }
    }

    [MenuItem("Tools/Underworld No-Jump Run")]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/Underworld_Travel.unity", OpenSceneMode.Single);
        SessionState.SetBool(PendingKey, true);
        EditorApplication.update -= Wait;
        EditorApplication.update += Wait;
        EditorApplication.isPlaying = true;
        Debug.Log("[URT] requesting play mode");
    }

    static void Wait()
    {
        if (!EditorApplication.isPlaying) return;
        SessionState.SetBool(PendingKey, false);
        EditorApplication.update -= Wait;
        new GameObject("UnderworldRunDriver").AddComponent<UnderworldRunDriver>();
    }
}

public class UnderworldRunDriver : MonoBehaviour
{
    const string LogPath = "./output/十八狱/Phase1/无跳跃实跑记录.txt";
    const float Speed = 6.0f;
    const float WaypointTimeout = 26f;

    readonly List<string> trace = new List<string>();
    Motor3D motor;
    Transform[] marks;
    int idx;
    float wpT0, t0;
    bool finished, started;
    int stuckCount;
    float lastSafeY;
    int safeIdx;

    IEnumerator Start()
    {
        yield return null;
        yield return new WaitForSeconds(1.5f);

        var cm = FindObjectOfType<CheckpointManager>();
        Transform playerT = cm != null && cm.player != null ? cm.player
                         : FindObjectOfType<GameFlow>()?.player?.transform;
        if (playerT == null) { Abort("找不到玩家"); yield break; }
        motor = playerT.GetComponent<Motor3D>() ?? playerT.GetComponentInChildren<Motor3D>();
        if (!motor) { Abort("玩家没有 Motor3D"); yield break; }
        // 接管输入：停掉 TravelController，改由本驱动直接 SetPlanar + Tick
        var tc = playerT.GetComponent<TravelController>() ?? playerT.GetComponentInChildren<TravelController>();
        if (tc) { tc.enabled = false; trace.Add("[SETUP] 已停用 TravelController，改由验证器驱动"); }

        var up = FindObjectOfType<UnderworldPreview>();
        if (up != null && !up.HandlesFall)
        {
            up.BeginCampaign(true, null);
            yield return new WaitForSeconds(0.6f);
            trace.Add("[SETUP] BeginCampaign(true,null) 启动战役");
        }

        // 等运行时路线生成完
        for (int w = 0; w < 120 && marks == null; w++)
        {
            var found = FindObjectsOfType<Transform>().Where(t => t.name == "冥灯存档点").ToArray();
            if (found.Length >= 18)
                marks = found.OrderBy(t => t.position.y).ToArray();
            yield return null;
        }
        if (marks == null || marks.Length < 18) { Abort("只找到 " + (marks?.Length ?? 0) + " 个存档点标记，应为 18"); yield break; }

        trace.Add($"[SETUP] 存档点 {marks.Length} 个：");
        for (int i = 0; i < marks.Length; i++) trace.Add($"   [{i}] {Fmt(marks[i].position)}");

        motor.Teleport(marks[0].position + Vector3.up * 0.35f);
        lastSafeY = marks[0].position.y;
        yield return new WaitForSeconds(0.5f);
        trace.Add("[START] 起点 " + Fmt(motor.transform.position) + "，全程不使用跳跃");
        t0 = Time.time; wpT0 = Time.time; idx = 1; started = true;
    }

    void Update()
    {
        if (!started || finished) return;

        if (idx >= marks.Length)
        {
            trace.Add($"[END] 到达终点，总耗时 {Time.time - t0:F1}s，卡位 {stuckCount} 次");
            Finish(true);
            return;
        }

        Vector3 target = marks[idx].position;
        Vector3 pos = motor.transform.position;
        float dist = Vector3.Distance(new Vector3(pos.x, 0, pos.z), new Vector3(target.x, 0, target.z));

        // 以"最近一次着地高度"为基准判断坠落（不能拿目标点比，目标本来就在上方 4m）
        if (motor.IsGrounded) { lastSafeY = pos.y; safeIdx = idx - 1; }
        if (pos.y < lastSafeY - 2.5f)
        {
            var back = marks[Mathf.Clamp(safeIdx, 0, marks.Length - 1)].position;
            trace.Add($"   ! [{idx}] 坠落 y={pos.y:F1}（着地基准 {lastSafeY:F1}），拉回 [{safeIdx}]");
            motor.Teleport(back + Vector3.up * 0.4f);
            lastSafeY = back.y;
            return;
        }

        // 路线是"先沿 X 上台阶，再沿 Z 平移"：横向差大于 2m 时只走 X，避免斜插掉下平台
        float dx = Mathf.Abs(target.x - pos.x);
        Vector3 d = dx > 2f
            ? new Vector3(target.x - pos.x, 0f, 0f)
            : new Vector3(target.x - pos.x, 0f, target.z - pos.z);

        if (dist < 1.6f)
        {
            trace.Add($"   ✓ [{idx}] 到达 {Fmt(target)}  用时 {Time.time - wpT0:F1}s");
            idx++; wpT0 = Time.time;
            return;
        }

        motor.SetPlanar(d.normalized * Speed);
        motor.Tick(Time.deltaTime);

        if (Time.time - wpT0 > WaypointTimeout)
        {
            stuckCount++;
            trace.Add($"   ✗ [{idx}] 超时未到达：玩家 {Fmt(pos)} 目标 {Fmt(target)} 距 {dist:F1}m" +
                      (motor.IsGrounded ? "" : "（悬空）"));
            idx++; wpT0 = Time.time;
        }
    }

    void Finish(bool ok)
    {
        if (finished) return;
        finished = true;

        var sb = new StringBuilder();
        sb.AppendLine("十八狱中段 · 无跳跃实跑记录");
        sb.AppendLine("时间：" + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("工程：隔离副本（Company=WheelHallTest / Product=RiverFallTest，独立存档）");
        sb.AppendLine("Unity：" + Application.unityVersion);
        sb.AppendLine("方式：Play 模式，运行时驱动角色沿 18 个存档点逐个行走，全程不跳，速度 6m/s");
        sb.AppendLine();
        foreach (var t in trace) sb.AppendLine(t);
        sb.AppendLine();
        sb.AppendLine(ok && stuckCount == 0
            ? "结论：通过 · 18 段全部到达，零卡位"
            : $"结论：未通过 · 超时/卡位 {stuckCount} 处");

        try { Directory.CreateDirectory(Path.GetDirectoryName(LogPath)); File.WriteAllText(LogPath, sb.ToString()); }
        catch (System.Exception e) { Debug.LogError(e); }
        Debug.Log("[URT] done stuck=" + stuckCount);
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(ok && stuckCount == 0 ? 0 : 3);
    }

    void Abort(string why)
    {
        trace.Add("[ABORT] " + why);
        Finish(false);
    }

    static string Fmt(Vector3 v) => $"({v.x:F1}, {v.y:F1}, {v.z:F1})";
}
