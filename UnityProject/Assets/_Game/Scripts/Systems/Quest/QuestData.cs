using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.Quest
{
    [Serializable]
    public class QuestItemReward
    {
        public int itemId;
        public int count;
    }

    [Serializable]
    public class QuestRewardsDef
    {
        public int essence;
        public QuestItemReward[] items;
        public string[] unlockAbilities;
        public string[] unlockFlags;
    }

    [Serializable]
    public class QuestObjectiveDef
    {
        public string id;
        public string type;         // ReachArea / TalkNpc / CollectItem / InteractMechanism / DefeatEnemy / HitProp / CraftItem / InspectLore
        public string targetId;
        public string anchorId;
        public int count;
        public string description;
        public bool optional;
    }

    [Serializable]
    public class QuestDef
    {
        public string id;
        public string category;     // Main / Side / Collection / Revisit
        public string zoneId;
        public string detailLevel;
        public string title;
        public string summary;
        public string[] prereqQuestIds;
        public string[] prereqFlags;
        public string abilityGate;
        public string giverNpcId;
        public string turnInNpcId;
        public bool autoAcceptOnEnterZone;
        public QuestObjectiveDef[] objectives;
        public QuestRewardsDef rewards;
        public StringKV[] ext;

        public string GetExt(string key, string fallback = "") => ext.GetValue(key, fallback);
        public bool IsMain => string.Equals(category, "Main", StringComparison.OrdinalIgnoreCase);
    }

    [Serializable]
    public class QuestDatabaseFile
    {
        public int schemaVersion;
        public string contentRevision;
        public string extensibleNotes;
        public string[] objectiveTypes;
        public QuestDef[] quests;
    }

    /// <summary>
    /// 九重天任务策划数据加载器（读取 Resources/Data/NineHeaven/quests_nine_heaven.json）。
    /// </summary>
    public static class QuestCatalog
    {
        const string ResourcePath = "Data/NineHeaven/quests_nine_heaven";

        static bool loaded;
        static QuestDatabaseFile database;
        static readonly List<QuestDef> allQuests = new List<QuestDef>();
        static readonly Dictionary<string, QuestDef> byId = new Dictionary<string, QuestDef>();

        public static IReadOnlyList<QuestDef> All
        {
            get { EnsureLoaded(); return allQuests; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            database = null;
            allQuests.Clear();
            byId.Clear();
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            allQuests.Clear();
            byId.Clear();

            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null || string.IsNullOrEmpty(asset.text))
            {
                Debug.LogWarning($"[Quest] 未找到 Resources/{ResourcePath}.json");
                return;
            }

            try
            {
                database = JsonUtility.FromJson<QuestDatabaseFile>(asset.text);
                if (database != null && database.quests != null)
                {
                    for (int i = 0; i < database.quests.Length; i++)
                    {
                        var q = database.quests[i];
                        if (q == null || string.IsNullOrEmpty(q.id)) continue;
                        byId[q.id] = q;
                        allQuests.Add(q);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Quest] 解析 {ResourcePath}.json 失败：{ex.Message}");
            }
        }

        public static QuestDef Get(string questId)
        {
            if (string.IsNullOrEmpty(questId)) return null;
            EnsureLoaded();
            return byId.TryGetValue(questId, out var q) ? q : null;
        }
    }
}
