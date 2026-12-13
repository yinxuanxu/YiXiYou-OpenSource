using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Narrative;

namespace Zaomeng.Systems.NpcMind
{
    [Serializable]
    public class NpcMemoryReactionDef
    {
        public string memoryOrFlagKey;
        public string line;
        public string mood;
        public int priority;
    }

    [Serializable]
    public class NpcMindProfileDef
    {
        public string npcId;
        public string personality;
        public string combatReaction;
        public bool allowLocalStroll;
        public float strollRadius;
        public string[] idleLines;
        public string[] approachLowTrustLines;
        public string[] approachHighTrustLines;
        public string[] combatLines;
        public string[] postCombatLines;
        public NpcMemoryReactionDef[] memoryReactions;
        public StringKV[] ext;
    }

    [Serializable]
    public class NpcMindDatabaseFile
    {
        public int schemaVersion;
        public string contentRevision;
        public string extensibleNotes;
        public NpcMindProfileDef[] profiles;
    }

    /// <summary>
    /// 九重天 NPC 心智与自主言行配置加载器：
    /// - 读取基线 npc_minds_nine_heaven.json；
    /// - 自动热检测叠加 S 级 npc_minds_nine_heaven_s_tier.json；
    /// - 自动注入 6 颗天庭大世界草蛇灰线伏笔台词，让 NPC 闲聊自然呼应后篇兜率宫/蟠桃会/哪吒二郎神！
    /// </summary>
    public static class NpcMindCatalog
    {
        const string ResourcePath = "Data/NineHeaven/npc_minds_nine_heaven";

        static bool loaded;
        static NpcMindDatabaseFile database;
        static readonly Dictionary<string, NpcMindProfileDef> byNpcId = new Dictionary<string, NpcMindProfileDef>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            database = null;
            byNpcId.Clear();
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            byNpcId.Clear();

            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset != null && !string.IsNullOrEmpty(asset.text))
                MergeJson(asset.text, isOverride: false);
            else
                Debug.LogWarning($"[NpcMind] 未找到 Resources/{ResourcePath}.json");

            string sTierJson = NineHeavenNarrativeSTierCatalog.TryLoadNpcMindsSTierJson();
            if (!string.IsNullOrEmpty(sTierJson))
                MergeJson(sTierJson, isOverride: true);

            // 自动把 S 级 6 颗伏笔台词注入对应 NPC 的闲聊队列（不重复追加）
            foreach (var kv in byNpcId)
            {
                string seedLine = NineHeavenNarrativeSTierCatalog.TryGetSeedLineForNpc(kv.Key);
                if (string.IsNullOrEmpty(seedLine)) continue;
                var p = kv.Value;
                bool exists = false;
                if (p.idleLines != null)
                {
                    for (int i = 0; i < p.idleLines.Length; i++)
                        if (p.idleLines[i] == seedLine) { exists = true; break; }
                }
                if (!exists)
                {
                    int oldLen = p.idleLines != null ? p.idleLines.Length : 0;
                    var arr = new string[oldLen + 1];
                    if (oldLen > 0) Array.Copy(p.idleLines, arr, oldLen);
                    arr[oldLen] = seedLine;
                    p.idleLines = arr;
                }
            }
        }

        static void MergeJson(string json, bool isOverride)
        {
            try
            {
                var parsed = JsonUtility.FromJson<NpcMindDatabaseFile>(json);
                if (parsed == null) return;
                if (!isOverride) database = parsed;
                if (parsed.profiles != null)
                {
                    for (int i = 0; i < parsed.profiles.Length; i++)
                    {
                        var p = parsed.profiles[i];
                        if (p == null || string.IsNullOrEmpty(p.npcId)) continue;
                        byNpcId[p.npcId] = p;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[NpcMind] 解析 NPC 心智 JSON 失败 (override={isOverride})：{ex.Message}");
            }
        }

        public static NpcMindProfileDef Get(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return null;
            EnsureLoaded();
            return byNpcId.TryGetValue(npcId, out var p) ? p : null;
        }
    }
}
