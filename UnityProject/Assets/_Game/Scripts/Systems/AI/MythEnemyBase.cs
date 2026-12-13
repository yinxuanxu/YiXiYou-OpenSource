using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Balance;
using Zaomeng.Systems.Quest;

namespace Zaomeng.Systems.AI
{
    /// <summary>
    /// 数据驱动神话怪物/Boss AI 抽象基类：
    /// - 按 monsterId 自动从 BestiaryCatalog 读取名称、称号、分类（Mob / MiniBoss / FinalBoss）、弱点、掉落表与灵蕴；
    /// - 内置易伤破防窗口、程序化受击反馈、克制血条与 Boss 顶部血条；
    /// - 死亡统一执行：① QuestManager.NotifyEnemyKilled；② 掉落战利品与灵蕴；③ CombatEventBus.RaiseEnemyDefeated。
    /// </summary>
    public abstract class MythEnemyBase : MonoBehaviour
    {
        [Header("图鉴数据标识（对齐 bestiary_nine_heaven.json & balance_nine_heaven.json）")]
        public string monsterId = "";
        public string overrideDisplayName = "";
        public bool useBalanceCatalog = true;
        public float baseMaxHealth = 80f;
        public float baseAttackDamage = 12f;
        public float baseMoveSpeed = 4.2f;
        public float baseStaggerVuln = 1.5f;

        [Header("感知与脱战")]
        public float detectRange = 16f;
        public float loseRange = 28f;
        public float turnSpeed = 8f;

        [Header("HUD 血条设置")]
        public float healthBarHeight = 2.4f;
        public bool drawOwnHealthBar = true;

        static readonly List<MythEnemyBase> activeEnemies = new List<MythEnemyBase>();
        public static IReadOnlyList<MythEnemyBase> ActiveEnemies => activeEnemies;
        public static event System.Action<MythEnemyBase> OnExecutionFinisherPerformed;
        public static event System.Action<MythEnemyBase, bool, float> AttackTelegraphed;
        public static event System.Action<MythEnemyBase, int> OnBossPhaseChanged;

        Camera cachedMainCam;

        public MonsterDef Def { get; private set; }
        public Damageable Health { get; private set; }
        public bool IsDead { get; private set; }
        public bool IsEngaged { get; protected set; }
        public bool IsStaggered => Time.time < staggerUntil;
        public float VulnerableMultiplier { get; protected set; } = 1f;
        public int BossPhase { get; protected set; } = 1;
        public float PosturePercent => maxPosture > 1f ? Mathf.Clamp01(currentPosture / maxPosture) : 0f;
        public bool HasPostureBar => IsBoss || IsMiniBoss;

        public float BossHeightM => healthBarHeight;
        public bool IsInPunishWindow => Time.time < punishWindowUntil;
        public string DisplayName => !string.IsNullOrEmpty(overrideDisplayName)
            ? overrideDisplayName
            : (Def != null ? Def.name : monsterId);

        public string Title => Def != null ? Def.title : "";
        public bool IsBoss => Def != null && Def.IsBoss;
        public bool IsMiniBoss => Def != null && Def.IsMiniBoss;
        public bool IsOptionalBoss { get; private set; }
        public Vector3 SpawnOrigin => spawnOrigin;
        public Transform TargetPlayer => targetPlayer;
        public bool IsBehaviorPausedByEcology { get; set; }

        public void ForceSetEngaged(bool engaged)
        {
            if (IsEngaged == engaged) return;
            IsEngaged = engaged;
            if (engaged)
                CombatEventBus.RaiseEnemyEngaged(monsterId, transform.position, IsBoss || IsMiniBoss);
        }

        protected Transform targetPlayer;
        protected Damageable targetHealth;
        protected CharacterController cc;
        protected Vector3 spawnOrigin;
        protected Vector3 baseLocalScale;
        protected float staggerUntil;
        protected string staggerLabel = "";
        protected float maxPosture = 120f;
        protected float currentPosture;
        protected float lastPostureHitAt = -99f;
        Animator cachedEnemyAnimator;
        bool hasKneelBool;
        bool enemyAnimChecked;
        bool applyingStaggerBonus;

        // 写实 3A 受击微闪（零材质泄漏 MaterialPropertyBlock）+ 轻量物理退缩弹力
        Renderer[] cachedEnemyRenderers;
        MaterialPropertyBlock hitFlashMpb;
        float hitFlashRemaining;
        float flinchRemaining;
        Vector3 hitKnockbackVel;
        static readonly RaycastHit[] knockbackProbeHits = new RaycastHit[8];
        static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

        // 《只狼/黑神话》级出招预警闪光（「危」朱砂重击提示 / 古金可弹反前摇提示 + 真实惩戒后摇窗口）
        float telegraphRemaining;
        float telegraphTotal = 0.52f;
        bool telegraphPerilous;
        float punishWindowUntil;
        bool telegraphGlowActive;
        public bool IsTelegraphing => telegraphRemaining > 0.01f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            activeEnemies.Clear();
            OnExecutionFinisherPerformed = null;
            OnBossPhaseChanged = null;
        }

        protected void NotifyBossPhaseTransition(int newPhase)
        {
            BossPhase = newPhase;
            OnBossPhaseChanged?.Invoke(this, newPhase);
        }

        protected virtual void Awake()
        {
            spawnOrigin = transform.position;
            baseLocalScale = transform.localScale;
            cc = GetComponent<CharacterController>();

            BestiaryCatalog.EnsureLoaded();
            Def = BestiaryCatalog.Get(monsterId);
            IsOptionalBoss = Def != null && string.Equals(Def.GetExt("isOptional"), "true", System.StringComparison.OrdinalIgnoreCase);

            if (useBalanceCatalog)
            {
                var stat = NineHeavenBalanceCatalog.GetMonsterStat(monsterId);
                if (stat != null)
                {
                    if (stat.maxHealth > 1f) baseMaxHealth = stat.maxHealth;
                    if (stat.attackDamage > 0.1f) baseAttackDamage = stat.attackDamage;
                    if (stat.moveSpeed > 0.1f) baseMoveSpeed = stat.moveSpeed;
                    if (stat.detectRange > 1f) detectRange = stat.detectRange;
                    if (stat.loseRange > 1f) loseRange = stat.loseRange;
                    if (stat.staggerVulnMultiplier > 1f) baseStaggerVuln = stat.staggerVulnMultiplier;
                    if (stat.isOptional) IsOptionalBoss = true;
                }
            }

            Health = GetComponent<Damageable>() ?? gameObject.AddComponent<Damageable>();
            float roleMul = IsBoss ? 8.5f : (IsMiniBoss ? 3.2f : 1.0f);
            if (baseMaxHealth <= 1f) baseMaxHealth = 60f * roleMul;
            Health.maxHealth = baseMaxHealth;
            Health.ResetHealth();
            maxPosture = IsBoss ? 180f : (IsMiniBoss ? 110f : 65f);
            currentPosture = 0f;

            Health.IncomingHitInterceptor = HandleIncomingHitModifier;
            Health.Damaged += HandleDamaged;
            Health.Died += HandleDied;
        }

        protected virtual void OnEnable()
        {
            if (!activeEnemies.Contains(this)) activeEnemies.Add(this);
        }

        protected virtual void OnDisable()
        {
            activeEnemies.Remove(this);
            CombatAttackTokenDirector.ReleaseToken(this);
        }

        protected virtual void OnDestroy()
        {
            CombatAttackTokenDirector.ReleaseToken(this);
            if (Health != null)
            {
                if (Health.IncomingHitInterceptor == HandleIncomingHitModifier)
                    Health.IncomingHitInterceptor = null;
                Health.Damaged -= HandleDamaged;
                Health.Died -= HandleDied;
            }
        }

        protected virtual void Start()
        {
            ResolvePlayer();
        }

        protected void ResolvePlayer()
        {
            if (targetPlayer != null) return;
            var tc = FindObjectOfType<TravelController>();
            if (tc != null)
            {
                targetPlayer = tc.transform;
                targetHealth = tc.GetComponent<Damageable>();
                return;
            }
            var go = GameObject.Find("Player");
            if (go != null)
            {
                targetPlayer = go.transform;
                targetHealth = go.GetComponent<Damageable>();
            }
        }

        bool HandleIncomingHitModifier(DamageInfo info)
        {
            if (applyingStaggerBonus) return false;

            // 子类可覆盖 OnBeforeDamageEvaluated 检测破招/坠地击落等机制
            OnBeforeDamageEvaluated(ref info);

            if (IsStaggered && VulnerableMultiplier > 1.01f && !info.isDot && info.amount > 0f)
            {
                DamageInfo boosted = info;
                boosted.amount *= VulnerableMultiplier;
                boosted.heavy = true;
                Vfx.HitSpark(info.hitPoint, InkGoldUI.GoldBright, 10, 3.8f);

                applyingStaggerBonus = true;
                try { Health.TakeDamage(boosted); }
                finally { applyingStaggerBonus = false; }
                return true;
            }
            return false;
        }

        protected virtual void OnBeforeDamageEvaluated(ref DamageInfo info) { }

        protected virtual void HandleDamaged(DamageInfo info)
        {
            if (!IsEngaged && !IsDead)
            {
                IsEngaged = true;
                CombatEventBus.RaiseEnemyEngaged(monsterId, transform.position, IsBoss || IsMiniBoss);
            }
            if (!info.isDot && info.amount > 0f)
            {
                TriggerHitFlashAndFlinch(info.heavy);
                ApplyDirectionalHitImpulse(info);
                var popKind = IsStaggered
                    ? Zaomeng.Systems.Combat.DamagePopupKind.CritOrStagger
                    : (info.heavy ? Zaomeng.Systems.Combat.DamagePopupKind.Heavy : Zaomeng.Systems.Combat.DamagePopupKind.Normal);
                Vector3 popPos = info.hitPoint.sqrMagnitude > 0.01f
                    ? info.hitPoint
                    : (transform.position + Vector3.up * Mathf.Clamp(healthBarHeight * 0.65f, 1.25f, 2.8f));
                Zaomeng.Systems.Combat.CombatTelemetryHUD.SpawnDamageNumber(popPos, info.amount, popKind);
                // 玩家命中自然积攒棍势 + 累积 Boss/精英架势条（在收招惩戒窗命中额外 +35% 架势破势！）
                Zaomeng.Systems.Combat.StaffFocusStanceSystem.Instance?.AddFocus(info.heavy ? 24f : 16f, silent: false);
                if (!IsStaggered)
                {
                    float postureMul = IsInPunishWindow ? 1.35f : 1.0f;
                    AddPostureDamage((info.heavy ? 22f : 9f) * postureMul, "架势崩碎 · 处决窗口");
                }
            }
            OnDamagedFeedback(info);
        }

        void TriggerHitFlashAndFlinch(bool heavy)
        {
            hitFlashRemaining = heavy ? 0.11f : 0.08f;
            flinchRemaining = heavy ? 0.14f : 0.09f;
            if (cachedEnemyRenderers == null)
                cachedEnemyRenderers = GetComponentsInChildren<Renderer>(true);
            if (hitFlashMpb == null)
                hitFlashMpb = new MaterialPropertyBlock();
        }

        void ApplyDirectionalHitImpulse(DamageInfo info)
        {
            Vector3 push = info.knockback;
            push.y = 0f;
            if (push.sqrMagnitude < 0.01f && info.source != null)
            {
                push = transform.position - info.source.transform.position;
                push.y = 0f;
                if (push.sqrMagnitude > 0.001f) push = push.normalized * (info.heavy ? 5.2f : 2.8f);
            }
            if (push.sqrMagnitude < 0.01f) return;

            float scale = IsBoss ? 0.16f : (IsMiniBoss ? 0.36f : 0.78f);
            if (info.heavy) scale *= 1.25f;
            Vector3 impulse = Vector3.ClampMagnitude(push * scale, IsBoss ? 2.2f : 6.4f);
            hitKnockbackVel = impulse;
        }

        /// <summary>触发《只狼/黑神话》级三拍出招预警闪光与听觉提示（危招金红眼闪/兵刃寒光 + 低沉蓄力音）。</summary>
        public void TriggerAttackTelegraph(bool perilous, float durationSec = 0.52f)
        {
            if (IsDead || IsStaggered) return;
            telegraphPerilous = perilous;
            telegraphTotal = Mathf.Clamp(durationSec, 0.35f, 2.4f);
            telegraphRemaining = telegraphTotal;
            punishWindowUntil = 0f;

            // 同步 3D 兵刃/眉心寒光闪爆与低沉警钟/UI 预警音（0-GC MaterialPropertyBlock 躯体余辉）
            if (cachedEnemyRenderers == null)
                cachedEnemyRenderers = GetComponentsInChildren<Renderer>(true);
            if (hitFlashMpb == null)
                hitFlashMpb = new MaterialPropertyBlock();

            Vector3 glintPos = transform.position + Vector3.up * Mathf.Clamp(healthBarHeight * 0.68f, 1.35f, 3.6f)
                             + transform.forward * (IsBoss ? 1.1f : 0.65f);
            Color glintCol = perilous
                ? new Color(1.0f, 0.32f, 0.16f, 1f)
                : new Color(1.0f, 0.84f, 0.42f, 1f);
            Vfx.HitSpark(glintPos, glintCol, perilous ? 12 : 8, perilous ? 3.8f : 2.8f);
            Sfx.UiBossAlertGong(perilous);
            AttackTelegraphed?.Invoke(this, perilous, telegraphTotal);
        }

        /// <summary>
        /// 群战攻击令牌协调助手：向全局令牌导演申请进攻名额；若当前名额已满则平滑侧翼游走伺机，
        /// 避免多只小怪/精英同帧无解合击（Boss 与单挑始终直接放行）。
        /// </summary>
        protected bool TryAcquireAttackTokenOrStrafe(bool isRanged, Vector3 toPlayer, float dist, float preferredDist, float dt, float leaseSec = 1.85f)
        {
            if (CombatAttackTokenDirector.TryAcquireToken(this, isRanged, leaseSec))
                return true;

            // 未拿到攻击令牌：在侧翼绕步威慑并维持理想交战距
            Vector3 dir = toPlayer.sqrMagnitude > 0.001f ? toPlayer.normalized : transform.forward;
            float flankSign = CombatAttackTokenDirector.GetStableFlankSign(this);
            Vector3 strafe = Vector3.Cross(Vector3.up, dir) * flankSign;
            Vector3 move = strafe * (baseMoveSpeed * 0.58f);
            if (dist > preferredDist + 1.4f) move += dir * (baseMoveSpeed * 0.45f);
            else if (dist < preferredDist - 0.9f) move -= dir * (baseMoveSpeed * 0.40f);
            MovePlanar((move + Vector3.down * 9.8f) * dt);
            FaceTargetPlanar(targetPlayer != null ? targetPlayer.position : (transform.position + dir), dt);
            return false;
        }

        /// <summary>标记真实可惩戒收招后摇窗口（0.55–0.85s），玩家此时反击享受 1.35x 破势收益。</summary>
        protected void MarkPunishWindow(float durationSec)
        {
            if (IsDead) return;
            punishWindowUntil = Mathf.Max(punishWindowUntil, Time.time + Mathf.Clamp(durationSec, 0.45f, 2.0f));
        }

        /// <summary>供铜头铁臂完美弹反回调：子类可覆盖实现冲锋撞碎/空战击落等专属拆招破势反应。</summary>
        public virtual void OnParriedByPlayer(GameObject defender, float staggerSec)
        {
            if (IsDead) return;
            telegraphRemaining = 0f;
            ApplyExternalStagger(staggerSec, 1.60f, "铜头铁臂 · 弹反破防");
        }

        /// <summary>破防处决窗口执行高倍率破甲斩（消耗当前硬直并爆发熔金碎甲反馈）。</summary>
        public bool TryExecuteFinisher(GameObject attacker, float baseAttack)
        {
            if (IsDead || !IsStaggered || Health == null || !Health.IsAlive) return false;
            float dmg = Mathf.Max(65f, baseAttack * (IsBoss ? 2.65f : 2.35f));
            Vector3 chestPos = transform.position + Vector3.up * Mathf.Clamp(healthBarHeight * 0.55f, 1.1f, 2.6f);
            staggerUntil = 0f;
            currentPosture = 0f;

            if (attacker != null)
            {
                Vector3 toAttacker = attacker.transform.position - transform.position;
                toAttacker.y = 0f;
                if (toAttacker.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(toAttacker.normalized, Vector3.up);
            }

            Zaomeng.Systems.Combat.CombatTelemetryHUD.SetNextDamageKindOverride(Zaomeng.Systems.Combat.DamagePopupKind.SeeThroughOrFinisher);
            Health.TakeDamage(new DamageInfo(dmg, chestPos, transform.forward * -8f, attacker, heavy: true));
            // 必须在 TakeDamage 之后再调用 TriggerExecutedVictim，防止 NineHeavenV4AnimDriver.OnDamaged 把处决动画覆盖成普通 Hit；
            // 若本次处决直接击杀目标，则保留 Death 死亡动画不被覆盖。
            if (!IsDead && Health != null && Health.IsAlive)
            {
                var v4Driver = GetComponentInChildren<Zaomeng.Systems.NineHeavenV4AnimDriver>();
                if (v4Driver != null) v4Driver.TriggerExecutedVictim(1.45f);
            }
            Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnStaffImpact3A(chestPos, Vector3.up, 2);
            Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position);
            Zaomeng.Systems.Combat.CombatFeelJuice.TriggerStaggerBreak(chestPos, IsBoss);
            OnExecutionFinisherPerformed?.Invoke(this);
            Sfx.HeavyHit();
            Toast.Show($"破甲处决 · {DisplayName} 重创 -{Mathf.RoundToInt(dmg)}！", 1.8f);
            return true;
        }

        /// <summary>累加 Boss / 精英怪架势条（满值即破防并触发 StaggerKneelLoop 跪地处决窗口）。</summary>
        public void AddPostureDamage(float amount, string breakReason = "架势崩碎 · 处决窗口")
        {
            if (IsDead || IsStaggered || amount <= 0f) return;
            currentPosture += amount;
            lastPostureHitAt = Time.time;
            if (currentPosture >= maxPosture)
            {
                currentPosture = 0f;
                EnterStagger(IsBoss ? 3.8f : 2.8f, IsBoss ? 1.75f : 1.60f, breakReason);
            }
        }

        protected virtual void LateUpdate()
        {
            if (IsDead) return;
            float dt = Time.deltaTime;
            if (!IsStaggered && currentPosture > 0f && Time.time - lastPostureHitAt > 3.8f)
                currentPosture = Mathf.Max(0f, currentPosture - (maxPosture * 0.16f) * dt);

            // 无缝联动会话 A 新增的巨灵神 StaggerKneelLoop 动画状态（参数不存在时完全零报错）
            if (hasKneelBool && cachedEnemyAnimator != null)
                cachedEnemyAnimator.SetBool("StaggerKneelLoop", IsStaggered);

            // 零分配受击微闪衰减与定向微退缩复原（归零后清空 PropertyBlock 保留原材质自发光）
            if (hitFlashRemaining > 0f && cachedEnemyRenderers != null && hitFlashMpb != null)
            {
                hitFlashRemaining = Mathf.Max(0f, hitFlashRemaining - dt);
                if (hitFlashRemaining <= 0.001f)
                {
                    hitFlashRemaining = 0f;
                    for (int i = 0; i < cachedEnemyRenderers.Length; i++)
                    {
                        var r = cachedEnemyRenderers[i];
                        if (r == null) continue;
                        r.GetPropertyBlock(hitFlashMpb);
                        hitFlashMpb.SetColor(EmissionColorPropId, Color.black);
                        r.SetPropertyBlock(hitFlashMpb);
                    }
                }
                else
                {
                    float k = Mathf.Clamp01(hitFlashRemaining / 0.10f);
                    Color flashCol = new Color(0.75f * k, 0.42f * k, 0.14f * k, 1f);
                    for (int i = 0; i < cachedEnemyRenderers.Length; i++)
                    {
                        var r = cachedEnemyRenderers[i];
                        if (r == null) continue;
                        r.GetPropertyBlock(hitFlashMpb);
                        hitFlashMpb.SetColor(EmissionColorPropId, flashCol);
                        r.SetPropertyBlock(hitFlashMpb);
                    }
                }
            }
            if (flinchRemaining > 0f)
            {
                flinchRemaining = Mathf.Max(0f, flinchRemaining - dt);
                float k = Mathf.Sin(Mathf.Clamp01(flinchRemaining / 0.12f) * Mathf.PI);
                transform.localScale = new Vector3(
                    baseLocalScale.x * (1f + k * 0.045f),
                    baseLocalScale.y * (1f - k * 0.05f),
                    baseLocalScale.z * (1f + k * 0.045f));
                if (flinchRemaining <= 0.001f && !IsStaggered)
                    transform.localScale = baseLocalScale;
            }
            if (hitKnockbackVel.sqrMagnitude > 0.0025f)
            {
                Vector3 step = hitKnockbackVel * dt;
                Vector3 nextPos = transform.position + step;
                // 0-GC RaycastNonAlloc：严格排除自身 Collider 与角色碰撞体，只认真实墙体与可行走地面
                float stepDist = step.magnitude;
                bool blockedWall = false;
                if (stepDist > 0.001f)
                {
                    int wCount = Physics.RaycastNonAlloc(transform.position + Vector3.up * 0.9f, step / stepDist,
                        knockbackProbeHits, stepDist + 0.55f, ~0, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < wCount; i++)
                    {
                        var h = knockbackProbeHits[i];
                        if (h.transform == null || h.transform.IsChildOf(transform)) continue;
                        if (h.collider.GetComponentInParent<Damageable>() != null) continue;
                        if (h.normal.y < 0.55f) { blockedWall = true; break; }
                    }
                }
                bool hasGround = false;
                int gCount = Physics.RaycastNonAlloc(nextPos + Vector3.up * 0.9f, Vector3.down,
                    knockbackProbeHits, 2.6f, ~0, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < gCount; i++)
                {
                    var h = knockbackProbeHits[i];
                    if (h.transform == null || h.transform.IsChildOf(transform)) continue;
                    if (h.collider.GetComponentInParent<Damageable>() != null) continue;
                    if (h.normal.y >= 0.45f) { hasGround = true; break; }
                }

                if (!blockedWall && hasGround)
                    transform.position = nextPos;
                else
                    hitKnockbackVel = Vector3.zero;
                hitKnockbackVel *= Mathf.Exp(-11f * dt);
            }
            else
            {
                hitKnockbackVel = Vector3.zero;
            }
            if (telegraphRemaining > 0f)
            {
                if (IsStaggered)
                {
                    telegraphRemaining = 0f;
                }
                else
                {
                    telegraphRemaining = Mathf.Max(0f, telegraphRemaining - dt);
                    // 前摇蓄势期在非受击闪帧时施加 0-GC 兵刃/躯体寒光脉冲，让玩家肉眼清晰读招
                    if (hitFlashRemaining <= 0.001f && cachedEnemyRenderers != null && hitFlashMpb != null)
                    {
                        float p = 1f - Mathf.Clamp01(telegraphRemaining / Mathf.Max(0.05f, telegraphTotal));
                        float rim = Mathf.Sin(p * Mathf.PI) * (telegraphPerilous ? 0.48f : 0.34f);
                        Color em = telegraphPerilous
                            ? new Color(rim * 1.15f, rim * 0.22f, rim * 0.08f, 1f)
                            : new Color(rim * 1.0f, rim * 0.78f, rim * 0.28f, 1f);
                        for (int i = 0; i < cachedEnemyRenderers.Length; i++)
                        {
                            var r = cachedEnemyRenderers[i];
                            if (r == null) continue;
                            r.GetPropertyBlock(hitFlashMpb);
                            hitFlashMpb.SetColor(EmissionColorPropId, em);
                            r.SetPropertyBlock(hitFlashMpb);
                        }
                        telegraphGlowActive = true;
                    }
                }
            }
            else if (telegraphGlowActive && hitFlashRemaining <= 0.001f)
            {
                telegraphGlowActive = false;
                if (cachedEnemyRenderers != null && hitFlashMpb != null)
                {
                    for (int i = 0; i < cachedEnemyRenderers.Length; i++)
                    {
                        var r = cachedEnemyRenderers[i];
                        if (r == null) continue;
                        r.GetPropertyBlock(hitFlashMpb);
                        hitFlashMpb.SetColor(EmissionColorPropId, Color.black);
                        r.SetPropertyBlock(hitFlashMpb);
                    }
                }
            }
        }

        protected virtual void OnDamagedFeedback(DamageInfo info) { }

        protected void EnterStagger(float duration, float vulnMult, string reason)
        {
            CombatAttackTokenDirector.ReleaseToken(this);
            staggerUntil = Mathf.Max(staggerUntil, Time.time + duration);
            VulnerableMultiplier = Mathf.Max(1f, vulnMult);
            staggerLabel = reason ?? "破防";

            if (!enemyAnimChecked)
            {
                enemyAnimChecked = true;
                cachedEnemyAnimator = GetComponentInChildren<Animator>();
                if (cachedEnemyAnimator != null && cachedEnemyAnimator.runtimeAnimatorController != null)
                {
                    var ps = cachedEnemyAnimator.parameters;
                    for (int i = 0; i < ps.Length; i++)
                        if (ps[i].name == "StaggerKneelLoop" && ps[i].type == AnimatorControllerParameterType.Bool)
                            hasKneelBool = true;
                }
            }
            if (hasKneelBool && cachedEnemyAnimator != null)
                cachedEnemyAnimator.SetBool("StaggerKneelLoop", true);

            Sfx.HeavyHit();
            CombatEventBus.RaiseEnemyStaggered(monsterId, transform.position, staggerLabel);
            Toast.Show($"{DisplayName} · {staggerLabel}！", 1.8f);
        }

        /// <summary>供铜头铁臂完美弹反、机关破盾等外部系统触发破防硬直。</summary>
        public void ApplyExternalStagger(float duration, float vulnMult, string reason)
        {
            if (IsDead) return;
            EnterStagger(duration, vulnMult, reason);
        }

        void HandleDied(DamageInfo info)
        {
            if (IsDead) return;
            IsDead = true;
            IsEngaged = false;

            // 1. 上报任务系统与技能击杀统计
            SkillProgress.NotifyKill();
            QuestManager.NotifyEnemyKilled(monsterId);

            // 2. 掉落图鉴战利品与灵蕴
            SpawnBestiaryDrops();

            // 3. 广播全局战斗事件（供 NpcAutonomousAgent 等感知）
            Sfx.EnemyDeath(IsBoss || IsMiniBoss);
            CombatEventBus.RaiseEnemyDefeated(monsterId, DisplayName, transform.position, IsBoss || IsMiniBoss);

            OnMythEnemyDied(info);

            foreach (var col in GetComponentsInChildren<Collider>())
                if (col != null) col.enabled = false;
            Destroy(gameObject, IsBoss ? 4.0f : 2.2f);
        }

        protected virtual void OnMythEnemyDied(DamageInfo info) { }

        void SpawnBestiaryDrops()
        {
            Vector3 origin = transform.position + Vector3.up * 0.35f;
            if (Def != null && Def.drops != null)
            {
                for (int i = 0; i < Def.drops.Length; i++)
                {
                    var d = Def.drops[i];
                    if (d == null || d.itemId <= 0) continue;
                    if (Random.value <= d.chance)
                    {
                        int count = Random.Range(Mathf.Max(1, d.minCount), Mathf.Max(1, d.maxCount) + 1);
                        Vector3 off = new Vector3(Random.Range(-0.9f, 0.9f), 0f, Random.Range(-0.9f, 0.9f));
                        ItemPickup.Spawn(origin + off, d.itemId, count);
                    }
                }
            }

            int totalEssence = Def != null && Def.essenceReward > 0 ? Def.essenceReward : 20;
            int orbs = IsBoss ? 10 : (IsMiniBoss ? 5 : 2);
            int perOrb = Mathf.Max(1, totalEssence / orbs);
            for (int i = 0; i < orbs; i++)
            {
                Vector3 off = new Vector3(Random.Range(-1.1f, 1.1f), 0f, Random.Range(-1.1f, 1.1f));
                EssenceOrb.Spawn(origin + off, perOrb, InkGoldUI.GoldBright);
            }
        }

        protected void FaceTargetPlanar(Vector3 pos, float dt)
        {
            Vector3 d = pos - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.001f) return;
            Quaternion targetRot = Quaternion.LookRotation(d.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-turnSpeed * dt));
        }

        protected void MovePlanar(Vector3 delta)
        {
            if (cc != null && cc.enabled)
                cc.Move(delta);
            else
                transform.position += delta;
        }

        protected bool TryDealSphereHit(Vector3 center, float radius, float dmg, float knockback, bool heavy)
        {
            if (targetHealth == null || !targetHealth.IsAlive || targetPlayer == null) return false;
            float dist = Vector3.Distance(center, targetPlayer.position + Vector3.up * 0.9f);
            if (dist > radius + 0.55f) return false;

            Vector3 dir = targetPlayer.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = transform.forward;
            dir.Normalize();

            var info = new DamageInfo(dmg, targetPlayer.position + Vector3.up * 0.9f, dir * knockback, gameObject, heavy);
            targetHealth.TakeDamage(info);
            return true;
        }

        protected virtual void OnGUI()
        {
            if (!drawOwnHealthBar || IsDead || Health == null || !Health.IsAlive) return;
            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen) return;

            if (IsBoss || IsMiniBoss)
            {
                if (IsEngaged)
                {
                    if (Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback)
                    {
                        DrawBossTopBar();
                        if (!IsStaggered && telegraphRemaining > 0.01f) DrawTelegraphWarning();
                    }
                    if (IsStaggered) DrawExecutionPrompt();
                }
                return;
            }

            if (Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback && telegraphRemaining > 0.01f)
                DrawTelegraphWarning();

            if (cachedMainCam == null) cachedMainCam = Camera.main;
            var cam = cachedMainCam;
            if (cam == null) return;
            float dist = Vector3.Distance(cam.transform.position, transform.position);
            if (dist > 30f) return;

            Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * healthBarHeight);
            if (sp.z <= 0.1f) return;

            float s = InkGoldUI.FitScale;
            float w = 104f * s;
            float h = 7f * s;
            Rect r = new Rect(sp.x - w * 0.5f, Screen.height - sp.y, w, h);

            InkGoldUI.DrawSleekBar(r, Health.HealthPercent, 0f,
                new Color(0.56f, 0.16f, 0.13f, 0.94f), new Color(0.80f, 0.28f, 0.22f, 0.96f), InkGoldUI.KunlunCyanBorder);

            string topLabel = IsStaggered ? $"{DisplayName} [{staggerLabel}]" : DisplayName;
            InkGoldUI.DrawText(new Rect(r.x - 40f * s, r.y - 19f * s, w + 80f * s, 18f * s),
                topLabel, InkGoldUI.ScrollFont, Mathf.RoundToInt(13f * s),
                IsStaggered ? InkGoldUI.GoldBright : InkGoldUI.JadeWhite, TextAnchor.MiddleCenter, FontStyle.Normal, true);
        }

        void DrawBossTopBar()
        {
            float s = InkGoldUI.FitScale;
            float w = Mathf.Min(Screen.width * 0.52f, 640f * s);
            float x = (Screen.width - w) * 0.5f;
            float y = 20f * s;

            string heading = string.IsNullOrEmpty(Title) ? DisplayName : $"{Title} · {DisplayName}";
            if (IsStaggered) heading += $"  【{staggerLabel}】";

            // 宽幅水墨飞白底衬，确保亮云海背景上书法大字依然锐利醒目
            Rect titleBack = new Rect(x - 42f * s, y - 4f * s, w + 84f * s, 42f * s);
            InkGoldUI.DrawInkBrushBack(titleBack, new Color(0.022f, 0.032f, 0.038f, 0.84f));

            InkGoldUI.DrawText(new Rect(x, y, w, 34f * s), heading, InkGoldUI.BrushFont,
                Mathf.RoundToInt(29f * s), InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Normal, true);

            // 漆金锻造收尖长血条
            Rect barR = new Rect(x, y + 40f * s, w, 13f * s);
            InkGoldUI.DrawForgedBossBar(barR, Health.HealthPercent, 1f);

            // 极克制只狼式发丝架势条（紧贴血条下方 3px，临近破防泛暗琥珀金光）
            float posturePct = IsStaggered ? 1f : PosturePercent;
            if (posturePct > 0.01f)
            {
                Rect pBar = new Rect(x + w * 0.16f, barR.yMax + 2f * s, w * 0.68f, 3.2f * s);
                InkGoldUI.Fill(pBar, new Color(0.10f, 0.09f, 0.08f, 0.65f));
                Color pCol = IsStaggered
                    ? new Color(1.0f, 0.72f, 0.24f, 0.96f)
                    : Color.Lerp(new Color(0.84f, 0.78f, 0.62f, 0.85f), new Color(0.98f, 0.58f, 0.16f, 0.96f), posturePct);
                InkGoldUI.Fill(new Rect(pBar.x, pBar.y, pBar.width * posturePct, pBar.height), pCol);
            }

            if (IsBoss)
            {
                string phaseTxt = IsStaggered
                    ? "「 架势崩碎 · 近身按 G 或重击处决！ 」"
                    : (BossPhase >= 2 ? "「 二阶段 · 开山镇岳 」" : "「 一阶段 · 宣花镇门 」");
                float subW = 280f * s;
                Rect subBack = new Rect(x + (w - subW) * 0.5f, barR.yMax + 8f * s, subW, 24f * s);
                InkGoldUI.DrawInkBrushBack(subBack, new Color(0.022f, 0.032f, 0.038f, 0.82f));
                InkGoldUI.DrawText(subBack, phaseTxt,
                    InkGoldUI.ScrollFont, Mathf.RoundToInt(13.5f * s), IsStaggered ? InkGoldUI.GoldBright : InkGoldUI.JadeWhite, TextAnchor.MiddleCenter, FontStyle.Normal, true);
            }
        }

        void DrawExecutionPrompt()
        {
            if (targetPlayer == null) return;
            float dist = Vector3.Distance(targetPlayer.position, transform.position);
            if (dist > 6.5f) return;
            if (cachedMainCam == null) cachedMainCam = Camera.main;
            var cam = cachedMainCam;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(transform.position + Vector3.up * Mathf.Clamp(healthBarHeight * 0.52f, 1.15f, 2.6f));
            if (sp.z <= 0.2f) return;

            float s = InkGoldUI.FitScale;
            float pulse = 0.84f + 0.16f * Mathf.Sin(Time.unscaledTime * 11f);
            float sz = 34f * s * pulse;
            float cx = sp.x;
            float cy = Screen.height - sp.y;
            InkGoldUI.DrawCinnabarSeal(new Rect(cx - sz * 0.5f, cy - sz * 0.5f, sz, sz), "破", 0.96f);
            if (dist <= 4.8f)
            {
                string glyph = Zaomeng.UI3A.InputPromptAdapter.GetGlyph(Zaomeng.UI3A.GamePromptAction.InteractOrExecute);
                InkGoldUI.DrawText(new Rect(cx - 80f * s, cy + sz * 0.5f + 2f * s, 160f * s, 22f * s),
                    glyph + " 处决破甲", InkGoldUI.ScrollFont, Mathf.RoundToInt(13.5f * s),
                    InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, true);
            }
        }

        void DrawTelegraphWarning()
        {
            if (cachedMainCam == null) cachedMainCam = Camera.main;
            var cam = cachedMainCam;
            if (cam == null) return;
            Vector3 worldAnchor = transform.position + Vector3.up * Mathf.Clamp(healthBarHeight * 0.72f, 1.55f, 3.8f);
            Vector3 sp = cam.WorldToScreenPoint(worldAnchor);
            if (sp.z <= 0.2f || sp.z > 32f) return;

            float s = InkGoldUI.FitScale;
            float norm = Mathf.Clamp01(telegraphRemaining / Mathf.Max(0.05f, telegraphTotal));
            float pop = 1f + (1f - norm) * 0.22f;
            float alpha = Mathf.Clamp01(norm * 2.2f);
            float cx = sp.x;
            float cy = Screen.height - sp.y;

            if (telegraphPerilous)
            {
                float sz = 46f * s * pop;
                InkGoldUI.DrawInkBrushBack(new Rect(cx - sz * 0.85f, cy - sz * 0.62f, sz * 1.7f, sz * 1.24f),
                    new Color(0.14f, 0.02f, 0.015f, 0.72f * alpha));
                InkGoldUI.DrawText(new Rect(cx - sz, cy - sz * 0.65f, sz * 2f, sz * 1.3f), "危",
                    InkGoldUI.BrushFont, Mathf.RoundToInt(38f * s * pop),
                    new Color(0.98f, 0.24f, 0.16f, alpha), TextAnchor.MiddleCenter, FontStyle.Normal, true, alpha);
            }
            else
            {
                float sz = 28f * s * pop;
                InkGoldUI.DrawCinnabarSeal(new Rect(cx - sz * 0.5f, cy - sz * 0.5f, sz, sz), "闪", 0.85f * alpha);
            }
        }
    }
}
