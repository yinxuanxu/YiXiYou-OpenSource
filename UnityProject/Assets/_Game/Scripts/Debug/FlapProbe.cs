using System.IO;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 扇翅验证：每 0.25 秒记录左右翅膀骨骼的世界旋转角，确认是否在周期性变化。
    /// 用法：批处理下自动跑 4 秒后写 summary 并退出。
    /// </summary>
    public class FlapProbe : MonoBehaviour
    {
        public string outDir = "./_concept/flap_probe";
        public float duration = 4f;

        Transform wingL, wingR, head;
        SkinnedMeshRenderer smr;
        float t, sampleTimer;
        int shotIndex;
        readonly float[] shotTimes = { 0.30f, 0.55f, 0.80f, 1.05f };
        readonly System.Text.StringBuilder sb = new System.Text.StringBuilder();
        bool done;

        void Start()
        {
            Directory.CreateDirectory(outDir);
            sb.AppendLine("t,wingL_localZ,wingR_localZ,head_localX,boundsW,boundsH");

            // 找任意一只带 BirdFlap 的敌人
            var flap = FindObjectOfType<BirdFlap>();
            if (flap == null) { Debug.LogError("[FlapProbe] 没有找到 BirdFlap"); Finish(); return; }

            foreach (var tr in flap.GetComponentsInChildren<Transform>())
            {
                string n = tr.name.ToLower().Replace(" ", "");
                if (wingL == null && n.Contains("wingl")) wingL = tr;
                else if (wingR == null && n.Contains("wingr")) wingR = tr;
                else if (head == null && n.Contains("head") && !n.Contains("end")) head = tr;
            }
            Debug.Log($"[FlapProbe] 找到骨骼 wingL={wingL != null} wingR={wingR != null} head={head != null}");
            smr = flap.GetComponentInChildren<SkinnedMeshRenderer>();

            // 把相机对准这只敌人，方便截图对比扇翅
            var enemy = flap.GetComponent<TravelEnemyAI>();
            var cam = Camera.main;
            if (cam != null && enemy != null)
            {
                var tp = cam.GetComponent<ThirdPersonCamera>();
                if (tp != null) tp.enabled = false;
                Vector3 look = enemy.transform.position + Vector3.up * 0.7f * enemy.transform.localScale.x;
                cam.transform.position = look + enemy.transform.forward * 3.2f + Vector3.up * 0.6f;
                cam.transform.LookAt(look);
            }
            shotIndex = 0;
        }

        void Update()
        {
            if (done) return;
            t += Time.deltaTime;
            sampleTimer += Time.deltaTime;
            if (sampleTimer >= 0.25f)
            {
                sampleTimer = 0f;
                float l = wingL != null ? Normalize(wingL.localEulerAngles.z) : 0f;
                float r = wingR != null ? Normalize(wingR.localEulerAngles.z) : 0f;
                float h = head != null ? Normalize(head.localEulerAngles.x) : 0f;
                float bw = smr != null ? smr.bounds.size.x : 0f;
                float bh = smr != null ? smr.bounds.size.y : 0f;
                sb.AppendLine($"{t:F2},{l:F1},{r:F1},{h:F1},{bw:F3},{bh:F3}");
            }
            if (t >= shotTimes[Mathf.Min(shotIndex, shotTimes.Length - 1)])
            {
                string path = Path.Combine(outDir, $"flap_{shotIndex:00}.png");
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("[FlapProbe] 截图 " + path);
                if (shotIndex < shotTimes.Length - 1) shotIndex++;
            }
            if (t >= duration) Finish();
        }

        static float Normalize(float a) { return a > 180f ? a - 360f : a; }

        void Finish()
        {
            done = true;
            try { File.WriteAllText(Path.Combine(outDir, "flap.csv"), sb.ToString()); }
            catch (System.Exception e) { Debug.LogWarning(e.Message); }
            Debug.Log("[FlapProbe] 采样完成\n" + sb.ToString());
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#endif
        }
    }
}
