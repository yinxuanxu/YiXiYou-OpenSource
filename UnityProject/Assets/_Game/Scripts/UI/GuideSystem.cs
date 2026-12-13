using UnityEngine;
using UnityEngine.UI;
using Zaomeng.UI3A;

namespace Zaomeng
{
    public sealed class GuideEntry
    {
        public int Bit;
        public string Id;
        public string Category;
        public string Title;
        public string KeyHint;
        public string Summary;
        public string Detail;
    }

    /// <summary>
    /// 《游历指南》玩法教学与图鉴系统（类似原神/鸣潮）：
    /// - 首次遇见新玩法/机关时自动弹出一次教学卡片，看完后永久记录，后续再遇到不再弹窗打扰；
    /// - 任意时候按 `~`（BackQuote）可打开完整指南图鉴随时重阅，保留 H 键给后续法宝系统。
    /// </summary>
    public sealed class GuideSystem : MonoBehaviour
    {
        public static readonly GuideEntry[] All =
        {
            new GuideEntry
            {
                Bit = 0, Id = "combat", Category = "战斗法门", Title = "身法、技能与行囊",
                KeyHint = "左键 普攻五连  ·  Shift 闪避  ·  长按右键 如意蓄力  ·  V 神通  ·  B 总卷  ·  ~ 指南",
                Summary = "习得基础五连棍法、如意蓄力、奇术神通与披挂总卷，方能闯过幽冥十八狱与九重天阶。",
                Detail =
                    "• 普攻五连可击碎障碍、敲击机关并积攒「如意斗意」；长按右键可施展三境「大小随心 · 擎天如意击」。\n" +
                    "• 按 V 键进入「金缮破墨 · 神通」总卷修炼 14 门神通；按 B 键步入 3D 暗棚更换披挂与法宝。\n" +
                    "• 按 Z 定身 / X 火眼 / T 铜头铁臂 / H 安身法 / Y 祭出法宝 / G 破防处决；全面支持 Xbox/PS 手柄。\n" +
                    "• 随时按 ~ 键（Esc 下方波浪键）重阅本《游历指南》。"
            },
            new GuideEntry
            {
                Bit = 9, Id = "seethrough_spin", Category = "战斗法门", Title = "三棍势（劈/立/戳）、切手识破与移动棍花",
                KeyHint = "F1/F2/F3 或 N（手柄十字键）切三势  ·  轻击中右键切手  ·  长按 LeftCtrl / LT+RB 棍花",
                Summary = "劈棍识破、立棍凌空避扫、戳棍退寸进尺三势随心切换，配合移动棍花弹矢反杀与「危」字读招。",
                Detail =
                    "• 【劈棍势（F1 / 十字键左）】：可边奔跑边蓄力重劈；轻击连段中点按右键发动「破棍式」，在 0.38s 窗内撞上敌方「危 / 闪」前摇瞬间引爆「识破 · 破棍」（霸体免伤 + 慢放 + +115 斗意），1 秒内再点右键派生「斩棍 · 破霄」！\n" +
                    "• 【立棍势（F2 / 十字键上）】：长按右键将金箍棒顿地暴长并凌空踞顶（1.55m→2.70m），自动避开地面横扫与低位震波并回斗意；松手发动 360° 大范围「江海翻」重砸，轻击切手可施展腾空旋转「风云转」！\n" +
                    "• 【戳棍势（F3 / 十字键右）】：长按右键马步端棍释放最远 14m 直线穿透「凤穿花」（可直戳高空钦原与远距毕方）；轻击切手「退寸」疾撤避锋识破，再按右键发动「进尺 · 破空穿心」！\n" +
                    "• 【移动棍花挡箭】：地面长按 LeftCtrl（手柄 LT+RB）边走边狂转金箍棒，0-GC 弹返敌方飞弹（单发 +28 斗意），与 K 影神图 / 鼠标侧键切目标彻底零冲突。"
            },
            new GuideEntry
            {
                Bit = 10, Id = "clones_gourd_spar", Category = "战斗法门", Title = "毫毛分身、葫芦泡酒与演武试炼",
                KeyHint = "F 身外毫毛分身  ·  1 / U / 手柄LB 饮葫芦  ·  星官云台 葫芦泡酒 / 演武试炼",
                Summary = "吹毫化出金猴分身协同围殴，于星官云台调配仙酿泡酒与单挑演武，战法随心搭配。",
                Detail =
                    "• 【身外身法 · 真毫毛分身】：按 F 键（手柄 LT+A）施放身外身法时，吹出 2–3 尊熔金实体悟空分身，自动 120° 包抄围殴并反哺主角斗意。\n" +
                    "• 【随时饮葫芦】：按 1 或 U 键（手柄短按 LB）随时饮酒回血，左下角 HUD 实时显示余口与奇效；于星官云台调息或复活后自动斟满。\n" +
                    "• 【土地庙葫芦泡酒】：在星官云台选「葫芦泡酒」，自由搭配 4 款仙酿（椰子酒 / 松醪 / 无忧醑 / 龙膏）与 6 枚泡酒物任选 2 槽（铁骨银针霸体减伤、虎舍利暴击斗意、龟泪回法、紫芝缓回、火枣冰莲驱散抗煞、清风鹤羽移速轻身）。\n" +
                    "• 【星官演武试炼】：在星官云台选「演武试炼」可随时唤出镇阶天将、毕方、土蝼+钦原双妖或巨灵神影单挑切磋，专练识破、棍花与分身！"
            },
            new GuideEntry
            {
                Bit = 11, Id = "cloud_vault_photo", Category = "御风探索", Title = "筋斗云、矮岩攀檐与丹青留影",
                KeyHint = "C / L3 腾云  ·  前推随镜头爬山  ·  Shift 疾驰  ·  矮墙自动攀檐  ·  F6 丹青留影",
                Summary = "一个筋斗扶摇直上九重云巅，矮岩断墙顺手攀檐翻越，随时定格丹青水墨大片。",
                Detail =
                    "• 【筋斗云御风】：按 C 键（手柄 L3）360° 翻头上云，拉出雪白双层卷云长尾；前推方向可随镜头俯仰自然爬山掠谷，Shift 31 m/s 疾驰，左键落云震地，C 键随时收云。\n" +
                    "• 【矮岩攀檐翻越】：地面奔跑或跳跃撞向 0.58–2.45m 矮岩台与断墙时，大圣会自动顺手撑檐翻越，不再被半人高台阶卡脚。\n" +
                    "• 【合理摔落与落水】：0–12m 落地无伤，中高度仅扣比例气血不秒杀，浅滩涉水安全、奈河深水无伤拉回岸边。\n" +
                    "• 【丹青留影拍照】：随时按 F6 定格画面，自由运镜切换 4 套东方滤镜、2.35:1 宽银幕黑边与宋画朱砂印章水印，按 Space 拍立得落盘保存。"
            },
            new GuideEntry
            {
                Bit = 1, Id = "mural", Category = "探索奇物", Title = "转轮殿六联壁画",
                KeyHint = "G 瞻仰壁画  ·  A / D 切换六景  ·  R 重听旁白",
                Summary = "转轮殿东西两壁各雕有三幅石刻长卷，合叙大圣入冥销籍与破狱还阳的完整前尘。",
                Detail =
                    "• 走近壁画前的香案，按 G 键即可高清瞻仰该幅浮雕，并聆听古风说书旁白。\n" +
                    "• 鉴赏界面内按 A / D（或方向键）可直接连贯翻阅全部六幅壁画，无需来回奔走。\n" +
                    "• 右壁三景暗藏十八狱后段的玄机，出殿前不妨细细观览。"
            },
            new GuideEntry
            {
                Bit = 2, Id = "lore", Category = "探索奇物", Title = "古碑铭文与生死簿残页",
                KeyHint = "G 展卷 / 观览  ·  G / Esc 合卷",
                Summary = "十八狱与九重天沿途散落着阴司界碑与四卷生死簿残页，字里行间皆有前路提示。",
                Detail =
                    "• 靠近任意石碑或生死簿残页按 G 键，即可展开完整手书残卷或阴刻石碑。\n" +
                    "• 每卷生死簿首次展卷均可获得灵蕴 +10；四页全部集齐时将额外赐予灵蕴 +50。\n" +
                    "• 已阅览过的石碑与残页随时可以再次按 G 反复重读。"
            },
            new GuideEntry
            {
                Bit = 3, Id = "lantern", Category = "幽冥机关", Title = "引魂冥灯",
                KeyHint = "普攻敲击 2 次点亮冥灯",
                Summary = "幽冥灯阶与转轮殿外的铜环冥灯易被阴风所翳，须以金铁兵刃轻叩定魂。",
                Detail =
                    "• 靠近昏暗的铜环冥灯，使用普通攻击连续敲击 2 次即可彻底点亮。\n" +
                    "• 点亮冥灯不仅可驱散局部幽雾，还能显露隐藏的旧栈暗路与壁龛残录。"
            },
            new GuideEntry
            {
                Bit = 4, Id = "winch", Category = "幽冥机关", Title = "饕餮火鼎绞盘",
                KeyHint = "攻击绞盘滚筒，放下铁索悬桥",
                Summary = "第十二狱熔火断崖前路断绝，铁索悬桥高悬于地火裂隙之上。",
                Detail =
                    "• 在平台外沿找到青铜饕餮火鼎绞盘，挥棒击打滚筒使其转动。\n" +
                    "• 绞盘松锁后铁索悬桥会自动落下，此后读档与返程皆保持畅通。"
            },
            new GuideEntry
            {
                Bit = 5, Id = "ice", Category = "幽冥机关", Title = "寒渊封魔玄冰",
                KeyHint = "普攻连击或重击 / 技能击碎玄冰",
                Summary = "寒冰镜渊中矗立着封存古物与妖邪的暗蓝玄冰，击碎后或得奇珍、或惊妖蝠。",
                Detail =
                    "• 挡路的薄冰立柱需普攻 4 次或重击 1 次击碎开路。\n" +
                    "• 沿途平台边缘的巨大「封魔玄冰」同样可以挥棒击碎：\n" +
                    "  — 可能掉出丹药、装备（武器/护甲/法宝）或灵蕴；\n" +
                    "  — 也可能惊醒冰封其中的寒渊妖蝠，击败妖蝠将获得额外战利品！"
            },
            new GuideEntry
            {
                Bit = 6, Id = "illusion", Category = "幽冥机关", Title = "障眼幻壁",
                KeyHint = "挥棒击破微光虚壁",
                Summary = "阴司深处常生障眼虚影，看似实墙之处实则暗藏秘室或捷径。",
                Detail =
                    "• 若在岩壁旁察觉微弱流光或异样石纹，不妨一棒试之。\n" +
                    "• 虚壁一击即散，背后往往藏有额外通道或灵蕴奖赏。"
            },
            new GuideEntry
            {
                Bit = 7, Id = "mirror", Category = "探索奇物", Title = "乌铜孽镜台",
                KeyHint = "走近孽镜台照见前身",
                Summary = "第七狱寒冰镜渊矗立着古铜孽镜台，凡幽魂经过皆显前世因果。",
                Detail =
                    "• 踏入第七狱石台靠近乌铜孽镜，寒雾散尽后会映出奇异异象。\n" +
                    "• 配合旁侧生死簿卷三，可窥见大圣不入五行的身世之秘。"
            },
            new GuideEntry
            {
                Bit = 8, Id = "return", Category = "幽冥机关", Title = "鬼门关与还阳石廊",
                KeyHint = "穿鬼门双关，循还阳石廊重返人间",
                Summary = "破暗天光道尽头即是阴阳交界的鬼门关，出关后即可经还阳石廊直抵人间。",
                Detail =
                    "• 穿过鬼门双关后，顺着青石护栏相伴的还阳石廊一路向上即可重见白昼。\n" +
                    "• 抵达地面后即为九重天阶起点，日后亦可随时沿石阶重返地府探索遗漏之物。"
            }
        };

        const string PrefKey = "zm_guide_flags_v1";
        const int DefaultUnlockedMask = (1 << 0) | (1 << 9) | (1 << 10) | (1 << 11);

        static GuideSystem instance;
        static int unlockedMask = DefaultUnlockedMask; // 默认已解锁全部核心战斗与御风探索条目
        static bool maskLoaded;
        static bool isBookOpen;
        static GuideEntry popupEntry;
        static int selectedIndex;
        static int openedFrame = -10;
        static Vector2 listScroll;
        static Vector2 detailScroll;

        // V3.1 游历指南（单条首遇教学卡 + [~] 完整图鉴）UGUI 缓存（零 OnGUI）
        Canvas guideCanvas;
        CanvasGroup guideGroup;
        GameObject popupRootGo, bookRootGo;
        Text popCatTxt, popTitleTxt, popKeyTxt, popSumTxt, popDetTxt;
        readonly Image[] bookRowBgs = new Image[12];
        readonly Image[] bookRowBars = new Image[12];
        readonly Text[] bookRowTitles = new Text[12];
        readonly Text[] bookRowCats = new Text[12];
        Text bookCatTxt, bookTitleTxt, bookKeyTxt, bookSumTxt, bookDetTxt;

        public static bool IsOpen => isBookOpen || popupEntry != null;

        public static int UnlockedMask
        {
            get
            {
                EnsureLoaded();
                return unlockedMask;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void ResetStatics()
        {
            isBookOpen = false;
            popupEntry = null;
            openedFrame = -10;
            listScroll = Vector2.zero;
            detailScroll = Vector2.zero;
            EnsureHost();
            EnsureLoaded();
        }

        static void EnsureLoaded()
        {
            if (maskLoaded) return;
            maskLoaded = true;
            unlockedMask = PlayerPrefs.GetInt(PrefKey, DefaultUnlockedMask) | DefaultUnlockedMask;
        }

        static void Persist()
        {
            PlayerPrefs.SetInt(PrefKey, unlockedMask);
            PlayerPrefs.Save();
        }

        public static void RestoreFromSave(int savedMask)
        {
            EnsureLoaded();
            unlockedMask |= savedMask | DefaultUnlockedMask;
            Persist();
        }

        static void EnsureHost()
        {
            if (instance != null) return;
            var go = new GameObject("GuideSystem_Host");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GuideSystem>();
            if (!Application.isBatchMode) instance.EnsureGuideUgui();
        }

        void EnsureGuideUgui()
        {
            if (guideCanvas != null) return;
            guideCanvas = Ui3ACanvasFactory.CreateOverlayCanvas(transform, "UI3A_GuideCanvas",
                Ui3ACanvasFactory.SortMainMenu - 12, interactive: true, out guideGroup);
            guideCanvas.enabled = false;

            // ── 模式 1：首次遇见单条教学卡 ──
            var pScrim = Ui3ACanvasFactory.CreateImage(guideCanvas.transform, "PopupRoot",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.018f, 0.022f, 0.028f, 0.72f), raycast: true);
            popupRootGo = pScrim.gameObject;

            var pCard = Ui3ACanvasFactory.CreateImage(pScrim.transform, "PopupCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(720f, 446f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(pCard.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateImage(pCard.transform, "Top",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2.5f), Ui3ACanvasFactory.CinnabarAccent);

            popCatTxt = Ui3ACanvasFactory.CreateText(pCard.transform, "Cat",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -24f), new Vector2(-72f, 22f), "",
                Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);
            popTitleTxt = Ui3ACanvasFactory.CreateText(pCard.transform, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -52f), new Vector2(-72f, 40f), "",
                Ui3ACanvasFactory.SerifBoldFont, 28, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

            var pKeyBg = Ui3ACanvasFactory.CreateImage(pCard.transform, "KeyBg",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -104f), new Vector2(-72f, 36f), new Color(0.08f, 0.085f, 0.10f, 0.90f));
            Ui3ACanvasFactory.CreateBorderFrame(pKeyBg.transform, Ui3ACanvasFactory.HairlineFaint, 1f);
            popKeyTxt = Ui3ACanvasFactory.CreateText(pKeyBg.transform, "Key",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(14f, 0f), new Vector2(-28f, 0f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);

            popSumTxt = Ui3ACanvasFactory.CreateText(pCard.transform, "Sum",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -156f), new Vector2(-72f, 52f), "",
                Ui3ACanvasFactory.SansMediumFont, 16, Ui3ACanvasFactory.PureWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            popDetTxt = Ui3ACanvasFactory.CreateText(pCard.transform, "Det",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(36f, -214f), new Vector2(-72f, 144f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            var okBg = Ui3ACanvasFactory.CreateImage(pCard.transform, "OkBtn",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(236f, 44f), Ui3ACanvasFactory.SelectedFrost, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(okBg.transform, Ui3ACanvasFactory.HairlineBright, 1f);
            Ui3ACanvasFactory.CreateImage(okBg.transform, "Top",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2f), Ui3ACanvasFactory.CinnabarAccent);
            Ui3ACanvasFactory.CreateText(okBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "了 然 于 胸  [Space / Esc]", Ui3ACanvasFactory.SerifBoldFont, 16, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleCenter, addShadow: false);
            var okBtn = okBg.gameObject.AddComponent<Button>();
            okBtn.targetGraphic = okBg;
            okBtn.onClick.AddListener(Close);

            // ── 模式 2：[~] 完整《游历指南》典籍 ──
            var bBg = Ui3ACanvasFactory.CreateImage(guideCanvas.transform, "BookRoot",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, new Color(0.034f, 0.038f, 0.046f, 0.96f), raycast: true);
            bookRootGo = bBg.gameObject;

            Ui3ACanvasFactory.CreateV3TinySeal(bBg.transform, "Seal",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(88f, -64f), 32f, "志", out _);
            Ui3ACanvasFactory.CreateText(bBg.transform, "Title",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(134f, -64f), new Vector2(360f, 40f), "游 历 指 南",
                Ui3ACanvasFactory.SerifBoldFont, 28, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

            var closeBg = Ui3ACanvasFactory.CreateImage(bBg.transform, "CloseBtn",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                new Vector2(-88f, -64f), new Vector2(114f, 34f), Ui3ACanvasFactory.ObsidianSlot, raycast: true);
            Ui3ACanvasFactory.CreateBorderFrame(closeBg.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateText(closeBg.transform, "Txt", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "返 回 [~ / Esc]", Ui3ACanvasFactory.SansMediumFont, 13, Ui3ACanvasFactory.SoftWhite, TextAnchor.MiddleCenter, addShadow: false);
            var closeBtn = closeBg.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeBg;
            closeBtn.onClick.AddListener(Close);

            Ui3ACanvasFactory.CreateHairline(bBg.transform, "HdrLine",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -114f), new Vector2(-176f, 1f), Ui3ACanvasFactory.HairlineSoft);

            for (int i = 0; i < All.Length && i < bookRowBgs.Length; i++)
            {
                int captured = i;
                var row = Ui3ACanvasFactory.CreateImage(bBg.transform, "GRow_" + i,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(88f, -144f - i * 64f), new Vector2(460f, 58f), Color.clear, raycast: true);
                Ui3ACanvasFactory.CreateHairline(row.transform, "Bot",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    Vector2.zero, new Vector2(0f, 1f), Ui3ACanvasFactory.HairlineFaint);
                var bar = Ui3ACanvasFactory.CreateImage(row.transform, "Bar",
                    new Vector2(0f, 0.16f), new Vector2(0f, 0.84f), new Vector2(0f, 0.5f),
                    Vector2.zero, new Vector2(3f, 0f), Ui3ACanvasFactory.CinnabarAccent);
                bookRowTitles[i] = Ui3ACanvasFactory.CreateText(row.transform, "T",
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(18f, -7f), new Vector2(-26f, 24f), "",
                    Ui3ACanvasFactory.SerifBoldFont, 17, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);
                bookRowCats[i] = Ui3ACanvasFactory.CreateText(row.transform, "C",
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(18f, 7f), new Vector2(-26f, 18f), "",
                    Ui3ACanvasFactory.SansMediumFont, 12, Ui3ACanvasFactory.StoneGrey, TextAnchor.MiddleLeft, addShadow: false);
                var btn = row.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => { selectedIndex = captured; Sfx.UiClick(); RefreshGuideUgui(); });
                bookRowBgs[i] = row;
                bookRowBars[i] = bar;
            }

            var dBox = Ui3ACanvasFactory.CreateImage(bBg.transform, "Detail",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(604f, -162f), new Vector2(-692f, 680f), Ui3ACanvasFactory.ObsidianSlot);
            Ui3ACanvasFactory.CreateBorderFrame(dBox.transform, Ui3ACanvasFactory.HairlineSoft, 1f);
            Ui3ACanvasFactory.CreateImage(dBox.transform, "Top",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2.5f), Ui3ACanvasFactory.WarmGoldAccent);

            bookCatTxt = Ui3ACanvasFactory.CreateText(dBox.transform, "Cat",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -34f), new Vector2(-88f, 24f), "",
                Ui3ACanvasFactory.SansMediumFont, 14, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);
            bookTitleTxt = Ui3ACanvasFactory.CreateText(dBox.transform, "Title",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -66f), new Vector2(-88f, 44f), "",
                Ui3ACanvasFactory.SerifBoldFont, 32, Ui3ACanvasFactory.PureWhite, TextAnchor.MiddleLeft, addShadow: false);

            var bKeyBg = Ui3ACanvasFactory.CreateImage(dBox.transform, "KeyBg",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -126f), new Vector2(-88f, 40f), new Color(0.08f, 0.085f, 0.10f, 0.90f));
            Ui3ACanvasFactory.CreateBorderFrame(bKeyBg.transform, Ui3ACanvasFactory.HairlineFaint, 1f);
            bookKeyTxt = Ui3ACanvasFactory.CreateText(bKeyBg.transform, "Key",
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(16f, 0f), new Vector2(-32f, 0f), "",
                Ui3ACanvasFactory.SansMediumFont, 15, Ui3ACanvasFactory.WarmGoldAccent, TextAnchor.MiddleLeft, addShadow: false);

            bookSumTxt = Ui3ACanvasFactory.CreateText(dBox.transform, "Sum",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -188f), new Vector2(-88f, 64f), "",
                Ui3ACanvasFactory.SansMediumFont, 18, Ui3ACanvasFactory.PureWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);

            Ui3ACanvasFactory.CreateHairline(dBox.transform, "Line",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -264f), new Vector2(-88f, 1f), Ui3ACanvasFactory.HairlineFaint);

            bookDetTxt = Ui3ACanvasFactory.CreateText(dBox.transform, "Det",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(44f, -284f), new Vector2(-88f, 356f), "",
                Ui3ACanvasFactory.SansMediumFont, 17, Ui3ACanvasFactory.SoftWhite, TextAnchor.UpperLeft, addShadow: false, wrap: true);
        }

        void RefreshGuideUgui()
        {
            if (guideCanvas == null) return;
            bool show = !Ui3ACanvasFactory.UseLegacyOnGuiFallback && IsOpen && !MainMenu.IsOpen;
            if (guideCanvas.enabled != show) guideCanvas.enabled = show;
            if (!show) return;

            bool isPop = popupEntry != null;
            popupRootGo.SetActive(isPop);
            bookRootGo.SetActive(!isPop);

            if (isPop)
            {
                popCatTxt.text = $"新 悟 法 门   ·   {popupEntry.Category}";
                popTitleTxt.text = popupEntry.Title;
                popKeyTxt.text = popupEntry.KeyHint;
                popSumTxt.text = popupEntry.Summary;
                popDetTxt.text = popupEntry.Detail;
            }
            else
            {
                selectedIndex = Mathf.Clamp(selectedIndex, 0, All.Length - 1);
                for (int i = 0; i < All.Length && i < bookRowBgs.Length; i++)
                {
                    var e = All[i];
                    bool unlocked = (unlockedMask & (1 << e.Bit)) != 0;
                    bool sel = i == selectedIndex;
                    bookRowBgs[i].color = sel ? Ui3ACanvasFactory.SelectedFrost : Color.clear;
                    bookRowBars[i].enabled = sel;
                    bookRowTitles[i].text = unlocked ? e.Title : "未 解 锁 条 目";
                    bookRowTitles[i].color = sel ? Ui3ACanvasFactory.PureWhite : (unlocked ? Ui3ACanvasFactory.SoftWhite : Ui3ACanvasFactory.DimGrey);
                    bookRowCats[i].text = unlocked ? e.Category : "探索九重天与幽冥后自动收录";
                    bookRowCats[i].color = sel ? Ui3ACanvasFactory.WarmGoldAccent : Ui3ACanvasFactory.StoneGrey;
                }

                var cur = All[selectedIndex];
                bool curUnlocked = (unlockedMask & (1 << cur.Bit)) != 0;
                bookCatTxt.text = curUnlocked ? cur.Category : "待 探索 收 录";
                bookTitleTxt.text = curUnlocked ? cur.Title : "未 解 锁 法 门";
                bookKeyTxt.text = curUnlocked ? cur.KeyHint : "前路探索中遇此奇物或机关时自动解封";
                bookSumTxt.text = curUnlocked ? cur.Summary : "此条目尚未在游历中触发。";
                bookDetTxt.text = curUnlocked ? cur.Detail : "";
            }
        }

        public static bool IsUnlocked(string id)
        {
            EnsureLoaded();
            var e = Find(id);
            return e != null && (unlockedMask & (1 << e.Bit)) != 0;
        }

        /// <summary>
        /// 首次遇见某玩法时触发：若未看过，则立即解锁并弹出一次单条教学卡片；之后再遇到不再弹窗。
        /// </summary>
        public static bool TriggerFirstTime(string id)
        {
            EnsureHost();
            EnsureLoaded();
            var e = Find(id);
            if (e == null) return false;
            int bit = 1 << e.Bit;
            if ((unlockedMask & bit) != 0) return false;
            if (MainMenu.IsOpen || InkGoldUI.IsAnyModalOpen) return false;

            unlockedMask |= bit;
            Persist();
            popupEntry = e;
            isBookOpen = false;
            openedFrame = Time.frameCount;
            Sfx.Unlock();
            if (instance != null) instance.RefreshGuideUgui();
            InkGoldUI.SyncCursorState();
            return true;
        }

        public static void OpenBook(string focusId = null)
        {
            EnsureHost();
            EnsureLoaded();
            popupEntry = null;
            isBookOpen = true;
            openedFrame = Time.frameCount;
            if (!string.IsNullOrEmpty(focusId))
            {
                for (int i = 0; i < All.Length; i++)
                    if (All[i].Id == focusId) { selectedIndex = i; break; }
            }
            if (instance != null) instance.RefreshGuideUgui();
            InkGoldUI.SyncCursorState();
        }

        public static void Close()
        {
            if (!IsOpen) return;
            popupEntry = null;
            isBookOpen = false;
            if (instance != null) instance.RefreshGuideUgui();
            InkGoldUI.NotifyModalClosed(0.18f);
        }

        static GuideEntry Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Length; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            isBookOpen = false;
            popupEntry = null;
        }

        void Update()
        {
            if (MainMenu.IsOpen) return;

            if (IsOpen)
            {
                InkGoldUI.SyncCursorState();
                if (Time.frameCount > openedFrame)
                {
                    if (Input.GetKeyDown(KeyCode.BackQuote))
                    {
                        Close();
                        return;
                    }
                    if (popupEntry == null)
                    {
                        int prevSel = selectedIndex;
                        int navV = InputPromptAdapter.GetVerticalNavStep();
                        if (navV != 0)
                            selectedIndex = (selectedIndex + navV + All.Length) % All.Length;
                        if (selectedIndex != prevSel)
                        {
                            Sfx.UiClick();
                            RefreshGuideUgui();
                        }
                    }
                    if (InputPromptAdapter.GetCancelDown())
                    {
                        Close();
                        return;
                    }
                    if (popupEntry != null && InputPromptAdapter.GetConfirmDown())
                    {
                        Close();
                        return;
                    }
                }
                return;
            }

            // 随时按 ~（BackQuote）打开完整《游历指南》图鉴
            if (!InkGoldUI.IsAnyModalOpen && Input.GetKeyDown(KeyCode.BackQuote))
            {
                OpenBook();
            }
        }

        void OnGUI()
        {
            if (!Ui3ACanvasFactory.UseLegacyOnGuiFallback) return;
            if (MainMenu.IsOpen) return;

            // 常驻极克制的右上角小提示（不遮挡玩法，提醒玩家随时按 ~ 查指南）
            if (!IsOpen && !InkGoldUI.IsAnyModalOpen)
            {
                GUI.depth = 5;
                float sw = Screen.width;
                Rect pill = new Rect(sw - 142f, 22f, 122f, 26f);

                InkGoldUI.DrawText(pill, "[ ~ ] 游历指南", InkGoldUI.SansFont, 13,
                    new Color(0.86f, 0.80f, 0.66f, 0.88f), TextAnchor.MiddleCenter);
                return;
            }

            if (!IsOpen) return;
            GUI.depth = -45;
            if (popupEntry != null) InkGoldUI.DrawModalBackdrop(0.62f);
            else InkGoldUI.DrawInkScreen();

            if (popupEntry != null) DrawFirstTimePopup(popupEntry);
            else DrawGuideBook();
        }

        void DrawFirstTimePopup(GuideEntry e)
        {
            float s = InkGoldUI.FitScale;
            int F(float size) => Mathf.RoundToInt(size * s);
            float height = Mathf.Clamp(Screen.height * 0.48f, 340f * s, 480f * s);
            Rect band = new Rect(0f, (Screen.height - height) * 0.5f, Screen.width, height);
            InkGoldUI.DrawInkRibbon(band);

            float width = Mathf.Min(Screen.width * 0.64f, 860f * s);
            float x = (Screen.width - width) * 0.5f;

            InkGoldUI.DrawText(new Rect(x, band.y + 26f * s, width, 24f * s), "游 历 新 悟  ·  " + e.Category,
                InkGoldUI.ScrollFont, F(16), InkGoldUI.Cinnabar, TextAnchor.MiddleCenter);
            InkGoldUI.DrawText(new Rect(x, band.y + 54f * s, width, 58f * s), e.Title,
                InkGoldUI.BrushFont, F(46), InkGoldUI.GoldBright, TextAnchor.MiddleCenter);

            // 居中渐隐细分隔线 + 中心小菱形
            float lineY = band.y + 118f * s;
            InkGoldUI.DrawFadeHairline(new Rect(x + width * 0.16f, lineY, width * 0.68f, 1f), new Color(0.72f, 0.62f, 0.42f, 0.55f));
            InkGoldUI.Fill(new Rect(Screen.width * 0.5f - 3f, lineY - 2.5f, 6f, 6f), InkGoldUI.GoldSoft);

            InkGoldUI.DrawText(new Rect(x, band.y + 132f * s, width, 30f * s), e.KeyHint,
                InkGoldUI.ScrollFont, F(18), InkGoldUI.GoldSoft, TextAnchor.MiddleCenter);

            float bodyW = Mathf.Min(width * 0.88f, 760f * s);
            float bodyX = (Screen.width - bodyW) * 0.5f;
            InkGoldUI.DrawWrappedText(new Rect(bodyX, band.y + 174f * s, bodyW, height - 224f * s),
                e.Detail, InkGoldUI.ScrollFont, F(19.5f), InkGoldUI.Ivory, TextAnchor.UpperLeft);

            InkGoldUI.DrawText(new Rect(x, band.yMax - 38f * s, width, 24f * s),
                "SPACE / ESC   知 晓         ·         日后随时按  ~  查阅《游历指南》",
                InkGoldUI.ScrollFont, F(15), InkGoldUI.InkMuted, TextAnchor.MiddleCenter);
        }

        void DrawGuideBook()
        {
            float s = InkGoldUI.FitScale;
            int F(float size) => Mathf.RoundToInt(size * s);
            float x = Screen.width * 0.08f, y = Screen.height * 0.06f, width = Screen.width * 0.84f;
            float footer = Screen.height * 0.915f;

            // 游历志独立成组（不与行囊/技能/法宝混排，预留后续并入「成就 / 妖怪图鉴」）
            InkGoldUI.DrawInkTab(new Rect(x, y, 168f * s, 50f * s), "游 历 指 南", true);
            InkGoldUI.DrawInkTab(new Rect(x + 188f * s, y, 118f * s, 50f * s), "成 就", false, false);
            InkGoldUI.Hairline(new Rect(x, y + 54f * s, width, 1f));

            int known = 0;
            foreach (var entry in All) if ((unlockedMask & (1 << entry.Bit)) != 0) known++;
            InkGoldUI.DrawText(new Rect(x, y, width, 50f * s), $"已收录  {known} / {All.Length}  项",
                InkGoldUI.ScrollFont, F(18), InkGoldUI.InkMuted, TextAnchor.MiddleRight);

            float bodyY = y + 82f * s, height = footer - bodyY - 18f * s, listW = Mathf.Clamp(width * 0.28f, 240f * s, 340f * s);
            var list = new Rect(x, bodyY, listW, height);
            float line = 62f * s;
            listScroll = GUI.BeginScrollView(list, listScroll, new Rect(0f, 0f, listW - 18f, All.Length * line));
            for (int i = 0; i < All.Length; i++)
            {
                var item = All[i];
                bool knownItem = (unlockedMask & (1 << item.Bit)) != 0;
                bool sel = i == selectedIndex;
                var row = new Rect(0f, i * line, listW - 18f, line - 4f * s);
                if (sel)
                {
                    InkGoldUI.Fill(row, new Color(0.76f, 0.64f, 0.42f, 0.12f));
                    InkGoldUI.Fill(new Rect(0f, row.y + 6f * s, 2.5f, row.height - 12f * s), InkGoldUI.Cinnabar);
                }
                InkGoldUI.Hairline(new Rect(10f * s, row.yMax, row.width - 14f * s, 1f));
                Color titleCol = !knownItem ? new Color(0.45f, 0.44f, 0.42f, 0.72f) : (sel ? InkGoldUI.GoldBright : InkGoldUI.Ivory);
                InkGoldUI.DrawText(new Rect(18f * s, row.y + 6f * s, row.width - 24f * s, 26f * s),
                    knownItem ? item.Title : "？？？  （尚未遭遇）", InkGoldUI.ScrollFont, F(18), titleCol, TextAnchor.MiddleLeft);
                InkGoldUI.DrawText(new Rect(18f * s, row.y + 33f * s, row.width - 24f * s, 18f * s),
                    item.Category, InkGoldUI.ScrollFont, F(13), InkGoldUI.InkMuted, TextAnchor.MiddleLeft);
                if (GUI.Button(row, GUIContent.none, GUIStyle.none)) selectedIndex = i;
            }
            GUI.EndScrollView();

            InkGoldUI.Hairline(new Rect(list.xMax + 18f * s, bodyY, 1f, height));
            float dx = list.xMax + 52f * s, dw = x + width - dx - 16f * s;
            var cur = All[Mathf.Clamp(selectedIndex, 0, All.Length - 1)];
            if ((unlockedMask & (1 << cur.Bit)) != 0)
            {
                InkGoldUI.DrawText(new Rect(dx, bodyY + 4f * s, dw, 24f * s), cur.Category,
                    InkGoldUI.ScrollFont, F(16), InkGoldUI.Cinnabar, TextAnchor.MiddleLeft);
                InkGoldUI.DrawText(new Rect(dx, bodyY + 30f * s, dw, 58f * s), cur.Title,
                    InkGoldUI.BrushFont, F(44), InkGoldUI.GoldBright, TextAnchor.MiddleLeft);
                InkGoldUI.Hairline(new Rect(dx, bodyY + 94f * s, dw, 1f));

                Rect keyBox = new Rect(dx, bodyY + 114f * s, dw, 38f * s);
                InkGoldUI.Fill(keyBox, new Color(0.76f, 0.64f, 0.42f, 0.10f));
                InkGoldUI.DrawText(new Rect(keyBox.x + 16f * s, keyBox.y, keyBox.width - 32f * s, keyBox.height),
                    "操作要点  ：  " + cur.KeyHint, InkGoldUI.ScrollFont, F(17), InkGoldUI.GoldSoft, TextAnchor.MiddleLeft);

                InkGoldUI.DrawWrappedText(new Rect(dx, bodyY + 174f * s, dw, height - 180f * s),
                    cur.Summary + "\n\n" + cur.Detail, InkGoldUI.ScrollFont, F(20), InkGoldUI.Ivory, TextAnchor.UpperLeft);
            }
            else
            {
                InkGoldUI.DrawText(new Rect(dx, bodyY + 80f * s, dw, 100f * s),
                    "尚未遭遇此玩法\n\n继续探索地府与九重天即可自动收录",
                    InkGoldUI.ScrollFont, F(21), InkGoldUI.InkMuted, TextAnchor.MiddleCenter);
            }

            InkGoldUI.Hairline(new Rect(x, footer, width, 1f));
            InkGoldUI.DrawText(new Rect(x, footer + 4f * s, width, 34f * s), "W / S  切换条目",
                InkGoldUI.ScrollFont, F(15), InkGoldUI.InkMuted, TextAnchor.MiddleLeft);
            InkGoldUI.DrawText(new Rect(x, footer + 4f * s, width, 34f * s), "~ / ESC   关 闭",
                InkGoldUI.ScrollFont, F(15), InkGoldUI.GoldSoft, TextAnchor.MiddleRight);
        }
    }
}
