using UnityEngine;
using System.Collections.Generic;
using System.Text;

namespace Zaomeng
{
    /// <summary>
    /// 程序化跑步动画（模型无动画片段，绑定姿势为 T-pose）。
    /// 1) Start 时按骨骼实际朝向把整条手臂（上臂+前臂）扳到竖直下垂（姿态校正）；
    /// 2) 之后按速度驱动腿/臂前后摆、膝盖收放、身体前倾。
    /// 通过 RuntimeInitializeOnLoadMethod 自动挂到 "Player"，无需改场景。
    /// </summary>
    public class RunAnimator : MonoBehaviour
    {
        class Bone
        {
            public Transform t;
            public Quaternion baseRot;
            public float phase;      // 0=左, π=右
        }

        Motor3D motor;
        Transform hips;
        Quaternion hipsBaseRot;

        readonly List<Bone> upperLegs = new List<Bone>();
        readonly List<Bone> lowerLegs = new List<Bone>();
        readonly List<Bone> upperArms = new List<Bone>();
        readonly List<Transform> lowerArmBones = new List<Transform>();
        readonly Dictionary<Transform, Transform> armLower = new Dictionary<Transform, Transform>();

        float phase;
        float smoothSpeed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var player = GameObject.Find("Player");
            if (player == null) return;
            if (player.GetComponent<RunAnimator>() != null) return;
            player.AddComponent<RunAnimator>();
        }

        void Start()
        {
            // 如果模型自带 Animator（例如 Mixamo 动画），程序化动画自动让位
            var anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.runtimeAnimatorController != null)
            {
                Debug.Log("[RunAnimator] 检测到 Animator，程序化动画停用");
                enabled = false;
                return;
            }

            motor = GetComponent<Motor3D>();

            var all = GetComponentsInChildren<Transform>(true);
            var diag = new StringBuilder();

            foreach (var t in all)
            {
                string n = t.name.ToLower();

                if (n.Contains("upperleg")) upperLegs.Add(Make(t, SidePhase(n, t)));
                else if (n.Contains("lowerleg")) lowerLegs.Add(Make(t, SidePhase(n, t)));
                else if (n.Contains("upperarm")) upperArms.Add(Make(t, SidePhase(n, t)));
                else if (n.Contains("lowerarm")) lowerArmBones.Add(t);
                else if (n.Contains("hips")) { hips = t; hipsBaseRot = t.localRotation; }
                else if (n.Contains("leg") || n.Contains("arm") || n.Contains("hip") || n.Contains("bone"))
                {
                    if (diag.Length < 400) diag.Append(n).Append("  ");
                }
            }

            PairArms();
            ApplyStanceCorrection();

            Debug.Log($"[RunAnimator] searched={all.Length} upperLegs={upperLegs.Count} " +
                      $"lowerLegs={lowerLegs.Count} upperArms={upperArms.Count} " +
                      $"lowerArms={lowerArmBones.Count} paired={armLower.Count} hips={(hips != null)} " +
                      $"other=[{diag}]");
        }

        Bone Make(Transform t, float ph)
        {
            return new Bone { t = t, baseRot = t.localRotation, phase = ph };
        }

        float SidePhase(string n, Transform t)
        {
            if (n.Contains("left") || n.Contains(".l") || n.Contains("_l")) return 0f;
            if (n.Contains("right") || n.Contains(".r") || n.Contains("_r")) return Mathf.PI;
            float x = transform.InverseTransformPoint(t.position).x;
            return x >= 0f ? 0f : Mathf.PI;
        }

        /// <summary>把上臂和前臂按左右配对（名字优先，其次就近）。</summary>
        void PairArms()
        {
            foreach (var ua in upperArms)
            {
                string un = ua.t.name.ToLower();
                bool uLeft = un.Contains("left") || un.Contains(".l") || un.Contains("_l");

                Transform best = null;
                float bestScore = float.MaxValue;
                foreach (var lo in lowerArmBones)
                {
                    string ln = lo.name.ToLower();
                    bool lLeft = ln.Contains("left") || ln.Contains(".l") || ln.Contains("_l");
                    bool nameSideKnown = un.Contains("left") || un.Contains("right") || un.Contains(".l") || un.Contains(".r");
                    bool nameMatch = nameSideKnown && (lLeft == uLeft);
                    float d = Vector3.Distance(ua.t.position, lo.position);
                    float score = (nameMatch ? 0f : 100f) + d;
                    if (score < bestScore) { bestScore = score; best = lo; }
                }
                if (best != null) armLower[ua.t] = best;
            }
        }

        /// <summary>按实际骨骼方向，把整条手臂扳到竖直向下（保持肘部原有弯折形状）。</summary>
        void ApplyStanceCorrection()
        {
            foreach (var ua in upperArms)
            {
                if (!armLower.TryGetValue(ua.t, out var lo) || lo == null) continue;

                Vector3 dir = lo.position - ua.t.position;
                if (dir.sqrMagnitude < 1e-6f) continue;

                Quaternion uaWorld = ua.t.rotation;
                Quaternion loWorld = lo.rotation;

                Quaternion delta = Quaternion.FromToRotation(dir.normalized, Vector3.down);
                ua.t.rotation = delta * uaWorld;
                lo.rotation = delta * loWorld;     // 同一世界旋转，整条手臂刚性转下去

                ua.baseRot = ua.t.localRotation;   // 记录校正后的局部旋转作为动画基准
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            float speed = motor != null ? Mathf.Abs(motor.Planar.z) : 0f;
            smoothSpeed = Mathf.Lerp(smoothSpeed, speed, 1f - Mathf.Exp(-8f * dt));
            float s01 = Mathf.Clamp01(smoothSpeed / 8f);

            phase += dt * Mathf.Lerp(5f, 10f, s01);
            if (phase > 1000f) phase -= 1000f;

            float legAmp = 24f * s01;
            float kneeAmp = 38f * s01;
            float armAmp = 16f * s01;
            Vector3 rightW = transform.right;

            for (int i = 0; i < upperLegs.Count; i++)
            {
                var b = upperLegs[i];
                Apply(b, Mathf.Sin(phase + b.phase) * legAmp, rightW);
            }
            for (int i = 0; i < lowerLegs.Count; i++)
            {
                var b = lowerLegs[i];
                // 腿向前摆时收膝（脚抬起的瞬间），腿向后蹬时伸直
                float bend = Mathf.Max(0f, -Mathf.Sin(phase + b.phase + 0.5f)) * kneeAmp;
                Apply(b, bend, rightW);
            }
            for (int i = 0; i < upperArms.Count; i++)
            {
                var b = upperArms[i];
                Apply(b, -Mathf.Sin(phase + b.phase) * armAmp, rightW);   // 与同侧腿反向
            }

            if (hips != null)
            {
                Vector3 axisP = hips.parent != null ? hips.parent.InverseTransformDirection(rightW) : rightW;
                hips.localRotation = Quaternion.AngleAxis(6f * s01, axisP) * hipsBaseRot;  // 仅前倾
            }
        }

        void Apply(Bone b, float swingDeg, Vector3 rightW)
        {
            if (b.t == null || b.t.parent == null) return;
            Vector3 axis = b.t.parent.InverseTransformDirection(rightW);
            b.t.localRotation = Quaternion.AngleAxis(swingDeg, axis) * b.baseRot;
        }
    }
}
