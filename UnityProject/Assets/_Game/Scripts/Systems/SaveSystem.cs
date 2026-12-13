using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Save;

namespace Zaomeng
{
    [System.Serializable]
    public class SaveData
    {
        public int version = 4;
        public int level = 1;
        public int essence = 0;
        public int checkpoint = 0;
        public int kills = 0;
        public float bestTime = -1f;
        public float playTime = 0f;

        public int[] equipped = new int[4];
        public int[] skillLevels = new int[6];

        public float x, y, z;
        public string savedAt = "";
        public bool used = false;
        public int underworldFlags;
        public int underworldStage;
        public int underworldLanterns;
        public bool underworldReward;
        public int guideFlags;
        public int brokenIceMask;
    }

    /// <summary>
    /// 三槽存档兼容门面：
    /// 保留原有全部公共 API（供 MainMenu / GameFlow / UnderworldPreview / SaveProbe 等无缝调用），
    /// 底层统一委托给 Zaomeng.Systems.Save.UnifiedSaveManager（JSON 文件持久化 + 自动备份 + 版本迁移）。
    /// </summary>
    public static class SaveSystem
    {
        public const int SlotCount = UnifiedSaveManager.SlotCount;

        public static int ActiveSlot => UnifiedSaveManager.GetActiveSlot();

        // Carry the current campaign through scenes that have no UnderworldPreview.
        internal static int SessionUnderworldFlags { get; set; }

        // 关联通过 ReadSlot 读出的兼容 SaveData 与其底层完整 UnifiedSaveData，避免 Apply(SaveData) 丢失扩展字段
        static readonly Dictionary<SaveData, UnifiedSaveData> legacyLookup = new Dictionary<SaveData, UnifiedSaveData>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ClearLookupOnLoad()
        {
            legacyLookup.Clear();
        }

        public static int GetActiveSlot() => UnifiedSaveManager.GetActiveSlot();

        public static void SetActiveSlot(int slot) => UnifiedSaveManager.SetActiveSlot(slot);

        public static bool HasSlot(int slot) => UnifiedSaveManager.HasSlot(slot);

        public static SaveData ReadSlot(int slot)
        {
            var unified = UnifiedSaveManager.ReadSlot(slot);
            if (unified == null) return null;
            var legacy = unified.ToLegacySaveData();
            legacyLookup[legacy] = unified;
            return legacy;
        }

        /// <summary>把当前游戏状态写进指定槽（统一存档 JSON + 备份 + 兼容镜像）。</summary>
        public static void Save(int slot, Transform player)
        {
            UnifiedSaveManager.Save(slot, player);
        }

        /// <summary>把槽里的数据应用回游戏状态。</summary>
        public static void Apply(SaveData d)
        {
            if (d == null) return;
            if (legacyLookup.TryGetValue(d, out var unified) && unified != null)
            {
                UnifiedSaveManager.Apply(unified);
            }
            else
            {
                var converted = UnifiedSaveData.FromLegacySaveData(d, GetActiveSlot());
                UnifiedSaveManager.Apply(converted);
            }
        }

        public static void Delete(int slot)
        {
            UnifiedSaveManager.Delete(slot);
        }

        public static string Summary(int slot)
        {
            return UnifiedSaveManager.FormatSummary(slot);
        }

        /// <summary>自动存档到当前槽（检查点/升级/通关时调用）。</summary>
        public static void AutoSave(Transform player = null)
        {
            UnifiedSaveManager.AutoSave(player);
        }
    }
}
