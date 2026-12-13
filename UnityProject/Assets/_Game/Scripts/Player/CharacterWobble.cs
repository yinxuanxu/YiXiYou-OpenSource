using System.Collections;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 程序化角色动画。没有美术资源时，靠位移/倾斜/挤压让胶囊体看起来"活"。
    /// 挂在 VisualPivot 下的 Body 节点上，只改 localPosition / localScale / localRotation。
    /// </summary>
    public class CharacterWobble : MonoBehaviour
    {
        [Header("引用")]
        public Motor3D motor;
        public PlayerController3D controller;

        [Header("待机与奔跑")]
        public float idleBobAmount = 0.035f;
        public float idleBobSpeed = 2.4f;
        public float runBobAmount = 0.07f;
        public float runBobSpeed = 11f;
        public float runTilt = 6f;

        [Header("跳跃与落地")]
        public float airStretch = 0.09f;
        public float landSquash = 0.16f;
        public float squashRecover = 9f;

        [Header("攻击前冲")]
        public float punchDecay = 9f;

        Vector3 basePos;
        Vector3 baseScale;
        float phase;
        float squash;
        float punch;
        bool wasGrounded = true;

        void Awake()
        {
            basePos = transform.localPosition;
            baseScale = transform.localScale;
        }

        /// <summary>攻击/技能时给一个前冲的视觉冲击。</summary>
        public void Punch(float strength)
        {
            punch = Mathf.Max(punch, strength);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float speed = controller != null ? Mathf.Abs(controller.CurrentSpeed) : 0f;
            bool grounded = motor != null ? motor.IsGrounded : true;

            // 落地挤压
            if (grounded && !wasGrounded)
                squash = landSquash;
            wasGrounded = grounded;

            float bob;
            float tilt = 0f;
            float stretch;

            if (!grounded)
            {
                bob = 0f;
                stretch = airStretch * Mathf.Clamp(motor != null ? motor.VerticalSpeed / 15f : 0f, -1f, 1f);
            }
            else if (speed > 0.4f)
            {
                phase += dt * runBobSpeed * Mathf.Clamp(speed / 7.5f, 0.4f, 1.4f);
                bob = Mathf.Abs(Mathf.Sin(phase)) * runBobAmount;
                tilt = Mathf.Sin(phase * 0.5f) * runTilt;
                stretch = 0f;
            }
            else
            {
                phase += dt * idleBobSpeed;
                bob = (Mathf.Sin(phase) * 0.5f + 0.5f) * idleBobAmount;
                tilt = 0f;
                stretch = 0f;
            }

            squash = Mathf.Lerp(squash, 0f, 1f - Mathf.Exp(-squashRecover * dt));
            punch = Mathf.Lerp(punch, 0f, 1f - Mathf.Exp(-punchDecay * dt));

            Vector3 pos = basePos;
            pos.y += bob;
            pos.z += punch * 0.35f;
            transform.localPosition = pos;

            Vector3 scale = baseScale;
            scale.y *= 1f + stretch - squash;
            scale.x *= 1f - stretch * 0.5f + squash * 0.6f;
            scale.z *= 1f - stretch * 0.5f + squash * 0.6f;
            transform.localScale = scale;

            // 奔跑时前倾，攻击时更前倾
            float targetTilt = tilt + punch * 14f;
            transform.localRotation = Quaternion.Euler(targetTilt, 0f, 0f);
        }
    }
}
