using System.Collections.Generic;

namespace Zaomeng
{
    public enum LoreKind
    {
        Stele,
        Scroll,
        Mural
    }

    public sealed class LoreEntry
    {
        public string Id;
        public LoreKind Kind;
        public string Title;
        public string Subtitle;
        public string SealText;
        public string Body;
        public string Footer;
        public string PromptLabel;
        public string AudioPath;
        public string PrevId;
        public string NextId;
    }

    /// <summary>
    /// 忆西游 · 石碑铭文与生死簿字卷总录。
    /// 每块石碑、每页生死簿与残录均有独立文案，严禁复用。
    /// </summary>
    public static class LoreLibrary
    {
        static readonly Dictionary<string, LoreEntry> Entries = new Dictionary<string, LoreEntry>
        {
            // =================================================================
            // 一、十八狱 · 段一（幽冥灯阶）4 座石碑
            // =================================================================
            ["stele_hell_18"] = new LoreEntry
            {
                Id = "stele_hell_18",
                Kind = LoreKind.Stele,
                Title = "幽冥引魂界碑",
                Subtitle = "第十八狱 · 幽冥灯阶",
                SealText = "阴司",
                PromptLabel = "观览 · 幽冥引魂界碑",
                Body =
                    "过奈何，越转轮，自此以下，乃十八折阴司深阶。\n\n" +
                    "幽冥雾重，凡生灵误堕此处者，须循石台引魂灯火拾级而上。灯影所及，石阶自稳；若贪望雾外深渊，失足便回前阶。\n\n" +
                    "旧例：入此界者，皆由牛头马面押解，持符验籍而后行。今碑文犹在，押司无踪，独余灯火长明，似待故人重登。",
                Footer = "—— 阴司地界立 · 转轮殿外首碑"
            },
            ["stele_hell_17"] = new LoreEntry
            {
                Id = "stele_hell_17",
                Kind = LoreKind.Stele,
                Title = "冥灯司夜碑",
                Subtitle = "第十七狱 · 幽冥灯阶",
                SealText = "司夜",
                PromptLabel = "观览 · 冥灯司夜碑",
                Body =
                    "石台之侧，置铜环冥灯，以幽潭沉油为薪，千年不熄，唯易为阴风所翳。\n\n" +
                    "凡行者过此，若见灯焰昏暗，可以金铁兵刃轻叩灯身。一叩定魂，二叩驱雾，灯明则旧栈暗路自现于前。\n\n" +
                    "切记：灯火只照归途，不渡妄念。莫与无名孤影对语，唯以足下石台为凭。",
                Footer = "—— 司夜判官勒石 · 第十七狱"
            },
            ["stele_hell_16"] = new LoreEntry
            {
                Id = "stele_hell_16",
                Kind = LoreKind.Stele,
                Title = "阴司勾魂律碑",
                Subtitle = "第十六狱 · 幽冥灯阶",
                SealText = "判律",
                PromptLabel = "观览 · 阴司勾魂律碑",
                Body =
                    "十殿置簿，分录天地人畜蠃鳞毛羽昆。寿尽则勾，善恶各归其曹，自盘古开天以来未尝或爽。\n\n" +
                    "唯昔年花果山有一石猴，持如意铁棒直闯森罗宝殿，喝退十王，强索毛虫之簿，以朱笔尽勾猴属之名，笑称「了账，了账，今番不伏你管了」。\n\n" +
                    "碑阴犹存一寸凹痕，相传乃大圣拂袖离殿时，铁棒斜磕所致。后人过此，莫敢轻拭其尘。",
                Footer = "—— 森罗律曹记 · 碑阴存铁棒旧痕"
            },
            ["stele_hell_15"] = new LoreEntry
            {
                Id = "stele_hell_15",
                Kind = LoreKind.Stele,
                Title = "断崖炉火戒碑",
                Subtitle = "第十五狱 · 灯阶尽处",
                SealText = "戒行",
                PromptLabel = "观览 · 断崖炉火戒碑",
                Body =
                    "自此向上，幽灯渐稀，地火自裂谷蒸腾，乃熔火断崖之境。\n\n" +
                    "崖壁斜插玄铁巨刃，悬盆烈焰灼人眉睫。行至第十二狱，绝壁断路，唯铁索悬桥横跨火隙。\n\n" +
                    "悬桥平时高悬崖畔，须寻平台外沿之饕餮火鼎绞盘，以兵刃击转滚筒，方得落桥通行。火毒虽烈，却炼真金；勇进者自渡。",
                Footer = "—— 熔火界首戒铭 · 第十五狱"
            },

            // =================================================================
            // 二、十八狱 · 段四（破暗天光道）3 座石碑
            // =================================================================
            ["stele_hell_04"] = new LoreEntry
            {
                Id = "stele_hell_04",
                Kind = LoreKind.Stele,
                Title = "破暗还阳碑",
                Subtitle = "第四狱 · 破暗天光道",
                SealText = "破暗",
                PromptLabel = "观览 · 破暗还阳碑",
                Body =
                    "出寒冰镜渊，碎立冰、破幻壁、照孽镜而不迷其心者，始见此碑。\n\n" +
                    "抬头仰望，苍穹岩隙已透一线微白。千年不生草木之幽冥石缘，至此竟有青苔垂蔓，皆因阳气下渗之故。\n\n" +
                    "前路尚有鬼门双关，然暗夜已尽大半。行者至此，当整顿衣甲，敛气凝神，以迎天光。",
                Footer = "—— 破暗道初碑 · 第四狱"
            },
            ["stele_hell_03"] = new LoreEntry
            {
                Id = "stele_hell_03",
                Kind = LoreKind.Stele,
                Title = "鬼门镇关铭",
                Subtitle = "第三狱 · 鬼门关前",
                SealText = "镇关",
                PromptLabel = "观览 · 鬼门镇关铭",
                Body =
                    "双柱擎天，金匾高悬，此乃阴阳交界之「鬼门关」。\n\n" +
                    "世人但知鬼门易入难出，盖因魂魄沉重，执念牵缠，甫近关门即为青铜镇关鼎所摄。唯已销死籍、心火不灭、身负灵蕴者，方能昂首穿关。\n\n" +
                    "关旁石壁多生障眼虚影，若有异光微颤，不妨一棒试之，虚实立判。",
                Footer = "—— 鬼门守关铭 · 第三狱"
            },
            ["stele_hell_01"] = new LoreEntry
            {
                Id = "stele_hell_01",
                Kind = LoreKind.Stele,
                Title = "出幽入明碑",
                Subtitle = "第一狱 · 还阳石廊",
                SealText = "还阳",
                PromptLabel = "观览 · 出幽入明碑",
                Body =
                    "十八狱至此而终，循还阳石廊直上，即可重返人间白昼。\n\n" +
                    "幽冥一遭，过灯阶、涉熔火、照寒镜、穿鬼门，所历非独山川险阻，亦是照见本心之途。人间之上，尚有九重天阶，妖云未散，金顶高悬。\n\n" +
                    "大圣既已出幽入明，愿此去棍扫乾坤，莫负当年花果山一念自在。",
                Footer = "—— 十八狱终碑 · 还阳廊口立"
            },

            // =================================================================
            // 三、生死簿残页（4 卷）
            // =================================================================
            ["ledger_0"] = new LoreEntry
            {
                Id = "ledger_0",
                Kind = LoreKind.Scroll,
                Title = "生死簿残页 · 卷一",
                Subtitle = "魂字第一千三百五十号 · 幽灯名籍",
                SealText = "幽簿",
                PromptLabel = "展卷 · 生死簿残页（卷一）",
                Body =
                    "【魂字第一千三百五十号】\n" +
                    "名籍：孙悟空，乃天产石猴，居东胜神洲傲来国花果山水帘洞。\n" +
                    "阳寿：该寿三百四十二岁，善终。\n\n" +
                    "【朱批残墨】\n" +
                    "「……原墨未干，忽有金光破纸，勾魂笔折作两截。此猴不入五行，不在三界常例，冥灯虽引其路，旧名虽犹在册，然判官不敢复添一划……」",
                Footer = "幽冥灯阶残页 · 四卷之一"
            },
            ["ledger_1"] = new LoreEntry
            {
                Id = "ledger_1",
                Kind = LoreKind.Scroll,
                Title = "生死簿残页 · 卷二",
                Subtitle = "幽司追捕密录 · 铁索焦录",
                SealText = "焦录",
                PromptLabel = "展卷 · 生死簿残页（卷二）",
                Body =
                    "【阴司追记 · 纸角焦残】\n" +
                    "勾死人奉十殿敕令，持玄铁锁链潜赴傲来，趁其醉卧松阴，套魂归府。不料行至幽冥界牌，此猴翻身掣出绣花金针，迎风晃作碗口粗细铁棒，直打入森罗殿中。\n\n" +
                    "【朱批残墨】\n" +
                    "「铁索沉江，朱批已半残。断崖熔火虽可熔金化铁，却锁不住天地灵猴一念顽心。十王议曰：与其硬拘，不如任其自渡十八狱。」",
                Footer = "熔火断崖残页 · 四卷之二"
            },
            ["ledger_2"] = new LoreEntry
            {
                Id = "ledger_2",
                Kind = LoreKind.Scroll,
                Title = "生死簿残页 · 卷三",
                Subtitle = "孽镜台勘验录 · 镜中无影",
                SealText = "镜录",
                PromptLabel = "展卷 · 生死簿残页（卷三）",
                Body =
                    "【第七狱 · 孽镜台验状】\n" +
                    "凡幽魂登台，乌铜孽镜必映其前生善恶，纤毫毕现，无一得免。独此猴立于冰渊镜前，镜面寒雾骤散，竟无皮囊身影，唯映出一块补天顽石与漫天星河。\n\n" +
                    "【朱批残墨】\n" +
                    "「镜中无影，墨里有前身。非无因果，乃因果未定。冰壁虽可封道，岂能封得住火眼金睛？记此一笔，以俟来日。」",
                Footer = "寒冰镜渊残页 · 四卷之三"
            },
            ["ledger_3"] = new LoreEntry
            {
                Id = "ledger_3",
                Kind = LoreKind.Scroll,
                Title = "生死簿残页 · 卷四",
                Subtitle = "森罗销籍尾记 · 鬼门余墨",
                SealText = "销籍",
                PromptLabel = "展卷 · 生死簿残页（卷四）",
                Body =
                    "【终卷 · 朱笔急书】\n" +
                    "猿属诸名既已一笔勾销，阴司难留，鬼门将启。然天庭震怒，必遣诸天神将与妖魔截于九重天阶之上。\n\n" +
                    "【朱批残墨】\n" +
                    "「鬼门回望，一笔出阴司。四卷残页原乃幽冥灵蕴所聚，若得尽数展阅，散逸之灵蕴自当重归大圣真身，助其破九重云雾，直上金顶。」",
                Footer = "破暗天光道残页 · 四卷之四"
            },

            // =================================================================
            // 四、转轮殿上层 · 转轮殿残录（1 卷）
            // =================================================================
            ["wheel_hall_record"] = new LoreEntry
            {
                Id = "wheel_hall_record",
                Kind = LoreKind.Scroll,
                Title = "转轮殿残录",
                Subtitle = "第十殿守殿手札 · 旧栈秘记",
                SealText = "转轮",
                PromptLabel = "展卷 · 转轮殿残录",
                Body =
                    "【第十殿 · 守殿小吏手札】\n" +
                    "转轮王主六道轮回，殿外旧栈原为巡夜冥差往来捷径。自十八狱灵脉动荡，栈道隐于幽暗，唯有以兵刃连叩双盏冥灯，借灯焰引魂，方能重现壁龛旧录。\n\n" +
                    "殿中封存一缕无主灵蕴，本留予有缘破雾者。前去阳世之岩阶就在上方，过此一关，天风浩荡，愿君慎行。",
                Footer = "转轮殿旧栈壁龛 · 守殿手札"
            },

            // =================================================================
            // 五、九重天沿途古碑 / 铜碑（3 座）
            // =================================================================
            ["stele_heaven_t2"] = new LoreEntry
            {
                Id = "stele_heaven_t2",
                Kind = LoreKind.Stele,
                Title = "石林古道苔碑",
                Subtitle = "第二重 · 石林天阶",
                SealText = "天阶",
                PromptLabel = "观览 · 石林古道苔碑",
                Body =
                    "过云海松枝，入第二重石林天阶。此处剑峰林立，昔年飞渡左崖之铁索悬桥久已崩断，乱石悬空，难容立足。\n\n" +
                    "前代登天苦行者，遂于右侧青苔峭壁间凿石为梯，贴崖绕行十余丈，得以复接天阶正道。\n\n" +
                    "石滑雾浓，然心定则步稳。过此石林，便是云台险隘，切勿轻敌。",
                Footer = "—— 第二重石林古道立 · 苔痕斑驳"
            },
            ["stele_heaven_t6_l"] = new LoreEntry
            {
                Id = "stele_heaven_t6_l",
                Kind = LoreKind.Stele,
                Title = "紫电引雷铭 · 左碑",
                Subtitle = "第六重 · 雷暴紫电",
                SealText = "雷敕",
                PromptLabel = "观览 · 紫电引雷铭（左）",
                Body =
                    "雷部奉敕，于第六重天道两侧铸双铜碑柱，上承九霄紫电，下接玄铜地阵，以试登天者筋骨。\n\n" +
                    "凡雷云聚顶之时，紫晶雷核必先鸣动，地面铜纹骤亮。见光即须疾步闪避，切忌贪招滞留阵心。\n\n" +
                    "铜柱虽寒，能引天威；行者若识其律，反可借雷势破阵而过。",
                Footer = "—— 雷部引雷左碑 · 青铜铸铭"
            },
            ["stele_heaven_t6_r"] = new LoreEntry
            {
                Id = "stele_heaven_t6_r",
                Kind = LoreKind.Stele,
                Title = "紫电引雷铭 · 右碑",
                Subtitle = "第六重 · 雷暴紫电",
                SealText = "天威",
                PromptLabel = "观览 · 紫电引雷铭（右）",
                Body =
                    "天雷非独诛邪，亦以淬炼金身。凡历九重劫难而至此境者，雷云裂空，顶上巨灵神早闻风声。\n\n" +
                    "过此双碑，破百丈雷云，前路即玉槛瑶台、天街朱廊、阊阖双阙，直面天庭先锋巨灵神。望行者蓄足灵蕴，整备法宝丹药，勿令前功尽弃于临门一步。",
                Footer = "—— 雷部引雷右碑 · 青铜铸铭"
            },

            // =================================================================
            // 六、转轮殿六联浮雕壁画《大圣幽冥六景长卷》
            // =================================================================
            ["mural_01"] = new LoreEntry
            {
                Id = "mural_01",
                Kind = LoreKind.Mural,
                Title = "第一景 · 松阴勾魂",
                Subtitle = "转轮殿西壁 · 上篇（一 / 六）",
                PromptLabel = "瞻仰壁画 · 松阴勾魂（一 / 六）",
                Body = "花果山古松苍翠，石猴怀抱酒葫芦醉卧石畔。幽冥残月之下，黑白无常自雾中潜至，手执玄铁锁链，欲趁其酣眠套魂入阴司。",
                AudioPath = "Audio/Murals/mural_01",
                PrevId = "mural_06",
                NextId = "mural_02"
            },
            ["mural_02"] = new LoreEntry
            {
                Id = "mural_02",
                Kind = LoreKind.Mural,
                Title = "第二景 · 大闹森罗",
                Subtitle = "转轮殿西壁 · 上篇（二 / 六）",
                PromptLabel = "瞻仰壁画 · 大闹森罗（二 / 六）",
                Body = "行至幽冥界牌，石猴翻身掣出如意金箍棒，直闯森罗宝殿。一棒横扫，旌幡翻卷，十殿阎王惊避案后，再无一人敢上前阻拦。",
                AudioPath = "Audio/Murals/mural_02",
                PrevId = "mural_01",
                NextId = "mural_03"
            },
            ["mural_03"] = new LoreEntry
            {
                Id = "mural_03",
                Kind = LoreKind.Mural,
                Title = "第三景 · 朱笔销籍",
                Subtitle = "转轮殿西壁 · 上篇（三 / 六）",
                PromptLabel = "瞻仰壁画 · 朱笔销籍（三 / 六）",
                Body = "大圣立于香案前，强索生死之簿，提朱笔一划勾销猿属诸名。纸页裂处金光四射，远处转轮巨轮转动，奈何黑河幽幽流淌。",
                AudioPath = "Audio/Murals/mural_03",
                PrevId = "mural_02",
                NextId = "mural_04"
            },
            ["mural_04"] = new LoreEntry
            {
                Id = "mural_04",
                Kind = LoreKind.Mural,
                Title = "第四景 · 灯阶熔火",
                Subtitle = "转轮殿东壁 · 下篇（四 / 六）",
                PromptLabel = "瞻仰壁画 · 灯阶熔火（四 / 六）",
                Body = "出转轮殿，过奈何桥，前路便是十八折幽冥深阶。引魂灯火蜿蜒向上，熔火断崖裂谷灼天，唯铁索悬桥横跨火渊，大圣扛棒独行。",
                AudioPath = "Audio/Murals/mural_04",
                PrevId = "mural_03",
                NextId = "mural_05"
            },
            ["mural_05"] = new LoreEntry
            {
                Id = "mural_05",
                Kind = LoreKind.Mural,
                Title = "第五景 · 寒渊孽镜",
                Subtitle = "转轮殿东壁 · 下篇（五 / 六）",
                PromptLabel = "瞻仰壁画 · 寒渊孽镜（五 / 六）",
                Body = "入寒冰镜渊，冰瀑垂悬。大圣立于古铜孽镜台前，镜面寒雾骤散，竟不映皮囊身影，唯见一块补天顽石悬于漫天星河之中。",
                AudioPath = "Audio/Murals/mural_05",
                PrevId = "mural_04",
                NextId = "mural_06"
            },
            ["mural_06"] = new LoreEntry
            {
                Id = "mural_06",
                Kind = LoreKind.Mural,
                Title = "第六景 · 破关登天",
                Subtitle = "转轮殿东壁 · 下篇（六 / 六）",
                PromptLabel = "瞻仰壁画 · 破关登天（六 / 六）",
                Body = "历尽十八狱，大圣昂首迈出鬼门双柱牌坊。一线天光破暗倾泻，关外云海翻涌，九重天阶直上凌霄，前路征程自此而始。",
                AudioPath = "Audio/Murals/mural_06",
                PrevId = "mural_05",
                NextId = "mural_01"
            }
        };

        public static LoreEntry Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return Entries.TryGetValue(id, out var e) ? e : null;
        }

        public static LoreEntry GetLedgerPage(int page)
        {
            return Get("ledger_" + page);
        }
    }
}
