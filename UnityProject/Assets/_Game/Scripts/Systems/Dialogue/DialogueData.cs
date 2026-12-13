using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Narrative;

namespace Zaomeng.Systems.Dialogue
{
    [Serializable]
    public class QuestDialogueHook
    {
        public string questId;
        public string questState;   // Active / ReadyToTurnIn / Completed / NotStarted
        public string dialogueId;
    }

    [Serializable]
    public class NpcDef
    {
        public string id;
        public string name;
        public string title;
        public string zoneId;
        public string anchorId;
        public string role;
        public string appearanceHint;
        public string defaultDialogueId;
        public QuestDialogueHook[] questDialogueHooks;
        public StringKV[] ext;
    }

    [Serializable]
    public class DialogueChoiceDef
    {
        public string label;
        public string nextNodeId;
        public string actionType;           // None / AcceptQuest / CompleteQuest / GiveItem / OpenAlchemy / OpenUpgrade / SetFlag / Close
        public string actionParam;
        public string conditionFlag;
        public string conditionQuestId;
        public string conditionQuestState;
    }

    [Serializable]
    public class DialogueNodeDef
    {
        public string nodeId;
        public string speaker;
        public string speakerTitle;
        public string text;
        public string mood;
        public string voicePath;
        public string nextNodeId;
        public DialogueChoiceDef[] choices;
    }

    [Serializable]
    public class DialogueTreeDef
    {
        public string id;
        public string npcId;
        public DialogueNodeDef[] nodes;

        public DialogueNodeDef FindNode(string nodeId)
        {
            if (nodes == null || nodes.Length == 0) return null;
            if (string.IsNullOrEmpty(nodeId)) return nodes[0];
            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && nodes[i].nodeId == nodeId)
                    return nodes[i];
            }
            return null;
        }
    }

    [Serializable]
    public class DialogueDatabaseFile
    {
        public int schemaVersion;
        public string contentRevision;
        public string extensibleNotes;
        public string[] actionTypes;
        public NpcDef[] npcs;
        public DialogueTreeDef[] dialogues;
    }

    /// <summary>
    /// 九重天 NPC 与对话树加载器（读取 Resources/Data/NineHeaven/dialogues_nine_heaven.json）。
    /// </summary>
    public static class DialogueCatalog
    {
        const string ResourcePath = "Data/NineHeaven/dialogues_nine_heaven";

        static bool loaded;
        static DialogueDatabaseFile database;
        static readonly List<NpcDef> npcList = new List<NpcDef>();
        static readonly Dictionary<string, NpcDef> npcById = new Dictionary<string, NpcDef>();
        static readonly Dictionary<string, DialogueTreeDef> dialogueById = new Dictionary<string, DialogueTreeDef>();

        public static IReadOnlyList<NpcDef> AllNpcs
        {
            get { EnsureLoaded(); return npcList; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            loaded = false;
            database = null;
            npcList.Clear();
            npcById.Clear();
            dialogueById.Clear();
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            npcList.Clear();
            npcById.Clear();
            dialogueById.Clear();

            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset != null && !string.IsNullOrEmpty(asset.text))
                MergeDatabaseJson(asset.text, isOverride: false);
            else
                Debug.LogWarning($"[Dialogue] 未找到 Resources/{ResourcePath}.json");

            // 自动热检测会话 E 产出的 S 级灵魂对话覆写包（落盘即零改代码生效）
            string sTierJson = NineHeavenNarrativeSTierCatalog.TryLoadDialoguesSTierJson();
            if (!string.IsNullOrEmpty(sTierJson))
                MergeDatabaseJson(sTierJson, isOverride: true);
        }

        static void MergeDatabaseJson(string json, bool isOverride)
        {
            try
            {
                var parsed = JsonUtility.FromJson<DialogueDatabaseFile>(json);
                if (parsed == null) return;
                if (!isOverride) database = parsed;

                if (parsed.npcs != null)
                {
                    for (int i = 0; i < parsed.npcs.Length; i++)
                    {
                        var n = parsed.npcs[i];
                        if (n == null || string.IsNullOrEmpty(n.id)) continue;
                        if (npcById.ContainsKey(n.id))
                        {
                            for (int k = 0; k < npcList.Count; k++)
                                if (npcList[k].id == n.id) { npcList[k] = n; break; }
                        }
                        else
                        {
                            npcList.Add(n);
                        }
                        npcById[n.id] = n;
                    }
                }
                if (parsed.dialogues != null)
                {
                    for (int i = 0; i < parsed.dialogues.Length; i++)
                    {
                        var d = parsed.dialogues[i];
                        if (d == null || string.IsNullOrEmpty(d.id)) continue;
                        dialogueById[d.id] = d;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Dialogue] 解析对话 JSON 失败 (override={isOverride})：{ex.Message}");
            }
        }

        public static NpcDef GetNpc(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return null;
            EnsureLoaded();
            return npcById.TryGetValue(npcId, out var n) ? n : null;
        }

        public static DialogueTreeDef GetDialogue(string dialogueId)
        {
            if (string.IsNullOrEmpty(dialogueId)) return null;
            EnsureLoaded();
            return dialogueById.TryGetValue(dialogueId, out var d) ? d : null;
        }
    }
}
