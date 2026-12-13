using UnityEngine;
using System.Collections.Generic;
using System.IO;

namespace Zaomeng
{
    /// <summary>
    /// 运行时验证器：作为场景物体挂到 Player 上，在 Play Mode 每帧驱动 Motor3D 沿天阶向上跑，
    /// 记录遥测、离屏/游戏视图截图，到顶或超时后写出报告并退出 Unity。
    /// 这样能真正走 Unity 物理（CharacterController 与碰撞体），验证 13° 坡度与浅台阶可通行性。
    /// </summary>
    public class TravelValidatorRunner : MonoBehaviour
    {
        public float moveSpeed = 8f;
        public float jumpSpeed = 13f;
        public float runSeconds = 45f;
        public float stopZ = 124f;
        public string outDir = "./_concept/run_shots";
        [Tooltip("true: 验证器手动摆相机；false: 交给场景里的 CameraFollow（更接近真实游玩）")]
        public bool driveCamera = true;
        [Tooltip("是否每 4 秒自动跳一次（关掉可观察纯跑动姿态）")]
        public bool autoJump = true;
        [Tooltip("在第几秒暂停（<0 不暂停），用于验证 Idle 状态")]
        public float pauseAt = -1f;
        public float pauseDuration = 3f;
        [Tooltip("暂停检查时相机与角色的距离（近距离可拍头部特写）")]
        public float pauseCamDistance = 4.2f;
        [Tooltip("暂停检查时相机高度")]
        public float pauseCamHeight = 1.6f;
        [Tooltip("暂停检查时注视点高度")]
        public float pauseCamLookY = 1.0f;
        [Tooltip("全程贴脸跟拍（跑动中也保持近距离，用于检查头部/下巴变形）")]
        public bool closeupFollow = false;
        public float closeupDistance = 2.0f;
        public float closeupHeight = 1.45f;
        public float closeupLookY = 1.4f;
        [Tooltip("在第几秒向右侧横移（<0 不测），用于验证 A/D 横移与护栏")]
        public float strafeAt = -1f;
        public float strafeDuration = 2f;
        public float strafeSpeed = 3f;

        Motor3D motor;
        Camera cam;
        CameraFollow camFollow;
        ThirdPersonCamera tpCam;

        RenderTexture rt;
        Texture2D shotTex;
        const int SW = 1280, SH = 720;

        List<string> rows = new List<string>();
        float startZ, startY, prevZ, t;
        int stuck, grounded, samples, shotIdx;
        float maxSpeed;
        float sampleTimer, shotTimer;
        float animLogTimer;
        int lastJumpSec;
        bool done;

        void Start()
        {
            Directory.CreateDirectory(outDir);
            motor = GetComponent<Motor3D>();
            var camObj = GameObject.Find("MainCamera");
            cam = camObj != null ? camObj.GetComponent<Camera>() : null;
            camFollow = camObj != null ? camObj.GetComponent<CameraFollow>() : null;
            tpCam = camObj != null ? camObj.GetComponent<ThirdPersonCamera>() : null;
            if (motor != null) motor.lockZ = false;

            rt = new RenderTexture(SW, SH, 24);
            shotTex = new Texture2D(SW, SH, TextureFormat.RGB24, false);

            var p = transform.position;
            startZ = p.z; startY = p.y; prevZ = startZ;
            rows.Add("t,posX,posY,posZ,speedZ,grounded");
            Debug.Log($"[Validate] start Z={startZ:F1} Y={startY:F1}");
        }

        void Update()
        {
            if (done || motor == null) return;
            float dt = Time.deltaTime;
            t += dt;

            bool paused = pauseAt > 0f && t >= pauseAt && t < pauseAt + pauseDuration;
            bool strafing = strafeAt > 0f && t >= strafeAt && t < strafeAt + strafeDuration;
            float px = strafing ? strafeSpeed : 0f;
            motor.SetPlanar(paused ? Vector3.zero : new Vector3(px, 0f, moveSpeed));

            int sec = Mathf.FloorToInt(t);
            if (autoJump && sec != lastJumpSec && sec > 0 && sec % 4 == 0)
            {
                motor.Jump(jumpSpeed);
                lastJumpSec = sec;
            }

            motor.Tick(dt);

            // 停车期间把相机切到正面，便于检查手臂/衣服有没有粘连
            if (camFollow != null) camFollow.enabled = !paused;
            if (tpCam != null) tpCam.enabled = !paused;
            if (closeupFollow && cam != null)
            {
                cam.transform.position = transform.position + new Vector3(0f, closeupHeight, closeupDistance);
                cam.transform.LookAt(transform.position + new Vector3(0f, closeupLookY, 0f));
            }
            else if (paused && cam != null)
            {
                cam.transform.position = transform.position + new Vector3(0f, pauseCamHeight, pauseCamDistance);
                cam.transform.LookAt(transform.position + new Vector3(0f, pauseCamLookY, 0f));
            }

            if (driveCamera && cam != null)
            {
                cam.transform.position = transform.position + new Vector3(0f, 3f, -6.5f);
                cam.transform.LookAt(transform.position + new Vector3(0f, 1f, 0f));
            }

            sampleTimer += dt;
            if (sampleTimer >= 0.25f)
            {
                sampleTimer -= 0.25f;
                var pos = transform.position;
                rows.Add($"{t:F2},{pos.x:F2},{pos.y:F2},{pos.z:F2},{motor.Planar.z:F2},{motor.IsGrounded}");
                samples++;
                if (motor.IsGrounded) grounded++;
                float dz = pos.z - prevZ;
                if (Mathf.Abs(dz) < 0.02f) stuck++;
                prevZ = pos.z;
                maxSpeed = Mathf.Max(maxSpeed, Mathf.Abs(motor.Planar.z));
            }

            // 动画推进诊断
            animLogTimer += dt;
            if (animLogTimer >= 2f)
            {
                animLogTimer = 0f;
                var an = GetComponentInChildren<Animator>();
                if (an != null && an.runtimeAnimatorController != null)
                    Debug.Log($"[Anim] norm={an.GetCurrentAnimatorStateInfo(0).normalizedTime:F2} speed={an.speed}");
            }

            shotTimer += dt;
            if (shotTimer >= 1.5f)
            {
                shotTimer -= 1.5f;
                shotIdx++;
                try
                {
                    if (cam != null && rt != null)
                    {
                        cam.targetTexture = rt;
                        cam.Render();
                        RenderTexture.active = rt;
                        shotTex.ReadPixels(new Rect(0, 0, SW, SH), 0, 0);
                        shotTex.Apply();
                        byte[] png = shotTex.EncodeToPNG();
                        File.WriteAllBytes(Path.Combine(outDir, $"shot_{shotIdx:D3}.png"), png);
                        RenderTexture.active = null;
                        cam.targetTexture = null;
                    }
                }
                catch (System.Exception e) { Debug.LogWarning("[Validate] 截图失败: " + e.Message); }
            }

            if (transform.position.z >= stopZ || t >= runSeconds) Finish();
        }

        void Finish()
        {
            if (done) return;
            done = true;

            File.WriteAllLines(Path.Combine(outDir, "telemetry.csv"), rows);
            float endZ = transform.position.z;
            float endY = transform.position.y;
            float climbed = endZ - startZ;
            float expectedY = climbed * Mathf.Tan(13f * Mathf.Deg2Rad);
            float groundedRatio = samples > 0 ? (float)grounded / samples : 0f;
            string summary =
                $"REACHED_Z={endZ:F1} CLIMBED={climbed:F1} END_Y={endY:F1} " +
                $"EXPECTED_Y={expectedY:F1} GROUNDED_RATIO={groundedRatio:F2} " +
                $"STUCK_SAMPLES={stuck} MAX_SPEED={maxSpeed:F1} SAMPLES={samples}";
            File.WriteAllText(Path.Combine(outDir, "summary.txt"), summary);
            Debug.Log("[Validate] " + summary);

            if (shotTex != null) Object.DestroyImmediate(shotTex);
            if (rt != null) Object.DestroyImmediate(rt);

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            UnityEditor.EditorApplication.Exit(0);
#endif
        }
    }
}
