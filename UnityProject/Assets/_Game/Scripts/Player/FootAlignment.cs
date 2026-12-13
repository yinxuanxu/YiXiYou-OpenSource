using UnityEngine;
using System.IO;

namespace Zaomeng
{
    /// <summary>
    /// 脚掌偏航修正（Animator IK 版本）。
    ///
    /// 为什么必须用 OnAnimatorIK：
    ///   Humanoid 重定向会保证"动作在任意骨架上的世界姿态一致"，改骨架 rest 会被重定向抵消（实测无效）；
    ///   IK pass 在动画求值之后、渲染之前介入，SetIKRotation 覆盖脚的世界朝向，重定向管不到。
    ///
    /// 关键：不能用 GetIKRotation 取当前姿态——那返回的是"IK 目标"，默认是 identity，不是动画后的脚朝向。
    /// 这里用【脚踝 -> 脚趾的位置差】算真实脚掌方向，再据此修正偏航，俯仰/翻滚保持不动。
    /// </summary>
    public class FootAlignment : MonoBehaviour
    {
        [Tooltip("修正比例，1 = 完全朝前")]
        [Range(0f, 1f)] public float weight = 1f;

        [Tooltip("额外微调角度，正值向外")]
        [Range(-30f, 30f)] public float extraDeg = 0f;

        [Tooltip("调试：把脚角度写到文件")] public bool debugWrite = false;

        Animator anim;
        Transform body, footL, footR, toeL, toeR;
        int tick;

        void Awake()
        {
            anim = GetComponent<Animator>();
            if (anim == null) anim = GetComponentInParent<Animator>();
            body = transform.root;
            FindBones();
        }

        void FindBones()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLower().Replace(" ", "");
                if (n.EndsWith("leftfoot")) footL = t;
                else if (n.EndsWith("rightfoot")) footR = t;
                else if (n.EndsWith("lefttoebase")) toeL = t;
                else if (n.EndsWith("righttoebase")) toeR = t;
            }
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (anim == null || !anim.isHuman || weight <= 0.001f) return;
            if (body == null) body = transform.root;
            if (footL == null) FindBones();
            if (footL == null || toeL == null) return;

            Vector3 fwd = body.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) return;
            fwd.Normalize();
            float bodyYaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;

            float aL = ApplyGoal(AvatarIKGoal.LeftFoot, footL, toeL, bodyYaw);
            float aR = ApplyGoal(AvatarIKGoal.RightFoot, footR, toeR, bodyYaw);

            if (debugWrite && (++tick % 30) == 0)
            {
                try
                {
                    File.WriteAllText("./_ik_foot_check.txt",
                        "weight=" + weight + "\nLEFT=" + aL.ToString("F1") + "\nRIGHT=" + aR.ToString("F1")
                        + "\nikPassReached=True\n");
                }
                catch { }
            }
        }

        float ApplyGoal(AvatarIKGoal goal, Transform foot, Transform toe, float bodyYaw)
        {
            if (foot == null || toe == null) return -999f;

            // 当前脚掌水平方向（动画求值后的真实姿态）
            Vector3 d = toe.position - foot.position;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-6f) return -999f;
            d.Normalize();
            float toeYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float after = Mathf.DeltaAngle(toeYaw, bodyYaw + extraDeg);

            // IK 目标 = 脚骨当前世界旋转，绕世界 up 转过需要修正的偏航
            Quaternion curBoneRot = foot.rotation;
            Quaternion fixedRot = Quaternion.AngleAxis(after * Mathf.Clamp01(weight), Vector3.up) * curBoneRot;
            anim.SetIKRotationWeight(goal, 1f);
            anim.SetIKRotation(goal, fixedRot);
            return after;
        }
    }
}
