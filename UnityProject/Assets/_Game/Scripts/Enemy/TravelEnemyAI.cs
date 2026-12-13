using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 跑图场景的敌人（小怪钦原与九重终局 Boss 巨灵神）：
    /// 待机/巡逻 → 追击 → 分化起手（近身猛啄 / 重砸 / 振翅罡风 / 远程元素羽弹 / 俯冲突袭）→ 收招 → 受击 → 死亡。
    /// 支持九重各自差异化的攻击动作与命中元素状态（普通伤/重击震荡/蚀灵/灼伤/冻伤/感电/棘毒/破甲/太阳金炎）。
    /// </summary>
    [RequireComponent(typeof(Motor3D))]
    public class TravelEnemyAI : MonoBehaviour
    {
        public enum State
        {
            Idle, Chase,
            Windup, AttackStrike,
            CastWindup, CastRelease,
            Recover, Hurt, Dead,
            DiveCharge, DiveStrike, DiveBrake
        }

        public enum AttackStyle
        {
            PeckLunge,      // 一重·云翼青钦原：疾扑前啄（普通伤）
            HeavyPeck,      // 二重·玄岩铁喙钦原：蓄力重啄震击（震荡减速+短硬直）
            FeatherShot,    // 三重·玉羽灵钦原：近身轻啄 + 中距双发青玉羽弹（蚀灵减蓝）
            FlamePeck,      // 四重·赤炎火钦原：烈焰猛啄带灼烧气浪（灼伤掉血）
            FrostShot,      // 五重·霜晶雪钦原：近身前啄 + 中距三发寒霜冰羽（冻伤/叠层冰封）
            VoltDive,       // 六重·紫电雷钦原：雷电蓄能后疾速扑刺（感电短暂麻痹）
            VenomBarrage,   // 七重·幽藤毒钦原：喷吐毒雾羽弹 + 近身啄击（棘毒流血+减速）
            WingGust,       // 八重·青琉护殿钦原：双翼猛拍前扫罡风波（破甲易伤+20%）
            SolarElite      // 九重·金乌神卫：金炎俯冲 + 三发日轮金羽（强力金炎灼伤）
        }

        public enum HitEffectKind
        {
            Physical,
            HeavyStagger,
            ManaDrain,
            Burn,
            Freeze,
            Shock,
            Poison,
            Sunder,
            SolarBurn
        }

        [Header("身份")]
        public string displayName = "钦原";
        [Tooltip("可选：策划数据怪物 ID（对齐 bestiary_nine_heaven.json，留空时按 Boss/小怪自动推断）")]
        public string monsterId = "";
        public bool isBoss = false;
        [Range(0, 8)] public int tierIndex = 0;

        public static event System.Action<string, TravelEnemyAI> AnyEnemyDefeated;

        public string ResolvedMonsterId => !string.IsNullOrEmpty(monsterId)
            ? monsterId
            : (isBoss ? "MON_JULINGSHEN_BOSS" : "MON_QINYUAN");

        public const string DefaultBossName = "巨灵神";
        public const string DefaultMinionName = "钦原";

        /// <summary>
        /// 规范化敌人显示名：兼容旧场景中已序列化的旧名称，确保玩家界面统一呈现《西游记》/《山海经》定稿名。
        /// </summary>
        public string ResolvedDisplayName => SanitizeDisplayName(displayName, isBoss);

        public static string SanitizeDisplayName(string raw, bool boss)
        {
            if (boss)
            {
                if (string.IsNullOrEmpty(raw) || raw.Contains("巫鹰") || raw.Contains("开明兽"))
                    return DefaultBossName;
                return raw;
            }
            if (string.IsNullOrEmpty(raw) || raw == "妖鸟" || raw == "乌鸦")
                return DefaultMinionName;
            if (raw.Contains("雏鸦")) return raw.Replace("雏鸦", DefaultMinionName);
            if (raw.Contains("乌鸦")) return raw.Replace("乌鸦", DefaultMinionName);
            if (raw.EndsWith("鸦")) return raw.Substring(0, raw.Length - 1) + DefaultMinionName;
            return raw;
        }

        [Header("差异化战斗风格")]
        public AttackStyle attackStyle = AttackStyle.PeckLunge;
        public HitEffectKind hitEffect = HitEffectKind.Physical;
        public Color elementColor = new Color(0.85f, 0.92f, 1.00f);

        [Header("感知")]
        public float detectRange = 14f;
        public float loseRange = 20f;
        public float attackRange = 2.4f;

        [Header("移动")]
        public float chaseSpeed = 3.6f;
        public float acceleration = 24f;

        [Header("攻击")]
        public float attackDamage = 8f;
        public float attackKnockback = 6f;
        public float windupTime = 0.42f;
        public float strikeTime = 0.26f;
        public float recoverTime = 0.6f;
        public float attackCooldown = 1.5f;
        public float attackRadius = 1.65f;
        public float attackForward = 1.25f;

        [Header("受击")]
        public float hurtTime = 0.25f;

        [Header("登场演出（Boss 用）")]
        public bool useEntrance = true;
        public float entranceRange = 18f;
        bool entranceDone;
        CameraFollow camFollow;

        [Header("灵活度（Boss）")]
        public float strafeAmount = 0.55f;
        float strafeDir = 1f;
        float nextStrafeFlip;
        float nextFootShake;

        [Header("阶段（Boss 血条分段）")]
        public int phase = 1;
        float baseChaseSpeed, baseAttackCd, baseDiveCd, baseFeatherCd;

        [Header("巡逻（小怪用）")]
        public bool canPatrol = true;
        public float patrolRadius = 6f;
        public float patrolSpeed = 1.5f;
        public float patrolPause = 2.2f;
        Vector3 spawnPos;
        Vector3 patrolTarget;
        float nextPatrolAt;
        bool hasPatrolTarget;

        [Header("重生（小怪用）")]
        public bool canRespawn = true;
        public float respawnDelay = 14f;
        bool respawning;

        [Header("Boss / 特殊妖鸟技能参数")]
        public float diveCooldown = 6.5f;
        public float diveMinRange = 4.6f;
        public float diveMaxRange = 13.5f;
        public float diveSpeed = 15f;
        public float diveDamage = 13f;
        public float featherCooldown = 4.2f;
        public float featherMinRange = 4.2f;
        public float featherMaxRange = 14f;
        public int featherCount = 3;
        public float featherDamage = 8f;
        public float summonHpPercent = 0.6f;
        public int summonCount = 2;
        public GameObject minionTemplate;

        public State Current { get; private set; }
        public Damageable Health { get; private set; }
        internal bool IsCombatEngaged => isActiveAndEnabled && Health != null && Health.IsAlive
            && (entering || ((!isBoss || !useEntrance || entranceDone) && Current != State.Idle && Current != State.Dead));

        static readonly List<TravelEnemyAI> activeEnemies = new List<TravelEnemyAI>();
        internal static IReadOnlyList<TravelEnemyAI> ActiveEnemies => activeEnemies;

        Motor3D motor;
        Animator anim;
        Transform visual;
        Transform target;
        Damageable targetHealth;

        float stateUntil;
        float nextAttackAt;
        Vector3 desiredPlanar;

        float stateStart;
        public float StateProgress => Mathf.InverseLerp(stateStart, stateUntil, Time.time);
        public Vector3 FacingForwardWorld => visual != null ? visual.forward : transform.forward;
        public bool IsHeavySwing => attackStyle == AttackStyle.HeavyPeck || attackStyle == AttackStyle.WingGust || isBoss;

        const float DiveFlightTime = 0.42f;
        Vector3 diveDirection;
        float diveRemaining;
        bool diveHit, entering, strikeDealt, castFired;
        Vector3 pendingCastDir;

        float nextDiveAt;
        float nextFeatherAt;
        bool summoned;
        float nextToastAt;

        void Awake()
        {
            motor = GetComponent<Motor3D>();
            anim = GetComponentInChildren<Animator>();
            Health = GetComponent<Damageable>();
            visual = anim != null ? anim.transform : transform;

            if (Health != null)
            {
                Health.Damaged += OnDamaged;
                Health.Died += OnDied;
            }
            spawnPos = transform.position;
            camFollow = FindObjectOfType<CameraFollow>();
            baseChaseSpeed = chaseSpeed;
            baseAttackCd = attackCooldown;
            baseDiveCd = diveCooldown;
            baseFeatherCd = featherCooldown;

            if (isBoss && useEntrance) HideForEntrance();
        }

        void OnEnable()
        {
            activeEnemies.Add(this);
        }

        void OnDisable()
        {
            activeEnemies.Remove(this);
        }

        void Start()
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null)
            {
                var tc = FindObjectOfType<TravelController>();
                if (tc != null) player = tc.gameObject;
            }
            if (player != null)
            {
                target = player.transform;
                targetHealth = player.GetComponent<Damageable>();
            }
        }

        void OnDestroy()
        {
            if (Health != null)
            {
                Health.Damaged -= OnDamaged;
                Health.Died -= OnDied;
            }
        }

        void OnDamaged(DamageInfo info)
        {
            if (Health == null || !Health.IsAlive) return;
            if (Current == State.DiveStrike) motor.SetPlanar(Vector3.zero);
            motor.AddImpulse(new Vector3(info.knockback.x, 0f, info.knockback.z));
            SetState(State.Hurt, hurtTime);
        }

        void OnDied(DamageInfo info)
        {
            SkillProgress.NotifyKill();
            AnyEnemyDefeated?.Invoke(ResolvedMonsterId, this);
            Sfx.EnemyDeath(isBoss);

            if (isBoss)
            {
                int[] bossDrops = { 12, 22, 32, 2, 2, 91 };
                foreach (int id in bossDrops) ItemPickup.Spawn(transform.position, id, 1);
            }
            else
            {
                float roll = Random.value;
                if (roll < 0.20f) ItemPickup.Spawn(transform.position, 1, 1);
                else if (roll < 0.34f) ItemPickup.Spawn(transform.position, 2, 1);
                else if (roll < 0.45f) ItemPickup.Spawn(transform.position, 91, 1);
                else if (roll < 0.48f) ItemPickup.Spawn(transform.position, 11, 1);
            }

            int orbs = isBoss ? 8 : Random.Range(1, 3);
            int per = isBoss ? 25 : 7 + tierIndex * 2;
            for (int i = 0; i < orbs; i++)
            {
                Vector3 off = new Vector3(Random.Range(-0.6f, 0.6f), 0f, Random.Range(-0.6f, 0.6f));
                EssenceOrb.Spawn(transform.position + off, per, new Color(1f, 0.85f, 0.35f));
            }
            SetState(State.Dead, 999f);
            motor.SetPlanar(Vector3.zero);
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            if (anim != null) anim.speed = 0.35f;

            if (canRespawn && !isBoss)
                StartCoroutine(RespawnRoutine());
            else
                Destroy(gameObject, 3f);
            StartCoroutine(SinkRoutine());
        }

        void SetVisible(bool on)
        {
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = on;
        }

        void HideForEntrance()
        {
            entranceDone = false;
            SetVisible(false);
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            if (motor != null) motor.enabled = false;
        }

        System.Collections.IEnumerator EntranceRoutine()
        {
            if (entranceDone) yield break;
            entranceDone = true;
            entering = true;

            Vector3 ground = transform.position;
            transform.position = ground + Vector3.up * 26f;
            SetVisible(true);

            float t = 0f, dur = 0.75f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                float y = Mathf.Lerp(26f, 0f, k * k);
                transform.position = ground + Vector3.up * y;
                yield return null;
            }

            transform.position = ground;
            Vfx.RingBurst(ground + Vector3.up * 0.2f, 1.2f, 7.5f, new Color(1f, 0.6f, 0.25f, 1f), 0.7f, true);
            Vfx.RingBurst(ground + Vector3.up * 1.0f, 2.0f, 9f, new Color(1f, 0.35f, 0.2f, 0.8f), 0.6f, true);
            if (camFollow != null) camFollow.Shake(0.65f, 0.5f);
            Sfx.Ultimate();
            Toast.Show($"{ResolvedDisplayName} 降 临", 2.2f);

            var col = GetComponent<Collider>();
            if (col != null) col.enabled = true;
            if (motor != null) motor.enabled = true;

            entering = false;
            SetState(State.Idle, 999f);
        }

        void CheckPhase()
        {
            float hp = Health.HealthPercent;
            int want = hp > 0.66f ? 1 : (hp > 0.33f ? 2 : 3);
            if (want <= phase) return;

            phase = want;
            chaseSpeed = baseChaseSpeed + 0.45f * (phase - 1);
            attackCooldown = baseAttackCd * Mathf.Pow(0.82f, phase - 1);
            diveCooldown = baseDiveCd * Mathf.Pow(0.8f, phase - 1);
            featherCooldown = baseFeatherCd * Mathf.Pow(0.82f, phase - 1);

            Vfx.RingBurst(transform.position + Vector3.up * 1.5f, 1.5f, 8f, new Color(1f, 0.3f, 0.15f, 1f), 0.6f, true);
            if (camFollow != null) camFollow.Shake(0.4f, 0.35f);
            Sfx.Ultimate();
            string bossName = ResolvedDisplayName;
            Toast.Show(phase == 2 ? $"{bossName}震怒：攻势变猛" : $"{bossName}暴怒：全力进攻！", 2f);
        }

        System.Collections.IEnumerator RespawnRoutine()
        {
            if (respawning) yield break;
            respawning = true;

            yield return new WaitForSeconds(1.6f);

            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            transform.position = spawnPos;
            yield return new WaitForSeconds(Mathf.Max(0.5f, respawnDelay - 1.6f));

            transform.position = spawnPos;
            if (Health != null) Health.ResetHealth();
            if (anim != null) anim.speed = 1f;
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = true;
            if (col != null) col.enabled = true;
            if (cc != null) cc.enabled = true;

            SetState(State.Idle, 999f);
            nextPatrolAt = Time.time + Random.Range(0.3f, 1.5f);
            hasPatrolTarget = false;

            Vfx.RingBurst(spawnPos + Vector3.up * 0.2f, 0.4f, 1.6f, elementColor, 0.4f, true);
            respawning = false;
        }

        System.Collections.IEnumerator SinkRoutine()
        {
            float t = 0f;
            Vector3 p0 = transform.position;
            while (t < 0.8f)
            {
                t += Time.deltaTime;
                transform.position = p0 + Vector3.down * (t * 0.9f);
                yield return null;
            }
        }

        void SetState(State s, float duration)
        {
            stateStart = Time.time;
            Current = s;
            stateUntil = Time.time + duration;
        }

        bool HasRangedCastStyle()
        {
            return attackStyle == AttackStyle.FeatherShot
                || attackStyle == AttackStyle.FrostShot
                || attackStyle == AttackStyle.VenomBarrage
                || attackStyle == AttackStyle.SolarElite;
        }

        bool HasDiveStyle()
        {
            return isBoss || attackStyle == AttackStyle.VoltDive || attackStyle == AttackStyle.SolarElite;
        }

        void Update()
        {
            if (Time.timeScale <= 0.001f || InkGoldUI.IsAnyModalOpen) return;
            if (Current == State.Dead) { motor.Tick(Time.deltaTime); return; }
            if (target == null) { motor.Tick(Time.deltaTime); return; }
            if (Health != null && !Health.IsAlive) return;

            float dt = Time.deltaTime;

            if (isBoss && useEntrance && !entranceDone)
            {
                float dEntrance = Vector3.Distance(target.position, transform.position);
                if (dEntrance <= entranceRange) StartCoroutine(EntranceRoutine());
                return;
            }

            if (entering) return;
            if (isBoss && Health != null) CheckPhase();

            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            switch (Current)
            {
                case State.Idle:
                    if (dist < detectRange)
                    {
                        hasPatrolTarget = false;
                        SetState(State.Chase, 999f);
                        break;
                    }

                    if (canPatrol && !isBoss)
                    {
                        if (!hasPatrolTarget && Time.time >= nextPatrolAt)
                        {
                            Vector2 r = Random.insideUnitCircle * patrolRadius;
                            Vector3 cand = spawnPos + new Vector3(r.x, 0f, r.y);
                            RaycastHit hit;
                            if (Physics.Raycast(cand + Vector3.up * 6f, Vector3.down, out hit, 14f, ~0, QueryTriggerInteraction.Ignore))
                            {
                                patrolTarget = hit.point;
                                hasPatrolTarget = true;
                            }
                            else nextPatrolAt = Time.time + 1f;
                        }

                        if (hasPatrolTarget)
                        {
                            Vector3 toPatrol = patrolTarget - transform.position;
                            toPatrol.y = 0f;
                            if (toPatrol.magnitude < 0.6f)
                            {
                                hasPatrolTarget = false;
                                nextPatrolAt = Time.time + patrolPause;
                                desiredPlanar = Vector3.zero;
                            }
                            else
                            {
                                desiredPlanar = toPatrol.normalized * patrolSpeed;
                                Face(toPatrol, dt);
                            }
                        }
                        else desiredPlanar = Vector3.zero;
                    }
                    else desiredPlanar = Vector3.zero;
                    break;

                case State.Chase:
                    if (dist > loseRange) { SetState(State.Idle, 999f); break; }

                    if (isBoss && !summoned && Health != null && Health.HealthPercent <= summonHpPercent)
                    {
                        summoned = true;
                        StartCoroutine(SummonRoutine());
                        SetState(State.Recover, 0.8f);
                        break;
                    }

                    // 俯冲突袭（Boss / 第6重紫电雷钦原 / 第9重金乌神卫）
                    if (HasDiveStyle() && Time.time >= nextDiveAt && dist >= diveMinRange && dist <= diveMaxRange)
                    {
                        float cd = isBoss ? diveCooldown : Mathf.Max(4.2f, diveCooldown);
                        nextDiveAt = Time.time + cd;
                        diveDirection = toTarget.normalized;
                        diveHit = false;
                        diveRemaining = DiveFlightTime;
                        motor.SetPlanar(Vector3.zero);
                        desiredPlanar = Vector3.zero;
                        SetState(State.DiveCharge, 0.42f);
                        Vector3 mark = transform.position + diveDirection * ((isBoss ? diveSpeed : 11.5f) * DiveFlightTime);
                        Color ringCol = isBoss ? new Color(1f, 0.18f, 0.1f, 0.9f) : new Color(elementColor.r, elementColor.g, elementColor.b, 0.9f);
                        Vfx.RingBurst(mark + Vector3.up * 0.05f, 0.7f, 2.2f, ringCol, 0.42f, true);
                        break;
                    }

                    // 远程元素羽弹（Boss / 第3重玉羽 / 第5重寒霜 / 第7重毒雾 / 第9重金乌）
                    if (isBoss && Time.time >= nextFeatherAt && dist >= featherMinRange && dist <= featherMaxRange)
                    {
                        nextFeatherAt = Time.time + featherCooldown;
                        StartCoroutine(FeatherRoutine(toTarget.normalized));
                        SetState(State.Recover, 0.7f);
                        break;
                    }
                    else if (!isBoss && HasRangedCastStyle() && Time.time >= nextFeatherAt
                             && dist >= Mathf.Max(attackRange + 0.9f, featherMinRange) && dist <= featherMaxRange)
                    {
                        nextFeatherAt = Time.time + featherCooldown;
                        pendingCastDir = toTarget.sqrMagnitude > 1e-4f ? toTarget.normalized : transform.forward;
                        castFired = false;
                        motor.SetPlanar(Vector3.zero);
                        desiredPlanar = Vector3.zero;
                        Vfx.RingBurst(transform.position + Vector3.up * 1.15f, 0.45f, 1.55f, elementColor, 0.38f, false);
                        SetState(State.CastWindup, 0.42f);
                        break;
                    }

                    // 近身猛啄 / 重砸 / 罡风斩
                    if (dist <= attackRange && Time.time >= nextAttackAt)
                    {
                        strikeDealt = false;
                        float wDur = attackStyle == AttackStyle.HeavyPeck ? Mathf.Max(windupTime, 0.54f) : windupTime;
                        Vfx.RingBurst(transform.position + Vector3.up * 0.9f, 0.35f, 1.15f, elementColor, Mathf.Min(0.38f, wDur), false);
                        SetState(State.Windup, wDur);
                        break;
                    }

                    Vector3 dirIn = dist > 1e-4f ? toTarget / dist : transform.forward;
                    if (Time.time >= nextStrafeFlip)
                    {
                        nextStrafeFlip = Time.time + Random.Range(1.2f, 2.6f);
                        strafeDir = Random.value > 0.5f ? 1f : -1f;
                    }
                    Vector3 lateral = Vector3.Cross(Vector3.up, dirIn) * strafeDir;
                    float amt = isBoss ? strafeAmount : 0.28f;
                    float strafeScale = dist > attackRange + 1.5f ? amt : amt * 0.25f;
                    desiredPlanar = (dirIn + lateral * strafeScale).normalized * chaseSpeed;
                    Face(toTarget, dt);

                    if (isBoss && camFollow != null && dist < 20f && Time.time >= nextFootShake)
                    {
                        nextFootShake = Time.time + 0.55f;
                        camFollow.Shake(0.06f, 0.09f);
                    }
                    break;

                case State.Windup:
                    desiredPlanar = Vector3.zero;
                    Face(toTarget, dt);
                    if (Time.time >= stateUntil)
                    {
                        strikeDealt = false;
                        Vector3 fwd = dist > 1e-4f ? toTarget.normalized : FacingForwardWorld;
                        float lungeVel = attackStyle == AttackStyle.HeavyPeck ? 4.8f
                            : (attackStyle == AttackStyle.WingGust ? 3.2f : 5.6f);
                        if (!isBoss) motor.AddImpulse(new Vector3(fwd.x, 0f, fwd.z) * lungeVel);
                        SetState(State.AttackStrike, Mathf.Max(0.18f, strikeTime));
                    }
                    break;

                case State.AttackStrike:
                    desiredPlanar = Vector3.zero;
                    if (!strikeDealt && StateProgress >= 0.26f)
                    {
                        strikeDealt = true;
                        DoAttack();
                    }
                    if (Time.time >= stateUntil)
                    {
                        if (!strikeDealt) { strikeDealt = true; DoAttack(); }
                        SetState(State.Recover, recoverTime);
                    }
                    break;

                case State.CastWindup:
                    desiredPlanar = Vector3.zero;
                    if (dist > 1e-4f) pendingCastDir = toTarget.normalized;
                    Face(pendingCastDir, dt);
                    if (Time.time >= stateUntil)
                    {
                        castFired = false;
                        SetState(State.CastRelease, 0.26f);
                    }
                    break;

                case State.CastRelease:
                    desiredPlanar = Vector3.zero;
                    if (!castFired && StateProgress >= 0.22f)
                    {
                        castFired = true;
                        FireTierProjectiles(pendingCastDir);
                    }
                    if (Time.time >= stateUntil)
                    {
                        if (!castFired) { castFired = true; FireTierProjectiles(pendingCastDir); }
                        SetState(State.Recover, Mathf.Max(0.45f, recoverTime * 0.85f));
                    }
                    break;

                case State.DiveCharge:
                    desiredPlanar = Vector3.zero;
                    Face(diveDirection, dt);
                    if (Time.time >= stateUntil) SetState(State.DiveStrike, DiveFlightTime);
                    break;

                case State.DiveStrike:
                    Vector3 from = transform.position;
                    float travelTime = Mathf.Min(dt, diveRemaining);
                    float dSpd = isBoss ? diveSpeed : 11.5f;
                    motor.SetPlanar(diveDirection * dSpd * (travelTime / Mathf.Max(dt, 0.00001f)));
                    motor.Tick(dt);
                    CheckDiveHit(from, transform.position);
                    diveRemaining -= travelTime;
                    if (diveRemaining <= 0f)
                    {
                        motor.SetPlanar(Vector3.zero);
                        SetState(State.DiveBrake, 0.36f);
                    }
                    return;

                case State.DiveBrake:
                    desiredPlanar = Vector3.zero;
                    if (Time.time >= stateUntil) SetState(State.Chase, 999f);
                    break;

                case State.Recover:
                    desiredPlanar = Vector3.zero;
                    if (Time.time >= stateUntil)
                    {
                        nextAttackAt = Time.time + attackCooldown;
                        SetState(State.Chase, 999f);
                    }
                    break;

                case State.Hurt:
                    desiredPlanar = Vector3.zero;
                    if (Time.time >= stateUntil) SetState(State.Chase, 999f);
                    break;
            }

            Vector3 cur = motor.Planar;
            Vector3 next = Vector3.MoveTowards(cur, desiredPlanar, acceleration * dt);
            motor.SetPlanar(next);

            if (anim != null)
            {
                float sp = new Vector3(next.x, 0f, next.z).magnitude;
                anim.SetFloat("Speed", Mathf.Clamp01(sp / Mathf.Max(0.1f, chaseSpeed)));
                anim.SetBool("InAir", false);
                anim.speed = sp > 0.2f ? Mathf.Clamp(sp / 3f, 0.8f, 1.6f) : 1f;
            }

            motor.Tick(dt);
        }

        void Face(Vector3 dir, float dt)
        {
            if (visual == null) return;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            Quaternion want = Quaternion.LookRotation(dir.normalized, Vector3.up);
            visual.rotation = Quaternion.Slerp(visual.rotation, want, 1f - Mathf.Exp(-12f * dt));
        }

        void CheckDiveHit(Vector3 from, Vector3 to)
        {
            if (diveHit || targetHealth == null) return;
            Vector3 offset = Vector3.up + diveDirection * (isBoss ? 1.4f : 0.9f);
            float rad = isBoss ? 1.8f : 1.15f;
            foreach (var collider in Physics.OverlapCapsule(from + offset, to + offset, rad,
                         ~0, QueryTriggerInteraction.Ignore))
            {
                if (collider.GetComponentInParent<Damageable>() != targetHealth) continue;
                diveHit = true;
                float dmg = isBoss ? diveDamage : Mathf.Max(attackDamage * 1.15f, diveDamage);
                Vector3 hitPt = target.position + Vector3.up * 0.9f;
                targetHealth.TakeDamage(new DamageInfo(dmg, hitPt, diveDirection * (isBoss ? 10f : 6.5f), gameObject, isBoss));
                Vfx.HitSpark(hitPt, elementColor, 8, 4.5f);
                Vfx.RingBurst(hitPt, 0.3f, 1.8f, elementColor, 0.3f, true);
                ApplyHitEffect(targetHealth, hitPt, diveDirection);
                break;
            }
        }

        void FireTierProjectiles(Vector3 dir)
        {
            if (dir.sqrMagnitude < 1e-4f) dir = FacingForwardWorld;
            dir.y = 0f;
            dir.Normalize();

            Vector3 origin = transform.position + Vector3.up * 1.05f + dir * 0.85f;
            int cnt = attackStyle == AttackStyle.FeatherShot ? 2
                    : (attackStyle == AttackStyle.VenomBarrage ? 2 : 3);
            float spread = cnt == 2 ? 12f : 16f;
            float spd = attackStyle == AttackStyle.FrostShot ? 13.5f
                      : (attackStyle == AttackStyle.SolarElite ? 16.5f : 14f);
            float dmg = featherDamage > 0.5f ? featherDamage : Mathf.Max(6f, attackDamage * 0.85f);

            Vfx.SlashArc(transform.position + Vector3.up * 0.25f, dir, elementColor, 1.3f, 0.24f);
            for (int i = 0; i < cnt; i++)
            {
                float ang = (i - (cnt - 1) * 0.5f) * spread;
                Vector3 d = Quaternion.Euler(0f, ang, 0f) * dir;
                EnemyProjectile.Spawn(origin, d, gameObject, spd, dmg, elementColor, 0.21f, ApplyHitEffect);
            }
        }

        System.Collections.IEnumerator FeatherRoutine(Vector3 dir)
        {
            Face(dir, 0.2f);
            for (int i = 0; i < 3; i++)
            {
                Vfx.RingBurst(transform.position + Vector3.up * 1.8f, 0.6f, 2.0f,
                              new Color(1f, 0.25f, 0.15f, 0.8f), 0.3f, false);
                yield return new WaitForSeconds(0.12f);
            }

            Vector3 origin = transform.position + Vector3.up * (isBoss ? 1.9f : 1.0f) + dir * 0.9f;
            for (int i = 0; i < featherCount; i++)
            {
                float ang = (i - (featherCount - 1) * 0.5f) * 14f;
                Vector3 d = Quaternion.Euler(0f, ang, 0f) * dir;
                EnemyProjectile.Spawn(origin, d, gameObject, 15f, featherDamage,
                                      new Color(1f, 0.35f, 0.25f), isBoss ? 0.28f : 0.2f, ApplyHitEffect);
            }
            yield return new WaitForSeconds(0.15f);
        }

        System.Collections.IEnumerator SummonRoutine()
        {
            yield return new WaitForSeconds(0.35f);
            for (int i = 0; i < summonCount; i++)
            {
                if (minionTemplate == null) break;
                float ang = (i - (summonCount - 1) * 0.5f) * 70f;
                Vector3 offset = Quaternion.Euler(0f, ang, 0f) * Vector3.forward * 4f;
                var go = Instantiate(minionTemplate, transform.position + offset + Vector3.up * 0.1f, Quaternion.identity);
                go.name = "召唤·金顶钦原";
                var summonedAi = go.GetComponent<TravelEnemyAI>();
                if (summonedAi != null) summonedAi.displayName = "金顶钦原";
                go.SetActive(true);
            }
        }

        void DoAttack()
        {
            Vector3 dir = FacingForwardWorld;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector3.back;
            dir.Normalize();

            float rad = attackStyle == AttackStyle.WingGust ? Mathf.Max(attackRadius, 2.45f) : attackRadius;
            float fwd = attackForward;
            Vector3 center = transform.position + Vector3.up * 0.95f + dir * fwd;

            if (!isBoss)
            {
                Vfx.SlashArc(transform.position + Vector3.up * 0.1f, dir, elementColor, rad * 0.92f, 0.24f);
                if (attackStyle == AttackStyle.FlamePeck || attackStyle == AttackStyle.SolarElite)
                    Vfx.RingBurst(center, 0.35f, rad * 1.15f, elementColor, 0.30f, true);
            }

            var cols = Physics.OverlapSphere(center, rad, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < cols.Length; i++)
            {
                var d = cols[i].GetComponentInParent<Damageable>();
                if (d == null || d == Health) continue;
                if (d.GetComponent<TravelEnemyAI>() != null) continue;
                Vector3 point = d.transform.position + Vector3.up * 1.0f;
                float kb = attackStyle == AttackStyle.WingGust ? attackKnockback * 1.35f : attackKnockback;
                bool heavy = isBoss || attackStyle == AttackStyle.HeavyPeck || attackStyle == AttackStyle.WingGust;
                d.TakeDamage(new DamageInfo(attackDamage, point, dir * kb, gameObject, heavy));
                Vfx.HitSpark(point, elementColor, heavy ? 9 : 6, 4.2f);
                ApplyHitEffect(d, point, dir);
                break;
            }
        }

        RealmStatus EnsureVictimStatus(Damageable victim)
        {
            if (victim == null) return null;
            var status = victim.GetComponent<RealmStatus>();
            if (status == null) status = victim.gameObject.AddComponent<RealmStatus>();
            if (status.ApplyDamage == null)
            {
                GameObject src = gameObject;
                status.ApplyDamage = amount =>
                {
                    if (victim != null && victim.IsAlive)
                    {
                        victim.TakeDamage(new DamageInfo(
                            amount,
                            victim.transform.position + Vector3.up * 0.9f,
                            Vector3.zero,
                            src != null ? src : null,
                            false,
                            true));
                    }
                };
            }
            return status;
        }

        void ShowHitToast(string msg)
        {
            if (Time.time < nextToastAt) return;
            nextToastAt = Time.time + 1.8f;
            Toast.Show(msg, 1.4f);
        }

        void ApplyHitEffect(Damageable victim, Vector3 hitPoint, Vector3 dir)
        {
            if (victim == null || !victim.IsAlive) return;
            if (hitEffect == HitEffectKind.Physical) return;

            var status = EnsureVictimStatus(victim);
            var ctrl = victim.GetComponent<TravelController>();

            switch (hitEffect)
            {
                case HitEffectKind.HeavyStagger:
                    status.Apply(StatusType.Fall, 1, 2.0f, 0f, 0.80f, displayName);
                    if (ctrl != null) ctrl.FreezeMovement(0.38f, 3.5f);
                    ShowHitToast("【重喙震击】硬直减速");
                    break;

                case HitEffectKind.ManaDrain:
                    status.Apply(StatusType.ManaDrain, 1, 2.2f, 0f, 0.88f, displayName);
                    var mp = victim.GetComponent<ManaPool>();
                    float drained = mp != null ? mp.Drain(10f) : 0f;
                    ShowHitToast(drained > 0.5f ? $"【蚀灵羽】法力 -{Mathf.RoundToInt(drained)}" : "【灵压侵袭】");
                    break;

                case HitEffectKind.Burn:
                    status.Apply(StatusType.Burn, 1, 4.0f, 3.5f, 0.94f, displayName);
                    Vfx.FireTrail(hitPoint, new Color(1f, 0.42f, 0.12f), 4);
                    ShowHitToast("【赤焰灼伤】持续燃烧");
                    break;

                case HitEffectKind.Freeze:
                    status.Apply(StatusType.Freeze, 1, 3.4f, 1.5f, 0.68f, displayName);
                    if (status.TryGet(StatusType.Freeze, out var frz) && frz.stacks >= 2 && ctrl != null)
                    {
                        if (ctrl.FreezeMovement(0.75f, 3.5f))
                            ShowHitToast("【寒霜凝结】叠层冰封 0.8s");
                    }
                    else
                    {
                        ShowHitToast("【霜雪冻伤】移速降低");
                    }
                    break;

                case HitEffectKind.Shock:
                    status.Apply(StatusType.Shock, 1, 2.2f, 2.0f, 0.78f, displayName);
                    bool rooted = ctrl != null && ctrl.FreezeMovement(0.60f, 3.5f);
                    ShowHitToast(rooted ? "【紫电麻痹】短暂定身" : "【雷霆感电】");
                    break;

                case HitEffectKind.Poison:
                    status.Apply(StatusType.Entangle, 1, 3.6f, 3.0f, 0.76f, displayName);
                    ShowHitToast("【幽藤毒瘴】持续中毒");
                    break;

                case HitEffectKind.Sunder:
                    status.Apply(StatusType.Sunder, 1, 4.2f, 0f, 0.90f, displayName);
                    ShowHitToast("【罡风破甲】承伤 +20%");
                    break;

                case HitEffectKind.SolarBurn:
                    status.Apply(StatusType.Burn, 1, 4.2f, 5.0f, 0.90f, displayName);
                    Vfx.FireTrail(hitPoint, new Color(1f, 0.78f, 0.22f), 5);
                    ShowHitToast("【金乌烈阳】神焰灼烧");
                    break;
            }
        }
    }
}
