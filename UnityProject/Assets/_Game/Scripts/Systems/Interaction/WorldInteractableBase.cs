using UnityEngine;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Interaction
{
    /// <summary>
    /// 通用交互组件抽象基类：
    /// - 支持仅填 interactableId，运行时自动从 interactables_nine_heaven.json 补全全部文案、奖励、能力门槛与扩展字段；
    /// - 自动向 InteractionManager 注册/注销，并监听 UnifiedSaveManager.AfterLoad 刷新持久化状态。
    /// </summary>
    public abstract class WorldInteractableBase : MonoBehaviour, IInteractable
    {
        [Header("策划数据标识（留空时仅使用 Inspector 配置）")]
        public string interactableId = "";
        public string zoneId = "";
        public string anchorId = "";
        public string subType = "";

        [Header("展示与交互范围")]
        public string displayName = "";
        public string promptText = "";
        public float interactRadius = 3.0f;
        public float maxVerticalDelta = 2.6f;
        public int priority = 0;

        [Header("条件与持久化")]
        public bool oneTime = false;
        public string saveKey = "";
        public string abilityGate = "";
        public string requiredMechanismId = "";

        [Header("可选奖励（自动由 JSON 同步）")]
        public int rewardItemId = 0;
        public int rewardCount = 0;
        public int rewardEssence = 0;

        protected InteractableDef cachedDef;
        protected bool dataHydrated;

        public string InteractableId => string.IsNullOrEmpty(interactableId) ? name : interactableId;
        public virtual string DisplayName => string.IsNullOrEmpty(displayName) ? InteractableId : displayName;
        public virtual string PromptText => FormatCleanPrompt(string.IsNullOrEmpty(promptText) ? ("交互 · " + DisplayName) : promptText);
        public virtual Vector3 InteractPosition => transform.position;
        public float InteractRadius => interactRadius;
        public float MaxVerticalDelta => maxVerticalDelta;
        public int Priority => priority;
        public string AbilityGate => abilityGate;
        public virtual bool IsInteractableActive => isActiveAndEnabled && gameObject.activeInHierarchy;

        protected string EffectiveSaveKey => string.IsNullOrEmpty(saveKey) ? InteractableId : saveKey;

        protected virtual void Awake()
        {
            HydrateFromCatalog();
        }

        protected virtual void OnEnable()
        {
            HydrateFromCatalog();
            InteractionManager.Register(this);
            UnifiedSaveManager.AfterLoad += HandleSaveLoaded;
            RefreshVisualState();
        }

        protected virtual void OnDisable()
        {
            InteractionManager.Unregister(this);
            UnifiedSaveManager.AfterLoad -= HandleSaveLoaded;
        }

        void HandleSaveLoaded(UnifiedSaveData _)
        {
            RefreshVisualState();
        }

        public void HydrateFromCatalog(bool force = false)
        {
            if (dataHydrated && !force) return;
            dataHydrated = true;
            if (string.IsNullOrEmpty(interactableId)) return;

            cachedDef = InteractableDataCatalog.Get(interactableId);
            if (cachedDef == null) return;

            if (string.IsNullOrEmpty(zoneId)) zoneId = cachedDef.zoneId;
            if (string.IsNullOrEmpty(anchorId)) anchorId = cachedDef.anchorId;
            if (string.IsNullOrEmpty(subType)) subType = cachedDef.subType;
            if (string.IsNullOrEmpty(displayName)) displayName = cachedDef.displayName;
            if (string.IsNullOrEmpty(promptText)) promptText = cachedDef.promptText;
            if (string.IsNullOrEmpty(abilityGate)) abilityGate = cachedDef.abilityGate;
            if (string.IsNullOrEmpty(saveKey)) saveKey = cachedDef.saveKey;
            if (!oneTime) oneTime = cachedDef.oneTime;
            if (rewardItemId == 0) rewardItemId = cachedDef.rewardItemId;
            if (rewardCount == 0) rewardCount = cachedDef.rewardCount;
            if (rewardEssence == 0) rewardEssence = cachedDef.rewardEssence;

            string reqMech = cachedDef.GetExt("requiresMechanism");
            if (string.IsNullOrEmpty(requiredMechanismId) && !string.IsNullOrEmpty(reqMech))
                requiredMechanismId = reqMech;

            OnHydratedFromDef(cachedDef);
        }

        protected virtual void OnHydratedFromDef(InteractableDef def) { }
        protected virtual void RefreshVisualState() { }

        public virtual bool CanInteract(GameObject interactor, out string lockedReason)
        {
            lockedReason = null;
            if (!IsInteractableActive) return false;

            if (!string.IsNullOrEmpty(requiredMechanismId)
                && !UnifiedSaveManager.IsMechanismTriggered(requiredMechanismId)
                && !UnifiedSaveManager.HasWorldFlag(requiredMechanismId))
            {
                lockedReason = "机关未启，前路尚被古禁所封";
                return false;
            }

            if (!string.IsNullOrEmpty(abilityGate) && !UnifiedSaveManager.HasAbility(abilityGate))
            {
                string abName = UnifiedSaveManager.GetAbilityDisplayName(abilityGate);
                lockedReason = $"需习得神通「{abName}」方可触动此物";
                return false;
            }

            return true;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor, out string lockedReason))
            {
                if (!string.IsNullOrEmpty(lockedReason))
                {
                    Sfx.Hit(0.25f);
                    Toast.Show(lockedReason, 2.2f);
                }
                return;
            }

            OnInteract(interactor);
            InteractionManager.NotifyInteracted(InteractableId, GetType().Name, subType);
        }

        protected abstract void OnInteract(GameObject interactor);

        protected void GrantConfiguredRewards(bool showToast = true)
        {
            if (rewardEssence > 0)
                Progress.AddEssence(rewardEssence);

            if (rewardItemId > 0 && rewardCount > 0)
            {
                bool ok = Inventory.Add(rewardItemId, rewardCount);
                if (showToast)
                {
                    string itemName = ItemDb.NameOf(rewardItemId);
                    Toast.Show(ok ? $"获得 {itemName} ×{rewardCount}" : "行囊已满，部分物品未能收入", 2.0f);
                }
            }
            else if (showToast && rewardEssence > 0)
            {
                Toast.Show($"灵蕴 +{rewardEssence}", 1.8f);
            }
        }

        /// <summary>
        /// 去除策划文案自带的“按 [G] ”前缀，避免与提示条统一渲染的键帽框重复。
        /// </summary>
        protected static string FormatCleanPrompt(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string t = raw.Trim();
            string[] prefixes = { "按 [G] ", "按[G] ", "按 [G]", "按[G]", "[G] ", "[G]", "按 [F] ", "[F] " };
            for (int i = 0; i < prefixes.Length; i++)
            {
                if (t.StartsWith(prefixes[i]))
                    return t.Substring(prefixes[i].Length).Trim();
            }
            return t;
        }
    }
}
