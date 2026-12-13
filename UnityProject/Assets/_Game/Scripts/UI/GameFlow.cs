using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Zaomeng.Systems;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>
    /// 关卡流程（3A 水墨鎏金 UGUI）：目标追踪 → 击败 Boss → 胜利结算 → 重开；Esc 暂停；身陨道消。
    /// 保留 UseLegacyOnGuiFallback 旧 OnGUI 应急开关，默认全走统一 UGUI（支持键鼠与 Xbox/PS 手柄三端操控）。
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        public Damageable player;
        public TravelEnemyAI boss;

        public enum Phase { Playing, Victory, Paused, Defeat }
        public Phase State { get; private set; } = Phase.Playing;

        public static bool IsModalOpen { get; private set; }
        public static bool IsPausedModal { get; private set; }
        public static string CurrentObjectiveText { get; private set; } = "登上九重金顶 · 击败守关妖王";

        float startTime;
        float endTime;
        bool initialized;

        [Header("配色")]
        public Color gold = new Color(0.95f, 0.78f, 0.32f);
        public new Color light = new Color(0.96f, 0.93f, 0.86f);
        public Color dim = new Color(0.6f, 0.56f, 0.5f);

        static readonly string[] PauseBtnLabels = { "继 续 游 戏", "立 即 存 盘", "影 集 典 藏", "系 统 设 置", "游 历 指 南", "返 回 主 界 面", "退 出 游 戏" };
        bool loggedLayout;
        SkillHUD skillHud;
        InventoryUI invUi;
        Alchemy alchemy;
        Transform playerTransform;
        PlayerRespawn defeatedPlayer;
        bool fellFromRoute;
        float defeatAnim;

        // ─── 3A UGUI 运行时状态（暂停 / 陨落 / 胜利三态共享单画布）───
        Canvas modalCanvas;
        CanvasGroup modalGroup;
        Image backdropImg;
        RectTransform pausePanel;
        RectTransform defeatPanel;
        RectTransform victoryPanel;
        Material pauseCardMat;
        Material defeatBandMat;
        Material victoryCardMat;

        Image[] pauseBtnBgs;
        Text[] pauseBtnTexts;
        Text pauseSubText;
        Text pauseStatText;
        Text pauseFooterPrompt;
        int pauseSelectedIdx;

        Text defeatSubText;
        Image[] defeatBtnBgs;
        Text[] defeatBtnTexts;
        int defeatSelectedIdx;

        Text victoryTitleText;
        Text victoryBodyText;
        Image[] victoryBtnBgs;
        Text[] victoryBtnTexts;
        int victorySelectedIdx;

        float navCooldown;
        Phase lastSyncedUguiPhase = Phase.Playing;

        void Awake()
        {
            IsModalOpen = false;
            IsPausedModal = false;
            CurrentObjectiveText = "登上九重金顶 · 击败守关妖王";
        }

        void Start()
        {
            startTime = Time.time;
            if (boss != null && boss.Health != null) boss.Health.Died += OnBossDied;
            if (player != null) playerTransform = player.transform;
            else
            {
                var pGo = GameObject.Find("Player");
                if (pGo != null) playerTransform = pGo.transform;
            }
            CacheModalSiblings();
            initialized = true;
        }

        void CacheModalSiblings()
        {
            if (invUi == null) invUi = FindObjectOfType<InventoryUI>();
            if (skillHud == null) skillHud = FindObjectOfType<SkillHUD>();
            if (alchemy == null) alchemy = FindObjectOfType<Alchemy>();
        }

        void OnDestroy()
        {
            IsModalOpen = false;
            IsPausedModal = false;
            if (boss != null && boss.Health != null) boss.Health.Died -= OnBossDied;
            Time.timeScale = 1f;
            Ui3ACanvasFactory.SafeDestroyMaterial(ref pauseCardMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref defeatBandMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref victoryCardMat);
            modalCanvas = null;
            modalGroup = null;
        }

        void OnBossDied(DamageInfo info)
        {
            if (State != Phase.Playing) return;
            Sfx.PlayStinger(Sfx.StingerBossVictory, 0.78f);
            State = Phase.Victory;
            IsModalOpen = true;
            IsPausedModal = false;
            victorySelectedIdx = 0;
            endTime = Time.time;
            Time.timeScale = 1f;
            CacheModalSiblings();
            if (invUi != null && invUi.IsOpen) invUi.Close();
            if (skillHud != null && skillHud.IsOpen) skillHud.Close();
            InkGoldUI.SyncCursorState();
            Progress.RecordClear(endTime - startTime);
            SaveSystem.AutoSave();
            CurrentObjectiveText = "目标完成 · 妖王伏诛";
            RefreshVictoryUguiContent();
            SyncUguiVisibility();
            Debug.Log("[Flow] 胜利！用时 " + (endTime - startTime).ToString("0.0") + "s");
        }

        void Update()
        {
            if (!initialized) return;
            if (MainMenu.IsOpen)
            {
                if (modalGroup != null && modalGroup.alpha > 0.001f) SetUguiHidden();
                return;
            }
            if (State == Phase.Playing && !InkGoldUI.ShouldPauseWorld) Progress.AddPlayTime(Time.unscaledDeltaTime);

            if (State != Phase.Playing)
                InkGoldUI.SyncCursorState();

            if (boss != null && State == Phase.Playing)
            {
                bool down = boss.Health != null && !boss.Health.IsAlive;
                if (down)
                {
                    CurrentObjectiveText = "目标完成 · 妖王伏诛";
                }
                else
                {
                    if (playerTransform == null && player != null) playerTransform = player.transform;
                    float d = playerTransform != null ? Vector3.Distance(playerTransform.position, boss.transform.position) : 999f;
                    string bossName = boss != null ? boss.ResolvedDisplayName : TravelEnemyAI.DefaultBossName;
                    CurrentObjectiveText = d <= 26f ? $"妖王现世 · 击败 {bossName}" : $"登上九重金顶 · 击败{bossName}";
                }
            }

            if ((Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton7)) && (State == Phase.Playing || State == Phase.Paused))
            {
                if (Time.frameCount == NineHeavenUnifiedHubUI.LastToggleFrame)
                    return;
                if (NineHeavenUnifiedHubUI.IsOpen)
                {
                    NineHeavenUnifiedHubUI.Instance.Close();
                    return;
                }
                if (TryCloseOtherModalsBeforePause())
                    return;

                if (State == Phase.Playing) Pause();
                else Resume();
            }

            if (State == Phase.Playing && boss != null && boss.Health != null && !boss.Health.IsAlive && endTime <= 0f)
                OnBossDied(default);

            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback)
                TickUguiModals();
            else if (modalGroup != null && modalGroup.alpha > 0.001f)
                SetUguiHidden();
        }

        bool TryCloseOtherModalsBeforePause()
        {
            if (InkGoldUI.TryCloseTopExternalModal())
                return true;
            if (GuideSystem.IsOpen)
            {
                GuideSystem.Close();
                return true;
            }
            if (LoreReaderUI.IsOpen)
            {
                LoreReaderUI.Close();
                return true;
            }
            if (Alchemy.IsOpen)
            {
                CacheModalSiblings();
                if (alchemy != null) alchemy.Close();
                return true;
            }
            CacheModalSiblings();
            if (invUi != null && invUi.IsOpen)
            {
                invUi.Close();
                return true;
            }
            if (skillHud != null && skillHud.IsOpen)
            {
                skillHud.Close();
                if (State == Phase.Paused) Resume();
                return true;
            }
            return false;
        }

        internal bool ShowDefeat(PlayerRespawn respawn, bool fell)
        {
            if (State != Phase.Playing) return false;
            defeatedPlayer = respawn;
            fellFromRoute = fell;
            State = Phase.Defeat;
            defeatAnim = 0f;
            defeatSelectedIdx = 0;
            IsModalOpen = true;
            IsPausedModal = false;
            CacheModalSiblings();
            if (invUi && invUi.IsOpen) invUi.Close();
            if (skillHud && skillHud.IsOpen) skillHud.Close();
            Time.timeScale = 0f;
            InkGoldUI.SyncCursorState();
            if (!Sfx.PlayStinger(Sfx.StingerWukongFallen, 0.78f))
                Zaomeng.Systems.Audio.NineHeavenAudioDirector.EnsureExists().PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.48f, 0.68f);
            RefreshDefeatUguiContent();
            SyncUguiVisibility();
            return true;
        }

        void RespawnAtCheckpoint()
        {
            if (State != Phase.Defeat || !defeatedPlayer) return;
            defeatedPlayer.RespawnFromDefeat();
            defeatedPlayer = null;
            Resume();
        }

        public void Pause()
        {
            State = Phase.Paused;
            IsModalOpen = true;
            IsPausedModal = true;
            pauseSelectedIdx = 0;
            Time.timeScale = 0f;
            InkGoldUI.SyncCursorState();
            // V3.1 现代 3A 架构：按 Esc 直接呼出全屏「披挂/行囊/神通/游记/设置」统一总控台并冻结世界（含实时 3D 真猴哥！）
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                SetUguiHidden();
                NineHeavenUnifiedHubUI.EnsureExists().Open(UnifiedHubTab.Attire, false);
                return;
            }
            RefreshPauseUguiContent();
            SyncUguiVisibility();
        }

        public void Resume()
        {
            State = Phase.Playing;
            IsModalOpen = false;
            IsPausedModal = false;
            if (NineHeavenUnifiedHubUI.IsOpen)
                NineHeavenUnifiedHubUI.Instance.Close();
            if (!InkGoldUI.ShouldPauseWorld) Time.timeScale = 1f;
            InkGoldUI.NotifyModalClosed();
            SyncUguiVisibility();
        }

        public void Restart()
        {
            IsModalOpen = false;
            IsPausedModal = false;
            SkillLoadout.ResetStatics();
            Time.timeScale = 1f;
            SetUguiHidden();
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else SceneManager.LoadScene(scene.name);
        }

        /// <summary>无缝路由至三幕 URP 主线指定幕次（水墨黑场加载罩 + BuildSettings 安全降级）。</summary>
        public void TransitionToAct(CampaignActId actId, bool playPreCinema = false)
        {
            IsModalOpen = false;
            IsPausedModal = false;
            Time.timeScale = 1f;
            SetUguiHidden();
            NineHeavenSceneRouter.EnsureExists().RouteToAct(actId, playPreCinema);
        }

        /// <summary>按当前所处场景自动推进至下一幕（地府 URP → T1–T2 URP → T3–T9 URP → 上篇终章大片）。</summary>
        public void TransitionToNextAct()
        {
            IsModalOpen = false;
            IsPausedModal = false;
            Time.timeScale = 1f;
            SetUguiHidden();
            NineHeavenSceneRouter.EnsureExists().RouteToNextAct();
        }

        public void QuitGame()
        {
            IsModalOpen = false;
            IsPausedModal = false;
            Time.timeScale = 1f;
            SetUguiHidden();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void ExecutePauseAction(int idx)
        {
            switch (idx)
            {
                case 0:
                    Resume();
                    break;
                case 1:
                    SaveSystem.AutoSave(playerTransform);
                    Toast.Show("进度已静默写入云崖玉简", 1.5f);
                    break;
                case 2:
                    Resume();
                    Zaomeng.Systems.Cutscene.CinematicGalleryUI.OpenGallery(0);
                    break;
                case 3:
                    Resume();
                    Zaomeng.Systems.Settings.SettingsUI.OpenPanel();
                    break;
                case 4:
                    Resume();
                    GuideSystem.OpenBook();
                    break;
                case 5:
                    SaveSystem.AutoSave(playerTransform);
                    Restart();
                    break;
                case 6:
                    SaveSystem.AutoSave(playerTransform);
                    QuitGame();
                    break;
            }
        }

        // ═════════════════════════════════════════════════════════════════
        //  3A 水墨鎏金 UGUI（暂停 / 身陨道消 / 战胜妖王）
        // ═════════════════════════════════════════════════════════════════

        void EnsureUguiBuilt()
        {
            if (modalCanvas != null) return;

            modalCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(
                null, "UI3A_GameFlowModalCanvas", Ui3ACanvasFactory.SortMainMenu - 10, interactive: true, out modalGroup);

            backdropImg = Ui3ACanvasFactory.CreateImage(
                modalCanvas.transform, "Backdrop", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.015f, 0.020f, 0.025f, 0.78f),
                Ui3ACanvasFactory.WhiteSprite, null, raycast: true);

            BuildPausePanel(modalCanvas.transform);
            BuildDefeatPanel(modalCanvas.transform);
            BuildVictoryPanel(modalCanvas.transform);
            SetUguiHidden();
        }

        void BuildPausePanel(Transform root)
        {
            pausePanel = Ui3ACanvasFactory.CreateRect(
                root, "PauseCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 676f));

            pauseCardMat = Ui3ACanvasFactory.CreateFrostedPaperMaterial(
                new Color(0.032f, 0.042f, 0.048f, 0.94f), 0.04f, 0.04f, 0.010f,
                new Color(0.88f, 0.74f, 0.42f, 0.58f));
            Ui3ACanvasFactory.CreateImage(
                pausePanel, "CardBg", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.white, Ui3ACanvasFactory.WhiteSprite, pauseCardMat, raycast: true);

            Ui3ACanvasFactory.CreateCinnabarSeal(
                pausePanel, "Seal", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(40f, -34f), 34f, "歇", out _, out _);

            Ui3ACanvasFactory.CreateText(
                pausePanel, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(0f, 54f), "暂　停",
                InkGoldUI.BrushFont, 44, Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleCenter);

            pauseSubText = Ui3ACanvasFactory.CreateText(
                pausePanel, "Sub", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -80f), new Vector2(0f, 24f), "按 Esc 返回战场 · 自动静默存盘已开启",
                InkGoldUI.SansFont, 15, Ui3ACanvasFactory.KunlunCyan, TextAnchor.MiddleCenter);

            Ui3ACanvasFactory.CreateImage(
                pausePanel, "Rule", new Vector2(0.08f, 1f), new Vector2(0.92f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -112f), new Vector2(0f, 1.5f), new Color(0.86f, 0.72f, 0.40f, 0.45f),
                Ui3ACanvasFactory.WhiteSprite, null, false);

            pauseBtnBgs = new Image[PauseBtnLabels.Length];
            pauseBtnTexts = new Text[PauseBtnLabels.Length];

            float y = -132f;
            for (int i = 0; i < PauseBtnLabels.Length; i++)
            {
                int captured = i;
                var bg = Ui3ACanvasFactory.CreateImage(
                    pausePanel, "PauseBtn_" + i, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, y), new Vector2(440f, 54f), new Color(0.08f, 0.10f, 0.12f, 0.88f),
                    Ui3ACanvasFactory.WhiteSprite, null, raycast: true);
                var btn = bg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() =>
                {
                    pauseSelectedIdx = captured;
                    ExecutePauseAction(captured);
                });

                var lbl = Ui3ACanvasFactory.CreateText(
                    bg.transform, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, PauseBtnLabels[i],
                    InkGoldUI.ScrollFont, 21, Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter);

                pauseBtnBgs[i] = bg;
                pauseBtnTexts[i] = lbl;
                y -= 66f;
            }

            pauseStatText = Ui3ACanvasFactory.CreateText(
                pausePanel, "Stat", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 44f), new Vector2(-40f, 26f), string.Empty,
                InkGoldUI.SansFont, 15, Ui3ACanvasFactory.GoldSoft, TextAnchor.MiddleCenter);

            pauseFooterPrompt = Ui3ACanvasFactory.CreateText(
                pausePanel, "FooterPrompt", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(-40f, 22f), string.Empty,
                InkGoldUI.SansFont, 13, new Color(0.70f, 0.68f, 0.62f, 0.84f), TextAnchor.MiddleCenter);
        }

        void BuildDefeatPanel(Transform root)
        {
            defeatPanel = Ui3ACanvasFactory.CreateRect(
                root, "DefeatBand", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1280f, 320f));

            defeatBandMat = Ui3ACanvasFactory.CreateInkWashMaterial(
                new Color(0.015f, 0.017f, 0.022f, 0.90f), new Color(0.76f, 0.20f, 0.16f, 0.65f), 0f);
            Ui3ACanvasFactory.CreateImage(
                defeatPanel, "BandBg", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.white, Ui3ACanvasFactory.BrushEdgeSprite, defeatBandMat, raycast: true);

            Ui3ACanvasFactory.CreateImage(
                defeatPanel, "TopRule", new Vector2(0.16f, 1f), new Vector2(0.84f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(0f, 1.8f), new Color(0.84f, 0.24f, 0.18f, 0.62f),
                Ui3ACanvasFactory.WhiteSprite, null, false);

            Ui3ACanvasFactory.CreateImage(
                defeatPanel, "BottomRule", new Vector2(0.16f, 0f), new Vector2(0.84f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 14f), new Vector2(0f, 1.5f), new Color(0.84f, 0.70f, 0.40f, 0.42f),
                Ui3ACanvasFactory.WhiteSprite, null, false);

            Ui3ACanvasFactory.CreateCinnabarSeal(
                defeatPanel, "Seal", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-206f, -54f), 40f, "陨", out _, out _);

            Ui3ACanvasFactory.CreateText(
                defeatPanel, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -38f), new Vector2(0f, 76f), "身　陨　道　消",
                InkGoldUI.BrushFont, 58, new Color(0.90f, 0.28f, 0.22f, 1f), TextAnchor.MiddleCenter);

            defeatSubText = Ui3ACanvasFactory.CreateText(
                defeatPanel, "Sub", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -124f), new Vector2(0f, 34f), string.Empty,
                InkGoldUI.ScrollFont, 20, Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter);

            defeatBtnBgs = new Image[2];
            defeatBtnTexts = new Text[2];
            string[] labels = { "星官云台重生", "返回主界面" };
            float[] xs = { -126f, 126f };
            for (int i = 0; i < 2; i++)
            {
                int captured = i;
                var bg = Ui3ACanvasFactory.CreateImage(
                    defeatPanel, "DefeatBtn_" + i, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(xs[i], 54f), new Vector2(224f, 52f), new Color(0.10f, 0.11f, 0.13f, 0.90f),
                    Ui3ACanvasFactory.WhiteSprite, null, raycast: true);
                var btn = bg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() =>
                {
                    if (captured == 0) RespawnAtCheckpoint();
                    else Restart();
                });

                var lbl = Ui3ACanvasFactory.CreateText(
                    bg.transform, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, labels[i],
                    InkGoldUI.ScrollFont, 20, Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter);
                defeatBtnBgs[i] = bg;
                defeatBtnTexts[i] = lbl;
            }
        }

        void BuildVictoryPanel(Transform root)
        {
            victoryPanel = Ui3ACanvasFactory.CreateRect(
                root, "VictoryCard", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 470f));

            victoryCardMat = Ui3ACanvasFactory.CreateFrostedPaperMaterial(
                new Color(0.032f, 0.042f, 0.046f, 0.95f), 0.04f, 0.04f, 0.011f,
                new Color(0.92f, 0.78f, 0.44f, 0.64f));
            Ui3ACanvasFactory.CreateImage(
                victoryPanel, "CardBg", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, Color.white, Ui3ACanvasFactory.WhiteSprite, victoryCardMat, raycast: true);

            Ui3ACanvasFactory.CreateCinnabarSeal(
                victoryPanel, "Seal", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -44f), 38f, "胜", out _, out _);

            victoryTitleText = Ui3ACanvasFactory.CreateText(
                victoryPanel, "Title", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -34f), new Vector2(0f, 64f), "战 胜 守 关 妖 王",
                InkGoldUI.BrushFont, 48, Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleCenter);

            Ui3ACanvasFactory.CreateImage(
                victoryPanel, "Rule", new Vector2(0.09f, 1f), new Vector2(0.91f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -108f), new Vector2(0f, 1.5f), new Color(0.88f, 0.74f, 0.42f, 0.48f),
                Ui3ACanvasFactory.WhiteSprite, null, false);

            victoryBodyText = Ui3ACanvasFactory.CreateText(
                victoryPanel, "Body", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -126f), new Vector2(-80f, 196f), string.Empty,
                InkGoldUI.ScrollFont, 22, Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter, wrap: true);

            victoryBtnBgs = new Image[2];
            victoryBtnTexts = new Text[2];
            string[] labels = { "再 战 九 重", "退 出" };
            float[] xs = { -146f, 146f };
            for (int i = 0; i < 2; i++)
            {
                int captured = i;
                var bg = Ui3ACanvasFactory.CreateImage(
                    victoryPanel, "VictoryBtn_" + i, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(xs[i], 60f), new Vector2(256f, 54f), new Color(0.10f, 0.12f, 0.14f, 0.90f),
                    Ui3ACanvasFactory.WhiteSprite, null, raycast: true);
                var btn = bg.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                btn.onClick.AddListener(() =>
                {
                    if (captured == 0) Restart();
                    else QuitGame();
                });

                var lbl = Ui3ACanvasFactory.CreateText(
                    bg.transform, "Label", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, labels[i],
                    InkGoldUI.ScrollFont, 21, Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter);
                victoryBtnBgs[i] = bg;
                victoryBtnTexts[i] = lbl;
            }

            Ui3ACanvasFactory.CreateText(
                victoryPanel, "Hint", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(0f, 24f), "按 V 可随时装配并强化法宝技能",
                InkGoldUI.SansFont, 15, new Color(0.68f, 0.65f, 0.60f, 0.86f), TextAnchor.MiddleCenter);
        }

        void RefreshPauseUguiContent()
        {
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            EnsureUguiBuilt();
            Progress.EnsureLoaded();
            if (pauseStatText != null)
            {
                pauseStatText.text =
                    $"第{InkGoldUI.ToChineseNumeral(Progress.Level, false)}境（Lv.{Progress.Level}）　｜　灵蕴 {Progress.Essence}　｜　击杀 {SkillProgress.Kills}";
            }
            if (pauseSubText != null)
                pauseSubText.text = $"按 {InputPromptAdapter.GetGlyph(GamePromptAction.Cancel)} 返回战场 · 自动静默存盘已开启";
            if (pauseFooterPrompt != null)
                pauseFooterPrompt.text =
                    $"{InputPromptAdapter.GetGlyph(GamePromptAction.Confirm)} 确认　·　{InputPromptAdapter.GetGlyph(GamePromptAction.Cancel)} 继续";
        }

        void RefreshDefeatUguiContent()
        {
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            EnsureUguiBuilt();
            if (defeatSubText != null)
            {
                defeatSubText.text = fellFromRoute
                    ? "失足坠入九霄云海 · 灵识将归返最近星官云台"
                    : "筋骨暂歇，战意犹存 · 可于最近星官云台重整再战";
            }
        }

        void RefreshVictoryUguiContent()
        {
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            EnsureUguiBuilt();
            float secs = Mathf.Max(0.1f, endTime - startTime);
            int equipped = SkillLoadout.Instance != null ? SkillLoadout.Instance.EquippedCount() : 0;
            string victoryBoss = boss != null ? boss.ResolvedDisplayName : TravelEnemyAI.DefaultBossName;
            if (victoryTitleText != null) victoryTitleText.text = $"战 胜 {victoryBoss}";
            if (victoryBodyText != null)
            {
                string bestLine = Progress.BestTime > 0f
                    ? $"\n<color=#86C7C0>金顶最佳纪录　{Progress.BestTime:0.0} 秒</color>"
                    : string.Empty;
                victoryBodyText.text =
                    $"通关用时　{secs:0.0} 秒\n累计击杀　{SkillProgress.Kills}\n已装配技能　{equipped} / {SkillLoadout.SlotCount}{bestLine}";
            }
        }

        void SetUguiHidden()
        {
            if (modalGroup == null) return;
            modalGroup.alpha = 0f;
            modalGroup.blocksRaycasts = false;
            modalGroup.interactable = false;
            if (pausePanel != null) pausePanel.gameObject.SetActive(false);
            if (defeatPanel != null) defeatPanel.gameObject.SetActive(false);
            if (victoryPanel != null) victoryPanel.gameObject.SetActive(false);
            lastSyncedUguiPhase = Phase.Playing;
        }

        void SyncUguiVisibility()
        {
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (State == Phase.Paused && NineHeavenUnifiedHubUI.IsOpen)
            {
                if (lastSyncedUguiPhase != Phase.Playing) SetUguiHidden();
                return;
            }
            if (State == Phase.Playing)
            {
                SetUguiHidden();
                return;
            }
            EnsureUguiBuilt();
            modalGroup.alpha = 1f;
            modalGroup.blocksRaycasts = true;
            modalGroup.interactable = true;
            pausePanel.gameObject.SetActive(State == Phase.Paused);
            defeatPanel.gameObject.SetActive(State == Phase.Defeat);
            victoryPanel.gameObject.SetActive(State == Phase.Victory);
            lastSyncedUguiPhase = State;
        }

        void TickUguiModals()
        {
            if (State == Phase.Paused && NineHeavenUnifiedHubUI.IsOpen)
            {
                if (lastSyncedUguiPhase != Phase.Playing) SetUguiHidden();
                return;
            }
            if (State == Phase.Playing)
            {
                if (lastSyncedUguiPhase != Phase.Playing) SetUguiHidden();
                return;
            }

            if (lastSyncedUguiPhase != State)
                SyncUguiVisibility();

            if (navCooldown > 0f) navCooldown -= Time.unscaledDeltaTime;

            if (State == Phase.Paused)
            {
                TickPauseSelection();
            }
            else if (State == Phase.Defeat)
            {
                defeatAnim = Mathf.MoveTowards(defeatAnim, 1f, Time.unscaledDeltaTime * 2.2f);
                float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(defeatAnim), 3f);
                Ui3ACanvasFactory.SetInkProgress(defeatBandMat, ease);
                if (backdropImg != null) backdropImg.color = new Color(0.012f, 0.014f, 0.018f, 0.84f * ease);
                TickHorizontalSelection(ref defeatSelectedIdx, defeatBtnBgs, defeatBtnTexts, () =>
                {
                    if (defeatSelectedIdx == 0) RespawnAtCheckpoint();
                    else Restart();
                });
            }
            else if (State == Phase.Victory)
            {
                if (backdropImg != null) backdropImg.color = new Color(0.015f, 0.020f, 0.025f, 0.76f);
                TickHorizontalSelection(ref victorySelectedIdx, victoryBtnBgs, victoryBtnTexts, () =>
                {
                    if (victorySelectedIdx == 0) Restart();
                    else QuitGame();
                });
            }
        }

        void TickPauseSelection()
        {
            if (backdropImg != null) backdropImg.color = new Color(0.015f, 0.020f, 0.025f, 0.78f);

            int delta = 0;
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) delta = -1;
            else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) delta = 1;
            else if (navCooldown <= 0f)
            {
                float v = Input.GetAxisRaw("Vertical");
                if (v > 0.65f) { delta = -1; navCooldown = 0.22f; }
                else if (v < -0.65f) { delta = 1; navCooldown = 0.22f; }
            }

            if (delta != 0)
                pauseSelectedIdx = (pauseSelectedIdx + delta + PauseBtnLabels.Length) % PauseBtnLabels.Length;

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0))
                ExecutePauseAction(pauseSelectedIdx);
            else if (Input.GetKeyDown(KeyCode.JoystickButton1))
                Resume();

            for (int i = 0; i < pauseBtnBgs.Length; i++)
            {
                bool sel = i == pauseSelectedIdx;
                pauseBtnBgs[i].color = sel
                    ? new Color(0.24f, 0.19f, 0.10f, 0.96f)
                    : new Color(0.07f, 0.09f, 0.11f, 0.84f);
                pauseBtnTexts[i].color = sel ? Ui3ACanvasFactory.GoldBright : Ui3ACanvasFactory.IvoryText;
            }
        }

        void TickHorizontalSelection(ref int selectedIdx, Image[] bgs, Text[] labels, System.Action onConfirm)
        {
            int delta = 0;
            if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) delta = -1;
            else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) delta = 1;
            else if (navCooldown <= 0f)
            {
                float h = Input.GetAxisRaw("Horizontal");
                if (h < -0.65f) { delta = -1; navCooldown = 0.22f; }
                else if (h > 0.65f) { delta = 1; navCooldown = 0.22f; }
            }

            if (delta != 0)
                selectedIdx = (selectedIdx + delta + 2) % 2;

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0))
                onConfirm?.Invoke();

            for (int i = 0; i < bgs.Length; i++)
            {
                bool sel = i == selectedIdx;
                bgs[i].color = sel
                    ? new Color(0.24f, 0.19f, 0.10f, 0.96f)
                    : new Color(0.08f, 0.10f, 0.12f, 0.86f);
                labels[i].color = sel ? Ui3ACanvasFactory.GoldBright : Ui3ACanvasFactory.IvoryText;
            }
        }

        // ═════════════════════════════════════════════════════════════════
        //  Legacy OnGUI Fallback（仅在 UseLegacyOnGuiFallback=true 时启用）
        // ═════════════════════════════════════════════════════════════════

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            float s = Mathf.Clamp(Screen.height / 1080f, 0.72f, 1.8f);
            if (State == Phase.Paused) DrawPause(s);
            if (State == Phase.Victory) DrawVictory(s);
            if (State == Phase.Defeat) DrawDefeat(s);
        }

        void DrawDefeat(float s)
        {
            defeatAnim = Mathf.MoveTowards(defeatAnim, 1f, Time.unscaledDeltaTime * 2.4f);
            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(defeatAnim), 3f);

            float sw = Screen.width;
            float sh = Screen.height;
            InkGoldUI.DrawModalBackdrop(0.84f * ease);

            float bandH = 290f * s;
            float bandY = (sh - bandH) * 0.5f;
            InkGoldUI.DrawInkBrushBack(new Rect(sw * 0.14f, bandY, sw * 0.72f, bandH),
                new Color(0.012f, 0.014f, 0.018f, 0.86f * ease));
            InkGoldUI.DrawFadeHairline(new Rect(sw * 0.24f, bandY + 12f * s, sw * 0.52f, 1.5f * s),
                new Color(InkGoldUI.Cinnabar.r, InkGoldUI.Cinnabar.g, InkGoldUI.Cinnabar.b, 0.56f * ease));
            InkGoldUI.DrawFadeHairline(new Rect(sw * 0.24f, bandY + bandH - 12f * s, sw * 0.52f, 1.5f * s),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.36f * ease));

            InkGoldUI.DrawCinnabarSeal(new Rect(sw * 0.5f - 170f * s, bandY + 46f * s, 32f * s, 32f * s), "陨", 0.94f * ease);
            InkGoldUI.DrawText(new Rect(0f, bandY + 30f * s, sw, 68f * s), "身　陨　道　消",
                InkGoldUI.BrushFont, Mathf.RoundToInt(54f * s),
                new Color(0.88f, 0.26f, 0.20f, ease), TextAnchor.MiddleCenter, FontStyle.Normal, true, ease);
            InkGoldUI.DrawText(new Rect(0f, bandY + 108f * s, sw, 32f * s),
                fellFromRoute ? "失足坠入九霄云海 · 灵识将归返最近星官云台" : "筋骨暂歇，战意犹存 · 可于最近星官云台重整再战",
                InkGoldUI.ScrollFont, Mathf.RoundToInt(17.5f * s),
                new Color(InkGoldUI.Ivory.r, InkGoldUI.Ivory.g, InkGoldUI.Ivory.b, 0.90f * ease), TextAnchor.MiddleCenter);

            float buttonWidth = 196f * s;
            float gap = 28f * s;
            float bx = (sw - (buttonWidth * 2f + gap)) * 0.5f;
            float buttonY = bandY + 178f * s;
            if (InkGoldUI.DrawPrepButton(new Rect(bx, buttonY, buttonWidth, 48f * s),
                "星官云台重生", Mathf.RoundToInt(19f * s), true))
                RespawnAtCheckpoint();
            if (InkGoldUI.DrawPrepButton(new Rect(bx + buttonWidth + gap, buttonY, buttonWidth, 48f * s),
                "返回主界面", Mathf.RoundToInt(19f * s), true))
                Restart();
        }

        void DrawPause(float s)
        {
            Progress.EnsureLoaded();
            s = Mathf.Min(InkGoldUI.FitScale, Screen.height / 610f);
            float w = 500f * s;
            float innerW = w - 88f * s;
            float btnH = 52f * s, gap = 14f * s, padY = 30f * s;

            string[] btnLabels = PauseBtnLabels;
            string statText = $"第{InkGoldUI.ToChineseNumeral(Progress.Level, false)}境（Lv.{Progress.Level}）　｜　灵蕴 {Progress.Essence}　｜　击杀 {SkillProgress.Kills}";

            float hTitle = 52f * s;
            float hSub = 24f * s;
            float hStat = 26f * s;
            float h = padY * 2f + hTitle + 4f * s + hSub + 22f * s
                      + btnLabels.Length * (btnH + gap) - gap
                      + 20f * s + hStat;

            float x = (Screen.width - w) * 0.5f, y = (Screen.height - h) * 0.5f;

            InkGoldUI.DrawInkScreen();
            Rect pauseCard = new Rect(x, y, w, h);
            InkGoldUI.DrawKunlunCard(pauseCard, 0.94f, selected: false, goldAccent: true);
            InkGoldUI.DrawCinnabarSeal(new Rect(x + 36f * s, y + padY + 12f * s, 26f * s, 26f * s), "歇", 0.92f);
            InkGoldUI.DrawFadeHairline(new Rect(x + 44f * s, y + 128f * s, innerW, 1f), InkGoldUI.GoldSoft);

            float cy = y + padY;
            InkGoldUI.DrawText(new Rect(x, cy, w, hTitle), "暂　停", InkGoldUI.BrushFont, Mathf.RoundToInt(42f * s), InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Normal);
            cy += hTitle + 4f * s;
            InkGoldUI.DrawText(new Rect(x, cy, w, hSub), "按 Esc 返回战场 · 自动静默存盘已开启", InkGoldUI.SansFont, Mathf.RoundToInt(14.5f * s), InkGoldUI.KunlunCyan);
            cy += hSub + 22f * s;

            for (int i = 0; i < btnLabels.Length; i++)
            {
                if (InkGoldUI.DrawPrepButton(new Rect(x + 44f * s, cy, innerW, btnH), btnLabels[i], Mathf.RoundToInt(19f * s), true))
                    ExecutePauseAction(i);
                cy += btnH + gap;
            }
            cy += 20f * s - gap;
            InkGoldUI.DrawText(new Rect(x + 44f * s, cy, innerW, hStat), statText, InkGoldUI.SansFont, Mathf.RoundToInt(15f * s), InkGoldUI.GoldSoft);

            if (!loggedLayout)
            {
                loggedLayout = true;
                Debug.Log($"[UILayout] 屏幕={Screen.width}x{Screen.height} s={s:F2} 面板=({x:F0},{y:F0},{w:F0}x{h:F0})");
            }
        }

        void DrawVictory(float s)
        {
            InkGoldUI.DrawModalBackdrop(0.75f);

            float secs = Mathf.Max(0.1f, endTime - startTime);
            int equipped = SkillLoadout.Instance != null ? SkillLoadout.Instance.EquippedCount() : 0;

            float pad = 38f * s;
            float titleH = 68f * s;
            float lineH = 40f * s;
            float btnH = 54f * s;
            int lines = Progress.BestTime > 0f ? 4 : 3;

            float h = pad * 2f + titleH + 18f * s + lines * lineH + 28f * s + btnH + 42f * s;
            float w = 640f * s;
            float x = (Screen.width - w) * 0.5f, y = (Screen.height - h) * 0.5f;

            InkGoldUI.DrawKunlunCard(new Rect(x, y, w, h), 0.96f, selected: false, goldAccent: true);
            InkGoldUI.DrawCinnabarSeal(new Rect(x + 36f * s, y + pad + 18f * s, 32f * s, 32f * s), "胜", 0.94f);

            float cy = y + pad;
            string victoryBoss = boss != null ? boss.ResolvedDisplayName : TravelEnemyAI.DefaultBossName;
            InkGoldUI.DrawText(new Rect(x, cy, w, titleH), $"战 胜 {victoryBoss}", InkGoldUI.BrushFont, Mathf.RoundToInt(48f * s), InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Normal);
            InkGoldUI.DrawFadeHairline(new Rect(x + 56f * s, cy + titleH + 4f * s, w - 112f * s, 1f), InkGoldUI.GoldSoft);
            cy += titleH + 18f * s;

            InkGoldUI.DrawText(new Rect(x, cy, w, lineH), $"通关用时　{secs:0.0} 秒", InkGoldUI.ScrollFont, Mathf.RoundToInt(21f * s), InkGoldUI.JadeWhite); cy += lineH;
            InkGoldUI.DrawText(new Rect(x, cy, w, lineH), $"累计击杀　{SkillProgress.Kills}", InkGoldUI.ScrollFont, Mathf.RoundToInt(21f * s), InkGoldUI.JadeWhite); cy += lineH;
            InkGoldUI.DrawText(new Rect(x, cy, w, lineH), $"已装配技能　{equipped} / {SkillLoadout.SlotCount}", InkGoldUI.ScrollFont, Mathf.RoundToInt(21f * s), InkGoldUI.JadeWhite); cy += lineH;
            if (Progress.BestTime > 0f)
            {
                InkGoldUI.DrawText(new Rect(x, cy, w, lineH), $"金顶最佳纪录　{Progress.BestTime:0.0} 秒", InkGoldUI.ScrollFont, Mathf.RoundToInt(19f * s), InkGoldUI.KunlunCyan);
                cy += lineH;
            }
            cy += 24f * s;

            float bw = (w - 96f * s) * 0.5f;
            if (InkGoldUI.DrawPrepButton(new Rect(x + 36f * s, cy, bw, btnH), "再 战 九 重", Mathf.RoundToInt(21f * s), true)) Restart();
            if (InkGoldUI.DrawPrepButton(new Rect(x + 60f * s + bw, cy, bw, btnH), "退 出", Mathf.RoundToInt(21f * s), true)) QuitGame();
            cy += btnH + 18f * s;

            InkGoldUI.DrawText(new Rect(x, cy, w, 24f * s), "按 V 可随时装配并强化法宝技能", InkGoldUI.SansFont, Mathf.RoundToInt(15f * s), InkGoldUI.InkMuted);
        }
    }
}
