using UnityEngine;
using UnityEngine.UI;
using Zaomeng.Systems.CameraRig;
using Zaomeng.Systems.Narrative;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Cutscene
{
    /// <summary>
    /// 《忆西游》影集影院与九卷《九门断史》典籍赏读界面（完整收录 4 支主线/秘卷大片 + 6 支 1080p 宋刻鎏金 Boss 实拍登场过场）：
    /// - 主线大片（4 支）：卷零《完整世界观主题大片》、卷一《松阴错勾》、卷二《断斧唤云》、秘卷《霜客 · 雪亭绝笔》；
    /// - 妖王登场（6 支）：B01 巨灵神、B02 毕方影、B03 独足夔影、B04 苍角土蝼首、B05 黑金大圣指双阙、B06 南天门仙阵；
    /// - 第二页签内置九卷《九门断史》全卷典籍赏读，无缝联动 S 级灵魂文案与已收集进度。
    /// </summary>
    public sealed class CinematicGalleryUI : MonoBehaviour
    {
        const string ModalId = "CinematicGalleryUI";
        const int MaxVisibleFilmRows = 6;

        public static CinematicGalleryUI Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;

        sealed class FilmEntry
        {
            public string volTag;
            public string title;
            public string subtitle;
            public string fileName;
            public string unlockFlag; // 空表示常驻解锁
            public bool alwaysUnlocked;
            public bool isBossIntro;
            public string durationLabel;
            public string synopsis;
        }

        static readonly FilmEntry[] StoryFilms =
        {
            new FilmEntry
            {
                volTag = "卷零",
                title = "忆西游 · 完整世界观主题大片",
                subtitle = "绝地天通 · 独步九天",
                fileName = "YiXiYou_ThemeOverture_57s_1080p.mp4",
                alwaysUnlocked = true,
                durationLabel = "00:57 · 1080p",
                synopsis = "十八重阴司冥火之外，九重古阶隐于云海。少年石猴销尽生死簿，踏石梯而上，直面双阙巨将与苍穹尽头的碧色南天门。"
            },
            new FilmEntry
            {
                volTag = "卷一",
                title = "松阴错勾 · 闹森罗销生死",
                subtitle = "序章 · 地府回溯导演剪辑版",
                fileName = "YiXiYou_Prologue01_DirectorCut_1080p.mp4",
                alwaysUnlocked = true,
                durationLabel = "00:44 · 1080p",
                synopsis = "魂字第一千三百五十号，该寿三百四十二岁？金箍棒碎森罗转轮，一笔销尽阴司旧籍，开启九重登阶之路。"
            },
            new FilmEntry
            {
                volTag = "卷二",
                title = "断斧唤云 · 遥望南天门",
                subtitle = "上篇终幕 · 破巨灵唤筋斗云",
                fileName = "YiXiYou_Ending02_CloudSouthGate_1080p.mp4",
                unlockFlag = "CS_PLAYED:CS_NH_08_SOUTH_GATE_EPILOGUE",
                alwaysUnlocked = true,
                durationLabel = "00:50 · 1080p V11",
                synopsis = "宣花大斧断于阊阖双阙，九重古禁尽散。筋斗云重归足下，碧色琉璃南天门与三十三天宫在万丈霞光中缓缓开启。"
            },
            new FilmEntry
            {
                volTag = "秘卷",
                title = "霜客 · 雪亭绝笔",
                subtitle = "隐藏记忆 · 寒峰三百载未寄简",
                fileName = "YiXiYou_Memory_FrostPavilion_1080p.mp4",
                unlockFlag = "FLAG_SQ_NH_Z5_01_DONE",
                alwaysUnlocked = true,
                durationLabel = "00:25 · 1080p V11",
                synopsis = "大旱三年，求雨青词烧尽千卷而天门不开。他撑过了炎火烽台，却折在第五重风雪避风亭——只留一句问天：天上，到底冷不冷？"
            }
        };

        static FilmEntry[] cachedBossFilms;

        static FilmEntry[] GetBossIntroFilms()
        {
            if (cachedBossFilms != null) return cachedBossFilms;
            var src = BossCinematicDirector.BossIntroCatalog;
            cachedBossFilms = new FilmEntry[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var b = src[i];
                cachedBossFilms[i] = new FilmEntry
                {
                    volTag = b.code,
                    title = b.title,
                    subtitle = b.subtitle,
                    fileName = b.fileName,
                    unlockFlag = BossCinematicDirector.BossIntroFlagPrefix + b.code,
                    alwaysUnlocked = true,
                    isBossIntro = true,
                    durationLabel = b.durationLabel,
                    synopsis = b.synopsis
                };
            }
            return cachedBossFilms;
        }

        FilmEntry[] GetCurrentFilmList() => filmCategory == 0 ? StoryFilms : GetBossIntroFilms();

        bool open;
        float openAnim;
        int activeTab;      // 0 = 典藏影集, 1 = 九门断史
        int filmCategory;   // 0 = 主线大片 (4), 1 = 六大 Boss 实拍登场 (6)
        int selectedFilmIdx;
        int selectedLoreIdx;
        Vector2 loreScroll;
        bool revealAllLorePreview;

        // V3.1 典藏影集 & 九门断史 UGUI 缓存（零 OnGUI）
        Canvas uguiCanvas;
        CanvasGroup uguiGroup;
        Text headerSealTxt, headerTitleTxt;
        Text tabFilmTxt, tabLoreTxt;
        Image tabFilmLine, tabLoreLine;
        GameObject filmsRootGo, loreRootGo;
        Text subCatStoryTxt, subCatBossTxt;
        Image subCatStoryLine, subCatBossLine;
        readonly GameObject[] filmRowRoots = new GameObject[MaxVisibleFilmRows];
        readonly Image[] filmRowBgs = new Image[MaxVisibleFilmRows];
        readonly Image[] filmRowBars = new Image[MaxVisibleFilmRows];
        readonly Text[] filmRowSeals = new Text[MaxVisibleFilmRows];
        readonly Text[] filmRowNames = new Text[MaxVisibleFilmRows];
        readonly Text[] filmRowSubs = new Text[MaxVisibleFilmRows];
        Text filmSubTxt, filmTitleTxt, filmSynTxt, filmSpecTxt, filmPlayBtnTxt;
        Button filmPlayBtn;

        const int MaxLoreRows = 10;
        Text loreProgressTxt, loreRevealBtnTxt;
        readonly Image[] loreRowBgs = new Image[MaxLoreRows];
        readonly Image[] loreRowBars = new Image[MaxLoreRows];
        readonly Text[] loreRowTxts = new Text[MaxLoreRows];
        Text loreDetailTitleTxt, loreDetailBodyTxt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
            cachedBossFilms = null;
        }

        public static CinematicGalleryUI EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<CinematicGalleryUI>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<CinematicGalleryUI>();
            return Instance;
        }

        public static void OpenGallery(int initialTab = 0, int initialFilmCategory = 0)
        {
            var inst = EnsureExists();
            if (inst == null) return;
            inst.activeTab = Mathf.Clamp(initialTab, 0, 1);
            inst.filmCategory = Mathf.Clamp(initialFilmCategory, 0, 1);
            inst.selectedFilmIdx = 0;
            inst.Open();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            NineHeavenNarrativeSTierCatalog.EnsureLoaded();
            InkGoldUI.RegisterModal(ModalId, () => open, () => open, Close, escPriority: 92);
            if (!Application.isBatchMode) EnsureUgui();
        }

        void EnsureUgui()
        {
            if (uguiCanvas != null) return;
            uguiCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_GalleryCanvas",
                Ui3ACanvasFactory.SortMainMenu - 14, interactive: true, out uguiGroup);
            uguiGroup.alpha = 0f;
            uguiCanvas.enabled = false;

            var bg = Ui3ACanvasFactory.CreateImage(uguiCanvas.transform, "Backdrop",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.032f, 0.036f, 0.044f, 0.96f), raycast: true);

            // 顶部极简导航栏
            Ui3ACanvasFactory.CreateV3TinySeal(bg.transform, "Seal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(88f, -64f), 32f, "影", out headerSealTxt);
            headerTitleTxt = Ui3ACanvasFactory.CreateText(bg.transform, "Title",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(134f, -64f), new Vector2(380f, 40f), "忆西游 · 典藏影集",
                Ui3ACanvasFactory.SerifBoldFont, 28, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

            BuildGalleryTab(bg.transform, "TabFilm", new Vector2(540f, -64f), "典 藏 影 集 (10)", 0, out tabFilmTxt, out tabFilmLine);
            BuildGalleryTab(bg.transform, "TabLore", new Vector2(738f, -64f), "九 门 断 史", 1, out tabLoreTxt, out tabLoreLine);

            var closeBg = Ui3ACanvasFactory.CreateImage(bg.transform, "CloseBtn",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-88f, -64f), new Vector2(114f, 34f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(closeBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateText(closeBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "返 回 [Esc]", Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
            var closeBtn = closeBg.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeBg;
            closeBtn.onClick.AddListener(Close);

            Ui3ACanvasFactory.CreateHairline(bg.transform, "HdrLine",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -114f), new Vector2(-176f, 1f), Ui3ACanvasFactory.HairlineSoft);

            // ── 页签 0：典藏影集（双子分类：主线大片 4 支 + 六大 Boss 实拍登场 6 支） ──
            var fRoot = Ui3ACanvasFactory.CreateRect(bg.transform, "FilmsRoot",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            filmsRootGo = fRoot.gameObject;

            BuildFilmSubCat(fRoot, "SubStory", new Vector2(88f, -152f), "主 线 大 片 (4)", 0, out subCatStoryTxt, out subCatStoryLine);
            BuildFilmSubCat(fRoot, "SubBoss", new Vector2(288f, -152f), "六 大 Boss 登 场 (6)", 1, out subCatBossTxt, out subCatBossLine);

            for (int i = 0; i < MaxVisibleFilmRows; i++)
            {
                int captured = i;
                var row = Ui3ACanvasFactory.CreateImage(fRoot, "FilmRow_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(88f, -196f - i * 108f), new Vector2(640f, 96f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
                Ui3ACanvasFactory.CreateBorderFrame(row.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
                var bar = Ui3ACanvasFactory.CreateImage(row.transform, "Bar",
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);
                Ui3ACanvasFactory.CreateV3TinySeal(row.transform, "Seal",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(18f, 0f), 38f, "影", out filmRowSeals[i]);
                filmRowNames[i] = Ui3ACanvasFactory.CreateText(row.transform, "Name",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(72f, -16f), new Vector2(-88f, 32f), "",
                    Ui3ACanvasFactory.SerifBoldFont, 21, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
                filmRowSubs[i] = Ui3ACanvasFactory.CreateText(row.transform, "Sub",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(72f, 14f), new Vector2(-88f, 26f), "",
                    Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);
                var btn = row.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => { selectedFilmIdx = captured; Sfx.UiClick(); RefreshUgui(); });
                filmRowRoots[i] = row.gameObject;
                filmRowBgs[i] = row;
                filmRowBars[i] = bar;
            }

            var fDet = Ui3ACanvasFactory.CreateImage(fRoot, "FilmDetail",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(780f, -196f), new Vector2(-868f, 640f), Ui3ACanvasFactory.ObsidianSlot);
            Ui3ACanvasFactory.CreateBorderFrame(fDet.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateImage(fDet.transform, "TopLine",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2.5f), Ui3ACanvasFactory.CinnabarAccent);

            filmSubTxt = Ui3ACanvasFactory.CreateText(fDet.transform, "Sub",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -38f), new Vector2(-88f, 28f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);
            filmTitleTxt = Ui3ACanvasFactory.CreateText(fDet.transform, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -76f), new Vector2(-88f, 48f), "",
                Ui3ACanvasFactory.SerifBoldFont, 34, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
            Ui3ACanvasFactory.CreateHairline(fDet.transform, "Line",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -142f), new Vector2(-88f, 1f), Ui3ACanvasFactory.HairlineSoft);
            filmSynTxt = Ui3ACanvasFactory.CreateText(fDet.transform, "Syn",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -168f), new Vector2(-88f, 220f), "",
                Ui3ACanvasFactory.SansMediumFont, 19, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);
            filmSpecTxt = Ui3ACanvasFactory.CreateText(fDet.transform, "Spec",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -432f), new Vector2(-88f, 64f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.StoneGrey, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            var pBtnBg = Ui3ACanvasFactory.CreateImage(fDet.transform, "PlayBtn",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(44f, 44f), new Vector2(280f, 54f), Ui3ACanvasFactory.SelectedFrost, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(pBtnBg.transform, Ui3ACanvasFactory.HairlineBright, 1f);
            Ui3ACanvasFactory.CreateImage(pBtnBg.transform, "Top",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);
            filmPlayBtnTxt = Ui3ACanvasFactory.CreateText(pBtnBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "全 屏 赏 阅", Ui3ACanvasFactory.SerifBoldFont, 20, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);
            filmPlayBtn = pBtnBg.gameObject.AddComponent<Button>();
            filmPlayBtn.targetGraphic = pBtnBg;
            filmPlayBtn.onClick.AddListener(OnPlaySelectedFilm);

            // ── 页签 1：九门断史 ──
            var lRoot = Ui3ACanvasFactory.CreateRect(bg.transform, "LoreRoot",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            loreRootGo = lRoot.gameObject;

            loreProgressTxt = Ui3ACanvasFactory.CreateText(lRoot, "Prog",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(88f, -156f), new Vector2(360f, 28f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);

            var revBg = Ui3ACanvasFactory.CreateImage(lRoot, "RevealBtn",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1f, 0.5f),
                new Vector2(648f, -156f), new Vector2(118f, 30f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(revBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            loreRevealBtnTxt = Ui3ACanvasFactory.CreateText(revBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "典藏全览", Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
            var revBtn = revBg.gameObject.AddComponent<Button>();
            revBtn.targetGraphic = revBg;
            revBtn.onClick.AddListener(() => { revealAllLorePreview = !revealAllLorePreview; Sfx.UiClick(); RefreshUgui(); });

            for (int i = 0; i < MaxLoreRows; i++)
            {
                int captured = i;
                var row = Ui3ACanvasFactory.CreateImage(lRoot, "LoreRow_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(88f, -196f - i * 68f), new Vector2(560f, 60f), Color.clear, raycast: true);
                Ui3ACanvasFactory.CreateHairline(row.transform, "Bot",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineFaint);
                var bar = Ui3ACanvasFactory.CreateImage(row.transform, "Bar",
                    new Vector2(0f, 0.16f), new Vector2(0f, 0.84f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);
                loreRowTxts[i] = Ui3ACanvasFactory.CreateText(row.transform, "T",
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    new Vector2(18f, 0f), new Vector2(-28f, 0f), "",
                    Ui3ACanvasFactory.SerifBoldFont, 18, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
                var btn = row.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => { selectedLoreIdx = captured; Sfx.UiClick(); RefreshUgui(); });
                loreRowBgs[i] = row;
                loreRowBars[i] = bar;
            }

            var lDet = Ui3ACanvasFactory.CreateImage(lRoot, "LoreDetail",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(704f, -156f), new Vector2(-792f, 710f), Ui3ACanvasFactory.ObsidianSlot);
            Ui3ACanvasFactory.CreateBorderFrame(lDet.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateImage(lDet.transform, "Top",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2.5f), Ui3ACanvasFactory.WarmGoldAccent);
            loreDetailTitleTxt = Ui3ACanvasFactory.CreateText(lDet.transform, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -34f), new Vector2(-88f, 44f), "",
                Ui3ACanvasFactory.SerifBoldFont, 30, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);
            Ui3ACanvasFactory.CreateHairline(lDet.transform, "Line",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -92f), new Vector2(-88f, 1f), Ui3ACanvasFactory.HairlineSoft);
            loreDetailBodyTxt = Ui3ACanvasFactory.CreateText(lDet.transform, "Body",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -116f), new Vector2(-88f, 558f), "",
                Ui3ACanvasFactory.SansMediumFont, 18, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            // 底栏操作微注
            Ui3ACanvasFactory.CreateHairline(bg.transform, "FootLine",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 72f), new Vector2(-176f, 1f), Ui3ACanvasFactory.HairlineFaint);
            Ui3ACanvasFactory.CreateText(bg.transform, "FootTxt",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(-176f, 24f),
                "[Q / E] 切换「典藏影集 / 九门断史」   ·   [A / D] 切换「主线大片 / 六大 Boss 登场」   ·   [W / S] 选片   ·   [Enter] 赏阅   ·   [Esc] 返回",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleCenter, addShadow: false);
        }

        void BuildGalleryTab(Transform parent, string name, Vector2 pos, string label, int tabIdx, out Text txt, out Image line)
        {
            var rt = Ui3ACanvasFactory.CreateRect(parent, name,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                pos, new Vector2(184f, 34f));
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => { activeTab = tabIdx; Sfx.UiTabTurn(); RefreshUgui(); });
            txt = Ui3ACanvasFactory.CreateText(rt, "T", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, label, Ui3ACanvasFactory.SerifBoldFont, 20, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
            line = Ui3ACanvasFactory.CreateImage(rt, "L",
                new Vector2(0f, 0f), new Vector2(0.76f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, -6f), new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);
        }

        void BuildFilmSubCat(Transform parent, string name, Vector2 pos, string label, int catIdx, out Text txt, out Image line)
        {
            var rt = Ui3ACanvasFactory.CreateRect(parent, name,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                pos, new Vector2(188f, 30f));
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var btn = rt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                if (filmCategory != catIdx)
                {
                    filmCategory = catIdx;
                    selectedFilmIdx = 0;
                    Sfx.UiTabTurn();
                    RefreshUgui();
                }
            });
            txt = Ui3ACanvasFactory.CreateText(rt, "T", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, label, Ui3ACanvasFactory.SerifBoldFont, 16, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleLeft, addShadow: false);
            line = Ui3ACanvasFactory.CreateImage(rt, "L",
                new Vector2(0f, 0f), new Vector2(0.78f, 0f), new Vector2(0f, 0f),
                new Vector2(0f, -4f), new Vector2(0f, 2f), Ui3ACanvasFactory.WarmGoldAccent);
        }

        void OnPlaySelectedFilm()
        {
            var list = GetCurrentFilmList();
            if (list == null || list.Length == 0) return;
            var cur = list[Mathf.Clamp(selectedFilmIdx, 0, list.Length - 1)];
            if (!IsFilmPlayable(cur, out _)) { Toast.Show("成片待同步至 StreamingAssets", 1.5f); return; }
            Sfx.UiClick();
            StoryVideoPlayer.Play(cur.fileName, cur.title, onDone: null, forceLetterbox: false, skipDelaySec: 0.65f);
        }

        void RefreshUgui()
        {
            if (uguiCanvas == null) return;
            headerSealTxt.text = activeTab == 0 ? "影" : "史";
            headerTitleTxt.text = activeTab == 0 ? "忆西游 · 典藏影集" : "九门断史 · 全卷典籍";
            tabFilmTxt.color = activeTab == 0 ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
            tabFilmLine.enabled = activeTab == 0;
            tabLoreTxt.color = activeTab == 1 ? Ui3ACanvasFactory.PureWhite : Ui3ACanvasFactory.DimGrey;
            tabLoreLine.enabled = activeTab == 1;

            filmsRootGo.SetActive(activeTab == 0);
            loreRootGo.SetActive(activeTab == 1);

            if (activeTab == 0)
            {
                subCatStoryTxt.color = filmCategory == 0 ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.DimGrey;
                subCatStoryLine.enabled = filmCategory == 0;
                subCatBossTxt.color = filmCategory == 1 ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.DimGrey;
                subCatBossLine.enabled = filmCategory == 1;

                var list = GetCurrentFilmList();
                selectedFilmIdx = Mathf.Clamp(selectedFilmIdx, 0, Mathf.Max(0, list.Length - 1));

                for (int i = 0; i < MaxVisibleFilmRows; i++)
                {
                    bool has = i < list.Length;
                    filmRowRoots[i].SetActive(has);
                    if (!has) continue;

                    var f = list[i];
                    bool playable = IsFilmPlayable(f, out string st);
                    bool sel = i == selectedFilmIdx;
                    filmRowBgs[i].color = sel ? Ui3ACanvasFactory.SelectedFrost : Ui3ACanvasFactory.ObsidianSlot;
                    filmRowBars[i].enabled = sel;
                    filmRowSeals[i].text = f.volTag;
                    filmRowNames[i].text = f.title;
                    filmRowNames[i].color = sel ? Ui3ACanvasFactory.PureWhite : (playable ? Ui3ACanvasFactory.SoftWhite : Ui3ACanvasFactory.DimGrey);
                    filmRowSubs[i].text = $"{f.subtitle}   ·   {f.durationLabel}   ·   {st}";
                    filmRowSubs[i].color = sel ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.StoneGrey;
                }

                var cur = list[selectedFilmIdx];
                bool canPlay = IsFilmPlayable(cur, out string curStatus);
                filmSubTxt.text = $"{cur.volTag}  ·  {cur.subtitle}";
                filmTitleTxt.text = cur.title;
                filmSynTxt.text = cur.synopsis;
                filmSpecTxt.text = $"规格：{cur.durationLabel}   ｜   状态：{curStatus}\n文件：StreamingAssets/Cinematics/{cur.fileName}";
                filmPlayBtnTxt.text = canPlay ? "全 屏 赏 阅" : "待 成 片 同 步";
            }
            else
            {
                var entries = NineHeavenNarrativeSTierCatalog.NineDoorsHistory;
                if (entries == null || entries.Count == 0)
                {
                    loreProgressTxt.text = "尚未加载《九门断史》典籍";
                    loreDetailTitleTxt.text = "典籍未加载";
                    loreDetailBodyTxt.text = "";
                    for (int i = 0; i < MaxLoreRows; i++) loreRowBgs[i].gameObject.SetActive(false);
                    return;
                }

                int collected = 0;
                for (int i = 0; i < entries.Count; i++)
                    if (UnifiedSaveManager.IsLoreRead(entries[i].interactableId) || Inventory.CountOf(entries[i].itemId) > 0) collected++;
                loreProgressTxt.text = $"已寻获残卷：{collected} / {entries.Count}";
                loreRevealBtnTxt.text = revealAllLorePreview ? "仅看已获" : "典藏全览";

                selectedLoreIdx = Mathf.Clamp(selectedLoreIdx, 0, entries.Count - 1);
                for (int i = 0; i < MaxLoreRows; i++)
                {
                    bool active = i < entries.Count;
                    loreRowBgs[i].gameObject.SetActive(active);
                    if (!active) continue;
                    var e = entries[i];
                    bool unlocked = revealAllLorePreview || UnifiedSaveManager.IsLoreRead(e.interactableId) || Inventory.CountOf(e.itemId) > 0;
                    bool sel = i == selectedLoreIdx;
                    loreRowBgs[i].color = sel ? Ui3ACanvasFactory.SelectedFrost : Color.clear;
                    loreRowBars[i].enabled = sel;
                    loreRowTxts[i].text = unlocked ? e.loreTitle : $"九门断史 · 卷{InkGoldUI.ToChineseNumeral(i + 1, false)}（待九重天寻获）";
                    loreRowTxts[i].color = sel ? Ui3ACanvasFactory.PureWhite : (unlocked ? Ui3ACanvasFactory.SoftWhite : Ui3ACanvasFactory.DimGrey);
                }

                var cur = entries[selectedLoreIdx];
                bool curUnlocked = revealAllLorePreview || UnifiedSaveManager.IsLoreRead(cur.interactableId) || Inventory.CountOf(cur.itemId) > 0;
                loreDetailTitleTxt.text = curUnlocked ? cur.loreTitle : "残 卷 未 启";
                loreDetailBodyTxt.text = curUnlocked
                    ? cur.loreBody
                    : "此卷散落于九重古阶松石冰雪之间。踏破对应重天寻获断史残页即可永久收录；亦可点击左侧「典藏全览」直接赏读。";
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            InkGoldUI.UnregisterModal(ModalId);
        }

        public void Open()
        {
            if (open) return;
            NineHeavenNarrativeSTierCatalog.EnsureLoaded();
            open = true;
            openAnim = 0f;
            Time.timeScale = 0f;
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && uguiCanvas != null)
            {
                uguiCanvas.enabled = true;
                RefreshUgui();
            }
            InkGoldUI.SyncCursorState();
            Sfx.UiTabTurn();
        }

        public void Close()
        {
            if (!open) return;
            open = false;
            if (uguiCanvas != null) uguiCanvas.enabled = false;
            if (!MainMenu.IsOpen && !InkGoldUI.ShouldPauseWorld && !GameFlow.IsPausedModal)
                Time.timeScale = 1f;
            InkGoldUI.SyncCursorState();
        }

        void Update()
        {
            if (!open) return;
            if (StoryVideoPlayer.IsPlaying)
            {
                if (uguiCanvas != null && uguiCanvas.enabled) uguiCanvas.enabled = false;
                return;
            }
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && uguiCanvas != null && !uguiCanvas.enabled)
                uguiCanvas.enabled = true;

            openAnim = Mathf.MoveTowards(openAnim, 1f, Time.unscaledDeltaTime * 5.5f);
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback && uguiGroup != null)
            {
                float ease = openAnim * openAnim * (3f - 2f * openAnim);
                uguiGroup.alpha = Mathf.Clamp01(ease);
            }
            InkGoldUI.SyncCursorState();

            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.JoystickButton1))
            {
                Close();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.E)
                || Input.GetKeyDown(KeyCode.JoystickButton4) || Input.GetKeyDown(KeyCode.JoystickButton5))
            {
                activeTab = 1 - activeTab;
                Sfx.UiTabTurn();
                RefreshUgui();
                return;
            }

            if (activeTab == 0)
            {
                if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.D)
                    || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow))
                {
                    filmCategory = 1 - filmCategory;
                    selectedFilmIdx = 0;
                    Sfx.UiTabTurn();
                    RefreshUgui();
                    return;
                }
                int navV = InputPromptAdapter.GetVerticalNavStep();
                if (navV != 0)
                {
                    var list = GetCurrentFilmList();
                    if (list != null && list.Length > 0)
                    {
                        selectedFilmIdx = (selectedFilmIdx + navV + list.Length) % list.Length;
                        Sfx.UiHover();
                        RefreshUgui();
                    }
                }
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) || InputPromptAdapter.GetConfirmDown())
                    OnPlaySelectedFilm();
            }
        }

        bool IsFilmPlayable(FilmEntry film, out string statusLabel)
        {
            bool hasFile = StoryVideoPlayer.HasStreamingVideo(film.fileName);
            if (!hasFile)
            {
                statusLabel = "成片待同步 · 放入 StreamingAssets 自动解锁";
                return false;
            }
            if (film.isBossIntro && !string.IsNullOrEmpty(film.unlockFlag) && UnifiedSaveManager.HasWorldFlag(film.unlockFlag))
            {
                statusLabel = "实机已遭遇 · 可随时重温";
                return true;
            }
            if (film.alwaysUnlocked || string.IsNullOrEmpty(film.unlockFlag) || UnifiedSaveManager.HasWorldFlag(film.unlockFlag))
            {
                statusLabel = "已收录 · 可全屏赏阅";
                return true;
            }
            statusLabel = "成片已热同步 · 支持先行点映";
            return true;
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (!open || StoryVideoPlayer.IsPlaying) return;

            GUI.depth = -55;
            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);
            float ease = openAnim * openAnim * (3f - 2f * openAnim);

            InkGoldUI.DrawModalBackdrop(0.84f * ease);

            float sw = Screen.width;
            float sh = Screen.height;
            float w = Mathf.Min(sw * 0.90f, 1260f * s);
            float h = Mathf.Min(sh * 0.88f, 760f * s);
            float x = (sw - w) * 0.5f;
            float y = (sh - h) * 0.5f + (1f - ease) * 18f * s;

            Rect panel = new Rect(x, y, w, h);
            InkGoldUI.DrawKunlunCard(panel, 0.96f * ease, selected: false, goldAccent: true);

            float pad = 34f * s;
            float headerY = y + 22f * s;
            InkGoldUI.DrawCinnabarSeal(new Rect(x + pad, headerY + 4f * s, 30f * s, 30f * s), activeTab == 0 ? "影" : "史", 0.94f * ease);
            InkGoldUI.DrawText(new Rect(x + pad + 42f * s, headerY, 340f * s, 38f * s),
                activeTab == 0 ? "忆西游 · 典藏影集" : "九门断史 · 全卷典籍",
                InkGoldUI.BrushFont, F(30f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true, ease);

            float tabW = 166f * s;
            float tabH = 34f * s;
            float tabX = x + w - pad - tabW * 2f - 104f * s;
            if (InkGoldUI.DrawPrepButton(new Rect(tabX, headerY + 2f * s, tabW, tabH), "典藏影集 (10)", F(16f), activeTab == 0))
            {
                activeTab = 0;
                Sfx.UiTabTurn();
            }
            if (InkGoldUI.DrawPrepButton(new Rect(tabX + tabW + 10f * s, headerY + 2f * s, tabW, tabH), "九门断史", F(16f), activeTab == 1))
            {
                activeTab = 1;
                Sfx.UiTabTurn();
            }
            if (InkGoldUI.DrawPrepButton(new Rect(x + w - pad - 82f * s, headerY + 2f * s, 82f * s, tabH), "返 回", F(15f), true))
                Close();

            InkGoldUI.DrawFadeHairline(new Rect(x + pad, headerY + 48f * s, w - pad * 2f, 1f), InkGoldUI.GoldSoft);

            Rect body = new Rect(x + pad, headerY + 62f * s, w - pad * 2f, h - 108f * s);
            if (activeTab == 0) DrawFilmsTab(body, s, F);
            else DrawLoreTab(body, s, F);

            InkGoldUI.DrawText(new Rect(x + pad, y + h - 30f * s, w - pad * 2f, 22f * s),
                "Q / E 切换「典藏影集 / 九门断史」   ·   A / D 切换「主线大片 / 六大 Boss 登场」   ·   ESC 返回",
                InkGoldUI.SansFont, F(12.5f), InkGoldUI.InkMuted, TextAnchor.MiddleCenter);
        }

        void DrawFilmsTab(Rect body, float s, System.Func<float, int> F)
        {
            float leftW = body.width * 0.44f;
            float gap = 22f * s;
            Rect leftR = new Rect(body.x, body.y, leftW, body.height);
            Rect rightR = new Rect(body.x + leftW + gap, body.y, body.width - leftW - gap, body.height);

            // 子分类按钮
            float subH = 30f * s;
            float halfSubW = (leftW - 10f * s) * 0.5f;
            if (InkGoldUI.DrawPrepButton(new Rect(leftR.x, leftR.y, halfSubW, subH), "主线大片 (4)", F(13.5f), filmCategory == 0))
            {
                filmCategory = 0; selectedFilmIdx = 0; Sfx.UiTabTurn();
            }
            if (InkGoldUI.DrawPrepButton(new Rect(leftR.x + halfSubW + 10f * s, leftR.y, halfSubW, subH), "六大 Boss 登场 (6)", F(13.5f), filmCategory == 1))
            {
                filmCategory = 1; selectedFilmIdx = 0; Sfx.UiTabTurn();
            }

            var list = GetCurrentFilmList();
            selectedFilmIdx = Mathf.Clamp(selectedFilmIdx, 0, Mathf.Max(0, list.Length - 1));
            float listTop = leftR.y + subH + 10f * s;
            float rowH = Mathf.Min(92f * s, (leftR.height - subH - 16f * s) / Mathf.Max(1, list.Length) - 8f * s);
            for (int i = 0; i < list.Length; i++)
            {
                var film = list[i];
                bool playable = IsFilmPlayable(film, out string statusLabel);
                bool sel = i == selectedFilmIdx;
                Rect r = new Rect(leftR.x, listTop + i * (rowH + 8f * s), leftR.width, rowH);
                InkGoldUI.DrawKunlunCard(r, sel ? 0.94f : 0.72f, selected: sel, goldAccent: sel);

                InkGoldUI.DrawCinnabarSeal(new Rect(r.x + 12f * s, r.y + (r.height - 30f * s) * 0.5f, 30f * s, 30f * s), film.volTag, playable ? 0.94f : 0.45f);
                InkGoldUI.DrawText(new Rect(r.x + 52f * s, r.y + 8f * s, r.width - 64f * s, 26f * s),
                    film.title, InkGoldUI.ScrollFont, F(16.5f),
                    sel ? InkGoldUI.GoldBright : (playable ? InkGoldUI.JadeWhite : InkGoldUI.InkMuted),
                    TextAnchor.MiddleLeft, FontStyle.Bold);
                InkGoldUI.DrawText(new Rect(r.x + 52f * s, r.y + 36f * s, r.width - 64f * s, 20f * s),
                    $"{film.durationLabel}   ·   {statusLabel}", InkGoldUI.SansFont, F(12f),
                    playable ? InkGoldUI.GoldSoft : InkGoldUI.InkMuted, TextAnchor.MiddleLeft);

                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    selectedFilmIdx = i;
                    Sfx.UiClick();
                }
            }

            var cur = list[selectedFilmIdx];
            bool canPlay = IsFilmPlayable(cur, out string curStatus);
            InkGoldUI.DrawKunlunCard(rightR, 0.86f, selected: false, goldAccent: true);

            float px = rightR.x + 28f * s;
            float pw = rightR.width - 56f * s;
            float cy = rightR.y + 28f * s;

            InkGoldUI.DrawText(new Rect(px, cy, pw, 26f * s), $"{cur.volTag} · {cur.subtitle}",
                InkGoldUI.ScrollFont, F(16f), InkGoldUI.KunlunCyan, TextAnchor.MiddleLeft);
            cy += 30f * s;

            InkGoldUI.DrawText(new Rect(px, cy, pw, 48f * s), cur.title,
                InkGoldUI.BrushFont, F(34f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            cy += 56f * s;

            InkGoldUI.DrawFadeHairline(new Rect(px, cy, pw, 1f), InkGoldUI.GoldSoft);
            cy += 18f * s;

            InkGoldUI.DrawWrappedText(new Rect(px, cy, pw, 180f * s), cur.synopsis,
                InkGoldUI.ScrollFont, F(18.5f), InkGoldUI.Ivory, TextAnchor.UpperLeft);
            cy += 196f * s;

            InkGoldUI.DrawText(new Rect(px, cy, pw, 26f * s), $"规格：{cur.durationLabel}   ｜   状态：{curStatus}",
                InkGoldUI.SansFont, F(14f), InkGoldUI.InkMuted, TextAnchor.MiddleLeft);
            InkGoldUI.DrawText(new Rect(px, cy + 28f * s, pw, 24f * s), $"流式文件：StreamingAssets/Cinematics/{cur.fileName}",
                InkGoldUI.SansFont, F(12.5f), new Color(0.55f, 0.54f, 0.50f, 0.85f), TextAnchor.MiddleLeft);

            Rect playBtn = new Rect(px, rightR.yMax - 76f * s, 248f * s, 50f * s);
            if (canPlay)
            {
                if (InkGoldUI.DrawPrepButton(playBtn, "全 屏 赏 阅", F(20f), true))
                    OnPlaySelectedFilm();
            }
            else
            {
                InkGoldUI.DrawKunlunCard(playBtn, 0.55f, selected: false, goldAccent: false);
                InkGoldUI.DrawText(playBtn, "待 成 片 同 步", InkGoldUI.ScrollFont, F(18f), InkGoldUI.InkMuted);
            }
        }

        void DrawLoreTab(Rect body, float s, System.Func<float, int> F)
        {
            var entries = NineHeavenNarrativeSTierCatalog.NineDoorsHistory;
            if (entries == null || entries.Count == 0)
            {
                InkGoldUI.DrawText(body, "尚未加载《九门断史》S 级典籍数据。", InkGoldUI.ScrollFont, F(20f), InkGoldUI.InkMuted);
                return;
            }

            float leftW = body.width * 0.36f;
            float gap = 22f * s;
            Rect leftR = new Rect(body.x, body.y, leftW, body.height);
            Rect rightR = new Rect(body.x + leftW + gap, body.y, body.width - leftW - gap, body.height);

            int collectedCount = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (UnifiedSaveManager.IsLoreRead(e.interactableId) || Inventory.CountOf(e.itemId) > 0)
                    collectedCount++;
            }

            float topBarH = 34f * s;
            InkGoldUI.DrawText(new Rect(leftR.x, leftR.y, leftR.width - 110f * s, topBarH),
                $"已寻获残卷：{collectedCount} / {entries.Count}", InkGoldUI.SansFont, F(14f), InkGoldUI.GoldSoft, TextAnchor.MiddleLeft);
            if (InkGoldUI.DrawPrepButton(new Rect(leftR.xMax - 104f * s, leftR.y, 104f * s, topBarH - 4f * s),
                revealAllLorePreview ? "仅看已获" : "典藏全览", F(13f), revealAllLorePreview))
            {
                revealAllLorePreview = !revealAllLorePreview;
                Sfx.UiClick();
            }

            float rowH = Mathf.Min(54f * s, (leftR.height - topBarH - 12f * s) / Mathf.Max(1, entries.Count) - 5f * s);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                bool unlocked = revealAllLorePreview || UnifiedSaveManager.IsLoreRead(e.interactableId) || Inventory.CountOf(e.itemId) > 0;
                bool sel = i == selectedLoreIdx;
                Rect r = new Rect(leftR.x, leftR.y + topBarH + 8f * s + i * (rowH + 5f * s), leftR.width, rowH);
                InkGoldUI.DrawKunlunCard(r, sel ? 0.94f : 0.68f, selected: sel, goldAccent: sel);
                string label = unlocked ? e.loreTitle : $"九门断史 · 卷{InkGoldUI.ToChineseNumeral(i + 1, false)}（待九重天寻获）";
                InkGoldUI.DrawText(new Rect(r.x + 14f * s, r.y, r.width - 24f * s, r.height), label,
                    InkGoldUI.ScrollFont, F(15.5f),
                    sel ? InkGoldUI.GoldBright : (unlocked ? InkGoldUI.JadeWhite : InkGoldUI.InkMuted),
                    TextAnchor.MiddleLeft);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    selectedLoreIdx = i;
                    loreScroll = Vector2.zero;
                    Sfx.UiClick();
                }
            }

            var cur = entries[Mathf.Clamp(selectedLoreIdx, 0, entries.Count - 1)];
            bool curUnlocked = revealAllLorePreview || UnifiedSaveManager.IsLoreRead(cur.interactableId) || Inventory.CountOf(cur.itemId) > 0;
            InkGoldUI.DrawKunlunCard(rightR, 0.88f, selected: false, goldAccent: true);

            float px = rightR.x + 30f * s;
            float pw = rightR.width - 60f * s;
            InkGoldUI.DrawText(new Rect(px, rightR.y + 24f * s, pw, 42f * s),
                curUnlocked ? cur.loreTitle : "残 卷 未 启",
                InkGoldUI.BrushFont, F(28f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            InkGoldUI.DrawFadeHairline(new Rect(px, rightR.y + 72f * s, pw, 1f), InkGoldUI.GoldSoft);

            Rect viewRect = new Rect(px, rightR.y + 88f * s, pw, rightR.height - 116f * s);
            string bodyText = curUnlocked
                ? cur.loreBody
                : "此卷散落于九重古阶松石冰雪之间。踏破对应重天寻获断史残页即可永久收录；亦可点击左侧「典藏全览」直接赏读。";

            loreScroll = GUI.BeginScrollView(viewRect, loreScroll, new Rect(0f, 0f, viewRect.width - 18f * s, Mathf.Max(viewRect.height, 420f * s)));
            InkGoldUI.DrawWrappedText(new Rect(0f, 0f, viewRect.width - 22f * s, 420f * s), bodyText,
                InkGoldUI.ScrollFont, F(19f), curUnlocked ? InkGoldUI.Ivory : InkGoldUI.InkMuted, TextAnchor.UpperLeft);
            GUI.EndScrollView();
        }
    }
}
