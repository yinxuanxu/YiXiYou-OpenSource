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
/// 奈河落水回档实测。进 Play 模式后注入运行时驱动：
/// 先尝试从水面上方自由落体；若落点被不可见碰撞挡住，则强制送入水面以下，
/// 两者都记录在案。副本工程已用独立 Company/Product，存档与被测工程隔离。
/// </summary>
public static class RiverFallTest
{
    const string PendingKey = "RFT_pending";

    [InitializeOnLoadMethod]
    static void Hook()
    {
        if (SessionState.GetBool(PendingKey, false))
        {
            Debug.Log("[RFT] re-hook after domain reload");
            EditorApplication.update -= Wait;
            EditorApplication.update += Wait;
        }
    }

    [MenuItem("Tools/River Fall Test")]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/Underworld_Travel.unity", OpenSceneMode.Single);
        Debug.Log("[RFT] scene opened");
        SessionState.SetBool(PendingKey, true);
        EditorApplication.update -= Wait;
        EditorApplication.update += Wait;
        EditorApplication.isPlaying = true;
        Debug.Log("[RFT] requesting play mode");
    }

    static void Wait()
    {
        if (!EditorApplication.isPlaying) return;
        SessionState.SetBool(PendingKey, false);
        EditorApplication.update -= Wait;
        Debug.Log("[RFT] play mode on, injecting driver");
        new GameObject("RiverFallTestDriver").AddComponent<RiverFallTestDriver>();
    }
}

public class RiverFallTestDriver : MonoBehaviour
{
    const string LogPath = "./output/转轮殿/奈河落水回档_实跑记录.txt";

    readonly List<string> trace = new List<string>();
    readonly List<Vector3> posLog = new List<Vector3>();
    Motor3D motor;
    Renderer river;
    Bounds riverB;
    Vector3 dropPoint, startPos;
    float waterY;
    string verdict = "未完成", mode = "-";
    bool finished;

    IEnumerator Start()
    {
        Debug.Log("[RFT] driver start");
        yield return null;
        yield return new WaitForSeconds(1.5f);

        // 场景里有多个 Motor3D（含敌人），必须用 CheckpointManager.player 定位真正的玩家
        Transform playerT = null;
        var cm = FindObjectOfType<CheckpointManager>();
        if (cm != null && cm.player != null) playerT = cm.player;
        if (playerT == null) { var gf = FindObjectOfType<GameFlow>(); if (gf && gf.player) playerT = gf.player.transform; }
        if (playerT == null) { Abort("无法确定玩家对象（CheckpointManager.player / GameFlow.player 都为空）"); yield break; }
        motor = playerT.GetComponent<Motor3D>() ?? playerT.GetComponentInChildren<Motor3D>();
        trace.Add($"[SETUP] 玩家对象={playerT.name}  路径={PathOf(playerT)}  Motor3D={(motor ? "yes" : "no")}");
        if (!motor) { Abort("玩家对象上没有 Motor3D"); yield break; }

        startPos = motor.transform.position;
        river = FindObjectsOfType<Renderer>().FirstOrDefault(r => r.name.ToLower().Contains("river"));
        if (!river) { Abort("找不到奈河 renderer（Black river）"); yield break; }
        riverB = river.bounds;
        waterY = riverB.max.y;

        var up = FindObjectOfType<UnderworldPreview>();
        // 战役未启动时玩家停在场景默认点，先按"读档进游戏"的方式开起来，落到转轮殿出生点
        if (up != null && !up.HandlesFall)
        {
            up.BeginCampaign(true, null);
            yield return new WaitForSeconds(0.6f);
            startPos = motor.transform.position;
            trace.Add("[SETUP] 已调用 BeginCampaign(true,null) 启动战役");
        }
        trace.Add("[SETUP] 玩家起点 " + Fmt(startPos));
        trace.Add($"[SETUP] 奈河 renderer={river.name} center={Fmt(riverB.center)} size={Fmt(riverB.size)}");
        trace.Add($"[SETUP] 水面 y={waterY:F2}　河床 y={riverB.min.y:F2}");
        var flow = FindObjectOfType<GameFlow>();
        var dmg = playerT.GetComponent<Damageable>() ?? playerT.GetComponentInChildren<Damageable>();
        var pr = playerT.GetComponent<PlayerRespawn>() ?? playerT.GetComponentInChildren<PlayerRespawn>();
        trace.Add($"[SETUP] GameFlow={(flow ? "found" : "null")}  Damageable={(dmg ? "yes" : "no")}  PlayerRespawn={(pr ? "yes" : "no")}");
        trace.Add($"[SETUP] UnderworldPreview={(up ? "found" : "null")} mainCampaign={(up ? up.mainCampaign.ToString() : "-")} HandlesFall={(up ? up.HandlesFall.ToString() : "-")}");
        if (up != null) trace.Add($"[SETUP] hallSpawn={(up.hallSpawn ? Fmt(up.hallSpawn.position) : "null")}");
        Debug.Log("[RFT] setup done, water=" + waterY.ToString("F2"));

        var cands = new List<Vector3>();
        int blocked = 0;
        for (int ix = -4; ix <= 4; ix++)
            for (int iz = -4; iz <= 4; iz++)
            {
                float px = riverB.center.x + ix * riverB.size.x * 0.09f;
                float pz = riverB.center.z + iz * riverB.size.z * 0.09f;
                var org = new Vector3(px, waterY + 2.6f, pz);
                if (Physics.Raycast(org, Vector3.down, out var hit, 25f) && hit.point.y > waterY - 0.15f)
                { blocked++; continue; }
                cands.Add(org);
            }
        trace.Add($"[SETUP] 候选落点 {cands.Count} 个（水面上方被遮挡跳过 {blocked} 个）");
        if (cands.Count == 0) { Abort("奈河范围内找不到开阔水面"); yield break; }

        dropPoint = cands.OrderBy(c => Vector3.Distance(c, new Vector3(riverB.center.x, waterY, riverB.center.z))).First();
        trace.Add($"[DROP] 自由落体投放点 {Fmt(dropPoint)}");
        motor.Teleport(dropPoint);

        float wt = 0f;
        bool entered = false;
        while (wt < 1.6f)
        {
            wt += Time.deltaTime;
            if (motor.transform.position.y < waterY - 0.30f) { entered = true; break; }
            yield return null;
        }

        if (entered)
        {
            mode = "自由落体入水";
            trace.Add($"[DROP] {wt:F2}s 后已入水，继续采样");
        }
        else
        {
            mode = "强制送入水面以下";
            var p = motor.transform.position;
            var force = new Vector3(p.x, waterY - 0.85f, p.z);
            trace.Add($"[DROP] 1.6s 内未入水（停在 y={p.y:F2}，上方有不可见碰撞），改为强制送入 {Fmt(force)}");
            motor.Teleport(force);
            yield return null;
        }
        Debug.Log("[RFT] mode=" + mode);

        posLog.Clear();
        float t = 0f;
        while (t < 6f)
        {
            posLog.Add(motor.transform.position);
            t += Time.deltaTime;
            yield return null;
        }
        Debug.Log("[RFT] sampling done frames=" + posLog.Count);
        Evaluate();
    }

    void Evaluate()
    {
        var last = posLog.Last();
        var prev = posLog[Mathf.Max(0, posLog.Count - 60)];
        float settle = Mathf.Abs(last.y - prev.y);
        float minY = posLog.Min(p => p.y);
        bool endedAbove = last.y > waterY + 0.25f;
        bool endedBelow = last.y < waterY - 0.20f;
        float moved = Vector3.Distance(last, dropPoint);

        trace.Add($"[END] 最终位置 {Fmt(last)}　采样最低点 y={minY:F2}（水面 {waterY:F2}）");
        trace.Add($"[END] 出水={endedAbove} 仍在水面下={endedBelow} 最后1秒Δy={settle:F2} 距投放点={moved:F1}m");

        if (endedAbove && moved > 2f) verdict = "通过：落水后被传送离开水面，回到检查点一侧";
        else if (endedBelow && settle < 0.25f) verdict = "不通过：停在河床/水下，未回档";
        else if (settle > 0.6f && last.y < prev.y) verdict = "不通过：持续下坠，未触发回档";
        else verdict = "不通过：进水后未被传回检查点";

        trace.Add("[VERDICT] " + verdict);
        Finish();
    }

    void Abort(string why)
    {
        verdict = "测试中止：" + why;
        trace.Add("[ABORT] " + why);
        Finish();
    }

    void Finish()
    {
        if (finished) return;
        finished = true;

        var sb = new StringBuilder();
        sb.AppendLine("奈河落水回档 · 实跑记录");
        sb.AppendLine("时间：" + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("工程：隔离副本（Company=WheelHallTest / Product=RiverFallTest，存档与被测工程隔离）");
        sb.AppendLine("Unity：" + Application.unityVersion);
        sb.AppendLine("方式：Play 模式，入水方式=" + mode + "，入水后采样 6 秒");
        sb.AppendLine();
        foreach (var s in trace) sb.AppendLine(s);
        sb.AppendLine();
        if (posLog.Count > 0)
        {
            sb.AppendLine($"[轨迹] 共 {posLog.Count} 帧，按时间节选：");
            int step = Mathf.Max(1, posLog.Count / 16);
            for (int i = 0; i < posLog.Count; i += step)
                sb.AppendLine($"  t≈{i * Time.fixedDeltaTime:F2}s  {Fmt(posLog[i])}");
            sb.AppendLine($"  t≈{(posLog.Count - 1) * Time.fixedDeltaTime:F2}s  {Fmt(posLog.Last())}");
            sb.AppendLine();
        }
        sb.AppendLine("结论：" + verdict);

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
            File.WriteAllText(LogPath, sb.ToString());
            Debug.Log("[RFT] log written");
        }
        catch (System.Exception e) { Debug.LogError("[RFT] write failed " + e); }

        Debug.Log("[RFT] VERDICT " + verdict);
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(0);
    }

    static string Fmt(Vector3 v) => $"({v.x:F2}, {v.y:F2}, {v.z:F2})";

    static string PathOf(Transform t)
    {
        var s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }
}
