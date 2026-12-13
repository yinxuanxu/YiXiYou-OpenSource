using UnityEngine;
using Zaomeng.Systems.Combat;

namespace Zaomeng.Systems.AI
{
    /// <summary>
    /// 昆仑毒蜂鸟 · 钦原（MON_QINYUAN，彻底替代旧乌鸦）：
    /// 空中盘旋索敌 → 红光/振翅蓄力前摇 → 斜向高速俯冲啄击 → 落低反打窗口；
    /// 玩家闪避后或在俯冲/收招硬直期间以重击/技能命中，触发【坠地击落倒地（2.0s 易伤 1.5x）】。
    /// </summary>
    public sealed class QinyuanFlyingAI : MythEnemyBase
    {
        public enum AiState
        {
            HoverPatrol,
            SwoopTelegraph,
            SwoopStrike,
            SwoopSecondTelegraph,
            SwoopSecondStrike,
            SwoopRecover,
            GroundedStagger,
            RecoverAscend
        }

        [Header("盘旋与俯冲二连毒刺参数")]
        public float hoverHeight = 4.2f;
        public float orbitRadius = 6.0f;
        public float orbitAngularSpeed = 1.35f;
        public float telegraphDuration = 0.50f;
        public float secondStingTelegraph = 0.42f;
        public float swoopSpeed = 16.5f;
        public float swoopRecoverDuration = 0.85f;
        public float swoopCooldown = 2.4f;
        public float groundedStaggerDuration = 2.2f;
        public float attackHitRadius = 1.65f;

        AiState state = AiState.HoverPatrol;
        float stateUntil;
        float nextSwoopAt;
        float orbitAngle;
        Vector3 swoopStartPos;
        Vector3 swoopTargetPos;
        float swoopProgress;
        bool swoopHitDealt;

        public AiState CurrentState => state;

        protected override void Awake()
        {
            if (string.IsNullOrEmpty(monsterId)) monsterId = "MON_QINYUAN";
            if (baseMaxHealth <= 1f) baseMaxHealth = 55f;
            if (baseAttackDamage <= 0.1f) baseAttackDamage = 10f;
            base.Awake();
            orbitAngle = Random.Range(0f, Mathf.PI * 2f);
            nextSwoopAt = Time.time + Random.Range(1.2f, 2.2f);
        }

        protected override void OnBeforeDamageEvaluated(ref DamageInfo info)
        {
            // 俯冲二连毒刺或落低惩戒硬直窗口被重击/高伤技能命中 → 坠地击落倒地易伤！
            bool vulnerableWindow = state == AiState.SwoopStrike || state == AiState.SwoopSecondStrike
                                 || state == AiState.SwoopRecover || state == AiState.SwoopTelegraph
                                 || state == AiState.SwoopSecondTelegraph;
            if (vulnerableWindow && (info.heavy || info.amount >= 16f) && !IsStaggered)
            {
                KnockDownToGround();
            }
        }

        public override void OnParriedByPlayer(GameObject defender, float staggerSec)
        {
            if (IsDead) return;
            state = AiState.GroundedStagger;
            float dur = Mathf.Max(groundedStaggerDuration, staggerSec);
            stateUntil = Time.time + dur;
            SnapToGroundBelow();
            transform.localScale = new Vector3(baseLocalScale.x * 1.12f, baseLocalScale.y * 0.72f, baseLocalScale.z * 1.12f);
            EnterStagger(dur, 1.60f, "铜头震翅 · 击落坠地");
        }

        void KnockDownToGround()
        {
            state = AiState.GroundedStagger;
            stateUntil = Time.time + groundedStaggerDuration;
            SnapToGroundBelow();
            transform.localScale = new Vector3(baseLocalScale.x * 1.12f, baseLocalScale.y * 0.72f, baseLocalScale.z * 1.12f);
            EnterStagger(groundedStaggerDuration, 1.5f, "击落坠地");
        }

        void Update()
        {
            if (IsDead || MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen || Time.timeScale <= 0.001f) return;
            if (IsBehaviorPausedByEcology) return;
            if (targetPlayer == null) ResolvePlayer();
            if (targetPlayer == null) return;

            float dt = Time.deltaTime;
            float dist = Vector3.Distance(transform.position, targetPlayer.position);

            if (!IsEngaged && dist <= detectRange)
            {
                IsEngaged = true;
                CombatEventBus.RaiseEnemyEngaged(monsterId, transform.position, false);
            }
            else if (IsEngaged && dist > loseRange)
            {
                IsEngaged = false;
                state = AiState.HoverPatrol;
            }

            switch (state)
            {
                case AiState.HoverPatrol:
                    TickHoverOrbit(dt);
                    if (IsEngaged && Time.time >= nextSwoopAt && dist <= detectRange + 2f
                        && CombatAttackTokenDirector.TryAcquireToken(this, isRanged: true, leaseSec: 2.2f))
                        BeginSwoopTelegraph();
                    break;

                case AiState.SwoopTelegraph:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.8f);
                    // 程序化振翅蓄力拉升感
                    float pulse = 1f + Mathf.Sin(Time.time * 32f) * 0.08f;
                    transform.localScale = baseLocalScale * pulse;
                    if (Time.time >= stateUntil)
                        BeginSwoopStrike();
                    break;

                case AiState.SwoopStrike:
                    TickSwoopStrike(dt, isSecondSting: false);
                    break;

                case AiState.SwoopSecondTelegraph:
                    FaceTargetPlanar(targetPlayer.position, dt * 2.4f);
                    float pulse2 = 1f + Mathf.Sin(Time.time * 36f) * 0.08f;
                    transform.localScale = baseLocalScale * pulse2;
                    if (Time.time >= stateUntil)
                        BeginSecondSting();
                    break;

                case AiState.SwoopSecondStrike:
                    TickSwoopStrike(dt, isSecondSting: true);
                    break;

                case AiState.SwoopRecover:
                    transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 8f);
                    if (Time.time >= stateUntil)
                    {
                        state = AiState.RecoverAscend;
                        stateUntil = Time.time + 0.75f;
                    }
                    break;

                case AiState.GroundedStagger:
                    if (Time.time >= stateUntil)
                    {
                        transform.localScale = baseLocalScale;
                        VulnerableMultiplier = 1f;
                        state = AiState.RecoverAscend;
                        stateUntil = Time.time + 0.85f;
                    }
                    break;

                case AiState.RecoverAscend:
                    transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 8f);
                    Vector3 ascendDest = new Vector3(transform.position.x, GetDesiredHoverY(), transform.position.z);
                    transform.position = Vector3.MoveTowards(transform.position, ascendDest, 8.5f * dt);
                    if (Time.time >= stateUntil || Mathf.Abs(transform.position.y - ascendDest.y) < 0.25f)
                    {
                        nextSwoopAt = Time.time + swoopCooldown;
                        state = AiState.HoverPatrol;
                    }
                    break;
            }
        }

        void TickHoverOrbit(float dt)
        {
            transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 8f);
            orbitAngle += orbitAngularSpeed * dt;
            Vector3 center = IsEngaged && targetPlayer != null ? targetPlayer.position : spawnOrigin;
            float hoverY = GetDesiredHoverY();
            Vector3 desired = new Vector3(
                center.x + Mathf.Cos(orbitAngle) * orbitRadius,
                hoverY + Mathf.Sin(Time.time * 3.2f) * 0.35f,
                center.z + Mathf.Sin(orbitAngle) * orbitRadius);

            transform.position = Vector3.MoveTowards(transform.position, desired, 7.5f * dt);
            FaceTargetPlanar(IsEngaged && targetPlayer != null ? targetPlayer.position : desired, dt);
        }

        void BeginSwoopTelegraph()
        {
            state = AiState.SwoopTelegraph;
            stateUntil = Time.time + telegraphDuration;
            TriggerAttackTelegraph(perilous: false, durationSec: telegraphDuration);
            Sfx.Hit(0.32f);
        }

        void BeginSwoopStrike()
        {
            state = AiState.SwoopStrike;
            swoopStartPos = transform.position;
            float perchY = (StaffFocusStanceSystem.Instance != null && StaffFocusStanceSystem.Instance.IsPillarPerching)
                ? StaffFocusStanceSystem.Instance.PillarPerchHeight : 0f;
            swoopTargetPos = targetPlayer.position + Vector3.up * (0.95f + perchY);
            swoopProgress = 0f;
            swoopHitDealt = false;
            transform.localScale = baseLocalScale;
            Sfx.StaffSwing(0);
        }

        void BeginSecondSting()
        {
            state = AiState.SwoopSecondStrike;
            swoopStartPos = transform.position;
            float perchY = (StaffFocusStanceSystem.Instance != null && StaffFocusStanceSystem.Instance.IsPillarPerching)
                ? StaffFocusStanceSystem.Instance.PillarPerchHeight : 0f;
            swoopTargetPos = targetPlayer.position + Vector3.up * (0.90f + perchY);
            swoopProgress = 0f;
            swoopHitDealt = false;
            transform.localScale = baseLocalScale;
            Sfx.StaffSwing(2);
        }

        void TickSwoopStrike(float dt, bool isSecondSting)
        {
            float dist = Mathf.Max(1.5f, Vector3.Distance(swoopStartPos, swoopTargetPos));
            float spd = isSecondSting ? swoopSpeed * 1.15f : swoopSpeed;
            swoopProgress += (spd / dist) * dt;
            float k = Mathf.Clamp01(swoopProgress);
            // 猎隼加速俯冲曲线（前半段急坠、触点掠过顺势拉起，视觉冲击力远超线性匀速插值！）
            float accel = k < 0.72f ? Mathf.Pow(k / 0.72f, 1.45f) * 0.78f : (0.78f + ((k - 0.72f) / 0.28f) * 0.22f);

            Vector3 pos = Vector3.Lerp(swoopStartPos, swoopTargetPos, accel);
            pos.y -= Mathf.Sin(k * Mathf.PI) * 0.68f;
            transform.position = pos;
            FaceTargetPlanar(swoopTargetPos, dt * 2.4f);

            if (!swoopHitDealt && k >= 0.56f && k <= 0.94f)
            {
                float perchY = (StaffFocusStanceSystem.Instance != null && StaffFocusStanceSystem.Instance.IsPillarPerching)
                    ? StaffFocusStanceSystem.Instance.PillarPerchHeight : 0f;
                Vector3 playerCenter = targetPlayer.position + Vector3.up * (0.95f + perchY);
                if (Vector3.Distance(transform.position, playerCenter) <= attackHitRadius + 0.45f)
                {
                    swoopHitDealt = true;
                    float dmg = isSecondSting ? baseAttackDamage * 1.15f : baseAttackDamage * 0.85f;
                    Vector3 dir = (swoopTargetPos - swoopStartPos); dir.y = 0f;
                    dir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
                    targetHealth.TakeDamage(new DamageInfo(dmg, playerCenter, dir * (isSecondSting ? 7.2f : 4.6f), gameObject, isSecondSting));
                    Vfx.HitSpark(playerCenter, new Color(0.55f, 0.88f, 0.42f), 10, 4.4f);
                }
            }

            if (k >= 1f)
            {
                if (!isSecondSting)
                {
                    // 第一刺掠过后振翅回旋蓄势 → 衔接第二段毒刺！
                    state = AiState.SwoopSecondTelegraph;
                    stateUntil = Time.time + secondStingTelegraph;
                    Vector3 sideOffset = Vector3.Cross(Vector3.up, (swoopTargetPos - swoopStartPos).normalized) * 2.4f;
                    transform.position += sideOffset + Vector3.up * 1.35f;
                    TriggerAttackTelegraph(perilous: true, durationSec: secondStingTelegraph);
                }
                else
                {
                    state = AiState.SwoopRecover;
                    stateUntil = Time.time + swoopRecoverDuration;
                    MarkPunishWindow(swoopRecoverDuration);
                }
            }
        }

        float GetDesiredHoverY()
        {
            float refY = IsEngaged && targetPlayer != null ? targetPlayer.position.y : spawnOrigin.y;
            return refY + hoverHeight;
        }

        void SnapToGroundBelow()
        {
            if (Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 14f,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                transform.position = hit.point + Vector3.up * 0.1f;
            }
        }
    }
}
