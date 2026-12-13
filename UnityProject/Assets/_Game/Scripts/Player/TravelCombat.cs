using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 跑图场景的战斗：参照原神 / 鸣潮的操作习惯
    ///   左键（或 J）普攻五连、E 缩地神行（突进）、Q 火眼金睛（范围爆发）、R 棒扫八荒（旋棒伤害）。
    /// 判定按角色朝向在三维空间做球形检测；没有攻击动画时用程序化挥臂补足动作感。
    /// </summary>
    [RequireComponent(typeof(Motor3D))]
    public class TravelCombat : MonoBehaviour
    {
        public const int FinisherAction = 10;
        internal const int BloodlustLevel = 5;
        float bloodlustReadyAt;
        public const int ThrustAction = 11;
        static readonly int[] ComboActions = { 1, 2, 3, ThrustAction, FinisherAction };
        static readonly string[] ComboClips = {
            "ATK_01_HorizontalSweep", "ATK_02_RisingSweep", "ATK_03_SpinSweep",
            "ATK_04_ForwardThrust", "ATK_05_HeavySmash"
        };
        static readonly int[] ComboEnd = { 30, 12, 26, 22, 44 };
        static readonly int[] ComboImpact = { 16, 6, 13, 13, 26 };
        static readonly int[] HitStart = { 14, 5, 11, 11, 26 };
        static readonly int[] HitEnd = { 18, 8, 15, 14, 28 };
        // Time from the start of each pass-by sound to the leading edge of its hit window.
        static readonly float[] SwingLeadSeconds = { .118f, .087f, .160f, .066f, .190f };
        // Zero-based frames in the 60 Hz native clips.
        // SpinSweep: tip crosses forward target on frame 25..29; chain on frame 31 while still sweeping CCW into ForwardThrust (zero rebound hitch).
        const int NativeSpinEnd = 42, NativeSpinContact = 25, NativeSpinContactEnd = 29, NativeSpinChain = 38, NativeSpinToThrustChain = 30;
        // ForwardThrust (u00..u34): u00 matches SpinSweep u31; sweeps into center u00..u06;
        // explosive thrust u06..u11 (Swing3 fires at u07); tip contacts target u11..u14; impact hold u11..u18;
        // snappy recoil chains to 5th Heavy Smash at u22 (or settles cleanly at u34 on 4-hit stop).
        const int NativeThrustEnd = 34, NativeThrustContact = 11, NativeThrustContactEnd = 14, NativeThrustBuffer = 8, NativeThrustChain = 22;
        const int NativeSmashEnd = 177 - 35, NativeSmashImpact = 76 - 35, NativeSmashChain = 89 - 35;
        internal const float NativeSmashImpactPhase = (float)NativeSmashImpact / NativeSmashEnd;
        const float ComboFps = 60f;
        const float BlendSeconds = 4f / ComboFps;

        [Header("普攻五连")]
        public float[] comboDamage = { 9f, 11f, 13f, 19f };
        public float[] comboDuration = { 0.32f, 0.36f, 0.42f, 0.56f };
        public float[] comboLunge = { 2.8f, 3.2f, 2.6f, 3.6f };
        public float[] comboRadius = { 1.7f, 1.8f, 2.0f, 2.2f };
        public int[] comboBufferFrames = { 8, 9, 11, 10 };
        public int[] comboTransitionFrames = { 13, 15, 18, 16 };
        [HideInInspector] public bool useCustomComboDurations;
        public float knockback = 6f;

        [Header("E 缩地神行")]
        public float dashDamage = 20f;
        public float dashRadius = 2.2f;
        public float dashImpulse = 22f;
        public float dashDuration = 0.28f;
        public float dashCooldown = 4f;
        public float dashInvulnTime = 0.25f;

        [Header("Q 火眼金睛")]
        public float eyeDamage = 32f;
        public float eyeRadius = 5.2f;
        public float eyeWindup = 0.45f;
        public float eyeKnockback = 9f;
        public float eyeCooldown = 12f;

        [Header("F 身外身法（前冲多段 + 残影）")]
        public float seventyTwoDamage = 7f;
        public float seventyTwoRadius = 2.0f;
        public int seventyTwoHits = 5;
        public float seventyTwoStep = 0.09f;
        public float seventyTwoImpulse = 7.5f;
        public float seventyTwoCooldown = 8f;
        public Color afterimageColor = new Color(0.55f, 0.9f, 1f, 0.45f);

        [Header("R 棒扫八荒")]
        public float skillDamage = 26f;
        public float skillRadius = 3.4f;
        public float skillKnockback = 11f;
        public float skillCooldown = 6f;
        public float skillDuration = 0.55f;

        [Header("输入")]
        public KeyCode attackKey = KeyCode.J;
        [Tooltip("左键也可以普攻（原神/鸣潮习惯）")]
        public bool mouseAttack = true;
        public KeyCode dashKey = KeyCode.E;
        public KeyCode eyeKey = KeyCode.Q;
        public KeyCode whirlKey = KeyCode.R;
        public KeyCode seventyTwoKey = KeyCode.F;

        [Header("打击感")]
        public bool enableHitStop = true;
        public float hitStopLight = 0.035f;
        public float hitStopHeavy = 0.065f;
        public float swingAngle = 75f;
        [Tooltip("普攻连招与技能转向角速度（°/s），平滑过渡避免段间瞬移硬甩")]
        public float comboTurnSpeedDeg = 540f;
        public float comboTurnSlerpRate = 18f;

        [Header("引用（留空自动找）")]
        public TravelController travel;
        public ManaPool mana;
        public WukongIK ik;
        public WukongPose pose;
        float skillMul = 1f;
        bool ikLogged;
        public CameraFollow cameraFollow;

        Motor3D motor;
        Animator anim;
        Damageable health;
        Transform armR, armL;
        ThirdPersonCamera tpCam;

        public int ComboIndex { get; private set; }
        public bool IsAttacking { get; private set; }
        /// <summary>当前是否正在常规普攻连段中（供 TravelController 让出 visualPivot 朝向写入权，避免与连招平滑转向抢权）。</summary>
        public bool IsNormalAttackActive => IsAttacking && IsNormalAttack(CurrentAction);
        /// <summary>当前是否正在由 TravelCombat 平滑驱动攻击朝向。</summary>
        public bool IsDrivingAttackFacing => IsAttacking && hasSmoothAttackRot;
        Quaternion smoothAttackTargetRot = Quaternion.identity;
        bool hasSmoothAttackRot;
        /// <summary>是否处于旋棍「棍花」护体攒势态。</summary>
        public bool IsStaffSpinning { get; internal set; }
        /// <summary>最近一次轻击连段的时间戳（供切手「识破 · 破棍式」判定 0.45s 追击窗）。</summary>
        public float LastLightAttackTime => lastLightAttackTime;
        /// <summary>当前是否处于可无缝衔接切手重击「破棍式」的轻击连段窗内。</summary>
        public bool IsInLightComboWindow =>
            (IsAttacking && IsNormalAttack(CurrentAction) && CurrentAction != FinisherAction)
            || (Time.time - lastLightAttackTime <= 0.45f && !IsAttacking);
        float lastLightAttackTime = -99f;
        public float DashCooldownRemaining { get { return Mathf.Max(0f, dashReadyAt - Time.time); } }
        public float EyeCooldownRemaining { get { return Mathf.Max(0f, eyeReadyAt - Time.time); } }
        public float SkillCooldownRemaining { get { return Mathf.Max(0f, skillReadyAt - Time.time); } }
        public float SeventyTwoCooldownRemaining { get { return Mathf.Max(0f, seventyTwoReadyAt - Time.time); } }
        public float SwingPhase { get; private set; }
        /// <summary>当前动作：0=空闲，1/2/3/11/10=普攻，4–9=技能。</summary>
        public int CurrentAction { get; private set; }
        /// <summary>当前动作进度 0..1（给武器摆动用）</summary>
        public float ActionPhase01 => IsAerialSmash ? aerialSmashPhase : IsAttacking && swingLen > 0.01f
            ? Mathf.Clamp01((Time.time - swingStart) / swingLen) : 0f;
        internal bool IsAerialSmash { get; private set; }
        internal float AerialSmashSettleUntil { get; private set; }
        internal float AerialSmashRecovery { get; private set; }
        float aerialSmashPhase;
        internal bool CanMoveDuringSmashRecovery => CurrentAction == FinisherAction
            && !IsAerialSmash && motor && motor.IsGrounded && ActionPhase01 >= (95f - 35f) / NativeSmashEnd;

        bool attackBuffered;
        Coroutine normalAttack;
        readonly AnimationClip[] authoredCombo = new AnimationClip[ComboActions.Length];
        bool comboPoseReady;
        int comboPoseAction;
        Vector3[] transitionPositions;
        Quaternion[] transitionRotations;
        ThirdPersonController dodgeController;
        AnimationClip AuthoredAttack => IsNormalAttack(CurrentAction) ? authoredCombo[ComboIndex] : null;
        Transform authoredSweepHips;
        static readonly Quaternion SweepRootCorrection = Quaternion.Euler(-90f, 0f, 0f);
        static readonly Vector3 SweepClipForward = Vector3.back;
        Transform[] sweepBones;
        Vector3[] sweepBasePositions;
        Quaternion[] sweepBaseRotations;
        public bool UsesAuthoredSweep => AuthoredAttack != null;
        public Vector3 AttackFacing { get; private set; } = Vector3.forward;
        public static bool IsNormalAttack(int action) => (action >= 1 && action <= 3) || action == ThrustAction || action == FinisherAction;

        public static float ImpactPhase(int action)
        {
            int index = System.Array.IndexOf(ComboActions, action);
            return index >= 0 ? (float)ComboImpact[index] / ComboEnd[index] : 0.58f;
        }

        public static float SampleAttack(float phase, int action, float ready, float windup, float impact, float recover)
        {
            float hit = ImpactPhase(action);
            float prep = hit * 0.55f;
            if (phase < prep) return Mathf.SmoothStep(ready, windup, phase / prep);
            if (phase < hit) return Mathf.SmoothStep(windup, impact, (phase - prep) / (hit - prep));
            return Mathf.SmoothStep(impact, recover, (phase - hit) / (1f - hit));
        }
        float dashReadyAt = -99f;
        float eyeReadyAt = -99f;
        float skillReadyAt = -99f;
        float seventyTwoReadyAt = -99f;
        float fireDemonReadyAt = -99f;
        float cloudReadyAt = -99f;
        SkinnedMeshRenderer playerSmr;
        StaffVisual staffVisual;
        WukongNativeVisual nativeVisual;
        float hitStopRestoreScale;
        bool hitStopActive;
        float dodgeCounterUntil = -99f;
        float perfectCounterUntil = -99f;
        Transform perfectCounterTarget;
        Coroutine slowMoRoutine;
        float swingStart = -99f;
        float swingLen = 0.1f;
        bool swingHeavy;
        readonly HashSet<Damageable> hitThisSwing = new HashSet<Damageable>();
        readonly List<Renderer> hiddenDashRenderers = new List<Renderer>();
        SpriteRenderer fireAvatar;
        Sprite fireSprite;
        TrailRenderer fireWake;
        Material fireWakeMaterial;
        readonly FireSlashWake[] fireSlashes = new FireSlashWake[9];
        FireSlashWake activeFireSlash;
        internal float FireLandingTime { get; private set; } = -10f;

        void Awake()
        {
            motor = GetComponent<Motor3D>();
            anim = GetComponentInChildren<Animator>();
            health = GetComponent<Damageable>();
            if (travel == null) travel = GetComponent<TravelController>();
            if (cameraFollow == null) cameraFollow = FindObjectOfType<CameraFollow>();
            FindArms();
            playerSmr = GetComponentInChildren<SkinnedMeshRenderer>();
            staffVisual = GetComponent<StaffVisual>();
            nativeVisual = GetComponent<WukongNativeVisual>();
            ik = GetComponentInChildren<WukongIK>();
            pose = GetComponentInChildren<WukongPose>();
            if (anim != null)
            {
                authoredSweepHips = anim.transform.Find("mixamorig:Hips");
                if (authoredSweepHips != null)
                {
                    for (int index = 0; index < ComboClips.Length; index++)
                    {
                        string folder = index < 2 ? "WukongComboOpening/" : "WukongComboV24/";
                        foreach (AnimationClip clip in Resources.LoadAll<AnimationClip>(folder + ComboClips[index]))
                        {
                            if (!clip.legacy || clip.length <= 0f || clip.name.StartsWith("__preview__")) continue;
                            authoredCombo[index] = clip;
                            break;
                        }
                    }
                    sweepBones = System.Array.FindAll(anim.GetComponentsInChildren<Transform>(),
                        bone => bone.name.StartsWith("mixamorig:", System.StringComparison.OrdinalIgnoreCase));
                    sweepBasePositions = new Vector3[sweepBones.Length];
                    sweepBaseRotations = new Quaternion[sweepBones.Length];
                    transitionPositions = new Vector3[sweepBones.Length];
                    transitionRotations = new Quaternion[sweepBones.Length];
                }
            }
            dodgeController = GetComponent<ThirdPersonController>();
        }

        void OnEnable()
        {
            if (health != null) health.Damaged += OnDamaged;
            if (travel != null) travel.PerfectDodged += OnPerfectDodged;
        }

        void OnDisable()
        {
            if (health != null) health.Damaged -= OnDamaged;
            if (travel != null) travel.PerfectDodged -= OnPerfectDodged;
            StopAllCoroutines();
            EndSlowMo();
            EndHitStop();
            ResetActionState();
            if (health != null) health.invulnerable = false;
        }

        void OnDamaged(DamageInfo info)
        {
            if (health != null && !health.IsAlive)
            {
                StopAllCoroutines();
                EndHitStop();
                ResetActionState();
            }
        }

        void InterruptNormalAttack()
        {
            if (!IsNormalAttack(CurrentAction)) return;
            if (normalAttack != null) StopCoroutine(normalAttack);
            ResetActionState();
        }

        void FindArms()
        {
            foreach (var t in GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToLower();
                if (armR == null && n.EndsWith("rightarm")) armR = t;
                else if (armL == null && n.EndsWith("leftarm")) armL = t;
            }
        }

        void Update()
        {
            if ((health != null && !health.IsAlive) || (dodgeController != null && dodgeController.IsDodging))
            {
                InterruptNormalAttack();
                return;
            }
            if (travel != null && travel.IsDodging && Time.unscaledTime > perfectCounterUntil)
            {
                return;
            }
            // Recover from an interrupted coroutine so a missing cleanup cannot lock all input.
            if (IsAttacking && Time.time - swingStart > 8f)
            {
                StopAllCoroutines();
                EndHitStop();
                ResetActionState();
                if (health != null) health.invulnerable = false;
                Debug.LogWarning("[TravelCombat] 动作超过安全时限，已解除战斗输入锁。");
            }
            // UI（主菜单/暂停/技能面板/随身行囊/结算）打开或刚关闭防穿透期间，不响应战斗输入
            if (InkGoldUI.IsInputBlocked)
            {
                if (InkGoldUI.IsAnyModalOpen)
                    SkillLoadout.UIOpen = true;
                return;
            }
            if (SkillLoadout.UIOpen)
            {
                if (!InkGoldUI.IsAnyModalOpen) SkillLoadout.UIOpen = false;
                else return;
            }
            if (Time.timeScale <= 0.001f) return;
            TickSmoothAttackFacing(Time.deltaTime);
            // 飞行等外部移动接管期间或棍花旋棍期间禁止地面普攻抢权
            if (travel != null && travel.ExternalMovementOverride) return;
            if (IsStaffSpinning) return;


            // 技能按键由 SkillLoadout 统一派发（支持键鼠左键/J 与 Xbox/PS 手柄 X/□ 轻击）
            bool padLightAttack = !Zaomeng.UI3A.InputPromptAdapter.IsLeftTriggerHeld() && Input.GetKeyDown(KeyCode.JoystickButton2);
            if (Input.GetKeyDown(attackKey) || (mouseAttack && Input.GetMouseButtonDown(0)) || padLightAttack)
            {
                RequestNormalAttack();
            }


        }

        void ResetActionState()
        {
            if (CurrentAction == 8) EndFireForm();
            if (CurrentAction == 4 && motor != null) motor.StopDash();
            RestoreDashVisibility();
            IsAerialSmash = false;
            AerialSmashRecovery = 0f;
            IsAttacking = false;
            SwingPhase = 0f;
            CurrentAction = 0;
            swingStart = -99f;
            attackBuffered = false;
            ComboIndex = 0;
            normalAttack = null;
            comboPoseReady = false;
            comboPoseAction = 0;
            hasSmoothAttackRot = false;
            if (pose != null && pose.Active) pose.End();
            hitThisSwing.Clear();
        }

        void SetSmoothAttackFacing(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            dir.Normalize();
            AttackFacing = dir;
            if (travel != null && travel.visualPivot != null)
            {
                float aimYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                smoothAttackTargetRot = Quaternion.Euler(0f, aimYaw + travel.modelYawOffset, 0f);
                hasSmoothAttackRot = true;
            }
        }

        void TickSmoothAttackFacing(float dt)
        {
            if (!hasSmoothAttackRot || !IsAttacking || travel == null || travel.visualPivot == null) return;
            float maxStep = Mathf.Max(220f, comboTurnSpeedDeg) * dt;
            Quaternion stepRot = Quaternion.RotateTowards(travel.visualPivot.rotation, smoothAttackTargetRot, maxStep);
            float slerpT = 1f - Mathf.Exp(-Mathf.Max(6f, comboTurnSlerpRate) * dt);
            travel.visualPivot.rotation = Quaternion.Slerp(stepRot, smoothAttackTargetRot, slerpT * 0.35f);
        }

        void HideForDash()
        {
            // Both native rigs can switch visibility on the first skill frame.
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled) continue;
                hiddenDashRenderers.Add(renderer);
                renderer.enabled = false;
            }
        }

        void RestoreDashVisibility()
        {
            foreach (var renderer in hiddenDashRenderers)
                if (renderer != null) renderer.enabled = true;
            hiddenDashRenderers.Clear();
        }

        Vector3 Facing
        {
            get
            {
                Vector3 f = (travel != null && travel.visualPivot != null)
                    ? Quaternion.Euler(0f, -travel.modelYawOffset, 0f) * travel.visualPivot.forward
                    : transform.forward;
                f.y = 0f;
                return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
            }
        }

        int BufferFrame(int index) =>
            index == 0 ? 0 : Mathf.Clamp(ComboValue(comboBufferFrames, index, 8), 0, ComboEnd[index] - 1);

        int TransitionFrame(int index) =>
            index < 2 ? ComboEnd[index] : Mathf.Clamp(ComboValue(comboTransitionFrames, index, 16), HitEnd[index] + 1, ComboEnd[index]);

        static int ComboValue(int[] values, int index, int fallback) =>
            values != null && index < values.Length ? values[index] : fallback;

        /// <summary>当前动作是否允许被闪避立刻取消（普攻全程可闪避，地面技能进入 76% 后摇后也允许闪避脱身）。</summary>
        public bool CanCancelCurrentActionForDodge =>
            !IsAttacking
            || IsNormalAttack(CurrentAction)
            || (!IsAerialSmash && CurrentAction != 8 && ActionPhase01 >= 0.76f);

        public void CancelNormalAttackForDodge()
        {
            if (IsAttacking && CanCancelCurrentActionForDodge)
            {
                StopAllCoroutines();
                EndHitStop();
                ResetActionState();
                if (health != null) health.invulnerable = false;
            }
            dodgeCounterUntil = Time.time + 0.48f;
        }

        /// <summary>
        /// 双轨协调接口：驱动当前原生猴哥挥棒动画（微澜突刺 / 惊涛旋扫 / 破霄重砸），
        /// 并在棒头真实触击的精确动画帧回调 onImpactFrame（支持普攻中途切手变招，将来换 V4 新动捕时自动让位于 V4 轨）。
        /// </summary>
        public bool PlayRuyiSizeShiftStrike(int realm, System.Action onImpactFrame)
        {
            if (health != null && !health.IsAlive) return false;
            if (travel != null && travel.ExternalMovementOverride) return false;

            // 允许在普攻连招途中流畅切手变招；技能释放中不强行打断
            if (IsAttacking)
            {
                if (!IsNormalAttack(CurrentAction)) return false;
                if (normalAttack != null) StopCoroutine(normalAttack);
                EndHitStop();
                ResetActionState();
            }

            normalAttack = StartCoroutine(RuyiSizeShiftRoutine(Mathf.Clamp(realm, 1, 3), onImpactFrame));
            return true;
        }

        /// <summary>
        /// 轻击切手变招「识破 · 破棍式 / 斩棍式」动作通道：
        /// 立即打断当前轻击后摇，在极短出招帧内完成锁敌垫步与爆发打击回调。
        /// </summary>
        public bool PlaySeeThroughCounterStrike(bool resoluteSuccess, bool isSecondStage, System.Action onImpactFrame)
        {
            if (health != null && !health.IsAlive) return false;
            if (travel != null && travel.ExternalMovementOverride) return false;
            if (IsAttacking && !IsNormalAttack(CurrentAction)) return false;

            if (IsAttacking)
            {
                if (normalAttack != null) StopCoroutine(normalAttack);
                EndHitStop();
                ResetActionState();
            }

            normalAttack = StartCoroutine(SeeThroughCounterRoutine(resoluteSuccess, isSecondStage, onImpactFrame));
            return true;
        }

        IEnumerator SeeThroughCounterRoutine(bool resoluteSuccess, bool isSecondStage, System.Action onImpactFrame)
        {
            IsAttacking = true;
            hitThisSwing.Clear();
            skillMul = 1f;
            swingHeavy = true;

            Vector3 dir = ResolveComboAttackFacing(out _);
            SetSmoothAttackFacing(dir);

            float impactPhase;
            float lungeForce;
            if (isSecondStage)
            {
                ComboIndex = 4;
                CurrentAction = FinisherAction; // 斩棍式：跃起重劈
                swingLen = 0.78f;
                impactPhase = NativeSmashImpactPhase;
                lungeForce = 9.5f;
                Sfx.StaffSwing(4);
            }
            else if (resoluteSuccess)
            {
                ComboIndex = 2;
                CurrentAction = 3; // 破棍式（识破成功）：霸体反扫爆击
                swingLen = 0.46f;
                impactPhase = 0.34f;
                lungeForce = 11.8f;
                Sfx.StaffSwing(2);
            }
            else
            {
                ComboIndex = 3;
                CurrentAction = ThrustAction; // 轻击切手重击：疾步破棍挑刺
                swingLen = 0.42f;
                impactPhase = 0.32f;
                lungeForce = 10.2f;
                Sfx.StaffSwing(3);
            }

            swingStart = Time.time;
            if (motor != null) motor.AddImpulse(dir * lungeForce);

            bool impactFired = false;
            while (Time.time - swingStart < swingLen)
            {
                float phase = ActionPhase01;
                SwingPhase = phase;
                if (!impactFired && phase >= impactPhase)
                {
                    impactFired = true;
                    onImpactFrame?.Invoke();
                }
                yield return null;
            }

            if (!impactFired)
                onImpactFrame?.Invoke();

            ResetActionState();
        }

        IEnumerator RuyiSizeShiftRoutine(int realm, System.Action onImpactFrame)
        {
            IsAttacking = true;
            hitThisSwing.Clear();
            skillMul = 1f;
            swingHeavy = realm >= 2;

            // 自动朝向锁定目标或最近前方敌人，确保重击不打空
            Vector3 dir = Facing;
            var lockDir = Zaomeng.Systems.Combat.CombatLockOnDirector.Instance;
            Transform aimTarget = lockDir != null ? lockDir.CurrentTarget : null;
            if (aimTarget != null)
            {
                Vector3 toLock = aimTarget.position - transform.position;
                toLock.y = 0f;
                if (toLock.sqrMagnitude > 0.04f && toLock.magnitude <= 14f)
                    dir = toLock.normalized;
            }
            else
            {
                var nearest = FindNearestEnemy(8.5f);
                if (nearest != null)
                {
                    Vector3 toNear = nearest.transform.position - transform.position;
                    toNear.y = 0f;
                    if (toNear.sqrMagnitude > 0.04f) dir = toNear.normalized;
                }
            }

            SetSmoothAttackFacing(dir);

            float impactPhase;
            float lungeForce;
            if (realm >= 3)
            {
                ComboIndex = 4;
                CurrentAction = FinisherAction; // ATK_05_HeavySmash 擎天重砸
                swingLen = 1.02f;
                impactPhase = NativeSmashImpactPhase;
                lungeForce = 7.2f;
                Sfx.StaffSwing(4);
            }
            else if (realm == 2)
            {
                ComboIndex = 2;
                CurrentAction = 3; // ATK_03_SpinSweep 如意横扫
                swingLen = 0.62f;
                impactPhase = (float)NativeSpinContact / NativeSpinEnd;
                lungeForce = 8.0f;
                Sfx.StaffSwing(2);
            }
            else
            {
                ComboIndex = 3;
                CurrentAction = ThrustAction; // ATK_04_ForwardThrust 疾点挑击
                swingLen = 0.46f;
                impactPhase = (float)NativeThrustContact / NativeThrustEnd;
                lungeForce = 10.5f;
                Sfx.StaffSwing(3);
            }

            swingStart = Time.time;
            if (motor != null) motor.AddImpulse(dir * lungeForce);

            bool impactFired = false;
            while (Time.time - swingStart < swingLen)
            {
                float phase = ActionPhase01;
                SwingPhase = phase;
                if (!impactFired && phase >= impactPhase)
                {
                    impactFired = true;
                    onImpactFrame?.Invoke();
                }
                yield return null;
            }

            if (!impactFired)
                onImpactFrame?.Invoke();

            ResetActionState();
        }

        public void OnDodgeStarted(Vector3 dir)
        {
            dodgeCounterUntil = Time.time + 0.48f;
        }

        void OnPerfectDodged(DamageInfo info)
        {
            perfectCounterUntil = Time.unscaledTime + 1.35f;
            perfectCounterTarget = info.source != null ? info.source.transform : null;
            if (mana != null) mana.Restore(12f);
            // 统一交由 CombatFeelJuice 驱动 3A 完美闪避子弹时间 + 动态 FOV 呼吸 + 后处理闪帧，彻底杜绝双套 TimeScale 抢权
            Zaomeng.Systems.Combat.CombatFeelJuice.TriggerPerfectDodgeSlowmo();
            Toast.Show("极限闪避 · 左键瞬步反击", 0.9f);
        }

        void EndSlowMo()
        {
            if (slowMoRoutine != null)
            {
                StopCoroutine(slowMoRoutine);
                slowMoRoutine = null;
            }
            Zaomeng.Systems.Combat.CombatFeelJuice.CancelSlowmoImmediate();
            if (!hitStopActive && Time.timeScale > 0.001f && Time.timeScale < 0.99f)
                Time.timeScale = 1f;
        }

        IEnumerator PerfectDodgeSlowMo(float duration, float scale)
        {
            if (!hitStopActive && Time.timeScale > 0.001f)
                Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(duration);
            if (!hitStopActive && Time.timeScale > 0.001f && Time.timeScale < 0.99f)
                Time.timeScale = 1f;
            slowMoRoutine = null;
        }

        void RequestNormalAttack()
        {
            if (IsAttacking)
            {
                // 第 5 式重砸前中段不提前吞招，后段收招（>= 0.72）开放预存下一轮第一式，手感无缝衔接
                if (CurrentAction == FinisherAction)
                {
                    if (ActionPhase01 >= 0.72f) attackBuffered = true;
                    return;
                }
                bool nativeThrust = CurrentAction == ThrustAction && nativeVisual != null && nativeVisual.HasForwardThrust;
                bool canBuffer = nativeThrust
                    ? ActionPhase01 * NativeThrustEnd >= NativeThrustBuffer
                    : ActionPhase01 * ComboEnd[ComboIndex] >= BufferFrame(ComboIndex);
                if (IsNormalAttack(CurrentAction) && (CurrentAction == 2 || canBuffer))
                    attackBuffered = true;
                return;
            }

            if (Time.unscaledTime <= perfectCounterUntil)
            {
                perfectCounterUntil = -99f;
                dodgeCounterUntil = -99f;
                EndSlowMo();
                if (travel != null) travel.EndDodgeEarly();
                normalAttack = StartCoroutine(DodgeCounterRoutine(true));
                return;
            }

            if (Time.time <= dodgeCounterUntil && (travel == null || !travel.IsDodging))
            {
                dodgeCounterUntil = -99f;
                normalAttack = StartCoroutine(DodgeCounterRoutine(false));
                return;
            }

            ComboIndex = 0;
            normalAttack = StartCoroutine(motor && !motor.IsGrounded
                ? AerialSmashRoutine() : SwingRoutine());
        }

        IEnumerator DodgeCounterRoutine(bool perfect)
        {
            IsAttacking = true;
            ComboIndex = 3;
            CurrentAction = ThrustAction;
            swingStart = Time.time;
            swingLen = perfect ? 0.36f : 0.30f;
            swingHeavy = perfect;
            skillMul = 1f;
            hitThisSwing.Clear();

            Vector3 dir = Facing;
            Damageable target = null;
            if (perfect && perfectCounterTarget != null)
            {
                var d = perfectCounterTarget.GetComponentInParent<Damageable>();
                if (d != null && d.IsAlive && Vector3.Distance(transform.position, d.transform.position) <= 9f)
                    target = d;
            }
            if (target == null) target = FindNearestEnemy(7.5f);
            if (target != null)
            {
                Vector3 toTarget = target.transform.position - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.01f) dir = toTarget.normalized;
            }
            SetSmoothAttackFacing(dir);

            if (perfect)
            {
                Vfx.SpawnActiveAfterimage(transform, new Color(1f, 0.84f, 0.30f, 0.75f), 0.42f);
                Sfx.CombatCue("StaffComboSmashImpact", 0.78f, 0.03f);
                SkillStroke.Dab(SkillStroke.Paint.Crescent,
                                transform.position + Vector3.up * 1.15f + dir * 0.9f,
                                dir * 4f, 2.8f, 0.22f, 18f);
            }
            else
            {
                Sfx.StaffSwing(3);
            }

            if (motor != null) motor.AddImpulse(dir * (perfect ? 14f : 8.5f));

            bool hitApplied = false;
            while (Time.time - swingStart < swingLen)
            {
                float phase = ActionPhase01;
                if (!hitApplied && phase >= 0.28f)
                {
                    hitApplied = true;
                    float dmg = perfect ? 38f : 20f;
                    float rad = perfect ? 2.5f : 1.9f;
                    Vector3 center = transform.position + Vector3.up * 1.0f + AttackFacing * 1.15f;
                    ApplyDamage(center, rad, dmg, AttackFacing * knockback * (perfect ? 1.5f : 0.9f),
                                perfect, false, false);
                    if (perfect)
                    {
                        Shake(0.32f);
                        if (enableHitStop && !Application.isBatchMode)
                            StartCoroutine(HitStop(0.06f));
                    }
                }
                yield return null;
            }

            ResetActionState();
        }

        IEnumerator AerialSmashRoutine()
        {
            const float impactPhase = NativeSmashImpactPhase;
            IsAttacking = true;
            IsAerialSmash = true;
            CurrentAction = FinisherAction;
            ComboIndex = ComboActions.Length - 1;
            AttackFacing = Facing;
            swingStart = Time.time;
            swingLen = 1f;
            swingHeavy = true;
            skillMul = 1f;
            const float dropStart = (66f - 35f) / NativeSmashEnd;
            const float plantedEnd = (87f - 35f) / NativeSmashEnd;
            aerialSmashPhase = dropStart;
            motor.SetPlanar(Vector3.zero);
            motor.ClearImpulse();
            Sfx.StaffSwing(ComboIndex);
            motor.BeginPlunge(24f);
            do
            {
                yield return null;
                aerialSmashPhase = Mathf.Lerp(dropStart, impactPhase - .006f, (Time.time - swingStart) / .13f);
            } while (!motor.IsGrounded);

            aerialSmashPhase = impactPhase;
            hitThisSwing.Clear();
            Vector3 point = transform.position;
            point.y = motor.Controller.bounds.min.y + motor.Controller.skinWidth;
            float radius = ComboValue(comboRadius, ComboIndex, 2.2f);
            Sfx.StaffGround();
            Vector3 groundPoint;
            Vector3 groundNormal;
            if (TryFindSmashGround(transform.position + AttackFacing * 1.15f, 1.4f, out groundPoint, out groundNormal)
                || TryFindSmashGround(transform.position + AttackFacing * 0.55f, 1.2f, out groundPoint, out groundNormal))
            {
                Vfx.HeavySmash(groundPoint, groundNormal, radius);
            }
            ApplyDamage(point + Vector3.up * .45f, radius, ComboValue(comboDamage, ComboIndex, 16f),
                Vector3.forward * knockback, true, false, true);
            Shake(.40f);
            if (enableHitStop && !Application.isBatchMode) StartCoroutine(HitStop(.055f));

            float landedAt = Time.time;
            while (Time.time - landedAt < .48f)
            {
                yield return null;
                float elapsed = Time.time - landedAt;
                aerialSmashPhase = Mathf.Lerp(impactPhase, plantedEnd, elapsed / .23f);
                AerialSmashRecovery = Mathf.InverseLerp(.12f, .45f, elapsed);
            }
            AerialSmashSettleUntil = Time.time + .15f;
            ResetActionState();
        }

        bool TryFindSmashGround(Vector3 horizontalTarget, float maxBelowFeet, out Vector3 groundPoint, out Vector3 groundNormal)
        {
            Vector3 probe = new Vector3(horizontalTarget.x, transform.position.y + 1.1f, horizontalTarget.z);
            float nearest = float.PositiveInfinity;
            groundPoint = default;
            groundNormal = Vector3.up;
            foreach (RaycastHit hit in Physics.RaycastAll(probe, Vector3.down, 1.1f + maxBelowFeet, ~0,
                                                          QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= nearest || hit.normal.y < 0.5f
                    || hit.transform.IsChildOf(transform)
                    || hit.collider.GetComponentInParent<Damageable>() != null)
                    continue;
                nearest = hit.distance;
                groundPoint = hit.point;
                groundNormal = hit.normal;
            }
            return !float.IsPositiveInfinity(nearest);
        }

        /// <summary>
        /// 按技能 ID 释放（由装配系统调用）。改为消耗法力，不再有冷却。
        /// 返回是否成功释放。
        /// </summary>
        public bool ExecuteSkill(SkillId id)
        {
            if (health != null && !health.IsAlive) return false;
            // 3A 动作取消（Attack-to-Skill Cancel）：普攻连招任意时刻按技能流畅取消出招；其他技能中仅允许 76% 后摇取消
            bool canCancelForSkill = !IsAttacking
                || IsNormalAttack(CurrentAction)
                || (!IsAerialSmash && CurrentAction != 8 && ActionPhase01 >= 0.76f);
            if (!canCancelForSkill) return false;

            var info = SkillBook.Get(id);
            if (info == null) return false;

            if (mana == null) mana = GetComponent<ManaPool>();
            float cost = Progress.SkillManaCost(id);
            if (mana != null && !mana.Has(cost))
            {
                Sfx.NoMana();
                Toast.Show("法力不足（需要 " + Mathf.RoundToInt(cost) + "）", 1.0f);
                return false;
            }

            if (IsAttacking)
            {
                StopAllCoroutines();
                EndHitStop();
                ResetActionState();
                if (health != null) health.invulnerable = false;
            }

            // 放技能起手同步平滑转向当前锁定/意向方向，让普攻取消接技能指哪打哪且无硬甩
            SetSmoothAttackFacing(ResolveComboAttackFacing(out _));

            switch (id)
            {
                case SkillId.FlameDash: StartCoroutine(DashRoutine()); break;
                case SkillId.EyeBeam: StartCoroutine(EyeRoutine()); break;
                case SkillId.FlameStorm: StartCoroutine(WhirlRoutine()); break;
                case SkillId.SeventyTwo: StartCoroutine(SeventyTwoRoutine()); break;
                case SkillId.FireDemonSlash: StartCoroutine(FireDemonRoutine()); break;
                case SkillId.CloudSomersault: StartCoroutine(CloudRoutine()); break;
                default: return false;
            }

            if (mana != null) mana.TrySpend(cost);
            skillMul = Progress.SkillDamageMul(id);

            // 六脉主招专属化境绝学（实时灌注斗意 / 气血 / 法力返还）
            var stance = Zaomeng.Systems.Combat.StaffFocusStanceSystem.Instance;
            switch (id)
            {
                case SkillId.FlameDash:
                    if (SpellTalentCatalog.Has(SpellTalentId.MainDashApex))
                    {
                        stance?.AddFocus(35f, silent: true);
                        if (health != null && health.IsAlive) health.Heal(12f);
                    }
                    break;
                case SkillId.EyeBeam:
                    if (SpellTalentCatalog.Has(SpellTalentId.MainEyeApex))
                        stance?.AddFocus(45f, silent: true);
                    break;
                case SkillId.FlameStorm:
                    if (SpellTalentCatalog.Has(SpellTalentId.MainStormApex))
                    {
                        stance?.AddFocus(40f, silent: true);
                        if (health != null && health.IsAlive) health.Heal(16f);
                    }
                    break;
                case SkillId.SeventyTwo:
                    if (SpellTalentCatalog.Has(SpellTalentId.MainCloneApex))
                        stance?.AddFocus(55f, silent: true);
                    break;
                case SkillId.FireDemonSlash:
                    if (SpellTalentCatalog.Has(SpellTalentId.MainSlashApex))
                        stance?.AddFocus(70f, silent: true);
                    break;
                case SkillId.CloudSomersault:
                    if (SpellTalentCatalog.Has(SpellTalentId.MainCloudApex))
                    {
                        stance?.AddFocus(35f, silent: true);
                        mana?.Restore(10f);
                    }
                    break;
            }

            return true;
        }

        public float CooldownOf(SkillId id)
        {
            switch (id)
            {
                case SkillId.FlameDash: return Mathf.Max(0f, dashReadyAt - Time.time);
                case SkillId.EyeBeam: return Mathf.Max(0f, eyeReadyAt - Time.time);
                case SkillId.FlameStorm: return Mathf.Max(0f, skillReadyAt - Time.time);
                case SkillId.SeventyTwo: return Mathf.Max(0f, seventyTwoReadyAt - Time.time);
                case SkillId.FireDemonSlash: return Mathf.Max(0f, fireDemonReadyAt - Time.time);
                case SkillId.CloudSomersault: return Mathf.Max(0f, cloudReadyAt - Time.time);
            }
            return 0f;
        }

        /// <summary>供自动测试调用：等价于点一次左键。</summary>
        public void DebugAttack()
        {
            RequestNormalAttack();
        }

        public void DebugDash()
        {
            if (!IsAttacking && Time.time >= dashReadyAt) StartCoroutine(DashRoutine());
        }

        public void DebugEye()
        {
            if (!IsAttacking && Time.time >= eyeReadyAt) StartCoroutine(EyeRoutine());
        }

        public void DebugWhirl()
        {
            if (!IsAttacking && Time.time >= skillReadyAt) StartCoroutine(WhirlRoutine());
        }

        Vector3 ResolveComboAttackFacing(out float nearestTargetDist)
        {
            nearestTargetDist = -1f;
            Vector3 desiredDir = Facing;
            bool hasMoveWish = travel != null && travel.LastWishDirection.sqrMagnitude > 0.04f;
            if (hasMoveWish)
                desiredDir = travel.LastWishDirection.normalized;

            // 1. 最高优先级：手动锁敌目标（12m 内）
            var lockDir = Zaomeng.Systems.Combat.CombatLockOnDirector.Instance;
            Transform lockTr = lockDir != null ? lockDir.CurrentTarget : null;
            if (lockTr != null)
            {
                Vector3 toLock = lockTr.position - transform.position;
                toLock.y = 0f;
                float d = toLock.magnitude;
                if (d > 0.05f && d <= 12f)
                {
                    nearestTargetDist = d;
                    return toLock / d;
                }
            }

            // 2. 3A 软吸附索敌：在期望方向扇形内自动微调朝向最近活体敌人，彻底告别后几棍搓空气
            Damageable softTarget = FindNearestEnemy(hasMoveWish ? 5.2f : 4.8f, desiredDir, minDot: hasMoveWish ? 0.35f : 0.25f);
            if (softTarget != null)
            {
                Vector3 toEnemy = softTarget.transform.position - transform.position;
                toEnemy.y = 0f;
                float d = toEnemy.magnitude;
                if (d > 0.05f)
                {
                    nearestTargetDist = d;
                    return toEnemy / d;
                }
            }

            return desiredDir;
        }

        IEnumerator SwingRoutine()
        {
            IsAttacking = true;
            AttackFacing = Facing;
            for (int index = 0; ; index = (index + 1) % ComboActions.Length)
            {
                ComboIndex = index;
                CurrentAction = ComboActions[index];
                if (CurrentAction != FinisherAction) lastLightAttackTime = Time.time;
                attackBuffered = false;
                swingStart = Time.time;

                // 每一式起手动态刷新朝向与软吸附目标，通过平滑角速度插值转向 visualPivot（配合 V13 连续五连弧线，杜绝硬甩）
                SetSmoothAttackFacing(ResolveComboAttackFacing(out float softTargetDist));
                // 中近距软追身垫步（2.1m ~ 4.4m），让出棍自然贴近敌身
                if (softTargetDist >= 2.1f && softTargetDist <= 4.4f && motor != null && motor.IsGrounded)
                {
                    float magStep = Mathf.Clamp((softTargetDist - 1.65f) * 2.1f, 1.4f, 4.8f);
                    motor.AddImpulse(AttackFacing * magStep);
                }
                bool nativeSpin = !useCustomComboDurations && CurrentAction == 3 && nativeVisual != null && nativeVisual.HasSpinSweep;
                bool nativeThrust = !useCustomComboDurations && CurrentAction == ThrustAction && nativeVisual != null && nativeVisual.HasForwardThrust;
                bool nativeSmash = !useCustomComboDurations && CurrentAction == FinisherAction && nativeVisual != null && nativeVisual.HasHeavySmash;
                bool nativeAuthored = nativeSpin || nativeThrust || nativeSmash;
                int endFrame = nativeSpin ? NativeSpinEnd : nativeThrust ? NativeThrustEnd : nativeSmash ? NativeSmashEnd : ComboEnd[index];
                int hitStart = nativeSpin ? NativeSpinContact : nativeThrust ? NativeThrustContact : nativeSmash ? NativeSmashImpact : HitStart[index];
                int hitEnd = nativeSpin ? NativeSpinContactEnd : nativeThrust ? NativeThrustContactEnd : nativeSmash ? NativeSmashImpact + 1 : HitEnd[index];
                int chainFrame = nativeSpin
                    ? (nativeVisual.HasForwardThrust ? NativeSpinToThrustChain : NativeSpinChain)
                    : nativeThrust ? NativeThrustChain
                    : nativeSmash ? NativeSmashChain
                    : (CurrentAction == FinisherAction && !useCustomComboDurations)
                        ? Mathf.Min(endFrame, Mathf.Max(HitEnd[index], ComboImpact[index]) + 1)
                        : TransitionFrame(index);
                // Keep the opening pair on gameplay timing unless V4 Hero explicitly enables 1:1 Black Myth durations.
                swingLen = (!useCustomComboDurations && index == 0) ? 0.51f
                    : (!useCustomComboDurations && index == 1) ? 0.28f
                    : (!useCustomComboDurations && nativeAuthored) ? endFrame / ComboFps
                    : (!useCustomComboDurations && AuthoredAttack != null) ? AuthoredAttack.length
                    : Mathf.Max(0.12f, ComboValue(comboDuration, index, ComboEnd[index] / ComboFps));
                swingHeavy = CurrentAction == FinisherAction;
                hitThisSwing.Clear();
                skillMul = 1f;

                float damage = ComboValue(comboDamage, index, 16f);
                float radius = ComboValue(comboRadius, index, 1.7f);
                float previousFrame = -1f;
                float swingSoundFrame = Mathf.Max(0f, hitStart - SwingLeadSeconds[index] * endFrame / swingLen);
                while (true)
                {
                    bool reachedEnd = Time.time >= swingStart + swingLen;
                    float frame = reachedEnd ? endFrame : ActionPhase01 * endFrame;
                    if (nativeAuthored) frame += 0.0001f; // Include exact boundary frames after float time subtraction.
                    if (previousFrame < swingSoundFrame && frame >= swingSoundFrame) Sfx.StaffSwing(index);
                    int lungeFrame = swingHeavy ? 15 : CurrentAction == ThrustAction ? 7 : 6;
                    if (!nativeAuthored && previousFrame < lungeFrame && frame >= lungeFrame && motor.IsGrounded)
                        motor.AddImpulse(AttackFacing * ComboValue(comboLunge, index, 4.4f));

                    int impactFrame = nativeSmash ? NativeSmashImpact : ComboImpact[index];
                    if (swingHeavy && previousFrame < impactFrame && frame >= impactFrame)
                    {
                        Sfx.CombatCue("StaffComboSmashImpact", .9f, .012f);
                        if (motor == null || motor.IsGrounded)
                        {
                            Vector3 tip = staffVisual != null ? staffVisual.AttackTip : transform.position + AttackFacing * 1.15f;
                            Vector3 flat = new Vector3(tip.x - transform.position.x, 0f, tip.z - transform.position.z);
                            if (Vector3.Dot(flat, AttackFacing) < 0.75f)
                                tip = transform.position + AttackFacing * 1.15f;
                            Vector3 groundPoint;
                            Vector3 groundNormal;
                            bool v4HandlesSmashVfx = Zaomeng.Player.WukongV4RuntimeAdapter.Instance != null && Zaomeng.Player.WukongV4RuntimeAdapter.Instance.IsUsingV4Hero;
                            if (!v4HandlesSmashVfx && TryFindSmashGround(tip, 1.3f, out groundPoint, out groundNormal))
                                Vfx.HeavySmash(groundPoint, groundNormal, radius);
                        }
                        Shake(0.34f);
                        if (enableHitStop && !Application.isBatchMode)
                            StartCoroutine(HitStop(0.065f));
                    }
                    if (previousFrame < hitEnd && frame >= hitStart)
                    {
                        if (CurrentAction != FinisherAction) lastLightAttackTime = Time.time;
                        Vector3 offset = CurrentAction == FinisherAction ? Vector3.up * 0.35f : Vector3.up;
                        Vector3 center = transform.position + offset + AttackFacing * (nativeThrust ? 1.05f : 0.85f);
                        ApplyDamage(center, radius, damage, AttackFacing * knockback * (swingHeavy ? 1.3f : 1f),
                                    swingHeavy, false, false);
                        if (!IsNormalAttack(CurrentAction)) yield break;
                    }

                    bool attackHeld = !InkGoldUI.IsInputBlocked && Time.timeScale > 0.001f
                        && (Input.GetKey(attackKey) || (mouseAttack && Input.GetMouseButton(0)));
                    if ((attackBuffered || attackHeld) && frame >= chainFrame) break;
                    if (reachedEnd)
                    {
                        ResetActionState();
                        yield break;
                    }
                    previousFrame = frame;
                    yield return null;
                }
            }
        }

        // Three- and four-slot scenes stored the old finisher in their final slot.
        static float ComboValue(float[] values, int index, float fallback)
        {
            if (values == null || values.Length == 0) return fallback;
            if ((values.Length == 3 || values.Length == 4) && index == 4)
                return values[values.Length - 1];
            int normalCount = values.Length < 5 ? values.Length - 1 : values.Length;
            return index < normalCount ? values[index] : fallback;
        }

        /// <summary>E 缩地神行：向前突进并沿途造成伤害，突进瞬间短暂无敌。</summary>
        IEnumerator DashRoutine()
        {
            IsAttacking = true;
            dashReadyAt = Time.time + dashCooldown;
            swingStart = Time.time;
            swingLen = dashDuration;
            swingHeavy = true;

            CurrentAction = 4;
            Sfx.CombatCue("FlameDash", .70f, .03f);
            Vector3 dir = Facing;
            Vfx.SlashArc(transform.position + dir * .5f, dir, new Color(.75f,.27f,.07f,.65f), 1.25f,.22f);
            motor.StartDash(dir, dashImpulse * 2.5f, dashDuration);
            if (health != null) health.invulnerable = true;
            HideForDash();

            hitThisSwing.Clear();
            DoHit(dashDamage, dashRadius, knockback * 1.4f, true);

            Vector3 lastTrail = transform.position;
            while (Time.time - swingStart < dashDuration)
            {
                Vector3 position = transform.position;
                if (motor.IsDashing && (position - lastTrail).sqrMagnitude >= 0.30f * 0.30f)
                {
                    lastTrail = position;
                    SkillStroke.Dab(SkillStroke.Paint.Flame, position - dir*.45f + Vector3.up*.72f, Vector3.up*.85f-dir*.6f, 1.65f,.39f);
                }
                yield return null;
            }
            RestoreDashVisibility();

            if (health != null)
            {
                yield return new WaitForSeconds(dashInvulnTime);
                health.invulnerable = false;
            }

            IsAttacking = false;
            SwingPhase = 0f;
            CurrentAction = 0;
        }

        /// <summary>
        /// Q 火眼金睛：照原作——双眼变红发光，锁定最近的敌人连续打击 3 次，
        /// 不是以自身为中心的 AOE。
        /// </summary>
        IEnumerator EyeRoutine()
        {
            IsAttacking = true;
            eyeReadyAt = Time.time + eyeCooldown;
            swingStart = Time.time;
            swingLen = eyeWindup + 0.45f;
            swingHeavy = true;

            CurrentAction = 5;
            motor.SetPlanar(Vector3.zero);
            Sfx.CombatCue("EyeCharge", .60f);
            yield return new WaitForSeconds(eyeWindup);

            Sfx.CombatCue("EyePulse", .72f);

            // 双眼发光
            Vector3 fwd = Facing;
            Vector3 headPos = transform.position + Vector3.up * 1.55f;
            headPos += fwd * .12f;

            // 锁定最近目标
            Damageable target = FindNearestEnemy(eyeRadius);
            SkillStroke.Dab(SkillStroke.Paint.Flame, headPos + fwd*.38f, fwd*6f, .62f,.22f);

            for (int i = 0; i < 3; i++)
            {
                Sfx.CombatCuePitch("EyeStrike", .58f, 0.96f + i * 0.06f);
                if (target != null && target.IsAlive)
                {
                    Vector3 point = target.transform.position + Vector3.up * 1.0f;
                    Vector3 dir = (target.transform.position - transform.position);
                    dir.y = 0f;
                    dir = dir.sqrMagnitude > 0.001f ? dir.normalized : fwd;
                    SkillStroke.Dab(SkillStroke.Paint.Flame, point, Vector3.up*1.2f, 1.05f,.25f);
                    target.TakeDamage(new DamageInfo(eyeDamage / 3f, point, dir * eyeKnockback, gameObject, true));
                    Vfx.HitSpark(point, new Color(1f, 0.35f, 0.18f, 1f), 9, 4.5f);
                    Vfx.RingBurst(target.transform.position + Vector3.up * 0.9f, 0.3f, 1.2f,
                                  new Color(1f, 0.3f, 0.15f, 1f), 0.3f, true);
                    Shake(0.26f);
                    if (enableHitStop && !Application.isBatchMode) StartCoroutine(HitStop(hitStopHeavy * 0.6f));
                }
                yield return new WaitForSeconds(0.13f);
            }

            IsAttacking = false;
            SwingPhase = 0f;
            CurrentAction = 0;
        }

        /// <summary>R 旋风斩：三段范围伤害。</summary>
        StormMantle stormMantle;
        IEnumerator WhirlRoutine()
        {
            IsAttacking = true;
            skillReadyAt = Time.time + skillCooldown;
            swingStart = Time.time;
            swingLen = skillDuration;
            swingHeavy = true;

            CurrentAction = 6;
            for (int i = 0; i < 3; i++)
            {
                Sfx.CombatCuePitch("FlameStorm", .66f, 0.94f + i * 0.08f);
                DoHitAround(skillDamage / 3f, skillRadius, skillKnockback, true);
                if (!stormMantle) {
                    var shell = new GameObject("Storm fire");
                    shell.transform.SetParent(transform,false);
                    stormMantle = shell.AddComponent<StormMantle>();
                }
                stormMantle.Pulse(skillRadius,i);
                yield return new WaitForSeconds(skillDuration / 3f);
            }

            IsAttacking = false;
            SwingPhase = 0f;
            CurrentAction = 0;
        }

        /// <summary>腾云九击：跃起后空中九连击，落地一记重劈。</summary>
        IEnumerator FireDemonRoutine()
        {
            const float launchDuration = .21f;
            const float launchSpeed = 20f;
            const float cutDuration = .115f;
            IsAttacking = true;
            fireDemonReadyAt = Time.time + 15f;
            CurrentAction = 8;
            swingStart = Time.time;
            swingLen = 1.6f;
            swingHeavy = true;

            if (health) health.FireFormActive = true;
            HideForDash();
            EmitFireBody(false);
            if (!fireAvatar)
            {
                var texture = Resources.Load<Texture2D>("SkillPaint/Flame");
                fireSprite = Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),
                    new Vector2(.5f,.5f),texture.height/2.35f,0,SpriteMeshType.FullRect);
                var body = new GameObject("Fire Demon form");
                body.transform.SetParent(transform,false);
                fireAvatar = body.AddComponent<SpriteRenderer>();
                fireAvatar.sprite = fireSprite;
            }
            fireAvatar.enabled = true;
            UpdateFireAvatar();
            Sfx.CombatCue("FireDemonLift", .62f);
            Vector3 castDirection = Facing;
            Vector3 takeoffPosition = transform.position;
            bool tookOffFromGround = motor.IsGrounded && motor.HasFireLanding(takeoffPosition);
            Damageable target = FindNearestEnemy(11f, castDirection);
            if (!target) target = FindNearestEnemy(9f);
            if (target)
            {
                Vector3 toward = Vector3.ProjectOnPlane(target.transform.position-transform.position, Vector3.up);
                if (toward.sqrMagnitude > .01f) castDirection = toward.normalized;
            }
            motor.ClearImpulse();
            motor.Jump(12.2f);
            motor.FireDemonVelocity = castDirection * launchSpeed;
            while (Time.time - swingStart < launchDuration)
            {
                float speed = launchSpeed * (1f - (Time.time-swingStart)/launchDuration);
                if (target)
                {
                    float distance = Vector3.Dot(target.transform.position-transform.position,castDirection);
                    speed = Mathf.Min(speed, Mathf.Max(0f,distance-1.3f)/Mathf.Max(.016f,Time.deltaTime));
                }
                motor.FireDemonVelocity = castDirection * speed;
                yield return null;
            }

            Vector3 slashAxis = Vector3.Cross(Vector3.up, castDirection);
            Vector3 slashStart = transform.position;
            fireAvatar.enabled = false;
            motor.HoldAltitude = true;
            for (int i = 0; i < 9; i++)
            {
                if (!target || !target.IsAlive)
                    target = FindNearestEnemy(10f);
                Vector3 cutStart = transform.position;
                Vector3 end;
                Vector3 cutTravel;
                if (target != null && target.IsAlive)
                {
                    Vector3 toTargetFlat = Vector3.ProjectOnPlane(target.transform.position - cutStart, Vector3.up);
                    if (toTargetFlat.sqrMagnitude > 0.04f)
                    {
                        castDirection = toTargetFlat.normalized;
                        slashAxis = Vector3.Cross(Vector3.up, castDirection);
                    }
                    Vector3 targetFlat = new Vector3(target.transform.position.x, cutStart.y, target.transform.position.z);
                    float sideOffset = (i % 2 == 0 ? 1f : -1f) * 0.72f;
                    end = i == 8 ? targetFlat : targetFlat + castDirection * 1.15f + slashAxis * sideOffset;
                    cutTravel = Vector3.ProjectOnPlane(end - cutStart, Vector3.up);
                }
                else
                {
                    float width = i == 8 ? .16f : .64f - (i % 3) * .12f;
                    float side = (i % 2 == 0 ? 1f : -1f) * width;
                    float currentSide = Vector3.Dot(cutStart - slashStart, slashAxis);
                    cutTravel = castDirection * .55f + slashAxis * (side - currentSide);
                    end = cutStart + cutTravel;
                }
                float cutEnd = Time.time + cutDuration;
                float floor = target ? Mathf.Clamp(target.transform.position.y+.45f,
                    transform.position.y-3f,transform.position.y+.5f) : transform.position.y-1.6f;
                Vector3 previous = transform.position;
                float startHeight = .35f + (i % 3) * .16f;
                float endHeight = .35f + ((i + 1) % 3) * .16f;
                Vector3 edgeDirection = cutTravel.sqrMagnitude > 0.001f
                    ? Vector3.Cross(Vector3.up, cutTravel.normalized)
                    : slashAxis;
                Vector3 cutKnock = slashAxis * (i % 2 == 0 ? 3.4f : -3.4f);
                activeFireSlash = BeginFireSlash(i, previous + Vector3.up * startHeight, edgeDirection);
                hitThisSwing.Clear();
                Sfx.CombatCuePitch("FireDemonCut", .64f, 0.94f + i * 0.028f, 0.01f);
                do
                {
                    Vector3 remaining = Vector3.ProjectOnPlane(end-transform.position, Vector3.up);
                    Vector3 vel = Vector3.ClampMagnitude(remaining/Mathf.Max(.016f,cutEnd-Time.time),24f);
                    if (target && target.IsAlive)
                        vel.y = Mathf.Clamp((target.transform.position.y + 1.0f - transform.position.y) * 10f, -12f, 12f);
                    motor.FireDemonVelocity = vel;
                    yield return null;
                    Vector3 current = transform.position;
                    float travel = cutTravel.sqrMagnitude > 0.0001f
                        ? Vector3.Dot(current - cutStart, cutTravel) / cutTravel.sqrMagnitude
                        : 1f;
                    float wakeHeight = Mathf.Lerp(startHeight, endHeight, travel);
                    activeFireSlash.Trace(current + Vector3.up * wakeHeight);
                    Vector3 midpoint;
                    if (target && target.IsAlive && Vector3.ProjectOnPlane(target.transform.position - current, Vector3.up).sqrMagnitude <= 2.6f * 2.6f)
                    {
                        midpoint = target.transform.position + Vector3.up * 0.9f;
                    }
                    else
                    {
                        midpoint = (previous+current)*.5f;
                        midpoint.y = target && target.IsAlive
                            ? Mathf.Clamp(target.transform.position.y + .55f, current.y - 4f, current.y + .65f)
                            : floor;
                    }
                    ApplyDamage(midpoint, 2.0f, 3.4f, cutKnock, i == 8, false, false,
                        current + Vector3.up*.65f);
                    previous = current;
                } while (Time.time < cutEnd);
                if ((transform.position - cutStart).sqrMagnitude > .09f)
                {
                    Vector3 bend = transform.position + Vector3.up * endHeight;
                    SkillStroke.Dab(SkillStroke.Paint.Flame, bend,
                        Vector3.up * .9f, .46f, .21f, i % 2 == 0 ? -30f : 30f);
                    SkillStroke.Dab(SkillStroke.Paint.Flame, bend,
                        edgeDirection * 2.6f + Vector3.up * 1.4f, .34f, .18f, 55f);
                }
                activeFireSlash.Finish();
                activeFireSlash = null;
            }

            StartFireWake();
            motor.FireDemonVelocity = Vector3.zero;
            motor.BeginPlunge(26f);
            if (!motor.HasFireLanding(transform.position) && tookOffFromGround)
            {
                motor.Teleport(new Vector3(takeoffPosition.x,
                    Mathf.Max(takeoffPosition.y + .5f, transform.position.y), takeoffPosition.z));
                fireWake.Clear();
                motor.BeginPlunge(26f);
            }
            float landingDeadline = Time.time + .7f;
            do { yield return null; } while (!motor.IsGrounded && Time.time < landingDeadline);
            if (motor.IsGrounded && !motor.HasFireLanding(transform.position, atContact: true) && tookOffFromGround)
            {
                motor.Teleport(takeoffPosition + Vector3.up * .3f);
                fireWake.Clear();
                motor.BeginPlunge(8f);
                float retryDeadline = Time.time + .35f;
                do { yield return null; } while (!motor.IsGrounded && Time.time < retryDeadline);
            }
            if (!motor.IsGrounded || !motor.HasFireLanding(transform.position, atContact: true))
            {
                ResetActionState();
                yield break;
            }
            FireLandingTime = Time.time;
            Vector3 impact = transform.position;
            impact.y = motor.Controller.bounds.min.y + motor.Controller.skinWidth;
            hitThisSwing.Clear();
            Sfx.CombatCue("FireDemonLand", .85f);
            DoHitAround(18f, 3.8f, 15f, true);
            Vector3 landPoint, landNormal;
            if (!TryFindSmashGround(impact, 1.2f, out landPoint, out landNormal))
            {
                landPoint = impact;
                landNormal = Vector3.up;
            }
            Vfx.HeavySmash(landPoint, landNormal, 3.0f);
            SkillStroke.FireWheel(impact + Vector3.up*.24f, 3f, 0);
            Shake(0.55f);
            if (enableHitStop && !Application.isBatchMode)
                StartCoroutine(HitStop(0.085f));

            EndFireForm();
            IsAttacking = false;
            SwingPhase = 0f;
            CurrentAction = 0;
        }

        FireSlashWake BeginFireSlash(int index, Vector3 position, Vector3 side)
        {
            if (!fireSlashes[index])
            {
                var ribbon = new GameObject("Fire Demon cut " + (index + 1));
                ribbon.transform.SetParent(transform,false);
                fireSlashes[index] = ribbon.AddComponent<FireSlashWake>();
            }
            fireSlashes[index].Begin(FireWakeMaterial(), position, side);
            return fireSlashes[index];
        }

        Material FireWakeMaterial()
        {
            if (!fireWakeMaterial)
                fireWakeMaterial = new Material(Shader.Find("Sprites/Default")) {
                    mainTexture = Resources.Load<Texture2D>("SkillPaint/FireWake")
                };
            return fireWakeMaterial;
        }

        void StartFireWake()
        {
            if (!fireWake)
            {
                var trail = new GameObject("Fire Demon slash wake");
                trail.transform.SetParent(transform,false);
                fireWake = trail.AddComponent<TrailRenderer>();
                fireWake.sharedMaterial = FireWakeMaterial();
                fireWake.time = .14f;
                fireWake.minVertexDistance = .035f;
                fireWake.startWidth = .48f;
                fireWake.endWidth = .025f;
                fireWake.endColor = new Color(1f,.52f,.14f,0f);
                fireWake.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            fireWake.transform.position = transform.position + Vector3.up*.9f;
            fireWake.enabled = true;
            fireWake.Clear();
            fireWake.emitting = true;
        }

        void EmitFireBody(bool plunging)
        {
            Vector3 center = transform.position + Vector3.up;
            Vector3 drift = Vector3.up * (plunging ? 4f : -.55f);
            SkillStroke.Dab(SkillStroke.Paint.Flame, center, drift, plunging ? 2.9f : 2.4f, .19f);
        }

        void EndFireForm()
        {
            if (motor)
            {
                motor.HoldAltitude = false;
                motor.FireDemonVelocity = null;
            }
            if (health) health.FireFormActive = false;
            RestoreDashVisibility();
            if (fireAvatar) fireAvatar.enabled = false;
            if (fireWake) fireWake.emitting = false;
            if (activeFireSlash) activeFireSlash.Finish();
            activeFireSlash = null;
        }

        void UpdateFireAvatar()
        {
            Transform body = fireAvatar.transform;
            body.position = transform.position + Vector3.up;
            Camera cam = Camera.main;
            if (cam) body.rotation = cam.transform.rotation;
            float pulse = Mathf.Sin((Time.time - swingStart)*37f);
            body.localScale = new Vector3(.85f+.1f*pulse,1.05f-.08f*pulse,1);
        }

        void OnDestroy()
        {
            if (fireSprite) Destroy(fireSprite);
            if (fireWakeMaterial) Destroy(fireWakeMaterial);
        }

        /// <summary>筋斗云：召唤云气高速前冲。</summary>
        IEnumerator CloudRoutine()
        {
            IsAttacking = true;
            cloudReadyAt = Time.time + 10f;
            CurrentAction = 9;
            swingStart = Time.time;
            swingLen = 0.5f;
            swingHeavy = false;

            if (health != null) health.invulnerable = true;
            Sfx.CombatCue("CloudSomersault", .62f, .02f);
            motor.AddImpulse(Facing * 30f);

            float t = 0f;
            float nextCloud = 0f;
            while (t < 0.5f)
            {
                t += Time.deltaTime;
                if (t >= nextCloud)
                {
                    SkillStroke.Dab(SkillStroke.Paint.Nimbus, transform.position + Vector3.up*.28f, -Facing*1.7f + Vector3.up*.22f, 1.8f,.65f);
                    nextCloud = t + .08f;
                }
                yield return null;
            }

            if (health != null) health.invulnerable = false;
            IsAttacking = false;
            SwingPhase = 0f;
            CurrentAction = 0;
        }

        static bool IsHostileDamageable(Damageable d)
        {
            if (d == null) return false;
            return d.TryGetComponent<TravelEnemyAI>(out _)
                || d.TryGetComponent<UnderworldBat>(out _)
                || d.TryGetComponent<EnemyAI>(out _)
                || d.TryGetComponent<Zaomeng.Systems.AI.MythEnemyBase>(out _);
        }

        /// <summary>找范围内最近的活着的敌人（兼容九重天全系 MythEnemyBase 与地府/旧怪）。</summary>
        Damageable FindNearestEnemy(float radius, Vector3 castDirection = default, float minDot = -0.2f)
        {
            var cols = Physics.OverlapSphere(transform.position + Vector3.up * 1.0f, radius, ~0, QueryTriggerInteraction.Ignore);
            Damageable best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < cols.Length; i++)
            {
                var d = cols[i].GetComponentInParent<Damageable>();
                if (d == null || d == health || !d.IsAlive || d.transform == transform) continue;
                if (!IsHostileDamageable(d)) continue;
                if (castDirection != Vector3.zero)
                {
                    Vector3 toward = d.transform.position - transform.position;
                    toward.y = 0f;
                    if (toward.sqrMagnitude > 0.001f && Vector3.Dot(toward.normalized, castDirection) < minDot) continue;
                    if (minDot < 0f && !HasFireSight(transform.position + Vector3.up * 1.35f, cols[i].bounds.center, d)) continue;
                }
                float dist = Vector3.Distance(transform.position, d.transform.position);
                if (dist < bestDist) { bestDist = dist; best = d; }
            }
            return best;
        }

        /// <summary>
        /// F 身外身法：连续向前突进并多段连击，每一步留下半透明化影残像。
        /// </summary>
        IEnumerator SeventyTwoRoutine()
        {
            IsAttacking = true;
            seventyTwoReadyAt = Time.time + seventyTwoCooldown;
            CurrentAction = 7;
            swingStart = Time.time;
            swingLen = seventyTwoHits * seventyTwoStep;
            swingHeavy = true;

            // 吹出真·毫毛分身协同围殴（2~3 尊实体金光分身独立寻敌作战）
            Zaomeng.Systems.Combat.WukongHairCloneSystem.SummonClonesFromPlayer(gameObject, AttackFacing);

            for (int i = 0; i < seventyTwoHits; i++)
            {
                Sfx.CombatCuePitch("SeventyTwo", .60f, 0.92f + i * 0.045f);
                SkillStroke.Dab(SkillStroke.Paint.Crescent, transform.position + Vector3.up*1.16f + Facing*.72f, Facing*3f, 3.1f,.19f,i%2==0 ? 34 : -39);
                motor.AddImpulse(Facing * seventyTwoImpulse);
                hitThisSwing.Clear();
                DoHit(seventyTwoDamage, seventyTwoRadius, knockback * 0.55f, false);

                if (playerSmr != null)
                    Afterimage.Spawn(playerSmr, afterimageColor, 0.3f);

                yield return new WaitForSeconds(seventyTwoStep);
            }

            IsAttacking = false;
            SwingPhase = 0f;
            CurrentAction = 0;
        }

        void DoHit(float damage, float radius, float kb, bool heavy, bool ignoreDedupe = false)
        {
            Vector3 dir = Facing;
            Vector3 center = transform.position + Vector3.up * 1.0f + dir * 0.85f;
            ApplyDamage(center, radius, damage, dir * kb, heavy, ignoreDedupe, false);
        }

        void DoHitAround(float damage, float radius, float kb, bool heavy)
        {
            Vector3 center = transform.position + Vector3.up * 1.0f;
            ApplyDamage(center, radius, damage, Vector3.up * 0f + Vector3.forward * kb, heavy, true, true);
        }

        void ApplyDamage(Vector3 center, float radius, float damage, Vector3 knock, bool heavy,
                         bool ignoreDedupe, bool radial, Vector3? fireOrigin = null)
        {
            float equipAtk = 1f;
            var stats = GetComponent<PlayerStats>();
            if (stats != null) equipAtk = stats.AttackMultiplier;
            float gourdAtk = Zaomeng.Systems.Combat.GourdBrewSystem.ActiveAttackMultiplier;
            damage *= Progress.DamageMultiplier * skillMul * equipAtk * gourdAtk;
            var cols = Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore);
            bool any = false;
            bool anyCrit = false;
            bool soundedContact = false;

            for (int i = 0; i < cols.Length; i++)
            {
                var d = cols[i].GetComponentInParent<Damageable>();
                if (d == null || d == health || !d.IsAlive) continue;
                if (d.transform == transform) continue;
                if (!ignoreDedupe && hitThisSwing.Contains(d)) continue;
                if (fireOrigin.HasValue && (cols[i].bounds.center - fireOrigin.Value).sqrMagnitude > 2.6f * 2.6f
                    && !HasFireSight(fireOrigin.Value, cols[i].bounds.center, d)) continue;

                if (!fireOrigin.HasValue) hitThisSwing.Add(d);
                Vector3 closest = cols[i].ClosestPoint(center);
                Vector3 point = (closest - d.transform.position).sqrMagnitude < 9f
                    ? closest
                    : (d.transform.position + Vector3.up * 1.0f);
                // 按普攻五连真实挥棒侧向（以目标中心为基准）注入受击方向，保证斜角站位下也 100% 稳定触发 HitLeft / HitRight；
                // 视觉火星渲染仍保留精确碰撞体表面 point = closest。
                Vector3 directionalHitPoint = point;
                if (!fireOrigin.HasValue && IsNormalAttack(CurrentAction))
                {
                    float sideBias = CurrentAction == 1 ? 0.68f
                        : CurrentAction == 2 ? -0.68f
                        : CurrentAction == 3 ? 0.72f
                        : CurrentAction == ThrustAction ? -0.45f
                        : 0f;
                    if (Mathf.Abs(sideBias) > 0.01f)
                    {
                        Vector3 atkRight = Vector3.Cross(Vector3.up, AttackFacing);
                        if (atkRight.sqrMagnitude > 0.001f)
                            directionalHitPoint = d.transform.position + Vector3.up * 1.1f + atkRight.normalized * sideBias;
                    }
                }
                Vector3 kbVec = knock;
                if (radial)
                {
                    Vector3 away = d.transform.position - transform.position;
                    away.y = 0f;
                    float mag = Mathf.Max(1f, Mathf.Abs(knock.z));
                    kbVec = away.sqrMagnitude > 0.01f ? away.normalized * mag : Vector3.zero;
                }
                float healthBefore = d.Health;
                bool enemy = IsHostileDamageable(d);
                float totalCritChance = Mathf.Clamp01(Inventory.CriticalChance + Zaomeng.Systems.Combat.GourdBrewSystem.ActiveCritBonus);
                bool isCrit = enemy && Random.value < totalCritChance;
                if (isCrit) anyCrit = true;
                float hitDamage = isCrit ? damage * Inventory.CriticalMultiplier : damage;
                d.TakeDamage(new DamageInfo(hitDamage, directionalHitPoint, kbVec, gameObject, heavy || isCrit));
                if (!fireOrigin.HasValue && IsNormalAttack(CurrentAction) && healthBefore > d.Health
                    && Progress.Level >= BloodlustLevel && health && health.IsAlive
                    && health.HealthPercent <= .5f && Time.time >= bloodlustReadyAt
                    && enemy)
                {
                    float restored = (healthBefore - d.Health) * .2f;
                    bloodlustReadyAt = Time.time + 2f;
                    float beforeHeal = health.Health;
                    health.Heal(restored);
                    Toast.Show($"嗜血　气血 +{health.Health - beforeHeal:0.#}", 1f);
                }
                if (fireOrigin.HasValue)
                {
                    if (d.Health >= healthBefore) continue;
                    hitThisSwing.Add(d);
                }
                soundedContact |= d.Health < healthBefore;
                if (mana != null) mana.Restore(mana.regenOnHit);
                if (fireOrigin.HasValue)
                {
                    SkillStroke.Dab(SkillStroke.Paint.Crescent, point, Vector3.zero, 1.9f, 0.16f, Random.Range(-65f, 65f));
                    Vfx.HitSpark(point, new Color(1f, 0.56f, 0.16f, 1f), 9, 5.2f);
                }
                else if (isCrit)
                {
                    Vfx.HitSpark(point, new Color(1f, 0.78f, 0.28f, 1f), 11, 5.4f);
                }
                else
                {
                    Vfx.HitSpark(point, heavy ? new Color(1f, 0.85f, 0.45f, 1f) : new Color(1f, 1f, 0.9f, 1f),
                                 heavy ? 8 : 5, heavy ? 4.5f : 3f);
                }
                any = true;
            }

            if (soundedContact) Sfx.StaffContact(heavy || anyCrit);
            // 普攻/重砸/技能命中区同步击碎沿途可破坏坛罐与灵蕴箱（0-GC 静态列表直检）
            Zaomeng.Systems.World.BreakableRealmProp.TryBreakInSphere(center, radius + 0.35f, AttackFacing, gameObject);
            if (any && CurrentAction != FinisherAction)
            {
                Zaomeng.Systems.Combat.CombatFeelJuice.TriggerComboHit(AttackFacing, ComboIndex, heavy || anyCrit);
            }
        }

        bool HasFireSight(Vector3 origin, Vector3 targetPoint, Damageable target)
        {
            Vector3 offset = targetPoint - origin;
            foreach (var hit in Physics.RaycastAll(origin,offset.normalized,offset.magnitude,~0,QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(transform) && hit.collider.GetComponentInParent<Damageable>() != target)
                    return false;
            return true;
        }

        IEnumerator HitStop(float duration)
        {
            if (Application.isBatchMode) yield break;
            Zaomeng.Systems.Combat.CombatFeelJuice.TriggerDataDriven(duration, 0f, AttackFacing);
            yield break;
        }

        void EndHitStop()
        {
            hitStopActive = false;
        }

        void Shake(float strength)
        {
            if (cameraFollow != null) { cameraFollow.Shake(strength, 0.12f); return; }
            // 统一接入 CombatFeelJuice 持续阻尼定向微震，彻底修复单帧瞬移假震屏
            Zaomeng.Systems.Combat.CombatFeelJuice.TriggerDataDriven(0f, strength, AttackFacing);
        }

        /// <summary>
        /// 棍法身体动作：用 IK 把右手拉到该去的位置，配合腰转，做出真正的"挥棍"。
        /// 招式参考武术棍法：劈棍（上举下劈）、扫棍（平抡）、戳棍（直线前刺）。
        /// </summary>
        void UpdateIK()
        {
            // 优先用"冻结动画 + 直接摆骨骼"的方案（本模型是 Generic 骨架，不支持 Humanoid IK）
            if (pose != null)
            {
                int act = CurrentAction;
                float ph = ActionPhase01;
                if (act == 0)
                {
                    if (pose.Active) pose.End();
                    return;
                }
                if (!pose.Active) pose.Begin(act);
                pose.SetActionPhase(act, ph);
                return;
            }

            if (ik == null) return;

            int a = CurrentAction;
            float p = ActionPhase01;

            if (a == 0 && IsStaffSpinning)
            {
                ik.weight = 1f;
                float spinAngle = Time.time * 22f;
                ik.handLocal = new Vector3(
                    0.18f + Mathf.Cos(spinAngle) * 0.34f,
                    1.26f + Mathf.Sin(spinAngle) * 0.28f,
                    0.56f + Mathf.Sin(spinAngle * 0.5f) * 0.08f);
                ik.bodyYaw = Mathf.Sin(spinAngle * 0.5f) * 14f;
                ik.bodyLean = 12f;
                ik.ApplyBody(Time.deltaTime);
                return;
            }

            if (a == 0)
            {
                ik.weight = Mathf.MoveTowards(ik.weight, 0f, Time.deltaTime * 6f);
                ik.bodyYaw = Mathf.Lerp(ik.bodyYaw, 0f, 1f - Mathf.Exp(-10f * Time.deltaTime));
                ik.bodyLean = Mathf.Lerp(ik.bodyLean, 0f, 1f - Mathf.Exp(-10f * Time.deltaTime));
                ik.ApplyBody(Time.deltaTime);
                return;
            }

            if (!ikLogged)
            {
                ikLogged = true;
                Debug.Log($"[IK] TravelCombat 开始驱动 IK action={a} phase={p:F2} ikComp={ik != null}");
            }
            ik.weight = 1f;
            Vector3 hand;
            float yaw, lean;

            switch (a)
            {
                case 1: // 踏步横扫
                    hand = SampleAttackHand(p, a, new Vector3(0.58f, 1.28f, -0.24f), new Vector3(-0.32f, 1.22f, 0.76f));
                    yaw = SampleAttack(p, a, 0f, -24f, 34f, 0f);
                    lean = SampleAttack(p, a, 0f, -4f, 8f, 0f);
                    break;

                case 2: // 反手上挑
                    hand = SampleAttackHand(p, a, new Vector3(-0.43f, 0.81f, 0.25f), new Vector3(0.39f, 1.72f, 0.62f));
                    yaw = SampleAttack(p, a, 0f, 28f, -27f, 0f);
                    lean = SampleAttack(p, a, 0f, 12f, -10f, 0f);
                    break;

                case 3: // 回身低扫
                    hand = SampleAttackHand(p, a, new Vector3(0.6f, 1.02f, -0.34f), new Vector3(-0.45f, 0.97f, 0.73f));
                    yaw = SampleAttack(p, a, 0f, -48f, 64f, 0f);
                    lean = SampleAttack(p, a, 0f, 10f, 17f, 0f);
                    break;

                case FinisherAction: // 举棍重砸
                    hand = SampleAttackHand(p, a, new Vector3(0.28f, 2.05f, -0.12f), new Vector3(0.13f, 0.72f, 0.84f));
                    yaw = SampleAttack(p, a, 0f, -15f, 8f, 0f);
                    lean = SampleAttack(p, a, 0f, -14f, 32f, 0f);
                    break;

                case 4: // 缩地神行：单手前伸突刺
                    hand = Vector3.Lerp(new Vector3(0.36f, 1.22f, 0.34f), new Vector3(0.18f, 1.15f, 0.95f), Mathf.Sin(p * Mathf.PI));
                    yaw = 10f * Mathf.Sin(p * Mathf.PI);
                    lean = 18f * Mathf.Sin(p * Mathf.PI);
                    break;

                case 5: // 火眼金睛：双手横举在胸前蓄力
                    hand = Vector3.Lerp(new Vector3(0.36f, 1.22f, 0.34f), new Vector3(0.40f, 1.55f, 0.55f), Mathf.Clamp01(p * 2f));
                    yaw = 0f;
                    lean = -8f;
                    break;

                case 6: // 棒扫八荒：绕身横扫
                    hand = transform.position + Vector3.zero;
                    hand = new Vector3(Mathf.Cos(p * Mathf.PI * 2f) * 0.55f, 1.3f, Mathf.Sin(p * Mathf.PI * 2f) * 0.55f);
                    yaw = p * 360f % 360f;
                    lean = 0f;
                    break;

                case 7: // 身外身法：连续小劈
                    hand = Vector3.Lerp(new Vector3(0.34f, 1.85f, 0.10f), new Vector3(0.16f, 1.0f, 0.7f), Mathf.PingPong(p * 4f, 1f));
                    yaw = Mathf.Sin(p * Mathf.PI * 4f) * 18f;
                    lean = 8f;
                    break;

                case 8: // 腾云九击：举棍 → 下劈
                    hand = Vector3.Lerp(new Vector3(0.30f, 2.05f, 0.05f), new Vector3(0.15f, 0.85f, 0.75f), Mathf.Clamp01(p * 1.5f));
                    yaw = Mathf.Lerp(-14f, 16f, Mathf.Clamp01(p * 1.5f));
                    lean = Mathf.Lerp(-8f, 24f, Mathf.Clamp01(p * 1.5f));
                    break;

                default: // 筋斗云等
                    hand = new Vector3(0.36f, 1.30f, 0.45f);
                    yaw = 0f;
                    lean = 12f;
                    break;
            }

            ik.handLocal = hand;
            ik.bodyYaw = yaw;
            ik.bodyLean = lean;
            ik.ApplyBody(Time.deltaTime);
        }

        static Vector3 SampleAttackHand(float phase, int action, Vector3 windup, Vector3 impact)
        {
            Vector3 ready = new Vector3(0.36f, 1.22f, 0.34f);
            return new Vector3(
                SampleAttack(phase, action, ready.x, windup.x, impact.x, ready.x),
                SampleAttack(phase, action, ready.y, windup.y, impact.y, ready.y),
                SampleAttack(phase, action, ready.z, windup.z, impact.z, ready.z));
        }

        /// <summary>程序化挥臂：没有攻击动画时给一点动作反馈。</summary>
        void SampleAuthoredSweep()
        {
            float phase = ActionPhase01;
            float age = Time.time - swingStart;
            if (comboPoseReady && comboPoseAction != CurrentAction)
            {
                System.Array.Copy(sweepBasePositions, transitionPositions, sweepBones.Length);
                System.Array.Copy(sweepBaseRotations, transitionRotations, sweepBones.Length);
            }
            float exitWeight = attackBuffered ? 1f : Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((swingLen - age) / BlendSeconds));
            float entryWeight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / BlendSeconds));
            for (int i = 0; i < sweepBones.Length; i++)
            {
                Vector3 position = sweepBones[i].localPosition;
                Quaternion rotation = sweepBones[i].localRotation;
                sweepBasePositions[i] = position;
                sweepBaseRotations[i] = rotation;
                if (ComboIndex == 0 || !comboPoseReady)
                {
                    transitionPositions[i] = position;
                    transitionRotations[i] = rotation;
                }
            }

            Transform visual = anim.transform;
            Vector3 localPosition = visual.localPosition;
            Quaternion localRotation = visual.localRotation;
            Vector3 localScale = visual.localScale;
            AnimationClip clip = AuthoredAttack;
            clip.SampleAnimation(anim.gameObject, phase * clip.length);
            visual.SetLocalPositionAndRotation(localPosition, localRotation);
            visual.localScale = localScale;
            // After converting the FBX to Y-up, its neutral facing is local -Z.
            // Align that axis to the same locked heading used for lunge and damage.
            Vector3 localFacing = Vector3.ProjectOnPlane(visual.InverseTransformDirection(AttackFacing), Vector3.up);
            float yaw = Vector3.SignedAngle(SweepClipForward, localFacing, Vector3.up);
            Quaternion correction = Quaternion.AngleAxis(yaw, Vector3.up) * SweepRootCorrection;
            authoredSweepHips.localPosition = correction * authoredSweepHips.localPosition;
            authoredSweepHips.localRotation = correction * authoredSweepHips.localRotation;

            for (int i = 0; i < sweepBones.Length; i++)
            {
                Transform bone = sweepBones[i];
                Vector3 position = Vector3.Lerp(transitionPositions[i], bone.localPosition, entryWeight);
                Quaternion rotation = Quaternion.Slerp(transitionRotations[i], bone.localRotation, entryWeight);
                bone.localPosition = Vector3.Lerp(sweepBasePositions[i], position, exitWeight);
                bone.localRotation = Quaternion.Slerp(sweepBaseRotations[i], rotation, exitWeight);
                sweepBasePositions[i] = bone.localPosition;
                sweepBaseRotations[i] = bone.localRotation;
            }
            comboPoseReady = true;
            comboPoseAction = CurrentAction;
        }

        void LateUpdate()
        {
            if (fireAvatar && fireAvatar.enabled) UpdateFireAvatar();
            if (fireWake && fireWake.emitting)
                fireWake.transform.position = transform.position + Vector3.up*.9f;
            if (UsesAuthoredSweep)
            {
                if (pose != null && pose.Active) pose.End();
                SampleAuthoredSweep();
                return;
            }
            UpdateIK();

            // 有武器可视化时，手臂由 StaffVisual 统一驱动，避免两边抢同一个骨骼
            if (staffVisual != null) return;
            if (!IsAttacking || swingLen <= 0.01f) return;
            if (armR == null) FindArms();
            if (armR == null) return;

            float t = Mathf.Clamp01((Time.time - swingStart) / swingLen);
            float k = t < 0.35f ? Mathf.SmoothStep(0f, 1f, t / 0.35f) : Mathf.SmoothStep(0f, 1f, 1f - (t - 0.35f) / 0.65f);
            SwingPhase = k;

            Vector3 axis = armR.right;
            float angle = -swingAngle * k * (swingHeavy ? 1.15f : 1f);
            if (armR != null) armR.rotation = Quaternion.AngleAxis(angle, axis) * armR.rotation;
            if (armL != null) armL.rotation = Quaternion.AngleAxis(angle * 0.55f, axis) * armL.rotation;
        }
    }
}

