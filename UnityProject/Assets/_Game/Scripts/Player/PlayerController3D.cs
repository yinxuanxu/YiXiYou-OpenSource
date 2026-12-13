using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 2.5D 横版角色控制器：左右跑动、跳跃（土狼时间 + 跳跃缓冲 + 可变高度 + 二段跳）、
    /// 自动转向，Z 轴锁定在出生平面。
    /// 输入走旧版 Input Manager 的 KeyCode，不依赖任何轴配置。
    /// </summary>
    [RequireComponent(typeof(Motor3D))]
    [DisallowMultipleComponent]
    public class PlayerController3D : MonoBehaviour
    {
        [Header("移动")]
        public float moveSpeed = 7.5f;
        public float acceleration = 85f;
        public float airAcceleration = 40f;
        public float deceleration = 110f;

        [Header("跳跃")]
        public float jumpSpeed = 15f;
        public int maxAirJumps = 1;
        public float coyoteTime = 0.1f;
        public float jumpBufferTime = 0.12f;
        [Range(0.1f, 1f)] public float jumpCutMultiplier = 0.45f;

        [Header("转向")]
        public Transform visualPivot;
        public float turnSpeed = 20f;

        [Header("输入")]
        public KeyCode leftKey = KeyCode.A;
        public KeyCode rightKey = KeyCode.D;
        public KeyCode altLeftKey = KeyCode.LeftArrow;
        public KeyCode altRightKey = KeyCode.RightArrow;
        public KeyCode jumpKey = KeyCode.Space;

        /// <summary>1 = 朝右，-1 = 朝左。</summary>
        public int Facing { get; private set; } = 1;
        public bool InputLocked { get; set; }
        public bool IsGrounded { get { return motor != null && motor.IsGrounded; } }
        public Motor3D Motor { get { return motor; } }
        public float CurrentSpeed { get; private set; }
        public float HorizontalInput { get; private set; }

        Motor3D motor;
        float coyoteTimer;
        float bufferTimer;
        int airJumpsLeft;
        float speedX;
        float visualYaw;

        void Awake()
        {
            motor = GetComponent<Motor3D>();
            visualYaw = 90f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool blocked = InputLocked || (GameManager.Instance != null && GameManager.Instance.IsGameOver);

            float h = 0f;
            if (!blocked)
            {
                if (Input.GetKey(leftKey) || Input.GetKey(altLeftKey)) h -= 1f;
                if (Input.GetKey(rightKey) || Input.GetKey(altRightKey)) h += 1f;
            }
            HorizontalInput = h;

            // 水平速度：有输入时加速，无输入时更快地刹停
            float target = h * moveSpeed;
            float accel = Mathf.Abs(target) > 0.01f
                ? (motor.IsGrounded ? acceleration : airAcceleration)
                : deceleration;
            speedX = Mathf.MoveTowards(speedX, target, accel * dt);
            CurrentSpeed = speedX;
            motor.SetPlanarX(speedX);

            // 转向：只在有输入时改朝向，避免松手后角色乱转
            if (h > 0.01f) Facing = 1;
            else if (h < -0.01f) Facing = -1;

            UpdateVisual(dt);

            // 土狼时间 & 跳跃缓冲
            if (motor.IsGrounded)
            {
                coyoteTimer = coyoteTime;
                airJumpsLeft = maxAirJumps;
            }
            else
            {
                coyoteTimer -= dt;
            }

            if (!blocked && Input.GetKeyDown(jumpKey)) bufferTimer = jumpBufferTime;
            else bufferTimer -= dt;

            if (bufferTimer > 0f)
            {
                if (coyoteTimer > 0f)
                {
                    motor.Jump(jumpSpeed);
                    coyoteTimer = 0f;
                    bufferTimer = 0f;
                    airJumpsLeft = maxAirJumps;
                }
                else if (airJumpsLeft > 0)
                {
                    motor.Jump(jumpSpeed * 0.92f);
                    airJumpsLeft--;
                    bufferTimer = 0f;
                }
            }

            if (Input.GetKeyUp(jumpKey))
                motor.CutJump(jumpCutMultiplier);

            motor.Tick(dt);
        }

        void UpdateVisual(float dt)
        {
            if (visualPivot == null) return;
            float targetYaw = Facing > 0 ? 90f : -90f;
            visualYaw = Mathf.LerpAngle(visualYaw, targetYaw, 1f - Mathf.Exp(-turnSpeed * dt));
            visualPivot.rotation = Quaternion.Euler(0f, visualYaw, 0f);
        }

        /// <summary>供技能/受击使用：立刻清掉水平惯性。</summary>
        public void StopHorizontal()
        {
            speedX = 0f;
            motor.SetPlanarX(0f);
        }

        public void ForceFacing(int f)
        {
            Facing = f >= 0 ? 1 : -1;
        }
    }
}
