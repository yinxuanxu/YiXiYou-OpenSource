using System.Collections;
using UnityEngine;
using Zaomeng.Systems.Combat;

namespace Zaomeng.Systems.AI
{
    /// <summary>
    /// 炎火秘境可选彩蛋 Boss AI：炎山火灵 · 毕方影（MON_BIFANG_WARDEN）
    /// - 招式：① 白喙穿刺突进；② 讹火引燃（顺序延时地裂余烬预警环）；③ 单足火羽旋风；
    /// - 弱点：地裂余烬熄灭后的喘息窗受重击触发大破防；
    /// - 特效严格采用 Zaomeng/SoftSmokeParticle + SoftAdditiveParticle 柔边粒子与透明裂纹地贴，留 customEmberDecalPrefab / customVfxPrefab 插槽。
    /// </summary>
    public sealed class BifangEmberAI : MythEnemyBase
    {
        enum ActionState { Idle, Strafe, BeakWindup, BeakThrust, BeakRecover, FireFanWindup, FissureCast, WhirlwindCast, EmberBreathRecovery }

        [Header("可选替换特效 Prefab（留空使用柔边火星粒子 + 暗红裂纹透明地贴）")]
        public GameObject customEmberDecalPrefab;
        public GameObject customVfxPrefab;

        [Header("毕方影机动参数")]
        public float preferredDist = 6.5f;
        public float beakThrustSpeed = 18f;
        public float emberDelaySec = 1.15f;
        public float emberRadius = 2.65f;

        ActionState actionState = ActionState.Idle;
        float stateTimer;
        float nextMoveAt;
        int moveIndex;
        bool thrustHit;
        bool whirlwindHit;
        bool phase2Enraged;
        Vector3 thrustDir;
        Vector3 diveStartPos;
        Vector3 diveTargetPos;
        float diveElapsed;
        float diveDuration = 0.44f;
        int comboChainDepth;

        static Texture2D emberDecalTex;
        static Texture2D emberSparkTex;

        protected override void Awake()
        {
            if (string.IsNullOrEmpty(monsterId))
                monsterId = "MON_BIFANG_WARDEN";
            healthBarHeight = 3.5f;
            base.Awake();
        }

        protected override void OnDestroy()
        {
            StopAllCoroutines();
            base.OnDestroy();
        }

        protected override void OnBeforeDamageEvaluated(ref DamageInfo info)
        {
            if (actionState == ActionState.EmberBreathRecovery && info.heavy && !IsStaggered)
            {
                EnterStagger(2.9f, baseStaggerVuln, "余烬熄灭 · 破防");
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
                transform.localScale = Vector3.Lerp(transform.localScale,
                    new Vector3(baseLocalScale.x * 1.06f, baseLocalScale.y * 0.86f, baseLocalScale.z * 1.06f), dt * 8f);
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
                    BossPhase = 1;
                    CombatEventBus.RaiseEnemyEngaged(monsterId, transform.position, true);
                    actionState = ActionState.Strafe;
                    nextMoveAt = Time.time + 0.9f;
                }
                else return;
            }
            else if (dist > loseRange && actionState == ActionState.Strafe)
            {
                IsEngaged = false;
                actionState = ActionState.Idle;
                return;
            }

            // 半血狂暴二阶段：五道烈焰扇 + 更快地裂业火 + 俯冲衔接旋翼连招！
            if (!phase2Enraged && Health != null && Health.HealthPercent <= 0.55f && !IsStaggered)
            {
                phase2Enraged = true;
                NotifyBossPhaseTransition(2);
                Sfx.Ultimate();
                if (NineHeavenV4VfxAAA.Available)
                    NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(transform.position, 4.2f, preview: false);
                Toast.Show("毕方影怒鸣 · 业火狂暴二阶段！", 2.2f);
            }

            switch (actionState)
            {
                case ActionState.Idle:
                case ActionState.Strafe:
                    TickStrafe(toPlayer, dist, dt);
                    break;
                case ActionState.BeakWindup:
                    TickBeakWindup(dt);
                    break;
                case ActionState.BeakThrust:
                    TickBeakThrust(dt);
                    break;
                case ActionState.FireFanWindup:
                    FaceTargetPlanar(targetPlayer.position, dt * 1.4f);
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        FireFlameFanWaves();
                        actionState = ActionState.BeakRecover;
                        stateTimer = 0.74f;
                        MarkPunishWindow(0.74f);
                    }
                    break;
                case ActionState.BeakRecover:
                case ActionState.FissureCast:
                case ActionState.WhirlwindCast:
                case ActionState.EmberBreathRecovery:
                    TickTimedState(dt);
                    break;
            }
        }

        void TickStrafe(Vector3 toPlayer, float dist, float dt)
        {
            transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 7f);
            FaceTargetPlanar(targetPlayer.position, dt);

            Vector3 dir = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : transform.forward;
            Vector3 lateral = Vector3.Cross(Vector3.up, dir) * (Mathf.Sin(Time.time * 1.1f) >= 0f ? 1f : -1f);
            Vector3 move = lateral * (baseMoveSpeed * 0.55f);
            if (dist > preferredDist + 1.8f) move += dir * (baseMoveSpeed * 0.85f);
            else if (dist < preferredDist - 2.0f) move -= dir * (baseMoveSpeed * 0.55f);
            MovePlanar((move + Vector3.down * 9.8f) * dt);

            if (Time.time < nextMoveAt) return;

            int pick = moveIndex % 4;
            bool isRangedPick = pick == 1 || pick == 2;
            if (!TryAcquireAttackTokenOrStrafe(isRanged: isRangedPick, toPlayer, dist, preferredDist, dt, 2.0f))
                return;
            moveIndex++;

            if (pick == 0)
            {
                thrustDir = dir;
                thrustHit = false;
                comboChainDepth = 0;
                actionState = ActionState.BeakWindup;
                stateTimer = phase2Enraged ? 0.48f : 0.58f;
                TriggerAttackTelegraph(perilous: true, durationSec: stateTimer - 0.03f);
                if (NineHeavenV4VfxAAA.Available) NineHeavenV4VfxAAA.EmitFootDust(transform.position, 1.8f);
                SpawnSoftEmberBurst(transform.position + Vector3.up * 1.8f, 10);
            }
            else if (pick == 1)
            {
                // 扇火波：前摇扇翼蓄火 → 三道/五道扇形火浪 → 惩戒收招窗
                comboChainDepth = 0;
                actionState = ActionState.FireFanWindup;
                stateTimer = phase2Enraged ? 0.46f : 0.54f;
                TriggerAttackTelegraph(perilous: false, durationSec: stateTimer - 0.04f);
                SpawnSoftEmberBurst(transform.position + Vector3.up * 1.6f, 14);
            }
            else if (pick == 2)
            {
                comboChainDepth = 0;
                actionState = ActionState.FissureCast;
                stateTimer = phase2Enraged ? 1.45f : 1.6f;
                TriggerAttackTelegraph(perilous: true, durationSec: 0.55f);
                StartCoroutine(EmberFissureSequenceRoutine());
            }
            else
            {
                comboChainDepth = 0;
                actionState = ActionState.WhirlwindCast;
                stateTimer = 1.05f;
                whirlwindHit = false;
                TriggerAttackTelegraph(perilous: false, durationSec: 0.50f);
                Sfx.StaffSwing(4);
                SpawnSoftEmberBurst(transform.position + Vector3.up * 1.3f, 22);
            }
        }

        void TickBeakWindup(float dt)
        {
            FaceTargetPlanar(targetPlayer.position, dt * 1.1f);
            transform.localScale = Vector3.Lerp(transform.localScale,
                new Vector3(baseLocalScale.x * 0.88f, baseLocalScale.y * 1.14f, baseLocalScale.z * 0.88f), dt * 9f);
            stateTimer -= dt;
            if (stateTimer <= 0f)
            {
                Vector3 d = targetPlayer.position - transform.position;
                d.y = 0f;
                float dMag = d.magnitude;
                thrustDir = dMag > 0.01f ? (d / dMag) : transform.forward;
                diveStartPos = transform.position;
                float travel = Mathf.Clamp(dMag - 1.75f, 1.5f, 11.5f);
                diveTargetPos = diveStartPos + thrustDir * travel;
                diveTargetPos.y = targetPlayer.position.y;
                diveElapsed = 0f;
                diveDuration = phase2Enraged ? 0.38f : 0.44f;
                actionState = ActionState.BeakThrust;
                stateTimer = diveDuration;
                if (NineHeavenV4VfxAAA.Available) NineHeavenV4VfxAAA.EmitFootDust(transform.position, 2.0f);
                Sfx.StaffSwing(4);
            }
        }

        void TickBeakThrust(float dt)
        {
            diveElapsed += dt;
            float u = Mathf.Clamp01(diveElapsed / Mathf.Max(0.1f, diveDuration));
            // 猎隼弹道抛物线跃起俯冲啄刺（先腾空 +2.4m 再加速斜刺着陆，精准停在悟空身前 1.75m 防穿模！）
            Vector3 p = Vector3.Lerp(diveStartPos, diveTargetPos, u);
            float arc = Mathf.Sin(u * Mathf.PI) * 2.4f;
            p.y = Mathf.Lerp(diveStartPos.y, diveTargetPos.y, u * u) + arc;
            if (cc != null && cc.enabled)
                cc.Move(p - transform.position);
            else
                transform.position = p;

            transform.localScale = Vector3.Lerp(transform.localScale,
                new Vector3(baseLocalScale.x * 0.92f, baseLocalScale.y * 0.96f, baseLocalScale.z * 1.24f), dt * 12f);

            if (!thrustHit && u >= 0.35f)
            {
                float perchY = (StaffFocusStanceSystem.Instance != null && StaffFocusStanceSystem.Instance.IsPillarPerching)
                    ? StaffFocusStanceSystem.Instance.PillarPerchHeight : 0f;
                Vector3 tip = transform.position + transform.forward * 1.95f + Vector3.up * 1.25f;
                Vector3 playerMid = targetPlayer.position + Vector3.up * (0.95f + perchY);
                if (Vector3.Distance(tip, playerMid) <= 2.15f)
                {
                    thrustHit = true;
                    targetHealth.TakeDamage(new DamageInfo(baseAttackDamage * (phase2Enraged ? 1.22f : 1.1f), tip, thrustDir * 10f, gameObject, heavy: true));
                    SpawnSoftEmberBurst(tip, 14);
                }
            }

            stateTimer -= dt;
            if (stateTimer <= 0f)
            {
                if (NineHeavenV4VfxAAA.Available)
                    NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(transform.position + transform.forward * 1.4f, 2.8f, preview: false);
                float distNow = Vector3.Distance(transform.position, targetPlayer.position);
                // 二阶段近身俯冲后有 50% 概率顺势派生火羽旋风连招，制造黑神话级压迫变招！
                if (phase2Enraged && comboChainDepth == 0 && distNow < 5.2f && (moveIndex % 2 == 0))
                {
                    comboChainDepth++;
                    actionState = ActionState.WhirlwindCast;
                    stateTimer = 0.95f;
                    whirlwindHit = false;
                    TriggerAttackTelegraph(perilous: false, durationSec: 0.42f);
                    Sfx.StaffSwing(4);
                    SpawnSoftEmberBurst(transform.position + Vector3.up * 1.3f, 18);
                }
                else
                {
                    actionState = ActionState.BeakRecover;
                    stateTimer = 0.76f;
                    MarkPunishWindow(0.76f);
                }
            }
        }

        void FireFlameFanWaves()
        {
            Vector3 dir = targetPlayer.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            dir.Normalize();

            Vector3 origin = transform.position + Vector3.up * 1.5f + dir * 1.1f;
            Sfx.Skill();
            SpawnSoftEmberBurst(origin, 18);
            Color flameCol = new Color(0.98f, 0.44f, 0.16f, 1f);
            int half = phase2Enraged ? 2 : 1;
            float stepDeg = phase2Enraged ? 14f : 18f;
            for (int i = -half; i <= half; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * stepDeg, 0f) * dir;
                EnemyProjectile.Spawn(origin, d, gameObject, phase2Enraged ? 17.5f : 15.5f, baseAttackDamage * 0.88f, flameCol, 0.30f, null);
            }
        }

        void TickTimedState(float dt)
        {
            if (actionState == ActionState.WhirlwindCast)
            {
                transform.Rotate(0f, 540f * dt, 0f, Space.Self);
                if (!whirlwindHit && stateTimer < 0.55f)
                {
                    whirlwindHit = true;
                    // 贴地火羽旋风：悟空立棍撑高超过 1.70m 可凌空避开！
                    float perchY = (StaffFocusStanceSystem.Instance != null && StaffFocusStanceSystem.Instance.IsPillarPerching)
                        ? StaffFocusStanceSystem.Instance.PillarPerchHeight : 0f;
                    if (perchY <= 1.70f)
                        TryDealSphereHit(transform.position + Vector3.up * 1.0f, 3.85f, baseAttackDamage * (phase2Enraged ? 1.15f : 1f), 11f, true);
                    if (NineHeavenV4VfxAAA.Available)
                        NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(transform.position, 3.6f, preview: false);
                    else
                        SpawnSoftEmberBurst(transform.position + Vector3.up * 1.0f, 18);
                }
            }
            else if (actionState == ActionState.EmberBreathRecovery)
            {
                // 余烬熄灭易伤窗：轻微低伏呼吸 + 稀疏暖金火星提示可重击破防
                float breath = 0.94f + Mathf.Sin(Time.time * 10f) * 0.03f;
                transform.localScale = Vector3.Lerp(transform.localScale,
                    new Vector3(baseLocalScale.x * 1.03f, baseLocalScale.y * breath, baseLocalScale.z * 1.03f), dt * 8f);
                if (Random.value < dt * 3.5f)
                    SpawnSoftEmberBurst(transform.position + Vector3.up * 1.4f, 4);
            }
            else
            {
                transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 6f);
            }

            stateTimer -= dt;
            if (stateTimer <= 0f)
            {
                if (actionState == ActionState.FissureCast)
                {
                    // 地裂火缝熄灭喘息窗（玩家重击可破防）
                    actionState = ActionState.EmberBreathRecovery;
                    stateTimer = 1.85f;
                    MarkPunishWindow(1.85f);
                    Toast.Show("毕方余烬暂熄 · 重击可破防！", 1.8f);
                }
                else if (actionState == ActionState.WhirlwindCast)
                {
                    actionState = ActionState.BeakRecover;
                    stateTimer = 0.68f;
                    MarkPunishWindow(0.68f);
                }
                else
                {
                    actionState = ActionState.Strafe;
                    nextMoveAt = Time.time + 1.35f;
                }
            }
        }

        IEnumerator EmberFissureSequenceRoutine()
        {
            int count = phase2Enraged ? 4 : 3;
            for (int i = 0; i < count; i++)
            {
                if (IsDead || targetPlayer == null) yield break;
                Vector3 targetPos = targetPlayer.position;
                if (Physics.Raycast(targetPos + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 8f, ~0, QueryTriggerInteraction.Ignore))
                    targetPos = hit.point + Vector3.up * 0.04f;
                StartCoroutine(DelayedEmberZoneRoutine(targetPos));
                yield return new WaitForSeconds(phase2Enraged ? 0.34f : 0.42f);
            }
        }

        IEnumerator DelayedEmberZoneRoutine(Vector3 groundPos)
        {
            GameObject decal;
            if (customEmberDecalPrefab != null)
            {
                decal = Instantiate(customEmberDecalPrefab, groundPos, Quaternion.identity);
            }
            else
            {
                decal = BuildSoftEmberDecal(groundPos, emberRadius);
            }

            float delay = phase2Enraged ? emberDelaySec * 0.80f : emberDelaySec;
            float elapsed = 0f;
            while (elapsed < delay)
            {
                if (IsDead)
                {
                    if (decal != null) Destroy(decal);
                    yield break;
                }
                elapsed += Time.deltaTime;
                if (decal != null && customEmberDecalPrefab == null)
                {
                    float p = Mathf.Clamp01(elapsed / delay);
                    float pulse = 0.85f + 0.2f * p + Mathf.Sin(elapsed * 18f) * 0.03f;
                    decal.transform.localScale = Vector3.one * (emberRadius * 2f * pulse);
                }
                yield return null;
            }

            if (decal != null) Destroy(decal);
            if (IsDead) yield break;

            Sfx.HeavyHit();
            if (NineHeavenV4VfxAAA.Available)
                NineHeavenV4VfxAAA.SpawnBifangInfernoStorm(groundPos, emberRadius * 1.15f, preview: false);
            else
                SpawnSoftEmberBurst(groundPos + Vector3.up * 0.35f, 20);
            TryDealSphereHit(groundPos + Vector3.up * 1.4f, emberRadius + 0.35f, baseAttackDamage * (phase2Enraged ? 1.32f : 1.25f), 10f, true);
        }

        static GameObject BuildSoftEmberDecal(Vector3 pos, float radius)
        {
            EnsureTextures();
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Bifang_EmberFissureDecal";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = Vector3.one * (radius * 1.8f);

            Shader sh = Shader.Find("Zaomeng/SoftSmokeParticle") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { mainTexture = emberDecalTex };
            Vfx.ApplyColor(mat, new Color(0.86f, 0.28f, 0.16f, 0.72f));
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        void SpawnSoftEmberBurst(Vector3 pos, int count)
        {
            if (customVfxPrefab != null)
            {
                var inst = Instantiate(customVfxPrefab, pos, Quaternion.identity);
                Destroy(inst, 1.8f);
                return;
            }

            EnsureTextures();
            var go = new GameObject("Bifang_EmberParticles");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.52f);
            main.gravityModifier = -0.25f;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 0.45f, 0.20f, 0.78f),
                new Color(0.98f, 0.78f, 0.36f, 0.55f));
            var emit = ps.emission;
            emit.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.45f;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Zaomeng/SoftSmokeParticle") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { mainTexture = emberSparkTex };
            Vfx.ApplyColor(mat, Color.white);
            pr.sharedMaterial = mat;
            ps.Emit(count);
            Destroy(go, 1.3f);
        }

        static void EnsureTextures()
        {
            if (emberDecalTex == null)
            {
                const int sz = 128;
                emberDecalTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float u = (x - half) / half;
                    float v = (y - half) / half;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    float crack = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 5f + r * 3.5f)), 8f);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.78f) * 9f, 2f));
                    float core = Mathf.Clamp01(1f - r) * 0.45f;
                    float edgeFade = 1f - Mathf.Clamp01((r - 0.86f) / 0.14f);
                    float a = Mathf.Clamp01((ring * 0.85f + crack * (1f - r) * 0.75f + core) * edgeFade);
                    px[y * sz + x] = new Color(1f, 0.82f, 0.65f, a);
                }
                emberDecalTex.SetPixels(px);
                emberDecalTex.Apply(false, true);
            }

            if (emberSparkTex == null)
            {
                const int sz = 64;
                emberSparkTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
                emberSparkTex.SetPixels(px);
                emberSparkTex.Apply(false, true);
            }
        }
    }
}
