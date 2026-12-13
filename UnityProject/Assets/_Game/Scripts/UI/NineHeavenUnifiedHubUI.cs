using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Combat;
using Zaomeng.Systems.Cutscene;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Narrative;
using Zaomeng.Systems.Quest;
using Zaomeng.Systems.Settings;
using Zaomeng.Systems.Talisman;
using Zaomeng.UI3A;

namespace Zaomeng
{
    public enum UnifiedHubTab
    {
        Attire = 0,   // 披挂（实时 3D 真猴哥 + 换装即时预览）
        Bag = 1,      // 行囊
        Skills = 2,   // 神通
        Journal = 3,  // 游记（舆图 / 影神图 / 任务志 / 影集）
        Settings = 4  // 设置（画质 / 声景 / 操控 / 游戏与退出）
    }

    /// <summary>
    /// 《忆西游》V3.1 现代 3A 统一总控台（彻底取代老式独立暂停菜单）：
    /// - 按 [Esc] 直接呼出并冻结世界，顶部五大总卷「披挂｜行囊｜神通｜游记｜设置」一脉贯通；
    /// - 「披挂」页启用独立实时 3D 展示机位对准场景内真实悟空模型，支持 UnscaledTime 呼吸待机、左键拖动/手柄右摇杆 360° 检视，
    ///   并支持直接点选六大部位候选装备实时换装，真猴哥外观与右侧行者根基数值同帧刷新；
    /// - 「设置」页采用 92% 净白/炭黑 + 思源宋体 SemiBold + 思源黑体 Medium + <=3% 朱砂点缀的极简高定版式，
    ///   存盘、返回主界面与退出统一归入「设置 → 游戏与退出」。
    /// </summary>
    public sealed partial class NineHeavenUnifiedHubUI : MonoBehaviour
    {
        const string ModalId = "NineHeavenUnifiedHub";

        public static NineHeavenUnifiedHubUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.isOpen;
        public static int LastToggleFrame { get; private set; } = -1;

        static readonly string[] TopTabNames = { "披 挂", "行 囊", "神 通", "游 记", "设 置" };
        static readonly string[] SettingsSubTabNames = { "画质与超分", "声景与配音", "操控与键位", "游戏与退出" };

        struct AttireSlotDef
        {
            public string Category;
            public ItemType ItemType;
            public bool IsTalisman;
        }

        static readonly AttireSlotDef[] AttireSlots =
        {
            new AttireSlotDef { Category = "兵 器", ItemType = ItemType.Weapon, IsTalisman = false },
            new AttireSlotDef { Category = "法 宝", ItemType = ItemType.KeyItem, IsTalisman = true },
            new AttireSlotDef { Category = "头 冠", ItemType = ItemType.Helm, IsTalisman = false },
            new AttireSlotDef { Category = "衣 甲", ItemType = ItemType.Armor, IsTalisman = false },
            new AttireSlotDef { Category = "护 腕", ItemType = ItemType.Bracer, IsTalisman = false },
            new AttireSlotDef { Category = "珍 玩", ItemType = ItemType.Charm, IsTalisman = false },
        };

        bool isOpen;
        bool openedFromMainMenu;
        UnifiedHubTab activeTab = UnifiedHubTab.Attire;
        int settingsSubTab;
        int selectedAttireSlot;
        bool swapDrawerOpen;
        float smoothedFps = 60f;
        float nextTelemetryAt;

        // 实时 3D 真猴哥暗棚三点光与阻尼运镜状态
        Transform cachedPlayerTf;
        Camera cachedMainCam;
        bool mainCamWasEnabled;
        Camera showcaseCam;
        Light showcaseKeyLight;
        Light showcaseRimLight;
        Light showcaseFillLight;
        GameObject studioShellGo;
        GameObject studioFloorGo;
        Material studioShellMat;
        Material studioFloorMat;
        readonly List<Animator> playerAnimators = new List<Animator>(8);
        readonly List<AnimatorUpdateMode> savedAnimModes = new List<AnimatorUpdateMode>(8);
        readonly List<Renderer> hiddenShowcaseEnemyRenderers = new List<Renderer>(64);

        // 丝滑部位运镜与阻尼惯性旋转状态
        float orbitYawOffset = 16f;
        float orbitAngularVel;
        float userZoomOffset;
        float curCamDist = 2.68f;
        float curCamHeight = 1.04f;
        float curCamFov = 33f;
        float curScreenPanX = 0.06f;
        float targetSlotDist = 2.68f;
        float targetSlotHeight = 1.04f;
        float targetSlotFov = 33f;
        float openFadeAlpha;
        bool draggingOrbit;
        Vector3 lastMousePos;
        int hoveredSwapBagIdx = -1;
        bool hoveringUnequip;

        // 缓存外部系统引用（零 Update FindObjectOfType）
        GameFlow cachedGameFlow;
        InventoryUI cachedInvUi;
        SkillHUD cachedSkillHud;

        // UGUI 根节点
        Canvas hubCanvas;
        CanvasGroup hubGroup;
        RawImage silkBackdropRaw;
        Image attireSplitLeftGrad;
        Image attireSplitRightGrad;

        // 顶栏
        readonly Button[] topTabBtns = new Button[5];
        readonly Text[] topTabLabels = new Text[5];
        readonly Image[] topTabLines = new Image[5];
        readonly Image[] topTabDots = new Image[5];
        Text topZoneText;
        Text topEssenceText;
        Text bottomLeftHint;
        Text bottomRightHint;

        // 5 个分页容器
        readonly RectTransform[] tabPages = new RectTransform[5];

        // ── 披挂页 UI 引用 ──
        readonly Image[] attireRowBgs = new Image[6];
        readonly Image[] attireRowBars = new Image[6];
        readonly RawImage[] attireSlotIcons = new RawImage[6];
        readonly Text[] attireSlotNames = new Text[6];
        readonly Text[] attireSlotSubs = new Text[6];
        RectTransform swapDrawerRoot;
        Text swapDrawerTitle;
        readonly List<GameObject> swapDrawerButtons = new List<GameObject>(16);
        Text statsRealmSealTxt;
        Text statsLevelTxt;
        Text statsHpVal, statsMpVal, statsAtkVal, statsCritVal, statsSetVal, statsKillVal;
        Text detailTitleTxt, detailBodyTxt, detailPerkTitleTxt, detailPerkBodyTxt;
        Text orbitHintTxt;

        // ── 行囊 / 神通 / 游记 页签状态由局部类 NineHeavenUnifiedHubUI.EditorialPages.cs 承载 ──

        // ── 设置页 UI 引用（画质四档 + 4× MSAA + 阴影四档 + 5 路独立音轨滑块） ──
        readonly Text[] subTabTexts = new Text[4];
        readonly Image[] subTabLines = new Image[4];
        readonly RectTransform[] subPages = new RectTransform[4];
        Text settingsTelemetryTxt;
        Text valQualityTxt, valMsaaTxt, valShadowTxt, valFpsTxt, valVsyncTxt;
        readonly Image[] qualitySegs = new Image[4];
        readonly Image[] msaaSegs = new Image[2];
        readonly Image[] shadowSegs = new Image[4];
        readonly Image[] fpsSegs = new Image[5];
        readonly Image[] vsyncSegs = new Image[2];
        Text inspectorTitleTxt, inspectorDescTxt, inspectorMetaTxt;
        Slider slMaster, slBgm, slSfx, slVoice, slAmbient, slSens, slRumble;
        Text txtMaster, txtBgm, txtSfx, txtVoice, txtAmbient, txtSens, txtRumble;
        Text txtDmgNumToggle;
        readonly Text[] keybindPillTxts = new Text[12];
        bool suppressCallbacks;
        int settingsPadRow;

        public bool HasUguiBuilt => hubCanvas != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            LastToggleFrame = -1;
        }

        public static NineHeavenUnifiedHubUI EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<NineHeavenUnifiedHubUI>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<NineHeavenUnifiedHubUI>();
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
            CacheExternalRefs();
            InkGoldUI.RegisterModal(ModalId, () => isOpen, () => isOpen && !openedFromMainMenu, Close, escPriority: 92);
            if (!Application.isBatchMode) EnsureUgui();
        }

        void OnDestroy()
        {
            ExitLiveWukongShowcase();
            if (showcaseCam != null) Destroy(showcaseCam.gameObject);
            if (showcaseKeyLight != null) Destroy(showcaseKeyLight.gameObject);
            if (showcaseRimLight != null) Destroy(showcaseRimLight.gameObject);
            if (showcaseFillLight != null) Destroy(showcaseFillLight.gameObject);
            if (studioShellGo != null) Destroy(studioShellGo);
            if (studioFloorGo != null) Destroy(studioFloorGo);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref studioShellMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref studioFloorMat);
            DisposeEditorialMaterials();
            if (Instance == this) Instance = null;
            InkGoldUI.UnregisterModal(ModalId);
            if (isOpen)
            {
                isOpen = false;
                if (!InkGoldUI.ShouldPauseWorld) Time.timeScale = 1f;
            }
        }

        public void OpenJournal(int subTab = 0)
        {
            journalSubTab = Mathf.Clamp(subTab, 0, 2);
            Open(UnifiedHubTab.Journal, fromMainMenu: false);
        }

        public void ToggleTab(UnifiedHubTab tab, int journalSub = -1)
        {
            if (journalSub >= 0) journalSubTab = Mathf.Clamp(journalSub, 0, 2);
            if (isOpen && activeTab == tab)
            {
                if (tab != UnifiedHubTab.Journal || journalSub < 0)
                {
                    Close();
                    return;
                }
            }
            Open(tab, fromMainMenu: false);
        }

        public void Open(UnifiedHubTab tab = UnifiedHubTab.Attire, bool fromMainMenu = false)
        {
            EnsureUgui();
            CacheExternalRefs();
            openedFromMainMenu = fromMainMenu || MainMenu.IsOpen;
            if (openedFromMainMenu) tab = UnifiedHubTab.Settings;

            isOpen = true;
            LastToggleFrame = Time.frameCount;
            swapDrawerOpen = false;
            hoveredSwapBagIdx = -1;
            hoveringUnequip = false;
            openFadeAlpha = 0f;
            if (!openedFromMainMenu) Time.timeScale = 0f;

            hubCanvas.enabled = true;
            hubGroup.alpha = 0f;
            hubGroup.blocksRaycasts = true;
            hubGroup.interactable = true;

            SwitchTab(tab);
            InkGoldUI.SyncCursorState();
            Sfx.UiTabTurn();
        }

        public void Close()
        {
            if (!isOpen) return;
            isOpen = false;
            LastToggleFrame = Time.frameCount;
            swapDrawerOpen = false;
            ExitLiveWukongShowcase();
            GameSettingsManager.SaveNow();

            if (hubCanvas != null) hubCanvas.enabled = false;
            if (hubGroup != null)
            {
                hubGroup.alpha = 0f;
                hubGroup.blocksRaycasts = false;
                hubGroup.interactable = false;
            }

            if (cachedGameFlow != null && cachedGameFlow.State == GameFlow.Phase.Paused)
                cachedGameFlow.Resume();
            else
            {
                if (!InkGoldUI.ShouldPauseWorld) Time.timeScale = 1f;
                InkGoldUI.NotifyModalClosed();
            }
        }

        void CacheExternalRefs()
        {
            if (cachedGameFlow == null) cachedGameFlow = FindObjectOfType<GameFlow>();
            if (cachedInvUi == null) cachedInvUi = FindObjectOfType<InventoryUI>();
            if (cachedSkillHud == null) cachedSkillHud = FindObjectOfType<SkillHUD>();
            if (cachedPlayerTf == null)
            {
                var tc = FindObjectOfType<TravelController>();
                if (tc != null) cachedPlayerTf = tc.transform;
                else
                {
                    var p = GameObject.Find("Player");
                    if (p != null) cachedPlayerTf = p.transform;
                }
            }
        }

        void Update()
        {
            // 防同帧双触（GameFlow.Update 先执行 Pause()->Open() 后，本帧 Update 严禁再吃同一帧的 Esc 立刻 Close！）
            if (Time.frameCount == LastToggleFrame) return;

            if (!isOpen)
            {
                // 兼容 Unity Editor 锁鼠标时首按 Esc 只解锁光标的特性：额外支持 [I] / [P] / 手柄 Menu 键一键直达「披挂」真猴哥总控台！
                if (!MainMenu.IsOpen && !InkGoldUI.IsAnyModalOpen)
                {
                    if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.JoystickButton7))
                    {
                        Open(UnifiedHubTab.Attire, false);
                        return;
                    }
                    if (cachedGameFlow == null && Input.GetKeyDown(KeyCode.Escape))
                    {
                        Open(UnifiedHubTab.Attire, false);
                        return;
                    }
                }
                return;
            }

            float udt = Mathf.Clamp(Time.unscaledDeltaTime, 0.0001f, 0.05f);
            smoothedFps = Mathf.Lerp(smoothedFps, 1f / udt, Mathf.Clamp01(udt * 6f));
            if (openFadeAlpha < 1f)
            {
                openFadeAlpha = Mathf.MoveTowards(openFadeAlpha, 1f, udt * 5.6f);
                if (hubGroup != null) hubGroup.alpha = 1f - Mathf.Pow(1f - openFadeAlpha, 3f);
            }
            if (activeTab == UnifiedHubTab.Skills)
                TickSkillsConstellationMotion(udt);
            InkGoldUI.SyncCursorState();

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                if (swapDrawerOpen)
                {
                    swapDrawerOpen = false;
                    hoveredSwapBagIdx = -1;
                    hoveringUnequip = false;
                    if (swapDrawerRoot != null) swapDrawerRoot.gameObject.SetActive(false);
                    RefreshAttirePage();
                    return;
                }
                Close();
                return;
            }

            if (!openedFromMainMenu)
            {
                if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.JoystickButton4))
                {
                    SwitchTab((UnifiedHubTab)(((int)activeTab + 4) % 5));
                    Sfx.UiTabTurn();
                }
                else if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.JoystickButton5))
                {
                    SwitchTab((UnifiedHubTab)(((int)activeTab + 1) % 5));
                    Sfx.UiTabTurn();
                }
            }

            // 全页签手柄导航闭环（披挂换装 / 行囊 / 金缮四境神通 / 影神图 / 设置）
            HandleHubGamepadNavigation(udt);

            if (activeTab == UnifiedHubTab.Attire && !openedFromMainMenu)
                TickLiveWukongShowcaseCamera(udt);

            if (activeTab == UnifiedHubTab.Settings && Time.unscaledTime >= nextTelemetryAt)
            {
                nextTelemetryAt = Time.unscaledTime + 0.25f;
                RefreshSettingsTelemetry();
            }
        }

        void HandleHubGamepadNavigation(float udt)
        {
            if (activeTab == UnifiedHubTab.Bag || activeTab == UnifiedHubTab.Skills || activeTab == UnifiedHubTab.Journal)
            {
                HandleEditorialGamepadInput();
                return;
            }

            int stepV = InputPromptAdapter.GetVerticalNavStep();
            int stepH = InputPromptAdapter.GetHorizontalNavStep();
            bool confirm = InputPromptAdapter.GetConfirmDown();

            if (activeTab == UnifiedHubTab.Attire && !openedFromMainMenu)
            {
                if (!swapDrawerOpen && stepV != 0)
                {
                    selectedAttireSlot = (selectedAttireSlot + stepV + AttireSlots.Length) % AttireSlots.Length;
                    ApplySlotCameraTarget(selectedAttireSlot, snapImmediate: false);
                    Sfx.UiClick();
                    RefreshAttirePage();
                }
                if (confirm && !swapDrawerOpen)
                {
                    OpenSwapDrawerForSlot(selectedAttireSlot);
                    Sfx.UiClick();
                }
                // 手柄旋转与缩放 3D 暗棚真猴哥（右摇杆 / 左右微调旋转，L3/R3 或右摇杆上下缩放）
                if (InputPromptAdapter.TryGetRightStickLook(out float rx, out float ry))
                {
                    orbitYawOffset += rx * 140f * udt;
                    userZoomOffset = Mathf.Clamp(userZoomOffset - ry * 0.9f * udt, -0.58f, 0.65f);
                }
                else if (!swapDrawerOpen && stepH != 0)
                {
                    orbitYawOffset += stepH * 28f;
                }
                if (Input.GetKey(KeyCode.JoystickButton8))
                    userZoomOffset = Mathf.Clamp(userZoomOffset - udt * 0.9f, -0.58f, 0.65f);
                else if (Input.GetKey(KeyCode.JoystickButton9))
                    userZoomOffset = Mathf.Clamp(userZoomOffset + udt * 0.9f, -0.58f, 0.65f);
            }
            else if (activeTab == UnifiedHubTab.Settings)
            {
                if (Input.GetKeyDown(KeyCode.JoystickButton3))
                {
                    SwitchSettingsSubTab((settingsSubTab + 1) % 4);
                    Sfx.UiTabTurn();
                    return;
                }
                if (settingsSubTab == 0)
                {
                    if (stepV != 0)
                    {
                        settingsPadRow = (settingsPadRow + stepV + 5) % 5;
                        Sfx.UiClick();
                    }
                    if (stepH != 0)
                    {
                        if (settingsPadRow == 0) StepQuality(stepH);
                        else if (settingsPadRow == 1) ToggleMsaa4x();
                        else if (settingsPadRow == 2) StepShadow(stepH);
                        else if (settingsPadRow == 3) StepFps(stepH);
                        else ToggleVsync();
                        Sfx.UiClick();
                    }
                }
                else if (settingsSubTab == 1)
                {
                    if (stepV != 0)
                    {
                        settingsPadRow = (settingsPadRow + stepV + 5) % 5;
                        Sfx.UiClick();
                    }
                    if (stepH != 0)
                    {
                        float d = stepH * 0.05f;
                        if (settingsPadRow == 0) GameSettingsManager.SetMasterVolume(GameSettingsManager.MasterVolume + d);
                        else if (settingsPadRow == 1) GameSettingsManager.SetBgmVolume(GameSettingsManager.BgmVolume + d);
                        else if (settingsPadRow == 2) GameSettingsManager.SetSfxVolume(GameSettingsManager.SfxVolume + d);
                        else if (settingsPadRow == 3) GameSettingsManager.SetVoiceVolume(GameSettingsManager.VoiceVolume + d);
                        else GameSettingsManager.SetAmbientVolume(GameSettingsManager.AmbientVolume + d);
                        SyncSettingsControls();
                    }
                }
            }
        }

        // ═════════════════════════════════════════════════════════════════
        //  3A 暗墨三点光棚 & 部位联动阻尼运镜（零场景修改、换装同帧生效）
        // ═════════════════════════════════════════════════════════════════

        void EnterLiveWukongShowcase()
        {
            if (openedFromMainMenu) return;
            CacheExternalRefs();
            if (cachedPlayerTf == null) return;

            if (cachedMainCam == null) cachedMainCam = Camera.main;
            if (cachedMainCam != null)
            {
                mainCamWasEnabled = cachedMainCam.enabled;
                cachedMainCam.enabled = false;
            }

            if (showcaseCam == null)
            {
                var go = new GameObject("UI3A_LiveWukongShowcaseCam");
                showcaseCam = go.AddComponent<Camera>();
                showcaseCam.nearClipPlane = 0.1f;
                showcaseCam.farClipPlane = 9.5f;
                showcaseCam.depth = 50f;
            }
            if (cachedMainCam != null)
                showcaseCam.cullingMask = cachedMainCam.cullingMask;
            showcaseCam.clearFlags = CameraClearFlags.SolidColor;
            showcaseCam.backgroundColor = new Color(0.032f, 0.036f, 0.044f, 1f);
            showcaseCam.enabled = true;

            EnsureDarkStudioStage();
            Vector3 pPos = cachedPlayerTf.position;
            if (studioShellGo != null)
            {
                studioShellGo.transform.position = pPos + Vector3.up * 1.1f;
                studioShellGo.SetActive(true);
            }
            if (studioFloorGo != null)
            {
                studioFloorGo.transform.position = pPos - Vector3.up * 0.012f;
                studioFloorGo.SetActive(true);
            }

            if (showcaseKeyLight != null) showcaseKeyLight.enabled = true;
            if (showcaseRimLight != null) showcaseRimLight.enabled = true;
            if (showcaseFillLight != null) showcaseFillLight.enabled = true;

            // 让真猴哥在时间冻结期间保持柔和呼吸待机，并立即贴合 XPBD 布料（彻底消除衣摆留在脚底穿帮！）
            playerAnimators.Clear();
            savedAnimModes.Clear();
            cachedPlayerTf.GetComponentsInChildren(true, playerAnimators);
            for (int i = 0; i < playerAnimators.Count; i++)
            {
                var anim = playerAnimators[i];
                if (anim == null) continue;
                savedAnimModes.Add(anim.updateMode);
                anim.updateMode = AnimatorUpdateMode.UnscaledTime;
            }
            var tailCloth = cachedPlayerTf.GetComponentInChildren<Zaomeng.Player.WukongV4TailAndClothRuntime>(true);
            if (tailCloth != null)
            {
                tailCloth.ResetAllXPBDClothsToSkinnedPose();
                tailCloth.StepXPBDClothsManual(0f);
            }
            var combatVfx = cachedPlayerTf.GetComponentInChildren<Zaomeng.Player.WukongV4CombatVfxRuntime>(true);
            if (combatVfx != null)
                combatVfx.StopSwingTrailSmooth();

            // 暂时隐去 6.5m 内的敌兵/NPC 渲染，避免披挂预览暗棚内出现敌兵长矛横穿猴哥面部！
            hiddenShowcaseEnemyRenderers.Clear();
            var nearbyChars = FindObjectsOfType<Damageable>();
            for (int i = 0; i < nearbyChars.Length; i++)
            {
                var dmg = nearbyChars[i];
                if (dmg == null || dmg.transform == cachedPlayerTf || dmg.transform.IsChildOf(cachedPlayerTf)) continue;
                if ((dmg.transform.position - pPos).sqrMagnitude > 6.5f * 6.5f) continue;
                var rends = dmg.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < rends.Length; r++)
                {
                    if (rends[r] != null && rends[r].enabled)
                    {
                        rends[r].enabled = false;
                        hiddenShowcaseEnemyRenderers.Add(rends[r]);
                    }
                }
            }

            ApplySlotCameraTarget(selectedAttireSlot, snapImmediate: true);
            orbitYawOffset = 14f;
            orbitAngularVel = 0f;
            userZoomOffset = 0f;
            curScreenPanX = 0.06f;
            PositionShowcaseCameraImmediate();
        }

        void EnsureDarkStudioStage()
        {
            if (studioShellGo == null)
            {
                studioShellGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                studioShellGo.name = "UI3A_DarkStudioCyclorama";
                var col = studioShellGo.GetComponent<Collider>();
                if (col != null) Destroy(col);
                studioShellGo.transform.localScale = new Vector3(-8.4f, 8.4f, 8.4f);

                var sh = RuntimeMaterials.UrpUnlitShader;
                studioShellMat = new Material(sh) { name = "Mat_UI3A_DarkStudioShell" };
                studioShellMat.SetColor("_BaseColor", new Color(0.030f, 0.034f, 0.042f, 1f));
                if (studioShellMat.HasProperty("_Cull")) studioShellMat.SetInt("_Cull", (int)CullMode.Off);
                var mr = studioShellGo.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = studioShellMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
                studioShellGo.SetActive(false);
            }

            if (studioFloorGo == null)
            {
                studioFloorGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                studioFloorGo.name = "UI3A_DarkStudioPlinth";
                var col = studioFloorGo.GetComponent<Collider>();
                if (col != null) Destroy(col);
                studioFloorGo.transform.localScale = new Vector3(2.8f, 0.015f, 2.8f);

                var litSh = RuntimeMaterials.UrpLitShader;
                studioFloorMat = new Material(litSh) { name = "Mat_UI3A_DarkStudioPlinth" };
                studioFloorMat.SetColor("_BaseColor", new Color(0.052f, 0.058f, 0.066f, 1f));
                if (studioFloorMat.HasProperty("_Smoothness")) studioFloorMat.SetFloat("_Smoothness", 0.44f);
                if (studioFloorMat.HasProperty("_Metallic")) studioFloorMat.SetFloat("_Metallic", 0.14f);
                var mr = studioFloorGo.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = studioFloorMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = true;
                }
                studioFloorGo.SetActive(false);
            }

            if (showcaseKeyLight == null)
                showcaseKeyLight = CreateStudioLight("UI3A_StudioKeyLight", new Color(1.00f, 0.93f, 0.82f, 1f), 3.4f, 9f);
            if (showcaseRimLight == null)
                showcaseRimLight = CreateStudioLight("UI3A_StudioRimLight", new Color(0.92f, 0.96f, 1.00f, 1f), 4.6f, 9f);
            if (showcaseFillLight == null)
                showcaseFillLight = CreateStudioLight("UI3A_StudioFillLight", new Color(0.58f, 0.72f, 0.86f, 1f), 1.35f, 8f);
        }

        static Light CreateStudioLight(string name, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        void ApplySlotCameraTarget(int slotIdx, bool snapImmediate = false)
        {
            switch (slotIdx)
            {
                case 2: // 头冠：面部与冠冕近景特写
                    targetSlotHeight = 1.54f;
                    targetSlotDist = 1.24f;
                    targetSlotFov = 28f;
                    break;
                case 0: // 兵器：中全景微偏突出金箍棒
                    targetSlotHeight = 1.08f;
                    targetSlotDist = 2.34f;
                    targetSlotFov = 32f;
                    break;
                case 1: // 法宝
                case 4: // 护腕：中近景突出上身与双臂
                    targetSlotHeight = 1.20f;
                    targetSlotDist = 1.78f;
                    targetSlotFov = 30f;
                    break;
                default: // 衣甲 / 珍玩 / 总览：英雄全身构图
                    targetSlotHeight = 1.04f;
                    targetSlotDist = 2.68f;
                    targetSlotFov = 33f;
                    break;
            }
            if (snapImmediate)
            {
                curCamHeight = targetSlotHeight;
                curCamDist = targetSlotDist;
                curCamFov = targetSlotFov;
            }
        }

        void ExitLiveWukongShowcase()
        {
            if (showcaseCam != null) showcaseCam.enabled = false;
            if (showcaseKeyLight != null) showcaseKeyLight.enabled = false;
            if (showcaseRimLight != null) showcaseRimLight.enabled = false;
            if (showcaseFillLight != null) showcaseFillLight.enabled = false;
            if (studioShellGo != null) studioShellGo.SetActive(false);
            if (studioFloorGo != null) studioFloorGo.SetActive(false);

            if (cachedMainCam != null)
            {
                cachedMainCam.enabled = mainCamWasEnabled;
                cachedMainCam = null;
            }

            for (int i = 0; i < hiddenShowcaseEnemyRenderers.Count; i++)
            {
                if (hiddenShowcaseEnemyRenderers[i] != null)
                    hiddenShowcaseEnemyRenderers[i].enabled = true;
            }
            hiddenShowcaseEnemyRenderers.Clear();

            for (int i = 0; i < playerAnimators.Count && i < savedAnimModes.Count; i++)
            {
                if (playerAnimators[i] != null)
                    playerAnimators[i].updateMode = savedAnimModes[i];
            }
            playerAnimators.Clear();
            savedAnimModes.Clear();
            if (cachedPlayerTf != null)
            {
                var tailCloth = cachedPlayerTf.GetComponentInChildren<Zaomeng.Player.WukongV4TailAndClothRuntime>(true);
                if (tailCloth != null) tailCloth.ResetAllXPBDClothsToSkinnedPose();
            }
            draggingOrbit = false;
            orbitAngularVel = 0f;
        }

        void TickLiveWukongShowcaseCamera(float udt)
        {
            if (showcaseCam == null || !showcaseCam.enabled || cachedPlayerTf == null) return;

            float mxNorm = Input.mousePosition.x / Mathf.Max(1f, Screen.width);
            float minDragX = swapDrawerOpen ? 0.42f : 0.24f;
            if (Input.GetMouseButtonDown(0) && mxNorm > minDragX && mxNorm < 0.72f)
            {
                draggingOrbit = true;
                lastMousePos = Input.mousePosition;
                orbitAngularVel = 0f;
            }
            if (Input.GetMouseButtonUp(0)) draggingOrbit = false;

            if (draggingOrbit)
            {
                float dx = Input.mousePosition.x - lastMousePos.x;
                lastMousePos = Input.mousePosition;
                float deltaYaw = -dx * 0.34f;
                orbitYawOffset += deltaYaw;
                orbitAngularVel = Mathf.Clamp(deltaYaw / udt, -260f, 260f);
            }
            else
            {
                float padSpin = Input.GetAxisRaw("Horizontal");
                if (Mathf.Abs(padSpin) > 0.25f)
                    orbitAngularVel = padSpin * 105f;
                orbitYawOffset += orbitAngularVel * udt;
                orbitAngularVel *= Mathf.Exp(-7.5f * udt);
                if (Mathf.Abs(orbitAngularVel) < 0.1f) orbitAngularVel = 0f;
            }

            // 鼠标滚轮平滑拉近/拉远（全身 ↔ 特写）
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f && mxNorm > minDragX && mxNorm < 0.72f)
                userZoomOffset = Mathf.Clamp(userZoomOffset - scroll * 0.18f, -0.58f, 0.65f);

            // 部位联动平滑缓动 + 展开试穿抽屉时自动右移让位，绝不遮挡猴哥
            float k = 1f - Mathf.Exp(-8.5f * udt);
            float goalDist = Mathf.Clamp(targetSlotDist + userZoomOffset, 1.05f, 3.35f);
            float goalPanX = swapDrawerOpen ? -0.34f : 0.05f;
            curCamDist = Mathf.Lerp(curCamDist, goalDist, k);
            curCamHeight = Mathf.Lerp(curCamHeight, targetSlotHeight, k);
            curCamFov = Mathf.Lerp(curCamFov, targetSlotFov, k);
            curScreenPanX = Mathf.Lerp(curScreenPanX, goalPanX, k);

            PositionShowcaseCameraImmediate();
        }

        void PositionShowcaseCameraImmediate()
        {
            if (showcaseCam == null || cachedPlayerTf == null) return;
            showcaseCam.fieldOfView = curCamFov;

            Vector3 basePos = cachedPlayerTf.position;
            Vector3 pivot = basePos + Vector3.up * curCamHeight;
            Quaternion rot = Quaternion.Euler(5.5f, cachedPlayerTf.eulerAngles.y + 180f + orbitYawOffset, 0f);
            Vector3 camForward = rot * Vector3.forward;
            Vector3 camRight = rot * Vector3.right;
            Vector3 lookTarget = pivot + camRight * curScreenPanX;
            Vector3 camPos = lookTarget - camForward * curCamDist + Vector3.up * 0.06f;

            showcaseCam.transform.position = camPos;
            showcaseCam.transform.LookAt(lookTarget);

            // 棚拍三点光随相机/人物稳固锁定：侧前暖主光 + 背侧冷白强轮廓逆光 + 柔冷辅光
            Vector3 heroCenter = basePos + Vector3.up * 1.15f;
            if (showcaseKeyLight != null)
                showcaseKeyLight.transform.position = heroCenter - camForward * 2.1f + camRight * 1.45f + Vector3.up * 0.85f;
            if (showcaseRimLight != null)
                showcaseRimLight.transform.position = heroCenter + camForward * 1.95f - camRight * 1.25f + Vector3.up * 1.05f;
            if (showcaseFillLight != null)
                showcaseFillLight.transform.position = heroCenter - camForward * 2.0f - camRight * 1.65f - Vector3.up * 0.35f;
        }

        // ═════════════════════════════════════════════════════════════════
        //  分页面切换与实时数据刷新
        // ═════════════════════════════════════════════════════════════════

        public void SwitchTab(UnifiedHubTab tab)
        {
            if (openedFromMainMenu) tab = UnifiedHubTab.Settings;
            activeTab = tab;

            bool isAttire = (tab == UnifiedHubTab.Attire && !openedFromMainMenu);
            if (isAttire) EnterLiveWukongShowcase();
            else ExitLiveWukongShowcase();

            if (silkBackdropRaw != null) silkBackdropRaw.gameObject.SetActive(!isAttire);
            if (attireSplitLeftGrad != null) attireSplitLeftGrad.gameObject.SetActive(isAttire);
            if (attireSplitRightGrad != null) attireSplitRightGrad.gameObject.SetActive(isAttire);

            for (int i = 0; i < 5; i++)
            {
                bool visibleTab = !openedFromMainMenu || i == (int)UnifiedHubTab.Settings;
                topTabBtns[i].gameObject.SetActive(visibleTab);
                bool act = (i == (int)tab);
                topTabLabels[i].color = act ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.StoneGrey;
                topTabLabels[i].fontSize = act ? 24 : 21;
                topTabLines[i].enabled = act;
                topTabDots[i].enabled = act;
                tabPages[i].gameObject.SetActive(act);
            }

            RefreshTopHeaderInfo();
            switch (tab)
            {
                case UnifiedHubTab.Attire:
                    RefreshAttirePage();
                    bottomLeftHint.text = "[Q / E] 切换总卷　　[点击槽位] 实时换装　　[左键拖动中央] 360° 检视真悟空";
                    break;
                case UnifiedHubTab.Bag:
                    RefreshBagPage();
                    bottomLeftHint.text = "[Q / E] 切换总卷　　[点击物品] 鉴赏、服用或淬炼升阶　　[B] 快速合卷";
                    break;
                case UnifiedHubTab.Skills:
                    RefreshSkillsPage();
                    bottomLeftHint.text = "[Q / E] 切换总卷　　[点选四境影画 / 卷签] 破墨显色觉醒　　[左/右键或手柄摇杆] 切换四境";
                    break;
                case UnifiedHubTab.Journal:
                    RefreshJournalPage();
                    bottomLeftHint.text = "[Q / E] 切换总卷　　[影神图 / 任务志 / 成就与舆图] 一脉贯通";
                    break;
                case UnifiedHubTab.Settings:
                    SwitchSettingsSubTab(settingsSubTab);
                    bottomLeftHint.text = "[Q / E] 切换总卷　　[点击 ‹ / ›] 调整档位　　设置即时生效";
                    break;
            }
            bottomRightHint.text = $"{InputPromptAdapter.GetGlyph(GamePromptAction.Cancel)}  返回九霄";
        }

        void RefreshTopHeaderInfo()
        {
            Progress.EnsureLoaded();
            var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
            string zone = tier != null ? tier.displayName : "九重天 · 昆仑古道";
            if (topZoneText != null) topZoneText.text = zone;
            if (topEssenceText != null) topEssenceText.text = $"灵蕴   {Progress.Essence:N0}";
        }

        void RefreshAttirePage()
        {
            Inventory.EnsureLoaded();
            Progress.EnsureLoaded();

            var talCtrl = TalismanController.EnsureExists();
            var eqTal = talCtrl != null ? talCtrl.EquippedDef : null;

            for (int i = 0; i < AttireSlots.Length; i++)
            {
                bool sel = (i == selectedAttireSlot);
                attireRowBgs[i].color = sel ? Ui3ACanvasFactory.SelectedFrost : new Color(0f, 0f, 0f, 0f);
                attireRowBars[i].enabled = sel;

                if (AttireSlots[i].IsTalisman)
                {
                    attireSlotNames[i].text = eqTal != null ? eqTal.name : "未佩法宝";
                    attireSlotSubs[i].text = eqTal != null ? "按 [Y] 祭起 · 点击切换" : "探索九重天解锁西游法宝";
                    attireSlotIcons[i].texture = eqTal != null
                        ? Ui3ACanvasFactory.GetV3TalismanIcon(eqTal.id)
                        : Ui3ACanvasFactory.GetV3TalismanIcon("T_GOURD");
                }
                else
                {
                    int id = Inventory.GetEquippedId(AttireSlots[i].ItemType);
                    var def = ItemDb.Get(id);
                    attireSlotNames[i].text = def != null ? def.name : GetDefaultBaselineSlotName(AttireSlots[i].ItemType);
                    attireSlotSubs[i].text = def != null ? FormatItemStatShort(def) : "初始行者基线 · 点击换装";
                    attireSlotIcons[i].texture = InkGoldUI.ItemIconTex(id, AttireSlots[i].ItemType) ?? GetV3SlotIcon(AttireSlots[i].ItemType);
                }
                attireSlotNames[i].color = sel ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.SoftWhite;
            }

            // 刷新右侧行者根基数值（支持悬停候选装备实时绿升/红降差值预览！）
            if (statsRealmSealTxt != null) statsRealmSealTxt.text = InkGoldUI.ToChineseNumeral(Mathf.Clamp(Progress.Level, 1, 9), false);
            if (statsLevelTxt != null) statsLevelTxt.text = $"Lv. {Progress.Level}";

            Inventory.GetBonuses(out float atkPct, out float hpFlat, out float mpFlat);
            float maxHp = 120f + Progress.MaxHealthBonus + hpFlat;
            float maxMp = 100f + Progress.MaxManaBonus + mpFlat;
            float crit = Inventory.CriticalChance * 100f;

            var sdef = AttireSlots[selectedAttireSlot];
            ItemDef curEquippedDef = !sdef.IsTalisman ? ItemDb.Get(Inventory.GetEquippedId(sdef.ItemType)) : null;
            ItemDef previewDef = null;
            bool hasDiffPreview = false;
            if (swapDrawerOpen && !sdef.IsTalisman)
            {
                if (hoveringUnequip && curEquippedDef != null)
                {
                    hasDiffPreview = true;
                }
                else if (hoveredSwapBagIdx >= 0 && hoveredSwapBagIdx < Inventory.SlotCount && Inventory.Slots[hoveredSwapBagIdx] != null)
                {
                    previewDef = ItemDb.Get(Inventory.Slots[hoveredSwapBagIdx].id);
                    if (previewDef != null) hasDiffPreview = true;
                }
            }

            if (hasDiffPreview)
            {
                float dHp = (previewDef != null ? previewDef.hpFlat : 0f) - (curEquippedDef != null ? curEquippedDef.hpFlat : 0f);
                float dMp = (previewDef != null ? previewDef.mpFlat : 0f) - (curEquippedDef != null ? curEquippedDef.mpFlat : 0f);
                float dAtk = ((previewDef != null ? previewDef.atkPct : 0f) - (curEquippedDef != null ? curEquippedDef.atkPct : 0f)) * 100f;
                float dCrit = ((previewDef != null ? previewDef.critBonus : 0f) - (curEquippedDef != null ? curEquippedDef.critBonus : 0f)) * 100f;

                statsHpVal.text = FormatStatWithDiff(Mathf.RoundToInt(maxHp), Mathf.RoundToInt(dHp), "");
                statsMpVal.text = FormatStatWithDiff(Mathf.RoundToInt(maxMp), Mathf.RoundToInt(dMp), "");
                statsAtkVal.text = FormatStatWithDiff(Mathf.RoundToInt(atkPct * 100f), Mathf.RoundToInt(dAtk), "%", prefixPlus: true);
                statsCritVal.text = FormatStatWithDiff(Mathf.RoundToInt(crit), Mathf.RoundToInt(dCrit), "%");
            }
            else
            {
                statsHpVal.text = Mathf.RoundToInt(maxHp).ToString();
                statsMpVal.text = Mathf.RoundToInt(maxMp).ToString();
                statsAtkVal.text = $"+{Mathf.RoundToInt(atkPct * 100f)}%";
                statsCritVal.text = $"{crit:0.#}%";
            }

            statsSetVal.text = WukongEquipmentVisualBridge.Instance != null
                ? WukongEquipmentVisualBridge.Instance.CurrentSnapshot.DominantSetTier.ToString().Replace("Set", "第").Replace("_", " · ")
                : "初始云纹行装";
            statsKillVal.text = SkillProgress.Kills.ToString();

            // 刷新右侧当前选中/悬停槽位详情
            if (sdef.IsTalisman)
            {
                detailTitleTxt.text = eqTal != null ? $"当前选中 · {eqTal.name}" : "当前选中 · 西游法宝";
                detailBodyTxt.text = eqTal != null ? eqTal.lore : "尚未佩带法宝。收集九重天灵材与残片铸成宣花葫芦、紫金铃或珍珠伞，战斗中按 [Y] 祭起。";
                detailPerkTitleTxt.text = eqTal != null ? eqTal.activeTitle : "法宝神效 · 实时显化";
                detailPerkBodyTxt.text = eqTal != null ? eqTal.activeDesc : "切换法宝后立即生效，右侧法宝徽章与施放特效同步更新。";
            }
            else
            {
                var shownDef = previewDef ?? curEquippedDef;
                string prefix = previewDef != null ? "悬停预览 · " : "当前选中 · ";
                if (shownDef != null)
                {
                    detailTitleTxt.text = prefix + shownDef.name;
                    detailBodyTxt.text = string.IsNullOrEmpty(shownDef.desc) ? FormatItemStatShort(shownDef) : shownDef.desc;
                    detailPerkTitleTxt.text = string.IsNullOrEmpty(shownDef.specialEffectName) ? "行者兵势 · 大小随心" : shownDef.specialEffectName;
                    detailPerkBodyTxt.text = string.IsNullOrEmpty(shownDef.specialEffectDesc)
                        ? "穿戴后实时刷新暗棚内真悟空外观与角色属性，轻重连击蓄积「如意斗意」。"
                        : shownDef.specialEffectDesc;
                }
                else
                {
                    detailTitleTxt.text = $"当前选中 · {GetDefaultBaselineSlotName(sdef.ItemType)}";
                    detailBodyTxt.text = "行者初踏九重天之本色披挂。点击左侧该槽位可打开候选抽屉，悬停比对数值、点击即时换装。";
                    detailPerkTitleTxt.text = "独门兵势 · 大小随心";
                    detailPerkBodyTxt.text = "轻击连绵蓄积如意斗意，长按重击依次展化 1.32×、1.82×、2.40× 三重棍势。";
                }
            }

            if (orbitHintTxt != null)
                orbitHintTxt.text = cachedPlayerTf != null ? "左键拖动 360° 惯性旋转　·　滚轮缩放近景/全景　·　悬停部位自动推镜" : "未探测到场景内主角模型";
        }

        static string FormatStatWithDiff(int curVal, int delta, string suffix, bool prefixPlus = false)
        {
            string baseStr = (prefixPlus && curVal >= 0 ? "+" : "") + curVal + suffix;
            if (delta == 0) return baseStr;
            int nextVal = curVal + delta;
            string nextStr = (prefixPlus && nextVal >= 0 ? "+" : "") + nextVal + suffix;
            string colorHex = delta > 0 ? "#7CD9A8" : "#E07066";
            string sign = delta > 0 ? "+" : "";
            return $"{baseStr} → <color={colorHex}>{nextStr} ({sign}{delta}{suffix})</color>";
        }

        void OpenSwapDrawerForSlot(int slotIndex)
        {
            selectedAttireSlot = Mathf.Clamp(slotIndex, 0, AttireSlots.Length - 1);
            hoveredSwapBagIdx = -1;
            hoveringUnequip = false;
            ApplySlotCameraTarget(selectedAttireSlot, snapImmediate: false);
            RefreshAttirePage();

            for (int i = 0; i < swapDrawerButtons.Count; i++)
                if (swapDrawerButtons[i] != null) Destroy(swapDrawerButtons[i]);
            swapDrawerButtons.Clear();

            var sdef = AttireSlots[selectedAttireSlot];
            swapDrawerTitle.text = $"实时试穿 · {sdef.Category}";
            swapDrawerOpen = true;
            swapDrawerRoot.gameObject.SetActive(true);

            float y = -58f;
            if (sdef.IsTalisman)
            {
                var all = TalismanCatalog.All;
                int shown = 0;
                for (int i = 0; i < all.Length; i++)
                {
                    var td = all[i];
                    if (td == null || td.reservedFutureChapter || !TalismanController.IsOwned(td.id)) continue;
                    string capturedId = td.id;
                    AddSwapDrawerButton(td.name, td.activeTitle, y, () =>
                    {
                        TalismanController.Equip(capturedId);
                        NineHeavenAudioDirector.EnsureExists().PlayWorldInteractSfx("BronzeBellHit", 1.32f);
                        WukongEquipmentVisualBridge.Instance?.RefreshSnapshot(forceBroadcast: true);
                        swapDrawerOpen = false;
                        swapDrawerRoot.gameObject.SetActive(false);
                        RefreshAttirePage();
                    }, null, null, TalismanController.GetIcon(td));
                    y -= 62f;
                    shown++;
                }
                if (shown == 0)
                    AddSwapDrawerButton("暂无可替换法宝", "在九重天探索解锁宣花葫芦/紫金铃/珍珠伞", y, null, null, null);
            }
            else
            {
                var cands = Inventory.GetCandidatesForSlot(sdef.ItemType);
                int curEq = Inventory.GetEquippedId(sdef.ItemType);
                if (curEq != 0)
                {
                    AddSwapDrawerButton("卸下当前披挂", "恢复该部位为初始行者外观", y, () =>
                    {
                        Inventory.Unequip(sdef.ItemType);
                        NineHeavenAudioDirector.EnsureExists().PlayWorldInteractSfx("BronzeBellHit", 1.15f);
                        WukongEquipmentVisualBridge.Instance?.RefreshSnapshot(forceBroadcast: true);
                        swapDrawerOpen = false;
                        hoveringUnequip = false;
                        swapDrawerRoot.gameObject.SetActive(false);
                        RefreshAttirePage();
                    },
                    () => { hoveringUnequip = true; hoveredSwapBagIdx = -1; RefreshAttirePage(); },
                    () => { hoveringUnequip = false; RefreshAttirePage(); });
                    y -= 62f;
                }
                for (int i = 0; i < cands.Count && i < 7; i++)
                {
                    int bagIdx = cands[i];
                    var def = ItemDb.Get(Inventory.Slots[bagIdx].id);
                    if (def == null) continue;
                    AddSwapDrawerButton(def.name, FormatItemStatShort(def), y, () =>
                    {
                        Inventory.ToggleEquipAt(bagIdx);
                        NineHeavenAudioDirector.EnsureExists().PlayWorldInteractSfx("BronzeBellHit", 1.38f);
                        WukongEquipmentVisualBridge.Instance?.RefreshSnapshot(forceBroadcast: true);
                        swapDrawerOpen = false;
                        hoveredSwapBagIdx = -1;
                        swapDrawerRoot.gameObject.SetActive(false);
                        RefreshAttirePage();
                    },
                    () => { hoveringUnequip = false; hoveredSwapBagIdx = bagIdx; RefreshAttirePage(); },
                    () => { if (hoveredSwapBagIdx == bagIdx) { hoveredSwapBagIdx = -1; RefreshAttirePage(); } },
                    InkGoldUI.ItemIconTex(def.id, def.type));
                    y -= 62f;
                }
                if (cands.Count == 0)
                    AddSwapDrawerButton("行囊暂无该部位候选装备", "击败九重天妖王或开启宝箱获取新披挂", y, null, null, null);
            }
        }

        void AddSwapDrawerButton(string title, string sub, float y, Action onClick, Action onHoverEnter, Action onHoverExit, Texture2D iconTex = null)
        {
            var bg = Ui3ACanvasFactory.CreateImage(swapDrawerRoot, "CandBtn",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y), new Vector2(-24f, 54f),
                onClick != null ? new Color(1f, 1f, 1f, 0.06f) : new Color(0f, 0f, 0f, 0.12f),
                raycast: onClick != null);
            Ui3ACanvasFactory.CreateBorderFrame(bg.transform, Ui3ACanvasFactory.HairlineFaint, 1f);
            float textLeft = 14f;
            if (iconTex != null)
            {
                var ic = Ui3ACanvasFactory.CreateRawImage(bg.transform, "Icon",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(10f, 0f), new Vector2(38f, 38f), iconTex, Color.white);
                ic.raycastTarget = false;
                textLeft = 56f;
            }
            Ui3ACanvasFactory.CreateText(bg.transform, "T", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(textLeft, -6f), new Vector2(-(textLeft + 10f), 24f), title, Ui3ACanvasFactory.SerifBoldFont, 17,
                onClick != null ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);
            Ui3ACanvasFactory.CreateText(bg.transform, "S", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                new Vector2(textLeft, 6f), new Vector2(-(textLeft + 10f), 20f), sub, Ui3ACanvasFactory.SansMediumFont, 13,
                Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);
            if (onClick != null)
            {
                var btn = bg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() => onClick());
            }
            if (onHoverEnter != null || onHoverExit != null)
            {
                var trig = bg.gameObject.AddComponent<EventTrigger>();
                if (onHoverEnter != null)
                {
                    var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                    e.callback.AddListener(_ => onHoverEnter());
                    trig.triggers.Add(e);
                }
                if (onHoverExit != null)
                {
                    var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
                    e.callback.AddListener(_ => onHoverExit());
                    trig.triggers.Add(e);
                }
            }
            swapDrawerButtons.Add(bg.gameObject);
        }

        static string GetDefaultBaselineSlotName(ItemType t)
        {
            switch (t)
            {
                case ItemType.Weapon: return "如意金箍棒";
                case ItemType.Helm: return "素发无冠";
                case ItemType.Armor: return "初始云纹短打";
                case ItemType.Bracer: return "赤铜缚腕";
                case ItemType.Charm: return "昆仑残玉";
                default: return "未装配";
            }
        }

        static string FormatItemStatShort(ItemDef d)
        {
            var parts = new List<string>(4);
            if (d.atkPct > 0.001f) parts.Add($"攻 +{Mathf.RoundToInt(d.atkPct * 100f)}%");
            if (d.hpFlat > 0.5f) parts.Add($"命 +{Mathf.RoundToInt(d.hpFlat)}");
            if (d.mpFlat > 0.5f) parts.Add($"法 +{Mathf.RoundToInt(d.mpFlat)}");
            if (d.critBonus > 0.001f) parts.Add($"暴 +{Mathf.RoundToInt(d.critBonus * 100f)}%");
            return parts.Count > 0 ? string.Join(" · ", parts) : (string.IsNullOrEmpty(d.desc) ? "行者器物" : d.desc);
        }

        static Texture2D GetV3SlotIcon(ItemType t)
        {
            switch (t)
            {
                case ItemType.Weapon: return Ui3ACanvasFactory.V3IconSweep;
                case ItemType.Armor: return Ui3ACanvasFactory.V3IconBell;
                case ItemType.Bracer: return Ui3ACanvasFactory.V3IconDash;
                default: return Ui3ACanvasFactory.V3IconBind;
            }
        }

        // 行囊 / 神通 / 游记 刷新实现在 NineHeavenUnifiedHubUI.EditorialPages.cs 中

        // ═════════════════════════════════════════════════════════════════
        //  设置页（V3.1 极简高定无框版 · 4 子页签）
        // ═════════════════════════════════════════════════════════════════

        void SwitchSettingsSubTab(int idx)
        {
            settingsSubTab = Mathf.Clamp(idx, 0, 3);
            for (int i = 0; i < 4; i++)
            {
                bool act = (i == settingsSubTab);
                subTabTexts[i].color = act ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
                subTabLines[i].enabled = act;
                subPages[i].gameObject.SetActive(act);
            }
            SyncSettingsControls();
            RefreshSettingsTelemetry();
        }

        void SyncSettingsControls()
        {
            GameSettingsManager.EnsureLoaded();
            int qOrderIdx = 3;
            for (int i = 0; i < GameSettingsManager.QualityOrderLowToUltra.Length; i++)
                if (GameSettingsManager.QualityOrderLowToUltra[i] == GameSettingsManager.QualityPreset) { qOrderIdx = i; break; }

            if (valQualityTxt != null)
                valQualityTxt.text = GameSettingsManager.GetQualityPresetLabel(GameSettingsManager.QualityPreset);
            for (int i = 0; i < qualitySegs.Length; i++)
                if (qualitySegs[i] != null) qualitySegs[i].color = (i == qOrderIdx) ? Ui3ACanvasFactory.PureWhite : new Color(1f, 1f, 1f, 0.16f);

            bool msaaOn = GameSettingsManager.Msaa4xEnabled;
            if (valMsaaTxt != null) valMsaaTxt.text = msaaOn ? "开启 (4× MSAA)" : "关闭 (性能优先)";
            if (msaaSegs[0] != null) msaaSegs[0].color = !msaaOn ? Ui3ACanvasFactory.PureWhite : new Color(1f, 1f, 1f, 0.16f);
            if (msaaSegs[1] != null) msaaSegs[1].color = msaaOn ? Ui3ACanvasFactory.PureWhite : new Color(1f, 1f, 1f, 0.16f);

            int shIdx = (int)GameSettingsManager.ShadowTier;
            if (valShadowTxt != null) valShadowTxt.text = GameSettingsManager.GetShadowTierLabel(GameSettingsManager.ShadowTier);
            for (int i = 0; i < shadowSegs.Length; i++)
                if (shadowSegs[i] != null) shadowSegs[i].color = (i == shIdx) ? Ui3ACanvasFactory.PureWhite : new Color(1f, 1f, 1f, 0.16f);

            int cap = GameSettingsManager.TargetFrameRateCap;
            if (valFpsTxt != null) valFpsTxt.text = cap <= 0 ? "无上限" : $"{cap} FPS";
            for (int i = 0; i < 5; i++)
                if (fpsSegs[i] != null) fpsSegs[i].color = (GameSettingsManager.SupportedFpsCaps[i] == cap) ? Ui3ACanvasFactory.PureWhite : new Color(1f, 1f, 1f, 0.16f);

            bool vs = GameSettingsManager.VSyncEnabled;
            if (valVsyncTxt != null) valVsyncTxt.text = vs ? "开启" : "关闭";
            if (vsyncSegs[0] != null) vsyncSegs[0].color = !vs ? Ui3ACanvasFactory.PureWhite : new Color(1f, 1f, 1f, 0.16f);
            if (vsyncSegs[1] != null) vsyncSegs[1].color = vs ? Ui3ACanvasFactory.PureWhite : new Color(1f, 1f, 1f, 0.16f);

            // 更新右侧详览区文案
            if (inspectorTitleTxt != null)
            {
                switch (GameSettingsManager.QualityPreset)
                {
                    case GraphicsQualityPreset.CinemaNative:
                        inspectorTitleTxt.text = "电影原画 · 原生 1.0×";
                        inspectorDescTxt.text = "以 100% 原生分辨率全精度渲染九重天古建石雕、毛发与体积云海，配 4× MSAA 与四级高精阴影呈现最锐利的无损表现。";
                        inspectorMetaTxt.text = "渲染缩放：1.00× 原生　｜　推荐：中高端独显 / 拍照留影";
                        break;
                    case GraphicsQualityPreset.HighRefreshBalanced:
                        inspectorTitleTxt.text = "高画质 · FSR 0.85×";
                        inspectorDescTxt.text = "以 85% 分辨率结合 URP 14 原生 AMD FSR 1.0 空间超分与自适应锐化，在保留古建纹理的同时稳定冲击 90–120 FPS。";
                        inspectorMetaTxt.text = "预估帧率增益：+28%　｜　推荐：120Hz / 144Hz 屏幕默认首选";
                        break;
                    case GraphicsQualityPreset.CompetitiveUltraFps:
                        inspectorTitleTxt.text = "中画质 · FSR 0.75×";
                        inspectorDescTxt.text = "以 75% 渲染缩放搭配 AMD FSR 1.0 锐化与双级轻量阴影，全力释放帧率，适合高难度 Boss 极限弹反。";
                        inspectorMetaTxt.text = "预估帧率增益：+48%　｜　推荐：主流笔电 / 冲 144 FPS+";
                        break;
                    default:
                        inspectorTitleTxt.text = "低画质 · FSR 0.65×";
                        inspectorDescTxt.text = "以 65% 渲染缩放搭配 AMD FSR 1.0 锐化与精简阴影距离，大幅降低显存与着色器压力，老旧设备亦可流畅畅游九重天。";
                        inspectorMetaTxt.text = "预估帧率增益：+72%　｜　推荐：核显 / 轻量集显设备";
                        break;
                }
            }

            suppressCallbacks = true;
            if (slMaster != null) slMaster.value = GameSettingsManager.MasterVolume;
            if (slBgm != null) slBgm.value = GameSettingsManager.BgmVolume;
            if (slSfx != null) slSfx.value = GameSettingsManager.SfxVolume;
            if (slVoice != null) slVoice.value = GameSettingsManager.VoiceVolume;
            if (slAmbient != null) slAmbient.value = GameSettingsManager.AmbientVolume;
            if (slSens != null) slSens.value = GameSettingsManager.MouseSensitivityScale;
            if (slRumble != null) slRumble.value = GameSettingsManager.GamepadRumbleIntensity;
            suppressCallbacks = false;

            if (txtMaster != null) txtMaster.text = Mathf.RoundToInt(GameSettingsManager.MasterVolume * 100f) + "%";
            if (txtBgm != null) txtBgm.text = Mathf.RoundToInt(GameSettingsManager.BgmVolume * 100f) + "%";
            if (txtSfx != null) txtSfx.text = Mathf.RoundToInt(GameSettingsManager.SfxVolume * 100f) + "%";
            if (txtVoice != null) txtVoice.text = Mathf.RoundToInt(GameSettingsManager.VoiceVolume * 100f) + "%";
            if (txtAmbient != null) txtAmbient.text = Mathf.RoundToInt(GameSettingsManager.AmbientVolume * 100f) + "%";
            if (txtSens != null) txtSens.text = GameSettingsManager.MouseSensitivityScale.ToString("0.00") + "×";
            if (txtRumble != null) txtRumble.text = Mathf.RoundToInt(GameSettingsManager.GamepadRumbleIntensity * 100f) + "%";
            if (txtDmgNumToggle != null) txtDmgNumToggle.text = GameSettingsManager.ShowFloatingDamageNumbers ? "战斗伤害飘字：开" : "战斗伤害飘字：关";

            RefreshKeybindGlyphs();
        }

        void RefreshSettingsTelemetry()
        {
            if (settingsTelemetryTxt == null) return;
            float scale = GameSettingsManager.ActiveRenderScale;
            string fsr = GameSettingsManager.QualityPreset != GraphicsQualityPreset.CinemaNative ? "AMD FSR 1.0" : "原生渲染";
            string msaa = GameSettingsManager.Msaa4xEnabled ? "4× MSAA" : "MSAA 关";
            settingsTelemetryTxt.text = $"{Mathf.RoundToInt(smoothedFps)} FPS   ·   {Mathf.RoundToInt(scale * 100f)}% {fsr}   ·   {msaa}";
        }

        void RefreshKeybindGlyphs()
        {
            bool pad = InputPromptAdapter.IsGamepadActive;
            string[] pills =
            {
                InputPromptAdapter.GetGlyph(GamePromptAction.NavigateHorizontal),
                InputPromptAdapter.GetGlyph(GamePromptAction.LightAttack),
                InputPromptAdapter.GetGlyph(GamePromptAction.HeavyRuyiCharge),
                pad ? "(←/↑/→ 十字键)" : "[F1/F2/F3 · N]",
                pad ? "(LT+RB 长按)" : "[左Ctrl 长按]",
                pad ? "(短按 LB)" : "[U / 1]",
                pad ? "(R3 / 右摇杆切)" : "[中键/Tab · 侧键]",
                InputPromptAdapter.GetGlyph(GamePromptAction.Dodge),
                InputPromptAdapter.GetGlyph(GamePromptAction.CloudSomersault),
                InputPromptAdapter.GetGlyph(GamePromptAction.Talisman),
                InputPromptAdapter.GetGlyph(GamePromptAction.InteractOrExecute),
                InputPromptAdapter.GetGlyph(GamePromptAction.Cancel)
            };
            for (int i = 0; i < pills.Length && i < keybindPillTxts.Length; i++)
                if (keybindPillTxts[i] != null) keybindPillTxts[i].text = pills[i];
        }

        // ═════════════════════════════════════════════════════════════════
        //  UGUI 一次性构建（V3.1 东方极简高定版式）
        // ═════════════════════════════════════════════════════════════════

        void EnsureUgui()
        {
            if (hubCanvas != null) return;
            hubCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_UnifiedHubCanvas",
                Ui3ACanvasFactory.SortMainMenu + 25, interactive: true, out hubGroup);
            hubGroup.alpha = 0f;
            hubCanvas.enabled = false;

            // 1. 暗绢山水全屏底（非披挂页启用）
            silkBackdropRaw = Ui3ACanvasFactory.CreateRawImage(hubCanvas.transform, "V3SilkBackdrop",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                Ui3ACanvasFactory.V3SilkBackdrop, new Color(0.92f, 0.92f, 0.94f, 0.98f), raycast: true);

        // 2. 披挂页左右丝滑渐隐暗幕（中央无硬边留白给实时 3D 真猴哥！）
            var leftGradSpr = BuildHorizontalFadeSprite(leftToRight: true);
            var rightGradSpr = BuildHorizontalFadeSprite(leftToRight: false);
            attireSplitLeftGrad = Ui3ACanvasFactory.CreateImage(hubCanvas.transform, "AttireLeftCurtain",
                new Vector2(0f, 0f), new Vector2(0.36f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.035f, 0.040f, 0.048f, 0.92f), leftGradSpr, null, raycast: false);
            attireSplitRightGrad = Ui3ACanvasFactory.CreateImage(hubCanvas.transform, "AttireRightCurtain",
                new Vector2(0.60f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero,
                new Color(0.035f, 0.040f, 0.048f, 0.92f), rightGradSpr, null, raycast: false);

            // 3. 顶部全宽 5 栏导航 + 底部操作栏
            BuildTopAndBottomBars(hubCanvas.transform);

            // 4. 构建 5 个分页内容
            for (int i = 0; i < 5; i++)
            {
                tabPages[i] = Ui3ACanvasFactory.CreateRect(hubCanvas.transform, "TabPage_" + i,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                tabPages[i].gameObject.SetActive(false);
            }

            BuildAttirePage(tabPages[0]);
            BuildBagPage(tabPages[1]);
            BuildSkillsPage(tabPages[2]);
            BuildJournalPage(tabPages[3]);
            BuildSettingsPage(tabPages[4]);
        }

        static Sprite BuildHorizontalFadeSprite(bool leftToRight)
        {
            var tex = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 128; x++)
            {
                float u = x / 127f;
                float t = leftToRight ? u : (1f - u);
                // 外侧 62% 稳固暗底，内侧 38% 平滑消融至 0，无任何竖直硬边
                float a = t <= 0.58f ? 1f : Mathf.Pow(Mathf.Clamp01(1f - (t - 0.58f) / 0.42f), 1.45f);
                tex.SetPixel(x, 0, new Color(1f, 1f, 1f, a));
            }
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0f, 0f, 128f, 1f), new Vector2(0.5f, 0.5f), 100f);
        }

        void BuildTopAndBottomBars(Transform root)
        {
            Ui3ACanvasFactory.CreateImage(root, "TopBarShade",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 114f), new Color(0.03f, 0.035f, 0.042f, 0.84f));

            topZoneText = Ui3ACanvasFactory.CreateText(root, "TopZone",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(88f, -62f), new Vector2(360f, 26f), "第一重 · 悬阶松盘",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

            topEssenceText = Ui3ACanvasFactory.CreateText(root, "TopEssence",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-88f, -62f), new Vector2(260f, 26f), "灵蕴   0",
                Ui3ACanvasFactory.SansMediumFont, 16, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleRight, addShadow: false);

            float spacing = 166f;
            float startX = -(4 * spacing) * 0.5f;
            for (int i = 0; i < 5; i++)
            {
                int captured = i;
                var rt = Ui3ACanvasFactory.CreateRect(root, "TopTab_" + i,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(startX + i * spacing, -62f), new Vector2(138f, 52f));
                var hit = rt.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                var btn = rt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SwitchTab((UnifiedHubTab)captured));

                var lbl = Ui3ACanvasFactory.CreateText(rt, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, TopTabNames[i], Ui3ACanvasFactory.SerifBoldFont, 22,
                    Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleCenter, addShadow: false);
                var line = Ui3ACanvasFactory.CreateImage(rt, "Underline",
                    new Vector2(0.18f, 0f), new Vector2(0.82f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, -12f), new Vector2(0f, 2f), Ui3ACanvasFactory.PureWhite);
                var dot = Ui3ACanvasFactory.CreateImage(rt, "Dot",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, -19f), new Vector2(4f, 4f), Ui3ACanvasFactory.CinnabarAccent);

                topTabBtns[i] = btn;
                topTabLabels[i] = lbl;
                topTabLines[i] = line;
                topTabDots[i] = dot;
            }

            Ui3ACanvasFactory.CreateHairline(root, "TopRule",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -112f), new Vector2(-168f, 1f), Ui3ACanvasFactory.HairlineFaint);

            // 底部全宽操作栏
            Ui3ACanvasFactory.CreateImage(root, "BottomBarShade",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 78f), new Color(0.03f, 0.035f, 0.042f, 0.84f));
            Ui3ACanvasFactory.CreateHairline(root, "BottomRule",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 78f), new Vector2(-168f, 1f), Ui3ACanvasFactory.HairlineFaint);

            bottomLeftHint = Ui3ACanvasFactory.CreateText(root, "BottomLeftHint",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                new Vector2(88f, 40f), new Vector2(1100f, 28f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

            var closeBtnRt = Ui3ACanvasFactory.CreateRect(root, "BottomCloseBtn",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.5f),
                new Vector2(-88f, 40f), new Vector2(220f, 36f));
            var closeHit = closeBtnRt.gameObject.AddComponent<Image>();
            closeHit.color = new Color(0f, 0f, 0f, 0f);
            var closeBtn = closeBtnRt.gameObject.AddComponent<Button>();
            closeBtn.onClick.AddListener(Close);
            bottomRightHint = Ui3ACanvasFactory.CreateText(closeBtnRt, "BottomRightHint",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, "[Esc]  返回九霄",
                Ui3ACanvasFactory.SansMediumFont, 16, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleRight, addShadow: false);
        }

        void BuildAttirePage(RectTransform page)
        {
            Ui3ACanvasFactory.CreateText(page, "LeftSub",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(92f, -154f), new Vector2(300f, 24f), "披 挂 与 器 物（点选实时换装）",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

            for (int i = 0; i < AttireSlots.Length; i++)
            {
                int captured = i;
                float ry = -200f - i * 114f;
                var rowBg = Ui3ACanvasFactory.CreateImage(page, "AttireRow_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(78f, ry), new Vector2(368f, 98f), new Color(0f, 0f, 0f, 0f), raycast: true);
                var btn = rowBg.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => OpenSwapDrawerForSlot(captured));

                var rowTrig = rowBg.gameObject.AddComponent<EventTrigger>();
                var enterEv = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enterEv.callback.AddListener(_ =>
                {
                    if (!swapDrawerOpen && selectedAttireSlot != captured)
                    {
                        selectedAttireSlot = captured;
                        ApplySlotCameraTarget(captured, snapImmediate: false);
                        RefreshAttirePage();
                    }
                });
                rowTrig.triggers.Add(enterEv);

                var bar = Ui3ACanvasFactory.CreateImage(rowBg.transform, "AccentBar",
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);

                var slotBox = Ui3ACanvasFactory.CreateImage(rowBg.transform, "IconBox",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(14f, 0f), new Vector2(74f, 74f), Ui3ACanvasFactory.ObsidianSlot);
                Ui3ACanvasFactory.CreateBorderFrame(slotBox.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
                var raw = Ui3ACanvasFactory.CreateRawImage(slotBox.transform, "Icon",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(52f, 52f), null, Color.white);

                Ui3ACanvasFactory.CreateText(rowBg.transform, "Cat",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(104f, -10f), new Vector2(-116f, 20f), AttireSlots[i].Category,
                    Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

                var nm = Ui3ACanvasFactory.CreateText(rowBg.transform, "Name",
                    new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(104f, -2f), new Vector2(-116f, 28f), "",
                    Ui3ACanvasFactory.SerifBoldFont, 21, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

                var sub = Ui3ACanvasFactory.CreateText(rowBg.transform, "Sub",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(104f, 10f), new Vector2(-116f, 20f), "",
                    Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);

                attireRowBgs[i] = rowBg;
                attireRowBars[i] = bar;
                attireSlotIcons[i] = raw;
                attireSlotNames[i] = nm;
                attireSlotSubs[i] = sub;
            }

            // 中央底部 360° 检视微提示
            orbitHintTxt = Ui3ACanvasFactory.CreateText(page, "OrbitHint",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-40f, 96f), new Vector2(560f, 26f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter);

            // 实时换装浮动抽屉（紧挨左列，不遮挡中央悟空）
            swapDrawerRoot = Ui3ACanvasFactory.CreateRect(page, "SwapDrawer",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(462f, -200f), new Vector2(340f, 520f));
            var dBg = Ui3ACanvasFactory.CreateImage(swapDrawerRoot, "Bg", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.04f, 0.045f, 0.055f, 0.95f), raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(dBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            swapDrawerTitle = Ui3ACanvasFactory.CreateText(swapDrawerRoot, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -14f), new Vector2(-32f, 28f), "实时试穿",
                Ui3ACanvasFactory.SerifBoldFont, 19, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
            swapDrawerRoot.gameObject.SetActive(false);

            // 右侧：宋版极简「行者根基」面板
            var rightCol = Ui3ACanvasFactory.CreateRect(page, "RightStatsCol",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-88f, -168f), new Vector2(492f, 760f));

            Ui3ACanvasFactory.CreateV3TinySeal(rightCol, "RealmSeal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -6f), 30f, "壹", out statsRealmSealTxt);
            Ui3ACanvasFactory.CreateText(rightCol, "Heading",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, 0f), new Vector2(-120f, 42f), "行  者  根  基",
                Ui3ACanvasFactory.SerifBoldFont, 30, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
            statsLevelTxt = Ui3ACanvasFactory.CreateText(rightCol, "Lvl",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -8f), new Vector2(110f, 28f), "Lv. 1",
                Ui3ACanvasFactory.SansMediumFont, 18, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleRight, addShadow: false);
            Ui3ACanvasFactory.CreateHairline(rightCol, "HLine", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -54f), new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineSoft);

            BuildStatPairRow(rightCol, -86f, "生命上限", out statsHpVal, "法力上限", out statsMpVal);
            BuildStatPairRow(rightCol, -142f, "攻击增幅", out statsAtkVal, "暴击几率", out statsCritVal);
            BuildStatPairRow(rightCol, -198f, "套装阶位", out statsSetVal, "累计伏妖", out statsKillVal);

            detailTitleTxt = Ui3ACanvasFactory.CreateText(rightCol, "DetailTitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -296f), new Vector2(0f, 34f), "",
                Ui3ACanvasFactory.SerifBoldFont, 24, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
            Ui3ACanvasFactory.CreateHairline(rightCol, "DLine", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -338f), new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineSoft);
            detailBodyTxt = Ui3ACanvasFactory.CreateText(rightCol, "DetailBody",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -356f), new Vector2(0f, 108f), "",
                Ui3ACanvasFactory.SansMediumFont, 16, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            Ui3ACanvasFactory.CreateImage(rightCol, "PerkBar",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -480f), new Vector2(3f, 58f), Ui3ACanvasFactory.CinnabarAccent);
            detailPerkTitleTxt = Ui3ACanvasFactory.CreateText(rightCol, "PerkTitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -478f), new Vector2(-16f, 26f), "",
                Ui3ACanvasFactory.SerifBoldFont, 18, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
            detailPerkBodyTxt = Ui3ACanvasFactory.CreateText(rightCol, "PerkBody",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -508f), new Vector2(-16f, 44f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.StoneGrey, TextAnchor.UpperLeft, addShadow: false, wrap: true);
        }

        void BuildStatPairRow(RectTransform parent, float y, string l1, out Text v1, string l2, out Text v2)
        {
            Ui3ACanvasFactory.CreateText(parent, "L1", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(0f, y), new Vector2(120f, 26f), l1, Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);
            v1 = Ui3ACanvasFactory.CreateText(parent, "V1", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1f, 0.5f),
                new Vector2(226f, y), new Vector2(130f, 26f), "0", Ui3ACanvasFactory.SansMediumFont, 19, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleRight, addShadow: false);
            Ui3ACanvasFactory.CreateText(parent, "L2", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(264f, y), new Vector2(120f, 26f), l2, Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);
            v2 = Ui3ACanvasFactory.CreateText(parent, "V2", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(0f, y), new Vector2(130f, 26f), "0", Ui3ACanvasFactory.SansMediumFont, 19, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleRight, addShadow: false);
            Ui3ACanvasFactory.CreateHairline(parent, "RowLine", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y - 28f), new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineFaint);
        }

        // BuildBagPage / BuildSkillsPage / BuildJournalPage 原生 V3.1 实现位于 NineHeavenUnifiedHubUI.EditorialPages.cs

        void BuildSettingsPage(RectTransform page)
        {
            // 二级子导航
            float sx = 92f;
            for (int i = 0; i < 4; i++)
            {
                int captured = i;
                var rt = Ui3ACanvasFactory.CreateRect(page, "SubTab_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(sx, -156f), new Vector2(120f, 32f));
                var hit = rt.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                var btn = rt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SwitchSettingsSubTab(captured));
                subTabTexts[i] = Ui3ACanvasFactory.CreateText(rt, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, SettingsSubTabNames[i], Ui3ACanvasFactory.SansMediumFont, 16,
                    Ui3ACanvasFactory.DimGrey, TextAnchor.MiddleLeft, addShadow: false);
                subTabLines[i] = Ui3ACanvasFactory.CreateImage(rt, "Line",
                    new Vector2(0f, 0f), new Vector2(0.75f, 0f), new Vector2(0f, 0f),
                    new Vector2(0f, -4f), new Vector2(0f, 1.5f), Ui3ACanvasFactory.PureWhite);
                sx += 144f;
            }

            settingsTelemetryTxt = Ui3ACanvasFactory.CreateText(page, "Telemetry",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-88f, -156f), new Vector2(560f, 26f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleRight, addShadow: false);

            for (int i = 0; i < 4; i++)
            {
                subPages[i] = Ui3ACanvasFactory.CreateRect(page, "SettingsSub_" + i,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                subPages[i].gameObject.SetActive(false);
            }

            // ── 子页 0：画质与超分（左无框切档行：画质四档 / 4× MSAA / 阴影四档 / 帧率 / VSync + 右实景参考卡）──
            BuildV3StepperRow(subPages[0], -220f, "画质与超分预设（低/中/高/原画）", true, out valQualityTxt, qualitySegs,
                () => StepQuality(-1), () => StepQuality(1));
            BuildV3StepperRow(subPages[0], -302f, "多重采样抗锯齿 (4× MSAA)", false, out valMsaaTxt, msaaSegs,
                ToggleMsaa4x, ToggleMsaa4x);
            BuildV3StepperRow(subPages[0], -384f, "阴影精度与视距档位", false, out valShadowTxt, shadowSegs,
                () => StepShadow(-1), () => StepShadow(1));
            BuildV3StepperRow(subPages[0], -466f, "帧率上限", false, out valFpsTxt, fpsSegs,
                () => StepFps(-1), () => StepFps(1));
            BuildV3StepperRow(subPages[0], -548f, "垂直同步 (VSync)", false, out valVsyncTxt, vsyncSegs,
                ToggleVsync, ToggleVsync);

            // 右栏：16:9 昆仑古阙实景参考卡 + 思源宋体详览
            var cardRaw = Ui3ACanvasFactory.CreateRawImage(subPages[0], "PreviewCard",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-88f, -220f), new Vector2(696f, 392f), Ui3ACanvasFactory.V3SettingsPreview, Color.white);
            Ui3ACanvasFactory.CreateBorderFrame(cardRaw.transform, Ui3ACanvasFactory.HairlineSoft, 1f);

            inspectorTitleTxt = Ui3ACanvasFactory.CreateText(subPages[0], "InspTitle",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-88f, -642f), new Vector2(696f, 36f), "",
                Ui3ACanvasFactory.SerifBoldFont, 28, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
            Ui3ACanvasFactory.CreateHairline(subPages[0], "InspLine",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-88f, -686f), new Vector2(696f, 1f), Ui3ACanvasFactory.HairlineFaint);
            inspectorDescTxt = Ui3ACanvasFactory.CreateText(subPages[0], "InspDesc",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-88f, -704f), new Vector2(696f, 108f), "",
                Ui3ACanvasFactory.SansMediumFont, 16, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);
            inspectorMetaTxt = Ui3ACanvasFactory.CreateText(subPages[0], "InspMeta",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-88f, -830f), new Vector2(696f, 30f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

            // ── 子页 1：声景与配音（主音量 / 音乐 / 配音 / 音效 / 环境 5 路独立滑块） ──
            slMaster = BuildV3SliderRow(subPages[1], -220f, "主音量", 0f, 1f, out txtMaster, v => { if (!suppressCallbacks) { GameSettingsManager.SetMasterVolume(v); SyncSettingsControls(); } });
            slBgm = BuildV3SliderRow(subPages[1], -302f, "背景音乐（14 轨双轨自适应）", 0f, 1f, out txtBgm, v => { if (!suppressCallbacks) { GameSettingsManager.SetBgmVolume(v); SyncSettingsControls(); } });
            slVoice = BuildV3SliderRow(subPages[1], -384f, "角色与剧情配音", 0f, 1f, out txtVoice, v => { if (!suppressCallbacks) { GameSettingsManager.SetVoiceVolume(v); SyncSettingsControls(); } });
            slSfx = BuildV3SliderRow(subPages[1], -466f, "战斗打击、UI Foley 与地表脚步", 0f, 1f, out txtSfx, v => { if (!suppressCallbacks) { GameSettingsManager.SetSfxVolume(v); SyncSettingsControls(); } });
            slAmbient = BuildV3SliderRow(subPages[1], -548f, "九重天山川环境音景", 0f, 1f, out txtAmbient, v => { if (!suppressCallbacks) { GameSettingsManager.SetAmbientVolume(v); SyncSettingsControls(); } });
            CreateV3ActionButton(subPages[1], new Vector2(-620f, -200f), new Vector2(240f, 48f), "试听青铜钟鸣", false,
                () => Sfx.UiShrineIncenseBell());

            // ── 子页 2：操控与键位（灵敏度 + 原生 XInput 双马达震动 + 伤害飘字开关 + 12 项完整键位） ──
            slSens = BuildV3SliderRow(subPages[2], -210f, "鼠标视角灵敏度", 0.4f, 2.2f, out txtSens, v => { if (!suppressCallbacks) { GameSettingsManager.SetMouseSensitivityScale(v); SyncSettingsControls(); } });
            slRumble = BuildV3SliderRow(subPages[2], -288f, "手柄双马达震动强度 (XInput)", 0f, 1f, out txtRumble, v => { if (!suppressCallbacks) { GameSettingsManager.SetGamepadRumbleIntensity(v); SyncSettingsControls(); } });

            // 右上两个极简快捷操作钮：伤害飘字开关 + 手柄试震
            var dmgBtnBg = Ui3ACanvasFactory.CreateImage(subPages[2], "BtnToggleDmgNums",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(1080f, -218f), new Vector2(340f, 52f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(dmgBtnBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            txtDmgNumToggle = Ui3ACanvasFactory.CreateText(dmgBtnBg.transform, "Lbl", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "战斗伤害飘字：开", Ui3ACanvasFactory.SerifBoldFont, 18,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);
            var dmgBtn = dmgBtnBg.gameObject.AddComponent<Button>();
            dmgBtn.targetGraphic = dmgBtnBg;
            dmgBtn.onClick.AddListener(() =>
            {
                GameSettingsManager.SetShowFloatingDamageNumbers(!GameSettingsManager.ShowFloatingDamageNumbers);
                Sfx.Unlock();
                SyncSettingsControls();
            });

            var testRumbleBg = Ui3ACanvasFactory.CreateImage(subPages[2], "BtnTestRumble",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(1444f, -218f), new Vector2(280f, 52f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(testRumbleBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateText(testRumbleBg.transform, "Lbl", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "试震手柄双马达", Ui3ACanvasFactory.SerifBoldFont, 18,
                Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleCenter, addShadow: false);
            var testRumbleBtn = testRumbleBg.gameObject.AddComponent<Button>();
            testRumbleBtn.targetGraphic = testRumbleBg;
            testRumbleBtn.onClick.AddListener(() =>
            {
                GamepadHapticsDirector.PulseSeeThrough();
                Sfx.UiShrineIncenseBell();
                Toast.Show("已下发 XInput 双马达识破试震脉冲", 1.3f);
            });

            string[] kbLabels =
            {
                "八向行进 / 筋斗云飞行", "如意棍轻击连招", "蓄势重击 / 轻击切手变招",
                "三棍势切换（劈棍 / 立棍 / 戳棍）", "移动棍花（挡箭弹矢 · 极速攒势）", "饮用仙酿葫芦（调配泡酒奇效）",
                "3A 锁敌追踪与切换目标", "缩地神行闪避（擦身识破）", "腾起 / 收起筋斗云",
                "祭起西游法宝", "交互 / 对破防 Boss 破甲处决", "总卷合卷与返回"
            };
            for (int i = 0; i < kbLabels.Length; i++)
            {
                int col = i / 6;
                int row = i % 6;
                float x = col == 0 ? 92f : 980f;
                float y = -392f - row * 68f;
                Ui3ACanvasFactory.CreateHairline(subPages[2], "KLine_" + i, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(x, y - 46f), new Vector2(820f, 1f), Ui3ACanvasFactory.HairlineFaint);
                Ui3ACanvasFactory.CreateText(subPages[2], "KDesc_" + i, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    new Vector2(x, y - 22f), new Vector2(540f, 28f), kbLabels[i], Ui3ACanvasFactory.SansMediumFont, 17, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleLeft, addShadow: false);
                keybindPillTxts[i] = Ui3ACanvasFactory.CreateText(subPages[2], "KPill_" + i, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1f, 0.5f),
                    new Vector2(x + 812f, y - 22f), new Vector2(250f, 28f), "", Ui3ACanvasFactory.SerifBoldFont, 16, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleRight, addShadow: false);
            }

            // ── 子页 3：游戏与退出（优雅承载存盘、游历指南、返回主界面与退出九霄！）──
            var gameActions = new (string title, string sub, Action act)[]
            {
                ("立即静默存盘", "将当前角色位置、装备与九重天进度写入云崖玉简", () =>
                {
                    SaveSystem.AutoSave(cachedPlayerTf);
                    Toast.Show("进度已写入云崖玉简", 1.5f);
                }),
                ("恢复默认音画设置", "重置高刷均衡 FSR 0.85×、120 FPS 与四路音量", () =>
                {
                    GameSettingsManager.ResetDefaults();
                    Sfx.Skill();
                    SyncSettingsControls();
                    Toast.Show("已恢复默认高刷画质与音画设置", 1.6f);
                }),
                ("打开游历指南", "查阅战斗节奏、如意斗意变棒与九门探索手记", () => { Close(); GuideSystem.OpenBook(); }),
                ("返回主界面", "保存当前进度并返回 60fps 活体云崖主界面", () =>
                {
                    SaveSystem.AutoSave(cachedPlayerTf);
                    Close();
                    CacheExternalRefs();
                    cachedGameFlow?.Restart();
                }),
                ("退出九霄", "保存当前进度并退出游戏", () =>
                {
                    SaveSystem.AutoSave(cachedPlayerTf);
                    Close();
                    CacheExternalRefs();
                    if (cachedGameFlow != null) cachedGameFlow.QuitGame();
                    else
                    {
#if UNITY_EDITOR
                        UnityEditor.EditorApplication.isPlaying = false;
#else
                        Application.Quit();
#endif
                    }
                }),
            };

            for (int i = 0; i < gameActions.Length; i++)
            {
                float y = -220f - i * 88f;
                var row = Ui3ACanvasFactory.CreateImage(subPages[3], "GameAct_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(92f, y), new Vector2(920f, 74f), new Color(1f, 1f, 1f, i == 0 ? 0.06f : 0.025f), raycast: true);
                Ui3ACanvasFactory.CreateHairline(row.transform, "Line", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineFaint);
                if (i == 0 || i == 4)
                    Ui3ACanvasFactory.CreateImage(row.transform, "Bar", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                        Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);

                Ui3ACanvasFactory.CreateText(row.transform, "T", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(20f, -10f), new Vector2(-40f, 28f), gameActions[i].title,
                    Ui3ACanvasFactory.SerifBoldFont, 21, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
                Ui3ACanvasFactory.CreateText(row.transform, "S", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(20f, 10f), new Vector2(-40f, 22f), gameActions[i].sub,
                    Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);

                var act = gameActions[i].act;
                var btn = row.gameObject.AddComponent<Button>();
                btn.targetGraphic = row;
                btn.onClick.AddListener(() => act());
            }
        }

        void BuildV3StepperRow(RectTransform parent, float y, string label, bool accentRow, out Text valTxt, Image[] segs, Action onPrev, Action onNext)
        {
            var row = Ui3ACanvasFactory.CreateImage(parent, "Row_" + label,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(78f, y), new Vector2(948f, 74f),
                accentRow ? Ui3ACanvasFactory.SelectedFrost : new Color(0f, 0f, 0f, 0f));
            if (accentRow)
            {
                Ui3ACanvasFactory.CreateImage(row.transform, "Bar", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);
                Ui3ACanvasFactory.CreateBorderFrame(row.transform, Ui3ACanvasFactory.HairlineFaint, 1f);
            }
            else
            {
                Ui3ACanvasFactory.CreateHairline(row.transform, "BotLine", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(-28f, 1f), Ui3ACanvasFactory.HairlineFaint);
            }

            Ui3ACanvasFactory.CreateText(row.transform, "Lbl", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(26f, 0f), new Vector2(460f, 34f), label, Ui3ACanvasFactory.SansMediumFont, 19,
                accentRow ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleLeft, addShadow: false);

            BuildArrowButton(row.transform, new Vector2(598f, 4f), "‹", onPrev);
            valTxt = Ui3ACanvasFactory.CreateText(row.transform, "Val", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(762f, 5f), new Vector2(276f, 30f), "", Ui3ACanvasFactory.SansMediumFont, 18,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);
            BuildArrowButton(row.transform, new Vector2(906f, 4f), "›", onNext);

            float totalW = 160f;
            float gap = 6f;
            float sw = (totalW - gap * (segs.Length - 1)) / segs.Length;
            float sx0 = 762f - totalW * 0.5f;
            for (int i = 0; i < segs.Length; i++)
            {
                segs[i] = Ui3ACanvasFactory.CreateImage(row.transform, "Seg_" + i,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(sx0 + i * (sw + gap), -18f), new Vector2(sw, 2.5f), Ui3ACanvasFactory.PureWhite);
            }
        }

        void BuildArrowButton(Transform parent, Vector2 pos, string glyph, Action onClick)
        {
            var rt = Ui3ACanvasFactory.CreateRect(parent, "Arrow_" + glyph,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(42f, 42f));
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { onClick?.Invoke(); Sfx.Unlock(); });
            Ui3ACanvasFactory.CreateText(rt, "G", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, glyph, Ui3ACanvasFactory.SansMediumFont, 26,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);
        }

        Slider BuildV3SliderRow(RectTransform parent, float y, string label, float min, float max, out Text valTxt, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var row = Ui3ACanvasFactory.CreateRect(parent, "SRow_" + label,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(92f, y), new Vector2(920f, 74f));
            Ui3ACanvasFactory.CreateHairline(row, "BotLine", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineFaint);
            Ui3ACanvasFactory.CreateText(row, "Lbl", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(12f, 0f), new Vector2(460f, 34f), label, Ui3ACanvasFactory.SansMediumFont, 19,
                Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleLeft, addShadow: false);

            var slRt = Ui3ACanvasFactory.CreateRect(row, "Slider",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(586f, 0f), new Vector2(246f, 24f));
            Ui3ACanvasFactory.CreateImage(slRt, "Track", new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 2.5f), new Color(1f, 1f, 1f, 0.18f));
            var fillArea = Ui3ACanvasFactory.CreateRect(slRt, "FillArea", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var fillImg = Ui3ACanvasFactory.CreateImage(fillArea, "Fill", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(0f, 2.5f), Ui3ACanvasFactory.PureWhite);
            var handleArea = Ui3ACanvasFactory.CreateRect(slRt, "HandleArea", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var handle = Ui3ACanvasFactory.CreateImage(handleArea, "DiamondHandle", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(11f, 11f), Ui3ACanvasFactory.PureWhite, raycast: true);
            handle.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);

            var sl = slRt.gameObject.AddComponent<Slider>();
            sl.minValue = min;
            sl.maxValue = max;
            sl.fillRect = fillImg.rectTransform;
            sl.handleRect = handle.rectTransform;
            sl.targetGraphic = handle;
            sl.onValueChanged.AddListener(onChanged);

            valTxt = Ui3ACanvasFactory.CreateText(row, "Val", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-8f, 0f), new Vector2(72f, 28f), "", Ui3ACanvasFactory.SansMediumFont, 16,
                Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleRight, addShadow: false);
            return sl;
        }

        void CreateV3ActionButton(RectTransform parent, Vector2 pos, Vector2 size, string label, bool primary, Action onClick)
        {
            var bg = Ui3ACanvasFactory.CreateImage(parent, "Btn_" + label,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                pos, size, primary ? Ui3ACanvasFactory.SelectedFrost : new Color(1f, 1f, 1f, 0.03f), raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(bg.transform, primary ? Ui3ACanvasFactory.HairlineBright : Ui3ACanvasFactory.HairlineSoft, 1f);
            if (primary)
                Ui3ACanvasFactory.CreateImage(bg.transform, "Accent", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);
            Ui3ACanvasFactory.CreateText(bg.transform, "Lbl", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, label, Ui3ACanvasFactory.SerifBoldFont, 19,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick?.Invoke());
        }

        void StepQuality(int delta)
        {
            var order = GameSettingsManager.QualityOrderLowToUltra;
            int idx = 3;
            for (int i = 0; i < order.Length; i++)
                if (order[i] == GameSettingsManager.QualityPreset) { idx = i; break; }
            int nextIdx = (idx + delta + order.Length) % order.Length;
            GameSettingsManager.SetQualityPreset(order[nextIdx]);
            SyncSettingsControls();
        }

        void ToggleMsaa4x()
        {
            GameSettingsManager.SetMsaa4xEnabled(!GameSettingsManager.Msaa4xEnabled);
            SyncSettingsControls();
        }

        void StepShadow(int delta)
        {
            int next = ((int)GameSettingsManager.ShadowTier + delta + 4) % 4;
            GameSettingsManager.SetShadowTier((ShadowQualityTier)next);
            SyncSettingsControls();
        }

        void StepFps(int delta)
        {
            int cur = GameSettingsManager.TargetFrameRateCap;
            int idx = 2;
            for (int i = 0; i < GameSettingsManager.SupportedFpsCaps.Length; i++)
                if (GameSettingsManager.SupportedFpsCaps[i] == cur) { idx = i; break; }
            int nextIdx = (idx + delta + GameSettingsManager.SupportedFpsCaps.Length) % GameSettingsManager.SupportedFpsCaps.Length;
            GameSettingsManager.SetVSyncEnabled(false);
            GameSettingsManager.SetTargetFrameRateCap(GameSettingsManager.SupportedFpsCaps[nextIdx]);
            SyncSettingsControls();
        }

        void ToggleVsync()
        {
            GameSettingsManager.SetVSyncEnabled(!GameSettingsManager.VSyncEnabled);
            SyncSettingsControls();
        }
    }
}
