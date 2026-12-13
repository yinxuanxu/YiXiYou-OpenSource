using System.Collections.Generic;
using UnityEngine;

namespace Zaomeng
{
    public enum ItemType { Consumable, Weapon, Armor, Charm, Material, Helm, Bracer, Boots, KeyItem, Collectible }

    public class ItemSetDef
    {
        public string id;
        public string name;
        public string twoPieceTitle;
        public string twoPieceDesc;
        public string fourPieceTitle;
        public string fourPieceDesc;
        public float twoPieceAtkPct;
        public float twoPieceCritBonus;
        public float twoPieceMpFlat;
        public float twoPieceHpFlat;
        public float fourPieceAtkPct;
        public float fourPieceCritBonus;
        public float fourPieceHpFlat;
    }

    public class ItemDef
    {
        public int id;
        public string name;
        public ItemType type;
        public string desc;
        public int heal;        // 回血
        public int mana;        // 回蓝
        public float atkPct;    // 攻击加成（百分比）
        public float hpFlat;    // 生命上限加成
        public float mpFlat;    // 法力上限加成
        public float critBonus; // 暴击率加成（如 0.05f = +5%）
        public Color color;
        public bool stackable;
        public string tag;      // 可选分类标签（如 TAG_SKYBOOK_PAGE）

        // ---- 六套逐阶进阶、套装与隐藏秘境异兽特殊遗珍 ----
        public int baseRarity;           // 0=凡品, 1=精良, 2=仙品, 3=神珍
        public int evolveToId;           // 灵材淬炼后可进阶为更高阶外观与品质的装备 ID（0=封顶，严格逐阶升品绝不跳阶）
        public int evolveMinTier;        // 解锁该阶淬炼所需到达的九重天最低重位（如 2=第二重, 5=第五重, 7=第七重, 9=第九重, 10=后续东海/天庭章）
        public int evolveMatId;          // 进阶所需九重天灵材 ID
        public int evolveMatCount;       // 所需灵材数量
        public int evolveEssenceCost;    // 所需灵蕴
        public string setId;             // 所属套装 ID（空=散件）
        public string specialEffectId;   // 运行时特效标识（由 RelicSetEffectController 驱动）
        public string specialEffectName; // 特殊词条名
        public string specialEffectDesc; // 特殊词条说明
        public string dropSource;        // 掉落/获取出处（用于行囊手记与人物鉴赏）
    }

    /// <summary>
    /// 六大完整套装 × 六槽 = 36 件成体系装备进阶谱系（与 wukong_v4_realism 写实定稿 1:1 对齐，
    /// 凡品素发起步 → 第 2 至第 6 套统一大圣开放顶凤翅双翎冠谱系，材质与威仪逐阶攀升）：
    /// 1. 凡品【初始云纹行装】6件（1–2重）：原模 1:1 赭黄云纹短打、枣红围巾、单肩古铜护肩、豹皮青玉璧
    /// 2. 精良前段【玄铁战衣】6件（3–4重）：锻铁护胸双肩 + 素面玄铁凤翅短翎冠 + 盘龙乌铁长棍
    /// 3. 精良高段【玄金云龙甲】6件（5–6重）：黑曜石玄金云龙鳞甲 + 玄金凤翅中翎冠 + 玄金云龙棍
    /// 4. 仙品【炽焰赤金甲】6件（7–8重 / 秘境异兽）：暗红朱漆嵌古金羽鳞甲 + 赤金朱漆凤翅长翎冠 + 炽焰赤金长棍
    /// 5. 仙品巅峰【镇岳玄铜重甲】6件（第9重终局 / 巨灵神）：唐宋古铜山文重甲 + 巨制古铜凤翅冠 + 八棱镇岳铜棍（九重天巅峰）
    /// 6. 神珍预留【四海大圣披挂】6件（东海龙宫 / 天庭三十三天解锁）：凤翅紫金冠 · 锁子黄金甲 · 龙筋鎏金腕 · 藕丝步云履 · 东海定海珠 · 如意金箍棒
    /// </summary>
    public static class ItemDb
    {
        public const string SetTraveler = "SET_TRAVELER";
        public const string SetKunlunIron = "SET_KUNLUN_IRON";
        public const string SetObsidianDragon = "SET_OBSIDIAN_DRAGON";
        public const string SetFlameMyth = "SET_FLAME_MYTH";
        public const string SetBronzeGuard = "SET_BRONZE_GUARD";
        public const string SetDasheng = "SET_DASHENG"; // 传世神珍【四海大圣披挂】（原著第三回东海龙宫齐天真品，留待后续东海/天庭篇章解锁）

        // 向后兼容旧常量名（防止任何外部/旧脚本引用断链）
        public const string SetJadeCourt = SetObsidianDragon;
        public const string SetFourMyths = SetFlameMyth;

        public static readonly ItemSetDef[] Sets =
        {
            new ItemSetDef
            {
                id = SetTraveler,
                name = "初始云纹行装 · 初踏九重",
                twoPieceTitle = "二件 · 云纹健步",
                twoPieceDesc = "生命上限 +30，法力上限 +20，稳步开荒初重天阶",
                fourPieceTitle = "四件 · 行者本色",
                fourPieceDesc = "攻击 +8%，暴击率 +3%，朴素趁手、攻守兼备",
                twoPieceHpFlat = 30f,
                twoPieceMpFlat = 20f,
                fourPieceAtkPct = 0.08f,
                fourPieceCritBonus = 0.03f
            },
            new ItemSetDef
            {
                id = SetKunlunIron,
                name = "玄铁战衣 · 锻锋破岩",
                twoPieceTitle = "二件 · 玄铁沉劲",
                twoPieceDesc = "攻击 +10%，暴击率 +3.5%，中前段开荒刚猛利落",
                fourPieceTitle = "四件 · 碎石余威",
                fourPieceDesc = "生命上限 +55，暴击率再 +4%，斩敌回复 10 点法力",
                twoPieceAtkPct = 0.10f,
                twoPieceCritBonus = 0.035f,
                fourPieceHpFlat = 55f,
                fourPieceCritBonus = 0.04f
            },
            new ItemSetDef
            {
                id = SetObsidianDragon,
                name = "玄金云龙甲 · 踏云潜龙",
                twoPieceTitle = "二件 · 潜龙吐息",
                twoPieceDesc = "法力上限 +55，攻击 +12%，身法轻灵、神通流转顺畅",
                fourPieceTitle = "四件 · 云龙乘风",
                fourPieceDesc = "攻击再 +9%、暴击 +4.5%；斩敌额外回复 15 点法力，[H] 安身法调息更盛",
                twoPieceMpFlat = 55f,
                twoPieceAtkPct = 0.12f,
                fourPieceAtkPct = 0.09f,
                fourPieceCritBonus = 0.045f
            },
            new ItemSetDef
            {
                id = SetFlameMyth,
                name = "炽焰赤金甲 · 兆火伏魔",
                twoPieceTitle = "二件 · 赤焰凝锋",
                twoPieceDesc = "全攻击 +15%，法力上限 +48，赤金火势破敌如焚",
                fourPieceTitle = "四件 · 炽焰共鸣",
                fourPieceDesc = "攻击再 +11%、暴击 +5.5%；斩敌回复 12% 气血与 18 点法力",
                twoPieceAtkPct = 0.15f,
                twoPieceMpFlat = 48f,
                fourPieceAtkPct = 0.11f,
                fourPieceCritBonus = 0.055f
            },
            new ItemSetDef
            {
                id = SetBronzeGuard,
                name = "镇岳玄铜重甲 · 九重巅峰",
                twoPieceTitle = "二件 · 山文镇岳",
                twoPieceDesc = "生命上限 +115，全攻击 +16%，重铠如岳傲视九重天阙",
                fourPieceTitle = "四件 · 铜身反震",
                fourPieceDesc = "生命再 +80、攻击 +12%、暴击 +6%；[T] 铜头铁臂完美弹反回复 18% 气血与 16 点法力",
                twoPieceHpFlat = 115f,
                twoPieceAtkPct = 0.16f,
                fourPieceHpFlat = 80f,
                fourPieceAtkPct = 0.12f,
                fourPieceCritBonus = 0.06f
            },
            new ItemSetDef
            {
                id = SetDasheng,
                name = "四海大圣披挂 · 齐天真品",
                twoPieceTitle = "二件 · 四海拱伏",
                twoPieceDesc = "全攻击 +20%，生命上限 +135，暴击率 +6.5%",
                fourPieceTitle = "四件 · 齐天大圣",
                fourPieceDesc = "攻击再 +16%、暴击 +8%；重击破势与绝境金钟全面登峰（东海/天庭篇章解锁）",
                twoPieceAtkPct = 0.20f,
                twoPieceHpFlat = 135f,
                twoPieceCritBonus = 0.065f,
                fourPieceAtkPct = 0.16f,
                fourPieceCritBonus = 0.08f
            }
        };

        public static ItemSetDef GetSet(string setId)
        {
            if (string.IsNullOrEmpty(setId)) return null;
            for (int i = 0; i < Sets.Length; i++)
                if (Sets[i].id == setId) return Sets[i];
            return null;
        }

        public static readonly ItemDef[] All =
        {
            // ---- 丹药与基础草药 ----
            new ItemDef { id = Alchemy.Pill, name = "回元丹", type = ItemType.Consumable,
                desc = "回复 50 点生命和 25 点法力", heal = 50, mana = 25, color = new Color(.85f, .63f, .28f), stackable = true, baseRarity = 1 },
            new ItemDef { id = Alchemy.Herb, name = "灵草", type = ItemType.Material,
                desc = "炼制回元丹的药材", color = new Color(.36f, .72f, .36f), stackable = true },
            new ItemDef { id = Alchemy.Dew, name = "云露", type = ItemType.Material,
                desc = "炼制回元丹的药引", color = new Color(.42f, .72f, .88f), stackable = true },
            new ItemDef { id = 1, name = "小还丹", type = ItemType.Consumable,
                desc = "服下回复 35 点生命", heal = 35, color = new Color(0.9f, 0.35f, 0.35f), stackable = true },
            new ItemDef { id = 2, name = "凝神丹", type = ItemType.Consumable,
                desc = "服下回复 45 点法力", mana = 45, color = new Color(0.4f, 0.6f, 0.95f), stackable = true },

            // =================================================================
            // 一、凡品【初始云纹行装】5 件默认穿戴（开局自带，1:1 对应现役猴哥原模衣甲与长棍；素发无冠）
            // =================================================================
            new ItemDef { id = 11, name = "行者赤木棍", type = ItemType.Weapon,
                desc = "开局随身所执枣红漆木长棍，两头镶锤纹古铜云纹棍箍，与猴哥原模兵器一致。踏足第二重后可淬炼进阶为【盘龙乌铁棍】。",
                atkPct = 0.08f, color = new Color(0.68f, 0.65f, 0.58f), baseRarity = 0, setId = SetTraveler,
                evolveToId = 12, evolveMinTier = 2, evolveMatId = 91, evolveMatCount = 2, evolveEssenceCost = 80,
                dropSource = "初始默认穿戴 · 现役猴哥原模基线" },
            new ItemDef { id = 21, name = "赭黄云纹行者袍", type = ItemType.Armor,
                desc = "开局所穿赭黄云纹压花长袍，配枣红领巾、单肩古铜云纹左肩甲、靛蓝腰带与雪豹皮腰围，1:1 贴合现役猴哥外观。可淬炼进阶为【昆仑玄铁战衣】。",
                hpFlat = 32f, color = new Color(0.76f, 0.60f, 0.34f), baseRarity = 0, setId = SetTraveler,
                evolveToId = 22, evolveMinTier = 2, evolveMatId = 91, evolveMatCount = 2, evolveEssenceCost = 80,
                dropSource = "初始默认穿戴 · 现役猴哥原模基线" },
            new ItemDef { id = 40, name = "行者素发巾", type = ItemType.Helm,
                desc = "凡品旧物（现役猴哥开局素发无冠，头冠位自第三重【玄铁凤翅短翎冠】起步解锁）。",
                hpFlat = 20f, critBonus = 0.015f, color = new Color(0.66f, 0.48f, 0.38f), baseRarity = 0, setId = SetTraveler,
                evolveToId = 41, evolveMinTier = 2, evolveMatId = 91, evolveMatCount = 2, evolveEssenceCost = 70,
                dropSource = "旧档兼容预留（开局默认素发无冠）" },
            new ItemDef { id = 50, name = "古铜云纹皮护腕", type = ItemType.Bracer,
                desc = "开局所戴旧铜压纹熟革护臂，贴合双腕利落借力，踏足第二重后可淬炼进阶为【铆钉玄铁臂铠】。",
                atkPct = 0.05f, color = new Color(0.62f, 0.56f, 0.48f), baseRarity = 0, setId = SetTraveler,
                evolveToId = 51, evolveMinTier = 2, evolveMatId = 91, evolveMatCount = 2, evolveEssenceCost = 70,
                dropSource = "初始默认穿戴 · 现役猴哥原模基线" },
            new ItemDef { id = 60, name = "玄革行者长靴", type = ItemType.Boots,
                desc = "开局所穿暗炭熟革齐胫战靴，耐磨轻便，踏足第二重后可淬炼进阶为【锻铁护胫战靴】。",
                hpFlat = 18f, mpFlat = 14f, color = new Color(0.64f, 0.58f, 0.46f), baseRarity = 0, setId = SetTraveler,
                evolveToId = 61, evolveMinTier = 2, evolveMatId = 91, evolveMatCount = 2, evolveEssenceCost = 70,
                dropSource = "初始默认穿戴 · 现役猴哥原模基线" },
            new ItemDef { id = 31, name = "青玉云璧双流苏", type = ItemType.Charm,
                desc = "悬于猴哥左腰雪豹皮侧的素青玉璧与双青丝流苏，清心聚气，踏足第二重后可淬炼进阶为【昆仑玄铁玉璧】。",
                mpFlat = 25f, color = new Color(0.55f, 0.68f, 0.60f), baseRarity = 0, setId = SetTraveler,
                evolveToId = 32, evolveMinTier = 2, evolveMatId = 91, evolveMatCount = 2, evolveEssenceCost = 70,
                dropSource = "初始默认穿戴 · 现役猴哥原模基线" },

            // =================================================================
            // 二、精良前段【玄铁战衣】6 件（第 3–4 重：锻铁护胸双肩 + 素面玄铁凤翅短翎冠）
            // =================================================================
            new ItemDef { id = 12, name = "盘龙乌铁棍", type = ItemType.Weapon,
                desc = "乌铁冷锻、暗纹蟠龙盘绕棍身，势沉力猛。踏足第五重后可淬炼进阶为【玄金云龙棍】。",
                atkPct = 0.15f, critBonus = 0.025f, color = new Color(0.68f, 0.74f, 0.82f), baseRarity = 1, setId = SetKunlunIron,
                evolveToId = 521, evolveMinTier = 5, evolveMatId = 201, evolveMatCount = 2, evolveEssenceCost = 160,
                dropSource = "第三至四重掉落 · 或由行者赤木棍淬炼" },
            new ItemDef { id = 22, name = "昆仑玄铁战衣", type = ItemType.Armor,
                desc = "赭黄云纹内衫外覆锤锻玄铁护胸与铆钉双肩甲，刚健扎实，踏足第五重后可淬炼进阶为【玄金云龙鳞甲】。",
                hpFlat = 68f, atkPct = 0.04f, color = new Color(0.70f, 0.76f, 0.86f), baseRarity = 1, setId = SetKunlunIron,
                evolveToId = 523, evolveMinTier = 5, evolveMatId = 201, evolveMatCount = 2, evolveEssenceCost = 160,
                dropSource = "第三至四重遗藏 · 或由赭黄云纹战衫淬炼" },
            new ItemDef { id = 41, name = "玄铁凤翅短翎冠", type = ItemType.Helm,
                desc = "素面冷锻黑铁敞顶凤翅额冠，缀一对自然垂弧暗灰短翎，初显大圣英姿；可进阶为【玄金凤翅中翎冠】。",
                hpFlat = 44f, critBonus = 0.03f, color = new Color(0.68f, 0.74f, 0.84f), baseRarity = 1, setId = SetKunlunIron,
                evolveToId = 522, evolveMinTier = 5, evolveMatId = 201, evolveMatCount = 2, evolveEssenceCost = 150,
                dropSource = "第三至四重秘藏 · 或由行者素发巾进阶" },
            new ItemDef { id = 51, name = "铆钉玄铁臂铠", type = ItemType.Bracer,
                desc = "昆仑乌铁锤纹锻制，铜钉加固，挥棍借力沉实；可进阶为【玄金龙纹臂铠】。",
                atkPct = 0.09f, critBonus = 0.02f, color = new Color(0.66f, 0.74f, 0.82f), baseRarity = 1, setId = SetKunlunIron,
                evolveToId = 524, evolveMinTier = 5, evolveMatId = 201, evolveMatCount = 2, evolveEssenceCost = 150,
                dropSource = "第三至四重守卫 · 或由行者玄革护腕进阶" },
            new ItemDef { id = 61, name = "锻铁护胫战靴", type = ItemType.Boots,
                desc = "厚牛革配乌铁护胫与铁钉护头战靴，攀崖跃涧稳如磐石；可进阶为【玄金云龙战靴】。",
                hpFlat = 38f, mpFlat = 24f, color = new Color(0.64f, 0.74f, 0.80f), baseRarity = 1, setId = SetKunlunIron,
                evolveToId = 525, evolveMinTier = 5, evolveMatId = 201, evolveMatCount = 2, evolveEssenceCost = 150,
                dropSource = "第三至四重遗匣 · 或由行者玄革短靴进阶" },
            new ItemDef { id = 32, name = "昆仑玄铁玉璧", type = ItemType.Charm,
                desc = "青玉古璧外镶玄铁云纹边圈，聚灵清心，法力大增；可进阶为【玄金盘龙玉印】。",
                mpFlat = 50f, critBonus = 0.02f, color = new Color(0.56f, 0.78f, 0.78f), baseRarity = 1, setId = SetKunlunIron,
                evolveToId = 526, evolveMinTier = 5, evolveMatId = 201, evolveMatCount = 2, evolveEssenceCost = 150,
                dropSource = "第三至四重古碑 · 或由豹皮青玉璧进阶" },

            // =================================================================
            // 三、精良高段【玄金云龙甲】6 件（第 5–6 重：黑曜石龙鳞甲 + 玄金凤翅中翎冠）
            // =================================================================
            new ItemDef { id = 521, name = "玄金云龙棍", type = ItemType.Weapon,
                desc = "黑曜石玄铁直身长棍，嵌暗金云龙宝环与鎏金棍箍，凌厉沉雅。踏足第七重后可淬炼为仙品【炽焰赤金长棍】。",
                atkPct = 0.20f, mpFlat = 28f, critBonus = 0.035f, color = new Color(0.84f, 0.74f, 0.46f), baseRarity = 1, setId = SetObsidianDragon,
                evolveToId = 506, evolveMinTier = 7, evolveMatId = 202, evolveMatCount = 3, evolveEssenceCost = 220,
                specialEffectId = "FX_JADE_FLOW", specialEffectName = "潜龙回灵",
                specialEffectDesc = "斩敌额外回复 14 点法力，神通运转如行云流水",
                dropSource = "第五至六重寒峰 / 雷泽精锐 · 或由盘龙乌铁棍进阶" },
            new ItemDef { id = 522, name = "玄金凤翅中翎冠", type = ItemType.Helm,
                desc = "黑曜石乌铁嵌暗金云龙浮雕敞顶凤翅冠，双斑纹雉鸡中翎自然垂落齐肩，冷峻华贵；可进阶为仙品【赤金凤翅长翎冠】。",
                hpFlat = 60f, mpFlat = 26f, critBonus = 0.042f, color = new Color(0.84f, 0.74f, 0.46f), baseRarity = 1, setId = SetObsidianDragon,
                evolveToId = 501, evolveMinTier = 7, evolveMatId = 202, evolveMatCount = 3, evolveEssenceCost = 210,
                dropSource = "第五至六重寒峰 / 雷泽守将 · 或由玄铁凤翅短翎冠进阶" },
            new ItemDef { id = 523, name = "玄金云龙鳞甲", type = ItemType.Armor,
                desc = "哑光黑曜石龙鳞胸甲配暗金云龙兽首肩吞与玄黑暗红镶金披风，霸气收敛；可进阶为仙品【炽焰赤金羽鳞甲】。",
                hpFlat = 96f, mpFlat = 30f, atkPct = 0.07f, color = new Color(0.82f, 0.72f, 0.44f), baseRarity = 1, setId = SetObsidianDragon,
                evolveToId = 502, evolveMinTier = 7, evolveMatId = 202, evolveMatCount = 3, evolveEssenceCost = 220,
                dropSource = "第五至六重雷泽古阵 · 或由昆仑玄铁战衣进阶" },
            new ItemDef { id = 524, name = "玄金龙纹臂铠", type = ItemType.Bracer,
                desc = "黑曜玄铁叠甲护臂，嵌暗金云龙走边与赤绸内衬，架挡迅疾如风；可进阶为仙品【赤金雷火臂铠】。",
                atkPct = 0.13f, mpFlat = 22f, critBonus = 0.032f, color = new Color(0.82f, 0.72f, 0.44f), baseRarity = 1, setId = SetObsidianDragon,
                evolveToId = 503, evolveMinTier = 7, evolveMatId = 202, evolveMatCount = 3, evolveEssenceCost = 210,
                dropSource = "第五至六重镇阶石卫 · 或由铆钉玄铁臂铠进阶" },
            new ItemDef { id = 525, name = "玄金云龙战靴", type = ItemType.Boots,
                desc = "黑曜铁鳞护胫配暗金云龙护膝战靴，踏冰履雷健步生风；可进阶为仙品【赤金踏焰战靴】。",
                hpFlat = 54f, mpFlat = 36f, atkPct = 0.04f, color = new Color(0.80f, 0.70f, 0.44f), baseRarity = 1, setId = SetObsidianDragon,
                evolveToId = 504, evolveMinTier = 7, evolveMatId = 202, evolveMatCount = 3, evolveEssenceCost = 210,
                dropSource = "第五至六重天梯守卫 · 或由锻铁护胫战靴进阶" },
            new ItemDef { id = 526, name = "玄金盘龙玉印", type = ItemType.Charm,
                desc = "墨玉方印顶雕古金盘龙钮，垂暗红丝绦，凝气蓄灵威仪暗藏；可进阶为仙品【炽焰赤金兽首印】。",
                mpFlat = 66f, hpFlat = 36f, critBonus = 0.03f, color = new Color(0.84f, 0.74f, 0.48f), baseRarity = 1, setId = SetObsidianDragon,
                evolveToId = 505, evolveMinTier = 7, evolveMatId = 202, evolveMatCount = 3, evolveEssenceCost = 210,
                dropSource = "第五至六重雷泽战利 · 或由昆仑玄铁玉璧进阶" },

            // =================================================================
            // 四、仙品【炽焰赤金甲】6 件（第 7–8 重玉槛天街 & 偏路秘境异兽特殊遗珍）
            // =================================================================
            new ItemDef { id = 506, name = "炽焰赤金长棍", type = ItemType.Weapon,
                desc = "暗朱赤漆裹玄钢直身战棍，通体蚀刻赤金离火云纹，挥击带灼热锋芒；踏足第九重可淬炼为仙品巅峰【八棱镇岳铜棍】。",
                atkPct = 0.26f, mpFlat = 35f, critBonus = 0.05f, color = new Color(0.92f, 0.48f, 0.30f), baseRarity = 2, setId = SetFlameMyth,
                evolveToId = 511, evolveMinTier = 9, evolveMatId = 203, evolveMatCount = 2, evolveEssenceCost = 300,
                specialEffectId = "FX_JIANMU_FLOW", specialEffectName = "离火回灵",
                specialEffectDesc = "斩敌额外回复 14 点法力，攻势连绵不绝",
                dropSource = "第七至八重玉槛天街精锐 · 或由玄金云龙棍淬炼" },

            new ItemDef { id = 501, name = "赤金凤翅长翎冠", type = ItemType.Helm,
                desc = "暗朱赤金缠枝凤翅敞顶战冠，双赤金斑纹长翎舒展垂至臂中段，烈焰英气逼人；可进阶为【巨制古铜凤翅冠】。",
                hpFlat = 82f, critBonus = 0.06f, color = new Color(0.92f, 0.50f, 0.32f), baseRarity = 2, setId = SetFlameMyth,
                evolveToId = 512, evolveMinTier = 9, evolveMatId = 203, evolveMatCount = 2, evolveEssenceCost = 290,
                specialEffectId = "FX_FOX_PHANTOM", specialEffectName = "幻焰瞬步",
                specialEffectDesc = "施展缩地神行后暴击锐增，并回复 12 点法力",
                dropSource = "偏路隐藏 Boss · 玄尾钦原王 / 或由玄金凤翅中翎冠进阶" },

            new ItemDef { id = 502, name = "炽焰赤金羽鳞甲", type = ItemType.Armor,
                desc = "炎火之山毕方赤羽锻入暗红朱漆嵌古金羽鳞战甲，配战损赤红披风，丹火流转；可进阶为【镇岳玄铜山文重甲】。",
                hpFlat = 132f, atkPct = 0.09f, color = new Color(0.92f, 0.46f, 0.28f), baseRarity = 2, setId = SetFlameMyth,
                evolveToId = 513, evolveMinTier = 9, evolveMatId = 203, evolveMatCount = 2, evolveEssenceCost = 300,
                specialEffectId = "FX_BIFANG_EMBER", specialEffectName = "兆火焚羽",
                specialEffectDesc = "受击时迸射赤焰余烬，对周围 5.5m 妖邪反击灼伤并削弱护盾",
                dropSource = "第四重偏路隐藏 Boss · 毕方影 / 或由玄金云龙鳞甲进阶" },

            new ItemDef { id = 503, name = "赤金雷火臂铠", type = ItemType.Bracer,
                desc = "雷泽夔兽残骨融赤金羽鳞锻成护臂，一棒落下雷火齐鸣；可进阶为【镇岳怒狮铜臂铠】。",
                atkPct = 0.17f, critBonus = 0.05f, color = new Color(0.90f, 0.52f, 0.34f), baseRarity = 2, setId = SetFlameMyth,
                evolveToId = 514, evolveMinTier = 9, evolveMatId = 203, evolveMatCount = 2, evolveEssenceCost = 290,
                specialEffectId = "FX_KUI_THUNDER", specialEffectName = "九霄引雷",
                specialEffectDesc = "定身法命中时引落一道天雷，追加雷伤与顿帧硬直",
                dropSource = "第六重偏路隐藏 Boss · 夔影 / 或由玄金龙纹臂铠进阶" },

            new ItemDef { id = 504, name = "赤金踏焰战靴", type = ItemType.Boots,
                desc = "玄炭熟革嵌赤金火纹护胫战靴，踏云破风迅如流火；可进阶为【踏岳玄铜重靴】。",
                hpFlat = 72f, mpFlat = 52f, atkPct = 0.055f, color = new Color(0.88f, 0.52f, 0.36f), baseRarity = 2, setId = SetFlameMyth,
                evolveToId = 515, evolveMinTier = 9, evolveMatId = 203, evolveMatCount = 2, evolveEssenceCost = 290,
                specialEffectId = "FX_FROST_CLOUD", specialEffectName = "御风踏焰",
                specialEffectDesc = "筋斗云地面云力回复 +35%，御云穿壑更持久",
                dropSource = "第二重偏路隐藏 Boss · 苍角土蝼首 / 或由玄金云龙战靴进阶" },

            new ItemDef { id = 505, name = "炽焰赤金兽首印", type = ItemType.Charm,
                desc = "古金铸瑞兽印钮配朱火灵纹方印，镇压七八重仙阙妖气；可进阶为九重巅峰【镇岳断斧铜符】。",
                atkPct = 0.16f, hpFlat = 74f, mpFlat = 60f, critBonus = 0.04f, color = new Color(0.90f, 0.58f, 0.34f), baseRarity = 2, setId = SetFlameMyth,
                evolveToId = 516, evolveMinTier = 9, evolveMatId = 203, evolveMatCount = 2, evolveEssenceCost = 290,
                specialEffectId = "FX_JULINGSHEN_SEAL", specialEffectName = "赤焰聚灵",
                specialEffectDesc = "斩敌与破盾持续回涌法力，神通连发无碍",
                dropSource = "第七至八重天街朱廊精锐 · 或由玄金盘龙玉印进阶" },

            // =================================================================
            // 五、仙品巅峰【镇岳玄铜重甲】6 件（第 9 重终局巅峰 · 唐宋山文古铜重装 + 巨制古铜凤翅冠）
            //     九重天章节装备巅峰，后续入东海/天庭（第 10 重）方可重铸为神珍【四海大圣披挂】
            // =================================================================
            new ItemDef { id = 511, name = "八棱镇岳铜棍", type = ItemType.Weapon,
                desc = "八棱古铜重铸嵌玄铁长棍，气势雄浑沉猛，为九重天章节毕业仙兵（后续东海/天庭可重铸如意金箍棒）。",
                atkPct = 0.30f, hpFlat = 42f, mpFlat = 30f, critBonus = 0.055f, color = new Color(0.86f, 0.72f, 0.44f), baseRarity = 2, setId = SetBronzeGuard,
                evolveToId = 13, evolveMinTier = 10, evolveMatId = 203, evolveMatCount = 3, evolveEssenceCost = 380,
                specialEffectId = "FX_JIANMU_FLOW", specialEffectName = "镇岳沉雷",
                specialEffectDesc = "重击势沉千钧，斩敌额外回复 15 点法力",
                dropSource = "第九重云顶双阙精锐 · 或由炽焰赤金长棍淬炼" },
            new ItemDef { id = 512, name = "巨制古铜凤翅冠", type = ItemType.Helm,
                desc = "重工浮雕古铜兽首敞顶凤翅冠，双古铜斑纹长翎高耸垂掠，威压九重南天门（后续东海/天庭可重铸凤翅紫金冠）。",
                hpFlat = 96f, mpFlat = 35f, critBonus = 0.068f, color = new Color(0.86f, 0.72f, 0.44f), baseRarity = 2, setId = SetBronzeGuard,
                evolveToId = 531, evolveMinTier = 10, evolveMatId = 203, evolveMatCount = 3, evolveEssenceCost = 360,
                dropSource = "第九重云顶双阙守将 · 或由赤金凤翅长翎冠进阶" },
            new ItemDef { id = 513, name = "镇岳玄铜山文重甲", type = ItemType.Armor,
                desc = "唐宋古铜山文札甲配怒狮吞肩兽首甲、豹皮战裙与赤红大披风，重甲峥嵘为九重天巅峰仙甲（天庭可重铸锁子黄金甲）。",
                hpFlat = 156f, atkPct = 0.11f, critBonus = 0.03f, color = new Color(0.86f, 0.72f, 0.44f), baseRarity = 2, setId = SetBronzeGuard,
                evolveToId = 507, evolveMinTier = 10, evolveMatId = 203, evolveMatCount = 3, evolveEssenceCost = 380,
                dropSource = "第九重云顶双阙 / 巨灵神巅峰战利 · 或由炽焰赤金羽鳞甲进阶" },
            new ItemDef { id = 514, name = "镇岳怒狮铜臂铠", type = ItemType.Bracer,
                desc = "厚铸古铜浮雕祥云怒狮护臂，架挡巨灵宣花大斧稳如山岳（天庭可重铸龙筋鎏金腕）。",
                atkPct = 0.20f, hpFlat = 36f, critBonus = 0.055f, color = new Color(0.84f, 0.70f, 0.42f), baseRarity = 2, setId = SetBronzeGuard,
                evolveToId = 532, evolveMinTier = 10, evolveMatId = 203, evolveMatCount = 3, evolveEssenceCost = 360,
                dropSource = "第九重金甲镇门卫 · 或由赤金雷火臂铠进阶" },
            new ItemDef { id = 515, name = "踏岳玄铜重靴", type = ItemType.Boots,
                desc = "厚锻古铜护胫配玄铁包头战靴，纵跃踏云落势如岳（天庭可重铸藕丝步云履）。",
                hpFlat = 84f, mpFlat = 58f, atkPct = 0.065f, color = new Color(0.82f, 0.68f, 0.42f), baseRarity = 2, setId = SetBronzeGuard,
                evolveToId = 533, evolveMinTier = 10, evolveMatId = 203, evolveMatCount = 3, evolveEssenceCost = 360,
                dropSource = "第九重云顶双阙守卫 · 或由赤金踏焰战靴进阶" },
            new ItemDef { id = 516, name = "镇岳断斧铜符", type = ItemType.Charm,
                desc = "一棒震断巨灵神宣花大斧后所聚古铜错金兵符，重逾千钧，乃踏入南天门前的九重终局巅峰信物（天庭可重铸东海定海珠）。",
                atkPct = 0.21f, hpFlat = 92f, mpFlat = 72f, critBonus = 0.05f, color = new Color(0.86f, 0.74f, 0.46f), baseRarity = 2, setId = SetBronzeGuard,
                evolveToId = 534, evolveMinTier = 10, evolveMatId = 203, evolveMatCount = 3, evolveEssenceCost = 360,
                specialEffectId = "FX_JULINGSHEN_SEAL", specialEffectName = "断斧镇岳",
                specialEffectDesc = "斩敌与破盾持续回涌法力，为九重天终局巅峰仙印",
                dropSource = "第九重终局 Boss · 巨灵神专属掉落" },

            // =================================================================
            // 六、神珍预留【四海大圣披挂】完整 6 件（严格归位原著第三回东海龙宫传世至宝！
            //     九重天阶段绝不产出，留待后续东海/天庭三十三天/凌霄宝殿主线解锁）
            // =================================================================
            new ItemDef { id = 13, name = "如意金箍棒", type = ItemType.Weapon,
                desc = "东海定海神珍铁，重一万三千五百斤，两头金箍镌「如意金箍棒」。须待后续东海/天庭主线解锁重铸。",
                atkPct = 0.38f, critBonus = 0.07f, color = new Color(0.94f, 0.78f, 0.42f), baseRarity = 3, setId = SetDasheng,
                specialEffectId = "FX_JINGU_BREAK", specialEffectName = "定海神珍",
                specialEffectDesc = "重击破盾效率大增，对天庭神将压制力登峰造极",
                dropSource = "后续篇章 · 东海龙宫 / 天庭三十三天解锁" },

            new ItemDef { id = 531, name = "凤翅紫金冠", type = ItemType.Helm,
                desc = "南海龙王敖钦所献传世紫金战冠，透雕凤翼配极长斑纹雉鸡双翎，大圣齐天披挂首宝。须待后续篇章解锁。",
                hpFlat = 120f, critBonus = 0.085f, atkPct = 0.08f, color = new Color(0.95f, 0.78f, 0.38f), baseRarity = 3, setId = SetDasheng,
                specialEffectId = "FX_PHOENIX_CROWN", specialEffectName = "齐天威仪",
                specialEffectDesc = "暴击与识破威压大增，破防伤害额外提升",
                dropSource = "后续篇章 · 东海龙宫 / 天庭三十三天解锁" },

            new ItemDef { id = 507, name = "锁子黄金甲", type = ItemType.Armor,
                desc = "北海龙王敖顺所献传世锁子黄金甲配虎首肩吞与赤红金边大氅，刀枪不入水火难侵。须待后续篇章解锁。",
                hpFlat = 185f, atkPct = 0.14f, critBonus = 0.045f, color = new Color(0.95f, 0.78f, 0.38f), baseRarity = 3, setId = SetDasheng,
                specialEffectId = "FX_SOVEREIGN_GUARD", specialEffectName = "金锁护体",
                specialEffectDesc = "气血低于 35% 受击时触发金钟护体，立即回复 18% 气血（每 25 秒一次）",
                dropSource = "后续篇章 · 东海龙宫 / 天庭三十三天解锁" },

            new ItemDef { id = 532, name = "龙筋鎏金腕", type = ItemType.Bracer,
                desc = "以四海龙筋束玄铁鎏金龙鳞锻成护臂，内衬赤绸，紧握金箍棒力贯千钧。须待后续篇章解锁。",
                atkPct = 0.24f, critBonus = 0.07f, color = new Color(0.94f, 0.76f, 0.36f), baseRarity = 3, setId = SetDasheng,
                specialEffectId = "FX_DRAGON_GRIP", specialEffectName = "龙筋蓄劲",
                specialEffectDesc = "连招终段与蓄力重砸爆发显著增强",
                dropSource = "后续篇章 · 东海龙宫 / 天庭三十三天解锁" },

            new ItemDef { id = 533, name = "藕丝步云履", type = ItemType.Boots,
                desc = "西海龙王敖闰所献传世藕丝云纹仙履，一步十万八千里，腾云踏雾无迹可寻。须待后续篇章解锁。",
                hpFlat = 105f, mpFlat = 80f, atkPct = 0.08f, color = new Color(0.92f, 0.78f, 0.44f), baseRarity = 3, setId = SetDasheng,
                specialEffectId = "FX_FROST_CLOUD", specialEffectName = "步云无影",
                specialEffectDesc = "筋斗云回复与闪避身法大幅强化",
                dropSource = "后续篇章 · 东海龙宫 / 天庭三十三天解锁" },

            new ItemDef { id = 534, name = "东海定海珠", type = ItemType.Charm,
                desc = "东海龙宫镇海灵珠，嵌于盘龙古金腰托之中，涵养三界浩瀚灵气。须待后续篇章解锁。",
                atkPct = 0.22f, hpFlat = 110f, mpFlat = 100f, critBonus = 0.06f, color = new Color(0.92f, 0.84f, 0.52f), baseRarity = 3, setId = SetDasheng,
                specialEffectId = "FX_JULINGSHEN_SEAL", specialEffectName = "定海灵潮",
                specialEffectDesc = "灵力上限与回灵效率冠绝四海",
                dropSource = "后续篇章 · 东海龙宫 / 天庭三十三天解锁" },

            // ---- 灵材、任务物与天书收藏品 ----
            new ItemDef { id = 91, name = "妖丹", type = ItemType.Material,
                desc = "妖物内丹，可用于将第一阶凡品披挂淬炼进阶为精良", color = new Color(0.85f, 0.4f, 0.75f), stackable = true },
            new ItemDef { id = 201, name = "炽焰火砂", type = ItemType.Material,
                desc = "炎火之山玄武岩缝所聚赤砂，可用于淬炼进阶为精良高段【玄金云龙甲】", color = new Color(0.92f, 0.42f, 0.22f), stackable = true, baseRarity = 1 },
            new ItemDef { id = 202, name = "玄峰冰露", type = ItemType.Material,
                desc = "寒峰千载寒崖所凝冰露，清冽澄澈，可用于淬炼仙品【炽焰赤金甲】与炼丹", color = new Color(0.54f, 0.84f, 0.94f), stackable = true, baseRarity = 1 },
            new ItemDef { id = 203, name = "天雷芯木", type = ItemType.Material,
                desc = "雷泽紫电劈而不朽的古木芯材，可用于淬炼九重巅峰【镇岳玄铜重甲】与后续重铸神珍", color = new Color(0.68f, 0.56f, 0.94f), stackable = true, baseRarity = 2 },
            new ItemDef { id = 204, name = "玄松灵果", type = ItemType.Consumable,
                desc = "云松台千年古松所结灵果，服下回复 40 点生命与 20 点法力", heal = 40, mana = 20, color = new Color(0.46f, 0.78f, 0.56f), stackable = true },
            new ItemDef { id = 205, name = "寒松玉简", type = ItemType.KeyItem,
                desc = "寒峰老松震落的一枚古玉简，刻有散修霜客旧日行迹", color = new Color(0.72f, 0.88f, 0.86f), stackable = true, baseRarity = 1 },

            new ItemDef { id = 301, name = "天书残页 · 卷一", type = ItemType.Collectible, tag = "TAG_SKYBOOK_PAGE",
                desc = "昆仑增城九重总纲残页，集齐九卷可交予第八重史官墨尘", color = new Color(0.88f, 0.78f, 0.54f), stackable = false, baseRarity = 2 },
            new ItemDef { id = 302, name = "天书残页 · 卷二", type = ItemType.Collectible, tag = "TAG_SKYBOOK_PAGE",
                desc = "石林悬桥旧纪残页，集齐九卷可交予第八重史官墨尘", color = new Color(0.88f, 0.78f, 0.54f), stackable = false, baseRarity = 2 },
            new ItemDef { id = 303, name = "天书残页 · 卷三", type = ItemType.Collectible, tag = "TAG_SKYBOOK_PAGE",
                desc = "都广建木通天秘录残页，集齐九卷可交予第八重史官墨尘", color = new Color(0.88f, 0.78f, 0.54f), stackable = false, baseRarity = 2 },
            new ItemDef { id = 304, name = "天书残页 · 卷四", type = ItemType.Collectible, tag = "TAG_SKYBOOK_PAGE",
                desc = "炎火之山外环旧志残页，集齐九卷可交予第八重史官墨尘", color = new Color(0.88f, 0.78f, 0.54f), stackable = false, baseRarity = 2 },
            new ItemDef { id = 305, name = "天书残页 · 卷五", type = ItemType.Collectible, tag = "TAG_SKYBOOK_PAGE",
                desc = "寒峰霜雪镇阶残页，集齐九卷可交予第八重史官墨尘", color = new Color(0.88f, 0.78f, 0.54f), stackable = false, baseRarity = 2 },
            new ItemDef { id = 306, name = "天书残页 · 卷六", type = ItemType.Collectible, tag = "TAG_SKYBOOK_PAGE",
                desc = "雷泽八卦避雷阵残页，集齐九卷可交予第八重史官墨尘", color = new Color(0.88f, 0.78f, 0.54f), stackable = false, baseRarity = 2 },
            new ItemDef { id = 307, name = "天书残页 · 卷七", type = ItemType.Collectible, tag = "TAG_SKYBOOK_PAGE",
                desc = "玉槛瑶台九井记残页，集齐九卷可交予第八重史官墨尘", color = new Color(0.88f, 0.78f, 0.54f), stackable = false, baseRarity = 2 },
            new ItemDef { id = 308, name = "天书残页 · 卷八", type = ItemType.Collectible, tag = "TAG_SKYBOOK_PAGE",
                desc = "天街朱廊旧典残页，集齐九卷可交予第八重史官墨尘", color = new Color(0.88f, 0.78f, 0.54f), stackable = false, baseRarity = 2 },
            new ItemDef { id = 309, name = "天书残页 · 卷九", type = ItemType.Collectible, tag = "TAG_SKYBOOK_PAGE",
                desc = "阊阖九门与天庭镇门先锋巨灵神秘录残页，集齐九卷可交予第八重史官墨尘", color = new Color(0.88f, 0.78f, 0.54f), stackable = false, baseRarity = 2 },

            new ItemDef { id = 401, name = "灵光", type = ItemType.Collectible, tag = "TAG_SPIRIT_LIGHT",
                desc = "凝于昆仑云海之间的纯净灵光，积蓄愈多，日后驾驭筋斗云愈久", color = new Color(0.62f, 0.90f, 0.86f), stackable = true, baseRarity = 2 }
        };

        // 全游戏 6 大品阶 × 3 小品级（下品 / 中品 / 上品）= 18 档纵深装备体系：
        // - 大品阶（baseRarity 0..5）：凡品 → 精良 → 仙品（九重天封顶）→ 神珍（东海/天庭）→ 太古（灵山/大劫）→ 鸿蒙（终局）
        // - 小品级（SubGrade 0..2 = id / 1000）：下品(×1.00) → 中品(×1.12) → 上品(×1.25)
        // 仅九重天当前开放的 3 大品阶 × 3 小品级 = 9 档，正好严丝合缝铺满九重天 1–9 重！
        public const int CurrentChapterMaxRarity = 2; // 九重天大品阶封顶：仙品（镇岳玄铜重甲）
        public const int MaxReservedRarity = 5;       // 全游戏预留大品阶上限：鸿蒙
        public const int MaxSubGrade = 2;             // 每阶 3 小品级：0=下品, 1=中品, 2=上品
        public const int MaxQuality = MaxSubGrade;    // 兼容旧 TryForge 升品上限（下→中→上）
        const int QualityStride = 1000;
        static readonly string[] Qualities = { "凡品", "精良", "仙品", "神珍", "太古", "鸿蒙" };
        static readonly string[] QualitySeals = { "凡", "良", "仙", "神", "古", "鸿" };
        static readonly string[] SubGrades = { "下品", "中品", "上品" };
        static readonly float[] SubGradeMultipliers = { 1.00f, 1.12f, 1.25f };
        static readonly Dictionary<int, ItemDef> Upgraded = new Dictionary<int, ItemDef>();

        public static int BaseId(int id) => id % QualityStride;
        public static int SubGrade(int id) => Mathf.Clamp(id / QualityStride, 0, MaxSubGrade);
        public static int Quality(int id) => SubGrade(id); // 兼容旧调用（返回 0..2 小品级）
        public static int Upgrade(int id) => SubGrade(id) < MaxSubGrade ? id + QualityStride : id;
        public static int MakeGradedId(int baseId, int subGrade) => BaseId(baseId) + Mathf.Clamp(subGrade, 0, MaxSubGrade) * QualityStride;

        /// <summary>大品阶（0=凡品 .. 5=鸿蒙）：严格由装备本体决定，同阶打磨小品级绝不伪造大品阶变色。</summary>
        public static int MajorRarity(int id)
        {
            var d = Get(BaseId(id));
            return d != null ? Mathf.Clamp(d.baseRarity, 0, MaxReservedRarity) : 0;
        }

        public static int EffectiveRarity(int id) => MajorRarity(id);
        public static string QualityName(int id) => Qualities[MajorRarity(id)];
        public static string QualitySealGlyph(int id) => QualitySeals[MajorRarity(id)];
        public static string SubGradeName(int id) => SubGrades[SubGrade(id)];

        /// <summary>完整品阶名（如「凡品 · 中品」「仙品 · 上品」；非装备仅返回大品阶名）。</summary>
        public static string FullQualityLabel(int id)
        {
            var d = Get(id);
            if (d != null && IsEquipment(d.type))
                return $"{Qualities[MajorRarity(id)]} · {SubGrades[SubGrade(id)]}";
            return Qualities[MajorRarity(id)];
        }

        /// <summary>查询某件装备同阶打磨（下→中 / 中→上）所需灵材与灵蕴。</summary>
        public static bool GetPolishRecipe(int id, out int matId, out int matCount, out int essenceCost)
        {
            matId = 0; matCount = 0; essenceCost = 0;
            var d = Get(id);
            if (d == null || !IsEquipment(d.type)) return false;
            int sg = SubGrade(id);
            if (sg >= MaxSubGrade) return false;
            int maj = MajorRarity(id);
            matId = maj == 0 ? 91 : (maj == 1 ? 201 : 202); // 凡品用妖丹，精良用炽焰火砂，仙品用玄峰冰露
            matCount = sg == 0 ? 1 : 2;
            essenceCost = (maj + 1) * (sg == 0 ? 45 : 75);
            return true;
        }

        public static Color RarityColor(int id)
        {
            switch (MajorRarity(id))
            {
                case 5: return new Color(0.93f, 0.91f, 0.86f, 1f); // 鸿蒙 · 玉白月华（终局）
                case 4: return new Color(0.85f, 0.42f, 0.31f, 1f); // 太古 · 暗朱砂赤（灵山/大劫）
                case 3: return new Color(0.92f, 0.76f, 0.42f, 1f); // 神珍 · 枯金琥珀（东海/天庭）
                case 2: return new Color(0.52f, 0.82f, 0.78f, 1f); // 仙品 · 昆仑青玉（九重天封顶）
                case 1: return new Color(0.66f, 0.76f, 0.88f, 1f); // 精良 · 靛青钢
                default: return new Color(0.72f, 0.70f, 0.65f, 1f); // 凡品 · 素麻灰
            }
        }

        public static ItemDef Get(int id)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].id == id) return All[i];
            int sg = id / QualityStride;
            if (sg <= 0 || sg > MaxSubGrade) return null;
            if (Upgraded.TryGetValue(id, out var result)) return result;
            var original = Get(BaseId(id));
            if (original == null || !IsEquipment(original.type)) return null;
            float multiplier = SubGradeMultipliers[sg];
            result = new ItemDef
            {
                id = id,
                name = $"{original.name} · {SubGrades[sg]}",
                type = original.type,
                desc = original.desc,
                atkPct = original.atkPct * multiplier,
                hpFlat = Mathf.Round(original.hpFlat * multiplier),
                mpFlat = Mathf.Round(original.mpFlat * multiplier),
                critBonus = original.critBonus * multiplier,
                baseRarity = original.baseRarity,
                evolveToId = original.evolveToId,
                evolveMinTier = original.evolveMinTier,
                evolveMatId = original.evolveMatId,
                evolveMatCount = original.evolveMatCount,
                evolveEssenceCost = original.evolveEssenceCost,
                setId = original.setId,
                specialEffectId = original.specialEffectId,
                specialEffectName = original.specialEffectName,
                specialEffectDesc = original.specialEffectDesc,
                dropSource = original.dropSource,
                color = RarityColor(original.id)
            };
            Upgraded.Add(id, result);
            return result;
        }

        public static string NameOf(int id)
        {
            var d = Get(id);
            return d != null ? d.name : "未知";
        }

        public static bool IsEquipment(ItemType type)
        {
            return type == ItemType.Weapon || type == ItemType.Armor || type == ItemType.Charm
                || type == ItemType.Helm || type == ItemType.Bracer || type == ItemType.Boots;
        }

        public static float ComputePowerScore(int id)
        {
            var d = Get(id);
            if (d == null || !IsEquipment(d.type)) return 0f;
            float score = d.atkPct * 260f + d.hpFlat * 0.65f + d.mpFlat * 0.55f + d.critBonus * 320f;
            score += MajorRarity(id) * 28f + SubGrade(id) * 9f;
            if (!string.IsNullOrEmpty(d.specialEffectId)) score += 28f;
            if (!string.IsNullOrEmpty(d.setId)) score += 10f;
            return score;
        }

        public static bool HasTag(int id, string tag)
        {
            if (string.IsNullOrEmpty(tag)) return false;
            var d = Get(id);
            return d != null && d.tag == tag;
        }

        public static string SlotLabel(ItemType type)
        {
            switch (type)
            {
                case ItemType.Helm: return "头冠";
                case ItemType.Armor: return "身甲";
                case ItemType.Boots: return "战靴";
                case ItemType.Weapon: return "兵器";
                case ItemType.Bracer: return "护腕";
                case ItemType.Charm: return "珍玩";
                case ItemType.Consumable: return "丹药";
                case ItemType.Material: return "灵材";
                case ItemType.KeyItem: return "任务物";
                case ItemType.Collectible: return "奇珍";
                default: return "宝物";
            }
        }
    }
}
