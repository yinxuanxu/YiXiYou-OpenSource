using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Cutscene;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;
using Zaomeng.Systems.VFX3A;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>
    /// 《忆西游》星官云台 V3.1 极简东方 3A 焚香调息立卷（100% 统一 UGUI）：
    /// - 左侧平滑水平渐变墨幕（右侧 70% 完整保留实景星官云台、80 帧檀香细烟与悟空）；
    /// - 朱砂「香」印 + 思源宋体 SemiBold 净白名号 + 3px 朱砂选中竖杠 + 极淡白霜底；
    /// - 「披挂整备」直达全新 3D 实时暗棚猴哥披挂总卷（NineHeavenUnifiedHubUI）；
    /// - 完整支持鼠标准星悬停点击与 W/S + Enter / ESC 操控，保留 UseLegacyOnGuiFallback 回退。
    /// </summary>
    public sealed class ShrineRestUI : MonoBehaviour
    {
        const string ModalId = "ShrineRestUI";

        public static ShrineRestUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;

        static readonly (string label, string hint)[] MenuItems =
        {
            ("调 息 复 元", "回满气血法力、斟满仙酿葫芦、清除负面状态并静默存盘"),
            ("缩 地 传 送", "展开三界山河舆图，瞬行已燃星官云台"),
            ("葫 芦 泡 酒", "调配四款仙酿与六枚奇珍泡酒物，饮酒兼具回血与护体破敌奇效"),
            ("演 武 试 炼", "随时唤出镇阶天将、毕方、双异兽或巨灵神影，专练切手识破、棍花与毫毛分身"),
            ("丹 炉 炼 化", "借云台炉火炼制九重天灵丹妙药"),
            ("披 挂 整 备", "步入暗棚实景检阅大圣六大披挂与法宝"),
            ("影 集 典 藏", "重温过场大片与《九门断史》全卷"),
            ("起 身 离 去", "重返九重云阶")
        };

        bool open;
        float openAnim;
        int selectedIndex;
        bool brewSubOpen;
        int brewCursorIndex; // 0..3 = 4 款名酒, 4..9 = 6 枚泡酒物
        bool sparSubOpen;
        int sparCursorIndex; // 0..3 = 4 场演武, 4 = 收兵清场
        ShrineWaypointInteractable currentShrine;
        GameObject currentInteractor;
        string shrineTitle = "星官云台";

        // V3.1 UGUI 节点
        static Texture2D leftCurtainTex;
        static Sprite leftCurtainSprite;

        Canvas shrineCanvas;
        CanvasGroup shrineGroup;
        RectTransform contentColumnRt;
        Text titleText;
        Text hintText;
        Image[] rowBgImages;
        Image[] rowAccentBars;
        Text[] rowLabels;

        // V3.1 极简右侧「葫芦泡酒」子立卷 UGUI 节点
        GameObject brewPanelGo;
        Image[] wineCardBgs;
        Image[] wineCardAccents;
        Text[] wineCardTitles;
        Text[] wineCardBadges;
        Image[] soakCardBgs;
        Image[] soakCardAccents;
        Text[] soakCardTitles;
        Text[] soakCardBadges;
        Text brewSummaryText;
        Text brewDetailText;

        // V3.1 极简右侧「星官演武」试炼子立卷 UGUI 节点
        GameObject sparPanelGo;
        Image[] sparCardBgs;
        Image[] sparCardAccents;
        Text[] sparCardTitles;
        Image sparDismissBg;
        Text sparDismissTxt;
        Text sparDetailText;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            leftCurtainTex = null;
            leftCurtainSprite = null;
        }

        public static ShrineRestUI EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<ShrineRestUI>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<ShrineRestUI>();
            return Instance;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            InkGoldUI.RegisterModal(ModalId, () => open, () => false, Close, escPriority: 82);
            EnsureUguiBuilt();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            InkGoldUI.UnregisterModal(ModalId);
            shrineCanvas = null;
            shrineGroup = null;
        }

        static Sprite GetLeftCurtainSprite()
        {
            if (leftCurtainSprite != null) return leftCurtainSprite;
            const int w = 128;
            leftCurtainTex = new Texture2D(w, 2, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[w * 2];
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                // 左侧 0..0.52 柔和墨幕，0.52..1.0 平滑消融至全透明，彻底消除生硬竖边
                float a = u <= 0.48f
                    ? Mathf.Lerp(0.88f, 0.72f, u / 0.48f)
                    : Mathf.Lerp(0.72f, 0f, Mathf.SmoothStep(0f, 1f, (u - 0.48f) / 0.52f));
                var c = new Color(0.032f, 0.036f, 0.044f, a);
                px[x] = c;
                px[w + x] = c;
            }
            leftCurtainTex.SetPixels(px);
            leftCurtainTex.Apply(false, true);
            leftCurtainSprite = Sprite.Create(leftCurtainTex, new Rect(0f, 0f, w, 2f), new Vector2(0.5f, 0.5f), 100f);
            return leftCurtainSprite;
        }

        void EnsureUguiBuilt()
        {
            if (shrineCanvas != null) return;

            shrineCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_ShrineRestCanvas",
                Ui3ACanvasFactory.SortDialogue + 20, true, out shrineGroup);
            shrineGroup.alpha = 0f;
            shrineGroup.blocksRaycasts = false;
            shrineGroup.interactable = false;

            // 左侧 38% 丝滑渐隐墨幕（不挡右侧实景云台与悟空）
            Ui3ACanvasFactory.CreateImage(shrineCanvas.transform, "LeftInkCurtain",
                new Vector2(0f, 0f), new Vector2(0.38f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, Color.white, GetLeftCurtainSprite(), null, raycast: false);

            // 左侧主体立卷列
            contentColumnRt = Ui3ACanvasFactory.CreateRect(shrineCanvas.transform, "ShrineColumn",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(68f, 0f), new Vector2(390f, 0f));

            // 顶部朱砂「香」印 + 净白名号
            Ui3ACanvasFactory.CreateV3TinySeal(contentColumnRt, "IncenseSeal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -158f), 28f, "香", out _);

            titleText = Ui3ACanvasFactory.CreateText(contentColumnRt, "ShrineTitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(40f, -152f), new Vector2(-40f, 40f), shrineTitle,
                Ui3ACanvasFactory.SerifBoldFont, 32, Ui3ACanvasFactory.PureWhite,
                TextAnchor.MiddleLeft, addShadow: true);

            Ui3ACanvasFactory.CreateText(contentColumnRt, "ShrineSubtitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(2f, -200f), new Vector2(-4f, 22f),
                "星官云台   ·   焚香定神   ·   缩地归真",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.StoneGrey,
                TextAnchor.MiddleLeft, addShadow: true);

            Ui3ACanvasFactory.CreateHairline(contentColumnRt, "HeaderRule",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -234f), new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineSoft);

            // 8 条极简建筑风菜单行
            rowBgImages = new Image[MenuItems.Length];
            rowAccentBars = new Image[MenuItems.Length];
            rowLabels = new Text[MenuItems.Length];

            float startY = -252f;
            const float rowH = 46f;
            const float rowGap = 4f;

            for (int i = 0; i < MenuItems.Length; i++)
            {
                int capturedIdx = i;
                var rowRt = Ui3ACanvasFactory.CreateRect(contentColumnRt, "Row_" + i,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, startY - i * (rowH + rowGap)), new Vector2(0f, rowH));

                var bg = rowRt.gameObject.AddComponent<Image>();
                bg.sprite = Ui3ACanvasFactory.WhiteSprite;
                bg.color = Color.clear;
                bg.raycastTarget = true;

                var accent = Ui3ACanvasFactory.CreateImage(rowRt, "Accent",
                    new Vector2(0f, 0.18f), new Vector2(0f, 0.82f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);

                var label = Ui3ACanvasFactory.CreateText(rowRt, "Label",
                    Vector2.zero, Vector2.one, new Vector2(0f, 0.5f),
                    new Vector2(16f, 0f), new Vector2(-24f, 0f), MenuItems[i].label,
                    Ui3ACanvasFactory.SerifBoldFont, 22, Ui3ACanvasFactory.SoftWhite,
                    TextAnchor.MiddleLeft, addShadow: true);

                var btn = rowRt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => ExecuteOption(capturedIdx));

                var trigger = rowRt.gameObject.AddComponent<EventTrigger>();
                var enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enterEntry.callback.AddListener(_ =>
                {
                    if (selectedIndex != capturedIdx)
                    {
                        selectedIndex = capturedIdx;
                        Sfx.UiHover();
                        RefreshSelectionVisuals();
                    }
                });
                trigger.triggers.Add(enterEntry);

                rowBgImages[i] = bg;
                rowAccentBars[i] = accent;
                rowLabels[i] = label;
            }

            // 底部当前项释义与键位提示
            Ui3ACanvasFactory.CreateHairline(contentColumnRt, "FooterRule",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 128f), new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineFaint);

            hintText = Ui3ACanvasFactory.CreateText(contentColumnRt, "OptionHint",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 74f), new Vector2(0f, 44f), MenuItems[0].hint,
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.SoftWhite,
                TextAnchor.UpperLeft, addShadow: true, wrap: true);

            Ui3ACanvasFactory.CreateText(contentColumnRt, "KeyHint",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, 42f), new Vector2(0f, 22f),
                "W / S 选择    ·    Enter / 左键 确认    ·    ESC 起身",
                Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.StoneGrey,
                TextAnchor.MiddleLeft, addShadow: true);

            RefreshSelectionVisuals();
            BuildBrewSubPanel();
            BuildSparSubPanel();
            shrineCanvas.gameObject.SetActive(false);
        }

        void BuildSparSubPanel()
        {
            var panelImg = Ui3ACanvasFactory.CreateImage(shrineCanvas.transform, "ShrineSparSubPanel",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(492f, 0f), new Vector2(720f, 616f),
                new Color(0.032f, 0.036f, 0.044f, 0.90f), raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(panelImg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateImage(panelImg.transform, "TopCinnabarBar",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2.5f), Ui3ACanvasFactory.CinnabarAccent);

            var rt = panelImg.rectTransform;
            sparPanelGo = panelImg.gameObject;

            Ui3ACanvasFactory.CreateV3TinySeal(rt, "SparSeal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(30f, -26f), 26f, "武", out _);
            Ui3ACanvasFactory.CreateText(rt, "SparTitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(68f, -22f), new Vector2(-180f, 34f), "星 官 演 武   ·   切 磋 试 炼",
                Ui3ACanvasFactory.SerifBoldFont, 24, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft);

            var backBg = Ui3ACanvasFactory.CreateImage(rt, "SparBackBtn",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-28f, -24f), new Vector2(118f, 30f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(backBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateText(backBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "返回云台 [ESC]", Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
            var backBtn = backBg.gameObject.AddComponent<Button>();
            backBtn.transition = Selectable.Transition.None;
            backBtn.onClick.AddListener(CloseSparSubPanel);

            Ui3ACanvasFactory.CreateHairline(rt, "SparRule1",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -68f), new Vector2(-56f, 1f), Ui3ACanvasFactory.HairlineSoft);

            int count = ShrineSparTrialController.Trials.Length;
            sparCardBgs = new Image[count];
            sparCardAccents = new Image[count];
            sparCardTitles = new Text[count];

            for (int i = 0; i < count; i++)
            {
                int capIdx = i;
                var tr = ShrineSparTrialController.Trials[i];
                float y = -84f - i * 74f;

                var card = Ui3ACanvasFactory.CreateImage(rt, "SparCard_" + i,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, y), new Vector2(-60f, 66f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
                Ui3ACanvasFactory.CreateBorderFrame(card.transform, Ui3ACanvasFactory.HairlineFaint, 1f);

                var acc = Ui3ACanvasFactory.CreateImage(card.transform, "Accent",
                    new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), tr.accentColor);

                var title = Ui3ACanvasFactory.CreateText(card.transform, "Title",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(16f, -8f), new Vector2(-180f, 28f), tr.name,
                    Ui3ACanvasFactory.SerifBoldFont, 18, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

                Ui3ACanvasFactory.CreateText(card.transform, "Sub",
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-14f, -10f), new Vector2(170f, 24f), $"{tr.subtitle}  ·  +{tr.rewardEssence} 灵蕴",
                    Ui3ACanvasFactory.SansMediumFont, 12, tr.accentColor, TextAnchor.MiddleRight, addShadow: false);

                Ui3ACanvasFactory.CreateText(card.transform, "Tip",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(16f, 8f), new Vector2(-28f, 24f), tr.practiceTip,
                    Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleLeft, addShadow: false);

                var btn = card.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    sparCursorIndex = capIdx;
                    ExecuteSparCursorAction();
                });

                var trig = card.gameObject.AddComponent<EventTrigger>();
                var en = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                en.callback.AddListener(_ =>
                {
                    if (sparCursorIndex != capIdx)
                    {
                        sparCursorIndex = capIdx;
                        Sfx.UiHover();
                        RefreshSparSubPanel();
                    }
                });
                trig.triggers.Add(en);

                sparCardBgs[i] = card;
                sparCardAccents[i] = acc;
                sparCardTitles[i] = title;
            }

            // 底部收兵清场按钮（动态紧随全部演武试炼卡之后）
            float dismissY = -84f - count * 74f - 8f;
            sparDismissBg = Ui3ACanvasFactory.CreateImage(rt, "SparDismissBtn",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, dismissY), new Vector2(-60f, 42f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(sparDismissBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            sparDismissTxt = Ui3ACanvasFactory.CreateText(sparDismissBg.transform, "Txt",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "收 兵 清 场（遣散当前演武对手）",
                Ui3ACanvasFactory.SerifBoldFont, 15, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
            var disBtn = sparDismissBg.gameObject.AddComponent<Button>();
            disBtn.transition = Selectable.Transition.None;
            disBtn.onClick.AddListener(() =>
            {
                sparCursorIndex = count;
                ExecuteSparCursorAction();
            });

            sparDetailText = Ui3ACanvasFactory.CreateText(rt, "SparFooter",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(30f, 22f), new Vector2(-60f, 46f),
                "开战自动回满气血法力、斟满葫芦并预充一段如意斗意，点击任意试炼立刻开打！",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false, wrap: true);

            sparPanelGo.SetActive(false);
        }

        void OpenSparSubPanel()
        {
            CloseBrewSubPanel();
            sparSubOpen = true;
            sparCursorIndex = 0;
            if (sparPanelGo != null) sparPanelGo.SetActive(true);
            RefreshSparSubPanel();
            Sfx.UiTabTurn();
        }

        void CloseSparSubPanel()
        {
            if (!sparSubOpen) return;
            sparSubOpen = false;
            if (sparPanelGo != null) sparPanelGo.SetActive(false);
            Sfx.UiClick();
        }

        void RefreshSparSubPanel()
        {
            if (sparPanelGo == null) return;
            int count = ShrineSparTrialController.Trials.Length;
            for (int i = 0; i < count; i++)
            {
                bool focused = sparCursorIndex == i;
                sparCardBgs[i].color = focused ? new Color(0.14f, 0.13f, 0.10f, 0.96f) : Ui3ACanvasFactory.ObsidianSlot;
                sparCardAccents[i].enabled = focused;
                sparCardTitles[i].color = focused ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.SoftWhite;
            }
            bool dismissFocused = sparCursorIndex == count;
            if (sparDismissBg != null)
                sparDismissBg.color = dismissFocused ? new Color(0.16f, 0.10f, 0.09f, 0.96f) : Ui3ACanvasFactory.ObsidianSlot;
            if (sparDismissTxt != null)
            {
                var ctrl = ShrineSparTrialController.Instance;
                sparDismissTxt.text = (ctrl != null && ctrl.IsTrialActive)
                    ? $"收 兵 清 场（正在演武：{ctrl.ActiveTrialName}）"
                    : "收 兵 清 场（当前无进行中的演武）";
            }
            if (sparDetailText != null)
            {
                sparDetailText.text = sparCursorIndex < count
                    ? ShrineSparTrialController.Trials[sparCursorIndex].practiceTip
                    : "立即遣散当前所有演武对手，恢复平静云台。";
            }
        }

        void ExecuteSparCursorAction()
        {
            int count = ShrineSparTrialController.Trials.Length;
            var ctrl = ShrineSparTrialController.EnsureExists();
            if (sparCursorIndex >= count)
            {
                ctrl.DismissCurrentTrial(silent: false);
                RefreshSparSubPanel();
                return;
            }
            GameObject actor = currentInteractor;
            int chosen = sparCursorIndex;
            Close();
            ctrl.StartTrial(chosen, actor);
        }

        /// <summary>供 F7 验收台直接唤出土地庙并直达「演武试炼」子立卷。</summary>
        public void OpenSparPanelDirectly(GameObject interactor)
        {
            Open(null, interactor, "星官云台 · 演武试炼");
            selectedIndex = 3;
            RefreshSelectionVisuals();
            OpenSparSubPanel();
        }

        void BuildBrewSubPanel()
        {
            var panelImg = Ui3ACanvasFactory.CreateImage(shrineCanvas.transform, "GourdBrewSubPanel",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(492f, 0f), new Vector2(760f, 650f),
                new Color(0.032f, 0.036f, 0.044f, 0.90f), raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(panelImg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateImage(panelImg.transform, "TopCinnabarBar",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2.5f), Ui3ACanvasFactory.CinnabarAccent);

            var rt = panelImg.rectTransform;
            brewPanelGo = panelImg.gameObject;

            Ui3ACanvasFactory.CreateV3TinySeal(rt, "BrewSeal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(30f, -26f), 26f, "酒", out _);
            Ui3ACanvasFactory.CreateText(rt, "BrewTitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(68f, -22f), new Vector2(-180f, 34f), "葫 芦 泡 酒   ·   仙 酿 调 配",
                Ui3ACanvasFactory.SerifBoldFont, 24, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft);

            // 返回云台按钮
            var backBg = Ui3ACanvasFactory.CreateImage(rt, "BrewBackBtn",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-28f, -24f), new Vector2(118f, 30f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(backBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateText(backBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "返回云台 [ESC]", Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
            var backBtn = backBg.gameObject.AddComponent<Button>();
            backBtn.transition = Selectable.Transition.None;
            backBtn.onClick.AddListener(CloseBrewSubPanel);

            Ui3ACanvasFactory.CreateHairline(rt, "BrewRule1",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -68f), new Vector2(-56f, 1f), Ui3ACanvasFactory.HairlineSoft);

            // 一、选酒区（4 款仙酿，2×2 卡片）
            Ui3ACanvasFactory.CreateText(rt, "WineSecHeader",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(30f, -80f), new Vector2(-60f, 22f),
                "一、择 仙 酿（决定每口回复量、口数与酒劲）",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft);

            int wineCount = GourdBrewCatalog.Wines.Length;
            wineCardBgs = new Image[wineCount];
            wineCardAccents = new Image[wineCount];
            wineCardTitles = new Text[wineCount];
            wineCardBadges = new Text[wineCount];

            for (int i = 0; i < wineCount; i++)
            {
                int capIdx = i;
                var w = GourdBrewCatalog.Wines[i];
                int col = i % 2;
                int row = i / 2;
                float x = 30f + col * 356f;
                float y = -110f - row * 78f;

                var card = Ui3ACanvasFactory.CreateImage(rt, "WineCard_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, y), new Vector2(342f, 68f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
                Ui3ACanvasFactory.CreateBorderFrame(card.transform, Ui3ACanvasFactory.HairlineFaint, 1f);

                var acc = Ui3ACanvasFactory.CreateImage(card.transform, "Accent",
                    new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), w.accentColor);

                var tTitle = Ui3ACanvasFactory.CreateText(card.transform, "Title",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(14f, -8f), new Vector2(-104f, 26f), w.name,
                    Ui3ACanvasFactory.SerifBoldFont, 17, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

                var tBadge = Ui3ACanvasFactory.CreateText(card.transform, "Badge",
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-10f, -10f), new Vector2(84f, 22f), "",
                    Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleRight, addShadow: false);

                Ui3ACanvasFactory.CreateText(card.transform, "Sub",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(14f, 8f), new Vector2(-24f, 22f), w.summary,
                    Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

                var btn = card.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    brewCursorIndex = capIdx;
                    ApplyBrewCursorAction();
                });

                var trig = card.gameObject.AddComponent<EventTrigger>();
                var en = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                en.callback.AddListener(_ =>
                {
                    if (brewCursorIndex != capIdx)
                    {
                        brewCursorIndex = capIdx;
                        Sfx.UiHover();
                        RefreshBrewSubPanel();
                    }
                });
                trig.triggers.Add(en);

                wineCardBgs[i] = card;
                wineCardAccents[i] = acc;
                wineCardTitles[i] = tTitle;
                wineCardBadges[i] = tBadge;
            }

            // 二、泡酒物区（6 枚东方奇珍，任配 2 槽，3×2 卡片）
            Ui3ACanvasFactory.CreateText(rt, "SoakSecHeader",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(30f, -278f), new Vector2(-60f, 22f),
                "二、泡 奇 珍（点击装入 / 取出，可同时浸泡 2 枚泡酒物叠加生效）",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft);

            int soakCount = GourdBrewCatalog.Soaks.Length;
            soakCardBgs = new Image[soakCount];
            soakCardAccents = new Image[soakCount];
            soakCardTitles = new Text[soakCount];
            soakCardBadges = new Text[soakCount];

            for (int i = 0; i < soakCount; i++)
            {
                int capIdx = wineCount + i;
                var sk = GourdBrewCatalog.Soaks[i];
                int col = i % 3;
                int row = i / 3;
                float x = 30f + col * 238f;
                float y = -308f - row * 102f;

                var card = Ui3ACanvasFactory.CreateImage(rt, "SoakCard_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, y), new Vector2(224f, 92f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
                Ui3ACanvasFactory.CreateBorderFrame(card.transform, Ui3ACanvasFactory.HairlineFaint, 1f);

                var acc = Ui3ACanvasFactory.CreateImage(card.transform, "Accent",
                    new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), sk.accentColor);

                var tTitle = Ui3ACanvasFactory.CreateText(card.transform, "Title",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(12f, -8f), new Vector2(-84f, 24f), sk.name,
                    Ui3ACanvasFactory.SerifBoldFont, 16, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

                var tBadge = Ui3ACanvasFactory.CreateText(card.transform, "Badge",
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                    new Vector2(-8f, -10f), new Vector2(72f, 20f), sk.tag,
                    Ui3ACanvasFactory.SansMediumFont, 11, sk.accentColor, TextAnchor.MiddleRight, addShadow: false);

                Ui3ACanvasFactory.CreateText(card.transform, "Desc",
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(12f, 6f), new Vector2(-22f, -38f), sk.desc,
                    Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

                var btn = card.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    brewCursorIndex = capIdx;
                    ApplyBrewCursorAction();
                });

                var trig = card.gameObject.AddComponent<EventTrigger>();
                var en = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                en.callback.AddListener(_ =>
                {
                    if (brewCursorIndex != capIdx)
                    {
                        brewCursorIndex = capIdx;
                        Sfx.UiHover();
                        RefreshBrewSubPanel();
                    }
                });
                trig.triggers.Add(en);

                soakCardBgs[i] = card;
                soakCardAccents[i] = acc;
                soakCardTitles[i] = tTitle;
                soakCardBadges[i] = tBadge;
            }

            // 底部实时配方摘要与饮酒提示
            Ui3ACanvasFactory.CreateHairline(rt, "BrewRule2",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 108f), new Vector2(-56f, 1f), Ui3ACanvasFactory.HairlineSoft);

            brewSummaryText = Ui3ACanvasFactory.CreateText(rt, "BrewSummary",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(30f, 66f), new Vector2(-60f, 30f), "",
                Ui3ACanvasFactory.SerifBoldFont, 15, Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleLeft, addShadow: false);

            brewDetailText = Ui3ACanvasFactory.CreateText(rt, "BrewDetail",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(30f, 22f), new Vector2(-60f, 38f),
                "战斗中随时按 [1] 或 [U]（手柄短按 LB）饮酒回血并触发泡酒奇效；云台调息自动斟满。",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleLeft, addShadow: false, wrap: true);

            brewPanelGo.SetActive(false);
        }

        GourdBrewSystem ResolveBrewSystem()
        {
            if (GourdBrewSystem.Instance != null) return GourdBrewSystem.Instance;
            GameObject actor = currentInteractor;
            if (actor == null)
            {
                var tc = FindObjectOfType<TravelController>();
                if (tc != null) actor = tc.gameObject;
            }
            if (actor == null) return null;
            return actor.GetComponent<GourdBrewSystem>() ?? actor.AddComponent<GourdBrewSystem>();
        }

        void OpenBrewSubPanel()
        {
            CloseSparSubPanel();
            brewSubOpen = true;
            brewCursorIndex = 0;
            if (brewPanelGo != null) brewPanelGo.SetActive(true);
            RefreshBrewSubPanel();
            Sfx.UiTabTurn();
        }

        void CloseBrewSubPanel()
        {
            if (!brewSubOpen) return;
            brewSubOpen = false;
            if (brewPanelGo != null) brewPanelGo.SetActive(false);
            Sfx.UiClick();
        }

        void ApplyBrewCursorAction()
        {
            var brew = ResolveBrewSystem();
            if (brew == null) return;
            int wineCount = GourdBrewCatalog.Wines.Length;
            if (brewCursorIndex < wineCount)
            {
                var w = GourdBrewCatalog.Wines[brewCursorIndex];
                brew.EquipWine(w.id);
                Toast.Show($"已换装仙酿【{w.name}】并斟满 {w.maxCharges} 口", 1.6f);
            }
            else
            {
                int sIdx = brewCursorIndex - wineCount;
                if (sIdx >= 0 && sIdx < GourdBrewCatalog.Soaks.Length)
                {
                    var sk = GourdBrewCatalog.Soaks[sIdx];
                    bool added = brew.ToggleSoak(sk.id);
                    Toast.Show(added ? $"已泡入奇珍【{sk.name}】" : $"已取出泡酒物【{sk.name}】", 1.4f);
                }
            }
            RefreshBrewSubPanel();
        }

        void RefreshBrewSubPanel()
        {
            if (brewPanelGo == null) return;
            var brew = ResolveBrewSystem();
            string curWineId = brew != null ? brew.EquippedWine.id : GourdBrewCatalog.WineCoconut;
            int wineCount = GourdBrewCatalog.Wines.Length;

            for (int i = 0; i < wineCount; i++)
            {
                var w = GourdBrewCatalog.Wines[i];
                bool equipped = w.id == curWineId;
                bool focused = brewCursorIndex == i;
                wineCardBgs[i].color = focused
                    ? new Color(0.14f, 0.13f, 0.10f, 0.96f)
                    : (equipped ? new Color(0.10f, 0.09f, 0.07f, 0.92f) : Ui3ACanvasFactory.ObsidianSlot);
                wineCardAccents[i].enabled = equipped || focused;
                wineCardTitles[i].color = (equipped || focused) ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.SoftWhite;
                wineCardBadges[i].text = equipped ? "已 盛 装" : w.subtitle;
                wineCardBadges[i].color = equipped ? Ui3ACanvasFactory.GoldBright : Ui3ACanvasFactory.StoneGrey;
            }

            for (int i = 0; i < GourdBrewCatalog.Soaks.Length; i++)
            {
                var sk = GourdBrewCatalog.Soaks[i];
                bool equipped = brew != null && brew.IsSoakEquipped(sk.id);
                bool focused = brewCursorIndex == wineCount + i;
                soakCardBgs[i].color = focused
                    ? new Color(0.14f, 0.13f, 0.10f, 0.96f)
                    : (equipped ? new Color(0.10f, 0.09f, 0.07f, 0.92f) : Ui3ACanvasFactory.ObsidianSlot);
                soakCardAccents[i].enabled = equipped || focused;
                soakCardTitles[i].color = (equipped || focused) ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.SoftWhite;
                soakCardBadges[i].text = equipped ? "★ 已泡入" : sk.tag;
                soakCardBadges[i].color = equipped ? Ui3ACanvasFactory.CinnabarAccent : sk.accentColor;
            }

            if (brewSummaryText != null)
                brewSummaryText.text = brew != null ? brew.BuildConfigSummaryLine() : "";
            if (brewDetailText != null)
            {
                if (brewCursorIndex < wineCount)
                {
                    var w = GourdBrewCatalog.Wines[brewCursorIndex];
                    brewDetailText.text = $"【{w.name}】{w.summary}  ·  按 [1 / U]（手柄 LB）饮酒，调息自动斟满。";
                }
                else
                {
                    var sk = GourdBrewCatalog.Soaks[Mathf.Clamp(brewCursorIndex - wineCount, 0, GourdBrewCatalog.Soaks.Length - 1)];
                    brewDetailText.text = $"【{sk.name} · {sk.tag}】{sk.desc}";
                }
            }
        }

        /// <summary>供 F7 验收台直接唤出土地庙并直达「葫芦泡酒」子立卷。</summary>
        public void OpenBrewPanelDirectly(GameObject interactor)
        {
            Open(null, interactor, "星官云台 · 葫芦调酒");
            selectedIndex = 2;
            RefreshSelectionVisuals();
            OpenBrewSubPanel();
        }

        void RefreshSelectionVisuals()
        {
            if (rowLabels == null) return;
            for (int i = 0; i < MenuItems.Length; i++)
            {
                bool sel = i == selectedIndex;
                rowBgImages[i].color = sel ? Ui3ACanvasFactory.SelectedFrost : Color.clear;
                rowAccentBars[i].enabled = sel;
                rowLabels[i].color = sel ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.StoneGrey;
                rowLabels[i].fontSize = sel ? 24 : 21;
                rowLabels[i].rectTransform.anchoredPosition = new Vector2(sel ? 20f : 12f, 0f);
            }
            if (hintText != null)
                hintText.text = MenuItems[Mathf.Clamp(selectedIndex, 0, MenuItems.Length - 1)].hint;
        }

        public void Open(ShrineWaypointInteractable shrine, GameObject interactor, string overrideTitle = null)
        {
            if (open) return;
            InkGoldUI.CloseOtherExternalModals(ModalId);
            currentShrine = shrine;
            currentInteractor = interactor;
            shrineTitle = !string.IsNullOrEmpty(overrideTitle)
                ? overrideTitle
                : (shrine != null && !string.IsNullOrEmpty(shrine.DisplayName) ? shrine.DisplayName : "星官云台");
            selectedIndex = 0;
            open = true;
            openAnim = 0f;
            InkGoldUI.SyncCursorState();

            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                EnsureUguiBuilt();
                titleText.text = shrineTitle;
                RefreshSelectionVisuals();
                shrineCanvas.gameObject.SetActive(true);
                shrineGroup.blocksRaycasts = true;
                shrineGroup.interactable = true;
            }

            Sfx.UiShrineIncenseBell();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            brewSubOpen = false;
            sparSubOpen = false;
            currentShrine = null;
            currentInteractor = null;
            if (brewPanelGo != null) brewPanelGo.SetActive(false);
            if (sparPanelGo != null) sparPanelGo.SetActive(false);
            if (shrineGroup != null)
            {
                shrineGroup.alpha = 0f;
                shrineGroup.blocksRaycasts = false;
                shrineGroup.interactable = false;
            }
            if (shrineCanvas != null)
                shrineCanvas.gameObject.SetActive(false);
            InkGoldUI.NotifyModalClosed(0.18f);
        }

        void Update()
        {
            if (!open) return;
            openAnim = Mathf.MoveTowards(openAnim, 1f, Time.unscaledDeltaTime * 5.8f);
            InkGoldUI.SyncCursorState();

            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && shrineGroup != null)
            {
                float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(openAnim), 3f);
                shrineGroup.alpha = ease;
                contentColumnRt.anchoredPosition = new Vector2(68f - (1f - ease) * 32f, 0f);
            }

            if (brewSubOpen)
            {
                int totalBrew = GourdBrewCatalog.Wines.Length + GourdBrewCatalog.Soaks.Length;
                int navV = InputPromptAdapter.GetVerticalNavStep();
                int navH = InputPromptAdapter.GetHorizontalNavStep();
                if (navH != 0)
                {
                    brewCursorIndex = (brewCursorIndex + navH + totalBrew) % totalBrew;
                    Sfx.UiClick();
                    RefreshBrewSubPanel();
                }
                else if (navV != 0)
                {
                    int stride = brewCursorIndex < GourdBrewCatalog.Wines.Length ? 2 : 3;
                    brewCursorIndex = (brewCursorIndex + navV * stride + totalBrew) % totalBrew;
                    Sfx.UiClick();
                    RefreshBrewSubPanel();
                }
                else if (InputPromptAdapter.GetConfirmDown() || Input.GetKeyDown(KeyCode.Space))
                {
                    ApplyBrewCursorAction();
                }
                else if (InputPromptAdapter.GetCancelDown())
                {
                    CloseBrewSubPanel();
                }
                return;
            }

            if (sparSubOpen)
            {
                int totalSpar = ShrineSparTrialController.Trials.Length + 1;
                int navV = InputPromptAdapter.GetVerticalNavStep();
                if (navV != 0)
                {
                    sparCursorIndex = (sparCursorIndex + navV + totalSpar) % totalSpar;
                    Sfx.UiClick();
                    RefreshSparSubPanel();
                }
                else if (InputPromptAdapter.GetConfirmDown() || Input.GetKeyDown(KeyCode.Space))
                {
                    ExecuteSparCursorAction();
                }
                else if (InputPromptAdapter.GetCancelDown())
                {
                    CloseSparSubPanel();
                }
                return;
            }

            int navMainV = InputPromptAdapter.GetVerticalNavStep();
            if (navMainV != 0)
            {
                selectedIndex = (selectedIndex + navMainV + MenuItems.Length) % MenuItems.Length;
                Sfx.UiClick();
                RefreshSelectionVisuals();
            }
            else if (InputPromptAdapter.GetConfirmDown() || Input.GetKeyDown(KeyCode.Space))
            {
                Sfx.UiClick();
                ExecuteOption(selectedIndex);
            }
            else if (InputPromptAdapter.GetCancelDown())
            {
                Close();
            }
        }

        void ExecuteOption(int idx)
        {
            switch (idx)
            {
                case 0: // 调息复元
                    PerformRestHeal();
                    break;
                case 1: // 缩地传送
                    Close();
                    (WorldMapUI.Instance ?? FindObjectOfType<WorldMapUI>())?.Open();
                    break;
                case 2: // 葫芦泡酒（仙酿与泡酒物调配）
                    OpenBrewSubPanel();
                    break;
                case 3: // 演武试炼（单挑镇阶天将 / 毕方 / 双异兽 / 巨灵神影）
                    OpenSparSubPanel();
                    break;
                case 4: // 丹炉炼化
                    Close();
                    if (!Alchemy.OpenRemoteStation())
                        Toast.Show("当前场景尚未安置丹炉，稍后于丹庭开启炼化", 2.0f);
                    break;
                case 5: // 披挂整备（直达 V3.1 3D 实时暗棚猴哥披挂总卷）
                    Close();
                    NineHeavenUnifiedHubUI.EnsureExists().Open(UnifiedHubTab.Attire);
                    break;
                case 6: // 影集典藏
                    Close();
                    CinematicGalleryUI.OpenGallery(0);
                    break;
                default: // 起身离去
                    Close();
                    break;
            }
        }

        void PerformRestHeal()
        {
            GameObject actor = currentInteractor;
            if (actor == null)
            {
                var tc = FindObjectOfType<TravelController>();
                if (tc != null) actor = tc.gameObject;
            }
            if (actor != null)
            {
                var hp = actor.GetComponent<Damageable>();
                if (hp != null) hp.ResetHealth();
                var mp = actor.GetComponent<ManaPool>();
                if (mp != null) mp.Restore(mp.maxMana);
                var rs = actor.GetComponent<RealmStatus>();
                if (rs != null) rs.Clear();
                var gourd = actor.GetComponent<GourdBrewSystem>() ?? GourdBrewSystem.Instance;
                gourd?.RefillCharges(silent: true);

                UnifiedSaveManager.AutoSave(actor.transform);
            }

            Vector3 fxPos = currentShrine != null
                ? currentShrine.transform.position
                : (actor != null ? actor.transform.position + actor.transform.forward * 1.6f : Vector3.zero);
            Vfx3AEffectsRuntime.SpawnShrineIncense3A(fxPos, firstIgnite: false);
            NineHeavenAudioDirector.EnsureExists().PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.34f, 1.08f);
            Toast.Show($"于 {shrineTitle} 调息定神 · 气血法力与葫芦已斟满并存盘", 2.2f);
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (!open) return;
            GUI.depth = -32;
            float s = InkGoldUI.FitScale;
            float panelW = Mathf.Clamp(Screen.width * 0.27f, 320f * s, 430f * s);
            InkGoldUI.Fill(new Rect(0f, 0f, panelW + 48f * s, Screen.height), new Color(0.015f, 0.022f, 0.028f, 0.72f));
            InkGoldUI.DrawText(new Rect(44f * s, Screen.height * 0.16f, panelW, 40f * s), shrineTitle,
                InkGoldUI.BrushFont, Mathf.RoundToInt(30f * s), InkGoldUI.GoldBright, TextAnchor.MiddleLeft);
        }
    }
}
