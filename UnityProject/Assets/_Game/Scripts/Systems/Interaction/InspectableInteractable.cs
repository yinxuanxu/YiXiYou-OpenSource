using UnityEngine;
using UnityEngine.Events;
using Zaomeng.Systems.Narrative;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Interaction
{
    /// <summary>
    /// 交互组件 5：古碑、遗迹观察组件。
    /// 完全兼容现有 LoreLibrary / LoreReaderUI，同时自动读取 interactables_nine_heaven.json 中的原创碑文全文。
    /// </summary>
    public sealed class InspectableInteractable : WorldInteractableBase
    {
        [Header("碑文配置（留空则自动按 interactableId 读取 JSON 或 LoreLibrary）")]
        public string legacyLoreId = "";
        public LoreKind loreKind = LoreKind.Stele;
        public string loreTitle = "";
        public string loreSubtitle = "";
        public string loreSeal = "";
        [TextArea(3, 8)] public string loreBody = "";
        public string loreFooter = "";

        public UnityEvent onInspected;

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
            if (def.subType == "Scroll" || def.subType == "SkyBookPage")
                loreKind = LoreKind.Scroll;
            else if (def.subType == "Mural")
                loreKind = LoreKind.Mural;
            else
                loreKind = LoreKind.Stele;
        }

        protected override void OnInteract(GameObject interactor)
        {
            string id = !string.IsNullOrEmpty(legacyLoreId) ? legacyLoreId : InteractableId;
            bool firstRead = !UnifiedSaveManager.IsLoreRead(id);

            LoreEntry entry = LoreLibrary.Get(id);
            if (entry == null && !string.IsNullOrEmpty(loreBody))
            {
                entry = new LoreEntry
                {
                    Id = id,
                    Kind = loreKind,
                    Title = string.IsNullOrEmpty(loreTitle) ? DisplayName : loreTitle,
                    Subtitle = loreSubtitle ?? "",
                    SealText = string.IsNullOrEmpty(loreSeal) ? "古铭" : loreSeal,
                    PromptLabel = PromptText,
                    Body = loreBody,
                    Footer = loreFooter ?? ""
                };
            }

            string notice = null;
            if (firstRead)
            {
                UnifiedSaveManager.MarkLoreRead(id);
                if (rewardEssence > 0)
                {
                    Progress.AddEssence(rewardEssence);
                    notice = $"初次参悟 · 灵蕴 +{rewardEssence}";
                }
                if (rewardItemId > 0 && rewardCount > 0)
                    Inventory.Add(rewardItemId, rewardCount);
                UnifiedSaveManager.AutoSave(interactor != null ? interactor.transform : null);
            }

            if (entry != null)
            {
                LoreReaderUI.Open(entry, notice);
            }
            else
            {
                Toast.Show(DisplayName, 2.0f);
            }

            onInspected?.Invoke();
        }
    }
}
