using System;
using System.Collections.Generic;
using UnityEngine;
using Zaomeng.Systems.Dialogue;
using Zaomeng.Systems.Map;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.NpcMind
{
    public enum NpcThoughtTrigger
    {
        Idle,
        PlayerApproach,
        CombatNearby,
        CombatEnded,
        WorldEvent
    }

    /// <summary>
    /// NPC 当前心智与世界上下文快照：
    /// 既供本地 RuleBasedNpcBrain 使用，也为未来接入云端/本地大模型自由对话提供完整标准化 Prompt 上下文。
    /// </summary>
    [Serializable]
    public sealed class NpcContextSnapshot
    {
        public string npcId;
        public string npcName;
        public string npcTitle;
        public string appearanceHint;
        public string personality;
        public string currentZoneId;
        public string currentZoneName;
        public string worldEra;
        public int trust;
        public int awe;
        public string mood;
        public int talkCount;
        public int playerLevel;
        public bool hasCloudSomersault;
        public int skyBookPagesOwned;
        public bool combatNearby;
        public List<string> rememberedEvents = new List<string>();

        public static NpcContextSnapshot Capture(string npcId, bool combatNearby = false)
        {
            var npcDef = DialogueCatalog.GetNpc(npcId);
            var profile = NpcMindCatalog.Get(npcId);
            var rec = UnifiedSaveManager.GetOrCreateNpcMind(npcId);
            var tier = WorldMapRegistry.GetCurrentNineHeavenTier();

            var snap = new NpcContextSnapshot
            {
                npcId = npcId ?? "",
                npcName = npcDef != null ? npcDef.name : npcId,
                npcTitle = npcDef != null ? npcDef.title : "",
                appearanceHint = npcDef != null ? npcDef.appearanceHint : "",
                personality = profile != null ? profile.personality : "Scholarly",
                currentZoneId = tier != null ? tier.zoneId : "",
                currentZoneName = tier != null ? tier.displayName : "九重天",
                worldEra = UnifiedSaveManager.Current.location.worldEra,
                trust = rec.trust,
                awe = rec.awe,
                mood = rec.mood,
                talkCount = rec.talkCount,
                playerLevel = Progress.Level,
                hasCloudSomersault = UnifiedSaveManager.HasAbility("cloudSomersault"),
                skyBookPagesOwned = Inventory.CountByTag("TAG_SKYBOOK_PAGE"),
                combatNearby = combatNearby
            };

            if (rec.rememberedEvents != null)
                snap.rememberedEvents.AddRange(rec.rememberedEvents);
            return snap;
        }
    }

    /// <summary>
    /// 预留给未来大模型自由聊天的结构化响应协议（严控权限，防止破坏任务与数值平衡）。
    /// </summary>
    [Serializable]
    public sealed class NpcFreeChatResponse
    {
        public bool success;
        public string replyText;
        public string newMood;
        public int trustDelta;
        public int aweDelta;
        public string intentTag;        // None / HintSecret / GiveSmallGift / Refuse
        public string intentParam;
        public string errorMessage;
    }

    /// <summary>
    /// NPC 意志核心接口：
    /// - 当前默认使用 RuleBasedNpcBrain（纯 C# 规则 + 记忆 + 性格，0 显存 0 延迟离线运行）；
    /// - 后续接入大模型自由对话时，只需实现本接口并通过 NpcBrainRegistry.RegisterFreeChatBrain 注册，零侵入升级。
    /// </summary>
    public interface INpcBrain
    {
        bool SupportsFreeChat { get; }
        string EvaluateAmbientThought(NpcContextSnapshot context, NpcThoughtTrigger trigger, out string nextMood);
        void RequestFreeChat(NpcContextSnapshot context, string playerMessage, Action<NpcFreeChatResponse> onComplete);
    }

    /// <summary>
    /// 全局 NPC 大脑注册中心。
    /// </summary>
    public static class NpcBrainRegistry
    {
        static readonly RuleBasedNpcBrain defaultBrain = new RuleBasedNpcBrain();
        static INpcBrain freeChatBrain;

        public static INpcBrain ActiveBrain => freeChatBrain ?? defaultBrain;
        public static bool IsFreeChatAvailable => freeChatBrain != null && freeChatBrain.SupportsFreeChat;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            freeChatBrain = null;
        }

        public static void RegisterFreeChatBrain(INpcBrain brain)
        {
            freeChatBrain = brain;
        }

        public static void ClearFreeChatBrain()
        {
            freeChatBrain = null;
        }
    }

    /// <summary>
    /// 纯 C# 规则与记忆驱动的 NPC 意志实现（完全离线、零第三方依赖、稳 60 帧）。
    /// </summary>
    public sealed class RuleBasedNpcBrain : INpcBrain
    {
        readonly Dictionary<string, int> lineCursors = new Dictionary<string, int>();

        public bool SupportsFreeChat => false;

        public string EvaluateAmbientThought(NpcContextSnapshot context, NpcThoughtTrigger trigger, out string nextMood)
        {
            nextMood = context != null && !string.IsNullOrEmpty(context.mood) ? context.mood : "Calm";
            if (context == null) return "";

            var profile = NpcMindCatalog.Get(context.npcId);
            if (profile == null) return "";

            // 1. 战斗中实时反应优先
            if (trigger == NpcThoughtTrigger.CombatNearby)
            {
                nextMood = profile.combatReaction == "Cower" ? "Afraid"
                         : (profile.combatReaction == "Guard" ? "Wary" : "Curious");
                return PickNextLine(context.npcId + "_combat", profile.combatLines);
            }

            // 2. 战后点评
            if (trigger == NpcThoughtTrigger.CombatEnded)
            {
                nextMood = "Impressed";
                return PickNextLine(context.npcId + "_post", profile.postCombatLines);
            }

            // 3. 玩家靠近或世界事件时，优先检查是否触发“记住玩家事迹”的专属记忆台词
            if ((trigger == NpcThoughtTrigger.PlayerApproach || trigger == NpcThoughtTrigger.WorldEvent)
                && profile.memoryReactions != null && profile.memoryReactions.Length > 0)
            {
                NpcMemoryReactionDef best = null;
                for (int i = 0; i < profile.memoryReactions.Length; i++)
                {
                    var mr = profile.memoryReactions[i];
                    if (mr == null || string.IsNullOrEmpty(mr.memoryOrFlagKey) || string.IsNullOrEmpty(mr.line))
                        continue;

                    string spokenKey = "spoken_" + context.npcId + "_" + mr.memoryOrFlagKey;
                    if (UnifiedSaveManager.HasNpcMemory(context.npcId, spokenKey)) continue;

                    bool matched = UnifiedSaveManager.HasNpcMemory(context.npcId, mr.memoryOrFlagKey)
                                || UnifiedSaveManager.HasWorldFlag(mr.memoryOrFlagKey)
                                || UnifiedSaveManager.IsMechanismTriggered(mr.memoryOrFlagKey)
                                || UnifiedSaveManager.IsWaypointUnlocked(mr.memoryOrFlagKey);
                    if (!matched) continue;

                    if (best == null || mr.priority > best.priority)
                        best = mr;
                }

                if (best != null)
                {
                    UnifiedSaveManager.AddNpcMemory(context.npcId, "spoken_" + context.npcId + "_" + best.memoryOrFlagKey);
                    if (!string.IsNullOrEmpty(best.mood)) nextMood = best.mood;
                    return best.line;
                }
            }

            // 4. 玩家靠近时按信任度区分招呼态度
            if (trigger == NpcThoughtTrigger.PlayerApproach)
            {
                if (context.trust >= 15 && profile.approachHighTrustLines != null && profile.approachHighTrustLines.Length > 0)
                {
                    nextMood = "Friendly";
                    return PickNextLine(context.npcId + "_hi", profile.approachHighTrustLines);
                }
                if (profile.approachLowTrustLines != null && profile.approachLowTrustLines.Length > 0)
                {
                    nextMood = context.awe >= 30 ? "Impressed" : "Curious";
                    return PickNextLine(context.npcId + "_lo", profile.approachLowTrustLines);
                }
            }

            // 5. 平时自言自语
            nextMood = "Calm";
            return PickNextLine(context.npcId + "_idle", profile.idleLines);
        }

        public void RequestFreeChat(NpcContextSnapshot context, string playerMessage, Action<NpcFreeChatResponse> onComplete)
        {
            onComplete?.Invoke(new NpcFreeChatResponse
            {
                success = false,
                replyText = "山风呼啸，此地暂未连通灵犀传音（未挂载 AI 自由对话提供者）。",
                newMood = context != null ? context.mood : "Calm",
                intentTag = "None",
                errorMessage = "FreeChat provider not registered"
            });
        }

        string PickNextLine(string cursorKey, string[] lines)
        {
            if (lines == null || lines.Length == 0) return "";
            lineCursors.TryGetValue(cursorKey, out int idx);
            string chosen = lines[idx % lines.Length];
            lineCursors[cursorKey] = (idx + 1) % lines.Length;
            return chosen;
        }
    }
}
