using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.Audio;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Settings
{
    /// <summary>
    /// 《忆西游》系统设置、高刷帧率解放与 URP 14 FSR 1.0 画质热切面板（3A 水墨鎏金 UGUI 版）：
    /// - [O] 或暂停菜单呼出，[ESC] / 手柄 (B)/(○) 保存并关闭；
    /// - 左侧：URP 14 原生三档（电影原画 1.0× / 高刷均衡 FSR 0.85× / 极速竞技 FSR 0.75×）+ 帧率上限（60/90/120/144/无上限）+ VSync + 5 路实时 UGUI 滑块；
    /// - 右侧：随当前输入设备（键鼠 / Xbox / PlayStation）实时热切全键位手记；保留 UseLegacyOnGuiFallback 开关。
    /// </summary>
    public sealed class SettingsUI : MonoBehaviour
    {
        const string ModalId = "SettingsUI";

        public KeyCode toggleKey = KeyCode.O;

        public static SettingsUI Instance { get; private set; }
        public static bool IsOpen => (Instance != null && Instance.open) || NineHeavenUnifiedHubUI.IsOpen;

        bool open;
        float openAnim;
        float smoothedFps = 60f;
        float nextPerfTextAt;

        static readonly (GamePromptAction action, string kbFallback, string label)[] KeybindRows =
        {
            (GamePromptAction.NavigateHorizontal, "W A S D", "八向行进 / 筋斗云飞行方向"),
            (GamePromptAction.LightAttack, "左键", "如意棍连招 / 落云震地"),
            (GamePromptAction.HeavyRuyiCharge, "长按右键", "三棍势蓄势重击 / 切手变招（F1/F2/F3·N 切势）"),
            (GamePromptAction.LockOn, "中键 / Tab", "3A 锁敌追踪（CapsLock/侧键/右摇杆 切目标）"),
            (GamePromptAction.Dodge, "Shift / 左Ctrl", "缩地闪避（擦身识破） / 移动棍花弹矢"),
            (GamePromptAction.CloudSomersault, "C", "腾起 / 收起筋斗云"),
            (GamePromptAction.Talisman, "Y", "祭起西游法宝（宣花葫芦/紫金铃/珍珠伞）"),
            (GamePromptAction.InteractOrExecute, "G", "对话交互 / 对破防 Boss 发动破甲处决"),
            (GamePromptAction.Inventory, "B / V", "人物行囊 / 神通与法宝装配"),
            (GamePromptAction.Map, "M / K / L", "三界山河图 / 影神图成就 / 九重任务志"),
            (GamePromptAction.Settings, "F6 / O / ESC", "丹青留影拍照 / 系统设置 / 暂停菜单")
        };

        // 3A UGUI 节点缓存
        Canvas setCanvas;
        CanvasGroup setGroup;
        RectTransform cardRt;
        Material cardPaperMat;
        Text livePerfText;
        Text rightHeaderText;

        readonly Image[] qualityBtnBgs = new Image[4];
        readonly Text[] qualityBtnTxts = new Text[4];
        readonly Image[] fpsBtnBgs = new Image[5];
        readonly Text[] fpsBtnTxts = new Text[5];
        Image vsyncBtnBg;
        Text vsyncBtnTxt;

        Slider slMaster, slBgm, slSfx, slVoice, slSens;
        Text valMaster, valBgm, valSfx, valVoice, valSens;
        readonly Text[] keyPillTexts = new Text[11];
        InputDeviceKind lastKeybindDevice = (InputDeviceKind)(-1);
        bool suppressSliderCallbacks;

        public bool HasUguiBuilt => setCanvas != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static SettingsUI EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<SettingsUI>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<SettingsUI>();
            return Instance;
        }

        public static void OpenPanel()
        {
            EnsureExists()?.Open();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            GameSettingsManager.EnsureLoaded();
            InkGoldUI.RegisterModal(ModalId, () => open, () => open, Close, escPriority: 88);
            if (!Application.isBatchMode) EnsureUgui();
        }

        void Start()
        {
            GameSettingsManager.ApplyAll();
        }

        void OnDestroy()
        {
            Ui3ACanvasFactory.SafeDestroyMaterial(ref cardPaperMat);
            if (Instance == this) Instance = null;
            InkGoldUI.UnregisterModal(ModalId);
        }

        void EnsureUgui()
        {
            if (setCanvas != null) return;
            setCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_SettingsCanvas",
                Ui3ACanvasFactory.SortMainMenu + 20, interactive: true, out setGroup);
            setGroup.alpha = 0f;
            setCanvas.enabled = false;

            // 背景暗幕
            Ui3ACanvasFactory.CreateImage(setCanvas.transform, "BackdropDim",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.010f, 0.016f, 0.022f, 0.80f), raycast: true);

            // 主宣纸卡片
            cardRt = Ui3ACanvasFactory.CreateRect(setCanvas.transform, "SettingsCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1260f, 770f));
            cardPaperMat = Ui3ACanvasFactory.CreateFrostedPaperMaterial(
                new Color(0.020f, 0.030f, 0.038f, 0.96f), 0.04f, 0.05f, 0.010f,
                new Color(0.88f, 0.74f, 0.42f, 0.55f));
            Ui3ACanvasFactory.CreateImage(cardRt, "CardPaper",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                Color.white, Ui3ACanvasFactory.WhiteSprite, cardPaperMat);

            // 顶部抬头
            Ui3ACanvasFactory.CreateCinnabarSeal(cardRt, "HeaderSeal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -26f), 34f, "调", out _, out _);
            Ui3ACanvasFactory.CreateText(cardRt, "HeaderTitle",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(82f, -22f), new Vector2(420f, 44f), "系 统 与 高 刷 画 质", InkGoldUI.BrushFont, 38,
                Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleLeft);
            livePerfText = Ui3ACanvasFactory.CreateText(cardRt, "LivePerf",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-36f, -28f), new Vector2(560f, 32f), "", InkGoldUI.SansFont, 16,
                Ui3ACanvasFactory.KunlunCyan, TextAnchor.MiddleRight);
            Ui3ACanvasFactory.CreateImage(cardRt, "HeaderLine",
                new Vector2(0.03f, 1f), new Vector2(0.97f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -74f), new Vector2(0f, 1.5f), new Color(0.86f, 0.72f, 0.40f, 0.40f));

            // 左栏（高刷/FSR + 5 路滑块）
            float lx = 38f;
            float leftW = 590f;
            Ui3ACanvasFactory.CreateText(cardRt, "LblPerf",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(lx, -92f), new Vector2(leftW, 28f), "高 刷 帧 率 与 URP 14 FSR 超 分", InkGoldUI.ScrollFont, 20,
                Ui3ACanvasFactory.GoldSoft, TextAnchor.MiddleLeft);

            float qW = (leftW - 24f) / 4f;
            for (int q = 0; q < 4; q++)
            {
                int qIdx = q;
                var preset = (GraphicsQualityPreset)q;
                BuildToggleButton(cardRt, "QualBtn_" + q,
                    new Vector2(lx + q * (qW + 8f), -130f), new Vector2(qW, 42f),
                    GameSettingsManager.GetQualityPresetLabel(preset), 13,
                    out qualityBtnBgs[q], out qualityBtnTxts[q],
                    () => { GameSettingsManager.SetQualityPreset((GraphicsQualityPreset)qIdx); Sfx.UiClick(); SyncControlsFromSettings(); });
            }

            float vsW = 104f;
            float fpsW = (leftW - vsW - 14f - 4 * 6f) / 5f;
            for (int i = 0; i < 5; i++)
            {
                int cap = GameSettingsManager.SupportedFpsCaps[i];
                BuildToggleButton(cardRt, "FpsBtn_" + i,
                    new Vector2(lx + i * (fpsW + 6f), -182f), new Vector2(fpsW, 38f),
                    cap <= 0 ? "无上限" : cap.ToString(), 15,
                    out fpsBtnBgs[i], out fpsBtnTxts[i],
                    () => { GameSettingsManager.SetVSyncEnabled(false); GameSettingsManager.SetTargetFrameRateCap(cap); Sfx.Unlock(); SyncControlsFromSettings(); });
            }

            BuildToggleButton(cardRt, "VSyncBtn",
                new Vector2(lx + leftW - vsW, -182f), new Vector2(vsW, 38f), "VSync 关", 14,
                out vsyncBtnBg, out vsyncBtnTxt,
                () => { GameSettingsManager.SetVSyncEnabled(!GameSettingsManager.VSyncEnabled); Sfx.Unlock(); SyncControlsFromSettings(); });

            Ui3ACanvasFactory.CreateText(cardRt, "LblAudio",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(lx, -242f), new Vector2(leftW, 28f), "声 景 与 手 感", InkGoldUI.ScrollFont, 20,
                Ui3ACanvasFactory.GoldSoft, TextAnchor.MiddleLeft);

            slMaster = BuildSettingSlider(cardRt, "Master", lx, -280f, leftW, "总 音 量", 0f, 1f, out valMaster,
                v => { if (!suppressSliderCallbacks) { GameSettingsManager.SetMasterVolume(v); SyncSliderLabels(); } });
            slBgm = BuildSettingSlider(cardRt, "Bgm", lx, -342f, leftW, "背景音乐与九重环境", 0f, 1f, out valBgm,
                v => { if (!suppressSliderCallbacks) { GameSettingsManager.SetBgmVolume(v); SyncSliderLabels(); } });
            slSfx = BuildSettingSlider(cardRt, "Sfx", lx, -404f, leftW, "战斗打击与交互音效", 0f, 1f, out valSfx,
                v => { if (!suppressSliderCallbacks) { GameSettingsManager.SetSfxVolume(v); SyncSliderLabels(); } });
            slVoice = BuildSettingSlider(cardRt, "Voice", lx, -466f, leftW, "角色与剧情配音", 0f, 1f, out valVoice,
                v => { if (!suppressSliderCallbacks) { GameSettingsManager.SetVoiceVolume(v); SyncSliderLabels(); } });
            slSens = BuildSettingSlider(cardRt, "Sens", lx, -528f, leftW, "鼠标视角灵敏度", 0.4f, 2.2f, out valSens,
                v => { if (!suppressSliderCallbacks) { GameSettingsManager.SetMouseSensitivityScale(v); SyncSliderLabels(); } });

            // 左下功能按钮
            float bW = (leftW - 14f) * 0.5f;
            BuildToggleButton(cardRt, "BtnBell", new Vector2(lx, -622f), new Vector2(bW, 46f), "试听钟鸣音效", 17, out _, out _,
                () => NineHeavenAudioDirector.EnsureExists().PlayWorldInteractSfx("BronzeBellHit", 1.0f));
            BuildToggleButton(cardRt, "BtnReset", new Vector2(lx + bW + 14f, -622f), new Vector2(bW, 46f), "恢复默认设置", 17, out _, out _,
                () => { GameSettingsManager.ResetDefaults(); Sfx.Skill(); SyncControlsFromSettings(); Toast.Show("已恢复默认高刷画质与音画设置", 1.6f); });

            // 中间竖线
            Ui3ACanvasFactory.CreateImage(cardRt, "MidSplit",
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(lx + leftW + 26f, -34f), new Vector2(1.5f, -130f), new Color(0.84f, 0.70f, 0.40f, 0.24f));

            // 右栏：动态键位手记
            float rx = lx + leftW + 52f;
            float rightW = 1260f - rx - 38f;
            rightHeaderText = Ui3ACanvasFactory.CreateText(cardRt, "RightHeader",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(rx, -92f), new Vector2(rightW, 28f), "九 重 天 键 位", InkGoldUI.ScrollFont, 20,
                Ui3ACanvasFactory.GoldSoft, TextAnchor.MiddleLeft);

            for (int i = 0; i < KeybindRows.Length; i++)
            {
                float ry = -134f - i * 48f;
                var pill = Ui3ACanvasFactory.CreateImage(cardRt, "KeyPill_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(rx, ry), new Vector2(138f, 36f), new Color(0.05f, 0.07f, 0.08f, 0.90f));
                Ui3ACanvasFactory.CreateImage(pill.transform, "Trim",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 2f),
                    new Color(0.84f, 0.70f, 0.40f, 0.45f), Ui3ACanvasFactory.BarTrimSprite);
                keyPillTexts[i] = Ui3ACanvasFactory.CreateText(pill.transform, "Key",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                    KeybindRows[i].kbFallback, InkGoldUI.SansFont, 14, Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleCenter, addShadow: false);

                Ui3ACanvasFactory.CreateText(cardRt, "KeyDesc_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(rx + 154f, ry), new Vector2(rightW - 154f, 36f),
                    KeybindRows[i].label, InkGoldUI.SansFont, 16, Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleLeft, addShadow: false);
            }

            // 右下保存并关闭
            BuildToggleButton(cardRt, "BtnSaveClose", new Vector2(1260f - 38f - 196f, -692f), new Vector2(196f, 46f),
                "保存并关闭", 18, out Image closeBg, out Text closeTxt, Close);
            closeBg.color = new Color(0.22f, 0.14f, 0.07f, 0.96f);
            closeTxt.color = Ui3ACanvasFactory.GoldBright;
        }

        static void BuildToggleButton(Transform parent, string name, Vector2 topLeftPos, Vector2 size, string label, int fontSize,
            out Image bgImg, out Text txt, System.Action onClick)
        {
            bgImg = Ui3ACanvasFactory.CreateImage(parent, name,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                topLeftPos, size, new Color(0.05f, 0.07f, 0.09f, 0.92f), Ui3ACanvasFactory.WhiteSprite, null, raycast: true);
            Ui3ACanvasFactory.CreateImage(bgImg.transform, "Trim",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 2f),
                new Color(0.84f, 0.70f, 0.40f, 0.50f), Ui3ACanvasFactory.BarTrimSprite);
            txt = Ui3ACanvasFactory.CreateText(bgImg.transform, "Label",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                label, InkGoldUI.SansFont, fontSize, Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter, addShadow: false);
            var btn = bgImg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());
        }

        static Slider BuildSettingSlider(Transform parent, string name, float x, float y, float w, string label, float min, float max,
            out Text valueText, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var row = Ui3ACanvasFactory.CreateRect(parent, "Row_" + name,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(x, y), new Vector2(w, 54f));

            Ui3ACanvasFactory.CreateText(row, "Lbl",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                Vector2.zero, new Vector2(-90f, 24f), label, InkGoldUI.SansFont, 16,
                Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleLeft, addShadow: false);
            valueText = Ui3ACanvasFactory.CreateText(row, "Val",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(86f, 24f), "100%", InkGoldUI.SansFont, 16,
                Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleRight, addShadow: false);

            var slRt = Ui3ACanvasFactory.CreateRect(row, "Slider",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 4f), new Vector2(0f, 24f));
            var slider = slRt.gameObject.AddComponent<Slider>();
            slider.minValue = min;
            slider.maxValue = max;

            Ui3ACanvasFactory.CreateImage(slRt, "Track",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 8f), new Color(0.14f, 0.17f, 0.20f, 0.95f), raycast: true);

            var fillArea = Ui3ACanvasFactory.CreateRect(slRt, "FillArea",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 8f));
            var fillImg = Ui3ACanvasFactory.CreateImage(fillArea, "Fill",
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero,
                Ui3ACanvasFactory.GoldBright);
            slider.fillRect = fillImg.rectTransform;

            var handleArea = Ui3ACanvasFactory.CreateRect(slRt, "HandleArea",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-12f, 0f));
            var handleImg = Ui3ACanvasFactory.CreateImage(handleArea, "Handle",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(16f, 22f), Ui3ACanvasFactory.GoldBright, raycast: true);
            slider.targetGraphic = handleImg;
            slider.handleRect = handleImg.rectTransform;
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        void SyncControlsFromSettings()
        {
            if (setCanvas == null) return;
            suppressSliderCallbacks = true;
            if (slMaster != null) slMaster.value = GameSettingsManager.MasterVolume;
            if (slBgm != null) slBgm.value = GameSettingsManager.BgmVolume;
            if (slSfx != null) slSfx.value = GameSettingsManager.SfxVolume;
            if (slVoice != null) slVoice.value = GameSettingsManager.VoiceVolume;
            if (slSens != null) slSens.value = GameSettingsManager.MouseSensitivityScale;
            suppressSliderCallbacks = false;

            SyncSliderLabels();

            Color activeBg = new Color(0.24f, 0.16f, 0.08f, 0.96f);
            Color idleBg = new Color(0.05f, 0.07f, 0.09f, 0.90f);
            for (int q = 0; q < 4; q++)
            {
                bool active = GameSettingsManager.QualityPreset == (GraphicsQualityPreset)q;
                if (qualityBtnBgs[q] != null) qualityBtnBgs[q].color = active ? activeBg : idleBg;
                if (qualityBtnTxts[q] != null) qualityBtnTxts[q].color = active ? Ui3ACanvasFactory.GoldBright : Ui3ACanvasFactory.IvoryText;
            }
            for (int i = 0; i < 5; i++)
            {
                bool active = !GameSettingsManager.VSyncEnabled && GameSettingsManager.TargetFrameRateCap == GameSettingsManager.SupportedFpsCaps[i];
                if (fpsBtnBgs[i] != null) fpsBtnBgs[i].color = active ? activeBg : idleBg;
                if (fpsBtnTxts[i] != null) fpsBtnTxts[i].color = active ? Ui3ACanvasFactory.GoldBright : Ui3ACanvasFactory.IvoryText;
            }
            if (vsyncBtnBg != null) vsyncBtnBg.color = GameSettingsManager.VSyncEnabled ? activeBg : idleBg;
            if (vsyncBtnTxt != null)
            {
                vsyncBtnTxt.text = GameSettingsManager.VSyncEnabled ? "VSync 开" : "VSync 关";
                vsyncBtnTxt.color = GameSettingsManager.VSyncEnabled ? Ui3ACanvasFactory.GoldBright : new Color(0.64f, 0.62f, 0.56f, 1f);
            }
        }

        void SyncSliderLabels()
        {
            if (valMaster != null) valMaster.text = Mathf.RoundToInt(GameSettingsManager.MasterVolume * 100f) + "%";
            if (valBgm != null) valBgm.text = Mathf.RoundToInt(GameSettingsManager.BgmVolume * 100f) + "%";
            if (valSfx != null) valSfx.text = Mathf.RoundToInt(GameSettingsManager.SfxVolume * 100f) + "%";
            if (valVoice != null) valVoice.text = Mathf.RoundToInt(GameSettingsManager.VoiceVolume * 100f) + "%";
            if (valSens != null) valSens.text = GameSettingsManager.MouseSensitivityScale.ToString("0.00") + "×";
        }

        public void Open()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && !Application.isBatchMode)
            {
                NineHeavenUnifiedHubUI.EnsureExists().Open(UnifiedHubTab.Settings, MainMenu.IsOpen);
                return;
            }
            if (open) return;
            GameSettingsManager.EnsureLoaded();
            open = true;
            openAnim = 0f;
            Time.timeScale = 0f;
            InkGoldUI.SyncCursorState();
            if (!Application.isBatchMode)
            {
                EnsureUgui();
                SyncControlsFromSettings();
                lastKeybindDevice = (InputDeviceKind)(-1);
            }
            Sfx.Skill();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            if (setCanvas != null) setCanvas.enabled = false;
            GameSettingsManager.SaveNow();
            if (!MainMenu.IsOpen && !InkGoldUI.ShouldPauseWorld && !GameFlow.IsPausedModal)
                Time.timeScale = 1f;
            InkGoldUI.SyncCursorState();
        }

        void Update()
        {
            float udt = Time.unscaledDeltaTime;
            if (udt > 0.0001f)
                smoothedFps = Mathf.Lerp(smoothedFps, 1f / udt, 0.08f);

            if (open)
            {
                openAnim = Mathf.MoveTowards(openAnim, 1f, udt * 5.8f);
                InkGoldUI.SyncCursorState();
                UpdateUguiFrame();
                if (InputPromptAdapter.GetCancelDown())
                    Close();
                return;
            }

            if (setCanvas != null && setCanvas.enabled)
                setCanvas.enabled = false;

            if (!MainMenu.IsOpen && !InkGoldUI.IsAnyModalOpen && !GameFlow.IsPausedModal && Input.GetKeyDown(toggleKey))
                Open();
        }

        void UpdateUguiFrame()
        {
            if (setCanvas == null) return;
            bool showUgui = !Ui3ACanvasFactory.UseLegacyOnGuiFallback;
            if (setCanvas.enabled != showUgui) setCanvas.enabled = showUgui;
            if (!showUgui) return;

            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(openAnim), 3f);
            setGroup.alpha = Mathf.Lerp(0.08f, 1f, ease);
            if (cardRt != null)
                cardRt.anchoredPosition = new Vector2(0f, -(1f - ease) * 20f);

            if (Time.unscaledTime >= nextPerfTextAt)
            {
                nextPerfTextAt = Time.unscaledTime + 0.35f;
                if (livePerfText != null)
                {
                    livePerfText.text = $"实时 {Mathf.RoundToInt(smoothedFps)} FPS  ·  渲染比例 {Mathf.RoundToInt(GameSettingsManager.ActiveRenderScale * 100f)}%  ·  {InputPromptAdapter.GetGlyph(GamePromptAction.Cancel)} 保存并返回";
                }
            }

            if (lastKeybindDevice != InputPromptAdapter.ActiveDevice)
            {
                lastKeybindDevice = InputPromptAdapter.ActiveDevice;
                if (rightHeaderText != null)
                {
                    string devLabel = lastKeybindDevice == InputDeviceKind.PlayStationGamepad ? "PlayStation 手柄"
                                    : (lastKeybindDevice == InputDeviceKind.XboxGamepad ? "Xbox 手柄" : "键盘与鼠标");
                    rightHeaderText.text = $"九 重 天 键 位（当前：{devLabel}）";
                }
                for (int i = 0; i < KeybindRows.Length; i++)
                {
                    if (keyPillTexts[i] != null)
                        keyPillTexts[i].text = InputPromptAdapter.IsGamepadActive
                            ? InputPromptAdapter.GetGlyph(KeybindRows[i].action)
                            : KeybindRows[i].kbFallback;
                }
            }
        }

        void OnGUI()
        {
            if (!open || !Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            GUI.depth = -45;
            float s = InkGoldUI.FitScale;
            InkGoldUI.DrawInkScreen();
            Rect card = new Rect((Screen.width - 720f * s) * 0.5f, (Screen.height - 320f * s) * 0.5f, 720f * s, 320f * s);
            InkGoldUI.DrawKunlunCard(card, 0.94f, false, true);
            InkGoldUI.DrawText(card, "系统设置（Legacy 回退模式） · 按 ESC 关闭", InkGoldUI.ScrollFont, Mathf.RoundToInt(20f * s), InkGoldUI.GoldBright, TextAnchor.MiddleCenter);
        }
    }
}
