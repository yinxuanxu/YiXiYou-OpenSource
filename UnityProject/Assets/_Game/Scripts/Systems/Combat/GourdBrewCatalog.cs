using UnityEngine;

namespace Zaomeng.Systems.Combat
{
    public sealed class GourdWineDef
    {
        public string id;
        public string name;
        public string subtitle;
        public int maxCharges;
        public float healPercent;
        public float flatManaRestore;
        public float attackBonusPct;
        public float attackBonusDuration;
        public Color accentColor;
        public string summary;
    }

    public sealed class GourdSoakDef
    {
        public string id;
        public string name;
        public string tag;
        public string desc;
        public Color accentColor;
    }

    /// <summary>
    /// 《忆西游》土地庙「葫芦调酒 / 泡酒物」东方奇珍目录（4 款仙酿 + 6 枚奇珍泡酒物，默认全开放自由配装）。
    /// </summary>
    public static class GourdBrewCatalog
    {
        public const string WineCoconut = "wine_coconut";
        public const string WinePine = "wine_pine";
        public const string WineCarefree = "wine_carefree";
        public const string WineDragon = "wine_dragon";

        public const string SoakIronNeedle = "soak_iron_needle";
        public const string SoakTurtleTear = "soak_turtle_tear";
        public const string SoakTigerRelic = "soak_tiger_relic";
        public const string SoakLingzhi = "soak_lingzhi";
        public const string SoakJadeLotus = "soak_jade_lotus";
        public const string SoakCraneFeather = "soak_crane_feather";

        public static readonly GourdWineDef[] Wines =
        {
            new GourdWineDef
            {
                id = WineCoconut,
                name = "椰子酒 · 五年陈",
                subtitle = "清甘稳健 · 五口",
                maxCharges = 5,
                healPercent = 0.42f,
                flatManaRestore = 0f,
                attackBonusPct = 0f,
                attackBonusDuration = 0f,
                accentColor = new Color(0.92f, 0.78f, 0.42f, 1f),
                summary = "每口即回 42% 气血，共 5 口，百搭稳健"
            },
            new GourdWineDef
            {
                id = WinePine,
                name = "松醪仙酿",
                subtitle = "气法双补 · 五口",
                maxCharges = 5,
                healPercent = 0.32f,
                flatManaRestore = 28f,
                attackBonusPct = 0f,
                attackBonusDuration = 0f,
                accentColor = new Color(0.52f, 0.84f, 0.78f, 1f),
                summary = "每口即回 32% 气血与 28 法力，奇术续航首选"
            },
            new GourdWineDef
            {
                id = WineCarefree,
                name = "无忧醑",
                subtitle = "危境回春 · 四口",
                maxCharges = 4,
                healPercent = 0.60f,
                flatManaRestore = 0f,
                attackBonusPct = 0f,
                attackBonusDuration = 0f,
                accentColor = new Color(0.95f, 0.56f, 0.36f, 1f),
                summary = "每口瞬间回复 60% 气血，残血绝境一口抬满"
            },
            new GourdWineDef
            {
                id = WineDragon,
                name = "龙膏烈酒",
                subtitle = "烈焰狂战 · 四口",
                maxCharges = 4,
                healPercent = 0.36f,
                flatManaRestore = 0f,
                attackBonusPct = 0.18f,
                attackBonusDuration = 12f,
                accentColor = new Color(0.98f, 0.40f, 0.22f, 1f),
                summary = "每口回 36% 气血，并在 12 秒内提升 18% 棍击伤害"
            }
        };

        public static readonly GourdSoakDef[] Soaks =
        {
            new GourdSoakDef
            {
                id = SoakIronNeedle,
                name = "铁骨银针",
                tag = "霸体减伤",
                desc = "饮酒后 4 秒获得霸体护身，受伤减免 35%，顶招硬喝无惧打断",
                accentColor = new Color(0.86f, 0.80f, 0.64f, 1f)
            },
            new GourdSoakDef
            {
                id = SoakTurtleTear,
                name = "龟泪凝露",
                tag = "涌泉回法",
                desc = "饮酒额外恢复 22 法力，且 6 秒内每秒持续涌回法力",
                accentColor = new Color(0.48f, 0.82f, 0.92f, 1f)
            },
            new GourdSoakDef
            {
                id = SoakTigerRelic,
                name = "虎舍利",
                tag = "暴击斗意",
                desc = "饮酒瞬注 +55 如意斗意，且 10 秒内暴击率额外提升 +18%",
                accentColor = new Color(1.0f, 0.78f, 0.26f, 1f)
            },
            new GourdSoakDef
            {
                id = SoakLingzhi,
                name = "紫纹灵芝",
                tag = "甘露缓回",
                desc = "饮酒后 6 秒内持续缓回 21% 最大气血，拉满长线续航",
                accentColor = new Color(0.66f, 0.88f, 0.56f, 1f)
            },
            new GourdSoakDef
            {
                id = SoakJadeLotus,
                name = "火枣冰莲",
                tag = "清瘟抗煞",
                desc = "饮酒立刻驱散灼烧/冻伤/雷痹，且 10 秒内全伤害减免 30%",
                accentColor = new Color(0.76f, 0.68f, 0.96f, 1f)
            },
            new GourdSoakDef
            {
                id = SoakCraneFeather,
                name = "清风鹤羽",
                tag = "身轻如燕",
                desc = "饮酒后 8 秒内移速 +16%，闪避气力消耗减半",
                accentColor = new Color(0.74f, 0.92f, 0.86f, 1f)
            }
        };

        public static GourdWineDef GetWine(string id)
        {
            if (!string.IsNullOrEmpty(id))
            {
                for (int i = 0; i < Wines.Length; i++)
                    if (Wines[i].id == id) return Wines[i];
            }
            return Wines[0];
        }

        public static GourdSoakDef GetSoak(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Soaks.Length; i++)
                if (Soaks[i].id == id) return Soaks[i];
            return null;
        }
    }
}
