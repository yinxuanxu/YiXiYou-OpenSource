using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// CharacterController 的薄封装：统一处理重力、贴地、水平速度、击退衰减和 Z 轴锁定。
    /// 玩家和敌人共用。2.5D 横版玩法下 lockZ 打开，角色只在 XY 平面活动。
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public class Motor3D : MonoBehaviour
    {
        [Header("重力")]
        public float gravity = -36f;
        public float maxFallSpeed = -45f;
        [Tooltip("贴地时给的一个向下速度，防止在斜坡上抖动")]
        public float groundStick = -3f;

        [Header("击退")]
        public float impulseDamping = 26f;

        [Header("轴约束")]
        public bool lockZ = true;

        CharacterController cc;
        Vector3 planar;      // 由控制脚本设置的水平速度（不含击退）
        Vector3 impulse;     // 击退速度，自动衰减
        float verticalSpeed;
        internal bool HoldAltitude { get; set; }
        internal Vector3? FireDemonVelocity { get; set; }

        internal void BeginPlunge(float speed)
        {
            HoldAltitude = false;
            verticalSpeed = -Mathf.Abs(speed);
            stairGroundGrace = 0f;
        }
        float lockedZ;
        float stairGroundGrace;
        Vector3 dashDirection;
        float dashSpeed;
        float dashDuration;
        float dashElapsed;
        bool dashBlocked;
        bool dashStartedOnGround;
        bool dashFollowsStairs;
        float dashLaneX;
        public bool IsDashing => dashElapsed < dashDuration && !dashBlocked;

        public void StartDash(Vector3 direction, float speed, float duration)
        {
            dashFollowsStairs = false;
            dashSpeed = Mathf.Max(0f, speed);
            dashDuration = Mathf.Max(0f, duration);
            dashElapsed = 0f;
            dashBlocked = false;
            PresentationYOffset = 0f;
            dashStartedOnGround = IsGrounded || stairGroundGrace > 0f;
            dashDirection = direction;
            if (cc != null && cc.enabled)
            {
                Bounds bounds = cc.bounds;
                float reach = Mathf.Max(0.4f, cc.stepOffset + cc.skinWidth);
                Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + reach, bounds.center.z);
                float depth = reach + (dashStartedOnGround ? reach : 5f);
                if (TryGetDashSurface(origin, depth, out _, out Collider surface))
                {
                    string surfaceName = surface.gameObject.name;
                    dashFollowsStairs = surfaceName == "GroundCollider"
                        || surfaceName.StartsWith("Stairs_Tier", System.StringComparison.Ordinal)
                        || (Mathf.Abs(direction.z) >= Mathf.Abs(direction.x) && IsTerraceRoute(surface));
                }

                if (dashFollowsStairs)
                {
                    // Keep the cast on its current stair lane even if the player is facing sideways.
                    float forward = Mathf.Abs(direction.z) > 0.15f ? direction.z : planar.z;
                    dashDirection = forward < 0f ? Vector3.back : Vector3.forward;
                    float laneLimit = Mathf.Max(0f, LevelLayout.StairDeckWidth * 0.5f - bounds.extents.x - cc.skinWidth);
                    dashLaneX = Mathf.Clamp(bounds.center.x, -laneLimit, laneLimit);
                }
            }
            ClearImpulse();
        }

        public void StopDash()
        {
            dashDuration = 0f;
        }

        public bool IsGrounded { get; private set; }
        public float HorizontalSpeed { get; private set; }
        public float VerticalSpeed { get { return verticalSpeed; } }
        public Vector3 Planar { get { return planar; } }
        public CharacterController Controller { get { return cc; } }
        public float PresentationYOffset { get; private set; }

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            lockedZ = transform.position.z;
        }

        void OnEnable()
        {
            IsGrounded = false;
            HorizontalSpeed = 0f;
            verticalSpeed = 0f;
            PresentationYOffset = 0f;
            stairGroundGrace = 0f;
        }

        public void SetPlanar(Vector3 v)
        {
            planar = new Vector3(v.x, 0f, lockZ ? 0f : v.z);
        }

        public void SetPlanarX(float x)
        {
            planar.x = x;
            if (lockZ) planar.z = 0f;
        }

        public void AddImpulse(Vector3 v)
        {
            impulse += new Vector3(v.x, 0f, lockZ ? 0f : v.z);
        }

        public void ClearImpulse()
        {
            impulse = Vector3.zero;
        }

        public void Jump(float speed)
        {
            verticalSpeed = speed;
            IsGrounded = false;
            stairGroundGrace = 0f;
        }

        /// <summary>松开跳跃键时截断上升速度，实现可变跳跃高度。</summary>
        public void CutJump(float multiplier)
        {
            if (verticalSpeed > 0f) verticalSpeed *= multiplier;
        }

        public void SnapToGround()
        {
            verticalSpeed = groundStick;
        }

        public void Teleport(Vector3 position)
        {
            StopDash();
            bool wasEnabled = cc.enabled;
            cc.enabled = false;
            transform.position = position;
            cc.enabled = wasEnabled;
            lockedZ = position.z;
            impulse = Vector3.zero;
            planar = Vector3.zero;
            verticalSpeed = 0f;
            IsGrounded = false;
            HorizontalSpeed = 0f;
            PresentationYOffset = 0f;
            stairGroundGrace = 0f;
        }

        /// <summary>每帧由控制脚本在设置完速度后调用一次。</summary>
        public void Tick(float dt, bool smoothStairs = false, bool snapPresentation = false)
        {
            HorizontalSpeed = 0f;
            if (dt <= 0f) return;
            if (cc == null) cc = GetComponent<CharacterController>();
            if (cc == null || !cc.enabled || !cc.gameObject.activeInHierarchy) return;

            bool wasGrounded = IsGrounded && verticalSpeed <= 0f;
            if (smoothStairs)
                stairGroundGrace = wasGrounded ? 0.11f : Mathf.Max(0f, stairGroundGrace - dt);
            Vector3 previousPosition = transform.position;
            float previousY = previousPosition.y;
            float previousDisplayedY = previousY + PresentationYOffset;
            if (cc.isGrounded && verticalSpeed <= 0f)
                verticalSpeed = groundStick;

            verticalSpeed = HoldAltitude ? 0f : verticalSpeed + gravity * dt;
            if (verticalSpeed < maxFallSpeed) verticalSpeed = maxFallSpeed;

            impulse = Vector3.MoveTowards(impulse, Vector3.zero, impulseDamping * dt);

            Vector3 motion = (FireDemonVelocity ?? (planar + impulse)) * dt;
            Vector3 horizMotion = new Vector3(motion.x, 0f, motion.z);
            if (FireDemonVelocity.HasValue && horizMotion.sqrMagnitude > .000001f
                && !HasFireLanding(transform.position + horizMotion))
                motion = Vector3.zero;
            motion.y = (HoldAltitude && FireDemonVelocity.HasValue) ? FireDemonVelocity.Value.y * dt : verticalSpeed * dt;
            bool dashFrame = dashElapsed < dashDuration;
            var contacts = dashFrame ? MoveDash(dt, motion.y) : cc.Move(motion);
            bool grounded = (contacts & CollisionFlags.Below) != 0;
            if (smoothStairs && ((dashFrame && dashStartedOnGround) || stairGroundGrace > 0f) && !grounded && verticalSpeed <= 0f)
                grounded = TryFollowStepDown();

            if (lockZ)
            {
                Vector3 p = transform.position;
                if (!Mathf.Approximately(p.z, lockedZ))
                {
                    p.z = lockedZ;
                    transform.position = p;
                }
            }

            IsGrounded = grounded;
            Vector3 displacement = transform.position - previousPosition;
            HorizontalSpeed = new Vector2(displacement.x, displacement.z).magnitude / dt;
            bool onGate = smoothStairs && grounded && Physics.Raycast(cc.bounds.center, Vector3.down,
                out var supporting, cc.bounds.extents.y + .22f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && supporting.collider.name == "Gate Walk Surface";
            if (dashFrame || FireDemonVelocity.HasValue || snapPresentation || onGate)
            {
                // A stair dash can climb several metres before walking-speed smoothing catches up.
                // Keep both the visible model and its camera anchor on the collision capsule.
                PresentationYOffset = 0f;
            }
            else if (smoothStairs)
            {
                // Keep the hitbox on the true stairs while filtering sudden height changes for the model.
                if (verticalSpeed <= 0f)
                    PresentationYOffset += previousY - transform.position.y;
                float response = grounded || stairGroundGrace > 0f ? 13f : 28f;
                PresentationYOffset *= Mathf.Exp(-response * dt);
                if (verticalSpeed <= 0f && (grounded || verticalSpeed > -7f))
                {
                    float displayedY = transform.position.y + PresentationYOffset;
                    float maxRise = (planar.magnitude * 0.65f + 0.65f) * dt;
                    PresentationYOffset = Mathf.MoveTowards(previousDisplayedY, displayedY, maxRise) - transform.position.y;
                }
            }
        }

        CollisionFlags MoveDash(float dt, float verticalMotion)
        {
            float start = dashElapsed / dashDuration;
            dashElapsed = Mathf.Min(dashDuration, dashElapsed + dt);
            float end = dashElapsed / dashDuration;
            // Integrate a linear ease-out so distance stays consistent across frame rates.
            float distance = dashSpeed * dashDuration * (end - start) * (1f - 0.5f * (start + end));
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance / 0.15f));
            Vector3 step = dashDirection * (distance / steps);
            var contacts = CollisionFlags.None;
            for (int i = 0; i < steps; i++)
            {
                if (dashFollowsStairs)
                    step.x = Mathf.Clamp(dashLaneX - cc.bounds.center.x, -0.15f, 0.15f);
                bool descendingStairs = dashFollowsStairs && step.z < 0f;
                float treadDrop = 0f;
                float airTreadDelta = 0f;
                if (!dashBlocked && !HasDashFooting(step, descendingStairs, out treadDrop, out airTreadDelta))
                    dashBlocked = true;
                Vector3 motion = dashBlocked ? Vector3.zero : step;
                motion.y = verticalMotion / steps;
                if (!dashBlocked)
                {
                    if (!dashStartedOnGround) motion.y += airTreadDelta;
                    else if (descendingStairs && verticalMotion <= 0f)
                        motion.y -= Mathf.Max(treadDrop, -step.z * LevelLayout.SlopeTan);
                }
                contacts = cc.Move(motion);
                if (dashFollowsStairs && dashStartedOnGround && verticalMotion <= 0f
                    && (contacts & CollisionFlags.Below) == 0 && TryFollowStepDown())
                    contacts |= CollisionFlags.Below;
            }
            return contacts;
        }

        bool HasDashFooting(Vector3 step, bool descendingStairs, out float treadDrop, out float airTreadDelta)
        {
            treadDrop = 0f;
            airTreadDelta = 0f;
            Bounds bounds = cc.bounds;
            float reach = Mathf.Max(0.4f, cc.stepOffset + cc.skinWidth);
            // An airborne dash can cross the stairs at jump height, but still needs a landing surface.
            float probeDistance = reach + (dashStartedOnGround ? reach : 5f);
            float radius = Mathf.Min(bounds.extents.x, bounds.extents.z);
            Vector3 center = bounds.center + step + dashDirection * radius;
            center.y = bounds.min.y + reach;
            Vector3 flank = Vector3.Cross(Vector3.up, dashDirection) * (radius * 0.55f);
            Vector3 current = new Vector3(bounds.center.x, center.y, bounds.center.z);
            // On a steep flight, the capsule can be supported by an uphill tread
            // while the center of its footprint hangs over the two lower ones.
            if (dashFollowsStairs && dashStartedOnGround)
                probeDistance += Mathf.Min(.55f, 1.1f * radius);
            if (!TryGetDashSurface(current, probeDistance, out float currentHeight, out Collider support))
                return false;

            // A lower platform under a ledge is not a continuation of the current tread.
            // The leading edge is downhill from the current support point.
            // The short terrace flights rise more steeply than the main stone route.
            bool terrace = IsTerraceRoute(support);
            float slope = terrace ? Mathf.Max(1.05f, LevelLayout.SlopeTan) : LevelLayout.SlopeTan;
            float lookAheadHeight = (radius + Mathf.Abs(step.z)) * slope;
            float downhillDrop = descendingStairs ? lookAheadHeight : 0f;
            probeDistance += downhillDrop;
            float minimumHeight = currentHeight - reach - downhillDrop;
            if (dashFollowsStairs &&
                TryGetDashSurface(current + step, probeDistance, out float nextHeight, out Collider nextSupport))
            {
                if (!dashStartedOnGround)
                {
                    // Keep the jump arc relative to the stairs beneath it.
                    // Larger drops still have to pass the normal ledge guard below.
                    float delta = nextHeight - currentHeight;
                    if (Mathf.Abs(delta) <= .52f) airTreadDelta = Mathf.Clamp(delta, -.32f, .32f);
                }
                else if (descendingStairs && (terrace || IsTerraceRoute(nextSupport)))
                    treadDrop = Mathf.Clamp(bounds.min.y - nextHeight, 0f, .28f);
            }
            if (dashFollowsStairs)
            {
                // Probe the complete tread at the leading edge, even when it rises
                // above the current capsule's step height. Move still handles walls.
                center.y += lookAheadHeight;
                probeDistance += lookAheadHeight;
            }
            return HasDashSurfaceAtHeight(center, probeDistance, minimumHeight)
                && (HasDashSurfaceAtHeight(center + flank, probeDistance, minimumHeight)
                    || HasDashSurfaceAtHeight(center - flank, probeDistance, minimumHeight));
        }

        static bool IsTerraceRoute(Collider surface)
        {
            if (surface.name == "Gate Walk Surface") return true;
            Transform parent = surface.transform.parent;
            return parent && parent.name == "TerraceColliders"
                && (surface.name == "C_Deck" || surface.name.StartsWith("C_Step_", System.StringComparison.Ordinal));
        }

        bool HasDashSurfaceAtHeight(Vector3 origin, float probeDistance, float minimumHeight)
        {
            return TryGetDashSurface(origin, probeDistance, out float height) && height >= minimumHeight;
        }

        bool TryGetDashSurface(Vector3 origin, float probeDistance, out float height)
        {
            return TryGetDashSurface(origin, probeDistance, out height, out _);
        }

        bool TryGetDashSurface(Vector3 origin, float probeDistance, out float height, out Collider surface)
        {
            height = float.NegativeInfinity;
            surface = null;
            float minNormalY = Mathf.Cos(cc.slopeLimit * Mathf.Deg2Rad);
            foreach (var hit in Physics.RaycastAll(origin, Vector3.down, probeDistance,
                                                   Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                // The safety ramp bridges tread seams only within the visible deck.
                if (hit.collider.gameObject.name == "GroundCollider"
                    && Mathf.Abs(hit.point.x - hit.collider.transform.position.x) > LevelLayout.StairDeckWidth * 0.5f)
                    continue;
                if (!(hit.collider is CharacterController) && !hit.collider.transform.IsChildOf(transform)
                    && hit.normal.y >= minNormalY && hit.point.y > height)
                {
                    height = hit.point.y;
                    surface = hit.collider;
                }
            }
            return !float.IsNegativeInfinity(height);
        }

        internal bool HasFireLanding(Vector3 position, bool atContact = false)
        {
            Vector3 origin = position + cc.bounds.center - transform.position;
            if (atContact) origin.y = cc.bounds.min.y + .45f;
            foreach (var hit in Physics.RaycastAll(origin, Vector3.down, atContact ? .92f : 7f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider is CharacterController || hit.transform.IsChildOf(transform)
                    || hit.normal.y < Mathf.Cos(cc.slopeLimit * Mathf.Deg2Rad))
                    continue;
                if (hit.collider.name == "GroundCollider"
                    && Mathf.Abs(hit.point.x - hit.collider.transform.position.x)
                        > LevelLayout.StairDeckWidth * .5f - cc.bounds.extents.x)
                    continue;
                bool railing = false;
                for (Transform part = hit.transform; part && !railing; part = part.parent)
                    railing = part.name.StartsWith("Rail", System.StringComparison.OrdinalIgnoreCase);
                if (!railing) return true;
            }
            return false;
        }

        bool TryFollowStepDown()
        {
            var bounds = cc.bounds;
            float reach = Mathf.Min(cc.stepOffset, 0.38f);
            if (reach <= 0f) return false;
            Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + 0.08f, bounds.center.z);
            if (!Physics.Raycast(origin, Vector3.down, out var hit, reach + 0.08f,
                                 Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.collider is CharacterController ||
                hit.normal.y < Mathf.Cos(cc.slopeLimit * Mathf.Deg2Rad))
                return false;

            float drop = Mathf.Max(0f, bounds.min.y - hit.point.y);
            return (cc.Move(Vector3.down * (drop + cc.skinWidth)) & CollisionFlags.Below) != 0;
        }
    }
}
