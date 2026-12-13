using System.IO;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 攻击动作截图：架好相机，连打三段，在每段的关键相位各截一张图，
    /// 用来肉眼判断动作是否僵硬（批处理下只能用 RenderTexture 取图）。
    /// </summary>
    public class PoseShot : MonoBehaviour
    {
        public string outDir = "./_concept/pose_shots";
        const int SW = 720, SH = 900;

        TravelCombat combat;
        TravelController travel;
        Camera cam;
        RenderTexture rt;
        Texture2D tex;

        float t;
        int attackStep;
        float stepTimer;
        int shotIdx;
        bool done;

        // 每段的采样相位（0~1），挑最容易看出姿态的几张
        readonly float[] phases = { 0.30f, 0.48f, 0.62f };
        float lastPhase;

        void Start()
        {
            Directory.CreateDirectory(outDir);
            combat = FindObjectOfType<TravelCombat>();
            travel = FindObjectOfType<TravelController>();
            cam = Camera.main;

            if (combat == null || cam == null) { Debug.LogError("[PoseShot] 缺少 combat/camera"); Finish(); return; }

            // 玩家停止移动，相机固定到侧面 3/4 角度，方便看动作
            if (travel != null) travel.enabled = false;
            var tp = cam.GetComponent<ThirdPersonCamera>();
            if (tp != null) tp.enabled = false;

            Vector3 p = combat.transform.position;
            // 正面偏 30° 机位，能看清手臂和棍子
            Vector3 f = combat.transform.forward;
            cam.transform.position = p + f * 3.0f + new Vector3(1.1f, 1.7f, 0f);
            cam.transform.LookAt(p + Vector3.up * 1.0f);

            // 补光，避免夜景看不清动作
            for (int i = 0; i < 2; i++)
            {
                var lgo = new GameObject("PoseLight" + i);
                var lt = lgo.AddComponent<Light>();
                lt.type = LightType.Directional;
                lt.intensity = i == 0 ? 1.6f : 0.8f;
                lgo.transform.rotation = i == 0
                    ? Quaternion.LookRotation(new Vector3(-0.4f, -0.5f, 1f))
                    : Quaternion.LookRotation(new Vector3(0.5f, -0.3f, -1f));
            }

            rt = new RenderTexture(SW, SH, 24);
            tex = new Texture2D(SW, SH, TextureFormat.RGB24, false);
        }

        void Update()
        {
            if (done || combat == null) return;
            t += Time.deltaTime;

            // 每 0.75 秒打一段（小于连招窗口，能接上）
            stepTimer += Time.deltaTime;
            if (attackStep < 3 && stepTimer > 0.75f)
            {
                stepTimer = 0f;
                attackStep++;
                combat.DebugAttack();
                Debug.Log($"[PoseShot] 第 {attackStep} 段");
            }

            // 在攻击进行到指定相位时截图
            if (combat.IsAttacking)
            {
                float p = combat.ActionPhase01;
                for (int i = 0; i < phases.Length; i++)
                {
                    if (lastPhase < phases[i] && p >= phases[i])
                    {
                        Capture($"seg{attackStep}_p{i}");
                    }
                }
                lastPhase = p;
            }
            else
            {
                lastPhase = 0f;
            }

            if (attackStep >= 3 && stepTimer > 0.9f) Finish();
        }

        void Capture(string tag)
        {
            try
            {
                var pose = FindObjectOfType<WukongPose>();
                var hand = GameObject.Find("mixamorig:RightHand");
                Transform arm = null;
                foreach (var tr in combat.GetComponentsInChildren<Transform>())
                    if (tr.name.ToLower().EndsWith("rightarm")) { arm = tr; break; }
                Debug.Log($"[PoseShot] {tag} action={combat.CurrentAction} phase={combat.ActionPhase01:F2} poseActive={(pose != null && pose.Active)} armLocalEuler={(arm != null ? arm.localEulerAngles.ToString() : "-")} handLocal={(hand != null ? combat.transform.InverseTransformPoint(hand.transform.position).ToString() : "-")}");
                if (cam == null || rt == null) return;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, SW, SH), 0, 0);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                string path = Path.Combine(outDir, $"{shotIdx:D2}_{tag}.png");
                File.WriteAllBytes(path, png);
                shotIdx++;
                RenderTexture.active = null;
                cam.targetTexture = null;
                Debug.Log("[PoseShot] 截图 " + path);
            }
            catch (System.Exception e) { Debug.LogWarning("[PoseShot] 截图失败: " + e.Message); }
        }

        void Finish()
        {
            if (done) return;
            done = true;
            Debug.Log($"[PoseShot] 完成，共 {shotIdx} 张，目录 {outDir}");
            if (rt != null) rt.Release();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(0);
#endif
        }
    }
}
