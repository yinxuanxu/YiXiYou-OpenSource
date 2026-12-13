using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Save;
using Zaomeng.UI3A;

namespace Zaomeng.Systems.Quest
{
    /// <summary>
    /// 左侧精简任务追踪 HUD（3A 水墨宣纸 UGUI + UI3A_FrostedPaperPanel 版）：
    /// - 展示当前追踪任务标题、当前目标计数、与 WorldAnchor 实时距离及 1 条次级支线概览；
    /// - 全程高频零 GC（仅在任务/计数/米数变动时刷新 Text，缓存玩家引用），保留 UseLegacyOnGuiFallback 回退开关。
    /// </summary>
    public sealed class QuestTrackerHUD : MonoBehaviour
    {
        Transform cachedPlayer;
        float nextPollAt;

        Canvas trackerCanvas;
        CanvasGroup trackerGroup;
        RectTransform mainCardRt;
        Material mainPaperMat;
        Image mainBarAccent;
        Text mainTitleText;
        Text mainObjText;

        RectTransform subCardRt;
        Material subPaperMat;
        Text subTitleText;

        string lastMainTitle = "";
        string lastMainObj = "";
        string lastSubText = "";
        bool hasVisibleQuest;

        void Awake()
        {
            if (!Application.isBatchMode) EnsureUgui();
        }

        void OnDestroy()
        {
            Ui3ACanvasFactory.SafeDestroyMaterial(ref mainPaperMat);
            Ui3ACanvasFactory.SafeDestroyMaterial(ref subPaperMat);
        }

        void EnsureUgui()
        {
            if (trackerCanvas != null) return;
            trackerCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_QuestTrackerCanvas",
                Ui3ACanvasFactory.SortHudBase + 4, interactive: false, out trackerGroup);
            trackerGroup.alpha = 0f;

            // V3.1 极简无黑框任务追踪（仅留 3px 朱砂竖标 + 思源宋体 SemiBold 净白标题，零黑胶布块）
            mainCardRt = Ui3ACanvasFactory.CreateRect(trackerCanvas.transform, "MainQuestCard",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(56f, -232f), new Vector2(420f, 64f));
            Ui3ACanvasFactory.CreateSoftDarkReadabilityHalo(mainCardRt, "QuestReadabilityHalo",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-12f, 0f), new Vector2(520f, 132f), maxAlpha: 0.38f);

            mainBarAccent = Ui3ACanvasFactory.CreateImage(mainCardRt, "VerticalSealBar",
                new Vector2(0f, 0.12f), new Vector2(0f, 0.90f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);

            mainTitleText = Ui3ACanvasFactory.CreateText(mainCardRt, "QuestTitle",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -2f), new Vector2(-20f, 28f), "", Ui3ACanvasFactory.SerifBoldFont, 21,
                Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: true);

            mainObjText = Ui3ACanvasFactory.CreateText(mainCardRt, "QuestObj",
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                new Vector2(16f, -14f), new Vector2(-20f, -32f), "", Ui3ACanvasFactory.SansMediumFont, 15,
                Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: true, wrap: true);

            subCardRt = Ui3ACanvasFactory.CreateRect(trackerCanvas.transform, "SubQuestCard",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(56f, -304f), new Vector2(380f, 28f));
            Ui3ACanvasFactory.CreateImage(subCardRt, "SubBar",
                new Vector2(0f, 0.16f), new Vector2(0f, 0.84f), new Vector2(0f, 0.5f),
                Vector2.zero, new Vector2(2f, 0f), Ui3ACanvasFactory.HairlineBright);
            subTitleText = Ui3ACanvasFactory.CreateText(subCardRt, "SubTitle",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(14f, 0f), new Vector2(-18f, 0f), "", Ui3ACanvasFactory.SansMediumFont, 14,
                Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleLeft, addShadow: true);
            subCardRt.gameObject.SetActive(false);
        }

        Transform GetPlayer()
        {
            if (cachedPlayer != null) return cachedPlayer;
            var tc = FindObjectOfType<TravelController>();
            if (tc != null) { cachedPlayer = tc.transform; return cachedPlayer; }
            var go = GameObject.Find("Player");
            if (go != null) cachedPlayer = go.transform;
            return cachedPlayer;
        }

        void Update()
        {
            if (trackerCanvas == null) return;
            bool hide = Ui3ACanvasFactory.UseLegacyOnGuiFallback || HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen;
            if (hide)
            {
                if (trackerCanvas.enabled) trackerCanvas.enabled = false;
                return;
            }

            if (Time.unscaledTime >= nextPollAt)
            {
                nextPollAt = Time.unscaledTime + 0.30f;
                RefreshQuestDisplay();
            }

            if (trackerCanvas.enabled != hasVisibleQuest)
                trackerCanvas.enabled = hasVisibleQuest;
            if (hasVisibleQuest && trackerGroup != null)
                trackerGroup.alpha = Mathf.MoveTowards(trackerGroup.alpha, 0.95f, Time.unscaledDeltaTime * 4f);
        }

        void RefreshQuestDisplay()
        {
            // 跨幕自愈守护：人在第一幕地府序章时绝不误显旧存档遗留的九重天任务名，实时切换地府主线指引
            string activeScene = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(activeScene)
                && activeScene.IndexOf("Underworld", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                bool bossDefeated = UnifiedSaveManager.HasWorldFlag("FLAG_UW_GATE_BOSS_DEFEATED");
                string uwTitle = bossDefeated ? "序幕 · 破妄出冥" : "序幕 · 破鬼门关";
                string uwObj = bossDefeated ? "◆ 步入鬼门关天阶，启程九重天" : "◆ 迎战幽冥镇关使「鬼门锁魂判官」";
                if (!bossDefeated)
                {
                    var player = GetPlayer();
                    if (player != null)
                    {
                        var enemies = MythEnemyBase.ActiveEnemies;
                        for (int i = 0; i < enemies.Count; i++)
                        {
                            var e = enemies[i];
                            if (e == null || e.IsDead) continue;
                            if (e.monsterId == "MON_UW_GATE_WARDEN" || e.monsterId == "MON_UNDERWORLD_BOSS")
                            {
                                int meters = Mathf.RoundToInt(Vector3.Distance(player.position, e.transform.position));
                                uwObj += $"  [{meters}m]";
                                break;
                            }
                        }
                    }
                }
                hasVisibleQuest = true;
                if (uwTitle != lastMainTitle)
                {
                    lastMainTitle = uwTitle;
                    if (mainTitleText != null) mainTitleText.text = uwTitle;
                    if (mainBarAccent != null) mainBarAccent.color = Ui3ACanvasFactory.CinnabarSeal;
                }
                if (uwObj != lastMainObj)
                {
                    lastMainObj = uwObj;
                    if (mainObjText != null) mainObjText.text = uwObj;
                }
                if (subCardRt != null && subCardRt.gameObject.activeSelf)
                    subCardRt.gameObject.SetActive(false);
                return;
            }

            string trackedId = QuestManager.TrackedQuestId;
            var trackedDef = !string.IsNullOrEmpty(trackedId) ? QuestCatalog.Get(trackedId) : null;
            if (trackedDef == null || QuestManager.GetState(trackedId) != QuestProgressState.InProgress)
            {
                hasVisibleQuest = false;
                return;
            }

            hasVisibleQuest = true;
            var activeObj = QuestManager.GetCurrentActiveObjective(trackedId, out int cur, out int req);
            bool readyTurnIn = activeObj == null && QuestManager.IsReadyToTurnIn(trackedId);

            string objLine;
            string distSuffix = "";
            if (readyTurnIn)
            {
                objLine = "◆ 目标已达成 · 回返交付任务";
            }
            else if (activeObj != null)
            {
                string progressTag = req > 1 ? $" ({cur}/{req})" : "";
                objLine = $"◆ {activeObj.description}{progressTag}";
                var player = GetPlayer();
                if (player != null && !string.IsNullOrEmpty(activeObj.anchorId)
                    && WorldAnchorRegistry.TryGetPosition(activeObj.anchorId, out Vector3 anchorPos))
                {
                    int meters = Mathf.RoundToInt(Vector3.Distance(player.position, anchorPos));
                    distSuffix = $"  [{meters}m]";
                }
            }
            else
            {
                objLine = "◆ 沿古道继续前行";
            }

            string catTag = trackedDef.IsMain ? "主线" : (trackedDef.category == "Collection" ? "收集" : "支线");
            string titleStr = $"{catTag} · {trackedDef.title}";
            string fullObj = objLine + distSuffix;

            if (titleStr != lastMainTitle)
            {
                lastMainTitle = titleStr;
                if (mainTitleText != null) mainTitleText.text = titleStr;
                if (mainBarAccent != null) mainBarAccent.color = trackedDef.IsMain ? Ui3ACanvasFactory.CinnabarSeal : Ui3ACanvasFactory.KunlunCyan;
            }
            if (fullObj != lastMainObj)
            {
                lastMainObj = fullObj;
                if (mainObjText != null) mainObjText.text = fullObj;
            }

            QuestDef secondaryDef = FindSecondaryActiveQuest(trackedId);
            if (subCardRt != null)
            {
                bool showSub = secondaryDef != null;
                subCardRt.gameObject.SetActive(showSub);
                if (showSub)
                {
                    var subObj = QuestManager.GetCurrentActiveObjective(secondaryDef.id, out int sc, out int sr);
                    string subProg = (subObj != null && sr > 1) ? $" ({sc}/{sr})" : "";
                    string subStr = $"支线 · {secondaryDef.title}{subProg}";
                    if (subStr != lastSubText)
                    {
                        lastSubText = subStr;
                        if (subTitleText != null) subTitleText.text = subStr;
                    }
                }
            }
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (HudImmersionCoordinator.ShouldHideAllHud || InkGoldUI.IsAnyModalOpen) return;

            string trackedId = QuestManager.TrackedQuestId;
            var trackedDef = !string.IsNullOrEmpty(trackedId) ? QuestCatalog.Get(trackedId) : null;
            if (trackedDef == null || QuestManager.GetState(trackedId) != QuestProgressState.InProgress)
                return;

            GUI.depth = 6;
            float s = InkGoldUI.FitScale;
            float x = 32f * s;
            float y = Screen.height * 0.25f;
            float w = Mathf.Clamp(330f * s, 250f, 380f);
            Rect mainBox = new Rect(x, y, w, 74f * s);
            InkGoldUI.Fill(mainBox, new Color(0.032f, 0.044f, 0.050f, 0.72f));
            InkGoldUI.DrawText(new Rect(mainBox.x + 14f * s, mainBox.y + 6f * s, mainBox.width - 20f * s, 24f * s),
                trackedDef.title, InkGoldUI.ScrollFont, Mathf.RoundToInt(16.5f * s), InkGoldUI.GoldBright, TextAnchor.MiddleLeft, FontStyle.Bold, true);
        }

        static QuestDef FindSecondaryActiveQuest(string excludeId)
        {
            var entries = UnifiedSaveManager.Current.quests.entries;
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e == null || e.state != QuestProgressState.InProgress || e.questId == excludeId) continue;
                var def = QuestCatalog.Get(e.questId);
                if (def != null) return def;
            }
            return null;
        }
    }
}
