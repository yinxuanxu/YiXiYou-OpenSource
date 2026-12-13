using System;
using UnityEngine;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Abilities
{
    /// <summary>
    /// 经典西游神通 · 安身法 / 画地为牢（默认按键 H，零键位冲突）：
    /// - 严格写实表现（彻底摒弃平贴悬浮 Quad 塑料片）：
    ///   1. 72 段射线实时贴合台阶/山坡地形的双层 3D 环线（底层焦炭灰痕 + 上层暗金活炭火脉），起手 0.42s 绕身一笔画成；
    ///   2. 沿真实贴地台阶轮廓持续燃起低矮写实暖炭火舌（复用项目手绘 SkillPaint/Flame）、升腾火星（Vfx/SmashFlash）与极淡灰烟（Vfx/SmashDust）；
    ///   3. 圈心悬置实时暖火动态点光（Perlin 呼吸摇曳），将真实篝火暖光投射到悟空盔甲与九重天石阶上！
    /// - 战斗效用：立于 4.2m 禁域内 9.5 秒持续缓回气血（+9/s）与法力（+11/s），并实时减免 25% 所受伤害。
    /// </summary>
    public sealed class SafeCircleAbility : MonoBehaviour
    {
        [Header("按键与参数（H 键与全项目零冲突）")]
        public KeyCode castKey = KeyCode.H;
        public float manaCost = 20f;
        public float cooldown = 18f;
        public float duration = 9.5f;
        public float radius = 4.2f;
        public float healPerSec = 9f;
        public float manaPerSec = 11f;
        [Range(0f, 0.5f)] public float damageReductionRatio = 0.25f;

        [Header("可选替换写实特效 Prefab（留空使用贴地形火炭金环 + 实景火光）")]
        public GameObject customCircleVfxPrefab;

        public static SafeCircleAbility Instance { get; private set; }
        public static event Action<Vector3, float> CirclePlaced;

        public bool IsCircleActive => circleRoot != null && Time.time < circleUntil;
        public float EffectiveRadius => radius + SpellTalentCatalog.Rank(SpellTalentId.SafeSanctuary) * 0.7f;
        public bool IsPlayerInside => IsCircleActive && Vector3.Distance(Flatten(transform.position), Flatten(circleCenter)) <= EffectiveRadius;
        public float CooldownRemaining => Mathf.Max(0f, readyAt - Time.time);

        const int RingSegments = 72;
        const float DrawInDuration = 0.42f;

        float readyAt = -99f;
        float circleStartTime;
        float circleUntil;
        Vector3 circleCenter;
        readonly Vector3[] ringPoints = new Vector3[RingSegments + 1];

        GameObject circleRoot;
        LineRenderer ashLine;
        LineRenderer emberLine;
        Material ashMat;
        Material emberMat;
        Light hearthLight;
        ParticleSystem flamePs;
        ParticleSystem cinderPs;
        ParticleSystem smokePs;
        float nextFlameEmit;
        float nextCinderEmit;
        float nextSmokeEmit;
        int lastDrawnVertexCount;

        Damageable playerHealth;
        ManaPool playerMana;

        static Texture2D cachedFlameTex;
        static Texture2D cachedDustTex;
        static Texture2D cachedFlashTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            CirclePlaced = null;
            cachedFlameTex = null;
            cachedDustTex = null;
            cachedFlashTex = null;
        }

        void Awake()
        {
            Instance = this;
            playerHealth = GetComponent<Damageable>();
            playerMana = GetComponent<ManaPool>();
        }

        void OnEnable()
        {
            Instance = this;
            if (playerHealth != null)
            {
                playerHealth.Damaged -= HandlePlayerDamaged;
                playerHealth.Damaged += HandlePlayerDamaged;
            }
        }

        void OnDisable()
        {
            if (playerHealth != null)
                playerHealth.Damaged -= HandlePlayerDamaged;
            ClearCircle();
        }

        void OnDestroy()
        {
            if (playerHealth != null)
                playerHealth.Damaged -= HandlePlayerDamaged;
            if (Instance == this) Instance = null;
            ClearCircle();
        }

        void HandlePlayerDamaged(DamageInfo info)
        {
            if (!IsPlayerInside || playerHealth == null || !playerHealth.IsAlive) return;
            float dr = Mathf.Clamp(damageReductionRatio + SpellTalentCatalog.Rank(SpellTalentId.SafeWard) * 0.08f, 0f, 0.65f);
            if (info.amount <= 0f || dr <= 0f) return;
            playerHealth.Heal(info.amount * dr);
        }

        public bool IsUnlocked()
        {
            if (UnifiedSaveManager.HasAbility("safeCircle")) return true;
            var cloud = CloudSomersaultController.Instance;
            return cloud != null && cloud.allowDevFreeFlight;
        }

        void Update()
        {
            if (IsCircleActive)
            {
                UpdateCircleVisuals();

                if (IsPlayerInside)
                {
                    // 【玄金云龙甲 · 四件云龙乘风】叠加【安身法 · 甘露】修行加成
                    float regenMult = (Inventory.GetSetEquippedCount(ItemDb.SetObsidianDragon) >= 4 ? 1.35f : 1.0f)
                        * (1f + SpellTalentCatalog.Rank(SpellTalentId.SafeMend) * 0.35f);
                    if (playerHealth != null && playerHealth.IsAlive)
                        playerHealth.Heal(healPerSec * regenMult * Time.deltaTime);
                    if (playerMana != null)
                        playerMana.Restore(manaPerSec * regenMult * Time.deltaTime);
                    if (SpellTalentCatalog.Has(SpellTalentId.SafeEmber))
                        Zaomeng.Systems.Combat.StaffFocusStanceSystem.Instance?.AddFocus(22f * Time.deltaTime, silent: true);
                }
            }
            else if (circleRoot != null)
            {
                ClearCircle();
            }

            if (MainMenu.IsOpen || InkGoldUI.IsInputBlocked || (playerHealth != null && !playerHealth.IsAlive))
                return;

            if (Input.GetKeyDown(castKey))
                TryCast();
        }

        public bool TryCast()
        {
            if (!IsUnlocked())
            {
                Toast.Show("神通「安身法」尚未解封（开发期按 F7 即可解锁体验）", 2.0f);
                return false;
            }
            if (Time.time < readyAt)
            {
                Toast.Show($"安身法调息中（{CooldownRemaining:0.0}s）", 1.2f);
                return false;
            }
            if (playerMana != null && !playerMana.Has(manaCost))
            {
                Sfx.NoMana();
                Toast.Show("法力不足，无法画地安身", 1.5f);
                return false;
            }

            if (playerMana != null) playerMana.TrySpend(manaCost);
            float actualCd = Mathf.Max(6f, cooldown - SpellTalentCatalog.Rank(SpellTalentId.SafeWard) * 2.0f);
            float actualDur = duration + SpellTalentCatalog.Rank(SpellTalentId.SafeSanctuary) * 2.0f;
            float effRad = EffectiveRadius;
            readyAt = Time.time + actualCd;

            Vector3 center = transform.position;
            if (Physics.Raycast(center + Vector3.up * 1.6f, Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
                center = hit.point;

            circleCenter = center;
            circleStartTime = Time.time;
            circleUntil = Time.time + actualDur;
            SampleTerrainRing(center, effRad);
            SpawnCircle(center, effRad, actualDur);
            Sfx.Skill();
            CirclePlaced?.Invoke(center, effRad);
            int drPct = Mathf.RoundToInt(Mathf.Clamp(damageReductionRatio + SpellTalentCatalog.Rank(SpellTalentId.SafeWard) * 0.08f, 0f, 0.65f) * 100f);
            Toast.Show($"画地为牢 · 圈内回气回灵并减伤 {drPct}%", 2.0f);
            return true;
        }

        /// <summary>沿 72 个方位逐点向下射线贴合石阶、斜坡与岩石表面，彻底杜绝穿模与悬空塑料感。</summary>
        void SampleTerrainRing(Vector3 center, float effRad)
        {
            float baseYaw = transform.eulerAngles.y * Mathf.Deg2Rad;
            for (int i = 0; i <= RingSegments; i++)
            {
                float ang = baseYaw + (Mathf.PI * 2f * i) / RingSegments;
                Vector3 sample = center + new Vector3(Mathf.Cos(ang) * effRad, 0f, Mathf.Sin(ang) * effRad);
                if (Physics.Raycast(sample + Vector3.up * 2.6f, Vector3.down, out RaycastHit hit, 6.5f, ~0, QueryTriggerInteraction.Ignore))
                    ringPoints[i] = hit.point + hit.normal * 0.045f;
                else
                    ringPoints[i] = sample + Vector3.up * 0.045f;
            }
        }

        void SpawnCircle(Vector3 groundPos, float effRad, float effDur)
        {
            ClearCircle();
            var vfx3a = Zaomeng.Systems.Combat.Vfx3ARegistry.Resolve(customCircleVfxPrefab, Zaomeng.Systems.Combat.Vfx3ARegistry.KeySafeCircleSanctuary);
            if (vfx3a != null)
            {
                circleRoot = Instantiate(vfx3a, groundPos, Quaternion.identity);
                return;
            }
            var built3a = Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnSafeCircle3A(groundPos, effRad, effDur);
            if (built3a != null)
            {
                circleRoot = built3a;
                return;
            }

            EnsureTextures();
            circleRoot = new GameObject("SafeCircle_EmberSanctuary");
            circleRoot.transform.position = groundPos;

            Shader smokeSh = RuntimeMaterials.PreferredSmokeParticleShader;
            Shader addSh = RuntimeMaterials.PreferredAdditiveParticleShader;

            // 1. 底层贴地焦炭灰痕（绕 X 轴 90° + TransformZ 使其真正平贴石阶表面）
            var ashGo = new GameObject("ScorchedAshTrack");
            ashGo.transform.SetParent(circleRoot.transform, false);
            ashGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ashLine = ashGo.AddComponent<LineRenderer>();
            ashLine.useWorldSpace = true;
            ashLine.loop = false;
            ashLine.startWidth = 0.34f;
            ashLine.endWidth = 0.34f;
            ashLine.numCornerVertices = 2;
            ashLine.numCapVertices = 2;
            ashLine.alignment = LineAlignment.TransformZ;
            ashLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ashLine.receiveShadows = false;
            ashMat = new Material(smokeSh) { color = new Color(0.06f, 0.05f, 0.04f, 0.62f) };
            ashLine.sharedMaterial = ashMat;
            ashLine.positionCount = 0;

            // 2. 上层暗金活炭火脉（低饱和余烬红金，绝非刺眼霓虹黄）
            var emberGo = new GameObject("LivingEmberVein");
            emberGo.transform.SetParent(circleRoot.transform, false);
            emberLine = emberGo.AddComponent<LineRenderer>();
            emberLine.useWorldSpace = true;
            emberLine.loop = false;
            emberLine.startWidth = 0.095f;
            emberLine.endWidth = 0.095f;
            emberLine.numCornerVertices = 2;
            emberLine.numCapVertices = 2;
            emberLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            emberLine.receiveShadows = false;
            emberMat = new Material(addSh) { color = new Color(1.0f, 0.46f, 0.14f, 0.88f) };
            if (emberMat.HasProperty("_Intensity")) emberMat.SetFloat("_Intensity", 1.35f);
            emberLine.sharedMaterial = emberMat;
            emberLine.positionCount = 0;

            // 3. 真实篝火暖光点光源（直接把火光打到悟空盔甲与石阶法线上）
            var lightGo = new GameObject("HearthWarmLight");
            lightGo.transform.SetParent(circleRoot.transform, false);
            lightGo.transform.position = groundPos + Vector3.up * 0.95f;
            hearthLight = lightGo.AddComponent<Light>();
            hearthLight.type = LightType.Point;
            hearthLight.color = new Color(1.0f, 0.52f, 0.18f);
            hearthLight.range = 8.5f;
            hearthLight.intensity = 0f;
            hearthLight.renderMode = LightRenderMode.ForcePixel;

            // 4. 贴地形低矮写实火舌粒子系统（复用 SkillPaint/Flame）
            flamePs = CreateRingEmitter("GroundEmberFlames", addSh, cachedFlameTex,
                lifetimeMin: 0.42f, lifetimeMax: 0.78f,
                speedMin: 0.25f, speedMax: 0.58f,
                sizeMin: 0.34f, sizeMax: 0.62f,
                startCol: new Color(0.96f, 0.44f, 0.12f, 0.44f),
                endCol: new Color(0.55f, 0.14f, 0.04f, 0f),
                maxParticles: 96, stretched: false);

            // 5. 升腾细微火星（复用 Vfx/SmashFlash）
            cinderPs = CreateRingEmitter("RisingCinders", addSh, cachedFlashTex,
                lifetimeMin: 1.0f, lifetimeMax: 1.9f,
                speedMin: 0.45f, speedMax: 1.05f,
                sizeMin: 0.045f, sizeMax: 0.09f,
                startCol: new Color(1.0f, 0.72f, 0.28f, 0.90f),
                endCol: new Color(0.95f, 0.32f, 0.06f, 0f),
                maxParticles: 72, stretched: false);

            // 6. 极淡灰暖焦烟（复用 Vfx/SmashDust）
            smokePs = CreateRingEmitter("WarmAshSmoke", smokeSh, cachedDustTex,
                lifetimeMin: 1.6f, lifetimeMax: 2.6f,
                speedMin: 0.22f, speedMax: 0.50f,
                sizeMin: 0.45f, sizeMax: 0.92f,
                startCol: new Color(0.36f, 0.33f, 0.30f, 0.16f),
                endCol: new Color(0.24f, 0.24f, 0.24f, 0f),
                maxParticles: 40, stretched: false);

            lastDrawnVertexCount = 0;
            nextFlameEmit = Time.time;
            nextCinderEmit = Time.time;
            nextSmokeEmit = Time.time;
        }

        ParticleSystem CreateRingEmitter(string objName, Shader shader, Texture2D tex,
            float lifetimeMin, float lifetimeMax, float speedMin, float speedMax,
            float sizeMin, float sizeMax, Color startCol, Color endCol, int maxParticles, bool stretched)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(circleRoot.transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetimeMin, lifetimeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = startCol;
            main.maxParticles = maxParticles;

            var em = ps.emission;
            em.enabled = false;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(startCol, 0f), new GradientColorKey(endCol, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.18f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.65f), new Keyframe(0.35f, 1.0f), new Keyframe(1f, 0.45f)));

            var pr = go.GetComponent<ParticleSystemRenderer>();
            if (stretched)
            {
                pr.renderMode = ParticleSystemRenderMode.Stretch;
                pr.lengthScale = 2.0f;
            }
            var m = new Material(shader) { mainTexture = tex, color = Color.white };
            if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", 1.15f);
            pr.sharedMaterial = m;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            return ps;
        }

        void UpdateCircleVisuals()
        {
            if (circleRoot == null) return;

            float elapsed = Time.time - circleStartTime;
            float remain = circleUntil - Time.time;
            float drawFrac = Mathf.Clamp01(elapsed / DrawInDuration);
            float fadeOut = Mathf.Clamp01(remain / 1.4f);
            float flicker = 0.84f + 0.16f * Mathf.PerlinNoise(Time.time * 4.5f, 1.7f);

            // 1. 0.42s 绕身一笔画圆动画（逐段贴合真实地形坐标）
            int targetCount = Mathf.Clamp(Mathf.CeilToInt(drawFrac * RingSegments) + 1, 2, RingSegments + 1);
            if (ashLine != null && emberLine != null && targetCount != lastDrawnVertexCount)
            {
                ashLine.positionCount = targetCount;
                emberLine.positionCount = targetCount;
                for (int i = 0; i < targetCount; i++)
                {
                    ashLine.SetPosition(i, ringPoints[i]);
                    emberLine.SetPosition(i, ringPoints[i] + Vector3.up * 0.015f);
                }

                // 笔尖划过石面瞬间迸起火星与灰烟
                if (cinderPs != null && targetCount > lastDrawnVertexCount)
                {
                    Vector3 tip = ringPoints[targetCount - 1];
                    for (int k = 0; k < 2; k++)
                    {
                        var ep = new ParticleSystem.EmitParams
                        {
                            position = tip + Vector3.up * 0.05f,
                            velocity = new Vector3(UnityEngine.Random.Range(-0.8f, 0.8f), UnityEngine.Random.Range(0.9f, 2.0f), UnityEngine.Random.Range(-0.8f, 0.8f))
                        };
                        cinderPs.Emit(ep, 1);
                    }
                }
                lastDrawnVertexCount = targetCount;
            }

            if (ashMat != null)
                ashMat.color = new Color(0.06f, 0.05f, 0.04f, 0.62f * fadeOut);
            if (emberMat != null)
                emberMat.color = new Color(1.0f, 0.46f * flicker, 0.14f, 0.86f * flicker * fadeOut);

            if (hearthLight != null)
                hearthLight.intensity = 1.85f * drawFrac * fadeOut * flicker;

            // 2. 沿已画出的真实台阶坐标点发射低矮火舌、升腾火星与极淡焦烟
            int maxIdx = Mathf.Max(1, lastDrawnVertexCount - 1);
            if (fadeOut > 0.15f && flamePs != null && Time.time >= nextFlameEmit)
            {
                nextFlameEmit = Time.time + 0.028f;
                int idx = UnityEngine.Random.Range(0, maxIdx);
                Vector3 p = ringPoints[idx] + new Vector3(UnityEngine.Random.Range(-0.08f, 0.08f), 0.12f, UnityEngine.Random.Range(-0.08f, 0.08f));
                var ep = new ParticleSystem.EmitParams
                {
                    position = p,
                    velocity = new Vector3(UnityEngine.Random.Range(-0.12f, 0.12f), UnityEngine.Random.Range(0.28f, 0.56f), UnityEngine.Random.Range(-0.12f, 0.12f))
                };
                flamePs.Emit(ep, 1);
            }

            if (fadeOut > 0.15f && cinderPs != null && Time.time >= nextCinderEmit)
            {
                nextCinderEmit = Time.time + 0.055f;
                int idx = UnityEngine.Random.Range(0, maxIdx);
                var ep = new ParticleSystem.EmitParams
                {
                    position = ringPoints[idx] + Vector3.up * 0.08f,
                    velocity = new Vector3(UnityEngine.Random.Range(-0.28f, 0.28f), UnityEngine.Random.Range(0.55f, 1.20f), UnityEngine.Random.Range(-0.28f, 0.28f))
                };
                cinderPs.Emit(ep, 1);
            }

            if (fadeOut > 0.15f && smokePs != null && Time.time >= nextSmokeEmit)
            {
                nextSmokeEmit = Time.time + 0.16f;
                int idx = UnityEngine.Random.Range(0, maxIdx);
                var ep = new ParticleSystem.EmitParams
                {
                    position = ringPoints[idx] + Vector3.up * 0.25f,
                    velocity = new Vector3(UnityEngine.Random.Range(-0.15f, 0.15f), UnityEngine.Random.Range(0.26f, 0.48f), UnityEngine.Random.Range(-0.15f, 0.15f))
                };
                smokePs.Emit(ep, 1);
            }
        }

        void ClearCircle()
        {
            if (circleRoot != null)
            {
                Destroy(circleRoot);
                circleRoot = null;
            }
            if (ashMat != null) { Destroy(ashMat); ashMat = null; }
            if (emberMat != null) { Destroy(emberMat); emberMat = null; }
            ashLine = null;
            emberLine = null;
            hearthLight = null;
            flamePs = null;
            cinderPs = null;
            smokePs = null;
            lastDrawnVertexCount = 0;
        }

        static Vector3 Flatten(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static void EnsureTextures()
        {
            if (cachedFlameTex == null) cachedFlameTex = Resources.Load<Texture2D>("SkillPaint/Flame");
            if (cachedDustTex == null) cachedDustTex = Resources.Load<Texture2D>("Vfx/SmashDust");
            if (cachedFlashTex == null) cachedFlashTex = Resources.Load<Texture2D>("Vfx/SmashFlash");
        }

        void OnGUI()
        {
            if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen || !IsUnlocked()) return;

            float s = InkGoldUI.FitScale;
            float cd = CooldownRemaining;
            bool ready = cd <= 0.05f;
            bool active = IsCircleActive;
            float hudA = HudImmersionCoordinator.GetCombatHudAlpha(null, null, active || !ready);
            if (hudA <= 0.01f) return;

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, hudA);
            Rect r = HudImmersionCoordinator.GetAbilitySlotRect(1, 0, s);
            InkGoldUI.DrawKunlunCard(r, (ready || active) ? 0.86f : 0.65f, selected: active, goldAccent: ready || active);
            string txt = active ? $"[H] {(circleUntil - Time.time):0.0}s" : (ready ? "[H] 安身" : $"[H] {cd:0.0}s");
            InkGoldUI.DrawText(r, txt, InkGoldUI.SansFont, Mathf.RoundToInt(12f * s),
                active ? InkGoldUI.KunlunCyan : (ready ? InkGoldUI.JadeWhite : InkGoldUI.InkMuted), TextAnchor.MiddleCenter);
            GUI.color = prev;
        }
    }
}
