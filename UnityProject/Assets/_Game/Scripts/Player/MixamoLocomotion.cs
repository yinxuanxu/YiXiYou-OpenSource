using UnityEngine;
using Zaomeng.Systems.Flight;

namespace Zaomeng
{
    /// <summary>
    /// 把角色移动速度接到 Mixamo 动画上，并自动校正模型正面朝向：
    /// ① 用左右腿 + 头/胯骨骼方向测出模型原生正面，写入 TravelController.modelYawOffset；
    /// ② Speed 参数（0..1）驱动 Animator 在 Idle / Run 间切换；
    /// ③ 按 actualSpeed / naturalSpeed 调 animator.speed，让步频跟上移动速度、减少脚滑。
    /// </summary>
    public class MixamoLocomotion : MonoBehaviour
    {
        [Tooltip("角色最高移动速度，用于把速度归一化成 0..1")]
        public float fullSpeed = 6f;
        [Tooltip("动画片段‘自然’对应的移动速度；越大，跑步动画播放越慢")]
        public float naturalSpeed = 3.2f;
        [Tooltip("猴哥化：把上臂往下压的角度（0=完全使用 Mixamo 原始姿态）")]
        public float armDropDeg = 0f;

        Animator anim;
        Motor3D motor;
        TravelController travel;
        Transform armL, armR;
        bool armsSearched;
        float smoothSpeed;
        float airborneTime;
        bool hasCloudRideParam;

        void Start()
        {
            anim = GetComponentInChildren<Animator>();
            motor = GetComponent<Motor3D>();
            travel = GetComponent<TravelController>();

            // 旧场景里序列化的旧默认值统一归到 3.2（真跑的自然速度）
            if (Mathf.Abs(naturalSpeed - 3.6f) < 0.01f || Mathf.Abs(naturalSpeed - 5f) < 0.01f || Mathf.Abs(naturalSpeed - 3f) < 0.01f) naturalSpeed = 3.2f;

            // 旧场景里可能序列化了非 0 的下压角：一律归零，回到 Mixamo 原始姿态（避免拉扯衣服）
            if (armDropDeg > 0.01f) armDropDeg = 0f;

            float off = ComputeYawOffset(transform);
            if (travel != null) travel.modelYawOffset = off;
            if (anim != null)
            {
                anim.transform.localRotation = Quaternion.Euler(0f, off, 0f);
                if (anim.runtimeAnimatorController != null)
                {
                    var ps = anim.parameters;
                    for (int i = 0; i < ps.Length; i++)
                    {
                        if (ps[i].name == "CloudRide" && ps[i].type == AnimatorControllerParameterType.Bool)
                        {
                            hasCloudRideParam = true;
                            break;
                        }
                    }
                }
            }
            Debug.Log($"[MixamoLocomotion] modelYawOffset={off:F1}° naturalSpeed={naturalSpeed} hasCloudRide={hasCloudRideParam}");
        }

        void Update()
        {
            if (anim == null || motor == null) return;
            if (anim.runtimeAnimatorController == null) return;

            float dt = Time.deltaTime;

            // 筋斗云踩云姿态防僵硬：飞行巡航/悬停/疾驰时解除 InAir 悬空坠落锁死，仅落云震地恢复下坠感
            var cloud = CloudSomersaultController.Instance;
            if (cloud != null && cloud.IsFlying && cloud.gameObject == gameObject)
            {
                bool slam = cloud.State == CloudFlightState.CloudSlamLanding;
                if (hasCloudRideParam) anim.SetBool("CloudRide", !slam);
                anim.SetFloat("Speed", 0f);
                anim.SetBool("InAir", slam);
                anim.speed = slam ? 1f : 0.85f;
                airborneTime = slam ? airborneTime + dt : 0f;
                smoothSpeed = 0f;
                return;
            }
            if (hasCloudRideParam) anim.SetBool("CloudRide", false);

            // 用平面速度总长（前后 + 左右），否则横移时 Z≈0 会切回 Idle，看起来像站着滑行
            float s = motor.Planar.magnitude;
            smoothSpeed = Mathf.Lerp(smoothSpeed, s, 1f - Mathf.Exp(-12f * dt));

            float s01 = fullSpeed > 0.01f ? Mathf.Clamp01(smoothSpeed / fullSpeed) : 0f;
            anim.SetFloat("Speed", s01);
            airborneTime = motor.IsGrounded ? 0f : airborneTime + dt;
            // Stair edges can release the capsule briefly. A deliberate jump still animates immediately.
            bool inAir = !motor.IsGrounded && (motor.VerticalSpeed > 0f || airborneTime >= 0.12f);
            anim.SetBool("InAir", inAir);

            // 空中用原速播 Jump，落地后按速度让步频对齐。
            // 用 0.72 次幂做非线性：速度翻倍时动画只快约 1.65 倍，疾跑时腿不会"倒腾成残影"，
            // 代价是高速下轻微脚滑——比倍速感好看得多。
            if (inAir) anim.speed = 1f;
            else if (smoothSpeed < 0.15f) anim.speed = 1f;
            else
            {
                float ratio = smoothSpeed / Mathf.Max(0.1f, naturalSpeed);
                anim.speed = Mathf.Clamp(Mathf.Pow(ratio, 0.72f), 0.85f, 2.1f);
            }
        }

        /// <summary>Animator 之后执行：在上臂上叠加一个向下的旋转，弱化“端着”的感觉。</summary>
        void LateUpdate()
        {
            if (!armsSearched)
            {
                armsSearched = true;
                foreach (var t in GetComponentsInChildren<Transform>())
                {
                    string n = t.name.ToLower();
                    if (armL == null && n.EndsWith("leftarm")) armL = t;
                    else if (armR == null && n.EndsWith("rightarm")) armR = t;
                }
                Debug.Log($"[MixamoLocomotion] arms L={(armL != null)} R={(armR != null)}");
            }
            if (armL == null || armR == null || Mathf.Abs(armDropDeg) < 0.01f) return;

            // 必须用"模型自己的右方向"做轴：角色横移/转身后，player.right 已不再等于模型的左右轴，
            // 用错轴会把手臂往身体里拧（看起来手臂和身体连在一起）。
            Vector3 axis = (anim != null ? anim.transform.right : transform.right);
            armL.rotation = Quaternion.AngleAxis(armDropDeg, axis) * armL.rotation;
            armR.rotation = Quaternion.AngleAxis(armDropDeg, axis) * armR.rotation;
        }

        /// <summary>用骨骼几何测出模型原生正面相对 +Z 的偏航角（返回需要补偿的角度）。</summary>
        static float ComputeYawOffset(Transform root)
        {
            Transform hips = null, head = null, legL = null, legR = null;
            foreach (var t in root.GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLower();
                if (hips == null && n.EndsWith("hips")) hips = t;
                else if (head == null && n.EndsWith("head")) head = t;
                else if (legL == null && (n.Contains("leftupleg") || n.Contains("left upper leg"))) legL = t;
                else if (legR == null && (n.Contains("rightupleg") || n.Contains("right upper leg"))) legR = t;
            }

            if (hips == null || head == null || legL == null || legR == null)
            {
                Debug.LogWarning("[MixamoLocomotion] 找不到骨骼，无法测量朝向");
                return 0f;
            }

            Vector3 right = legR.position - legL.position;
            Vector3 up = head.position - hips.position;
            if (right.sqrMagnitude < 1e-8f || up.sqrMagnitude < 1e-8f) return 0f;

            Vector3 fwd = Vector3.Cross(right.normalized, up.normalized).normalized;
            return -Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;
        }
    }
}
