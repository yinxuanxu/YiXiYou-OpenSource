using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Interaction
{
    /// <summary>
    /// 交互组件 6：可受击世界物件（打树摇晃掉果子、敲响古钟/风铃、击破藤蔓/朽木障碍）。
    /// 自动挂载或复用 Damageable，通过 IncomingHitInterceptor 无缝对接现有 TravelCombat / Hitbox 挥棍判定。
    /// </summary>
    public sealed class HittableWorldProp : MonoBehaviour
    {
        [Header("策划数据标识")]
        public string interactableId = "";
        public string zoneId = "";
        public string anchorId = "";
        public string subType = "TreeShakeDrop";
        public string displayName = "可受击古物";
        public bool oneTime = true;
        public string saveKey = "";
        public string abilityGate = "";

        [Header("受击与奖励")]
        public int hitCountRequired = 2;
        public int rewardItemId = 0;
        public int rewardCount = 0;
        public int rewardEssence = 0;
        public bool hideOnBreak = false;
        public GameObject visualRoot;

        [Header("摇晃反馈（打树/敲钟通用）")]
        public float shakeDuration = 0.42f;
        public float shakeAngle = 4.5f;

        [Header("事件回调")]
        public UnityEvent onHit;
        public UnityEvent onTriggered;

        /// <summary>任意可受击物件被击中时广播（供 QuestManager 监听 HitProp 目标）。</summary>
        public static event Action<string, int, int, bool> PropHit;
        /// <summary>敲钟/风铃/打树等世界声响广播（供 MonsterEcologyAgent 惊动石傀与天兵）。</summary>
        public static event Action<Vector3, string> NoiseEmitted;

        Damageable damageable;
        Quaternion restLocalRotation;
        Coroutine shakeRoutine;
        int currentHits;
        bool triggered;
        bool hydrated;

        public string ResolvedId => string.IsNullOrEmpty(interactableId) ? name : interactableId;
        string EffectiveSaveKey => string.IsNullOrEmpty(saveKey) ? ResolvedId : saveKey;

        bool IsSavedTriggered =>
            UnifiedSaveManager.IsMechanismTriggered(ResolvedId) ||
            (!string.IsNullOrEmpty(EffectiveSaveKey) && UnifiedSaveManager.IsMechanismTriggered(EffectiveSaveKey));

        void Awake()
        {
            restLocalRotation = transform.localRotation;
            HydrateFromCatalog();
            EnsureDamageable();
        }

        void OnEnable()
        {
            HydrateFromCatalog();
            EnsureDamageable();
            UnifiedSaveManager.AfterLoad += HandleSaveLoaded;
            RefreshVisualState();
        }

        void OnDisable()
        {
            UnifiedSaveManager.AfterLoad -= HandleSaveLoaded;
        }

        void HandleSaveLoaded(UnifiedSaveData _)
        {
            RefreshVisualState();
        }

        void HydrateFromCatalog()
        {
            if (hydrated) return;
            hydrated = true;
            if (string.IsNullOrEmpty(interactableId)) return;

            var def = InteractableDataCatalog.Get(interactableId);
            if (def == null) return;

            if (string.IsNullOrEmpty(zoneId)) zoneId = def.zoneId;
            if (string.IsNullOrEmpty(anchorId)) anchorId = def.anchorId;
            if (string.IsNullOrEmpty(subType)) subType = def.subType;
            if (string.IsNullOrEmpty(displayName) || displayName == "可受击古物") displayName = def.displayName;
            if (string.IsNullOrEmpty(saveKey)) saveKey = def.saveKey;
            if (string.IsNullOrEmpty(abilityGate)) abilityGate = def.abilityGate;
            oneTime = def.oneTime;
            if (def.hitCountRequired > 0) hitCountRequired = def.hitCountRequired;
            if (rewardItemId == 0) rewardItemId = def.rewardItemId;
            if (rewardCount == 0) rewardCount = def.rewardCount;
            if (rewardEssence == 0) rewardEssence = def.rewardEssence;

            if (subType == "BreakableThornBarrier" || subType == "BreakableSnag")
                hideOnBreak = true;
        }

        void EnsureDamageable()
        {
            if (damageable == null)
                damageable = GetComponent<Damageable>() ?? gameObject.AddComponent<Damageable>();
            damageable.maxHealth = 9999f;
            damageable.IncomingHitInterceptor = OnIncomingHit;
        }

        bool OnIncomingHit(DamageInfo info)
        {
            if (oneTime && triggered) return true;

            if (!string.IsNullOrEmpty(abilityGate) && !UnifiedSaveManager.HasAbility(abilityGate))
            {
                string abName = UnifiedSaveManager.GetAbilityDisplayName(abilityGate);
                Toast.Show($"需神通「{abName}」方可击破此物", 2.0f);
                return true;
            }

            int hitValue = info.heavy ? 2 : 1;
            int required = Mathf.Max(1, hitCountRequired);
            currentHits = Mathf.Min(required, currentHits + hitValue);

            Vector3 sparkPos = info.hitPoint.sqrMagnitude > 0.01f ? info.hitPoint : (transform.position + Vector3.up * 1.1f);
            Color fxCol = (subType == "BronzeBellEasterEgg" || subType == "ChimeEasterEgg")
                ? InkGoldUI.GoldBright
                : InkGoldUI.KunlunCyan;
            Vfx.HitSpark(sparkPos, fxCol, 12, 2.4f);

            if (subType == "BronzeBellEasterEgg" || subType == "ChimeEasterEgg")
            {
                Sfx.Unlock();
                Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnStaffImpact3A(sparkPos, Vector3.up, 2);
            }
            else
            {
                Sfx.Hit(0.65f);
            }

            TriggerShake();
            onHit?.Invoke();

            bool reached = currentHits >= required;
            PropHit?.Invoke(ResolvedId, currentHits, required, reached);
            NoiseEmitted?.Invoke(transform.position, subType);

            if (reached)
            {
                CompletePropTrigger();
            }
            else if (subType == "TreeShakeDrop")
            {
                Toast.Show($"{displayName} 枝叶轻颤（{currentHits}/{required}）", 1.4f);
            }

            return true;
        }

        void CompletePropTrigger()
        {
            bool firstTime = !IsSavedTriggered;
            triggered = true;

            if (firstTime)
            {
                UnifiedSaveManager.MarkMechanismTriggered(ResolvedId);
                if (!string.IsNullOrEmpty(EffectiveSaveKey))
                    UnifiedSaveManager.MarkMechanismTriggered(EffectiveSaveKey);

                if (rewardEssence > 0)
                    Progress.AddEssence(rewardEssence);

                if (rewardItemId > 0 && rewardCount > 0)
                {
                    if (subType == "TreeShakeDrop")
                    {
                        Vector3 dropPos = transform.position + transform.forward * 1.1f + Vector3.up * 0.4f;
                        ItemPickup.Spawn(dropPos, rewardItemId, rewardCount);
                        Toast.Show($"树梢震落 · {ItemDb.NameOf(rewardItemId)} ×{rewardCount}", 2.2f);
                    }
                    else
                    {
                        Inventory.Add(rewardItemId, rewardCount);
                        Toast.Show($"获得 {ItemDb.NameOf(rewardItemId)} ×{rewardCount}", 2.0f);
                    }
                }
                else if (subType == "BronzeBellEasterEgg" || subType == "ChimeEasterEgg")
                {
                    string extra = rewardEssence > 0 ? $" · 灵蕴 +{rewardEssence}" : "";
                    Toast.Show($"钟鸣震云 · {displayName}{extra}", 2.2f);
                }
                else if (hideOnBreak)
                {
                    Sfx.HeavyHit();
                    Toast.Show($"已击破 · {displayName}", 1.8f);
                }

                UnifiedSaveManager.AutoSave();
            }
            else if (!oneTime)
            {
                // 可重复敲钟/风铃彩蛋
                currentHits = 0;
                triggered = false;
            }

            onTriggered?.Invoke();
            InteractionManager.NotifyInteracted(ResolvedId, nameof(HittableWorldProp), subType);
            RefreshVisualState();
        }

        void TriggerShake()
        {
            if (shakeRoutine != null) StopCoroutine(shakeRoutine);
            shakeRoutine = StartCoroutine(ShakeCoroutine());
        }

        IEnumerator ShakeCoroutine()
        {
            float elapsed = 0f;
            while (elapsed < shakeDuration)
            {
                elapsed += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(elapsed / shakeDuration);
                float angle = Mathf.Sin(elapsed * 38f) * shakeAngle * k;
                transform.localRotation = restLocalRotation * Quaternion.Euler(angle, 0f, angle * 0.6f);
                yield return null;
            }
            transform.localRotation = restLocalRotation;
            shakeRoutine = null;
        }

        void RefreshVisualState()
        {
            triggered = IsSavedTriggered;
            if (!oneTime || !hideOnBreak) return;
            bool intact = !triggered;
            if (visualRoot != null)
            {
                visualRoot.SetActive(intact);
            }
            else
            {
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    if (r != null) r.enabled = intact;
                foreach (var c in GetComponentsInChildren<Collider>(true))
                    if (c != null) c.enabled = intact;
            }
        }
    }
}
