using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Zaomeng.Systems.Narrative
{
    [Serializable]
    public sealed class NineDoorHistoryEntry
    {
        public string interactableId;
        public int itemId;
        public string zoneId;
        public string loreTitle;
        public string loreBody;
    }

    [Serializable]
    public sealed class ForeshadowingSeedEntry
    {
        public string seedId;
        public string targetAct2Beat;
        public string placementZone;
        public string carrierNpcOrProp;
        public string line;
    }

    [Serializable]
    public sealed class BestiaryChronicleEntry
    {
        public string entryId;
        public string name;
        public string title;
        public string loreCategory;
        public string zoneId;
        public string poem;
        public string chronicle;
        public string anecdote;
    }

    [Serializable]
    sealed class BestiaryChroniclesRootJson
    {
        public int schemaVersion;
        public string contentRevision;
        public BestiaryChronicleEntry[] monstersAndBosses;
        public BestiaryChronicleEntry[] npcs;
        public BestiaryChronicleEntry[] nineDoors;
    }

    [Serializable]
    sealed class NineDoorsHistoryRootJson
    {
        public int schemaVersion;
        public string contentRevision;
        public NineDoorHistoryEntry[] nineDoorsHiddenHistory;
        public ForeshadowingSeedEntry[] celestialCourtForeshadowingSeeds;
    }

    /// <summary>
    /// 《忆西游》S 级灵魂叙事优先覆写加载层（零覆盖原 Resources/Data/NineHeaven/*.json）：
    /// - 读取 Resources/Data/NineHeaven_STier/nine_doors_hidden_history_s_tier.json（9 卷《九门断史》+ 6 颗天庭伏笔彩蛋）；
    /// - 自动热检测会话 E 后续产出的 dialogues_nine_heaven_s_tier.json 与 npc_minds_nine_heaven_s_tier.json，落盘即生效零改代码。
    /// </summary>
    public static class NineHeavenNarrativeSTierCatalog
    {
        const string HistoryResPath = "Data/NineHeaven_STier/nine_doors_hidden_history_s_tier";
        const string DialogueOverrideResPath = "Data/NineHeaven_STier/dialogues_nine_heaven_s_tier";
        const string NpcMindOverrideResPath = "Data/NineHeaven_STier/npc_minds_nine_heaven_s_tier";
        const string CutsceneOverrideResPath = "Data/NineHeaven_STier/cutscenes_upper_act_s_tier";
        const string BestiaryChroniclesResPath = "Data/NineHeaven_STier/bestiary_yingshen_chronicles_s_tier";

        static bool loaded;
        static readonly List<NineDoorHistoryEntry> historyEntries = new List<NineDoorHistoryEntry>();
        static readonly Dictionary<string, NineDoorHistoryEntry> historyByInteractable = new Dictionary<string, NineDoorHistoryEntry>();
        static readonly Dictionary<int, NineDoorHistoryEntry> historyByItemId = new Dictionary<int, NineDoorHistoryEntry>();
        static readonly List<ForeshadowingSeedEntry> foreshadowingSeeds = new List<ForeshadowingSeedEntry>();
        static readonly Dictionary<string, List<ForeshadowingSeedEntry>> seedsByZone = new Dictionary<string, List<ForeshadowingSeedEntry>>();
        static readonly Dictionary<string, BestiaryChronicleEntry> bestiaryChroniclesById = new Dictionary<string, BestiaryChronicleEntry>(StringComparer.OrdinalIgnoreCase);

        public static bool IsLoaded => loaded;
        public static IReadOnlyList<NineDoorHistoryEntry> NineDoorsHistory { get { EnsureLoaded(); return historyEntries; } }
        public static IReadOnlyList<ForeshadowingSeedEntry> ForeshadowingSeeds { get { EnsureLoaded(); return foreshadowingSeeds; } }
        public static int BestiaryChroniclesCount { get { EnsureLoaded(); return bestiaryChroniclesById.Count; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            historyEntries.Clear();
            historyByInteractable.Clear();
            historyByItemId.Clear();
            foreshadowingSeeds.Clear();
            seedsByZone.Clear();
            bestiaryChroniclesById.Clear();
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            historyEntries.Clear();
            historyByInteractable.Clear();
            historyByItemId.Clear();
            foreshadowingSeeds.Clear();
            seedsByZone.Clear();

            string json = LoadTextWithDevFallback(HistoryResPath, "nine_doors_hidden_history_s_tier.json");
            if (string.IsNullOrEmpty(json)) return;

            try
            {
                var root = JsonUtility.FromJson<NineDoorsHistoryRootJson>(json);
                if (root == null) return;

                if (root.nineDoorsHiddenHistory != null)
                {
                    for (int i = 0; i < root.nineDoorsHiddenHistory.Length; i++)
                    {
                        var e = root.nineDoorsHiddenHistory[i];
                        if (e == null) continue;
                        historyEntries.Add(e);
                        if (!string.IsNullOrEmpty(e.interactableId))
                            historyByInteractable[e.interactableId] = e;
                        if (e.itemId > 0)
                            historyByItemId[e.itemId] = e;
                    }
                }

                if (root.celestialCourtForeshadowingSeeds != null)
                {
                    for (int i = 0; i < root.celestialCourtForeshadowingSeeds.Length; i++)
                    {
                        var seed = root.celestialCourtForeshadowingSeeds[i];
                        if (seed == null || string.IsNullOrEmpty(seed.seedId)) continue;
                        foreshadowingSeeds.Add(seed);
                        if (!string.IsNullOrEmpty(seed.placementZone))
                        {
                            if (!seedsByZone.TryGetValue(seed.placementZone, out var list))
                            {
                                list = new List<ForeshadowingSeedEntry>();
                                seedsByZone[seed.placementZone] = list;
                            }
                            list.Add(seed);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NarrativeSTier] 解析 nine_doors_hidden_history_s_tier.json 失败：{ex.Message}");
            }

            LoadBestiaryChronicles();
        }

        static void LoadBestiaryChronicles()
        {
            bestiaryChroniclesById.Clear();
            string bJson = LoadTextWithDevFallback(BestiaryChroniclesResPath, "bestiary_yingshen_chronicles_s_tier.json");
            if (string.IsNullOrEmpty(bJson)) return;
            try
            {
                var root = JsonUtility.FromJson<BestiaryChroniclesRootJson>(bJson);
                if (root == null) return;
                RegisterChronicles(root.monstersAndBosses);
                RegisterChronicles(root.npcs);
                RegisterChronicles(root.nineDoors);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NarrativeSTier] 解析 bestiary_yingshen_chronicles_s_tier.json 失败：{ex.Message}");
            }
        }

        static void RegisterChronicles(BestiaryChronicleEntry[] arr)
        {
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
            {
                var e = arr[i];
                if (e != null && !string.IsNullOrEmpty(e.entryId))
                    bestiaryChroniclesById[e.entryId] = e;
            }
        }

        public static BestiaryChronicleEntry GetBestiaryChronicle(string entryId)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(entryId)) return null;
            bestiaryChroniclesById.TryGetValue(entryId, out var entry);
            return entry;
        }

        public static bool TryGetLoreOverride(string interactableId, int itemId, out string title, out string body)
        {
            EnsureLoaded();
            if (!string.IsNullOrEmpty(interactableId) && historyByInteractable.TryGetValue(interactableId, out var byId))
            {
                title = byId.loreTitle;
                body = byId.loreBody;
                return true;
            }
            if (itemId > 0 && historyByItemId.TryGetValue(itemId, out var byItem))
            {
                title = byItem.loreTitle;
                body = byItem.loreBody;
                return true;
            }
            title = null;
            body = null;
            return false;
        }

        public static string TryGetSeedLineForNpc(string npcId)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(npcId)) return null;
            for (int i = 0; i < foreshadowingSeeds.Count; i++)
            {
                var s = foreshadowingSeeds[i];
                if (s != null && !string.IsNullOrEmpty(s.carrierNpcOrProp) && s.carrierNpcOrProp.Contains(npcId))
                    return s.line;
            }
            return null;
        }

        public static string TryLoadCutscenesSTierJson() =>
            LoadTextWithDevFallback(CutsceneOverrideResPath, "cutscenes_upper_act_s_tier.json");

        public static string TryLoadDialoguesSTierJson() =>
            LoadTextWithDevFallback(DialogueOverrideResPath, "dialogues_nine_heaven_s_tier.json");

        public static string TryLoadNpcMindsSTierJson() =>
            LoadTextWithDevFallback(NpcMindOverrideResPath, "npc_minds_nine_heaven_s_tier.json");

        static string LoadTextWithDevFallback(string resourcesPath, string fileName)
        {
            var ta = Resources.Load<TextAsset>(resourcesPath);
            if (ta != null && !string.IsNullOrEmpty(ta.text))
                return ta.text;

            // 开发期自动热检测 _experiments/cinematics/narrative_s_tier_pack/<fileName>
            try
            {
                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
                string devPath = Path.Combine(projectRoot, "_experiments", "cinematics", "narrative_s_tier_pack", fileName);
                if (File.Exists(devPath))
                    return File.ReadAllText(devPath);
            }
            catch
            {
                // Ignore sandbox/IO restrictions on standalone builds
            }
            return null;
        }
    }
}
