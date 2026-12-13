using System;
using UnityEngine;

namespace Zaomeng
{
    /// <summary>
    /// 《忆西游》神通修行分支节点枚举（仿黑神话多层修行脉络：根基 → 双分支 → 绝学）。
    /// 全部使用枚举索引数组读写，热路径 O(1) 零 GC。
    /// </summary>
    public enum SpellTalentId
    {
        None = 0,

        // ── 1. 六脉主招专属化境绝学（6 枚，前置主招 Lv.1 及以上）──
        MainDashApex = 1,       // 缩地神行 · 踏焰回气
        MainEyeApex = 2,        // 火眼金睛 · 灼目破韧
        MainStormApex = 3,      // 棒扫八荒 · 罡风护元
        MainCloneApex = 4,      // 身外身法 · 残影聚斗
        MainSlashApex = 5,      // 腾云九击 · 九霄碎甲
        MainCloudApex = 6,      // 筋斗云 · 破风疾返

        // ── 2. 西游奇术 · [Z] 定身法（4 节点）──
        ImmDuration = 7,        // 延息（根基 0/2）
        ImmShatter = 8,         // 碎金（分支甲 0/2）
        ImmQuick = 9,           // 瞬诀（分支乙 0/2）
        ImmFocus = 10,          // 借势破定（绝学 0/1）

        // ── 3. 西游奇术 · [X] 火眼破妄（4 节点）──
        EyeSight = 11,          // 洞冥（根基 0/2）
        EyeBane = 12,           // 辨煞（分支甲 0/2）
        EyeFlow = 13,           // 明心（分支乙 0/2）
        EyePierce = 14,         // 真瞳诛心（绝学 0/1）

        // ── 4. 西游奇术 · [T] 铜头铁臂（4 节点）──
        IronWindow = 15,        // 铸锋（根基 0/2）
        IronRefund = 16,        // 回澜（分支甲 0/2）
        IronShatter = 17,       // 震甲（分支乙 0/2）
        IronFocus = 18,         // 金石反噬（绝学 0/1）

        // ── 5. 西游奇术 · [H] 安身法（4 节点）──
        SafeSanctuary = 19,     // 广厦（根基 0/2）
        SafeMend = 20,          // 甘露（分支甲 0/2）
        SafeWard = 21,          // 金刚壁（分支乙 0/2）
        SafeEmber = 22,         // 护灵聚斗（绝学 0/1）

        // ── 6. 西游奇术 · [C] 筋斗御云（4 节点）──
        CloudEndure = 23,       // 御风（根基 0/2）
        CloudSwift = 24,        // 逐电（分支甲 0/2）
        CloudSlam = 25,         // 坠星（分支乙 0/2）
        CloudOpener = 26,       // 踏云破阵（绝学 0/1）

        // ── 7. 如意棍法 · 一重 微澜展势（4 节点）──
        RuyiCharge = 27,        // 行云蓄势（根基 0/2）
        RuyiDodge = 28,         // 识破生锋（分支甲 0/2）
        RuyiTier1 = 29,         // 疾点破招（分支乙 0/2）
        RuyiSwiftRelease = 30,  // 瞬澜切手（绝学 0/1）

        // ── 8. 如意棍法 · 二重 惊涛旋扫（4 节点）──
        RuyiSweepRange = 31,    // 长棒展威（根基 0/2）
        RuyiSweepDmg = 32,      // 千钧横扫（分支甲 0/2）
        RuyiSweepPoise = 33,    // 断岳削韧（分支乙 0/2）
        RuyiSweepSustain = 34,  // 卷涛吸元（绝学 0/1）

        // ── 9. 如意棍法 · 三重 破霄擎天（4 节点）──
        RuyiApexDmg = 35,       // 擎天裂穹（根基 0/2）
        RuyiApexPoise = 36,     // 碎甲震岳（分支甲 0/2）
        RuyiExecBonus = 37,     // 伏魔处决（分支乙 0/2）
        RuyiApexEcho = 38,      // 余震回响（绝学 0/1）

        Count = 39
    }

    public sealed class SpellTalentDef
    {
        public SpellTalentId id;
        public string seal;
        public string name;
        public string tag;          // "根基" / "分支 · 攻" / "分支 · 辅" / "化境绝学"
        public string desc;
        public int maxRank;
        public int costRank1;
        public int costRank2;
        public SpellTalentId prereqA;
        public SpellTalentId prereqB; // 若 prereqB != None，则满足 prereqA 或 prereqB 其一即可（黑神话菱形合流）
        public SkillId requiredMainSkill; // 仅用于六脉主招化境绝学（需主招 Lv >= 1）
    }

    /// <summary>
    /// 《忆西游》神通修行脉络目录与存档管理：
    /// - 共 38 枚真实生效的修行分支节点（叠加 6 门主招 Lv.0..5 与 12 枚法诀，构成 56 节点完整修行网）；
    /// - 消耗灵蕴逐重修行，支持随时「免费重置洗点」全额返还灵蕴。
    /// </summary>
    public static class SpellTalentCatalog
    {
        const string PrefPrefix = "zm_tal_r_";

        static readonly int[] ranks = new int[(int)SpellTalentId.Count];
        static readonly SpellTalentDef[] byId = new SpellTalentDef[(int)SpellTalentId.Count];
        static bool loaded;

        public static event Action Changed;

        public static readonly SpellTalentDef[] All =
        {
            // ── 六脉主招专属化境绝学 ──
            Def(SpellTalentId.MainDashApex, "焰", "踏焰回气", "化境绝学",
                "施展缩地神行瞬间额外灌注 +35 点如意斗意并回复 12 点气血，疾闪破阵亦能续势。",
                1, 150, 0, SpellTalentId.None, SpellTalentId.None, SkillId.FlameDash),
            Def(SpellTalentId.MainEyeApex, "灼", "灼目破韧", "化境绝学",
                "火眼金睛真芒威力额外 +22%，施展时同步凝聚 +45 点如意斗意，专克远程与浮空妖物。",
                1, 160, 0, SpellTalentId.None, SpellTalentId.None, SkillId.EyeBeam),
            Def(SpellTalentId.MainStormApex, "罡", "罡风护元", "化境绝学",
                "棒扫八荒威力额外 +18%，旋棒起势瞬间回复 16 点气血并灌注 +40 点如意斗意。",
                1, 155, 0, SpellTalentId.None, SpellTalentId.None, SkillId.FlameStorm),
            Def(SpellTalentId.MainCloneApex, "聚", "残影聚斗", "化境绝学",
                "身外身法分身合击威力额外 +20%，拔毛化影瞬间汇聚 +55 点如意斗意。",
                1, 170, 0, SpellTalentId.None, SpellTalentId.None, SkillId.SeventyTwo),
            Def(SpellTalentId.MainSlashApex, "裂", "九霄碎甲", "化境绝学",
                "腾云九击终式威力额外 +28%，跃空起招同步灌注 +70 点如意斗意，破阵摧坚无往不利。",
                1, 200, 0, SpellTalentId.None, SpellTalentId.None, SkillId.FireDemonSlash),
            Def(SpellTalentId.MainCloudApex, "返", "破风疾返", "化境绝学",
                "筋斗云战技威力额外 +18%，穿阵瞬间返还 10 点法力并灌注 +35 点如意斗意。",
                1, 150, 0, SpellTalentId.None, SpellTalentId.None, SkillId.CloudSomersault),

            // ── [Z] 定身法（4 节点）──
            Def(SpellTalentId.ImmDuration, "延", "延息", "根基修行",
                "稳固金篆禁锢之力：定身持续时间每重 +0.55 秒（对小怪、秘境异兽与妖王全部生效）。",
                2, 60, 100),
            Def(SpellTalentId.ImmShatter, "碎", "碎金", "分支 · 破定",
                "强化破定爆裂威能：重击破定触发的额外碎金真伤由 55% 提升至 75% / 95%。",
                2, 80, 130, SpellTalentId.ImmDuration),
            Def(SpellTalentId.ImmQuick, "瞬", "瞬诀", "分支 · 调息",
                "简化指诀结印周转：定身法调息冷却每重缩短 1.5 秒，法力消耗每重减少 3 点。",
                2, 80, 130, SpellTalentId.ImmDuration),
            Def(SpellTalentId.ImmFocus, "势", "借势破定", "化境绝学",
                "触发破定碎金瞬间，立即为金箍棒灌注 +80 点如意斗意，并额外削减目标 28 点韧性！",
                1, 180, 0, SpellTalentId.ImmShatter, SpellTalentId.ImmQuick),

            // ── [X] 火眼破妄（4 节点）──
            Def(SpellTalentId.EyeSight, "冥", "洞冥", "根基修行",
                "拓宽炉火真瞳视野：火眼破妄持续时间每重 +3.0 秒，勘隐感应半径每重 +12 米。",
                2, 50, 90),
            Def(SpellTalentId.EyeBane, "煞", "辨煞", "分支 · 破绽",
                "洞悉妖邪气门弱点：火眼开启期间，全神通与如意重击伤害每重额外 +8%（最高 +16%）。",
                2, 75, 125, SpellTalentId.EyeSight),
            Def(SpellTalentId.EyeFlow, "明", "明心", "分支 · 调息",
                "凝神内敛减少损耗：火眼破妄冷却每重缩短 2.0 秒，开启法力消耗每重减少 3 点。",
                2, 75, 125, SpellTalentId.EyeSight),
            Def(SpellTalentId.EyePierce, "诛", "真瞳诛心", "化境绝学",
                "火眼破妄开启期间，每秒自动回复 3 点法力并凝聚 8 点如意斗意，未出棍已先蓄势。",
                1, 170, 0, SpellTalentId.EyeBane, SpellTalentId.EyeFlow),

            // ── [T] 铜头铁臂（4 节点）──
            Def(SpellTalentId.IronWindow, "铸", "铸锋", "根基修行",
                "凝练金石锻铁架势：弹反判定窗口每重延长 +0.12 秒（最高 0.89 秒），冷却每重缩短 1.0 秒。",
                2, 60, 100),
            Def(SpellTalentId.IronRefund, "澜", "回澜", "分支 · 复元",
                "完美弹反震荡回元：弹反成功额外返还 10 / 20 点法力，并立即回复 18 / 36 点气血。",
                2, 80, 130, SpellTalentId.IronWindow),
            Def(SpellTalentId.IronShatter, "震", "震甲", "分支 · 破防",
                "以刚克刚重挫敌势：弹反令敌将破防时长每重 +0.6 秒，额外施加 22 / 44 点反震削韧。",
                2, 80, 130, SpellTalentId.IronWindow),
            Def(SpellTalentId.IronFocus, "噬", "金石反噬", "化境绝学",
                "完美弹反成功瞬间直接灌注 +100 点如意斗意（立满一境），顺势蓄力重击一棍反杀！",
                1, 180, 0, SpellTalentId.IronRefund, SpellTalentId.IronShatter),

            // ── [H] 安身法（4 节点）──
            Def(SpellTalentId.SafeSanctuary, "广", "广厦", "根基修行",
                "拓展枯金火脉禁域：安身法半径每重扩大 +0.7 米，持续时长每重延长 +2.0 秒。",
                2, 60, 100),
            Def(SpellTalentId.SafeMend, "露", "甘露", "分支 · 滋养",
                "深培香岚灵气循环：立于安身圈内时，每秒气血与法力回复速率每重 +35%。",
                2, 80, 130, SpellTalentId.SafeSanctuary),
            Def(SpellTalentId.SafeWard, "壁", "金刚壁", "分支 · 护体",
                "火脉护体卸去来锋：圈内所受伤害减免每重额外 +8%（最高 41%），冷却每重缩短 2.0 秒。",
                2, 80, 130, SpellTalentId.SafeSanctuary),
            Def(SpellTalentId.SafeEmber, "聚", "护灵聚斗", "化境绝学",
                "立于安身禁域内每秒自动汇聚 +22 点如意斗意，固守阵地片刻即可蓄满破霄三境！",
                1, 180, 0, SpellTalentId.SafeMend, SpellTalentId.SafeWard),

            // ── [C] 筋斗御云（4 节点）──
            Def(SpellTalentId.CloudEndure, "风", "御风", "根基修行",
                "借昆仑罡风行云省力：巡航与疾掠时的云力消耗每重降低 18%。",
                2, 50, 90),
            Def(SpellTalentId.CloudSwift, "电", "逐电", "分支 · 疾掠",
                "提振踏云破风之速：筋斗云巡航与疾掠速度每重额外提升 +15%。",
                2, 70, 115, SpellTalentId.CloudEndure),
            Def(SpellTalentId.CloudSlam, "星", "坠星", "分支 · 震地",
                "强化高空「落云震地」威势：砸地伤害每重 +25%，冲击波半径每重 +1.2 米。",
                2, 75, 120, SpellTalentId.CloudEndure),
            Def(SpellTalentId.CloudOpener, "阵", "踏云破阵", "化境绝学",
                "落云震地命中妖邪后立即获得 +90 点如意斗意并施加 35 点范围削韧，空降开战即入佳境！",
                1, 160, 0, SpellTalentId.CloudSwift, SpellTalentId.CloudSlam),

            // ── 如意棍法 · 一重 微澜展势（4 节点）──
            Def(SpellTalentId.RuyiCharge, "蓄", "行云蓄势", "根基修行",
                "通畅轻重连招气脉：长按右键蓄力与战斗获取如意斗意的速率每重 +22%。",
                2, 60, 100),
            Def(SpellTalentId.RuyiDodge, "锋", "识破生锋", "分支 · 闪身",
                "精进闪身「识破」造诣：触发识破额外获得 +25 / +50 点斗意，并回复 10 / 20 点法力。",
                2, 80, 130, SpellTalentId.RuyiCharge),
            Def(SpellTalentId.RuyiTier1, "点", "疾点破招", "分支 · 突刺",
                "凝练一重微澜突刺劲力：一重重击伤害与削韧每重额外 +15%。",
                2, 80, 130, SpellTalentId.RuyiCharge),
            Def(SpellTalentId.RuyiSwiftRelease, "澜", "瞬澜切手", "化境绝学",
                "缩短一重微澜最短蓄力触发时间，且释放一重重击后立即返还 30 点斗意，畅爽高频切手！",
                1, 170, 0, SpellTalentId.RuyiDodge, SpellTalentId.RuyiTier1),

            // ── 如意棍法 · 二重 惊涛旋扫（4 节点）──
            Def(SpellTalentId.RuyiSweepRange, "展", "长棒展威", "根基修行",
                "放长二重惊涛横扫轨迹：旋扫判定半径每重 +0.75 米，群战压制覆盖更广。",
                2, 70, 115),
            Def(SpellTalentId.RuyiSweepDmg, "钧", "千钧横扫", "分支 · 刚猛",
                "加重旋棒离心力道：二重惊涛旋扫伤害每重额外 +16%。",
                2, 90, 140, SpellTalentId.RuyiSweepRange),
            Def(SpellTalentId.RuyiSweepPoise, "岳", "断岳削韧", "分支 · 破势",
                "专注震散敌群架势：二重惊涛旋扫削韧每重额外 +22%。",
                2, 90, 140, SpellTalentId.RuyiSweepRange),
            Def(SpellTalentId.RuyiSweepSustain, "吸", "卷涛吸元", "化境绝学",
                "二重惊涛每命中一名妖邪，立即回复 10 点气血与 8 点法力，以战养战越斗越勇！",
                1, 190, 0, SpellTalentId.RuyiSweepDmg, SpellTalentId.RuyiSweepPoise),

            // ── 如意棍法 · 三重 破霄擎天（4 节点）──
            Def(SpellTalentId.RuyiApexDmg, "穹", "擎天裂穹", "根基修行",
                "催动定海神针万钧之重：三重破霄「擎天如意击」伤害每重额外 +18%。",
                2, 90, 150),
            Def(SpellTalentId.RuyiApexPoise, "甲", "碎甲震岳", "分支 · 破防",
                "倾力轰穿妖王护体金身：三重破霄削韧每重额外 +25%，更易一棍震跪 Boss。",
                2, 95, 155, SpellTalentId.RuyiApexDmg),
            Def(SpellTalentId.RuyiExecBonus, "伏", "伏魔处决", "分支 · 终结",
                "强化 [G] 破防处决威势：处决伤害每重 +20%，处决成功后额外回复 25 / 50 点气血。",
                2, 95, 155, SpellTalentId.RuyiApexDmg),
            Def(SpellTalentId.RuyiApexEcho, "响", "余震回响", "化境绝学",
                "施展三重破霄擎天击后不再清空全部斗意，自动保留 75 点余韵斗意，攻势连绵不绝！",
                1, 220, 0, SpellTalentId.RuyiApexPoise, SpellTalentId.RuyiExecBonus),
        };

        static SpellTalentCatalog()
        {
            for (int i = 0; i < All.Length; i++)
            {
                var d = All[i];
                byId[(int)d.id] = d;
            }
        }

        static SpellTalentDef Def(SpellTalentId id, string seal, string name, string tag, string desc,
            int maxRank, int c1, int c2,
            SpellTalentId preA = SpellTalentId.None, SpellTalentId preB = SpellTalentId.None,
            SkillId reqMain = SkillId.None)
        {
            return new SpellTalentDef
            {
                id = id,
                seal = seal,
                name = name,
                tag = tag,
                desc = desc,
                maxRank = maxRank,
                costRank1 = c1,
                costRank2 = c2,
                prereqA = preA,
                prereqB = preB,
                requiredMainSkill = reqMain
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ResetRuntimeFlag()
        {
            loaded = false;
            Changed = null;
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            for (int i = 1; i < (int)SpellTalentId.Count; i++)
            {
                var def = byId[i];
                int maxR = def != null ? def.maxRank : 1;
                ranks[i] = Mathf.Clamp(PlayerPrefs.GetInt(PrefPrefix + i, 0), 0, maxR);
            }
        }

        public static SpellTalentDef Get(SpellTalentId id)
        {
            int idx = (int)id;
            return (idx > 0 && idx < byId.Length) ? byId[idx] : null;
        }

        /// <summary>O(1) 零 GC 读取修行重数（热路径 Update 可安全高频调用）。</summary>
        public static int Rank(SpellTalentId id)
        {
            if (!loaded) EnsureLoaded();
            int idx = (int)id;
            return (idx > 0 && idx < ranks.Length) ? ranks[idx] : 0;
        }

        public static bool Has(SpellTalentId id) => Rank(id) > 0;

        public static bool IsPrereqMet(SpellTalentId id)
        {
            var def = Get(id);
            if (def == null) return false;
            if (def.requiredMainSkill != SkillId.None)
            {
                if (!SkillProgress.IsUnlocked(def.requiredMainSkill)) return false;
                if (Progress.GetSkillLevel(def.requiredMainSkill) < 1) return false;
            }
            if (def.prereqA == SpellTalentId.None && def.prereqB == SpellTalentId.None) return true;
            if (def.prereqB != SpellTalentId.None)
                return Rank(def.prereqA) > 0 || Rank(def.prereqB) > 0;
            return Rank(def.prereqA) > 0;
        }

        public static int GetNextCost(SpellTalentId id)
        {
            var def = Get(id);
            if (def == null) return -1;
            int r = Rank(id);
            if (r >= def.maxRank) return -1;
            return r == 0 ? def.costRank1 : def.costRank2;
        }

        public static int GetInvestedEssenceTotal()
        {
            EnsureLoaded();
            int total = 0;
            for (int i = 0; i < All.Length; i++)
            {
                var d = All[i];
                int r = ranks[(int)d.id];
                if (r >= 1) total += d.costRank1;
                if (r >= 2) total += d.costRank2;
            }
            return total;
        }

        public static int GetTotalInvestedRanks()
        {
            EnsureLoaded();
            int sum = 0;
            for (int i = 1; i < ranks.Length; i++) sum += ranks[i];
            return sum;
        }

        public static bool TryUpgrade(SpellTalentId id, out string failReason)
        {
            EnsureLoaded();
            var def = Get(id);
            if (def == null) { failReason = "未知修行节点"; return false; }
            int r = ranks[(int)id];
            if (r >= def.maxRank) { failReason = "该节点已修至圆满"; return false; }
            if (!IsPrereqMet(id))
            {
                if (def.requiredMainSkill != SkillId.None)
                    failReason = $"需先将「{SkillBook.NameOf(def.requiredMainSkill)}」强化至 Lv.1 以上";
                else if (def.prereqB != SpellTalentId.None)
                    failReason = $"需先点亮「{Get(def.prereqA)?.name}」或「{Get(def.prereqB)?.name}」";
                else
                    failReason = $"需先点亮前置节点「{Get(def.prereqA)?.name}」";
                return false;
            }
            int cost = GetNextCost(id);
            if (!Progress.TrySpendEssence(cost))
            {
                failReason = $"灵蕴不足（尚需 {cost} 灵蕴）";
                return false;
            }

            ranks[(int)id] = r + 1;
            PlayerPrefs.SetInt(PrefPrefix + (int)id, ranks[(int)id]);
            PlayerPrefs.Save();
            Changed?.Invoke();
            failReason = null;
            return true;
        }

        /// <summary>免费重置洗点：清空所有分支节点投入，全额返还灵蕴（黑神话式零惩罚洗点）。</summary>
        public static int RefundAll()
        {
            EnsureLoaded();
            int refund = GetInvestedEssenceTotal();
            if (refund <= 0) return 0;

            for (int i = 1; i < ranks.Length; i++)
            {
                ranks[i] = 0;
                PlayerPrefs.SetInt(PrefPrefix + i, 0);
            }
            PlayerPrefs.Save();
            Progress.RefundEssenceDirect(refund);
            Changed?.Invoke();
            return refund;
        }

        public static SpellTalentId GetMainSkillApexTalent(SkillId skillId)
        {
            switch (skillId)
            {
                case SkillId.FlameDash: return SpellTalentId.MainDashApex;
                case SkillId.EyeBeam: return SpellTalentId.MainEyeApex;
                case SkillId.FlameStorm: return SpellTalentId.MainStormApex;
                case SkillId.SeventyTwo: return SpellTalentId.MainCloneApex;
                case SkillId.FireDemonSlash: return SpellTalentId.MainSlashApex;
                case SkillId.CloudSomersault: return SpellTalentId.MainCloudApex;
                default: return SpellTalentId.None;
            }
        }
    }
}
