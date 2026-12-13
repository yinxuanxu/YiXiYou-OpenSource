using UnityEngine;
using Zaomeng.Systems.Combat;

namespace Zaomeng.Systems.AI
{
    /// <summary>
    /// 通用石傀 & 天兵近战 AI（按 bestiary_nine_heaven.json 的 aiArchetype 自动切换手感）：
    /// - MeleeGrunt / MeleeHeavy / MeleeMidChain（古道石傀 / 炎岩傀 / 寒岩傀 / 雷纹石傀）：
    ///   沉稳劈砸与横扫，自带石甲/冰甲，蓄力重击破甲触发长硬直；
    /// - CelestialSoldier / CelestialElite（第 7–8 重巡阶天兵 / 金甲仙卫）：
    ///   正面举盾减伤（重击破盾）+ 长戟突刺 / 重戈二连斜劈，纪律分明，显著区分于下三重野怪。
    /// </summary>
    public sealed class GuardianMeleeAI : MythEnemyBase
    {
        enum Archetype { StoneGrunt, StoneHeavy, ThunderChain, CelestialSoldier, CelestialElite }
        enum ActionState { Idle, Chase, GuardStance, Telegraph, Strike, ComboSecond, Recover }

        [Header("可选替换特效 Prefab（留空使用柔边粒子与弧形盾光占位）")]
        public GameObject customVfxPrefab;
        public GameObject customShieldVfxPrefab;

        [Header("近战基础节奏")]
        public float attackRange = 2.8f;
        public float attackCooldown = 1.65f;

        Archetype archetype = Archetype.StoneGrunt;
        ActionState actionState = ActionState.Idle;
        float stateTimer;
        float nextAttackAt;
        int attackVariant;
        int armorPoise = 3;
        bool isGuarding;
        bool strikeHitDealt;
        bool secondHitDealt;
        Vector3 lungeDir;
        GameObject shieldAuraGo;
        static Texture2D shieldArcTex;

        // 第六夜升级：真物理长戟/石刀逐帧胶囊体扫掠判定 + 近身压迫侧步绕行 + 举盾反刺节奏
        NineHeavenV4WeaponTrail cachedWeaponTrail;
        float nextTrailResolveAt;
        bool bladeSweepPrimed;
        Vector3 prevBladeBaseWS;
        Vector3 prevBladeTipWS;
        bool strikeVfxFired;
        bool secondVfxFired;
        float strafeSign = 1f;
        float nextStrafeFlipAt;

        protected override void Awake()
        {
            if (string.IsNullOrEmpty(monsterId))
                monsterId = "MON_STONE_CONSTRUCT";
            base.Awake();
            ResolveArchetype();
        }

        void ResolveArchetype()
        {
            string arch = Def != null ? Def.GetExt("aiArchetype") : "";
            switch (arch)
            {
                case "MeleeHeavy":
                    archetype = Archetype.StoneHeavy;
                    attackRange = 3.1f;
                    attackCooldown = 2.1f;
                    armorPoise = 4;
                    break;
                case "MeleeMidChain":
                    archetype = Archetype.ThunderChain;
                    attackRange = 3.2f;
                    attackCooldown = 1.55f;
                    armorPoise = 3;
                    break;
                case "CelestialSoldier":
                    archetype = Archetype.CelestialSoldier;
                    attackRange = 3.3f;
                    attackCooldown = 1.45f;
                    armorPoise = 3;
                    break;
                case "CelestialElite":
                    archetype = Archetype.CelestialElite;
                    attackRange = 3.7f;
                    attackCooldown = 1.75f;
                    armorPoise = 5;
                    break;
                default:
                    archetype = Archetype.StoneGrunt;
                    attackRange = 2.7f;
                    attackCooldown = 1.7f;
                    armorPoise = 3;
                    break;
            }
        }

        bool IsCelestial => archetype == Archetype.CelestialSoldier || archetype == Archetype.CelestialElite;

        Color GetAccentColor()
        {
            if (monsterId == "MON_FLAME_CONSTRUCT") return new Color(0.86f, 0.36f, 0.22f, 0.85f);
            if (monsterId == "MON_FROST_CONSTRUCT") return new Color(0.56f, 0.80f, 0.92f, 0.85f);
            if (monsterId == "MON_THUNDER_CONSTRUCT") return new Color(0.66f, 0.78f, 0.98f, 0.88f);
            if (IsCelestial) return InkGoldUI.GoldBright;
            return InkGoldUI.KunlunCyan;
        }

        protected override void OnBeforeDamageEvaluated(ref DamageInfo info)
        {
            // 天兵正面举盾减伤，重击破盾触发硬直
            if (isGuarding && info.source != null)
            {
                Vector3 toAttacker = info.source.transform.position - transform.position;
                toAttacker.y = 0f;
                if (toAttacker.sqrMagnitude > 0.01f && Vector3.Dot(transform.forward, toAttacker.normalized) > 0.28f)
                {
                    if (info.heavy)
                    {
                        isGuarding = false;
                        SetShieldAuraActive(false);
                        actionState = ActionState.Recover;
                        stateTimer = 0.8f;
                        SpawnSoftAccentVfx(transform.position + transform.forward * 0.7f + Vector3.up * 1.15f, 1.8f);
                        EnterStagger(2.1f, baseStaggerVuln, "重击破盾");
                        return;
                    }
                    info.amount *= 0.32f;
                    info.knockback *= 0.25f;
                    Sfx.Hit(0.35f);
                    Vfx.HitSpark(info.hitPoint, InkGoldUI.GoldBright, 6, 2.2f);
                    // 轻击贪刀打在天兵/鬼卒盾面上时缩短反击蓄力，立反长戟戳刺！
                    if (actionState == ActionState.GuardStance && stateTimer > 0.24f)
                        stateTimer = 0.22f;
                    return;
                }
            }

            // 石傀 / 寒岩傀 / 炎岩傀 / 金甲仙卫：重击削韧破甲
            if (!IsStaggered && info.heavy && !info.isDot)
            {
                armorPoise -= 2;
                if (armorPoise <= 0)
                {
                    armorPoise = archetype == Archetype.CelestialElite ? 5 : 4;
                    actionState = ActionState.Recover;
                    stateTimer = 0.75f;
                    string reason = monsterId == "MON_FROST_CONSTRUCT" ? "碎冰破甲"
                                  : (IsCelestial ? "震裂金甲" : "震裂石甲");
                    EnterStagger(2.3f, baseStaggerVuln, reason);
                }
            }
        }

        void Update()
        {
            if (IsDead || Health == null || !Health.IsAlive) return;
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen) return;
            if (IsBehaviorPausedByEcology) return;

            ResolvePlayer();
            if (targetPlayer == null || (targetHealth != null && !targetHealth.IsAlive)) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (IsStaggered)
            {
                isGuarding = false;
                SetShieldAuraActive(false);
                transform.localScale = Vector3.Lerp(transform.localScale,
                    new Vector3(baseLocalScale.x * 1.04f, baseLocalScale.y * 0.90f, baseLocalScale.z * 1.04f), dt * 8f);
                return;
            }

            Vector3 toPlayer = targetPlayer.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            if (!IsEngaged)
            {
                if (dist <= detectRange)
                {
                    IsEngaged = true;
                    CombatEventBus.RaiseEnemyEngaged(monsterId, transform.position, false);
                    actionState = ActionState.Chase;
                }
                else
                {
                    RestoreScale(dt);
                    return;
                }
            }
            else if (dist > loseRange && actionState == ActionState.Chase)
            {
                IsEngaged = false;
                isGuarding = false;
                actionState = ActionState.Idle;
                return;
            }

            switch (actionState)
            {
                case ActionState.Idle:
                case ActionState.Chase:
                    TickChase(toPlayer, dist, dt);
                    break;
                case ActionState.GuardStance:
                    TickGuard(toPlayer, dist, dt);
                    break;
                case ActionState.Telegraph:
                    TickTelegraph(dt);
                    break;
                case ActionState.Strike:
                    TickStrike(dt);
                    break;
                case ActionState.ComboSecond:
                    TickComboSecond(dt);
                    break;
                case ActionState.Recover:
                    TickRecover(dt);
                    break;
            }
        }

        void TickChase(Vector3 toPlayer, float dist, float dt)
        {
            isGuarding = false;
            SetShieldAuraActive(false);
            RestoreScale(dt);
            FaceTargetPlanar(targetPlayer.position, dt);

            // 天兵中距离偶发举盾推进，体现军阵节奏
            if (archetype == Archetype.CelestialSoldier && dist > attackRange * 1.15f && dist < 8.5f
                && Time.time >= nextAttackAt - 0.3f && Random.value < dt * 0.45f)
            {
                isGuarding = true;
                SetShieldAuraActive(true);
                actionState = ActionState.GuardStance;
                stateTimer = 1.45f;
                SpawnSoftAccentVfx(transform.position + transform.forward * 0.7f + Vector3.up * 1.15f, 0.9f);
                return;
            }

            if (dist > attackRange * 0.92f)
            {
                MovePlanar(toPlayer.normalized * (baseMoveSpeed * dt) + Vector3.down * (9.8f * dt));
            }
            else if (Time.time >= nextAttackAt)
            {
                if (TryAcquireAttackTokenOrStrafe(isRanged: false, toPlayer, dist, attackRange * 1.35f, dt, 1.9f))
                    BeginTelegraph(toPlayer);
            }
            else
            {
                // 等待攻击窗时做悬崖安全侧步绕行压迫，杜绝原地僵立
                TickSafeGuardStrafe(toPlayer, dist, dt);
            }
        }

        void TickGuard(Vector3 toPlayer, float dist, float dt)
        {
            FaceTargetPlanar(targetPlayer.position, dt);
            transform.localScale = Vector3.Lerp(transform.localScale,
                new Vector3(baseLocalScale.x * 1.05f, baseLocalScale.y * 0.96f, baseLocalScale.z * 1.05f), dt * 8f);
            if (dist > attackRange * 0.85f)
                MovePlanar(toPlayer.normalized * (baseMoveSpeed * 0.45f * dt) + Vector3.down * (9.8f * dt));

            stateTimer -= dt;
            if (stateTimer <= 0f || dist <= attackRange * 0.95f)
            {
                isGuarding = false;
                SetShieldAuraActive(false);
                BeginTelegraph(toPlayer);
            }
        }

        void BeginTelegraph(Vector3 toPlayer)
        {
            attackVariant = (attackVariant + 1) % 2;
            lungeDir = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : transform.forward;
            strikeHitDealt = false;
            secondHitDealt = false;
            strikeVfxFired = false;
            secondVfxFired = false;
            bladeSweepPrimed = false;
            actionState = ActionState.Telegraph;

            float windup = archetype == Archetype.StoneHeavy ? 0.78f
                         : (archetype == Archetype.CelestialElite ? 0.62f : 0.54f);
            stateTimer = windup;
            TriggerAttackTelegraph(archetype == Archetype.StoneHeavy || archetype == Archetype.CelestialElite, windup);
            SpawnSoftAccentVfx(transform.position + transform.forward * 0.6f + Vector3.up * 1.35f, 1.15f);
        }

        void TickTelegraph(float dt)
        {
            FaceTargetPlanar(targetPlayer.position, dt * 0.6f);
            // 后仰蓄力前摇
            transform.localScale = Vector3.Lerp(transform.localScale,
                new Vector3(baseLocalScale.x * 0.94f, baseLocalScale.y * 1.10f, baseLocalScale.z * 0.94f), dt * 8f);

            stateTimer -= dt;
            if (stateTimer <= 0f)
            {
                actionState = ActionState.Strike;
                stateTimer = 0.30f;
                bladeSweepPrimed = false;
                Sfx.StaffSwing(archetype == Archetype.StoneHeavy || archetype == Archetype.CelestialElite ? 2 : 0);
            }
        }

        void TickStrike(float dt)
        {
            Vector3 toP = targetPlayer.position - transform.position;
            toP.y = 0f;
            float dist = toP.magnitude;
            float lungeSpeed = archetype == Archetype.CelestialSoldier ? 9.5f
                             : (archetype == Archetype.CelestialElite ? 8.2f : 4.8f);
            if (dist > 1.85f)
                MovePlanar(lungeDir * (lungeSpeed * dt) + Vector3.down * (9.8f * dt));
            else
                MovePlanar(Vector3.down * (9.8f * dt));

            transform.localScale = Vector3.Lerp(transform.localScale,
                new Vector3(baseLocalScale.x * 1.08f, baseLocalScale.y * 0.93f, baseLocalScale.z * 1.10f), dt * 14f);

            bool heavy = archetype == Archetype.StoneHeavy || (archetype == Archetype.CelestialElite && attackVariant == 1);
            Vector3 hitCenter = transform.position + transform.forward * (attackRange * 0.58f) + Vector3.up * 1.0f;
            if (!strikeVfxFired && stateTimer < 0.22f)
            {
                strikeVfxFired = true;
                SpawnSoftAccentVfx(hitCenter, heavy ? 1.55f : 1.0f);
            }
            if (!strikeHitDealt && stateTimer < 0.26f && stateTimer > 0.03f)
            {
                float fbR = archetype == Archetype.StoneHeavy ? 2.4f : 1.95f;
                float bR = archetype == Archetype.StoneHeavy ? 0.48f : 0.42f;
                if (TickPhysicalWeaponBladeHit(baseAttackDamage * (heavy ? 1.25f : 1f), heavy ? 9f : 5.5f, heavy, bR, hitCenter, fbR, allowShockwave: heavy && stateTimer < 0.12f))
                    strikeHitDealt = true;
            }

            stateTimer -= dt;
            if (stateTimer <= 0f)
            {
                // 金甲仙卫 / 雷纹石傀 / 天兵偶发二连斜劈与挑刺！
                bool canChain = archetype == Archetype.CelestialElite || archetype == Archetype.ThunderChain
                             || (archetype == Archetype.CelestialSoldier && dist < attackRange * 1.25f);
                if (canChain && attackVariant == 0)
                {
                    actionState = ActionState.ComboSecond;
                    stateTimer = 0.42f;
                    bladeSweepPrimed = false;
                    secondVfxFired = false;
                    Vector3 d = targetPlayer.position - transform.position;
                    d.y = 0f;
                    if (d.sqrMagnitude > 0.01f) lungeDir = d.normalized;
                    Sfx.StaffSwing(2);
                }
                else
                {
                    EnterRecover();
                }
            }
        }

        void TickComboSecond(float dt)
        {
            FaceTargetPlanar(targetPlayer.position, dt * 0.85f);
            Vector3 toP = targetPlayer.position - transform.position;
            toP.y = 0f;
            if (stateTimer < 0.26f)
            {
                if (toP.magnitude > 1.85f)
                    MovePlanar(lungeDir * (7.5f * dt) + Vector3.down * (9.8f * dt));
                else
                    MovePlanar(Vector3.down * (9.8f * dt));

                Vector3 hitCenter = transform.position + transform.forward * (attackRange * 0.65f) + Vector3.up * 1.0f;
                if (!secondVfxFired && stateTimer < 0.20f)
                {
                    secondVfxFired = true;
                    SpawnSoftAccentVfx(hitCenter, 1.45f);
                }
                if (!secondHitDealt && stateTimer > 0.03f)
                {
                    if (TickPhysicalWeaponBladeHit(baseAttackDamage * 1.18f, 8.5f, heavy: true, bladeRadius: 0.45f, fallbackCenter: hitCenter, fallbackRadius: 2.25f, allowShockwave: stateTimer < 0.10f))
                        secondHitDealt = true;
                }
            }

            stateTimer -= dt;
            if (stateTimer <= 0f) EnterRecover();
        }

        NineHeavenV4WeaponTrail ResolveWeaponTrail()
        {
            if (cachedWeaponTrail != null && cachedWeaponTrail.IsConfigured) return cachedWeaponTrail;
            if (Time.time < nextTrailResolveAt) return cachedWeaponTrail;
            nextTrailResolveAt = Time.time + 0.5f;
            cachedWeaponTrail = GetComponentInChildren<NineHeavenV4WeaponTrail>(true);
            return cachedWeaponTrail;
        }

        bool TickPhysicalWeaponBladeHit(
            float dmg, float knockback, bool heavy, float bladeRadius,
            Vector3 fallbackCenter, float fallbackRadius, bool allowShockwave)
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

            float perchY = (StaffFocusStanceSystem.Instance != null && StaffFocusStanceSystem.Instance.IsPillarPerching)
                ? Mathf.Max(0f, StaffFocusStanceSystem.Instance.PillarPerchHeight)
                : 0f;
            Vector3 bp = targetPlayer.position;
            Vector3 pFoot = new Vector3(bp.x, bp.y + 0.30f + perchY, bp.z);
            Vector3 pHead = new Vector3(bp.x, bp.y + 1.56f + perchY, bp.z);
            float thresh = bladeRadius + 0.42f;
            float threshSq = thresh * thresh;

            bool hit = false;
            Vector3 contactPt = curTip;
            Vector3 swingVel = curTip - prevBladeTipWS;
            for (int s = 1; s <= 4; s++)
            {
                float k = s * 0.25f;
                Vector3 b0 = Vector3.Lerp(prevBladeBaseWS, curBase, k);
                Vector3 b1 = Vector3.Lerp(prevBladeTipWS, curTip, k);
                if (SegToSegDistSq(b0, b1, pFoot, pHead, out Vector3 c1, out Vector3 c2) <= threshSq)
                {
                    hit = true;
                    contactPt = (c1 + c2) * 0.5f;
                    break;
                }
            }
            prevBladeBaseWS = curBase;
            prevBladeTipWS = curTip;

            if (!hit)
            {
                if (allowShockwave && perchY < 1.35f)
                    return TryDealSphereHit(fallbackCenter, fallbackRadius * 0.72f, dmg * 0.85f, knockback * 0.85f, heavy);
                return false;
            }

            Vector3 outDir = targetPlayer.position - transform.position; outDir.y = 0f;
            Vector3 sw = new Vector3(swingVel.x, 0f, swingVel.z);
            Vector3 push = (outDir.sqrMagnitude > 0.01f ? outDir.normalized : transform.forward) * 0.75f
                         + (sw.sqrMagnitude > 0.002f ? sw.normalized : transform.forward) * 0.25f;
            push = push.sqrMagnitude > 0.001f ? push.normalized : transform.forward;
            targetHealth.TakeDamage(new DamageInfo(dmg, contactPt, push * knockback, gameObject, heavy));
            Vfx.HitSpark(contactPt, GetAccentColor(), heavy ? 14 : 8, heavy ? 4.4f : 3.2f);
            return true;
        }

        void TickSafeGuardStrafe(Vector3 toPlayer, float dist, float dt)
        {
            if (Time.time >= nextStrafeFlipAt)
            {
                strafeSign = -strafeSign;
                nextStrafeFlipAt = Time.time + Random.Range(1.4f, 2.4f);
            }
            Vector3 fwd = dist > 0.05f ? (toPlayer / dist) : transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 cand = (right * (strafeSign * 0.88f) + fwd * (dist > attackRange * 0.78f ? 0.25f : -0.18f)).normalized;
            bool curGround = Physics.Raycast(transform.position + Vector3.up * 1.2f, Vector3.down, 4.0f, ~0, QueryTriggerInteraction.Ignore);
            if (curGround && !Physics.Raycast(transform.position + cand * 1.2f + Vector3.up * 1.2f, Vector3.down, 4.0f, ~0, QueryTriggerInteraction.Ignore))
            {
                strafeSign = -strafeSign;
                cand = (right * (strafeSign * 0.88f) + fwd * 0.15f).normalized;
            }
            MovePlanar(cand * (baseMoveSpeed * 0.52f * dt) + Vector3.down * (9.8f * dt));
        }

        static float SegToSegDistSq(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (a <= 1e-6f && e <= 1e-6f) { c1 = p1; c2 = p2; return (c1 - c2).sqrMagnitude; }
            if (a <= 1e-6f) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-6f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            c1 = p1 + d1 * s; c2 = p2 + d2 * t;
            return (c1 - c2).sqrMagnitude;
        }

        void EnterRecover()
        {
            actionState = ActionState.Recover;
            stateTimer = archetype == Archetype.StoneHeavy ? 0.95f
                       : (archetype == Archetype.CelestialElite ? 0.85f : 0.60f);
            nextAttackAt = Time.time + attackCooldown;
        }

        void TickRecover(float dt)
        {
            RestoreScale(dt);
            stateTimer -= dt;
            if (stateTimer <= 0f)
                actionState = ActionState.Chase;
        }

        void RestoreScale(float dt)
        {
            transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 8f);
        }

        void SetShieldAuraActive(bool active)
        {
            if (!active)
            {
                if (shieldAuraGo != null) shieldAuraGo.SetActive(false);
                return;
            }

            if (shieldAuraGo == null)
            {
                if (customShieldVfxPrefab != null)
                {
                    shieldAuraGo = Instantiate(customShieldVfxPrefab, transform);
                    shieldAuraGo.transform.localPosition = new Vector3(0f, 1.15f, 0.78f);
                }
                else
                {
                    EnsureShieldArcTexture();
                    shieldAuraGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    shieldAuraGo.name = "Celestial_GuardArcAura";
                    Destroy(shieldAuraGo.GetComponent<Collider>());
                    shieldAuraGo.transform.SetParent(transform, false);
                    shieldAuraGo.transform.localPosition = new Vector3(0f, 1.15f, 0.78f);
                    shieldAuraGo.transform.localScale = new Vector3(1.45f, 1.55f, 1f);
                    Shader sh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Sprites/Default");
                    var mat = new Material(sh) { mainTexture = shieldArcTex };
                    Vfx.ApplyColor(mat, new Color(0.92f, 0.78f, 0.44f, 0.62f));
                    var mr = shieldAuraGo.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
            shieldAuraGo.SetActive(true);
        }

        static void EnsureShieldArcTexture()
        {
            if (shieldArcTex != null) return;
            const int sz = 128;
            shieldArcTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float u = (x - half) / half;
                float v = (y - half) / half;
                float r = Mathf.Sqrt(u * u + v * v);
                float rim = Mathf.Exp(-Mathf.Pow((r - 0.80f) * 11f, 2f));
                float core = Mathf.Clamp01(1f - r) * 0.30f;
                float fade = 1f - Mathf.Clamp01((r - 0.88f) / 0.12f);
                px[y * sz + x] = new Color(1f, 0.94f, 0.78f, Mathf.Clamp01((rim * 0.85f + core) * fade));
            }
            shieldArcTex.SetPixels(px);
            shieldArcTex.Apply(false, true);
        }

        void SpawnSoftAccentVfx(Vector3 pos, float scale)
        {
            if (customVfxPrefab != null)
            {
                var inst = Instantiate(customVfxPrefab, pos, transform.rotation);
                Destroy(inst, 1.5f);
                return;
            }
            Vfx.HitSpark(pos, GetAccentColor(), 8, 2.6f * scale);
        }
    }
}
