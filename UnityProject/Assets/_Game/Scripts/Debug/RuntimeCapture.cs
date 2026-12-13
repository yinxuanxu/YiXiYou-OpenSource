using UnityEngine;
using System.Collections;
using System.IO;
using System.Text;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Zaomeng
{
    /// <summary>
    /// 运行时画面录制器（开发辅助，常驻场景）。
    ///
    /// 触发方式：在工程外层的 _tools/capture.flag 放一个标记文件，然后进入 Play。
    /// 脚本会自动把连续帧渲染到 _concept/monkey/runtime_capture/frame_*.png，
    /// 同时写 frames.log 记录每帧的 Speed 与 Animator 状态，录完自动退出 Play 并删除标记。
    /// 没有标记时完全不工作，不影响正常游戏。
    /// </summary>
    public class RuntimeCapture : MonoBehaviour
    {
        [Header("录制参数")]
        [Tooltip("帧间隔（秒，真实时间）")]
        public float interval = 0.12f;
        [Tooltip("总帧数")]
        public int frameCount = 80;
        public int width = 960;
        public int height = 540;
        [Tooltip("录完自动退出 Play 模式")]
        public bool autoExitPlay = true;

        string Root
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..")); }
        }

        IEnumerator Start()
        {
            string flag = Path.Combine(Root, "_tools", "capture.flag");
            if (!File.Exists(flag)) yield break;

            string dir = Path.Combine(Root, "_concept", "monkey", "runtime_capture");
            Directory.CreateDirectory(dir);
            foreach (var old in Directory.GetFiles(dir, "frame_*.png"))
            {
                try { File.Delete(old); } catch { }
            }

            var log = new StringBuilder();
            log.AppendLine("RuntimeCapture start " + System.DateTime.Now.ToString("HH:mm:ss"));

            var cam = Camera.main;
            if (cam == null)
            {
                log.AppendLine("ERROR: no main camera");
                Finish(flag, dir, log, 0);
                yield break;
            }

            var player = GameObject.Find("Player");
            var anim = player != null ? player.GetComponentInChildren<Animator>() : null;

            // 录制期间接管 Speed：模拟 站→走→跑→站，这样即使没人按键也能观察混合树过渡
            var loco = player != null ? player.GetComponent<Zaomeng.MixamoLocomotion>() : null;
            if (loco != null) loco.enabled = false;

            // 顺带 dump 运行时可疑特效对象，方便定位残留特效/穿模几何
            log.AppendLine("== runtime renderers (filtered) ==");
            foreach (var r in Object.FindObjectsOfType<Renderer>())
            {
                string n = r.gameObject.name.ToLower();
                if (n.Contains("vfx") || n.Contains("arc") || n.Contains("slash")
                    || n.Contains("afterimage") || n.Contains("trail") || n.Contains("spark")
                    || n.Contains("jingu") || n.Contains("shaft") || n.Contains("targetring"))
                {
                    log.AppendLine("  " + r.gameObject.name
                        + " parent=" + (r.transform.parent != null ? r.transform.parent.name : "-")
                        + " pos=" + r.transform.position.ToString("F1")
                        + " active=" + r.gameObject.activeInHierarchy);
                }
            }
            log.AppendLine("== frames ==");

            int written = 0;
            for (int i = 0; i < frameCount; i++)
            {
                // 阶段：0-12% 站立 / 12-45% 走路 / 45-85% 跑步 / 85-100% 收势
                if (anim != null)
                {
                    float ph = (float)i / Mathf.Max(1, frameCount - 1);
                    float drive = ph < 0.12f ? 0f : (ph < 0.45f ? 0.30f : (ph < 0.85f ? 0.95f : 0f));
                    anim.SetFloat("Speed", drive);
                }
                yield return new WaitForEndOfFrame();
                if (cam == null) break;

                float spd = (anim != null) ? anim.GetFloat("Speed") : -1f;
                float animSpd = (anim != null) ? anim.speed : -1f;
                string state = "?";
                if (anim != null)
                {
                    var si = anim.GetCurrentAnimatorStateInfo(0);
                    state = si.IsName("Idle") ? "Idle" : si.IsName("Run") ? "Run" : si.IsName("Jump") ? "Jump" : "other";
                }

                try
                {
                    var rt = RenderTexture.GetTemporary(width, height, 24);
                    var oldTarget = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(Path.Combine(dir, "frame_" + i.ToString("000") + ".png"), tex.EncodeToPNG());
                    cam.targetTexture = oldTarget;
                    RenderTexture.active = null;
                    Object.Destroy(tex);
                    RenderTexture.ReleaseTemporary(rt);
                    written++;
                }
                catch (System.Exception e)
                {
                    log.AppendLine("ERROR frame " + i + ": " + e.Message);
                    break;
                }

                log.AppendLine("frame_" + i.ToString("000") + " t=" + Time.time.ToString("F2")
                    + " Speed=" + spd.ToString("F2") + " animSpeed=" + animSpd.ToString("F2")
                    + " state=" + state
                    + (player != null ? " pos=" + player.transform.position.ToString("F1") : ""));

                yield return new WaitForSecondsRealtime(interval);
            }

            if (loco != null) loco.enabled = true;
            log.AppendLine("done frames=" + written);
            Finish(flag, dir, log, written);
        }

        void Finish(string flag, string dir, StringBuilder log, int written)
        {
            try
            {
                File.WriteAllText(Path.Combine(dir, "frames.log"), log.ToString());
                File.WriteAllText(Path.Combine(dir, "done.txt"), "frames=" + written + " at " + System.DateTime.Now.ToString("HH:mm:ss"));
                if (File.Exists(flag)) File.Delete(flag);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[Capture] finish error: " + e.Message);
            }
#if UNITY_EDITOR
            if (autoExitPlay) EditorApplication.isPlaying = false;
#endif
        }
    }

    /// <summary>
    /// 自动引导：不需要在场景里挂任何对象，也不需要编辑器脚本。
    /// 只要 _tools/capture.flag 存在，进入 Play 就会自动开始录制。
    /// 这样即使 Unity MCP 在 Play 模式下断连，也能拿到运行时画面。
    /// </summary>
    public static class RuntimeCaptureBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
            string flag = Path.Combine(root, "_tools", "capture.flag");
            if (!File.Exists(flag)) return;
            // 只按"运行时自动创建的对象"去重。
            // 不能按 FindObjectOfType<RuntimeCapture>() 去重：项目可能关闭了
            // Enter Play Mode 的 Scene Reload，编辑器里挂的对象不会重新触发 Start()，
            // 那样会导致 Bootstrap 直接 return、两边都不录。
            if (GameObject.Find("__RuntimeCapture_Auto") != null) return;

            var go = new GameObject("__RuntimeCapture_Auto");
            go.AddComponent<RuntimeCapture>();
            Debug.Log("[Capture] Bootstrap started, flag=" + flag);
        }
    }
}
