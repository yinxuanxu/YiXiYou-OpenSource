using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Audio;
using Zaomeng.Systems.Interaction;
using Zaomeng.Systems.NpcMind;
using Zaomeng.Systems.Quest;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Dialogue
{
    /// <summary>
    /// 《忆西游》NPC 多分支对话控制器：
    /// - 自动订阅 InteractionManager.NpcDialogueRequested；
    /// - 依任务状态（ReadyToTurnIn > Completed > Active > Default）自动选择对话树；
    /// - 完整支持条件选项过滤与全部 actionType（AcceptQuest / CompleteQuest / GiveItem / OpenAlchemy / OpenUpgrade / SetFlag / Close）。
    /// </summary>
    public sealed class DialogueManager : MonoBehaviour
    {
        const string ModalId = "DialogueUI";

        public static DialogueManager Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.currentNode != null;

        public DialogueTreeDef CurrentTree => currentTree;
        public DialogueNodeDef CurrentNode => currentNode;
        public NpcDef CurrentNpc => currentNpc;
        public IReadOnlyList<DialogueChoiceDef> VisibleChoices => visibleChoices;
        public int OpenedFrame => openedFrame;

        // 预留给未来大模型自由对话的运行态（未注册 AI 提供者时保持静默隐藏）
        public bool IsFreeChatMode { get; private set; }
        public bool IsWaitingFreeChatReply { get; private set; }
        public string FreeChatReplyOverride { get; private set; }

        DialogueTreeDef currentTree;
        DialogueNodeDef currentNode;
        NpcDef currentNpc;
        readonly List<DialogueChoiceDef> visibleChoices = new List<DialogueChoiceDef>();
        int openedFrame = -10;
        string pendingOpenAfterClose;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            Instance = null;
        }

        public static void EnsureInitialized()
        {
            if (Instance != null) return;
            var existing = FindObjectOfType<DialogueManager>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }
            var go = new GameObject("DialogueManager_Host");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<DialogueManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DialogueCatalog.EnsureLoaded();
            InkGoldUI.RegisterModal(ModalId, () => IsOpen, () => IsOpen, EndDialogue, escPriority: 80);
        }

        void OnEnable()
        {
            InteractionManager.NpcDialogueRequested += HandleNpcDialogueRequested;
        }

        void OnDisable()
        {
            InteractionManager.NpcDialogueRequested -= HandleNpcDialogueRequested;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            InkGoldUI.UnregisterModal(ModalId);
        }

        void HandleNpcDialogueRequested(string npcId, GameObject interactor)
        {
            StartNpcDialogue(npcId);
        }

        public static bool StartNpcDialogue(string npcId)
        {
            EnsureInitialized();
            return Instance != null && Instance.StartNpcDialogueInternal(npcId);
        }

        public static bool StartDialogueById(string dialogueId, string npcId = "")
        {
            EnsureInitialized();
            return Instance != null && Instance.StartDialogueTreeInternal(dialogueId, npcId);
        }

        bool StartNpcDialogueInternal(string npcId)
        {
            var npc = DialogueCatalog.GetNpc(npcId);
            if (npc == null)
            {
                Debug.LogWarning($"[Dialogue] 未找到 NPC 配置：{npcId}");
                return false;
            }

            string chosenDialogueId = ResolveBestDialogueId(npc);
            return StartDialogueTreeInternal(chosenDialogueId, npcId);
        }

        static string ResolveBestDialogueId(NpcDef npc)
        {
            if (npc == null) return "";
            if (npc.questDialogueHooks != null && npc.questDialogueHooks.Length > 0)
            {
                // 优先级 1：可交付任务（ReadyToTurnIn）
                for (int i = 0; i < npc.questDialogueHooks.Length; i++)
                {
                    var h = npc.questDialogueHooks[i];
                    if (h != null && h.questState == "ReadyToTurnIn"
                        && QuestManager.GetSemanticState(h.questId) == "ReadyToTurnIn")
                        return h.dialogueId;
                }
                // 优先级 2：其他精准匹配的语义状态（Completed / Active / NotStarted）
                for (int i = 0; i < npc.questDialogueHooks.Length; i++)
                {
                    var h = npc.questDialogueHooks[i];
                    if (h != null && !string.IsNullOrEmpty(h.questId)
                        && string.Equals(QuestManager.GetSemanticState(h.questId), h.questState, StringComparison.OrdinalIgnoreCase))
                        return h.dialogueId;
                }
            }
            return npc.defaultDialogueId;
        }

        bool StartDialogueTreeInternal(string dialogueId, string npcId)
        {
            var tree = DialogueCatalog.GetDialogue(dialogueId);
            if (tree == null || tree.nodes == null || tree.nodes.Length == 0)
            {
                Debug.LogWarning($"[Dialogue] 未找到对话树或节点为空：{dialogueId}");
                return false;
            }

            InkGoldUI.CloseOtherExternalModals(ModalId);
            currentTree = tree;
            string effectiveNpc = !string.IsNullOrEmpty(npcId) ? npcId : tree.npcId;
            currentNpc = DialogueCatalog.GetNpc(effectiveNpc);
            pendingOpenAfterClose = null;
            IsFreeChatMode = false;
            IsWaitingFreeChatReply = false;
            FreeChatReplyOverride = null;
            openedFrame = Time.frameCount;

            if (!string.IsNullOrEmpty(effectiveNpc))
            {
                var mind = UnifiedSaveManager.GetOrCreateNpcMind(effectiveNpc);
                mind.talkCount++;
                UnifiedSaveManager.AdjustNpcTrust(effectiveNpc, 3);
                QuestManager.NotifyNpcTalked(effectiveNpc);
            }

            MoveToNode(tree.nodes[0]);
            InkGoldUI.SyncCursorState();
            return true;
        }

        void MoveToNode(DialogueNodeDef node)
        {
            if (node == null)
            {
                EndDialogue();
                return;
            }

            currentNode = node;
            RebuildVisibleChoices();

            string speaker = !string.IsNullOrEmpty(node.speaker)
                ? node.speaker
                : (currentNpc != null ? currentNpc.name : "");
            VoiceDirector.EnsureExists().PlayDialogueLine(
                currentTree != null ? currentTree.id : "",
                node.nodeId,
                node.voicePath,
                speaker);
        }

        void RebuildVisibleChoices()
        {
            visibleChoices.Clear();
            if (currentNode == null || currentNode.choices == null) return;

            for (int i = 0; i < currentNode.choices.Length; i++)
            {
                var c = currentNode.choices[i];
                if (c != null && EvaluateChoiceCondition(c))
                    visibleChoices.Add(c);
            }
        }

        static bool EvaluateChoiceCondition(DialogueChoiceDef c)
        {
            if (!string.IsNullOrEmpty(c.conditionFlag))
            {
                bool negate = c.conditionFlag.StartsWith("!");
                string flagKey = negate ? c.conditionFlag.Substring(1) : c.conditionFlag;
                bool has = UnifiedSaveManager.HasWorldFlag(flagKey);
                if (negate ? has : !has) return false;
            }

            if (!string.IsNullOrEmpty(c.conditionQuestId))
            {
                string actual = QuestManager.GetSemanticState(c.conditionQuestId);
                string want = string.IsNullOrEmpty(c.conditionQuestState) ? "NotStarted" : c.conditionQuestState;
                if (!string.Equals(actual, want, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return true;
        }

        /// <summary>无分支选项时推进到下一行，若无后续节点则结束对话。</summary>
        public void AdvanceLine()
        {
            if (currentNode == null) return;
            if (visibleChoices.Count > 0) return;

            if (!string.IsNullOrEmpty(currentNode.nextNodeId) && currentTree != null)
                MoveToNode(currentTree.FindNode(currentNode.nextNodeId));
            else
                EndDialogue();
        }

        /// <summary>执行玩家选中的分支选项。</summary>
        public void SelectChoice(int visibleIndex)
        {
            if (visibleIndex < 0 || visibleIndex >= visibleChoices.Count) return;
            var choice = visibleChoices[visibleIndex];

            bool closeImmediately = ExecuteAction(choice.actionType, choice.actionParam);

            if (closeImmediately)
            {
                EndDialogue();
                return;
            }

            if (!string.IsNullOrEmpty(choice.nextNodeId) && currentTree != null)
            {
                MoveToNode(currentTree.FindNode(choice.nextNodeId));
            }
            else
            {
                EndDialogue();
            }
        }

        bool ExecuteAction(string actionType, string param)
        {
            if (string.IsNullOrEmpty(actionType) || actionType == "None") return false;

            switch (actionType)
            {
                case "AcceptQuest":
                    if (!string.IsNullOrEmpty(param)) QuestManager.AcceptQuest(param);
                    return false;

                case "CompleteQuest":
                    if (!string.IsNullOrEmpty(param)) QuestManager.CompleteQuest(param);
                    return false;

                case "SetFlag":
                    if (!string.IsNullOrEmpty(param))
                    {
                        UnifiedSaveManager.SetWorldFlag(param, "1");
                        UnifiedSaveManager.AutoSave();
                    }
                    return false;

                case "GiveItem":
                    GrantDialogueItem(param);
                    return false;

                case "OpenAlchemy":
                    pendingOpenAfterClose = "Alchemy";
                    return true;

                case "OpenUpgrade":
                    pendingOpenAfterClose = "SkillUpgrade";
                    return true;

                case "Close":
                    return true;

                default:
                    Debug.LogWarning($"[Dialogue] 未识别的对话动作：{actionType}({param})");
                    return false;
            }
        }

        static void GrantDialogueItem(string param)
        {
            if (string.IsNullOrEmpty(param)) return;
            int itemId;
            int count = 1;
            int colon = param.IndexOf(':');
            if (colon > 0)
            {
                if (!int.TryParse(param.Substring(0, colon), out itemId)) return;
                int.TryParse(param.Substring(colon + 1), out count);
                count = Mathf.Max(1, count);
            }
            else if (!int.TryParse(param, out itemId))
            {
                return;
            }

            if (Inventory.Add(itemId, count))
            {
                Sfx.Unlock();
                Toast.Show($"获赠 {ItemDb.NameOf(itemId)} ×{count}", 2.0f);
            }
        }

        /// <summary>进入/退出预留的自由交谈输入态（仅当注册了支持 FreeChat 的 INpcBrain 时生效）。</summary>
        public void SetFreeChatMode(bool enabled)
        {
            if (enabled && !NpcBrainRegistry.IsFreeChatAvailable) return;
            IsFreeChatMode = enabled;
            if (!enabled)
            {
                IsWaitingFreeChatReply = false;
                FreeChatReplyOverride = null;
            }
        }

        /// <summary>发送自由交谈消息给已注册的 INpcBrain（未来接入云端/本地大模型时零修改 UI 即可生效）。</summary>
        public void SubmitFreeChatMessage(string playerMessage)
        {
            if (!NpcBrainRegistry.IsFreeChatAvailable || IsWaitingFreeChatReply) return;
            if (string.IsNullOrWhiteSpace(playerMessage) || currentNpc == null) return;

            IsWaitingFreeChatReply = true;
            var ctx = NpcContextSnapshot.Capture(currentNpc.id);
            NpcBrainRegistry.ActiveBrain.RequestFreeChat(ctx, playerMessage.Trim(), resp =>
            {
                IsWaitingFreeChatReply = false;
                if (resp == null || !IsOpen) return;

                FreeChatReplyOverride = string.IsNullOrEmpty(resp.replyText) ? "……" : resp.replyText;
                if (currentNpc != null)
                {
                    if (resp.trustDelta != 0)
                        UnifiedSaveManager.AdjustNpcTrust(currentNpc.id, Mathf.Clamp(resp.trustDelta, -10, 10));
                    if (resp.aweDelta != 0)
                        UnifiedSaveManager.AdjustNpcAwe(currentNpc.id, Mathf.Clamp(resp.aweDelta, -10, 10));
                    if (!string.IsNullOrEmpty(resp.newMood))
                        UnifiedSaveManager.SetNpcMood(currentNpc.id, resp.newMood);
                }
            });
        }

        public void EndDialogue()
        {
            if (currentNode == null && currentTree == null) return;
            VoiceDirector.Instance?.StopDialogue();
            string deferred = pendingOpenAfterClose;
            pendingOpenAfterClose = null;
            IsFreeChatMode = false;
            IsWaitingFreeChatReply = false;
            FreeChatReplyOverride = null;
            currentTree = null;
            currentNode = null;
            currentNpc = null;
            visibleChoices.Clear();
            InkGoldUI.NotifyModalClosed(0.20f);

            if (deferred == "Alchemy")
                Alchemy.OpenRemoteStation();
            else if (deferred == "SkillUpgrade")
                FindObjectOfType<SkillHUD>()?.Open();
        }
    }
}
