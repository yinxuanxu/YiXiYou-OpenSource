using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Save;
using Zaomeng.Systems.VFX3A;

namespace Zaomeng.Realms
{
    /// <summary>
    /// V40 旗舰级 3A 第一幕守关 Boss：「鬼门锁魂判官 · 崔珏」（MON_UW_GATE_WARDEN，3.15 m 古神人脸甲胄判官 + 幽冥锁魂戟 + 悬浮《生死簿》）
    /// 对标《黑神话：悟空》Boss 架构：
    /// - 三阶段 15+ 招式与连招变招：
    ///   · 一阶段（100%–65% HP · 阴司镇关）：断魂重劈、玄链横扫、阴戟突刺、《生死簿》朱笔判符三连弹、近身压迫后撤回马斩；
    ///   · 二阶段（65%–30% HP · 勾魂索命）：颌骨怒吼转阶段、快慢刀二连斩、勾魂玄铁锁链拉扯投技、幽冥判地连刺、读玩家喝葫芦突刺惩罚、可重击破招的「渊锁百鬼阵」；
    ///   · 三阶段（<30% HP · 生死定籍）：六枚悬空判令光环觉醒、凌空绝命跃砸（留持久玄武岩裂坑贴花+击碎周边石灯香炉）、三段快慢裁决连斩、三百六十度旋风收魂；
    /// - 联动 UnderworldBossFaceAndPhysics 实时驱动面部表情 BlendShape、活眼注视/危招瞳光、帽翅/长须/红袍/铁链物理、动态随身布光、重甲脚步/锁链 Foley 与 14 句古韵情境判词。
    /// </summary>
    public sealed class UnderworldGateBossAI : MythEnemyBase
    {
        public enum WardenState
        {
            Idle,
            Approach,
            P1_OverheadWindup,
            P1_OverheadStrike,
            P1_ChainSweepWindup,
            P1_ChainSweepStrike,
            P1_SoulLungeWindup,
            P1_SoulLungeStrike,
            P1_LedgerBoltsWindup,
            P1_LedgerBoltsCast,
            P1_BackstepSlash,
            Phase2Roar,
            P2_FastSweepWindup,
            P2_FastSweepStrike,
            P2_DelayedChopWindup,
            P2_DelayedChopStrike,
            P2_ChainPullWindup,
            P2_ChainPullStrike,
            P2_VerdictSpikesWindup,
            P2_VerdictSpikesCast,
            P2_SoulLockCharge,      // 危招 + 可重击打断破防窗口
            P2_SoulLockDetonate,
            Phase3Awakening,
            P3_LeapSlamWindup,
            P3_LeapSlamAir,
            P3_LeapSlamImpact,
            P3_ThreeHitJudgement,
            P3_SpinningReaper,
            StaggeredKneel,
            Recover
        }

        [Header("鬼门锁魂判官 · 战斗与三阶段参数")]
        public float moveSpeed = 4.05f;
        public float meleeRange = 3.75f;
        public float phase2Threshold = 0.65f;
        public float phase3Threshold = 0.30f;
        public float arenaClampRadius = 6.4f;
        public float soulLockChargeDuration = 1.70f;
        public float counterDamageThreshold = 15f;

        public event Action<UnderworldGateBossAI> OnBossEngaged;
        public event Action<UnderworldGateBossAI> OnBossDefeated;

        public WardenState CurrentState => state;
        public bool IsInCounterWindow => state == WardenState.P2_SoulLockCharge;

        WardenState state = WardenState.Idle;
        Vector3 arenaAnchor;
        Vector3 lungeDir;
        Vector3 leapStartPos;
        Vector3 leapTargetPos;
        float leapElapsed;
        float leapDuration = 0.68f;
        float stateUntil;
        float nextSkillAt;
        int patternCursor;
        int subComboStep;
        bool strikeDealt;
        bool phase2Triggered;
        bool phase3Triggered;
        float chargeCounterAccum;
        float lastMoveSpeedNorm;

        // 玩家行为读取（喝葫芦惩罚 + 近身连击防压制 + 情境判词冷却）
        float lastObservedPlayerHp = -1f;
        float nextHealPunishAt = -99f;
        int closeHitsTakenRecently;
        float lastHitTakenAt = -99f;
        float nextDialogueAt = -99f;
        bool firstBloodLineSpoken;
        float footstepTimer;

        // 动画、面部/物理联动与 0-GC 运行时 VFX / 持久玄武岩裂坑
        Animator anim;
        UnderworldBossFaceAndPhysics facePhysics;
        bool animParamsChecked;
        bool pMoveSpeed, pAttackId, pAttackTrigger, pCastVortex, pPhase2Roar, pPhase3Awaken, pDie, pStaggerKneel, pHitReact, pParried;
        GameObject soulRingGo;
        Light bossAuraLight;
        AudioSource bossAudio;
        AudioSource bossFoleyAudio;
        AudioSource bossBgmSource;
        float targetBgmVol;
        Renderer[] bossRenderers;
        MaterialPropertyBlock charAaaMpb;
        float deathDissolveElapsed = -1f;
        readonly List<UnityEngine.Object> runtimeOwned = new List<UnityEngine.Object>();
        readonly Queue<GameObject> activeCrackDecals = new Queue<GameObject>();
        Material sharedCrackMat;
        Material sharedSlashMat;

        static readonly int PropBattleDamage = Shader.PropertyToID("_BattleDamage");
        static readonly int PropDeathDissolve = Shader.PropertyToID("_DeathDissolve");

        bool hudRefsSearched;
        CombatHUD cachedHud;
        Text cachedHudSealGlyph;
        Text cachedHudSubText;

        static readonly Color SoulCyan = new Color(0.20f, 0.94f, 0.88f, 1f);
        static readonly Color SoulVermilion = new Color(1.42f, 0.18f, 0.08f, 1f); // Deep arterial cinnabar calligraphy ink slash!
        static readonly Color DeityGold = new Color(1.0f, 0.78f, 0.32f, 1f);

        protected override void Awake()
        {
            if (string.IsNullOrEmpty(monsterId)) monsterId = "MON_UW_GATE_WARDEN";
            if (string.IsNullOrEmpty(overrideDisplayName)) overrideDisplayName = "幽冥镇关使 · 崔珏";
            useBalanceCatalog = false;
            if (baseMaxHealth <= 1f) baseMaxHealth = 440f;
            if (baseAttackDamage <= 0.1f) baseAttackDamage = 15f;
            if (baseMoveSpeed <= 0.1f) baseMoveSpeed = moveSpeed;
            detectRange = 14.8f;
            loseRange = 28f;
            healthBarHeight = 3.65f;
            turnSpeed = 8.2f;

            base.Awake();

            InjectUnderworldBossDef();
            maxPosture = 125f;
            currentPosture = 0f;
            arenaAnchor = transform.position;

            bossAudio = gameObject.AddComponent<AudioSource>();
            bossAudio.playOnAwake = false;
            bossAudio.loop = false;
            bossAudio.spatialBlend = 0f;

            bossFoleyAudio = gameObject.AddComponent<AudioSource>();
            bossFoleyAudio.playOnAwake = false;
            bossFoleyAudio.loop = false;
            bossFoleyAudio.spatialBlend = 0.25f;

            bossBgmSource = gameObject.AddComponent<AudioSource>();
            bossBgmSource.playOnAwake = false;
            bossBgmSource.loop = true;
            bossBgmSource.spatialBlend = 0f;
            bossBgmSource.priority = 32;
            bossBgmSource.volume = 0f;
            charAaaMpb = new MaterialPropertyBlock();
        }

        protected override void Start()
        {
            base.Start();
            CacheAnimatorAndRigDrivers();
            SetupAuraLight();
            bossRenderers = GetComponentsInChildren<Renderer>(true);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (soulRingGo != null) Destroy(soulRingGo);
            while (activeCrackDecals.Count > 0)
            {
                var d = activeCrackDecals.Dequeue();
                if (d != null) Destroy(d);
            }
            for (int i = 0; i < runtimeOwned.Count; i++)
                if (runtimeOwned[i] != null) Destroy(runtimeOwned[i]);
            runtimeOwned.Clear();
        }

        public void SetArenaAnchor(Vector3 center, float radius)
        {
            arenaAnchor = center;
            arenaClampRadius = Mathf.Max(3.5f, radius);
        }

        void InjectUnderworldBossDef()
        {
            var customDef = new MonsterDef
            {
                id = "MON_UW_GATE_WARDEN",
                name = "幽冥镇关使 · 崔珏",
                title = "鬼门锁魂判官",
                tierRole = "Boss",
                heightM = 3.15f,
                combatRole = "鬼门关三阶段守关判官",
                weakness = "铜头弹反 / 渊锁蓄力期重击破阵",
                essenceReward = 360,
                drops = new[]
                {
                    new MonsterDropDef { itemId = 101, chance = 1.0f, minCount = 2, maxCount = 2 }
                }
            };

            try
            {
                var prop = typeof(MythEnemyBase).GetProperty("Def", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null && prop.CanWrite) { prop.SetValue(this, customDef); return; }
                var backing = typeof(MythEnemyBase).GetField("<Def>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
                if (backing != null) backing.SetValue(this, customDef);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[UnderworldGateBossAI] Def injection note: " + ex.Message);
            }
        }

        void CacheAnimatorAndRigDrivers()
        {
            if (animParamsChecked) return;
            animParamsChecked = true;
            anim = GetComponentInChildren<Animator>(true);
            facePhysics = GetComponentInChildren<UnderworldBossFaceAndPhysics>(true);
            if (facePhysics == null && anim != null)
                facePhysics = anim.gameObject.AddComponent<UnderworldBossFaceAndPhysics>();

            if (anim == null || anim.runtimeAnimatorController == null) return;
            foreach (var p in anim.parameters)
            {
                if (p.name == "MoveSpeed" && p.type == AnimatorControllerParameterType.Float) pMoveSpeed = true;
                else if (p.name == "AttackId" && p.type == AnimatorControllerParameterType.Int) pAttackId = true;
                else if (p.name == "AttackTrigger" && p.type == AnimatorControllerParameterType.Trigger) pAttackTrigger = true;
                else if (p.name == "CastVortex" && p.type == AnimatorControllerParameterType.Trigger) pCastVortex = true;
                else if (p.name == "Phase2Roar" && p.type == AnimatorControllerParameterType.Trigger) pPhase2Roar = true;
                else if (p.name == "Phase3Awaken" && p.type == AnimatorControllerParameterType.Trigger) pPhase3Awaken = true;
                else if (p.name == "Die" && p.type == AnimatorControllerParameterType.Trigger) pDie = true;
                else if (p.name == "StaggerKneelLoop" && p.type == AnimatorControllerParameterType.Bool) pStaggerKneel = true;
                else if (p.name == "HitReact" && p.type == AnimatorControllerParameterType.Trigger) pHitReact = true;
                else if (p.name == "Parried" && p.type == AnimatorControllerParameterType.Trigger) pParried = true;
            }
        }

        void SetupAuraLight()
        {
            var ltGo = new GameObject("UW_BossSpectralAura");
            ltGo.transform.SetParent(transform, false);
            ltGo.transform.localPosition = new Vector3(0f, 2.2f, 0.55f);
            bossAuraLight = ltGo.AddComponent<Light>();
            bossAuraLight.type = LightType.Point;
            bossAuraLight.color = SoulCyan;
            bossAuraLight.intensity = 9.5f;
            bossAuraLight.range = 8.5f;
            bossAuraLight.shadows = LightShadows.None;
        }

        protected override void OnBeforeDamageEvaluated(ref DamageInfo info)
        {
            if (state == WardenState.P2_SoulLockCharge)
            {
                float contrib = info.heavy ? info.amount * 1.9f : info.amount;
                chargeCounterAccum += contrib;
                Vfx.HitSpark(info.hitPoint, SoulCyan, 14, 4.4f);
                if (chargeCounterAccum >= counterDamageThreshold)
                    TriggerRitualCounterBreak();
            }
        }

        protected override void OnDamagedFeedback(DamageInfo info)
        {
            if (facePhysics != null) facePhysics.TriggerHitSnarl(info.heavy ? 1f : 0.55f);

            if (Time.time - lastHitTakenAt > 2.2f) closeHitsTakenRecently = 0;
            lastHitTakenAt = Time.time;
            closeHitsTakenRecently++;

            if (!firstBloodLineSpoken && IsEngaged)
            {
                firstBloodLineSpoken = true;
                SpeakJudgeLine("「好硬的铁棒！三百年未见这般狂妄石猴！」", 2.4f, force: false);
            }

            if (pHitReact && anim != null && (state == WardenState.Approach || state == WardenState.Recover))
                anim.SetTrigger("HitReact");
        }

        void TriggerRitualCounterBreak()
        {
            SetSoulRingActive(false);
            state = WardenState.StaggeredKneel;
            stateUntil = Time.time + 3.6f;
            EnterStagger(3.6f, 1.75f, "破阵断魂 · 生死判阵崩碎！");
            if (facePhysics != null) facePhysics.TriggerHitSnarl(1f);
            Vfx3AEffectsRuntime.SpawnStaffImpact3A(transform.position + Vector3.up * 1.6f, Vector3.up, 2);
            PlayBossClip("Audio/Combat3A/SFX_SeeThrough_Parry", 0.85f);
            Sfx.HeavyHit();
            SpeakJudgeLine("「呃啊——竟敢硬撼本官《生死簿》法阵！」", 2.5f, force: true);
        }

        public override void OnParriedByPlayer(GameObject defender, float staggerSec)
        {
            if (IsDead) return;
            SetSoulRingActive(false);
            bool heavyMove = state == WardenState.P1_OverheadStrike
                          || state == WardenState.P2_DelayedChopStrike
                          || state == WardenState.P1_SoulLungeStrike
                          || state == WardenState.P3_LeapSlamImpact
                          || state == WardenState.P3_ThreeHitJudgement;
            AddPostureDamage(heavyMove ? 54f : 40f, "铜头震戟 · 架势崩碎");
            float dur = heavyMove ? Mathf.Max(staggerSec, 2.9f) : Mathf.Max(staggerSec * 0.92f, 2.1f);
            state = WardenState.StaggeredKneel;
            stateUntil = Time.time + dur;
            EnterStagger(dur, heavyMove ? 1.72f : 1.55f, "铜头震戟 · 判官失衡");
            if (pParried && anim != null) anim.SetTrigger("Parried");
            if (facePhysics != null) facePhysics.TriggerHitSnarl(1f);
            PlayBossClip("Audio/Combat3A/SFX_SeeThrough_Parry", 0.90f);
            Vfx.HitSpark(transform.position + transform.forward * 1.4f + Vector3.up * 1.65f, DeityGold, 22, 5.4f);
            SpeakJudgeLine("「铜头铁臂……竟真有几分齐天大圣遗风！」", 2.4f, force: true);
        }

        void Update()
        {
            UpdateBossBgmAndShaderFX(Time.deltaTime);
            if (IsDead || MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen || Time.timeScale <= 0.001f) return;
            if (IsBehaviorPausedByEcology) return;
            if (targetPlayer == null) ResolvePlayer();
            if (targetPlayer == null) return;

            if (facePhysics != null) facePhysics.SetPlayerTarget(targetPlayer);

            float dt = Time.deltaTime;
            Vector3 toP = targetPlayer.position - transform.position;
            toP.y = 0f;
            float dist = toP.magnitude;

            if (!IsEngaged && dist <= detectRange)
                EngageBoss();
            if (!IsEngaged)
            {
                SetAnimMoveSpeed(0f, dt);
                UpdateFaceDriverFromState();
                return;
            }

            // 实时检测玩家是否喝葫芦回血（黑悟空经典喝药惩罚机制）
            bool playerJustHealed = DetectPlayerGourdHeal(dist);

            if (IsStaggered && state != WardenState.StaggeredKneel)
            {
                SetSoulRingActive(false);
                state = WardenState.StaggeredKneel;
                stateUntil = staggerUntil;
            }

            // 65% 转二阶段「勾魂索命」；30% 转三阶段「生死定籍 · 绝命裁决」
            if (!phase2Triggered && Health != null && Health.HealthPercent <= phase2Threshold
                && state != WardenState.StaggeredKneel && state != WardenState.Phase2Roar && state != WardenState.Phase3Awakening)
            {
                BeginPhase2Roar();
                UpdateFaceDriverFromState();
                return;
            }
            if (phase2Triggered && !phase3Triggered && Health != null && Health.HealthPercent <= phase3Threshold
                && state != WardenState.StaggeredKneel && state != WardenState.Phase2Roar && state != WardenState.Phase3Awakening)
            {
                BeginPhase3Awakening();
                UpdateFaceDriverFromState();
                return;
            }

            float targetMoveNorm = 0f;

            switch (state)
            {
                case WardenState.Approach:
                    transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 6f);
                    FaceTargetPlanar(targetPlayer.position, dt);

                    if (playerJustHealed && dist > 3.2f)
                    {
                        TriggerGourdHealPunish(dist);
                        break;
                    }
                    if (closeHitsTakenRecently >= 3 && dist < 3.2f && Time.time >= nextSkillAt - 0.35f)
                    {
                        closeHitsTakenRecently = 0;
                        StartBackstepSlash();
                        break;
                    }
                    if (Time.time >= nextSkillAt && dist <= 12.5f)
                    {
                        ChooseNextAttack(dist);
                        break;
                    }
                    if (dist > meleeRange * 0.85f)
                    {
                        float spd = BossPhase >= 3 ? moveSpeed * 1.35f : (BossPhase == 2 ? moveSpeed * 1.22f : moveSpeed);
                        SafeMoveInArena(toP.normalized * (spd * dt), dt);
                        targetMoveNorm = BossPhase >= 2 ? 1.0f : 0.65f;
                        TickHeavyArmorFootstep(dt, BossPhase >= 2 ? 0.38f : 0.50f);
                    }
                    break;

                // ---- 一阶段：断魂重劈 ----
                case WardenState.P1_OverheadWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.25f);
                    if (Time.time >= stateUntil)
                    {
                        strikeDealt = false;
                        state = WardenState.P1_OverheadStrike;
                        stateUntil = Time.time + 0.36f;
                    }
                    break;

                case WardenState.P1_OverheadStrike:
                    if (!strikeDealt)
                    {
                        strikeDealt = true;
                        Vector3 groundPt = transform.position + transform.forward * 2.65f;
                        Vector3 hitCenter = groundPt + Vector3.up * 0.95f;
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_HeavySlash", 0.78f);
                        PlayBossClip("Audio/Traversal/TRV_Cloud_SlamImpact", 0.62f);
                        Sfx.HeavyHit();
                        SpawnSlashArcVfx(1.42f, new Vector3(0f, 0f, 88f), SoulVermilion);
                        SpawnBasaltCrackDecal(groundPt, 3.4f, SoulVermilion);
                        UnderworldBossDestructibleProp.TryShatterInRadius(groundPt, 3.2f, 8.2f);
                        Vfx3AEffectsRuntime.SpawnCloudSlam3A(groundPt);
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(hitCenter, Vector3.up, 2);
                        Vfx.HitSpark(hitCenter, SoulVermilion, 18, 4.8f);
                        TryDealSphereHit(hitCenter, 3.25f, baseAttackDamage * 1.38f, 11.5f, true);
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.80f);
                    break;

                // ---- 一阶段：玄链横扫（近身可智能变招后撤斩！）----
                case WardenState.P1_ChainSweepWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.15f);
                    if (Time.time >= stateUntil)
                    {
                        strikeDealt = false;
                        state = WardenState.P1_ChainSweepStrike;
                        stateUntil = Time.time + 0.34f;
                    }
                    break;

                case WardenState.P1_ChainSweepStrike:
                    if (!strikeDealt)
                    {
                        strikeDealt = true;
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_ChainDrag", 0.72f);
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_HeavySlash", 0.68f);
                        Sfx.Skill();
                        SpawnSlashArcVfx(1.55f, new Vector3(8f, 0f, 0f), SoulCyan);
                        Vector3 c = transform.position + transform.forward * 1.7f + Vector3.up * 1.2f;
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(c, Vector3.up, 1);
                        Vfx.HitSpark(c, SoulCyan, 16, 5.0f);
                        TryDealSphereHit(transform.position + Vector3.up * 1.05f, 4.35f, baseAttackDamage * 1.05f, 9.5f, false);
                    }
                    if (Time.time >= stateUntil)
                    {
                        // 距离极近时智能衔接后撤回马斩，打破固定木桩循环
                        if (dist < 2.65f && patternCursor % 2 == 0)
                            StartBackstepSlash();
                        else
                            EnterRecover(0.70f);
                    }
                    break;

                // ---- 一阶段/喝药惩罚：阴戟突刺 ----
                case WardenState.P1_SoulLungeWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 2.0f);
                    if (Time.time >= stateUntil)
                    {
                        Vector3 d = targetPlayer.position - transform.position;
                        d.y = 0f;
                        lungeDir = d.sqrMagnitude > 0.01f ? d.normalized : transform.forward;
                        strikeDealt = false;
                        state = WardenState.P1_SoulLungeStrike;
                        stateUntil = Time.time + 0.42f;
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_HeavySlash", 0.74f);
                        Sfx.Skill();
                    }
                    break;

                case WardenState.P1_SoulLungeStrike:
                    if (stateUntil - Time.time > 0.14f)
                    {
                        SafeMoveInArena(lungeDir * (14.8f * dt), dt);
                        targetMoveNorm = 1.0f;
                    }
                    else if (!strikeDealt)
                    {
                        strikeDealt = true;
                        Vector3 impact = transform.position + transform.forward * 2.6f + Vector3.up * 1.05f;
                        Sfx.HeavyHit();
                        SpawnSlashArcVfx(1.25f, new Vector3(0f, 0f, 22f), SoulVermilion);
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(impact, Vector3.up, 2);
                        Vfx.HitSpark(impact, SoulVermilion, 16, 4.6f);
                        TryDealSphereHit(impact, 3.35f, baseAttackDamage * 1.30f, 11f, true);
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.74f);
                    break;

                // ---- 新增：《生死簿》朱笔判符三连弹 ----
                case WardenState.P1_LedgerBoltsWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.8f);
                    if (Time.time >= stateUntil)
                    {
                        strikeDealt = false;
                        state = WardenState.P1_LedgerBoltsCast;
                        stateUntil = Time.time + 0.42f;
                    }
                    break;

                case WardenState.P1_LedgerBoltsCast:
                    if (!strikeDealt)
                    {
                        strikeDealt = true;
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_SoulBurst", 0.76f);
                        if (facePhysics != null) facePhysics.TriggerLedgerPulse(1f);
                        FireSpectralSoulBolts(BossPhase >= 3 ? 5 : 3, SoulVermilion, 15.2f);
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.68f);
                    break;

                // ---- 新增：后撤回马斩 ----
                case WardenState.P1_BackstepSlash:
                    if (stateUntil - Time.time > 0.24f)
                    {
                        SafeMoveInArena(-transform.forward * (8.5f * dt), dt);
                    }
                    else if (!strikeDealt)
                    {
                        strikeDealt = true;
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_HeavySlash", 0.72f);
                        SpawnSlashArcVfx(1.45f, new Vector3(-6f, 0f, 15f), DeityGold);
                        TryDealSphereHit(transform.position + transform.forward * 1.8f + Vector3.up * 1.1f, 3.9f, baseAttackDamage * 0.95f, 10.5f, false);
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.58f);
                    break;

                // ---- 二阶段转阶段怒吼 ----
                case WardenState.Phase2Roar:
                    if (Time.time >= stateUntil)
                        EnterRecover(0.45f);
                    break;

                // ---- 二阶段：快慢刀二连斩 ----
                case WardenState.P2_FastSweepWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.7f);
                    if (Time.time >= stateUntil)
                    {
                        strikeDealt = false;
                        state = WardenState.P2_FastSweepStrike;
                        stateUntil = Time.time + 0.30f;
                    }
                    break;

                case WardenState.P2_FastSweepStrike:
                    if (!strikeDealt)
                    {
                        strikeDealt = true;
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_HeavySlash", 0.72f);
                        SpawnSlashArcVfx(1.50f, Vector3.zero, SoulCyan);
                        Vector3 c = transform.position + transform.forward * 2.1f + Vector3.up * 1.1f;
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(c, Vector3.up, 1);
                        TryDealSphereHit(transform.position + Vector3.up * 1.0f, 4.25f, baseAttackDamage * 0.95f, 8.5f, false);
                    }
                    if (Time.time >= stateUntil)
                    {
                        state = WardenState.P2_DelayedChopWindup;
                        stateUntil = Time.time + 0.78f;
                        TriggerAttackTelegraph(perilous: true, durationSec: 0.74f);
                        FireAttackAnim(1);
                    }
                    break;

                case WardenState.P2_DelayedChopWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 2.1f);
                    if (Time.time >= stateUntil)
                    {
                        strikeDealt = false;
                        state = WardenState.P2_DelayedChopStrike;
                        stateUntil = Time.time + 0.36f;
                    }
                    break;

                case WardenState.P2_DelayedChopStrike:
                    if (!strikeDealt)
                    {
                        strikeDealt = true;
                        Vector3 groundPt = transform.position + transform.forward * 2.85f;
                        Vector3 impact = groundPt + Vector3.up * 0.95f;
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_HeavySlash", 0.85f);
                        PlayBossClip("Audio/Traversal/TRV_Cloud_SlamImpact", 0.75f);
                        Sfx.HeavyHit();
                        SpawnSlashArcVfx(1.50f, new Vector3(0f, 0f, 90f), SoulVermilion);
                        SpawnBasaltCrackDecal(groundPt, 3.8f, SoulVermilion);
                        UnderworldBossDestructibleProp.TryShatterInRadius(groundPt, 3.6f, 9.5f);
                        Vfx3AEffectsRuntime.SpawnCloudSlam3A(groundPt);
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(impact, Vector3.up, 2);
                        Vfx.HitSpark(impact, SoulVermilion, 20, 5.2f);
                        TryDealSphereHit(impact, 3.75f, baseAttackDamage * 1.58f, 14f, true);
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.84f);
                    break;

                // ---- 新增二阶段：勾魂玄铁锁链拉扯投技 ----
                case WardenState.P2_ChainPullWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 2.2f);
                    if (Time.time >= stateUntil)
                    {
                        strikeDealt = false;
                        state = WardenState.P2_ChainPullStrike;
                        stateUntil = Time.time + 0.50f;
                    }
                    break;

                case WardenState.P2_ChainPullStrike:
                    if (!strikeDealt)
                    {
                        strikeDealt = true;
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_ChainDrag", 0.92f);
                        SpawnChainLashBeam(targetPlayer.position + Vector3.up * 1.1f);
                        // 若玩家在正前方扇形 8.8m 内未及时闪避，玄链瞬间锁魂拉至身前并接重劈！
                        Vector3 flatToP = targetPlayer.position - transform.position;
                        flatToP.y = 0f;
                        float d = flatToP.magnitude;
                        float ang = Vector3.Angle(transform.forward, flatToP);
                        if (d > 1.8f && d <= 8.8f && ang <= 32f)
                        {
                            Vector3 pullTarget = transform.position + transform.forward * 2.35f;
                            Vector3 pullDelta = pullTarget - targetPlayer.position;
                            pullDelta.y = 0f;
                            if (targetPlayer.TryGetComponent<CharacterController>(out var pcc) && pcc.enabled)
                                pcc.Move(pullDelta * 0.85f);
                            else
                                targetPlayer.position += pullDelta * 0.85f;

                            Vfx.HitSpark(targetPlayer.position + Vector3.up * 1.1f, SoulCyan, 20, 4.8f);
                            TryDealSphereHit(targetPlayer.position + Vector3.up * 1.0f, 2.2f, baseAttackDamage * 0.72f, 2f, false);
                            SpeakJudgeLine("「勾魂索已落，岂容你逃脱！」", 2.0f, force: false);

                            // 衔接一拍慢刀处决重劈，给玩家精准闪避/铜头弹反窗口！
                            state = WardenState.P2_DelayedChopWindup;
                            stateUntil = Time.time + 0.66f;
                            TriggerAttackTelegraph(perilous: true, durationSec: 0.62f);
                            FireAttackAnim(1);
                            break;
                        }
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.75f);
                    break;

                // ---- 新增二阶段：幽冥判地连刺（5道直线爆裂地刺）----
                case WardenState.P2_VerdictSpikesWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.7f);
                    if (Time.time >= stateUntil)
                    {
                        strikeDealt = false;
                        subComboStep = 0;
                        lungeDir = transform.forward;
                        state = WardenState.P2_VerdictSpikesCast;
                        stateUntil = Time.time + 0.75f;
                    }
                    break;

                case WardenState.P2_VerdictSpikesCast:
                    float elapsedSpikes = 0.75f - (stateUntil - Time.time);
                    int wantStep = Mathf.Clamp(Mathf.FloorToInt(elapsedSpikes / 0.13f) + 1, 0, 5);
                    while (subComboStep < wantStep)
                    {
                        subComboStep++;
                        Vector3 pt = transform.position + lungeDir * (subComboStep * 1.95f);
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_SoulBurst", 0.45f);
                        SpawnVerdictGroundSpike(pt);
                        Vfx.HitSpark(pt + Vector3.up * 0.6f, SoulCyan, 10, 3.8f);
                        TryDealSphereHit(pt + Vector3.up * 0.85f, 1.75f, baseAttackDamage * 0.92f, 8.5f, false);
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.78f);
                    break;

                // ---- 二阶段可打断危招：渊锁百鬼阵 ----
                case WardenState.P2_SoulLockCharge:
                    FaceTargetPlanar(targetPlayer.position, dt * 0.7f);
                    if (soulRingGo != null) soulRingGo.transform.Rotate(0f, 130f * dt, 0f, Space.Self);
                    if (Time.time >= stateUntil)
                    {
                        SetSoulRingActive(false);
                        strikeDealt = false;
                        state = WardenState.P2_SoulLockDetonate;
                        stateUntil = Time.time + 0.46f;
                    }
                    break;

                case WardenState.P2_SoulLockDetonate:
                    if (!strikeDealt)
                    {
                        strikeDealt = true;
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_SoulBurst", 0.92f);
                        PlayBossClip("Audio/Traversal/TRV_Cloud_SlamImpact", 0.78f);
                        Sfx.Ultimate();
                        SpawnBasaltCrackDecal(transform.position, 5.2f, SoulCyan);
                        UnderworldBossDestructibleProp.TryShatterInRadius(transform.position, 5.4f, 10.5f);
                        Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position);
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(transform.position + Vector3.up * 1.1f, Vector3.up, 2);
                        Vfx.HitSpark(transform.position + Vector3.up * 1.2f, SoulCyan, 26, 6.4f);
                        TryDealSphereHit(transform.position + Vector3.up * 1.0f, 5.6f, baseAttackDamage * 1.62f, 14.5f, true);
                        FireSpectralSoulBolts(3, SoulCyan, 13.8f);
                    }
                    if (Time.time >= stateUntil) EnterRecover(1.10f);
                    break;

                // ---- 三阶段觉醒 ----
                case WardenState.Phase3Awakening:
                    if (Time.time >= stateUntil)
                        EnterRecover(0.42f);
                    break;

                // ---- 新增三阶段：凌空绝命跃砸 ----
                case WardenState.P3_LeapSlamWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 2.2f);
                    if (Time.time >= stateUntil)
                    {
                        leapStartPos = transform.position;
                        Vector3 rawTgt = targetPlayer.position;
                        Vector3 off = rawTgt - arenaAnchor;
                        off.y = 0f;
                        if (off.magnitude > arenaClampRadius - 0.6f)
                            rawTgt = arenaAnchor + off.normalized * (arenaClampRadius - 0.6f);
                        leapTargetPos = new Vector3(rawTgt.x, leapStartPos.y, rawTgt.z);
                        leapElapsed = 0f;
                        strikeDealt = false;
                        state = WardenState.P3_LeapSlamAir;
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_SoulBurst", 0.78f);
                    }
                    break;

                case WardenState.P3_LeapSlamAir:
                    leapElapsed += dt;
                    float u = Mathf.Clamp01(leapElapsed / leapDuration);
                    Vector3 pos = Vector3.Lerp(leapStartPos, leapTargetPos, u);
                    pos.y = leapStartPos.y + Mathf.Sin(u * Mathf.PI) * 3.85f;
                    transform.position = pos;
                    FaceTargetPlanar(targetPlayer.position, dt * 1.2f);
                    if (u >= 1f)
                    {
                        state = WardenState.P3_LeapSlamImpact;
                        stateUntil = Time.time + 0.44f;
                    }
                    break;

                case WardenState.P3_LeapSlamImpact:
                    if (!strikeDealt)
                    {
                        strikeDealt = true;
                        PlayBossClip("Audio/Traversal/TRV_Cloud_SlamImpact", 0.95f);
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_SoulBurst", 0.85f);
                        Sfx.Ultimate();
                        SpawnBasaltCrackDecal(transform.position, 5.4f, SoulVermilion);
                        UnderworldBossDestructibleProp.TryShatterInRadius(transform.position, 5.2f, 12.0f);
                        Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position);
                        Vfx3AEffectsRuntime.SpawnStaffImpact3A(transform.position + Vector3.up * 0.9f, Vector3.up, 2);
                        Vfx.HitSpark(transform.position + Vector3.up * 1.1f, SoulVermilion, 30, 6.8f);
                        TryDealSphereHit(transform.position + Vector3.up * 1.0f, 5.0f, baseAttackDamage * 1.75f, 15.5f, true);
                    }
                    if (Time.time >= stateUntil) EnterRecover(0.95f);
                    break;

                // ---- 新增三阶段：三段快慢裁决连斩 ----
                case WardenState.P3_ThreeHitJudgement:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.8f);
                    if (Time.time >= stateUntil)
                    {
                        subComboStep++;
                        if (subComboStep == 1)
                        {
                            SafeMoveInArena(transform.forward * 1.45f, dt);
                            PlayBossClip("Audio/UnderworldBoss/UW_Boss_HeavySlash", 0.78f);
                            SpawnSlashArcVfx(1.45f, new Vector3(0f, 0f, 35f), SoulVermilion);
                            TryDealSphereHit(transform.position + transform.forward * 2.2f + Vector3.up * 1.05f, 3.6f, baseAttackDamage * 1.05f, 8.5f, false);
                            stateUntil = Time.time + 0.44f;
                            FireAttackAnim(2);
                        }
                        else if (subComboStep == 2)
                        {
                            SafeMoveInArena(transform.forward * 1.55f, dt);
                            PlayBossClip("Audio/UnderworldBoss/UW_Boss_HeavySlash", 0.82f);
                            SpawnSlashArcVfx(1.55f, new Vector3(0f, 0f, -35f), SoulCyan);
                            TryDealSphereHit(transform.position + transform.forward * 2.2f + Vector3.up * 1.05f, 3.9f, baseAttackDamage * 1.15f, 9.5f, false);
                            stateUntil = Time.time + 0.72f; // 刻意延迟抓翻滚！
                            TriggerAttackTelegraph(perilous: true, durationSec: 0.68f);
                            FireAttackAnim(1);
                        }
                        else
                        {
                            Vector3 gp = transform.position + transform.forward * 2.75f;
                            PlayBossClip("Audio/Traversal/TRV_Cloud_SlamImpact", 0.85f);
                            Sfx.HeavyHit();
                            SpawnSlashArcVfx(1.65f, new Vector3(0f, 0f, 90f), SoulVermilion);
                            SpawnBasaltCrackDecal(gp, 4.2f, SoulVermilion);
                            UnderworldBossDestructibleProp.TryShatterInRadius(gp, 3.8f, 10.5f);
                            Vfx3AEffectsRuntime.SpawnCloudSlam3A(gp);
                            TryDealSphereHit(gp + Vector3.up * 0.95f, 4.0f, baseAttackDamage * 1.65f, 14.5f, true);
                            EnterRecover(0.92f);
                        }
                    }
                    break;

                // ---- 新增三阶段：三百六十度旋风收魂 ----
                case WardenState.P3_SpinningReaper:
                    transform.Rotate(0f, 540f * dt, 0f, Space.Self);
                    SafeMoveInArena(toP.normalized * (5.2f * dt), dt);
                    if (!strikeDealt && stateUntil - Time.time < 0.65f)
                    {
                        strikeDealt = true;
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_ChainDrag", 0.82f);
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_HeavySlash", 0.84f);
                        SpawnSlashArcVfx(1.80f, Vector3.zero, SoulCyan);
                        TryDealSphereHit(transform.position + Vector3.up * 1.05f, 4.6f, baseAttackDamage * 1.25f, 11f, false);
                    }
                    if (Time.time >= stateUntil)
                    {
                        PlayBossClip("Audio/UnderworldBoss/UW_Boss_HeavySlash", 0.88f);
                        SpawnSlashArcVfx(1.85f, new Vector3(10f, 0f, 0f), SoulVermilion);
                        TryDealSphereHit(transform.position + Vector3.up * 1.05f, 4.8f, baseAttackDamage * 1.38f, 12.5f, true);
                        EnterRecover(0.86f);
                    }
                    break;

                case WardenState.StaggeredKneel:
                    if (!IsStaggered && Time.time >= stateUntil)
                    {
                        transform.localScale = baseLocalScale;
                        VulnerableMultiplier = 1f;
                        EnterRecover(0.50f);
                    }
                    break;

                case WardenState.Recover:
                    transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 8f);
                    if (playerJustHealed && dist > 3.6f && stateUntil - Time.time < 0.35f)
                    {
                        TriggerGourdHealPunish(dist);
                        break;
                    }
                    if (Time.time >= stateUntil)
                    {
                        nextSkillAt = Time.time + (BossPhase >= 3 ? 0.62f : (BossPhase == 2 ? 0.80f : 1.10f));
                        state = WardenState.Approach;
                    }
                    break;
            }

            SetAnimMoveSpeed(targetMoveNorm, dt);
            UpdateFaceDriverFromState();
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            if (IsDead) return;

            if (pStaggerKneel && anim != null)
                anim.SetBool("StaggerKneelLoop", IsStaggered || state == WardenState.StaggeredKneel);

            if (IsEngaged)
                SyncUnderworldBossHudLabels();
        }

        void UpdateFaceDriverFromState()
        {
            if (facePhysics == null) return;
            bool roaring = state == WardenState.Phase2Roar || state == WardenState.Phase3Awakening || state == WardenState.P2_SoulLockDetonate;
            bool perilousWindup = state == WardenState.P1_OverheadWindup || state == WardenState.P2_DelayedChopWindup
                               || state == WardenState.P2_SoulLockCharge || state == WardenState.P3_LeapSlamWindup
                               || state == WardenState.P2_ChainPullWindup;
            float roarW = roaring ? 1.0f : (state == WardenState.P3_LeapSlamImpact ? 0.65f : 0f);
            float furyW = IsEngaged ? (BossPhase >= 3 ? 0.95f : (BossPhase == 2 ? 0.72f : 0.48f)) : 0.28f;
            float alertGlow = perilousWindup ? 2.1f : (roaring ? 2.6f : 0f);
            facePhysics.SetCombatFaceState(BossPhase, roarW, furyW, alertGlow);
        }

        bool DetectPlayerGourdHeal(float dist)
        {
            if (targetHealth == null) return false;
            float hp = targetHealth.Health;
            bool healed = lastObservedPlayerHp > 0f && (hp - lastObservedPlayerHp) >= 8f && Time.time >= nextHealPunishAt;
            lastObservedPlayerHp = hp;
            return healed && dist > 3.0f;
        }

        void TriggerGourdHealPunish(float dist)
        {
            nextHealPunishAt = Time.time + 7.5f;
            SpeakJudgeLine("「妄饮仙酿？生死簿上岂容偷生！」", 2.3f, force: true);
            if (dist > 7.5f)
            {
                state = WardenState.P1_LedgerBoltsWindup;
                stateUntil = Time.time + 0.36f;
                TriggerAttackTelegraph(perilous: false, durationSec: 0.34f);
                FireAttackAnim(6);
            }
            else
            {
                state = WardenState.P1_SoulLungeWindup;
                stateUntil = Time.time + 0.38f;
                TriggerAttackTelegraph(perilous: true, durationSec: 0.36f);
                FireAttackAnim(3);
            }
        }

        void StartBackstepSlash()
        {
            strikeDealt = false;
            state = WardenState.P1_BackstepSlash;
            stateUntil = Time.time + 0.48f;
            TriggerAttackTelegraph(perilous: false, durationSec: 0.30f);
            FireAttackAnim(4);
        }

        void EngageBoss()
        {
            IsEngaged = true;
            BossPhase = 1;
            state = WardenState.Approach;
            nextSkillAt = Time.time + 0.78f;

            Sfx.Ultimate();
            PlayBossClip("Audio/UI3A/UI_Boss_AlertGong", 0.60f);
            StartBossBgm();
            CombatEventBus.RaiseEnemyEngaged(monsterId, transform.position, true);

            EnsureHudRefs();
            if (cachedHud != null)
                cachedHud.ShowBossNameplate("幽冥镇关使 · 崔珏", "鬼门锁魂判官 · 一阶段「阴司执戟」", phaseCrack: false);

            SpeakJudgeLine("「何方妖猴，敢擅闯鬼门关？亮出名姓，本官好替你勾销阳寿！」", 3.2f, force: true);
            OnBossEngaged?.Invoke(this);
        }

        void BeginPhase2Roar()
        {
            phase2Triggered = true;
            SetSoulRingActive(false);
            NotifyBossPhaseTransition(2);
            state = WardenState.Phase2Roar;
            stateUntil = Time.time + 1.40f;

            if (pPhase2Roar && anim != null) anim.SetTrigger("Phase2Roar");
            PlayBossClip("Audio/Stingers/Stinger_BossPhase2", 0.78f);
            PlayBossClip("Audio/UnderworldBoss/UW_Boss_ChainDrag", 0.85f);
            PlayBossClip("Audio/UnderworldBoss/UW_Boss_SoulBurst", 0.80f);
            if (bossBgmSource != null) { targetBgmVol = 0.56f; bossBgmSource.pitch = 1.03f; }
            Sfx.Ultimate();

            if (bossAuraLight != null)
            {
                bossAuraLight.color = SoulCyan;
                bossAuraLight.intensity = 15.5f;
                bossAuraLight.range = 11.5f;
            }

            SpawnBasaltCrackDecal(transform.position, 4.6f, SoulCyan);
            UnderworldBossDestructibleProp.TryShatterInRadius(transform.position, 5.2f, 9.5f);
            Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position);
            Vfx.HitSpark(transform.position + Vector3.up * 1.6f, SoulCyan, 24, 5.8f);
            ApplyPhasePushback(6.8f, 3.3f);

            EnsureHudRefs();
            if (cachedHud != null)
                cachedHud.ShowBossNameplate("幽冥镇关使 · 崔珏", "二阶段 · 勾魂玄索判幽冥", phaseCrack: true);
            SpeakJudgeLine("「既闯鬼门，便留名籍！勾魂玄索——起！」", 3.0f, force: true);
        }

        void BeginPhase3Awakening()
        {
            phase3Triggered = true;
            SetSoulRingActive(false);
            NotifyBossPhaseTransition(3);
            state = WardenState.Phase3Awakening;
            stateUntil = Time.time + 1.48f;

            if (pPhase3Awaken && anim != null) anim.SetTrigger("Phase3Awaken");
            else if (pPhase2Roar && anim != null) anim.SetTrigger("Phase2Roar");

            PlayBossClip("Audio/Stingers/Stinger_BossPhase2", 0.88f);
            PlayBossClip("Audio/UnderworldBoss/UW_Boss_SoulBurst", 0.92f);
            if (bossBgmSource != null) { targetBgmVol = 0.64f; bossBgmSource.pitch = 1.07f; }
            Sfx.Ultimate();

            if (bossAuraLight != null)
            {
                bossAuraLight.color = SoulVermilion;
                bossAuraLight.intensity = 18.5f;
                bossAuraLight.range = 13.0f;
            }

            SpawnBasaltCrackDecal(transform.position, 5.6f, SoulVermilion);
            UnderworldBossDestructibleProp.TryShatterInRadius(transform.position, 6.2f, 12.0f);
            Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position);
            Vfx.HitSpark(transform.position + Vector3.up * 1.8f, SoulVermilion, 30, 6.6f);
            ApplyPhasePushback(7.5f, 3.8f);

            EnsureHudRefs();
            if (cachedHud != null)
                cachedHud.ShowBossNameplate("鬼门判官 · 崔珏", "三阶段 · 生死定籍绝命裁", phaseCrack: true);
            SpeakJudgeLine("「阳寿已尽，朱笔落定！六道判令——诛此逆猴！」", 3.2f, force: true);
        }

        void ChooseNextAttack(float dist)
        {
            patternCursor++;
            if (BossPhase == 1)
            {
                if (dist > 6.4f)
                {
                    if (patternCursor % 2 == 0)
                    {
                        state = WardenState.P1_LedgerBoltsWindup;
                        stateUntil = Time.time + 0.52f;
                        TriggerAttackTelegraph(perilous: false, durationSec: 0.48f);
                        FireAttackAnim(6);
                        if (facePhysics != null) facePhysics.TriggerLedgerPulse(0.8f);
                    }
                    else
                    {
                        state = WardenState.P1_SoulLungeWindup;
                        stateUntil = Time.time + 0.50f;
                        TriggerAttackTelegraph(perilous: false, durationSec: 0.48f);
                        FireAttackAnim(3);
                    }
                    return;
                }
                int pick = patternCursor % 4;
                if (pick == 0)
                {
                    state = WardenState.P1_OverheadWindup;
                    stateUntil = Time.time + 0.60f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.56f);
                    FireAttackAnim(1);
                }
                else if (pick == 1)
                {
                    state = WardenState.P1_ChainSweepWindup;
                    stateUntil = Time.time + 0.46f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.44f);
                    FireAttackAnim(2);
                }
                else if (pick == 2)
                {
                    state = WardenState.P1_SoulLungeWindup;
                    stateUntil = Time.time + 0.52f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.48f);
                    FireAttackAnim(3);
                }
                else
                {
                    state = WardenState.P1_LedgerBoltsWindup;
                    stateUntil = Time.time + 0.54f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.50f);
                    FireAttackAnim(6);
                }
            }
            else if (BossPhase == 2)
            {
                if (dist > 5.4f && patternCursor % 2 == 0)
                {
                    state = WardenState.P2_ChainPullWindup;
                    stateUntil = Time.time + 0.56f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.52f);
                    FireAttackAnim(7);
                    return;
                }
                int pick = patternCursor % 4;
                if (pick == 0)
                {
                    state = WardenState.P2_SoulLockCharge;
                    stateUntil = Time.time + soulLockChargeDuration;
                    chargeCounterAccum = 0f;
                    SetSoulRingActive(true);
                    TriggerAttackTelegraph(perilous: true, durationSec: soulLockChargeDuration);
                    if (pCastVortex && anim != null) anim.SetTrigger("CastVortex");
                    SpeakJudgeLine("「渊锁百鬼阵起！重击可破其法阵！」", 2.3f, force: true);
                }
                else if (pick == 1)
                {
                    state = WardenState.P2_FastSweepWindup;
                    stateUntil = Time.time + 0.40f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.38f);
                    FireAttackAnim(2);
                }
                else if (pick == 2)
                {
                    state = WardenState.P2_VerdictSpikesWindup;
                    stateUntil = Time.time + 0.54f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.50f);
                    FireAttackAnim(6);
                    if (facePhysics != null) facePhysics.TriggerLedgerPulse(1f);
                }
                else
                {
                    state = WardenState.P2_ChainPullWindup;
                    stateUntil = Time.time + 0.56f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.52f);
                    FireAttackAnim(7);
                }
            }
            else // Phase 3 (<30% HP · 生死定籍)
            {
                if (dist > 5.8f)
                {
                    state = WardenState.P3_LeapSlamWindup;
                    stateUntil = Time.time + 0.52f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.50f);
                    FireAttackAnim(8);
                    SpeakJudgeLine("「天罗地网，看你往何处逃！」", 2.0f, force: false);
                    return;
                }
                int pick = patternCursor % 5;
                if (pick == 0)
                {
                    subComboStep = 0;
                    state = WardenState.P3_ThreeHitJudgement;
                    stateUntil = Time.time + 0.44f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.40f);
                    FireAttackAnim(5);
                }
                else if (pick == 1)
                {
                    strikeDealt = false;
                    state = WardenState.P3_SpinningReaper;
                    stateUntil = Time.time + 0.96f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.48f);
                    FireAttackAnim(9);
                }
                else if (pick == 2)
                {
                    state = WardenState.P3_LeapSlamWindup;
                    stateUntil = Time.time + 0.50f;
                    TriggerAttackTelegraph(perilous: true, durationSec: 0.48f);
                    FireAttackAnim(8);
                }
                else if (pick == 3)
                {
                    state = WardenState.P2_SoulLockCharge;
                    stateUntil = Time.time + soulLockChargeDuration * 0.92f;
                    chargeCounterAccum = 0f;
                    SetSoulRingActive(true);
                    TriggerAttackTelegraph(perilous: true, durationSec: soulLockChargeDuration * 0.92f);
                    if (pCastVortex && anim != null) anim.SetTrigger("CastVortex");
                    SpeakJudgeLine("「生死簿开，百鬼锁魂——破阵只在瞬息！」", 2.2f, force: true);
                }
                else
                {
                    state = WardenState.P2_VerdictSpikesWindup;
                    stateUntil = Time.time + 0.48f;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.45f);
                    FireAttackAnim(6);
                }
            }
        }

        void FireSpectralSoulBolts(int count, Color col, float speed)
        {
            Vector3 dir = targetPlayer != null ? (targetPlayer.position - transform.position) : transform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            dir.Normalize();

            Vector3 origin = transform.position + Vector3.up * 1.65f + dir * 1.15f - transform.right * 0.45f;
            int half = count / 2;
            for (int i = -half; i <= half; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 16f, 0f) * dir;
                EnemyProjectile.Spawn(origin, d, gameObject, speed, baseAttackDamage * 0.85f, col, 0.36f, null);
            }
        }

        void SpawnChainLashBeam(Vector3 targetWorld)
        {
            var beam = new GameObject("UW_ChainPullBeam");
            var lr = beam.AddComponent<LineRenderer>();
            lr.positionCount = 8;
            lr.startWidth = 0.14f;
            lr.endWidth = 0.08f;
            Vector3 start = transform.position + Vector3.up * 1.65f - transform.right * 0.55f + transform.forward * 0.6f;
            for (int i = 0; i < 8; i++)
            {
                float t = i / 7f;
                Vector3 p = Vector3.Lerp(start, targetWorld, t);
                p.y += Mathf.Sin(t * Mathf.PI) * 0.25f;
                lr.SetPosition(i, p);
            }
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh);
            mat.SetColor("_BaseColor", new Color(0.45f, 0.96f, 1.0f, 0.95f));
            lr.sharedMaterial = mat;
            Destroy(mat, 0.45f);
            Destroy(beam, 0.42f);
        }

        void SpawnVerdictGroundSpike(Vector3 pos)
        {
            var spike = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spike.name = "UW_VerdictSpike";
            Destroy(spike.GetComponent<Collider>());
            spike.transform.position = pos + Vector3.up * 0.85f;
            spike.transform.rotation = Quaternion.Euler(UnityEngine.Random.Range(-14f, 14f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-14f, 14f));
            spike.transform.localScale = new Vector3(0.36f, 1.85f, 0.36f);
            var mr = spike.GetComponent<MeshRenderer>();
            var sh = Shader.Find("Zaomeng/NineHeaven/BossEnergy3A_URP") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var m = new Material(sh);
            m.SetColor("_BaseColor", new Color(0.20f, 0.86f, 0.88f, 0.95f));
            if (m.HasProperty("_CoreColor")) m.SetColor("_CoreColor", new Color(0.35f, 1.2f, 1.15f, 1f));
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(m, 0.95f);
            Destroy(spike, 0.90f);
        }

        void SpawnBasaltCrackDecal(Vector3 worldPos, float diameter, Color emberTint)
        {
            if (sharedCrackMat == null)
            {
                var sh = Shader.Find("Zaomeng/NineHeaven/GroundCrackAAA");
                if (sh != null)
                {
                    sharedCrackMat = new Material(sh);
                    var cTex = Resources.Load<Texture2D>("NineHeavenV4/VFX3A/VFX3A_BasaltCrag_albedo");
                    var nTex = Resources.Load<Texture2D>("NineHeavenV4/VFX3A/VFX3A_BasaltCrag_normal");
                    if (cTex != null) sharedCrackMat.SetTexture("_CrackTex", cTex);
                    if (nTex != null) sharedCrackMat.SetTexture("_NormalTex", nTex);
                    sharedCrackMat.SetFloat("_EmberStrength", 0.72f);
                    sharedCrackMat.SetFloat("_Alpha", 0.92f);
                    runtimeOwned.Add(sharedCrackMat);
                }
            }
            if (sharedCrackMat == null) return;

            // Ground-snap via raycast
            Vector3 snap = worldPos;
            if (Physics.Raycast(worldPos + Vector3.up * 1.5f, Vector3.down, out RaycastHit hit, 4.0f, ~0, QueryTriggerInteraction.Ignore))
                snap = hit.point + Vector3.up * 0.03f;
            else
                snap.y += 0.03f;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "UW_BossBasaltCrackDecal";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.position = snap;
            quad.transform.rotation = Quaternion.Euler(90f, UnityEngine.Random.Range(0f, 360f), 0f);
            quad.transform.localScale = new Vector3(diameter, diameter, 1f);
            var mr = quad.GetComponent<MeshRenderer>();
            var instMat = new Material(sharedCrackMat);
            instMat.SetColor("_EmberColor", emberTint);
            mr.sharedMaterial = instMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            activeCrackDecals.Enqueue(quad);
            while (activeCrackDecals.Count > 8)
            {
                var old = activeCrackDecals.Dequeue();
                if (old != null) Destroy(old);
            }
            Destroy(instMat, 24.5f);
            Destroy(quad, 24.0f);
        }

        void SpawnSlashArcVfx(float scale, Vector3 localEuler, Color glintColor)
        {
            if (sharedSlashMat == null)
            {
                var sh = Shader.Find("Zaomeng/NineHeaven/SlashAAA");
                if (sh != null)
                {
                    sharedSlashMat = new Material(sh);
                    var fTex = Resources.Load<Texture2D>("NineHeavenV4/VFX3A/VFX3A_FireArcSlash_1K");
                    if (fTex != null) sharedSlashMat.SetTexture("_FlowTex", fTex);
                    sharedSlashMat.SetFloat("_Mode", 1f);
                    sharedSlashMat.SetFloat("_Intensity", 1.35f);
                    sharedSlashMat.SetFloat("_AlphaGain", 0.62f);
                    runtimeOwned.Add(sharedSlashMat);
                }
            }
            if (sharedSlashMat == null) return;

            var arc = GameObject.CreatePrimitive(PrimitiveType.Quad);
            arc.name = "UW_BossHalberdSlashArc";
            Destroy(arc.GetComponent<Collider>());
            arc.transform.position = transform.position + transform.forward * 1.9f + Vector3.up * 1.35f;
            arc.transform.rotation = transform.rotation * Quaternion.Euler(90f + localEuler.x, localEuler.y, localEuler.z);
            arc.transform.localScale = new Vector3(4.2f * scale, 2.4f * scale, 1f);
            var mr = arc.GetComponent<MeshRenderer>();
            var m = new Material(sharedSlashMat);
            m.SetColor("_GlintColor", glintColor);
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Destroy(m, 0.30f);
            Destroy(arc, 0.26f);
        }

        void TickHeavyArmorFootstep(float dt, float interval)
        {
            footstepTimer -= dt;
            if (footstepTimer <= 0f)
            {
                footstepTimer = interval;
                if (bossFoleyAudio != null)
                {
                    var chain = Resources.Load<AudioClip>("Audio/UnderworldBoss/UW_Boss_ChainDrag");
                    if (chain != null)
                    {
                        bossFoleyAudio.pitch = UnityEngine.Random.Range(0.76f, 0.92f);
                        bossFoleyAudio.PlayOneShot(chain, 0.16f);
                    }
                }
            }
        }

        void SpeakJudgeLine(string line, float duration, bool force)
        {
            if (!force && Time.time < nextDialogueAt) return;
            nextDialogueAt = Time.time + Mathf.Max(duration + 3.5f, 6.5f);
            Toast.Show("【鬼门判官 · 崔珏】" + line, duration);
        }

        void ApplyPhasePushback(float radius, float maxPush)
        {
            if (targetPlayer == null) return;
            Vector3 diff = targetPlayer.position - transform.position;
            diff.y = 0f;
            float d = diff.magnitude;
            if (d > radius) return;
            Vector3 pushDir = d > 0.05f ? diff / d : transform.forward;
            float pushDist = Mathf.Lerp(maxPush, 1.4f, d / radius);
            if (targetPlayer.TryGetComponent<CharacterController>(out var pcc) && pcc.enabled)
                pcc.Move(pushDir * pushDist);
            else
                targetPlayer.position += pushDir * pushDist;
        }

        void SafeMoveInArena(Vector3 planarDelta, float dt)
        {
            Vector3 cur = transform.position;
            Vector3 target = cur + planarDelta;

            Vector3 off = target - arenaAnchor;
            off.y = 0f;
            if (off.magnitude > arenaClampRadius)
            {
                Vector3 clamped = arenaAnchor + off.normalized * arenaClampRadius;
                planarDelta = new Vector3(clamped.x - cur.x, 0f, clamped.z - cur.z);
            }

            Vector3 probe = cur + planarDelta + Vector3.up * 1.2f;
            if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 3.6f, ~0, QueryTriggerInteraction.Ignore)
                && hit.normal.y >= 0.45f)
            {
                MovePlanar(planarDelta);
                if (cc != null && cc.enabled)
                    cc.Move(Vector3.down * (9.8f * dt));
            }
        }

        void EnterRecover(float duration)
        {
            state = WardenState.Recover;
            stateUntil = Time.time + duration;
            MarkPunishWindow(duration);
        }

        void FireAttackAnim(int id)
        {
            if (anim == null) return;
            if (pAttackId) anim.SetInteger("AttackId", id);
            if (pAttackTrigger) anim.SetTrigger("AttackTrigger");
        }

        void SetAnimMoveSpeed(float targetNorm, float dt)
        {
            if (!pMoveSpeed || anim == null) return;
            lastMoveSpeedNorm = Mathf.MoveTowards(lastMoveSpeedNorm, targetNorm, dt * 5.5f);
            anim.SetFloat("MoveSpeed", lastMoveSpeedNorm);
        }

        void SetSoulRingActive(bool active)
        {
            if (!active)
            {
                if (soulRingGo != null) soulRingGo.SetActive(false);
                return;
            }

            if (soulRingGo == null)
            {
                soulRingGo = new GameObject("UW_Boss_SoulLockRing");
                soulRingGo.transform.SetParent(transform, false);
                soulRingGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);

                var lr = soulRingGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = true;
                const int segs = 48;
                lr.positionCount = segs;
                lr.startWidth = 0.24f;
                lr.endWidth = 0.24f;
                for (int i = 0; i < segs; i++)
                {
                    float a = (i / (float)segs) * Mathf.PI * 2f;
                    lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 5.2f, 0f, Mathf.Sin(a) * 5.2f));
                }
                var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                var mat = new Material(sh);
                mat.SetColor("_BaseColor", new Color(0.28f, 0.94f, 0.98f, 0.92f));
                mat.SetColor("_Color", new Color(0.28f, 0.94f, 0.98f, 0.92f));
                lr.sharedMaterial = mat;
                runtimeOwned.Add(mat);

                var ps = soulRingGo.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.80f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(-4.6f, -2.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.52f);
                main.startColor = new ParticleSystem.MinMaxGradient(SoulCyan, new Color(0.95f, 0.42f, 0.24f, 0.85f));
                main.maxParticles = 64;
                var emit = ps.emission;
                emit.rateOverTime = 46f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 4.6f;
                var pr = soulRingGo.GetComponent<ParticleSystemRenderer>();
                var dotTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                var px = new Color[32 * 32];
                for (int y = 0; y < 32; y++)
                    for (int x = 0; x < 32; x++)
                    {
                        float u = (x / 31f) * 2f - 1f, v = (y / 31f) * 2f - 1f;
                        float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v)), 2.2f);
                        px[y * 32 + x] = new Color(1f, 1f, 1f, a);
                    }
                dotTex.SetPixels(px); dotTex.Apply();
                runtimeOwned.Add(dotTex);

                var pSh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? sh;
                var pMat = new Material(pSh);
                pMat.SetTexture("_BaseMap", dotTex);
                pMat.SetColor("_BaseColor", Color.white);
                pMat.SetFloat("_Surface", 1f);
                pMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                pMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                pMat.SetInt("_ZWrite", 0);
                pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                pMat.renderQueue = 3070;
                pr.sharedMaterial = pMat;
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                runtimeOwned.Add(pMat);
                ps.Play();
            }

            soulRingGo.SetActive(true);
        }

        void EnsureHudRefs()
        {
            if (hudRefsSearched) return;
            hudRefsSearched = true;
            cachedHud = FindObjectOfType<CombatHUD>();
            if (cachedHud == null) return;
            const BindingFlags bf = BindingFlags.Instance | BindingFlags.NonPublic;
            cachedHudSealGlyph = typeof(CombatHUD).GetField("bossSealGlyph", bf)?.GetValue(cachedHud) as Text;
            cachedHudSubText = typeof(CombatHUD).GetField("bossSubText", bf)?.GetValue(cachedHud) as Text;
        }

        void SyncUnderworldBossHudLabels()
        {
            EnsureHudRefs();
            if (cachedHudSealGlyph != null && cachedHudSealGlyph.text != "判")
                cachedHudSealGlyph.text = "判";

            if (cachedHudSubText != null)
            {
                string desired = IsStaggered
                    ? "「 架势崩碎 · 近身按 G 处决破甲！ 」"
                    : (BossPhase >= 3 ? "「 三阶段 · 生死定籍绝命裁 」"
                       : (BossPhase == 2 ? "「 二阶段 · 勾魂玄索判幽冥 」" : "「 一阶段 · 阴司执戟镇鬼门 」"));
                if (cachedHudSubText.text != desired)
                    cachedHudSubText.text = desired;
            }
        }

        void StartBossBgm()
        {
            if (!bossBgmSource) return;
            // 优先使用地府判官专属 Boss 交响乐！
            var bgm = Resources.Load<AudioClip>("Audio/AdaptiveOST/OST_UnderworldBoss_Combat")
                   ?? Resources.Load<AudioClip>("Audio/OST_STier/OST_08_Boss_UnderworldJudge")
                   ?? Resources.Load<AudioClip>("Audio/AdaptiveOST/OST_06_Boss_Julingshen_Epic_Combat_Stem");
            if (bgm != null)
            {
                bossBgmSource.clip = bgm;
                bossBgmSource.volume = 0f;
                bossBgmSource.pitch = 1.0f;
                bossBgmSource.Play();
                targetBgmVol = 0.48f;
            }
        }

        void UpdateBossBgmAndShaderFX(float dt)
        {
            if (bossBgmSource != null && bossBgmSource.isPlaying)
            {
                float desired = (IsDead || MainMenu.IsOpen) ? 0f : targetBgmVol;
                bossBgmSource.volume = Mathf.MoveTowards(bossBgmSource.volume, desired, dt * (IsDead ? 0.9f : 0.45f));
                if (IsDead && bossBgmSource.volume <= 0.005f) bossBgmSource.Stop();
            }

            if (bossRenderers == null || charAaaMpb == null) return;

            float hpPct = Health != null ? Health.HealthPercent : 1f;
            float dmgWear = Mathf.Clamp01((0.70f - hpPct) / 0.65f) * 0.85f;
            float dissolve = 0f;
            if (deathDissolveElapsed >= 0f)
            {
                deathDissolveElapsed += dt;
                dissolve = Mathf.Clamp01((deathDissolveElapsed - 0.35f) / 1.75f);
            }

            if (dmgWear > 0.01f || dissolve > 0.001f)
            {
                for (int i = 0; i < bossRenderers.Length; i++)
                {
                    var r = bossRenderers[i];
                    if (r == null) continue;
                    string n = r.name.ToLowerInvariant();
                    if (n.Contains("eye") || n.Contains("ledger") || n.Contains("seal")) continue;
                    r.GetPropertyBlock(charAaaMpb);
                    charAaaMpb.SetFloat(PropBattleDamage, dmgWear);
                    charAaaMpb.SetFloat(PropDeathDissolve, dissolve);
                    r.SetPropertyBlock(charAaaMpb);
                }
            }
        }

        void PlayBossClip(string resPath, float vol)
        {
            if (!bossAudio) return;
            var clip = Resources.Load<AudioClip>(resPath);
            if (clip) bossAudio.PlayOneShot(clip, vol);
        }

        protected override void OnMythEnemyDied(DamageInfo info)
        {
            SetSoulRingActive(false);
            deathDissolveElapsed = 0f;
            targetBgmVol = 0f;
            if (pDie && anim != null) anim.SetTrigger("Die");
            if (bossAuraLight != null) bossAuraLight.enabled = false;
            if (facePhysics != null) facePhysics.SetCombatFaceState(1, 0f, 0.15f, 0f);

            PlayBossClip("Audio/Stingers/Stinger_BossVictory", 0.82f);
            PlayBossClip("Audio/UnderworldBoss/UW_Boss_GateOpen", 0.68f);
            Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position);
            Vfx.HitSpark(transform.position + Vector3.up * 1.4f, SoulCyan, 32, 6.4f);

            UnifiedSaveManager.SetWorldFlag("FLAG_UW_GATE_BOSS_DEFEATED", "1");
            UnifiedSaveManager.AutoSave();

            SpeakJudgeLine("「……好一根如意金箍棒。这生死簿，你终究是勾不尽的……去吧，南天门外见真章……」", 4.5f, force: true);
            OnBossDefeated?.Invoke(this);
        }
    }
}
