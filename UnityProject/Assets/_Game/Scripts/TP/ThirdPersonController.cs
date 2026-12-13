using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 第三人称角色控制器：相机相对 8 方向移动、跑/走、跳跃、闪避（带无敌帧）、体力。
    /// 锁定时自动面向目标，未锁定时面向移动方向。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class ThirdPersonController : MonoBehaviour
    {
        [Header("引用")]
        public Transform cameraTransform;
        public LockOnSystem lockOn;

        [Header("移动")]
        public float walkSpeed = 3.6f;
        public float runSpeed = 7.2f;
        public float acceleration = 18f;
        public float deceleration = 24f;
        public float rotationSpeed = 14f;

        [Header("跳跃")]
        public float jumpHeight = 1.9f;
        public float gravity = -26f;
        public float coyoteTime = 0.12f;
        public float jumpBufferTime = 0.14f;

        [Header("闪避")]
        public float dodgeSpeed = 13f;
        public float dodgeDuration = 0.32f;
        public float dodgeCooldown = 0.55f;
        public float dodgeInvuln = 0.3f;

        [Header("体力")]
        public float maxStamina = 100f;
        public float dodgeCost = 22f;
        public float staminaRegen = 26f;
        public float staminaRegenDelay = 0.7f;

        [Header("按键")]
        public KeyCode dodgeKey = KeyCode.LeftShift;
        public KeyCode jumpKey = KeyCode.Space;

        CharacterController cc;
        float verticalSpeed;
        float speedX, speedZ;
        float coyoteTimer;
        float bufferTimer;
        float dodgeTimer;
        float dodgeCooldownTimer;
        float invulnTimer;
        float stamina;
        float lastStaminaUse;
        Vector3 dodgeDir;
        bool grounded;
        Vector3 externalVelocity;

        public bool IsGrounded { get { return grounded; } }
        public bool IsDodging { get { return dodgeTimer > 0f; } }
        public bool IsInvulnerable { get { return invulnTimer > 0f; } }
        public bool InputLocked { get; set; }
        public float Stamina { get { return stamina; } }
        public float StaminaPercent { get { return maxStamina <= 0f ? 0f : stamina / maxStamina; } }
        public float CurrentSpeed { get { return new Vector2(speedX, speedZ).magnitude; } }
        public float VerticalSpeed { get { return verticalSpeed; } }
        public Vector3 PlanarVelocity { get { return new Vector3(speedX, 0f, speedZ); } }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            stamina = maxStamina;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            bool gameOver = GameManager.Instance != null && GameManager.Instance.IsGameOver;
            bool blocked = InputLocked || gameOver;

            Vector3 wishDir = Vector3.zero;
            if (!blocked)
            {
                float h = 0f, v = 0f;
                if (Input.GetKey(KeyCode.A)) h -= 1f;
                if (Input.GetKey(KeyCode.D)) h += 1f;
                if (Input.GetKey(KeyCode.S)) v -= 1f;
                if (Input.GetKey(KeyCode.W)) v += 1f;

                wishDir = CameraRelative(h, v);
            }
            // 闪避
            dodgeCooldownTimer -= dt;
            if (dodgeTimer > 0f) dodgeTimer -= dt;
            if (invulnTimer > 0f) invulnTimer -= dt;

            if (!blocked && Input.GetKeyDown(dodgeKey) && dodgeCooldownTimer <= 0f && stamina >= dodgeCost && !IsDodging)
            {
                Vector3 dir = wishDir.sqrMagnitude > 0.01f ? wishDir : transform.forward;
                dodgeDir = dir.normalized;
                dodgeTimer = dodgeDuration;
                dodgeCooldownTimer = dodgeCooldown;
                invulnTimer = dodgeInvuln;
                stamina -= dodgeCost;
                lastStaminaUse = Time.time;
            }

            // 体力恢复
            if (Time.time - lastStaminaUse > staminaRegenDelay && !IsDodging)
                stamina = Mathf.Min(maxStamina, stamina + staminaRegen * dt);

            // 目标速度
            float targetSpeed = 0f;
            Vector3 moveDir = Vector3.zero;
            if (IsDodging)
            {
                moveDir = dodgeDir;
                targetSpeed = dodgeSpeed;
            }
            else if (wishDir.sqrMagnitude > 0.01f)
            {
                moveDir = wishDir.normalized;
                targetSpeed = runSpeed;
            }

            Vector3 desired = moveDir * targetSpeed;
            float accel = targetSpeed > 0.01f ? acceleration : deceleration;
            speedX = Mathf.MoveTowards(speedX, desired.x, accel * dt);
            speedZ = Mathf.MoveTowards(speedZ, desired.z, accel * dt);

            // 朝向
            if (lockOn != null && lockOn.IsLocked)
            {
                Vector3 toTarget = lockOn.CurrentTarget.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.01f) RotateTowards(toTarget, dt);
            }
            else if (moveDir.sqrMagnitude > 0.01f)
            {
                RotateTowards(moveDir, dt);
            }

            // 跳跃
            if (grounded) coyoteTimer = coyoteTime;
            else coyoteTimer -= dt;

            if (!blocked && Input.GetKeyDown(jumpKey) && !IsDodging) bufferTimer = jumpBufferTime;
            else bufferTimer -= dt;

            if (bufferTimer > 0f && coyoteTimer > 0f && !IsDodging)
            {
                verticalSpeed = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight);
                bufferTimer = 0f;
                coyoteTimer = 0f;
                grounded = false;
            }

            if (cc.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
            verticalSpeed += gravity * dt;

            externalVelocity = Vector3.MoveTowards(externalVelocity, Vector3.zero, 32f * dt);

            Vector3 motion = new Vector3(speedX, 0f, speedZ) * dt;
            motion += externalVelocity * dt;
            motion.y = verticalSpeed * dt;
            cc.Move(motion);
            grounded = cc.isGrounded;
        }

        Vector3 CameraRelative(float h, float v)
        {
            if (cameraTransform == null) return new Vector3(h, 0f, v);

            Vector3 fwd = cameraTransform.forward;
            Vector3 right = cameraTransform.right;
            fwd.y = 0f;
            right.y = 0f;
            fwd.Normalize();
            right.Normalize();
            return right * h + fwd * v;
        }

        void RotateTowards(Vector3 dir, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            Quaternion target = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-rotationSpeed * dt));
        }

        public void ForceLookAt(Vector3 worldPoint)
        {
            Vector3 dir = worldPoint - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        /// <summary>攻击前冲、受击击退等外部速度，会自动衰减。</summary>
        public void AddImpulse(Vector3 v)
        {
            externalVelocity += new Vector3(v.x, 0f, v.z);
        }

        public void ClearImpulse()
        {
            externalVelocity = Vector3.zero;
        }

        public void Teleport(Vector3 pos)
        {
            cc.enabled = false;
            transform.position = pos;
            cc.enabled = true;
            speedX = speedZ = 0f;
            verticalSpeed = 0f;
        }
    }
}
