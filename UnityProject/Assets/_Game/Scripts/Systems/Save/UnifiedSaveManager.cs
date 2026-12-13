using System;
using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng.Systems.Save
{
    /// <summary>
    /// 《忆西游》统一存档管理中心：
    /// 统一接管区域/重数/传送点、背包与装备、成长与神通能力、任务进度、世界交互与探索迷雾，
    /// 并与原有 Progress / Inventory / CheckpointManager / SaveSystem 保持双向兼容。
    /// </summary>
    public static class UnifiedSaveManager
    {
        public const int SlotCount = 3;

        static int activeSlot;
        static bool activeSlotLoaded;
        static UnifiedSaveData current;

        /// <summary>保存前触发，供任务/地图/交互子系统同步最新内存态到 UnifiedSaveData。</summary>
        public static event Action<UnifiedSaveData> BeforeSave;

        /// <summary>读档或新游戏初始化完成后触发，供各子系统恢复状态。</summary>
        public static event Action<UnifiedSaveData> AfterLoad;

        /// <summary>世界状态/能力/探索项发生变化时触发（参数为变更键或类别）。</summary>
        public static event Action<string> WorldStateChanged;

        /// <summary>成功原子落盘后触发（供 3A 右上角朱砂「存」印微光提示监听）。</summary>
        public static event Action<int> SavedToDisk;

        public static UnifiedSaveData Current
        {
            get
            {
                if (current == null)
                    current = UnifiedSaveData.CreateDefault(GetActiveSlot());
                current.EnsureIntegrity();
                return current;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetRuntimeSession()
        {
            activeSlotLoaded = false;
            current = null;
        }

        public static int GetActiveSlot()
        {
            if (!activeSlotLoaded)
            {
                activeSlot = UnifiedSaveStorage.ReadActiveSlot(SlotCount);
                activeSlotLoaded = true;
            }
            return activeSlot;
        }

        public static void SetActiveSlot(int slot)
        {
            activeSlot = Mathf.Clamp(slot, 0, SlotCount - 1);
            activeSlotLoaded = true;
            UnifiedSaveStorage.WriteActiveSlot(activeSlot);
            if (current != null) current.slotIndex = activeSlot;
        }

        public static bool HasSlot(int slot)
        {
            if (slot < 0 || slot >= SlotCount) return false;
            return UnifiedSaveStorage.HasSlot(slot);
        }

        public static UnifiedSaveData ReadSlot(int slot)
        {
            if (slot < 0 || slot >= SlotCount) return null;
            return UnifiedSaveStorage.ReadSlot(slot, out _, out _);
        }

        /// <summary>
        /// 新游戏初始化：彻底清空当前内存中的统一存档数据（任务、探索、能力、背包），不污染其他槽位。
        /// </summary>
        public static void ResetCurrentForNewGame(int slot)
        {
            SetActiveSlot(slot);
            current = UnifiedSaveData.CreateDefault(slot);
            SaveSystem.SessionUnderworldFlags = 0;
            Inventory.ResetAll();
            AfterLoad?.Invoke(current);
            WorldStateChanged?.Invoke("new_game");
        }

        /// <summary>
        /// 从当前运行态全量捕获数据并安全写入指定槽位（含 .tmp 原子写 + .bak.json 自动备份）。
        /// </summary>
        public static UnifiedSaveData Save(int slot, Transform player = null)
        {
            slot = Mathf.Clamp(slot, 0, SlotCount - 1);
            Progress.EnsureLoaded();
            Inventory.EnsureLoaded();

            var data = Current;
            data.slotIndex = slot;
            data.schemaVersion = UnifiedSaveData.CurrentSchemaVersion;
            data.used = true;
            data.savedAt = DateTime.Now.ToString("MM-dd HH:mm");
            data.savedUnixTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            data.playTime = Progress.PlayTime;
            data.bestTime = Progress.BestTime;

            // 1. 成长与技能
            data.growth.level = Progress.Level;
            data.growth.essence = Progress.Essence;
            data.growth.kills = SkillProgress.Kills;
            data.growth.skillFajue = new int[Mathf.Max(6, SkillBook.All.Length)];
            data.growth.skillLevels = new int[Mathf.Max(6, SkillBook.All.Length)];
            for (int i = 0; i < SkillBook.All.Length; i++)
            {
                data.growth.skillLevels[i] = Progress.GetSkillLevel(SkillBook.All[i].id);
                data.growth.skillFajue[i] = Progress.GetSkillFajue(SkillBook.All[i].id);
            }

            var loadout = player != null
                ? player.GetComponent<SkillLoadout>()
                : UnityEngine.Object.FindObjectOfType<SkillLoadout>();
            if (loadout != null)
            {
                data.growth.equippedSkills = new int[SkillLoadout.SlotCount];
                for (int i = 0; i < SkillLoadout.SlotCount; i++)
                    data.growth.equippedSkills[i] = (int)loadout.slots[i];
            }

            if (SkillProgress.IsUnlocked(SkillId.CloudSomersault))
                data.growth.abilities.cloudSomersault = true;

            // 2. 背包与装备（纳入多槽统一存储）
            Inventory.ExportTo(data.inventory);

            // 3. 玩家坐标与所在区域/重数
            if (player == null)
            {
                var pGo = GameObject.Find("Player");
                if (pGo != null) player = pGo.transform;
            }
            if (player != null)
            {
                data.location.posX = player.position.x;
                data.location.posY = player.position.y;
                data.location.posZ = player.position.z;
                data.location.rotY = player.eulerAngles.y;
            }
            data.location.checkpointIndex = Progress.CheckpointIndex;

            // 4. 地府与旧系统状态
            data.legacy.underworldFlags = SaveSystem.SessionUnderworldFlags;
            var underworld = UnityEngine.Object.FindObjectOfType<UnderworldPreview>();
            if (underworld != null && underworld.mainCampaign)
            {
                var tmpLegacy = data.ToLegacySaveData();
                underworld.WriteProgress(tmpLegacy);
                data.legacy.underworldFlags = tmpLegacy.underworldFlags;
                data.legacy.underworldStage = tmpLegacy.underworldStage;
                data.legacy.underworldLanterns = tmpLegacy.underworldLanterns;
                data.legacy.underworldReward = tmpLegacy.underworldReward;
            }
            data.legacy.guideFlags = GuideSystem.UnlockedMask;
            data.legacy.brokenIceMask = UnderworldBreakableIce.BrokenMask;
            SaveSystem.SessionUnderworldFlags = data.legacy.underworldFlags;

            // 自动推断当前区域与重数（若未由外层地图/传送系统显式覆写）
            // The standalone prologue disables the legacy stage counter.
            if (data.legacy.underworldStage > 0 ||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("Underworld_", StringComparison.OrdinalIgnoreCase))
            {
                data.location.realmId = "Underworld";
                data.location.tierIndex = 0;
            }
            else if (string.IsNullOrEmpty(data.location.realmId) || data.location.realmId == "Underworld")
            {
                data.location.realmId = "NineHeaven";
                if (player != null)
                    data.location.tierIndex = LevelLayout.TierAt(player.position.z);
                else
                    data.location.tierIndex = Mathf.Clamp(Progress.CheckpointIndex, 0, LevelLayout.TierCount - 1);
            }
            else if (data.location.realmId == "NineHeaven" && player != null)
            {
                data.location.tierIndex = LevelLayout.TierAt(player.position.z);
            }

            // 5. 通知各扩展模块（任务/地图/交互）在落盘前写入最新状态
            BeforeSave?.Invoke(data);

            UnifiedSaveStorage.WriteSlot(slot, data);
            SavedToDisk?.Invoke(slot);
            Debug.Log($"[UnifiedSave] 已保存到槽 {slot + 1}：Lv.{data.growth.level} 灵蕴{data.growth.essence} 区域={data.location.realmId}(T{data.location.tierIndex + 1}) 传送点={data.world.unlockedWaypoints.Count}");
            return data;
        }

        public static void AutoSave(Transform player = null)
        {
            if (!MainMenu.IsOpen) Save(GetActiveSlot(), player);
        }

        /// <summary>
        /// 应用统一存档到全部运行时子系统。
        /// </summary>
        public static void Apply(UnifiedSaveData data)
        {
            if (data == null) return;
            data.EnsureIntegrity();
            data.MigrateIfNeeded();

            current = data;
            SaveSystem.SessionUnderworldFlags = data.legacy.underworldFlags;

            // 1. 游历指南、地府碎冰、成长、击杀
            GuideSystem.RestoreFromSave(data.legacy.guideFlags);
            UnderworldBreakableIce.RestoreFromSave(data.legacy.brokenIceMask);
            Progress.EnsureLoaded();
            Progress.RestoreFromSave(
                data.growth.level,
                data.growth.essence,
                data.location.checkpointIndex,
                data.bestTime,
                data.playTime,
                data.growth.skillLevels, data.growth.skillFajue);
            SkillProgress.RestoreKills(data.growth.kills);

            // 2. 技能装配
            var loadout = UnityEngine.Object.FindObjectOfType<SkillLoadout>();
            if (loadout != null && data.growth.equippedSkills != null)
            {
                for (int i = 0; i < SkillLoadout.SlotCount && i < data.growth.equippedSkills.Length; i++)
                    loadout.slots[i] = (SkillId)data.growth.equippedSkills[i];
                loadout.Save();
            }

            // 3. 背包与装备（若有槽位快照则还原，兼容无背包快照的旧档）
            if (data.inventory != null && data.inventory.hasInventorySnapshot)
                Inventory.RestoreFrom(data.inventory);

            // 4. 玩家位置与地府/九重天场景恢复
            var player = GameObject.Find("Player");
            if (player != null)
            {
                var stats = player.GetComponent<PlayerStats>();
                if (stats != null) stats.Refresh();

                if (data.location.hasCheckpointPos)
                {
                    var respawn = player.GetComponent<PlayerRespawn>();
                    if (respawn != null)
                        respawn.SetCheckpoint(new Vector3(data.location.checkpointX, data.location.checkpointY, data.location.checkpointZ));
                }
            }

            var underworld = UnityEngine.Object.FindObjectOfType<UnderworldPreview>();
            if (underworld != null && underworld.mainCampaign)
            {
                underworld.BeginCampaign(false, data.ToLegacySaveData());
            }
            else if (player != null && (Mathf.Abs(data.location.posX) > 0.001f || Mathf.Abs(data.location.posZ) > 0.001f))
            {
                var motor = player.GetComponent<Motor3D>();
                Vector3 p = new Vector3(data.location.posX, data.location.posY + 0.1f, data.location.posZ);
                if (motor != null) motor.Teleport(p);
                else player.transform.position = p;
            }

            // 5. 通知各扩展模块（任务/地图/交互）恢复状态
            AfterLoad?.Invoke(data);
            WorldStateChanged?.Invoke("load");

            Debug.Log($"[UnifiedSave] 已读取槽 {data.slotIndex + 1}：Lv.{data.growth.level} 灵蕴{data.growth.essence} 区域={data.location.realmId}(T{data.location.tierIndex + 1})");
        }

        public static void Delete(int slot)
        {
            if (slot < 0 || slot >= SlotCount) return;
            UnifiedSaveStorage.DeleteSlot(slot);
            if (current != null && current.slotIndex == slot)
                current = UnifiedSaveData.CreateDefault(slot);
        }

        public static string FormatSummary(int slot)
        {
            var data = ReadSlot(slot);
            if (data == null) return "空存档";
            string time = data.playTime > 0f
                ? $"　时长 {Mathf.FloorToInt(data.playTime / 60f)}分{Mathf.FloorToInt(data.playTime % 60f)}秒"
                : "";
            string place = FormatLocationLabel(data);
            return $"Lv.{data.growth.level}　灵蕴 {data.growth.essence}　{place}{time}\n{data.savedAt}";
        }

        static string FormatLocationLabel(UnifiedSaveData data)
        {
            if (data.legacy != null && data.legacy.underworldStage > 0) return "地府";
            switch (data.location.realmId)
            {
                case "Underworld": return "地府";
                case "CelestialCourt": return "天庭";
                case "Lihen": return "离恨天";
                case "Huaguoshan": return "花果山";
                default:
                    int t = Mathf.Clamp(data.location.tierIndex, 0, LevelLayout.TierCount - 1);
                    return $"九重天 · 第{t + 1}重";
            }
        }

        // =====================================================================
        // 区域、检查点与传送点 API
        // =====================================================================

        public static void SetLocation(string realmId, int tierIndex, string lastWaypointId = null)
        {
            var loc = Current.location;
            if (!string.IsNullOrEmpty(realmId)) loc.realmId = realmId;
            loc.tierIndex = Mathf.Max(0, tierIndex);
            if (!string.IsNullOrEmpty(lastWaypointId)) loc.lastWaypointId = lastWaypointId;
            WorldStateChanged?.Invoke("location");
        }

        public static void SetCheckpointPosition(Vector3 position, int checkpointIndex)
        {
            var loc = Current.location;
            loc.checkpointIndex = Mathf.Max(loc.checkpointIndex, checkpointIndex);
            loc.hasCheckpointPos = true;
            loc.checkpointX = position.x;
            loc.checkpointY = position.y;
            loc.checkpointZ = position.z;
        }

        public static bool TryGetCheckpointPosition(out Vector3 position)
        {
            var loc = Current.location;
            if (loc.hasCheckpointPos)
            {
                position = new Vector3(loc.checkpointX, loc.checkpointY, loc.checkpointZ);
                return position.sqrMagnitude > 0.01f;
            }
            position = Vector3.zero;
            return false;
        }

        public static bool UnlockWaypoint(string waypointId)
        {
            if (string.IsNullOrEmpty(waypointId)) return false;
            Current.location.lastWaypointId = waypointId;
            bool added = AddUnique(Current.world.unlockedWaypoints, waypointId);
            if (added) WorldStateChanged?.Invoke("waypoint:" + waypointId);
            return added;
        }

        public static bool IsWaypointUnlocked(string waypointId) =>
            ContainsId(Current.world.unlockedWaypoints, waypointId);

        // =====================================================================
        // 能力解锁 API（神通/筋斗云/定身法/七十二变/火眼金睛等预留位）
        // =====================================================================

        public static bool UnlockAbility(string abilityKey)
        {
            if (string.IsNullOrEmpty(abilityKey)) return false;
            var ab = Current.growth.abilities;
            bool changed = false;
            switch (abilityKey.Trim().ToLowerInvariant())
            {
                case "staff_combo":
                case "staffcombo":
                    if (!ab.staffCombo) { ab.staffCombo = true; changed = true; }
                    break;
                case "cloud_somersault":
                case "cloudsomersault":
                case "jindouyun":
                    if (!ab.cloudSomersault) { ab.cloudSomersault = true; changed = true; }
                    break;
                case "immobilize":
                case "dingshenfa":
                    if (!ab.immobilize) { ab.immobilize = true; changed = true; }
                    break;
                case "seventy_two_transform":
                case "seventytwotransform":
                case "qishierbian":
                    if (!ab.seventyTwoTransform) { ab.seventyTwoTransform = true; changed = true; }
                    break;
                case "fiery_eyes":
                case "fieryeyes":
                case "huoyanjinjing":
                    if (!ab.fieryEyes) { ab.fieryEyes = true; changed = true; }
                    break;
                case "celestial_steed":
                case "celestialsteed":
                case "tianma":
                    if (!ab.celestialSteed) { ab.celestialSteed = true; changed = true; }
                    break;
                default:
                    changed = AddUnique(ab.customAbilityIds, abilityKey);
                    break;
            }
            if (changed) WorldStateChanged?.Invoke("ability:" + abilityKey);
            return changed;
        }

        public static bool HasAbility(string abilityKey)
        {
            if (string.IsNullOrEmpty(abilityKey)) return true;
            var ab = Current.growth.abilities;
            switch (abilityKey.Trim().ToLowerInvariant())
            {
                case "staff_combo":
                case "staffcombo": return ab.staffCombo;
                case "cloud_somersault":
                case "cloudsomersault":
                case "jindouyun": return ab.cloudSomersault;
                case "immobilize":
                case "dingshenfa": return ab.immobilize;
                case "seventy_two_transform":
                case "seventytwotransform":
                case "qishierbian": return ab.seventyTwoTransform;
                case "fiery_eyes":
                case "fieryeyes":
                case "huoyanjinjing": return ab.fieryEyes;
                case "celestial_steed":
                case "celestialsteed":
                case "tianma": return ab.celestialSteed;
                default: return ContainsId(ab.customAbilityIds, abilityKey);
            }
        }

        public static string GetAbilityDisplayName(string abilityKey)
        {
            if (string.IsNullOrEmpty(abilityKey)) return "";
            switch (abilityKey.Trim().ToLowerInvariant())
            {
                case "staff_combo":
                case "staffcombo": return "金箍棒法";
                case "cloud_somersault":
                case "cloudsomersault":
                case "jindouyun": return "筋斗云";
                case "immobilize":
                case "dingshenfa": return "定身法";
                case "seventy_two_transform":
                case "seventytwotransform":
                case "qishierbian": return "七十二变";
                case "fiery_eyes":
                case "fieryeyes":
                case "huoyanjinjing": return "火眼金睛";
                case "celestial_steed":
                case "celestialsteed":
                case "tianma": return "天马坐骑";
                case "spiritdash": return "缩地神行";
                case "heavysmash": return "破岩重砸";
                case "airsweep": return "腾云横扫";
                case "thunderparry": return "引雷破势";
                default: return abilityKey;
            }
        }

        public static void AddSpiritLight(int delta = 1)
        {
            if (delta <= 0) return;
            Current.growth.spiritLightCount += delta;
            WorldStateChanged?.Invoke("spirit_light");
        }

        public static void AddGoldenPill(int delta = 1)
        {
            if (delta <= 0) return;
            Current.growth.goldenPillCount += delta;
            WorldStateChanged?.Invoke("golden_pill");
        }

        // =====================================================================
        // 世界交互与探索状态 API（收集、宝匣、碑文、迷雾、机关、NPC、通用标记）
        // =====================================================================

        public static bool MarkCollected(string collectibleId)
        {
            bool added = AddUnique(Current.world.collectedItems, collectibleId);
            if (added) WorldStateChanged?.Invoke("collect:" + collectibleId);
            return added;
        }
        public static bool IsCollected(string collectibleId) => ContainsId(Current.world.collectedItems, collectibleId);

        public static bool MarkChestOpened(string chestId)
        {
            bool added = AddUnique(Current.world.openedChests, chestId);
            if (added) WorldStateChanged?.Invoke("chest:" + chestId);
            return added;
        }
        public static bool IsChestOpened(string chestId) => ContainsId(Current.world.openedChests, chestId);

        public static bool MarkLoreRead(string loreId)
        {
            bool added = AddUnique(Current.world.readLores, loreId);
            if (added) WorldStateChanged?.Invoke("lore:" + loreId);
            return added;
        }
        public static bool IsLoreRead(string loreId) => ContainsId(Current.world.readLores, loreId);

        public static bool RevealFogZone(string fogZoneId)
        {
            bool added = AddUnique(Current.world.revealedFogZones, fogZoneId);
            if (added) WorldStateChanged?.Invoke("fog:" + fogZoneId);
            return added;
        }
        public static bool IsFogZoneRevealed(string fogZoneId) => ContainsId(Current.world.revealedFogZones, fogZoneId);

        public static bool MarkMechanismTriggered(string mechanismId)
        {
            bool added = AddUnique(Current.world.triggeredMechanisms, mechanismId);
            if (added) WorldStateChanged?.Invoke("mechanism:" + mechanismId);
            return added;
        }
        public static bool IsMechanismTriggered(string mechanismId) => ContainsId(Current.world.triggeredMechanisms, mechanismId);

        public static bool MarkNpcInteracted(string npcId)
        {
            bool added = AddUnique(Current.world.interactedNpcs, npcId);
            if (added) WorldStateChanged?.Invoke("npc:" + npcId);
            return added;
        }
        public static bool IsNpcInteracted(string npcId) => ContainsId(Current.world.interactedNpcs, npcId);

        public static void SetWorldFlag(string key, string value = "1")
        {
            if (string.IsNullOrEmpty(key)) return;
            var list = Current.world.worldFlags;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].key == key)
                {
                    list[i].value = value ?? "";
                    WorldStateChanged?.Invoke("flag:" + key);
                    return;
                }
            }
            list.Add(new StringFlagEntry { key = key, value = value ?? "" });
            WorldStateChanged?.Invoke("flag:" + key);
        }

        public static string GetWorldFlag(string key, string defaultValue = "")
        {
            if (string.IsNullOrEmpty(key)) return defaultValue;
            var list = Current.world.worldFlags;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].key == key) return list[i].value;
            }
            return defaultValue;
        }

        public static bool HasWorldFlag(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            var list = Current.world.worldFlags;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].key == key) return true;
            }
            return false;
        }

        // =====================================================================
        // 炼丹采摘状态（统一收编旧 Alchemy PlayerPrefs）
        // =====================================================================

        public static bool IsAlchemyPickupCollected(int index)
        {
            var list = Current.inventory.alchemyPickups;
            for (int i = 0; i < list.Count; i++)
                if (list[i] == index) return true;
            return false;
        }

        public static void MarkAlchemyPickupCollected(int index)
        {
            var list = Current.inventory.alchemyPickups;
            for (int i = 0; i < list.Count; i++)
                if (list[i] == index) return;
            list.Add(index);
            WorldStateChanged?.Invoke("alchemy_pickup:" + index);
        }

        public static void ResetAlchemyPickups()
        {
            Current.inventory.alchemyPickups.Clear();
        }

        // =====================================================================
        // 任务状态存取 API（供模块 4 直接同步）
        // =====================================================================

        public static QuestSaveEntry FindQuestEntry(string questId)
        {
            if (string.IsNullOrEmpty(questId)) return null;
            var entries = Current.quests.entries;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].questId == questId)
                    return entries[i];
            }
            return null;
        }

        public static QuestSaveEntry GetOrCreateQuestEntry(string questId)
        {
            var existing = FindQuestEntry(questId);
            if (existing != null) return existing;
            var created = new QuestSaveEntry { questId = questId ?? "" };
            Current.quests.entries.Add(created);
            return created;
        }

        public static void SetTrackedQuest(string questId)
        {
            Current.quests.trackedQuestId = questId ?? "";
            WorldStateChanged?.Invoke("quest_track");
        }

        public static string GetTrackedQuest() => Current.quests.trackedQuestId ?? "";

        // =====================================================================
        // NPC 心智、好感与记忆持久化 API（供 NpcMind 系统与未来 AI 自由对话复用）
        // =====================================================================

        public static NpcMindRecord FindNpcMind(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return null;
            var list = Current.npcMinds.records;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].npcId == npcId) return list[i];
            return null;
        }

        public static NpcMindRecord GetOrCreateNpcMind(string npcId)
        {
            var found = FindNpcMind(npcId);
            if (found != null) return found;
            var rec = new NpcMindRecord { npcId = npcId ?? "" };
            rec.EnsureIntegrity();
            Current.npcMinds.records.Add(rec);
            return rec;
        }

        public static void AdjustNpcTrust(string npcId, int delta, string memoryTag = null)
        {
            if (string.IsNullOrEmpty(npcId)) return;
            var rec = GetOrCreateNpcMind(npcId);
            rec.trust = Mathf.Clamp(rec.trust + delta, -100, 100);
            if (!string.IsNullOrEmpty(memoryTag))
                AddUnique(rec.rememberedEvents, memoryTag);
            WorldStateChanged?.Invoke("npc_mind:" + npcId);
        }

        public static void AdjustNpcAwe(string npcId, int delta, string memoryTag = null)
        {
            if (string.IsNullOrEmpty(npcId)) return;
            var rec = GetOrCreateNpcMind(npcId);
            rec.awe = Mathf.Clamp(rec.awe + delta, 0, 100);
            if (!string.IsNullOrEmpty(memoryTag))
                AddUnique(rec.rememberedEvents, memoryTag);
            WorldStateChanged?.Invoke("npc_mind:" + npcId);
        }

        public static bool AddNpcMemory(string npcId, string memoryTag)
        {
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(memoryTag)) return false;
            var rec = GetOrCreateNpcMind(npcId);
            bool added = AddUnique(rec.rememberedEvents, memoryTag);
            if (added) WorldStateChanged?.Invoke("npc_memory:" + npcId);
            return added;
        }

        public static bool HasNpcMemory(string npcId, string memoryTag)
        {
            var rec = FindNpcMind(npcId);
            return rec != null && ContainsId(rec.rememberedEvents, memoryTag);
        }

        public static void SetNpcMood(string npcId, string mood)
        {
            if (string.IsNullOrEmpty(npcId) || string.IsNullOrEmpty(mood)) return;
            var rec = GetOrCreateNpcMind(npcId);
            rec.mood = mood;
        }

        public static string GetNpcAttitudeLabel(string npcId)
        {
            var rec = FindNpcMind(npcId);
            int trust = rec != null ? rec.trust : 0;
            int awe = rec != null ? rec.awe : 0;
            if (trust >= 45) return "深交";
            if (trust >= 15) return "熟稔";
            if (trust <= -20) return "戒备";
            if (awe >= 35) return "敬畏";
            return "淡然";
        }

        static bool AddUnique(List<string> list, string id)
        {
            if (list == null || string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < list.Count; i++)
                if (list[i] == id) return false;
            list.Add(id);
            return true;
        }

        static bool ContainsId(List<string> list, string id)
        {
            if (list == null || string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < list.Count; i++)
                if (list[i] == id) return true;
            return false;
        }
    }
}
