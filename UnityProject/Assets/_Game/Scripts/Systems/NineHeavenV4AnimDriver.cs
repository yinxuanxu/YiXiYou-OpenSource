using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.NpcMind;

namespace Zaomeng.Systems
{
    /// <summary>
    /// 实时 30fps Animator 阶段同步驱动器：
    /// - Windup/Strike/Recover 精准加速对齐 AI 伤害判定帧并自然播完收招余韵；
    /// - 接通 MonsterEcologyAgent 活体生态（石傀 Dormant -> Warning[WakeUp] -> Combat，巡逻怪结伴走动）；
    /// - 抵消旧胶囊 AI 拉伸挤压、锁定原地移动根位移、处理对话 UnscaledTime 拱手与死亡金墨消散退场。
    /// </summary>
    public sealed class NineHeavenV4AnimDriver : MonoBehaviour
    {
        Animator anim;
        Transform visualRoot;
        Transform hipsBone;
        Vector3 hipsRestLocalPos;
        Vector3 desiredVisualWorldScale = Vector3.one;
        string charId;
        bool isNpc;
        bool isFlying;
        MythEnemyBase enemyAi;
        MonsterEcologyAgent ecoAgent;
        NpcInteractable npcInt;
        NpcAutonomousAgent npcAgent;
        Damageable health;
        NineHeavenV4WeaponTrail weaponTrail;
        NineHeavenV4LivingIK livingIk;
        NineHeavenV4AudioAndAura audioAura;
        NineHeavenV4BossDrama bossDrama;
        NineHeavenV4FacialLife facialLife;
        float charHeightMeters = 1.9f;

        FieldInfo privateStateField;
        string currentClip = "";
        string prevAiState = "";
        float hitLockUntil;
        float turnAnimUntil;
        string activeTurnClip = "";
        float staggerEnteredAt;
        float nextStaggerPulseAt;
        Vector3 prevPos;
        Vector3 prevForward = Vector3.forward;
        int guardComboCounter;
        int julingshenRecoverCounter;
        bool deathPlayed;
        float deathStartedAt;
        float deathFloorY;
        bool deathSparkBurst;
        Vector3 deathBaseVisPos;
        List<Renderer> deathDissolveRenderers;
        List<Renderer> deathHideRenderers;
        List<Material> deathFadeMats;
        Color deathEdgeHdrColor = new Color(2.65f, 1.32f, 0.24f, 1f);
        static readonly int PropDeathDissolve = Shader.PropertyToID("_DeathDissolve");
        static readonly int PropDeathDissolveColor = Shader.PropertyToID("_DeathDissolveColor");

        // 异兽动作精细化程序化骨骼叠加缓存（土蝼大跨步/刨蹄、毕方白喙俯冲/地裂招炎、夔影跃空震地/招雷）
        readonly Dictionary<string, Transform> cachedBones = new Dictionary<string, Transform>(StringComparer.Ordinal);
        NineHeavenV4BonePoseKeeper poseKeeper;
        float beastAnimPhase;
        string activeBeastOverlay = "";

        // 方案 1 角色布料/毛发风摆 Shader 运行时速度惯性 + Phase 3 巨灵神实时战损通道推送（零 GC MaterialPropertyBlock）
        static readonly int PropCharMoveVel = Shader.PropertyToID("_CharMoveVel");
        static readonly int PropWindTimeOverride = Shader.PropertyToID("_WindTimeOverride");
        static readonly int PropBattleDamage = Shader.PropertyToID("_BattleDamage");
        SkinnedMeshRenderer[] clothWindRenderers;
        MaterialPropertyBlock clothMpb;
        Vector3 smoothedMoveVel;
        float currentBattleDamage;
        float combatReactLockUntil;
        string combatReactClip = "";

        public string CurrentClipName => currentClip;
        public float CurrentBattleDamage => currentBattleDamage;

        /// <summary>Phase 4 对外标准格斗配对触发接口：重击被悟空完美弹反后的大硬直（ParriedStagger）。</summary>
        public void TriggerParriedStagger(float lockDuration = 1.15f)
        {
            if (anim == null || (enemyAi != null && enemyAi.IsDead)) return;
            weaponTrail?.SetTrailActive(false);
            weaponTrail?.SetChargeGlow(0f);
            livingIk?.TriggerHitFlinch(new DamageInfo(0f, transform.position + transform.forward, Vector3.zero, null, heavy: true), false);
            facialLife?.TriggerHitGrimace(true);
            if (HasState("ParriedStagger"))
            {
                combatReactClip = "ParriedStagger";
                combatReactLockUntil = Time.time + Mathf.Clamp(lockDuration, 0.5f, 2.2f);
                PlayState("ParriedStagger", 0.06f, speed: 1.0f, forceRestart: true);
            }
            else if (HasState("AxeBreakStagger"))
            {
                combatReactClip = "AxeBreakStagger";
                combatReactLockUntil = Time.time + Mathf.Clamp(lockDuration, 0.5f, 1.8f);
                PlayState("AxeBreakStagger", 0.06f, speed: 0.9f, forceRestart: true);
            }
        }

        /// <summary>Phase 4 对外标准格斗配对触发接口：被悟空 [G] 处决时的跪地受创与震飞反馈（ExecutedVictim）。</summary>
        public void TriggerExecutedVictim(float lockDuration = 1.45f)
        {
            if (anim == null) return;
            weaponTrail?.SetTrailActive(false);
            weaponTrail?.SetChargeGlow(0f);
            facialLife?.TriggerHitGrimace(true);
            if (HasState("ExecutedVictim"))
            {
                combatReactClip = "ExecutedVictim";
                combatReactLockUntil = Time.time + Mathf.Clamp(lockDuration, 0.8f, 2.6f);
                PlayState("ExecutedVictim", 0.06f, speed: 1.0f, forceRestart: true);
            }
        }

        static readonly HashSet<string> InPlaceLocomotionClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Idle", "Walk", "Run", "PatrolWalk", "ShieldGuard", "StatueSleep_Idle",
            "IdleHover", "FlyLoop", "HopMove", "TalkGesture",
            "StaggerKneelLoop", "FormationAdvance", "TurnLeft90", "TurnRight90"
        };

        static readonly HashSet<string> AttackClips = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "HeavyAxeChop", "AxeSweep", "Phase2Charge", "LeapSlam", "Combo_ChopToSweep", "BackstepReposition",
            "IntroTaunt_AxePlant", "RetreatBackhand", "SpinAxe_DelayedChop", "ShoulderBarge_Uppercut",
            "GapCloser_LungeCleave", "AxeThrow_Boomerang", "EarthShatter_3Stomp", "IronGuard_DeflectCounter",
            "SkyFall_MeteorDive", "CommandGrab_TitanCrush", "Phase3_CelestialWrathAwaken", "PhantomAxes_Barrage_Finisher",
            "HeavySmash", "HalberdSlash", "HalberdThrust", "TwoHitSlash", "ShieldBash",
            "ChargeAttack", "WarningPaw", "DiveStingAttack",
            "FireWingWhirlwind", "BeakThrust", "FissureCast", "ThunderStomp", "LightningCast", "WakeUp"
        };

        public void Bind(
            Animator a, Transform visRoot, string cid, bool npc, bool flying,
            MythEnemyBase ai, MonsterEcologyAgent eco, NpcInteractable ni, NpcAutonomousAgent na,
            NineHeavenV4WeaponTrail trail = null, NineHeavenV4LivingIK ik = null, NineHeavenV4AudioAndAura aa = null,
            NineHeavenV4BossDrama drama = null, float heightMeters = 1.9f, NineHeavenV4FacialLife facial = null)
        {
            anim = a;
            visualRoot = visRoot;
            isFlying = flying;
            weaponTrail = trail;
            livingIk = ik;
            audioAura = aa;
            bossDrama = drama;
            facialLife = facial;
            charHeightMeters = Mathf.Max(heightMeters, 0.8f);
            if (visualRoot != null)
            {
                desiredVisualWorldScale = visualRoot.lossyScale;
                hipsBone = FindBone(visualRoot, "Hips") ?? FindBone(visualRoot, "Pelvis");
                if (hipsBone != null) hipsRestLocalPos = hipsBone.localPosition;
                var allSmrs = visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var bodyList = new List<SkinnedMeshRenderer>(allSmrs.Length);
                for (int i = 0; i < allSmrs.Length; i++)
                {
                    var smr = allSmrs[i];
                    if (smr == null) continue;
                    if (smr.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        smr.name.IndexOf("_Eyelid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        smr.name.IndexOf("_MouthCavity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        smr.name.IndexOf("_RoarFangs", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;
                    bodyList.Add(smr);
                }
                clothWindRenderers = bodyList.ToArray();
                clothMpb = new MaterialPropertyBlock();
            }
            charId = cid;
            isNpc = npc;
            enemyAi = ai;
            ecoAgent = eco;
            npcInt = ni;
            npcAgent = na;
            prevPos = transform.position;
            prevForward = transform.forward;

            if (ai != null)
            {
                health = ai.GetComponent<Damageable>();
                if (health != null)
                    health.Damaged += OnDamaged;
                privateStateField = ai.GetType().GetField("actionState", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            PlayState(GetDefaultIdleClip(), 0.05f, speed: 1f);
        }

        void OnDestroy()
        {
            if (health != null)
                health.Damaged -= OnDamaged;
        }

        void OnDamaged(DamageInfo info)
        {
            if (enemyAi != null && enemyAi.IsDead) return;
            bool shieldBlocked = charId == "03_CelestialGuard" && (currentClip == "ShieldGuard" || currentClip == "FormationAdvance");
            // 无论是否霸体，每次受击都立刻触发 3A 级方向性躯干/头弹簧抖动 + 面部痛苦皱眉 + 0.09s 白金闪光！
            livingIk?.TriggerHitFlinch(info, shieldBlocked);
            facialLife?.TriggerHitGrimace(info.heavy);
            if (shieldBlocked)
            {
                Vector3 sparkPos = transform.position + Vector3.up * 1.25f + transform.forward * 0.45f;
                Vfx.HitSpark(sparkPos, InkGoldUI.GoldBright, 14, 4.2f);
                audioAura?.PlayShieldClang(sparkPos);
                // 天兵完美盾格后顺势触发 3A 举盾猛撞反打（ShieldBash）！
                if (HasState("ShieldBash"))
                {
                    hitLockUntil = Time.time + 0.55f;
                    PlayState("ShieldBash", 0.06f, speed: 1.35f, forceRestart: true);
                }
                return;
            }
            // 仅在非霸体大招或受重击时播放完整全身方向性受击硬直（HitLeft / HitRight），避免打断 Boss 出招观赏性
            if (enemyAi != null && (enemyAi.IsBoss || enemyAi.IsMiniBoss) && !info.heavy && !enemyAi.IsStaggered)
                return;
            string hitClip = "Hit";
            Vector3 toHit = info.hitPoint - transform.position;
            toHit.y = 0f;
            if (toHit.sqrMagnitude > 0.001f)
            {
                float rightDot = Vector3.Dot(transform.right, toHit.normalized);
                if (rightDot < -0.15f && HasState("HitLeft")) hitClip = "HitLeft";
                else if (rightDot > 0.15f && HasState("HitRight")) hitClip = "HitRight";
            }
            hitLockUntil = Time.time + 0.36f;
            PlayState(hitClip, 0.07f, speed: 1.15f, forceRestart: true);
        }

        void LateUpdate()
        {
            if (anim == null) return;

            // 1. 抵消旧胶囊 AI 脚本在蓄力/硬直时对父物体 localScale 的拉伸挤压，保持写实 3D 铠甲刚性不变形
            if (visualRoot != null && visualRoot.parent != null)
            {
                Vector3 ps = visualRoot.parent.lossyScale;
                if (Mathf.Abs(ps.x) > 1e-4f && Mathf.Abs(ps.y) > 1e-4f && Mathf.Abs(ps.z) > 1e-4f)
                {
                    visualRoot.localScale = new Vector3(
                        desiredVisualWorldScale.x / ps.x,
                        desiredVisualWorldScale.y / ps.y,
                        desiredVisualWorldScale.z / ps.z);
                }
            }

            // 2. 地面怪防坠托底保险丝（放行巨灵神跃砸/天坠、毕方俯冲啄刺与夔影独足跃空状态）
            bool isBossAirborne = (enemyAi is JulingshenBossAI jb && (
                jb.CurrentState == JulingshenBossAI.BossState.P1_LeapSlamRise ||
                jb.CurrentState == JulingshenBossAI.BossState.P1_LeapSlamDrop ||
                jb.CurrentState == JulingshenBossAI.BossState.P3_SkyFallRise ||
                jb.CurrentState == JulingshenBossAI.BossState.P3_SkyFallHover ||
                jb.CurrentState == JulingshenBossAI.BossState.P3_SkyFallPlunge))
                || (enemyAi is BifangEmberAI && prevAiState == "BeakThrust")
                || (enemyAi is KuiThunderAI && prevAiState == "StompLeap");
            if (!isNpc && !isFlying && enemyAi != null && !enemyAi.IsDead && !isBossAirborne)
            {
                if (NineHeavenV4VisualBridge.TrySampleGroundBelow(transform.position, transform, out float gy) && transform.position.y < gy - 0.35f)
                {
                    var cc = enemyAi.GetComponent<CharacterController>();
                    bool wasEn = cc != null && cc.enabled;
                    if (wasEn) cc.enabled = false;
                    Vector3 p = transform.position;
                    p.y = gy + 0.02f;
                    transform.position = p;
                    if (wasEn) cc.enabled = true;
                }
            }

            float dt = Mathf.Max(Time.deltaTime, 0.001f);
            Vector3 d = transform.position - prevPos;
            prevPos = transform.position;
            Vector3 rawVel = Time.deltaTime > 0.0005f ? (d / Time.deltaTime) : Vector3.zero;
            smoothedMoveVel = Vector3.Lerp(smoothedMoveVel, Vector3.ClampMagnitude(rawVel, 12f), Mathf.Clamp01(Time.unscaledDeltaTime * 8f));
            PushClothWindShaderParams();
            d.y = 0f;
            float speed = d.magnitude / dt;

            // 3. NPC 活态驱动（含对话 UnscaledTime 流畅拱手礼）
            if (isNpc)
            {
                string activeNpcId = DialogueManager.Instance != null && DialogueManager.Instance.CurrentNpc != null
                    ? DialogueManager.Instance.CurrentNpc.id : "";
                bool talking = DialogueManager.IsOpen && npcInt != null &&
                    string.Equals(activeNpcId, npcInt.ResolvedNpcId, StringComparison.OrdinalIgnoreCase);
                var wantMode = talking ? AnimatorUpdateMode.UnscaledTime : AnimatorUpdateMode.Normal;
                if (anim.updateMode != wantMode) anim.updateMode = wantMode;
                if (talking)
                    PlayState("TalkGesture", 0.18f, speed: 1.0f);
                else if (speed > 0.25f || (npcAgent != null && npcAgent.CurrentState == NpcAutonomousAgent.BehaviorState.Stroll))
                    PlayState("Walk", 0.18f, speed: 1.0f);
                else
                    PlayState("Idle", 0.22f, speed: 1.0f);
                LockInPlaceRootIfNeeded();
                return;
            }

            // 4. 死亡动画 + 末尾 0.85s 金墨消散优雅退场
            if (enemyAi != null && enemyAi.IsDead)
            {
                weaponTrail?.SetTrailActive(false);
                weaponTrail?.SetChargeGlow(0f);
                weaponTrail?.SetBrokenAxeState(false);
                if (!deathPlayed)
                {
                    deathPlayed = true;
                    deathStartedAt = Time.time;
                    if (visualRoot != null) deathBaseVisPos = visualRoot.localPosition;
                    deathFloorY = NineHeavenV4VisualBridge.TrySampleGroundBelow(transform.position, transform, out float gy) ? gy : transform.position.y;
                    PlayState("Death", 0.10f, speed: 1.0f, forceRestart: true);
                }
                TickDeathDissolve();
                return;
            }

            if (Time.time < combatReactLockUntil && !string.IsNullOrEmpty(combatReactClip))
            {
                weaponTrail?.SetTrailActive(false);
                PlayState(combatReactClip, 0.08f, speed: 1.0f);
                LockInPlaceRootIfNeeded();
                return;
            }

            if (Time.time < hitLockUntil)
            {
                weaponTrail?.SetTrailActive(false);
                LockInPlaceRootIfNeeded();
                return;
            }

            // 5. 活体怪物生态（MonsterEcologyAgent）优先响应：休眠 -> 警戒苏醒(WakeUp!) -> 巡逻归巢
            if (ecoAgent != null && enemyAi != null && enemyAi.IsBehaviorPausedByEcology)
            {
                weaponTrail?.SetTrailActive(false);
                weaponTrail?.SetChargeGlow(0f);
                TickEcologyAnimation(speed);
                LockInPlaceRootIfNeeded();
                return;
            }

            // 6. 破防 / 撞壁硬直：巨灵神丝滑切入 3A 单膝跪地喘息处决窗口（StaggerKneelLoop），其余柔和呼吸绝不僵死！
            if (enemyAi != null && enemyAi.IsStaggered)
            {
                weaponTrail?.SetTrailActive(false);
                weaponTrail?.SetChargeGlow(0f);
                if (staggerEnteredAt <= 0f) staggerEnteredAt = Time.time;
                if (charId == "01_Julingshen")
                {
                    weaponTrail?.SetBrokenAxeState(true);
                    if (HasState("StaggerKneelLoop") && (Time.time - staggerEnteredAt) > 0.65f)
                    {
                        PlayState("StaggerKneelLoop", 0.22f, speed: 1.0f);
                        LockInPlaceRootIfNeeded();
                        return;
                    }
                }
                string stagClip = HasState("AxeBreakStagger") ? "AxeBreakStagger" : "Hit";
                bool pulse = Time.time >= nextStaggerPulseAt;
                if (pulse) nextStaggerPulseAt = Time.time + 1.05f;
                PlayState(stagClip, 0.16f, speed: 0.58f, forceRestart: pulse);
                LockInPlaceRootIfNeeded();
                return;
            }
            staggerEnteredAt = 0f;

            // 计算原地转向角速度（供 3 名人形主力触发真抬脚 TurnLeft90 / TurnRight90，彻底根治原地脚滑！）
            float yawRateDeg = Vector3.SignedAngle(prevForward, transform.forward, Vector3.up) / dt;
            prevForward = transform.forward;

            // 7. 战斗 AI 阶段精准同步（按 Windup/Strike/Recover 匹配命中帧速度与收招余韵！）
            TickCombatSyncedAnimation(speed, yawRateDeg);
            ApplyBeastMotionOverlay(dt);
            LockInPlaceRootIfNeeded();
        }

        Transform GetCachedBone(string boneName)
        {
            if (visualRoot == null || string.IsNullOrEmpty(boneName)) return null;
            if (cachedBones.TryGetValue(boneName, out var tr)) return tr;
            tr = FindBone(visualRoot, boneName);
            cachedBones[boneName] = tr;
            return tr;
        }

        void AddBoneRot(string boneName, float rx, float ry, float rz)
        {
            var b = GetCachedBone(boneName);
            if (b == null) return;
            if (Application.isPlaying)
            {
                if (poseKeeper == null && visualRoot != null)
                    poseKeeper = NineHeavenV4BonePoseKeeper.GetOrAdd(visualRoot);
                if (poseKeeper == null || !poseKeeper.RecordBeforeModify(b))
                    return;
            }
            b.localRotation *= Quaternion.Euler(rx, ry, rz);
        }

        /// <summary>
        /// 在 Animator 求值后施加高精度骨骼叠加：
        /// - 05_Tulou：消除 Walk 小碎步滑冰（大跨步四足奔踏）+ WarningPaw 刨蹄低角蓄势；
        /// - 07_Bifang：独立 BeakThrust 猎隼收翼前刺 + FissureCast 展翼仰天招炎（彻底区别于 720° 旋风）；
        /// - 08_Kui：强化 HopMove 独足震空跃起弧线 + LightningCast 仰天擂鼓招雷。
        /// </summary>
        void ApplyBeastMotionOverlay(float dt)
        {
            if (string.IsNullOrEmpty(activeBeastOverlay)) return;
            beastAnimPhase += dt;

            if (activeBeastOverlay == "Tulou_Walk")
            {
                float w = beastAnimPhase * 7.8f;
                float s = Mathf.Sin(w);
                float c = Mathf.Cos(w);
                AddBoneRot("FrontUpper_L", s * 26f, 0f, 0f);
                AddBoneRot("FrontLower_L", -Mathf.Max(0f, s) * 28f, 0f, 0f);
                AddBoneRot("FrontUpper_R", -s * 26f, 0f, 0f);
                AddBoneRot("FrontLower_R", -Mathf.Max(0f, -s) * 28f, 0f, 0f);
                AddBoneRot("RearUpper_L", -s * 24f, 0f, 0f);
                AddBoneRot("RearLower_L", Mathf.Max(0f, s) * 24f, 0f, 0f);
                AddBoneRot("RearUpper_R", s * 24f, 0f, 0f);
                AddBoneRot("RearLower_R", Mathf.Max(0f, -s) * 24f, 0f, 0f);
                AddBoneRot("Spine", c * 6f, 0f, s * 5f);
                AddBoneRot("Head", -c * 5f, 0f, -s * 4f);
            }
            else if (activeBeastOverlay == "Tulou_WarningPaw")
            {
                float p = Mathf.Sin(beastAnimPhase * 9.5f);
                AddBoneRot("Neck", -22f, 0f, 0f);
                AddBoneRot("Head", -14f, 0f, 0f);
                AddBoneRot("FrontUpper_R", 24f + p * 26f, 0f, 0f);
                AddBoneRot("FrontLower_R", -32f - Mathf.Max(0f, p) * 24f, 0f, 0f);
            }
            else if (activeBeastOverlay == "Bifang_BeakThrust")
            {
                float k = Mathf.Clamp01(beastAnimPhase * 2.8f);
                AddBoneRot("Pelvis", Mathf.Lerp(-12f, 34f, k), 0f, 0f);
                AddBoneRot("Neck1", Mathf.Lerp(-20f, 26f, k), 0f, 0f);
                AddBoneRot("WingInner_L", -34f * k, 0f, -14f * k);
                AddBoneRot("WingInner_R", -34f * k, 0f, +14f * k);
            }
            else if (activeBeastOverlay == "Bifang_FissureCast")
            {
                float flap = Mathf.Sin(beastAnimPhase * 6.5f);
                AddBoneRot("Pelvis", -16f + flap * 6f, 0f, 0f);
                AddBoneRot("Neck1", -24f, 0f, 0f);
                AddBoneRot("WingInner_L", 0f, 0f, 32f + flap * 24f);
                AddBoneRot("WingInner_R", 0f, 0f, -32f - flap * 24f);
                AddBoneRot("WingMid_L", 0f, 0f, 52f + flap * 16f);
                AddBoneRot("WingMid_R", 0f, 0f, -52f - flap * 16f);
            }
            else if (activeBeastOverlay == "Kui_HopMove")
            {
                float cycle = Mathf.Repeat(beastAnimPhase * 1.15f, 1f);
                float hopArc = Mathf.Max(0f, Mathf.Sin(cycle * Mathf.PI));
                if (visualRoot != null)
                {
                    Vector3 lp = visualRoot.localPosition;
                    lp.y = Mathf.Max(lp.y, hopArc * 0.65f);
                    visualRoot.localPosition = lp;
                }
                AddBoneRot("Chest", -hopArc * 18f + (1f - hopArc) * 10f, 0f, 0f);
                AddBoneRot("PillarUpper", -hopArc * 22f + (1f - hopArc) * 16f, 0f, 0f);
                AddBoneRot("PillarLower", hopArc * 18f - (1f - hopArc) * 22f, 0f, 0f);
            }
            else if (activeBeastOverlay == "Kui_LightningCast")
            {
                float pulse = Mathf.Sin(beastAnimPhase * 12f);
                AddBoneRot("Chest", -28f, pulse * 7f, 0f);
                AddBoneRot("Head", -22f, 0f, pulse * 9f);
                AddBoneRot("PillarUpper", 16f, 0f, 0f);
                AddBoneRot("PillarLower", -22f, 0f, 0f);
            }
            else if (activeBeastOverlay == "Julingshen_PhoenixCombo")
            {
                // 二阶段凤凰连斩区分于一阶段横扫：强烈反手拧腰 + 阔胸上挑连击轮廓！
                float w = Mathf.Sin(beastAnimPhase * 10.5f);
                AddBoneRot("Spine2", -10f + w * 8f, -24f + w * 26f, w * 9f);
                AddBoneRot("Head", 6f, 14f - w * 14f, 0f);
            }
            else if (activeBeastOverlay == "Julingshen_GaleWave")
            {
                // 二阶段飓风斧波：大开大合后仰蓄势 + 怒劈风墙轮廓
                float k = Mathf.Clamp01(beastAnimPhase * 2.4f);
                AddBoneRot("Spine2", Mathf.Lerp(-18f, 16f, k), Mathf.Lerp(-16f, 22f, k), 0f);
            }
            else if (activeBeastOverlay == "Julingshen_LeapRise")
            {
                // 跃空震地起跳瞬间：仰胸蓄斧 + 屈膝蓄势
                AddBoneRot("Spine2", -16f, 0f, 0f);
                AddBoneRot("LeftUpLeg", -24f, 0f, 0f);
                AddBoneRot("LeftLeg", 38f, 0f, 0f);
                AddBoneRot("RightUpLeg", -18f, 0f, 0f);
                AddBoneRot("RightLeg", 30f, 0f, 0f);
            }
            else if (activeBeastOverlay == "Guard_ShieldBrace")
            {
                // 天兵举盾防御姿态强化：压低重心、左盾前顶成盾墙！
                AddBoneRot("Spine2", 8f, -14f, 0f);
                AddBoneRot("LeftArm", -14f, 18f, 0f);
            }
        }

        void TickEcologyAnimation(float speed)
        {
            switch (ecoAgent.CurrentEcoState)
            {
                case MonsterEcologyAgent.EcoState.Dormant:
                    PlayState(charId == "02_StoneConstruct" ? "StatueSleep_Idle" : GetDefaultIdleClip(), 0.20f, speed: 1.0f);
                    break;
                case MonsterEcologyAgent.EcoState.Warning:
                    if (charId == "02_StoneConstruct" && HasState("WakeUp"))
                        PlayState("WakeUp", 0.12f, speed: 1.0f, forceRestart: prevAiState != "Eco_Warning");
                    else if (charId == "05_Tulou" && HasState("WarningPaw"))
                        PlayState("WarningPaw", 0.12f, speed: 1.0f);
                    else if (charId == "01_Julingshen" && HasState("Phase2Charge"))
                        PlayState("Phase2Charge", 0.15f, speed: 0.9f);
                    else if (charId == "03_CelestialGuard" && HasState("ShieldGuard"))
                        PlayState("ShieldGuard", 0.15f, speed: 1.0f);
                    else
                        PlayState(GetDefaultIdleClip(), 0.15f, speed: 1.0f);
                    prevAiState = "Eco_Warning";
                    break;
                case MonsterEcologyAgent.EcoState.PatrolIdle:
                case MonsterEcologyAgent.EcoState.ReturningToLair:
                    prevAiState = "Eco_Patrol";
                    if (speed > 0.22f)
                        PlayState(GetLocomotionClip(speed), 0.18f, speed: 1.0f);
                    else
                        PlayState(GetDefaultIdleClip(), 0.22f, speed: 1.0f);
                    break;
                default:
                    prevAiState = "Eco_Other";
                    PlayState(GetDefaultIdleClip(), 0.20f, speed: 1.0f);
                    break;
            }
        }

        void TickCombatSyncedAnimation(float speed, float yawRateDeg)
        {
            activeBeastOverlay = "";
            // ---- 1. 巨灵神终局 Boss（三阶段 31 条全动作 1:1 映射，零 Idle 冻僵！） ----
            if (enemyAi is JulingshenBossAI jl)
            {
                string st = jl.CurrentState.ToString();
                bool changed = st != prevAiState;
                prevAiState = st;

                weaponTrail?.SetPhaseIgnition(jl.BossPhase);
                weaponTrail?.SetWeaponVisualHidden(jl.IsHoldingAxeHidden);

                switch (jl.CurrentState)
                {
                    case JulingshenBossAI.BossState.IntroTaunt:
                        weaponTrail?.SetBrokenAxeState(false);
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.45f);
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                        PlayState(HasState("IntroTaunt_AxePlant") ? "IntroTaunt_AxePlant" : "Phase2Charge", 0.10f, speed: 1.0f, forceRestart: changed);
                        return;
                    case JulingshenBossAI.BossState.P1_OverheadWindup:
                        weaponTrail?.SetBrokenAxeState(false);
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.75f);
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: false);
                        PlayState("HeavyAxeChop", 0.10f, speed: EvaluateKineticAttackSpeed(1.35f, isWindup: true), forceRestart: changed);
                        return;
                    case JulingshenBossAI.BossState.P1_OverheadStrike:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(0.35f);
                        if (changed)
                        {
                            audioAura?.PlaySlashWhoosh(heavy: true);
                            NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(transform.position + transform.forward * 2.8f, 3.2f, 0.85f, InkGoldUI.GoldBright);
                        }
                        PlayState("HeavyAxeChop", 0.06f, speed: EvaluateKineticAttackSpeed(2.35f, isWindup: false));
                        return;
                    case JulingshenBossAI.BossState.P1_WideSweepWindup:
                        weaponTrail?.SetBrokenAxeState(false);
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.70f);
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: false);
                        PlayState("AxeSweep", 0.10f, speed: EvaluateKineticAttackSpeed(1.45f, isWindup: true), forceRestart: changed);
                        return;
                    case JulingshenBossAI.BossState.P1_WideSweepStrike:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(0.40f);
                        if (changed) audioAura?.PlaySlashWhoosh(heavy: true);
                        PlayState("AxeSweep", 0.06f, speed: EvaluateKineticAttackSpeed(2.15f, isWindup: false));
                        return;
                    case JulingshenBossAI.BossState.P1_RetreatBackhandWindup:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.60f);
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: false);
                        PlayState(HasState("RetreatBackhand") ? "RetreatBackhand" : "BackstepReposition", 0.08f, speed: 1.15f, forceRestart: changed);
                        return;
                    case JulingshenBossAI.BossState.P1_RetreatBackhandStrike:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(0.55f);
                        if (changed) audioAura?.PlaySlashWhoosh(heavy: true);
                        PlayState(HasState("RetreatBackhand") ? "RetreatBackhand" : "AxeSweep", 0.05f, speed: 1.85f, forceRestart: changed && !HasState("RetreatBackhand"), normStart: 0.45f);
                        return;
                    case JulingshenBossAI.BossState.P1_ShoulderBargeWindup:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.65f);
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: false);
                        PlayState(HasState("ShoulderBarge_Uppercut") ? "ShoulderBarge_Uppercut" : "Run", 0.08f, speed: 1.10f, forceRestart: changed);
                        return;
                    case JulingshenBossAI.BossState.P1_ShoulderBargeStrike:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(0.70f);
                        if (changed) audioAura?.PlaySlashWhoosh(heavy: true);
                        PlayState(HasState("ShoulderBarge_Uppercut") ? "ShoulderBarge_Uppercut" : "Combo_ChopToSweep", 0.05f, speed: 1.45f, forceRestart: changed && !HasState("ShoulderBarge_Uppercut"), normStart: 0.34f);
                        return;
                    case JulingshenBossAI.BossState.P1_IronGuardStance:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.90f, new Color(1.0f, 0.78f, 0.25f));
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                        PlayState(HasState("IronGuard_DeflectCounter") ? "IronGuard_DeflectCounter" : "Phase2Charge", 0.08f, speed: 0.55f, forceRestart: changed, normStart: 0.04f);
                        return;
                    case JulingshenBossAI.BossState.P1_IronGuardRiposte:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(1.0f, new Color(1.0f, 0.85f, 0.32f));
                        if (changed) audioAura?.PlaySlashWhoosh(heavy: true);
                        PlayState(HasState("IronGuard_DeflectCounter") ? "IronGuard_DeflectCounter" : "AxeSweep", 0.04f, speed: 1.95f, forceRestart: changed, normStart: 0.48f);
                        return;
                    case JulingshenBossAI.BossState.P1_LeapSlamRise:
                        weaponTrail?.SetBrokenAxeState(false);
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.95f);
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                        if (HasState("LeapSlam"))
                            PlayState("LeapSlam", 0.08f, speed: 1.05f, forceRestart: changed, normStart: 0.02f);
                        else
                        {
                            activeBeastOverlay = "Julingshen_LeapRise";
                            PlayState("HeavyAxeChop", 0.08f, speed: 1.30f, forceRestart: changed, normStart: 0.06f);
                        }
                        return;
                    case JulingshenBossAI.BossState.P1_LeapSlamDrop:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(0.75f);
                        if (changed)
                        {
                            audioAura?.PlaySlashWhoosh(heavy: true);
                            bossDrama?.TriggerSkillFlash(new Color(1.0f, 0.85f, 0.45f), 1.2f, 0.14f);
                            NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(transform.position + transform.forward * 1.6f, 4.4f, 1.0f, InkGoldUI.GoldBright);
                        }
                        if (HasState("LeapSlam"))
                            PlayState("LeapSlam", 0.05f, speed: 1.55f, forceRestart: changed && currentClip != "LeapSlam", normStart: 0.48f);
                        else
                            PlayState("HeavyAxeChop", 0.05f, speed: EvaluateKineticAttackSpeed(2.60f, isWindup: false), forceRestart: changed && currentClip != "HeavyAxeChop", normStart: 0.32f);
                        return;
                    case JulingshenBossAI.BossState.Phase2Roar:
                    case JulingshenBossAI.BossState.P2_GatebreakerCharge:
                        weaponTrail?.SetBrokenAxeState(false);
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(1.0f, new Color(0.75f, 0.44f, 0.10f));
                        if (changed)
                        {
                            audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                            bossDrama?.TriggerSkillFlash(new Color(1.0f, 0.72f, 0.25f), 1.35f, 0.18f);
                        }
                        PlayState("Phase2Charge", 0.14f, speed: 0.85f, forceRestart: changed);
                        return;
                    case JulingshenBossAI.BossState.P2_GatebreakerRelease:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(0.90f);
                        if (changed)
                        {
                            audioAura?.PlaySlashWhoosh(heavy: true);
                            bossDrama?.TriggerSkillFlash(new Color(1.0f, 0.78f, 0.28f), 1.85f, 0.16f);
                            NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(transform.position + transform.forward * 3.0f, 4.8f, 1.0f, new Color(1.0f, 0.72f, 0.20f));
                        }
                        PlayState("HeavyAxeChop", 0.06f, speed: EvaluateKineticAttackSpeed(2.35f, isWindup: false), forceRestart: changed, normStart: 0.28f);
                        return;
                    case JulingshenBossAI.BossState.P2_SpinAxeWindup:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.75f);
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: false);
                        PlayState(HasState("SpinAxe_DelayedChop") ? "SpinAxe_DelayedChop" : "AxeSweep", 0.08f, speed: 1.10f, forceRestart: changed, normStart: 0.02f);
                        return;
                    case JulingshenBossAI.BossState.P2_SpinAxeSweep:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(0.80f);
                        if (changed) audioAura?.PlaySlashWhoosh(heavy: true);
                        PlayState(HasState("SpinAxe_DelayedChop") ? "SpinAxe_DelayedChop" : "AxeSweep", 0.05f, speed: 1.45f, forceRestart: false);
                        return;
                    case JulingshenBossAI.BossState.P2_SpinAxeDelayedWindup:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(1.0f, new Color(1.0f, 0.65f, 0.15f));
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                        PlayState(HasState("SpinAxe_DelayedChop") ? "SpinAxe_DelayedChop" : "HeavyAxeChop", 0.06f, speed: 0.45f, forceRestart: changed && !HasState("SpinAxe_DelayedChop"), normStart: HasState("SpinAxe_DelayedChop") ? 0.44f : 0.18f);
                        return;
                    case JulingshenBossAI.BossState.P2_SpinAxeDelayedChop:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(0.95f);
                        if (changed)
                        {
                            audioAura?.PlaySlashWhoosh(heavy: true);
                            NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(transform.position + transform.forward * 3.1f, 4.0f, 1.0f, InkGoldUI.GoldBright);
                        }
                        PlayState(HasState("SpinAxe_DelayedChop") ? "SpinAxe_DelayedChop" : "HeavyAxeChop", 0.04f, speed: 1.95f, forceRestart: changed && !HasState("SpinAxe_DelayedChop"), normStart: HasState("SpinAxe_DelayedChop") ? 0.68f : 0.34f);
                        return;
                    case JulingshenBossAI.BossState.P2_GapCloserWindup:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.85f);
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                        PlayState(HasState("GapCloser_LungeCleave") ? "GapCloser_LungeCleave" : "Run", 0.08f, speed: 1.15f, forceRestart: changed);
                        return;
                    case JulingshenBossAI.BossState.P2_GapCloserLunge:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(0.95f);
                        if (changed) audioAura?.PlaySlashWhoosh(heavy: true);
                        PlayState(HasState("GapCloser_LungeCleave") ? "GapCloser_LungeCleave" : "HeavyAxeChop", 0.05f, speed: 1.75f, forceRestart: changed && !HasState("GapCloser_LungeCleave"), normStart: 0.36f);
                        return;
                    case JulingshenBossAI.BossState.P2_AxeThrowWindup:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.95f);
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                        PlayState(HasState("AxeThrow_Boomerang") ? "AxeThrow_Boomerang" : "AxeSweep", 0.08f, speed: 1.10f, forceRestart: changed, normStart: 0.02f);
                        return;
                    case JulingshenBossAI.BossState.P2_AxeThrowFlight:
                        weaponTrail?.SetTrailActive(false);
                        PlayState(HasState("AxeThrow_Boomerang") ? "AxeThrow_Boomerang" : "Idle", 0.08f, speed: 0.85f, forceRestart: false);
                        return;
                    case JulingshenBossAI.BossState.P2_EarthShatterWindup:
                    case JulingshenBossAI.BossState.P2_EarthShatterStomp:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.90f);
                        if (changed && jl.CurrentState == JulingshenBossAI.BossState.P2_EarthShatterWindup)
                            audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                        PlayState(HasState("EarthShatter_3Stomp") ? "EarthShatter_3Stomp" : "Phase2Charge", 0.08f, speed: 1.05f, forceRestart: changed && jl.CurrentState == JulingshenBossAI.BossState.P2_EarthShatterWindup);
                        return;
                    case JulingshenBossAI.BossState.P2_PhoenixCombo:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(0.75f);
                        if (changed) { beastAnimPhase = 0f; audioAura?.PlaySlashWhoosh(heavy: true); }
                        if (HasState("Combo_ChopToSweep"))
                            PlayState("Combo_ChopToSweep", 0.08f, speed: 1.25f, forceRestart: changed);
                        else
                        {
                            activeBeastOverlay = "Julingshen_PhoenixCombo";
                            PlayState("AxeSweep", 0.10f, speed: EvaluateKineticAttackSpeed(1.75f, isWindup: false), forceRestart: changed);
                        }
                        return;
                    case JulingshenBossAI.BossState.P2_GaleWaveCast:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(0.85f);
                        if (changed) { beastAnimPhase = 0f; audioAura?.PlaySlashWhoosh(heavy: true); }
                        activeBeastOverlay = "Julingshen_GaleWave";
                        PlayState("AxeSweep", 0.10f, speed: EvaluateKineticAttackSpeed(1.75f, isWindup: false), forceRestart: changed);
                        return;
                    case JulingshenBossAI.BossState.Phase3Awaken:
                        weaponTrail?.SetBrokenAxeState(false);
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(1.0f, new Color(1.0f, 0.74f, 0.22f));
                        if (changed)
                        {
                            audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                            bossDrama?.TriggerSkillFlash(new Color(1.0f, 0.72f, 0.22f), 2.1f, 0.22f);
                        }
                        PlayState(HasState("Phase3_CelestialWrathAwaken") ? "Phase3_CelestialWrathAwaken" : "Phase2Charge", 0.10f, speed: 0.95f, forceRestart: changed);
                        return;
                    case JulingshenBossAI.BossState.P3_SkyFallRise:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(1.0f, new Color(1.0f, 0.80f, 0.28f));
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                        PlayState(HasState("SkyFall_MeteorDive") ? "SkyFall_MeteorDive" : "LeapSlam", 0.06f, speed: 1.15f, forceRestart: changed, normStart: 0.02f);
                        return;
                    case JulingshenBossAI.BossState.P3_SkyFallHover:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(1.0f, new Color(1.0f, 0.88f, 0.42f));
                        PlayState(HasState("SkyFall_MeteorDive") ? "SkyFall_MeteorDive" : "LeapSlam", 0.06f, speed: 0.40f, forceRestart: false);
                        return;
                    case JulingshenBossAI.BossState.P3_SkyFallPlunge:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(1.0f);
                        if (changed)
                        {
                            audioAura?.PlaySlashWhoosh(heavy: true);
                            bossDrama?.TriggerSkillFlash(new Color(1.0f, 0.82f, 0.30f), 2.0f, 0.18f);
                        }
                        PlayState(HasState("SkyFall_MeteorDive") ? "SkyFall_MeteorDive" : "LeapSlam", 0.04f, speed: 2.10f, forceRestart: changed && !HasState("SkyFall_MeteorDive"), normStart: 0.62f);
                        return;
                    case JulingshenBossAI.BossState.P3_CommandGrabWindup:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0.85f, new Color(1.0f, 0.28f, 0.12f));
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                        PlayState(HasState("CommandGrab_TitanCrush") ? "CommandGrab_TitanCrush" : "Run", 0.08f, speed: 1.10f, forceRestart: changed, normStart: 0.02f);
                        return;
                    case JulingshenBossAI.BossState.P3_CommandGrabLunge:
                        weaponTrail?.SetTrailActive(false);
                        PlayState(HasState("CommandGrab_TitanCrush") ? "CommandGrab_TitanCrush" : "Run", 0.05f, speed: 1.45f, forceRestart: false);
                        return;
                    case JulingshenBossAI.BossState.P3_CommandGrabSlam:
                        weaponTrail?.SetTrailActive(true);
                        if (changed)
                        {
                            audioAura?.PlaySlashWhoosh(heavy: true);
                            bossDrama?.TriggerSkillFlash(new Color(1.0f, 0.45f, 0.15f), 1.6f, 0.16f);
                        }
                        PlayState(HasState("CommandGrab_TitanCrush") ? "CommandGrab_TitanCrush" : "HeavyAxeChop", 0.05f, speed: 1.55f, forceRestart: changed && !HasState("CommandGrab_TitanCrush"), normStart: 0.56f);
                        return;
                    case JulingshenBossAI.BossState.P3_PhantomBarrageCast:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(1.0f, new Color(1.0f, 0.82f, 0.32f));
                        if (changed)
                        {
                            audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                            bossDrama?.TriggerSkillFlash(new Color(1.0f, 0.84f, 0.38f), 1.5f, 0.16f);
                        }
                        PlayState(HasState("PhantomAxes_Barrage_Finisher") ? "PhantomAxes_Barrage_Finisher" : "Phase2Charge", 0.08f, speed: 1.15f, forceRestart: changed, normStart: 0.02f);
                        return;
                    case JulingshenBossAI.BossState.P3_PhantomBarrageRush:
                        weaponTrail?.SetTrailActive(true);
                        weaponTrail?.SetChargeGlow(1.0f);
                        if (changed) audioAura?.PlaySlashWhoosh(heavy: true);
                        PlayState(HasState("PhantomAxes_Barrage_Finisher") ? "PhantomAxes_Barrage_Finisher" : "Combo_ChopToSweep", 0.05f, speed: 1.70f, forceRestart: changed && !HasState("PhantomAxes_Barrage_Finisher"), normStart: 0.52f);
                        return;
                    case JulingshenBossAI.BossState.ArmorBrokenStagger:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0f);
                        weaponTrail?.SetBrokenAxeState(true);
                        if (changed)
                        {
                            staggerEnteredAt = Time.time;
                            audioAura?.PlayBrokenAxeSpectacle(weaponTrail != null ? weaponTrail.GetBladeCenterWS() : transform.position + Vector3.up * 2.4f);
                        }
                        if (HasState("StaggerKneelLoop") && (Time.time - staggerEnteredAt) > 0.80f)
                            PlayState("StaggerKneelLoop", 0.22f, speed: 1.0f);
                        else
                            PlayState("AxeBreakStagger", 0.12f, speed: 0.72f, forceRestart: changed);
                        return;
                    case JulingshenBossAI.BossState.Recover:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0f);
                        weaponTrail?.SetBrokenAxeState(false);
                        if (changed) julingshenRecoverCounter++;
                        if (!LetAttackFollowThroughFinish(1.15f))
                        {
                            if (HasState("BackstepReposition") && (julingshenRecoverCounter % 3 == 0))
                                PlayState("BackstepReposition", 0.14f, speed: 1.05f);
                            else if (!TryPlayInPlaceTurn(speed, yawRateDeg))
                                PlayState("Idle", 0.22f, speed: 1.0f);
                        }
                        return;
                    case JulingshenBossAI.BossState.Approach:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0f);
                        weaponTrail?.SetBrokenAxeState(false);
                        if (speed <= 0.30f && TryPlayInPlaceTurn(speed, yawRateDeg)) return;
                        string appClip = speed > 4.4f ? "Run" : (speed > 0.30f ? "Walk" : "Idle");
                        PlayState(appClip, 0.16f, speed: ComputeStrideMatchedAnimSpeed(speed, appClip));
                        return;
                    default:
                        weaponTrail?.SetTrailActive(false);
                        weaponTrail?.SetChargeGlow(0f);
                        weaponTrail?.SetBrokenAxeState(false);
                        if (!TryPlayInPlaceTurn(speed, yawRateDeg))
                            PlayState("Idle", 0.20f, speed: 1.0f);
                        return;
                }
            }

            // ---- 2. 苍角土蝼首 ----
            if (enemyAi is TulouChargerAI tl)
            {
                string st = tl.CurrentState.ToString();
                bool changed = st != prevAiState;
                prevAiState = st;

                switch (tl.CurrentState)
                {
                    case TulouChargerAI.AiState.HoofTelegraph:
                    case TulouChargerAI.AiState.StompTelegraph:
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: tl.CurrentState == TulouChargerAI.AiState.StompTelegraph);
                        activeBeastOverlay = HasState("WarningPaw") ? "" : "Tulou_WarningPaw";
                        PlayState(HasState("WarningPaw") ? "WarningPaw" : "Idle", 0.10f, speed: EvaluateKineticAttackSpeed(1.22f, isWindup: true), forceRestart: changed);
                        return;
                    case TulouChargerAI.AiState.BullCharge:
                        if (changed)
                            NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(transform.position, 1.8f, 0.48f, new Color(0.76f, 0.66f, 0.46f));
                        PlayState("ChargeAttack", 0.08f, speed: 1.55f, forceRestart: changed);
                        return;
                    case TulouChargerAI.AiState.WallStunned:
                    case TulouChargerAI.AiState.ChargeExhaust:
                        if (changed && tl.CurrentState == TulouChargerAI.AiState.WallStunned)
                            NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(transform.position + transform.forward * 1.1f, 2.8f, 0.78f, new Color(0.74f, 0.58f, 0.36f));
                        bool pulse = changed || Time.time >= nextStaggerPulseAt;
                        if (pulse) nextStaggerPulseAt = Time.time + 1.05f;
                        PlayState("Hit", 0.16f, speed: 0.55f, forceRestart: pulse);
                        return;
                    case TulouChargerAI.AiState.Chase:
                        // 已全面升级为 Blender 5.3 原生骨骼大跨步 Walk/Run，彻底告别滑冰与代码叠加！
                        if (speed > 3.2f && HasState("Run"))
                            PlayState("Run", 0.14f, speed: Mathf.Clamp(speed / 4.2f, 0.85f, 1.55f));
                        else
                            PlayState(speed > 0.30f ? "Walk" : "Idle", 0.16f, speed: speed > 0.30f ? Mathf.Clamp(speed / 2.2f, 0.80f, 1.45f) : 1.0f);
                        return;
                    default:
                        PlayState("Idle", 0.20f, speed: 1.0f);
                        return;
                }
            }

            // ---- 3. 昆仑毒蜂鸟 · 钦原 ----
            if (enemyAi is QinyuanFlyingAI qy)
            {
                string st = qy.CurrentState.ToString();
                bool changed = st != prevAiState;
                prevAiState = st;

                switch (qy.CurrentState)
                {
                    case QinyuanFlyingAI.AiState.SwoopTelegraph:
                        if (changed) audioAura?.PlayWindupCue(isPhase2OrMagic: false);
                        PlayState("DiveStingAttack", 0.08f, speed: EvaluateKineticAttackSpeed(1.18f, isWindup: true), forceRestart: changed);
                        return;
                    case QinyuanFlyingAI.AiState.SwoopStrike:
                        PlayState("DiveStingAttack", 0.06f, speed: 1.85f);
                        return;
                    case QinyuanFlyingAI.AiState.SwoopRecover:
                        if (!LetAttackFollowThroughFinish(1.1f))
                            PlayState("FlyLoop", 0.18f, speed: 1.0f);
                        return;
                    case QinyuanFlyingAI.AiState.GroundedStagger:
                        bool pulse = changed || Time.time >= nextStaggerPulseAt;
                        if (pulse) nextStaggerPulseAt = Time.time + 0.95f;
                        PlayState("Hit", 0.14f, speed: 0.55f, forceRestart: pulse);
                        return;
                    default:
                        PlayState("FlyLoop", 0.18f, speed: 1.15f);
                        return;
                }
            }

            string privState = privateStateField != null ? (privateStateField.GetValue(enemyAi)?.ToString() ?? "") : "";
            bool privChanged = privState != prevAiState;
            prevAiState = privState;

            // ---- 4. 炎山火灵 · 毕方影（3 招完全独立：BeakThrust 猎隼前刺 / FissureCast 招炎 / FireWingWhirlwind 720°旋风！） ----
            if (enemyAi is BifangEmberAI)
            {
                if (privState == "BeakWindup")
                {
                    if (privChanged)
                    {
                        beastAnimPhase = 0f;
                        audioAura?.PlayWindupCue(isPhase2OrMagic: true);
                    }
                    activeBeastOverlay = HasState("BeakThrust") ? "" : "Bifang_BeakThrust";
                    PlayState(HasState("BeakThrust") ? "BeakThrust" : "FlyLoop", 0.08f, speed: EvaluateKineticAttackSpeed(1.15f, isWindup: true), forceRestart: privChanged);
                    return;
                }
                if (privState == "BeakThrust")
                {
                    if (privChanged) audioAura?.PlayBeastSkillCue("Dash");
                    activeBeastOverlay = HasState("BeakThrust") ? "" : "Bifang_BeakThrust";
                    PlayState(HasState("BeakThrust") ? "BeakThrust" : "FlyLoop", 0.06f, speed: 1.75f);
                    return;
                }
                if (privState == "FissureCast")
                {
                    if (privChanged)
                    {
                        beastAnimPhase = 0f;
                        audioAura?.PlayBeastSkillCue("Fire");
                        bossDrama?.TriggerSkillFlash(new Color(1.0f, 0.45f, 0.15f), 1.45f, 0.16f);
                        Vector3 firePt = transform.position + transform.forward * 2.2f;
                        if (NineHeavenV4VisualBridge.TrySampleGroundBelow(firePt, transform, out float fy)) firePt.y = fy;
                        NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(firePt, 3.6f);
                        NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(firePt, 3.4f, 0.82f, new Color(1.0f, 0.42f, 0.12f));
                    }
                    activeBeastOverlay = HasState("FissureCast") ? "" : "Bifang_FissureCast";
                    PlayState(HasState("FissureCast") ? "FissureCast" : "Idle", 0.12f, speed: 1.00f, forceRestart: privChanged);
                    return;
                }
                if (privState == "WhirlwindCast")
                {
                    if (privChanged)
                    {
                        audioAura?.PlayBeastSkillCue("Fire");
                        bossDrama?.TriggerSkillFlash(new Color(1.0f, 0.52f, 0.18f), 1.30f, 0.15f);
                        NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(transform.position, 3.4f);
                        NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(transform.position, 3.2f, 0.76f, new Color(1.0f, 0.48f, 0.14f));
                    }
                    PlayState("FireWingWhirlwind", 0.10f, speed: 1.30f, forceRestart: privChanged);
                    return;
                }
                if (privState == "EmberBreathRecovery")
                {
                    PlayState("Idle", 0.20f, speed: 1.35f);
                    return;
                }
                PlayState(speed > 0.45f || privState == "Strafe" ? "FlyLoop" : "Idle", 0.18f, speed: 1.05f);
                return;
            }

            // ---- 5. 雷泽巨兽 · 夔影（3 招独立：HopMove 震空独足跃 / ThunderStomp / LightningCast 仰天招雷！） ----
            if (enemyAi is KuiThunderAI)
            {
                if (privState == "StompWindup" || privState == "StompLeap")
                {
                    if (privChanged && privState == "StompWindup") audioAura?.PlayWindupCue(isPhase2OrMagic: false);
                    PlayState("ThunderStomp", 0.08f, speed: privState == "StompLeap" ? 1.25f : EvaluateKineticAttackSpeed(1.15f, isWindup: true), forceRestart: privChanged && privState == "StompWindup");
                    return;
                }
                if (privState == "StompImpact")
                {
                    if (privChanged)
                    {
                        bossDrama?.TriggerSkillFlash(new Color(0.68f, 0.88f, 1.0f), 1.85f, 0.14f);
                        NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(transform.position, 4.0f, 0.96f, new Color(0.45f, 0.82f, 1.0f));
                    }
                    PlayState("ThunderStomp", 0.06f, speed: EvaluateKineticAttackSpeed(1.95f, isWindup: false));
                    return;
                }
                if (privState == "LightningCast" || privState == "SunMoonCharge")
                {
                    if (privChanged)
                    {
                        beastAnimPhase = 0f;
                        audioAura?.PlayBeastSkillCue("Lightning");
                        bossDrama?.TriggerSkillFlash(new Color(0.76f, 0.90f, 1.0f), 2.15f, 0.16f);
                        Vector3 boltPt = transform.position + transform.forward * 2.0f;
                        if (NineHeavenV4VisualBridge.TrySampleGroundBelow(boltPt, transform, out float ly)) boltPt.y = ly;
                        NineHeavenV4VfxAAA.SpawnKuiThunderStrike(boltPt, 3.8f);
                        NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(boltPt, 3.4f, 0.80f, new Color(0.55f, 0.65f, 1.0f));
                    }
                    activeBeastOverlay = HasState("LightningCast") ? "" : "Kui_LightningCast";
                    PlayState(HasState("LightningCast") ? "LightningCast" : "Idle", 0.12f, speed: 1.05f, forceRestart: privChanged);
                    return;
                }
                if (privState == "Recover")
                {
                    if (!LetAttackFollowThroughFinish(1.1f))
                        PlayState("Idle", 0.22f, speed: 1.0f);
                    return;
                }
                bool hopping = speed > 0.30f || privState == "Approach";
                // 已升级为 Blender 5.3 原生 0.72m 震空独足弹跃 HopMove 剪辑，零代码叠飘！
                PlayState(hopping ? "HopMove" : "Idle", 0.16f, speed: 1.10f);
                return;
            }

            // ---- 6. 古道石傀 & 巡阶天兵（GuardianMeleeAI） ----
            bool isGuard = charId == "03_CelestialGuard";
            if (privState == "GuardStance")
            {
                weaponTrail?.SetTrailActive(false);
                weaponTrail?.SetChargeGlow(0f);
                if (isGuard && speed > 0.25f && HasState("FormationAdvance"))
                {
                    PlayState("FormationAdvance", 0.14f, speed: ComputeStrideMatchedAnimSpeed(speed, "PatrolWalk"));
                    return;
                }
                if (isGuard) activeBeastOverlay = "Guard_ShieldBrace";
                PlayState(isGuard ? "ShieldGuard" : "Walk", 0.14f, speed: 1.0f);
                return;
            }
            if (privState == "Telegraph")
            {
                weaponTrail?.SetTrailActive(false);
                weaponTrail?.SetChargeGlow(0.72f);
                if (privChanged) audioAura?.PlayWindupCue(isPhase2OrMagic: false);
                PlayState(isGuard ? "HalberdThrust" : "HeavySmash", 0.09f, speed: EvaluateKineticAttackSpeed(isGuard ? 1.25f : 1.45f, isWindup: true), forceRestart: privChanged);
                return;
            }
            if (privState == "Strike")
            {
                weaponTrail?.SetTrailActive(true);
                weaponTrail?.SetChargeGlow(0.35f);
                if (privChanged)
                {
                    audioAura?.PlaySlashWhoosh(heavy: !isGuard);
                    if (!isGuard)
                        NineHeavenV4ImpactFx.TriggerHeavyGroundSlam(transform.position + transform.forward * 1.55f, 2.5f, 0.72f, InkGoldUI.KunlunCyan);
                }
                PlayState(isGuard ? "HalberdThrust" : "HeavySmash", 0.05f, speed: EvaluateKineticAttackSpeed(isGuard ? 1.95f : 2.15f, isWindup: false));
                return;
            }
            if (privState == "ComboSecond")
            {
                weaponTrail?.SetTrailActive(true);
                weaponTrail?.SetChargeGlow(0.45f);
                if (privChanged)
                {
                    guardComboCounter++;
                    audioAura?.PlaySlashWhoosh(heavy: !isGuard);
                }
                string comboClip = isGuard
                    ? ((guardComboCounter % 2 == 0 && HasState("ShieldBash")) ? "ShieldBash" : "TwoHitSlash")
                    : "HalberdSlash";
                PlayState(comboClip, 0.08f, speed: comboClip == "ShieldBash" ? 1.45f : 1.70f, forceRestart: privChanged);
                return;
            }
            if (privState == "Recover")
            {
                weaponTrail?.SetTrailActive(false);
                weaponTrail?.SetChargeGlow(0f);
                if (!LetAttackFollowThroughFinish(1.15f) && !TryPlayInPlaceTurn(speed, yawRateDeg))
                    PlayState(isGuard ? "Idle" : "Walk", 0.22f, speed: 1.0f);
                return;
            }
            weaponTrail?.SetTrailActive(false);
            weaponTrail?.SetChargeGlow(0f);
            if (speed > 0.30f || privState == "Chase")
            {
                string locoClip = isGuard ? "PatrolWalk" : "Walk";
                PlayState(locoClip, 0.16f, speed: ComputeStrideMatchedAnimSpeed(speed, locoClip));
                return;
            }

            if (!TryPlayInPlaceTurn(speed, yawRateDeg))
                PlayState(GetDefaultIdleClip(), 0.20f, speed: 1.0f);
        }

        bool TryPlayInPlaceTurn(float speed, float yawRateDeg)
        {
            if (speed > 0.35f) { turnAnimUntil = 0f; return false; }
            if (Time.time < turnAnimUntil && !string.IsNullOrEmpty(activeTurnClip))
            {
                PlayState(activeTurnClip, 0.12f, speed: 1.25f);
                return true;
            }
            if (yawRateDeg < -68f && HasState("TurnLeft90"))
            {
                activeTurnClip = "TurnLeft90";
                turnAnimUntil = Time.time + 0.42f;
                PlayState(activeTurnClip, 0.10f, speed: 1.25f, forceRestart: true);
                return true;
            }
            if (yawRateDeg > 68f && HasState("TurnRight90"))
            {
                activeTurnClip = "TurnRight90";
                turnAnimUntil = Time.time + 0.42f;
                PlayState(activeTurnClip, 0.10f, speed: 1.25f, forceRestart: true);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 按角色真实身高与当前地面移动速度动态同步步频（消除原地循环动画与 AI 移速脱节产生的滑步！）。
        /// </summary>
        float ComputeStrideMatchedAnimSpeed(float planarSpeed, string clip)
        {
            if (clip == "Idle" || planarSpeed < 0.15f) return 1.0f;
            float scaleRef = Mathf.Clamp(charHeightMeters / 1.90f, 0.78f, 2.55f);
            float refSpeed = clip == "Run" ? (4.4f * scaleRef) : (clip == "PatrolWalk" ? (1.55f * scaleRef) : (1.75f * scaleRef));
            return Mathf.Clamp(planarSpeed / Mathf.Max(refSpeed, 0.4f), 0.65f, 1.75f);
        }

        /// <summary>
        /// 3A 非线性发力节奏曲线：
        /// 蓄力顶点放慢滞空（0.52x 留出压迫感与识招窗口）-> 挥斩段飙速抽帧（2.5x+ 爆裂劈落）-> 砸地咬肉短停（0.38x 重量驻留）！
        /// </summary>
        float EvaluateKineticAttackSpeed(float baseSpeed, bool isWindup)
        {
            if (anim == null) return baseSpeed;
            float nt = Mathf.Repeat(anim.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f);
            if (isWindup)
            {
                // 第四夜强化前摇可读性：前 14% 迅疾高举/后撤蓄势，顶点 14%~34% 清晰滞空定格（0.34x 压迫感定帧）给玩家精准拆招弹反读秒！
                if (nt < 0.14f) return baseSpeed * 1.16f;
                if (nt < 0.34f) return Mathf.Max(0.32f, baseSpeed * 0.34f);
                return Mathf.Max(0.55f, baseSpeed * 0.58f);
            }
            if (nt < 0.46f) return baseSpeed * 1.30f; // 爆裂下劈加速段
            if (nt < 0.56f) return Mathf.Max(0.36f, baseSpeed * 0.24f); // 砸地吃肉沉重顿留
            return Mathf.Clamp(baseSpeed * 0.58f, 0.85f, 1.35f); // 沉重抽回
        }

        bool LetAttackFollowThroughFinish(float speed)
        {
            if (!AttackClips.Contains(currentClip)) return false;
            var st = anim.GetCurrentAnimatorStateInfo(0);
            if (st.normalizedTime < 0.86f)
            {
                anim.speed = speed;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 第 3 项 · 为死亡角色准备全层级（身体 + 发片/羽片 + 挂载 3D 兵器 + 飘带）真 3D 噪点烧蚀材质实例；
        /// 实机与编辑器验收录像共用同一 1:1 逻辑，武器与盾牌同步化灰绝不悬空留影！
        /// </summary>
        public static void PrepareDeathDissolveHierarchy(
            Transform root, string cid, bool editModePreview,
            out List<Renderer> dissolveRenderers, out List<Renderer> hideRenderers,
            out List<Material> clonedMats, out Color hdrEdgeColor)
        {
            dissolveRenderers = new List<Renderer>();
            hideRenderers = new List<Renderer>();
            clonedMats = new List<Material>();
            NineHeavenV4VfxAAA.ResolveDeathPalette(cid, out hdrEdgeColor, out _, out _, out _);
            if (root == null) return;

            Shader charAaa = Shader.Find("Zaomeng/NineHeaven/CharAAA_URP");
            var allRends = root.GetComponentsInChildren<Renderer>(true);
            for (int ri = 0; ri < allRends.Length; ri++)
            {
                var r = allRends[ri];
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

                // 眼角膜 / 口腔 / 獠牙在角色闭眼后随消散前段安全隐藏，绝不浮在半空露眼球！
                if (r.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("_Eyelid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("_MouthCavity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.name.IndexOf("_RoarFangs", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    hideRenderers.Add(r);
                    continue;
                }

                Material[] srcMats = editModePreview ? r.sharedMaterials : r.materials;
                if (srcMats == null || srcMats.Length == 0) continue;
                Material[] outMats = editModePreview ? new Material[srcMats.Length] : srcMats;

                for (int mi = 0; mi < srcMats.Length; mi++)
                {
                    var sm = srcMats[mi];
                    if (sm == null) continue;
                    Material m = editModePreview ? new Material(sm) { name = sm.name + "_DeathInst" } : sm;

                    // 挂载 3D 神兵/盾牌/飘带（URP/Lit）平滑切入 CharAAA_URP 保留全部 4K 贴图，实现全身+兵器同频烧蚀！
                    if (charAaa != null && m.shader != charAaa)
                    {
                        Texture baseTex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : (m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null);
                        Color baseCol = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : (m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white);
                        Texture bumpTex = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                        float bumpScale = m.HasProperty("_BumpScale") ? m.GetFloat("_BumpScale") : 0.85f;
                        Texture mgTex = m.HasProperty("_MetallicGlossMap") ? m.GetTexture("_MetallicGlossMap") : null;
                        Texture occTex = m.HasProperty("_OcclusionMap") ? m.GetTexture("_OcclusionMap") : null;
                        float met = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0.35f;
                        float smo = m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : 0.40f;

                        m.shader = charAaa;
                        if (baseTex != null) m.SetTexture("_BaseMap", baseTex);
                        m.SetColor("_BaseColor", baseCol);
                        if (bumpTex != null) { m.SetTexture("_BumpMap", bumpTex); m.SetFloat("_BumpScale", bumpScale); }
                        if (mgTex != null)
                        {
                            m.SetTexture("_MetallicGlossMap", mgTex);
                            m.SetFloat("_UseMetallicMap", 1f);
                            m.SetFloat("_Metallic", 1f);
                            m.SetFloat("_Smoothness", 1f);
                        }
                        else
                        {
                            m.SetFloat("_UseMetallicMap", 0f);
                            m.SetFloat("_Metallic", met);
                            m.SetFloat("_Smoothness", smo);
                        }
                        if (occTex != null) { m.SetTexture("_OcclusionMap", occTex); m.SetFloat("_OcclusionStrength", 0.85f); }
                        m.SetFloat("_Cutoff", 0f);
                        m.SetFloat("_ClothWindAmp", 0f);
                        m.SetFloat("_HairFlutterAmp", 0f);
                        m.SetFloat("_SkinSSSStrength", 0f);
                    }

                    m.SetColor(PropDeathDissolveColor, hdrEdgeColor);
                    m.SetFloat(PropDeathDissolve, 0f);
                    outMats[mi] = m;
                    clonedMats.Add(m);
                }
                if (editModePreview) r.sharedMaterials = outMats;
                dissolveRenderers.Add(r);
            }
        }

        public static void ApplyDeathDissolveProgress(
            List<Renderer> dissolveRenderers, List<Renderer> hideRenderers,
            List<Material> clonedMats, Color hdrEdgeColor, float progress01, MaterialPropertyBlock mpb)
        {
            float k = Mathf.Clamp01(progress01);
            // 缓慢起燃 → 中段自然加速卷蚀 → 末段彻底清空（无任何硬跳！）
            float eased = k * k * (3f - 2f * k);
            float d = Mathf.Lerp(eased, k, 0.35f);

            if (hideRenderers != null)
            {
                bool showEyes = k < 0.16f;
                for (int i = 0; i < hideRenderers.Count; i++)
                    if (hideRenderers[i] != null) hideRenderers[i].enabled = showEyes;
            }
            if (clonedMats != null)
            {
                for (int i = 0; i < clonedMats.Count; i++)
                {
                    var m = clonedMats[i];
                    if (m == null) continue;
                    m.SetFloat(PropDeathDissolve, d);
                    m.SetColor(PropDeathDissolveColor, hdrEdgeColor);
                }
            }
            if (dissolveRenderers != null)
            {
                bool keepVis = k < 0.995f;
                for (int i = 0; i < dissolveRenderers.Count; i++)
                {
                    var r = dissolveRenderers[i];
                    if (r == null) continue;
                    r.enabled = keepVis;
                    if (keepVis && mpb != null)
                    {
                        r.GetPropertyBlock(mpb);
                        mpb.SetFloat(PropDeathDissolve, d);
                        mpb.SetColor(PropDeathDissolveColor, hdrEdgeColor);
                        r.SetPropertyBlock(mpb);
                    }
                }
            }
        }

        public static Bounds ComputeHierarchyWorldBounds(Transform root, Vector3 fallbackPos, float fallbackH)
        {
            if (root != null)
            {
                bool has = false;
                Bounds b = new Bounds(fallbackPos + Vector3.up * (fallbackH * 0.35f), new Vector3(1.2f, 0.8f, 1.2f));
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                    if (!has) { b = r.bounds; has = true; }
                    else b.Encapsulate(r.bounds);
                }
                if (has) return b;
            }
            return new Bounds(fallbackPos + Vector3.up * (fallbackH * 0.32f), new Vector3(fallbackH * 0.7f, fallbackH * 0.45f, fallbackH * 0.7f));
        }

        /// <summary>倒地防穿地托举：采样主体网格实时包围盒底面，确保倒地躯干稳稳伏在青石地面上，绝不半截埋入地板！</summary>
        public static void ClampCorpseAboveFloor(Transform root, float floorY)
        {
            if (root == null) return;
            float minY = float.MaxValue;
            bool found = false;
            var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                var smr = smrs[i];
                if (smr == null || !smr.enabled) continue;
                if (smr.name.IndexOf("_EyeCornea", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    smr.name.IndexOf("_Eyelid", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    smr.name.IndexOf("_MouthCavity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    smr.name.IndexOf("_RoarFangs", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    smr.name.IndexOf("HairCards", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    smr.name.IndexOf("FeatherCards", StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;
                smr.updateWhenOffscreen = true;
                Bounds b = smr.bounds;
                if (b.min.y < minY) { minY = b.min.y; found = true; }
            }
            if (found && minY < floorY + 0.015f)
            {
                float lift = (floorY + 0.015f) - minY;
                if (lift > 0.001f && lift < 2.4f)
                    root.position += Vector3.up * lift;
            }
        }

        void TickDeathDissolve()
        {
            if (visualRoot == null) return;
            float elapsed = Time.time - deathStartedAt;
            // 倒地过程实时防穿地托举（消除巨灵神/石傀倒地时胸甲与头盔沉进地板半截！）
            if (!deathSparkBurst)
                ClampCorpseAboveFloor(visualRoot, deathFloorY);

            // 严密对齐 MythEnemyBase.Destroy(gameObject, IsBoss ? 4.0f : 2.2f)：
            // 倒地停顿后不沉地，直接在原地 3D 噪点化烟烧蚀至 100% 消失（留 0.20–0.35s 干净余量），粒子挂世界根继续升腾！
            bool isBoss = enemyAi != null && enemyAi.IsBoss;
            float fadeStart = isBoss ? 1.38f : 0.78f;
            float fadeDur   = isBoss ? 2.28f : 1.22f;
            if (elapsed < fadeStart) return;

            if (!deathSparkBurst)
            {
                deathSparkBurst = true;
                PrepareDeathDissolveHierarchy(
                    visualRoot, charId, editModePreview: false,
                    out deathDissolveRenderers, out deathHideRenderers,
                    out deathFadeMats, out deathEdgeHdrColor);

                Bounds corpseBounds = ComputeHierarchyWorldBounds(visualRoot, transform.position, charHeightMeters);
                if (NineHeavenV4VfxAAA.Available)
                    NineHeavenV4VfxAAA.SpawnDeathDissolveVfx(corpseBounds, charId, fadeDur, preview: false);
                else
                    Vfx.HitSpark(corpseBounds.center, InkGoldUI.GoldBright, 18, 3.2f);
            }

            float k = Mathf.Clamp01((elapsed - fadeStart) / fadeDur);
            if (clothMpb == null) clothMpb = new MaterialPropertyBlock();
            ApplyDeathDissolveProgress(deathDissolveRenderers, deathHideRenderers, deathFadeMats, deathEdgeHdrColor, k, clothMpb);
        }

        void PushClothWindShaderParams()
        {
            if (clothWindRenderers == null || clothMpb == null) return;
            float tUnscaled = Time.unscaledTime;

            // Phase 3 · 巨灵神（及 Boss）实时战损态自动联动（血量下降 -> 二阶段烟熏龟裂 -> 破防炽红爆裂！）
            float wantDmg = 0f;
            if (!isNpc && enemyAi != null && (charId == "01_Julingshen" || enemyAi.IsBoss || enemyAi.IsMiniBoss))
            {
                if (health != null)
                {
                    float lost = 1f - Mathf.Clamp01(health.HealthPercent);
                    wantDmg = Mathf.Clamp01(lost * 1.05f);
                }
                if (enemyAi is JulingshenBossAI jl)
                {
                    if (jl.CurrentState == JulingshenBossAI.BossState.ArmorBrokenStagger || currentClip == "StaggerKneelLoop")
                        wantDmg = Mathf.Max(wantDmg, 0.95f);
                    else if (jl.BossPhase >= 3 || jl.CurrentState == JulingshenBossAI.BossState.Phase3Awaken)
                        wantDmg = Mathf.Max(wantDmg, 0.84f);
                    else if (jl.BossPhase == 2 ||
                             jl.CurrentState == JulingshenBossAI.BossState.Phase2Roar ||
                             jl.CurrentState == JulingshenBossAI.BossState.P2_GatebreakerCharge ||
                             jl.CurrentState == JulingshenBossAI.BossState.P2_GatebreakerRelease ||
                             jl.CurrentState == JulingshenBossAI.BossState.P2_PhoenixCombo ||
                             jl.CurrentState == JulingshenBossAI.BossState.P2_GaleWaveCast)
                        wantDmg = Mathf.Max(wantDmg, 0.62f);
                }
                else if (enemyAi.IsStaggered)
                {
                    wantDmg = Mathf.Max(wantDmg, 0.78f);
                }
            }
            currentBattleDamage = Mathf.MoveTowards(currentBattleDamage, wantDmg, Time.unscaledDeltaTime * 1.25f);

            for (int i = 0; i < clothWindRenderers.Length; i++)
            {
                var r = clothWindRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(clothMpb);
                clothMpb.SetVector(PropCharMoveVel, new Vector4(smoothedMoveVel.x, smoothedMoveVel.y, smoothedMoveVel.z, 0f));
                clothMpb.SetFloat(PropWindTimeOverride, tUnscaled);
                clothMpb.SetFloat(PropBattleDamage, currentBattleDamage);
                r.SetPropertyBlock(clothMpb);
            }
        }

        void LockInPlaceRootIfNeeded()
        {
            if (hipsBone == null) return;
            if (InPlaceLocomotionClips.Contains(currentClip))
            {
                Vector3 lp = hipsBone.localPosition;
                hipsBone.localPosition = new Vector3(hipsRestLocalPos.x, lp.y, hipsRestLocalPos.z);
            }
        }

        string GetLocomotionClip(float speed)
        {
            if (charId == "03_CelestialGuard") return "PatrolWalk";
            if (charId == "06_Qinyuan" || charId == "07_Bifang") return "FlyLoop";
            if (charId == "08_Kui") return "HopMove";
            if (charId == "01_Julingshen" && speed > 4.4f) return "Run";
            return "Walk";
        }

        string GetDefaultIdleClip()
        {
            if (charId == "06_Qinyuan") return "FlyLoop";
            if (charId == "02_StoneConstruct") return (enemyAi != null && enemyAi.IsEngaged) ? "Walk" : "StatueSleep_Idle";
            return "Idle";
        }

        bool HasState(string stateName)
        {
            return anim != null && !string.IsNullOrEmpty(stateName) && anim.HasState(0, Animator.StringToHash(stateName));
        }

        void PlayState(string stateName, float fadeSec, float speed = 1f, bool forceRestart = false, float normStart = 0f)
        {
            if (string.IsNullOrEmpty(stateName)) return;
            anim.speed = speed;
            if (!forceRestart && currentClip == stateName) return;
            int hash = Animator.StringToHash(stateName);
            if (!anim.HasState(0, hash)) return;
            currentClip = stateName;
            anim.CrossFadeInFixedTime(hash, fadeSec, 0, normStart);
        }

        static Transform FindBone(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindBone(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
