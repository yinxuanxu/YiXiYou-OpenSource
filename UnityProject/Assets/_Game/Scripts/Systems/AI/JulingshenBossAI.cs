using UnityEngine;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.CameraRig;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Save;
using Zaomeng.Systems.Talisman;
using Zaomeng.Systems.VFX3A;

namespace Zaomeng.Systems.AI
{
    /// <summary>
    /// 九重天终局 Boss · 天庭镇门先锋 巨灵神（MON_JULINGSHEN_BOSS，黑神话级三阶段 16 招完整 Boss 战）：
    /// - P1（100%–58% HP ·「南天门守将」）：开场顿斧挑衅 + 宣花开山劈（可衔接横扫）+ 横扫千军 + 退步反手斩 + 霸体铁肩撞升龙斧 + 金钟铁壁格挡反击 + 跃起裂地重砸；
    /// - P2（58%–28% HP ·「开山镇岳 · 烈炎宣花」）：金甲震吼转阶段 + 宣花斧符文燃火 + 旋斧快慢刀变招 + 疾突重劈读招惩戒 + 回旋飞斧 + 裂地震岳三踏（线性玄岩石柱群）+ 凤穿花三连追击 + 金月斧波三连斩 + 巨灵镇门斩蓄力破招；
    /// - P3（<=28% HP ·「巨灵法相 · 天威降世」）：乌云压境天象变色 + 背后显化旋转「金轮神环 + 四象悬空金斧阵」+ 战损金裂全开 + 天坠陨星雷劈 + 危招巨灵擒拿重摔 + 四象金斧齐射连携突袭！
    /// - 破招/定身反制窗口：宣花斧高举金光蓄力时，重击/技能达标打断 → 触发 4.0s 断斧大破防（九卷天书彩蛋 1.85x 易伤）；
    /// - 击败后推进 MQ_NH_09、解锁「筋斗云（cloudSomersault）」、写入 FLAG_NH_COMPLETED 并自动存盘。
    /// </summary>
    public sealed class JulingshenBossAI : MythEnemyBase
    {
        public enum BossState
        {
            Idle,
            Approach,
            IntroTaunt,
            P1_OverheadWindup,
            P1_OverheadStrike,
            P1_WideSweepWindup,
            P1_WideSweepStrike,
            P1_LeapSlamRise,
            P1_LeapSlamDrop,
            P1_RetreatBackhandWindup,
            P1_RetreatBackhandStrike,
            P1_ShoulderBargeWindup,
            P1_ShoulderBargeStrike,
            P1_IronGuardStance,
            P1_IronGuardRiposte,
            Phase2Roar,
            P2_PhoenixCombo,
            P2_SpinAxeWindup,
            P2_SpinAxeSweep,
            P2_SpinAxeDelayedWindup,
            P2_SpinAxeDelayedChop,
            P2_GapCloserWindup,
            P2_GapCloserLunge,
            P2_AxeThrowWindup,
            P2_AxeThrowFlight,
            P2_EarthShatterWindup,
            P2_EarthShatterStomp,
            P2_GaleWaveCast,
            P2_GatebreakerCharge,   // 高举宣花斧金光蓄力：破招/定身反制窗口！
            P2_GatebreakerRelease,
            Phase3Awaken,
            P3_SkyFallRise,
            P3_SkyFallHover,
            P3_SkyFallPlunge,
            P3_CommandGrabWindup,
            P3_CommandGrabLunge,
            P3_CommandGrabSlam,
            P3_PhantomBarrageCast,
            P3_PhantomBarrageRush,
            ArmorBrokenStagger,
            Recover
        }

        [Header("基础参数（巨灵神 · 三阶段黑神话级 Boss）")]
        public float moveSpeed = 4.4f;
        public float meleeRange = 4.3f;
        public float phase2Threshold = 0.58f;
        public float phase3Threshold = 0.28f;

        [Header("破招反制窗口与特效插槽")]
        public float gatebreakerChargeDuration = 1.85f;
        public float counterDamageThreshold = 14f;
        public float armorBrokenDuration = 4.0f;
        public GameObject customChargeVortexPrefab;

        BossState state = BossState.Idle;
        GameObject chargeVortexGo;
        GameObject ironGuardAuraGo;
        NineHeavenV4CelestialHaloDriver phase3Halo;
        bool skybookHintShown;
        bool skybookWeakpointActive;
        static Texture2D vortexGlowTex;
        float stateUntil;
        float nextSkillAt;
        int patternCursor;

        // 位移、连招、回旋飞斧、石柱三踏、擒拿与天坠状态变量
        Vector3 leapStartPos;
        Vector3 leapApexPos;
        Vector3 leapTargetPos;
        Vector3 retreatDir;
        Vector3 lungeDir;
        float leapTimer;
        float nextFootDustAt;
        int comboStep;
        float comboStepTimer;
        int stompStep;
        float stompTimer;
        float chargeCounterAccum;
        float nextGapPunishAt;
        bool strikeDealt;
        bool secondHitDealt;
        bool strikeVfxFired;
        bool phase2Triggered;
        bool phase3Triggered;
        bool axeInFlight;
        bool grabbedPlayer;
        bool introPlayed;

        // 黑神话级真物理斧刃逐帧胶囊体扫掠判定 + 压迫侧步绕行与近身变招连携 + 真左掌骨骼擒拿锁位
        NineHeavenV4WeaponTrail cachedWeaponTrail;
        Transform cachedLeftPalmBone;
        NineHeavenV4BossDrama cachedBossDrama;
        float nextTrailResolveAt;
        bool bladeSweepPrimed;
        Vector3 prevBladeBaseWS;
        Vector3 prevBladeTipWS;
        float strafeSign = 1f;
        float nextStrafeFlipAt;
        int meleeChainDepth;

        public BossState CurrentState => state;
        public bool IsInCounterWindow => state == BossState.P2_GatebreakerCharge;
        public bool IsHoldingAxeHidden => axeInFlight;
        public NineHeavenV4CelestialHaloDriver Phase3Halo => phase3Halo;

        protected override void Awake()
        {
            if (string.IsNullOrEmpty(monsterId)) monsterId = "MON_JULINGSHEN_BOSS";
            if (baseMaxHealth <= 1f) baseMaxHealth = 680f;
            if (baseAttackDamage <= 0.1f) baseAttackDamage = 22f;
            detectRange = 25f;
            loseRange = 45f;
            healthBarHeight = 5.2f;
            base.Awake();
        }

        protected override void OnBeforeDamageEvaluated(ref DamageInfo info)
        {
            // 1) 在「巨灵镇门斩」蓄力期：重击/技能达标 → 破招断斧 4.0s 大破防！
            if (state == BossState.P2_GatebreakerCharge)
            {
                float contrib = info.heavy ? info.amount * 1.8f : info.amount;
                chargeCounterAccum += contrib;
                Vfx.HitSpark(info.hitPoint, InkGoldUI.KunlunCyan, 10, 4.2f);
                if (chargeCounterAccum >= counterDamageThreshold)
                    TriggerCounterBreak();
                return;
            }

            // 2) 在「金钟铁壁」横斧架势期：轻击贪刀被铜钟弹开并立即触发灼金反击斩！重击可破防！
            if (state == BossState.P1_IronGuardStance)
            {
                if (info.heavy && info.amount >= 20f)
                {
                    ClearIronGuardAura();
                    Vfx.HitSpark(info.hitPoint, InkGoldUI.GoldBright, 16, 4.8f);
                    AddPostureDamage(45f, "重棒震破金钟铁壁");
                    EnterRecover(0.95f);
                }
                else
                {
                    info.amount *= 0.25f;
                    Vfx.HitSpark(info.hitPoint, InkGoldUI.GoldBright, 18, 5.2f);
                    Sfx.Hit(0.9f);
                    ClearIronGuardAura();
                    BeginPhysicalBladeWindow();
                    state = BossState.P1_IronGuardRiposte;
                    stateUntil = Time.time + 0.56f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.34f);
                    Toast.Show("巨灵神金钟震棒 · 反手烈斧还击！", 1.4f);
                }
            }
        }

        void TriggerCounterBreak()
        {
            SetChargeVortexActive(false);
            ClearIronGuardAura();
            axeInFlight = false;
            grabbedPlayer = false;
            state = BossState.ArmorBrokenStagger;
            stateUntil = Time.time + armorBrokenDuration;
            transform.localScale = new Vector3(baseLocalScale.x * 1.06f, baseLocalScale.y * 0.86f, baseLocalScale.z * 1.06f);
            string reason = skybookWeakpointActive ? "一棒断宣花斧柄 · 四秒大破防" : "破招断势 · 护甲破碎";
            float vuln = skybookWeakpointActive ? 1.85f : baseStaggerVuln;
            skybookWeakpointActive = false;
            EnterStagger(armorBrokenDuration, vuln, reason);
        }

        public override void OnParriedByPlayer(GameObject defender, float staggerSec)
        {
            if (IsDead) return;
            SetChargeVortexActive(false);
            ClearIronGuardAura();
            axeInFlight = false;
            grabbedPlayer = false;
            bool heavyPunishMove = state == BossState.P2_GapCloserLunge
                                || state == BossState.P2_SpinAxeDelayedChop
                                || state == BossState.P1_OverheadStrike
                                || state == BossState.P1_RetreatBackhandStrike
                                || state == BossState.P1_IronGuardRiposte
                                || state == BossState.P1_ShoulderBargeStrike
                                || state == BossState.P3_PhantomBarrageRush;
            AddPostureDamage(heavyPunishMove ? 55f : 38f, "铜头震斧 · 架势崩碎");
            float dur = heavyPunishMove ? Mathf.Max(staggerSec, 3.1f) : Mathf.Max(staggerSec * 0.85f, 1.9f);
            state = BossState.ArmorBrokenStagger;
            stateUntil = Time.time + dur;
            transform.localScale = new Vector3(baseLocalScale.x * 1.05f, baseLocalScale.y * 0.88f, baseLocalScale.z * 1.05f);
            EnterStagger(dur, heavyPunishMove ? 1.65f : 1.50f,
                heavyPunishMove ? "铜头架破重劈 · 大破防" : "铜头弹反 · 破势");
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (chargeVortexGo != null) { Destroy(chargeVortexGo); chargeVortexGo = null; }
            ClearIronGuardAura();
            if (phase3Halo != null) { Destroy(phase3Halo.gameObject); phase3Halo = null; }
        }

        void ClearIronGuardAura()
        {
            if (ironGuardAuraGo != null) { Destroy(ironGuardAuraGo); ironGuardAuraGo = null; }
        }

        void Update()
        {
            if (IsDead || MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen || Time.timeScale <= 0.001f) return;
            if (IsBehaviorPausedByEcology) return;
            if (targetPlayer == null) ResolvePlayer();
            if (targetPlayer == null) return;

            float dt = Time.deltaTime;
            Vector3 toP = targetPlayer.position - transform.position;
            toP.y = 0f;
            float dist = toP.magnitude;

            if (!IsEngaged && dist <= detectRange)
            {
                IsEngaged = true;
                BossPhase = 1;
                Sfx.Ultimate();
                VoiceDirector.EnsureExists().PlayMonsterCue(monsterId, "engage", -1, transform, isBoss: true, cooldownSec: 4f, pitchJitter: 0f);
                Toast.Show("天庭镇门先锋 · 巨灵神 现身！", 2.4f);
                CombatEventBus.RaiseEnemyEngaged(monsterId, transform.position, true);
                if (!introPlayed)
                {
                    introPlayed = true;
                    state = BossState.IntroTaunt;
                    stateUntil = Time.time + 1.10f;
                }
                else
                {
                    state = BossState.Approach;
                }
            }
            if (!IsEngaged) return;

            // 二阶段转场（<=58% HP）：金甲震吼 + 宣花斧符文燃火
            if (!phase2Triggered && Health != null && Health.HealthPercent <= phase2Threshold
                && state != BossState.ArmorBrokenStagger && state != BossState.Phase2Roar && state != BossState.Phase3Awaken)
            {
                BeginPhase2Roar();
                return;
            }

            // 三阶段终极转场（<=28% HP）：巨灵法相·天威降世（金轮神环 + 四象悬空金斧阵 + 乌云雷金天象！）
            if (phase2Triggered && !phase3Triggered && Health != null && Health.HealthPercent <= phase3Threshold
                && state != BossState.ArmorBrokenStagger && state != BossState.Phase2Roar && state != BossState.Phase3Awaken
                && state != BossState.P3_SkyFallRise && state != BossState.P3_SkyFallHover && state != BossState.P3_SkyFallPlunge)
            {
                BeginPhase3Awaken();
                return;
            }

            switch (state)
            {
                case BossState.IntroTaunt:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.4f);
                    if (Time.time >= stateUntil)
                    {
                        nextSkillAt = Time.time + 0.35f;
                        state = BossState.Approach;
                    }
                    break;

                case BossState.Approach:
                    transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 6f);
                    FaceTargetPlanar(targetPlayer.position, dt * 1.65f);
                    if (Time.time >= nextSkillAt)
                    {
                        meleeChainDepth = 0;
                        ChooseNextAttack(dist);
                        break;
                    }
                    TickPredatoryApproachStrafe(toP, dist, dt);
                    break;

                // ================ P1 招式（真物理斧刃逐帧胶囊扫掠 + 动态变招连携） ================
                case BossState.P1_OverheadWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.45f);
                    transform.localScale = Vector3.Lerp(transform.localScale, new Vector3(baseLocalScale.x, baseLocalScale.y * 1.10f, baseLocalScale.z), dt * 6f);
                    if (Time.time >= stateUntil)
                    {
                        BeginPhysicalBladeWindow();
                        state = BossState.P1_OverheadStrike;
                        stateUntil = Time.time + 0.34f;
                    }
                    break;

                case BossState.P1_OverheadStrike:
                    transform.localScale = baseLocalScale;
                    if (!strikeVfxFired && (stateUntil - Time.time) < 0.24f)
                    {
                        strikeVfxFired = true;
                        Vector3 hitCenter = transform.position + transform.forward * 2.7f + Vector3.up * 1.0f;
                        Sfx.HeavyHit();
                        Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position + transform.forward * 2.7f);
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(hitCenter, Vector3.up, 2);
                    }
                    if (!strikeDealt)
                    {
                        Vector3 fallbackPt = transform.position + transform.forward * 2.7f + Vector3.up * 1.0f;
                        if (TickPhysicalAxeBladeHit(baseAttackDamage * 1.35f, 12f, heavy: true, bladeRadius: 0.56f, fallbackCenter: fallbackPt, fallbackRadius: 3.1f, allowShockwaveFallback: (stateUntil - Time.time) < 0.14f))
                            strikeDealt = true;
                    }
                    if (Time.time >= stateUntil)
                    {
                        if (!TryBranchCloseCombatFollowup(BossState.P1_OverheadStrike, dist))
                            EnterRecover(0.76f);
                    }
                    break;

                case BossState.P1_WideSweepWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.35f);
                    if (Time.time >= stateUntil)
                    {
                        BeginPhysicalBladeWindow();
                        state = BossState.P1_WideSweepStrike;
                        stateUntil = Time.time + 0.36f;
                    }
                    break;

                case BossState.P1_WideSweepStrike:
                    if (!strikeVfxFired && (stateUntil - Time.time) < 0.28f)
                    {
                        strikeVfxFired = true;
                        Sfx.Skill();
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(transform.position + transform.forward * 2.3f + Vector3.up * 1.2f, Vector3.up, 1);
                    }
                    if (!strikeDealt)
                    {
                        // 横扫千军严格按物理斧刃高度判定：悟空立棍撑高可真从斧面上空凌空躲过！
                        if (TickPhysicalAxeBladeHit(baseAttackDamage, 10f, heavy: false, bladeRadius: 0.52f, fallbackCenter: transform.position + Vector3.up * 1.0f, fallbackRadius: 4.3f, allowShockwaveFallback: false))
                            strikeDealt = true;
                    }
                    if (Time.time >= stateUntil)
                    {
                        if (!TryBranchCloseCombatFollowup(BossState.P1_WideSweepStrike, dist))
                            EnterRecover(0.64f);
                    }
                    break;

                case BossState.P1_RetreatBackhandWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.7f);
                    MovePlanar(retreatDir * (6.4f * dt));
                    ApplyGroundStick(dt);
                    transform.localScale = Vector3.Lerp(transform.localScale,
                        new Vector3(baseLocalScale.x * 1.04f, baseLocalScale.y * 0.94f, baseLocalScale.z * 1.04f), dt * 8f);
                    if (Time.time >= stateUntil)
                    {
                        BeginPhysicalBladeWindow();
                        state = BossState.P1_RetreatBackhandStrike;
                        stateUntil = Time.time + 0.32f;
                    }
                    break;

                case BossState.P1_RetreatBackhandStrike:
                    transform.localScale = baseLocalScale;
                    if (!strikeVfxFired && (stateUntil - Time.time) < 0.26f)
                    {
                        strikeVfxFired = true;
                        Vector3 hitCenter = transform.position + transform.forward * 2.9f + Vector3.up * 1.15f;
                        Sfx.Skill();
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(hitCenter, Vector3.up, 1);
                    }
                    if (!strikeDealt)
                    {
                        Vector3 fallbackPt = transform.position + transform.forward * 2.9f + Vector3.up * 1.15f;
                        if (TickPhysicalAxeBladeHit(baseAttackDamage * 1.12f, 11f, heavy: false, bladeRadius: 0.52f, fallbackCenter: fallbackPt, fallbackRadius: 3.5f, allowShockwaveFallback: false))
                            strikeDealt = true;
                    }
                    if (Time.time >= stateUntil)
                    {
                        if (!TryBranchCloseCombatFollowup(BossState.P1_RetreatBackhandStrike, dist))
                            EnterRecover(0.60f);
                    }
                    break;

                case BossState.P1_ShoulderBargeWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 2.0f);
                    if (Time.time >= stateUntil)
                    {
                        lungeDir = toP.sqrMagnitude > 0.01f ? toP.normalized : transform.forward;
                        BeginPhysicalBladeWindow();
                        secondHitDealt = false;
                        state = BossState.P1_ShoulderBargeStrike;
                        stateUntil = Time.time + 0.78f;
                        Sfx.Skill();
                    }
                    break;

                case BossState.P1_ShoulderBargeStrike:
                    float remBarge = stateUntil - Time.time;
                    if (remBarge > 0.44f)
                    {
                        // 第一拍：铁甲霸体冲撞（贴身 2.15m 精准急停防穿模 + 踏尘）
                        if (dist > 2.15f)
                        {
                            MovePlanar(lungeDir * (13.5f * dt));
                            ApplyGroundStick(dt);
                            EmitBootDust(1.35f);
                        }
                        if (!strikeDealt && remBarge < 0.62f)
                        {
                            Vector3 bc = transform.position + transform.forward * 1.75f + Vector3.up * 1.35f;
                            if (TryDealBodyCapsuleHit(bc, 2.35f, baseAttackDamage * 0.85f, 10f, heavy: false))
                            {
                                strikeDealt = true;
                                Sfx.HeavyHit();
                                Vfx.HitSpark(bc, InkGoldUI.GoldBright, 14, 4.4f);
                            }
                        }
                    }
                    else
                    {
                        // 第二拍：顺势反手升龙重斧挑斩（全程真物理斧刃逐帧挑扫，可打落立棍！）
                        if (!strikeVfxFired && remBarge < 0.34f)
                        {
                            strikeVfxFired = true;
                            bladeSweepPrimed = false;
                            Vector3 uc = transform.position + transform.forward * 2.7f + Vector3.up * 1.4f;
                            Sfx.HeavyHit();
                            Vfx3AEffectsRuntime.SpawnStaffImpact3A(uc, Vector3.up, 2);
                        }
                        if (!secondHitDealt && remBarge < 0.36f && remBarge > 0.04f)
                        {
                            Vector3 uc = transform.position + transform.forward * 2.7f + Vector3.up * 1.4f;
                            if (TickPhysicalAxeBladeHit(baseAttackDamage * 1.32f, 13f, heavy: true, bladeRadius: 0.56f, fallbackCenter: uc, fallbackRadius: 3.4f, allowShockwaveFallback: false))
                                secondHitDealt = true;
                        }
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.74f);
                    break;

                case BossState.P1_IronGuardStance:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.5f);
                    if (Time.time >= stateUntil)
                    {
                        ClearIronGuardAura();
                        EnterRecover(0.45f);
                    }
                    break;

                case BossState.P1_IronGuardRiposte:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.8f);
                    float remRip = stateUntil - Time.time;
                    if (!strikeVfxFired && remRip < 0.26f)
                    {
                        strikeVfxFired = true;
                        bladeSweepPrimed = false;
                        Sfx.HeavyHit();
                        Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position + transform.forward * 3.0f);
                    }
                    if (!strikeDealt && remRip < 0.30f && remRip > 0.04f)
                    {
                        Vector3 rc = transform.position + transform.forward * 3.0f + Vector3.up * 1.15f;
                        if (TickPhysicalAxeBladeHit(baseAttackDamage * 1.42f, 14f, heavy: true, bladeRadius: 0.58f, fallbackCenter: rc, fallbackRadius: 4.0f, allowShockwaveFallback: remRip < 0.12f))
                            strikeDealt = true;
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.70f);
                    break;

                case BossState.P1_LeapSlamRise:
                    leapTimer += dt;
                    FaceTargetPlanar(targetPlayer.position, dt * 3.5f);
                    float riseK = Mathf.Clamp01(leapTimer / 0.50f);
                    float riseHoriz = 1f - (1f - riseK) * (1f - riseK);
                    Vector3 arcPos = Vector3.Lerp(leapStartPos, leapTargetPos, riseHoriz * 0.66f);
                    arcPos.y = Mathf.Lerp(leapStartPos.y, leapTargetPos.y, riseHoriz * 0.66f) + Mathf.Sin(riseK * Mathf.PI * 0.5f) * 4.8f;
                    transform.position = arcPos;
                    if (riseK >= 1f)
                    {
                        leapApexPos = transform.position;
                        leapTimer = 0f;
                        BeginPhysicalBladeWindow();
                        state = BossState.P1_LeapSlamDrop;
                    }
                    break;

                case BossState.P1_LeapSlamDrop:
                    leapTimer += dt;
                    float dropK = Mathf.Clamp01(leapTimer / 0.26f);
                    // 真实重力加速下劈曲线（t^2），下落末段同步开启真物理斧刃直劈判定 + 落地冲击波！
                    float accelK = dropK * dropK;
                    Vector3 dropPos = Vector3.Lerp(leapApexPos, leapTargetPos, dropK);
                    dropPos.y = Mathf.Lerp(leapApexPos.y, leapTargetPos.y, accelK);
                    transform.position = dropPos;
                    if (!strikeDealt && dropK >= 0.48f)
                    {
                        Vector3 chopPt = transform.position + transform.forward * 2.25f;
                        if (TickPhysicalAxeBladeHit(baseAttackDamage * 1.45f, 14f, heavy: true, bladeRadius: 0.62f, fallbackCenter: chopPt + Vector3.up * 0.85f, fallbackRadius: 4.2f, allowShockwaveFallback: false))
                            strikeDealt = true;
                    }
                    if (dropK >= 1f)
                    {
                        Vector3 chopPt = transform.position + transform.forward * 2.25f;
                        Sfx.Ultimate();
                        Vfx3AEffectsRuntime.SpawnCloudSlam3A(chopPt);
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(chopPt + Vector3.up * 0.45f, Vector3.up, 2);
                        if (!strikeDealt)
                            TryDealGroundShockwaveHit(chopPt + Vector3.up * 0.6f, 4.4f, baseAttackDamage * 1.25f, 13f, heavy: true, maxJumpClearance: 1.55f);
                        if (!TryBranchCloseCombatFollowup(BossState.P1_LeapSlamDrop, dist))
                            EnterRecover(0.82f);
                    }
                    break;

                // ================ P2 招式 ================
                case BossState.Phase2Roar:
                    float roarScale = 1f + Mathf.Sin(Time.time * 24f) * 0.05f;
                    transform.localScale = baseLocalScale * roarScale;
                    if (Time.time >= stateUntil)
                    {
                        transform.localScale = baseLocalScale;
                        EnterRecover(0.50f);
                    }
                    break;

                case BossState.P2_PhoenixCombo:
                    TickPhoenixCombo(dt, toP);
                    break;

                case BossState.P2_SpinAxeWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.5f);
                    if (Time.time >= stateUntil)
                    {
                        BeginPhysicalBladeWindow();
                        state = BossState.P2_SpinAxeSweep;
                        stateUntil = Time.time + 0.32f;
                    }
                    break;

                case BossState.P2_SpinAxeSweep:
                    transform.Rotate(0f, 390f * dt, 0f, Space.Self);
                    if (!strikeVfxFired)
                    {
                        strikeVfxFired = true;
                        Sfx.Skill();
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(transform.position + transform.forward * 2.4f + Vector3.up * 1.2f, Vector3.up, 1);
                    }
                    if (!strikeDealt)
                    {
                        if (TickPhysicalAxeBladeHit(baseAttackDamage * 0.95f, 9f, heavy: false, bladeRadius: 0.54f, fallbackCenter: transform.position + Vector3.up * 1.0f, fallbackRadius: 4.3f, allowShockwaveFallback: false))
                            strikeDealt = true;
                    }
                    if (Time.time >= stateUntil)
                    {
                        state = BossState.P2_SpinAxeDelayedWindup;
                        stateUntil = Time.time + 0.76f;
                        TriggerAttackTelegraph(perilous: true, durationSec: 0.72f);
                    }
                    break;

                case BossState.P2_SpinAxeDelayedWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.9f);
                    transform.localScale = Vector3.Lerp(transform.localScale,
                        new Vector3(baseLocalScale.x * 0.96f, baseLocalScale.y * 1.15f, baseLocalScale.z * 0.96f), dt * 6f);
                    if (Time.time >= stateUntil)
                    {
                        BeginPhysicalBladeWindow();
                        state = BossState.P2_SpinAxeDelayedChop;
                        stateUntil = Time.time + 0.34f;
                    }
                    break;

                case BossState.P2_SpinAxeDelayedChop:
                    transform.localScale = baseLocalScale;
                    if (!strikeVfxFired && (stateUntil - Time.time) < 0.25f)
                    {
                        strikeVfxFired = true;
                        Vector3 hitCenter = transform.position + transform.forward * 3.1f + Vector3.up * 0.95f;
                        Sfx.HeavyHit();
                        Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position + transform.forward * 3.1f);
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(hitCenter, Vector3.up, 2);
                    }
                    if (!strikeDealt)
                    {
                        Vector3 hitCenter = transform.position + transform.forward * 3.1f + Vector3.up * 0.95f;
                        if (TickPhysicalAxeBladeHit(baseAttackDamage * 1.52f, 15f, heavy: true, bladeRadius: 0.58f, fallbackCenter: hitCenter, fallbackRadius: 3.7f, allowShockwaveFallback: (stateUntil - Time.time) < 0.14f))
                            strikeDealt = true;
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.84f);
                    break;

                case BossState.P2_GapCloserWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 2.2f);
                    transform.localScale = Vector3.Lerp(transform.localScale,
                        new Vector3(baseLocalScale.x * 1.08f, baseLocalScale.y * 0.88f, baseLocalScale.z * 1.08f), dt * 9f);
                    if (Time.time >= stateUntil)
                    {
                        Vector3 d = targetPlayer.position - transform.position; d.y = 0f;
                        lungeDir = d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
                        BeginPhysicalBladeWindow();
                        state = BossState.P2_GapCloserLunge;
                        stateUntil = Time.time + 0.44f;
                        Sfx.Skill();
                    }
                    break;

                case BossState.P2_GapCloserLunge:
                    transform.localScale = baseLocalScale;
                    float remainLunge = stateUntil - Time.time;
                    if (remainLunge > 0.14f)
                    {
                        if (dist > 2.25f)
                        {
                            MovePlanar(lungeDir * (20.5f * dt));
                            ApplyGroundStick(dt);
                            EmitBootDust(1.55f);
                        }
                    }
                    if (!strikeVfxFired && remainLunge <= 0.18f)
                    {
                        strikeVfxFired = true;
                        bladeSweepPrimed = false;
                        Vector3 impact = transform.position + transform.forward * 2.8f + Vector3.up * 0.95f;
                        Sfx.HeavyHit();
                        Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position + transform.forward * 2.8f);
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(impact, Vector3.up, 2);
                    }
                    if (!strikeDealt && remainLunge <= 0.22f && remainLunge > 0.02f)
                    {
                        Vector3 impact = transform.position + transform.forward * 2.8f + Vector3.up * 0.95f;
                        if (TickPhysicalAxeBladeHit(baseAttackDamage * 1.48f, 14f, heavy: true, bladeRadius: 0.58f, fallbackCenter: impact, fallbackRadius: 3.8f, allowShockwaveFallback: remainLunge < 0.09f))
                            strikeDealt = true;
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.76f);
                    break;

                case BossState.P2_AxeThrowWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.8f);
                    if (Time.time >= stateUntil)
                    {
                        Vector3 d = toP.sqrMagnitude > 0.01f ? toP.normalized : transform.forward;
                        axeInFlight = true;
                        state = BossState.P2_AxeThrowFlight;
                        stateUntil = Time.time + 1.72f;
                        Sfx.Ultimate();
                        NineHeavenV4VfxAAA.SpawnBoomerangAxe(
                            transform.position + Vector3.up * 2.2f + d * 1.2f,
                            d, transform, gameObject,
                            maxRange: Mathf.Clamp(dist + 3.5f, 10.5f, 16.5f),
                            duration: 1.62f,
                            damage: baseAttackDamage * 1.25f,
                            onCaught: () => { axeInFlight = false; });
                    }
                    break;

                case BossState.P2_AxeThrowFlight:
                    FaceTargetPlanar(targetPlayer.position, dt * 0.9f);
                    if (Time.time >= stateUntil)
                    {
                        axeInFlight = false;
                        EnterRecover(0.72f);
                    }
                    break;

                case BossState.P2_EarthShatterWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.4f);
                    if (Time.time >= stateUntil)
                    {
                        stompStep = 0;
                        stompTimer = 0.05f;
                        state = BossState.P2_EarthShatterStomp;
                    }
                    break;

                case BossState.P2_EarthShatterStomp:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.2f);
                    stompTimer -= dt;
                    if (stompTimer <= 0f)
                    {
                        stompStep++;
                        Vector3 d = toP.sqrMagnitude > 0.01f ? toP.normalized : transform.forward;
                        Sfx.HeavyHit();
                        NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(transform.position, 3.2f, 0.72f, InkGoldUI.GoldBright);
                        TryDealSphereHit(transform.position + Vector3.up * 0.6f, 4.0f, baseAttackDamage * 0.85f, 10f, false);

                        if (stompStep < 3)
                        {
                            NineHeavenV4VfxAAA.SpawnEarthShatterPillarLine(transform.position, d, 5, 2.55f, gameObject, baseAttackDamage * 1.08f);
                            stompTimer = 0.62f;
                        }
                        else
                        {
                            // 第三踏三叉扇形破土石柱群！
                            for (int f = -1; f <= 1; f++)
                            {
                                Vector3 fd = Quaternion.Euler(0f, f * 24f, 0f) * d;
                                NineHeavenV4VfxAAA.SpawnEarthShatterPillarLine(transform.position, fd, 5, 2.75f, gameObject, baseAttackDamage * 1.18f);
                            }
                            EnterRecover(0.95f);
                        }
                    }
                    break;

                case BossState.P2_GaleWaveCast:
                    FaceTargetPlanar(targetPlayer.position, dt);
                    if (Time.time >= stateUntil)
                    {
                        FireGaleAxeWaves();
                        EnterRecover(0.72f);
                    }
                    break;

                case BossState.P2_GatebreakerCharge:
                    FaceTargetPlanar(targetPlayer.position, dt * 0.7f);
                    float glowPulse = 1f + Mathf.Sin(Time.time * 28f) * 0.07f;
                    transform.localScale = new Vector3(baseLocalScale.x * glowPulse, baseLocalScale.y * 1.15f, baseLocalScale.z * glowPulse);
                    if (Time.time >= stateUntil)
                    {
                        SetChargeVortexActive(false);
                        strikeDealt = false;
                        state = BossState.P2_GatebreakerRelease;
                        stateUntil = Time.time + 0.48f;
                    }
                    break;

                case BossState.P2_GatebreakerRelease:
                    transform.localScale = baseLocalScale;
                    if (!strikeDealt)
                    {
                        strikeDealt = true;
                        Sfx.Ultimate();
                        Vector3 impact = transform.position + transform.forward * 3.4f;
                        Vfx3AEffectsRuntime.SpawnCloudSlam3A(impact);
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(impact + Vector3.up * 0.6f, Vector3.up, 2);
                        TryDealSphereHit(impact + Vector3.up * 0.9f, 6.8f, baseAttackDamage * 1.85f, 16f, true);
                        FireGaleAxeWaves(count: 5);
                    }
                    if (Time.time >= stateUntil) EnterRecover(1.30f);
                    break;

                // ================ P3 巨灵法相 · 黑神话终极招式 ================
                case BossState.Phase3Awaken:
                    float p3Pulse = 1f + Mathf.Sin(Time.time * 30f) * 0.06f;
                    transform.localScale = baseLocalScale * p3Pulse;
                    if (Time.time >= stateUntil)
                    {
                        transform.localScale = baseLocalScale;
                        EnterRecover(0.45f);
                    }
                    break;

                case BossState.P3_SkyFallRise:
                    leapTimer += dt;
                    float skRise = Mathf.Clamp01(leapTimer / 0.52f);
                    Vector3 skyP = leapStartPos + Vector3.up * (Mathf.Sin(skRise * Mathf.PI * 0.5f) * 10.5f);
                    transform.position = skyP;
                    if (skRise >= 1f)
                    {
                        leapTimer = 0f;
                        state = BossState.P3_SkyFallHover;
                        stateUntil = Time.time + 0.64f;
                        TriggerAttackTelegraph(perilous: true, durationSec: 0.60f);
                    }
                    break;

                case BossState.P3_SkyFallHover:
                    FaceTargetPlanar(targetPlayer.position, dt * 3.0f);
                    // 悬空锁定悟空落点（类黄龙腾云蓄雷！）
                    leapTargetPos = Vector3.Lerp(leapTargetPos, targetPlayer.position, dt * 5.2f);
                    transform.position = new Vector3(
                        Mathf.Lerp(transform.position.x, leapTargetPos.x, dt * 2.5f),
                        leapStartPos.y + 10.5f + Mathf.Sin(Time.time * 12f) * 0.35f,
                        Mathf.Lerp(transform.position.z, leapTargetPos.z, dt * 2.5f));
                    if (Time.time >= stateUntil)
                    {
                        leapApexPos = transform.position;
                        leapTargetPos = ComputeMeleeStandoffPos(targetPlayer.position, 2.2f);
                        leapTimer = 0f;
                        state = BossState.P3_SkyFallPlunge;
                    }
                    break;

                case BossState.P3_SkyFallPlunge:
                    leapTimer += dt;
                    float plK = Mathf.Clamp01(leapTimer / 0.24f);
                    Vector3 plungePos = Vector3.Lerp(leapApexPos, leapTargetPos, plK);
                    plungePos.y = Mathf.Lerp(leapApexPos.y, leapTargetPos.y, plK * plK);
                    transform.position = plungePos;
                    if (plK >= 1f)
                    {
                        Vector3 meteorPt = transform.position + transform.forward * 2.2f;
                        Sfx.Ultimate();
                        NineHeavenV4VfxAAA.SpawnSkyFallMeteorImpact(meteorPt, 7.2f, preview: false, seed: 901);
                        TryDealSphereHit(meteorPt + Vector3.up * 0.9f, 7.2f, baseAttackDamage * 1.95f, 18f, true);
                        EnterRecover(1.15f);
                    }
                    break;

                case BossState.P3_CommandGrabWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 2.4f);
                    if (Time.time >= stateUntil)
                    {
                        lungeDir = toP.sqrMagnitude > 0.01f ? toP.normalized : transform.forward;
                        grabbedPlayer = false;
                        strikeDealt = false;
                        state = BossState.P3_CommandGrabLunge;
                        stateUntil = Time.time + 0.42f;
                        Sfx.Skill();
                    }
                    break;

                case BossState.P3_CommandGrabLunge:
                    MovePlanar(lungeDir * (18.5f * dt));
                    ApplyGroundStick(dt);
                    if (!grabbedPlayer && dist < 2.85f)
                    {
                        grabbedPlayer = true;
                        strikeDealt = false;
                        state = BossState.P3_CommandGrabSlam;
                        stateUntil = Time.time + 0.72f;
                        Sfx.HeavyHit();
                        Toast.Show("巨灵铁掌擒拿 · 镇岳重摔！", 1.4f);
                        break;
                    }
                    if (Time.time >= stateUntil)
                    {
                        // 擒拿落空：巨额 1.65s 大破绽回馈完美闪避！
                        EnterRecover(1.65f);
                    }
                    break;

                case BossState.P3_CommandGrabSlam:
                    float remGrab = stateUntil - Time.time;
                    if (targetPlayer != null && remGrab > 0.24f)
                    {
                        // 第六夜真左掌骨骼锁位擒拿：实时读取巨灵神真实左铁掌骨骼（Hand_L），随动画高擎悟空后再重摔砸地！
                        Vector3 holdPos = ComputeLeftPalmGrabWorldPos(remGrab);
                        if (targetPlayer.TryGetComponent<CharacterController>(out var pcc) && pcc.enabled)
                            pcc.Move((holdPos - targetPlayer.position) * Mathf.Clamp01(dt * 18f));
                        else
                            targetPlayer.position = Vector3.Lerp(targetPlayer.position, holdPos, Mathf.Clamp01(dt * 18f));
                    }
                    else if (!strikeDealt)
                    {
                        strikeDealt = true;
                        Vector3 slamPt = transform.position + transform.forward * 2.55f;
                        Sfx.Ultimate();
                        if (cachedBossDrama == null) cachedBossDrama = GetComponent<NineHeavenV4BossDrama>();
                        cachedBossDrama?.TriggerSkillFlash(new Color(1.0f, 0.42f, 0.14f), 2.1f, 0.20f);
                        CombatFeelJuice.TriggerHeavyHit(-transform.forward);
                        NineHeavenV4VfxAAA.SpawnSkyFallMeteorImpact(slamPt, 5.2f, preview: false, seed: 912);
                        NineHeavenV4VfxAAA.SpawnGroundImpact(slamPt, 4.2f, 0.95f, new Color(1.0f, 0.56f, 0.18f), preview: false, seed: 913);
                        TryDealSphereHit(slamPt + Vector3.up * 0.8f, 4.6f, baseAttackDamage * 1.80f, 16f, true);
                    }
                    if (Time.time >= stateUntil)
                    {
                        grabbedPlayer = false;
                        EnterRecover(0.95f);
                    }
                    break;

                case BossState.P3_PhantomBarrageCast:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.8f);
                    if (!strikeDealt && (stateUntil - Time.time) < 0.42f)
                    {
                        strikeDealt = true;
                        Sfx.Ultimate();
                        if (phase3Halo != null)
                            phase3Halo.FirePhantomAxeVolley(targetPlayer, gameObject, baseAttackDamage * 0.92f);
                        else
                            FireGaleAxeWaves(count: 4);
                    }
                    if (Time.time >= stateUntil)
                    {
                        // 四象幻斧齐射后立刻贴身连携重劈！
                        lungeDir = toP.sqrMagnitude > 0.01f ? toP.normalized : transform.forward;
                        BeginPhysicalBladeWindow();
                        state = BossState.P3_PhantomBarrageRush;
                        stateUntil = Time.time + 0.56f;
                    }
                    break;

                case BossState.P3_PhantomBarrageRush:
                    float remRush = stateUntil - Time.time;
                    if (remRush > 0.20f)
                    {
                        if (dist > 2.25f)
                        {
                            MovePlanar(lungeDir * (19.0f * dt));
                            ApplyGroundStick(dt);
                            EmitBootDust(1.55f);
                        }
                    }
                    if (!strikeVfxFired && remRush <= 0.24f)
                    {
                        strikeVfxFired = true;
                        bladeSweepPrimed = false;
                        Sfx.HeavyHit();
                        Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position + transform.forward * 2.9f);
                    }
                    if (!strikeDealt && remRush <= 0.26f && remRush > 0.02f)
                    {
                        Vector3 hitPt = transform.position + transform.forward * 2.9f + Vector3.up * 1.0f;
                        if (TickPhysicalAxeBladeHit(baseAttackDamage * 1.62f, 15f, heavy: true, bladeRadius: 0.60f, fallbackCenter: hitPt, fallbackRadius: 4.1f, allowShockwaveFallback: remRush < 0.10f))
                            strikeDealt = true;
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.90f);
                    break;

                case BossState.ArmorBrokenStagger:
                    if (Time.time >= stateUntil)
                    {
                        transform.localScale = baseLocalScale;
                        VulnerableMultiplier = 1f;
                        EnterRecover(0.55f);
                    }
                    break;

                case BossState.Recover:
                    transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 8f);
                    if (Time.time >= stateUntil)
                    {
                        nextSkillAt = Time.time + (BossPhase >= 3 ? 0.48f : (BossPhase == 2 ? 0.68f : 0.92f));
                        strafeSign = (patternCursor % 2 == 0) ? 1f : -1f;
                        nextStrafeFlipAt = Time.time + Random.Range(1.4f, 2.3f);
                        state = BossState.Approach;
                    }
                    break;
            }
        }

        void BeginPhase2Roar()
        {
            phase2Triggered = true;
            BossPhase = 2;
            ClearIronGuardAura();
            BossCinematicDirector.EnsureExists();
            NotifyBossPhaseTransition(2);
            state = BossState.Phase2Roar;
            stateUntil = Time.time + 1.25f;
            Sfx.PlayStinger(Sfx.StingerBossPhase2, 0.85f);
            Sfx.Ultimate();
            VoiceDirector.EnsureExists().PlayMonsterCue(monsterId, "phase2_roar", -1, transform, isBoss: true, cooldownSec: 2f, pitchJitter: 0f);
            Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position);
            Vfx3AEffectsRuntime.SpawnStaffImpact3A(transform.position + Vector3.up * 1.8f, Vector3.up, 2);
            ApplyPhase2ShockwavePushback();
            Toast.Show("巨灵神震吼 · 二阶段「开山镇岳 · 烈炎宣花」！", 2.6f);
        }

        void BeginPhase3Awaken()
        {
            phase3Triggered = true;
            BossPhase = 3;
            ClearIronGuardAura();
            SetChargeVortexActive(false);
            axeInFlight = false;
            NotifyBossPhaseTransition(3);
            state = BossState.Phase3Awaken;
            stateUntil = Time.time + 1.55f;
            Sfx.PlayStinger(Sfx.StingerBossPhase2, 1.0f);
            Sfx.Ultimate();
            VoiceDirector.EnsureExists().PlayMonsterCue(monsterId, "phase2_roar", -1, transform, isBoss: true, cooldownSec: 2f, pitchJitter: -0.05f);
            NineHeavenV4VfxAAA.SpawnSkyFallMeteorImpact(transform.position, 6.2f, preview: false, seed: 933);
            ApplyPhase2ShockwavePushback();
            if (phase3Halo == null)
                phase3Halo = NineHeavenV4VfxAAA.SpawnJulingshenPhase3HaloRig(transform, preview: false);
            Toast.Show("巨灵神破甲显相 · 三阶段「巨灵法相 · 四象金斧」！", 3.0f);
        }

        void ApplyPhase2ShockwavePushback()
        {
            if (targetPlayer == null) return;
            Vector3 diff = targetPlayer.position - transform.position;
            diff.y = 0f;
            float d = diff.magnitude;
            if (d > 8.2f) return;
            Vector3 pushDir = d > 0.05f ? diff / d : transform.forward;
            float pushDist = Mathf.Lerp(5.2f, 2.2f, d / 8.2f);
            if (targetPlayer.TryGetComponent<CharacterController>(out var pcc) && pcc.enabled)
                pcc.Move(pushDir * pushDist);
            else
                targetPlayer.position += pushDir * pushDist;
            Vfx.HitSpark(targetPlayer.position + Vector3.up * 1.0f, InkGoldUI.GoldBright, 12, 4.5f);
        }

        void ChooseNextAttack(float dist)
        {
            patternCursor++;

            // ========= PHASE 1: 南天门守将（6 大扎实招式 + 金钟格挡反击） =========
            if (BossPhase == 1)
            {
                if (dist > meleeRange + 2.8f)
                {
                    BeginLeapSlam();
                    return;
                }
                int p1 = patternCursor % 6;
                if (p1 == 1 && dist < 3.8f)
                {
                    Vector3 away = transform.position - targetPlayer.position; away.y = 0f;
                    retreatDir = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
                    state = BossState.P1_RetreatBackhandWindup;
                    stateUntil = Time.time + 0.46f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.44f);
                }
                else if (p1 == 2 && dist < 5.5f)
                {
                    state = BossState.P1_ShoulderBargeWindup;
                    stateUntil = Time.time + 0.48f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.45f);
                }
                else if (p1 == 4 && dist < 5.0f)
                {
                    ClearIronGuardAura();
                    ironGuardAuraGo = NineHeavenV4VfxAAA.SpawnIronGuardAura(transform, 1.45f);
                    state = BossState.P1_IronGuardStance;
                    stateUntil = Time.time + 1.38f;
                    Toast.Show("巨灵神横斧「金钟铁壁」· 轻击将遭反制！", 1.4f);
                }
                else if (p1 == 5)
                {
                    BeginLeapSlam();
                }
                else if (p1 == 0)
                {
                    state = BossState.P1_WideSweepWindup;
                    stateUntil = Time.time + 0.46f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.44f);
                }
                else
                {
                    state = BossState.P1_OverheadWindup;
                    stateUntil = Time.time + 0.58f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.55f);
                }
                return;
            }

            // 远距读招惩戒（P2 & P3 通用）：悟空拉远蓄棍势或喝葫芦 → 疾突重劈！
            bool playerHealingOrCharging = (StaffFocusStanceSystem.Instance != null && StaffFocusStanceSystem.Instance.IsCharging)
                || (TalismanController.Instance != null && TalismanController.Instance.IsGourdSurgeActive);
            if (Time.time >= nextGapPunishAt && (dist > 9.2f || (dist > 5.2f && playerHealingOrCharging)))
            {
                nextGapPunishAt = Time.time + 5.8f;
                state = BossState.P2_GapCloserWindup;
                stateUntil = Time.time + 0.50f;
                TriggerAttackTelegraph(perilous: true, durationSec: 0.48f);
                if (playerHealingOrCharging)
                    Toast.Show("巨灵神识破破绽 · 疾突重劈！", 1.5f);
                return;
            }

            // ========= PHASE 3: 巨灵法相（三阶段终极招式 + 二阶段精华轮换） =========
            if (BossPhase >= 3)
            {
                int p3 = patternCursor % 6;
                if (p3 == 0)
                {
                    leapStartPos = transform.position;
                    leapTargetPos = targetPlayer.position;
                    leapTimer = 0f;
                    state = BossState.P3_SkyFallRise;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.50f);
                    Toast.Show("巨灵法相 · 天坠陨星雷劈！", 1.6f);
                }
                else if (p3 == 1)
                {
                    strikeDealt = false;
                    state = BossState.P3_PhantomBarrageCast;
                    stateUntil = Time.time + 0.92f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.72f);
                    Toast.Show("四象悬空金斧 · 齐射压阵！", 1.6f);
                }
                else if (p3 == 2 && dist < 6.8f)
                {
                    state = BossState.P3_CommandGrabWindup;
                    stateUntil = Time.time + 0.56f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.54f);
                    Toast.Show("【危】巨灵擒拿手 · 闪避破之！", 1.5f);
                }
                else if (p3 == 3)
                {
                    state = BossState.P2_SpinAxeWindup;
                    stateUntil = Time.time + 0.42f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.40f);
                }
                else if (p3 == 4)
                {
                    state = BossState.P2_EarthShatterWindup;
                    stateUntil = Time.time + 0.52f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.50f);
                }
                else
                {
                    StartGatebreakerCharge();
                }
                return;
            }

            // ========= PHASE 2: 开山镇岳 · 烈炎宣花（6 大招牌神技轮换） =========
            int p2 = patternCursor % 6;
            if (p2 == 0)
                StartGatebreakerCharge();
            else if (p2 == 1)
            {
                state = BossState.P2_SpinAxeWindup;
                stateUntil = Time.time + 0.46f;
                TriggerAttackTelegraph(perilous: false, durationSec: 0.44f);
            }
            else if (p2 == 2)
            {
                state = BossState.P2_AxeThrowWindup;
                stateUntil = Time.time + 0.54f;
                TriggerAttackTelegraph(perilous: true, durationSec: 0.50f);
                Toast.Show("宣花回旋飞斧 · 金风倒卷！", 1.5f);
            }
            else if (p2 == 3)
            {
                state = BossState.P2_EarthShatterWindup;
                stateUntil = Time.time + 0.55f;
                TriggerAttackTelegraph(perilous: true, durationSec: 0.52f);
            }
            else if (p2 == 4)
            {
                state = BossState.P2_PhoenixCombo;
                comboStep = 0;
                comboStepTimer = 0.46f;
                BeginPhysicalBladeWindow();
                TriggerAttackTelegraph(perilous: false, durationSec: 0.44f);
            }
            else
            {
                state = BossState.P2_GaleWaveCast;
                stateUntil = Time.time + 0.56f;
                TriggerAttackTelegraph(perilous: false, durationSec: 0.52f);
            }
        }

        void StartGatebreakerCharge()
        {
            bool hasAllNineBooks = Inventory.CountByTag("TAG_SKYBOOK_PAGE") >= 9
                || UnifiedSaveManager.HasWorldFlag("SKYBOOK_ALL_NINE");
            skybookWeakpointActive = hasAllNineBooks;

            state = BossState.P2_GatebreakerCharge;
            stateUntil = Time.time + (hasAllNineBooks ? gatebreakerChargeDuration + 0.55f : gatebreakerChargeDuration);
            chargeCounterAccum = 0f;
            SetChargeVortexActive(true);
            TriggerAttackTelegraph(perilous: true, durationSec: gatebreakerChargeDuration);
            VoiceDirector.EnsureExists().PlayMonsterCue(monsterId, "gatebreaker", -1, transform, isBoss: true, cooldownSec: 6f, pitchJitter: 0f);

            if (hasAllNineBooks)
            {
                if (!skybookHintShown)
                {
                    skybookHintShown = true;
                    Toast.Show("墨尘传音：「九卷天书已明！巨灵神蓄势滞于斧柄三寸，重砸一棒可断其锋！」", 3.6f);
                }
                else
                    Toast.Show("斧柄空门已显 · 重击一棒断宣花斧！", 2.2f);
            }
            else
                Toast.Show("巨灵神高举宣花斧蓄力 · 重击可破招！", 1.8f);
        }

        void TickPhoenixCombo(float dt, Vector3 toP)
        {
            FaceTargetPlanar(targetPlayer.position, dt * 1.7f);
            comboStepTimer -= dt;
            if (comboStepTimer > 0f)
            {
                if (toP.sqrMagnitude > 4.2f)
                {
                    MovePlanar(toP.normalized * (moveSpeed * 1.60f * dt));
                    ApplyGroundStick(dt);
                }
                // 每拍凤穿花末尾 0.22s 内开启真物理斧刃逐帧判定，可被立棍或绕背精准躲开！
                if (!strikeDealt && comboStepTimer < 0.22f)
                {
                    bool finalNext = (comboStep + 1) >= 3;
                    Vector3 fb = transform.position + transform.forward * 2.5f + Vector3.up * 1.0f;
                    if (TickPhysicalAxeBladeHit(baseAttackDamage * (finalNext ? 1.35f : 0.92f), finalNext ? 12f : 6f, heavy: finalNext, bladeRadius: 0.54f, fallbackCenter: fb, fallbackRadius: finalNext ? 4.0f : 3.0f, allowShockwaveFallback: false))
                        strikeDealt = true;
                }
                return;
            }

            comboStep++;
            bool finalHit = comboStep >= 3;
            Vector3 center = transform.position + transform.forward * 2.5f + Vector3.up * 1.0f;
            Sfx.Hit(finalHit ? 0.85f : 0.55f);
            Vfx3AEffectsRuntime.SpawnStaffImpact3A(center, Vector3.up, finalHit ? 2 : 1);
            if (finalHit)
            {
                Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position + transform.forward * 2.5f);
                if (!strikeDealt)
                    TryDealGroundShockwaveHit(center, 3.8f, baseAttackDamage * 1.20f, 11f, heavy: true, maxJumpClearance: 1.50f);
            }

            if (finalHit)
                EnterRecover(0.84f);
            else if (comboStep == 2)
            {
                BeginPhysicalBladeWindow();
                comboStepTimer = 0.60f;
                TriggerAttackTelegraph(perilous: true, durationSec: 0.56f);
            }
            else
            {
                BeginPhysicalBladeWindow();
                comboStepTimer = 0.42f;
            }
        }

        void FireGaleAxeWaves(int count = 3)
        {
            Vector3 dir = targetPlayer.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            dir.Normalize();

            Vector3 origin = transform.position + Vector3.up * 1.45f + dir * 1.5f;
            Sfx.Skill();
            int half = count / 2;
            for (int i = -half; i <= half; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 15f, 0f) * dir;
                if (NineHeavenV4VfxAAA.Available)
                    NineHeavenV4VfxAAA.SpawnGoldenCrescentWave(origin, d, gameObject, 21f, baseAttackDamage * 0.95f, BossPhase >= 3 ? 1.35f : 1.15f);
                else
                    EnemyProjectile.Spawn(origin, d, gameObject, 17f, baseAttackDamage * 0.9f, InkGoldUI.GoldBright, 0.36f, null);
            }
        }

        void EnterRecover(float duration)
        {
            state = BossState.Recover;
            stateUntil = Time.time + duration;
            MarkPunishWindow(duration);
        }

        // =====================================================================
        // 黑神话级真物理斧刃逐帧胶囊体扫掠判定 + 压迫侧步绕行 + 近身动态变招连携
        // =====================================================================
        void BeginPhysicalBladeWindow()
        {
            strikeDealt = false;
            strikeVfxFired = false;
            bladeSweepPrimed = false;
        }

        Transform ResolveLeftPalmBone()
        {
            if (cachedLeftPalmBone != null) return cachedLeftPalmBone;
            foreach (var tr in GetComponentsInChildren<Transform>(true))
            {
                if (tr == null) continue;
                string nm = tr.name;
                if (nm == "Hand_L" || nm == "LeftHand" || nm == "mixamorig:LeftHand" || nm == "L_Hand" || nm.EndsWith("LeftHand"))
                {
                    cachedLeftPalmBone = tr;
                    return cachedLeftPalmBone;
                }
            }
            return null;
        }

        /// <summary>供运行期与实机 QA 盲审共用：将悟空精准锚定在巨灵神真实动画左铁掌掌心前（含胸甲前推安全距离与防穿地底限）。</summary>
        public Vector3 ComputeLeftPalmGrabWorldPos(float remGrabSec)
        {
            var palm = ResolveLeftPalmBone();
            if (palm != null)
            {
                Vector3 p = palm.position + transform.forward * 0.44f + Vector3.down * 0.72f;
                // 保证悟空始终悬吊于巨灵神身前左掌之外（绝不穿进巨灵神头盔或胸甲！）
                Vector3 rel = p - transform.position;
                float fwdDist = Vector3.Dot(rel, transform.forward);
                if (fwdDist < 1.28f)
                    p += transform.forward * (1.28f - fwdDist);
                p.y = Mathf.Max(p.y, transform.position.y + 0.18f);
                return p;
            }
            float lift01 = Mathf.Clamp01((remGrabSec - 0.24f) / 0.48f);
            return transform.position + transform.forward * 2.15f + Vector3.up * Mathf.Lerp(0.35f, 3.15f, lift01);
        }

        NineHeavenV4WeaponTrail ResolveWeaponTrail()
        {
            if (cachedWeaponTrail != null && cachedWeaponTrail.IsConfigured) return cachedWeaponTrail;
            if (Time.time < nextTrailResolveAt) return cachedWeaponTrail;
            nextTrailResolveAt = Time.time + 0.5f;
            cachedWeaponTrail = GetComponentInChildren<NineHeavenV4WeaponTrail>(true);
            return cachedWeaponTrail;
        }

        void GetPlayerBodyCapsule(out Vector3 pFoot, out Vector3 pHead, out float bodyRadius)
        {
            float perchY = (StaffFocusStanceSystem.Instance != null && StaffFocusStanceSystem.Instance.IsPillarPerching)
                ? Mathf.Max(0f, StaffFocusStanceSystem.Instance.PillarPerchHeight)
                : 0f;
            Vector3 bp = targetPlayer.position;
            pFoot = new Vector3(bp.x, bp.y + 0.30f + perchY, bp.z);
            pHead = new Vector3(bp.x, bp.y + 1.56f + perchY, bp.z);
            bodyRadius = 0.42f;
        }

        /// <summary>
        /// 逐帧真实 30k 宣花斧刃（bladeBase -> bladeTip）4 步防穿透扫掠胶囊体判定：
        /// - 精准计算空间线段到悟空身体胶囊的最短距离；立棍撑高真能从横扫斧面上方躲过，绕斧背真不挨打；
        /// - 命中火花直接炸在真实斧刃接触点，击退方向沿挥斧切线 + 外推法线；
        /// - 若在无视觉挂载的纯逻辑测试环境下自动回退球体判定，确保零回退风险。
        /// </summary>
        bool TickPhysicalAxeBladeHit(
            float dmg, float knockback, bool heavy, float bladeRadius,
            Vector3 fallbackCenter, float fallbackRadius, bool allowShockwaveFallback)
        {
            if (targetHealth == null || !targetHealth.IsAlive || targetPlayer == null) return false;

            var trail = ResolveWeaponTrail();
            if (trail == null || !trail.TryGetBladeSegmentWS(out Vector3 curBase, out Vector3 curTip))
                return TryDealSphereHit(fallbackCenter, fallbackRadius, dmg, knockback, heavy);

            if (!bladeSweepPrimed)
            {
                prevBladeBaseWS = curBase;
                prevBladeTipWS = curTip;
                bladeSweepPrimed = true;
            }

            GetPlayerBodyCapsule(out Vector3 pFoot, out Vector3 pHead, out float bodyR);
            float hitThresh = bladeRadius + bodyR;
            float hitThreshSq = hitThresh * hitThresh;

            bool hit = false;
            Vector3 contactPt = curTip;
            Vector3 swingVel = curTip - prevBladeTipWS;

            const int subSteps = 4;
            for (int s = 1; s <= subSteps; s++)
            {
                float k = s / (float)subSteps;
                Vector3 b0 = Vector3.Lerp(prevBladeBaseWS, curBase, k);
                Vector3 b1 = Vector3.Lerp(prevBladeTipWS, curTip, k);
                float dSq = SegmentToSegmentDistSq(b0, b1, pFoot, pHead, out Vector3 cBlade, out Vector3 cBody);
                if (dSq <= hitThreshSq)
                {
                    hit = true;
                    contactPt = (cBlade + cBody) * 0.5f;
                    break;
                }
            }

            prevBladeBaseWS = curBase;
            prevBladeTipWS = curTip;

            if (!hit)
            {
                if (allowShockwaveFallback)
                    return TryDealGroundShockwaveHit(fallbackCenter, fallbackRadius * 0.78f, dmg * 0.85f, knockback * 0.85f, heavy, maxJumpClearance: 1.45f);
                return false;
            }

            Vector3 outDir = targetPlayer.position - transform.position;
            outDir.y = 0f;
            Vector3 swPlanar = new Vector3(swingVel.x, 0f, swingVel.z);
            Vector3 pushDir = (outDir.sqrMagnitude > 0.01f ? outDir.normalized : transform.forward) * 0.72f
                            + (swPlanar.sqrMagnitude > 0.002f ? swPlanar.normalized : transform.forward) * 0.28f;
            if (pushDir.sqrMagnitude < 0.001f) pushDir = transform.forward;
            pushDir.Normalize();

            var info = new DamageInfo(dmg, contactPt, pushDir * knockback, gameObject, heavy);
            targetHealth.TakeDamage(info);
            Vfx.HitSpark(contactPt, InkGoldUI.GoldBright, heavy ? 16 : 10, heavy ? 5.0f : 3.8f);
            return true;
        }

        /// <summary>近身铁肩撞躯干判定（尊重立棍撑高高度）。</summary>
        bool TryDealBodyCapsuleHit(Vector3 center, float radius, float dmg, float knockback, bool heavy)
        {
            if (targetHealth == null || !targetHealth.IsAlive || targetPlayer == null) return false;
            GetPlayerBodyCapsule(out Vector3 pFoot, out Vector3 pHead, out float bodyR);
            Vector3 mid = (pFoot + pHead) * 0.5f;
            if (Vector3.Distance(center, mid) > radius + bodyR) return false;
            Vector3 dir = targetPlayer.position - transform.position;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.001f ? dir.normalized : transform.forward;
            targetHealth.TakeDamage(new DamageInfo(dmg, mid, dir * knockback, gameObject, heavy));
            return true;
        }

        /// <summary>贴地重砸震波判定：悟空立棍升空超过 maxJumpClearance 可完整腾空避开地面震荡！</summary>
        bool TryDealGroundShockwaveHit(Vector3 center, float radius, float dmg, float knockback, bool heavy, float maxJumpClearance)
        {
            if (targetHealth == null || !targetHealth.IsAlive || targetPlayer == null) return false;
            GetPlayerBodyCapsule(out Vector3 pFoot, out _, out float bodyR);
            float heightAboveGround = pFoot.y - transform.position.y;
            if (heightAboveGround > maxJumpClearance) return false;

            Vector3 diff = targetPlayer.position - center;
            diff.y = 0f;
            if (diff.magnitude > radius + bodyR) return false;

            Vector3 dir = diff.sqrMagnitude > 0.001f ? diff.normalized : transform.forward;
            targetHealth.TakeDamage(new DamageInfo(dmg, targetPlayer.position + Vector3.up * 0.8f, dir * knockback, gameObject, heavy));
            return true;
        }

        /// <summary>0-GC 精确 3D 线段对线段最近距离平方（Ericson Real-Time Collision Detection）。</summary>
        static float SegmentToSegmentDistSq(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
        {
            Vector3 d1 = q1 - p1;
            Vector3 d2 = q2 - p2;
            Vector3 r = p1 - p2;
            float a = Vector3.Dot(d1, d1);
            float e = Vector3.Dot(d2, d2);
            float f = Vector3.Dot(d2, r);
            float s, t;

            if (a <= 1e-6f && e <= 1e-6f)
            {
                c1 = p1; c2 = p2;
                return (c1 - c2).sqrMagnitude;
            }
            if (a <= 1e-6f)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-6f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }
            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
            return (c1 - c2).sqrMagnitude;
        }

        /// <summary>
        /// 黑神话式压迫走位步法：
        /// - 远距（>6.5m）大步疾逼，中近距（2.6..6.5m）带方向随机切换的斜向绕行踱步逼招，杜绝呆立干站；
        /// - 侧步前做地面悬崖防坠探针，遇断崖/石柱自动反向绕行。
        /// </summary>
        void TickPredatoryApproachStrafe(Vector3 toP, float dist, float dt)
        {
            float baseSpd = BossPhase >= 3 ? moveSpeed * 1.42f : (BossPhase == 2 ? moveSpeed * 1.24f : moveSpeed);
            Vector3 fwd = dist > 0.05f ? (toP / dist) : transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            if (Time.time >= nextStrafeFlipAt)
            {
                strafeSign = -strafeSign;
                nextStrafeFlipAt = Time.time + Random.Range(1.6f, 2.7f);
            }

            Vector3 moveDir;
            float spd;
            if (dist > 6.5f)
            {
                moveDir = (fwd + right * (strafeSign * 0.22f)).normalized;
                spd = baseSpd;
            }
            else if (dist > 2.8f)
            {
                // 压迫踱步绕圈（外加轻微贴近趋势，遇真实断崖自动反绕）
                float radial = dist > meleeRange * 0.92f ? 0.52f : 0.14f;
                Vector3 cand = (fwd * radial + right * (strafeSign * 0.85f)).normalized;
                if (HasSafeGroundAt(transform.position) && !HasSafeGroundAt(transform.position + cand * 1.45f))
                {
                    strafeSign = -strafeSign;
                    cand = (fwd * radial + right * (strafeSign * 0.85f)).normalized;
                }
                moveDir = cand;
                spd = baseSpd * 0.68f;
            }
            else
            {
                // 极贴身时略微侧滑拉开半步以利挥斧
                Vector3 cand = (-fwd * 0.28f + right * (strafeSign * 0.92f)).normalized;
                if (HasSafeGroundAt(transform.position) && !HasSafeGroundAt(transform.position + cand * 1.25f))
                    strafeSign = -strafeSign;
                moveDir = (-fwd * 0.28f + right * (strafeSign * 0.92f)).normalized;
                spd = baseSpd * 0.56f;
            }

            MovePlanar(moveDir * (spd * dt));
            ApplyGroundStick(dt);
        }

        bool HasSafeGroundAt(Vector3 probePos)
        {
            return Physics.Raycast(probePos + Vector3.up * 1.4f, Vector3.down, 4.5f, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// 黑神话式近身动态变招派生（严格限制 meleeChainDepth <= 1，确保终结招后永远留足玩家反打窗口！）：
        /// - 开山劈 -> 近身衔接横扫千军；
        /// - 横扫千军 -> 近身衔接退步反手斩（P1）或开山重劈（P2/P3）；
        /// - 退步反手斩 -> 玩家贪刀贴追时派生铁肩霸体撞升龙斧；
        /// - 凌空跃斩落地 -> P2/P3 贴身派生反手横扫防盲目绕背。
        /// </summary>
        bool TryBranchCloseCombatFollowup(BossState justFinished, float dist)
        {
            if (meleeChainDepth >= 1 || targetPlayer == null || dist > 5.2f) return false;
            bool aggressivePhase = BossPhase >= 2;

            if (justFinished == BossState.P1_OverheadStrike && (patternCursor % 2 == 0 || aggressivePhase))
            {
                meleeChainDepth++;
                state = BossState.P1_WideSweepWindup;
                stateUntil = Time.time + (aggressivePhase ? 0.34f : 0.40f);
                TriggerAttackTelegraph(perilous: false, durationSec: 0.34f);
                return true;
            }
            if (justFinished == BossState.P1_WideSweepStrike && dist < 4.6f && (patternCursor % 3 == 1 || aggressivePhase))
            {
                meleeChainDepth++;
                if (aggressivePhase && patternCursor % 2 == 0)
                {
                    state = BossState.P1_OverheadWindup;
                    stateUntil = Time.time + 0.48f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.46f);
                }
                else
                {
                    Vector3 away = transform.position - targetPlayer.position; away.y = 0f;
                    retreatDir = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
                    state = BossState.P1_RetreatBackhandWindup;
                    stateUntil = Time.time + 0.40f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.38f);
                }
                return true;
            }
            if (justFinished == BossState.P1_RetreatBackhandStrike && aggressivePhase && dist < 4.8f)
            {
                meleeChainDepth++;
                state = BossState.P1_ShoulderBargeWindup;
                stateUntil = Time.time + 0.42f;
                TriggerAttackTelegraph(perilous: false, durationSec: 0.40f);
                return true;
            }
            if (justFinished == BossState.P1_LeapSlamDrop && aggressivePhase && dist < 4.5f && patternCursor % 2 == 0)
            {
                meleeChainDepth++;
                state = BossState.P1_WideSweepWindup;
                stateUntil = Time.time + 0.38f;
                TriggerAttackTelegraph(perilous: false, durationSec: 0.36f);
                return true;
            }
            return false;
        }

        void BeginLeapSlam()
        {
            leapStartPos = transform.position;
            leapTargetPos = ComputeMeleeStandoffPos(targetPlayer != null ? targetPlayer.position : transform.position + transform.forward * 6f, 2.15f);
            leapTimer = 0f;
            if (NineHeavenV4VfxAAA.Available)
                NineHeavenV4VfxAAA.EmitFootDust(transform.position, 2.1f);
            TriggerAttackTelegraph(perilous: true, durationSec: 0.60f);
            state = BossState.P1_LeapSlamRise;
        }

        Vector3 ComputeMeleeStandoffPos(Vector3 targetPos, float standoffMeters)
        {
            Vector3 d = targetPos - transform.position;
            d.y = 0f;
            float mag = d.magnitude;
            if (mag <= standoffMeters + 0.25f) return transform.position;
            Vector3 dir = d / mag;
            Vector3 res = targetPos - dir * standoffMeters;
            res.y = targetPos.y;
            return res;
        }

        void EmitBootDust(float scale)
        {
            if (Time.time < nextFootDustAt || !NineHeavenV4VfxAAA.Available) return;
            nextFootDustAt = Time.time + 0.085f;
            NineHeavenV4VfxAAA.EmitFootDust(transform.position, scale);
        }

        void ApplyGroundStick(float dt)
        {
            if (cc != null && cc.enabled)
                cc.Move(Vector3.down * (9.8f * dt));
        }

        void SetChargeVortexActive(bool active)
        {
            if (!active)
            {
                if (chargeVortexGo != null) chargeVortexGo.SetActive(false);
                return;
            }

            if (chargeVortexGo == null)
            {
                if (customChargeVortexPrefab != null)
                {
                    chargeVortexGo = Instantiate(customChargeVortexPrefab, transform);
                    chargeVortexGo.transform.localPosition = new Vector3(0f, 2.7f, 0.8f);
                }
                else
                {
                    EnsureVortexTex();
                    chargeVortexGo = new GameObject("Julingshen_GaleChargeVortex");
                    chargeVortexGo.transform.SetParent(transform, false);
                    chargeVortexGo.transform.localPosition = new Vector3(0f, 2.7f, 0.85f);

                    var ps = chargeVortexGo.AddComponent<ParticleSystem>();
                    var main = ps.main;
                    main.loop = true;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(-5.5f, -3.2f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.68f);
                    main.startColor = new ParticleSystem.MinMaxGradient(
                        new Color(0.98f, 0.82f, 0.42f, 0.78f),
                        new Color(0.56f, 0.84f, 0.80f, 0.56f));
                    main.maxParticles = 64;

                    var emit = ps.emission;
                    emit.rateOverTime = 46f;

                    var shape = ps.shape;
                    shape.shapeType = ParticleSystemShapeType.Sphere;
                    shape.radius = 2.6f;

                    var vel = ps.velocityOverLifetime;
                    vel.enabled = true;
                    vel.orbitalY = new ParticleSystem.MinMaxCurve(3.4f);

                    var pr = chargeVortexGo.GetComponent<ParticleSystemRenderer>();
                    Shader sh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Sprites/Default");
                    var mat = new Material(sh) { mainTexture = vortexGlowTex };
                    Vfx.ApplyColor(mat, Color.white);
                    pr.sharedMaterial = mat;
                }
            }
            chargeVortexGo.SetActive(true);
        }

        static void EnsureVortexTex()
        {
            if (vortexGlowTex != null) return;
            const int sz = 64;
            vortexGlowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float r = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                px[y * sz + x] = new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f));
            }
            vortexGlowTex.SetPixels(px);
            vortexGlowTex.Apply(false, true);
        }

        protected override void OnMythEnemyDied(DamageInfo info)
        {
            ClearIronGuardAura();
            if (phase3Halo != null) { Destroy(phase3Halo.gameObject); phase3Halo = null; }
            UnifiedSaveManager.UnlockAbility("cloudSomersault");
            UnifiedSaveManager.SetWorldFlag("FLAG_JULINGSHEN_DEFEATED", "1");
            UnifiedSaveManager.SetWorldFlag("FLAG_NH_COMPLETED", "1");
            UnifiedSaveManager.AutoSave();
            Toast.Show("巨灵神伏诛 · 九重古禁瓦解 · 筋斗云重归（按 C 腾云）！", 3.6f);
        }
    }
}
