using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Zaomeng.Systems.Save
{
    /// <summary>
    /// 统一存档 JSON 磁盘存储层：
    /// - 写入采用 .tmp 临时文件 + .bak.json 自动备份轮换，防断电/异常中断损坏存档；
    /// - 主档损坏时自动回退读取 .bak.json 备份；
    /// - 磁盘不可用时安全降级到 PlayerPrefs 镜像；
    /// - 支持自动迁移旧版 PlayerPrefs (zm_save_0..2) 存档。
    /// </summary>
    public static class UnifiedSaveStorage
    {
        const string FolderName = "YiXiYouSaves";
        const string MetaFileName = "meta.json";
        const string PrefsFallbackPrefix = "yxy_unified_save_";
        const string LegacyPrefsPrefix = "zm_save_";
        const string ActiveSlotPrefsKey = "zm_active_slot";

        [Serializable]
        class SaveMeta
        {
            public int activeSlot;
            public int schemaVersion = UnifiedSaveData.CurrentSchemaVersion;
            public string updatedAt = "";
        }

        public static string SaveDirectory
        {
            get
            {
                string root = Application.persistentDataPath;
                if (string.IsNullOrEmpty(root)) return "";
                return Path.Combine(root, FolderName);
            }
        }

        public static string GetSlotFilePath(int slot)
        {
            string dir = SaveDirectory;
            return string.IsNullOrEmpty(dir) ? "" : Path.Combine(dir, $"slot_{slot}.json");
        }

        public static string GetBackupFilePath(int slot)
        {
            string dir = SaveDirectory;
            return string.IsNullOrEmpty(dir) ? "" : Path.Combine(dir, $"slot_{slot}.bak.json");
        }

        static string GetTempFilePath(int slot)
        {
            string dir = SaveDirectory;
            return string.IsNullOrEmpty(dir) ? "" : Path.Combine(dir, $"slot_{slot}.tmp");
        }

        static string GetMetaFilePath()
        {
            string dir = SaveDirectory;
            return string.IsNullOrEmpty(dir) ? "" : Path.Combine(dir, MetaFileName);
        }

        public static int ReadActiveSlot(int maxSlots)
        {
            try
            {
                string metaPath = GetMetaFilePath();
                if (!string.IsNullOrEmpty(metaPath) && File.Exists(metaPath))
                {
                    string raw = File.ReadAllText(metaPath, Encoding.UTF8);
                    var meta = JsonUtility.FromJson<SaveMeta>(raw);
                    if (meta != null)
                        return Mathf.Clamp(meta.activeSlot, 0, Mathf.Max(0, maxSlots - 1));
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UnifiedSave] 读取 meta.json 失败，回退 PlayerPrefs：{ex.Message}");
            }

            return Mathf.Clamp(PlayerPrefs.GetInt(ActiveSlotPrefsKey, 0), 0, Mathf.Max(0, maxSlots - 1));
        }

        public static void WriteActiveSlot(int slot)
        {
            PlayerPrefs.SetInt(ActiveSlotPrefsKey, slot);
            PlayerPrefs.Save();

            try
            {
                string dir = SaveDirectory;
                if (string.IsNullOrEmpty(dir)) return;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                var meta = new SaveMeta
                {
                    activeSlot = slot,
                    schemaVersion = UnifiedSaveData.CurrentSchemaVersion,
                    updatedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                };
                string path = GetMetaFilePath();
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(meta, true), Encoding.UTF8);
                ReplaceFileSafely(tmp, path, null);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UnifiedSave] 写入 meta.json 失败（已保留 PlayerPrefs）：{ex.Message}");
            }
        }

        public static bool HasSlot(int slot)
        {
            string mainPath = GetSlotFilePath(slot);
            string bakPath = GetBackupFilePath(slot);
            if (!string.IsNullOrEmpty(mainPath) && File.Exists(mainPath)) return true;
            if (!string.IsNullOrEmpty(bakPath) && File.Exists(bakPath)) return true;
            if (!string.IsNullOrEmpty(PlayerPrefs.GetString(PrefsFallbackPrefix + slot, ""))) return true;
            if (!string.IsNullOrEmpty(PlayerPrefs.GetString(LegacyPrefsPrefix + slot, ""))) return true;
            return false;
        }

        public static bool WriteSlot(int slot, UnifiedSaveData data)
        {
            if (data == null) return false;
            data.slotIndex = slot;
            data.schemaVersion = UnifiedSaveData.CurrentSchemaVersion;
            data.EnsureIntegrity();

            string json = JsonUtility.ToJson(data, true);
            bool diskOk = false;

            try
            {
                string dir = SaveDirectory;
                if (!string.IsNullOrEmpty(dir))
                {
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                    string mainPath = GetSlotFilePath(slot);
                    string bakPath = GetBackupFilePath(slot);
                    string tmpPath = GetTempFilePath(slot);

                    File.WriteAllText(tmpPath, json, Encoding.UTF8);
                    ReplaceFileSafely(tmpPath, mainPath, bakPath);
                    diskOk = true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UnifiedSave] 写入磁盘槽 {slot + 1} 失败，启用 PlayerPrefs 降级镜像：{ex.Message}");
            }

            // 同步保存 PlayerPrefs 兼容镜像（旧版 SaveData + 统一存档兜底）
            try
            {
                PlayerPrefs.SetString(PrefsFallbackPrefix + slot, json);
                PlayerPrefs.SetString(LegacyPrefsPrefix + slot, JsonUtility.ToJson(data.ToLegacySaveData()));
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UnifiedSave] 同步 PlayerPrefs 镜像失败：{ex.Message}");
            }

            return diskOk;
        }

        public static UnifiedSaveData ReadSlot(int slot, out bool recoveredFromBackup, out bool migratedFromLegacy, bool preview = false)
        {
            recoveredFromBackup = false;
            migratedFromLegacy = false;

            string mainPath = GetSlotFilePath(slot);
            string bakPath = GetBackupFilePath(slot);

            // 1. 优先读主 JSON 文件
            if (TryReadJsonFile(mainPath, out var mainData))
            {
                mainData.slotIndex = slot;
                if (mainData.MigrateIfNeeded() && !preview)
                    WriteSlot(slot, mainData);
                return mainData;
            }

            // 2. 主文件缺失或损坏时，自动回退 .bak.json 备份
            if (TryReadJsonFile(bakPath, out var bakData))
            {
                recoveredFromBackup = true;
                bakData.slotIndex = slot;
                bakData.MigrateIfNeeded();
                if (preview) return bakData;
                Debug.LogWarning($"[UnifiedSave] 槽 {slot + 1} 主存档异常，已自动从备份恢复。");
                WriteSlot(slot, bakData);
                return bakData;
            }

            // 3. 检查 PlayerPrefs 统一存档降级镜像
            string fallbackRaw = PlayerPrefs.GetString(PrefsFallbackPrefix + slot, "");
            if (!string.IsNullOrEmpty(fallbackRaw) && TryParseUnifiedJson(fallbackRaw, out var prefData))
            {
                prefData.slotIndex = slot;
                prefData.MigrateIfNeeded();
                return prefData;
            }

            // 4. 自动兼容迁移旧版 PlayerPrefs 存档 (zm_save_0..2)
            string legacyRaw = PlayerPrefs.GetString(LegacyPrefsPrefix + slot, "");
            if (!string.IsNullOrEmpty(legacyRaw))
            {
                try
                {
                    var old = JsonUtility.FromJson<SaveData>(legacyRaw);
                    if (old != null)
                    {
                        var migrated = UnifiedSaveData.FromLegacySaveData(old, slot);
                        MigrateLegacySidecarPrefs(migrated, slot);
                        migratedFromLegacy = true;
                        if (preview) return migrated;
                        Debug.Log($"[UnifiedSave] 已将槽 {slot + 1} 旧版存档 (v{old.version}) 无损迁移至统一存档 v{UnifiedSaveData.CurrentSchemaVersion}。");
                        WriteSlot(slot, migrated);
                        return migrated;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[UnifiedSave] 旧版存档迁移失败（槽 {slot + 1}）：{ex.Message}");
                }
            }

            return null;
        }

        public static void DeleteSlot(int slot)
        {
            TryDeleteFile(GetSlotFilePath(slot));
            TryDeleteFile(GetBackupFilePath(slot));
            TryDeleteFile(GetTempFilePath(slot));

            PlayerPrefs.DeleteKey(PrefsFallbackPrefix + slot);
            PlayerPrefs.DeleteKey(LegacyPrefsPrefix + slot);
            PlayerPrefs.DeleteKey("zm_alchemy_pickup_" + slot + "_0");
            PlayerPrefs.DeleteKey("zm_alchemy_pickup_" + slot + "_1");
            PlayerPrefs.Save();
        }

        static void MigrateLegacySidecarPrefs(UnifiedSaveData target, int slot)
        {
            if (target == null) return;

            // 迁移旧版独立检查点坐标 zm_cp_x/y/z
            if (PlayerPrefs.HasKey("zm_cp_x") || PlayerPrefs.HasKey("zm_cp_z"))
            {
                float cx = PlayerPrefs.GetFloat("zm_cp_x", 0f);
                float cy = PlayerPrefs.GetFloat("zm_cp_y", 0f);
                float cz = PlayerPrefs.GetFloat("zm_cp_z", 0f);
                if (cx * cx + cy * cy + cz * cz > 0.01f)
                {
                    target.location.hasCheckpointPos = true;
                    target.location.checkpointX = cx;
                    target.location.checkpointY = cy;
                    target.location.checkpointZ = cz;
                }
            }

            // 迁移旧版全局背包 zm_inv_id_* / zm_eq_* 到该槽位快照
            var inv = target.inventory;
            inv.slots.Clear();
            bool anyItem = false;
            for (int i = 0; i < Inventory.SlotCount; i++)
            {
                int id = PlayerPrefs.GetInt("zm_inv_id_" + i, 0);
                int ct = PlayerPrefs.GetInt("zm_inv_ct_" + i, 0);
                inv.slots.Add(new InvSlot { id = id, count = ct });
                if (id != 0 && ct > 0) anyItem = true;
            }
            inv.weaponId = PlayerPrefs.GetInt("zm_eq_w", 0);
            inv.armorId = PlayerPrefs.GetInt("zm_eq_a", 0);
            inv.charmId = PlayerPrefs.GetInt("zm_eq_c", 0);
            inv.helmId = PlayerPrefs.GetInt("zm_eq_h", 0);
            inv.bracerId = PlayerPrefs.GetInt("zm_eq_b", 0);
            inv.bootsId = PlayerPrefs.GetInt("zm_eq_f", 0);
            inv.hasInventorySnapshot = anyItem || inv.weaponId != 0 || inv.armorId != 0 || inv.charmId != 0
                || inv.helmId != 0 || inv.bracerId != 0 || inv.bootsId != 0;

            // 迁移旧版炼丹材料采摘状态
            inv.alchemyPickups.Clear();
            for (int i = 0; i < 2; i++)
            {
                if (PlayerPrefs.HasKey("zm_alchemy_pickup_" + slot + "_" + i))
                    inv.alchemyPickups.Add(i);
            }
        }

        static bool TryReadJsonFile(string path, out UnifiedSaveData data)
        {
            data = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
            try
            {
                string raw = File.ReadAllText(path, Encoding.UTF8);
                return TryParseUnifiedJson(raw, out data);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UnifiedSave] 读取文件失败 {path}：{ex.Message}");
                return false;
            }
        }

        static bool TryParseUnifiedJson(string raw, out UnifiedSaveData data)
        {
            data = null;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            try
            {
                var parsed = JsonUtility.FromJson<UnifiedSaveData>(raw);
                if (parsed == null) return false;
                parsed.EnsureIntegrity();
                data = parsed;
                return true;
            }
            catch
            {
                return false;
            }
        }

        static void ReplaceFileSafely(string tmpPath, string mainPath, string bakPath)
        {
            if (!File.Exists(tmpPath)) return;

            if (!string.IsNullOrEmpty(bakPath) && File.Exists(mainPath))
            {
                TryDeleteFile(bakPath);
                File.Move(mainPath, bakPath);
            }
            else if (File.Exists(mainPath))
            {
                TryDeleteFile(mainPath);
            }

            File.Move(tmpPath, mainPath);
        }

        static void TryDeleteFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[UnifiedSave] 删除文件失败 {path}：{ex.Message}");
            }
        }
    }
}
