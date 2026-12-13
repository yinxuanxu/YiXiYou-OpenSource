using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.AI
{
    [Serializable]
    public class LegacyReplacementEntry
    {
        public string legacyName;
        public string newMonsterId;
        public string newDisplayName;
        public string note;
    }

    [Serializable]
    public class MonsterDropDef
    {
        public int itemId;
        public float chance;
        public int minCount;
        public int maxCount;
    }

    [Serializable]
    public class MonsterDef
    {
        public string id;
        public string name;
        public string title;
        public string tierRole;         // Mob / MiniBoss / FinalBoss
        public string[] zones;
        public string sourceBook;
        public string sourceQuote;
        public bool quoteVerified;
        public string visualDirection;
        public float heightM;
        public string combatRole;
        public string[] moves;
        public string weakness;
        public MonsterDropDef[] drops;
        public int essenceReward;
        public StringKV[] ext;

        public string GetExt(string key, string fallback = "") => ext.GetValue(key, fallback);
        public bool IsBoss => string.Equals(tierRole, "FinalBoss", StringComparison.OrdinalIgnoreCase);
        public bool IsMiniBoss => string.Equals(tierRole, "MiniBoss", StringComparison.OrdinalIgnoreCase);
    }

    [Serializable]
    public class BestiaryDatabaseFile
    {
        public int schemaVersion;
        public string contentRevision;
        public string extensibleNotes;
        public LegacyReplacementEntry[] legacyReplacementMap;
        public MonsterDef[] monsters;
    }

    /// <summary>
    /// 九重天妖魔/神将图鉴数据加载器（读取 Resources/Data/NineHeaven/bestiary_nine_heaven.json）。
    /// </summary>
    public static class BestiaryCatalog
    {
        const string ResourcePath = "Data/NineHeaven/bestiary_nine_heaven";

        static bool loaded;
        static BestiaryDatabaseFile database;
        static readonly List<MonsterDef> all = new List<MonsterDef>();
        static readonly Dictionary<string, MonsterDef> byId = new Dictionary<string, MonsterDef>();

        public static IReadOnlyList<MonsterDef> All
        {
            get { EnsureLoaded(); return all; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            database = null;
            all.Clear();
            byId.Clear();
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            all.Clear();
            byId.Clear();

            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null || string.IsNullOrEmpty(asset.text))
            {
                Debug.LogWarning($"[Bestiary] 未找到 Resources/{ResourcePath}.json");
                return;
            }

            try
            {
                database = JsonUtility.FromJson<BestiaryDatabaseFile>(asset.text);
                if (database != null && database.monsters != null)
                {
                    for (int i = 0; i < database.monsters.Length; i++)
                    {
                        var m = database.monsters[i];
                        if (m == null || string.IsNullOrEmpty(m.id)) continue;
                        byId[m.id] = m;
                        all.Add(m);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Bestiary] 解析 {ResourcePath}.json 失败：{ex.Message}");
            }

            EnsureAct1UnderworldBossRegistered();
        }

        static void EnsureAct1UnderworldBossRegistered()
        {
            const string PrimaryId = "MON_UW_GATE_WARDEN";
            const string AliasId = "MON_UNDERWORLD_BOSS";
            if (!byId.TryGetValue(PrimaryId, out var def))
            {
                def = new MonsterDef
                {
                    id = PrimaryId,
                    name = "幽冥镇关使",
                    title = "鬼门锁魂判官",
                    tierRole = "FinalBoss",
                    zones = new[] { "第一幕 · 幽冥鬼门关" },
                    sourceBook = "《幽冥十王记 · 鬼门录》",
                    sourceQuote = "铁戟横关锁残魂，青灯寒链镇幽门；非有破妄齐天胆，莫踏奈河第一阶。",
                    quoteVerified = true,
                    visualDirection = "铁翼乌冠青铜鳞甲判官，右手持丈二青焰锁魂戟，左腕缠满幽冥铁索，脚下玄墨阴云翻涌，镇守通往九重天阶的幽冥鬼门关。",
                    heightM = 3.2f,
                    combatRole = "第一幕守关大将 · 戟链双绝与幽冥魂爆两阶段 Boss",
                    moves = new[] { "锁魂戟三连横斩", "铁链裂地重拖", "幽冥魂爆震环", "二阶段 · 鬼门锁魂狱" },
                    weakness = "二连戟招末拍硬直较大，善用切手【识破 · 破棍式】或【铜头铁臂】弹反可速崩其架势触发处决",
                    essenceReward = 280,
                    ext = new[]
                    {
                        new StringKV { key = "achievementId", value = "ACH_UW_GATE_WARDEN" },
                        new StringKV { key = "achievementTitle", value = "破鬼门 · 镇魂归途" }
                    }
                };
                byId[PrimaryId] = def;
                all.Add(def);
            }
            byId[AliasId] = def;
        }

        public static MonsterDef Get(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return null;
            EnsureLoaded();
            if (byId.TryGetValue(monsterId, out var m)) return m;
            if (string.Equals(monsterId, "MON_UNDERWORLD_BOSS", StringComparison.OrdinalIgnoreCase)
                && byId.TryGetValue("MON_UW_GATE_WARDEN", out var uw))
                return uw;
            return null;
        }
    }
}
