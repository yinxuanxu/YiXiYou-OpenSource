using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Balance;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Narrative;
using Zaomeng.Systems.Quest;

namespace Zaomeng.Systems.Achievement
{
    /// <summary>
    /// 《山海异兽录 & 昆仑成就志》（按 K 键或从 L 键任务志切入）：
    /// - 异兽录页（乌丝栏 · 影神图三栏古卷）：
    ///   左栏 13 种九重天守卫与山海异兽名录；中栏无缝羽化宋画工笔写意立绘（UI/Sanctum/Bestiary/<monsterId>）；
    ///   右栏无框典籍考据、原典引文、极细数值栏、克制弱点、招式表与战局定位；
    /// - 成就志页：展示 4 位秘境异兽彩蛋成就、《昆仑四秘破》隐藏总成就及终局巨灵神成就的进度与奖励；
    /// - 100% 沿用《忆西游》深青墨宣纸 + 发丝乌丝栏 + 朱砂方印视觉语言，零重框套框。
    /// </summary>
    public sealed class BestiaryAchievementUI : MonoBehaviour
    {
        const string ModalId = "BestiaryAchievementUI";

        [Header("快捷键（默认 K，零冲突；亦可从任务志顶栏一键切入）")]
        public KeyCode toggleKey = KeyCode.K;

        public static bool IsOpen { get; private set; }
        public static BestiaryAchievementUI Instance { get; private set; }

        enum BookTab { Bestiary, Achievements }

        BookTab activeTab = BookTab.Bestiary;
        int selectedMonsterIdx;
        Vector2 listScroll;
        Vector2 detailScroll;
        Vector2 achScroll;
        float openAnim;

        static readonly Dictionary<string, Texture2D> portraitCache = new Dictionary<string, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            IsOpen = false;
            Instance = null;
            portraitCache.Clear();
        }

        static Texture2D GetPortraitTex(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return null;
            if (portraitCache.TryGetValue(monsterId, out var tex)) return tex;
            tex = Resources.Load<Texture2D>("UI/Sanctum/Bestiary/" + monsterId);
            portraitCache[monsterId] = tex;
            return tex;
        }

        void Awake()
        {
            Instance = this;
            IsOpen = false;
            InkGoldUI.RegisterModal(ModalId, () => IsOpen, () => IsOpen, Close, escPriority: 62);
        }

        void OnEnable()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            IsOpen = false;
            InkGoldUI.UnregisterModal(ModalId);
        }

        public static BestiaryAchievementUI EnsureExists()
        {
            if (Instance != null) return Instance;
            Instance = FindObjectOfType<BestiaryAchievementUI>();
            if (Instance != null) return Instance;
            var host = GameObject.Find("NineHeaven_GameSystems") ?? new GameObject("NineHeaven_GameSystems");
            Instance = host.AddComponent<BestiaryAchievementUI>();
            return Instance;
        }

        public void Open(bool openAchievements = false)
        {
            if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                NineHeavenUnifiedHubUI.EnsureExists().OpenJournal(openAchievements ? 2 : 0);
                return;
            }
            if (IsOpen && ((activeTab == BookTab.Achievements) == openAchievements)) return;
            InkGoldUI.CloseOtherExternalModals(ModalId);
            BestiaryCatalog.EnsureLoaded();
            NineHeavenBalanceCatalog.EnsureLoaded();
            AchievementTracker.EnsureInitialized();
            activeTab = openAchievements ? BookTab.Achievements : BookTab.Bestiary;
            IsOpen = true;
            openAnim = 0f;
            InkGoldUI.SyncCursorState();
            Sfx.Skill();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            InkGoldUI.NotifyModalClosed(0.18f);
        }

        void Update()
        {
            if (MainMenu.IsOpen || HudImmersionCoordinator.IsPhotoModeActive || GameFlow.IsModalOpen || Alchemy.IsOpen || LoreReaderUI.IsOpen || GuideSystem.IsOpen)
                return;

            if (Input.GetKeyDown(toggleKey))
            {
                if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback)
                {
                    NineHeavenUnifiedHubUI.EnsureExists().ToggleTab(UnifiedHubTab.Journal, 0);
                    return;
                }
                if (IsOpen) Close();
                else if (!InkGoldUI.IsAnyModalOpen) Open(false);
                return;
            }

            if (!IsOpen) return;
            openAnim = Mathf.MoveTowards(openAnim, 1f, Time.unscaledDeltaTime * 6.2f);
            InkGoldUI.SyncCursorState();

            if (activeTab == BookTab.Bestiary)
            {
                int count = BestiaryCatalog.All.Count;
                if (count > 0)
                {
                    if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
                    {
                        selectedMonsterIdx = Mathf.Max(0, selectedMonsterIdx - 1);
                        detailScroll = Vector2.zero;
                    }
                    else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
                    {
                        selectedMonsterIdx = Mathf.Min(count - 1, selectedMonsterIdx + 1);
                        detailScroll = Vector2.zero;
                    }
                }
            }
        }

        void OnGUI()
        {
            if (!IsOpen) return;
            GUI.depth = -35;

            float s = InkGoldUI.FitScale;
            int F(float sz) => Mathf.RoundToInt(sz * s);

            float ease = 1f - Mathf.Pow(1f - Mathf.Clamp01(openAnim), 3f);
            Color prevCol = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.08f, 1f, ease));

            InkGoldUI.DrawPrepScreen();
            float x = Screen.width * 0.055f;
            float y = Screen.height * 0.042f;
            float w = Screen.width * 0.89f;
            float footer = Screen.height - 46f * s;

            // 顶部抬头 + 朱砂印 + 页签
            InkGoldUI.DrawCinnabarSeal(new Rect(x, y + 10f * s, 26f * s, 26f * s), "影", 0.94f);
            InkGoldUI.DrawText(new Rect(x + 36f * s, y, 224f * s, 46f * s), "山 海 异 兽 录",
                InkGoldUI.BrushFont, F(34), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true);

            float tx = x + 266f * s;
            DrawTab(new Rect(tx, y + 5f * s, 128f * s, 38f * s), "山海影神图", BookTab.Bestiary, F(18));
            DrawTab(new Rect(tx + 142f * s, y + 5f * s, 128f * s, 38f * s), "昆仑成就志", BookTab.Achievements, F(18));

            // 右上快速切回任务志 + 进度徽标
            Rect backBtn = new Rect(x + w - 126f * s, y + 6f * s, 126f * s, 32f * s);
            if (InkGoldUI.DrawPrepButton(backBtn, "返回任务志 [L]", F(13f), true))
            {
                GUI.color = prevCol;
                Close();
                QuestLogUI.Instance?.Open();
                return;
            }

            AchievementTracker.GetOptionalBossProgress(out int optDone, out int optTotal);
            InkGoldUI.DrawText(new Rect(x, y, w - 142f * s, 46f * s),
                $"影神录 {BestiaryCatalog.All.Count} 卷   ·   秘境异兽 {optDone}/{optTotal}",
                InkGoldUI.ScrollFont, F(14.5f), InkGoldUI.KunlunCyan, TextAnchor.MiddleRight);

            InkGoldUI.DrawFadeHairline(new Rect(x, y + 50f * s, w, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.36f));

            float bodyY = y + 62f * s;
            float bodyH = footer - bodyY - 10f * s;

            if (activeTab == BookTab.Bestiary)
                DrawBestiaryPage(new Rect(x, bodyY, w, bodyH), s, F);
            else
                DrawAchievementsPage(new Rect(x, bodyY, w, bodyH), s, F);

            InkGoldUI.DrawFadeHairline(new Rect(x, footer, w, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.28f));
            InkGoldUI.DrawText(new Rect(x, footer + 4f * s, w, 32f * s),
                activeTab == BookTab.Bestiary ? "W / S  翻阅山海影神图   ·   点击顶部页签切换成就志" : "击败九重天全部 4 位偏路秘境异兽可解锁至臻总成就《昆仑四秘破》",
                InkGoldUI.ScrollFont, F(13.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);
            InkGoldUI.DrawText(new Rect(x, footer + 4f * s, w, 32f * s),
                "K / ESC  合卷", InkGoldUI.ScrollFont, F(13.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleRight);
            GUI.color = prevCol;
        }

        void DrawTab(Rect r, string label, BookTab tab, int fontSize)
        {
            bool active = activeTab == tab;
            bool hov = r.Contains(Event.current.mousePosition);
            InkGoldUI.DrawText(r, label, InkGoldUI.ScrollFont, fontSize,
                active ? InkGoldUI.GoldBright : (hov ? InkGoldUI.JadeWhite : InkGoldUI.PrepMuted), TextAnchor.MiddleCenter);
            if (active)
                InkGoldUI.DrawFadeHairline(new Rect(r.x + 10f, r.yMax - 2f, r.width - 20f, 1.5f), InkGoldUI.GoldBright);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                activeTab = tab;
        }

        void DrawBestiaryPage(Rect area, float s, System.Func<float, int> F)
        {
            var all = BestiaryCatalog.All;
            float listW = Mathf.Clamp(area.width * 0.22f, 210f * s, 290f * s);
            Rect listR = new Rect(area.x, area.y, listW, area.height);

            // 1. 左栏：清雅乌丝栏异兽名录（无重框黑底）
            float rowH = 54f * s;
            listScroll = GUI.BeginScrollView(listR, listScroll, new Rect(0, 0, listW - 18f, all.Count * rowH));
            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i];
                bool sel = i == selectedMonsterIdx;
                int kills = AchievementTracker.GetMonsterKillCount(m.id);
                Rect row = new Rect(0, i * rowH, listW - 18f, rowH - 4f * s);
                bool hov = row.Contains(Event.current.mousePosition);

                if (sel || hov)
                    InkGoldUI.DrawUisilanSlot(row, sel, hov, sel, m.IsBoss ? InkGoldUI.Cinnabar : (m.IsMiniBoss ? InkGoldUI.GoldBright : InkGoldUI.KunlunCyan));

                InkGoldUI.DrawFadeHairline(new Rect(6f * s, row.yMax + 1f, row.width - 12f * s, 1f),
                    new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.16f));

                string badge = m.IsBoss ? "终局" : (m.IsMiniBoss ? "秘境" : "常驻");
                Color badgeCol = m.IsBoss ? InkGoldUI.Cinnabar : (m.IsMiniBoss ? InkGoldUI.GoldBright : InkGoldUI.KunlunCyan);
                InkGoldUI.DrawText(new Rect(10f * s, row.y + 4f * s, row.width - 58f * s, 24f * s),
                    m.name, InkGoldUI.ScrollFont, F(15.5f), sel ? InkGoldUI.GoldBright : InkGoldUI.Ivory, TextAnchor.MiddleLeft);
                InkGoldUI.DrawText(new Rect(row.width - 52f * s, row.y + 5f * s, 44f * s, 20f * s),
                    badge, InkGoldUI.SansFont, F(10.8f), badgeCol, TextAnchor.MiddleRight, FontStyle.Bold);

                string sub = kills > 0 ? $"{m.title} · 斩{kills}" : m.title;
                InkGoldUI.DrawText(new Rect(10f * s, row.y + 28f * s, row.width - 18f * s, 18f * s),
                    sub, InkGoldUI.SansFont, F(11.2f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);

                if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                {
                    selectedMonsterIdx = i;
                    detailScroll = Vector2.zero;
                }
            }
            GUI.EndScrollView();

            if (all.Count == 0) return;
            selectedMonsterIdx = Mathf.Clamp(selectedMonsterIdx, 0, all.Count - 1);
            var mon = all[selectedMonsterIdx];
            var stat = NineHeavenBalanceCatalog.GetMonsterStat(mon.id);
            int killCount = AchievementTracker.GetMonsterKillCount(mon.id);

            // 左/中发丝乌丝栏竖线
            float split1 = listR.xMax + 14f * s;
            InkGoldUI.DrawFadeHairline(new Rect(split1, area.y + 8f * s, 1f, area.height - 16f * s),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.26f));

            // 2. 中栏：无框羽化宋画影神图工笔写意立绘（无缝融入深青墨底图）
            float galleryX = split1 + 16f * s;
            float galleryW = (area.xMax - galleryX) * 0.455f;
            Rect galleryR = new Rect(galleryX, area.y, galleryW, area.height);

            Texture2D portrait = GetPortraitTex(mon.id);
            if (portrait != null)
            {
                Rect imgR = new Rect(galleryR.x + 2f * s, galleryR.y + 2f * s, galleryR.width - 4f * s, galleryR.height - 38f * s);
                GUI.DrawTexture(imgR, portrait, ScaleMode.ScaleToFit, true);
            }

            // 影神图左上角朱砂品阶小印
            string sealGlyph = mon.IsBoss ? "神" : (mon.IsMiniBoss ? "秘" : "妖");
            InkGoldUI.DrawCinnabarSeal(new Rect(galleryR.x + 8f * s, galleryR.y + 8f * s, 26f * s, 30f * s), sealGlyph, 0.92f);

            string zoneNames = "";
            if (mon.zones != null)
            {
                for (int z = 0; z < mon.zones.Length; z++)
                    zoneNames += (z > 0 ? " / " : "") + MapDataCatalog.GetZoneDisplayName(mon.zones[z]);
            }
            InkGoldUI.DrawText(new Rect(galleryR.x, galleryR.yMax - 30f * s, galleryR.width, 24f * s),
                $"出没：{zoneNames}   ·   累计击败 {killCount}",
                InkGoldUI.ScrollFont, F(12.8f), InkGoldUI.PrepMuted, TextAnchor.MiddleCenter, FontStyle.Normal, true);

            // 中/右发丝乌丝栏竖线
            float split2 = galleryR.xMax + 14f * s;
            InkGoldUI.DrawFadeHairline(new Rect(split2, area.y + 8f * s, 1f, area.height - 16f * s),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.26f));

            // 3. 右栏：无框古籍志传（优先展示 S 级《影神图》诗赞 + 异兽志 + 秘闻轶事）
            var sChronicle = NineHeavenNarrativeSTierCatalog.GetBestiaryChronicle(mon.id);
            float dx = split2 + 22f * s;
            Rect inner = new Rect(dx, area.y + 4f * s, area.xMax - dx, area.height - 8f * s);
            float contentH = (sChronicle != null ? 860f : 600f) * s;
            detailScroll = GUI.BeginScrollView(inner, detailScroll, new Rect(0, 0, inner.width - 18f, contentH));
            float w = inner.width - 22f;
            float cy = 2f * s;

            InkGoldUI.DrawText(new Rect(0, cy, w, 42f * s), mon.name,
                InkGoldUI.BrushFont, F(34), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true);
            cy += 42f * s;
            string subTitle = (sChronicle != null && !string.IsNullOrEmpty(sChronicle.title)) ? sChronicle.title : mon.title;
            InkGoldUI.DrawText(new Rect(0, cy, w, 24f * s), subTitle,
                InkGoldUI.ScrollFont, F(15.5f), InkGoldUI.KunlunCyan, TextAnchor.MiddleLeft);
            cy += 30f * s;

            if (sChronicle != null && !string.IsNullOrEmpty(sChronicle.poem))
            {
                InkGoldUI.DrawFadeHairline(new Rect(0, cy, w, 1f),
                    new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.34f));
                cy += 8f * s;
                InkGoldUI.DrawWrappedText(new Rect(8f * s, cy, w - 16f * s, 54f * s),
                    sChronicle.poem, InkGoldUI.KaiFont, F(16.2f), InkGoldUI.GoldBright, TextAnchor.UpperLeft);
                cy += 58f * s;
                InkGoldUI.DrawFadeHairline(new Rect(0, cy, w, 1f),
                    new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.34f));
                cy += 12f * s;

                if (!string.IsNullOrEmpty(sChronicle.chronicle))
                {
                    InkGoldUI.DrawText(new Rect(0, cy, w, 20f * s), "【影神志传】",
                        InkGoldUI.SansFont, F(12.2f), InkGoldUI.GoldSoft, TextAnchor.MiddleLeft, FontStyle.Bold);
                    cy += 22f * s;
                    InkGoldUI.DrawWrappedText(new Rect(4f * s, cy, w - 8f * s, 96f * s),
                        sChronicle.chronicle, InkGoldUI.ScrollFont, F(14.6f), InkGoldUI.Ivory, TextAnchor.UpperLeft);
                    cy += 102f * s;
                }
                if (!string.IsNullOrEmpty(sChronicle.anecdote))
                {
                    InkGoldUI.DrawText(new Rect(0, cy, w, 20f * s), "【九门轶事】",
                        InkGoldUI.SansFont, F(12.2f), InkGoldUI.KunlunCyan, TextAnchor.MiddleLeft, FontStyle.Bold);
                    cy += 22f * s;
                    InkGoldUI.DrawWrappedText(new Rect(4f * s, cy, w - 8f * s, 86f * s),
                        sChronicle.anecdote, InkGoldUI.ScrollFont, F(14.0f), new Color(0.84f, 0.88f, 0.86f, 0.94f), TextAnchor.UpperLeft);
                    cy += 92f * s;
                }
            }
            else
            {
                InkGoldUI.DrawText(new Rect(0, cy, w, 20f * s), $"【典籍考据】 {mon.sourceBook}",
                    InkGoldUI.SansFont, F(12.2f), InkGoldUI.GoldSoft, TextAnchor.MiddleLeft, FontStyle.Bold);
                cy += 24f * s;

                InkGoldUI.DrawFadeHairline(new Rect(0, cy, w, 1f),
                    new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.28f));
                cy += 8f * s;
                InkGoldUI.DrawWrappedText(new Rect(6f * s, cy, w - 12f * s, 52f * s),
                    $"「 {mon.sourceQuote} 」", InkGoldUI.ScrollFont, F(15.2f), InkGoldUI.Ivory, TextAnchor.UpperLeft);
                cy += 56f * s;
                InkGoldUI.DrawFadeHairline(new Rect(0, cy, w, 1f),
                    new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.28f));
                cy += 12f * s;
            }

            // 极简无框四列数值栏
            if (stat != null)
            {
                float colW = w * 0.25f;
                float rowStatH = 44f * s;
                DrawStatColumn(new Rect(0f, cy, colW, rowStatH), "气血", $"{stat.maxHealth:0}", false, s, F);
                DrawStatColumn(new Rect(colW, cy, colW, rowStatH), "攻势", $"{stat.attackDamage:0}", true, s, F);
                DrawStatColumn(new Rect(colW * 2f, cy, colW, rowStatH), "破防倍率", $"{stat.staggerVulnMultiplier:0.00}×", true, s, F);
                DrawStatColumn(new Rect(colW * 3f, cy, colW, rowStatH), "灵蕴奖赏", $"+{mon.essenceReward}", true, s, F);
                cy += rowStatH + 14f * s;
            }

            InkGoldUI.DrawText(new Rect(0, cy, w, 20f * s), "【克制弱点】",
                InkGoldUI.SansFont, F(12.5f), InkGoldUI.Cinnabar, TextAnchor.MiddleLeft, FontStyle.Bold);
            cy += 22f * s;
            InkGoldUI.DrawWrappedText(new Rect(0, cy, w, 42f * s), mon.weakness,
                InkGoldUI.ScrollFont, F(15f), InkGoldUI.GoldBright, TextAnchor.UpperLeft);
            cy += 46f * s;

            InkGoldUI.DrawText(new Rect(0, cy, w, 20f * s), "【常用招式】",
                InkGoldUI.SansFont, F(12.5f), InkGoldUI.GoldSoft, TextAnchor.MiddleLeft, FontStyle.Bold);
            cy += 24f * s;
            if (mon.moves != null)
            {
                for (int mv = 0; mv < mon.moves.Length; mv++)
                {
                    InkGoldUI.DrawText(new Rect(8f * s, cy, w - 8f * s, 23f * s), $"◆  {mon.moves[mv]}",
                        InkGoldUI.ScrollFont, F(14.2f), InkGoldUI.Ivory, TextAnchor.MiddleLeft);
                    cy += 24f * s;
                }
            }

            cy += 10f * s;
            InkGoldUI.DrawText(new Rect(0, cy, w, 20f * s), "【战局定位】",
                InkGoldUI.SansFont, F(12.5f), InkGoldUI.GoldSoft, TextAnchor.MiddleLeft, FontStyle.Bold);
            cy += 22f * s;
            InkGoldUI.DrawWrappedText(new Rect(0, cy, w, 108f * s), mon.combatRole,
                InkGoldUI.SansFont, F(12.6f), InkGoldUI.PrepMuted, TextAnchor.UpperLeft);

            GUI.EndScrollView();
        }

        static void DrawStatColumn(Rect r, string label, string val, bool leftDivider, float s, System.Func<float, int> F)
        {
            if (leftDivider)
                InkGoldUI.DrawFadeHairline(new Rect(r.x, r.y + 6f * s, 1f, r.height - 12f * s),
                    new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.26f));
            InkGoldUI.DrawText(new Rect(r.x, r.y + 2f * s, r.width, 18f * s), label, InkGoldUI.ScrollFont, F(11.8f), InkGoldUI.PrepMuted, TextAnchor.MiddleCenter);
            InkGoldUI.DrawText(new Rect(r.x, r.y + 20f * s, r.width, 22f * s), val, InkGoldUI.SansFont, F(15f), InkGoldUI.GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        void DrawAchievementsPage(Rect area, float s, System.Func<float, int> F)
        {
            AchievementTracker.GetOptionalBossProgress(out int optDone, out int optTotal);

            // 顶部秘境总进度条卡
            Rect sumCard = new Rect(area.x, area.y, area.width, 74f * s);
            InkGoldUI.DrawUisilanSlot(sumCard, false, false, true, InkGoldUI.GoldBright);
            InkGoldUI.DrawText(new Rect(sumCard.x + 22f * s, sumCard.y + 12f * s, sumCard.width * 0.6f, 28f * s),
                $"九重天秘境异兽讨伐进度：{optDone} / {optTotal}", InkGoldUI.ScrollFont, F(18.5f), InkGoldUI.GoldBright, TextAnchor.MiddleLeft);
            InkGoldUI.DrawText(new Rect(sumCard.x + 22f * s, sumCard.y + 40f * s, sumCard.width - 44f * s, 22f * s),
                "四处偏路秘境异兽初见可跳过，亦可击败巨灵神重得筋斗云后腾云回访一网打尽。",
                InkGoldUI.SansFont, F(12.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);

            Rect progR = new Rect(sumCard.xMax - 240f * s, sumCard.y + 24f * s, 214f * s, 10f * s);
            InkGoldUI.DrawForgedBossBar(progR, optTotal > 0 ? optDone / (float)optTotal : 0f, 1f);

            // 成就清单（5 项可选/总成就 + 1 项巨灵神终局成就）
            var entries = new List<OptionalBossAchievementDef>(NineHeavenBalanceCatalog.OptionalBossAchievements);
            entries.Add(new OptionalBossAchievementDef
            {
                achievementId = "ACH_NH_MAIN_JULINGSHEN",
                title = "断斧破九重",
                monsterId = "MON_JULINGSHEN_BOSS",
                zoneId = "NH_Z9_ChangheGate",
                bonusEssence = 600,
                bonusSpiritLight = 3,
                rewardDesc = "击败第九重阊阖双阙天庭镇门先锋《巨灵神》，破除九重古禁重得筋斗云"
            });

            Rect listR = new Rect(area.x, sumCard.yMax + 18f * s, area.width, area.height - 92f * s);
            float cardH = 84f * s;
            achScroll = GUI.BeginScrollView(listR, achScroll, new Rect(0, 0, listR.width - 18f, entries.Count * cardH));
            for (int i = 0; i < entries.Count; i++)
            {
                var a = entries[i];
                bool unlocked = AchievementTracker.IsUnlocked(a.achievementId);
                bool isGrand = a.achievementId == AchievementTracker.AllFourAchievementId || a.achievementId == "ACH_NH_MAIN_JULINGSHEN";
                Rect r = new Rect(0, i * cardH, listR.width - 18f, cardH - 10f * s);

                InkGoldUI.DrawUisilanSlot(r, unlocked, false, isGrand || unlocked, unlocked ? InkGoldUI.GoldBright : InkGoldUI.KunlunCyanBorder);
                InkGoldUI.DrawCinnabarSeal(new Rect(r.x + 18f * s, r.y + (r.height - 32f * s) * 0.5f, 32f * s, 32f * s),
                    unlocked ? "成" : "未", unlocked ? 0.96f : 0.36f);

                float tx = r.x + 66f * s;
                InkGoldUI.DrawText(new Rect(tx, r.y + 10f * s, r.width - 260f * s, 26f * s),
                    $"《{a.title}》" + (unlocked ? "   ·   已达成" : "   ·   未解锁"),
                    InkGoldUI.ScrollFont, F(18f), unlocked ? InkGoldUI.GoldBright : InkGoldUI.Ivory, TextAnchor.MiddleLeft);
                InkGoldUI.DrawText(new Rect(tx, r.y + 39f * s, r.width - 260f * s, 24f * s),
                    a.rewardDesc, InkGoldUI.SansFont, F(12.8f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);

                string reward = "";
                if (a.bonusEssence > 0) reward += $"灵蕴 +{a.bonusEssence}";
                if (a.bonusSpiritLight > 0) reward += (reward.Length > 0 ? "  ·  " : "") + $"灵光 +{a.bonusSpiritLight}";
                InkGoldUI.DrawText(new Rect(r.xMax - 220f * s, r.y, 202f * s, r.height),
                    reward, InkGoldUI.ScrollFont, F(14f), unlocked ? InkGoldUI.KunlunCyan : InkGoldUI.GoldSoft, TextAnchor.MiddleRight);
            }
            GUI.EndScrollView();
        }
    }
}
