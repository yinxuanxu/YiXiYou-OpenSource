using System;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Flight;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Abilities
{
    /// <summary>
    /// 经典西游神通 · 定身法（默认按键 Z，零键位冲突）：
    /// - 对前方 14m 内最近敌人施展定身术，按怪物位阶分级控场（小怪 4.0s / 秘境异兽 2.6s / 终局巨灵神 1.8s）；
    /// - 敌身环绕淡金符篆柔边光环（Zaomeng/SoftAdditiveParticle，留 customTalismanVfxPrefab 插槽）；
    /// - 定身期间重击或高伤命中提前「破定」，触发 1.55x 破定额外伤害 + 碎金特效 + 顿帧微震。
    /// </summary>
    public sealed class ImmobilizeAbility : MonoBehaviour
    {
        [Header("按键与消耗（Z 键与全项目零冲突）")]
        public KeyCode castKey = KeyCode.Z;
        public float manaCost = 22f;
        public float cooldown = 11f;
        public float castRange = 14.5f;

        [Header("分级定身时长（秒）")]
        public float mobDuration = 4.0f;
        public float miniBossDuration = 2.6f;
        public float bossDuration = 1.8f;

        [Header("可选替换定身符篆特效 Prefab（留空使用柔边淡金符篆环）")]
        public GameObject customTalismanVfxPrefab;

        public static ImmobilizeAbility Instance { get; private set; }
        public static event Action<MythEnemyBase, float> TargetImmobilized;

        public float CooldownRemaining => Mathf.Max(0f, readyAt - Time.time);
        public bool IsTargetFrozen => frozenTarget != null && Time.time < frozenUntil;

        float readyAt = -99f;
        MythEnemyBase frozenTarget;
        float frozenUntil;
        GameObject talismanRingGo;
        ManaPool playerMana;
        Damageable playerHealth;

        static Texture2D talismanTex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            TargetImmobilized = null;
        }

        void Awake()
        {
            Instance = this;
            playerMana = GetComponent<ManaPool>();
            playerHealth = GetComponent<Damageable>();
        }

        void OnEnable()
        {
            Instance = this;
        }

        void OnDisable()
        {
            ReleaseFrozenTarget(false);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            ReleaseFrozenTarget(false);
        }

        public bool IsUnlocked()
        {
            if (UnifiedSaveManager.HasAbility("immobilize")) return true;
            var cloud = CloudSomersaultController.Instance;
            return cloud != null && cloud.allowDevFreeFlight;
        }

        void Update()
        {
            if (frozenTarget != null)
            {
                if (frozenTarget.IsDead || Time.time >= frozenUntil)
                {
                    ReleaseFrozenTarget(false);
                }
                else
                {
                    frozenTarget.IsBehaviorPausedByEcology = true;
                    if (talismanRingGo != null)
                    {
                        talismanRingGo.transform.position = frozenTarget.transform.position + Vector3.up * 1.15f;
                        talismanRingGo.transform.Rotate(0f, 52f * Time.deltaTime, 0f, Space.World);
                    }
                }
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
                Toast.Show("神通「定身法」尚未解封（开发期可按 F8 或 F7 体验）", 2.0f);
                return false;
            }
            if (Time.time < readyAt)
            {
                Toast.Show($"定身法调息中（{CooldownRemaining:0.0}s）", 1.2f);
                return false;
            }
            int quickRank = SpellTalentCatalog.Rank(SpellTalentId.ImmQuick);
            float actualMana = Mathf.Max(6f, manaCost - quickRank * 3f);
            float actualCd = Mathf.Max(3.5f, cooldown - quickRank * 1.5f);

            if (playerMana != null && !playerMana.Has(actualMana))
            {
                Sfx.NoMana();
                Toast.Show("法力不足，无法施展定身法", 1.5f);
                return false;
            }

            var target = FindBestTarget();
            if (target == null)
            {
                Toast.Show("前方 14 米内无可定身妖邪", 1.4f);
                return false;
            }

            if (playerMana != null) playerMana.TrySpend(actualMana);
            readyAt = Time.time + actualCd;

            ReleaseFrozenTarget(false);

            float durBonus = SpellTalentCatalog.Rank(SpellTalentId.ImmDuration) * 0.55f;
            float dur = (target.IsBoss ? bossDuration : (target.IsMiniBoss ? miniBossDuration : mobDuration)) + durBonus;
            frozenTarget = target;
            frozenUntil = Time.time + dur;
            frozenTarget.IsBehaviorPausedByEcology = true;
            if (frozenTarget.Health != null)
                frozenTarget.Health.Damaged += OnFrozenTargetDamaged;

            SpawnTalismanAura(frozenTarget.transform.position + Vector3.up * 1.15f, target.IsBoss ? 3.2f : (target.IsMiniBoss ? 2.4f : 1.7f));
            Sfx.Skill();
            CombatFeelJuice.TriggerLightHit(transform.forward);
            TargetImmobilized?.Invoke(frozenTarget, dur);
            Toast.Show($"定！「{frozenTarget.DisplayName}」定身 {dur:0.0} 秒 · 重击可破定增伤", 2.0f);
            return true;
        }

        void OnFrozenTargetDamaged(DamageInfo info)
        {
            if (frozenTarget == null || info.isDot) return;
            if (info.heavy || info.amount >= 20f)
            {
                // 破定碎金爆发 + 额外破定真伤（基础 55%，碎金天赋最高 95%）
                var victim = frozenTarget;
                ReleaseFrozenTarget(true);
                float shatterMul = 0.55f + SpellTalentCatalog.Rank(SpellTalentId.ImmShatter) * 0.20f;
                float bonus = Mathf.Max(8f, info.amount * shatterMul);
                if (victim != null && !victim.IsDead && victim.Health != null)
                {
                    var extra = new DamageInfo(bonus, info.hitPoint, info.knockback * 1.2f, gameObject, true, isDot: true);
                    victim.Health.TakeDamage(extra);
                    if (SpellTalentCatalog.Has(SpellTalentId.ImmFocus))
                    {
                        victim.AddPostureDamage(28f, "借势破定");
                        StaffFocusStanceSystem.Instance?.AddFocus(80f, silent: true);
                    }
                }
                Sfx.HeavyHit();
                Vfx.HitSpark(info.hitPoint, InkGoldUI.GoldBright, 16, 4.6f);
                CombatFeelJuice.TriggerHeavyHit(transform.forward);
                Toast.Show("破定碎金！额外伤害爆发", 1.6f);
            }
        }

        void ReleaseFrozenTarget(bool shattered)
        {
            if (frozenTarget != null)
            {
                if (frozenTarget.Health != null)
                    frozenTarget.Health.Damaged -= OnFrozenTargetDamaged;
                frozenTarget.IsBehaviorPausedByEcology = false;
                if (shattered)
                    Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnStaffImpact3A(frozenTarget.transform.position + Vector3.up * 1.1f, Vector3.up, 2);
                frozenTarget = null;
            }
            if (talismanRingGo != null)
            {
                Destroy(talismanRingGo);
                talismanRingGo = null;
            }
        }

        MythEnemyBase FindBestTarget()
        {
            var list = MythEnemyBase.ActiveEnemies;
            MythEnemyBase best = null;
            float bestScore = float.MaxValue;
            Vector3 fwd = Camera.main != null ? Camera.main.transform.forward : transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude > 0.001f) fwd.Normalize();

            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                if (e == null || e.IsDead || e.Health == null || !e.Health.IsAlive) continue;
                Vector3 to = e.transform.position - transform.position;
                float dist = to.magnitude;
                if (dist > castRange) continue;
                Vector3 planar = new Vector3(to.x, 0f, to.z);
                float dot = planar.sqrMagnitude > 0.01f ? Vector3.Dot(fwd, planar.normalized) : 1f;
                if (dot < -0.15f) continue;
                float score = dist - dot * 3.5f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = e;
                }
            }
            return best;
        }

        void SpawnTalismanAura(Vector3 pos, float size)
        {
            var vfx3a = Zaomeng.Systems.Combat.Vfx3ARegistry.Resolve(customTalismanVfxPrefab, Zaomeng.Systems.Combat.Vfx3ARegistry.KeyImmobilizeSeal);
            if (vfx3a != null)
            {
                talismanRingGo = Instantiate(vfx3a, pos, Quaternion.identity);
                return;
            }
            var built3a = Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnImmobilizeSeal3A(pos, size);
            if (built3a != null)
            {
                talismanRingGo = built3a;
                return;
            }

            EnsureTalismanTexture();
            talismanRingGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            talismanRingGo.name = "Immobilize_GoldTalismanRing";
            Destroy(talismanRingGo.GetComponent<Collider>());
            talismanRingGo.transform.position = pos;
            talismanRingGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            talismanRingGo.transform.localScale = Vector3.one * size;
            Shader sh = Shader.Find("Zaomeng/SoftAdditiveParticle") ?? Shader.Find("Sprites/Default");
            var mat = new Material(sh) { mainTexture = talismanTex };
            Vfx.ApplyColor(mat, new Color(0.98f, 0.84f, 0.44f, 0.85f));
            var mr = talismanRingGo.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        static void EnsureTalismanTexture()
        {
            if (talismanTex != null) return;
            const int sz = 128;
            talismanTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float u = (x - half) / half;
                float v = (y - half) / half;
                float r = Mathf.Sqrt(u * u + v * v);
                float ang = Mathf.Atan2(v, u);
                float outer = Mathf.Exp(-Mathf.Pow((r - 0.84f) * 16f, 2f));
                float inner = Mathf.Exp(-Mathf.Pow((r - 0.58f) * 14f, 2f)) * 0.72f;
                float runes = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 8f)), 10f) * Mathf.Exp(-Mathf.Pow((r - 0.71f) * 10f, 2f)) * 0.85f;
                float fade = 1f - Mathf.Clamp01((r - 0.92f) / 0.08f);
                px[y * sz + x] = new Color(1f, 0.95f, 0.80f, Mathf.Clamp01((outer + inner + runes) * fade));
            }
            talismanTex.SetPixels(px);
            talismanTex.Apply(false, false);
        }

        void OnGUI()
        {
            if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen || !IsUnlocked()) return;

            float s = InkGoldUI.FitScale;
            float cd = CooldownRemaining;
            bool ready = cd <= 0.05f;
            float hudA = HudImmersionCoordinator.GetCombatHudAlpha(null, null, IsTargetFrozen || !ready);
            if (hudA <= 0.01f) return;

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, hudA);
            Rect r = HudImmersionCoordinator.GetAbilitySlotRect(0, 1, s);
            InkGoldUI.DrawKunlunCard(r, ready ? 0.86f : 0.65f, selected: IsTargetFrozen, goldAccent: ready);
            string txt = ready ? "[Z] 定身" : $"[Z] {cd:0.0}s";
            InkGoldUI.DrawText(r, txt, InkGoldUI.SansFont, Mathf.RoundToInt(12f * s),
                IsTargetFrozen ? InkGoldUI.GoldBright : (ready ? InkGoldUI.JadeWhite : InkGoldUI.InkMuted), TextAnchor.MiddleCenter);
            GUI.color = prev;
        }
    }
}
