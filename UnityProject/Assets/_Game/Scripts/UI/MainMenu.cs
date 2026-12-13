using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Cutscene;
using Zaomeng.Systems.Save;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Settings;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>保留原有可扩展角色展示配置类，确保场景序列化 100% 零报错兼容。</summary>
    [Serializable]
    public class TitleCharacterEntry
    {
        public string displayName = "孙悟空";
        public bool unlocked = true;
        public Texture2D customBackdrop;
        public VideoClip customLoopVideo;
    }

    /// <summary>
    /// 《忆西游》3A 活体主界面（UGUI + UI3A_InkWashDissolve / UI3A_GoldFoilFlow / UI3A_FrostedPaperPanel 商业级视觉版）：
    /// - 贴合 60fps 活体云崖背景，左半屏绝对留白，右侧净区呈现无边框极简篆书菜单；
    /// - 悬浮/聚焦瞬间触发水墨由中心向四周真实晕开 + 朱砂小印落章 + 鎏金流动底线 + 古琴/金石轻音；
    /// - 点击「踏入九门」/「再续前缘」伴随全屏水墨渐融无缝切入九重天；
    /// - 完整支持键鼠 / Xbox / PlayStation 三端热切导航，保留 StartGame / BeginTransitionAndStart 全部公共 API 与 Legacy 回退开关。
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public static float TitleMusicGain { get; private set; }
        public static MainMenu Instance { get; private set; }

        enum ScreenState { ColdOpen, LivingMenu, ConfirmReset, Transitioning, Closed }

        const string ColdOpenFile = "YiXiYou_ColdOpen_ToMainMenu_1080p.mp4";
        const string LivingLoopFile = "YiXiYou_LivingMainMenu_Loop_1080p.mp4";
        const string CleanLoopFile = "YiXiYou_LivingMainMenu_CleanLoop_1080p.mp4";
        const float PrePrepareSec = 48.0f;
        const float CrossfadeSec = 0.25f;
        const float HoldSkipSec = 0.65f;
        const float CoverDuration = 0.88f;
        const float BannerDuration = 2.55f;
        enum EntryPhase { Cover, StopMenu, Film, Restore, Warm, Reveal }
        EntryPhase phase;
        float revealClock, warmStarted;
        int stableFrames;
        bool inUnderworld;
        AudioSource entryWind;
        float RevealDuration => pendingFresh ? 1.65f : 1.05f;
        float TitleDelay => pendingFresh ? 1.25f : 0.72f;
        float InkAmount => phase == EntryPhase.Cover ? Mathf.Clamp01(transTime / CoverDuration)
            : phase == EntryPhase.Reveal ? 1f - Mathf.Clamp01(revealClock / RevealDuration) : 1f;
        public static bool IsResuming { get; private set; }
        public static float EntryPullback { get; private set; }

        const int MaxMenuSlots = 6;

        [Header("兼容旧场景序列化字段")]
        public string subtitleStorm = "记取本心 · 独步九天";
        public string subtitleFire = "记取本心 · 独步九天";
        public string chapterBannerTitle = "大闹天庭 · 九重天第一重";
        public string chapterBannerSub = "记取本心 · 独步九天";
        public bool fireMode = false;
        public Texture2D overrideBackdrop;
        public VideoClip overrideLoopVideo;
        public TitleCharacterEntry[] characters = new[]
        {
            new TitleCharacterEntry { displayName = "孙悟空", unlocked = true }
        };
        public Color gold = new Color(0.95f, 0.78f, 0.32f);
        public new Color light = new Color(0.96f, 0.93f, 0.86f);
        public Color dim = new Color(0.6f, 0.56f, 0.5f);

        ScreenState state = ScreenState.LivingMenu;
        TitleBackdropEffect fallbackBackdrop;

        // 双 VideoPlayer 零黑屏交接管线
        VideoPlayer vpColdOpen;
        VideoPlayer vpMenuLoop;
        AudioSource audioColdOpen;
        AudioSource audioMenuLoop;
        RenderTexture rtColdOpen;
        RenderTexture rtMenuLoop;
        bool hasColdOpenVideo;
        bool hasLoopVideo;
        bool usingCleanLoop;
        bool coldPrepared;
        bool loopPrepared;
        bool loopPrePrepareStarted;
        bool coldFinished;
        float crossfadeAlpha;
        float menuRevealAlpha;
        float holdSkipTimer;
        float coldElapsed;

        Texture2D titleOverlayTex;
        Vector2 smoothParallax;
        int selectedMenuIdx;
        int lastHoveredIdx = -1;
        int confirmResetFocus; // 0 = 确认重开, 1 = 暂且取消

        // 入关转场状态
        float transTime;
        int pendingSlot;
        bool pendingFresh;
        bool gameEnteredDuringTrans;
        bool lightningTriggered;

        // 入关后非阻塞章节名横幅
        float bannerTimer;

        // 首页全屏覆盖期间暂停主相机 3D 渲染
        Camera suspendedWorldCam;
        int savedCamCullingMask;
        CameraClearFlags savedCamClearFlags;

        // 3A UGUI 节点缓存
        Canvas menuCanvas;
        CanvasGroup menuGroup;
        RawImage coldOpenRaw;
        RawImage loopRaw;
        RawImage titleOverlayRaw;
        RectTransform rightMenuContainer;
        CanvasGroup rightMenuGroup;
        Text footerHintText;

        RectTransform skipHintRoot;
        Text skipHintText;
        Image skipBarFill;

        RectTransform confirmModalRoot;
        Material confirmCardMat;
        Image confirmBtn0Bg;
        Image confirmBtn1Bg;

        Image transitionInkOverlay;
        Material transitionInkMat;

        RectTransform chapterBannerRoot;
        CanvasGroup chapterBannerGroup;
        Material chapterInkMat;
        Text chapterTitleTxt;
        Text chapterSubTxt;

        sealed class MenuSlotView
        {
            public RectTransform root;
            public Image inkHoverBg;
            public Material inkHoverMat;
            public RectTransform sealRect;
            public Image sealImg;
            public Text sealGlyph;
            public Text label;
            public Image goldLine;
            public Material goldLineMat;
            public float hoverBlend;
        }

        readonly MenuSlotView[] menuSlots = new MenuSlotView[MaxMenuSlots];
        InputDeviceKind lastPromptDevice = (InputDeviceKind)(-1);
        bool lastHasSaveForUi;
        bool menuListBuiltOnce;

        public bool HasUguiBuilt => menuCanvas != null;

        // 缓存样式与文案数组（零每帧 GC）
        static GUIStyle menuBtnStyle;
        static readonly string[] ItemsFresh = { "踏 入 九 门", "影 集 典 藏", "系 统 设 置", "退 出 九 霄" };
        static readonly string[] SealsFresh = { "踏", "影", "调", "归" };
        static readonly string[] ItemsReturning = { "再 续 前 缘", "读 取 存 档", "新 的 旅 程", "影 集 典 藏", "系 统 设 置", "退 出 九 霄" };
        static readonly string[] SealsReturning = { "续", "读", "新", "影", "调", "归" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            IsOpen = false;
            TitleMusicGain = 0f;
            Instance = null;
            IsResuming = false;
            EntryPullback = 0f;
        }

        void SetWorldCameraSuspended(bool suspend)
        {
            if (suspend)
            {
                if (suspendedWorldCam != null) return;
                var cam = Camera.main;
                if (cam == null) return;
                suspendedWorldCam = cam;
                savedCamCullingMask = cam.cullingMask;
                savedCamClearFlags = cam.clearFlags;
                cam.cullingMask = 0;
                cam.clearFlags = CameraClearFlags.Nothing;
            }
            else
            {
                if (suspendedWorldCam == null) return;
                suspendedWorldCam.cullingMask = savedCamCullingMask;
                suspendedWorldCam.clearFlags = savedCamClearFlags;
                suspendedWorldCam = null;
            }
        }

        void Awake()
        {
            Instance = this;
            if (Application.isBatchMode)
            {
                state = ScreenState.Closed;
                IsOpen = false;
                return;
            }

            IsOpen = true;
            Time.timeScale = 0f;
            SkillLoadout.UIOpen = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Progress.EnsureLoaded();
            Inventory.EnsureLoaded();
            GameSettingsManager.EnsureLoaded();
            ScanSlots();
            InputPromptAdapter.EnsureExists();

            fallbackBackdrop = GetComponent<TitleBackdropEffect>();
            if (fallbackBackdrop == null) fallbackBackdrop = gameObject.AddComponent<TitleBackdropEffect>();
            titleOverlayTex = Resources.Load<Texture2D>("UI/MainMenu/Title_YiXiYou_MainMenu_1080p");

            InitDualVideoPipeline();
            EnsureUgui();
            SetWorldCameraSuspended(true);

            bool hasAutoSave = HasProgress;
            if (!hasAutoSave && hasColdOpenVideo)
                EnterColdOpen();
            else
                EnterLivingMenu(immediate: true);
        }

        void EnsureUgui()
        {
            if (menuCanvas != null) return;
            menuCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_MainMenuCanvas",
                Ui3ACanvasFactory.SortMainMenu, interactive: true, out menuGroup);

            // 1. 全屏活体视频双层 RawImage
            coldOpenRaw = Ui3ACanvasFactory.CreateRawImage(menuCanvas.transform, "ColdOpenVideo",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                rtColdOpen, Color.white);
            coldOpenRaw.gameObject.SetActive(false);

            loopRaw = Ui3ACanvasFactory.CreateRawImage(menuCanvas.transform, "LivingLoopVideo",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                rtMenuLoop, Color.white);
            loopRaw.gameObject.SetActive(false);

            titleOverlayRaw = Ui3ACanvasFactory.CreateRawImage(menuCanvas.transform, "GildedTitleOverlay",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                titleOverlayTex, Color.white);
            titleOverlayRaw.gameObject.SetActive(false);

            // 2. 右侧净区留白篆书主菜单容器（严格保留左半屏 0–55% 给活体云崖悟空）
            rightMenuContainer = Ui3ACanvasFactory.CreateRect(menuCanvas.transform, "RightCleanMenu",
                new Vector2(0.775f, 0.5f), new Vector2(0.775f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -150f), new Vector2(360f, 380f));
            rightMenuGroup = rightMenuContainer.gameObject.AddComponent<CanvasGroup>();

            for (int i = 0; i < MaxMenuSlots; i++)
            {
                int slotIdx = i;
                var slotRt = Ui3ACanvasFactory.CreateRect(rightMenuContainer, "MenuSlot_" + i,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -i * 68f), new Vector2(336f, 60f));

                var inkMat = Ui3ACanvasFactory.CreateInkWashMaterial(
                    new Color(0.020f, 0.032f, 0.040f, 0.84f),
                    new Color(0.92f, 0.74f, 0.36f, 0.82f), 0f);
                var inkBg = Ui3ACanvasFactory.CreateImage(slotRt, "InkHoverWash",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                    Color.white, Ui3ACanvasFactory.BrushEdgeSprite, inkMat, raycast: true);

                var sealRt = Ui3ACanvasFactory.CreateCinnabarSeal(slotRt, "HoverSeal",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(34f, 0f), 32f, "踏", out Image sealImg, out Text sealGlyph);

                var lbl = Ui3ACanvasFactory.CreateText(slotRt, "Label",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(12f, 2f), Vector2.zero,
                    "", InkGoldUI.KaiFont, 32, Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter, addShadow: true);

                var goldMat = Ui3ACanvasFactory.CreateGoldFoilMaterial(
                    Ui3ACanvasFactory.GoldBright, flowSpeed: 0.65f, flowIntensity: 1.0f, chargeLevel: 0.4f);
                var goldLine = Ui3ACanvasFactory.CreateImage(slotRt, "GoldFlowUnderline",
                    new Vector2(0.16f, 0f), new Vector2(0.84f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 4f), new Vector2(0f, 2.2f), Color.white, Ui3ACanvasFactory.BarTrimSprite, goldMat);

                var btn = inkBg.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => OnMenuSlotClick(slotIdx));

                var trig = inkBg.gameObject.AddComponent<EventTrigger>();
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ => OnMenuSlotHover(slotIdx));
                trig.triggers.Add(enter);

                menuSlots[i] = new MenuSlotView
                {
                    root = slotRt,
                    inkHoverBg = inkBg,
                    inkHoverMat = inkMat,
                    sealRect = sealRt,
                    sealImg = sealImg,
                    sealGlyph = sealGlyph,
                    label = lbl,
                    goldLine = goldLine,
                    goldLineMat = goldMat,
                    hoverBlend = 0f
                };
            }

            footerHintText = Ui3ACanvasFactory.CreateText(menuCanvas.transform, "FooterHint",
                new Vector2(0.775f, 0f), new Vector2(0.775f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(460f, 30f), "", InkGoldUI.SansFont, 15,
                new Color(0.80f, 0.78f, 0.72f, 0.68f), TextAnchor.MiddleCenter, addShadow: true);

            // 3. 冷开场跳过提示条
            skipHintRoot = Ui3ACanvasFactory.CreateRect(menuCanvas.transform, "ColdOpenSkipHint",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-42f, 34f), new Vector2(300f, 44f));
            skipHintText = Ui3ACanvasFactory.CreateText(skipHintRoot, "SkipLabel",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 6f), Vector2.zero,
                "长按 [Esc] / [Space] 跳过", InkGoldUI.SansFont, 17, Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleRight);
            var skipTrack = Ui3ACanvasFactory.CreateImage(skipHintRoot, "SkipTrack",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                Vector2.zero, new Vector2(200f, 3.5f), new Color(1f, 1f, 1f, 0.22f));
            skipBarFill = Ui3ACanvasFactory.CreateImage(skipTrack.transform, "SkipFill",
                Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero,
                Ui3ACanvasFactory.GoldBright);
            skipBarFill.type = Image.Type.Filled;
            skipBarFill.fillMethod = Image.FillMethod.Horizontal;
            skipBarFill.fillAmount = 0f;
            skipHintRoot.gameObject.SetActive(false);

            // 4. 「重头再来」宣纸二次确认弹窗
            confirmModalRoot = Ui3ACanvasFactory.CreateRect(menuCanvas.transform, "ConfirmResetModal",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Ui3ACanvasFactory.CreateImage(confirmModalRoot, "Dim",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.01f, 0.015f, 0.02f, 0.72f), raycast: true);

            var card = Ui3ACanvasFactory.CreateRect(confirmModalRoot, "Card",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(580f, 276f));
            confirmCardMat = Ui3ACanvasFactory.CreateFrostedPaperMaterial(
                new Color(0.024f, 0.034f, 0.042f, 0.96f), 0.06f, 0.08f, 0.014f,
                new Color(0.90f, 0.76f, 0.42f, 0.58f));
            Ui3ACanvasFactory.CreateImage(card, "PaperCard",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                Color.white, Ui3ACanvasFactory.WhiteSprite, confirmCardMat);
            Ui3ACanvasFactory.CreateCinnabarSeal(card, "ResetSeal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -30f), 34f, "重", out _, out _);
            Ui3ACanvasFactory.CreateText(card, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(0f, 46f), "重 头 再 来", InkGoldUI.BrushFont, 38,
                Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleCenter);
            overwriteBody = Ui3ACanvasFactory.CreateText(card, "Body",
                new Vector2(0.08f, 0.5f), new Vector2(0.92f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 6f), new Vector2(0f, 72f),
                "重开新周目将覆写当前自动进度（影集收录仍永久保留），是否确认从头踏入九重天？",
                InkGoldUI.ScrollFont, 20, Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter, wrap: true);

            confirmBtn0Bg = CreateModalButton(card, "BtnConfirm", new Vector2(-116f, 44f), "确认重开", () =>
            {
                PlayBellTick();
                BeginTransitionAndStart(overwriteSlot, true);
            });
            confirmBtn1Bg = CreateModalButton(card, "BtnCancel", new Vector2(116f, 44f), "暂且取消", () =>
            {
                PlayInkTick();
                state = ScreenState.LivingMenu;
            });
            confirmModalRoot.gameObject.SetActive(false);

            // 5. 全屏水墨渐融入关遮罩（UI3A_InkWashDissolve）
            transitionInkMat = Ui3ACanvasFactory.CreateInkWashMaterial(
                new Color(0.010f, 0.014f, 0.020f, 1f),
                new Color(0.86f, 0.70f, 0.36f, 0.85f), 0f);
            transitionInkOverlay = Ui3ACanvasFactory.CreateImage(menuCanvas.transform, "InkWashTransition",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                Color.white, Ui3ACanvasFactory.WhiteSprite, transitionInkMat);
            transitionInkOverlay.gameObject.SetActive(false);

            // 6. 入关后非阻塞章节名水墨横幅
            chapterBannerRoot = Ui3ACanvasFactory.CreateRect(menuCanvas.transform, "ChapterBanner",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 68f), new Vector2(1280f, 146f));
            chapterBannerGroup = chapterBannerRoot.gameObject.AddComponent<CanvasGroup>();
            chapterBannerGroup.alpha = 0f;
            chapterInkMat = Ui3ACanvasFactory.CreateInkWashMaterial(
                new Color(0.016f, 0.024f, 0.032f, 0.88f),
                new Color(0.88f, 0.72f, 0.38f, 0.76f), 0f);
            Ui3ACanvasFactory.CreateImage(chapterBannerRoot, "InkBack",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                Color.white, Ui3ACanvasFactory.BrushEdgeSprite, chapterInkMat);
            chapterTitleTxt = Ui3ACanvasFactory.CreateText(chapterBannerRoot, "ChapterTitle",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 20f), new Vector2(0f, 62f), chapterBannerTitle, InkGoldUI.BrushFont, 54,
                Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleCenter);
            chapterSubTxt = Ui3ACanvasFactory.CreateText(chapterBannerRoot, "ChapterSub",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -34f), new Vector2(0f, 34f), chapterBannerSub, InkGoldUI.ScrollFont, 21,
                Ui3ACanvasFactory.KunlunCyan, TextAnchor.MiddleCenter);
            chapterBannerRoot.gameObject.SetActive(false);
        }

        Image CreateModalButton(Transform parent, string name, Vector2 pos, string label, Action onClick)
        {
            var img = Ui3ACanvasFactory.CreateImage(parent, name,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                pos, new Vector2(204f, 48f), new Color(0.06f, 0.08f, 0.09f, 0.92f),
                Ui3ACanvasFactory.WhiteSprite, null, raycast: true);
            Ui3ACanvasFactory.CreateImage(img.transform, "Trim",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 2f),
                Ui3ACanvasFactory.GoldSoft, Ui3ACanvasFactory.BarTrimSprite);
            Ui3ACanvasFactory.CreateText(img.transform, "Txt",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                label, InkGoldUI.ScrollFont, 21, Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter);
            var btn = img.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => onClick?.Invoke());
            return img;
        }

        void OnMenuSlotHover(int idx)
        {
            if (state != ScreenState.LivingMenu || menuRevealAlpha < 0.55f) return;
            if (selectedMenuIdx != idx)
            {
                selectedMenuIdx = idx;
                lastHoveredIdx = idx;
                PlayInkTick();
            }
        }

        void OnMenuSlotClick(int idx)
        {
            if (state != ScreenState.LivingMenu || menuRevealAlpha < 0.55f) return;
            selectedMenuIdx = idx;
            ActivateMenuItem(idx);
        }

        void InitDualVideoPipeline()
        {
            string coldPath = StoryVideoPlayer.ResolveVideoPath(ColdOpenFile);
            string loopPath = StoryVideoPlayer.ResolveVideoPath(LivingLoopFile);
            string cleanPath = StoryVideoPlayer.ResolveVideoPath(CleanLoopFile);

            if (!string.IsNullOrEmpty(cleanPath) && titleOverlayTex != null)
            {
                loopPath = cleanPath;
                usingCleanLoop = true;
            }
            else
            {
                usingCleanLoop = false;
            }

            hasColdOpenVideo = !string.IsNullOrEmpty(coldPath);
            hasLoopVideo = !string.IsNullOrEmpty(loopPath);

            if (hasColdOpenVideo)
            {
                rtColdOpen = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32) { name = "MainMenu_ColdOpen_RT", filterMode = FilterMode.Bilinear };
                rtColdOpen.Create();
                audioColdOpen = gameObject.AddComponent<AudioSource>();
                audioColdOpen.playOnAwake = false;
                audioColdOpen.loop = false;
                audioColdOpen.spatialBlend = 0f;
                audioColdOpen.ignoreListenerPause = true;

                vpColdOpen = gameObject.AddComponent<VideoPlayer>();
                vpColdOpen.playOnAwake = false;
                vpColdOpen.isLooping = false;
                vpColdOpen.source = VideoSource.Url;
                vpColdOpen.url = new Uri(coldPath).AbsoluteUri;
                vpColdOpen.renderMode = VideoRenderMode.RenderTexture;
                vpColdOpen.targetTexture = rtColdOpen;
                vpColdOpen.audioOutputMode = VideoAudioOutputMode.AudioSource;
                vpColdOpen.SetTargetAudioSource(0, audioColdOpen);
                vpColdOpen.prepareCompleted += OnColdOpenPrepared;
                vpColdOpen.loopPointReached += OnColdOpenReachedEnd;
                vpColdOpen.errorReceived += (_, msg) => { Debug.LogWarning("[MainMenu] ColdOpen视频异常: " + msg); TransitionColdToLoop(); };
            }

            if (hasLoopVideo)
            {
                rtMenuLoop = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32) { name = "MainMenu_LivingLoop_RT", filterMode = FilterMode.Bilinear };
                rtMenuLoop.Create();
                audioMenuLoop = gameObject.AddComponent<AudioSource>();
                audioMenuLoop.playOnAwake = false;
                audioMenuLoop.loop = true;
                audioMenuLoop.spatialBlend = 0f;
                audioMenuLoop.ignoreListenerPause = true;

                vpMenuLoop = gameObject.AddComponent<VideoPlayer>();
                vpMenuLoop.playOnAwake = false;
                vpMenuLoop.isLooping = true;
                vpMenuLoop.source = VideoSource.Url;
                vpMenuLoop.url = new Uri(loopPath).AbsoluteUri;
                vpMenuLoop.renderMode = VideoRenderMode.RenderTexture;
                vpMenuLoop.targetTexture = rtMenuLoop;
                vpMenuLoop.audioOutputMode = VideoAudioOutputMode.AudioSource;
                vpMenuLoop.SetTargetAudioSource(0, audioMenuLoop);
                vpMenuLoop.prepareCompleted += OnMenuLoopPrepared;
                vpMenuLoop.errorReceived += (_, msg) => { Debug.LogWarning("[MainMenu] LivingLoop视频异常: " + msg); hasLoopVideo = false; };
            }
        }

        void EnterColdOpen()
        {
            state = ScreenState.ColdOpen;
            IsOpen = true;
            Time.timeScale = 0f;
            SetWorldCameraSuspended(true);
            coldPrepared = false;
            coldFinished = false;
            loopPrePrepareStarted = false;
            crossfadeAlpha = 0f;
            menuRevealAlpha = 0f;
            holdSkipTimer = 0f;
            coldElapsed = 0f;
            TitleMusicGain = 1f;

            if (vpMenuLoop != null && vpMenuLoop.isPlaying) vpMenuLoop.Stop();
            if (vpColdOpen != null)
            {
                vpColdOpen.time = 0d;
                vpColdOpen.Prepare();
            }
        }

        void EnterLivingMenu(bool immediate)
        {
            state = ScreenState.LivingMenu;
            IsOpen = true;
            Time.timeScale = 0f;
            SetWorldCameraSuspended(true);
            selectedMenuIdx = 0;
            lastHoveredIdx = -1;
            TitleMusicGain = 1f;
            crossfadeAlpha = immediate ? 1f : 0f;
            menuRevealAlpha = immediate ? 0.15f : 0f;

            if (hasLoopVideo && vpMenuLoop != null)
            {
                if (loopPrepared)
                {
                    if (!vpMenuLoop.isPlaying) vpMenuLoop.Play();
                }
                else
                {
                    vpMenuLoop.Prepare();
                }
            }
        }

        public void PreviewColdOpenFromSandbox()
        {
            if (!hasColdOpenVideo)
            {
                Toast.Show("未检测到冷开场影片，请先运行 Tools/sync_cinematics_to_streaming.ps1", 2.0f);
                return;
            }
            EnterColdOpen();
        }

        public void PreviewLivingMenuFromSandbox()
        {
            EnterLivingMenu(immediate: true);
        }

        void OnColdOpenPrepared(VideoPlayer source)
        {
            coldPrepared = true;
            if (state == ScreenState.ColdOpen) source.Play();
        }

        void OnMenuLoopPrepared(VideoPlayer source)
        {
            loopPrepared = true;
            if (state == ScreenState.LivingMenu || state == ScreenState.ConfirmReset || coldFinished)
                source.Play();
        }

        void OnColdOpenReachedEnd(VideoPlayer source)
        {
            TransitionColdToLoop();
        }

        void TransitionColdToLoop()
        {
            if (state != ScreenState.ColdOpen) return;
            coldFinished = true;
            state = ScreenState.LivingMenu;
            selectedMenuIdx = 0;
            menuRevealAlpha = 0f;

            if (hasLoopVideo && vpMenuLoop != null)
            {
                if (loopPrepared) vpMenuLoop.Play();
                else vpMenuLoop.Prepare();
            }
            else
            {
                crossfadeAlpha = 1f;
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            if (bannerTimer > 0f && state != ScreenState.Transitioning)
                bannerTimer = Mathf.Max(0f, bannerTimer - dt);

            if (state == ScreenState.Closed)
            {
                if (TitleMusicGain > 0f)
                {
                    TitleMusicGain = Mathf.MoveTowards(TitleMusicGain, 0f, dt / 0.55f);
                    ApplyMenuAudioVolumes();
                    if (TitleMusicGain <= 0.001f) StopAllMenuVideos();
                }
                UpdateUguiVisuals(dt, subModalOpen: false);
                return;
            }

            if (state != ScreenState.Transitioning || !gameEnteredDuringTrans)
                SetWorldCameraSuspended(true);

            bool subModalOpen = StoryVideoPlayer.IsPlaying || CinematicGalleryUI.IsOpen || SettingsUI.IsOpen;
            ApplyMenuAudioVolumes(subModalOpen ? 0f : 1f);

            if (state == ScreenState.Transitioning)
            {
                if (phase == EntryPhase.Cover && fallbackBackdrop != null) fallbackBackdrop.Tick(dt, fireMode, true, null);
                UpdateTransition(dt);
                UpdateUguiVisuals(dt, subModalOpen);
                return;
            }

            if (Time.timeScale != 0f) Time.timeScale = 0f;
            InkGoldUI.SyncCursorState();
            if (subModalOpen)
            {
                UpdateUguiVisuals(dt, subModalOpen: true);
                return;
            }

            Vector2 normMouse = new Vector2(
                Mathf.Clamp(Input.mousePosition.x / Mathf.Max(1f, Screen.width) - 0.5f, -0.5f, 0.5f),
                Mathf.Clamp(Input.mousePosition.y / Mathf.Max(1f, Screen.height) - 0.5f, -0.5f, 0.5f));
            smoothParallax = Vector2.Lerp(smoothParallax, normMouse, 1f - Mathf.Exp(-6f * dt));

            if (state == ScreenState.ColdOpen)
            {
                coldElapsed += dt;
                if (!loopPrePrepareStarted && hasLoopVideo && vpMenuLoop != null &&
                    ((vpColdOpen != null && vpColdOpen.time >= PrePrepareSec) || coldElapsed >= PrePrepareSec))
                {
                    loopPrePrepareStarted = true;
                    vpMenuLoop.Prepare();
                }

                if (InputPromptAdapter.GetSkipHeld())
                {
                    holdSkipTimer += dt;
                    if (holdSkipTimer >= HoldSkipSec)
                    {
                        if (!loopPrePrepareStarted && hasLoopVideo && vpMenuLoop != null)
                        {
                            loopPrePrepareStarted = true;
                            vpMenuLoop.Prepare();
                        }
                        PlayBellTick();
                        TransitionColdToLoop();
                        return;
                    }
                }
                else
                {
                    holdSkipTimer = Mathf.MoveTowards(holdSkipTimer, 0f, dt * 2.6f);
                }

                if (!coldPrepared && coldElapsed > 4.0f)
                    TransitionColdToLoop();

                UpdateUguiVisuals(dt, subModalOpen: false);
                return;
            }

            if (crossfadeAlpha < 1f)
            {
                if (!hasLoopVideo || loopPrepared)
                {
                    crossfadeAlpha = Mathf.MoveTowards(crossfadeAlpha, 1f, dt / CrossfadeSec);
                    if (crossfadeAlpha >= 0.99f && vpColdOpen != null && vpColdOpen.isPlaying)
                        vpColdOpen.Stop();
                }
            }
            menuRevealAlpha = Mathf.MoveTowards(menuRevealAlpha, 1f, dt / 0.80f);

            if (!hasLoopVideo && fallbackBackdrop != null)
                fallbackBackdrop.Tick(dt, fireMode, false, null);

            if (state == ScreenState.ConfirmReset)
            {
                int navH = InputPromptAdapter.GetMenuHorizontalStep();
                if (navH != 0)
                {
                    confirmResetFocus = 1 - confirmResetFocus;
                    PlayInkTick();
                }
                if (InputPromptAdapter.GetConfirmDown())
                {
                    if (confirmResetFocus == 0)
                    {
                        PlayBellTick();
                        BeginTransitionAndStart(overwriteSlot, true);
                    }
                    else
                    {
                        PlayInkTick();
                        state = ScreenState.LivingMenu;
                    }
                }
                else if (InputPromptAdapter.GetCancelDown())
                {
                    PlayInkTick();
                    state = ScreenState.LivingMenu;
                }
                UpdateUguiVisuals(dt, subModalOpen: false);
                return;
            }

            if (picking && InputPromptAdapter.GetCancelDown())
            {
                ExitPicker();
                UpdateUguiVisuals(dt, false);
                return;
            }

            // 键鼠 + Xbox/PS 手柄上下选焦与确认
            int count = GetMenuItems().Length;
            int navV = InputPromptAdapter.GetMenuVerticalStep();
            if (navV < 0)
            {
                selectedMenuIdx = (selectedMenuIdx + count - 1) % count;
                PlayInkTick();
            }
            else if (navV > 0)
            {
                selectedMenuIdx = (selectedMenuIdx + 1) % count;
                PlayInkTick();
            }
            else if (InputPromptAdapter.GetConfirmDown())
            {
                ActivateMenuItem(selectedMenuIdx);
            }

            UpdateUguiVisuals(dt, subModalOpen: false);
        }

        void UpdateUguiVisuals(float dt, bool subModalOpen)
        {
            if (menuCanvas == null) return;
            bool legacy = Ui3ACanvasFactory.UseLegacyOnGuiFallback;
            bool showBanner = (bannerTimer > 0f || (state == ScreenState.Transitioning && (phase == EntryPhase.Warm || phase == EntryPhase.Reveal))) && state != ScreenState.ColdOpen && state != ScreenState.LivingMenu && state != ScreenState.ConfirmReset;
            bool needCanvas = !legacy && (state != ScreenState.Closed || showBanner) && !StoryVideoPlayer.IsPlaying;

            if (menuCanvas.enabled != needCanvas)
                menuCanvas.enabled = needCanvas;
            if (!needCanvas) return;

            // 1. 入关章节横幅
            if (chapterBannerRoot != null)
            {
                chapterBannerRoot.gameObject.SetActive(showBanner);
                if (showBanner)
                {
                    float elapsed = phase == EntryPhase.Warm ? 0f : BannerDuration - bannerTimer;
                    float a = Mathf.SmoothStep(0f, 1f, elapsed / 0.64f) * Mathf.SmoothStep(0f, 1f, bannerTimer / 0.76f);
                    bool priming = phase == EntryPhase.Warm;
                    chapterBannerGroup.alpha = priming ? 0.001f : a;
                    float drift = Mathf.SmoothStep(0f, 1f, elapsed / BannerDuration);
                    chapterBannerRoot.anchoredPosition = new Vector2(0f, 162f + 24f * drift);
                    chapterBannerRoot.localScale = Vector3.one * Mathf.Lerp(0.966f, 1f, drift);
                    chapterSubTxt.color = new Color(Ui3ACanvasFactory.KunlunCyan.r, Ui3ACanvasFactory.KunlunCyan.g,
                        Ui3ACanvasFactory.KunlunCyan.b, priming ? 1f : Mathf.SmoothStep(0f, 1f, (elapsed - 0.16f) / 0.5f));
                    Ui3ACanvasFactory.SetInkProgress(chapterInkMat, priming ? 1f : a);
                    if (chapterTitleTxt != null) chapterTitleTxt.text = chapterBannerTitle;
                    if (chapterSubTxt != null) chapterSubTxt.text = chapterBannerSub;
                }
            }

            // 2. 活体视频背景（含轻微视差）
            bool showVideo = state != ScreenState.Closed && !gameEnteredDuringTrans;
            float overscan = state == ScreenState.Transitioning
                ? Mathf.Lerp(1.02f, 1.11f, Mathf.Clamp01(transTime / CoverDuration))
                : 1.02f;
            Vector2 parallaxPx = new Vector2(-smoothParallax.x * 16f, smoothParallax.y * 10f);

            bool showCold = showVideo && hasColdOpenVideo && coldPrepared && rtColdOpen != null && crossfadeAlpha < 0.999f;
            if (coldOpenRaw != null)
            {
                coldOpenRaw.gameObject.SetActive(showCold);
                if (showCold)
                {
                    coldOpenRaw.texture = rtColdOpen;
                    coldOpenRaw.rectTransform.localScale = new Vector3(overscan, overscan, 1f);
                    coldOpenRaw.rectTransform.anchoredPosition = parallaxPx;
                }
            }

            bool showLoop = showVideo && hasLoopVideo && loopPrepared && rtMenuLoop != null && crossfadeAlpha > 0.001f;
            if (loopRaw != null)
            {
                loopRaw.gameObject.SetActive(showLoop);
                if (showLoop)
                {
                    loopRaw.texture = rtMenuLoop;
                    loopRaw.color = new Color(1f, 1f, 1f, crossfadeAlpha);
                    loopRaw.rectTransform.localScale = new Vector3(overscan, overscan, 1f);
                    loopRaw.rectTransform.anchoredPosition = parallaxPx;
                }
            }

            bool showTitlePng = showVideo && !subModalOpen && (state == ScreenState.LivingMenu || state == ScreenState.ConfirmReset || state == ScreenState.Transitioning)
                             && (usingCleanLoop || !hasLoopVideo) && titleOverlayTex != null;
            if (titleOverlayRaw != null)
            {
                titleOverlayRaw.gameObject.SetActive(showTitlePng);
                if (showTitlePng)
                {
                    float tAlpha = state == ScreenState.Transitioning ? (1f - Mathf.Clamp01(transTime / 0.40f)) : menuRevealAlpha;
                    titleOverlayRaw.color = new Color(1f, 1f, 1f, tAlpha);
                    titleOverlayRaw.rectTransform.anchoredPosition = new Vector2(smoothParallax.x * 12f, -smoothParallax.y * 8f);
                }
            }

            // 3. 冷开场跳过提示
            bool showSkip = state == ScreenState.ColdOpen && coldElapsed >= 0.8f && !subModalOpen;
            if (skipHintRoot != null)
            {
                skipHintRoot.gameObject.SetActive(showSkip);
                if (showSkip)
                {
                    if (skipBarFill != null) skipBarFill.fillAmount = Mathf.Clamp01(holdSkipTimer / HoldSkipSec);
                    if (skipHintText != null && lastPromptDevice != InputPromptAdapter.ActiveDevice)
                    {
                        string cancelGlyph = InputPromptAdapter.GetGlyph(GamePromptAction.Cancel);
                        string okGlyph = InputPromptAdapter.GetGlyph(GamePromptAction.Confirm);
                        skipHintText.text = $"长按 {cancelGlyph} / {okGlyph} 跳过";
                    }
                }
            }

            // 4. 右侧极简篆书菜单项（悬浮水墨晕开 + 朱砂落章 + 鎏金流光底线）
            bool showMenu = !subModalOpen && (state == ScreenState.LivingMenu || state == ScreenState.ConfirmReset || state == ScreenState.Transitioning);
            if (rightMenuContainer != null)
            {
                rightMenuContainer.gameObject.SetActive(showMenu);
                if (showMenu)
                {
                    float ease = state == ScreenState.Transitioning
                        ? (1f - Mathf.Clamp01(transTime / 0.40f))
                        : (menuRevealAlpha * menuRevealAlpha * (3f - 2f * menuRevealAlpha));
                    rightMenuGroup.alpha = ease;
                    rightMenuGroup.blocksRaycasts = state == ScreenState.LivingMenu && ease > 0.5f;
                    rightMenuGroup.interactable = rightMenuGroup.blocksRaycasts;
                    rightMenuContainer.anchoredPosition = new Vector2(smoothParallax.x * 8f, -138f - smoothParallax.y * 5f);

                    bool hasSave = HasProgress;
                    string[] items = GetMenuItems();
                    string[] seals = picking ? SlotSeals : hasSave ? SealsReturning : SealsFresh;
                    selectedMenuIdx = Mathf.Clamp(selectedMenuIdx, 0, items.Length - 1);

                    if (!menuListBuiltOnce || lastHasSaveForUi != hasSave)
                    {
                        menuListBuiltOnce = true;
                        lastHasSaveForUi = hasSave;
                        float stepY = items.Length > 4 ? 62f : 72f;
                        for (int i = 0; i < MaxMenuSlots; i++)
                        {
                            var slot = menuSlots[i];
                            bool activeSlot = i < items.Length;
                            slot.root.gameObject.SetActive(activeSlot);
                            if (activeSlot)
                            {
                                slot.root.anchoredPosition = new Vector2(0f, -i * stepY);
                                slot.label.text = items[i];
                                slot.sealGlyph.text = seals[i];
                            }
                        }
                    }

                    for (int i = 0; i < items.Length; i++)
                    {
                        var slot = menuSlots[i];
                        bool isSel = i == selectedMenuIdx;
                        slot.hoverBlend = Mathf.MoveTowards(slot.hoverBlend, isSel ? 1f : 0f, dt * 6.5f);

                        Ui3ACanvasFactory.SetInkProgress(slot.inkHoverMat, slot.hoverBlend * 0.96f);
                        Ui3ACanvasFactory.SetGoldCharge(slot.goldLineMat, slot.hoverBlend);

                        if (slot.sealRect != null)
                        {
                            float stampScale = Mathf.Lerp(1.35f, 1.0f, slot.hoverBlend);
                            slot.sealRect.localScale = new Vector3(stampScale, stampScale, 1f);
                        }
                        if (slot.sealImg != null) slot.sealImg.color = new Color(1f, 1f, 1f, slot.hoverBlend);
                        if (slot.sealGlyph != null) slot.sealGlyph.color = new Color(0.95f, 0.92f, 0.86f, slot.hoverBlend);
                        if (slot.goldLine != null) slot.goldLine.color = new Color(1f, 1f, 1f, slot.hoverBlend);

                        slot.label.fontSize = picking ? (isSel ? 24 : 21) : Mathf.RoundToInt(Mathf.Lerp(28f, 36f, slot.hoverBlend));
                        slot.label.color = Color.Lerp(
                            new Color(0.84f, 0.83f, 0.79f, 0.76f),
                            new Color(0.98f, 0.88f, 0.58f, 1f),
                            slot.hoverBlend);
                    }
                }
            }

            if (footerHintText != null)
            {
                footerHintText.gameObject.SetActive(showMenu && state != ScreenState.Transitioning);
                if (lastPromptDevice != InputPromptAdapter.ActiveDevice || lastHintIndex != selectedMenuIdx)
                {
                    lastPromptDevice = InputPromptAdapter.ActiveDevice;
                    lastHintIndex = selectedMenuIdx;
                    string nav = InputPromptAdapter.GetGlyph(GamePromptAction.NavigateVertical);
                    string ok = InputPromptAdapter.GetGlyph(GamePromptAction.Confirm);
                    int hint = picking ? selectedMenuIdx : resumeSlot;
                    footerHintText.text = picking && hint == SaveSystem.SlotCount ? $"{ok} 返回主菜单"
                        : picking && !occupied[hint] ? (creating ? $"{ok} 在此开启新的旅程" : "空存档 · 请从新的旅程开始")
                        : hint >= 0 && (picking || selectedMenuIdx == 0) ? $"存档 {hint + 1}   ·   {details[hint]}"
                        : $"{nav} 择项  ·  {ok} 确认";
                }
            }

            // 5. 二次确认弹窗
            if (confirmModalRoot != null)
            {
                bool showConfirm = state == ScreenState.ConfirmReset && !subModalOpen;
                confirmModalRoot.gameObject.SetActive(showConfirm);
                if (showConfirm)
                {
                    if (confirmBtn0Bg != null)
                        confirmBtn0Bg.color = confirmResetFocus == 0 ? new Color(0.24f, 0.14f, 0.08f, 0.96f) : new Color(0.06f, 0.08f, 0.09f, 0.90f);
                    if (confirmBtn1Bg != null)
                        confirmBtn1Bg.color = confirmResetFocus == 1 ? new Color(0.14f, 0.18f, 0.20f, 0.96f) : new Color(0.06f, 0.08f, 0.09f, 0.90f);
                }
            }

            // 6. 水墨渐融入关过场
            if (transitionInkOverlay != null)
            {
                bool showTrans = state == ScreenState.Transitioning;
                transitionInkOverlay.gameObject.SetActive(showTrans);
                if (showTrans)
                {
                    if (transitionInkMat != null) Ui3ACanvasFactory.SetInkProgress(transitionInkMat, InkAmount);
                    else transitionInkOverlay.color = new Color(0.01f, 0.014f, 0.02f, InkAmount);
                }
            }
        }

        void ApplyMenuAudioVolumes(float activeMul = 1f)
        {
            float master = GameSettingsManager.MasterVolume;
            float bgm = GameSettingsManager.BgmVolume;
            float baseVol = Mathf.Clamp01(master * Mathf.Max(0.4f, bgm)) * TitleMusicGain * activeMul;

            if (audioColdOpen != null)
                audioColdOpen.volume = baseVol * (1f - crossfadeAlpha);
            if (audioMenuLoop != null)
                audioMenuLoop.volume = baseVol * crossfadeAlpha;
        }

        void StopAllMenuVideos()
        {
            if (vpColdOpen != null && vpColdOpen.isPlaying) vpColdOpen.Stop();
            if (vpMenuLoop != null && vpMenuLoop.isPlaying) vpMenuLoop.Stop();
        }

        void PlayInkTick()
        {
            var bell = NineHeavenAudioDirector.LoadVerifiedClip("NineHeavenAudio/SFX_RealmGate_Bell");
            if (bell != null) NineHeavenAudioDirector.EnsureExists().PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.18f, 1.48f);
            else Sfx.Unlock();
        }

        void PlayBellTick()
        {
            var bell = NineHeavenAudioDirector.LoadVerifiedClip("NineHeavenAudio/SFX_RealmGate_Bell");
            if (bell != null) NineHeavenAudioDirector.EnsureExists().PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.55f, 1.04f);
            else Sfx.Skill();
        }

        UnifiedSaveData pendingData;

        bool PrepareSlot(int slot, bool fresh)
        {
            if (slot < 0 || slot >= SaveSystem.SlotCount) return false;
            pendingData = fresh ? null : UnifiedSaveManager.ReadSlot(slot);
            if (fresh || pendingData != null) return true;
            Debug.LogWarning($"[Menu] 存档 {slot + 1} 无法读取，已取消进入。");
            ScanSlots();
            OpenPicker(false);
            return false;
        }

        int resumeSlot = -1, overwriteSlot, lastHintIndex = -1;
        bool picking, creating;
        Text overwriteBody;
        readonly bool[] occupied = new bool[SaveSystem.SlotCount];
        readonly string[] summaries = new string[SaveSystem.SlotCount];
        readonly string[] details = new string[SaveSystem.SlotCount];
        readonly string[] slotItems = new string[SaveSystem.SlotCount + 1];
        static readonly string[] SlotSeals = { "一", "二", "三", "返" };

        void ScanSlots()
        {
            resumeSlot = -1;
            int active = SaveSystem.GetActiveSlot();
            long latest = long.MinValue;
            for (int i = 0; i < occupied.Length; i++)
            {
                occupied[i] = SaveSystem.HasSlot(i);
                var d = occupied[i] ? UnifiedSaveStorage.ReadSlot(i, out _, out _, preview: true) : null;
                if (d == null)
                {
                    summaries[i] = null;
                    details[i] = "无法读取 · 请检查存档备份";
                    continue;
                }
                d.EnsureIntegrity();
                string area = d.location.realmId == "Underworld" ? "幽冥地府" : $"九重天 · 第{d.location.tierIndex + 1}重";
                summaries[i] = $"{area}  Lv.{d.growth.level}";
                int minutes = Mathf.Max(0, Mathf.FloorToInt(d.playTime / 60f));
                details[i] = $"{summaries[i]}  ·  {minutes / 60}:{minutes % 60:00}  ·  {d.savedAt}";
                if (i == active || (resumeSlot != active && d.savedUnixTime >= latest))
                {
                    resumeSlot = i;
                    latest = d.savedUnixTime;
                }
            }
        }

        bool HasProgress => Array.IndexOf(occupied, true) >= 0;

        void OpenPicker(bool fresh)
        {
            picking = true;
            creating = fresh;
            int empty = Array.IndexOf(occupied, false);
            selectedMenuIdx = fresh ? (empty >= 0 ? empty : occupied.Length) : Mathf.Max(0, resumeSlot);
            for (int i = 0; i < occupied.Length; i++)
                slotItems[i] = occupied[i] ? summaries[i] ?? "无法读取" : fresh ? "开启新旅程" : "空 存 档";
            slotItems[occupied.Length] = "返 回 主 菜 单";
            menuListBuiltOnce = false;
            lastHintIndex = -1;
        }

        void ExitPicker()
        {
            picking = false;
            selectedMenuIdx = !HasProgress ? 0 : creating ? 2 : 1;
            menuListBuiltOnce = false;
            lastHintIndex = -1;
            PlayInkTick();
        }

        string[] GetMenuItems() => picking ? slotItems : HasProgress ? ItemsReturning : ItemsFresh;

        void ActivateMenuItem(int idx)
        {
            if (state != ScreenState.LivingMenu || idx < 0 || idx >= GetMenuItems().Length) return;
            if (picking)
            {
                if (idx == occupied.Length) { ExitPicker(); return; }
                if (!creating && summaries[idx] == null) { PlayInkTick(); return; }
                if (creating && (occupied[idx] || SaveSystem.HasSlot(idx)))
                {
                    overwriteSlot = idx;
                    if (overwriteBody != null) overwriteBody.text = $"将覆盖存档 {idx + 1}（{summaries[idx] ?? "无法读取"}）。其他存档不受影响。确认重开？";
                    confirmResetFocus = 1;
                    state = ScreenState.ConfirmReset;
                    PlayInkTick();
                    return;
                }
                PlayBellTick();
                BeginTransitionAndStart(idx, creating);
                return;
            }
            switch (HasProgress ? idx : idx + 2)
            {
                case 0:
                    if (resumeSlot < 0) { OpenPicker(false); break; }
                    PlayBellTick(); BeginTransitionAndStart(resumeSlot, false); break;
                case 1: PlayInkTick(); OpenPicker(false); break;
                case 2: PlayInkTick(); OpenPicker(true); break;
                case 3: PlayInkTick(); CinematicGalleryUI.OpenGallery(0); break;
                case 4: PlayInkTick(); SettingsUI.OpenPanel(); break;
                case 5: QuitGame(); break;
            }
        }

        void PrepareWorldEntry()
        {
            IsResuming = !pendingFresh;
            ApplySaveDataOnly(pendingSlot, pendingFresh);
            var cam = Camera.main;
            if (cam && cam.TryGetComponent<ThirdPersonCamera>(out var follow))
            {
                if (follow.target) follow.yaw = follow.target.eulerAngles.y;
                follow.Snap();
            }
            if (inUnderworld)
            {
                var director = Realms.UnderworldOpeningEncounterDirector.Instance;
                var player = GameObject.Find("Player");
                string landmark = director && player ? director.EntryLandmark(player.transform.position) : "";
                chapterBannerTitle = string.IsNullOrEmpty(landmark) ? "幽冥地府" : "幽冥地府 · " + landmark;
                chapterBannerSub = pendingFresh ? "魂归幽府，梦断花果山" : "幽灯未尽，前路犹长";
            }
            else
            {
                var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
                NineHeavenZoneBannerHUD.EntryTitle(tier?.zoneId, UnifiedSaveManager.Current.location.tierIndex,
                    out chapterBannerTitle, out chapterBannerSub);
            }
            var clip = Resources.Load<AudioClip>(inUnderworld ? "Audio/Ambience/AMB_Underworld_ChainsWind" : "Audio/Traversal/TRV_Cloud_WindLoop");
            if (clip)
            {
                entryWind = gameObject.AddComponent<AudioSource>();
                entryWind.playOnAwake = false;
                entryWind.loop = true;
                entryWind.spatialBlend = 0f;
                entryWind.volume = 0f;
                entryWind.clip = clip;
                entryWind.Play();
            }
            EntryPullback = pendingFresh ? 2.8f : 0.85f;
            warmStarted = Time.realtimeSinceStartup;
            stableFrames = 0;
            phase = EntryPhase.Warm;
        }

        void UpdateTransition(float dt)
        {
            Time.timeScale = 0f;
            transTime += dt;
            TitleMusicGain = Mathf.Clamp01(1f - transTime / CoverDuration);
            ApplyMenuAudioVolumes();
            if (entryWind)
            {
                float fade = Mathf.SmoothStep(0f, 1f, (Time.realtimeSinceStartup - warmStarted) / 0.6f)
                    * Mathf.SmoothStep(0f, 1f, (TitleDelay + BannerDuration - revealClock) / 0.9f);
                entryWind.volume = 0.24f * GameSettingsManager.MasterVolume * GameSettingsManager.AmbientVolume * fade;
            }

            switch (phase)
            {
                case EntryPhase.Cover:
                    if (!lightningTriggered && transTime >= 0.22f)
                    {
                        lightningTriggered = true;
                        if (fallbackBackdrop != null) fallbackBackdrop.TriggerLightning();
                    }
                    if (transTime >= CoverDuration) phase = EntryPhase.StopMenu;
                    break;
                case EntryPhase.StopMenu:
                    StopAllMenuVideos();
                    gameEnteredDuringTrans = true;
                    inUnderworld = WorldMapRegistry.GetCurrentRealmId() == "Underworld";
                    phase = EntryPhase.Film;
                    if (pendingFresh && inUnderworld)
                        StoryVideoPlayer.Play("YiXiYou_Prologue01_DirectorCut_1080p.mp4", "序章 · 地府回溯", skipDelaySec: 0.8f);
                    break;
                case EntryPhase.Film:
                    if (StoryVideoPlayer.IsPlaying) break;
                    SetWorldCameraSuspended(false);
                    phase = EntryPhase.Restore;
                    break;
                case EntryPhase.Restore:
                    PrepareWorldEntry();
                    break;
                case EntryPhase.Warm:
                    float elapsed = Time.realtimeSinceStartup - warmStarted;
                    stableFrames = Time.unscaledDeltaTime <= 0.05f ? stableFrames + 1 : 0;
                    if (elapsed < 0.32f || (stableFrames < 6 && elapsed < 2.2f)) break;
                    phase = EntryPhase.Reveal;
                    Debug.Log($"[Entry] warm={elapsed:F2}s stable={stableFrames} title={chapterBannerTitle}");
                    break;
                case EntryPhase.Reveal:
                    revealClock += dt;
                    float left = TitleDelay + BannerDuration - revealClock;
                    EntryPullback = (pendingFresh ? 2.8f : 0.85f) * Mathf.SmoothStep(0f, 1f, left / (TitleDelay + BannerDuration));
                    bannerTimer = revealClock >= TitleDelay ? Mathf.Max(0f, left) : 0f;
                    if (left > 0f) break;
                    if (entryWind) Destroy(entryWind);
                    EntryPullback = 0f;
                    state = ScreenState.Closed;
                    IsOpen = false;
                    Time.timeScale = 1f;
                    InkGoldUI.NotifyModalClosed(0.15f);
                    break;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) { Instance = null; EntryPullback = 0f; }
            SetWorldCameraSuspended(false);
            IsOpen = false;
            TitleMusicGain = 0f;
            if (rtColdOpen != null) { rtColdOpen.Release(); Destroy(rtColdOpen); }
            if (rtMenuLoop != null) { rtMenuLoop.Release(); Destroy(rtMenuLoop); }
            Ui3ACanvasFactory.SafeDestroyMaterial(ref confirmCardMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref transitionInkMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref chapterInkMat);
            for (int i = 0; i < menuSlots.Length; i++)
            {
                if (menuSlots[i] != null)
                {
                    Ui3ACanvasFactory.SafeDestroyMaterial(ref menuSlots[i].inkHoverMat);
                    Ui3ACanvasFactory.SafeDestroyMaterial(ref menuSlots[i].goldLineMat);
                }
            }
        }

        void OnGUI()
        {
            // 若无视频文件，底图仍借助 fallbackBackdrop 绘制在 UGUI 下方
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                if (state != ScreenState.Closed && !gameEnteredDuringTrans && !StoryVideoPlayer.IsPlaying
                    && (!hasLoopVideo || !loopPrepared) && (!hasColdOpenVideo || !coldPrepared))
                {
                    if (fallbackBackdrop != null) fallbackBackdrop.DrawBackdrop(1f, fireMode, 1f);
                    else InkGoldUI.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.03f, 0.035f, 0.045f, 1f));
                }
                return;
            }

            // 应急旧 OnGUI 回退路径
            if (bannerTimer > 0f && state != ScreenState.ColdOpen && state != ScreenState.LivingMenu && state != ScreenState.ConfirmReset)
                DrawChapterBannerLegacy();

            if (state == ScreenState.Closed || StoryVideoPlayer.IsPlaying) return;

            GUI.depth = -40;
            float sw = Screen.width;
            float sh = Screen.height;
            float s = Mathf.Max(0.55f, sh / 1080f);

            if (!gameEnteredDuringTrans)
                DrawVideoBackdropLegacy(sw, sh);
            if (state == ScreenState.Transitioning)
                InkGoldUI.Fill(new Rect(0f, 0f, sw, sh), new Color(0.01f, 0.014f, 0.02f, InkAmount));

            if (CinematicGalleryUI.IsOpen || SettingsUI.IsOpen) return;

            if (state == ScreenState.ConfirmReset)
            {
                GUI.Box(new Rect(sw / 2 - 200, sh / 2 - 60, 400, 120), $"确认覆盖存档 {overwriteSlot + 1}？");
                if (GUI.Button(new Rect(sw / 2 - 170, sh / 2, 150, 40), "确认重开"))
                    BeginTransitionAndStart(overwriteSlot, true);
                if (GUI.Button(new Rect(sw / 2 + 20, sh / 2, 150, 40), "取消"))
                    state = ScreenState.LivingMenu;
                return;
            }
            if (state == ScreenState.LivingMenu)
            {
                float ease = menuRevealAlpha * menuRevealAlpha * (3f - 2f * menuRevealAlpha);
                DrawRightCleanZoneLegacy(sw, sh, s, ease);
            }
        }

        void DrawVideoBackdropLegacy(float sw, float sh)
        {
            if (hasLoopVideo && loopPrepared && rtMenuLoop != null)
                GUI.DrawTexture(new Rect(0f, 0f, sw, sh), rtMenuLoop, ScaleMode.ScaleAndCrop, false);
            else if (fallbackBackdrop != null)
                fallbackBackdrop.DrawBackdrop(1f, fireMode, 1f);
        }

        void DrawRightCleanZoneLegacy(float sw, float sh, float s, float alpha)
        {
            string[] items = GetMenuItems();
            float centerX = sw * 0.773f;
            float startY = sh * 0.51f;
            float btnW = (picking ? 350f : 240f) * s;
            float itemH = 54f * s;
            for (int i = 0; i < items.Length; i++)
            {
                Rect r = new Rect(centerX - btnW * 0.5f, startY + i * (itemH + 8f * s), btnW, itemH);
                bool active = i == selectedMenuIdx;
                DrawMenuLabel(r, picking && i < occupied.Length ? $"{i + 1}  {items[i]}" : items[i], InkGoldUI.KaiFont, Mathf.RoundToInt((active ? 30f : 23f) * s),
                    active ? InkGoldUI.GoldBright : new Color(0.84f, 0.83f, 0.79f, 0.76f * alpha), TextAnchor.MiddleCenter, active ? FontStyle.Bold : FontStyle.Normal);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) ActivateMenuItem(i);
            }
        }

        void DrawChapterBannerLegacy()
        {
            float elapsed = BannerDuration - bannerTimer;
            float a = Mathf.SmoothStep(0f, 1f, elapsed / 0.64f) * Mathf.SmoothStep(0f, 1f, bannerTimer / 0.76f);
            if (a <= 0.01f) return;
            float s = Mathf.Max(0.6f, Screen.height / 1080f);
            InkGoldUI.DrawText(new Rect(0f, Screen.height * 0.44f, Screen.width, 52f * s), chapterBannerTitle,
                InkGoldUI.BrushFont, Mathf.RoundToInt(44f * s), InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Normal, true, a);
        }

        static void DrawMenuLabel(Rect r, string text, Font font, int size, Color color, TextAnchor anchor, FontStyle style)
        {
            if (string.IsNullOrEmpty(text) || color.a <= 0.01f) return;
            if (menuBtnStyle == null)
            {
                menuBtnStyle = new GUIStyle(GUI.skin.label)
                {
                    wordWrap = false,
                    clipping = TextClipping.Overflow,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                };
            }
            menuBtnStyle.alignment = anchor;
            menuBtnStyle.font = font != null ? font : InkGoldUI.SansFont;
            menuBtnStyle.fontSize = Mathf.Max(10, size);
            menuBtnStyle.fontStyle = style;
            menuBtnStyle.normal.textColor = color;
            GUI.Label(r, text, menuBtnStyle);
        }

        /// <summary>带水墨淡入过场的开始游戏入口（保留外部传参签名兼容）。</summary>
        public void BeginTransitionAndStart(int slot, bool fresh)
        {
            if (Application.isBatchMode)
            {
                StartGame(slot, fresh);
                return;
            }

            if (!PrepareSlot(slot, fresh)) return;
            pendingSlot = slot;
            pendingFresh = fresh;
            transTime = revealClock = bannerTimer = 0f;
            phase = EntryPhase.Cover;
            gameEnteredDuringTrans = false;
            lightningTriggered = false;
            state = ScreenState.Transitioning;
            IsOpen = true;
            Debug.Log($"[Menu] 3A 活体主界面入关，槽 {pendingSlot + 1} fresh={fresh}");
        }

        /// <summary>直接进入游戏（兼容 MenuProbe 与批处理测试）。</summary>
        public void StartGame(int slot, bool fresh)
        {
            if (!PrepareSlot(slot, fresh)) return;
            StopAllMenuVideos();
            SetWorldCameraSuspended(false);
            ApplySaveDataOnly(slot, fresh);
            Close();
        }

        void ApplySaveDataOnly(int slot, bool fresh)
        {
            if (!fresh && pendingData == null) return;
            UnifiedSaveData unifiedData = fresh ? null : pendingData;
            pendingData = null;
            if (!fresh) SaveSystem.SetActiveSlot(slot);
            SaveData data = unifiedData != null ? unifiedData.ToLegacySaveData() : null;
            SaveSystem.SessionUnderworldFlags = data?.underworldFlags ?? 0;

            if (fresh)
            {
                UnifiedSaveManager.ResetCurrentForNewGame(slot);
                Alchemy.ResetPickups();
                Progress.ResetAll();
                SkillProgress.ResetAll();
                if (SkillLoadout.Instance != null) SkillLoadout.Instance.ResetForNewGame();
                UnderworldBreakableIce.RestoreFromSave(0);
                Progress.SetCheckpoint(0);
                Debug.Log("[Menu] 新周目启动，存档  " + (slot + 1));
            }
            else
            {
                if (unifiedData != null) UnifiedSaveManager.Apply(unifiedData);
                Debug.Log("[Menu] 再续前缘，读取存档  " + (slot + 1));
            }

            var ps = GameObject.Find("Player");
            if (ps != null)
            {
                var stats = ps.GetComponent<PlayerStats>();
                if (stats != null) stats.Refresh();
            }

            var underworld = FindObjectOfType<UnderworldPreview>();
            if (underworld && underworld.mainCampaign && (fresh || data == null))
                underworld.BeginCampaign(fresh, data);
            if (fresh) UnifiedSaveManager.Save(slot, ps != null ? ps.transform : null);
        }

        void Close()
        {
            StopAllMenuVideos();
            SetWorldCameraSuspended(false);
            state = ScreenState.Closed;
            IsOpen = false;
            Time.timeScale = 1f;
            InkGoldUI.NotifyModalClosed();
        }

        void QuitGame()
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
