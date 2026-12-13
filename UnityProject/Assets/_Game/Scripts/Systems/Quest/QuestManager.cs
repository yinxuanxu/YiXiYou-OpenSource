using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Quest
{
    /// <summary>
    /// 《忆西游》任务系统核心控制器：
    /// - 全数据驱动加载 quests_nine_heaven.json；
    /// - 与 UnifiedSaveManager 双向持久化；
    /// - 自动监听对话、交互机关、击杀敌人、拾取物品（含 TAG_SKYBOOK_PAGE 标签）、敲击物件、炼丹产出、阅读碑文与到达锚点区域。
    /// </summary>
    public sealed class QuestManager : MonoBehaviour
    {
        public static QuestManager Instance { get; private set; }

        [Header("到达区域判定半径（米）")]
        public float reachAreaRadius = 5.5f;

        /// <summary>任务状态或目标进度变化时广播。</summary>
        public static event Action QuestsChanged;

        /// <summary>任务接取或完成时广播（questId, completed）。</summary>
        public static event Action<string, bool> QuestMilestone;

        Transform cachedPlayer;
        float nextAreaCheckAt;

        public static void EnsureInitialized()
        {
            if (Instance != null) return;
            var existing = FindObjectOfType<QuestManager>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }
            var go = new GameObject("QuestManager_Host");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<QuestManager>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            QuestCatalog.EnsureLoaded();
            MapDataCatalog.EnsureLoaded();
        }

        void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
            UnifiedSaveManager.AfterLoad += HandleSaveLoaded;
            Inventory.ItemAdded += HandleItemAdded;
            Alchemy.ItemCrafted += HandleItemCrafted;
            TravelEnemyAI.AnyEnemyDefeated += HandleEnemyDefeated;
            InteractionManager.Interacted += HandleInteracted;
            HittableWorldProp.PropHit += HandlePropHit;
            LoreReaderUI.LoreOpened += HandleLoreOpened;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnifiedSaveManager.AfterLoad -= HandleSaveLoaded;
            Inventory.ItemAdded -= HandleItemAdded;
            Alchemy.ItemCrafted -= HandleItemCrafted;
            TravelEnemyAI.AnyEnemyDefeated -= HandleEnemyDefeated;
            InteractionManager.Interacted -= HandleInteracted;
            HittableWorldProp.PropHit -= HandlePropHit;
            LoreReaderUI.LoreOpened -= HandleLoreOpened;
        }

        void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            cachedPlayer = null;
            EnsureStarterQuestIfAppropriate();
            QuestsChanged?.Invoke();
        }

        void Start()
        {
            EnsureStarterQuestIfAppropriate();
            SyncInventoryCollectObjectives();
        }

        void Update()
        {
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen || Time.timeScale <= 0.001f) return;
            if (Time.time < nextAreaCheckAt) return;
            nextAreaCheckAt = Time.time + 0.35f;

            CheckReachAreaObjectives();
        }

        void HandleSaveLoaded(UnifiedSaveData _)
        {
            EnsureStarterQuestIfAppropriate();
            SyncInventoryCollectObjectives();
            QuestsChanged?.Invoke();
        }

        void EnsureStarterQuestIfAppropriate()
        {
            // 跨幕状态自愈：身处第一幕地府序章时绝不自动接取或强显九重天任务（避免旧存档跨幕任务名错显）
            string activeScene = SceneManager.GetActiveScene().name;
            if (!string.IsNullOrEmpty(activeScene)
                && activeScene.IndexOf("Underworld", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return;
            }

            // 若玩家尚无任何进行中或已完成主线，自动接取第一重主线 MQ_NH_01
            var all = QuestCatalog.All;
            bool anyMainStarted = false;
            for (int i = 0; i < all.Count; i++)
            {
                if (!all[i].IsMain) continue;
                var st = GetState(all[i].id);
                if (st == QuestProgressState.InProgress || st == QuestProgressState.Completed)
                {
                    anyMainStarted = true;
                    break;
                }
            }

            if (!anyMainStarted)
            {
                var mq1 = QuestCatalog.Get("MQ_NH_01");
                if (mq1 != null && mq1.autoAcceptOnEnterZone)
                    AcceptQuest("MQ_NH_01", silent: true);
            }

            EnsureValidTrackedQuest();
        }

        // =====================================================================
        // 状态查询 API（供对话条件、任务日志、小地图/大地图调用）
        // =====================================================================

        public static QuestProgressState GetState(string questId)
        {
            var entry = UnifiedSaveManager.FindQuestEntry(questId);
            return entry != null ? entry.state : QuestProgressState.NotStarted;
        }

        /// <summary>
        /// 返回与策划 JSON 对齐的语义状态字符串：NotStarted / Active / ReadyToTurnIn / Completed / Failed。
        /// </summary>
        public static string GetSemanticState(string questId)
        {
            var state = GetState(questId);
            if (state == QuestProgressState.NotStarted) return "NotStarted";
            if (state == QuestProgressState.Completed) return "Completed";
            if (state == QuestProgressState.Failed) return "Failed";
            return AreRequiredObjectivesComplete(questId) ? "ReadyToTurnIn" : "Active";
        }

        public static bool IsReadyToTurnIn(string questId) =>
            GetState(questId) == QuestProgressState.InProgress && AreRequiredObjectivesComplete(questId);

        public static bool AreRequiredObjectivesComplete(string questId)
        {
            var def = QuestCatalog.Get(questId);
            var entry = UnifiedSaveManager.FindQuestEntry(questId);
            if (def == null || entry == null || def.objectives == null) return false;

            for (int i = 0; i < def.objectives.Length; i++)
            {
                var objDef = def.objectives[i];
                if (objDef == null || objDef.optional) continue;
                var objSave = FindObjectiveSave(entry, objDef.id);
                int req = Mathf.Max(1, objDef.count);
                if (objSave == null || (!objSave.completed && objSave.currentCount < req))
                    return false;
            }
            return true;
        }

        public static bool CanAcceptQuest(string questId)
        {
            var def = QuestCatalog.Get(questId);
            if (def == null) return false;
            if (GetState(questId) != QuestProgressState.NotStarted) return false;

            if (def.prereqQuestIds != null)
            {
                for (int i = 0; i < def.prereqQuestIds.Length; i++)
                {
                    if (!string.IsNullOrEmpty(def.prereqQuestIds[i])
                        && GetState(def.prereqQuestIds[i]) != QuestProgressState.Completed)
                        return false;
                }
            }

            if (def.prereqFlags != null)
            {
                for (int i = 0; i < def.prereqFlags.Length; i++)
                {
                    if (!string.IsNullOrEmpty(def.prereqFlags[i])
                        && !UnifiedSaveManager.HasWorldFlag(def.prereqFlags[i]))
                        return false;
                }
            }

            if (!string.IsNullOrEmpty(def.abilityGate) && !UnifiedSaveManager.HasAbility(def.abilityGate))
                return false;

            return true;
        }

        public static string TrackedQuestId => UnifiedSaveManager.GetTrackedQuest();

        public static void SetTrackedQuest(string questId)
        {
            if (!string.IsNullOrEmpty(questId) && GetState(questId) != QuestProgressState.InProgress)
                return;
            UnifiedSaveManager.SetTrackedQuest(questId);
            QuestsChanged?.Invoke();
        }

        public static QuestObjectiveDef GetCurrentActiveObjective(string questId, out int curCount, out int targetCount)
        {
            curCount = 0;
            targetCount = 1;
            var def = QuestCatalog.Get(questId);
            var entry = UnifiedSaveManager.FindQuestEntry(questId);
            if (def == null || entry == null || def.objectives == null) return null;

            for (int i = 0; i < def.objectives.Length; i++)
            {
                var o = def.objectives[i];
                if (o == null) continue;
                var os = FindObjectiveSave(entry, o.id);
                int req = Mathf.Max(1, o.count);
                int cur = os != null ? os.currentCount : 0;
                if (cur < req && (os == null || !os.completed))
                {
                    curCount = cur;
                    targetCount = req;
                    return o;
                }
            }
            return null;
        }

        // =====================================================================
        // 任务接取与交付结算
        // =====================================================================

        public static bool AcceptQuest(string questId, bool silent = false)
        {
            EnsureInitialized();
            var def = QuestCatalog.Get(questId);
            if (def == null) return false;
            if (GetState(questId) != QuestProgressState.NotStarted) return false;

            var entry = UnifiedSaveManager.GetOrCreateQuestEntry(questId);
            entry.state = QuestProgressState.InProgress;
            entry.currentStageIndex = 0;
            entry.acceptedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            entry.objectives.Clear();

            if (def.objectives != null)
            {
                for (int i = 0; i < def.objectives.Length; i++)
                {
                    var o = def.objectives[i];
                    if (o == null) continue;
                    entry.objectives.Add(new QuestObjectiveSaveEntry
                    {
                        objectiveId = o.id,
                        currentCount = 0,
                        targetCount = Mathf.Max(1, o.count),
                        completed = false
                    });
                }
            }

            // 若当前无追踪或接取的是主线任务，自动设为追踪
            if (string.IsNullOrEmpty(TrackedQuestId) || def.IsMain)
                UnifiedSaveManager.SetTrackedQuest(questId);

            Instance?.SyncInventoryCollectObjectives();
            SyncAlreadySatisfiedWorldStates(def, entry);

            if (!silent)
            {
                Sfx.Unlock();
                string prefix = def.IsMain ? "接取主线" : "接取任务";
                Toast.Show($"{prefix} · {def.title}", 2.2f);
            }

            CheckAutoComplete(def, entry);
            UnifiedSaveManager.AutoSave();
            QuestMilestone?.Invoke(questId, false);
            QuestsChanged?.Invoke();
            return true;
        }

        public static bool CompleteQuest(string questId)
        {
            EnsureInitialized();
            var def = QuestCatalog.Get(questId);
            if (def == null) return false;
            var entry = UnifiedSaveManager.GetOrCreateQuestEntry(questId);
            if (entry.state == QuestProgressState.Completed) return false;

            entry.state = QuestProgressState.Completed;
            entry.completedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            for (int i = 0; i < entry.objectives.Count; i++)
            {
                entry.objectives[i].completed = true;
                entry.objectives[i].currentCount = entry.objectives[i].targetCount;
            }

            GrantQuestRewards(def);

            Sfx.Unlock();
            Toast.Show($"任务完成 · {def.title}", 2.6f);

            // 若配置了 nextMainQuestId，自动承接下一重主线
            string nextMain = def.GetExt("nextMainQuestId");
            if (!string.IsNullOrEmpty(nextMain) && GetState(nextMain) == QuestProgressState.NotStarted)
                AcceptQuest(nextMain, silent: true);

            EnsureValidTrackedQuest();
            UnifiedSaveManager.AutoSave();
            QuestMilestone?.Invoke(questId, true);
            QuestsChanged?.Invoke();
            return true;
        }

        static void GrantQuestRewards(QuestDef def)
        {
            if (def == null || def.rewards == null) return;
            var r = def.rewards;

            if (r.essence > 0) Progress.AddEssence(r.essence);

            if (r.items != null)
            {
                for (int i = 0; i < r.items.Length; i++)
                {
                    var it = r.items[i];
                    if (it != null && it.itemId > 0 && it.count > 0)
                        Inventory.Add(it.itemId, it.count);
                }
            }

            if (r.unlockAbilities != null)
            {
                for (int i = 0; i < r.unlockAbilities.Length; i++)
                {
                    string ab = r.unlockAbilities[i];
                    if (string.IsNullOrEmpty(ab)) continue;
                    if (UnifiedSaveManager.UnlockAbility(ab))
                        Toast.Show($"神通复苏 · {UnifiedSaveManager.GetAbilityDisplayName(ab)}", 2.6f);
                }
            }

            if (r.unlockFlags != null)
            {
                for (int i = 0; i < r.unlockFlags.Length; i++)
                {
                    if (!string.IsNullOrEmpty(r.unlockFlags[i]))
                        UnifiedSaveManager.SetWorldFlag(r.unlockFlags[i], "1");
                }
            }
        }

        // =====================================================================
        // 各类事件推进接口
        // =====================================================================

        public static void NotifyNpcTalked(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return;
            EnsureInitialized();
            Instance.AdvanceObjectives("TalkNpc", npcId, 1);
        }

        /// <summary>统一敌人击杀上报入口（供 MythEnemyBase / Boss AI / TravelEnemyAI 共用）。</summary>
        public static void NotifyEnemyKilled(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return;
            EnsureInitialized();
            Instance.AdvanceObjectives("DefeatEnemy", monsterId, 1);
        }

        public static void NotifyEnterZone(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return;
            EnsureInitialized();
            var all = QuestCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                var q = all[i];
                if (q.zoneId == zoneId && q.autoAcceptOnEnterZone && CanAcceptQuest(q.id))
                    AcceptQuest(q.id);
            }
        }

        void HandleItemAdded(int itemId, int addedCount)
        {
            SyncInventoryCollectObjectives();
        }

        void HandleItemCrafted(int itemId, int craftedCount)
        {
            AdvanceObjectives("CraftItem", itemId.ToString(), craftedCount);
        }

        void HandleEnemyDefeated(string monsterId, TravelEnemyAI enemy)
        {
            if (string.IsNullOrEmpty(monsterId)) return;
            AdvanceObjectives("DefeatEnemy", monsterId, 1);
        }

        void HandleInteracted(string interactableId, string componentType, string subType)
        {
            if (string.IsNullOrEmpty(interactableId)) return;
            AdvanceObjectives("InteractMechanism", interactableId, 1);
        }

        void HandlePropHit(string propId, int curHits, int reqHits, bool reached)
        {
            if (string.IsNullOrEmpty(propId)) return;
            SetObjectiveCount("HitProp", propId, curHits);
        }

        void HandleLoreOpened(string loreId)
        {
            if (string.IsNullOrEmpty(loreId)) return;
            AdvanceObjectives("InspectLore", loreId, 1);
        }

        void CheckReachAreaObjectives()
        {
            if (cachedPlayer == null)
            {
                var tc = FindObjectOfType<TravelController>();
                if (tc != null) cachedPlayer = tc.transform;
                else
                {
                    var go = GameObject.Find("Player");
                    if (go != null) cachedPlayer = go.transform;
                }
            }
            if (cachedPlayer == null) return;

            var entries = UnifiedSaveManager.Current.quests.entries;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || entry.state != QuestProgressState.InProgress) continue;
                var def = QuestCatalog.Get(entry.questId);
                if (def == null || def.objectives == null) continue;

                for (int j = 0; j < def.objectives.Length; j++)
                {
                    var obj = def.objectives[j];
                    if (obj == null || obj.type != "ReachArea") continue;
                    var os = FindObjectiveSave(entry, obj.id);
                    if (os != null && os.completed) continue;

                    string anchor = !string.IsNullOrEmpty(obj.anchorId) ? obj.anchorId : obj.targetId;
                    if (WorldAnchorRegistry.TryGetPosition(anchor, out Vector3 targetPos))
                    {
                        if ((cachedPlayer.position - targetPos).sqrMagnitude <= reachAreaRadius * reachAreaRadius)
                        {
                            AdvanceObjectives("ReachArea", obj.targetId, 1);
                            break;
                        }
                    }
                }
            }
        }

        void SyncInventoryCollectObjectives()
        {
            var entries = UnifiedSaveManager.Current.quests.entries;
            bool dirty = false;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || entry.state != QuestProgressState.InProgress) continue;
                var def = QuestCatalog.Get(entry.questId);
                if (def == null || def.objectives == null) continue;

                for (int j = 0; j < def.objectives.Length; j++)
                {
                    var obj = def.objectives[j];
                    if (obj == null || obj.type != "CollectItem") continue;
                    int owned = CountOwnedForTarget(obj.targetId);
                    var os = EnsureObjectiveSave(entry, obj);
                    int clamped = Mathf.Clamp(owned, 0, os.targetCount);
                    if (os.currentCount != clamped)
                    {
                        os.currentCount = clamped;
                        os.completed = os.currentCount >= os.targetCount;
                        dirty = true;
                    }
                }

                if (dirty) CheckAutoComplete(def, entry);
            }

            if (dirty) QuestsChanged?.Invoke();
        }

        static int CountOwnedForTarget(string targetId)
        {
            if (string.IsNullOrEmpty(targetId)) return 0;
            if (int.TryParse(targetId, out int itemId))
            {
                if (itemId == 401)
                    return Mathf.Max(Inventory.CountOf(401), UnifiedSaveManager.Current.growth.spiritLightCount);
                return Inventory.CountOf(itemId);
            }
            // 标签型收集（如 TAG_SKYBOOK_PAGE）
            return Inventory.CountByTag(targetId);
        }

        static void SyncAlreadySatisfiedWorldStates(QuestDef def, QuestSaveEntry entry)
        {
            if (def == null || def.objectives == null) return;
            for (int i = 0; i < def.objectives.Length; i++)
            {
                var obj = def.objectives[i];
                if (obj == null) continue;
                var os = EnsureObjectiveSave(entry, obj);
                if (obj.type == "InteractMechanism"
                    && (UnifiedSaveManager.IsMechanismTriggered(obj.targetId) || UnifiedSaveManager.IsWaypointUnlocked(obj.targetId)))
                {
                    os.currentCount = os.targetCount;
                    os.completed = true;
                }
                else if (obj.type == "InspectLore" && UnifiedSaveManager.IsLoreRead(obj.targetId))
                {
                    os.currentCount = os.targetCount;
                    os.completed = true;
                }
                else if (obj.type == "CollectItem")
                {
                    int owned = CountOwnedForTarget(obj.targetId);
                    os.currentCount = Mathf.Clamp(owned, 0, os.targetCount);
                    os.completed = os.currentCount >= os.targetCount;
                }
            }
        }

        void AdvanceObjectives(string objectiveType, string targetId, int delta)
        {
            if (delta <= 0) return;
            var entries = UnifiedSaveManager.Current.quests.entries;
            bool anyChanged = false;

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || entry.state != QuestProgressState.InProgress) continue;
                var def = QuestCatalog.Get(entry.questId);
                if (def == null || def.objectives == null) continue;

                bool questChanged = false;
                for (int j = 0; j < def.objectives.Length; j++)
                {
                    var obj = def.objectives[j];
                    if (obj == null || obj.type != objectiveType || obj.targetId != targetId) continue;

                    var os = EnsureObjectiveSave(entry, obj);
                    if (os.completed) continue;

                    os.currentCount = Mathf.Min(os.targetCount, os.currentCount + delta);
                    if (os.currentCount >= os.targetCount) os.completed = true;
                    questChanged = true;
                    anyChanged = true;
                }

                if (questChanged)
                    CheckAutoComplete(def, entry);
            }

            if (anyChanged) QuestsChanged?.Invoke();
        }

        void SetObjectiveCount(string objectiveType, string targetId, int absoluteCount)
        {
            var entries = UnifiedSaveManager.Current.quests.entries;
            bool anyChanged = false;

            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null || entry.state != QuestProgressState.InProgress) continue;
                var def = QuestCatalog.Get(entry.questId);
                if (def == null || def.objectives == null) continue;

                bool questChanged = false;
                for (int j = 0; j < def.objectives.Length; j++)
                {
                    var obj = def.objectives[j];
                    if (obj == null || obj.type != objectiveType || obj.targetId != targetId) continue;

                    var os = EnsureObjectiveSave(entry, obj);
                    int nextVal = Mathf.Clamp(absoluteCount, os.currentCount, os.targetCount);
                    if (nextVal != os.currentCount)
                    {
                        os.currentCount = nextVal;
                        if (os.currentCount >= os.targetCount) os.completed = true;
                        questChanged = true;
                        anyChanged = true;
                    }
                }

                if (questChanged) CheckAutoComplete(def, entry);
            }

            if (anyChanged) QuestsChanged?.Invoke();
        }

        static void CheckAutoComplete(QuestDef def, QuestSaveEntry entry)
        {
            if (def == null || entry == null || entry.state != QuestProgressState.InProgress) return;
            if (!AreRequiredObjectivesComplete(def.id)) return;

            // 无指定交付 NPC 的任务自动结算完成；有 turnInNpcId 的任务提示前往交付
            if (string.IsNullOrEmpty(def.turnInNpcId))
            {
                CompleteQuest(def.id);
            }
            else
            {
                Toast.Show($"目标已成 · 回返交付「{def.title}」", 2.2f);
            }
        }

        static void EnsureValidTrackedQuest()
        {
            string cur = TrackedQuestId;
            if (!string.IsNullOrEmpty(cur) && GetState(cur) == QuestProgressState.InProgress)
                return;

            var entries = UnifiedSaveManager.Current.quests.entries;
            string fallback = "";
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e == null || e.state != QuestProgressState.InProgress) continue;
                var def = QuestCatalog.Get(e.questId);
                if (def != null && def.IsMain)
                {
                    UnifiedSaveManager.SetTrackedQuest(e.questId);
                    return;
                }
                if (string.IsNullOrEmpty(fallback)) fallback = e.questId;
            }
            UnifiedSaveManager.SetTrackedQuest(fallback);
        }

        static QuestObjectiveSaveEntry FindObjectiveSave(QuestSaveEntry entry, string objectiveId)
        {
            if (entry == null || entry.objectives == null) return null;
            for (int i = 0; i < entry.objectives.Count; i++)
            {
                if (entry.objectives[i] != null && entry.objectives[i].objectiveId == objectiveId)
                    return entry.objectives[i];
            }
            return null;
        }

        static QuestObjectiveSaveEntry EnsureObjectiveSave(QuestSaveEntry entry, QuestObjectiveDef def)
        {
            var found = FindObjectiveSave(entry, def.id);
            if (found != null) return found;
            found = new QuestObjectiveSaveEntry
            {
                objectiveId = def.id,
                currentCount = 0,
                targetCount = Mathf.Max(1, def.count),
                completed = false
            };
            entry.objectives.Add(found);
            return found;
        }
    }
}
