using UnityEngine;

namespace Zaomeng
{
    /// <summary>技能标识。普攻不在池内（永远可用）。</summary>
    public enum SkillId
    {
        None = 0,
        FlameDash = 1,      // 缩地神行：疾闪突进无敌
        EyeBeam = 2,        // 火眼金睛：锁定最近目标 3 连击
        FlameStorm = 3,     // 棒扫八荒：旋棒震开周围妖物
        SeventyTwo = 4,     // 身外身法：化影前突多段连击
        FireDemonSlash = 5, // 腾云九击：腾空九连击 + 落地重劈
        CloudSomersault = 6 // 筋斗云：高速位移 + 云气
    }

    public class SkillInfo
    {
        public SkillId id;
        public string name;
        public string desc;
        public float manaCost;
        public int unlockKills;   // 击杀多少敌人后解锁（0 = 初始拥有）
        public KeyCode defaultKey;

        // ---- 招式意境图（14/14 独立宋画水墨壁画）、所属脉络与双重「法诀」变招 ----
        public string artResource;     // Resources/UI3A/Mindscape/MS_Main_...
        public string visualCaption;   // 意境题注
        public string sealGlyph;       // 朱砂小印单字（火 / 睛 / 棒 / 影 / 斩 / 云）
        public string lineageName;     // 所属修行脉络
        public string fajueAName;      // 法诀甲名称（偏向伤害/爆发）
        public string fajueADesc;      // 法诀甲说明
        public string fajueBName;      // 法诀乙名称（偏向省蓝/机动）
        public string fajueBDesc;      // 法诀乙说明
    }

    /// <summary>技能表：所有可装配神通、14/14 独立影画壁画与双重法诀变招。</summary>
    public static class SkillBook
    {
        public static readonly SkillInfo[] All =
        {
            new SkillInfo
            {
                id = SkillId.FlameDash, name = "缩地神行",
                desc = "化焰疾掠穿敌阵，突进全程无敌并撞散沿途妖邪阵脚。",
                manaCost = 20f, unlockKills = 0, defaultKey = KeyCode.E,
                artResource = "UI3A/Mindscape/MS_Main_FlameDash",
                visualCaption = "招式意境 · 疾闪灼痕", sealGlyph = "火", lineageName = "丹炉真火",
                fajueAName = "焚影", fajueADesc = "残影灼痕伤害 +18%，破盾势更盛",
                fajueBName = "瞬身", fajueBDesc = "法力消耗降低 25%，起手更为轻灵"
            },
            new SkillInfo
            {
                id = SkillId.EyeBeam, name = "火眼金睛",
                desc = "双目绽裂赤金真芒，锁定前方最近妖物连续三段贯穿打击。",
                manaCost = 45f, unlockKills = 3, defaultKey = KeyCode.Q,
                artResource = "UI3A/Mindscape/MS_Main_EyeBeam",
                visualCaption = "招式意境 · 金芒穿雾", sealGlyph = "睛", lineageName = "丹炉真火",
                fajueAName = "破妄", fajueADesc = "金芒贯体伤害 +20%，专克空中与远距妖物",
                fajueBName = "凝眸", fajueBDesc = "法力消耗降低 22%，更快衔接下轮连招"
            },
            new SkillInfo
            {
                id = SkillId.FlameStorm, name = "棒扫八荒",
                desc = "高速旋舞金箍棒卷起三段罡炎火涡，震开并灼烧周身围敌。",
                manaCost = 35f, unlockKills = 0, defaultKey = KeyCode.R,
                artResource = "UI3A/Mindscape/MS_Main_FlameStorm",
                visualCaption = "招式意境 · 旋棒火涡", sealGlyph = "棒", lineageName = "丹炉真火",
                fajueAName = "燎原", fajueADesc = "三段罡炎伤害 +18%，群体压制力倍增",
                fajueBName = "卸锋", fajueBDesc = "法力消耗降低 24%，适合混战高频清场"
            },
            new SkillInfo
            {
                id = SkillId.SeventyTwo, name = "身外身法",
                desc = "拔毫毛化影前突施展多段连击，每步留金毛残影协力合击。",
                manaCost = 40f, unlockKills = 6, defaultKey = KeyCode.F,
                artResource = "UI3A/Mindscape/MS_Main_SeventyTwo",
                visualCaption = "招式意境 · 毫毛化影", sealGlyph = "影", lineageName = "大圣变化",
                fajueAName = "众相", fajueADesc = "分身合击威力 +20%，连段压迫感拉满",
                fajueBName = "化虚", fajueBDesc = "法力消耗降低 22%，便于反复游斗拉扯"
            },
            new SkillInfo
            {
                id = SkillId.FireDemonSlash, name = "腾云九击",
                desc = "腾空跃起连施九式神棍，终式化巨型赤金弧斩破空劈落。",
                manaCost = 55f, unlockKills = 15, defaultKey = KeyCode.T,
                artResource = "UI3A/Mindscape/MS_Main_FireDemonSlash",
                visualCaption = "招式意境 · 破空弧斩", sealGlyph = "斩", lineageName = "丹炉真火",
                fajueAName = "焚天", fajueADesc = "终式下劈伤害 +22%，专打破防大爆发",
                fajueBName = "连云", fajueBDesc = "法力消耗降低 20%，缩短大招周转真空"
            },
            new SkillInfo
            {
                id = SkillId.CloudSomersault, name = "筋斗云",
                desc = "唤起昆仑墨玉祥云疾掠穿阵，借风越壑、进退十万八千里。",
                manaCost = 30f, unlockKills = 10, defaultKey = KeyCode.G,
                artResource = "UI3A/Mindscape/MS_Main_CloudSomersault",
                visualCaption = "招式意境 · 踏云破风", sealGlyph = "云", lineageName = "筋斗御云",
                fajueAName = "雷动", fajueADesc = "云气冲击伤害 +20%，穿阵直取敌后",
                fajueBName = "乘风", fajueBDesc = "法力消耗降低 28%，纵跃赶路更省力"
            }
        };

        public static SkillInfo Get(SkillId id)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].id == id) return All[i];
            return null;
        }

        public static string NameOf(SkillId id)
        {
            var info = Get(id);
            return info != null ? info.name : "空";
        }
    }
}
