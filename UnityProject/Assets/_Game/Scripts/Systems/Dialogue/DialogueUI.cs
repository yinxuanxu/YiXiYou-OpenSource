using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Zaomeng.Systems.NpcMind;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Dialogue
{
    /// <summary>
    /// 《忆西游》影院级水墨对话界面（UGUI + UI3A_FrostedPaperPanel + UI3A_InkWashDissolve 版）：
    /// - 底部宣纸柔边水墨渐变承托 + 左侧无缝羽化宋画 NPC 肖像 + 朱砂名章与称号 + 态度徽标；
    /// - 右侧清雅乌丝栏多分支选项（悬浮/聚焦触发墨迹流淌晕开高亮）；
    /// - 完整支持键盘 / 鼠标 / Xbox & PlayStation 手柄三端无滞涩择项与动态按键提示；
    /// - 保留自由交谈（灵犀传音）与 UseLegacyOnGuiFallback 应急开关。
    /// </summary>
    public sealed class DialogueUI : MonoBehaviour
    {
        const int MaxChoiceRows = 6;

        int selectedChoice;
        DialogueNodeDef lastRenderedNode;
        string freeChatDraft = "";
        float openBlend;
        float typeElapsed;
        const float CharsPerSecond = 38f;
        int lastShownCharCount = -1;
        string cachedFullBody = "";

        static readonly Dictionary<string, Texture2D> npcPortraitCache = new Dictionary<string, Texture2D>();

        // 3A UGUI 节点缓存
        Canvas dlgCanvas;
        CanvasGroup dlgGroup;
        RectTransform bottomBand;
        Material frostedTrayMat;
        Material topHairlineMat;
        RawImage portraitImg;
        RectTransform contentRect;
        Text sealGlyphText;
        Text speakerText;
        Text titleText;
        Text attitudeText;
        RectTransform attitudeBadge;
        Text bodyTextUi;
        Text promptFooterText;

        sealed class ChoiceRowView
        {
            public RectTransform root;
            public Image inkBg;
            public Material inkMat;
            public Image leftAccent;
            public Text label;
            public Button button;
            public float highlightBlend;
        }

        readonly ChoiceRowView[] choiceRows = new ChoiceRowView[MaxChoiceRows];
        bool freeChatOptionVisible;
        InputDeviceKind lastPromptDevice = (InputDeviceKind)(-1);
        int lastChoiceCountForPrompt = -1;

        public bool HasUguiBuilt => dlgCanvas != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            npcPortraitCache.Clear();
        }

        public static Texture2D GetNpcPortrait(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return null;
            if (npcPortraitCache.TryGetValue(npcId, out var tex)) return tex;
            tex = Resources.Load<Texture2D>("UI/Sanctum/NPCs/" + npcId);
            npcPortraitCache[npcId] = tex;
            return tex;
        }

        void Awake()
        {
            if (!Application.isBatchMode) EnsureUgui();
        }

        void OnDestroy()
        {
            Ui3ACanvasFactory.SafeDestroyMaterial(ref frostedTrayMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref topHairlineMat);
            for (int i = 0; i < choiceRows.Length; i++)
            {
                if (choiceRows[i] != null)
                    Ui3ACanvasFactory.SafeDestroyMaterial(ref choiceRows[i].inkMat);
            }
        }

        void EnsureUgui()
        {
            if (dlgCanvas != null) return;
            dlgCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_DialogueCanvas",
                Ui3ACanvasFactory.SortDialogue, interactive: true, out dlgGroup);
            dlgGroup.alpha = 0f;
            dlgGroup.blocksRaycasts = false;
            dlgGroup.interactable = false;

            // 1. 底部宣纸柔边水墨承托带（顶部柔和羽化，绝不硬切 3D 绝景）
            bottomBand = Ui3ACanvasFactory.CreateRect(dlgCanvas.transform, "DialogueTray",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 300f));

            frostedTrayMat = Ui3ACanvasFactory.CreateFrostedPaperMaterial(
                new Color(0.018f, 0.028f, 0.036f, 0.90f),
                softX: 0.02f, softY: 0.24f, borderWidth: 0.008f,
                borderColor: new Color(0.84f, 0.70f, 0.40f, 0.45f));
            var trayImg = Ui3ACanvasFactory.CreateImage(bottomBand, "InkPaperBackdrop",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                Color.white, Ui3ACanvasFactory.WhiteSprite, frostedTrayMat, raycast: true);
            var trayBtn = trayImg.gameObject.AddComponent<Button>();
            trayBtn.transition = Selectable.Transition.None;
            trayBtn.onClick.AddListener(HandleTrayClicked);

            topHairlineMat = Ui3ACanvasFactory.CreateGoldFoilMaterial(
                new Color(0.88f, 0.74f, 0.42f, 0.65f), flowSpeed: 0.35f, flowIntensity: 0.55f, chargeLevel: 0.15f);
            Ui3ACanvasFactory.CreateImage(bottomBand, "TopGoldHairline",
                new Vector2(0.08f, 1f), new Vector2(0.92f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -24f), new Vector2(0f, 2f), Color.white, Ui3ACanvasFactory.BarTrimSprite, topHairlineMat);

            // 2. 左侧宋画肖像
            portraitImg = Ui3ACanvasFactory.CreateRawImage(bottomBand, "NpcPortrait",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(104f, -6f), new Vector2(280f, 372f), null, Color.white);
            portraitImg.gameObject.SetActive(false);

            // 3. 正文与名章内容区
            contentRect = Ui3ACanvasFactory.CreateRect(bottomBand, "ContentArea",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(60f, -14f), new Vector2(1080f, -38f));

            Ui3ACanvasFactory.CreateCinnabarSeal(contentRect, "SpeakerSeal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -26f), 36f, "仙", out _, out sealGlyphText);

            speakerText = Ui3ACanvasFactory.CreateText(contentRect, "SpeakerName",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(48f, -20f), new Vector2(360f, 48f), "", InkGoldUI.BrushFont, 38,
                Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleLeft, addShadow: true);

            titleText = Ui3ACanvasFactory.CreateText(contentRect, "SpeakerTitle",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(240f, -26f), new Vector2(420f, 36f), "", InkGoldUI.ScrollFont, 21,
                Ui3ACanvasFactory.KunlunCyan, TextAnchor.MiddleLeft, addShadow: true);

            attitudeBadge = Ui3ACanvasFactory.CreateRect(contentRect, "AttitudeBadge",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -28f), new Vector2(168f, 34f));
            Ui3ACanvasFactory.CreateImage(attitudeBadge, "Bg",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.05f, 0.07f, 0.08f, 0.78f), Ui3ACanvasFactory.WhiteSprite, null, false);
            Ui3ACanvasFactory.CreateImage(attitudeBadge, "Trim",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 2f),
                new Color(0.84f, 0.70f, 0.40f, 0.58f), Ui3ACanvasFactory.BarTrimSprite, null, false);
            attitudeText = Ui3ACanvasFactory.CreateText(attitudeBadge, "Label",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                "", InkGoldUI.SansFont, 15, Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleCenter, addShadow: false);

            bodyTextUi = Ui3ACanvasFactory.CreateText(contentRect, "BodyText",
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -24f), new Vector2(0f, -108f), "", InkGoldUI.ScrollFont, 26,
                Ui3ACanvasFactory.IvoryText, TextAnchor.UpperLeft, addShadow: true, wrap: true);
            bodyTextUi.lineSpacing = 1.28f;

            promptFooterText = Ui3ACanvasFactory.CreateText(bottomBand, "PromptFooter",
                new Vector2(0.06f, 0f), new Vector2(0.94f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 12f), new Vector2(0f, 28f), "", InkGoldUI.SansFont, 16,
                new Color(0.76f, 0.74f, 0.68f, 0.78f), TextAnchor.MiddleRight, addShadow: false);

            // 4. 右侧悬浮清雅乌丝栏多分支选项（悬浮/聚焦触发水墨晕染流动高亮）
            for (int i = 0; i < MaxChoiceRows; i++)
            {
                int rowIdx = i;
                var rowRt = Ui3ACanvasFactory.CreateRect(dlgCanvas.transform, "ChoiceRow_" + i,
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-116f, 324f + i * 62f), new Vector2(560f, 52f));

                var rowInkMat = Ui3ACanvasFactory.CreateInkWashMaterial(
                    new Color(0.032f, 0.048f, 0.058f, 0.90f),
                    new Color(0.92f, 0.76f, 0.40f, 0.88f), 0.45f);
                var bgImg = Ui3ACanvasFactory.CreateImage(rowRt, "InkBack",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                    Color.white, Ui3ACanvasFactory.BrushEdgeSprite, rowInkMat, raycast: true);

                var leftAcc = Ui3ACanvasFactory.CreateImage(rowRt, "GoldBar",
                    new Vector2(0f, 0.14f), new Vector2(0f, 0.86f), new Vector2(0f, 0.5f),
                    new Vector2(8f, 0f), new Vector2(3.5f, 0f), Ui3ACanvasFactory.GoldBright);

                var lbl = Ui3ACanvasFactory.CreateText(rowRt, "ChoiceLabel",
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(10f, 0f), new Vector2(-36f, 0f), "", InkGoldUI.ScrollFont, 21,
                    Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleLeft, addShadow: true);

                var btn = bgImg.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => HandleChoiceClicked(rowIdx));

                var trigger = bgImg.gameObject.AddComponent<EventTrigger>();
                var enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enterEntry.callback.AddListener(_ => OnChoicePointerEnter(rowIdx));
                trigger.triggers.Add(enterEntry);

                rowRt.gameObject.SetActive(false);
                choiceRows[i] = new ChoiceRowView
                {
                    root = rowRt,
                    inkBg = bgImg,
                    inkMat = rowInkMat,
                    leftAccent = leftAcc,
                    label = lbl,
                    button = btn,
                    highlightBlend = 0f
                };
            }
        }

        void OnChoicePointerEnter(int rowIdx)
        {
            if (selectedChoice != rowIdx)
            {
                selectedChoice = rowIdx;
                Sfx.Unlock();
            }
        }

        void HandleTrayClicked()
        {
            if (!DialogueManager.IsOpen) return;
            var mgr = DialogueManager.Instance;
            if (mgr == null || mgr.IsFreeChatMode || Time.frameCount <= mgr.OpenedFrame) return;
            if (mgr.VisibleChoices.Count > 0)
            {
                if (lastShownCharCount < cachedFullBody.Length) typeElapsed = 99f;
                return;
            }
            if (lastShownCharCount < cachedFullBody.Length) typeElapsed = 99f;
            else { Sfx.Unlock(); mgr.AdvanceLine(); }
        }

        void HandleChoiceClicked(int rowIdx)
        {
            var mgr = DialogueManager.Instance;
            if (mgr == null || !DialogueManager.IsOpen || mgr.IsFreeChatMode) return;
            var choices = mgr.VisibleChoices;
            if (rowIdx < choices.Count)
            {
                Sfx.Skill();
                mgr.SelectChoice(rowIdx);
            }
            else if (freeChatOptionVisible && rowIdx == choices.Count)
            {
                mgr.SetFreeChatMode(true);
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (!DialogueManager.IsOpen)
            {
                openBlend = 0f;
                if (dlgGroup != null && dlgGroup.alpha > 0.001f)
                {
                    dlgGroup.alpha = 0f;
                    dlgGroup.blocksRaycasts = false;
                    dlgGroup.interactable = false;
                }
                return;
            }
            var mgr = DialogueManager.Instance;
            if (mgr == null) return;

            openBlend = Mathf.MoveTowards(openBlend, 1f, dt * 5.2f);
            InkGoldUI.SyncCursorState();

            if (mgr.CurrentNode != lastRenderedNode)
            {
                lastRenderedNode = mgr.CurrentNode;
                selectedChoice = 0;
                typeElapsed = 0f;
                lastShownCharCount = -1;
                RefreshStaticNodeUi(mgr);
            }
            else
            {
                typeElapsed += dt;
            }

            UpdateUguiFrame(mgr, dt);

            if (Time.frameCount <= mgr.OpenedFrame) return;

            if (mgr.IsFreeChatMode)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    if (!string.IsNullOrWhiteSpace(freeChatDraft))
                    {
                        mgr.SubmitFreeChatMessage(freeChatDraft);
                        freeChatDraft = "";
                    }
                }
                return;
            }

            string rawText = mgr.CurrentNode != null && mgr.CurrentNode.text != null ? mgr.CurrentNode.text : "";
            int shownChars = Mathf.FloorToInt(typeElapsed * CharsPerSecond);
            bool typingDone = shownChars >= rawText.Length;

            var choices = mgr.VisibleChoices;
            bool showFreeChat = NpcBrainRegistry.IsFreeChatAvailable && choices.Count > 0;
            int totalSelectable = Mathf.Min(MaxChoiceRows, choices.Count + (showFreeChat ? 1 : 0));

            if (totalSelectable > 0)
            {
                int navV = InputPromptAdapter.GetMenuVerticalStep();
                if (navV < 0)
                {
                    selectedChoice = (selectedChoice - 1 + totalSelectable) % totalSelectable;
                    Sfx.Unlock();
                }
                else if (navV > 0)
                {
                    selectedChoice = (selectedChoice + 1) % totalSelectable;
                    Sfx.Unlock();
                }
                else if (InputPromptAdapter.GetConfirmDown() || Input.GetKeyDown(KeyCode.G) || Input.GetKeyDown(KeyCode.JoystickButton3))
                {
                    if (!typingDone) typeElapsed = 99f;
                    else HandleChoiceClicked(selectedChoice);
                }
                else
                {
                    for (int k = 0; k < choices.Count && k < 4; k++)
                    {
                        if (Input.GetKeyDown(KeyCode.Alpha1 + k))
                        {
                            Sfx.Skill();
                            mgr.SelectChoice(k);
                            break;
                        }
                    }
                }
            }
            else
            {
                if (InputPromptAdapter.GetConfirmDown() || Input.GetKeyDown(KeyCode.G) || Input.GetKeyDown(KeyCode.JoystickButton3))
                {
                    if (!typingDone) typeElapsed = 99f;
                    else { Sfx.Unlock(); mgr.AdvanceLine(); }
                }
            }

            if (InputPromptAdapter.GetCancelDown())
            {
                mgr.EndDialogue();
            }
        }

        void RefreshStaticNodeUi(DialogueManager mgr)
        {
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback || Application.isBatchMode) return;
            EnsureUgui();
            var node = mgr.CurrentNode;
            if (node == null) return;

            string speaker = string.IsNullOrEmpty(node.speaker)
                ? (mgr.CurrentNpc != null ? mgr.CurrentNpc.name : "")
                : node.speaker;
            string title = string.IsNullOrEmpty(node.speakerTitle)
                ? (mgr.CurrentNpc != null ? mgr.CurrentNpc.title : "")
                : node.speakerTitle;

            string sealChar = !string.IsNullOrEmpty(title) && title.Contains("官") ? "官"
                            : (!string.IsNullOrEmpty(title) && (title.Contains("师") || title.Contains("匠")) ? "师"
                            : (!string.IsNullOrEmpty(title) && title.Contains("将") ? "将" : "仙"));

            if (sealGlyphText != null) sealGlyphText.text = sealChar;
            if (speakerText != null) speakerText.text = speaker;
            if (titleText != null)
            {
                titleText.text = string.IsNullOrEmpty(title) ? "" : ("·  " + title);
                float nameW = Mathf.Max(90f, speaker.Length * 42f + 22f);
                titleText.rectTransform.anchoredPosition = new Vector2(48f + nameW, -26f);
            }

            bool wukongSpeaking = speaker.Contains("悟空") || speaker.Contains("大圣") || speaker.Contains("石猴");
            Texture2D portrait = mgr.CurrentNpc != null ? GetNpcPortrait(mgr.CurrentNpc.id) : null;
            if (portraitImg != null)
            {
                if (portrait != null)
                {
                    portraitImg.texture = portrait;
                    float shade = wukongSpeaking ? 0.72f : 1f;
                    portraitImg.color = new Color(shade, shade, shade, 1f);
                    portraitImg.gameObject.SetActive(true);
                    if (contentRect != null)
                    {
                        contentRect.anchoredPosition = new Vector2(118f, -14f);
                        contentRect.sizeDelta = new Vector2(1060f, -38f);
                    }
                }
                else
                {
                    portraitImg.gameObject.SetActive(false);
                    if (contentRect != null)
                    {
                        contentRect.anchoredPosition = new Vector2(0f, -14f);
                        contentRect.sizeDelta = new Vector2(1180f, -38f);
                    }
                }
            }

            if (attitudeBadge != null && attitudeText != null)
            {
                bool hasNpc = mgr.CurrentNpc != null;
                attitudeBadge.gameObject.SetActive(hasNpc);
                if (hasNpc)
                    attitudeText.text = "态度 · " + UnifiedSaveManager.GetNpcAttitudeLabel(mgr.CurrentNpc.id);
            }

            var choices = mgr.VisibleChoices;
            freeChatOptionVisible = NpcBrainRegistry.IsFreeChatAvailable && choices.Count > 0;
            int totalRows = Mathf.Min(MaxChoiceRows, choices.Count + (freeChatOptionVisible ? 1 : 0));

            for (int i = 0; i < MaxChoiceRows; i++)
            {
                var row = choiceRows[i];
                if (row == null) continue;
                bool visible = !mgr.IsFreeChatMode && i < totalRows;
                row.root.gameObject.SetActive(visible);
                if (!visible) continue;

                // 从上到下排列在对话框右上方
                float yFromBottom = 326f + (totalRows - 1 - i) * 60f;
                row.root.anchoredPosition = new Vector2(-116f, yFromBottom);
                if (i < choices.Count)
                {
                    row.label.text = $"{i + 1}.  {choices[i].label}";
                }
                else
                {
                    row.label.text = "◇  自由追问（灵犀传音）";
                }
            }
        }

        void UpdateUguiFrame(DialogueManager mgr, float dt)
        {
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback || dlgGroup == null) return;
            var node = mgr.CurrentNode;
            if (node == null) return;

            float ease = openBlend * openBlend * (3f - 2f * openBlend);
            dlgGroup.alpha = ease;
            dlgGroup.blocksRaycasts = ease > 0.1f && !mgr.IsFreeChatMode;
            dlgGroup.interactable = ease > 0.1f && !mgr.IsFreeChatMode;

            if (bottomBand != null)
                bottomBand.anchoredPosition = new Vector2(0f, -(1f - ease) * 34f);

            string fullBody = mgr.IsFreeChatMode
                ? (mgr.IsWaitingFreeChatReply ? "思忖片刻……" : (!string.IsNullOrEmpty(mgr.FreeChatReplyOverride) ? mgr.FreeChatReplyOverride : (node.text ?? "")))
                : (node.text ?? "");
            cachedFullBody = fullBody;

            int targetChars = mgr.IsFreeChatMode ? fullBody.Length : Mathf.Clamp(Mathf.FloorToInt(typeElapsed * CharsPerSecond), 0, fullBody.Length);
            if (targetChars != lastShownCharCount && bodyTextUi != null)
            {
                lastShownCharCount = targetChars;
                bodyTextUi.text = targetChars < fullBody.Length ? fullBody.Substring(0, targetChars) : fullBody;
            }

            // 刷新选项水墨流淌高亮
            var choices = mgr.VisibleChoices;
            int totalRows = Mathf.Min(MaxChoiceRows, choices.Count + (freeChatOptionVisible ? 1 : 0));
            for (int i = 0; i < totalRows; i++)
            {
                var row = choiceRows[i];
                if (row == null || !row.root.gameObject.activeSelf) continue;
                bool sel = i == selectedChoice;
                row.highlightBlend = Mathf.MoveTowards(row.highlightBlend, sel ? 1f : 0f, dt * 6.5f);
                Ui3ACanvasFactory.SetInkProgress(row.inkMat, Mathf.Lerp(0.55f, 1.0f, row.highlightBlend));
                if (row.inkMat != null)
                {
                    row.inkMat.color = Color.Lerp(
                        new Color(0.024f, 0.036f, 0.044f, 0.80f),
                        new Color(0.062f, 0.056f, 0.040f, 0.95f),
                        row.highlightBlend);
                }
                if (row.leftAccent != null)
                {
                    Color acc = sel ? Ui3ACanvasFactory.GoldBright : new Color(0.46f, 0.66f, 0.64f, 0.35f);
                    row.leftAccent.color = acc;
                }
                if (row.label != null)
                {
                    bool isFreeChatRow = freeChatOptionVisible && i == choices.Count;
                    row.label.color = isFreeChatRow
                        ? Ui3ACanvasFactory.KunlunCyan
                        : (sel ? Ui3ACanvasFactory.GoldBright : Ui3ACanvasFactory.IvoryText);
                }
            }

            // 仅在输入设备或选项数变化时更新底部提示（0 GC）
            if (promptFooterText != null && (lastPromptDevice != InputPromptAdapter.ActiveDevice || lastChoiceCountForPrompt != totalRows))
            {
                lastPromptDevice = InputPromptAdapter.ActiveDevice;
                lastChoiceCountForPrompt = totalRows;
                string nav = InputPromptAdapter.GetGlyph(GamePromptAction.NavigateVertical);
                string ok = InputPromptAdapter.GetGlyph(GamePromptAction.Confirm);
                string back = InputPromptAdapter.GetGlyph(GamePromptAction.Cancel);
                promptFooterText.text = totalRows > 0
                    ? $"{nav} 择项   ·   {ok} 确认   ·   {back} 结束对话"
                    : $"{ok} 继续   ·   {back} 结束对话";
            }
        }

        void OnGUI()
        {
            if (!DialogueManager.IsOpen) return;
            var mgr = DialogueManager.Instance;
            if (mgr == null || mgr.CurrentNode == null) return;

            // 自由交谈文本输入仍由轻量 IMGUI TextField 承接；正常对话全走 UGUI（除非显式开启 Legacy 回退）
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                if (mgr.IsFreeChatMode && NpcBrainRegistry.IsFreeChatAvailable)
                    DrawFreeChatInputOverlay(mgr);
                return;
            }

            DrawLegacyOnGui(mgr);
        }

        void DrawFreeChatInputOverlay(DialogueManager mgr)
        {
            GUI.depth = -38;
            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);
            float sw = Screen.width;
            float sh = Screen.height;
            float bandH = Mathf.Clamp(sh * 0.27f, 198f * s, 260f * s);
            float contentW = Mathf.Min(sw * 0.64f, 880f * s);
            float contentX = (sw - contentW) * 0.5f;
            float inputY = sh - bandH - 54f * s;

            Rect inputBar = new Rect(contentX, inputY, contentW - 210f * s, 38f * s);
            InkGoldUI.DrawUisilanSlot(inputBar, true, false, true, InkGoldUI.GoldBright);
            freeChatDraft = GUI.TextField(new Rect(inputBar.x + 10f * s, inputBar.y + 6f * s, inputBar.width - 20f * s, inputBar.height - 12f * s), freeChatDraft, 80);

            if (InkGoldUI.DrawPrepButton(new Rect(inputBar.xMax + 10f * s, inputY, 94f * s, 38f * s), "传音", F(16), !mgr.IsWaitingFreeChatReply))
            {
                if (!string.IsNullOrWhiteSpace(freeChatDraft))
                {
                    mgr.SubmitFreeChatMessage(freeChatDraft);
                    freeChatDraft = "";
                }
            }
            if (InkGoldUI.DrawPrepButton(new Rect(inputBar.xMax + 112f * s, inputY, 94f * s, 38f * s), "返回", F(16), true))
                mgr.SetFreeChatMode(false);
        }

        void DrawLegacyOnGui(DialogueManager mgr)
        {
            GUI.depth = -38;
            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);
            float sw = Screen.width;
            float sh = Screen.height;

            var node = mgr.CurrentNode;
            var choices = mgr.VisibleChoices;

            float ease = openBlend * openBlend * (3f - 2f * openBlend);
            float slideOffset = (1f - ease) * 26f * s;
            Color prevGuiCol = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, ease);

            float bandH = Mathf.Clamp(sh * 0.27f, 198f * s, 260f * s);
            float featherExtra = 86f * s;
            Rect band = new Rect(0f, sh - bandH + slideOffset, sw, bandH);
            Rect featherRect = new Rect(0f, band.y - featherExtra, sw, bandH + featherExtra);
            InkGoldUI.DrawTinted(featherRect, InkGoldUI.FeatheredInkBandTexture, new Color(0.018f, 0.028f, 0.034f, 0.98f * ease));

            Texture2D portrait = mgr.CurrentNpc != null ? GetNpcPortrait(mgr.CurrentNpc.id) : null;
            float contentW = Mathf.Min(sw * 0.64f, 880f * s);
            float contentX = (sw - contentW) * 0.5f;

            string speakerCheck = !string.IsNullOrEmpty(node.speaker) ? node.speaker : "";
            bool wukongSpeaking = speakerCheck.Contains("悟空") || speakerCheck.Contains("大圣") || speakerCheck.Contains("石猴");

            if (portrait != null)
            {
                float portH = Mathf.Clamp(bandH * 1.48f, 290f * s, 380f * s);
                float portW = portH * (512f / 682f);
                float portX = Mathf.Max(sw * 0.05f, contentX - portW * 0.86f);
                float portY = sh - portH + 14f * s + slideOffset;
                float portShade = wukongSpeaking ? 0.74f : 1.0f;
                GUI.color = new Color(portShade, portShade, portShade, ease);
                GUI.DrawTexture(new Rect(portX, portY, portW, portH), portrait, ScaleMode.ScaleToFit, true);
                GUI.color = new Color(1f, 1f, 1f, ease);
                contentX = Mathf.Max(contentX, portX + portW + 14f * s);
                contentW = Mathf.Min(contentW, sw * 0.94f - contentX);
            }

            InkGoldUI.DrawFadeHairline(new Rect(sw * 0.08f, band.y, sw * 0.84f, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.52f));

            string speaker = string.IsNullOrEmpty(node.speaker)
                ? (mgr.CurrentNpc != null ? mgr.CurrentNpc.name : "")
                : node.speaker;
            string title = string.IsNullOrEmpty(node.speakerTitle)
                ? (mgr.CurrentNpc != null ? mgr.CurrentNpc.title : "")
                : node.speakerTitle;

            float sealSz = 26f * s;
            string sealChar = !string.IsNullOrEmpty(title) && title.Contains("官") ? "官"
                            : (!string.IsNullOrEmpty(title) && (title.Contains("师") || title.Contains("匠")) ? "师"
                            : (!string.IsNullOrEmpty(title) && title.Contains("将") ? "将" : "仙"));
            InkGoldUI.DrawCinnabarSeal(new Rect(contentX, band.y + 22f * s, sealSz, sealSz), sealChar, 0.94f);

            float nameX = contentX + sealSz + 10f * s;
            InkGoldUI.DrawText(new Rect(nameX, band.y + 17f * s, 260f * s, 36f * s),
                speaker, InkGoldUI.BrushFont, F(31), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true);

            if (!string.IsNullOrEmpty(title))
            {
                float titleX = nameX + Mathf.Max(66f * s, speaker.Length * 29f * s + 10f * s);
                InkGoldUI.DrawText(new Rect(titleX, band.y + 22f * s, 340f * s, 28f * s),
                    "·  " + title, InkGoldUI.ScrollFont, F(16.5f), InkGoldUI.KunlunCyan, TextAnchor.MiddleLeft);
            }

            string fullBody = node.text ?? "";
            int maxVis = Mathf.Clamp(Mathf.FloorToInt(typeElapsed * CharsPerSecond), 0, fullBody.Length);
            string bodyText = maxVis < fullBody.Length ? fullBody.Substring(0, maxVis) : fullBody;
            InkGoldUI.DrawWrappedText(new Rect(contentX, band.y + 62f * s, contentW, bandH - 102f * s),
                bodyText, InkGoldUI.ScrollFont, F(20.5f), InkGoldUI.Ivory, TextAnchor.UpperLeft);

            if (choices.Count > 0)
            {
                float optW = Mathf.Clamp(sw * 0.33f, 310f * s, 470f * s);
                float optH = 42f * s;
                float optGap = 8f * s;
                float totalH = choices.Count * (optH + optGap) - optGap;
                float optX = sw - optW - sw * 0.06f;
                float optY = band.y - totalH - 22f * s;

                for (int i = 0; i < choices.Count; i++)
                {
                    Rect r = new Rect(optX, optY + i * (optH + optGap), optW, optH);
                    bool hov = r.Contains(Event.current.mousePosition);
                    if (hov) selectedChoice = i;
                    bool sel = i == selectedChoice;
                    InkGoldUI.DrawUisilanSlot(r, sel, hov, sel, sel ? InkGoldUI.GoldBright : InkGoldUI.KunlunCyanBorder);
                    InkGoldUI.DrawText(new Rect(r.x + 16f * s, r.y, r.width - 28f * s, r.height),
                        (sel ? "◆ " : "○ ") + (i + 1) + ". " + choices[i].label,
                        InkGoldUI.ScrollFont, F(16.5f), sel ? InkGoldUI.GoldBright : InkGoldUI.Ivory, TextAnchor.MiddleLeft, FontStyle.Normal, true);
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                    {
                        Sfx.Skill();
                        GUI.color = prevGuiCol;
                        mgr.SelectChoice(i);
                        return;
                    }
                }
            }
            GUI.color = prevGuiCol;
        }
    }
}
