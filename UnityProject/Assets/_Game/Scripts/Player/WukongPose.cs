using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 悟空棍法的身体动作（不依赖 Humanoid IK）。
    /// 原理：攻击开始时冻结 Animator（否则骨骼会被动画每帧覆写），
    /// 然后直接旋转 髋/脊/右臂/右前臂/左臂 做出劈、扫、戳等棍法。
    /// 每根骨骼该绕哪个轴转，由启动时自动校准得出（不同模型轴向不同）。
    /// </summary>
    [DefaultExecutionOrder(10)]
    public class WukongPose : MonoBehaviour
    {
        Animator anim;
        TravelCombat combat;
        Transform hips, spine, chest, armR, foreR, armL, handR;
        Transform legL, legR, shinL, shinR;

        Quaternion baseHips, baseSpine, baseChest, baseArmR, baseForeR, baseArmL;

        // 校准得到的"局部轴"
        Vector3 spineYawAxis = Vector3.up, hipYawAxis = Vector3.up;
        Vector3 armPitchAxis = Vector3.right, armYawAxis = Vector3.up;
        Vector3 forePitchAxis = Vector3.right;

        public bool Active { get; private set; }
        int action;
        float phase;
        bool calibrated;

        void Awake()
        {
            anim = GetComponent<Animator>();
            combat = GetComponentInParent<TravelCombat>();
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLower().Replace(" ", "").Replace("mixamorig:", "");
                if (hips == null && n == "hips") hips = t;
                else if (spine == null && n == "spine") spine = t;
                else if (chest == null && (n == "spine1" || n == "chest")) chest = t;
                else if (armR == null && n == "rightarm") armR = t;
                else if (foreR == null && n == "rightforearm") foreR = t;
                else if (armL == null && n == "leftarm") armL = t;
                else if (handR == null && n == "righthand") handR = t;
                else if (legL == null && (n == "leftupleg" || n == "leftthigh")) legL = t;
                else if (legR == null && (n == "rightupleg" || n == "rightthigh")) legR = t;
                else if (shinL == null && (n == "leftleg" || n == "leftshin")) shinL = t;
                else if (shinR == null && (n == "rightleg" || n == "rightshin")) shinR = t;
            }
        }

        void Start()
        {
            if (!calibrated) StartCoroutine(CalibrateRoutine());
        }

        // 世界空间旋转轴（以角色自身朝向为基准，直观可控）
        // 注意：模型根节点可能带 FBX 导入旋转，必须用"角色根节点"的朝向
        Transform basisRoot;
        Transform Basis
        {
            get
            {
                if (basisRoot != null) return basisRoot;
                var tc = GetComponentInParent<TravelController>();
                basisRoot = tc != null ? tc.transform : (transform.parent != null ? transform.parent : transform);
                return basisRoot;
            }
        }
        Vector3 AxisFwd { get { Vector3 f = Basis.forward; f.y = 0f; return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward; } }
        Vector3 AxisUp { get { return Vector3.up; } }
        Vector3 AxisRight { get { Vector3 r = Basis.right; r.y = 0f; return r.sqrMagnitude > 1e-4f ? r.normalized : Vector3.right; } }

        Quaternion baseHipsW, baseSpineW, baseChestW, baseArmRW, baseForeRW, baseArmLW;
        float raiseSign = 1f, sweepSign = 1f;
        Quaternion baseLegLW, baseLegRW, baseShinLW, baseShinRW;
        Vector3 baseHipsPos;

        System.Collections.IEnumerator CalibrateRoutine()
        {
            // 等两帧让待机姿态生效，再记录基准世界朝向
            yield return null;
            yield return null;
            calibrated = true;
            string chain = armR != null ? armR.name : "null";
            var t = armR;
            var sb = new System.Text.StringBuilder();
            while (t != null && sb.Length < 200) { sb.Append(t.name).Append(" < "); t = t.parent; }
            Debug.Log($"[Pose] 就绪 手臂={chain} handIsChild={(armR != null && handR != null && handR.IsChildOf(armR))}\n祖先链: {sb}");
        }

        /// <summary>缓动：让动作有加速-减速，而不是匀速。</summary>
        static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        /// <summary>分段取值+缓动：把线性 Lerp 换成"起步慢—中段快—收尾慢"。</summary>
        static float Seg(float from, float to, float k)
        {
            return Mathf.Lerp(from, to, Ease(k));
        }

        public void Begin(int actionId)
        {
            if (!calibrated) return;
            Active = true;
            action = actionId;
            phase = 0f;

            // 记录当前（待机）世界朝向作为基准，再冻结动画
            if (hips != null) baseHipsW = hips.rotation;
            if (spine != null) baseSpineW = spine.rotation;
            if (chest != null) baseChestW = chest.rotation;
            if (armR != null) baseArmRW = armR.rotation;
            if (foreR != null) baseForeRW = foreR.rotation;
            if (armL != null) baseArmLW = armL.rotation;
            if (legL != null) baseLegLW = legL.rotation;
            if (legR != null) baseLegRW = legR.rotation;
            if (shinL != null) baseShinLW = shinL.rotation;
            if (shinR != null) baseShinRW = shinR.rotation;
            if (hips != null) baseHipsPos = transform.InverseTransformPoint(hips.position);

            if (anim != null) anim.enabled = false;

            // 自检：绕前向轴转一下，看手是不是抬高了；不是就把方向反过来
            if (armR != null && handR != null)
            {
                Vector3 p0 = handR.position;
                armR.rotation = Quaternion.AngleAxis(25f, AxisFwd) * baseArmRW;
                Physics.SyncTransforms();
                raiseSign = (handR.position.y - p0.y) >= 0f ? 1f : -1f;

                Vector3 p1 = handR.position;
                armR.rotation = Quaternion.AngleAxis(25f, AxisUp) * baseArmRW;
                Physics.SyncTransforms();
                sweepSign = (Vector3.Dot(handR.position - p1, AxisRight)) >= 0f ? 1f : -1f;

                armR.rotation = baseArmRW;
                Physics.SyncTransforms();
            }
        }

        public void SetActionPhase(int actionId, float p)
        {
            action = actionId;
            phase = Mathf.Clamp01(p);
        }

        public void End()
        {
            Active = false;
            if (hips != null) hips.rotation = baseHipsW;
            if (spine != null) spine.rotation = baseSpineW;
            if (chest != null) chest.rotation = baseChestW;
            if (armR != null) armR.rotation = baseArmRW;
            if (foreR != null) foreR.rotation = baseForeRW;
            if (armL != null) armL.rotation = baseArmLW;
            if (legL != null) legL.rotation = baseLegLW;
            if (legR != null) legR.rotation = baseLegRW;
            if (shinL != null) shinL.rotation = baseShinLW;
            if (shinR != null) shinR.rotation = baseShinRW;
            if (hips != null) hips.position = transform.TransformPoint(baseHipsPos);
            if (anim != null) anim.enabled = true;
        }

        float Attack(float windup, float impact, float recover = 0f)
        {
            return TravelCombat.SampleAttack(phase, action, 0f, windup, impact, recover);
        }

        void LateUpdate()
        {
            if (!Active) return;
            float p = phase;
            float spineYaw = 0f, spinePitch = 0f, hipYaw = 0f;
            float armPitch = 0f, armYaw = 0f, forePitch = 0f, armLPitch = 0f;

            switch (action)
            {
                case 1: // 踏步横扫
                    hipYaw = Attack(-24f, 34f, 13f);
                    spineYaw = Attack(-18f, 28f, 9f);
                    spinePitch = Attack(-4f, 8f);
                    armYaw = Attack(-48f, 72f, 24f);
                    armPitch = Attack(42f, 64f, 28f);
                    forePitch = Attack(20f, -10f);
                    armLPitch = Attack(12f, 32f);
                    break;
                case 2: // 反手上挑
                    hipYaw = Attack(28f, -27f, -12f);
                    spineYaw = Attack(19f, -22f, -8f);
                    spinePitch = Attack(12f, -10f);
                    armYaw = Attack(45f, -49f, -14f);
                    armPitch = Attack(-24f, 113f, 48f);
                    forePitch = Attack(22f, -15f);
                    armLPitch = Attack(-12f, 40f);
                    break;
                case 3: // 回身低扫
                    hipYaw = Attack(-48f, 64f, 22f);
                    spineYaw = Attack(-35f, 52f, 17f);
                    spinePitch = Attack(10f, 17f);
                    armYaw = Attack(-70f, 108f, 30f);
                    armPitch = Attack(36f, 53f, 23f);
                    forePitch = Attack(30f, -18f);
                    armLPitch = Attack(20f, 43f);
                    break;
                case TravelCombat.FinisherAction: // 双脚站稳，举棍重砸
                    hipYaw = Attack(-15f, 8f);
                    spineYaw = Attack(-14f, 7f);
                    spinePitch = Attack(-14f, 32f, 8f);
                    armYaw = Attack(-15f, 7f);
                    armPitch = Attack(148f, -58f, 16f);
                    forePitch = Attack(35f, -16f);
                    armLPitch = Attack(68f, -24f);
                    break;

                case 4: // 烈焰闪：前刺
                    armPitch = 55f * Mathf.Sin(p * Mathf.PI); // 前刺
                    spinePitch = 16f * Mathf.Sin(p * Mathf.PI);
                    hipYaw = 8f * Mathf.Sin(p * Mathf.PI);
                    break;

                case 5: // 火眼金睛：横举蓄力
                    armPitch = -45f * Mathf.Clamp01(p * 2f);
                    armYaw = 30f * Mathf.Clamp01(p * 2f);
                    spinePitch = -6f;
                    break;

                case 6: // 烈焰风暴：绕身横扫
                    hipYaw = p * 360f % 360f;
                    spineYaw = hipYaw * 0.4f;
                    armPitch = -70f;
                    break;

                case 7: // 七十二斩：连续小劈
                    armPitch = Seg(-70f, 45f, Mathf.PingPong(p * 4f, 1f));
                    spineYaw = Mathf.Sin(p * Mathf.PI * 4f) * 12f;
                    hipYaw = Mathf.Sin(p * Mathf.PI * 4f) * 16f;
                    break;

                case 8: // 火魔斩：举棍下劈
                    armPitch = Seg(-90f, 60f, Mathf.Clamp01(p * 1.5f));
                    spinePitch = Seg(-10f, 22f, Mathf.Clamp01(p * 1.5f));
                    break;

                default: // 筋斗云
                    armPitch = -30f;
                    spinePitch = 10f;
                    break;
            }

            Vector3 fwd = AxisFwd, up = AxisUp, right = AxisRight;
            if (combat != null && TravelCombat.IsNormalAttack(action))
            {
                fwd = combat.AttackFacing;
                right = Vector3.Cross(up, fwd);
            }

            // ---- 重心与步型（僵硬感的主要来源：腿不动、重心不移）----
            float lunge = 0f, crouch = 0f, stance = 0f;
            switch (action)
            {
                case 1:
                    lunge = Attack(-0.03f, 0.12f);
                    crouch = Attack(0f, -0.04f);
                    stance = Attack(6f, 16f);
                    break;
                case 2:
                    lunge = Attack(-0.06f, 0.15f);
                    crouch = Attack(-0.08f, 0.03f);
                    stance = Attack(-8f, 16f);
                    break;
                case 3:
                    lunge = Attack(-0.08f, 0.09f);
                    crouch = Attack(-0.05f, -0.11f);
                    stance = Attack(11f, -20f);
                    break;
                case TravelCombat.FinisherAction:
                    lunge = Attack(-0.07f, 0.15f);
                    crouch = Attack(0.06f, -0.16f, -0.03f);
                    stance = Attack(12f, 24f);
                    break;
                case 4: // 烈焰闪：前冲压低
                    lunge = 0.18f * Mathf.Sin(p * Mathf.PI);
                    crouch = -0.10f * Mathf.Sin(p * Mathf.PI);
                    stance = 22f * Mathf.Sin(p * Mathf.PI);
                    break;
                case 7: // 七十二斩：小碎步前压
                    lunge = 0.10f * Mathf.Sin(p * Mathf.PI * 4f);
                    crouch = -0.06f;
                    stance = 18f;
                    break;
                case 8: // 火魔斩：跃起 → 落地深蹲
                    lunge = 0.12f * Mathf.Sin(p * Mathf.PI);
                    crouch = (p < 0.5f) ? Seg(0f, 0.08f, p * 2f) : Seg(0.08f, -0.18f, (p - 0.5f) * 2f);
                    stance = 16f;
                    break;
                default:
                    lunge = 0.05f * Mathf.Sin(p * Mathf.PI);
                    crouch = -0.04f * Mathf.Sin(p * Mathf.PI);
                    stance = 10f;
                    break;
            }

            if (hips != null)
            {
                hips.position = transform.TransformPoint(baseHipsPos) + fwd * lunge + up * crouch;
                hips.rotation = Quaternion.AngleAxis(hipYaw, up) * baseHipsW;
            }

            // 步型：前腿迈出、后腿蹬地（弓步）
            if (legL != null) legL.rotation = Quaternion.AngleAxis(-stance, right) * baseLegLW;
            if (legR != null) legR.rotation = Quaternion.AngleAxis(stance * 0.45f, right) * baseLegRW;
            if (shinL != null) shinL.rotation = Quaternion.AngleAxis(stance * 0.5f, right) * baseShinLW;
            if (shinR != null) shinR.rotation = Quaternion.AngleAxis(-stance * 0.25f, right) * baseShinRW;

            // 髋/腰：绕世界竖直轴转体，绕世界右轴前倾（"以腰带棍"）
            if (spine != null)
                spine.rotation = Quaternion.AngleAxis(spineYaw, up) * Quaternion.AngleAxis(spinePitch, right) * baseSpineW;
            if (chest != null)
                chest.rotation = Quaternion.AngleAxis(spineYaw * 0.55f, up) * Quaternion.AngleAxis(spinePitch * 0.5f, right) * baseChestW;

            // 右臂：绕世界前向轴 = 抬手/劈下；绕竖直轴 = 横扫；绕右向轴 = 前推
            if (armR != null)
                armR.rotation = Quaternion.AngleAxis(armYaw * sweepSign, up)
                              * Quaternion.AngleAxis(armPitch * raiseSign, fwd)
                              * Quaternion.AngleAxis(forePitch, right)
                              * baseArmRW;

            // 前臂跟随（肘部微微弯曲）
            if (foreR != null)
                foreR.rotation = Quaternion.AngleAxis(forePitch * 0.6f, right) * baseForeRW;

            // 左手辅助
            if (armL != null)
                armL.rotation = Quaternion.AngleAxis(armLPitch * 0.6f * raiseSign, fwd) * baseArmLW;
        }
    }
}
