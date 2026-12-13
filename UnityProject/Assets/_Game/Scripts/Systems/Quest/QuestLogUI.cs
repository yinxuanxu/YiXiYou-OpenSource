using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Achievement;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Quest
{
    /// <summary>
    /// 《任务志》（按 L 键打开 · 乌丝栏无框宋代古卷版）：
    /// - 顶部页签：主线 / 支线 / 天书与回访 / 已完成 + 右上直达《山海异兽录 [K]》；
    /// - 左侧清雅乌丝栏清单（按 map_tiers_nine_heaven.json 的 activeOrder 自动排序，零厚重黑框）；
    /// - 右侧无框古籍志传 + 对应重天引路 NPC 宋画羽化肖像（UI/Sanctum/NPCs/<npcId>）+ 实时目标与赏赐。
    /// </summary>
    public sealed class QuestLogUI : MonoBehaviour
    {
        const string ModalId = "QuestLogUI";

        [Header("快捷键（默认 L，避开键盘普攻 J；Inspector 可按需修改）")]
        public KeyCode toggleKey = KeyCode.L;

        public static bool IsOpen { get; private set; }
        public static QuestLogUI Instance { get; private set; }

        enum TabFilter { Main, Side, Special, Completed }

        TabFilter activeTab = TabFilter.Main;
        int selectedIdx;
        Vector2 listScroll;
        float openAnim;
        readonly List<QuestDef> filtered = new List<QuestDef>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            IsOpen = false;
            Instance = null;
        }

        void Awake()
        {
            Instance = this;
            IsOpen = false;
            InkGoldUI.RegisterModal(ModalId, () => IsOpen, () => IsOpen, Close, escPriority: 60);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            IsOpen = false;
            InkGoldUI.UnregisterModal(ModalId);
        }

        public void Open()
        {
            if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback)
            {
                NineHeavenUnifiedHubUI.EnsureExists().OpenJournal(1);
                return;
            }
            if (IsOpen) return;
            InkGoldUI.CloseOtherExternalModals(ModalId);
            IsOpen = true;
            openAnim = 0f;
            selectedIdx = 0;
            RebuildFilteredList();
            InkGoldUI.SyncCursorState();
            Sfx.Skill();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            InkGoldUI.NotifyModalClosed(0.18f);
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        void Update()
        {
            if (MainMenu.IsOpen || HudImmersionCoordinator.IsPhotoModeActive || GameFlow.IsModalOpen || Alchemy.IsOpen || LoreReaderUI.IsOpen || GuideSystem.IsOpen)
                return;

            if (Input.GetKeyDown(toggleKey))
            {
                if (!Zaomeng.UI3A.Ui3ACanvasFactory.UseLegacyOnGuiFallback)
                {
                    NineHeavenUnifiedHubUI.EnsureExists().ToggleTab(UnifiedHubTab.Journal, 1);
                    return;
                }
                if (IsOpen) Close();
                else if (!InkGoldUI.IsAnyModalOpen) Open();
                return;
            }

            if (!IsOpen) return;
            openAnim = Mathf.MoveTowards(openAnim, 1f, Time.unscaledDeltaTime * 6.2f);
            InkGoldUI.SyncCursorState();

            if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
                selectedIdx = Mathf.Max(0, selectedIdx - 1);
            else if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
                selectedIdx = Mathf.Min(Mathf.Max(0, filtered.Count - 1), selectedIdx + 1);
            else if (Input.GetKeyDown(KeyCode.Space) && filtered.Count > 0 && selectedIdx < filtered.Count)
            {
                var q = filtered[selectedIdx];
                if (QuestManager.GetState(q.id) == QuestProgressState.InProgress)
                {
                    bool already = QuestManager.TrackedQuestId == q.id;
                    QuestManager.SetTrackedQuest(already ? "" : q.id);
                    Toast.Show(already ? "已取消追踪" : $"正在追踪 · {q.title}", 1.5f);
                }
            }
        }

        void RebuildFilteredList()
        {
            filtered.Clear();
            var all = QuestCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                var q = all[i];
                var st = QuestManager.GetState(q.id);
                if (activeTab == TabFilter.Completed)
                {
                    if (st == QuestProgressState.Completed) filtered.Add(q);
                }
                else
                {
                    if (st != QuestProgressState.InProgress) continue;
                    if (activeTab == TabFilter.Main && q.IsMain) filtered.Add(q);
                    else if (activeTab == TabFilter.Side && q.category == "Side") filtered.Add(q);
                    else if (activeTab == TabFilter.Special && (q.category == "Collection" || q.category == "Revisit")) filtered.Add(q);
                }
            }

            filtered.Sort((a, b) =>
            {
                int oa = MapDataCatalog.GetActiveOrder(a.zoneId);
                int ob = MapDataCatalog.GetActiveOrder(b.zoneId);
                int cmp = oa.CompareTo(ob);
                return cmp != 0 ? cmp : string.CompareOrdinal(a.id, b.id);
            });

            if (selectedIdx >= filtered.Count)
                selectedIdx = Mathf.Max(0, filtered.Count - 1);
        }

        void OnGUI()
        {
            if (!IsOpen) return;
            GUI.depth = -35;
            RebuildFilteredList();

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

            // 顶部标题、朱砂方印与过滤页签
            InkGoldUI.DrawCinnabarSeal(new Rect(x, y + 10f * s, 26f * s, 26f * s), "志", 0.94f);
            InkGoldUI.DrawText(new Rect(x + 36f * s, y, 140f * s, 46f * s), "任 务 志",
                InkGoldUI.BrushFont, F(34), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true);

            float tx = x + 190f * s;
            DrawFilterTab(new Rect(tx, y + 5f * s, 92f * s, 38f * s), "主 线", TabFilter.Main, F(18.5f));
            DrawFilterTab(new Rect(tx + 104f * s, y + 5f * s, 92f * s, 38f * s), "支 线", TabFilter.Side, F(18.5f));
            DrawFilterTab(new Rect(tx + 208f * s, y + 5f * s, 138f * s, 38f * s), "天书与回访", TabFilter.Special, F(18.5f));
            DrawFilterTab(new Rect(tx + 358f * s, y + 5f * s, 100f * s, 38f * s), "已完成", TabFilter.Completed, F(18.5f));

            Rect bookBtn = new Rect(x + w - 138f * s, y + 6f * s, 138f * s, 32f * s);
            if (InkGoldUI.DrawPrepButton(bookBtn, "异兽录与成就 [K]", F(13f), true))
            {
                GUI.color = prevCol;
                Close();
                BestiaryAchievementUI.EnsureExists().Open(false);
                return;
            }

            int doneCount = CountCompletedQuests();
            AchievementTracker.GetOptionalBossProgress(out int optDone, out int optTotal);
            InkGoldUI.DrawText(new Rect(x, y, w - 152f * s, 46f * s),
                $"九重秘境异兽 {optDone}/{optTotal}   ·   已成 {doneCount}/{QuestCatalog.All.Count}",
                InkGoldUI.ScrollFont, F(14.5f), InkGoldUI.KunlunCyan, TextAnchor.MiddleRight);

            InkGoldUI.DrawFadeHairline(new Rect(x, y + 50f * s, w, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.36f));

            float bodyY = y + 64f * s;
            float bodyH = footer - bodyY - 12f * s;
            float listW = Mathf.Clamp(w * 0.28f, 250f * s, 350f * s);

            // 左栏：清雅乌丝栏任务清单
            Rect listRect = new Rect(x, bodyY, listW, bodyH);
            if (filtered.Count == 0)
            {
                Rect emptyR = new Rect(listRect.x, listRect.y + 12f * s, listRect.width, 118f * s);
                InkGoldUI.DrawUisilanSlot(emptyR, false, false, false, InkGoldUI.GoldSoft);
                InkGoldUI.DrawText(new Rect(emptyR.x + 14f * s, emptyR.y + 20f * s, emptyR.width - 28f * s, 30f * s),
                    activeTab == TabFilter.Completed ? "尚无已完结之务" : "此卷暂无进行中任务",
                    InkGoldUI.ScrollFont, F(17), InkGoldUI.Ivory, TextAnchor.MiddleCenter);
                InkGoldUI.DrawWrappedText(new Rect(emptyR.x + 14f * s, emptyR.y + 56f * s, emptyR.width - 28f * s, 48f * s),
                    activeTab == TabFilter.Main ? "前往第一重还阳松崖，与玄衡星官交谈即可开启九重主线。" : "探索九重天星官云台、古碑与秘境可触发更多支线。",
                    InkGoldUI.SansFont, F(12.2f), InkGoldUI.PrepMuted, TextAnchor.UpperCenter);
            }
            else
            {
                float rowH = 62f * s;
                listScroll = GUI.BeginScrollView(listRect, listScroll, new Rect(0, 0, listW - 18f, filtered.Count * rowH));
                for (int i = 0; i < filtered.Count; i++)
                {
                    var q = filtered[i];
                    bool sel = i == selectedIdx;
                    bool tracked = QuestManager.TrackedQuestId == q.id;
                    Rect row = new Rect(0, i * rowH, listW - 18f, rowH - 4f * s);
                    bool hov = row.Contains(Event.current.mousePosition);

                    if (sel || hov)
                        InkGoldUI.DrawUisilanSlot(row, sel, hov, sel, q.IsMain ? InkGoldUI.GoldBright : InkGoldUI.KunlunCyan);
                    InkGoldUI.DrawFadeHairline(new Rect(6f * s, row.yMax + 1f, row.width - 12f * s, 1f),
                        new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.16f));

                    InkGoldUI.DrawText(new Rect(14f * s, row.y + 6f * s, row.width - 88f * s, 26f * s),
                        q.title, InkGoldUI.ScrollFont, F(16.8f), sel ? InkGoldUI.GoldBright : InkGoldUI.Ivory, TextAnchor.MiddleLeft);

                    if (tracked)
                    {
                        InkGoldUI.DrawText(new Rect(row.width - 82f * s, row.y + 7f * s, 74f * s, 22f * s),
                            "◆ 追踪", InkGoldUI.SansFont, F(11.5f), InkGoldUI.GoldBright, TextAnchor.MiddleRight, FontStyle.Bold);
                    }

                    string zoneLabel = MapDataCatalog.GetZoneDisplayName(q.zoneId);
                    InkGoldUI.DrawText(new Rect(14f * s, row.y + 33f * s, row.width - 24f * s, 18f * s),
                        zoneLabel, InkGoldUI.SansFont, F(11.8f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);

                    if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                        selectedIdx = i;
                }
                GUI.EndScrollView();
            }

            // 中间发丝乌丝栏竖线
            float splitX = listRect.xMax + 18f * s;
            InkGoldUI.DrawFadeHairline(new Rect(splitX, bodyY + 6f * s, 1f, bodyH - 12f * s),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.28f));

            // 右栏：无框古籍志传 + 对应重天引路人物羽化宋画肖像
            float dx = splitX + 28f * s;
            float dw = x + w - dx;
            if (filtered.Count > 0 && selectedIdx < filtered.Count)
            {
                DrawQuestDetail(new Rect(dx, bodyY, dw, bodyH), filtered[selectedIdx], s);
            }

            // 底部提示栏
            InkGoldUI.DrawFadeHairline(new Rect(x, footer, w, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.28f));
            InkGoldUI.DrawText(new Rect(x, footer + 4f * s, w, 32f * s),
                "W / S  切换任务     ·     Space  切换追踪", InkGoldUI.ScrollFont, F(13.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleLeft);
            InkGoldUI.DrawText(new Rect(x, footer + 4f * s, w, 32f * s),
                $"{toggleKey.ToString().ToUpperInvariant()} / ESC  合卷", InkGoldUI.ScrollFont, F(13.5f), InkGoldUI.PrepMuted, TextAnchor.MiddleRight);
            GUI.color = prevCol;
        }

        void DrawFilterTab(Rect r, string label, TabFilter tab, int fontSize)
        {
            bool sel = activeTab == tab;
            bool hov = r.Contains(Event.current.mousePosition);
            Color col = sel ? InkGoldUI.GoldBright : (hov ? InkGoldUI.JadeWhite : InkGoldUI.PrepMuted);
            InkGoldUI.DrawText(r, label, InkGoldUI.ScrollFont, fontSize, col, TextAnchor.MiddleCenter);
            if (sel)
                InkGoldUI.DrawFadeHairline(new Rect(r.x + 8f, r.yMax - 2f, r.width - 16f, 1.5f), InkGoldUI.GoldBright);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none))
            {
                activeTab = tab;
                selectedIdx = 0;
            }
        }

        static string ResolveZoneGuideNpcId(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return "npc_t1_warden";
            if (zoneId.Contains("Z1")) return "npc_t1_warden";
            if (zoneId.Contains("Z2")) return "npc_t2_herb_boy";
            if (zoneId.Contains("Z3")) return "npc_z3_jianmu_elder";
            if (zoneId.Contains("Z4")) return "npc_t4_smith";
            if (zoneId.Contains("Z5")) return "npc_t5_frost_wanderer";
            if (zoneId.Contains("Z6")) return "npc_t6_thunder_sage";
            if (zoneId.Contains("Z7")) return "npc_z7_jade_keeper";
            if (zoneId.Contains("Z8")) return "npc_t8_chronicler";
            if (zoneId.Contains("Z9")) return "npc_t9_julingshen";
            return "npc_t1_warden";
        }

        void DrawQuestDetail(Rect area, QuestDef q, float s)
        {
            int F(float sz) => Mathf.RoundToInt(sz * s);
            var saveEntry = UnifiedSaveManager.FindQuestEntry(q.id);
            string catName = q.IsMain ? "主 线 任 务" : (q.category == "Collection" ? "天 书 收 集" : (q.category == "Revisit" ? "神 通 回 访" : "支 线 任 务"));
            string zoneName = MapDataCatalog.GetZoneDisplayName(q.zoneId);

            // 右侧淡雅宋画引路人物肖像（羽化融入右缘，不遮文字）
            Texture2D npcTex = DialogueUI.GetNpcPortrait(ResolveZoneGuideNpcId(q.zoneId));
            float textW = area.width;
            if (npcTex != null && area.width > 520f * s)
            {
                float portW = Mathf.Clamp(area.width * 0.34f, 200f * s, 310f * s);
                float portH = Mathf.Min(area.height - 56f * s, portW * (682f / 512f));
                Rect portR = new Rect(area.xMax - portW, area.y + 8f * s, portW, portH);
                Color prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, 0.90f);
                GUI.DrawTexture(portR, npcTex, ScaleMode.ScaleToFit, true);
                GUI.color = prev;
                textW = area.width - portW - 20f * s;
            }

            InkGoldUI.DrawText(new Rect(area.x, area.y + 2f * s, textW, 24f * s),
                $"{catName}   ·   {zoneName}", InkGoldUI.ScrollFont, F(14.5f), q.IsMain ? InkGoldUI.Cinnabar : InkGoldUI.KunlunCyan, TextAnchor.MiddleLeft);

            InkGoldUI.DrawText(new Rect(area.x, area.y + 28f * s, textW, 48f * s),
                q.title, InkGoldUI.BrushFont, F(38), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Normal, true);

            InkGoldUI.DrawFadeHairline(new Rect(area.x, area.y + 80f * s, textW, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.36f));

            float cy = area.y + 92f * s;
            InkGoldUI.DrawWrappedText(new Rect(area.x, cy, textW, 84f * s),
                q.summary, InkGoldUI.ScrollFont, F(16.8f), InkGoldUI.Ivory, TextAnchor.UpperLeft);
            cy += 92f * s;

            // 当前目标清单
            InkGoldUI.DrawText(new Rect(area.x, cy, textW, 22f * s), "【当前目标】",
                InkGoldUI.SansFont, F(12.8f), InkGoldUI.GoldSoft, TextAnchor.MiddleLeft, FontStyle.Bold);
            cy += 28f * s;

            if (q.objectives != null)
            {
                for (int i = 0; i < q.objectives.Length; i++)
                {
                    var obj = q.objectives[i];
                    if (obj == null) continue;
                    int cur = 0;
                    int req = Mathf.Max(1, obj.count);
                    bool done = saveEntry != null && saveEntry.state == QuestProgressState.Completed;
                    if (!done && saveEntry != null && saveEntry.objectives != null)
                    {
                        for (int k = 0; k < saveEntry.objectives.Count; k++)
                        {
                            if (saveEntry.objectives[k].objectiveId == obj.id)
                            {
                                cur = saveEntry.objectives[k].currentCount;
                                done = saveEntry.objectives[k].completed || cur >= req;
                                break;
                            }
                        }
                    }

                    string mark = done ? "✓ " : "◆ ";
                    string countSuffix = req > 1 ? $"  ({(done ? req : cur)}/{req})" : "";
                    Color lineCol = done ? InkGoldUI.PrepMuted : InkGoldUI.JadeWhite;
                    InkGoldUI.DrawText(new Rect(area.x + 6f * s, cy, textW - 12f * s, 26f * s),
                        mark + obj.description + countSuffix, InkGoldUI.SansFont, F(14.5f), lineCol, TextAnchor.MiddleLeft);
                    cy += 28f * s;
                }
            }

            // 赏赐预览
            cy += 16f * s;
            InkGoldUI.DrawFadeHairline(new Rect(area.x, cy, textW, 1f),
                new Color(InkGoldUI.GoldSoft.r, InkGoldUI.GoldSoft.g, InkGoldUI.GoldSoft.b, 0.28f));
            cy += 12f * s;

            InkGoldUI.DrawText(new Rect(area.x, cy, textW, 22f * s), "【完成赏赐】",
                InkGoldUI.SansFont, F(12.8f), InkGoldUI.GoldSoft, TextAnchor.MiddleLeft, FontStyle.Bold);
            cy += 26f * s;

            string rewardSummary = BuildRewardText(q);
            InkGoldUI.DrawWrappedText(new Rect(area.x + 6f * s, cy, textW - 12f * s, 54f * s),
                rewardSummary, InkGoldUI.ScrollFont, F(15.8f), InkGoldUI.GoldBright, TextAnchor.UpperLeft);

            // 底部追踪开关按钮
            if (QuestManager.GetState(q.id) == QuestProgressState.InProgress)
            {
                bool isTracked = QuestManager.TrackedQuestId == q.id;
                Rect btn = new Rect(area.xMax - 188f * s, area.yMax - 44f * s, 180f * s, 36f * s);
                if (InkGoldUI.DrawPrepButton(btn, isTracked ? "取消追踪" : "设为追踪 [Space]", F(14.5f), true))
                {
                    QuestManager.SetTrackedQuest(isTracked ? "" : q.id);
                }
            }
        }

        static string BuildRewardText(QuestDef q)
        {
            if (q == null || q.rewards == null) return "无";
            var parts = new List<string>();
            if (q.rewards.essence > 0) parts.Add($"灵蕴 ×{q.rewards.essence}");
            if (q.rewards.items != null)
            {
                for (int i = 0; i < q.rewards.items.Length; i++)
                {
                    var it = q.rewards.items[i];
                    if (it != null && it.itemId > 0)
                        parts.Add($"{ItemDb.NameOf(it.itemId)} ×{Mathf.Max(1, it.count)}");
                }
            }
            if (q.rewards.unlockAbilities != null)
            {
                for (int i = 0; i < q.rewards.unlockAbilities.Length; i++)
                {
                    if (!string.IsNullOrEmpty(q.rewards.unlockAbilities[i]))
                        parts.Add($"神通 · {UnifiedSaveManager.GetAbilityDisplayName(q.rewards.unlockAbilities[i])}");
                }
            }
            return parts.Count > 0 ? string.Join("　　|　　", parts) : "修为历练";
        }

        static int CountCompletedQuests()
        {
            int n = 0;
            var entries = UnifiedSaveManager.Current.quests.entries;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i] != null && entries[i].state == QuestProgressState.Completed) n++;
            return n;
        }
    }
}
