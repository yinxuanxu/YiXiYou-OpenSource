using System;
using UnityEngine;
using Zaomeng.Systems.AI;
using Zaomeng.Systems.Balance;
using Zaomeng.Systems.Quest;
using Zaomeng.Systems.Save;

namespace Zaomeng.Systems.Achievement
{
    public sealed class AchievementUnlockNotice
    {
        public string achievementId;
        public string title;
        public string subtitle;
        public int bonusEssence;
        public int bonusSpiritLight;
        public bool isGrand;
    }

    /// <summary>
    /// 九重天可选秘境彩蛋 Boss 与终局主线成就追踪器：
    /// - 监听 CombatEventBus.OnEnemyDefeated：即便玩家未提前接取支线，击败秘境异兽也立即结算成就、灵蕴与灵光，并同步完结对应 SQ_NH_OPT_* 任务；
    /// - 四秘境异兽全破后自动解锁总成就 ACH_NH_OPT_ALL_FOUR（昆仑四秘破，+400 灵蕴、+3 灵光）；
    /// - 持久化至 UnifiedSaveManager 世界旗标，同时供 QuestLogUI / WorldMapUI 读取「九重秘境异兽进度（x/4）」。
    /// </summary>
    public struct AchievementDisplayEntry
    {
        public string id;
        public string category;
        public string title;
        public string desc;
        public string reward;
        public bool unlocked;
        public bool isGrand;
    }

    public static class AchievementTracker
    {
        public const string AllFourAchievementId = "ACH_NH_OPT_ALL_FOUR";
        public const string AchUnderworldBoss = "ACH_UW_GATE_WARDEN";
        public const string AchSeeThroughMaster = "ACH_COMBAT_SEETHROUGH";
        public const string AchStaffSpinDeflect = "ACH_COMBAT_SPIN_DEFLECT";
        public const string AchPluckOfMany = "ACH_COMBAT_HAIR_CLONES";
        public const string AchGourdConnoisseur = "ACH_COMBAT_GOURD_BREW";
        public const string AchShrineSparVictory = "ACH_COMBAT_SPAR_VICTORY";
        public const string AchThreeStancesMaster = "ACH_COMBAT_THREE_STANCES";
        const string FlagPrefix = "ACH:";

        static readonly string[] CombatMasteryAchievementIds =
        {
            AchSeeThroughMaster,
            AchStaffSpinDeflect,
            AchPluckOfMany,
            AchGourdConnoisseur,
            AchShrineSparVictory,
            AchThreeStancesMaster
        };

        static readonly (string id, string title, string desc, string reward)[] CombatMasteryMeta =
        {
            (AchSeeThroughMaster, "破棍识破", "轻击切手完美识破敌击并霸体反劈", "+60 灵蕴"),
            (AchStaffSpinDeflect, "金箍弹矢", "施展移动棍花金光反弹敌方飞弹", "+60 灵蕴"),
            (AchPluckOfMany, "身外毫毛", "吹毫化出 91 骨金猴分身协同围殴", "+50 灵蕴"),
            (AchGourdConnoisseur, "仙酿泡珍", "于战阵中饮下调配泡酒物的仙酿葫芦", "+50 灵蕴"),
            (AchShrineSparVictory, "星官演武", "于土地庙演武试炼击败 3A 强敌", "+90 灵蕴"),
            (AchThreeStancesMaster, "三势通神", "实战贯通劈棍、立棍、戳棍三势绝技", "+80 灵蕴")
        };

        static readonly string[] FourOptionalAchievementIds =
        {
            "ACH_NH_OPT_TULOU",
            "ACH_NH_OPT_QINYUAN",
            "ACH_NH_OPT_BIFANG",
            "ACH_NH_OPT_KUI"
        };

        static bool initialized;

        public static event Action<AchievementUnlockNotice> AchievementUnlocked;
        public static event Action ProgressChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetStatics()
        {
            if (initialized)
                CombatEventBus.OnEnemyDefeated -= HandleEnemyDefeated;
            initialized = false;
            AchievementUnlocked = null;
            ProgressChanged = null;
        }

        public static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            NineHeavenBalanceCatalog.EnsureLoaded();
            BestiaryCatalog.EnsureLoaded();
            CombatEventBus.OnEnemyDefeated += HandleEnemyDefeated;

            // 若旧存档已击败第一幕鬼门锁魂判官，自动同步补发「破鬼门 · 镇魂归途」成就
            if (UnifiedSaveManager.HasWorldFlag("FLAG_UW_GATE_BOSS_DEFEATED") && !IsUnlocked(AchUnderworldBoss))
            {
                UnlockInternal(AchUnderworldBoss, "破鬼门 · 镇魂归途",
                    "于第一幕幽冥鬼门关击败镇关使「鬼门锁魂判官」", 0, 0, isGrand: true, suppressSave: true);
            }
        }

        public static bool IsUnlocked(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId)) return false;
            return UnifiedSaveManager.HasWorldFlag(FlagPrefix + achievementId)
                || UnifiedSaveManager.HasWorldFlag(achievementId);
        }

        public static void GetOptionalBossProgress(out int defeated, out int total)
        {
            NineHeavenBalanceCatalog.EnsureLoaded();
            defeated = 0;
            total = FourOptionalAchievementIds.Length;
            for (int i = 0; i < FourOptionalAchievementIds.Length; i++)
            {
                if (IsUnlocked(FourOptionalAchievementIds[i]))
                    defeated++;
            }
        }

        public static string FormatOptionalProgressBadge()
        {
            GetOptionalBossProgress(out int done, out int total);
            return $"九重秘境异兽  {done} / {total}";
        }

        public static int GetMonsterKillCount(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return 0;
            string raw = UnifiedSaveManager.GetWorldFlag("KILL:" + monsterId, "0");
            return int.TryParse(raw, out int v) ? v : 0;
        }

        static void RecordMonsterKill(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return;
            int next = GetMonsterKillCount(monsterId) + 1;
            UnifiedSaveManager.SetWorldFlag("KILL:" + monsterId, next.ToString());
        }

        static void HandleEnemyDefeated(string monsterId, string displayName, Vector3 pos, bool isBoss)
        {
            if (string.IsNullOrEmpty(monsterId)) return;
            ProcessMonsterDefeat(monsterId);
        }

        public static void GetCombatMasteryProgress(out int unlocked, out int total)
        {
            unlocked = 0;
            total = CombatMasteryAchievementIds.Length;
            for (int i = 0; i < CombatMasteryAchievementIds.Length; i++)
            {
                if (IsUnlocked(CombatMasteryAchievementIds[i]))
                    unlocked++;
            }
        }

        /// <summary>返回全游 12 项功业成就（6 项秘境异兽与终局主线 + 6 项战斗专精），供 V3.1 统一中枢成就志零 GC 复用列表展示。</summary>
        public static void FillAllDisplayEntries(System.Collections.Generic.List<AchievementDisplayEntry> buffer)
        {
            if (buffer == null) return;
            EnsureInitialized();
            buffer.Clear();

            var balList = NineHeavenBalanceCatalog.OptionalBossAchievements;
            for (int i = 0; i < balList.Count; i++)
            {
                var a = balList[i];
                if (a == null) continue;
                bool isGrand = a.achievementId == AllFourAchievementId;
                buffer.Add(new AchievementDisplayEntry
                {
                    id = a.achievementId,
                    category = isGrand ? "总成" : "秘境",
                    title = string.IsNullOrEmpty(a.title) ? a.achievementId : a.title,
                    desc = string.IsNullOrEmpty(a.rewardDesc) ? "讨伐九重天秘境异兽" : a.rewardDesc,
                    reward = a.bonusSpiritLight > 0 ? $"+{a.bonusEssence} 灵蕴 · +{a.bonusSpiritLight} 灵光" : $"+{a.bonusEssence} 灵蕴",
                    unlocked = IsUnlocked(a.achievementId),
                    isGrand = isGrand
                });
            }

            // 第一幕守关 Boss 鬼门锁魂判官成就
            buffer.Add(new AchievementDisplayEntry
            {
                id = AchUnderworldBoss,
                category = "序幕",
                title = "破鬼门 · 镇魂归途",
                desc = "于第一幕幽冥鬼门关击败镇关使「鬼门锁魂判官」",
                reward = "+280 灵蕴 · +1 灵光",
                unlocked = IsUnlocked(AchUnderworldBoss),
                isGrand = true
            });

            // 终局主线巨灵神成就
            buffer.Add(new AchievementDisplayEntry
            {
                id = "ACH_NH_MAIN_JULINGSHEN",
                category = "主线",
                title = "踏破南天门",
                desc = "于第九重南天门云崖击败先锋巨灵神",
                reward = "通关秘录 · 至尊神珍",
                unlocked = IsUnlocked("ACH_NH_MAIN_JULINGSHEN"),
                isGrand = true
            });

            // 6 项《黑神话》级战斗专精成就
            for (int i = 0; i < CombatMasteryMeta.Length; i++)
            {
                var m = CombatMasteryMeta[i];
                buffer.Add(new AchievementDisplayEntry
                {
                    id = m.id,
                    category = "武艺",
                    title = m.title,
                    desc = m.desc,
                    reward = m.reward,
                    unlocked = IsUnlocked(m.id),
                    isGrand = m.id == AchThreeStancesMaster
                });
            }
        }

        public static void GetTotalProgress(out int unlocked, out int total)
        {
            EnsureInitialized();
            var balList = NineHeavenBalanceCatalog.OptionalBossAchievements;
            unlocked = 0;
            total = balList.Count + 2 + CombatMasteryMeta.Length;
            for (int i = 0; i < balList.Count; i++)
                if (balList[i] != null && IsUnlocked(balList[i].achievementId)) unlocked++;
            if (IsUnlocked(AchUnderworldBoss)) unlocked++;
            if (IsUnlocked("ACH_NH_MAIN_JULINGSHEN")) unlocked++;
            for (int i = 0; i < CombatMasteryMeta.Length; i++)
                if (IsUnlocked(CombatMasteryMeta[i].id)) unlocked++;
        }

        /// <summary>供战斗精通系统（切手识破 / 棍花弹矢 / 毫毛分身 / 葫芦泡酒 / 星官演武）直接解锁荣誉成就（幂等，自动弹成就横幅并存盘）。</summary>
        public static bool UnlockCombatMastery(string achievementId, string title, string subtitle, int bonusEssence = 60, bool isGrand = false)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(achievementId) || IsUnlocked(achievementId))
                return false;
            return UnlockInternal(achievementId, title, subtitle, bonusEssence, 0, isGrand, suppressSave: false);
        }

        /// <summary>供实机战斗或验机探针直接触发指定怪物的成就结算（幂等，重复调用不会重复发奖）。</summary>
        public static bool ProcessMonsterDefeat(string monsterId, bool suppressSave = false)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(monsterId)) return false;

            if (!suppressSave)
                RecordMonsterKill(monsterId);

            bool anyUnlocked = false;

            if (string.Equals(monsterId, "MON_UW_GATE_WARDEN", StringComparison.OrdinalIgnoreCase)
                || string.Equals(monsterId, "MON_UNDERWORLD_BOSS", StringComparison.OrdinalIgnoreCase))
            {
                UnifiedSaveManager.SetWorldFlag("FLAG_UW_GATE_BOSS_DEFEATED", "1");
                if (UnlockInternal(AchUnderworldBoss, "破鬼门 · 镇魂归途",
                    "于第一幕幽冥鬼门关击败镇关使「鬼门锁魂判官」", 280, 1, isGrand: true, suppressSave))
                {
                    anyUnlocked = true;
                }
                return anyUnlocked;
            }

            // 1. 检查 balance_nine_heaven.json 可选秘境成就表
            var balAch = NineHeavenBalanceCatalog.GetAchievementByMonster(monsterId);
            if (balAch != null)
            {
                if (UnlockInternal(balAch.achievementId, balAch.title, balAch.rewardDesc,
                    balAch.bonusEssence, balAch.bonusSpiritLight, false, suppressSave))
                {
                    anyUnlocked = true;
                }
                SyncOptionalQuestCompletion(monsterId);
                CheckAndUnlockAllFour(suppressSave);
                return anyUnlocked;
            }

            // 2. 检查 bestiary_nine_heaven.json 中的 ext.achievementId（例如巨灵神 ACH_NH_MAIN_JULINGSHEN）
            var mon = BestiaryCatalog.Get(monsterId);
            if (mon != null)
            {
                string achId = mon.GetExt("achievementId");
                if (!string.IsNullOrEmpty(achId))
                {
                    string title = mon.GetExt("achievementTitle", mon.name);
                    string desc = $"击败{mon.title} · {mon.name}";
                    if (UnlockInternal(achId, title, desc, 0, 0, mon.IsBoss, suppressSave))
                        anyUnlocked = true;
                }
            }

            return anyUnlocked;
        }

        static void CheckAndUnlockAllFour(bool suppressSave)
        {
            if (IsUnlocked(AllFourAchievementId)) return;
            GetOptionalBossProgress(out int done, out int total);
            if (done < total) return;

            var grand = NineHeavenBalanceCatalog.GetAchievement(AllFourAchievementId);
            string title = grand != null && !string.IsNullOrEmpty(grand.title) ? grand.title : "昆仑四秘破";
            string desc = grand != null && !string.IsNullOrEmpty(grand.rewardDesc)
                ? grand.rewardDesc
                : "集齐击败九重天全部 4 位秘境异兽彩蛋 Boss";
            int essence = grand != null ? grand.bonusEssence : 400;
            int spirit = grand != null ? grand.bonusSpiritLight : 3;

            UnlockInternal(AllFourAchievementId, title, desc, essence, spirit, true, suppressSave);
        }

        static bool UnlockInternal(string achievementId, string title, string subtitle,
            int bonusEssence, int bonusSpiritLight, bool isGrand, bool suppressSave)
        {
            if (string.IsNullOrEmpty(achievementId) || IsUnlocked(achievementId))
                return false;

            UnifiedSaveManager.SetWorldFlag(FlagPrefix + achievementId, "1");
            UnifiedSaveManager.SetWorldFlag(achievementId, "1");

            if (bonusEssence > 0)
                Progress.AddEssence(bonusEssence);

            if (bonusSpiritLight > 0)
            {
                UnifiedSaveManager.AddSpiritLight(bonusSpiritLight);
                Inventory.Add(401, bonusSpiritLight);
            }

            if (!suppressSave)
                UnifiedSaveManager.AutoSave();

            Sfx.Unlock();
            var notice = new AchievementUnlockNotice
            {
                achievementId = achievementId,
                title = string.IsNullOrEmpty(title) ? achievementId : title,
                subtitle = subtitle ?? "",
                bonusEssence = bonusEssence,
                bonusSpiritLight = bonusSpiritLight,
                isGrand = isGrand
            };
            AchievementUnlocked?.Invoke(notice);
            ProgressChanged?.Invoke();
            Debug.Log($"[Achievement] 解锁成就：{notice.title} ({achievementId}) 灵蕴+{bonusEssence} 灵光+{bonusSpiritLight}");
            return true;
        }

        static void SyncOptionalQuestCompletion(string monsterId)
        {
            if (string.IsNullOrEmpty(monsterId)) return;
            QuestManager.EnsureInitialized();
            var all = QuestCatalog.All;
            for (int i = 0; i < all.Count; i++)
            {
                var q = all[i];
                if (q == null || string.IsNullOrEmpty(q.id)) continue;
                if (!q.id.StartsWith("SQ_NH_OPT_", StringComparison.OrdinalIgnoreCase)) continue;
                if (QuestManager.GetState(q.id) == QuestProgressState.Completed) continue;

                bool matches = false;
                if (q.objectives != null)
                {
                    for (int j = 0; j < q.objectives.Length; j++)
                    {
                        var o = q.objectives[j];
                        if (o != null && o.targetId == monsterId)
                        {
                            matches = true;
                            break;
                        }
                    }
                }
                if (!matches) continue;

                // 即便玩家此前从未接取该秘境支线，也自动静默承接并立刻完结
                if (QuestManager.GetState(q.id) == QuestProgressState.NotStarted)
                    QuestManager.AcceptQuest(q.id, silent: true);
                QuestManager.CompleteQuest(q.id);
            }
        }
    }
}
