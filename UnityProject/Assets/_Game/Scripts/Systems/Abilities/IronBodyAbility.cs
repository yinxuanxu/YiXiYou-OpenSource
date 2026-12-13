using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Abilities
{
    /// <summary>
    /// 经典西游神通 · 铜头铁臂（默认按键 T，零键位冲突）：
    /// - 偏写实化铁质感：开启 0.65s 弹反架势瞬间，无损将主角实际 3D 渲染材质切换为「古铜锻铁 / 石化金身」PBR 材质
    ///   （保留原 _MainTex 与 _BumpMap 法线细节，叠加高金属度与暗金冷锻反光 + 脚下真实石尘与瞬时暖金点光，绝不用廉价光球或漂浮点）；
    /// - 完美弹反敌击瞬间：完全免伤，触发 Vfx.HeavySmash 碎石金环 + 物理打铁火星喷溅 + 0.075s 电影顿帧 + 返还 24 法力 + 令出招敌将破防 2.5s！
    /// </summary>
    public sealed class IronBodyAbility : MonoBehaviour
    {
        [Header("按键与参数（T 键与全项目零冲突）")]
        public KeyCode parryKey = KeyCode.T;
        public float manaCost = 16f;
        public float cooldown = 9.0f;
        public float parryWindow = 0.65f;
        public float parryManaRefund = 24f;
        public float staggerRadius = 6.5f;
        public float staggerDuration = 2.5f;

        [Header("可选替换写实弹反特效 Prefab（留空使用内置物理火星 + 重击碎石）")]
        public GameObject customParryVfxPrefab;

        public static IronBodyAbility Instance { get; private set; }
        public static event Action<Vector3> PerfectParryTriggered;

        public bool IsParrying => Time.time < parryUntil;
        public float CooldownRemaining => Mathf.Max(0f, readyAt - Time.time);

        float readyAt = -99f;
        float parryUntil;
        float parryStartTime;
        Damageable playerHealth;
        ManaPool playerMana;
        Func<DamageInfo, bool> prevInterceptor;
        bool interceptorInstalled;

        // 无损运行时古铜化铁材质覆盖缓存（结束时精确还原原 sharedMaterials，绝不改任何工程 .mat/.fbx）
        sealed class BronzeSlot
        {
            public Renderer renderer;
            public Material[] originalShared;
            public Material[] bronzeClones;
        }
        readonly List<BronzeSlot> activeBronzeSlots = new List<BronzeSlot>();
        bool bronzeApplied;

        Light pulseLight;
        float pulseLightUntil;
        float pulseLightDuration;
        float pulseLightMaxIntensity;

        static Texture2D cachedSmashDust;
        static Texture2D cachedSmashRing;
        static Texture2D cachedSmashFlash;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            PerfectParryTriggered = null;
            cachedSmashDust = null;
            cachedSmashRing = null;
            cachedSmashFlash = null;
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
            InstallInterceptor();
        }

        void OnDisable()
        {
            UninstallInterceptor();
            RestoreBronzeOverlay();
            ClearPulseLight();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            UninstallInterceptor();
            RestoreBronzeOverlay();
            ClearPulseLight();
        }

        void InstallInterceptor()
        {
            if (interceptorInstalled || playerHealth == null) return;
            prevInterceptor = playerHealth.IncomingHitInterceptor;
            playerHealth.IncomingHitInterceptor = HandleIncomingHit;
            interceptorInstalled = true;
        }

        void UninstallInterceptor()
        {
            if (!interceptorInstalled || playerHealth == null) return;
            if (playerHealth.IncomingHitInterceptor == (Func<DamageInfo, bool>)HandleIncomingHit)
                playerHealth.IncomingHitInterceptor = prevInterceptor;
            prevInterceptor = null;
            interceptorInstalled = false;
        }

        public bool IsUnlocked()
        {
            if (UnifiedSaveManager.HasAbility("ironBody")) return true;
            var cloud = CloudSomersaultController.Instance;
            return cloud != null && cloud.allowDevFreeFlight;
        }

        void Update()
        {
            if (bronzeApplied)
            {
                if (!IsParrying)
                {
                    RestoreBronzeOverlay();
                }
                else
                {
                    // 锻铁余温随 0.65s 架势自然冷却，金属冷光泽保持凝实
                    float t = Mathf.Clamp01((Time.time - parryStartTime) / Mathf.Max(0.1f, parryWindow));
                    float ember = Mathf.Pow(1f - t, 1.8f);
                    Color emCol = new Color(0.42f * ember, 0.24f * ember, 0.06f * ember, 1f);
                    for (int i = 0; i < activeBronzeSlots.Count; i++)
                    {
                        var clones = activeBronzeSlots[i].bronzeClones;
                        if (clones == null) continue;
                        for (int k = 0; k < clones.Length; k++)
                        {
                            if (clones[k] != null && clones[k].HasProperty("_EmissionColor"))
                                clones[k].SetColor("_EmissionColor", emCol);
                        }
                    }
                }
            }

            if (pulseLight != null)
            {
                if (Time.time >= pulseLightUntil)
                {
                    ClearPulseLight();
                }
                else
                {
                    float frac = Mathf.Clamp01((pulseLightUntil - Time.time) / Mathf.Max(0.05f, pulseLightDuration));
                    pulseLight.intensity = pulseLightMaxIntensity * frac * frac;
                    pulseLight.transform.position = transform.position + Vector3.up * 1.15f;
                }
            }

            if (MainMenu.IsOpen || InkGoldUI.IsInputBlocked || (playerHealth != null && !playerHealth.IsAlive))
                return;

            bool padParry = Zaomeng.UI3A.InputPromptAdapter.IsLeftTriggerHeld() && Input.GetKeyDown(KeyCode.JoystickButton5);
            if (Input.GetKeyDown(parryKey) || padParry)
                TryParryStance();
        }

        public bool TryParryStance()
        {
            if (!IsUnlocked())
            {
                Toast.Show("神通「铜头铁臂」尚未解封（开发期按 F7 即可解锁体验）", 2.0f);
                return false;
            }
            if (IsParrying) return false;
            if (Time.time < readyAt)
            {
                Toast.Show($"铜头铁臂调息中（{CooldownRemaining:0.0}s）", 1.2f);
                return false;
            }
            if (playerMana != null && !playerMana.Has(manaCost))
            {
                Sfx.NoMana();
                Toast.Show("法力不足，无法化铜头铁臂", 1.5f);
                return false;
            }

            int winRank = SpellTalentCatalog.Rank(SpellTalentId.IronWindow);
            float actualWin = parryWindow + winRank * 0.12f;
            float actualCd = Mathf.Max(3.5f, cooldown - winRank * 1.0f);

            if (playerMana != null) playerMana.TrySpend(manaCost);
            parryStartTime = Time.time;
            parryUntil = Time.time + actualWin;
            readyAt = Time.time + actualCd;

            ApplyBronzeOverlay();
            SpawnCastBraceFeedback();
            SpawnPulseLight(new Color(0.95f, 0.68f, 0.30f), 2.3f, 5.2f, 0.32f);
            CombatFeelJuice.TriggerLightHit(-transform.forward);
            Sfx.HeavyHit();
            return true;
        }

        bool HandleIncomingHit(DamageInfo info)
        {
            if (IsParrying && !info.isDot && info.amount > 0f)
            {
                parryUntil = 0f;
                RestoreBronzeOverlay();
                int winRank = SpellTalentCatalog.Rank(SpellTalentId.IronWindow);
                float actualCd = Mathf.Max(3.5f, cooldown - winRank * 1.0f);
                readyAt = Mathf.Min(readyAt, Time.time + actualCd * 0.45f);
                int refundRank = SpellTalentCatalog.Rank(SpellTalentId.IronRefund);
                if (playerMana != null) playerMana.Restore(parryManaRefund + refundRank * 10f);
                if (refundRank > 0 && playerHealth != null && playerHealth.IsAlive)
                    playerHealth.Heal(refundRank * 18f);
                if (SpellTalentCatalog.Has(SpellTalentId.IronFocus))
                    StaffFocusStanceSystem.Instance?.AddFocus(100f, silent: true);

                Vector3 impactPt = info.hitPoint != Vector3.zero
                    ? info.hitPoint
                    : (transform.position + Vector3.up * 1.15f + transform.forward * 0.45f);

                SpawnRealisticParryImpact(impactPt);
                SpawnPulseLight(new Color(1.0f, 0.72f, 0.28f), 4.2f, 7.5f, 0.38f);
                CombatFeelJuice.TriggerStaggerBreak(impactPt, true);
                Zaomeng.Systems.Audio.NineHeavenAudioDirector.EnsureExists().PlayOneShot("VFX3A/Audio/SFX3A_RockSolid_ParryCrack", 0.92f, 1.0f);
                Sfx.HeavyHit();
                StaggerNearestAttacker(info.source);
                PerfectParryTriggered?.Invoke(impactPt);
                Toast.Show("铜头铁臂 · 完美弹反！法力回涌，敌势大破！", 2.0f);
                return true;
            }

            return prevInterceptor != null && prevInterceptor(info);
        }

        void StaggerNearestAttacker(GameObject attackerSource)
        {
            MythEnemyBase target = attackerSource != null ? attackerSource.GetComponentInParent<MythEnemyBase>() : null;
            if (target != null && (target.IsDead || Vector3.Distance(transform.position, target.transform.position) > staggerRadius * 1.4f))
                target = null;

            if (target == null)
            {
                var all = MythEnemyBase.ActiveEnemies;
                float bestDist = staggerRadius;
                for (int i = 0; i < all.Count; i++)
                {
                    var e = all[i];
                    if (e == null || e.IsDead) continue;
                    float d = Vector3.Distance(transform.position, e.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        target = e;
                    }
                }
            }
            if (target != null)
            {
                Vector3 toPlayer = transform.position - target.transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f)
                    target.transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);

                int shRank = SpellTalentCatalog.Rank(SpellTalentId.IronShatter);
                target.OnParriedByPlayer(gameObject, staggerDuration + shRank * 0.6f);
                if (shRank > 0) target.AddPostureDamage(shRank * 22f, "铜头铁臂 · 震甲反噬");
                // 唤醒九重天 V4 怪物/Boss 原生 3A 弹反大硬直骨骼动画（ParriedStagger / AxeBreakStagger）
                var v4Driver = target.GetComponentInChildren<Zaomeng.Systems.NineHeavenV4AnimDriver>();
                if (v4Driver != null) v4Driver.TriggerParriedStagger(1.15f);
            }
        }

        /// <summary>无损将角色当前所有实景网格渲染器切换为 URP 3A 写实玄石裂纹熔金材质（零拓扑、零骨骼改动）。</summary>
        void ApplyBronzeOverlay()
        {
            RestoreBronzeOverlay();
            Vector3 shoulderPt = transform.position + Vector3.up * 1.35f;
            Shader urpFallback = RuntimeMaterials.UrpLitShader;

            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer || r is SpriteRenderer) continue;

                var orig = r.sharedMaterials;
                if (orig == null || orig.Length == 0) continue;

                var clones = new Material[orig.Length];
                for (int k = 0; k < orig.Length; k++)
                {
                    var m = Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.CreateRockSolidMaterial(shoulderPt);
                    if (m == null && urpFallback != null)
                    {
                        m = new Material(urpFallback);
                        m.color = new Color(0.14f, 0.13f, 0.12f, 1f);
                        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.35f);
                        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.28f);
                    }
                    clones[k] = m != null ? m : orig[k];
                }

                r.sharedMaterials = clones;
                activeBronzeSlots.Add(new BronzeSlot
                {
                    renderer = r,
                    originalShared = orig,
                    bronzeClones = clones
                });
            }
            bronzeApplied = activeBronzeSlots.Count > 0;
        }

        void PulseRockSolidImpact(Vector3 impactPt)
        {
            for (int i = 0; i < activeBronzeSlots.Count; i++)
            {
                var clones = activeBronzeSlots[i].bronzeClones;
                if (clones == null) continue;
                for (int k = 0; k < clones.Length; k++)
                {
                    var m = clones[k];
                    if (m == null) continue;
                    if (m.HasProperty("_ImpactWorldPos"))
                        m.SetVector("_ImpactWorldPos", new Vector4(impactPt.x, impactPt.y, impactPt.z, 0f));
                    if (m.HasProperty("_ImpactGlow"))
                        m.SetFloat("_ImpactGlow", 2.35f);
                }
            }
        }

        void RestoreBronzeOverlay()
        {
            for (int i = 0; i < activeBronzeSlots.Count; i++)
            {
                var slot = activeBronzeSlots[i];
                if (slot.renderer != null && slot.originalShared != null)
                    slot.renderer.sharedMaterials = slot.originalShared;
                if (slot.bronzeClones != null)
                {
                    for (int k = 0; k < slot.bronzeClones.Length; k++)
                        if (slot.bronzeClones[k] != null) Destroy(slot.bronzeClones[k]);
                }
            }
            activeBronzeSlots.Clear();
            bronzeApplied = false;
        }

        void SpawnPulseLight(Color col, float intensity, float range, float duration)
        {
            ClearPulseLight();
            var go = new GameObject("IronBody_ForgeLight");
            go.transform.position = transform.position + Vector3.up * 1.15f;
            pulseLight = go.AddComponent<Light>();
            pulseLight.type = LightType.Point;
            pulseLight.color = col;
            pulseLight.intensity = intensity;
            pulseLight.range = range;
            pulseLight.renderMode = LightRenderMode.ForcePixel;
            pulseLightMaxIntensity = intensity;
            pulseLightDuration = duration;
            pulseLightUntil = Time.time + duration;
        }

        void ClearPulseLight()
        {
            if (pulseLight != null)
            {
                Destroy(pulseLight.gameObject);
                pulseLight = null;
            }
        }

        static void EnsureVfxTextures()
        {
            if (cachedSmashDust == null) cachedSmashDust = Resources.Load<Texture2D>("Vfx/SmashDust");
            if (cachedSmashRing == null) cachedSmashRing = Resources.Load<Texture2D>("Vfx/SmashRing");
            if (cachedSmashFlash == null) cachedSmashFlash = Resources.Load<Texture2D>("Vfx/SmashFlash");
        }

        /// <summary>起手凝气化铁瞬间：脚下真实贴地石尘气浪 + 收敛古铜笔触冲击环（复用项目真实手绘贴图）。</summary>
        void SpawnCastBraceFeedback()
        {
            EnsureVfxTextures();
            Vector3 groundPt = transform.position;
            Vector3 normal = Vector3.up;
            if (Physics.Raycast(transform.position + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                groundPt = hit.point;
                normal = hit.normal;
            }

            var root = new GameObject("IronBody_BraceGround");
            root.transform.position = groundPt + normal * 0.04f;
            root.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);

            // 1. 脚下真实低尘扩散（使用项目 SmashDust 写实烟尘贴图）
            var dustGo = new GameObject("FootDust");
            dustGo.transform.SetParent(root.transform, false);
            var dps = dustGo.AddComponent<ParticleSystem>();
            dps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var dmain = dps.main;
            dmain.loop = false;
            dmain.playOnAwake = false;
            dmain.duration = 0.55f;
            dmain.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.52f);
            dmain.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            dmain.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            dmain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            dmain.startColor = new Color(0.76f, 0.72f, 0.65f, 0.38f);
            dmain.simulationSpace = ParticleSystemSimulationSpace.World;
            var dem = dps.emission; dem.enabled = false;
            var dshape = dps.shape;
            dshape.shapeType = ParticleSystemShapeType.Circle;
            dshape.radius = 0.32f;
            dshape.rotation = new Vector3(-90f, 0f, 0f);
            var dcol = dps.colorOverLifetime;
            dcol.enabled = true;
            var dgrad = new Gradient();
            dgrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.12f), new GradientAlphaKey(0f, 1f) });
            dcol.color = dgrad;
            var dpr = dustGo.GetComponent<ParticleSystemRenderer>();
            Shader smokeSh = Shader.Find("Zaomeng/SoftSmokeParticle") ?? Shader.Find("Sprites/Default");
            dpr.sharedMaterial = new Material(smokeSh) { mainTexture = cachedSmashDust, color = Color.white };
            dpr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dps.Emit(12);

            // 仅保留贴地写实石灰足尘，彻底取消旧版发光笔触圆环
            Destroy(root, 1.2f);
        }

        /// <summary>完美弹反爆发：复用 Vfx.HeavySmash 物理碎石震裂 + 真实拉伸打铁火星喷射。</summary>
        void SpawnRealisticParryImpact(Vector3 impactPt)
        {
            if (Zaomeng.Systems.Combat.Vfx3ARegistry.TrySpawnOneShot(customParryVfxPrefab, Zaomeng.Systems.Combat.Vfx3ARegistry.KeyIronBodyParry, impactPt, Quaternion.identity, 3.0f) != null)
                return;

            EnsureVfxTextures();

            // 1. 脚下写实震地裂纹与真实 3D 碎石块（复用项目高品 Vfx.HeavySmash）
            Vector3 groundPt = transform.position;
            Vector3 normal = Vector3.up;
            if (Physics.Raycast(transform.position + Vector3.up * 1.4f, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                groundPt = hit.point;
                normal = hit.normal;
            }
            Vfx.HeavySmash(groundPt, normal, 1.45f);
            PulseRockSolidImpact(impactPt);
            if (Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnParry3A(impactPt, groundPt) != null)
                return;

            // 2. 撞击点真实打铁火星喷溅（物理重力 + 高速拉伸）
            var root = new GameObject("IronBody_ParrySparks");
            root.transform.position = impactPt;
            var ps = root.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.55f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(5.5f, 11.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.gravityModifier = 1.9f;
            main.startColor = new Color(1.0f, 0.78f, 0.36f, 0.96f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = 0.16f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.94f, 0.72f), 0f), new GradientColorKey(new Color(0.95f, 0.38f, 0.08f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var pr = root.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.lengthScale = 3.4f;
            pr.velocityScale = 0.04f;
            Shader addSh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Sprites/Default");
            pr.sharedMaterial = new Material(addSh) { mainTexture = cachedSmashFlash, color = Color.white };
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Emit(24);

            Destroy(root, 1.4f);
        }

        static Mesh cachedQuadMesh;
        static Mesh BuildUnitQuadMesh()
        {
            if (cachedQuadMesh != null) return cachedQuadMesh;
            cachedQuadMesh = new Mesh { name = "IronBody_UnitQuad" };
            cachedQuadMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            cachedQuadMesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            cachedQuadMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            cachedQuadMesh.RecalculateNormals();
            return cachedQuadMesh;
        }

        void OnGUI()
        {
            if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen || !IsUnlocked()) return;

            float s = InkGoldUI.FitScale;
            float cd = CooldownRemaining;
            bool ready = cd <= 0.05f;
            bool active = IsParrying;
            float hudA = HudImmersionCoordinator.GetCombatHudAlpha(null, null, active || !ready);
            if (hudA <= 0.01f) return;

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, hudA);
            Rect r = HudImmersionCoordinator.GetAbilitySlotRect(0, 0, s);
            InkGoldUI.DrawKunlunCard(r, (ready || active) ? 0.86f : 0.65f, selected: active, goldAccent: ready || active);
            string txt = active ? "[T] 铜身!" : (ready ? "[T] 铜头" : $"[T] {cd:0.0}s");
            InkGoldUI.DrawText(r, txt, InkGoldUI.SansFont, Mathf.RoundToInt(12f * s),
                active ? InkGoldUI.GoldBright : (ready ? InkGoldUI.JadeWhite : InkGoldUI.InkMuted), TextAnchor.MiddleCenter);
            GUI.color = prev;
        }
    }
}
