using UnityEngine;
using UnityEngine.Events;
using Zaomeng.Systems.Narrative;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Interaction
{
    /// <summary>
    /// 交互组件 3：可拾取收藏品（天书残页 301-309、灵光 401、灵草/云露、九重天灵材 201-205、宝匣）。
    /// 对接 Inventory、UnifiedSaveManager 与 LoreReaderUI（拾取天书残页时自动展卷阅览）。
    /// </summary>
    public sealed class CollectibleInteractable : WorldInteractableBase
    {
        [Header("收藏品配置")]
        [Tooltip("拾取后若配有残页正文（如天书残页），是否立即打开 LoreReaderUI 阅览")]
        public bool openLoreReaderOnCollect = true;
        public bool hideObjectWhenCollected = true;
        public GameObject visualRoot;

        [Header("可选自定义残页文本（留空则从 JSON 自动填充）")]
        public string loreTitle = "";
        public string loreSubtitle = "";
        public string loreSeal = "";
        [TextArea(2, 6)] public string loreBody = "";
        public string loreFooter = "";

        public UnityEvent onCollected;

        public bool IsCollected =>
            UnifiedSaveManager.IsCollected(InteractableId) ||
            (!string.IsNullOrEmpty(EffectiveSaveKey) && UnifiedSaveManager.IsCollected(EffectiveSaveKey));

        protected override void Awake()
        {
            oneTime = true;
            base.Awake();
        }

        protected override void OnHydratedFromDef(InteractableDef def)
        {
            if (NineHeavenNarrativeSTierCatalog.TryGetLoreOverride(def.id, def.rewardItemId, out string sTitle, out string sBody))
            {
                loreTitle = sTitle;
                loreBody = sBody;
            }
            if (string.IsNullOrEmpty(loreTitle)) loreTitle = def.loreTitle;
            if (string.IsNullOrEmpty(loreSubtitle)) loreSubtitle = def.loreSubtitle;
            if (string.IsNullOrEmpty(loreSeal)) loreSeal = def.loreSeal;
            if (string.IsNullOrEmpty(loreBody)) loreBody = def.loreBody;
            if (string.IsNullOrEmpty(loreFooter)) loreFooter = def.loreFooter;
        }

        public override bool CanInteract(GameObject interactor, out string lockedReason)
        {
            if (oneTime && IsCollected)
            {
                lockedReason = null;
                return false;
            }
            return base.CanInteract(interactor, out lockedReason);
        }

        protected override void OnInteract(GameObject interactor)
        {
            if (oneTime && IsCollected) return;

            UnifiedSaveManager.MarkCollected(InteractableId);
            if (!string.IsNullOrEmpty(EffectiveSaveKey))
                UnifiedSaveManager.MarkCollected(EffectiveSaveKey);

            if (subType == "TreasureChest")
                UnifiedSaveManager.MarkChestOpened(InteractableId);

            bool hasLore = !string.IsNullOrEmpty(loreBody);
            GrantConfiguredRewards(!hasLore);
            Sfx.Unlock();
            Zaomeng.Systems.VFX3A.Vfx3AEffectsRuntime.SpawnShrineIncense3A(transform.position, firstIgnite: false);

            if (openLoreReaderOnCollect && hasLore)
            {
                var entry = new LoreEntry
                {
                    Id = InteractableId,
                    Kind = LoreKind.Scroll,
                    Title = string.IsNullOrEmpty(loreTitle) ? DisplayName : loreTitle,
                    Subtitle = loreSubtitle ?? "",
                    SealText = string.IsNullOrEmpty(loreSeal) ? "天书" : loreSeal,
                    PromptLabel = PromptText,
                    Body = loreBody,
                    Footer = loreFooter ?? ""
                };
                string notice = BuildRewardNotice();
                LoreReaderUI.Open(entry, notice);
            }

            onCollected?.Invoke();
            UnifiedSaveManager.AutoSave(interactor != null ? interactor.transform : null);
            RefreshVisualState();
        }

        string BuildRewardNotice()
        {
            string msg = "";
            if (rewardItemId > 0 && rewardCount > 0)
                msg = $"收入行囊 · {ItemDb.NameOf(rewardItemId)} ×{rewardCount}";
            if (rewardEssence > 0)
                msg += (string.IsNullOrEmpty(msg) ? "" : "　·　") + $"灵蕴 +{rewardEssence}";
            return msg;
        }

        protected override void RefreshVisualState()
        {
            if (!oneTime || !hideObjectWhenCollected) return;
            bool visible = !IsCollected;
            if (visualRoot != null)
            {
                visualRoot.SetActive(visible);
            }
            else
            {
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    if (r != null) r.enabled = visible;
                foreach (var c in GetComponentsInChildren<Collider>(true))
                    if (c != null) c.enabled = visible;
            }
        }
    }
}
