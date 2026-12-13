using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 推进型控制器：沿天阶向上跑、空格跳跃、Shift 疾跑（消耗体力）。
    /// 移动方向相对镜头（W 永远是"镜头前方"），角色自动转向移动方向——即原神 / 鸣潮的移动手感。
    /// 场景里没有第三人称相机或体力 HUD 时会自动接管创建，老场景也能直接用。
    /// </summary>
    [RequireComponent(typeof(Motor3D))]
    [DisallowMultipleComponent]
    public class TravelController : MonoBehaviour
    {
        [Header("移动")]
        public float moveSpeed = 5f;
        public float acceleration = 90f;
        public float deceleration = 120f;

        [Header("疾跑")]
        public KeyCode sprintKey = KeyCode.LeftShift;
        public KeyCode altSprintKey = KeyCode.RightShift;
        [Tooltip("疾跑速度倍率（原神约 1.6~1.8）")]
        public float sprintMultiplier = 1.5f;

        [Header("闪避（鸣潮 / 黑悟空风格：点按闪避，长按疾跑）")]
        public float dodgeSpeed = 13.5f;
        public float dodgeDuration = 0.28f;
        public float dodgeInvulnDuration = 0.24f;
        public float perfectDodgeWindow = 0.18f;
        public float dodgeCooldown = 0.40f;
        public float dodgeStaminaCost = 18f;

        [Header("体力")]
        public float maxStamina = 100f;
        [Tooltip("疾跑时每秒消耗")]
        public float sprintDrain = 20f;
        [Tooltip("不疾跑时每秒恢复")]
        public float staminaRegen = 20f;
        [Tooltip("松开 Shift 后多久开始恢复（越小越跟手）")]
        public float staminaRegenDelay = 0.35f;
        [Tooltip("力竭后体力回到该值才能再次疾跑（防止抽搐）")]
        public float sprintResumeThreshold = 40f;

        [Header("跳跃")]
        public float jumpSpeed = 13f;
        public int maxAirJumps = 1;
        public float coyoteTime = 0.1f;
        public float jumpBufferTime = 0.12f;
        [Range(0.1f, 1f)] public float jumpCutMultiplier = 0.45f;

        // 矮岩台/断墙轻攀檐（0.58~2.45m 顺手翻越）
        public bool enableLedgeVault = true;
        public float minVaultHeight = 0.58f;
        public float maxVaultHeight = 2.45f;
        public float vaultProbeDistance = 0.92f;
        public float vaultCooldown = 0.35f;

        [Header("转向")]
        public Transform visualPivot;
        public float turnSpeed = 14f;
        [Tooltip("模型原生正面相对 +Z 的偏航角（由 MixamoLocomotion 自动测量写入）")]
        public float modelYawOffset = 0f;

        [Header("镜头")]
        [Tooltip("留空则自动使用/创建 MainCamera 上的第三人称相机")]
        public ThirdPersonCamera cameraRig;
        [Tooltip("启动时自动把老的第一人称/固定跟随相机换成第三人称环绕相机")]
        public bool autoSetupCamera = true;
        [Tooltip("启动时自动创建体力条 HUD")]
        public bool autoSetupHud = true;

        [Header("输入")]
        public KeyCode forwardKey = KeyCode.W;
        public KeyCode backKey = KeyCode.S;
        public KeyCode altForward = KeyCode.UpArrow;
        public KeyCode altBack = KeyCode.DownArrow;
        public KeyCode leftKey = KeyCode.A;
        public KeyCode rightKey = KeyCode.D;
        public KeyCode altLeft = KeyCode.LeftArrow;
        public KeyCode altRight = KeyCode.RightArrow;
        public KeyCode jumpKey = KeyCode.Space;

        public bool IsGrounded { get { return motor != null && motor.IsGrounded; } }
        public float PresentationYOffset => motor != null ? motor.PresentationYOffset : 0f;
        public float CurrentSpeed { get { return Mathf.Sqrt(speedX * speedX + speedZ * speedZ); } }

        /// <summary>体力比例 0..1（HUD 用）。</summary>
        public float Stamina01 { get { return maxStamina > 0.01f ? Mathf.Clamp01(stamina / maxStamina) : 0f; } }
        public float Stamina { get { return stamina; } }
        public float MaxStamina { get { return maxStamina; } }
        public bool IsSprinting { get { return sprinting; } }
        public bool SprintExhausted { get { return staminaBlocked; } }

        /// <summary>供棍花等持续动作零 GC 消耗气力；气力足够时扣除并重置回复延迟，返回 true。</summary>
        public bool TryConsumeStamina(float amount)
        {
            if (amount <= 0f) return true;
            if (stamina < amount) return false;
            stamina = Mathf.Max(0f, stamina - amount);
            regenTimer = staminaRegenDelay;
            if (stamina <= 0.5f) staminaBlocked = true;
            return true;
        }

        public bool IsDodging { get { return dodgeTimer > 0f; } }
        public bool IsVaulting { get { return vaultDuration > 0f && vaultElapsed < vaultDuration; } }
        public float VaultProgress01 { get { return vaultDuration > 0.01f ? Mathf.Clamp01(vaultElapsed / vaultDuration) : 0f; } }
        public Vector3 VaultLedgeTopPoint { get { return vaultLedgeLipPos; } }
        public Vector3 VaultFacing { get { return vaultForward; } }
        public bool IsDodgeInvulnerable { get { return dodgeInvulnTimer > 0f; } }
        public bool IsInPerfectDodgeWindow { get { return perfectDodgeTimer > 0f && !perfectDodgeTriggered; } }
        public Vector3 DodgeDirection { get { return dodgeDir; } }
        public event System.Action<DamageInfo> PerfectDodged;
        public event System.Action DoubleJumpTriggered;

        Motor3D motor;
        TravelCombat combat;
        Damageable health;
        const float AttackMoveMultiplier = 0.40f;
        internal bool MoveRequested { get; private set; }
        public Vector3 LastWishDirection { get; private set; }
        float dodgeBufferTimer;
        const float DodgeBufferDuration = 0.14f;
        float visualRestY;
        float speedZ;
        float speedX;
        float coyoteTimer;
        float bufferTimer;
        int airJumpsLeft;

        float stamina;
        float regenTimer;
        bool sprinting;
        bool staminaBlocked;

        float dodgeTimer;
        float dodgeInvulnTimer;
        float perfectDodgeTimer;
        float dodgeCooldownTimer;
        bool perfectDodgeTriggered;
        bool midDodgeTrailSpawned;
        Vector3 dodgeDir;

        float vaultElapsed;
        float vaultDuration;
        float vaultCooldownUntil;
        Vector3 vaultStartPos;
        Vector3 vaultEndPos;
        Vector3 vaultLedgeLipPos;
        Vector3 vaultForward;

        // 全场景落点强制贴地保险 + 0.80s 防掉穿护盾（0-GC RaycastNonAlloc）
        float groundSnapShieldUntil;
        float groundSnapShieldFloorY;
        bool hasGroundSnapShield;
        bool pendingStartGroundSnap;
        readonly RaycastHit[] groundSnapHits = new RaycastHit[16];
        static readonly Vector2[] GroundSnapOffsets =
        {
            new Vector2(0f, 0f),
            new Vector2(0.28f, 0f),
            new Vector2(-0.28f, 0f),
            new Vector2(0f, 0.28f),
            new Vector2(0f, -0.28f)
        };

        [Header("自动验证（由 TravelValidator 启用）")]
        public bool autoPilot = false;
        float autoClock;
        bool autoJumpRequested;

        void Awake()
        {
            motor = GetComponent<Motor3D>();
            combat = GetComponent<TravelCombat>();
            health = GetComponent<Damageable>();
            motor.lockZ = false;          // 本关要沿 Z 前进，不能锁
            if (visualPivot != null && visualPivot != transform)
                visualRestY = visualPivot.localPosition.y;
            stamina = maxStamina;
        }

        void OnEnable()
        {
            if (health != null) health.IncomingHitInterceptor = TryInterceptIncomingHit;
        }

        void OnDisable()
        {
            if (health != null && health.IncomingHitInterceptor == TryInterceptIncomingHit)
                health.IncomingHitInterceptor = null;
        }

        public void EndDodgeEarly()
        {
            dodgeTimer = 0f;
            dodgeInvulnTimer = 0f;
            perfectDodgeTimer = 0f;
        }

        public bool TryInterceptIncomingHit(DamageInfo info)
        {
            if (!IsDodgeInvulnerable) return false;

            if (IsInPerfectDodgeWindow)
            {
                perfectDodgeTriggered = true;
                perfectDodgeTimer = 0f;
                stamina = Mathf.Min(maxStamina, stamina + dodgeStaminaCost);
                staminaBlocked = false;
                // 仅极限完美闪避留下一道克制写实的暗烟残影（绝不刷霓虹发光塑料幻象！）
                Vfx.SpawnActiveAfterimage(transform, new Color(0.42f, 0.38f, 0.32f, 0.30f), 0.36f);
                Vfx.PerfectDodgeBurst(transform.position);
                Sfx.PerfectDodge();
                PerfectDodged?.Invoke(info);
            }
            return true;
        }

        void Start()
        {
            // 兼容旧出生点：Z 太靠后时相机会退到隧道内部（整屏发黑），或卡进起点建筑（整屏发白）。
            if (transform.position.z <= -9f)
            {
                Vector3 fixPos = new Vector3(0f, 0.6f, -5f);
                motor.Teleport(fixPos);
            }

            SnapPlayerToGroundSafe(0.80f);
            pendingStartGroundSnap = true;
            SetupCamera();
            SetupHud();
        }

        /// <summary>
        /// 全场景落点强制贴地保险：5 点向下 RaycastNonAlloc 寻找脚下真实最高可行走表面，
        /// 精确校正角色脚底位置并开启 0.80s 防掉穿护盾（杜绝场景切换/传送/重生瞬间悬空或坠入虚空）。
        /// </summary>
        public bool SnapPlayerToGroundSafe(float postShieldSeconds = 0.80f)
        {
            if (motor == null) motor = GetComponent<Motor3D>();
            var cc = motor != null ? motor.Controller : GetComponent<CharacterController>();
            Vector3 curPos = transform.position;
            float rootToFoot = 0.04f;
            if (cc != null && cc.enabled)
                rootToFoot = Mathf.Clamp(curPos.y - cc.bounds.min.y, 0f, 1.35f);

            float bestFloorY = float.NegativeInfinity;
            bool found = ProbeGroundBelow(curPos, 4.5f, 36f, out bestFloorY);
            if (!found)
                found = ProbeGroundBelow(curPos, 18f, 72f, out bestFloorY);

            if (found)
            {
                Vector3 safePos = new Vector3(curPos.x, bestFloorY + rootToFoot + 0.06f, curPos.z);
                if (motor != null)
                {
                    motor.Teleport(safePos);
                    motor.SnapToGround();
                }
                else
                {
                    transform.position = safePos;
                }

                groundSnapShieldFloorY = bestFloorY + rootToFoot + 0.02f;
                groundSnapShieldUntil = Time.time + Mathf.Max(0.25f, postShieldSeconds);
                hasGroundSnapShield = true;

                if (cameraRig != null && Mathf.Abs(safePos.y - curPos.y) > 1.2f)
                    cameraRig.Snap();
                return true;
            }

            // 极端无碰撞地层场景（如动态地形尚未完成 Build）也开启临时防坠护盾
            groundSnapShieldFloorY = curPos.y - 0.12f;
            groundSnapShieldUntil = Time.time + Mathf.Max(0.25f, postShieldSeconds);
            hasGroundSnapShield = true;
            return false;
        }

        bool ProbeGroundBelow(Vector3 basePos, float startHeight, float maxDist, out float bestFloorY)
        {
            bestFloorY = float.NegativeInfinity;
            bool any = false;
            for (int o = 0; o < GroundSnapOffsets.Length; o++)
            {
                Vector2 off = GroundSnapOffsets[o];
                Vector3 origin = new Vector3(basePos.x + off.x, basePos.y + startHeight, basePos.z + off.y);
                int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundSnapHits, maxDist,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var h = groundSnapHits[i];
                    if (h.collider == null || h.collider is CharacterController) continue;
                    if (h.transform.IsChildOf(transform)) continue;
                    if (h.normal.y < 0.50f) continue;
                    if (h.collider.GetComponentInParent<Damageable>() != null) continue;
                    if (h.point.y > bestFloorY)
                    {
                        bestFloorY = h.point.y;
                        any = true;
                    }
                }
            }
            return any;
        }

        void SetupCamera()
        {
            if (cameraRig == null && autoSetupCamera)
            {
                Camera cam = Camera.main;
                if (cam == null)
                {
                    var all = Object.FindObjectsOfType<Camera>();
                    if (all != null && all.Length > 0) cam = all[0];
                }
                if (cam != null)
                {
                    // 老场景里的固定跟随相机会和第三人称相机抢控制权，先关掉
                    var legacy = cam.GetComponent<CameraFollow>();
                    if (legacy != null) legacy.enabled = false;

                    cameraRig = cam.GetComponent<ThirdPersonCamera>();
                    if (cameraRig == null) cameraRig = cam.gameObject.AddComponent<ThirdPersonCamera>();
                    cameraRig.target = transform;
                    cameraRig.lookHeight = 1.5f;
                    cameraRig.Snap();
                }
            }
            else if (cameraRig != null)
            {
                cameraRig.target = transform;
                cameraRig.Snap();
            }
        }

        void SetupHud()
        {
            if (!autoSetupHud) return;
            if (FindObjectOfType<StaminaHUD>() != null) return;
            var go = new GameObject("TravelHUD");
            var hud = go.AddComponent<StaminaHUD>();
            hud.travel = this;
        }

        float frozenUntil;
        float freezeImmuneUntil;
        public bool IsFrozen => Time.time < frozenUntil;
        public bool IsFreezeImmune => Time.time < freezeImmuneUntil;
        public float FreezeRemaining => Mathf.Max(0f, frozenUntil - Time.time);

        /// <summary>外部移动接管标志（例如筋斗云飞行状态），为 true 时交出 Motor3D/位移控制权。</summary>
        public bool ExternalMovementOverride { get; set; }

        public bool FreezeMovement(float seconds, float postImmuneSeconds = 3.5f)
        {
            // 保护期或已处于定身中不再叠加，彻底杜绝「一直定住动不了」
            if (Time.time < freezeImmuneUntil || Time.time < frozenUntil) return false;
            float dur = Mathf.Clamp(seconds, 0.2f, 1.35f);
            frozenUntil = Time.time + dur;
            freezeImmuneUntil = frozenUntil + Mathf.Max(2.5f, postImmuneSeconds);
            motor.StopDash();
            motor.ClearImpulse();
            speedX = speedZ = 0f;
            return true;
        }

        void Update()
        {
            if (ExternalMovementOverride)
            {
                vaultDuration = 0f;
                speedX = 0f;
                speedZ = 0f;
                sprinting = false;
                MoveRequested = false;
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (pendingStartGroundSnap)
            {
                pendingStartGroundSnap = false;
                SnapPlayerToGroundSafe(0.80f);
            }

            if (hasGroundSnapShield)
            {
                if (Time.time >= groundSnapShieldUntil)
                {
                    hasGroundSnapShield = false;
                }
                else if (transform.position.y < groundSnapShieldFloorY - 0.35f)
                {
                    Vector3 rescue = new Vector3(transform.position.x, groundSnapShieldFloorY + 0.08f, transform.position.z);
                    if (motor != null)
                    {
                        motor.Teleport(rescue);
                        motor.SnapToGround();
                    }
                    else
                    {
                        transform.position = rescue;
                    }
                }
            }

            if (IsFrozen)
            {
                vaultDuration = 0f;
                MoveRequested = false;
                motor.SetPlanar(Vector3.zero);
                motor.Tick(dt, smoothStairs: true, snapPresentation: combat && combat.IsAerialSmash);
                return;
            }

            if (IsVaulting)
            {
                TickLedgeVault(dt);
                return;
            }
            // ---------- 输入 ----------
            bool uiBlocked = InkGoldUI.IsAnyModalOpen || SkillLoadout.UIOpen;
            bool fireDemon = motor.FireDemonVelocity.HasValue;
            bool plunging = combat != null && combat.IsAerialSmash;
            float v = 0f, h = 0f;
            bool padSkillChord = Zaomeng.UI3A.InputPromptAdapter.IsLeftTriggerHeld();
            if (!uiBlocked && !fireDemon)
            {
                if (Input.GetKey(forwardKey) || Input.GetKey(altForward)) v += 1f;
                if (Input.GetKey(backKey) || Input.GetKey(altBack)) v -= 1f;
                if (Input.GetKey(rightKey) || Input.GetKey(altRight)) h += 1f;
                if (Input.GetKey(leftKey) || Input.GetKey(altLeft)) h -= 1f;
                // 手柄左摇杆平滑八向移动（键盘无输入时接管，死区 0.18）
                if (Mathf.Abs(h) < 0.01f && Mathf.Abs(v) < 0.01f)
                {
                    float jh = Input.GetAxisRaw("Horizontal");
                    float jv = Input.GetAxisRaw("Vertical");
                    if (Mathf.Abs(jh) > 0.18f) h = jh;
                    if (Mathf.Abs(jv) > 0.18f) v = jv;
                }
            }

            if (autoPilot && !uiBlocked && !fireDemon)
            {
                v = 1f;
                autoClock += dt;
                if (autoClock >= 4f) { autoClock = 0f; autoJumpRequested = true; }
            }

            Vector3 inputDir = new Vector3(h, 0f, v);
            MoveRequested = inputDir.sqrMagnitude > .01f;
            if (inputDir.sqrMagnitude > 1f) inputDir.Normalize();   // 斜向不加速

            // ---------- 相对镜头方向 ----------
            float camYaw = cameraRig != null ? cameraRig.Yaw : 0f;
            Vector3 wish = Quaternion.Euler(0f, camYaw, 0f) * inputDir;
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            LastWishDirection = wish;

            // ---------- 闪避与疾跑（含 0.14s 闪避输入预缓存，顿帧/冷却末期绝不吞键） ----------
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (dodgeCooldownTimer > 0f) dodgeCooldownTimer -= dt;
            if (dodgeTimer > 0f) dodgeTimer = Mathf.Max(0f, dodgeTimer - dt);
            if (dodgeInvulnTimer > 0f) dodgeInvulnTimer = Mathf.Max(0f, dodgeInvulnTimer - dt);
            if (perfectDodgeTimer > 0f) perfectDodgeTimer = Mathf.Max(0f, perfectDodgeTimer - dt);

            bool shiftDown = !uiBlocked && (Input.GetKeyDown(sprintKey) || Input.GetKeyDown(altSprintKey)
                || (!padSkillChord && Input.GetKeyDown(KeyCode.JoystickButton1)));
            if (shiftDown) dodgeBufferTimer = DodgeBufferDuration;
            else if (dodgeBufferTimer > 0f) dodgeBufferTimer = Mathf.Max(0f, dodgeBufferTimer - udt);
            if (uiBlocked) dodgeBufferTimer = 0f;

            float effectiveDodgeCost = dodgeStaminaCost * Zaomeng.Systems.Combat.GourdBrewSystem.ActiveDodgeStaminaMultiplier;
            if (dodgeBufferTimer > 0f && !fireDemon && !plunging && !IsDodging && dodgeCooldownTimer <= 0f && stamina >= effectiveDodgeCost)
            {
                bool allowDodge = combat == null || combat.CanCancelCurrentActionForDodge;
                if (allowDodge)
                {
                    dodgeBufferTimer = 0f;
                    stamina = Mathf.Max(0f, stamina - effectiveDodgeCost);
                    regenTimer = staminaRegenDelay;
                    if (combat != null) combat.CancelNormalAttackForDodge();

                    Vector3 dir = wish.sqrMagnitude > 0.01f
                        ? wish.normalized
                        : (visualPivot != null ? Quaternion.Euler(0f, -modelYawOffset, 0f) * visualPivot.forward : transform.forward);
                    dir.y = 0f;
                    dodgeDir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.forward;

                    dodgeTimer = dodgeDuration;
                    dodgeInvulnTimer = dodgeInvulnDuration;
                    perfectDodgeTimer = perfectDodgeWindow;
                    dodgeCooldownTimer = dodgeCooldown;
                    perfectDodgeTriggered = false;
                    midDodgeTrailSpawned = false;

                    Sfx.Dodge();
                    // V51 写实 3A 闪避：普通按 Shift 闪身绝不刷发光金/青幻象，仅靠干脆动作 + 脚底微尘体现敏捷身法！
                    if (combat != null) combat.OnDodgeStarted(dodgeDir);
                }
            }

            bool wantSprint = !uiBlocked && (Input.GetKey(sprintKey) || Input.GetKey(altSprintKey)
                || (!padSkillChord && Input.GetKey(KeyCode.JoystickButton1))) && inputDir.sqrMagnitude > 0.01f;
            if (staminaBlocked && stamina >= sprintResumeThreshold) staminaBlocked = false;

            bool attacking = combat != null && combat.IsAttacking;
            bool staffSpinning = combat != null && combat.IsStaffSpinning;
            bool drinkingGourd = Zaomeng.Systems.Combat.GourdBrewSystem.IsDrinkingNow;
            var staffStance = Zaomeng.Systems.Combat.StaffFocusStanceSystem.Instance;
            bool stanceRooted = staffStance != null && staffStance.IsMovementRootedByStance;
            bool smashCharging = staffStance != null && staffStance.IsCharging && !stanceRooted;
            if (IsDodging || attacking || staffSpinning || stanceRooted)
                Zaomeng.Systems.Combat.GourdBrewSystem.Instance?.CancelDrinkAnimation();
            sprinting = !IsDodging && !attacking && !staffSpinning && !drinkingGourd && !stanceRooted && !smashCharging && wantSprint && !staminaBlocked && stamina > 0.5f;

            if (sprinting && motor.IsGrounded)
            {
                stamina -= sprintDrain * dt;
                regenTimer = staminaRegenDelay;
                if (stamina <= 0f) { stamina = 0f; staminaBlocked = true; sprinting = false; }
            }
            else if (!IsDodging)
            {
                if (regenTimer > 0f) regenTimer -= dt;
                else if (stamina < maxStamina) stamina = Mathf.Min(maxStamina, stamina + staminaRegen * dt);
            }

            // ---------- 速度 ----------
            var realmStatus = GetComponent<RealmStatus>();
            float statusMul = (realmStatus != null ? realmStatus.MoveMultiplier : 1f)
                * Zaomeng.Systems.Combat.GourdBrewSystem.ActiveMoveSpeedMultiplier;
            if (IsDodging)
            {
                float k = 1f - (dodgeTimer / Mathf.Max(0.01f, dodgeDuration));
                float curSpeed = dodgeSpeed * Mathf.Lerp(1.15f, 0.45f, k * k) * statusMul;
                speedX = dodgeDir.x * curSpeed;
                speedZ = dodgeDir.z * curSpeed;
                if (!midDodgeTrailSpawned && k >= 0.45f)
                {
                    midDodgeTrailSpawned = true;
                }
                // 翻滚撞碎沿途古陶坛罐与灵蕴箱（0-GC）
                Zaomeng.Systems.World.BreakableRealmProp.TryBreakInSphere(transform.position + Vector3.up * 0.72f, 1.05f, dodgeDir, gameObject);
            }
            else
            {
                float attackMove = AttackMoveMultiplier;
                if (attacking && combat.CurrentAction == TravelCombat.FinisherAction)
                    attackMove = combat.CanMoveDuringSmashRecovery ? .75f : 0f;
                float moveFactor = stanceRooted ? 0f : (staffSpinning ? 0.60f : (drinkingGourd ? 0.52f : (smashCharging ? 0.78f : (attacking ? attackMove : sprinting ? sprintMultiplier : 1f))));
                float targetSpeed = moveSpeed * moveFactor * statusMul;
                float targetX = wish.x * targetSpeed;
                float targetZ = wish.z * targetSpeed;

                float accel = (Mathf.Abs(targetX) > 0.01f || Mathf.Abs(targetZ) > 0.01f)
                    ? (motor.IsGrounded ? acceleration : acceleration * 0.5f)
                    : deceleration;

                if (attacking) accel = Mathf.Max(accel, deceleration);

                speedX = Mathf.MoveTowards(speedX, targetX, accel * dt);
                speedZ = Mathf.MoveTowards(speedZ, targetZ, accel * dt);
            }

            motor.SetPlanar(new Vector3(speedX, 0f, speedZ));

            // ---------- 朝向：面朝实际移动方向（普攻/技能平滑转向期间让位于 TravelCombat，绝不抢写视觉枢轴） ----------
            if (visualPivot != null && !fireDemon && (combat == null || !combat.IsDrivingAttackFacing))
            {
                float planarSpeed = Mathf.Sqrt(speedX * speedX + speedZ * speedZ);
                if (planarSpeed > 0.25f)
                {
                    float yaw = Mathf.Atan2(speedX, speedZ) * Mathf.Rad2Deg;
                    visualPivot.rotation = Quaternion.Slerp(
                        visualPivot.rotation,
                        Quaternion.Euler(0f, yaw + modelYawOffset, 0f),
                        1f - Mathf.Exp(-turnSpeed * dt));
                }
            }

            // ---------- 跳跃 ----------
            if (motor.IsGrounded)
            {
                coyoteTimer = coyoteTime;
                airJumpsLeft = maxAirJumps;
            }
            else
            {
                coyoteTimer -= dt;
            }

            bool jumpDown = Input.GetKeyDown(jumpKey) || (!padSkillChord && Input.GetKeyDown(KeyCode.JoystickButton0));
            if (!uiBlocked && !fireDemon && !plunging && (jumpDown || autoJumpRequested))
                bufferTimer = jumpBufferTime;
            else bufferTimer -= dt;
            if (uiBlocked || fireDemon || plunging) bufferTimer = 0f;
            autoJumpRequested = false;

            // ---------- 矮岩台/断墙顺手攀檐翻越（0.58m ~ 2.45m）----------
            if (enableLedgeVault && !uiBlocked && !fireDemon && !plunging && !IsDodging && !attacking
                && Time.time >= vaultCooldownUntil && wish.sqrMagnitude > 0.25f)
            {
                bool wantVault = jumpDown || (!motor.IsGrounded && motor.VerticalSpeed < 6.5f);
                if (wantVault && TryBeginLedgeVault(wish.normalized))
                {
                    bufferTimer = 0f;
                    return;
                }
            }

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
                    DoubleJumpTriggered?.Invoke();
                }
            }

            if (!fireDemon && (Input.GetKeyUp(jumpKey) || Input.GetKeyUp(KeyCode.JoystickButton0)))
                motor.CutJump(jumpCutMultiplier);

            motor.Tick(dt, smoothStairs: true, snapPresentation: plunging);
            if (visualPivot != null && visualPivot != transform)
            {
                var position = visualPivot.localPosition;
                position.y = visualRestY + motor.PresentationYOffset;
                visualPivot.localPosition = position;
            }
        }

        bool TryBeginLedgeVault(Vector3 wishDir)
        {
            var cc = motor != null ? motor.Controller : null;
            if (cc == null || !cc.enabled) return false;

            Bounds b = cc.bounds;
            float footY = b.min.y;
            float radius = Mathf.Max(0.24f, cc.radius);

            // 1. 胸腰高度前向探测可攀矮墙/山石
            Vector3 chestOrigin = new Vector3(b.center.x, footY + 0.52f, b.center.z);
            if (!Physics.Raycast(chestOrigin, wishDir, out RaycastHit wallHit, vaultProbeDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;

            if (wallHit.collider == null || wallHit.collider is CharacterController
                || wallHit.transform.IsChildOf(transform)
                || wallHit.normal.y >= 0.58f
                || wallHit.collider.GetComponentInParent<Damageable>() != null)
                return false;

            // 2. 沿墙内侧向下探测平整落脚台面
            Vector3 stepIn = new Vector3(wallHit.point.x, footY, wallHit.point.z) + wishDir * (radius + 0.24f);
            Vector3 topProbeOrigin = stepIn + Vector3.up * (maxVaultHeight + 0.22f);
            if (!Physics.Raycast(topProbeOrigin, Vector3.down, out RaycastHit topHit, maxVaultHeight + 0.12f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;

            if (topHit.collider == null || topHit.collider is CharacterController
                || topHit.transform.IsChildOf(transform)
                || topHit.normal.y < 0.62f)
                return false;

            float deltaY = topHit.point.y - footY;
            if (deltaY < minVaultHeight || deltaY > maxVaultHeight)
                return false;

            // 3. 落脚点上方胶囊净空校验，绝不卡进天花板/岩石内部
            float height = Mathf.Max(1.4f, cc.height * transform.lossyScale.y);
            float checkRadius = Mathf.Max(0.18f, radius * 0.84f);
            Vector3 capBottom = topHit.point + Vector3.up * (checkRadius + 0.12f);
            Vector3 capTop = topHit.point + Vector3.up * Mathf.Max(checkRadius + 0.30f, height - checkRadius + 0.08f);
            if (Physics.CheckCapsule(capBottom, capTop, checkRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;

            float rootToFoot = transform.position.y - footY;
            vaultStartPos = transform.position;
            vaultLedgeLipPos = new Vector3(wallHit.point.x, topHit.point.y, wallHit.point.z);
            vaultEndPos = new Vector3(topHit.point.x, topHit.point.y + rootToFoot + 0.05f, topHit.point.z);
            vaultForward = wishDir;
            vaultElapsed = 0f;
            vaultDuration = Mathf.Lerp(0.24f, 0.36f, Mathf.InverseLerp(minVaultHeight, maxVaultHeight, deltaY));

            motor.StopDash();
            motor.ClearImpulse();
            speedX = 0f;
            speedZ = 0f;
            if (!Sfx.PlayTraversalCue(Sfx.TrvLedgeGrab, 0.72f))
                Sfx.Dodge();
            Vfx.RingBurst(new Vector3(wallHit.point.x, topHit.point.y + 0.04f, wallHit.point.z),
                0.15f, 0.85f, new Color(0.84f, 0.80f, 0.72f, 0.40f), 0.26f, true);
            return true;
        }

        void TickLedgeVault(float dt)
        {
            var cc = motor != null ? motor.Controller : null;
            if (cc == null || !cc.enabled)
            {
                vaultDuration = 0f;
                return;
            }

            vaultElapsed += dt;
            float t = Mathf.Clamp01(vaultElapsed / Mathf.Max(0.12f, vaultDuration));
            float yT = 1f - Mathf.Pow(1f - t, 3f);
            float xzT = t * t * (3f - 2f * t);
            float hopArc = Mathf.Sin(t * Mathf.PI) * 0.16f;

            Vector3 targetPos = new Vector3(
                Mathf.Lerp(vaultStartPos.x, vaultEndPos.x, xzT),
                Mathf.Lerp(vaultStartPos.y, vaultEndPos.y, yT) + hopArc,
                Mathf.Lerp(vaultStartPos.z, vaultEndPos.z, xzT));

            cc.Move(targetPos - transform.position);

            if (visualPivot != null)
            {
                float yaw = Mathf.Atan2(vaultForward.x, vaultForward.z) * Mathf.Rad2Deg;
                float vaultLean = Mathf.Sin(t * Mathf.PI) * 20f;
                visualPivot.rotation = Quaternion.Slerp(
                    visualPivot.rotation,
                    Quaternion.Euler(vaultLean, yaw + modelYawOffset, 0f),
                    1f - Mathf.Exp(-18f * dt));
            }

            if (t >= 1f)
            {
                vaultDuration = 0f;
                vaultCooldownUntil = Time.time + vaultCooldown;
                airJumpsLeft = maxAirJumps;
                coyoteTimer = coyoteTime;
                speedX = vaultForward.x * (moveSpeed * 0.55f);
                speedZ = vaultForward.z * (moveSpeed * 0.55f);
                if (visualPivot != null)
                {
                    float endYaw = Mathf.Atan2(vaultForward.x, vaultForward.z) * Mathf.Rad2Deg;
                    visualPivot.rotation = Quaternion.Euler(0f, endYaw + modelYawOffset, 0f);
                }
                motor.SnapToGround();
                Sfx.PlayTraversalCue(Sfx.TrvLedgeVaultLand, 0.66f);
                Vfx.RingBurst(transform.position + Vector3.up * 0.05f, 0.14f, 0.90f,
                    new Color(0.82f, 0.78f, 0.70f, 0.36f), 0.24f, true);
            }
        }
    }
}
