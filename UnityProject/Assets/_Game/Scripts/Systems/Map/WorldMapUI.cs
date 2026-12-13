using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Map
{
    /// <summary>
    /// 按 M 键打开的两级联动《三界 · 山河图》（宋代暗绢写实工笔版）：
    /// - 第一级《三界 · 山河总览》：纵贯幽冥地府 → 昆仑九重天 → 云巅天庭三十三天 + 东海花果山，实时标注玩家所处界域；
    /// - 第二级分界《九重天 · 山河图》/《幽冥地府 · 阴司图》：90% 全屏铺展无字高清古绢山水画，支持拖拽移图 + 滚轮缩放，
    ///   滚轮缩至最远自动退回三界总览；未探索区域覆以柔和暗墨烟雾迷雾；点击地标在右下角浮出古铜折角卡片一键 [G] 踏云传送。
    /// </summary>
    public sealed class WorldMapUI : MonoBehaviour
    {
        const string ModalId = "WorldMapUI";

        [Header("快捷键")]
        public KeyCode toggleKey = KeyCode.M;

        public enum MapViewMode { ThreeRealmsOverview, NineHeavenScroll, UnderworldScroll, CelestialReserved }

        public static bool IsOpen { get; private set; }
        public static WorldMapUI Instance { get; private set; }

        MapViewMode viewMode = MapViewMode.NineHeavenScroll;
        string selectedOverviewRealm = "NineHeaven";
        string selectedZoneId = "NH_Z1_PineGate";
        int selectedUnderworldIdx;

        float zoom = 1f;
        Vector2 panOffset;
        bool dragging;
        Vector2 lastMousePos;

        Texture2D texOverview;
        Texture2D texNineHeaven;
        Texture2D texUnderworld;
        bool texturesLoaded;

        static readonly Dictionary<string, Texture2D> tierPortraitCache = new Dictionary<string, Texture2D>();

        static Texture2D GetMiniPortrait(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return null;
            if (tierPortraitCache.TryGetValue(monsterId, out var tex)) return tex;
            if (string.Equals(monsterId, "MON_UW_GATE_WARDEN", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(monsterId, "MON_UNDERWORLD_BOSS", System.StringComparison.OrdinalIgnoreCase))
            {
                tex = Resources.Load<Texture2D>("UI3A/Bestiary/BEST_14_UnderworldBoss");
            }
            if (tex == null)
            {
                tex = Resources.Load<Texture2D>("UI3A/Bestiary/" + monsterId)
                   ?? Resources.Load<Texture2D>("UI/Sanctum/Bestiary/" + monsterId);
            }
            tierPortraitCache[monsterId] = tex;
            return tex;
        }

        static void GetTierGuardianInfo(string zoneId, out string monsterId, out string label)
        {
            switch (zoneId)
            {
                case "NH_Z2_KarstBridge": monsterId = "MON_TULOU_ALPHA"; label = "秘境异兽 · 苍角土蝼首"; return;
                case "NH_Z3_JianmuForest": monsterId = "MON_QINYUAN_MATRIARCH"; label = "秘境异兽 · 玄尾钦原王"; return;
                case "NH_Z4_FlameBeacon": monsterId = "MON_BIFANG_WARDEN"; label = "秘境异兽 · 毕方影"; return;
                case "NH_Z6_ThunderMarsh": monsterId = "MON_KUI_THUNDER"; label = "秘境异兽 · 夔影"; return;
                case "NH_Z9_ChangheGate": monsterId = "MON_JULINGSHEN_BOSS"; label = "终局镇将 · 巨灵神"; return;
                default: monsterId = null; label = null; return;
            }
        }

        readonly List<MapMarkerInfo> selectedZoneMarkers = new List<MapMarkerInfo>(24);

        // V3.1 三界 · 山河图全屏 UGUI 缓存（宋代暗绢山水画 + 缩放拖拽 + 地标点 + 右下传送卡，零 OnGUI）
        static readonly string[] MapViewTabNames = { "三界总览", "九重天", "幽冥地府", "三十三天" };
        static readonly Vector2[] OverviewPinUVs =
        {
            new Vector2(0.50f, 0.56f), // NineHeaven
            new Vector2(0.32f, 0.80f), // Underworld
            new Vector2(0.56f, 0.18f), // CelestialCourt
            new Vector2(0.78f, 0.68f), // Huaguo
        };
        static readonly string[] OverviewRealmIds = { "NineHeaven", "Underworld", "CelestialCourt", "Huaguo" };
        static readonly string[] OverviewRealmNames = { "昆仑 · 九重天", "幽冥地府 · 十八狱", "云巅 · 三十三天", "东海 · 花果山" };

        Canvas mapCanvas;
        CanvasGroup mapGroup;
        RectTransform mapCanvasRt;
        RectTransform mapZoomRt;
        RawImage mapBackdropRaw;
        readonly Text[] mapTabTxts = new Text[4];
        readonly Image[] mapTabLines = new Image[4];
        Text mapProgressBadgeTxt;
        Text mapCelestialOverlayTxt;
        const int MaxMapPins = 9;
        readonly RectTransform[] mapPinRts = new RectTransform[MaxMapPins];
        readonly Image[] mapPinDots = new Image[MaxMapPins];
        readonly Image[] mapPinRings = new Image[MaxMapPins];
        readonly Text[] mapPinLabels = new Text[MaxMapPins];
        readonly string[] mapPinKeys = new string[MaxMapPins];
        RectTransform playerPinRt;

        GameObject ctxCardGo;
        RawImage ctxPortraitRaw;
        Text ctxTitleTxt, ctxSubTxt, ctxBodyTxt;
        Button ctxActionBtn;
        Text ctxActionBtnTxt;

        // 九重天 9 重在 map_nine_heaven.jpg 上的精确归一化地标坐标 (u=0..1 左→右, v=0..1 上→下)
        static readonly Dictionary<string, Vector2> NineHeavenLandmarkUV = new Dictionary<string, Vector2>
        {
            { "NH_Z1_PineGate",         new Vector2(0.145f, 0.770f) }, // 还阳松崖
            { "NH_Z2_KarstBridge",      new Vector2(0.440f, 0.790f) }, // 石林悬桥
            { "NH_Z3_JianmuForest",     new Vector2(0.310f, 0.475f) }, // 建木古林
            { "NH_Z4_FlameBeacon",      new Vector2(0.540f, 0.510f) }, // 炎火之山
            { "NH_Z5_FrostPeak",        new Vector2(0.735f, 0.560f) }, // 寒峰冰亭
            { "NH_Z6_ThunderMarsh",     new Vector2(0.575f, 0.245f) }, // 雷泽
            { "NH_Z7_JadeCourt",        new Vector2(0.730f, 0.320f) }, // 玉槛瑶台
            { "NH_Z8_VermilionGallery", new Vector2(0.895f, 0.375f) }, // 天街朱廊
            { "NH_Z9_ChangheGate",      new Vector2(0.885f, 0.135f) }  // 阊阖双阙
        };

        struct UnderworldStop
        {
            public string name;
            public string sub;
            public Vector2 uv;
        }

        static readonly UnderworldStop[] UnderworldStops =
        {
            new UnderworldStop { name = "转轮殿 · 奈何桥", sub = "幽冥起点 · 轮回渡口", uv = new Vector2(0.19f, 0.77f) },
            new UnderworldStop { name = "第十八狱 · 幽冥灯阶", sub = "深渊石阶 · 阴灯引路", uv = new Vector2(0.40f, 0.66f) },
            new UnderworldStop { name = "第十二狱 · 熔火断崖", sub = "暗焰深壑 · 铁索悬桥", uv = new Vector2(0.53f, 0.50f) },
            new UnderworldStop { name = "第七狱 · 寒冰镜渊", sub = "孽镜冰湖 · 霜峰林立", uv = new Vector2(0.66f, 0.33f) },
            new UnderworldStop { name = "鬼门关 · 破暗天光道", sub = "幽冥出口 · 接昆仑第一重", uv = new Vector2(0.85f, 0.23f) }
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            IsOpen = false;
            Instance = null;
            tierPortraitCache.Clear();
        }

        void Awake()
        {
            Instance = this;
            IsOpen = false;
            InkGoldUI.RegisterModal(ModalId, () => IsOpen, () => IsOpen, Close, escPriority: 65);
            if (!Application.isBatchMode) EnsureMapUgui();
        }

        void EnsureMapUgui()
        {
            if (mapCanvas != null) return;
            mapCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_WorldMapCanvas",
                Ui3ACanvasFactory.SortMainMenu - 20, interactive: true, out mapGroup);
            mapCanvasRt = mapCanvas.GetComponent<RectTransform>();
            mapCanvas.enabled = false;

            var bg = Ui3ACanvasFactory.CreateImage(mapCanvas.transform, "Backdrop",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.025f, 0.030f, 0.036f, 0.98f), raycast: true);

            // 可缩放拖拽古绢山水画容器（置于顶栏与卡片底层）
            var viewport = Ui3ACanvasFactory.CreateRect(bg.transform, "MapViewport",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();

            mapZoomRt = Ui3ACanvasFactory.CreateRect(viewport, "MapZoomRoot",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(1920f, 1080f));
            mapBackdropRaw = Ui3ACanvasFactory.CreateRawImage(mapZoomRt, "Painting",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, null, Color.white);

            // 9 枚动态复用交互地标针
            for (int i = 0; i < MaxMapPins; i++)
            {
                int captured = i;
                var pinRt = Ui3ACanvasFactory.CreateRect(mapZoomRt, "Pin_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(156f, 52f));
                var hit = pinRt.gameObject.AddComponent<Image>();
                hit.color = Color.clear;

                var ring = Ui3ACanvasFactory.CreateImage(pinRt, "Ring",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(0f, 8f), new Vector2(22f, 22f), Ui3ACanvasFactory.ObsidianSlot);
                Ui3ACanvasFactory.CreateBorderFrame(ring.transform, Ui3ACanvasFactory.WarmGoldAccent, 1.5f);
                var dot = Ui3ACanvasFactory.CreateImage(ring.transform, "Dot",
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(10f, 10f), Ui3ACanvasFactory.WarmGoldAccent);

                var lblBg = Ui3ACanvasFactory.CreateImage(pinRt, "LblBg",
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(146f, 22f), new Color(0.03f, 0.035f, 0.042f, 0.86f));
                Ui3ACanvasFactory.CreateBorderFrame(lblBg.transform, Ui3ACanvasFactory.HairlineFaint, 1f);
                var lbl = Ui3ACanvasFactory.CreateText(lblBg.transform, "Txt",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, "", Ui3ACanvasFactory.SerifBoldFont, 13, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);

                var btn = pinRt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => OnMapPinClicked(captured));

                mapPinRts[i] = pinRt;
                mapPinRings[i] = ring;
                mapPinDots[i] = dot;
                mapPinLabels[i] = lbl;
                pinRt.gameObject.SetActive(false);
            }

            // 玩家当前位置朱砂标记
            var pMarker = Ui3ACanvasFactory.CreateImage(mapZoomRt, "PlayerPin",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(14f, 14f), Ui3ACanvasFactory.CinnabarAccent);
            Ui3ACanvasFactory.CreateBorderFrame(pMarker.transform, Ui3ACanvasFactory.PureWhite, 1.5f);
            playerPinRt = pMarker.rectTransform;
            playerPinRt.gameObject.SetActive(false);

            // 三十三天未开放遮罩文字
            mapCelestialOverlayTxt = Ui3ACanvasFactory.CreateText(bg.transform, "CelestialTxt",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(720f, 120f),
                "三十三天 · 南天门外云海封印\n\n破阊阖双阙、斩宣花大斧后开启后续天宫篇章",
                Ui3ACanvasFactory.SerifBoldFont, 26, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleCenter);
            mapCelestialOverlayTxt.gameObject.SetActive(false);

            // 顶部暗墨羽化导航栏
            var topBar = Ui3ACanvasFactory.CreateImage(bg.transform, "TopBar",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 108f), new Color(0.024f, 0.028f, 0.035f, 0.90f));
            Ui3ACanvasFactory.CreateHairline(topBar.transform, "BotLine",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(-176f, 1f), Ui3ACanvasFactory.HairlineSoft);

            Ui3ACanvasFactory.CreateV3TinySeal(topBar.transform, "Seal",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(88f, 0f), 32f, "图", out _);
            Ui3ACanvasFactory.CreateText(topBar.transform, "Title",
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(134f, 0f), new Vector2(240f, 40f), "三界 · 山河图",
                Ui3ACanvasFactory.SerifBoldFont, 28, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

            float tx = 408f;
            for (int i = 0; i < MapViewTabNames.Length; i++)
            {
                int captured = i;
                var rt = Ui3ACanvasFactory.CreateRect(topBar.transform, "MTab_" + i,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(tx, 0f), new Vector2(108f, 34f));
                var hit = rt.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                var btn = rt.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => { SwitchView((MapViewMode)captured); Sfx.Skill(); RefreshMapUgui(); });
                mapTabTxts[i] = Ui3ACanvasFactory.CreateText(rt, "T", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, MapViewTabNames[i], Ui3ACanvasFactory.SerifBoldFont, 18, Ui3ACanvasFactory.DimGrey, TextAnchor.MiddleLeft, addShadow: false);
                mapTabLines[i] = Ui3ACanvasFactory.CreateImage(rt, "L",
                    new Vector2(0f, 0f), new Vector2(0.76f, 0f), new Vector2(0f, 0f),
                    new Vector2(0f, -6f), new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);
                tx += 126f;
            }

            mapProgressBadgeTxt = Ui3ACanvasFactory.CreateText(topBar.transform, "Progress",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-228f, 0f), new Vector2(460f, 28f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleRight, addShadow: false);

            var closeBg = Ui3ACanvasFactory.CreateImage(topBar.transform, "CloseBtn",
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-88f, 0f), new Vector2(118f, 34f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(closeBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateText(closeBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "收 图 [M / Esc]", Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
            var closeBtn = closeBg.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeBg;
            closeBtn.onClick.AddListener(Close);

            // 右下角地标详览与一键踏云传送卡
            var ctx = Ui3ACanvasFactory.CreateImage(bg.transform, "ContextCard",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-64f, 64f), new Vector2(438f, 276f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(ctx.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateImage(ctx.transform, "Top",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2.5f), Ui3ACanvasFactory.CinnabarAccent);
            ctxCardGo = ctx.gameObject;

            ctxPortraitRaw = Ui3ACanvasFactory.CreateRawImage(ctx.transform, "Portrait",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-20f, -20f), new Vector2(82f, 82f), null, Color.white);
            ctxPortraitRaw.enabled = false;

            ctxTitleTxt = Ui3ACanvasFactory.CreateText(ctx.transform, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -22f), new Vector2(-128f, 34f), "",
                Ui3ACanvasFactory.SerifBoldFont, 24, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
            ctxSubTxt = Ui3ACanvasFactory.CreateText(ctx.transform, "Sub",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -60f), new Vector2(-128f, 22f), "",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);
            ctxBodyTxt = Ui3ACanvasFactory.CreateText(ctx.transform, "Body",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(24f, -96f), new Vector2(-48f, 92f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            var actBg = Ui3ACanvasFactory.CreateImage(ctx.transform, "ActBtn",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(-48f, 44f), Ui3ACanvasFactory.SelectedFrost, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(actBg.transform, Ui3ACanvasFactory.HairlineBright, 1f);
            Ui3ACanvasFactory.CreateImage(actBg.transform, "Top",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);
            ctxActionBtnTxt = Ui3ACanvasFactory.CreateText(actBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "", Ui3ACanvasFactory.SerifBoldFont, 16, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);
            ctxActionBtn = actBg.gameObject.AddComponent<Button>();
            ctxActionBtn.targetGraphic = actBg;
            ctxActionBtn.onClick.AddListener(() =>
            {
                if (viewMode == MapViewMode.NineHeavenScroll) TryTeleportToSelectedZone();
                else if (viewMode == MapViewMode.ThreeRealmsOverview) { EnterSelectedOverviewRealm(); RefreshMapUgui(); }
                else Toast.Show("幽冥地府请通过第一重石阶或传送阵往返", 1.6f);
            });

            // 左下极简操控微注
            Ui3ACanvasFactory.CreateText(bg.transform, "Hint",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(64f, 34f), new Vector2(640f, 24f),
                "左键拖拽移图   ·   滚轮缩放（缩至最远退回三界总览）   ·   点击地标 [G] 踏云传送",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);
        }

        void OnMapPinClicked(int pinIdx)
        {
            if (pinIdx < 0 || pinIdx >= MaxMapPins) return;
            string key = mapPinKeys[pinIdx];
            if (viewMode == MapViewMode.NineHeavenScroll)
            {
                selectedZoneId = key;
                RefreshSelectedZoneMarkers();
            }
            else if (viewMode == MapViewMode.ThreeRealmsOverview)
            {
                selectedOverviewRealm = key;
            }
            else if (viewMode == MapViewMode.UnderworldScroll)
            {
                selectedUnderworldIdx = pinIdx;
            }
            Sfx.Skill();
            RefreshMapUgui();
        }

        void UpdateMapUguiPanZoom()
        {
            if (mapZoomRt == null) return;
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                float prev = zoom;
                zoom = Mathf.Clamp(zoom + scroll * 0.16f, 0.90f, 2.30f);
                if (viewMode != MapViewMode.ThreeRealmsOverview && prev <= 1.01f && zoom < 0.94f)
                {
                    SwitchView(MapViewMode.ThreeRealmsOverview);
                    RefreshMapUgui();
                    return;
                }
                zoom = Mathf.Max(1.0f, zoom);
            }

            if (Input.GetMouseButtonDown(0))
            {
                dragging = true;
                lastMousePos = Input.mousePosition;
            }
            else if (Input.GetMouseButtonUp(0))
            {
                dragging = false;
            }
            else if (dragging && Input.GetMouseButton(0))
            {
                Vector2 cur = Input.mousePosition;
                Vector2 delta = cur - lastMousePos;
                lastMousePos = cur;
                panOffset += delta;
            }

            float maxPanX = 960f * Mathf.Max(0f, zoom - 1f);
            float maxPanY = 540f * Mathf.Max(0f, zoom - 1f);
            panOffset.x = Mathf.Clamp(panOffset.x, -maxPanX, maxPanX);
            panOffset.y = Mathf.Clamp(panOffset.y, -maxPanY, maxPanY);

            mapZoomRt.localScale = new Vector3(zoom, zoom, 1f);
            mapZoomRt.anchoredPosition = panOffset;
        }

        void RefreshMapUgui()
        {
            if (mapCanvas == null) return;
            EnsureMapTextures();

            for (int i = 0; i < 4; i++)
            {
                bool sel = (int)viewMode == i;
                mapTabTxts[i].color = sel ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
                mapTabLines[i].enabled = sel;
            }

            // 右上进度摘要
            var ordered = MapDataCatalog.OrderedTiers;
            int visited = 0;
            for (int i = 0; i < ordered.Count; i++)
                if (WorldMapRegistry.GetZoneExplorationProgress(ordered[i].zoneId) > 0.01f) visited++;
            int pct = ordered.Count > 0 ? Mathf.RoundToInt(visited * 100f / ordered.Count) : 0;
            mapProgressBadgeTxt.text = $"九重探索 {visited} / {ordered.Count} ({pct}%)";

            for (int i = 0; i < MaxMapPins; i++) mapPinRts[i].gameObject.SetActive(false);
            playerPinRt.gameObject.SetActive(false);
            mapCelestialOverlayTxt.gameObject.SetActive(viewMode == MapViewMode.CelestialReserved);
            ctxCardGo.SetActive(viewMode != MapViewMode.CelestialReserved);

            Texture2D tex = viewMode == MapViewMode.ThreeRealmsOverview ? texOverview
                          : (viewMode == MapViewMode.UnderworldScroll ? texUnderworld : texNineHeaven);
            mapBackdropRaw.texture = tex;
            mapBackdropRaw.color = viewMode == MapViewMode.CelestialReserved ? new Color(0.35f, 0.38f, 0.44f, 0.65f) : Color.white;

            if (viewMode == MapViewMode.NineHeavenScroll)
            {
                var curTier = WorldMapRegistry.GetCurrentNineHeavenTier();
                var tiers = MapDataCatalog.OrderedTiers;
                for (int i = 0; i < tiers.Count && i < MaxMapPins; i++)
                {
                    var t = tiers[i];
                    if (!NineHeavenLandmarkUV.TryGetValue(t.zoneId, out Vector2 uv)) continue;
                    bool sel = t.zoneId == selectedZoneId;
                    bool isCur = curTier != null && curTier.zoneId == t.zoneId;
                    bool vis = NineHeavenDevSandbox.PlaytestFullAccessEnabled
                            || WorldMapRegistry.GetZoneExplorationProgress(t.zoneId) > 0.01f || t.activeOrder == 1;
                    PlaceMapPin(i, uv, t.zoneId, t.shortName, sel, vis);
                    if (isCur)
                    {
                        playerPinRt.gameObject.SetActive(true);
                        playerPinRt.anchoredPosition = new Vector2(uv.x * 1920f, -uv.y * 1080f + 22f);
                    }
                }

                var selTier = MapDataCatalog.GetTier(selectedZoneId) ?? (tiers.Count > 0 ? tiers[0] : null);
                if (selTier != null)
                {
                    ctxTitleTxt.text = selTier.displayName;
                    GetTierGuardianInfo(selTier.zoneId, out string monId, out string guardLabel);
                    var port = GetMiniPortrait(monId);
                    ctxPortraitRaw.texture = port;
                    ctxPortraitRaw.enabled = port != null;
                    ctxSubTxt.text = !string.IsNullOrEmpty(guardLabel) ? guardLabel : $"昆仑第 {selTier.activeOrder} 重天";
                    var wp = FindPrimaryWaypointMarker();
                    bool canTp = NineHeavenDevSandbox.PlaytestFullAccessEnabled
                              || (wp != null && wp.canTeleport) || selTier.activeOrder == 1;
                    ctxBodyTxt.text = canTp
                        ? "星官云台已点亮，可随时乘云直达此重天阶（跨幕自动无缝切场）。"
                        : "尚未抵达此重星官云台，踏临点亮后即可随时踏云传送。";
                    ctxActionBtnTxt.text = canTp ? "[G]  踏 云 传 送 至 此" : "星 官 云 台 未 点 亮";
                }
            }
            else if (viewMode == MapViewMode.ThreeRealmsOverview)
            {
                ctxPortraitRaw.enabled = false;
                for (int i = 0; i < OverviewRealmIds.Length; i++)
                    PlaceMapPin(i, OverviewPinUVs[i], OverviewRealmIds[i], OverviewRealmNames[i], selectedOverviewRealm == OverviewRealmIds[i], i < 2);

                int idx = System.Array.IndexOf(OverviewRealmIds, selectedOverviewRealm);
                if (idx < 0) idx = 0;
                ctxTitleTxt.text = OverviewRealmNames[idx];
                ctxSubTxt.text = idx == 0 ? "当前主战界域 · 共九重天阶" : (idx == 1 ? "序章界域 · 转轮殿至鬼门关" : "后续篇章界域");
                ctxBodyTxt.text = idx == 0
                    ? "自还阳松崖拾级而上，历建木、炎火、寒峰、雷泽，直面阊阖双阙巨灵神。"
                    : (idx == 1 ? "十八重阴司深渊，大圣销尽生死簿后破鬼门关重返阳世。" : "云海仙阙与东海故土将在后续大篇章开启。");
                ctxActionBtnTxt.text = idx <= 2 ? "[G]  展 开 此 界 山 河 图" : "后 续 篇 章 开 放";
            }
            else if (viewMode == MapViewMode.UnderworldScroll)
            {
                ctxPortraitRaw.enabled = false;
                for (int i = 0; i < UnderworldStops.Length && i < MaxMapPins; i++)
                    PlaceMapPin(i, UnderworldStops[i].uv, i.ToString(), UnderworldStops[i].name, selectedUnderworldIdx == i, true);
                var st = UnderworldStops[Mathf.Clamp(selectedUnderworldIdx, 0, UnderworldStops.Length - 1)];
                ctxTitleTxt.text = st.name;
                ctxSubTxt.text = st.sub;
                ctxBodyTxt.text = "幽冥十八狱旧迹：转轮殿六联浮雕、引魂冥灯、饕餮绞盘与乌铜孽镜台皆藏于此。";
                ctxActionBtnTxt.text = "幽 冥 界 域 志 录";
            }
        }

        void PlaceMapPin(int idx, Vector2 uv, string key, string label, bool selected, bool unlocked)
        {
            mapPinKeys[idx] = key;
            var rt = mapPinRts[idx];
            rt.gameObject.SetActive(true);
            rt.anchoredPosition = new Vector2(uv.x * 1920f, -uv.y * 1080f);
            mapPinLabels[idx].text = label;
            mapPinLabels[idx].color = selected ? Ui3ACanvasFactory.WarmGoldAccent : (unlocked ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey);
            mapPinDots[idx].color = selected ? Ui3ACanvasFactory.CinnabarAccent : (unlocked ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.DimGrey);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            IsOpen = false;
            InkGoldUI.UnregisterModal(ModalId);
        }

        void EnsureMapTextures()
        {
            if (texturesLoaded) return;
            texturesLoaded = true;
            texOverview = Resources.Load<Texture2D>("UI/Map/map_three_realms_overview");
            texNineHeaven = Resources.Load<Texture2D>("UI/Map/map_nine_heaven");
            texUnderworld = Resources.Load<Texture2D>("UI/Map/map_underworld");
        }

        public void Open()
        {
            if (IsOpen) return;
            InkGoldUI.CloseOtherExternalModals(ModalId);
            EnsureMapTextures();
            IsOpen = true;
            ResetPanZoom();

            string currentRealm = WorldMapRegistry.GetCurrentRealmId();
            if (currentRealm == "Underworld")
            {
                viewMode = MapViewMode.UnderworldScroll;
                selectedOverviewRealm = "Underworld";
            }
            else
            {
                viewMode = MapViewMode.NineHeavenScroll;
                selectedOverviewRealm = "NineHeaven";
                var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
                selectedZoneId = tier != null ? tier.zoneId : "NH_Z1_PineGate";
                RefreshSelectedZoneMarkers();
            }

            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && mapCanvas != null)
            {
                mapCanvas.enabled = true;
                RefreshMapUgui();
            }
            InkGoldUI.SyncCursorState();
        }

        public void OpenOverview()
        {
            if (!IsOpen) Open();
            SwitchView(MapViewMode.ThreeRealmsOverview);
        }

        public void SwitchView(MapViewMode next)
        {
            viewMode = next;
            ResetPanZoom();
            if (next == MapViewMode.NineHeavenScroll)
            {
                selectedOverviewRealm = "NineHeaven";
                RefreshSelectedZoneMarkers();
            }
            else if (next == MapViewMode.UnderworldScroll)
            {
                selectedOverviewRealm = "Underworld";
            }
            else if (next == MapViewMode.CelestialReserved)
            {
                selectedOverviewRealm = "CelestialCourt";
            }
        }

        void ResetPanZoom()
        {
            zoom = 1f;
            panOffset = Vector2.zero;
            dragging = false;
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            dragging = false;
            if (mapCanvas != null) mapCanvas.enabled = false;
            InkGoldUI.NotifyModalClosed(0.18f);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        void RefreshSelectedZoneMarkers()
        {
            WorldMapRegistry.CollectZoneMarkers(selectedZoneId, selectedZoneMarkers);
        }

        void Update()
        {
            if (MainMenu.IsOpen || GameFlow.IsModalOpen || Alchemy.IsOpen || LoreReaderUI.IsOpen || GuideSystem.IsOpen)
                return;

            if (Input.GetKeyDown(toggleKey) || Input.GetKeyDown(KeyCode.JoystickButton6))
            {
                if (IsOpen) Close();
                else if (!InkGoldUI.IsAnyModalOpen) Open();
                return;
            }

            if (!IsOpen) return;
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) UpdateMapUguiPanZoom();
            HandleWorldMapGamepadInput();
            InkGoldUI.SyncCursorState();

            if (Input.GetKeyDown(KeyCode.G) || InputPromptAdapter.GetConfirmDown() || Input.GetKeyDown(KeyCode.JoystickButton3))
            {
                if (viewMode == MapViewMode.NineHeavenScroll)
                    TryTeleportToSelectedZone();
                else if (viewMode == MapViewMode.UnderworldScroll && NineHeavenDevSandbox.PlaytestFullAccessEnabled)
                {
                    Close();
                    NineHeavenSceneRouter.EnsureExists().RouteToAct(CampaignActId.Act1_UnderworldPrologue, false);
                }
                else if (viewMode == MapViewMode.ThreeRealmsOverview)
                    EnterSelectedOverviewRealm();
            }
        }

        void HandleWorldMapGamepadInput()
        {
            if (InputPromptAdapter.GetCancelDown())
            {
                Close();
                return;
            }
            if (Input.GetKeyDown(KeyCode.JoystickButton4))
            {
                SwitchView((MapViewMode)(((int)viewMode + 3) % 4));
                Sfx.UiTabTurn();
                RefreshMapUgui();
                return;
            }
            if (Input.GetKeyDown(KeyCode.JoystickButton5))
            {
                SwitchView((MapViewMode)(((int)viewMode + 1) % 4));
                Sfx.UiTabTurn();
                RefreshMapUgui();
                return;
            }

            int step = InputPromptAdapter.GetHorizontalNavStep();
            if (step == 0) step = InputPromptAdapter.GetVerticalNavStep();
            if (step != 0)
            {
                if (viewMode == MapViewMode.NineHeavenScroll)
                {
                    var tiers = MapDataCatalog.OrderedTiers;
                    if (tiers != null && tiers.Count > 0)
                    {
                        int cur = 0;
                        for (int i = 0; i < tiers.Count; i++)
                            if (tiers[i].zoneId == selectedZoneId) { cur = i; break; }
                        cur = (cur + step + tiers.Count) % tiers.Count;
                        selectedZoneId = tiers[cur].zoneId;
                        RefreshSelectedZoneMarkers();
                        Sfx.UiClick();
                        RefreshMapUgui();
                    }
                }
                else if (viewMode == MapViewMode.ThreeRealmsOverview)
                {
                    int cur = System.Array.IndexOf(OverviewRealmIds, selectedOverviewRealm);
                    if (cur < 0) cur = 0;
                    cur = (cur + step + OverviewRealmIds.Length) % OverviewRealmIds.Length;
                    selectedOverviewRealm = OverviewRealmIds[cur];
                    Sfx.UiClick();
                    RefreshMapUgui();
                }
                else if (viewMode == MapViewMode.UnderworldScroll)
                {
                    selectedUnderworldIdx = (selectedUnderworldIdx + step + UnderworldStops.Length) % UnderworldStops.Length;
                    Sfx.UiClick();
                    RefreshMapUgui();
                }
            }

            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (InputPromptAdapter.TryGetRightStickLook(out float rx, out float ry))
            {
                panOffset += new Vector2(-rx * 420f * udt, ry * 420f * udt);
                float maxPanX = Mathf.Max(0f, (zoom - 1f) * 860f);
                float maxPanY = Mathf.Max(0f, (zoom - 1f) * 480f);
                panOffset.x = Mathf.Clamp(panOffset.x, -maxPanX, maxPanX);
                panOffset.y = Mathf.Clamp(panOffset.y, -maxPanY, maxPanY);
            }
            if (Input.GetKey(KeyCode.JoystickButton2))
                zoom = Mathf.Clamp(zoom - udt * 0.9f, 1.0f, 2.2f);
            else if (Input.GetKey(KeyCode.JoystickButton8))
                zoom = Mathf.Clamp(zoom + udt * 0.9f, 1.0f, 2.2f);
        }

        void EnterSelectedOverviewRealm()
        {
            if (selectedOverviewRealm == "NineHeaven")
                SwitchView(MapViewMode.NineHeavenScroll);
            else if (selectedOverviewRealm == "Underworld")
                SwitchView(MapViewMode.UnderworldScroll);
            else if (selectedOverviewRealm == "CelestialCourt")
                SwitchView(MapViewMode.CelestialReserved);
            else
                Toast.Show("花果山尚未开启", 1.6f);
        }

        void TryTeleportToSelectedZone()
        {
            var tier = MapDataCatalog.GetTier(selectedZoneId);
            if (tier == null) return;

            MapMarkerInfo wpMarker = FindPrimaryWaypointMarker();
            bool canTp = NineHeavenDevSandbox.PlaytestFullAccessEnabled
                      || (wpMarker != null && wpMarker.canTeleport) || tier.activeOrder == 1;
            if (!canTp)
            {
                Toast.Show($"{tier.shortName} 星官云台尚未点亮，抵达后方可踏云传送", 2.0f);
                return;
            }

            var req = new TeleportRequest
            {
                realmId = "NineHeaven",
                zoneId = tier.zoneId,
                waypointId = wpMarker != null ? wpMarker.id : tier.primaryWaypointId,
                anchorId = wpMarker != null ? wpMarker.anchorId : "",
                displayName = wpMarker != null ? wpMarker.label : $"{tier.shortName} · 星官云台",
                activeOrder = tier.activeOrder,
                legacyTierIndex = tier.ParseLegacyTierZeroBased(),
                fallbackPosition = wpMarker != null ? wpMarker.worldPosition : Vector3.zero,
                hasFallbackPosition = wpMarker != null && wpMarker.hasWorldPosition
            };

            if (TeleportService.TryTeleport(req))
                Close();
        }

        MapMarkerInfo FindPrimaryWaypointMarker()
        {
            for (int i = 0; i < selectedZoneMarkers.Count; i++)
            {
                var m = selectedZoneMarkers[i];
                if (m != null && m.kind == MapMarkerKind.Waypoint)
                    return m;
            }
            return null;
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (!IsOpen) return;
            EnsureMapTextures();
            GUI.depth = -36;

            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);
            float sw = Screen.width;
            float sh = Screen.height;

            // 1. 深青墨底衬（防止任何拉伸黑边）
            InkGoldUI.DrawPrepScreen();

            // 2. 全屏宋代暗绢山水画布（支持拖拽移图 + 滚轮缩放）
            Rect fullRect = new Rect(0f, 0f, sw, sh);
            Rect canvasRect = ComputeZoomedCanvasRect(fullRect);
            HandleCanvasPanAndZoom(fullRect);

            DrawBackdropPainting(canvasRect);

            // 3. 按当前视图绘制对应动态地标、迷雾与玩家定位光点
            switch (viewMode)
            {
                case MapViewMode.ThreeRealmsOverview:
                    DrawThreeRealmsOverviewLayer(canvasRect, s);
                    break;
                case MapViewMode.NineHeavenScroll:
                    DrawNineHeavenScrollLayer(canvasRect, s);
                    break;
                case MapViewMode.UnderworldScroll:
                    DrawUnderworldScrollLayer(canvasRect, s);
                    break;
                case MapViewMode.CelestialReserved:
                    DrawCelestialReservedLayer(fullRect, s);
                    break;
            }

            // 4. 顶部丝滑向下羽化暗墨云带（告别生硬矩形压边），确保标题与页签恒定锐利
            InkGoldUI.DrawTinted(new Rect(0f, 0f, sw, 128f * s), InkGoldUI.TopFeatheredInkBandTexture, new Color(0.014f, 0.024f, 0.030f, 0.84f));
            InkGoldUI.DrawFadeHairline(new Rect(sw * 0.03f, 98f * s, sw * 0.94f, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.36f));

            // 5. 左上极简抬头 + 朱砂小印 + 4 档无框页签
            DrawTopLeftHeaderAndTabs(s, F);

            // 6. 右上角克制进度徽标（秘境异兽 x/4 · 九重探索 xx%）
            DrawTopRightProgressBadge(sw, s, F);

            // 7. 右下角按需悬浮古铜折角卡片
            DrawBottomRightContextCard(sw, sh, s, F);

            // 8. 左下角克制微操作提示
            DrawBottomLeftHint(sh, s, F);
        }

        Rect ComputeZoomedCanvasRect(Rect full)
        {
            float aspect = 16f / 9f;
            float baseW = full.width;
            float baseH = baseW / aspect;
            if (baseH < full.height)
            {
                baseH = full.height;
                baseW = baseH * aspect;
            }

            float w = baseW * zoom;
            float h = baseH * zoom;
            float maxPanX = Mathf.Max(0f, (w - full.width) * 0.5f);
            float maxPanY = Mathf.Max(0f, (h - full.height) * 0.5f);
            panOffset.x = Mathf.Clamp(panOffset.x, -maxPanX, maxPanX);
            panOffset.y = Mathf.Clamp(panOffset.y, -maxPanY, maxPanY);

            return new Rect(
                full.center.x - w * 0.5f + panOffset.x,
                full.center.y - h * 0.5f + panOffset.y,
                w, h);
        }

        void HandleCanvasPanAndZoom(Rect full)
        {
            Event ev = Event.current;
            if (ev == null) return;

            if (ev.type == EventType.ScrollWheel && full.Contains(ev.mousePosition))
            {
                float delta = -ev.delta.y;
                if (viewMode == MapViewMode.ThreeRealmsOverview && delta > 0.1f)
                {
                    EnterSelectedOverviewRealm();
                    ev.Use();
                    return;
                }

                if ((viewMode == MapViewMode.NineHeavenScroll || viewMode == MapViewMode.UnderworldScroll)
                    && delta < -0.1f && zoom <= 1.02f)
                {
                    SwitchView(MapViewMode.ThreeRealmsOverview);
                    ev.Use();
                    return;
                }

                zoom = Mathf.Clamp(zoom + delta * 0.08f, 1.0f, 2.2f);
                ev.Use();
            }
            else if (ev.type == EventType.MouseDown && ev.button == 0 && full.Contains(ev.mousePosition))
            {
                // 避开右下角卡片区域
                if (ev.mousePosition.x < Screen.width - 330f * InkGoldUI.FitScale
                    || ev.mousePosition.y < Screen.height - 210f * InkGoldUI.FitScale)
                {
                    dragging = true;
                    lastMousePos = ev.mousePosition;
                }
            }
            else if (ev.type == EventType.MouseDrag && dragging)
            {
                Vector2 diff = ev.mousePosition - lastMousePos;
                lastMousePos = ev.mousePosition;
                panOffset += diff;
                ev.Use();
            }
            else if (ev.type == EventType.MouseUp && dragging)
            {
                dragging = false;
            }
        }

        void DrawBackdropPainting(Rect canvas)
        {
            Texture2D tex = viewMode == MapViewMode.ThreeRealmsOverview ? texOverview
                          : (viewMode == MapViewMode.UnderworldScroll ? texUnderworld
                          : (viewMode == MapViewMode.NineHeavenScroll ? texNineHeaven : texOverview));

            if (tex != null)
            {
                float tint = viewMode == MapViewMode.CelestialReserved ? 0.45f : 0.96f;
                InkGoldUI.DrawTinted(canvas, tex, new Color(tint, tint, tint, 1f));
            }
        }

        void DrawTopLeftHeaderAndTabs(float s, System.Func<float, int> F)
        {
            float padX = 36f * s;
            float topY = 16f * s;

            string title = viewMode == MapViewMode.ThreeRealmsOverview ? "三界 · 山河总览"
                         : (viewMode == MapViewMode.UnderworldScroll ? "幽冥地府 · 阴司图"
                         : (viewMode == MapViewMode.CelestialReserved ? "天庭 · 三十三天" : "九重天 · 山河图"));

            InkGoldUI.DrawText(new Rect(padX, topY, 380f * s, 42f * s), title,
                InkGoldUI.BrushFont, F(34), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            // 留足字宽余量，确保朱砂「图」印与书画标题绝不重叠
            float titleVisualWidth = title.Length * 32.5f * s;
            float sealX = padX + titleVisualWidth + 14f * s;
            InkGoldUI.DrawCinnabarSeal(new Rect(sealX, topY + 10f * s, 22f * s, 22f * s), "图", 0.90f);

            // 4 档极简无框页签：三界总览 | 天庭 | 九重天 | 幽冥地府
            float tabY = topY + 46f * s;
            float tx = padX;
            DrawCleanTab(ref tx, tabY, 86f * s, "三界总览", viewMode == MapViewMode.ThreeRealmsOverview, true, F(15.5f),
                () => SwitchView(MapViewMode.ThreeRealmsOverview));
            DrawCleanTab(ref tx, tabY, 64f * s, "天庭", viewMode == MapViewMode.CelestialReserved, true, F(15.5f),
                () => SwitchView(MapViewMode.CelestialReserved));
            DrawCleanTab(ref tx, tabY, 74f * s, "九重天", viewMode == MapViewMode.NineHeavenScroll, true, F(15.5f),
                () => SwitchView(MapViewMode.NineHeavenScroll));
            DrawCleanTab(ref tx, tabY, 86f * s, "幽冥地府", viewMode == MapViewMode.UnderworldScroll, true, F(15.5f),
                () => SwitchView(MapViewMode.UnderworldScroll));
        }

        void DrawCleanTab(ref float x, float y, float w, string label, bool active, bool enabled, int fontSize, System.Action onClick)
        {
            Rect r = new Rect(x, y, w, 30f * InkGoldUI.FitScale);
            bool hov = enabled && r.Contains(Event.current.mousePosition);
            Color col = active ? InkGoldUI.GoldBright : (hov ? InkGoldUI.JadeWhite : InkGoldUI.InkMuted);
            InkGoldUI.DrawText(r, label, InkGoldUI.ScrollFont, fontSize, col, TextAnchor.MiddleCenter);
            if (active)
                InkGoldUI.DrawFadeHairline(new Rect(r.x + 4f, r.yMax - 2f, r.width - 8f, 1.5f), InkGoldUI.GoldBright);

            if (enabled && GUI.Button(r, GUIContent.none, GUIStyle.none))
                onClick?.Invoke();

            x += w + 12f * InkGoldUI.FitScale;
        }

        void DrawTopRightProgressBadge(float sw, float s, System.Func<float, int> F)
        {
            AchievementTracker.GetOptionalBossProgress(out int optDone, out int optTotal);
            float avgExplore = ComputeNineHeavenExplorationPct();
            float bw = 276f * s;
            float bh = 34f * s;
            Rect badge = new Rect(sw - bw - 34f * s, 22f * s, bw, bh);
            InkGoldUI.DrawUisilanSlot(badge, false, false, true, InkGoldUI.GoldSoft);
            InkGoldUI.DrawText(badge, $"秘境异兽 {optDone} / {optTotal}   ·   九重探索 {Mathf.RoundToInt(avgExplore * 100f)}%",
                InkGoldUI.ScrollFont, F(13.5f), InkGoldUI.Ivory, TextAnchor.MiddleCenter);
        }

        float ComputeNineHeavenExplorationPct()
        {
            var tiers = MapDataCatalog.OrderedTiers;
            if (tiers.Count == 0) return 0f;
            float sum = 0f;
            for (int i = 0; i < tiers.Count; i++)
                sum += WorldMapRegistry.GetZoneExplorationProgress(tiers[i].zoneId);
            return sum / tiers.Count;
        }

        // =====================================================================
        // 第一级：三界 · 山河总览
        // =====================================================================

        void DrawThreeRealmsOverviewLayer(Rect canvas, float s)
        {
            int F(float sz) => Mathf.RoundToInt(sz * s);

            // 4 个大界域点击热区与古画题签
            DrawOverviewRealmLabel(canvas, new Vector2(0.11f, 0.72f), "幽冥地府", "", "Underworld", true, s, F);
            DrawOverviewRealmLabel(canvas, new Vector2(0.36f, 0.39f), "昆仑九重天", "", "NineHeaven", true, s, F);
            DrawOverviewRealmLabel(canvas, new Vector2(0.665f, 0.145f), "天庭 · 三十三天", "[ 敬请期待 ]", "CelestialCourt", false, s, F);
            DrawOverviewRealmLabel(canvas, new Vector2(0.90f, 0.36f), "花果山", "[ 未开启 ]", "HuaguoMountain", false, s, F);

            // 实时定位玩家所处界域与大致重位
            string curRealm = WorldMapRegistry.GetCurrentRealmId();
            Vector2 playerUv;
            string curTag;
            if (curRealm == "Underworld")
            {
                playerUv = new Vector2(0.22f, 0.80f);
                curTag = "当前所在 · 幽冥地府";
            }
            else
            {
                var tier = WorldMapRegistry.GetCurrentNineHeavenTier();
                int ord = tier != null ? Mathf.Clamp(tier.activeOrder, 1, 9) : 1;
                float t01 = (ord - 1) / 8f;
                // 沿总览图昆仑登天梯自左下松崖 (0.42, 0.70) 盘升至双阙 (0.60, 0.27)
                playerUv = Vector2.Lerp(new Vector2(0.415f, 0.695f), new Vector2(0.605f, 0.275f), t01);
                curTag = $"当前所在 · 第{InkGoldUI.ToChineseNumeral(ord, false)}重";
            }

            Vector2 pt = UVToScreen(canvas, playerUv);
            DrawPulsingPlayerBeacon(pt, s);

            float pillW = 148f * s;
            Rect tagR = new Rect(pt.x - pillW * 0.5f, pt.y - 42f * s, pillW, 24f * s);
            InkGoldUI.DrawUisilanSlot(tagR, true, false, true, InkGoldUI.GoldBright);
            InkGoldUI.DrawText(tagR, curTag, InkGoldUI.SansFont, F(12), InkGoldUI.GoldBright, TextAnchor.MiddleCenter);
        }

        void DrawOverviewRealmLabel(Rect canvas, Vector2 uv, string title, string sub, string realmId,
            bool vertical, float s, System.Func<float, int> F)
        {
            Vector2 pt = UVToScreen(canvas, uv);
            bool sel = selectedOverviewRealm == realmId;
            Rect hit = vertical
                ? new Rect(pt.x - 24f * s, pt.y - 60f * s, 48f * s, 124f * s)
                : new Rect(pt.x - 95f * s, pt.y - 24f * s, 190f * s, 52f * s);

            bool hov = hit.Contains(Event.current.mousePosition);
            if (sel || hov)
                InkGoldUI.DrawInkBrushBack(new Rect(hit.x - 10f * s, hit.y - 4f * s, hit.width + 20f * s, hit.height + 8f * s),
                    new Color(0.02f, 0.032f, 0.038f, 0.76f));

            Color tc = sel ? InkGoldUI.GoldBright : (hov ? InkGoldUI.JadeWhite : new Color(0.86f, 0.84f, 0.78f, 0.88f));
            if (vertical)
            {
                DrawVerticalCartographyLabel(pt, title, F(21), tc, s);
            }
            else
            {
                InkGoldUI.DrawText(new Rect(hit.x, hit.y, hit.width, 28f * s), title,
                    InkGoldUI.ScrollFont, F(19), tc, TextAnchor.MiddleCenter, FontStyle.Normal, true);
                if (!string.IsNullOrEmpty(sub))
                    InkGoldUI.DrawText(new Rect(hit.x, hit.y + 26f * s, hit.width, 20f * s), sub,
                        InkGoldUI.SansFont, F(12), InkGoldUI.InkMuted, TextAnchor.MiddleCenter);
            }

            if (GUI.Button(hit, GUIContent.none, GUIStyle.none))
            {
                if (selectedOverviewRealm == realmId)
                    EnterSelectedOverviewRealm();
                else
                    selectedOverviewRealm = realmId;
            }
        }

        // =====================================================================
        // 第二级：九重天 · 山河图（9 重真实宋代工笔地貌 + 动态暗墨烟雾迷雾）
        // =====================================================================

        void DrawNineHeavenScrollLayer(Rect canvas, float s)
        {
            int F(float sz) => Mathf.RoundToInt(sz * s);
            var tiers = MapDataCatalog.OrderedTiers;
            var currentTier = WorldMapRegistry.GetCurrentNineHeavenTier();
            string curZoneId = currentTier != null ? currentTier.zoneId : "NH_Z1_PineGate";

            // 1. 先在未揭示区域铺一层极克制的暗青墨飘渺烟雾（保留远山轮廓美感，绝不挡成灰块）
            float fogDrift = Mathf.Sin(Time.unscaledTime * 0.35f) * 8f * s;
            for (int i = 0; i < tiers.Count; i++)
            {
                var t = tiers[i];
                if (WorldMapRegistry.IsZoneFogRevealed(t.zoneId)) continue;
                if (!NineHeavenLandmarkUV.TryGetValue(t.zoneId, out var uv)) continue;
                Vector2 pt = UVToScreen(canvas, uv);
                float fogSz = 165f * s * zoom;
                InkGoldUI.DrawTinted(new Rect(pt.x - fogSz * 0.5f + fogDrift, pt.y - fogSz * 0.45f, fogSz, fogSz * 0.85f),
                    InkGoldUI.FogWispTexture, new Color(0.03f, 0.052f, 0.060f, 0.58f));
            }

            // 2. 绘制 9 重古画竖排题签与交互光点
            for (int i = 0; i < tiers.Count; i++)
            {
                var t = tiers[i];
                if (!NineHeavenLandmarkUV.TryGetValue(t.zoneId, out var uv)) continue;

                Vector2 pt = UVToScreen(canvas, uv);
                bool revealed = WorldMapRegistry.IsZoneFogRevealed(t.zoneId);
                bool isCurrent = t.zoneId == curZoneId;
                bool isSelected = t.zoneId == selectedZoneId;

                if (isCurrent)
                {
                    DrawPulsingPlayerBeacon(pt, s);
                }
                else
                {
                    float dotSz = (isSelected ? 14f : 9f) * s;
                    if (isSelected)
                    {
                        float hSz = 46f * s;
                        InkGoldUI.DrawTinted(new Rect(pt.x - hSz * 0.5f, pt.y - hSz * 0.5f, hSz, hSz),
                            InkGoldUI.SoftHaloTexture, new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.42f));
                    }
                    Color dotCol = revealed ? InkGoldUI.GoldBright : new Color(0.54f, 0.64f, 0.63f, 0.62f);
                    InkGoldUI.Fill(new Rect(pt.x - dotSz * 0.5f, pt.y - dotSz * 0.5f, dotSz, dotSz), dotCol);
                }

                // 竖排古画题签（位于地标旁侧，带极淡深墨衬底）
                Vector2 labelPt = pt + new Vector2(30f * s, -8f * s);
                string compactLabel = t.shortName;
                Color labelCol = isSelected ? InkGoldUI.GoldBright
                               : (isCurrent ? InkGoldUI.JadeWhite
                               : (revealed ? new Color(0.88f, 0.86f, 0.80f, 0.92f) : new Color(0.68f, 0.72f, 0.70f, 0.68f)));

                DrawVerticalCartographyLabel(labelPt, compactLabel, F(15), labelCol, s, showPlaque: true, highlight: isSelected || isCurrent);

                // 点击热区覆盖地标与题签
                Rect hit = new Rect(pt.x - 36f * s, pt.y - 44f * s, 92f * s, 88f * s);
                if (GUI.Button(hit, GUIContent.none, GUIStyle.none))
                {
                    selectedZoneId = t.zoneId;
                    RefreshSelectedZoneMarkers();
                }
            }
        }

        // =====================================================================
        // 第二级：幽冥地府 · 阴司图
        // =====================================================================

        void DrawUnderworldScrollLayer(Rect canvas, float s)
        {
            int F(float sz) => Mathf.RoundToInt(sz * s);
            bool inUnderworld = WorldMapRegistry.GetCurrentRealmId() == "Underworld";

            for (int i = 0; i < UnderworldStops.Length; i++)
            {
                var stop = UnderworldStops[i];
                Vector2 pt = UVToScreen(canvas, stop.uv);
                bool sel = i == selectedUnderworldIdx;

                if (inUnderworld && i == 0)
                    DrawPulsingPlayerBeacon(pt, s);
                else
                {
                    float dSz = (sel ? 12f : 8f) * s;
                    InkGoldUI.Fill(new Rect(pt.x - dSz * 0.5f, pt.y - dSz * 0.5f, dSz, dSz),
                        sel ? InkGoldUI.GoldBright : InkGoldUI.KunlunCyan);
                }

                float lw = 158f * s;
                Rect lr = new Rect(pt.x - lw * 0.5f, pt.y + 12f * s, lw, 24f * s);
                InkGoldUI.DrawInkBrushBack(lr, new Color(0.018f, 0.028f, 0.034f, 0.78f));
                InkGoldUI.DrawText(lr, stop.name, InkGoldUI.ScrollFont, F(13.5f),
                    sel ? InkGoldUI.GoldBright : InkGoldUI.JadeWhite, TextAnchor.MiddleCenter);

                if (GUI.Button(new Rect(pt.x - 54f * s, pt.y - 26f * s, 108f * s, 66f * s), GUIContent.none, GUIStyle.none))
                    selectedUnderworldIdx = i;
            }
        }

        void DrawCelestialReservedLayer(Rect full, float s)
        {
            int F(float sz) => Mathf.RoundToInt(sz * s);
            float w = 440f * s, h = 156f * s;
            Rect card = new Rect((full.width - w) * 0.5f, (full.height - h) * 0.46f, w, h);
            InkGoldUI.Fill(card, new Color(0.018f, 0.028f, 0.034f, 0.86f));
            InkGoldUI.DrawUisilanSlot(card, false, false, true, InkGoldUI.GoldBright);
            InkGoldUI.DrawText(new Rect(card.x, card.y + 24f * s, card.width, 38f * s),
                "天 庭 · 三 十 三 天", InkGoldUI.BrushFont, F(30), InkGoldUI.GoldBright, TextAnchor.MiddleCenter);
            InkGoldUI.DrawFadeHairline(new Rect(card.x + 48f * s, card.y + 72f * s, card.width - 96f * s, 1f), InkGoldUI.GoldSoft);
            InkGoldUI.DrawText(new Rect(card.x + 28f * s, card.y + 84f * s, card.width - 56f * s, 54f * s),
                "南天门、天街、瑶池与凌霄宝殿隐于金云之上。\n破九重阊阖双阙、败巨灵神后将直面天庭大世界。",
                InkGoldUI.ScrollFont, F(15), InkGoldUI.Ivory, TextAnchor.MiddleCenter);
        }

        // =====================================================================
        // 右下角按需悬浮乌丝栏地标详卡 & 左下微提示
        // =====================================================================

        void DrawBottomRightContextCard(float sw, float sh, float s, System.Func<float, int> F)
        {
            if (viewMode == MapViewMode.CelestialReserved) return;

            bool hasGuardian = false;
            string guardianMonId = null, guardianLabel = null;
            if (viewMode == MapViewMode.NineHeavenScroll)
            {
                var tierCheck = MapDataCatalog.GetTier(selectedZoneId) ?? MapDataCatalog.GetTierByActiveOrder(1);
                if (tierCheck != null)
                {
                    GetTierGuardianInfo(tierCheck.zoneId, out guardianMonId, out guardianLabel);
                    hasGuardian = !string.IsNullOrEmpty(guardianMonId);
                }
            }

            float cw = (hasGuardian ? 376f : 308f) * s;
            float ch = (hasGuardian ? 196f : 176f) * s;
            Rect card = new Rect(sw - cw - 34f * s, sh - ch - 34f * s, cw, ch);
            InkGoldUI.Fill(card, new Color(0.016f, 0.026f, 0.032f, 0.88f));
            InkGoldUI.DrawUisilanSlot(card, false, false, true, InkGoldUI.GoldSoft);

            if (viewMode == MapViewMode.ThreeRealmsOverview)
            {
                string title, sub, desc, btnLabel;
                bool canEnter = true;
                if (selectedOverviewRealm == "Underworld")
                {
                    title = "幽冥地府 · 十八狱";
                    sub = "下界起点 · 转轮殿至鬼门关";
                    desc = "破幽冥十八狱、闯鬼门关而出的苍古阴司地界。";
                    btnLabel = "[ 点击 ] 展开幽冥阴司图";
                }
                else if (selectedOverviewRealm == "CelestialCourt")
                {
                    title = "天庭 · 三十三天";
                    sub = "云巅天界 · 敬请期待";
                    desc = "南天门外诸神驻守，待踏破九重金顶后开启。";
                    btnLabel = "[ 查看 ] 天庭预留卷";
                }
                else if (selectedOverviewRealm == "HuaguoMountain")
                {
                    title = "花果山 · 水帘洞";
                    sub = "东海傲来 · 暂未开启";
                    desc = "东胜神洲海外仙山，留待后续章节开放归乡。";
                    btnLabel = "暂未开启";
                    canEnter = false;
                }
                else
                {
                    var curTier = WorldMapRegistry.GetCurrentNineHeavenTier();
                    title = "九重天 · 昆仑古道";
                    sub = curTier != null ? $"当前身处：第{InkGoldUI.ToChineseNumeral(curTier.activeOrder, false)}重 · {curTier.shortName}" : "当前身处：第一重 · 还阳松崖";
                    desc = "破幽冥而出，沿昆仑九重登天梯直指云巅南天门。";
                    btnLabel = "[ 点击 ] 展开九重山河图";
                }

                DrawCardContent(card, title, sub, desc, btnLabel, canEnter, s, F, EnterSelectedOverviewRealm);
                return;
            }

            if (viewMode == MapViewMode.NineHeavenScroll)
            {
                var tier = MapDataCatalog.GetTier(selectedZoneId) ?? MapDataCatalog.GetTierByActiveOrder(1);
                if (tier == null) return;

                bool revealed = WorldMapRegistry.IsZoneFogRevealed(tier.zoneId);
                var wp = FindPrimaryWaypointMarker();
                bool canTp = (wp != null && wp.canTeleport) || tier.activeOrder == 1;
                var curTier = WorldMapRegistry.GetCurrentNineHeavenTier();
                float elev = curTier != null && curTier.zoneId == tier.zoneId
                    ? WorldMapRegistry.GetCurrentElevationMeters()
                    : tier.v3ElevationStartM;

                string title = $"{tier.shortName} · 星官云台";
                string sub = $"第{InkGoldUI.ToChineseNumeral(tier.activeOrder, false)}重  ·  海拔 {Mathf.RoundToInt(elev)}m";
                string desc = !string.IsNullOrEmpty(tier.subtitle) ? tier.subtitle
                            : (revealed ? "已点亮星官云台，可随时踏云归来。" : "迷雾未散，抵达点亮星官云台后可开启传送。");
                string btn = canTp ? "[ G ] 踏云传送" : "云台未点亮";

                if (hasGuardian)
                {
                    Texture2D portTex = GetMiniPortrait(guardianMonId);
                    float portW = 94f * s;
                    if (portTex != null)
                        GUI.DrawTexture(new Rect(card.x + 8f * s, card.y + 10f * s, portW, card.height - 20f * s), portTex, ScaleMode.ScaleToFit, true);
                    int kills = AchievementTracker.GetMonsterKillCount(guardianMonId);
                    string bossNote = kills > 0 ? $"{guardianLabel}（已伏诛）" : $"{guardianLabel}（盘踞中）";
                    Rect textArea = new Rect(card.x + portW + 8f * s, card.y, card.width - portW - 8f * s, card.height);
                    DrawCardContent(textArea, title, sub, desc + "\n" + bossNote, btn, canTp, s, F, TryTeleportToSelectedZone);
                }
                else
                {
                    DrawCardContent(card, title, sub, desc, btn, canTp, s, F, TryTeleportToSelectedZone);
                }
                return;
            }

            if (viewMode == MapViewMode.UnderworldScroll)
            {
                int idx = Mathf.Clamp(selectedUnderworldIdx, 0, UnderworldStops.Length - 1);
                var stop = UnderworldStops[idx];
                DrawCardContent(card, stop.name, stop.sub, "幽冥旧路，穿鬼门关即抵昆仑第一重还阳松崖。",
                    "返回三界总览", true, s, F, () => SwitchView(MapViewMode.ThreeRealmsOverview));
            }
        }

        void DrawCardContent(Rect card, string title, string sub, string desc, string btnLabel, bool btnEnabled,
            float s, System.Func<float, int> F, System.Action onClick)
        {
            InkGoldUI.DrawText(new Rect(card.x + 16f * s, card.y + 14f * s, card.width - 32f * s, 28f * s),
                title, InkGoldUI.ScrollFont, F(18), InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
            InkGoldUI.DrawText(new Rect(card.x + 16f * s, card.y + 42f * s, card.width - 32f * s, 20f * s),
                sub, InkGoldUI.SansFont, F(12.5f), InkGoldUI.KunlunCyan, TextAnchor.MiddleCenter);
            InkGoldUI.DrawFadeHairline(new Rect(card.x + 24f * s, card.y + 68f * s, card.width - 48f * s, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.42f));
            InkGoldUI.DrawWrappedText(new Rect(card.x + 20f * s, card.y + 74f * s, card.width - 40f * s, 44f * s),
                desc, InkGoldUI.ScrollFont, F(13.5f), InkGoldUI.JadeWhite, TextAnchor.UpperCenter);

            Rect btnR = new Rect(card.x + 24f * s, card.yMax - 46f * s, card.width - 48f * s, 32f * s);
            if (InkGoldUI.DrawPrepButton(btnR, btnLabel, F(14.5f), btnEnabled))
                onClick?.Invoke();
        }

        void DrawBottomLeftHint(float sh, float s, System.Func<float, int> F)
        {
            string hint = viewMode == MapViewMode.ThreeRealmsOverview
                ? "[ 点击界域 / 滚轮放大 ] 进入分界山河图   ·   [ Esc ] 返回"
                : "[ 拖拽 ] 移图   ·   [ 滚轮 ] 缩放 / 退回三界总览   ·   [ G ] 踏云传送   ·   [ Esc ] 返回";
            InkGoldUI.DrawText(new Rect(34f * s, sh - 34f * s, Screen.width * 0.65f, 22f * s),
                hint, InkGoldUI.SansFont, F(12.5f), new Color(0.76f, 0.78f, 0.76f, 0.78f), TextAnchor.MiddleLeft);
        }

        // =====================================================================
        // 辅助绘制：竖排古画题签 & 呼吸玉青定位光点
        // =====================================================================

        static Vector2 UVToScreen(Rect canvas, Vector2 uv)
        {
            return new Vector2(canvas.x + canvas.width * uv.x, canvas.y + canvas.height * uv.y);
        }

        static void DrawPulsingPlayerBeacon(Vector2 pt, float s)
        {
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 3.0f);
            float haloSz = 62f * s * pulse;
            InkGoldUI.DrawTinted(new Rect(pt.x - haloSz * 0.5f, pt.y - haloSz * 0.5f, haloSz, haloSz),
                InkGoldUI.SoftHaloTexture, new Color(0.45f, 0.82f, 0.76f, 0.62f));

            float innerSz = 22f * s;
            InkGoldUI.DrawTinted(new Rect(pt.x - innerSz * 0.5f, pt.y - innerSz * 0.5f, innerSz, innerSz),
                InkGoldUI.SoftHaloTexture, new Color(0.74f, 0.94f, 0.90f, 0.82f));

            float core = 7f * s;
            InkGoldUI.Fill(new Rect(pt.x - core * 0.5f, pt.y - core * 0.5f, core, core), InkGoldUI.Cinnabar);
        }

        static void DrawVerticalCartographyLabel(Vector2 center, string text, int fontSize, Color col, float s,
            bool showPlaque = false, bool highlight = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            float charH = fontSize * 1.12f;
            float totalH = text.Length * charH + 8f * s;
            float w = fontSize + 10f * s;
            Rect box = new Rect(center.x - w * 0.5f, center.y - totalH * 0.5f, w, totalH);

            if (showPlaque)
            {
                InkGoldUI.Fill(box, new Color(0.018f, 0.028f, 0.034f, highlight ? 0.84f : 0.68f));
                Color edge = highlight
                    ? new Color(InkGoldUI.GoldBright.r, InkGoldUI.GoldBright.g, InkGoldUI.GoldBright.b, 0.72f)
                    : new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.34f);
                InkGoldUI.Fill(new Rect(box.x, box.y, box.width, 1f), edge);
                InkGoldUI.Fill(new Rect(box.x, box.yMax - 1f, box.width, 1f), edge);
                InkGoldUI.Fill(new Rect(box.x, box.y, 1f, box.height), edge);
                InkGoldUI.Fill(new Rect(box.xMax - 1f, box.y, 1f, box.height), edge);
            }

            float y = box.y + 4f * s;
            for (int i = 0; i < text.Length; i++)
            {
                InkGoldUI.DrawText(new Rect(box.x, y, box.width, charH), text[i].ToString(),
                    InkGoldUI.ScrollFont, fontSize, col, TextAnchor.MiddleCenter, FontStyle.Normal, true);
                y += charH;
            }
        }
    }
}
