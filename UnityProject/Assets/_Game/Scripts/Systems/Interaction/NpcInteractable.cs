using UnityEngine;
using UnityEngine.Events;
using Zaomeng.Systems.NpcMind;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Interaction
{
    /// <summary>
    /// 交互组件 1：NPC 对话交互（如 玄衡·昆仑守阶星官 npc_t1_warden）。
    /// 通过 InteractionManager.RequestNpcDialogue 解耦通知 DialogueManager 开启多分支对话。
    /// </summary>
    public sealed class NpcInteractable : WorldInteractableBase
    {
        [Header("NPC 身份")]
        [Tooltip("对齐 dialogues_nine_heaven.json 中的 npcs[].id，例如 npc_t1_warden")]
        public string npcId = "npc_t1_warden";
        public string npcTitle = "";
        public bool faceInteractorOnTalk = true;
        [Tooltip("启用自主心智与微行为（平时自言自语、感知战斗与玩家靠近、记住世界事件）")]
        public bool enableAutonomousMind = true;

        [Header("可选事件回调")]
        public UnityEvent onTalkStarted;

        public string ResolvedNpcId => string.IsNullOrEmpty(npcId) ? InteractableId : npcId;

        public override string DisplayName => string.IsNullOrEmpty(displayName) ? ResolvedNpcId : displayName;

        public override string PromptText
        {
            get
            {
                if (!string.IsNullOrEmpty(promptText)) return FormatCleanPrompt(promptText);
                string titleSuffix = string.IsNullOrEmpty(npcTitle) ? "" : $" · {npcTitle}";
                return $"对话 · {DisplayName}{titleSuffix}";
            }
        }

        protected override void Awake()
        {
            priority = Mathf.Max(priority, 10);
            base.Awake();
            if (string.IsNullOrEmpty(interactableId) && !string.IsNullOrEmpty(npcId))
                interactableId = npcId;

            if (enableAutonomousMind && GetComponent<NpcAutonomousAgent>() == null)
            {
                var agent = gameObject.AddComponent<NpcAutonomousAgent>();
                agent.npcId = ResolvedNpcId;
            }
        }

        protected override void OnInteract(GameObject interactor)
        {
            if (faceInteractorOnTalk && interactor != null)
            {
                Vector3 toPlayer = interactor.transform.position - transform.position;
                toPlayer.y = 0f;
                if (toPlayer.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
            }

            UnifiedSaveManager.MarkNpcInteracted(ResolvedNpcId);
            onTalkStarted?.Invoke();
            InteractionManager.RequestNpcDialogue(ResolvedNpcId, interactor);
        }
    }
}
