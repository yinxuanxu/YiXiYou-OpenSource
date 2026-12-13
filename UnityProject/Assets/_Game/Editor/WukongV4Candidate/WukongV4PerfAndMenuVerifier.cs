#if UNITY_EDITOR
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Zaomeng;
using Zaomeng.Player;
using Debug = UnityEngine.Debug;

namespace Zaomeng.WukongV4Candidate.Editor
{
    [InitializeOnLoad]
    public static class WukongV4PerfAndMenuVerifier
    {
        const string PendingKey = "Zaomeng_WukongV4_PerfMenuQA_Pending";
        const string ExitPendingKey = "Zaomeng_WukongV4_PerfMenuQA_Exit";
        const string ExitCodeKey = "Zaomeng_WukongV4_PerfMenuQA_Code";

        static WukongV4PerfAndMenuVerifier()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/Wukong V4 Candidate/[V50实机验收] 测帧率+XPBD耗时+披挂菜单实机抓拍")]
        public static void RunPerfAndMenuVerification()
        {
            if (EditorApplication.isPlaying) return;
            SessionState.SetBool(ExitPendingKey, false);
            EditorSceneManager.OpenScene(WukongV4CandidateImporterEditor.Act1UnderworldScenePath, OpenSceneMode.Single);
            SessionState.SetBool(PendingKey, true);
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(PendingKey, false))
            {
                SessionState.SetBool(PendingKey, false);
                var host = new GameObject("[WukongV4_PerfMenuQA]");
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<PerfMenuRunner>();
            }
            else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitPendingKey, false))
            {
                SessionState.SetBool(ExitPendingKey, false);
                EditorApplication.Exit(SessionState.GetInt(ExitCodeKey, 0));
            }
        }

        sealed class PerfMenuRunner : MonoBehaviour
        {
            IEnumerator Start()
            {
                Application.runInBackground = true;
                string outDir = @"./_local_artifacts";
                Directory.CreateDirectory(outDir);

                yield return null;
                yield return new WaitForSecondsRealtime(0.45f);

                var menu = FindObjectOfType<MainMenu>();
                if (menu != null && MainMenu.IsOpen)
                    menu.StartGame(2, true);

                yield return new WaitForSecondsRealtime(1.5f);

                var player = GameObject.FindWithTag("Player") ?? GameObject.Find("Player");
                var combat = player != null ? player.GetComponent<TravelCombat>() : null;
                var tailCloth = player != null ? player.GetComponentInChildren<WukongV4TailAndClothRuntime>(true) : null;

                var sb = new StringBuilder();
                var xpbds = FindObjectsOfType<WukongV4XPBDCloth>();
                sb.AppendLine($"XPBD Active Solvers ({xpbds.Length}):");
                foreach (var x in xpbds)
                    sb.AppendLine($"  {x.name}: proxyParticles={x.VertexCount}");

                // 1) Measure LIVE combat FPS (90 frames with active 3-hit combo — NO double stepping!)
                if (combat != null) combat.DebugAttack();
                float t0 = Time.realtimeSinceStartup;
                for (int i = 0; i < 90; i++)
                {
                    if (i == 28 && combat != null) combat.DebugAttack();
                    if (i == 58 && combat != null) combat.DebugAttack();
                    yield return null;
                }
                float combatFps = 90f / Mathf.Max(0.01f, Time.realtimeSinceStartup - t0);

                // Measure isolated 1x XPBD step cost over 30 active frames
                double sumMs = 0, maxMs = 0;
                var sw = new Stopwatch();
                if (tailCloth != null)
                {
                    for (int i = 0; i < 30; i++)
                    {
                        sw.Restart();
                        tailCloth.StepXPBDClothsManual(1f / 60f);
                        sw.Stop();
                        double ms = sw.Elapsed.TotalMilliseconds;
                        sumMs += ms;
                        if (ms > maxMs) maxMs = ms;
                        yield return null;
                    }
                }
                double avgXpbdMs = sumMs / 30.0;

                // 2) Measure idle FPS (60 frames)
                yield return new WaitForSecondsRealtime(0.4f);
                t0 = Time.realtimeSinceStartup;
                for (int i = 0; i < 60; i++) yield return null;
                float idleFps = 60f / Mathf.Max(0.01f, Time.realtimeSinceStartup - t0);

                // 3) Measure NoXPBD FPS (60 frames) for exact delta comparison
                if (tailCloth != null) tailCloth.useXPBDCloth = false;
                t0 = Time.realtimeSinceStartup;
                for (int i = 0; i < 60; i++) yield return null;
                float noXpbdFps = 60f / Mathf.Max(0.01f, Time.realtimeSinceStartup - t0);
                if (tailCloth != null) tailCloth.useXPBDCloth = true;

                // 4) Capture Equipment UI (`披挂`) mid-attack!
                if (combat != null) combat.DebugAttack();
                yield return new WaitForSecondsRealtime(0.22f);
                var hub = FindObjectOfType<NineHeavenUnifiedHubUI>(true);
                if (hub != null)
                {
                    hub.Open(UnifiedHubTab.Attire, fromMainMenu: false);
                    yield return new WaitForSecondsRealtime(0.60f);
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "v50_equipment_menu_final.png"));
                    yield return new WaitForSecondsRealtime(0.35f);
                    hub.Close();
                }

                yield return new WaitForSecondsRealtime(0.35f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "v50_proxy_cloth_world.png"));
                yield return new WaitForSecondsRealtime(0.35f);

                sb.AppendLine($"[V50 PROXY_XPBD_RESULT] combatFPS={combatFps:F1} | idleFPS={idleFps:F1} | noXpbdFPS={noXpbdFps:F1} | xpbdAvg={avgXpbdMs:F2}ms | xpbdMax={maxMs:F2}ms");
                File.WriteAllText(Path.Combine(outDir, "v50_perf_after.txt"), sb.ToString(), Encoding.UTF8);
                Debug.Log(sb.ToString());

                SessionState.SetInt(ExitCodeKey, 0);
                SessionState.SetBool(ExitPendingKey, true);
                EditorApplication.ExitPlaymode();
            }
        }
    }
}
#endif
