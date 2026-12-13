using UnityEngine;

namespace Zaomeng.Systems.Talisman
{
    public sealed class TalismanFragmentDef
    {
        public string flagId;
        public string name;
        public string partLabel;
        public string sourceBossId;
        public string sourceDesc;
    }

    public sealed class TalismanDef
    {
        public string id;
        public string name;
        public string rarityLabel;
        public int rarityTier; // 1=精良, 2=仙品, 3=神珍预留
        public string iconResource;
        public float cooldownSec;
        public float manaCost;
        public int forgeEssenceCost;
        public string activeTitle;
        public string activeDesc;
        public string lore;
        public string unlockSource;
        public bool reservedFutureChapter;
        public Color accentColor;
        public TalismanFragmentDef[] forgeFragments;
    }

    /// <summary>
    /// 独立《西游法宝》目录（严格遵循「一章一宝」克制节奏，与「珍玩/佩饰」解耦）：
    /// - 九重天篇章（第一章）仅可实际获得 1 件本篇代表法宝：【宣花聚灵葫芦】（击败巨灵神或完成四秘境考验解锁）；
    /// - 雷泽紫金铃（妖王篇）、混元珍珠伞（南天门四大天王篇）、太阴芭蕉扇（火焰山篇）全部锁为后续篇章预留鉴赏。
    /// </summary>
    public static class TalismanCatalog
    {
        public const string IdGourd = "T_GOURD";
        public const string IdThunderBell = "T_THUNDER_BELL";
        public const string IdPearlUmbrella = "T_PEARL_UMBRELLA";
        public const string IdBananaFan = "T_BANANA_FAN";

        public static readonly TalismanDef[] All =
        {
            new TalismanDef
            {
                id = IdGourd,
                name = "宣花聚灵葫芦",
                rarityLabel = "九重天唯一 · 四秘合铸",
                rarityTier = 2,
                iconResource = "UI/Sanctum/Talismans/talisman_gourd",
                cooldownSec = 24f,
                manaCost = 10f,
                forgeEssenceCost = 240,
                activeTitle = "祭宝 · 吸灵济气",
                activeDesc = "按 [Y] 祭起葫芦吞纳周身山泽灵气：瞬回 32% 气血与 40 点法力，并在 6 秒内额外提升 15% 暴击率（四秘亲手合铸者冷却再缩 4 秒至 20 秒）。",
                lore = "九重天篇章唯一法宝：须遍历四处偏路秘境，分斩四方异兽集齐「胚 / 塞 / 箍 / 绦」四件秘材后炉火合铸而成（若直破第九重巨灵神亦可补齐残材）。",
                unlockSource = "遍历九重天四大偏路隐藏秘境集齐 4 枚铸材合铸 · 或击败第九重巨灵神补齐",
                reservedFutureChapter = false,
                accentColor = new Color(0.90f, 0.56f, 0.34f, 1f),
                forgeFragments = new[]
                {
                    new TalismanFragmentDef { flagId = "TALISMAN_MAT:T_GOURD:1", name = "古葫青藤胚", partLabel = "灵葫之身", sourceBossId = "MON_TULOU_ALPHA", sourceDesc = "第二重偏路秘境 · 苍角土蝼首" },
                    new TalismanFragmentDef { flagId = "TALISMAN_MAT:T_GOURD:2", name = "玉露净瓶塞", partLabel = "聚灵之口", sourceBossId = "MON_QINYUAN_MATRIARCH", sourceDesc = "偏路秘境 · 玄尾钦原王" },
                    new TalismanFragmentDef { flagId = "TALISMAN_MAT:T_GOURD:3", name = "赤火铜云箍", partLabel = "束腰之环", sourceBossId = "MON_BIFANG_WARDEN", sourceDesc = "第四重炎火秘境 · 毕方影" },
                    new TalismanFragmentDef { flagId = "TALISMAN_MAT:T_GOURD:4", name = "九霄雷丝绦", partLabel = "佩宝之绳", sourceBossId = "MON_KUI_THUNDER", sourceDesc = "第六重雷泽秘境 · 夔影" }
                }
            },
            new TalismanDef
            {
                id = IdThunderBell,
                name = "雷泽紫金铃",
                rarityLabel = "仙品 · 后续篇章",
                rarityTier = 2,
                iconResource = "UI/Sanctum/Talismans/talisman_thunder_bell",
                cooldownSec = 28f,
                manaCost = 22f,
                activeTitle = "祭宝 · 紫电惊魂",
                activeDesc = "祭出紫金神铃摇动三界雷火震波，重创并震慑周围妖邪（留待后续西行妖王篇章解锁）。",
                lore = "太清圣人八卦炉中所炼紫金神铃，晃一晃生烟生火生雷电。九重天阶段仅列卷鉴赏，留待后续正传篇章亲夺。",
                unlockSource = "后续篇章 · 西行妖王主线解锁",
                reservedFutureChapter = true,
                accentColor = new Color(0.68f, 0.58f, 0.94f, 1f)
            },
            new TalismanDef
            {
                id = IdPearlUmbrella,
                name = "混元珍珠伞",
                rarityLabel = "神珍 · 南天门篇",
                rarityTier = 3,
                iconResource = "UI/Sanctum/Talismans/talisman_pearl_umbrella",
                cooldownSec = 34f,
                manaCost = 26f,
                activeTitle = "祭宝 · 混元护罩",
                activeDesc = "撑开多闻天王混元法伞护体，格挡高额伤害并将余威反震近敌（留待南天门四大天王篇章解锁）。",
                lore = "北方多闻天王镇门重宝，伞骨缀满东海明珠，撑开时天昏地暗、水火不侵。须待踏入南天门直面四大天王后方可夺得。",
                unlockSource = "后续篇章 · 南天门四大天王主线解锁",
                reservedFutureChapter = true,
                accentColor = new Color(0.54f, 0.86f, 0.82f, 1f)
            },
            new TalismanDef
            {
                id = IdBananaFan,
                name = "太阴芭蕉扇",
                rarityLabel = "神珍 · 后续篇章",
                rarityTier = 3,
                iconResource = "UI/Sanctum/Talismans/talisman_banana_fan",
                cooldownSec = 36f,
                manaCost = 30f,
                activeTitle = "祭宝 · 一扇息火",
                activeDesc = "昆仑山后自混沌开辟以来天地产成之灵宝，一扇阴风万里，熄八百里烈焰、卷飞满天星宿（留待后续火焰山 / 天庭篇章解锁）。",
                lore = "太阴之精叶，能灭火气、卷狂澜。九重天阶段仅列卷鉴赏，留待后续正传主线亲自夺取。",
                unlockSource = "后续篇章 · 火焰山 / 天庭三十三天主线解锁",
                reservedFutureChapter = true,
                accentColor = new Color(0.92f, 0.76f, 0.42f, 1f)
            }
        };

        public static TalismanDef Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Length; i++)
                if (All[i].id == id) return All[i];
            return null;
        }
    }
}
