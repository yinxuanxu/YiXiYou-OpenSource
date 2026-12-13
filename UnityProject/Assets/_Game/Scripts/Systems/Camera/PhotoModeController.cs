using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.CameraRig
{
    /// <summary>
    /// 《忆西游》F6「丹青留影」V3.1 极简东方 3A 电影级拍照模式（100% 统一 UGUI · 全手柄支持 · 零修改主脑 Camera 与场景）：
    /// - [DefaultExecutionOrder(985)] 按 F6 一键定格时空、净空全部战斗 HUD，键鼠/双摇杆自由环绕/平移/升降/焦距(20–75°)/荷兰角构图；
    /// - 内置 4 套东方美学 URP 实时滤镜（原境写实 / 古刹水墨 / 残阳金霞 / 寒峰冷雾）+ 2.35:1 电影宽银幕黑边 + 宋画题跋朱砂印章水印；
    /// - 按 Space / Enter / 手柄 A 自动隐藏底栏（保留可选宋画印章与宽银幕）抓取无损全分辨率 PNG 至 _verify/screenshots/。
    /// </summary>
    [DefaultExecutionOrder(985)]
    public sealed class PhotoModeController : MonoBehaviour
    {
        const string ModalId = "PhotoModeController";

        public KeyCode toggleKey = KeyCode.F6;
        public static PhotoModeController Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.active;

        static readonly string[] FilterNames = { "原境写实", "古刹水墨", "残阳金霞", "寒峰冷雾" };

        bool active;
        bool hideToolbar;
        bool letterbox235 = true;
        bool showSealWatermark = true;
        bool capturingFrame;
        int filterIndex;

        Camera targetCam;
        Vector3 savedPos;
        Quaternion savedRot;
        float savedFov = 60f;
        float savedTimeScale = 1f;

        Vector3 pivotPos;
        float yaw;
        float pitch;
        float distance = 4.5f;
        float roll;
        float fov = 45f;

        Volume filterVolume;
        VolumeProfile filterProfile;
        ColorAdjustments colorAdj;
        Vignette vignette;

        // V3.1 丹青留影统一 UGUI 节点缓存（零每帧 GC）
        Canvas photoCanvas;
        CanvasGroup photoGroup;
        RectTransform topBarRt;
        RectTransform botBarRt;
        GameObject watermarkGo;
        GameObject toolbarRootGo;
        Text statusTitleText;
        Text hintsLineText;
        Image[] filterBtnBgs;
        Text[] filterBtnTxts;
        Text letterboxBtnTxt;
        Text watermarkBtnTxt;
        int lastUiFov = -1;
        int lastUiRoll = -999;
        int lastUiFilter = -1;
        bool lastUiLetterbox;
        bool lastUiWatermark;
        bool lastUiPad;
        int lastScreenW = -1;
        int lastScreenH = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static PhotoModeController EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<PhotoModeController>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<PhotoModeController>();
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
            SetupFilterVolume();
            InkGoldUI.RegisterModal(ModalId, () => active, () => active, Close, escPriority: 98);
            if (!Application.isBatchMode) EnsureUguiBuilt();
        }

        void OnDisable()
        {
            if (active) Close();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            InkGoldUI.UnregisterModal(ModalId);
            HudImmersionCoordinator.IsPhotoModeActive = false;
            if (filterProfile != null) Destroy(filterProfile);
            if (photoCanvas != null) Destroy(photoCanvas.gameObject);
        }

        void EnsureUguiBuilt()
        {
            if (photoCanvas != null) return;
            photoCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_PhotoModeCanvas",
                Ui3ACanvasFactory.SortMainMenu + 22, interactive: true, out photoGroup);
            photoCanvas.enabled = false;

            // 1. 电影 2.35:1 宽银幕上下黑边
            var topBar = Ui3ACanvasFactory.CreateImage(photoCanvas.transform, "LetterboxTop",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 110f), Color.black, raycast: false);
            topBarRt = topBar.rectTransform;

            var botBar = Ui3ACanvasFactory.CreateImage(photoCanvas.transform, "LetterboxBottom",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 110f), Color.black, raycast: false);
            botBarRt = botBar.rectTransform;

            // 2. 宋画题跋与朱砂印章落款（[M] 切换，拍照留影自动保留）
            var wmRt = Ui3ACanvasFactory.CreateRect(photoCanvas.transform, "SongSealWatermark",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-58f, -138f), new Vector2(190f, 76f));
            watermarkGo = wmRt.gameObject;

            Ui3ACanvasFactory.CreateV3TinySeal(wmRt, "WatermarkSeal",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                Vector2.zero, 30f, "圣", out _);
            Ui3ACanvasFactory.CreateText(wmRt, "WatermarkTitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-42f, -6f), new Vector2(-42f, 34f), "忆  西  游",
                Ui3ACanvasFactory.SerifBoldFont, 24, new Color(0.96f, 0.94f, 0.89f, 0.90f),
                TextAnchor.MiddleRight, addShadow: true);
            Ui3ACanvasFactory.CreateText(wmRt, "WatermarkSub",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-42f, 12f), new Vector2(-42f, 20f), "丹 青 留 影  ·  九 重 墨 卷",
                Ui3ACanvasFactory.SansMediumFont, 11, new Color(0.86f, 0.76f, 0.52f, 0.84f),
                TextAnchor.MiddleRight, addShadow: true);

            // 3. 底部 V3.1 极简东方控制栏（截图与 [H] 藏栏时自动隐藏）
            var dock = Ui3ACanvasFactory.CreateImage(photoCanvas.transform, "PhotoToolbarDock",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(1420f, 92f),
                new Color(0.028f, 0.032f, 0.040f, 0.88f), raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(dock.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateImage(dock.transform, "TopCinnabar",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);
            toolbarRootGo = dock.gameObject;

            Ui3ACanvasFactory.CreateV3TinySeal(dock.transform, "PhotoSeal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(22f, -28f), 26f, "影", out _);

            statusTitleText = Ui3ACanvasFactory.CreateText(dock.transform, "StatusTitle",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(58f, -28f), new Vector2(410f, 30f), "丹青留影 · FOV 45° · 滤镜【原境写实】",
                Ui3ACanvasFactory.SerifBoldFont, 17, Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleLeft, addShadow: false);

            // 4 套东方滤镜快捷按钮
            filterBtnBgs = new Image[FilterNames.Length];
            filterBtnTxts = new Text[FilterNames.Length];
            for (int i = 0; i < FilterNames.Length; i++)
            {
                int cap = i;
                float bx = 490f + i * 116f;
                var bg = Ui3ACanvasFactory.CreateImage(dock.transform, "FilterBtn_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(bx, -28f), new Vector2(108f, 30f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
                Ui3ACanvasFactory.CreateBorderFrame(bg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
                var txt = Ui3ACanvasFactory.CreateText(bg.transform, "Txt",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, $"{i + 1} {FilterNames[i]}",
                    Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
                var btn = bg.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SelectFilter(cap));
                filterBtnBgs[i] = bg;
                filterBtnTxts[i] = txt;
            }

            // 右侧快捷开关按钮：宽银幕 / 朱砂落款 / 拍立得留影
            letterboxBtnTxt = BuildDockActionButton(dock.transform, "BtnLetterbox", new Vector2(-328f, -28f), new Vector2(104f, 30f),
                "宽幕:开 [L]", false, () => { letterbox235 = !letterbox235; Sfx.UiClick(); RefreshPhotoUgui(force: true); });
            watermarkBtnTxt = BuildDockActionButton(dock.transform, "BtnWatermark", new Vector2(-214f, -28f), new Vector2(104f, 30f),
                "印章:开 [M]", false, () => { showSealWatermark = !showSealWatermark; Sfx.UiClick(); RefreshPhotoUgui(force: true); });
            BuildDockActionButton(dock.transform, "BtnCapture", new Vector2(-22f, -28f), new Vector2(180f, 30f),
                "丹 青 留 影  [Space]", true, () => { if (!capturingFrame) StartCoroutine(CaptureCleanPhotoRoutine()); });

            Ui3ACanvasFactory.CreateHairline(dock.transform, "MidRule",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -54f), new Vector2(-40f, 1f), Ui3ACanvasFactory.HairlineFaint);

            hintsLineText = Ui3ACanvasFactory.CreateText(dock.transform, "HintsLine",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 10f), new Vector2(-40f, 22f), "",
                Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
        }

        static Text BuildDockActionButton(Transform parent, string name, Vector2 pos, Vector2 size, string label, bool primary, UnityEngine.Events.UnityAction onClick)
        {
            var bg = Ui3ACanvasFactory.CreateImage(parent, name,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                pos, size, primary ? Ui3ACanvasFactory.SelectedFrost : Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(bg.transform, primary ? Ui3ACanvasFactory.HairlineBright : Ui3ACanvasFactory.HairlineSoft, 1f);
            var txt = Ui3ACanvasFactory.CreateText(bg.transform, "Txt",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, label,
                Ui3ACanvasFactory.SansMediumFont, 12, primary ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.SoftWhite,
                TextAnchor.MiddleCenter, addShadow: false);
            var btn = bg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(onClick);
            return txt;
        }

        void SelectFilter(int index)
        {
            filterIndex = (index + FilterNames.Length) % FilterNames.Length;
            ApplyFilterPreset();
            Sfx.UiTabTurn();
            RefreshPhotoUgui(force: true);
        }

        void SetupFilterVolume()
        {
            var go = new GameObject("PhotoMode_URPFilterVolume");
            go.transform.SetParent(transform, false);
            filterVolume = go.AddComponent<Volume>();
            filterVolume.isGlobal = true;
            filterVolume.priority = 135f;
            filterVolume.weight = 0f;

            filterProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            colorAdj = filterProfile.Add<ColorAdjustments>(true);
            colorAdj.contrast.overrideState = true;
            colorAdj.saturation.overrideState = true;
            colorAdj.colorFilter.overrideState = true;
            colorAdj.postExposure.overrideState = true;

            vignette = filterProfile.Add<Vignette>(true);
            vignette.intensity.overrideState = true;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.52f;

            filterVolume.profile = filterProfile;
        }

        public void Open()
        {
            if (active) return;
            targetCam = Camera.main;
            if (targetCam == null) return;

            savedPos = targetCam.transform.position;
            savedRot = targetCam.transform.rotation;
            savedFov = targetCam.fieldOfView;
            savedTimeScale = Time.timeScale > 0.01f ? Time.timeScale : 1f;

            var tc = FindObjectOfType<TravelController>();
            pivotPos = tc != null ? tc.transform.position + Vector3.up * 1.35f : (savedPos + targetCam.transform.forward * 4.5f);
            Vector3 offset = savedPos - pivotPos;
            distance = Mathf.Clamp(offset.magnitude, 1.4f, 14f);
            Vector3 euler = savedRot.eulerAngles;
            yaw = euler.y;
            pitch = euler.x > 180f ? euler.x - 360f : euler.x;
            roll = 0f;
            fov = Mathf.Clamp(savedFov, 24f, 65f);

            active = true;
            hideToolbar = false;
            Time.timeScale = 0f;
            HudImmersionCoordinator.IsPhotoModeActive = true;
            ApplyFilterPreset();
            if (!Application.isBatchMode && !Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                EnsureUguiBuilt();
                photoCanvas.enabled = true;
                RefreshPhotoUgui(force: true);
            }
            InkGoldUI.SyncCursorState();
            Sfx.UiShrineIncenseBell();
        }

        public void Close()
        {
            if (!active) return;
            active = false;
            HudImmersionCoordinator.IsPhotoModeActive = false;
            if (photoCanvas != null) photoCanvas.enabled = false;
            if (filterVolume != null) filterVolume.weight = 0f;
            if (targetCam != null)
            {
                targetCam.transform.position = savedPos;
                targetCam.transform.rotation = savedRot;
                targetCam.fieldOfView = savedFov;
            }
            if (!MainMenu.IsOpen && !InkGoldUI.ShouldPauseWorld && !GameFlow.IsPausedModal)
                Time.timeScale = savedTimeScale;
            InkGoldUI.NotifyModalClosed(0.15f);
        }

        void ApplyFilterPreset()
        {
            if (filterVolume == null || colorAdj == null || vignette == null) return;
            switch (filterIndex)
            {
                case 0: // 原境写实
                    filterVolume.weight = 0f;
                    break;
                case 1: // 古刹水墨
                    filterVolume.weight = 1f;
                    colorAdj.saturation.value = -82f;
                    colorAdj.contrast.value = 34f;
                    colorAdj.colorFilter.value = new Color(0.95f, 0.94f, 0.90f, 1f);
                    colorAdj.postExposure.value = 0.05f;
                    vignette.intensity.value = 0.36f;
                    break;
                case 2: // 残阳金霞
                    filterVolume.weight = 1f;
                    colorAdj.saturation.value = 8f;
                    colorAdj.contrast.value = 16f;
                    colorAdj.colorFilter.value = new Color(1.0f, 0.87f, 0.68f, 1f);
                    colorAdj.postExposure.value = 0.08f;
                    vignette.intensity.value = 0.28f;
                    break;
                case 3: // 寒峰冷雾
                    filterVolume.weight = 1f;
                    colorAdj.saturation.value = -24f;
                    colorAdj.contrast.value = 18f;
                    colorAdj.colorFilter.value = new Color(0.82f, 0.91f, 1.0f, 1f);
                    colorAdj.postExposure.value = -0.04f;
                    vignette.intensity.value = 0.30f;
                    break;
            }
        }

        void Update()
        {
            if (!active)
            {
                if (!MainMenu.IsOpen && !InkGoldUI.IsAnyModalOpen && !GameFlow.IsPausedModal && Input.GetKeyDown(toggleKey))
                    Open();
                return;
            }

            if (capturingFrame) return;

            if (Input.GetKeyDown(toggleKey) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                Close();
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            InkGoldUI.SyncCursorState();

            // 右键或左键拖拽环绕构图 + 手柄右摇杆环绕俯仰
            if (Input.GetMouseButton(0) || Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * 3.4f;
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2.8f, -55f, 68f);
            }
            if (InputPromptAdapter.TryGetRightStickLook(out float rx, out float ry))
            {
                yaw += rx * 115f * dt;
                pitch = Mathf.Clamp(pitch + ry * 85f * dt, -55f, 68f);
            }

            // 滚轮调节电影焦距 FOV（20–75°）
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Abs(wheel) > 0.01f)
                fov = Mathf.Clamp(fov - wheel * 2.6f, 20f, 75f);

            // WASD / 左摇杆平移焦点，Q/E 或 LT/RT 升降，Z/C 荷兰角微倾
            Quaternion yawRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 fwd = yawRot * Vector3.forward;
            Vector3 right = yawRot * Vector3.right;
            float moveSpd = (Input.GetKey(KeyCode.LeftShift) ? 9.5f : 4.2f) * dt;
            float padH = Input.GetAxisRaw("Horizontal");
            float padV = Input.GetAxisRaw("Vertical");
            if (Mathf.Abs(padH) < 0.18f) padH = 0f;
            if (Mathf.Abs(padV) < 0.18f) padV = 0f;
            if (Input.GetKey(KeyCode.W)) padV = 1f;
            if (Input.GetKey(KeyCode.S)) padV = -1f;
            if (Input.GetKey(KeyCode.D)) padH = 1f;
            if (Input.GetKey(KeyCode.A)) padH = -1f;

            pivotPos += (fwd * padV + right * padH) * moveSpd;
            if (Input.GetKey(KeyCode.E) || InputPromptAdapter.GetGamepadHeavyHeld()) pivotPos += Vector3.up * moveSpd;
            if (Input.GetKey(KeyCode.Q) || InputPromptAdapter.IsLeftTriggerHeld()) pivotPos -= Vector3.up * moveSpd;
            if (Input.GetKey(KeyCode.Z)) roll = Mathf.Clamp(roll - 28f * dt, -22f, 22f);
            if (Input.GetKey(KeyCode.C)) roll = Mathf.Clamp(roll + 28f * dt, -22f, 22f);

            if (Input.GetKeyDown(KeyCode.L) || Input.GetKeyDown(KeyCode.JoystickButton3)) { letterbox235 = !letterbox235; Sfx.UiClick(); }
            if (Input.GetKeyDown(KeyCode.M)) { showSealWatermark = !showSealWatermark; Sfx.UiClick(); }
            if (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.JoystickButton2)) { hideToolbar = !hideToolbar; }
            if (Input.GetKeyDown(KeyCode.R))
            {
                roll = 0f;
                fov = savedFov;
                Sfx.UiClick();
            }
            if (Input.GetKeyDown(KeyCode.JoystickButton4)) SelectFilter(filterIndex - 1);
            if (Input.GetKeyDown(KeyCode.JoystickButton5)) SelectFilter(filterIndex + 1);

            for (int i = 0; i < FilterNames.Length; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                    SelectFilter(i);
            }

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.F12) || Input.GetKeyDown(KeyCode.JoystickButton0))
                StartCoroutine(CaptureCleanPhotoRoutine());

            RefreshPhotoUgui(force: false);
        }

        void RefreshPhotoUgui(bool force)
        {
            if (photoCanvas == null || Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;

            bool showToolbar = !capturingFrame && !hideToolbar;
            if (toolbarRootGo != null && toolbarRootGo.activeSelf != showToolbar)
                toolbarRootGo.SetActive(showToolbar);
            if (watermarkGo != null && watermarkGo.activeSelf != showSealWatermark)
                watermarkGo.SetActive(showSealWatermark);

            if (force || Screen.width != lastScreenW || Screen.height != lastScreenH || letterbox235 != lastUiLetterbox)
            {
                lastScreenW = Screen.width;
                lastScreenH = Screen.height;
                float barH = 0f;
                if (letterbox235 && Screen.width > 0 && Screen.height > 0)
                {
                    float frac = Mathf.Max(0f, (1f - (Screen.width / 2.35f) / Screen.height) * 0.5f);
                    barH = frac * 1080f;
                }
                if (topBarRt != null)
                {
                    topBarRt.gameObject.SetActive(barH > 4f);
                    topBarRt.sizeDelta = new Vector2(0f, barH);
                }
                if (botBarRt != null)
                {
                    botBarRt.gameObject.SetActive(barH > 4f);
                    botBarRt.sizeDelta = new Vector2(0f, barH);
                }
            }

            int fovInt = Mathf.RoundToInt(fov);
            int rollInt = Mathf.RoundToInt(roll);
            bool padNow = InputPromptAdapter.IsGamepadActive;
            if (!force && fovInt == lastUiFov && rollInt == lastUiRoll && filterIndex == lastUiFilter
                && letterbox235 == lastUiLetterbox && showSealWatermark == lastUiWatermark && padNow == lastUiPad)
                return;

            lastUiFov = fovInt;
            lastUiRoll = rollInt;
            lastUiFilter = filterIndex;
            lastUiLetterbox = letterbox235;
            lastUiWatermark = showSealWatermark;
            lastUiPad = padNow;

            if (statusTitleText != null)
                statusTitleText.text = $"丹青留影  ·  FOV {fovInt}°  ·  倾角 {rollInt}°  ·  【{FilterNames[filterIndex]}】";

            if (filterBtnBgs != null)
            {
                for (int i = 0; i < filterBtnBgs.Length; i++)
                {
                    bool sel = i == filterIndex;
                    filterBtnBgs[i].color = sel ? Ui3ACanvasFactory.SelectedFrost : Ui3ACanvasFactory.ObsidianSlot;
                    filterBtnTxts[i].color = sel ? Ui3ACanvasFactory.GoldBright : Ui3ACanvasFactory.SoftWhite;
                }
            }

            if (letterboxBtnTxt != null) letterboxBtnTxt.text = letterbox235 ? "宽幕:开 [L]" : "宽幕:关 [L]";
            if (watermarkBtnTxt != null) watermarkBtnTxt.text = showSealWatermark ? "印章:开 [M]" : "印章:关 [M]";
            if (hintsLineText != null)
            {
                hintsLineText.text = padNow
                    ? "右摇杆环绕 · 左摇杆平移 · LT/RT 升降 · LB/RB 滤镜 · (Y) 宽幕 · (X) 藏栏 · (A) 拍立得留影 · (B) 退出"
                    : "拖拽环绕 · WASD/QE 平移升降 · 滚轮变焦 · Z/C 倾角 · [L] 宽幕 · [M] 宋画印章 · [H] 藏栏 · [R] 复位 · [Space/F12] 留影 · [F6/ESC] 退出";
            }
        }

        void LateUpdate()
        {
            if (!active || targetCam == null) return;
            Quaternion rot = Quaternion.Euler(pitch, yaw, roll);
            targetCam.transform.position = pivotPos - (rot * Vector3.forward) * distance;
            targetCam.transform.rotation = rot;
            targetCam.fieldOfView = fov;
        }

        IEnumerator CaptureCleanPhotoRoutine()
        {
            capturingFrame = true;
            RefreshPhotoUgui(force: true);
            yield return new WaitForEndOfFrame();

            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_verify", "screenshots"));
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, $"YiXiYou_{DateTime.Now:yyyyMMdd_HHmmss}.png");
            ScreenCapture.CaptureScreenshot(file);
            yield return new WaitForSecondsRealtime(0.18f);

            capturingFrame = false;
            RefreshPhotoUgui(force: true);
            Sfx.UiKintsugiFullSeal();
            Toast.Show("丹青已留影 · 已保存至 _verify/screenshots/", 2.2f);
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (!active) return;

            GUI.depth = -75;
            float sw = Screen.width;
            float sh = Screen.height;
            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);

            if (letterbox235)
            {
                float barH = Mathf.Max(0f, (sh - sw / 2.35f) * 0.5f);
                if (barH > 4f)
                {
                    InkGoldUI.Fill(new Rect(0f, 0f, sw, barH), Color.black);
                    InkGoldUI.Fill(new Rect(0f, sh - barH, sw, barH), Color.black);
                }
            }

            if (capturingFrame || hideToolbar) return;

            float barHeight = 76f * s;
            Rect dock = new Rect(sw * 0.08f, sh - barHeight - 16f * s, sw * 0.84f, barHeight);
            InkGoldUI.DrawKunlunCard(dock, 0.86f, selected: false, goldAccent: true);

            InkGoldUI.DrawCinnabarSeal(new Rect(dock.x + 16f * s, dock.y + 12f * s, 26f * s, 26f * s), "影", 0.92f);
            InkGoldUI.DrawText(new Rect(dock.x + 50f * s, dock.y + 8f * s, 260f * s, 32f * s),
                $"丹青留影 · FOV {fov:0}° · 滤镜【{FilterNames[filterIndex]}】",
                InkGoldUI.ScrollFont, F(15.5f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft);

            float btnW = 92f * s;
            float btnH = 26f * s;
            float fx = dock.xMax - 16f * s - (btnW + 8f * s) * FilterNames.Length;
            for (int i = 0; i < FilterNames.Length; i++)
            {
                if (InkGoldUI.DrawPrepButton(new Rect(fx + i * (btnW + 8f * s), dock.y + 10f * s, btnW, btnH),
                    $"{i + 1} {FilterNames[i]}", F(12.5f), filterIndex == i))
                {
                    SelectFilter(i);
                }
            }

            InkGoldUI.DrawText(new Rect(dock.x + 18f * s, dock.y + 44f * s, dock.width - 36f * s, 22f * s),
                "拖拽环绕 · WASD/QE 移动 · 滚轮变焦 · Z/C 倾角 · [L] 宽幕 · [M] 印章 · [H] 藏栏 · [Space] 留影 · [F6/ESC] 退出",
                InkGoldUI.SansFont, F(12.5f), InkGoldUI.Ivory, TextAnchor.MiddleCenter);
        }
    }
}
