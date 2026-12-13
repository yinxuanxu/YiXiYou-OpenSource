using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.Save
{
    /// <summary>
    /// 统一存档任务状态枚举（供模块 4 任务系统与存档双向同步）。
    /// </summary>
    public enum QuestProgressState
    {
        NotStarted = 0,
        InProgress = 1,
        Completed = 2,
        Failed = 3
    }

    [Serializable]
    public class PlayerLocationData
    {
        // 三界多层预留："Underworld" / "NineHeaven" / "CelestialCourt" / "Lihen" / "Huaguoshan"
        public string realmId = "Underworld";
        // 九重天 0..8（或对应大区子层索引）
        public int tierIndex = 0;
        // 最后激活的星官云台 / 九道天门 / 冥灯台 ID
        public string lastWaypointId = "";
        // 兼容现有 CheckpointManager 索引
        public int checkpointIndex = 0;
        // 预留天庭两时期："Recruitment"（招安期） / "Rebellion"（反天期）
        public string worldEra = "Recruitment";

        public float posX;
        public float posY;
        public float posZ;
        public float rotY;

        public bool hasCheckpointPos;
        public float checkpointX;
        public float checkpointY;
        public float checkpointZ;
    }

    [Serializable]
    public class AbilityUnlockData
    {
        public bool staffCombo = true;          // 金箍棒基础连段（开局自带）
        public bool cloudSomersault = false;    // 筋斗云（九重天终点恢复）
        public bool immobilize = false;         // 定身法（蟠桃园）
        public bool seventyTwoTransform = false;// 七十二变（击败小 Boss 获得）
        public bool fieryEyes = false;          // 火眼金睛（离恨天八卦炉）
        public bool celestialSteed = false;     // 天马坐骑（御马监）

        public List<string> unlockedTransformForms = new List<string>();
        public List<string> customAbilityIds = new List<string>();

        public void EnsureIntegrity()
        {
            if (unlockedTransformForms == null) unlockedTransformForms = new List<string>();
            if (customAbilityIds == null) customAbilityIds = new List<string>();
        }
    }

    [Serializable]
    public class PlayerGrowthData
    {
        public int level = 1;
        public int essence = 0;
        public int kills = 0;
        public int spiritLightCount = 0;        // 灵光（提高云力上限）
        public int goldenPillCount = 0;         // 金丹（升级葫芦）

        public int[] equippedSkills = new int[4];
        public int[] skillLevels = new int[6];
        public int[] skillFajue = new int[6];
        public AbilityUnlockData abilities = new AbilityUnlockData();

        public void EnsureIntegrity()
        {
            if (level < 1) level = 1;
            if (essence < 0) essence = 0;
            if (kills < 0) kills = 0;
            if (equippedSkills == null || equippedSkills.Length != SkillLoadout.SlotCount)
            {
                var arr = new int[SkillLoadout.SlotCount];
                if (equippedSkills != null)
                {
                    int len = Mathf.Min(arr.Length, equippedSkills.Length);
                    Array.Copy(equippedSkills, arr, len);
                }
                equippedSkills = arr;
            }
            int expectedSkillCount = Mathf.Max(6, SkillBook.All.Length);
            if (skillLevels == null || skillLevels.Length < expectedSkillCount)
            {
                var arr = new int[expectedSkillCount];
                if (skillLevels != null)
                {
                    int len = Mathf.Min(arr.Length, skillLevels.Length);
                    Array.Copy(skillLevels, arr, len);
                }
                skillLevels = arr;
            }
            if (abilities == null) abilities = new AbilityUnlockData();
            abilities.EnsureIntegrity();
        }
    }

    [Serializable]
    public class InventorySaveData
    {
        public bool hasInventorySnapshot = false;
        public List<InvSlot> slots = new List<InvSlot>();
        public int weaponId;
        public int armorId;
        public int charmId;
        public int helmId;
        public int bracerId;
        public int bootsId;
        public List<int> alchemyPickups = new List<int>();

        public void EnsureIntegrity()
        {
            if (slots == null) slots = new List<InvSlot>();
            if (alchemyPickups == null) alchemyPickups = new List<int>();
        }
    }

    [Serializable]
    public class QuestObjectiveSaveEntry
    {
        public string objectiveId = "";
        public int currentCount = 0;
        public int targetCount = 1;
        public bool completed = false;
    }

    [Serializable]
    public class QuestSaveEntry
    {
        public string questId = "";
        public QuestProgressState state = QuestProgressState.NotStarted;
        public int currentStageIndex = 0;
        public List<QuestObjectiveSaveEntry> objectives = new List<QuestObjectiveSaveEntry>();
        public long acceptedUnix = 0;
        public long completedUnix = 0;

        public void EnsureIntegrity()
        {
            if (objectives == null) objectives = new List<QuestObjectiveSaveEntry>();
        }
    }

    [Serializable]
    public class QuestSaveData
    {
        public string trackedQuestId = "";
        public List<QuestSaveEntry> entries = new List<QuestSaveEntry>();

        public void EnsureIntegrity()
        {
            if (entries == null) entries = new List<QuestSaveEntry>();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null) entries[i].EnsureIntegrity();
            }
        }
    }

    [Serializable]
    public class StringFlagEntry
    {
        public string key = "";
        public string value = "";
    }

    [Serializable]
    public class WorldExplorationData
    {
        public List<string> unlockedWaypoints = new List<string>();     // 已点亮天门 / 星官云台 / 冥灯台
        public List<string> collectedItems = new List<string>();        // 已拾取天书残页 / 生死簿残页 / 灵光 / 草药
        public List<string> openedChests = new List<string>();          // 已开启宝匣
        public List<string> readLores = new List<string>();             // 已读碑文 / 残卷 / 壁画
        public List<string> revealedFogZones = new List<string>();      // 已揭示地图迷雾区域
        public List<string> triggeredMechanisms = new List<string>();   // 已启动/击破的机关与可交互道具
        public List<string> interactedNpcs = new List<string>();        // 已对话 NPC ID
        public List<StringFlagEntry> worldFlags = new List<StringFlagEntry>();

        public void EnsureIntegrity()
        {
            if (unlockedWaypoints == null) unlockedWaypoints = new List<string>();
            if (collectedItems == null) collectedItems = new List<string>();
            if (openedChests == null) openedChests = new List<string>();
            if (readLores == null) readLores = new List<string>();
            if (revealedFogZones == null) revealedFogZones = new List<string>();
            if (triggeredMechanisms == null) triggeredMechanisms = new List<string>();
            if (interactedNpcs == null) interactedNpcs = new List<string>();
            if (worldFlags == null) worldFlags = new List<StringFlagEntry>();
        }
    }

    [Serializable]
    public class NpcMindRecord
    {
        public string npcId = "";
        public int trust = 0;       // 信任/好感：-100..100
        public int awe = 0;         // 敬畏/威名：0..100
        public string mood = "Calm";// Calm / Curious / Friendly / Wary / Afraid / Impressed
        public int talkCount = 0;
        public List<string> rememberedEvents = new List<string>();

        public void EnsureIntegrity()
        {
            if (string.IsNullOrEmpty(mood)) mood = "Calm";
            if (rememberedEvents == null) rememberedEvents = new List<string>();
            trust = Mathf.Clamp(trust, -100, 100);
            awe = Mathf.Clamp(awe, 0, 100);
        }
    }

    [Serializable]
    public class NpcMindSaveData
    {
        public List<NpcMindRecord> records = new List<NpcMindRecord>();

        public void EnsureIntegrity()
        {
            if (records == null) records = new List<NpcMindRecord>();
            for (int i = 0; i < records.Count; i++)
                if (records[i] != null) records[i].EnsureIntegrity();
        }
    }

    [Serializable]
    public class LegacyUnderworldData
    {
        public int underworldFlags;
        public int underworldStage;
        public int underworldLanterns;
        public bool underworldReward;
        public int guideFlags = 1;
        public int brokenIceMask;
    }

    /// <summary>
    /// 《忆西游》统一存档根数据结构（JSON 持久化，支持版本号迁移与三界多层扩展）。
    /// 所有集合字段均采用 Unity JsonUtility 原生兼容的 List/数组结构，无第三方依赖。
    /// </summary>
    [Serializable]
    public class UnifiedSaveData
    {
        public const int CurrentSchemaVersion = 4;

        public int schemaVersion = CurrentSchemaVersion;
        public string gameTitle = "忆西游";
        public int slotIndex = 0;
        public bool used = false;
        public string savedAt = "";
        public long savedUnixTime = 0;
        public float playTime = 0f;
        public float bestTime = -1f;

        public PlayerLocationData location = new PlayerLocationData();
        public PlayerGrowthData growth = new PlayerGrowthData();
        public InventorySaveData inventory = new InventorySaveData();
        public QuestSaveData quests = new QuestSaveData();
        public WorldExplorationData world = new WorldExplorationData();
        public NpcMindSaveData npcMinds = new NpcMindSaveData();
        public LegacyUnderworldData legacy = new LegacyUnderworldData();

        public static UnifiedSaveData CreateDefault(int slot = 0)
        {
            var data = new UnifiedSaveData
            {
                schemaVersion = CurrentSchemaVersion,
                slotIndex = slot,
                used = false
            };
            data.EnsureIntegrity();
            return data;
        }

        public void EnsureIntegrity()
        {
            if (string.IsNullOrEmpty(gameTitle)) gameTitle = "忆西游";
            if (location == null) location = new PlayerLocationData();
            if (string.IsNullOrEmpty(location.realmId)) location.realmId = "Underworld";
            if (string.IsNullOrEmpty(location.worldEra)) location.worldEra = "Recruitment";
            if (growth == null) growth = new PlayerGrowthData();
            growth.EnsureIntegrity();
            if (inventory == null) inventory = new InventorySaveData();
            inventory.EnsureIntegrity();
            if (quests == null) quests = new QuestSaveData();
            quests.EnsureIntegrity();
            if (world == null) world = new WorldExplorationData();
            world.EnsureIntegrity();
            if (npcMinds == null) npcMinds = new NpcMindSaveData();
            npcMinds.EnsureIntegrity();
            if (legacy == null) legacy = new LegacyUnderworldData();
        }

        /// <summary>
        /// 版本迁移：把旧版 schemaVersion（v1/v2/v3）无损升级到当前版本。
        /// </summary>
        public bool MigrateIfNeeded()
        {
            EnsureIntegrity();
            if (schemaVersion >= CurrentSchemaVersion) return false;

            if (schemaVersion < 4)
            {
                // 从旧地府/九重天状态补齐三界区域与重数
                if (legacy.underworldStage > 0)
                {
                    location.realmId = "Underworld";
                    location.tierIndex = 0;
                }
                else
                {
                    location.realmId = "NineHeaven";
                    location.tierIndex = Mathf.Clamp(location.checkpointIndex, 0, LevelLayout.TierCount - 1);
                }

                // 兼容已解锁筋斗云/火眼金睛技能的玩家，同步写入能力位
                if (SkillProgress.IsUnlocked(SkillId.CloudSomersault))
                    growth.abilities.cloudSomersault = true;
            }

            schemaVersion = CurrentSchemaVersion;
            return true;
        }

        /// <summary>
        /// 从旧版 PlayerPrefs SaveData (v1~v3) 转换为统一存档数据。
        /// </summary>
        public static UnifiedSaveData FromLegacySaveData(SaveData old, int slot)
        {
            var u = CreateDefault(slot);
            if (old == null) return u;

            u.schemaVersion = Mathf.Max(1, old.version);
            u.used = old.used || old.level > 1 || old.essence > 0 || !string.IsNullOrEmpty(old.savedAt);
            u.savedAt = old.savedAt ?? "";
            u.savedUnixTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            u.playTime = old.playTime;
            u.bestTime = old.bestTime;

            u.growth.level = Mathf.Max(1, old.level);
            u.growth.essence = Mathf.Max(0, old.essence);
            u.growth.kills = Mathf.Max(0, old.kills);
            if (old.equipped != null)
            {
                int len = Mathf.Min(u.growth.equippedSkills.Length, old.equipped.Length);
                Array.Copy(old.equipped, u.growth.equippedSkills, len);
            }
            if (old.skillLevels != null)
            {
                int len = Mathf.Min(u.growth.skillLevels.Length, old.skillLevels.Length);
                Array.Copy(old.skillLevels, u.growth.skillLevels, len);
            }

            u.location.checkpointIndex = old.checkpoint;
            u.location.posX = old.x;
            u.location.posY = old.y;
            u.location.posZ = old.z;
            u.location.realmId = old.underworldStage > 0 ? "Underworld" : "NineHeaven";
            u.location.tierIndex = old.underworldStage > 0 ? 0 : Mathf.Clamp(old.checkpoint, 0, LevelLayout.TierCount - 1);

            u.legacy.underworldFlags = old.underworldFlags;
            u.legacy.underworldStage = old.underworldStage;
            u.legacy.underworldLanterns = old.underworldLanterns;
            u.legacy.underworldReward = old.underworldReward;
            u.legacy.guideFlags = old.guideFlags | 1;
            u.legacy.brokenIceMask = old.brokenIceMask;

            u.MigrateIfNeeded();
            return u;
        }

        /// <summary>
        /// 导出为旧版 SaveData 视图，保证 UnderworldPreview / SaveProbe / MainMenu 等完全兼容。
        /// </summary>
        public SaveData ToLegacySaveData()
        {
            EnsureIntegrity();
            var d = new SaveData
            {
                version = schemaVersion,
                level = growth.level,
                essence = growth.essence,
                checkpoint = location.checkpointIndex,
                kills = growth.kills,
                bestTime = bestTime,
                playTime = playTime,
                equipped = new int[SkillLoadout.SlotCount],
                skillLevels = new int[growth.skillLevels.Length],
                x = location.posX,
                y = location.posY,
                z = location.posZ,
                savedAt = savedAt,
                used = used,
                underworldFlags = legacy.underworldFlags,
                underworldStage = legacy.underworldStage,
                underworldLanterns = legacy.underworldLanterns,
                underworldReward = legacy.underworldReward,
                guideFlags = legacy.guideFlags,
                brokenIceMask = legacy.brokenIceMask
            };
            Array.Copy(growth.equippedSkills, d.equipped, Mathf.Min(d.equipped.Length, growth.equippedSkills.Length));
            Array.Copy(growth.skillLevels, d.skillLevels, Mathf.Min(d.skillLevels.Length, growth.skillLevels.Length));
            return d;
        }
    }
}
