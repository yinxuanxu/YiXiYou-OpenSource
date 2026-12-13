using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 悟空棍法的身体动作：用 IK 直接驱动右手位置（不跟 Animator 打架），
    /// 同时给上身一个腰转（以腰带棍），让"人"跟着棍子一起动。
    /// 参考武术棍法：劈棍（上举下劈）、扫棍（平抡）、戳棍（直线前刺）。
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class WukongIK : MonoBehaviour
    {
        public Transform pivot;              // 朝向用的视觉根节点（可为空）

        [Header("运行时状态（由 TravelCombat 写入）")]
        public float weight;                 // 0 = 交给动画，1 = 完全 IK
        public Vector3 handLocal;            // 右手目标位置（角色本地空间）
        public float bodyYaw;                // 腰转角度（度）
        public float bodyLean;               // 前倾角度（度）

        Animator anim;
        Transform body;

        void Awake()
        {
            anim = GetComponent<Animator>();
            // 只使用显式指定的 body，避免和方向控制器抢同一个 transform
            body = pivot;
        }

        /// <summary>IK 回调在动画求值之后执行，所以能真正覆盖手臂姿态。</summary>
        bool logged;
        void OnAnimatorIK(int layerIndex)
        {
            if (!logged)
            {
                logged = true;
                Debug.Log($"[IK] OnAnimatorIK 被调用 layer={layerIndex} avatarHumanoid={anim != null && anim.avatar != null && anim.avatar.isHuman} weight={weight:F2}");
            }
            if (anim == null) return;

            float w = Mathf.Clamp01(weight);
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, w);
            anim.SetIKRotationWeight(AvatarIKGoal.RightHand, w * 0.65f);
            anim.SetIKHintPositionWeight(AvatarIKHint.RightElbow, w * 0.7f);

            if (w <= 0.001f) return;

            Vector3 world = transform.position + transform.rotation * handLocal;
            anim.SetIKPosition(AvatarIKGoal.RightHand, world);

            // 手部朝向：大致朝身体外侧，握棍时棍子才不会横穿身体
            Vector3 lookDir = (world - (transform.position + Vector3.up * 1.2f)).normalized;
            anim.SetIKRotation(AvatarIKGoal.RightHand, Quaternion.LookRotation(lookDir, Vector3.up));

            // 肘部提示点：向外下方，避免手肘翻折
            Vector3 hint = transform.position + transform.rotation * (handLocal + new Vector3(0.55f, -0.35f, -0.1f));
            anim.SetIKHintPosition(AvatarIKHint.RightElbow, hint);
        }

        /// <summary>腰转/前倾作用在视觉根节点上（不与 Animator 抢骨骼）。</summary>
        public void ApplyBody(float dt)
        {
            if (body == null) return;
            var target = Quaternion.Euler(bodyLean, bodyYaw, 0f);
            body.localRotation = Quaternion.Slerp(body.localRotation, target, 1f - Mathf.Exp(-14f * dt));
        }
    }
}
