using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.Balance
{
    [Serializable]
    public class FlightBalanceDef
    {
        public float baseMaxCloudPower = 100f;
        public float powerPerSpiritLight = 15f;
        public int maxSpiritLightCap = 20;
        public float cruiseDrainPerSec = 5.5f;
        public float boostDrainPerSec = 22f;
        public float windOverCeilingDrainPerSec = 34f;
        public float groundRegenPerSec = 38f;
        public float slamBaseDamage = 36f;
        public float slamDamagePerSpiritLight = 3f;
        public float slamRadius = 6.2f;
    }

    [Serializable]
    public class TierProgressionDef
    {
        public int activeOrder;
        public string zoneId;
        public int recommendedLevel;
        public float playerTargetHp;
        public float playerTargetAtk;
        public float mobHpMultiplier = 1f;
        public float mobAtkMultiplier = 1f;
    }

    [Serializable]
    public class MonsterStatDef
    {
        public string monsterId;
        public float maxHealth;
        public float attackDamage;
        public float moveSpeed;
        public float detectRange;
        public float loseRange;
        public float staggerVulnMultiplier;
        public bool isOptional;
    }

    [Serializable]
    public class OptionalBossAchievementDef
    {
        public string achievementId;
        public string title;
        public string monsterId;
        public string zoneId;
        public int bonusEssence;
        public int bonusSpiritLight;
        public string rewardDesc;
    }

    [Serializable]
    public class AlchemyRecipeDef
    {
        public string recipeId;
        public int outputItemId;
        public int outputCount = 1;
        public int herbItemId;
        public int herbCount;
        public int catalystItemId;
        public int catalystCount;
        public int essenceCost;
        public int healAmount;
    }

    [Serializable]
    public class NineHeavenBalanceFile
    {
        public int schemaVersion;
        public string contentRevision;
        public string extensibleNotes;
        public FlightBalanceDef flightBalance;
        public TierProgressionDef[] tierProgression;
        public MonsterStatDef[] monsterStats;
        public OptionalBossAchievementDef[] optionalBossAchievements;
        public AlchemyRecipeDef[] alchemyRecipes;
    }

    /// <summary>
    /// 九重天统一数值中心加载器（读取 Resources/Data/NineHeaven/balance_nine_heaven.json，100% 兼容 JsonUtility）：
    /// 供 MythEnemyBase、CloudSomersaultController、AchievementTracker 与 Alchemy 共同消费，告别代码硬编码魔数。
    /// </summary>
    public static class NineHeavenBalanceCatalog
    {
        const string ResourcePath = "Data/NineHeaven/balance_nine_heaven";

        static bool loaded;
        static NineHeavenBalanceFile database;
        static FlightBalanceDef fallbackFlight = new FlightBalanceDef();

        static readonly Dictionary<string, MonsterStatDef> statsByMonster = new Dictionary<string, MonsterStatDef>();
        static readonly Dictionary<string, TierProgressionDef> tiersByZone = new Dictionary<string, TierProgressionDef>();
        static readonly Dictionary<string, OptionalBossAchievementDef> achById = new Dictionary<string, OptionalBossAchievementDef>();
        static readonly Dictionary<string, OptionalBossAchievementDef> achByMonster = new Dictionary<string, OptionalBossAchievementDef>();
        static readonly List<TierProgressionDef> tierList = new List<TierProgressionDef>();
        static readonly List<MonsterStatDef> statList = new List<MonsterStatDef>();
        static readonly List<OptionalBossAchievementDef> achList = new List<OptionalBossAchievementDef>();
        static readonly List<AlchemyRecipeDef> recipeList = new List<AlchemyRecipeDef>();

        public static bool IsLoaded { get { EnsureLoaded(); return database != null; } }
        public static FlightBalanceDef Flight { get { EnsureLoaded(); return database != null && database.flightBalance != null ? database.flightBalance : fallbackFlight; } }
        public static IReadOnlyList<TierProgressionDef> TierProgression { get { EnsureLoaded(); return tierList; } }
        public static IReadOnlyList<MonsterStatDef> MonsterStats { get { EnsureLoaded(); return statList; } }
        public static IReadOnlyList<OptionalBossAchievementDef> OptionalBossAchievements { get { EnsureLoaded(); return achList; } }
        public static IReadOnlyList<AlchemyRecipeDef> AlchemyRecipes { get { EnsureLoaded(); return recipeList; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            database = null;
            statsByMonster.Clear();
            tiersByZone.Clear();
            achById.Clear();
            achByMonster.Clear();
            tierList.Clear();
            statList.Clear();
            achList.Clear();
            recipeList.Clear();
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;

            statsByMonster.Clear();
            tiersByZone.Clear();
            achById.Clear();
            achByMonster.Clear();
            tierList.Clear();
            statList.Clear();
            achList.Clear();
            recipeList.Clear();

            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null || string.IsNullOrEmpty(asset.text))
            {
                Debug.LogWarning($"[Balance] 未找到 Resources/{ResourcePath}.json，将使用脚本兜底默认值");
                return;
            }

            try
            {
                database = JsonUtility.FromJson<NineHeavenBalanceFile>(asset.text);
                if (database == null) return;

                if (database.tierProgression != null)
                {
                    for (int i = 0; i < database.tierProgression.Length; i++)
                    {
                        var t = database.tierProgression[i];
                        if (t == null) continue;
                        tierList.Add(t);
                        if (!string.IsNullOrEmpty(t.zoneId)) tiersByZone[t.zoneId] = t;
                    }
                }

                if (database.monsterStats != null)
                {
                    for (int i = 0; i < database.monsterStats.Length; i++)
                    {
                        var m = database.monsterStats[i];
                        if (m == null || string.IsNullOrEmpty(m.monsterId)) continue;
                        statList.Add(m);
                        statsByMonster[m.monsterId] = m;
                    }
                }

                if (database.optionalBossAchievements != null)
                {
                    for (int i = 0; i < database.optionalBossAchievements.Length; i++)
                    {
                        var a = database.optionalBossAchievements[i];
                        if (a == null || string.IsNullOrEmpty(a.achievementId)) continue;
                        achList.Add(a);
                        achById[a.achievementId] = a;
                        if (!string.IsNullOrEmpty(a.monsterId))
                            achByMonster[a.monsterId] = a;
                    }
                }

                if (database.alchemyRecipes != null)
                {
                    for (int i = 0; i < database.alchemyRecipes.Length; i++)
                    {
                        var r = database.alchemyRecipes[i];
                        if (r != null && r.outputItemId > 0) recipeList.Add(r);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Balance] 解析 {ResourcePath}.json 失败：{ex.Message}");
            }
        }

        public static MonsterStatDef GetMonsterStat(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return null;
            EnsureLoaded();
            return statsByMonster.TryGetValue(monsterId, out var s) ? s : null;
        }

        public static TierProgressionDef GetTierProgression(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return null;
            EnsureLoaded();
            return tiersByZone.TryGetValue(zoneId, out var t) ? t : null;
        }

        public static OptionalBossAchievementDef GetAchievement(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId)) return null;
            EnsureLoaded();
            return achById.TryGetValue(achievementId, out var a) ? a : null;
        }

        public static OptionalBossAchievementDef GetAchievementByMonster(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return null;
            EnsureLoaded();
            return achByMonster.TryGetValue(monsterId, out var a) ? a : null;
        }

        public static AlchemyRecipeDef GetAlchemyRecipe(string recipeId)
        {
            if (string.IsNullOrEmpty(recipeId)) return null;
            EnsureLoaded();
            for (int i = 0; i < recipeList.Count; i++)
                if (recipeList[i].recipeId == recipeId) return recipeList[i];
            return null;
        }
    }
}
