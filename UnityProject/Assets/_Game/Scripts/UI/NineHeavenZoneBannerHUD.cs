using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng
{
    /// <summary>
    /// 《忆西游》电影级重天卷首横幅（3A 水墨鎏金 UGUI + UI3A_InkWashDissolve 真实晕染版）：
    /// - 踏入九重天各重时，水墨从纸面中心向四周自然毛边晕开浮现狂草题字与古钟余韵，约 2.8 秒后墨痕缓缓散去；
    /// - 首次发现新重天自动静默落盘 slot 0；保留 UseLegacyOnGuiFallback 应急开关与全部公共 API。
    /// </summary>
    public sealed class NineHeavenZoneBannerHUD : MonoBehaviour
    {
        public static NineHeavenZoneBannerHUD Instance { get; private set; }

        /// <summary>跨线防重横幅主权旗标：供主脑 RealmCinematicVistaDirector 协同避让，踏入新重天只出一套精致水墨题字。</summary>
        public static bool IsActiveBannerOwner => true;
        public static bool IsShowingBanner => Instance != null && Instance.bannerRemaining > 0.01f;

        static readonly (string zoneId, string title, string couplet, string seal)[] TierPoems =
        {
            ("NH_Z1_PineGate",         "第一重 · 青松古门",   "云深古阶隐，松风叩天关", "壹"),
            ("NH_Z2_KarstBridge",      "第二重 · 雨雾断桥",   "冷雨侵青壁，断索悬云渊", "贰"),
            ("NH_Z3_JianmuForest",     "第三重 · 建木幽林",   "众帝旧登路，枯荣守树心", "叁"),
            ("NH_Z4_FlameBeacon",      "第四重 · 炎火烽台",   "玄岩铸赤胆，烈焰照真金", "肆"),
            ("NH_Z5_FrostPeak",        "第五重 · 寒峰雪亭",   "风雪三百载，残简问苍天", "伍"),
            ("NH_Z6_ThunderMarsh",     "第六重 · 悬圃雷泽",   "紫电裂黑云，八卦导天威", "陆"),
            ("NH_Z7_JadeCourt",        "第七重 · 玉槛丹庭",   "穿云见晴海，素衣散仙丹", "柒"),
            ("NH_Z8_VermilionGallery", "第八重 · 天街朱廊",   "墨尘藏九史，飞花映双阙", "捌"),
            ("NH_Z9_ChangheGate",      "第九重 · 阊阖双阙",   "宣花镇天门，金箍破九霄", "玖")
        };

        public static void EntryTitle(string zone, int index, out string title, out string couplet)
        {
            int pick = Mathf.Clamp(index, 0, TierPoems.Length - 1);
            for (int i = 0; i < TierPoems.Length; i++)
                if (TierPoems[i].zoneId == zone) { pick = i; break; }
            title = TierPoems[pick].title;
            couplet = TierPoems[pick].couplet;
        }

        string lastZoneId = "";
        string activeTitle = "";
        string activeCouplet = "";
        string activeSeal = "";
        float bannerRemaining;
        const float BannerDuration = 3.45f;
        float nextPollAt;

        // 3A UGUI 节点缓存（零每帧 GC）
        Canvas bannerCanvas;
        CanvasGroup bannerGroup;
        Image inkRibbonImg;
        Material inkRibbonMat;
        Material goldLineMat;
        Text sealGlyphText;
        Text titleText;
        Text coupletText;
        RectTransform bannerRoot;

        public bool HasUguiBuilt => bannerCanvas != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static NineHeavenZoneBannerHUD EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<NineHeavenZoneBannerHUD>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<NineHeavenZoneBannerHUD>();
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
            if (!Application.isBatchMode) EnsureUgui();
        }

        void Start()
        {
            SuppressDuplicateVistaBanner();
        }

        void SuppressDuplicateVistaBanner()
        {
            // 保留主脑 RealmCinematicVistaDirector 的广角 FOV 呼吸演出，仅抑制其重复题字画布与重响铜钟，确保踏入新重天只出一套水墨题字！
            var vista = FindObjectOfType<Zaomeng.Realms.RealmCinematicVistaDirector>();
            if (vista != null)
                vista.chimeVolume = 0f;
            var dupCanvas = GameObject.Find("V31_CalligraphyZoneCanvas");
            if (dupCanvas != null)
                dupCanvas.SetActive(false);
        }

        void OnDestroy()
        {
            Ui3ACanvasFactory.SafeDestroyMaterial(ref inkRibbonMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref goldLineMat);
            if (Instance == this) Instance = null;
        }

        void EnsureUgui()
        {
            if (bannerCanvas != null) return;
            bannerCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_ZoneBannerCanvas",
                Ui3ACanvasFactory.SortZoneBanner, interactive: false, out bannerGroup);
            bannerGroup.alpha = 0f;

            bannerRoot = Ui3ACanvasFactory.CreateRect(bannerCanvas.transform, "ZoneBannerRoot",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -158f), new Vector2(980f, 128f));

            inkRibbonMat = Ui3ACanvasFactory.CreateInkWashMaterial(
                new Color(0.018f, 0.028f, 0.036f, 0.86f),
                new Color(0.84f, 0.70f, 0.38f, 0.72f), 0f);
            inkRibbonImg = Ui3ACanvasFactory.CreateImage(bannerRoot, "InkWashRibbon",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
                Color.white, Ui3ACanvasFactory.BrushEdgeSprite, inkRibbonMat, raycast: false);

            goldLineMat = Ui3ACanvasFactory.CreateGoldFoilMaterial(
                new Color(0.90f, 0.76f, 0.42f, 0.74f), flowSpeed: 0.42f, flowIntensity: 0.70f, chargeLevel: 0.25f);
            Ui3ACanvasFactory.CreateImage(bannerRoot, "TopGoldLine",
                new Vector2(0.16f, 1f), new Vector2(0.84f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -10f), new Vector2(0f, 2f), Color.white, Ui3ACanvasFactory.BarTrimSprite, goldLineMat);
            Ui3ACanvasFactory.CreateImage(bannerRoot, "BottomGoldLine",
                new Vector2(0.16f, 0f), new Vector2(0.84f, 0f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 10f), new Vector2(0f, 2f), Color.white, Ui3ACanvasFactory.BarTrimSprite, goldLineMat);

            Ui3ACanvasFactory.CreateCinnabarSeal(bannerRoot, "TierSeal",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-248f, 14f), 42f, "壹", out _, out sealGlyphText);

            titleText = Ui3ACanvasFactory.CreateText(bannerRoot, "TierTitle",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 14f), new Vector2(0f, 64f), "", InkGoldUI.BrushFont, 48,
                Ui3ACanvasFactory.GoldBright, TextAnchor.MiddleCenter, addShadow: true);

            coupletText = Ui3ACanvasFactory.CreateText(bannerRoot, "TierCouplet",
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -32f), new Vector2(0f, 34f), "", InkGoldUI.ScrollFont, 21,
                Ui3ACanvasFactory.IvoryText, TextAnchor.MiddleCenter, addShadow: true);
        }

        public void ShowBanner(string title, string couplet, string seal)
        {
            activeTitle = title ?? "";
            activeCouplet = couplet ?? "";
            activeSeal = string.IsNullOrEmpty(seal) ? "界" : seal;
            bannerRemaining = BannerDuration;

            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && !Application.isBatchMode)
            {
                EnsureUgui();
                if (titleText != null) titleText.text = activeTitle;
                if (coupletText != null) coupletText.text = activeCouplet;
                if (sealGlyphText != null) sealGlyphText.text = activeSeal;
            }

            SuppressDuplicateVistaBanner();
            if (!Sfx.PlayStinger(Sfx.StingerTierDiscovery, 0.72f))
                NineHeavenAudioDirector.EnsureExists().PlayOneShot("NineHeavenAudio/SFX_RealmGate_Bell", 0.28f, 0.96f);
        }

        void Update()
        {
            if (bannerRemaining > 0f)
                bannerRemaining = Mathf.Max(0f, bannerRemaining - Time.unscaledDeltaTime);

            UpdateUguiVisual();

            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen)
                return;

            if (Time.unscaledTime < nextPollAt) return;
            nextPollAt = Time.unscaledTime + 0.45f;

            if (WorldMapRegistry.GetCurrentRealmId() == "Underworld") return;
            var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
            if (tier == null || string.IsNullOrEmpty(tier.zoneId)) return;
            if (tier.zoneId == lastZoneId) return;

            bool hadPrevious = !string.IsNullOrEmpty(lastZoneId);
            lastZoneId = tier.zoneId;

            string title = !string.IsNullOrEmpty(tier.displayName) ? tier.displayName : tier.shortName;
            string couplet = "步步登九重，独行问苍穹";
            string seal = InkGoldUI.ToChineseNumeral(Mathf.Clamp(tier.activeOrder, 1, 9));
            for (int i = 0; i < TierPoems.Length; i++)
            {
                if (TierPoems[i].zoneId == tier.zoneId)
                {
                    title = TierPoems[i].title;
                    couplet = TierPoems[i].couplet;
                    seal = TierPoems[i].seal;
                    break;
                }
            }

            string visitFlag = "ZONE_VISITED:" + tier.zoneId;
            bool firstVisit = !UnifiedSaveManager.HasWorldFlag(visitFlag);
            if (firstVisit)
            {
                UnifiedSaveManager.SetWorldFlag(visitFlag, "1");
                if (hadPrevious)
                {
                    UnifiedSaveManager.AutoSave();
                }
            }

            if (hadPrevious || (firstVisit && MainMenu.Instance == null))
                ShowBanner(title, couplet, seal);
        }

        void UpdateUguiVisual()
        {
            if (bannerGroup == null) return;
            if (Ui3ACanvasFactory.UseLegacyOnGuiFallback || bannerRemaining <= 0.01f
                || HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen)
            {
                if (bannerGroup.alpha > 0.001f) bannerGroup.alpha = 0f;
                return;
            }

            float elapsed = BannerDuration - bannerRemaining;
            float inkIn = Mathf.Clamp01(elapsed / 0.62f);
            float inkOut = Mathf.Clamp01(bannerRemaining / 0.85f);
            float easeIn = 1f - Mathf.Pow(1f - inkIn, 3f);
            float inkProgress = Mathf.Min(easeIn, inkOut);

            bannerGroup.alpha = Mathf.Clamp01(Mathf.Min(inkIn * 1.15f, inkOut * 1.1f));
            Ui3ACanvasFactory.SetInkProgress(inkRibbonMat, inkProgress);

            if (bannerRoot != null)
            {
                float ySlide = (1f - easeIn) * 14f;
                bannerRoot.anchoredPosition = new Vector2(0f, -158f - ySlide);
            }
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (bannerRemaining <= 0.01f || HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen)
                return;

            GUI.depth = -20;
            float elapsed = BannerDuration - bannerRemaining;
            float fadeIn = Mathf.Clamp01(elapsed / 0.55f);
            float fadeOut = Mathf.Clamp01(bannerRemaining / 0.85f);
            float a = fadeIn * fadeOut;
            if (a <= 0.01f) return;

            float s = InkGoldUI.FitScale;
            float sw = Screen.width;
            float bh = 104f * s;
            float by = Screen.height * 0.16f;

            InkGoldUI.DrawInkBrushBack(new Rect(sw * 0.24f, by, sw * 0.52f, bh),
                new Color(0.014f, 0.022f, 0.028f, 0.72f * a));
            InkGoldUI.DrawFadeHairline(new Rect(sw * 0.30f, by + 6f * s, sw * 0.40f, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.48f * a));
            InkGoldUI.DrawFadeHairline(new Rect(sw * 0.30f, by + bh - 6f * s, sw * 0.40f, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.48f * a));

            float sealSz = 26f * s;
            InkGoldUI.DrawCinnabarSeal(new Rect(sw * 0.5f - 210f * s, by + 22f * s, sealSz, sealSz), activeSeal, 0.88f * a);

            InkGoldUI.DrawText(new Rect(0f, by + 14f * s, sw, 46f * s), activeTitle,
                InkGoldUI.BrushFont, Mathf.RoundToInt(38f * s), InkGoldUI.GoldBright,
                TextAnchor.MiddleCenter, FontStyle.Normal, true, a);
            InkGoldUI.DrawText(new Rect(0f, by + 62f * s, sw, 26f * s), activeCouplet,
                InkGoldUI.ScrollFont, Mathf.RoundToInt(16f * s), InkGoldUI.Ivory,
                TextAnchor.MiddleCenter, FontStyle.Normal, false, a * 0.88f);
        }
    }
}
