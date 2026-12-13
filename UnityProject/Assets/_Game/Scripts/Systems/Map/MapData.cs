using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.Map
{
    [Serializable]
    public class RealmMapDef
    {
        public string realmId;
        public string displayName;
        public string subtitle;
        public int layerOrder;
        public string mapStyle;
        public string status;
        public string defaultSceneName;
        public string description;
        public StringKV[] ext;

        public bool IsReserved => string.Equals(status, "ReservedFuture", StringComparison.OrdinalIgnoreCase);
        public string GetExt(string key, string fallback = "") => ext.GetValue(key, fallback);
    }

    [Serializable]
    public class NineHeavenTierDef
    {
        public string zoneId;
        public string realmId;
        public int v3Order;
        public int activeOrder;
        public string legacySceneTier;
        public string segment;
        public string displayName;
        public string shortName;
        public string legacyName;
        public string subtitle;
        public string detailLevel;
        public float v3ElevationStartM;
        public float v3ElevationEndM;
        public float v3TransitionLiftM;
        public string transitionMethod;
        public string legacyElevationRangeM;
        public string weatherTag;
        public string flightRule;
        public bool fogDefaultRevealed;
        public string primaryWaypointId;
        public string watchtowerId;
        public string mainQuestId;
        public string bossId;
        public string[] anchorHints;
        public StringKV[] ext;

        public string GetExt(string key, string fallback = "") => ext.GetValue(key, fallback);

        public int ParseLegacyTierZeroBased()
        {
            if (!string.IsNullOrEmpty(legacySceneTier) && legacySceneTier.StartsWith("Tier", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(legacySceneTier.Substring(4), out int num))
                    return Mathf.Clamp(num - 1, 0, LevelLayout.TierCount - 1);
            }
            return Mathf.Clamp(activeOrder - 1, 0, LevelLayout.TierCount - 1);
        }
    }

    [Serializable]
    public class MapTiersDatabaseFile
    {
        public int schemaVersion;
        public string contentRevision;
        public string extensibleNotes;
        public RealmMapDef[] realms;
        public NineHeavenTierDef[] tiers;
    }

    /// <summary>
    /// 三界层级与九重天配置加载器（读取 Resources/Data/NineHeaven/map_tiers_nine_heaven.json）。
    /// 支持按 activeOrder 动态排序，与物理旧重序解耦。
    /// </summary>
    public static class MapDataCatalog
    {
        const string ResourcePath = "Data/NineHeaven/map_tiers_nine_heaven";

        static bool loaded;
        static MapTiersDatabaseFile database;
        static readonly List<RealmMapDef> realms = new List<RealmMapDef>();
        static readonly List<NineHeavenTierDef> orderedTiers = new List<NineHeavenTierDef>();
        static readonly Dictionary<string, NineHeavenTierDef> tierByZone = new Dictionary<string, NineHeavenTierDef>();

        public static IReadOnlyList<RealmMapDef> Realms
        {
            get { EnsureLoaded(); return realms; }
        }

        public static IReadOnlyList<NineHeavenTierDef> OrderedTiers
        {
            get { EnsureLoaded(); return orderedTiers; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            database = null;
            realms.Clear();
            orderedTiers.Clear();
            tierByZone.Clear();
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            realms.Clear();
            orderedTiers.Clear();
            tierByZone.Clear();

            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null || string.IsNullOrEmpty(asset.text))
            {
                Debug.LogWarning($"[MapData] 未找到 Resources/{ResourcePath}.json");
                return;
            }

            try
            {
                database = JsonUtility.FromJson<MapTiersDatabaseFile>(asset.text);
                if (database == null) return;

                if (database.realms != null)
                {
                    realms.AddRange(database.realms);
                    realms.Sort((a, b) => b.layerOrder.CompareTo(a.layerOrder)); // 自上而下：天庭 → 九重天 → 地府
                }

                if (database.tiers != null)
                {
                    for (int i = 0; i < database.tiers.Length; i++)
                    {
                        var t = database.tiers[i];
                        if (t == null || string.IsNullOrEmpty(t.zoneId)) continue;
                        tierByZone[t.zoneId] = t;
                        orderedTiers.Add(t);
                    }
                    orderedTiers.Sort((a, b) => a.activeOrder.CompareTo(b.activeOrder));
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MapData] 解析 {ResourcePath}.json 失败：{ex.Message}");
            }
        }

        public static NineHeavenTierDef GetTier(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return null;
            EnsureLoaded();
            return tierByZone.TryGetValue(zoneId, out var t) ? t : null;
        }

        public static NineHeavenTierDef GetTierByActiveOrder(int activeOrderOneBased)
        {
            EnsureLoaded();
            for (int i = 0; i < orderedTiers.Count; i++)
            {
                if (orderedTiers[i].activeOrder == activeOrderOneBased)
                    return orderedTiers[i];
            }
            return orderedTiers.Count > 0
                ? orderedTiers[Mathf.Clamp(activeOrderOneBased - 1, 0, orderedTiers.Count - 1)]
                : null;
        }

        public static int GetActiveOrder(string zoneId)
        {
            var t = GetTier(zoneId);
            return t != null ? t.activeOrder : 99;
        }

        public static string GetZoneDisplayName(string zoneId)
        {
            var t = GetTier(zoneId);
            return t != null ? t.displayName : zoneId;
        }

        public static NineHeavenTierDef FindTierByLegacyIndex(int zeroBasedLegacyTier)
        {
            EnsureLoaded();
            string tag = "Tier" + (zeroBasedLegacyTier + 1);
            for (int i = 0; i < orderedTiers.Count; i++)
            {
                if (string.Equals(orderedTiers[i].legacySceneTier, tag, StringComparison.OrdinalIgnoreCase))
                    return orderedTiers[i];
            }
            return GetTierByActiveOrder(zeroBasedLegacyTier + 1);
        }
    }
}
