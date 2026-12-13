using UnityEngine;
using Zaomeng.Systems.Combat;

namespace Zaomeng.Systems.AI
{
    /// <summary>
    /// 第二重石林冲撞小 Boss · 苍角土蝼首（MON_TULOU_ALPHA，亦兼容普通 MON_TULOU）：
    /// 四角刨蹄蓄力前摇 → 直线野蛮冲锋 → 射线检测撞上岩壁/石柱立即触发【2.5s 撞晕破防（1.6x 易伤）】，
    /// 未撞壁则冲锋结束进入喘息硬直；近身附带前蹄震地波。
    /// </summary>
    public sealed class TulouChargerAI : MythEnemyBase
    {
        public enum AiState
        {
            Idle,
            Chase,
            HoofTelegraph,
            BullCharge,
            WallStunned,
            ChargeExhaust,
            StompTelegraph,
            StompRecover
        }

        [Header("冲锋与撞壁破防参数")]
        public float chaseSpeed = 4.4f;
        public float chargeTriggerMinDist = 4.5f;
        public float chargeTriggerMaxDist = 15.0f;
        public float telegraphDuration = 0.62f;
        public float chargeSpeed = 17.5f;
        public float chargeMaxDuration = 1.15f;
        public float wallCheckDistance = 1.45f;
        public float wallStunDuration = 2.6f;
        public float exhaustDuration = 0.85f;
        public float chargeCooldown = 3.8f;

        [Header("近身震地参数")]
        public float stompRange = 3.2f;
        public float stompRadius = 4.0f;
        public float stompTelegraphDuration = 0.52f;

        AiState state = AiState.Idle;
        float stateUntil;
        float nextChargeAt;
        float nextStompAt;
        Vector3 chargeDir;
        bool chargeHitPlayer;
        float nextDustAt;

        public AiState CurrentState => state;

        protected override void Awake()
        {
            if (string.IsNullOrEmpty(monsterId)) monsterId = "MON_TULOU_ALPHA";
            if (baseMaxHealth <= 1f) baseMaxHealth = 220f;
            if (baseAttackDamage <= 0.1f) baseAttackDamage = 18f;
            healthBarHeight = 3.1f;
            base.Awake();
        }

        void Update()
        {
            if (IsDead || MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen || Time.timeScale <= 0.001f) return;
            if (IsBehaviorPausedByEcology) return;
            if (targetPlayer == null) ResolvePlayer();
            if (targetPlayer == null) return;

            float dt = Time.deltaTime;
            Vector3 toPlayer = targetPlayer.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            if (!IsEngaged && dist <= detectRange)
            {
                IsEngaged = true;
                CombatEventBus.RaiseEnemyEngaged(monsterId, transform.position, IsMiniBoss || IsBoss);
                state = AiState.Chase;
            }
            else if (IsEngaged && dist > loseRange)
            {
                IsEngaged = false;
                state = AiState.Idle;
            }

            switch (state)
            {
                case AiState.Idle:
                    transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 6f);
                    break;

                case AiState.Chase:
                    transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 6f);
                    FaceTargetPlanar(targetPlayer.position, dt);

                    if (Time.time >= nextChargeAt && dist >= chargeTriggerMinDist && dist <= chargeTriggerMaxDist)
                    {
                        if (TryAcquireAttackTokenOrStrafe(isRanged: false, toPlayer, dist, chargeTriggerMinDist + 1.5f, dt, 2.2f))
                            BeginHoofTelegraph(toPlayer.normalized);
                        break;
                    }
                    if (Time.time >= nextStompAt && dist <= stompRange)
                    {
                        if (TryAcquireAttackTokenOrStrafe(isRanged: false, toPlayer, dist, stompRange + 1.2f, dt, 1.8f))
                            BeginStompTelegraph();
                        break;
                    }
                    if (dist > 2.2f)
                    {
                        MovePlanar(toPlayer.normalized * (chaseSpeed * dt));
                        ApplyGravityStick(dt);
                    }
                    break;

                case AiState.HoofTelegraph:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.4f);
                    // 程序化刨蹄压低蓄力 + 零 GC 刨蹄扬尘！
                    float crouch = Mathf.Lerp(1f, 0.84f, Mathf.PingPong(Time.time * 9f, 1f));
                    transform.localScale = new Vector3(baseLocalScale.x * 1.08f, baseLocalScale.y * crouch, baseLocalScale.z * 1.08f);
                    if (Time.time >= nextDustAt && NineHeavenV4VfxAAA.Available)
                    {
                        nextDustAt = Time.time + 0.14f;
                        NineHeavenV4VfxAAA.EmitFootDust(transform.position, 1.35f);
                    }
                    if (Time.time >= stateUntil)
                        BeginBullCharge();
                    break;

                case AiState.BullCharge:
                    TickBullCharge(dt);
                    break;

                case AiState.WallStunned:
                    // 撞壁眩晕微晃
                    float wobble = Mathf.Sin(Time.time * 18f) * 0.05f;
                    transform.localScale = new Vector3(baseLocalScale.x * (1f + wobble), baseLocalScale.y * 0.86f, baseLocalScale.z * (1f - wobble));
                    if (Time.time >= stateUntil)
                    {
                        transform.localScale = baseLocalScale;
                        VulnerableMultiplier = 1f;
                        nextChargeAt = Time.time + chargeCooldown;
                        state = AiState.Chase;
                    }
                    break;

                case AiState.ChargeExhaust:
                    transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 6f);
                    if (Time.time >= stateUntil)
                    {
                        nextChargeAt = Time.time + chargeCooldown;
                        state = AiState.Chase;
                    }
                    break;

                case AiState.StompTelegraph:
                    FaceTargetPlanar(targetPlayer.position, dt);
                    if (Time.time >= stateUntil)
                    {
                        ExecuteStompHit();
                        state = AiState.StompRecover;
                        stateUntil = Time.time + 0.80f;
                        MarkPunishWindow(0.80f);
                    }
                    break;

                case AiState.StompRecover:
                    if (Time.time >= stateUntil)
                    {
                        nextStompAt = Time.time + 2.8f;
                        state = AiState.Chase;
                    }
                    break;
            }
        }

        public override void OnParriedByPlayer(GameObject defender, float staggerSec)
        {
            if (IsDead) return;
            bool wasCharging = state == AiState.BullCharge || state == AiState.HoofTelegraph;
            float stunDur = wasCharging ? Mathf.Max(2.8f, staggerSec) : Mathf.Max(2.2f, staggerSec);
            state = AiState.WallStunned;
            stateUntil = Time.time + stunDur;
            Vfx.HitSpark(transform.position + Vector3.up * 1.2f, InkGoldUI.GoldBright, 20, 5.5f);
            EnterStagger(stunDur, wasCharging ? 1.70f : 1.55f,
                wasCharging ? "铜头架破冲锋 · 大破防" : "铜头弹反 · 破势");
        }

        void BeginHoofTelegraph(Vector3 initialDir)
        {
            state = AiState.HoofTelegraph;
            stateUntil = Time.time + telegraphDuration;
            chargeDir = initialDir.sqrMagnitude > 0.001f ? initialDir : transform.forward;
            // 角冲撞击可被铜头铁臂精准弹反破势，使用古金「闪」前摇提示
            TriggerAttackTelegraph(perilous: false, durationSec: telegraphDuration);
            Sfx.Hit(0.45f);
        }

        void BeginBullCharge()
        {
            state = AiState.BullCharge;
            stateUntil = Time.time + chargeMaxDuration;
            chargeHitPlayer = false;
            Vector3 toP = targetPlayer.position - transform.position;
            toP.y = 0f;
            chargeDir = toP.sqrMagnitude > 0.01f ? toP.normalized : transform.forward;
            transform.localScale = baseLocalScale;
            Sfx.HeavyHit();
        }

        void TickBullCharge(float dt)
        {
            // 射线检测前方山崖/岩壁/石柱 → 撞壁触发 2.5s 眩晕破防！
            Vector3 probeOrigin = transform.position + Vector3.up * 1.1f;
            if (Physics.SphereCast(probeOrigin, 0.55f, chargeDir, out RaycastHit hit, wallCheckDistance,
                    ~0, QueryTriggerInteraction.Ignore))
            {
                bool isSelfOrPlayer = hit.collider.transform.IsChildOf(transform)
                    || (targetPlayer != null && hit.collider.transform.IsChildOf(targetPlayer));
                if (!isSelfOrPlayer && hit.normal.y < 0.55f)
                {
                    TriggerWallStun(hit.point);
                    return;
                }
            }

            MovePlanar(chargeDir * (chargeSpeed * dt));
            ApplyGravityStick(dt);
            if (Time.time >= nextDustAt && NineHeavenV4VfxAAA.Available)
            {
                nextDustAt = Time.time + 0.075f;
                NineHeavenV4VfxAAA.EmitFootDust(transform.position, 1.65f);
            }

            if (!chargeHitPlayer)
            {
                float perchY = (StaffFocusStanceSystem.Instance != null && StaffFocusStanceSystem.Instance.IsPillarPerching)
                    ? StaffFocusStanceSystem.Instance.PillarPerchHeight : 0f;
                if (perchY <= 1.85f && TryDealSphereHit(transform.position + chargeDir * 1.1f + Vector3.up * 0.9f, 1.85f, baseAttackDamage * 1.35f, 13f, true))
                {
                    chargeHitPlayer = true;
                    Vfx.HitSpark(targetPlayer.position + Vector3.up * 0.9f, InkGoldUI.GoldBright, 12, 5f);
                }
            }

            if (Time.time >= stateUntil)
            {
                state = AiState.ChargeExhaust;
                stateUntil = Time.time + exhaustDuration;
                MarkPunishWindow(exhaustDuration);
            }
        }

        void TriggerWallStun(Vector3 impactPoint)
        {
            state = AiState.WallStunned;
            stateUntil = Time.time + wallStunDuration;
            Vfx.HitSpark(impactPoint, InkGoldUI.GoldBright, 18, 5.5f);
            if (NineHeavenV4VfxAAA.Available)
                NineHeavenV4VfxAAA.SpawnGroundImpact(impactPoint, 3.2f, 0.85f, new Color(0.88f, 0.72f, 0.44f), preview: false);
            EnterStagger(wallStunDuration, 1.6f, "撞壁破防");
        }

        void BeginStompTelegraph()
        {
            state = AiState.StompTelegraph;
            stateUntil = Time.time + stompTelegraphDuration;
            TriggerAttackTelegraph(perilous: true, durationSec: stompTelegraphDuration);
        }

        void ExecuteStompHit()
        {
            Sfx.HeavyHit();
            Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position);
            float perchY = (StaffFocusStanceSystem.Instance != null && StaffFocusStanceSystem.Instance.IsPillarPerching)
                ? StaffFocusStanceSystem.Instance.PillarPerchHeight : 0f;
            if (perchY <= 1.45f)
                TryDealSphereHit(transform.position + Vector3.up * 0.5f, stompRadius, baseAttackDamage, 10f, true);
        }

        void ApplyGravityStick(float dt)
        {
            if (cc != null && cc.enabled)
                cc.Move(Vector3.down * (9.8f * dt));
        }
    }
}
