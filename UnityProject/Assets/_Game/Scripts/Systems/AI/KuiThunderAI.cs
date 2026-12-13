using System.Collections;
using UnityEngine;
using Zaomeng.Systems.Combat;

namespace Zaomeng.Systems.AI
{
    /// <summary>
    /// 雷泽秘境可选彩蛋 Boss AI：夔影 · 雷泽巨兽（MON_KUI_THUNDER）
    /// - 雷盾机制：开场携带 3 层雷盾（受击减伤 50%），重击或导雷桩泄压可卸除雷盾并触发 3.2s 大破防；
    /// - 招式：① 独足震雷踏地；② 连环延时落雷阵（古铜银青电弧粒子 + 透明雷纹地贴）；③ 雷光日月闪；
    /// - 全部程序化特效使用 Zaomeng/SoftAdditiveParticle，留 customThunderDecalPrefab / customVfxPrefab 插槽。
    /// </summary>
    public sealed class KuiThunderAI : MythEnemyBase
    {
        enum ActionState { Idle, Approach, StompWindup, StompLeap, StompImpact, LightningCast, SunMoonCharge, Recover }

        [Header("可选替换特效 Prefab（留空使用古铜银青电弧粒子、绕身雷环与透明雷纹地贴）")]
        public GameObject customThunderDecalPrefab;
        public GameObject customShieldRingPrefab;
        public GameObject customVfxPrefab;

        [Header("雷盾与雷击参数")]
        public int maxThunderShield = 3;
        public float shieldRegenDelay = 12f;
        public float lightningDelaySec = 1.1f;
        public float lightningRadius = 2.75f;

        ActionState actionState = ActionState.Idle;
        int thunderShieldCharges;
        float shieldRegenAt;
        float stateTimer;
        float nextMoveAt;
        int moveCycle;
        Transform[] orbitShieldRings;
        Camera cachedKuiCam;
        float nextKuiCamResolveAt;
        GameObject activeStompDecal;
        Material orbitRingMat;
        bool phase2Storm;
        Vector3 leapStartPos;
        Vector3 leapTargetPos;
        float leapElapsed;
        float leapDuration = 0.56f;
        float strafeSign = 1f;
        float nextStrafeFlipAt;

        static Texture2D thunderDecalTex;
        static Texture2D thunderArcTex;

        public bool HasThunderShield => thunderShieldCharges > 0;

        protected override void Awake()
        {
            if (string.IsNullOrEmpty(monsterId))
                monsterId = "MON_KUI_THUNDER";
            healthBarHeight = 4.0f;
            base.Awake();
            thunderShieldCharges = Mathf.Max(1, maxThunderShield);
            BuildOrbitShieldRings();
        }

        void BuildOrbitShieldRings()
        {
            int count = Mathf.Max(1, maxThunderShield);
            orbitShieldRings = new Transform[count];
            EnsureTextures();
            Shader sh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Sprites/Default");
            orbitRingMat = new Material(sh) { mainTexture = thunderDecalTex };
            Vfx.ApplyColor(orbitRingMat, new Color(0.72f, 0.88f, 1.0f, 0.75f));

            for (int i = 0; i < count; i++)
            {
                GameObject go;
                if (customShieldRingPrefab != null)
                {
                    go = Instantiate(customShieldRingPrefab, transform);
                }
                else
                {
                    go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    go.name = "Kui_OrbitThunderRing_" + i;
                    Destroy(go.GetComponent<Collider>());
                    go.transform.SetParent(transform, false);
                    go.transform.localScale = Vector3.one * 0.92f;
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = orbitRingMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
                orbitShieldRings[i] = go.transform;
            }
        }

        protected override void OnDestroy()
        {
            StopAllCoroutines();
            ClearStompDecal();
            if (orbitRingMat != null)
            {
                Destroy(orbitRingMat);
                orbitRingMat = null;
            }
            base.OnDestroy();
        }

        void ClearStompDecal()
        {
            if (activeStompDecal != null)
            {
                Destroy(activeStompDecal);
                activeStompDecal = null;
            }
        }

        void UpdateOrbitShieldRings()
        {
            if (orbitShieldRings == null) return;
            if ((cachedKuiCam == null || !cachedKuiCam.isActiveAndEnabled) && Time.unscaledTime >= nextKuiCamResolveAt)
            {
                nextKuiCamResolveAt = Time.unscaledTime + 0.5f;
                cachedKuiCam = Camera.main;
            }
            var cam = cachedKuiCam;
            float t = Time.time;
            for (int i = 0; i < orbitShieldRings.Length; i++)
            {
                var tr = orbitShieldRings[i];
                if (tr == null) continue;
                bool active = !IsDead && i < thunderShieldCharges;
                if (tr.gameObject.activeSelf != active) tr.gameObject.SetActive(active);
                if (!active) continue;

                float ang = t * 1.9f + i * (Mathf.PI * 2f / orbitShieldRings.Length);
                float rad = 1.65f;
                tr.localPosition = new Vector3(Mathf.Cos(ang) * rad, 1.65f + Mathf.Sin(t * 2.8f + i) * 0.22f, Mathf.Sin(ang) * rad);
                if (cam != null) tr.rotation = cam.transform.rotation;
            }
        }

        /// <summary>供雷泽导雷桩机关或重击调用：强制卸除雷盾并触发破防。</summary>
        public void DischargeThunderShield(string reason = "导雷卸盾 · 破防")
        {
            if (IsDead) return;
            thunderShieldCharges = 0;
            shieldRegenAt = Time.time + shieldRegenDelay;
            SpawnThunderArcs(transform.position + Vector3.up * 1.6f, 24);
            EnterStagger(3.2f, baseStaggerVuln, reason);
        }

        protected override void OnBeforeDamageEvaluated(ref DamageInfo info)
        {
            // 日月雷光蓄力期遭重击打断 → 直接击散残盾并触发大破防！
            if (actionState == ActionState.SunMoonCharge && info.heavy && !IsStaggered)
            {
                actionState = ActionState.Recover;
                stateTimer = 0.85f;
                DischargeThunderShield("重击打断日月雷光 · 卸盾破防");
                return;
            }

            if (thunderShieldCharges > 0 && !info.isDot)
            {
                if (info.heavy)
                {
                    thunderShieldCharges--;
                    SpawnThunderArcs(info.hitPoint, 14);
                    if (thunderShieldCharges <= 0)
                    {
                        shieldRegenAt = Time.time + shieldRegenDelay;
                        EnterStagger(3.2f, baseStaggerVuln, "重击卸雷盾 · 破防");
                    }
                    else
                    {
                        Toast.Show($"夔影雷盾动摇（剩余 {thunderShieldCharges} 层）", 1.5f);
                    }
                }
                else
                {
                    info.amount *= 0.50f;
                    SpawnThunderArcs(info.hitPoint, 6);
                }
            }
        }

        void Update()
        {
            if (IsDead || Health == null || !Health.IsAlive)
            {
                UpdateOrbitShieldRings();
                return;
            }
            UpdateOrbitShieldRings();
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen) return;
            if (IsBehaviorPausedByEcology) return;

            ResolvePlayer();
            if (targetPlayer == null || (targetHealth != null && !targetHealth.IsAlive)) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (thunderShieldCharges <= 0 && !IsStaggered && Time.time >= shieldRegenAt)
            {
                thunderShieldCharges = Mathf.Max(1, maxThunderShield);
                SpawnThunderArcs(transform.position + Vector3.up * 1.8f, 18);
                Toast.Show("夔影重聚雷盾！", 1.6f);
            }

            if (IsStaggered)
            {
                ClearStompDecal();
                transform.localScale = Vector3.Lerp(transform.localScale,
                    new Vector3(baseLocalScale.x * 1.07f, baseLocalScale.y * 0.85f, baseLocalScale.z * 1.07f), dt * 8f);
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
                    actionState = ActionState.Approach;
                    nextMoveAt = Time.time + 1.0f;
                }
                else return;
            }
            else if (dist > loseRange && actionState == ActionState.Approach)
            {
                IsEngaged = false;
                actionState = ActionState.Idle;
                return;
            }

            // 夔影半血二阶段「雷泽狂怒」：5 道连环点名天雷 + 独足跃空弹道震击！
            if (!phase2Storm && Health != null && Health.HealthPercent <= 0.55f && !IsStaggered)
            {
                phase2Storm = true;
                NotifyBossPhaseTransition(2);
                Sfx.Ultimate();
                if (NineHeavenV4VfxAAA.Available)
                    NineHeavenV4VfxAAA.SpawnKuiThunderStrike(transform.position, 5.2f, preview: false);
                Toast.Show("夔影擂鼓震天 · 雷泽二阶段！", 2.2f);
            }

            switch (actionState)
            {
                case ActionState.Idle:
                case ActionState.Approach:
                    TickApproach(toPlayer, dist, dt);
                    break;
                case ActionState.StompWindup:
                    TickStompWindup(dt);
                    break;
                case ActionState.StompLeap:
                    TickStompLeap(dt);
                    break;
                case ActionState.StompImpact:
                case ActionState.LightningCast:
                case ActionState.Recover:
                    TickRecoverable(dt);
                    break;
                case ActionState.SunMoonCharge:
                    TickSunMoonCharge(dt);
                    break;
            }
        }

        void TickApproach(Vector3 toPlayer, float dist, float dt)
        {
            transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 7f);
            FaceTargetPlanar(targetPlayer.position, dt);

            if (Time.time >= nextStrafeFlipAt)
            {
                strafeSign = -strafeSign;
                nextStrafeFlipAt = Time.time + Random.Range(1.6f, 2.8f);
            }
            Vector3 fwd = dist > 0.05f ? (toPlayer / dist) : transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
            if (dist > 4.6f)
                MovePlanar((fwd + right * (strafeSign * 0.25f)).normalized * (baseMoveSpeed * (phase2Storm ? 1.18f : 1f) * dt) + Vector3.down * (9.8f * dt));
            else
                MovePlanar((right * (strafeSign * 0.85f) + fwd * 0.15f).normalized * (baseMoveSpeed * 0.55f * dt) + Vector3.down * (9.8f * dt));

            if (Time.time < nextMoveAt) return;

            int pick = moveCycle % 3;
            moveCycle++;

            if (pick == 0 || dist < 4.8f)
            {
                actionState = ActionState.StompWindup;
                // 二阶段快慢拍雷鼓前摇（更凌厉）
                stateTimer = phase2Storm ? 0.52f : 0.64f;
                TriggerAttackTelegraph(perilous: true, durationSec: stateTimer - 0.02f);
                SpawnThunderArcs(transform.position + Vector3.up * 0.8f, 12);
                ClearStompDecal();
                Vector3 gPos = (dist > 4.8f && targetPlayer != null)
                    ? targetPlayer.position + Vector3.up * 0.06f
                    : transform.position + Vector3.up * 0.06f;
                activeStompDecal = customThunderDecalPrefab != null
                    ? Instantiate(customThunderDecalPrefab, gPos, Quaternion.identity)
                    : BuildSoftThunderDecal(gPos, 5.2f);
            }
            else if (pick == 1)
            {
                actionState = ActionState.LightningCast;
                stateTimer = phase2Storm ? 1.85f : 1.65f;
                TriggerAttackTelegraph(perilous: false, durationSec: 0.52f);
                StartCoroutine(DelayedLightningArrayRoutine());
            }
            else
            {
                actionState = ActionState.SunMoonCharge;
                stateTimer = phase2Storm ? 1.18f : 1.35f;
                TriggerAttackTelegraph(perilous: true, durationSec: stateTimer - 0.05f);
                SpawnThunderArcs(transform.position + Vector3.up * 2.2f, 20);
                Toast.Show("夔影蓄聚日月雷光 · 速退或重击打断！", 1.8f);
            }
        }

        void TickStompWindup(float dt)
        {
            FaceTargetPlanar(targetPlayer.position, dt * 0.8f);
            transform.localScale = Vector3.Lerp(transform.localScale,
                new Vector3(baseLocalScale.x * 0.94f, baseLocalScale.y * 1.15f, baseLocalScale.z * 0.94f), dt * 8f);
            if (activeStompDecal != null)
            {
                float progress = 1f - Mathf.Clamp01(stateTimer / 0.64f);
                float ringScale = Mathf.Lerp(5.2f * 0.95f, 5.2f * 2.0f, progress);
                activeStompDecal.transform.localScale = Vector3.one * ringScale;
                activeStompDecal.transform.Rotate(0f, 0f, 90f * dt, Space.Self);
            }

            stateTimer -= dt;
            if (stateTimer <= 0f)
            {
                Vector3 toP = targetPlayer.position - transform.position;
                toP.y = 0f;
                float dist = toP.magnitude;
                if (dist > 4.2f)
                {
                    // 中远距独足跃空弹道砸击（+3.4m 抛物线最高点 -> t^2 重力加速震地！）
                    leapStartPos = transform.position;
                    Vector3 dir = toP / Mathf.Max(0.01f, dist);
                    leapTargetPos = targetPlayer.position - dir * 2.25f;
                    leapTargetPos.y = targetPlayer.position.y;
                    leapElapsed = 0f;
                    leapDuration = phase2Storm ? 0.48f : 0.56f;
                    if (NineHeavenV4VfxAAA.Available) NineHeavenV4VfxAAA.EmitFootDust(transform.position, 2.2f);
                    actionState = ActionState.StompLeap;
                    return;
                }
                ExecuteThunderStompImpact();
            }
        }

        void TickStompLeap(float dt)
        {
            leapElapsed += dt;
            float u = Mathf.Clamp01(leapElapsed / Mathf.Max(0.1f, leapDuration));
            Vector3 p = Vector3.Lerp(leapStartPos, leapTargetPos, u);
            float heightArc = u < 0.55f
                ? Mathf.Sin((u / 0.55f) * Mathf.PI * 0.5f) * 3.4f
                : Mathf.Lerp(3.4f, 0f, Mathf.Pow((u - 0.55f) / 0.45f, 2f));
            p.y = Mathf.Lerp(leapStartPos.y, leapTargetPos.y, u) + heightArc;
            transform.position = p;
            FaceTargetPlanar(targetPlayer.position, dt * 1.8f);
            if (u >= 1f)
                ExecuteThunderStompImpact();
        }

        void ExecuteThunderStompImpact()
        {
            ClearStompDecal();
            Sfx.HeavyHit();
            Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnCloudSlam3A(transform.position);
            if (NineHeavenV4VfxAAA.Available)
                NineHeavenV4VfxAAA.SpawnKuiThunderStrike(transform.position, 5.2f, preview: false);
            else
                SpawnThunderArcs(transform.position + Vector3.up * 0.4f, 22);

            // 贴地雷震波支持立棍撑高 > 1.65m 凌空躲避！
            float perchY = (StaffFocusStanceSystem.Instance != null && StaffFocusStanceSystem.Instance.IsPillarPerching)
                ? StaffFocusStanceSystem.Instance.PillarPerchHeight : 0f;
            if (perchY <= 1.65f)
                TryDealSphereHit(transform.position + Vector3.up * 0.9f, 5.2f, baseAttackDamage * (phase2Storm ? 1.28f : 1.18f), 12f, true);
            actionState = ActionState.StompImpact;
            stateTimer = phase2Storm ? 0.66f : 0.78f;
            MarkPunishWindow(stateTimer);
        }

        void TickSunMoonCharge(float dt)
        {
            FaceTargetPlanar(targetPlayer.position, dt * 0.4f);
            float pulse = 1f + Mathf.Sin(Time.time * 24f) * 0.04f;
            transform.localScale = baseLocalScale * pulse;

            stateTimer -= dt;
            if (stateTimer <= 0f)
            {
                Sfx.HeavyHit();
                SpawnThunderArcs(transform.position + Vector3.up * 1.8f, 30);
                TryDealSphereHit(transform.position + Vector3.up * 1.0f, 7.2f, baseAttackDamage * 1.35f, 13f, true);
                actionState = ActionState.Recover;
                stateTimer = 0.85f;
                MarkPunishWindow(0.85f);
                nextMoveAt = Time.time + 2.0f;
            }
        }

        void TickRecoverable(float dt)
        {
            transform.localScale = Vector3.Lerp(transform.localScale, baseLocalScale, dt * 7f);
            stateTimer -= dt;
            if (stateTimer <= 0f)
            {
                actionState = ActionState.Approach;
                nextMoveAt = Time.time + 1.55f;
            }
        }

        IEnumerator DelayedLightningArrayRoutine()
        {
            int bolts = phase2Storm ? 5 : 3;
            for (int i = 0; i < bolts; i++)
            {
                if (IsDead || targetPlayer == null) yield break;
                Vector3 pos = targetPlayer.position + new Vector3(Random.Range(-0.9f, 0.9f), 0f, Random.Range(-0.9f, 0.9f));
                if (Physics.Raycast(pos + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
                    pos = hit.point + Vector3.up * 0.05f;
                StartCoroutine(SingleLightningStrikeRoutine(pos));
                yield return new WaitForSeconds(phase2Storm ? 0.34f : 0.45f);
            }
        }

        IEnumerator SingleLightningStrikeRoutine(Vector3 groundPos)
        {
            GameObject decal = customThunderDecalPrefab != null
                ? Instantiate(customThunderDecalPrefab, groundPos, Quaternion.identity)
                : BuildSoftThunderDecal(groundPos, lightningRadius);

            float delay = phase2Storm ? lightningDelaySec * 0.80f : lightningDelaySec;
            float elapsed = 0f;
            while (elapsed < delay)
            {
                if (IsDead)
                {
                    if (decal != null) Destroy(decal);
                    yield break;
                }
                elapsed += Time.deltaTime;
                if (decal != null && customThunderDecalPrefab == null)
                {
                    decal.transform.Rotate(0f, 0f, 65f * Time.deltaTime, Space.Self);
                }
                yield return null;
            }

            if (decal != null) Destroy(decal);
            if (IsDead) yield break;

            Sfx.HeavyHit();
            if (NineHeavenV4VfxAAA.Available)
                NineHeavenV4VfxAAA.SpawnKuiThunderStrike(groundPos, lightningRadius * 1.15f, preview: false);
            else
                SpawnThunderArcs(groundPos + Vector3.up * 1.4f, 24);
            // 点名天雷自天而降，不可靠立棍躲避（逼迫玩家闪身！）
            TryDealSphereHit(groundPos + Vector3.up * 1.6f, lightningRadius + 0.35f, baseAttackDamage * (phase2Storm ? 1.32f : 1.22f), 10f, true);
        }

        static GameObject BuildSoftThunderDecal(Vector3 pos, float radius)
        {
            EnsureTextures();
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Kui_ThunderSigilDecal";
            Destroy(go.GetComponent<Collider>());
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = Vector3.one * (radius * 1.9f);

            Shader sh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { mainTexture = thunderDecalTex };
            Vfx.ApplyColor(mat, new Color(0.68f, 0.84f, 0.96f, 0.65f));
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        void SpawnThunderArcs(Vector3 pos, int count)
        {
            if (customVfxPrefab != null)
            {
                var inst = Instantiate(customVfxPrefab, pos, Quaternion.identity);
                Destroy(inst, 1.5f);
                return;
            }

            EnsureTextures();
            var go = new GameObject("Kui_ThunderArcs");
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.44f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.76f, 0.90f, 1.0f, 0.85f),
                new Color(0.82f, 0.72f, 0.48f, 0.55f));
            var emit = ps.emission;
            emit.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.55f;
            var pr = go.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { mainTexture = thunderArcTex };
            Vfx.ApplyColor(mat, Color.white);
            pr.sharedMaterial = mat;
            ps.Emit(count);
            Destroy(go, 0.95f);
        }

        static void EnsureTextures()
        {
            if (thunderDecalTex == null)
            {
                const int sz = 128;
                thunderDecalTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float u = (x - half) / half;
                    float v = (y - half) / half;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float ang = Mathf.Atan2(v, u);
                    float outer = Mathf.Exp(-Mathf.Pow((r - 0.84f) * 14f, 2f));
                    float inner = Mathf.Exp(-Mathf.Pow((r - 0.56f) * 12f, 2f)) * 0.7f;
                    float rays = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 4f)), 14f) * Mathf.Clamp01(1f - r) * 0.65f;
                    float fade = 1f - Mathf.Clamp01((r - 0.90f) / 0.10f);
                    float a = Mathf.Clamp01((outer + inner + rays) * fade);
                    px[y * sz + x] = new Color(0.88f, 0.95f, 1f, a);
                }
                thunderDecalTex.SetPixels(px);
                thunderDecalTex.Apply(false, true);
            }

            if (thunderArcTex == null)
            {
                const int sz = 64;
                thunderArcTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[sz * sz];
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float r = Vector2.Distance(new Vector2(x, y), new Vector2(half, half)) / half;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f);
                    px[y * sz + x] = new Color(1f, 1f, 1f, a);
                }
                thunderArcTex.SetPixels(px);
                thunderArcTex.Apply(false, true);
            }
        }
    }
}
