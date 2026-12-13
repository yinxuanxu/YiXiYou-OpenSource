using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.Interaction
{
    [Serializable]
    public class InteractableDef
    {
        public string id;
        public string zoneId;
        public string anchorId;
        public string componentType;
        public string subType;
        public string displayName;
        public string promptText;
        public string abilityGate;
        public bool oneTime;
        public string saveKey;
        public string mapIcon;
        public int rewardItemId;
        public int rewardCount;
        public int rewardEssence;
        public int hitCountRequired;
        public string loreTitle;
        public string loreSubtitle;
        public string loreSeal;
        public string loreBody;
        public string loreFooter;
        public StringKV[] ext;

        public string GetExt(string key, string fallback = "") => ext.GetValue(key, fallback);
        public bool GetExtBool(string key, bool fallback = false) => ext.GetBool(key, fallback);
    }

    [Serializable]
    public class InteractableDatabaseFile
    {
        public int schemaVersion;
        public string contentRevision;
        public string extensibleNotes;
        public string[] componentTypes;
        public InteractableDef[] interactables;
    }

    /// <summary>
    /// 九重天交互物策划数据目录（数据驱动读取 Resources/Data/NineHeaven/interactables_nine_heaven.json）。
    /// </summary>
    public static class InteractableDataCatalog
    {
        const string ResourcePath = "Data/NineHeaven/interactables_nine_heaven";

        static bool loaded;
        static InteractableDatabaseFile database;
        static readonly Dictionary<string, InteractableDef> byId = new Dictionary<string, InteractableDef>();
        static readonly List<InteractableDef> allList = new List<InteractableDef>();

        public static IReadOnlyList<InteractableDef> All
        {
            get
            {
                EnsureLoaded();
                return allList;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            database = null;
            byId.Clear();
            allList.Clear();
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            byId.Clear();
            allList.Clear();

            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null || string.IsNullOrEmpty(asset.text))
            {
                Debug.LogWarning($"[Interaction] 未找到交互数据表 Resources/{ResourcePath}.json");
                return;
            }

            try
            {
                database = JsonUtility.FromJson<InteractableDatabaseFile>(asset.text);
                if (database != null && database.interactables != null)
                {
                    for (int i = 0; i < database.interactables.Length; i++)
                    {
                        var item = database.interactables[i];
                        if (item == null || string.IsNullOrEmpty(item.id)) continue;
                        byId[item.id] = item;
                        allList.Add(item);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Interaction] 解析 {ResourcePath}.json 失败：{ex.Message}");
            }
        }

        public static InteractableDef Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            EnsureLoaded();
            return byId.TryGetValue(id, out var def) ? def : null;
        }

        public static void GetByZone(string zoneId, List<InteractableDef> results)
        {
            results.Clear();
            if (string.IsNullOrEmpty(zoneId)) return;
            EnsureLoaded();
            for (int i = 0; i < allList.Count; i++)
            {
                if (allList[i].zoneId == zoneId) results.Add(allList[i]);
            }
        }
    }
}
